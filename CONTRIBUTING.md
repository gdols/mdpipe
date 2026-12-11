# Contributing

Thanks for stopping by! MdPipe is a small personal project, but contributions are very welcome.

## Found a bug?

Open an [issue](https://github.com/gdols/MdPipe/issues) and tell me what happened. The most useful things
you can include: what you did, what you expected, what you got instead, and, if it's about a conversion,
what kind of file it was. If the app showed an error window, paste its text.

## Want to add or change something?

For small fixes, just send a pull request. For anything bigger, please open an issue first so we can talk
it over before you spend time on it.

A few notes to make it smooth:

- The solution needs the [.NET 10 SDK](https://dotnet.microsoft.com/download). `dotnet test` should stay green.
- A few tests drive a real worker process, so they need Python on PATH. Any version does: the scripts
  they run import nothing, and the point is that the pipe and the encoding are the real ones rather
  than a stand-in. Without it those tests fail with a message saying so.
- The desktop app (WPF) and the CLI share the same engine (`MdPipe.Core` + `MdPipe.Infrastructure`).
  New logic belongs in the engine, not the front-ends.
- MdPipe never touches the system Python or anything outside its own folder. Please keep it that way.
- Keep UI text friendly and plain; it's aimed at people who don't know what a terminal is.
- Nothing that touches the disk should run on the interface thread. Walking a folder there used to
  freeze the window for seconds at a time, so anything that might be slow goes through `Task.Run`
  with a `CancellationToken` and something to show for the wait.

### Adding or changing text in the app

The interface comes in thirteen languages, the one closest to Windows unless the user picks
another, so a label lives in fourteen files and all of them have to agree:

| | |
|---|---|
| `src/MdPipe.Wpf/Resources/Strings.resx` | English, the neutral fallback |
| `src/MdPipe.Wpf/Resources/Strings.<code>.resx` | one per language: `es`, `ca`, `gl`, `eu`, `fr`, `de`, `it`, `pt-BR`, `nl`, `pl`, `ja`, `zh-Hans` |
| `src/MdPipe.Wpf/Resources/Strings.cs` | the accessor XAML and the view model use |

`Strings.cs` is written by hand and committed on purpose: WPF compiles XAML through a temporary
project that cannot see sources generated during the build, so generating it breaks the build
in a confusing way. Miss an entry and nothing fails, the window just shows the key name where
the text should be, which is why `StringsTests` checks them all against each other. XAML reads
them as `{res:Str TheKey}`.

### The sample documents

`tests/fixtures/` holds a small PDF, DOCX and XLSX that the weekly MarkItDown check converts
with an old version and a new one to see whether the output moved. They are generated rather
than collected, so if you ever need to rebuild them:

```bash
python tests/fixtures/make_fixtures.py
```

### The real engine

`dotnet test` talks to a fake worker. `tests/engine/run.ps1` runs the real `worker.py` on a real
MarkItDown, in the same embedded Python the app downloads, once for the version the manifest pins
and once for the one before it, with every network call blocked: the README says converting needs
no internet, and this is what keeps that true. The Markdown has to match `tests/engine/expected` exactly. CI runs
it on every pull request; run it yourself whenever you touch `worker.py` or the manifest:

```powershell
./tests/engine/run.ps1
```

If the output changes on purpose, `./tests/engine/run.ps1 -Update` rewrites the expected files.
Look at the diff before committing them.

What gets installed lives in one place, `src/MdPipe.Infrastructure/Python/packages.json`: the
private install, and what each connected option downloads when it is turned on. The app, these
tests (through `tests/engine/new-engine.ps1`) and the engine pack the release builds all read it.
The connected options are checked against a fake web page and a fake OpenAI-style service on
`127.0.0.1`, so the tests never need the internet.

### The changelog

The What's new window shows `CHANGELOG.md`, or `CHANGELOG.es.md` on a Windows in Spanish. Every
release goes in both, under a `## version - date` heading, and the tests fail if the newest entry
is not the version being built or the two files don't list the same releases.

## Not sure?

Open an issue and ask.
