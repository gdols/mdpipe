"""MdPipe conversion worker.

Importing MarkItDown costs about two seconds, and converting a small document costs about a
tenth of that. Paying the import once per batch instead of once per file is the whole point of
this script: MdPipe starts it, writes one file path per line to stdin, and reads one JSON object
per line from stdout.

    {"path": "C:\\docs\\report.pdf", "ok": true,  "markdown": "..."}
    {"path": "C:\\docs\\broken.xlsx", "ok": false, "error": "File is not a zip file"}

A long PDF is converted in pieces, and before each one the worker says how far it has got:

    {"path": "C:\\docs\\book.pdf", "progress": {"done": 200, "total": 800}}

JSON because converted Markdown can contain anything, newlines and quotes included.

What it may do comes from the environment, set by MdPipe from its Options. With nothing set, the
default, it is private: no network at all, refused at the socket. MDPIPE_NETWORK=local lets it
reach this computer only (Ollama), =any lets it out. MDPIPE_WEB=1 converts web addresses, and
MDPIPE_IMAGES=ollama|openai|azure reads images and scanned pages with that service.

Run with --formats it does a different job: it reports what the installed MarkItDown can read, so
MdPipe never has to keep a hand-written copy of somebody else's capabilities.

Every conversion is wrapped, so a document that blows up is reported and the next one still runs.
Only a hard crash ends the loop, and MdPipe restarts the worker when it sees the pipe close.
"""

import csv
import io
import json
import os
import sys
from contextlib import contextmanager
from decimal import Decimal

# MarkItDown transcribes audio with speech_recognition's recognize_google, which uploads it to
# Google. Everything else MdPipe does stays on the computer, so transcription is switched off.
NO_TRANSCRIPTION = (
    "MdPipe doesn't transcribe audio: MarkItDown would upload it to Google to do it, "
    "and MdPipe keeps your files on this computer."
)

# Converters whose output MdPipe can't stand behind, so folder scans and the formats list leave
# their extensions out. Audio, for the reason above. Images, because without OCR, exiftool or an
# LLM, MarkItDown gets nothing out of them. A file named explicitly is still tried.
LEFT_OUT = {"AudioConverter", "ImageConverter"}

# Pages per piece when a long PDF is converted in parts. On a dense book that is about half a
# minute each, so MdPipe can show progress and its timeout counts per piece, not per book.
PDF_PIECE_PAGES = 100

# With a vision model reading the pages, a page takes seconds instead of milliseconds, so pieces
# are small enough that each one reports in well before MdPipe's timeout.
OCR_PIECE_PAGES = 5


def piece_pages():
    return OCR_PIECE_PAGES if setting("IMAGES") else PDF_PIECE_PAGES

# Skipped by extension, before MarkItDown sees them: the private install leaves out the audio
# libraries, and without them MarkItDown would fail with a missing-dependency error instead.
AUDIO = {".wav", ".mp3", ".m4a", ".mp4", ".flac", ".ogg", ".opus", ".aac", ".wma"}

LOOPBACK = {"localhost", "127.0.0.1", "::1"}

OCR_PROMPT = (
    "Extract all the text in this image exactly as written, in its original language, keeping "
    "headings, lists and tables as Markdown. Reply with the text only. If there is no text, "
    "describe the image in one short sentence."
)


def setting(name):
    return os.environ.get("MDPIPE_" + name, "")


# How far the worker may connect right now. guard_network sets it to what the user's own files
# need, and online() opens it only while a web address is being converted.
allowed = "none"


def guard_network(scope):
    """Private mode is enforced here, not only by leaving features off: every connection is refused
    at the socket, so neither a bug of ours nor a MarkItDown converter can send a file anywhere.
    "local" lets through connections to this computer, for Ollama. MdPipe's own downloads, the
    setup and the updates, happen in the app and not in this process.

    The scope is for the user's files. Turning on web pages doesn't widen it: a PDF converted
    next to a web page still runs without network."""
    global allowed
    allowed = scope

    def refuse(event, args):
        if allowed == "any":
            return
        if event == "socket.connect":
            address = args[1]
            host = address[0] if isinstance(address, tuple) and address else address
        elif event in ("socket.getaddrinfo", "socket.gethostbyname", "socket.gethostbyname_ex"):
            host = args[0] if args else None
        else:
            return
        if isinstance(host, bytes):
            host = host.decode(errors="replace")
        if allowed == "local" and (host in LOOPBACK or str(host).startswith("127.")):
            return
        raise OSError(f"MdPipe blocked a connection to {host}: this conversion runs without network.")

    sys.addaudithook(refuse)
    if scope == "local":
        # A proxy would sit between us and Ollama, and the proxy isn't on this computer.
        os.environ["NO_PROXY"] = "localhost,127.0.0.1,::1"


@contextmanager
def online():
    """The internet for one web address, and back to the files' scope as soon as it is done."""
    global allowed
    before, allowed = allowed, "any"
    try:
        yield
    finally:
        allowed = before


def connected_features():
    """What the user turned on in Options, as MarkItDown arguments. Empty in private mode.

    Each part is optional: one that can't be loaded (its packages missing, say) is left out and
    reported on stderr, so the rest of the documents still convert.
    """
    kwargs = {}
    images = setting("IMAGES")
    try:
        if images in ("ollama", "openai"):
            from openai import OpenAI
            client = OpenAI(base_url=setting("LLM_URL") or None, api_key=setting("LLM_KEY") or "not-needed",
                            timeout=600, max_retries=0)
            kwargs.update(enable_plugins=True, llm_client=client, llm_model=setting("LLM_MODEL"),
                          llm_prompt=OCR_PROMPT)
        elif images == "azure":
            from azure.core.credentials import AzureKeyCredential
            kwargs.update(docintel_endpoint=setting("AZURE_ENDPOINT"),
                          docintel_credential=AzureKeyCredential(setting("AZURE_KEY")))
    except Exception as exc:  # noqa: BLE001
        sys.stderr.write(f"Reading images is unavailable: {exc}\n")

    if setting("WEB") == "1":
        import requests
        session = requests.Session()
        # Wikipedia, among others, turns away the default python-requests agent.
        session.headers["User-Agent"] = "MdPipe (https://github.com/gdols/MdPipe)"
        kwargs["requests_session"] = session
    return kwargs


def is_web(line):
    return line.lower().startswith(("http://", "https://"))


def underlying(exc):
    """The exception and what it wraps: its cause, and inside MarkItDown's own wrapper the error
    each converter it tried ran into."""
    found, pending = [], [exc]
    while pending:
        current = pending.pop()
        if current is None or any(current is seen for seen in found):
            continue
        found.append(current)
        pending += [current.__cause__, current.__context__]
        pending += [attempt.exc_info[1] for attempt in getattr(current, "attempts", None) or []
                    if getattr(attempt, "exc_info", None)]
    return found


def service_trouble(exc):
    """MdPipe's wording for a service in Options that didn't answer, or None if it wasn't that.

    A turned-down key is told by the status code the service sent back, not by "401" turning up
    in the text, where it could just as well be part of a file name."""
    text = f"{type(exc).__name__} {exc}"
    status = {getattr(error, "status_code", None) for error in underlying(exc)}
    images = setting("IMAGES")
    if images not in ("ollama", "openai", "azure"):
        return None
    if "APIConnectionError" in text or "Connection error" in text or "ConnectError" in text:
        where = setting("LLM_URL") if images != "azure" else setting("AZURE_ENDPOINT")
        if images == "ollama":
            return f"Couldn't reach Ollama at {where}. Is it running?"
        return f"Couldn't reach {where}. Check the address in Options and your connection."
    if "AuthenticationError" in text or 401 in status:
        return "The key in Options was turned down by the service."
    if "NotFoundError" in text and images != "azure":
        return f"The service doesn't have the model \"{setting('LLM_MODEL')}\". Check the name in Options."
    return None


class AudioNotTranscribed(Exception):
    pass


def switch_off_transcription():
    try:
        from markitdown.converters import _audio_converter
    except ImportError:
        return

    def refuse(*args, **kwargs):
        raise AudioNotTranscribed(NO_TRANSCRIPTION)

    _audio_converter.transcribe_audio = refuse


def guess_delimiter(text):
    """Comma, semicolon or tab, whichever splits the first lines into the same number of columns.

    Excel in Spanish and most of Europe saves CSV with semicolons, because the comma is the decimal
    separator, and MarkItDown only knows commas. A comma file stays a comma file: on a tie the
    comma wins, and a semicolon inside quotes doesn't count.
    """
    lines = [line for line in text[:65536].splitlines() if line.strip()][:20]
    best, best_score = ",", None
    for delimiter in (",", ";", "\t"):
        widths = [len(row) for row in csv.reader(lines, delimiter=delimiter)]
        if not widths or widths[0] < 2:
            continue
        score = (sum(width == widths[0] for width in widths), widths[0])
        if best_score is None or score > best_score:
            best, best_score = delimiter, score
    return best


def read_csv_with_any_delimiter():
    """Hand MarkItDown's CSV converter a csv module whose reader guesses the delimiter. It only
    steps in for the exact call MarkItDown makes; anything else goes to the real module."""
    try:
        from markitdown.converters import _csv_converter
    except ImportError:
        return
    real = _csv_converter.csv

    class GuessingCsv:
        def __getattr__(self, name):
            return getattr(real, name)

        @staticmethod
        def reader(source, *args, **kwargs):
            if not args and not kwargs and isinstance(source, io.StringIO):
                kwargs["delimiter"] = guess_delimiter(source.getvalue())
            return real.reader(source, *args, **kwargs)

    _csv_converter.csv = GuessingCsv()


def whole_number(value):
    """1234567.89 as 1234567.89, not 1.234568e+06, and 3 as 3, not 3.000000e+00."""
    text = repr(float(value))
    if "e" in text or "E" in text:
        text = format(Decimal(text), "f")
    return text[:-2] if text.endswith(".0") else text


def write_numbers_in_full():
    """MarkItDown turns spreadsheets into tables through pandas, which by default keeps six
    significant digits and switches to scientific notation, so an amount loses its cents."""
    try:
        import pandas
    except ImportError:
        return
    pandas.set_option("display.float_format", whole_number)


# Text formats whose encoding MarkItDown has to guess. HTML and XML say theirs inside the file.
GUESSED_TEXT = {".csv", ".txt", ".text", ".md", ".markdown", ".json", ".jsonl"}


def windows_code_page():
    try:
        import ctypes
        return f"cp{ctypes.windll.kernel32.GetACP()}"
    except (ImportError, AttributeError, OSError):
        return None


def legacy_charset(path):
    """The encoding to read an old text file in, or None to let MarkItDown guess.

    A CSV saved by Excel in Spanish is Windows-1252, not UTF-8, and on a short file MarkItDown's
    guess can land on the Central European code page instead, which turns José Muñoz into
    José Muńoz. A file that isn't UTF-8 was most likely written on this computer, so when this
    Windows' code page is one of the candidates, that is the one used.
    """
    if os.path.splitext(path)[1].lower() not in GUESSED_TEXT:
        return None
    with open(path, "rb") as f:
        data = f.read(1024 * 1024)
    try:
        data.decode("utf-8")
        return None
    except UnicodeDecodeError as exc:
        if exc.start >= len(data) - 3:
            return None   # a character cut in two at the end of the sample: still UTF-8

    code_page = windows_code_page()
    try:
        import charset_normalizer
        candidates = {match.encoding for match in charset_normalizer.from_bytes(data)}
    except Exception:  # noqa: BLE001 - no better guess than MarkItDown's own
        return None
    return code_page if code_page in candidates else None


def limits():
    """MarkItDown 0.1.10 caps PDFs at about 2 million characters and Office files at 128 MB
    unpacked. Fine for a server taking files from strangers, but these are the user's own files,
    so the caps go up. The zip bomb check (compression ratio) keeps its default."""
    try:
        from markitdown import ArchiveLimits, PdfLimits
    except ImportError:
        return {}   # 0.1.9 and older have no limits to raise

    return {
        "pdf_limits": PdfLimits(
            max_input_bytes=1024 * 1024 * 1024,
            max_chars_per_page=1_000_000,
            max_total_chars=100_000_000,
            max_output_chars=50_000_000,
        ),
        "archive_limits": ArchiveLimits(
            max_member_bytes=512 * 1024 * 1024,
            max_total_bytes=2 * 1024 * 1024 * 1024,
            max_entries=100_000,
        ),
    }


def limit_errors():
    try:
        from markitdown import ResourceLimitExceeded
        return (ResourceLimitExceeded,)
    except ImportError:
        return ()


def open_long_pdf(path):
    """The PDF opened with pypdfium2 (installed with pdfplumber) if it is long enough to convert
    in pieces, otherwise None and it is converted whole. Anything pypdfium2 can't open, encrypted
    PDFs included, also goes the old way and MarkItDown reports it as it always has."""
    if not path.lower().endswith(".pdf"):
        return None

    try:
        import pypdfium2 as pdfium
        document = pdfium.PdfDocument(path)
    except Exception:  # noqa: BLE001 - anything here just means "convert it whole"
        return None

    if len(document) <= piece_pages():
        document.close()
        return None
    return document


def cut(document, first, last):
    import pypdfium2 as pdfium

    piece = pdfium.PdfDocument.new()
    try:
        piece.import_pages(document, list(range(first, last)))
        buffer = io.BytesIO()
        piece.save(buffer)
    finally:
        piece.close()
    buffer.seek(0)
    return buffer


def convert(converter, path):
    """Convert one file, a long PDF piece by piece.

    MarkItDown separates PDF pages with a form feed, and a piece ends where a page ends, so the
    pieces are joined with one. On text PDFs the result is the same as converting it whole.
    """
    document = open_long_pdf(path)
    if document is None:
        charset = legacy_charset(path)
        if charset is None:
            return without_description_heading(converter.convert_local(path).text_content)
        from markitdown import StreamInfo
        return converter.convert_local(path, stream_info=StreamInfo(charset=charset)).text_content

    try:
        total = len(document)
        parts = []
        size = piece_pages()
        for first in range(0, total, size):
            emit({"path": path, "progress": {"done": first, "total": total}})
            piece = cut(document, first, min(first + size, total))
            parts.append(converter.convert_stream(piece, file_extension=".pdf").text_content)
        return "\f".join(parts)
    finally:
        document.close()


def without_description_heading(markdown):
    """MarkItDown puts "# Description:" above what a vision model says about an image. When the
    model was asked for the text in it, as MdPipe asks, that heading is wrong, so it goes."""
    stripped = markdown.lstrip()
    if setting("IMAGES") and stripped.startswith("# Description:"):
        return stripped[len("# Description:"):].lstrip()
    return markdown


def emit(payload):
    """Write one result object and push it out immediately, so MdPipe can show progress."""
    sys.stdout.write(json.dumps(payload, ensure_ascii=False) + "\n")
    sys.stdout.flush()


def one_line(exc):
    """Boil an exception down to a single useful line.

    MarkItDown wraps converter failures in a multi-line summary whose last line holds the actual
    cause, and a batch listing is unreadable if every failure spills over several lines.
    """
    text = str(exc).strip()
    if not text:
        return type(exc).__name__

    cleaned = [ln.strip().lstrip("- ").strip() for ln in text.splitlines()]
    cleaned = [ln for ln in cleaned if ln]
    return cleaned[-1] if cleaned else type(exc).__name__


def describe_formats():
    """Report what this MarkItDown build can read.

    Held together with tape on purpose. There is no public way to list the converters, hence the
    private _converters, and the extension constants are not named consistently (most modules use
    ACCEPTED_FILE_EXTENSIONS, the spreadsheet ones use ACCEPTED_XLSX_FILE_EXTENSIONS), hence the
    match on the suffix. Either can break in any release, which is why an empty answer is an error
    rather than a catalogue with nothing in it: the caller cannot tell a broken engine from an
    honest zero, but it can act on an error and keep what it already knew.
    """
    from markitdown import MarkItDown

    try:
        from importlib.metadata import version as pkg_version
        engine = pkg_version("markitdown")
    except Exception:  # noqa: BLE001 - the version is nice to have, not essential
        engine = "unknown"

    try:
        registrations = MarkItDown()._converters
    except AttributeError as exc:
        emit({"error": f"This MarkItDown does not expose its converters the way MdPipe reads them: {exc}"})
        return 1

    converters, every = [], set()
    for registration in registrations:
        converter = registration.converter
        if type(converter).__name__ in LEFT_OUT:
            continue
        module = sys.modules.get(type(converter).__module__)
        found = set()

        for name in dir(module):
            if not name.endswith("FILE_EXTENSIONS"):
                continue
            value = getattr(module, name)
            if isinstance(value, (list, tuple, set)):
                found.update(v for v in value if isinstance(v, str) and v.startswith("."))

        if found:
            converters.append({"name": type(converter).__name__, "extensions": sorted(found)})
            every.update(found)

    if not every:
        emit({"error": (
            f"MarkItDown {engine} reported {len(registrations)} converters and not one readable "
            "extension, so the way MdPipe reads them has probably stopped working.")})
        return 1

    emit({"engineVersion": engine, "extensions": sorted(every), "converters": converters})
    return 0


def main():
    # MdPipe sets PYTHONIOENCODING, but being explicit keeps accented text intact if the worker is
    # ever run by hand. errors="replace" is the seat belt: a decode error in the loop below would be
    # raised outside every try in this file and kill the interpreter mid-batch.
    sys.stdout.reconfigure(encoding="utf-8", newline="\n")
    sys.stdin.reconfigure(encoding="utf-8", errors="replace")

    # Before anything else is imported, so nothing gets a connection out ahead of it.
    guard_network(setting("NETWORK") or "none")

    try:
        from markitdown import MarkItDown
    except Exception as exc:  # noqa: BLE001 - anything here means the environment is unusable
        emit({"path": "", "ok": False, "error": f"MarkItDown could not be loaded: {exc}"})
        return 1

    if "--formats" in sys.argv:
        return describe_formats()

    switch_off_transcription()
    read_csv_with_any_delimiter()
    write_numbers_in_full()
    converter = MarkItDown(**limits(), **connected_features())
    too_big = limit_errors()

    for line in sys.stdin:
        path = line.strip()
        if not path:
            continue

        if not is_web(path) and os.path.splitext(path)[1].lower() in AUDIO:
            emit({"path": path, "ok": False, "error": NO_TRANSCRIPTION, "final": True, "skipped": True})
            continue

        if is_web(path) and setting("WEB") != "1":
            emit({"path": path, "ok": False, "final": True,
                  "error": "Converting web pages is off. You can turn it on in Options."})
            continue

        try:
            if is_web(path):
                with online():
                    markdown = converter.convert_uri(path).text_content
            else:
                markdown = convert(converter, path)
            emit({"path": path, "ok": True, "markdown": markdown})
        except too_big as exc:
            emit({"path": path, "ok": False, "final": True,
                  "error": f"This file is too large for MarkItDown to convert: {one_line(exc)}."})
        except Exception as exc:  # noqa: BLE001 - one bad document must not end the batch
            # MarkItDown wraps what a converter raised in its own exception, so look at the text.
            # "final" tells MdPipe the message is already written for the user, not an engine error,
            # and "skipped" that it was left out on purpose.
            if "AudioNotTranscribed" in str(exc):
                emit({"path": path, "ok": False, "error": NO_TRANSCRIPTION, "final": True, "skipped": True})
            elif (message := service_trouble(exc)) is not None:
                emit({"path": path, "ok": False, "error": message, "final": True})
            else:
                emit({"path": path, "ok": False, "error": one_line(exc)})

    return 0


if __name__ == "__main__":
    sys.exit(main())
