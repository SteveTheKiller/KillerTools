# KillerTools Changelog

## 0.2.1 - Unreleased

### Security

- Use authenticated encryption for new ciphertext, generate 160-bit OTP secrets, bound bcrypt verification, and keep PDF certificate checks offline.

- PowerShell Builder doubles the Unicode single quotes PowerShell also accepts, so a parameter value can no longer break out of its quotes.
- Markdown to HTML escapes raw HTML and keeps links and images only for http, https and mailto addresses.
- Bound JSON, YAML and XML processing, reject entity expansion, and limit PDF signature inspection.
- JSON to CSV quotes fields per RFC 4180 and prefixes cells that look like formulas with an apostrophe.
- QR link checks flag more executable download types, such as .hta, .lnk and .appinstaller, and shorteners reached through a subdomain such as www.bit.ly.

### Fixed

- SPF and DMARC records are always valid. SPF takes service names such as Microsoft 365, and anything that would break a record is refused.
- The PDF signature check says that an unsigned PDF has no signatures instead of failing.
- Case conversions keep digits, so `v2` stays `v2`.
- Temperatures are rounded instead of cut off, so 100 °C is 212 °F and not 211.99, and anything below absolute zero is refused.
- Colors written as hex keep their exact transparency, so `#11223344` stays `#11223344`.
- Number bases up to 36 take capital letters, such as FF, and Roman numerals take small ones.
- The film reciprocity calculator never shortens an exposure under one second.
- Film development times come from the makers' data sheets, with the sheet named and a time for each dilution. Most of the old times were wrong, and 16 films that no maker's sheet has a usable time for are gone.
- The film development calculator warns about times under 5 minutes, refuses black and white film in a C-41 or E-6 developer, and shows 2m instead of 1m 60s.
- HTML entities are decoded once, and all of them, such as `&eacute;` and `&#8364;`.
- CVE searches show the newest entries first, and older CVEs have their severity.
- Domain lookup says when a domain isn't registered, takes names under international endings in their `xn--` form, such as `xn--p1ai`, and DNS answers name their record type.
- User agents of curl, Wget, PowerShell and Python are recognized.
- The script list tries again when GitHub doesn't answer, and is kept for ten minutes.
- Password strength never calls a well-known password such as P@ssw0rd123! strong.
- ULIDs made together sort in the order they were made.
- bcrypt warns when a value is longer than the 72 bytes it reads.
- Markdown to HTML turns tables and struck-through text into HTML.
- JSON to CSV keeps nested objects as JSON.
- Text comparison shows removed lines before added ones, an emoji counts as one character, and the NATO alphabet spells out digits.
- Meta tags name the field they don't know and list the ones they take.
- Meta tags write article, book, profile, music and video fields under their own names, such as `article:author` and not `og:article:author`.
- Email headers no longer show an ARC result that isn't there, and the delay between servers works when the time zone is named, such as EST. IPv6 addresses are shown, and a reply or bounce address on another domain is pointed out.
- Whole numbers longer than 19 digits keep every digit in JSON, YAML and CSV.
- YAML reads `1_000` as text and `.inf` converts to null in JSON, and a list used as a key is refused with a reason.
- XML formatting keeps processing instructions and CDATA, and a comment no longer puts everything on one line.
- Color names are the CSS ones, including both spellings of gray, and `transparent` is `#00000000`.
- The subnet calculator takes a mask, such as `192.168.1.1/255.255.255.0`.
- The URL parser reads `mailto:`, `tel:` and `file:` addresses, and shows international host names the way browsers send them.
- User agents show the real browser engine, such as Blink for Chrome on Android.
- Word counts ignore spaces around the text, and ß becomes SS in capitals.
- Text to binary writes letters outside ASCII as UTF-8, so é is `11000011 10101001`, and reads them back.
- Cron descriptions refuse numbers a field can't hold, such as minute 99, and say what the field takes.
- Lookups of ports, Windows errors and events, Exchange codes and licenses put the exact number or code first, then the ones that begin with it.
- Corrected registry paths, defaults and recommended values in the Group Policy table, and names and IDs in the license and bounce code tables, and removed entries that were listed twice, are obsolete, or don't exist.
- Corrected the codes of about 40 Windows errors, the IDs of about 30 Windows events and two HTTP status names, and removed entries Windows doesn't have.
- PowerShell Builder says what a parameter takes when it gets the wrong kind of value, and no longer drops a false that a text parameter can't use.
- PowerShell Builder writes `$true` and `$false`, secure strings and objects so that the command runs, and has the current names of Update-MgUser and Get-MessageTraceV2.
- Report PDF changes after the last signature and distinguish whole-document coverage.
- Updated System.Security.Cryptography.Pkcs to 10.0.16 for the GHSA-846f-f764-76mx and GHSA-2fmv-rv2c-59x7 advisories.
- Converting TOML to JSON or YAML writes dates and times as TOML has them, keeping the offset and fractional seconds, instead of a list of internal date fields.
- SQL formatting refuses SQL that is nested too deeply instead of crashing, and long statements no longer run into its memory limit.
- YAML output keeps Windows and other less common line breaks inside text values and keys, and keys such as `a *b` read back correctly. YAML formatting takes indent sizes 2 to 9, because 1 and 10 always failed.
- YAML output quotes text such as `NO`, `yes` and `12:30:45`, which older YAML readers take for true, false or a number.
- Lorem Ipsum says that its limit of 20 words is for each sentence, not for the whole text.
- PDF signature inspection reports a missing file as not found instead of over the size limit.
- Removed the ASP.NET Core runtime requirement from user agent parsing.
- QR reading can be cancelled and stops after two seconds on an image it cannot read, instead of running unbounded. The browser build checks the clock itself, because its timer cannot fire while the reader is busy.

### Changed

- License first-party C# code under MPL 2.0 and retain third-party notices.
- Support standard BIP39 recovery phrase sizes and correct HTML metadata, ObjectId dates, and point-to-point subnet counts.

- Updated the MAC vendor catalog to the current IEEE registry.
- Updated CronExpressionDescriptor to 2.53.0, Jint to 4.18.2, libphonenumber-csharp to 9.0.45, Markdig to 1.8.0, QRCoder to 1.10.0, Sphere10.HashLib4CSharp to 3.2.8, Tomlyn to 2.11.6 and YamlDotNet to 18.1.2.
- Reference catalogs and translations are generated from the KillerTools website by `scripts/Sync-SiteCatalogs.mts`, and `Test-All.ps1` fails when they drift from it.
- The released libraries no longer name the folder they were built in.

### Added

- DNS lookup can ask Cloudflare, Google and AdGuard for the same record and say whether they agree.
- Fifteen more ASCII text fonts, SQL Formatter 15.10.0, and the MAC vendor list of December 2026.
- YAML with aliases and merge keys, such as `<<: *defaults`, converts to JSON and TOML.
- The math evaluator takes remainders, such as `17 % 5`, and negative exponents, such as `2^-3`.
- An SPF record's own DNS lookups can be counted, because receivers stop after ten.
- Cron descriptions take the names from @hourly to @yearly.
- MAC vendor lookup says when an address is a private one the device made up itself.
- Expanded firewall port coverage for common MSP platforms, including Fortinet, UniFi, and Calyptix.
- Added Slovenian reference translations while preserving technical identifiers and command values.
- Added Swedish and Korean reference translations, including the newer firewall port descriptions.
- Completed the PowerShell builder, JWT parser, calculator, Group Policy, and firewall port reference translations in every other language.
- Added PHP2Shell, wp2shell, BlockStrap, Comment2Shell, Java4Shell, HTTP2Shell, NemesIIS, IIS2Bleed, Ruby2Shell, NGINX2Root, NFS2ROOT, Upload2Shell, and Brotli2Shell to the CVE street names and named exploit chains.
- Added Halo2Shell, SSHole, SAPBleed, Able2Shell, Plex2Shell, Oracle24Shell, Escape2Shell and 20 more CVE street names, up to December 28, 2026.
- Added every product in Microsoft's license list, 631 in all, with the GCC, GCC High, education and no Teams versions.
- Added Arabic, Hebrew, Persian, Urdu, Hindi, and Indonesian reference translations.
- Expanded the Windows error, Windows event, port, Exchange NDR, HTTP status, and Microsoft 365 license catalogs with Windows Update, Intune enrollment, Schannel, Netlogon, High Volume Email, AWS load balancer, and unbundled Teams entries.

## 0.2.0 - 2026-09-27

### Added

- Added the cross-platform .NET 10 engine for the complete KillerTools website catalog.
- Added native engine checks, JavaScript parity checks, and migration inventory checks.

### Changed

- Moved shared KillerTools operations into a versioned engine for KillerMCP and the future desktop app.
