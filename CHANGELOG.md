# Changelog

What changed in each release, in plain terms. MdPipe shows this file in its What's new window,
and [CHANGELOG.es.md](CHANGELOG.es.md) on a Windows in Spanish, so every entry goes in both, under
a `## version - date` heading. The one-line summary that MdPipe shows when a newer version exists
comes from `app.notes` in [the manifest](manifest/markitdown-compat.json), so it is worth writing
that line here first and copying it across.

## 1.0.0 - 2026-12-04

- **Private or connected, your choice.** MdPipe is private unless you say otherwise, and now that
  is enforced: the converter has no network at all, refused at the socket, so not a byte of your
  documents can leave even by mistake. A new Options window can turn on, one at a time, the things
  that need a connection: converting web pages and YouTube videos, and reading images and scanned
  PDFs with Ollama on your own computer, with OpenAI or a service like it, or with Azure. Each one
  says what leaves your computer and where, the main window always shows what is on, and Private
  turns it all off in one click. Keys are saved encrypted, for your Windows account only.
- **Set up with no internet.** Each release now comes with an engine pack, about 95 MB. Put it next
  to MdPipe.exe and the first launch sets up from it instead of downloading anything. With its
  `.sha256` beside it, a pack that doesn't match is turned down.
- **A setup cut short no longer breaks MdPipe.** If MdPipe was closed, or the computer turned off,
  while it was setting up its engine, it could be left with a Python that couldn't start, and every
  launch got stuck behind a Windows error about a missing DLL. The engine is now built to one side
  and only put in place once it works, the Python processes MdPipe starts end when it ends, and a
  Python that can't start is noticed in seconds and set up again.
- **A smaller first download**, about a third less: the parts of MarkItDown that talk to online
  services are only downloaded if you turn one of them on. And an option to never look for
  updates, so MdPipe doesn't connect on its own at all.
- **Long PDFs are converted in parts.** A book of several hundred pages now goes 100 pages at a
  time and is joined back into a single `.md`, and the list shows how far it has got ("400 of 800
  pages"). A PDF that took more than five minutes used to fail with a timeout; now the limit
  counts per part. On the test books the result is identical to converting them whole.
- **MarkItDown 0.1.10.** It brings size limits meant for servers that take files from strangers,
  and with them a 400-page PDF or a Word file full of photos would no longer convert. MdPipe
  raises those limits, since the files are yours, and keeps the protection against zip bombs.
  Everything else comes out exactly as with 0.1.9. The first launch after updating reinstalls
  the engine once.
- **CSV files from Excel in Spanish come out as tables.** Excel there separates columns with
  semicolons, MarkItDown only knew commas, and each row ended up in a single cell. MdPipe now
  works out the separator. Older text files that aren't UTF-8 keep their accents too: on a short
  file José Muñoz could come out as José Muńoz.
- **Numbers from Excel keep every digit.** 1234567.89 came out as 1.234568e+06, cents gone, and
  3 as 3.000000e+00.
- **Audio shows as Skipped, in grey.** MdPipe doesn't send audio to Google to transcribe it, and
  a file left out on purpose is not an error. The reason is there when you point at it, and it is
  no longer offered for converting again.
- **Thirteen languages, your choice.** English, Spanish, Catalan, Galician, Basque, French,
  German, Italian, Brazilian Portuguese, Dutch, Polish, Japanese and Simplified Chinese, in a list
  at the bottom of the window, each with its flag and named in itself. MdPipe starts in the one
  closest to Windows and remembers the one you pick. It used to be Spanish or English only.
- **What's new.** A link at the bottom of the window lists every version, its date and what it
  changed. After an update it shows a dot until you open it.
- **Security fixes from the latest .NET updates.** The exe carries its own copy of .NET, so
  Microsoft's fixes only reach you with a new MdPipe.

## 0.9.1 - 2026-10-23

- **Audio no longer leaves your computer.** MarkItDown transcribes audio by uploading it to
  Google, over plain HTTP, and nothing said so. MdPipe now doesn't transcribe audio at all and
  tells you why if you try.
- **Images and scanned PDFs no longer come out as empty "converted" files.** MarkItDown has no
  text recognition, so they gave back nothing and MdPipe wrote that out with a green tick. Now
  it says no text was found, writes nothing, and leaves images and audio out of folder scans.
- **Nothing is overwritten without asking.** If a `.md` with the same name is already there,
  MdPipe asks whether to replace it or keep both. It used to replace it silently, and it could
  be your own notes.
- **Same name, different file:** `report.pdf` and `report.docx` now become `report.pdf.md` and
  `report.docx.md` instead of `report.md` and `report-2.md`.
- **MarkItDown 0.1.9**, which brings an updated certificate list after a security advisory.
- **Python 3.14.9** for the copy MdPipe downloads when you have no Python of your own. The old
  one, 3.12.7, was two years behind on security fixes. It is replaced on the first launch, so
  that one takes a couple of minutes.
- The drop zone works with the keyboard and screen readers, Convert is only offered when there
  is something to convert, a small log file is kept in `%APPDATA%\mdpipe` for when something
  goes wrong, and "1 file(s)" reads like a sentence now.

## 0.9.0 - 2026-09-29

- **MarkItDown 0.1.8.** Around forty small fixes upstream: CSV files with a BOM, strikethrough
  and underlined text in Word, charts in PowerPoint, Outlook messages, equations and more. On
  the test documents the output is identical to 0.1.7. The first launch after updating
  reinstalls the engine once, so it takes a little longer than usual.
- **Python 3.14 works.** MarkItDown 0.1.7 could not be installed on it, so MdPipe used to skip
  it and download its own Python. If 3.14 is what you have, that download is gone now.

## 0.8.0 - 2026-09-16

- **Fixed: any document whose path had an accent in it failed to convert.** Not just the file name,
  the whole path, so a Windows account called Muñoz or a folder called Año 2026 was enough for
  every single file to fail with an error about a codec. MdPipe sent the path to the conversion
  engine in the wrong encoding. It has been like this since the first release.
- **When setup fails, MdPipe now tells you if a newer version is out**, since that newer version
  might be the fix. It used to say nothing on exactly the screen where it mattered most.
- If you have more than one Python installed, MdPipe picks one it can use instead of always the
  newest. Having 3.14 next to 3.12 used to mean downloading a Python you already had.
- Cancelling the first setup no longer leaves pip downloading in the background.
- Opening a link, or restarting after an update, can no longer close the app if Windows refuses.
- In the command line tool, converted text with accents prints correctly, and `convert` no longer
  depends on the online manifest to decide whether your engine is acceptable.

## 0.7.1 - 2026-09-16

- **Fixed: a first run that failed on machines with Python 3.14.** MdPipe accepted any system Python
  from 3.10 upwards and built its environment on it, but MarkItDown's own dependencies do not go
  that high yet, so the install died partway through with a wall of pip output. The bundled Python
  that would have worked was sitting there unused. MdPipe now ignores a system Python it cannot
  install on, and uses its own. Anyone already stuck this way is repaired on the next launch,
  without having to do anything.
- If the install fails anyway on a system Python, MdPipe now retries with the one it brings, which
  covers the next version clash rather than only this one.
- The message when that happens says what actually went wrong. It used to suggest checking the
  proxy, the firewall and the antivirus, which was the wrong place to look entirely.

## 0.7.0 - 2026-09-03

Nothing here changes what MdPipe does. It is the round after shipping a release that would not
open, and it is all about that not happening again.

- **A release that cannot open can no longer be published.** The release now starts the executable
  it just built and waits for its window, before anything is attached to it.
- **The conversion engine is tested.** It had six tests and all six covered a helper that trims a
  string; what a worker dying halfway through a batch does was taken on trust. Twelve tests now
  cover it, driven by a worker that misbehaves on request.
- **The environment manager is tested**, for the first time. It is the file every failure reported
  from other people's machines has come out of.
- **A broken format discovery no longer passes for an empty one.** MarkItDown offers no supported
  way to list what it reads, so MdPipe reaches for an internal detail that any release could
  change. That failure used to be silent and replace a good list with an empty one; now it is
  reported and the list already recorded is kept.
- The window tests catch a binding that does not resolve, not just one that throws.

## 0.6.1 - 2026-08-24

- **Fixes 0.6.0, which would not open.** The window failed to build and the app showed an error
  box instead of starting. One binding in the update bar pointed a two-way binding at a read-only
  property, which WPF refuses at the moment the window is laid out. Nothing else was wrong with
  0.6.0, but nothing else mattered either.
- The windows are now built and laid out in the tests, so a release that cannot open cannot get
  out again.

## 0.6.0 - 2026-08-24

- **MdPipe can update itself, if you say yes.** The notice now offers to do the work: it fetches
  the new version, checks it against the published checksum, replaces itself and restarts. It
  asks first, every time, and where it cannot write to its own folder it opens the release page
  instead of failing halfway.
- **The engine no longer changes on its own.** Each release of MdPipe now installs the exact
  MarkItDown version it was tested with, taken from the executable rather than fetched from the
  repository. A new engine arrives when a new MdPipe does. Setting it up also stopped depending
  on GitHub being reachable.

## 0.5.0 - 2026-08-24

- **Dropping a folder no longer freezes the window.** The scan used to walk the whole tree on
  the interface thread: `Documents` took 4.6 seconds on the machine this was measured on, a
  folder of projects 12.5, and for all of it the window said "Not responding". It now runs in
  the background, shows how many files it has found and can be stopped, keeping whatever it
  had already collected.
- **Files dropped during the first run are no longer thrown away.** The first launch spends
  minutes downloading Python, and anything dropped in the meantime silently vanished.
- **A slow network can no longer break an install that works.** A proxy that accepted the
  connection and then said nothing left MdPipe showing "Setup failed" on machines where the
  engine was installed and perfectly usable, because a timeout is reported differently from a
  failed request and the offline fallback never got its turn.
- **Opening the app is about two and a half times faster.** It was starting three Python
  interpreters on every launch to learn nothing new. Measured end to end: 1199 ms to 442 ms.
- **MdPipe now says when a newer MdPipe exists.** The portable executable had no way of
  finding out, so people stayed on old versions carrying bugs that had already been fixed.
  Nothing downloads or replaces itself; there is a dismissible bar with a link, and a line in
  `mdpipe status`.
- A weekly job now watches PyPI for new MarkItDown releases, converts sample documents with
  the new version and the validated one, and opens an issue with the differences.

## 0.4.0 - 2026-08-21

- Batches are three to eight times faster: one engine process now serves a whole batch instead
  of paying two seconds of start-up per file. Five files went from 13.8 s to 4, twenty from
  about 55 s to 6.5.
- A "What can it convert?" button, listing the formats read from the engine installed on that
  computer rather than from a list written by hand. The hand-written one had already drifted.
- "Try every file" mode, letting the engine decide by content for files with a wrong or missing
  extension.
- The interface follows the Windows display language: Spanish on a Spanish machine, English
  everywhere else.
- Files dropped onto `MdPipe.exe`, or sent to it with "Open with", are picked up. They used to
  do nothing at all.
- A per-file timeout, so one pathological document can no longer hang a conversion forever.

## 0.3.0 - 2026-08-20

- The CLI takes several inputs at once: files, folders and patterns, with `--recursive`.
- A failed file no longer stops the rest, and the exit code tells a script whether everything
  worked.
- Fixed: converting a folder tree into one output folder silently overwrote same-named files,
  so `2025\report.pdf` and `2026\report.pdf` both became `report.md`. This affected the desktop
  app too.

## 0.2.0 - 2026-08-05

- Real progress during the first-run download, and a Cancel button for conversions.
- Whole folders can be dropped on the window, subfolders included.
- The output folder is remembered between sessions.
- Fixed: the system proxy was detected but never passed to the downloader.
- Fixed: reinstalling failed quietly on read-only files.

## 0.1.2 - 2026-07-01

- Fixed: on a machine with a very old Python, MdPipe built on top of it and setup failed with a
  confusing "no matching distribution found". A system Python older than 3.10 is now ignored in
  favour of the bundled one.

## 0.1.1 - 2026-07-01

- Fixed: first-run setup failed behind a corporate proxy, because pip does not pick up the
  Windows proxy on its own.
- Setup failures now say what actually went wrong instead of blaming the connection.

## 0.1.0 - 2026-07-01

First release. Portable Windows executable and a CLI, converting documents to Markdown through
Microsoft MarkItDown, with no installer and no .NET or Python needed.
