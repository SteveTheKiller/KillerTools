import assert from 'node:assert/strict';
import { pathToFileURL } from 'node:url';

const directory = process.argv[2];
assert.ok(directory, 'Pass the browser check AppBundle directory.');
const { dotnet } = await import(pathToFileURL(`${directory}/_framework/dotnet.js`).href);
const runtime = await dotnet.withDiagnosticTracing(false).create();
const exports = await runtime.getAssemblyExports(runtime.getConfig().mainAssemblyName);
assert.equal(exports.BrowserHarness.RunChecks(), 0, 'The browser runtime must pass the same QRCoder corpus as the native engine.');
const fixture = JSON.parse(exports.BrowserHarness.Fixture());
const found = JSON.parse(exports.KillerTools.Qr.Browser.Reader.Read(fixture.gray, fixture.width, fixture.height));
assert.equal(found.length, 1);
assert.equal(found[0].text, 'https://killershot.net/qr');
assert.equal(found[0].link.disposition, 'Allowed');
assert.equal(found[0].corners.length, 4);
// Busy noise with no code must still stop at the two second budget; WebAssembly has no timer thread to cancel it.
const width = 1200;
const height = 900;
const noise = new Uint8Array(width * height);
let seed = 7;
for (let y = 0; y < height; y++) {
  for (let x = 0; x < width; x++) {
    seed = (seed * 1103515245 + 12345) >>> 0;
    noise[y * width + x] = (((x >> 2) + (y >> 2)) & 1 ? 40 : 200) + (seed >>> 26);
  }
}
const started = performance.now();
exports.KillerTools.Qr.Browser.Reader.Read(Buffer.from(noise).toString('base64'), width, height);
const elapsed = performance.now() - started;
assert.ok(elapsed < 4000, `A busy image took ${Math.round(elapsed)} ms; the reader must stop near its two second budget.`);
console.log('PASS browser interop and shared QR corpus.');
process.exit(0);
