#!/usr/bin/env node
// Regenerates Resources/char-map.tsv and Resources/phrase-map.tsv.
// Sources: OpenCC dictionaries (Apache-2.0) and JMdict/KANJIDIC2 (EDRDG, CC BY-SA 4.0).

import fs from 'node:fs';
import path from 'node:path';
import zlib from 'node:zlib';
import { fileURLToPath } from 'node:url';

const repoRoot = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..');
const cacheDir = path.join(repoRoot, 'tools', '.cache');
const outDir = path.join(repoRoot, 'BetterLyrics.Plugins.PostProcessor.JapaneseKanji', 'Resources');

const sources = {
  stchar: ['https://raw.githubusercontent.com/BYVoid/OpenCC/master/data/dictionary/STCharacters.txt', 'STCharacters.txt'],
  tschar: ['https://raw.githubusercontent.com/BYVoid/OpenCC/master/data/dictionary/TSCharacters.txt', 'TSCharacters.txt'],
  jpchar: ['https://raw.githubusercontent.com/BYVoid/OpenCC/master/data/dictionary/JPShinjitaiCharacters.txt', 'JPShinjitaiCharacters.txt'],
  jmdict: ['https://www.edrdg.org/pub/Nihongo/JMdict_e.gz', 'JMdict_e.gz'],
  kanjidic: ['https://www.edrdg.org/pub/Nihongo/kanjidic2.xml.gz', 'kanjidic2.xml.gz'],
};

async function ensureSource(name) {
  const [url, fileName] = sources[name];
  const filePath = path.join(cacheDir, fileName);
  if (fs.existsSync(filePath)) return filePath;

  fs.mkdirSync(cacheDir, { recursive: true });
  process.stdout.write(`Downloading ${url}\n`);
  const response = await fetch(url);
  if (!response.ok) throw new Error(`${url} returned ${response.status}`);
  fs.writeFileSync(filePath, Buffer.from(await response.arrayBuffer()));
  return filePath;
}

function loadDict(filePath) {
  const map = new Map();
  for (const line of fs.readFileSync(filePath, 'utf8').split(/\r?\n/)) {
    if (!line || line.startsWith('#')) continue;
    const i = line.indexOf('\t');
    if (i < 0) continue;
    const key = line.slice(0, i);
    const values = line.slice(i + 1).trim().split(/\s+/).filter(Boolean);
    if (key && values.length) map.set(key, values);
  }
  return map;
}

const files = {};
for (const name of Object.keys(sources)) files[name] = await ensureSource(name);

const st = loadDict(files.stchar);
const ts = loadDict(files.tschar);
const jp = loadDict(files.jpchar);

// Japanese shinjitai -> the first non-identity kyujitai/variant. The first variant in the
// OpenCC file is sometimes the shinjitai itself; skipping it is what models a Chinese
// simplifier applied to a Japanese word.
const jp2t = new Map();
for (const [key, values] of jp) jp2t.set(key, values.find(value => value !== key) ?? key);

// Traditional -> Simplified (first candidate).
const t2s = new Map();
for (const [key, values] of ts) t2s.set(key, values[0]);

function jpToSimplified(word) {
  let out = '';
  for (const ch of word) {
    const traditional = jp2t.get(ch) ?? ch;
    out += t2s.get(traditional) ?? traditional;
  }
  return out;
}

const kanjidic = zlib.gunzipSync(fs.readFileSync(files.kanjidic)).toString('utf8');
const jpKanji = new Set([...kanjidic.matchAll(/<literal>(.*?)<\/literal>/g)].map(m => m[1]));

// Traditional -> Japanese, used to order candidates the same way OpenCC's t2jp does.
const revJp = new Map();
for (const [key, values] of jp) {
  for (const value of values) {
    if (!revJp.has(value)) revJp.set(value, []);
    if (!revJp.get(value).includes(key)) revJp.get(value).push(key);
  }
}

const forward = new Map();
for (const [simplified, traditional] of st) {
  if (simplified.length !== 1) continue;
  const out = [];
  for (const value of traditional) {
    const japanese = revJp.get(value) ?? [value];
    for (const candidate of japanese) if (!out.includes(candidate)) out.push(candidate);
  }
  forward.set(simplified, out);
}

const xml = zlib.gunzipSync(fs.readFileSync(files.jmdict)).toString('utf8');
const entries = xml.split('<entry>').slice(1);

// Search-only and irregular spellings (ke_inf) are not normal Japanese orthography.
function parseKebs(entry) {
  const out = [];
  for (const block of entry.matchAll(/<k_ele>([\s\S]*?)<\/k_ele>/g)) {
    const body = block[1];
    const keb = body.match(/<keb>(.*?)<\/keb>/)?.[1];
    if (keb) out.push({ keb, normal: !body.includes('<ke_inf>') });
  }
  return out;
}

const identityWords = new Set();
const singleCharacterWords = new Set();
for (const entry of entries) {
  for (const { keb, normal } of parseKebs(entry)) {
    if (!normal) continue;
    if ([...keb].length === 1) singleCharacterWords.add(keb);
    if (keb.length >= 2 && jpToSimplified(keb) === keb) identityWords.add(keb);
  }
}

// Japanese character frequency from priority-tagged words. This chooses a default when a
// simplified character corresponds to several Japanese forms.
const freq = new Map();
const addFreq = (ch, weight) => freq.set(ch, (freq.get(ch) || 0) + weight);
for (const entry of entries) {
  const kebs = parseKebs(entry).filter(k => k.normal).map(k => k.keb);
  if (!kebs.length) continue;
  const priorities = [...entry.matchAll(/<ke_pri>(.*?)<\/ke_pri>/g)].map(m => m[1]);
  if (!priorities.length) continue;
  const weight = priorities.some(p => /^(news1|ichi1|spec1)$/.test(p)) ? 5
    : priorities.some(p => /^(news2|ichi2|spec2)$/.test(p)) ? 3 : 1;
  for (const keb of kebs) for (const ch of keb) addFreq(ch, weight);
}

const inverse = new Map();
for (const candidate of jpKanji) {
  const simplified = jpToSimplified(candidate);
  if (simplified.length !== 1) continue;
  if (!inverse.has(simplified)) inverse.set(simplified, []);
  inverse.get(simplified).push(candidate);
}

const overrides = new Map(Object.entries({
  '后': '後',
  '云': '雲',
  '发': '発',
  '划': '画',
  '叶': '葉',
  '栗': '栗',
  '机': '机',
  '斗': '斗',
  '制': '制',
  '系': '系',
  '志': '志',
  '面': '面',
  '里': '里',
  '干': '干',
  '台': '台',
  '表': '表',
  '谷': '谷',
  '余': '余',
  '松': '松',
  '采': '采',
  '据': '据',
  '升': '升',
  '舍': '捨',
  '熏': '薫',
  '碍': '碍',
  '几': '几',
  '征': '征',
  '托': '托',
  '侭': '侭',
}));

// A single-character dictionary word is already correct Japanese; keep it unless the plugin
// deliberately restores that character (后/云/叶/广).
const keepSingleCharacterMapping = new Set(['后', '云', '叶', '广']);
for (const ch of singleCharacterWords) {
  if (!keepSingleCharacterMapping.has(ch)) overrides.set(ch, ch);
}

const identityFrequencyThreshold = 20;
const charRows = [];
const decisions = [];

for (const [simplified, forwardCandidates] of forward) {
  const candidates = [...forwardCandidates];
  for (const candidate of inverse.get(simplified) ?? []) {
    if (!candidates.includes(candidate)) candidates.push(candidate);
  }
  if (!candidates.some(candidate => candidate !== simplified)) continue;

  let target;
  let reason;
  if (overrides.has(simplified)) {
    target = overrides.get(simplified);
    reason = 'curated';
  } else if (jpKanji.has(simplified) && (freq.get(simplified) ?? 0) >= identityFrequencyThreshold) {
    target = simplified;
    reason = 'identity';
  } else {
    let best = null;
    let bestFrequency = -1;
    for (const candidate of candidates) {
      const value = freq.get(candidate) ?? 0;
      if (value > bestFrequency) {
        best = candidate;
        bestFrequency = value;
      }
    }
    target = bestFrequency > 0 ? best : (forwardCandidates[0] ?? candidates[0]);
    reason = bestFrequency > 0 ? 'frequency' : 'forward';
  }

  if (target === simplified || simplified.length !== 1) continue;

  const mode = candidates.length > 1 ? 'standard' : 'safe';
  charRows.push([simplified, target, mode]);
  if (candidates.length > 1) {
    decisions.push(`${simplified} => ${target} (${reason}) [${candidates.map(c => `${c}:${freq.get(c) ?? 0}`).join(' ')}]`);
  }
}

charRows.sort((a, b) => a[0].codePointAt(0) - b[0].codePointAt(0));
decisions.sort();

// Phrase table: common JMdict words whose Chinese-simplified form differs from the original.
const phrase = new Map();
for (const entry of entries) {
  const kebs = parseKebs(entry).filter(k => k.normal).map(k => k.keb);
  if (!kebs.length) continue;
  const priorities = [...entry.matchAll(/<ke_pri>(.*?)<\/ke_pri>/g)].map(m => m[1]);
  if (!priorities.length) continue;
  const rank = priorities.some(p => /^(news1|ichi1|spec1)$/.test(p)) ? 0
    : priorities.some(p => /^(news2|ichi2|spec2|nf\d+)$/.test(p)) ? 1 : 2;
  for (const keb of kebs) {
    const simplified = jpToSimplified(keb);
    if (simplified === keb || simplified.length < 2) continue;
    // Skip collisions with a valid Japanese word written exactly like the simplified key.
    if (identityWords.has(simplified)) continue;
    const previous = phrase.get(simplified);
    if (!previous || rank < previous.rank) phrase.set(simplified, { target: keb, rank });
  }
}

// Protect valid Japanese words that the character table would rewrite (皇后 -> 皇後).
const charTarget = new Map(charRows.map(row => [row[0], row[1]]));
for (const word of identityWords) {
  let mapped = '';
  for (const ch of word) mapped += charTarget.get(ch) ?? ch;
  if (mapped !== word) phrase.set(word, { target: word, rank: -2 });
}

const curated = [
  ['皇后', '皇后'], ['皇太后', '皇太后'], ['太后', '太后'], ['后妃', '后妃'], ['母后', '母后'], ['王后', '王后'],
  ['云々', '云々'], ['云う', '云う'], ['云わ', '云わ'], ['云い', '云い'], ['云っ', '云っ'], ['云え', '云え'], ['云お', '云お'],
  ['北斗', '北斗'],
  ['干いた', '乾いた'], ['干いて', '乾いて'], ['干き', '乾き'], ['干く', '乾く'], ['干け', '乾け'],
  ['干かす', '乾かす'], ['干からす', '乾からす'], ['干からび', '乾からび'],
  ['舍てた', '捨てた'], ['舍てて', '捨てて'], ['舍てない', '捨てない'], ['舍てな', '捨てな'],
  ['舍てろ', '捨てろ'], ['舍てよう', '捨てよう'], ['舍てれば', '捨てれば'], ['舍てさせ', '捨てさせ'],
  ['见舍て', '見捨て'], ['見舍て', '見捨て'],
  ['斗う', '闘う'], ['斗い', '闘い'], ['斗って', '闘って'], ['斗った', '闘った'], ['斗志', '闘志'],
  ['战斗', '戦闘'], ['决斗', '決闘'], ['斗争', '闘争'],
  ['发の毛', '髪の毛'], ['发色', '髪色'], ['发质', '髪質'],
  ['短发', '短髪'], ['长发', '長髪'], ['茶发', '茶髪'], ['赤发', '赤髪'], ['青发', '青髪'],
  ['银发', '銀髪'], ['白发', '白髪'], ['黑发', '黒髪'], ['金发', '金髪'],
  ['发饰', '髪飾り'], ['发饰り', '髪飾り'],
  ['叶っぱ', '葉っぱ'],
  ['里声', '裏声'], ['里町', '裏町'],
  ['栗く', '慄く'], ['栗いた', '慄いた'], ['栗いて', '慄いて'],
  ['月志', '月誌'], ['会志', '会誌'],
  ['舍人', '舎人'],
  ['系ぎ', '繋ぎ'], ['系ぐ', '繋ぐ'], ['系がる', '繋がる'], ['系がり', '繋がり'], ['系げる', '繋げる'], ['系がっ', '繋がっ'],
  ['拉面', '拉麺'], ['面类', '麺類'], ['制面', '製麺'], ['中华面', '中華麺'], ['冷面', '冷麺'],
  ['馥郁', '馥郁'],
];
for (const [source, target] of curated) phrase.set(source, { target, rank: -1 });

// A known Japanese word must never be rewritten. The initial tables can still collide with
// shorter keys (for example １周年 matching the stem １周), so protect every normal word that
// the current tables would change.
const normalWords = [];
for (const entry of entries) {
  for (const { keb, normal } of parseKebs(entry)) {
    if (normal && keb.length >= 2) normalWords.push(keb);
  }
}

let maxPhraseLength = Math.max(...[...phrase.keys()].map(source => source.length));

function restoreText(text) {
  let out = '';
  for (let i = 0; i < text.length;) {
    let match = null;
    for (let length = Math.min(maxPhraseLength, text.length - i); length >= 2; length--) {
      const key = text.slice(i, i + length);
      if (phrase.has(key)) {
        match = [key, phrase.get(key).target];
        break;
      }
    }
    if (match) {
      out += match[1];
      i += match[0].length;
      continue;
    }

    const ch = text[i];
    let target = charTarget.get(ch);
    if (ch === '发' && target === '発') {
      const previous = i > 0 ? text[i - 1] : '';
      const next = i + 1 < text.length ? text[i + 1] : '';
      if (!isCjk(previous) && !isCjk(next)) target = '髪';
    } else if (ch === '叶' && target === '葉') {
      const next = i + 1 < text.length ? text[i + 1] : '';
      if (next && 'うわいえおっ'.includes(next)) target = '叶';
    }
    out += target ?? ch;
    i++;
  }
  return out;
}

function isCjk(ch) {
  if (!ch) return false;
  const code = ch.codePointAt(0);
  return (code >= 0x4e00 && code <= 0x9fff)
    || (code >= 0x3400 && code <= 0x4dbf)
    || (code >= 0xf900 && code <= 0xfaff);
}

let protectedWords = 0;
for (const word of normalWords) {
  if (restoreText(word) === word) continue;
  phrase.set(word, { target: word, rank: -3 });
  if (word.length > maxPhraseLength) maxPhraseLength = word.length;
  protectedWords++;
}

const phraseRows = [...phrase]
  .filter(([source]) => source.length >= 2)
  .map(([source, value]) => [source, value.target]);
phraseRows.sort((a, b) => {
  const left = [...a[0]].map(ch => ch.codePointAt(0));
  const right = [...b[0]].map(ch => ch.codePointAt(0));
  for (let i = 0; i < Math.min(left.length, right.length); i++) {
    if (left[i] !== right[i]) return left[i] - right[i];
  }
  return left.length - right.length;
});

const header = [
  '# Generated by tools/generate-maps.mjs.',
  '# Character data: OpenCC (Apache-2.0). Word data: JMdict (EDRDG, CC BY-SA 4.0).',
  '# Do not edit by hand.',
  '',
].join('\n');

fs.mkdirSync(outDir, { recursive: true });
fs.writeFileSync(path.join(outDir, 'char-map.tsv'),
  header + charRows.map(row => row.join('\t')).join('\n') + '\n');
fs.writeFileSync(path.join(outDir, 'phrase-map.tsv'),
  header + phraseRows.map(row => row.join('\t')).join('\n') + '\n');
fs.writeFileSync(path.join(cacheDir, 'decisions.txt'), decisions.join('\n') + '\n');

console.log(`char rows: ${charRows.length}`);
console.log(`phrase rows: ${phraseRows.length}`);
console.log(`protected word forms: ${protectedWords}`);
console.log(`ambiguous character decisions: ${decisions.length} (tools/.cache/decisions.txt)`);
