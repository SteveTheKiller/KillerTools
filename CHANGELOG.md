# KillerTools Changelog

## 0.2.1 - Unreleased

### Security

- Use authenticated encryption for new ciphertext, generate 160-bit OTP secrets, bound bcrypt verification, and keep PDF certificate checks offline.

- PowerShell Builder doubles the Unicode single quotes PowerShell also accepts, so a parameter value can no longer break out of its quotes.
- Markdown to HTML escapes raw HTML and keeps links and images only for http, https and mailto addresses.
- Bound JSON, YAML and XML processing, reject entity expansion, and limit PDF signature inspection.
- Math expressions are limited in length and nesting while parsing, and ULID, integer base, entity, email header, TOML, CSV and SVG inputs now have the same limits as KillerMCP.
- JSON to CSV quotes fields per RFC 4180 and prefixes cells that look like formulas with an apostrophe. JSON to XML refuses invalid names and comments and keeps CDATA text intact.
- bcrypt refuses input longer than 72 bytes instead of silently ignoring the rest, and HTML entity unescaping decodes only once.
- Wi-Fi QR text accepts only known encryption and EAP values, the embedded SQL formatter must match its recorded SHA-256, packages restore from lock files, and injected HTTP clients no longer share the RDAP and CVE caches.
- QR link checks flag more executable download types, such as .hta, .lnk and .appinstaller, and shorteners reached through a subdomain such as www.bit.ly.

### Fixed

- Report PDF changes after the last signature and distinguish whole-document coverage.
- Updated System.Security.Cryptography.Pkcs to 10.0.13 for the GHSA-846f-f764-76mx and GHSA-2fmv-rv2c-59x7 advisories.
- Removed the ASP.NET Core runtime requirement from user agent parsing.
- QR reading can be cancelled and stops after two seconds on an image it cannot read, instead of running unbounded.

### Changed

- License first-party C# code under MPL 2.0 and retain third-party notices.
- Support standard BIP39 recovery phrase sizes and correct HTML metadata, ObjectId dates, and point-to-point subnet counts.

- Updated the MAC vendor catalog to the current IEEE registry.

### Added

- Added a standard SHA3-512 hash option. The existing SHA3 option stays Keccak-512 to match CryptoJS.
- Legacy CryptoJS decryption still works and can now report that the format is weak, so callers can suggest re-encrypting with AES-GCM.
- Expanded firewall port coverage for common MSP platforms, including Fortinet, UniFi, and Calyptix.
- Added Slovenian reference translations while preserving technical identifiers and command values.
- Added Swedish and Korean reference translations, including the newer firewall port descriptions.
- Completed the PowerShell builder, JWT parser, calculator, Group Policy, and firewall port reference translations in every other language.
- Added PHP2Shell, wp2shell, BlockStrap, and Comment2Shell to the CVE street names and named exploit chains.

## 0.2.0 - 2026-09-27

### Added

- Added the cross-platform .NET 10 engine for the complete KillerTools website catalog.
- Added native engine checks, JavaScript parity checks, and migration inventory checks.

### Changed

- Moved shared KillerTools operations into a versioned engine for KillerMCP and the future desktop app.
