#!/usr/bin/env node
// ==============================================================================
// PLANET DISCOVER — Production Voice Dubbing Manifest Validator & Generator CLI
// Pure Node 22 ESM (zero extra npm dependencies).
// Reads ELEVENLABS_API_KEY from process.env or Server/.env (never prints key!).
// Default safe usage: node Server/scripts/generate_voice_dubbing.mjs --dry-run
// ==============================================================================
import fs from 'node:fs';
import fsp from 'node:fs/promises';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import {
  CHARACTER_VOICE_PROFILES,
  getApiKey,
  sanitizeSpeechText,
} from '../elevenlabs_voice.mjs';

const __dirname = path.dirname(fileURLToPath(import.meta.url));
const REPO_ROOT = path.resolve(__dirname, '..', '..');
const DEFAULT_MANIFEST_PATH = path.resolve(__dirname, '..', 'catalog', 'voice_lines_manifest.json');
const ELEVENLABS_BASE_URL = 'https://api.elevenlabs.io/v1';
const EXPECTED_LANGUAGES = ['br', 'pt', 'en', 'fr', 'al', 'ch', 'ar'];
const MIN_PRIORITY_LINES = 24;
const STEM_REGEX = /^vo_[a-z0-9_]+$/;
const ID_REGEX = /^[a-z0-9_]+$/;
const REQUEST_SPACING_MS = 150;

function printUsage() {
  console.log([
    'Usage: node Server/scripts/generate_voice_dubbing.mjs [options]',
    '',
    'Options:',
    '  --dry-run             Validate manifest and report existing vs missing clips without calling ElevenLabs',
    '  --lang=<code>         Filter by language code (br, pt, en, fr, al, ch, ar; comma-separated allowed)',
    '  --profile=<id>        Filter by profileId from Server/elevenlabs_voice.mjs',
    '  --limit=<n>           Maximum number of clips to select/process (positive integer)',
    '  --force               Regenerate clips even if target .mp3 already exists',
    '  --manifest=<path>     Override path to voice_lines_manifest.json',
    '  --out-dir=<path>      Override output directory for generated .mp3 clips',
    '  --help, -h            Show this help message',
  ].join('\n'));
}

function parseCliArgs(argv) {
  const opts = {
    dryRun: false,
    force: false,
    langs: null,
    profile: null,
    limit: null,
    manifestPath: DEFAULT_MANIFEST_PATH,
    outDirOverride: null,
    help: false,
  };

  for (const arg of argv) {
    if (arg === '--dry-run') {
      opts.dryRun = true;
    } else if (arg === '--force') {
      opts.force = true;
    } else if (arg === '--help' || arg === '-h') {
      opts.help = true;
    } else if (arg.startsWith('--lang=')) {
      const raw = arg.slice('--lang='.length).trim().toLowerCase();
      if (!raw) throw new Error('Flag --lang requires a non-empty language code.');
      const parts = raw.split(',').map((s) => s.trim()).filter(Boolean);
      if (parts.length === 0) throw new Error('Flag --lang requires at least one valid language code.');
      opts.langs = [...new Set(parts)];
    } else if (arg.startsWith('--profile=')) {
      const raw = arg.slice('--profile='.length).trim().toLowerCase();
      if (!raw) throw new Error('Flag --profile requires a non-empty profile id.');
      opts.profile = raw;
    } else if (arg.startsWith('--limit=')) {
      const raw = arg.slice('--limit='.length).trim();
      if (!/^\d+$/.test(raw)) throw new Error(`Flag --limit must be a positive integer, got "${raw}".`);
      const parsed = Number.parseInt(raw, 10);
      if (!Number.isSafeInteger(parsed) || parsed < 1) {
        throw new Error(`Flag --limit must be >= 1, got "${raw}".`);
      }
      opts.limit = parsed;
    } else if (arg.startsWith('--manifest=')) {
      const raw = arg.slice('--manifest='.length).trim();
      if (!raw) throw new Error('Flag --manifest requires a file path.');
      opts.manifestPath = path.resolve(raw);
    } else if (arg.startsWith('--out-dir=')) {
      const raw = arg.slice('--out-dir='.length).trim();
      if (!raw) throw new Error('Flag --out-dir requires a directory path.');
      opts.outDirOverride = path.resolve(raw);
    } else {
      throw new Error(`Unknown CLI argument: ${arg}`);
    }
  }

  return opts;
}

function isForbiddenIconCodePoint(cp) {
  if (cp >= 0x1F000) return true;
  if (cp === 0xFE0F) return true;
  if (cp >= 0x2300 && cp <= 0x23FF) return true;
  if (cp >= 0x2600 && cp <= 0x26FF && cp !== 0x2605) return true;
  if (cp >= 0x2700 && cp <= 0x27BF && cp !== 0x2713 && cp !== 0x2715 && cp !== 0x2726) return true;
  if ((cp >= 0x27F0 && cp <= 0x27FF) || (cp >= 0x2900 && cp <= 0x2BFF)) return true;
  if (
    cp === 0x21BA || cp === 0x21BB || cp === 0x21C4 || cp === 0x21C5 ||
    cp === 0x2261 || cp === 0x2295 || cp === 0x25CE || cp === 0x25C8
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

function validateManifest(manifest) {
  const errors = [];
  if (!manifest || typeof manifest !== 'object' || Array.isArray(manifest)) {
    return { errors: ['Manifest root must be a JSON object.'], profileMap: new Map() };
  }

  if (manifest.schemaVersion !== 1) {
    errors.push(`schemaVersion must be 1, got ${JSON.stringify(manifest.schemaVersion)}.`);
  }
  if (manifest.resourcesPrefix !== 'Audio/Voices/') {
    errors.push(`resourcesPrefix must be "Audio/Voices/", got ${JSON.stringify(manifest.resourcesPrefix)}.`);
  }
  if (manifest.outputExtension !== '.mp3') {
    errors.push(`outputExtension must be ".mp3", got ${JSON.stringify(manifest.outputExtension)}.`);
  }
  if (!Array.isArray(manifest.languages) || manifest.languages.length !== EXPECTED_LANGUAGES.length) {
    errors.push(`languages must contain exactly ${EXPECTED_LANGUAGES.length} entries: ${EXPECTED_LANGUAGES.join(', ')}.`);
  } else {
    for (let i = 0; i < EXPECTED_LANGUAGES.length; i++) {
      if (manifest.languages[i] !== EXPECTED_LANGUAGES[i]) {
        errors.push(`languages[${i}] must be "${EXPECTED_LANGUAGES[i]}", got ${JSON.stringify(manifest.languages[i])}.`);
      }
    }
  }

  const profileMap = new Map();
  const knownProfileKeys = Object.keys(CHARACTER_VOICE_PROFILES);

  if (!Array.isArray(manifest.profiles) || manifest.profiles.length === 0) {
    errors.push('profiles must be a non-empty array matching Server/elevenlabs_voice.mjs.');
  } else {
    for (let i = 0; i < manifest.profiles.length; i++) {
      const entry = manifest.profiles[i];
      if (!entry || typeof entry !== 'object') {
        errors.push(`profiles[${i}] must be an object.`);
        continue;
      }
      const key = String(entry.key || '').trim();
      if (!key) {
        errors.push(`profiles[${i}].key is required.`);
        continue;
      }
      if (profileMap.has(key)) {
        errors.push(`Duplicate profile key "${key}" in manifest.profiles.`);
        continue;
      }
      if (!Object.prototype.hasOwnProperty.call(CHARACTER_VOICE_PROFILES, key)) {
        errors.push(`Profile "${key}" does not exist in Server/elevenlabs_voice.mjs CHARACTER_VOICE_PROFILES.`);
        continue;
      }
      const canonical = CHARACTER_VOICE_PROFILES[key];
      for (const field of ['characterId', 'gender', 'voiceId', 'stability', 'similarityBoost', 'style']) {
        if (entry[field] !== canonical[field]) {
          errors.push(
            `profiles["${key}"].${field} mismatch: manifest=${JSON.stringify(entry[field])} vs elevenlabs_voice.mjs=${JSON.stringify(canonical[field])}.`
          );
        }
      }
      profileMap.set(key, canonical);
    }

    for (const key of knownProfileKeys) {
      if (!profileMap.has(key)) {
        errors.push(`Missing ElevenLabs profile key "${key}" in manifest.profiles.`);
      }
    }
  }

  if (!Array.isArray(manifest.lines) || manifest.lines.length < MIN_PRIORITY_LINES) {
    errors.push(`lines must be an array with at least ${MIN_PRIORITY_LINES} entries.`);
  } else {
    const seenStems = new Set();
    for (let i = 0; i < manifest.lines.length; i++) {
      const line = manifest.lines[i];
      if (!line || typeof line !== 'object') {
        errors.push(`lines[${i}] must be an object.`);
        continue;
      }
      const id = String(line.id || '').trim();
      const scene = String(line.scene || '').trim();
      const profileId = String(line.profileId || '').trim();
      const outputStem = String(line.outputStem || '').trim();
      const label = outputStem || `${scene}/${id}` || `lines[${i}]`;

      if (!ID_REGEX.test(id)) {
        errors.push(`${label}: invalid id "${id}" (expected lowercase ASCII [a-z0-9_]+).`);
      }
      if (!ID_REGEX.test(scene)) {
        errors.push(`${label}: invalid scene "${scene}" (expected lowercase ASCII [a-z0-9_]+).`);
      }
      const expectedStem = `vo_${scene}_${id}`;
      if (outputStem !== expectedStem || !STEM_REGEX.test(outputStem)) {
        errors.push(`${label}: outputStem "${outputStem}" must equal "${expectedStem}" and match ${STEM_REGEX}.`);
      }
      if (seenStems.has(outputStem)) {
        errors.push(`${label}: duplicate outputStem "${outputStem}".`);
      }
      seenStems.add(outputStem);

      if (!Object.prototype.hasOwnProperty.call(CHARACTER_VOICE_PROFILES, profileId)) {
        errors.push(`${label}: profileId "${profileId}" is not defined in Server/elevenlabs_voice.mjs.`);
      } else if (!profileMap.has(profileId)) {
        errors.push(`${label}: profileId "${profileId}" is missing from manifest.profiles.`);
      }

      if (!line.text || typeof line.text !== 'object' || Array.isArray(line.text)) {
        errors.push(`${label}: text must be an object containing all 7 language strings.`);
        continue;
      }

      for (const lang of EXPECTED_LANGUAGES) {
        const rawText = line.text[lang];
        if (typeof rawText !== 'string' || !rawText.trim()) {
          errors.push(`${label}: missing or empty text.${lang}.`);
          continue;
        }
        const cleaned = sanitizeSpeechText(rawText);
        if (!cleaned) {
          errors.push(`${label}: text.${lang} becomes empty after sanitizeSpeechText.`);
        }
        const badGlyph = findForbiddenIcon(rawText);
        if (badGlyph) {
          errors.push(`${label}: text.${lang} contains forbidden emoji/icon code point ${badGlyph}.`);
        }
        if (/^(?:syraa|syron)\s*[:\uFF1A]/i.test(rawText.trim())) {
          errors.push(`${label}: text.${lang} should not start with a SYRON/SYRAA prefix.`);
        }
      }
    }
  }

  return { errors, profileMap };
}

function findNonMp3Siblings(outDir, stemWithLang) {
  const hits = [];
  for (const ext of ['.ogg', '.wav', '.m4a', '.flac']) {
    const candidate = path.join(outDir, `${stemWithLang}${ext}`);
    if (fs.existsSync(candidate)) {
      hits.push(path.basename(candidate));
    }
  }
  return hits;
}

function sleep(ms) {
  return new Promise((resolve) => setTimeout(resolve, ms));
}

async function synthesizeClipToFile({ apiKey, profile, modelId, spokenText, targetPath }) {
  const response = await fetch(
    `${ELEVENLABS_BASE_URL}/text-to-speech/${encodeURIComponent(profile.voiceId)}`,
    {
      method: 'POST',
      headers: {
        'xi-api-key': apiKey,
        'Content-Type': 'application/json',
        Accept: 'audio/mpeg',
      },
      body: JSON.stringify({
        text: spokenText,
        model_id: modelId,
        voice_settings: {
          stability: profile.stability,
          similarity_boost: profile.similarityBoost,
          style: profile.style,
          use_speaker_boost: true,
        },
      }),
    }
  );

  if (!response.ok) {
    const detail = (await response.text()).slice(0, 400);
    throw new Error(`ElevenLabs TTS failed (HTTP ${response.status}): ${detail}`);
  }

  const audioBuffer = Buffer.from(await response.arrayBuffer());
  if (audioBuffer.length === 0) {
    throw new Error('ElevenLabs TTS returned an empty audio payload.');
  }

  const tmpPath = `${targetPath}.tmp-${process.pid}-${Date.now()}`;
  try {
    await fsp.writeFile(tmpPath, audioBuffer);
    await fsp.rename(tmpPath, targetPath);
  } catch (err) {
    await fsp.unlink(tmpPath).catch(() => {});
    throw err;
  }

  return audioBuffer.length;
}

async function main() {
  const opts = parseCliArgs(process.argv.slice(2));
  if (opts.help) {
    printUsage();
    return;
  }

  const manifestRaw = await fsp.readFile(opts.manifestPath, 'utf8');
  const manifest = JSON.parse(manifestRaw);
  const { errors, profileMap } = validateManifest(manifest);

  if (errors.length > 0) {
    console.error(`[voice-dubbing] Manifest validation failed (${errors.length} error(s)):`);
    for (const err of errors) {
      console.error(`  - ${err}`);
    }
    process.exitCode = 1;
    return;
  }

  const activeLangs = opts.langs ?? manifest.languages;
  for (const lang of activeLangs) {
    if (!EXPECTED_LANGUAGES.includes(lang)) {
      throw new Error(`Unsupported language "${lang}". Allowed: ${EXPECTED_LANGUAGES.join(', ')}.`);
    }
  }

  if (opts.profile && !Object.prototype.hasOwnProperty.call(CHARACTER_VOICE_PROFILES, opts.profile)) {
    throw new Error(
      `Unknown profile "${opts.profile}". Allowed: ${Object.keys(CHARACTER_VOICE_PROFILES).join(', ')}.`
    );
  }

  const outDir = opts.outDirOverride
    ? opts.outDirOverride
    : path.resolve(REPO_ROOT, manifest.outputDirectory || 'Game/Assets/Resources/Audio/Voices');
  const outputExt = manifest.outputExtension || '.mp3';
  const modelId = process.env.ELEVENLABS_DEFAULT_MODEL || manifest.defaultModelId || 'eleven_multilingual_v2';

  const allPlannedClips = [];
  for (const line of manifest.lines) {
    if (opts.profile && line.profileId !== opts.profile) continue;
    const profile = profileMap.get(line.profileId);
    for (const lang of activeLangs) {
      const stemWithLang = `${line.outputStem}_${lang}`;
      const targetPath = path.join(outDir, `${stemWithLang}${outputExt}`);
      const resourcePath = `${manifest.resourcesPrefix}${stemWithLang}`;
      const spokenText = sanitizeSpeechText(line.text[lang]);
      let exists = false;
      let existingBytes = 0;
      try {
        const stat = fs.statSync(targetPath);
        exists = stat.isFile() && stat.size > 0;
        existingBytes = exists ? stat.size : 0;
      } catch {
        exists = false;
      }
      const siblingConflicts = findNonMp3Siblings(outDir, stemWithLang);
      allPlannedClips.push({
        lineId: line.id,
        scene: line.scene,
        profileId: line.profileId,
        voiceId: profile.voiceId,
        profile,
        lang,
        outputStem: line.outputStem,
        stemWithLang,
        resourcePath,
        targetPath,
        spokenText,
        exists,
        existingBytes,
        siblingConflicts,
      });
    }
  }

  const selectedClips = opts.limit ? allPlannedClips.slice(0, opts.limit) : allPlannedClips;
  const existingCount = selectedClips.filter((c) => c.exists).length;
  const missingCount = selectedClips.length - existingCount;
  const willGenerateCount = opts.force ? selectedClips.length : missingCount;
  const collisionWarnings = selectedClips.filter((c) => c.siblingConflicts.length > 0);
  const totalManifestClips = manifest.lines.length * manifest.languages.length;

  console.log('[voice-dubbing] Manifest validation: OK');
  console.log(`[voice-dubbing] Mode: ${opts.dryRun ? 'DRY-RUN (no API calls, no files written)' : 'LIVE'}`);
  console.log(`[voice-dubbing] Manifest: ${opts.manifestPath}`);
  console.log(`[voice-dubbing] Output dir: ${outDir}`);
  console.log(`[voice-dubbing] Model: ${modelId}`);
  console.log(`[voice-dubbing] Profiles verified: ${profileMap.size}/${Object.keys(CHARACTER_VOICE_PROFILES).length}`);
  console.log(`[voice-dubbing] Lines in manifest: ${manifest.lines.length} (${totalManifestClips} total clips across ${manifest.languages.length} languages)`);
  console.log(`[voice-dubbing] Filter -> langs=${activeLangs.join(',')} profile=${opts.profile ?? 'all'} limit=${opts.limit ?? 'none'} force=${opts.force}`);
  console.log(`[voice-dubbing] Selected clips: ${selectedClips.length} (matched=${allPlannedClips.length}) | existing=${existingCount} | missing=${missingCount} | pending=${willGenerateCount}`);

  if (collisionWarnings.length > 0) {
    console.warn(`[voice-dubbing] Non-${outputExt} sibling asset warnings (${collisionWarnings.length}):`);
    for (const w of collisionWarnings) {
      console.warn(`  - ${w.stemWithLang}: found ${w.siblingConflicts.join(', ')}`);
    }
  }

  if (opts.dryRun) {
    for (const clip of selectedClips) {
      const state = clip.exists ? (opts.force ? 'OVERWRITE' : 'SKIP_EXISTS') : 'MISSING';
      const relTarget = path.relative(REPO_ROOT, clip.targetPath) || clip.targetPath;
      console.log(`  [${state}] ${clip.profileId} (${clip.lang}) -> ${relTarget} [${clip.resourcePath}]`);
    }
    console.log(`[voice-dubbing] Dry-run complete: existing=${existingCount}, missing=${missingCount}, wouldGenerate=${willGenerateCount}, failed=0.`);
    return;
  }

  const apiKey = await getApiKey();
  if (!apiKey) {
    console.error('[voice-dubbing] ERROR: ELEVENLABS_API_KEY is not set in process.env or Server/.env.');
    console.error('[voice-dubbing] Refusing live generation. Set ELEVENLABS_API_KEY or re-run with --dry-run.');
    process.exitCode = 1;
    return;
  }

  await fsp.mkdir(outDir, { recursive: true });

  let generated = 0;
  let skipped = 0;
  let failed = 0;

  for (let i = 0; i < selectedClips.length; i++) {
    const clip = selectedClips[i];
    if (clip.exists && !opts.force) {
      skipped++;
      console.log(`  [SKIP_EXISTS] ${clip.stemWithLang}${outputExt}`);
      continue;
    }

    try {
      const bytes = await synthesizeClipToFile({
        apiKey,
        profile: clip.profile,
        modelId,
        spokenText: clip.spokenText,
        targetPath: clip.targetPath,
      });
      generated++;
      console.log(`  [GENERATED] ${clip.stemWithLang}${outputExt} (${bytes} bytes)`);
      if (i + 1 < selectedClips.length) {
        await sleep(REQUEST_SPACING_MS);
      }
    } catch (err) {
      failed++;
      console.error(`  [FAILED] ${clip.stemWithLang}${outputExt}: ${err instanceof Error ? err.message : String(err)}`);
    }
  }

  console.log(`[voice-dubbing] Live run complete: generated=${generated}, skipped=${skipped}, failed=${failed}.`);
  if (failed > 0) {
    process.exitCode = 1;
  }
}

main().catch((err) => {
  console.error(`[voice-dubbing] FATAL: ${err instanceof Error ? err.message : String(err)}`);
  process.exitCode = 1;
});
