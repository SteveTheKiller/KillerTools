# KillerTools

The .NET 10 engine behind the [killertools.net](https://killertools.net) utilities, for Windows and Linux.

[Website](https://killertools.net) · [Changelog](CHANGELOG.md) · [Architecture](docs/ARCHITECTURE.md) · [Contributing](CONTRIBUTING.md)

## What it does

- Covers every utility on the website
- Runs without MCP, a desktop interface, or Windows APIs
- Powers [KillerMCP](https://github.com/SteveTheKiller/KillerMCP)
- Reads QR codes in the browser, compiled to WebAssembly
- Checks links from QR codes for warning signs without opening them

## Build and check

This builds the engine and compares its results with the website's own code. It needs `killer-tools-site`.

```powershell
pwsh -NoProfile -File scripts\Test-All.ps1
```

This builds the browser QR reader and checks it. It needs the .NET 10 WebAssembly SDK and Node.js.

```powershell
powershell -NoProfile -File scripts\Build-QrBrowser.ps1 -ScratchRoot C:\scratch\qr-browser -Checks
```

To export the reader for the website, use `-Destination <folder>` instead of `-Checks`.

## License

[MPL 2.0](LICENSE). Included third-party material keeps its own licenses, listed in [Third-party notices](THIRD-PARTY-NOTICES.md).
