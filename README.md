# KillerTools

KillerTools is the open-source .NET 10 engine behind the utilities on [killertools.net](https://killertools.net). [KillerMCP](https://github.com/SteveTheKiller/KillerMCP) runs the same engine on Windows and Linux.

## Features

- Every utility from the website, in one native library
- Works on its own, without MCP, a desktop interface, or Windows APIs
- Results checked against the website's own code
- Finds vulnerabilities in the National Vulnerability Database and GitHub's security advisories
- Reads QR codes in the browser through WebAssembly
- Reads Wi-Fi details from QR codes
- Keeps your images in your browser, with no network requests
- Checks links from QR codes and scanned text without opening them
- Flags hidden destinations, disguised downloads, and suspicious addresses
- Blocks links that contain invisible characters

## Build

To build KillerTools or help out, start with [CONTRIBUTING.md](CONTRIBUTING.md). [Architecture](docs/ARCHITECTURE.md) explains how the engine fits together with the website and KillerMCP.

## License

KillerTools is licensed under the [MPL 2.0](LICENSE). Embedded third-party materials and dependencies keep their own licenses, listed in the [third-party notices](THIRD-PARTY-NOTICES.md). Earlier distributions keep the terms they came with.
