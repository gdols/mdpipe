"""Runs MdPipe's real worker against a real MarkItDown, the way the app does.

    python tests/engine/check_engine.py            (with the Python that has MarkItDown)
    python tests/engine/check_engine.py --update   (rewrite the expected files)

The unit tests drive a fake worker, so none of them would notice a new MarkItDown changing what
comes out, or refusing a file it used to read. This does: every document goes through worker.py
over stdin and stdout, and the Markdown has to match tests/engine/expected byte for byte. Use
--update only when a change is on purpose, and look at the diff before committing it.

run.ps1 builds the same embedded Python the app downloads, once per MarkItDown version that
clients can have, and runs this with each.
"""

import json
import os
import shutil
import subprocess
import sys
import tempfile
import wave
import zipfile
import zlib
import struct
from pathlib import Path

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
EXPECTED = HERE / "expected"
FIXTURES = ROOT / "tests" / "fixtures"
WORKER_DIR = ROOT / "src" / "MdPipe.Infrastructure" / "MarkItDown"

sys.dont_write_bytecode = True   # no __pycache__ next to the worker in the source tree
sys.path.insert(0, str(WORKER_DIR))
import worker  # noqa: E402

failures = []

# Runs the worker with every network call refused and reported on stderr, so the whole check also
# proves that converting needs no internet. MdPipe says so in its README; this keeps it true.
OFFLINE = """
import runpy, sys

def refuse(event, args):
    if event in ("socket.connect", "socket.getaddrinfo", "socket.gethostbyname", "http.client.connect"):
        print("NETWORK", event, file=sys.stderr, flush=True)
        raise OSError("no network in this test")

sys.addaudithook(refuse)
worker = sys.argv[1]
sys.argv = [worker]
runpy.run_path(worker, run_name="__main__")
"""


def check(name, ok, detail=""):
    print(f"{'ok  ' if ok else 'FAIL'}  {name}{'' if ok else '  ' + detail}")
    if not ok:
        failures.append(name)


def write_long_pdf(path, pages):
    """A text PDF of many pages, built by hand like tests/fixtures/sample.pdf."""
    def escape(text):
        return text.encode("cp1252").replace(b"\\", b"\\\\").replace(b"(", b"\\(").replace(b")", b"\\)")

    page_ids = [5 + 2 * i for i in range(pages)]
    objects = {
        1: b"<< /Type /Catalog /Pages 2 0 R >>",
        2: b"<< /Type /Pages /Kids [" + b" ".join(b"%d 0 R" % i for i in page_ids) + b"] /Count %d >>" % pages,
        3: b"<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding >>",
    }
    for n, page_id in enumerate(page_ids, start=1):
        lines = [f"Capítulo {n}", "El informe muestra que las ventas crecieron en todas las regiones.",
                 f"Página {n} de {pages}, con acentos: canción, niño, pingüino."]
        content = b"BT\n/F1 12 Tf\n72 720 Td\n16 TL\n"
        for line in lines:
            content += b"(" + escape(line) + b") Tj\nT*\n"
        content += b"ET"
        objects[page_id] = (b"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] "
                            b"/Resources << /Font << /F1 3 0 R >> >> /Contents %d 0 R >>" % (page_id + 1))
        objects[page_id + 1] = b"<< /Length %d >>\nstream\n" % len(content) + content + b"\nendstream"

    out = bytearray(b"%PDF-1.4\n")
    offsets = {}
    for number in sorted(objects):
        offsets[number] = len(out)
        out += b"%d 0 obj\n" % number + objects[number] + b"\nendobj\n"
    start = len(out)
    size = max(objects) + 1
    out += b"xref\n0 %d\n0000000000 65535 f \n" % size
    for number in range(1, size):
        out += b"%010d 00000 n \n" % offsets[number] if number in offsets else b"0000000000 65535 f \n"
    out += b"trailer\n<< /Size %d /Root 1 0 R >>\nstartxref\n%d\n%%%%EOF\n" % (size, start)
    path.write_bytes(bytes(out))


def write_png(path):
    """A small white image: MarkItDown finds no text in it, which MdPipe has to report."""
    width = height = 8
    raw = b"".join(b"\x00" + b"\xff\xff\xff" * width for _ in range(height))

    def chunk(kind, data):
        return struct.pack(">I", len(data)) + kind + data + struct.pack(">I", zlib.crc32(kind + data))

    path.write_bytes(b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", width, height, 8, 2, 0, 0, 0))
                     + chunk(b"IDAT", zlib.compress(raw)) + chunk(b"IEND", b""))


def write_wav(path):
    with wave.open(str(path), "wb") as audio:
        audio.setnchannels(1)
        audio.setsampwidth(2)
        audio.setframerate(8000)
        audio.writeframes(b"\x00\x00" * 8000)


def write_numbers_xlsx(path):
    import openpyxl

    book = openpyxl.Workbook()
    sheet = book.active
    sheet.title = "Facturas"
    sheet.append(["Concepto", "Importe", "Cantidad", "Código"])
    sheet.append(["Factura", 1234567.89, 3, 12345678901234])
    sheet.append(["IVA", 0.21, 1250000, 987654321])
    sheet.append(["Muy pequeño", -0.000012345, 2.5, 100])
    book.save(path)


def write_photo_docx(path, megabytes):
    """sample.docx padded with stored random 'photos', past MarkItDown 0.1.10's default 128 MB."""
    with zipfile.ZipFile(FIXTURES / "sample.docx") as source, zipfile.ZipFile(path, "w") as target:
        for item in source.infolist():
            target.writestr(item, source.read(item.filename))
        for i in range(megabytes // 5):
            target.writestr(f"word/media/photo{i + 1}.jpeg", os.urandom(5 * 1024 * 1024))


class Worker:
    def __init__(self, stderr):
        env = dict(os.environ, PYTHONIOENCODING="utf-8")
        self.process = subprocess.Popen(
            [sys.executable, "-c", OFFLINE, str(WORKER_DIR / "worker.py")], stdin=subprocess.PIPE,
            stdout=subprocess.PIPE, stderr=stderr, env=env, text=True, encoding="utf-8")

    def convert(self, path):
        """The answer for one file, and the progress messages that came before it."""
        self.process.stdin.write(str(path) + "\n")
        self.process.stdin.flush()
        progress = []
        while True:
            line = self.process.stdout.readline()
            if not line:
                raise RuntimeError(f"the worker died on {path}")
            reply = json.loads(line)
            if "progress" not in reply:
                return reply, progress
            progress.append(reply["progress"])

    def close(self):
        self.process.stdin.close()
        self.process.wait(timeout=60)


def same_as_expected(name, markdown, update):
    expected = EXPECTED / f"{name}.md"
    if update:
        EXPECTED.mkdir(exist_ok=True)
        expected.write_text(markdown, encoding="utf-8", newline="")
        return True, ""
    if not expected.exists():
        return False, f"no {expected.relative_to(ROOT)}, run with --update"
    want = expected.read_text(encoding="utf-8", newline="")
    return markdown == want, f"differs from {expected.relative_to(ROOT)}"


def main():
    update = "--update" in sys.argv
    from importlib.metadata import version
    print(f"MarkItDown {version('markitdown')} on Python {sys.version.split()[0]}\n")

    work = Path(tempfile.mkdtemp(prefix="mdpipe-engine-"))
    # Accents in the folder: a path like this broke every conversion until 0.8.0.
    docs = work / "Año 2026 Muñoz"
    docs.mkdir()
    try:
        for name in ("sample.pdf", "sample.docx", "sample.xlsx"):
            shutil.copy(FIXTURES / name, docs / name)
        (docs / "acentos.html").write_text(
            "<html><head><meta charset='utf-8'></head><body><h1>Canción del niño</h1>"
            "<p>Un párrafo con <b>negrita</b> y una <a href='https://gdols.dev'>web</a>.</p>"
            "<ul><li>Uno</li><li>Dos</li></ul></body></html>", encoding="utf-8")
        (docs / "datos.csv").write_text("Región,Ventas\nNorte,120\nSur,95\n", encoding="utf-8")
        # How Excel in Spanish saves a CSV: semicolons, decimal commas, Windows-1252.
        (docs / "punto-y-coma.csv").write_text(
            "Nombre;Ciudad;Importe\nJosé Muñoz;Cádiz;1.234,56\nÁngela Núñez;León;0,21\n", encoding="cp1252")
        (docs / "comas-con-punto-y-coma.csv").write_text(
            'Nombre,Nota,Importe\nJosé,"uno; dos",3\nÁngela,tres,4\n', encoding="utf-8")
        (docs / "notas-ansi.txt").write_text("Reunión con el señor Muñoz: añadir el año.\n", encoding="cp1252")
        write_numbers_xlsx(docs / "numeros.xlsx")
        with zipfile.ZipFile(docs / "paquete.zip", "w") as archive:
            archive.write(FIXTURES / "sample.docx", "sample.docx")
            archive.write(FIXTURES / "sample.pdf", "sample.pdf")
        # Cut short, like a download that didn't finish.
        (docs / "roto.docx").write_bytes((FIXTURES / "sample.docx").read_bytes()[:300])
        write_wav(docs / "silencio.wav")
        write_png(docs / "blanco.png")
        pages = worker.PDF_PIECE_PAGES * 2 + 50
        write_long_pdf(docs / "libro.pdf", pages)
        write_photo_docx(docs / "fotos.docx", 150)

        network = work / "network.log"
        log = open(network, "w", encoding="utf-8")
        w = Worker(log)
        try:
            # Compared with the committed Markdown. The zip is left out of this list: its first
            # line holds the temporary path it was read from.
            for name in ("sample.pdf", "sample.docx", "sample.xlsx", "acentos.html", "datos.csv",
                         "punto-y-coma.csv", "comas-con-punto-y-coma.csv", "notas-ansi.txt", "numeros.xlsx"):
                reply, _ = w.convert(docs / name)
                ok, detail = same_as_expected(name, reply.get("markdown", ""), update) if reply["ok"] else (False, reply.get("error"))
                check(name, ok, detail)

            reply, _ = w.convert(docs / "paquete.zip")
            check("paquete.zip", reply["ok"] and "MdPipe fixture" in reply["markdown"]
                  and reply["markdown"].count("Un párrafo con acentos") == 2, str(reply.get("error")))

            # A broken file is reported and the worker carries on with the next one.
            reply, _ = w.convert(docs / "roto.docx")
            check("roto.docx is reported", not reply["ok"] and reply.get("error"), str(reply))
            reply, _ = w.convert(docs / "sample.docx")
            check("the worker carries on after it", reply["ok"], str(reply.get("error")))

            reply, _ = w.convert(docs / "silencio.wav")
            check("silencio.wav is skipped", not reply["ok"] and reply.get("final") is True
                  and reply.get("skipped") is True and reply.get("error") == worker.NO_TRANSCRIPTION, str(reply))

            reply, _ = w.convert(docs / "blanco.png")
            check("blanco.png has no text", reply["ok"] and not reply["markdown"].strip(), str(reply))

            reply, progress = w.convert(docs / "libro.pdf")
            done = [p["done"] for p in progress]
            check(f"libro.pdf ({pages} pages) reports progress", done == [0, worker.PDF_PIECE_PAGES, worker.PDF_PIECE_PAGES * 2]
                  and all(p["total"] == pages for p in progress), str(progress))
            from markitdown import MarkItDown
            whole = MarkItDown(**worker.limits()).convert(str(docs / "libro.pdf")).text_content
            check("libro.pdf in pieces is identical to converting it whole", reply["ok"] and reply["markdown"] == whole,
                  str(reply.get("error")) if not reply["ok"] else f"{len(reply['markdown'])} vs {len(whole)} characters")

            reply, _ = w.convert(docs / "fotos.docx")
            alone, _ = w.convert(docs / "sample.docx")
            check("fotos.docx (150 MB) converts like the document without its photos",
                  reply["ok"] and reply["markdown"] == alone["markdown"], str(reply.get("error")))
        finally:
            w.close()
            log.close()

        attempts = [line for line in network.read_text(encoding="utf-8").splitlines() if line.startswith("NETWORK")]
        check("no network used by any of it", not attempts, ", ".join(sorted(set(attempts))))

        formats = subprocess.run([sys.executable, str(WORKER_DIR / "worker.py"), "--formats"],
                                 capture_output=True, text=True, encoding="utf-8").stdout
        extensions = "\n".join(json.loads(formats)["extensions"]) + "\n"
        check("--formats", *same_as_expected("formats", extensions, update))
    finally:
        shutil.rmtree(work, ignore_errors=True)

    print()
    if failures:
        print(f"{len(failures)} failed: {', '.join(failures)}")
        return 1
    print("Expected files rewritten." if update else "All good.")
    return 0


if __name__ == "__main__":
    sys.exit(main())
