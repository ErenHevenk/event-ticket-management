#!/usr/bin/env node
//
// Read-only. Reports what `venues.city` actually holds today and how each value lines up with
// the 81 provinces, so the backfill in the cities migration is applied to a known list rather
// than hoped through.
//
// Nothing here writes: a value that does not match is reported, never guessed at. Picking the
// nearest province for somebody is how "advad" quietly becomes a real city nobody chose.
//
//   node tools/city-report.mjs
//
import { execFileSync } from 'node:child_process';
import { readFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';

const root = join(dirname(fileURLToPath(import.meta.url)), '..');
const { provinces } = JSON.parse(
  readFileSync(join(root, 'data', 'turkiye-provinces.json'), 'utf8'),
);

// The same folding as TurkiyeProvinces.ToSlug, and deliberately not toLowerCase().
const SLUG = {
  İ: 'i', I: 'i', ı: 'i', Ş: 's', ş: 's', Ğ: 'g', ğ: 'g',
  Ü: 'u', ü: 'u', Ö: 'o', ö: 'o', Ç: 'c', ç: 'c',
};

const toSlug = (value) =>
  [...(value ?? '').trim()]
    .map((ch) => SLUG[ch] ?? (/\p{L}/u.test(ch) ? ch.toLowerCase() : ''))
    .join('');

const bySlug = new Map(provinces.map((p) => [p.slug, p]));

const psql = (sql) =>
  execFileSync(
    'docker',
    ['exec', 'eventticket-postgres', 'psql', '-U', 'eventticket', '-d', 'eventticket', '-t', '-A', '-F', '\t', '-c', sql],
    { encoding: 'utf8' },
  );

const rows = psql('SELECT city, count(*) FROM venues GROUP BY city ORDER BY count(*) DESC, city;')
  .split('\n')
  .map((line) => line.trim())
  .filter(Boolean)
  .map((line) => {
    const [city, count] = line.split('\t');
    return { city, count: Number(count) };
  });

const matched = [];
const unmatched = [];

for (const row of rows) {
  const province = bySlug.get(toSlug(row.city));

  if (province) {
    matched.push({ ...row, canonical: province.name, changes: province.name !== row.city });
  } else {
    unmatched.push(row);
  }
}

console.log(`venues.city holds ${rows.length} distinct value(s) across ${rows.reduce((n, r) => n + r.count, 0)} venue(s)\n`);

console.log('MATCHED');
for (const row of matched) {
  const arrow = row.changes ? `-> ${row.canonical}` : '(already canonical)';
  console.log(`  ${String(row.count).padStart(3)}  ${JSON.stringify(row.city).padEnd(16)} ${arrow}`);
}

console.log(`\nUNMATCHED  ${unmatched.length === 0 ? '(none)' : ''}`);
for (const row of unmatched) {
  console.log(`  ${String(row.count).padStart(3)}  ${JSON.stringify(row.city)}  <- names no province; needs a human`);
}

if (unmatched.length > 0) {
  console.log('\nThe migration will not run until these are decided. Nothing is guessed.');
  process.exitCode = 1;
}
