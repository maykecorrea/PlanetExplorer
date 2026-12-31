import test from 'node:test';
import assert from 'node:assert/strict';
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import { spawnSync } from 'node:child_process';
import { fileURLToPath } from 'node:url';
import { CHARACTER_VOICE_PROFILES, sanitizeSpeechText } from '../elevenlabs_voice.mjs';

const __dirname = path.dirname(fileURLToPath(import.meta.url));
const REPO_ROOT = path.resolve(__dirname, '..', '..');
const MANIFEST_PATH = path.join(REPO_ROOT, 'Server', 'catalog', 'voice_lines_manifest.json');
const SCRIPT_PATH = path.join(REPO_ROOT, 'Server', 'scripts', 'generate_voice_dubbing.mjs');
const VOICES_DIR = path.join(REPO_ROOT, 'Game', 'Assets', 'Resources', 'Audio', 'Voices');

const EXPECTED_LANGUAGES = ['br', 'pt', 'en', 'fr', 'al', 'ch', 'ar'];
const EXPECTED_SCENE_COUNTS = {
  prologue: 3,
  aurelia: 3,
  valerius_korr: 3,
  syron: 3,
  narrator: 2,
  marshal: 2,
  hero_prince_anu: 2,
  hero_princess_anu: 2,
  hero_captain: 2,
  hero_aria: 2,
  merchant: 2,
  enemy_boss: 2,
};

function isForbiddenIconCodePoint(cp) {
  if (cp >= 0x1f000) return true;
  if (cp === 0xfe0f) return true;
  if (cp >= 0x2300 && cp <= 0x23ff) return true;
  if (cp >= 0x2600 && cp <= 0x26ff && cp !== 0x2605) return true;
  if (cp >= 0x2700 && cp <= 0x27bf && cp !== 0x2713 && cp !== 0x2715 && cp !== 0x2726) return true;
  if ((cp >= 0x27f0 && cp <= 0x27ff) || (cp >= 0x2900 && cp <= 0x2bff)) return true;
  if (
    cp === 0x21ba || cp === 0x21bb || cp === 0x21c4 || cp === 0x21c5
    || cp === 0x2261 || cp === 0x2295 || cp === 0x25ce || cp === 0x25c8
  ) {
    return true;
  }
  return false;
}

function findForbiddenIcon(text) {
  for (const ch of String(text || '')) {
    const cp = ch.codePointAt(0);
    if (isForbiddenIconCodePoint(cp)) {
      return `U+${cp.toString(16).toUpperCase().padStart(4, '0')}`;
    }
  }
  return null;
}

function runDubbingCli(args, extraEnv = {}) {
  const env = { ...process.env };
  delete env.ELEVENLABS_API_KEY;
  Object.assign(env, extraEnv);
  return spawnSync(process.execPath, [SCRIPT_PATH, ...args], {
    cwd: REPO_ROOT,
    env,
    encoding: 'utf8',
    timeout: 15000,
  });
}

function listVoiceAudioFiles() {
  if (!fs.existsSync(VOICES_DIR)) return [];
  return fs.readdirSync(VOICES_DIR)
    .filter((name) => !name.endsWith('.meta'))
    .sort();
}

test('voice_lines_manifest.json matches schemaVersion 1, 7 languages, 14/14 ElevenLabs profiles, and 28x7=196 clean clips', () => {
  const raw = fs.readFileSync(MANIFEST_PATH, 'utf8');
  assert.ok(!raw.includes('\r'), 'Manifest must use pure LF line endings');
  assert.equal(findForbiddenIcon(raw), null, 'Manifest must contain zero emojis or forbidden icon glyphs');

  const manifest = JSON.parse(raw);
  assert.equal(manifest.schemaVersion, 1);
  assert.equal(manifest.resourcesPrefix, 'Audio/Voices/');
  assert.equal(manifest.outputExtension, '.mp3');
  assert.deepEqual(manifest.languages, EXPECTED_LANGUAGES);

  // 14/14 profile parity with Server/elevenlabs_voice.mjs
  const canonicalKeys = Object.keys(CHARACTER_VOICE_PROFILES).sort();
  assert.equal(canonicalKeys.length, 14);
  assert.equal(manifest.profiles.length, 14);
  const manifestKeys = manifest.profiles.map((p) => p.key).sort();
  assert.deepEqual(manifestKeys, canonicalKeys);

  for (const entry of manifest.profiles) {
    const canonical = CHARACTER_VOICE_PROFILES[entry.key];
    for (const field of ['characterId', 'gender', 'voiceId', 'stability', 'similarityBoost', 'style']) {
      assert.equal(
        entry[field],
        canonical[field],
        `Profile "${entry.key}".${field} diverged from Server/elevenlabs_voice.mjs`,
      );
    }
  }

  // 28 lines across all 12 expected scenes -> 196 planned clips
  assert.equal(manifest.lines.length, 28);
  assert.equal(manifest.lines.length * manifest.languages.length, 196);

  const sceneCounts = {};
  const seenStems = new Set();
  const existingFiles = listVoiceAudioFiles();
  const existingFileSetLower = new Set(existingFiles.map((f) => f.toLowerCase()));
  const existingStemSetLower = new Set(
    existingFiles.map((f) => f.replace(/\.[^.]+$/, '').toLowerCase()),
  );

  for (const line of manifest.lines) {
    assert.match(line.id, /^[a-z0-9_]+$/);
    assert.match(line.scene, /^[a-z0-9_]+$/);
    const expectedStem = `vo_${line.scene}_${line.id}`;
    assert.equal(line.outputStem, expectedStem);
    assert.ok(!seenStems.has(expectedStem), `Duplicate outputStem: ${expectedStem}`);
    seenStems.add(expectedStem);

    assert.ok(
      Object.prototype.hasOwnProperty.call(CHARACTER_VOICE_PROFILES, line.profileId),
      `Unknown profileId "${line.profileId}" in line ${expectedStem}`,
    );

    sceneCounts[line.scene] = (sceneCounts[line.scene] || 0) + 1;

    for (const lang of EXPECTED_LANGUAGES) {
      const text = line.text[lang];
      assert.equal(typeof text, 'string', `${expectedStem}.text.${lang} must be a string`);
      assert.ok(text.trim().length > 0, `${expectedStem}.text.${lang} must be non-empty`);
      assert.ok(sanitizeSpeechText(text).length > 0, `${expectedStem}.text.${lang} empty after sanitizeSpeechText`);
      assert.equal(findForbiddenIcon(text), null, `${expectedStem}.text.${lang} contains forbidden emoji/icon`);
      assert.ok(!/^(?:syraa|syron)\s*[:\uFF1A]/i.test(text.trim()), `${expectedStem}.text.${lang} must not have SYRON/SYRAA prefix`);

      const plannedStem = `${expectedStem}_${lang}`;
      const plannedFile = `${plannedStem}.mp3`;
      assert.ok(
        !existingFileSetLower.has(plannedFile.toLowerCase()),
        `Filename collision with existing voice asset: ${plannedFile}`,
      );
      assert.ok(
        !existingStemSetLower.has(plannedStem.toLowerCase()),
        `Audio stem collision with existing voice asset: ${plannedStem}`,
      );
    }
  }

  assert.deepEqual(sceneCounts, EXPECTED_SCENE_COUNTS);
});

test('generate_voice_dubbing.mjs --dry-run validates 14/14 profiles and reports wouldGenerate=196', () => {
  const res = runDubbingCli(['--dry-run']);
  assert.equal(res.status, 0, `stderr:\n${res.stderr}\nstdout:\n${res.stdout}`);
  assert.match(res.stdout, /Profiles verified:\s*14\/14/);
  assert.match(res.stdout, /Lines in manifest:\s*28\s*\(196 total clips across 7 languages\)/);
  assert.match(res.stdout, /Dry-run complete:.*wouldGenerate=196,\s*failed=0/);
});

test('generate_voice_dubbing.mjs --lang=br --limit=3 --dry-run selects exactly 3 Brazilian Portuguese clips', () => {
  const res = runDubbingCli(['--lang=br', '--limit=3', '--dry-run']);
  assert.equal(res.status, 0, `stderr:\n${res.stderr}\nstdout:\n${res.stdout}`);
  assert.match(res.stdout, /Filter -> langs=br\b/);
  assert.match(res.stdout, /limit=3\b/);
  assert.match(res.stdout, /Selected clips:\s*3\b/);
  assert.match(res.stdout, /Dry-run complete:.*wouldGenerate=3,\s*failed=0/);
});

test('generate_voice_dubbing.mjs rejects unsupported --lang=xx with exit code 1', () => {
  const res = runDubbingCli(['--lang=xx', '--dry-run']);
  assert.equal(res.status, 1);
  assert.match(res.stderr, /Unsupported language\s*"xx"/i);
});

test('generate_voice_dubbing.mjs live mode fails cleanly with exit 1 when ELEVENLABS_API_KEY is unset and writes zero mock files', () => {
  const voicesBefore = listVoiceAudioFiles();
  const tmpOutDir = fs.mkdtempSync(path.join(os.tmpdir(), 'pd-vo-live-test-'));
  try {
    const res = runDubbingCli(['--lang=br', '--limit=1', `--out-dir=${tmpOutDir}`]);
    assert.equal(res.status, 1);
    assert.match(res.stderr, /ELEVENLABS_API_KEY/i);
    assert.deepEqual(fs.readdirSync(tmpOutDir), [], 'No mock files may be written to --out-dir');
    assert.deepEqual(listVoiceAudioFiles(), voicesBefore, 'No mock files may be written to Resources/Audio/Voices');
  } finally {
    fs.rmSync(tmpOutDir, { recursive: true, force: true });
  }
});
