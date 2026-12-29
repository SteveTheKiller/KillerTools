// Rebuilds the engine's embedded reference catalogs and translation packs from the
// KillerTools website, which is their source of truth.
//
//   & <site>\node_modules\.bin\tsx.cmd scripts\Sync-SiteCatalogs.mts <site>           writes the files
//   & <site>\node_modules\.bin\tsx.cmd scripts\Sync-SiteCatalogs.mts <site> --check   fails on drift
//
// .br64 files are Brotli-compressed JSON stored as base64 in 120-character lines. The FIGlet
// fonts are a zip archive and SQL Formatter is a script, both from the site's installed packages.
import { existsSync, readdirSync, readFileSync, writeFileSync } from 'node:fs';
import { createRequire } from 'node:module';
import { resolve } from 'node:path';
import { pathToFileURL } from 'node:url';
import { isDeepStrictEqual } from 'node:util';
import { brotliCompressSync, brotliDecompressSync, constants, crc32, deflateRawSync } from 'node:zlib';

const args = process.argv.slice(2);
const check = args.includes('--check');
const site = resolve(args.find(arg => !arg.startsWith('--')) ?? '../../killer-tools-site');
if (!existsSync(site)) {
  throw new Error(`KillerTools website repository not found: ${site}`);
}
const data = resolve(import.meta.dirname, '../src/KillerTools.Engine/Data');
const tools = resolve(site, 'src/tools');

const load = async (file: string) => import(pathToFileURL(resolve(tools, file)).href);
const plain = (value: unknown) => JSON.parse(JSON.stringify(value));
const readJson = (path: string) => JSON.parse(readFileSync(path, 'utf8'));

type Output = { file: string, value: unknown, format: 'br64' | 'json' | 'pretty' };
const outputs: Output[] = [];
const add = (file: string, value: unknown, format: Output['format'] = 'br64') => outputs.push({ file, value: plain(value), format });

add('port-protocol.br64', (await load('port-protocol-reference/port-protocol-reference.constants.ts')).portCategories);
add('exchange-ndr.br64', (await load('exchange-ndr-lookup/exchange-ndr-lookup.constants.ts')).ndrCategories);
add('windows-errors.br64', (await load('windows-error-codes/windows-error-codes.constants.ts')).errorsByCategory);
add('windows-events.br64', (await load('windows-event-lookup/windows-event-lookup.constants.ts')).eventsByCategory);
add('m365-skus.br64', (await load('m365-sku-decoder/m365-sku-decoder.constants.ts')).skusByCategory);
add('group-policy.br64', (await load('group-policy-reference/group-policy-reference.constants.ts')).policyCategories);
add('http-status.json', (await load('http-status-codes/http-status-codes.constants.ts')).codesByCategories, 'json');
add('powershell-cmdlets.json', (await load('powershell-builder/powershell-builder.data.ts')).cmdlets, 'pretty');
add('film-stocks.json', (await load('reciprocity-calculator/reciprocity.data.ts')).filmStocks, 'pretty');
const development = await load('dev-calculator/dev-calculator.data.ts');
add('film-development.br64', { developers: development.developers, filmStocks: development.filmStocks });
add('oui-data.br64', createRequire(resolve(site, 'package.json'))('oui-data'));
add('cve-aliases.json', readJson(resolve(tools, 'cve-lookup/cve-aliases.json')), 'pretty');
add('cve-chains.json', readJson(resolve(tools, 'cve-lookup/cve-chains.json')), 'pretty');

// Translation packs: every site language except English.
const translatedTools = ['exchange-ndr-lookup', 'm365-sku-decoder', 'windows-error-codes', 'windows-event-lookup', 'http-status-codes', 'port-protocol-reference', 'powershell-builder', 'dev-calculator', 'jwt-parser', 'reciprocity-calculator'];
const locales = readdirSync(resolve(site, 'locales'))
  .filter(file => file.endsWith('.yml'))
  .map(file => file.slice(0, -4))
  .filter(locale => locale !== 'en')
  .sort();
for (const locale of locales) {
  add(`reference-${locale}.br64`, Object.fromEntries(translatedTools.map(tool => [tool, readJson(resolve(tools, tool, 'locales', `${locale}.json`))])));
  add(`group-policy-${locale}.br64`, readJson(resolve(tools, 'group-policy-reference/locales', `${locale}.json`)));
}

const encode = ({ value, format }: Output) => {
  if (format === 'json') {
    return `${JSON.stringify(value)}\n`;
  }
  if (format === 'pretty') {
    return `${JSON.stringify(value, null, 2)}\n`;
  }
  const packed = brotliCompressSync(Buffer.from(JSON.stringify(value), 'utf8'), { params: { [constants.BROTLI_PARAM_QUALITY]: 11 } }).toString('base64');
  return `${packed.match(/.{1,120}/g)!.join('\n')}\n`;
};
const decode = (path: string, format: Output['format']) => {
  const text = readFileSync(path, 'utf8');
  return JSON.parse(format === 'br64' ? brotliDecompressSync(Buffer.from(text, 'base64')).toString('utf8') : text);
};

const drift: string[] = [];
for (const output of outputs) {
  const path = resolve(data, output.file);
  const current = existsSync(path) ? decode(path, output.format) : undefined;
  if (isDeepStrictEqual(current, output.value)) {
    continue;
  }
  drift.push(output.file);
  if (!check) {
    writeFileSync(path, encode(output));
  }
}

// The same fonts always give the same archive: sorted by name, without dates.
const zip = (files: { name: string, body: Buffer }[]) => {
  const entries: Buffer[] = [];
  const directory: Buffer[] = [];
  let offset = 0;
  for (const { name, body } of files) {
    const packed = deflateRawSync(body, { level: 9 });
    const title = Buffer.from(name, 'utf8');
    // Version 2.0, UTF-8 names, deflate, 1980-01-01.
    const shared = Buffer.alloc(26);
    [20, 0x0800, 8, 0, 0x21].forEach((value, index) => shared.writeUInt16LE(value, index * 2));
    shared.writeUInt32LE(crc32(body), 10);
    shared.writeUInt32LE(packed.length, 14);
    shared.writeUInt32LE(body.length, 18);
    shared.writeUInt16LE(title.length, 22);
    const place = Buffer.alloc(14);
    place.writeUInt32LE(offset, 10);
    entries.push(Buffer.from('PK\x03\x04', 'latin1'), shared, title, packed);
    directory.push(Buffer.from('PK\x01\x02\x14\x00', 'latin1'), shared, place, title);
    offset += 4 + shared.length + title.length + packed.length;
  }
  const index = Buffer.concat(directory);
  const end = Buffer.alloc(22);
  end.write('PK\x05\x06', 'latin1');
  end.writeUInt16LE(files.length, 8);
  end.writeUInt16LE(files.length, 10);
  end.writeUInt32LE(index.length, 12);
  end.writeUInt32LE(offset, 16);
  return Buffer.concat([...entries, index, end]);
};
const packages = resolve(site, 'node_modules');
const fontFolder = resolve(packages, 'figlet/fonts');
const fonts = zip(readdirSync(fontFolder).filter(file => file.endsWith('.flf')).sort()
  .map(name => ({ name, body: readFileSync(resolve(fontFolder, name)) })));
const formatter = readFileSync(resolve(packages, 'sql-formatter/dist/sql-formatter.min.cjs'), 'utf8').replace(/\n?\/\/# sourceMappingURL=.*\s*$/, '');
const inLines = (bytes: Buffer) => `${bytes.toString('base64').match(/.{1,120}/g)!.join('\n')}\n`;
for (const { file, bytes, unpack } of [
  { file: 'figlet-fonts.zip.br64', bytes: fonts, unpack: (packed: Buffer) => packed },
  { file: 'sql-formatter.br64', bytes: Buffer.from(formatter, 'utf8'), unpack: (packed: Buffer) => brotliDecompressSync(packed) },
]) {
  const path = resolve(data, file);
  if (existsSync(path) && unpack(Buffer.from(readFileSync(path, 'utf8'), 'base64')).equals(bytes)) {
    continue;
  }
  drift.push(file);
  if (!check) {
    writeFileSync(path, inLines(file.includes('.zip.') ? bytes :brotliCompressSync(bytes, { params: { [constants.BROTLI_PARAM_QUALITY]: 11 } })));
  }
}

const expected = new Set(locales);
const packLocales = readdirSync(data).flatMap(file => /^reference-(.+)\.br64$/.exec(file)?.[1] ?? []);
const stale = packLocales.filter(locale => !expected.has(locale));
if (stale.length > 0) {
  drift.push(...stale.map(locale => `reference-${locale}.br64 (no site language)`));
}

const engineLocales = /Locales = \[([^\]]*)\]/.exec(readFileSync(resolve(data, '../Reference/ReferenceTranslations.cs'), 'utf8'))?.[1]
  .split(',').map(item => item.trim().replace(/"/g, '')).filter(Boolean).sort() ?? [];
if (!isDeepStrictEqual(engineLocales, locales)) {
  drift.push(`ReferenceTranslations.Locales (engine ${engineLocales.join(' ')}; site ${locales.join(' ')})`);
}

if (drift.length === 0) {
  console.log(`Site catalogs in sync: ${outputs.length + 2} files, ${locales.length} languages.`);
}
else if (check) {
  console.error(`Engine catalogs differ from the KillerTools website:\n  ${drift.join('\n  ')}\nRun scripts\\Sync-SiteCatalogs.mts to regenerate them.`);
  process.exit(1);
}
else {
  console.log(`Updated ${drift.length} item(s):\n  ${drift.join('\n  ')}`);
}
