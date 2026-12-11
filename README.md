<p align="center">
  <img src="assets/banner.png" alt="MdPipe, convert your documents to Markdown, private and offline" width="820">
</p>

# MdPipe

<p align="center">
  <a href="https://github.com/gdols/MdPipe/releases/latest"><img src="https://img.shields.io/github/v/release/gdols/MdPipe?color=2563EB&label=latest" alt="Latest release"></a>
  <a href="https://github.com/gdols/MdPipe/releases"><img src="https://img.shields.io/github/downloads/gdols/MdPipe/total?color=16A34A&label=downloads" alt="Downloads"></a>
  <a href="LICENSE"><img src="https://img.shields.io/badge/license-MIT-blue" alt="MIT license"></a>
  <img src="https://img.shields.io/badge/Windows%2010%2F11-64--bit-0078D4?logo=windows&logoColor=white" alt="Windows 10/11">
  <a href="#private-or-connected-your-choice"><img src="https://img.shields.io/badge/private-by%20default-16A34A" alt="Private by default"></a>
</p>

If you have documents you want to put into ChatGPT, Obsidian, or anything else
that reads Markdown, MdPipe converts them for you. PDF, Word, Excel, PowerPoint,
HTML, Outlook mail and more, a whole folder at a time.

**It is one file and you double-click it.** No installer, no Python, no .NET,
nothing to configure. Conversion runs through Microsoft's
[MarkItDown](https://github.com/microsoft/markitdown), which MdPipe downloads
into a folder of its own and keeps to a version it was tested with. There is a
CLI in here too, for anyone who wants one.

**Private by default, and that is enforced.** The converter runs with no network at
all, so your documents stay on your computer, and the tests check it on every
change. After the first launch it works without internet, and the label at the top
of the window always tells you whether anything is switched on.

<p align="center">
  <img src="assets/screenshots/app-main.png" alt="MdPipe after converting a PDF, a Word document and an Excel file, with the Private label at the top" width="620">
</p>

## Download

<p align="center">
  <a href="https://github.com/gdols/MdPipe/releases/latest/download/MdPipe.exe">
    <img src="https://img.shields.io/badge/%E2%AC%87%20Download%20MdPipe.exe-free%20%C2%B7%20~63%20MB%20%C2%B7%20Windows-2563EB?style=for-the-badge&logo=windows&logoColor=white" alt="Download MdPipe.exe for Windows">
  </a>
  <br>
  <sub><b>One file. No installer. No .NET or Python required.</b></sub>
</p>

It is a portable, self-contained Windows 10/11 x64 executable. The first launch
downloads a private Python environment and MarkItDown into `%APPDATA%\mdpipe`;
later conversions work offline. Because the executable is not code-signed yet,
Windows SmartScreen may ask you to confirm that you want to run it.

When a newer version comes out, MdPipe says so and offers to fetch it: it
downloads the new one, checks it is the right file and restarts into it. It asks
first, every time, and where it cannot write to its own folder, on a memory stick
or under Program Files, it opens the download page instead.

There are other ways to run MarkItDown, and most of them start with installing
Python. I wanted one I could hand to someone who has never opened a terminal and
is not about to start.

## Works without internet

Once the first launch has set things up, MdPipe converts with the network cable
pulled out. It is private unless you say otherwise, and that is enforced, not
just promised: the converter runs with every connection refused at the socket,
so nothing can leave your computer, not even by mistake. A new install doesn't
even include the parts of MarkItDown that talk to online services.

The engine tests check it on every change: they run MdPipe's converter over PDF,
Word, Excel, PowerPoint, CSV, HTML, ZIP and more with the network blocked, and
fail if it tries to connect even once.

A connection is needed for three things, and nothing else:

- the first launch, to download Python and MarkItDown (about 90 MB);
- a quick check at start-up for a newer MdPipe, skipped without a word when you
  are offline, and switched off for good with one tick in Options;
- an update, when you accept one.

**No internet at all?** Each release comes with `MdPipe-engine-<version>.zip`,
about 95 MB. [Download it](https://github.com/gdols/MdPipe/releases/latest/download/MdPipe-engine-0.1.10.zip)
on another computer, put it next to `MdPipe.exe`, and the first launch sets up from
it without downloading anything. Bring its [`.sha256`](https://github.com/gdols/MdPipe/releases/latest/download/MdPipe-engine-0.1.10.zip.sha256)
along too and MdPipe checks the pack against it before using it.

## Private or connected, your choice

Some things can't be done without a connection, so the Options window can turn
them on, one at a time. Each one says what leaves your computer and where, the
main window always shows what is on, and choosing *Private* turns everything off
in one click.

<p align="center">
  <img src="assets/screenshots/app-main.png" alt="MdPipe in Private mode, with the green Private label" width="400">
  <img src="assets/screenshots/app-connected.png" alt="MdPipe in Connected mode, with the amber label listing web pages and images with Ollama, and a box to paste a web address" width="400">
</p>
<p align="center"><sub>On the left, <b>Private</b>, the default. On the right, <b>Connected</b> with web pages and Ollama turned on: the label says what is on, and a box for web addresses appears.</sub></p>

<p align="center">
  <img src="assets/screenshots/app-options.png" alt="The Options window, with Private and Connected, web pages, and reading images with Ollama, OpenAI or Azure" width="440">
</p>

| Option | What leaves your computer |
|---|---|
| Convert web pages and YouTube videos | Nothing of yours: MdPipe downloads the page you paste |
| Read images and scanned PDFs with Ollama | Nothing: Ollama runs on your own computer (tested with `qwen2.5vl:3b`) |
| Read images and scanned PDFs with OpenAI or a compatible service | The images, sent to that service with your key |
| Read documents with Azure Document Intelligence | The whole document, sent to your Azure |

What an option needs is downloaded when you turn it on, not before. API keys are
saved encrypted for your Windows account. Audio is not offered: MarkItDown
transcribes audio by uploading it to Google, so MdPipe doesn't.

## What it can convert

| | |
|---|---|
| **Documents** | `.pdf` `.docx` `.pptx` `.epub` |
| **Spreadsheets** | `.xlsx` `.xls` `.csv` |
| **Web and data** | `.html` `.htm` `.xml` `.rss` `.atom` `.json` `.jsonl` `.ipynb` |
| **Text** | `.txt` `.text` `.markdown` `.md` |
| **Other** | `.msg` (Outlook mail) `.zip` (converts what is inside) |

That list is not written by hand. MdPipe asks the MarkItDown installed on your machine what
its converters accept, so the app always tells you the truth about your own computer rather
than repeating someone else's documentation. The same list is a click away in the app:

<p align="center">
  <img src="assets/screenshots/app-formats.png" alt="The formats window listing what the installed engine can read" width="480">
</p>

A few details worth knowing:

- **Naming a file directly converts it whatever its extension.** The list above only decides
  what gets picked up when you drop a whole folder. If you have files with a wrong or missing
  extension, tick *Try every file* (or pass `--all-files`) and the engine will decide by what
  is inside them.
- **Images and audio are left out, unless you say otherwise.** MarkItDown has no text
  recognition (OCR) of its own, so an image or a scanned PDF comes out empty, and MdPipe says so
  instead of writing an empty file. Turn on *Read images* in Options and they are read, with
  Ollama on your own computer or a service of your choice. Audio MarkItDown would transcribe by
  uploading it to Google, so MdPipe skips it.
- **CSV files from Excel in Spanish work**, semicolons and all, and numbers from spreadsheets
  keep every digit instead of turning into `1.234568e+06`.
- **Nothing is overwritten without asking.** If a `.md` with the same name is already there,
  MdPipe asks whether to replace it or keep both. Two documents called `report` in the same
  batch become `report.pdf.md` and `report.docx.md`, so you can tell which is which.
- **Markdown files are skipped when scanning a folder**, on purpose: the output would land on
  top of the input and rewrite your own notes.
- Word and PowerPoint files from the 1990s (`.doc`, `.ppt`) have no converter anywhere in this
  chain. MdPipe says so and tells you to save them as `.docx` or `.pptx` first.

## The app speaks your language

Thirteen of them: English, Spanish, Catalan, Galician, Basque, French, German, Italian,
Brazilian Portuguese, Dutch, Polish, Japanese and Simplified Chinese. MdPipe starts in the one
closest to your Windows, and the list at the bottom of the window, each language with its flag
and named in itself, switches to any other on the spot. It remembers your choice.

<p align="center">
  <img src="assets/screenshots/app-languages.png" alt="The language list at the bottom of the window, thirteen languages with their flags" width="560">
</p>

## What it does

- Converts several files in one batch using drag and drop. Folders work too,
  subfolders included, and a whole batch shares one engine process instead of
  starting a new one per file.
- Stays usable while it looks through a folder, however large, telling you how
  many files it has found and letting you stop without losing them.
- Opens files dropped straight onto the executable, or sent to it with
  "Open with".
- Saves the Markdown beside the original or in a chosen folder, and remembers
  your choice for next time.
- Shows real download progress during the first-run setup, and conversions can
  be cancelled midway.
- Runs locally without uploading documents or collecting telemetry.
- Includes a CLI for scripts and automation.
- Installs the exact MarkItDown its own release was tested against, so the engine
  never changes without you installing a new MdPipe.
- Updates itself when a newer version is out, after asking, and never otherwise.

## CLI

The repository also includes a CLI for scripts and local use. Run it from source
with the .NET 10 SDK:

```bash
dotnet run --project src/MdPipe.Cli -- convert report.pdf
dotnet run --project src/MdPipe.Cli -- convert report.pdf -o report.md
dotnet run --project src/MdPipe.Cli -- status
```

It takes several inputs at once: files, folders or patterns. With one file and no
`--output` the Markdown goes to stdout; otherwise `--output` is the folder to fill,
and without it each file is saved next to its original.

```bash
mdpipe convert a.pdf b.docx                 # several files
mdpipe convert .\docs --recursive           # a folder, subfolders included
mdpipe convert *.pdf --output .\markdown    # a pattern, all into one folder
mdpipe convert .\docs --all-files           # try everything, not just known formats
mdpipe formats                              # what this machine's engine can read
```

A file that fails does not stop the rest; you get a summary at the end and a
non-zero exit code if anything failed, which is what a script wants.

## How it works

The WPF application and CLI share the same conversion and setup code. MdPipe
creates its environment under AppData and does not modify the system Python or
`PATH`.

Each release of MdPipe is an application and a MarkItDown version that were tested
together, and the executable carries the record of which one it wants. Nothing
changes the engine underneath you: a new MarkItDown arrives when a new MdPipe
does, and not before. There is a
[longer explanation](docs/version-control.md) of how that is arranged.

Setup also passes the Windows proxy to pip and keeps its output visible when a
firewall, proxy or SSL inspection blocks the download.

There is a longer write-up with code samples on
[gdols.dev](https://gdols.dev/blog/como-hice-mdpipe/).

## Build from source

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download):

```bash
git clone https://github.com/gdols/MdPipe.git
cd MdPipe

dotnet run --project src/MdPipe.Wpf
dotnet test
```

To build the portable executable:

```bash
dotnet publish src/MdPipe.Wpf -c Release -r win-x64 --self-contained -p:PublishSingleFile=true
```

## Limitations

- Official releases currently target Windows x64 only.
- The first launch needs internet access to download Python and MarkItDown, or the engine pack
  from the release page next to the executable.
- The executable is not code-signed, so new releases can trigger SmartScreen.
- Conversion quality depends on the source format and MarkItDown.

## Privacy

MdPipe has no telemetry and no accounts. Your documents are converted on your
own computer and never leave it, unless you turn on one of the connected options
described above, each of which says what it sends and where. The log in
`%APPDATA%\mdpipe` stays there too, unless you decide to send it to me.

Apart from those options, it only goes online to download things:

- Each time the app or the CLI starts, it fetches a small file from this
  repository on GitHub to see whether there is a newer MdPipe.
- The first time it runs, and again when a new MdPipe needs a different
  MarkItDown, it downloads Python from python.org, pip from bootstrap.pypa.io,
  and MarkItDown and its dependencies from PyPI.
- When you accept an update, it downloads the new `MdPipe.exe` from the
  releases page here.

Those sites see the request like any other download, and their own policies
apply: [GitHub](https://docs.github.com/en/site-policy/privacy-policies/github-general-privacy-statement),
[python.org](https://policies.python.org/python.org/Privacy-Notice/) and
[PyPI](https://policies.python.org/pypi.org/Privacy-Notice/).

## License

MdPipe is available under the MIT license. It is an independent project and is
not affiliated with Microsoft. MarkItDown is fetched from PyPI at runtime, or
installed from the optional engine pack; see [NOTICE.md](NOTICE.md).

Bug reports and small pull requests are welcome. See
[CONTRIBUTING.md](CONTRIBUTING.md) and [SECURITY.md](SECURITY.md).

