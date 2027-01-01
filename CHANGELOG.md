# KillerTools Changelog

## 0.2.1 - Unreleased

0.2.1 adds an IP address lookup, a speed test and a DNS comparison, and corrects the policy, license, error code and film tables.

### Security

- PowerShell Builder and JSON to CSV quote every value, so it can't run as a command or a formula.
- Markdown to HTML escapes raw HTML and unsafe links, and JSON, YAML, XML and PDF files have size limits.
- New ciphertext is authenticated, OTP secrets have 160 bits, and PDF certificate checks stay offline.
- QR link checks know more dangerous download types and link shorteners.
- System.Security.Cryptography.Pkcs 10.0.16 closes GHSA-846f-f764-76mx and GHSA-2fmv-rv2c-59x7.

### Fixed

- Group Policy Reference recommends safe values for AlwaysInstallElevated, SafeForScripting and Microsoft Defender's real-time protection.
- Wrong entries in the policy, license, Windows error and event, bounce code and HTTP status tables are corrected or removed.
- Film development times come from the makers' data sheets, one for each dilution. 16 films without a usable time are gone.
- JSON, YAML, TOML, XML and CSV conversions keep long numbers, dates, line breaks, nested values and CDATA.
- SQL that is nested too deeply is refused instead of crashing, and QR reading stops after two seconds.
- QR codes with an authenticator sign-in or text encrypted in KillerTools can be read and copied, and a blocked link says why.
- SPF and DMARC records are always valid. Email headers show IPv6 addresses and read named time zones.
- PDF signature checks report unsigned PDFs, missing files, and changes after the last signature.
- PowerShell Builder writes switches, secure strings and objects correctly, and uses the current cmdlet names.
- CVE searches show the newest first. Domain lookup says when a domain isn't registered and takes international endings.
- Well-known passwords never count as strong, very long crack times are one rounded number, bcrypt warns past 72 bytes, and ULIDs sort in order.
- The temperature, number base, Roman numeral, subnet, cron and film exposure tools give exact results and explain refused input.
- The text, HTML entity, color, URL, meta tag and user agent tools follow the web standards.
- Lookups by number or code put the exact match first.

### Changed

- The code is under MPL 2.0, and third-party notices stay.
- Updated the MAC vendor list, SQL Formatter and the other libraries.
- User agent parsing runs without the ASP.NET Core runtime.

### Added

- IP address lookup shows who an address belongs to, or your own address, provider and approximate city.
- A speed test measures download, upload, jitter, and latency idle and under load, to Cloudflare's nearest server.
- DNS lookup can ask Cloudflare and Google for the same record and say whether they agree.
- CVE lookup also finds GitHub security advisories, including those without a CVE number.
- The reference tables come in eleven more languages: Arabic, Dutch, Hebrew, Hindi, Indonesian, Korean, Persian, Slovenian, Swedish, Thai and Urdu.
- All 631 products in Microsoft's license list, and more Windows, Intune, Exchange and firewall port entries.
- 40 more named exploits in CVE lookup, up to December 28, 2026.
- YAML aliases and merge keys, every standard BIP39 phrase length, and math with remainders and negative exponents.
- SPF records can have their DNS lookups counted, and MAC lookup recognizes made-up private addresses.
- Fifteen more ASCII text fonts.

## 0.2.0 - 2026-09-27

### Added

- Added the cross-platform .NET 10 engine for the complete KillerTools website catalog.
- Added native engine checks, JavaScript parity checks, and migration inventory checks.

### Changed

- Moved shared KillerTools operations into a versioned engine for KillerMCP and the future desktop app.
