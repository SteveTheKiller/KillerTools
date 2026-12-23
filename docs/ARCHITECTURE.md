# Architecture

## Product boundaries

`KillerTools.Engine` is a cross-platform .NET 10 library. It contains utility behavior and has no dependency on MCP, KillerUI, or operating system APIs.

The native KillerMCP host references the engine and adds protocol handling, app discovery, app adapters, update notifications, and client registration. The QR reader on killertools.net runs the engine's QR code in the browser as WebAssembly.

## Windows installation

The KillerMCP installer uses the KillerPDF bootstrap pattern. A .NET Framework 4.8 launcher opens without .NET 10, detects `Microsoft.NETCore.App` 10, shows prerequisite status, and directs the user to Microsoft's official runtime download when needed. Silent installation rejects a missing runtime before extraction. The WinGet manifest declares the .NET 10 Desktop Runtime as a dependency.

The current Windows, Linux, and macOS packages are framework dependent and require the matching .NET 10 runtime. A future self-contained package would not change the engine API.
