# Third-party notices & attribution

## MarkItDown

MdPipe is a wrapper around **[Microsoft MarkItDown](https://github.com/microsoft/markitdown)**,
which performs the actual document-to-Markdown conversion.

- **License:** MIT License, © Microsoft Corporation
- **How MdPipe uses it:** MarkItDown is **not part of the executable**. It is downloaded
  from [PyPI](https://pypi.org/project/markitdown/) at runtime, into an isolated Python
  environment on the user's machine, or installed from the optional engine pack described below.
- MdPipe contains **no source code copied from MarkItDown**.

## Bundled with the executable

The portable `MdPipe.exe` is a self-contained .NET build, so it carries these
components inside it. All of them are under the MIT License, © .NET Foundation
and Contributors / Microsoft Corporation:

- The .NET runtime and WPF (<https://github.com/dotnet/runtime>, <https://github.com/dotnet/wpf>)
- Microsoft.Extensions.Hosting, Http and Logging (<https://github.com/dotnet/runtime>)
- System.Security.Cryptography.ProtectedData, which encrypts saved API keys (<https://github.com/dotnet/runtime>)
- System.CommandLine (<https://github.com/dotnet/command-line-api>)

## Downloaded at runtime, not redistributed

- **Python**: when no suitable Python is installed, MdPipe downloads the official
  embeddable package from <https://www.python.org>, under the
  [PSF License](https://docs.python.org/3/license.html).
- **pip**, from <https://bootstrap.pypa.io>, under the MIT License.
- **MarkItDown and its dependencies**, from PyPI, each under its own license.
- **Only when a connected option is turned on in Options**, what it needs, from PyPI:
  `youtube-transcript-api` (MIT) for web pages and YouTube; `markitdown-ocr` (MIT), `openai`
  (Apache 2.0) and PyMuPDF (AGPL 3.0, a dependency of markitdown-ocr) for reading images; the
  Azure Document Intelligence SDK (MIT) for Azure. None of them is in the executable or in the
  engine pack.

## The engine pack

Each release also publishes `MdPipe-engine-<version>.zip`, an optional download for computers
with no internet. Unlike the executable, it does contain third-party software, unmodified: the
official embeddable Python (PSF License), pip (MIT), and MarkItDown (MIT) with the dependencies of
its PDF, Word, PowerPoint, Excel and Outlook converters. These are under permissive licenses (MIT,
BSD, Apache 2.0, PSF), except certifi, under the Mozilla Public License 2.0, whose source is at
<https://github.com/certifi/python-certifi>. Each package's license is inside the pack, in its
`.dist-info` folder under `Lib/site-packages`.

## Trademark & affiliation disclaimer

MdPipe is an **independent, unofficial** project. It is **not affiliated with,
endorsed by, or sponsored by Microsoft Corporation**.

"MarkItDown" and "Microsoft" are trademarks of Microsoft Corporation. They are used
here **descriptively** (nominative use) only to identify the underlying tool that
MdPipe integrates with. No Microsoft logos or brand assets are used.

Microsoft's trademark guidelines apply to any use of its marks:
<https://www.microsoft.com/en-us/legal/intellectualproperty/trademarks>
