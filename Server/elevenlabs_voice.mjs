// ==============================================================================
// PLANET DISCOVER — ElevenLabs Voice Synthesis Backend Service
// Gera e faz cache em disco de falas dos personagens (PT-BR / Multilingual v2)
// ==============================================================================
import fs from 'node:fs';
import fsp from 'node:fs/promises';
import path from 'node:path';
import crypto from 'node:crypto';
import { fileURLToPath } from 'node:url';

const __dirname = path.dirname(fileURLToPath(import.meta.url));
const ENV_PATH = path.join(__dirname, '.env');
const CACHE_DIR = path.join(__dirname, 'data', 'voice_cache');
const ELEVENLABS_BASE_URL = 'https://api.elevenlabs.io/v1';
const DEFAULT_TIMEOUT_MS = 15000;

// Perfis padrão de voz dos personagens do Planet Discover (voice_ids verificados na conta ElevenLabs)
export const CHARACTER_VOICE_PROFILES = {
  hero_captain: {
    characterId: 'hero_captain',
    name: 'Kael (Capitão)',
    gender: 'male',
    voiceId: 'IKne3meq5aSn9XLyUdCD', // Charlie - Deep, Confident, Energetic
    stability: 0.45,
    similarityBoost: 0.78,
    style: 0.35,
  },
  hero_aria: {
    characterId: 'hero_aria',
    name: 'Aria (Bio-Maga)',
    gender: 'female',
    voiceId: 'EXAVITQu4vr4xnSDxMaL', // Sarah - Mature, Reassuring, Confident
    stability: 0.50,
    similarityBoost: 0.80,
    style: 0.30,
  },
  syraa_anu_ai: {
    characterId: 'syraa_anu_ai',
    name: 'SYRON (IA de ANU)',
    gender: 'male',
    voiceId: 'JBFqnCBsd6RMkjVDRZzb', // George - Warm, Captivating, Authoritative Male Voice
    stability: 0.54,
    similarityBoost: 0.82,
    style: 0.30,
  },
  syraa: {
    characterId: 'syraa_anu_ai',
    name: 'SYRON (IA de ANU)',
    gender: 'male',
    voiceId: 'JBFqnCBsd6RMkjVDRZzb', // George - Warm, Captivating, Authoritative Male Voice
    stability: 0.54,
    similarityBoost: 0.82,
    style: 0.30,
  },
  syron_anu_ai: {
    characterId: 'syraa_anu_ai',
    name: 'SYRON (IA de ANU)',
    gender: 'male',
    voiceId: 'JBFqnCBsd6RMkjVDRZzb', // George - Warm, Captivating, Authoritative Male Voice
    stability: 0.54,
    similarityBoost: 0.82,
    style: 0.30,
  },
  syron: {
    characterId: 'syraa_anu_ai',
    name: 'SYRON (IA de ANU)',
    gender: 'male',
    voiceId: 'JBFqnCBsd6RMkjVDRZzb', // George - Warm, Captivating, Authoritative Male Voice
    stability: 0.54,
    similarityBoost: 0.82,
    style: 0.30,
  },
  narrator: {
    characterId: 'narrator',
    name: 'Narrador Cósmico',
    gender: 'male',
    voiceId: 'JBFqnCBsd6RMkjVDRZzb', // George - Warm, Captivating Storyteller
    stability: 0.55,
    similarityBoost: 0.75,
    style: 0.25,
  },
  marshal: {
    characterId: 'marshal',
    name: 'Marechal da Frota',
    gender: 'male',
    voiceId: 'CwhRBWXzGAHq8TQ4Fs17', // Roger - Laid-Back, Casual, Resonant
    stability: 0.50,
    similarityBoost: 0.78,
    style: 0.30,
  },
  merchant: {
    characterId: 'merchant',
    name: 'Mercador Galáctico',
    gender: 'male',
    voiceId: 'N2lVS1w4EtoT3dr4eOWO', // Callum - Husky Trickster (Gurim Korr / Anão Mercador de Koor)
    stability: 0.48,
    similarityBoost: 0.80,
    style: 0.44,
  },
  enemy_boss: {
    characterId: 'enemy_boss',
    name: 'Arquiteto Sombrio / Colosso',
    gender: 'male',
    voiceId: 'CstacWqMhJQlnfLPxRG4', // Will - Deep (grave ressonante para chefes colossais)
    stability: 0.55,
    similarityBoost: 0.85,
    style: 0.35,
  },
  valerius_korr: {
    characterId: 'valerius_korr',
    name: 'Valerius Korr',
    gender: 'male',
    voiceId: 'CwhRBWXzGAHq8TQ4Fs17', // Roger - Resonant Veteran Mentor
    stability: 0.50,
    similarityBoost: 0.78,
    style: 0.30,
  },
  hero_prince_anu: {
    characterId: 'hero_prince_anu',
    name: 'Príncipe de ANU (Kael)',
    gender: 'male',
    voiceId: 'IKne3meq5aSn9XLyUdCD',
    stability: 0.45,
    similarityBoost: 0.78,
    style: 0.35,
  },
  hero_princess_anu: {
    characterId: 'hero_princess_anu',
    name: 'Princesa de ANU (Aelira)',
    gender: 'female',
    voiceId: 'EXAVITQu4vr4xnSDxMaL',
    stability: 0.50,
    similarityBoost: 0.80,
    style: 0.30,
  },
  cronicas_de_anu: {
    characterId: 'cronicas_de_anu',
    name: 'Crônicas de ANU',
    gender: 'male',
    voiceId: 'JBFqnCBsd6RMkjVDRZzb',
    stability: 0.55,
    similarityBoost: 0.75,
    style: 0.25,
  },
};

export function resolveVoiceProfile(characterId) {
  const key = String(characterId || '').trim().toLowerCase();
  if (
    key === 'syraa_anu_ai' ||
    key === 'syraa' ||
    key === 'syron_anu_ai' ||
    key === 'syron' ||
    key === 'tutorial' ||
    key === 'guide' ||
    key === 'anu_ai_guide' ||
    key.includes('syraa') ||
    key.includes('syron')
  ) {
    return CHARACTER_VOICE_PROFILES.syraa_anu_ai;
  }
  if (
    key === 'merchant' ||
    key === 'koor' ||
    key === 'gurim' ||
    key === 'dwarf' ||
    key === 'koor_dwarf' ||
    key === 'gurim_korr' ||
    key === 'dwarf_merchant' ||
    key === 'blacksmith' ||
    key === 'anao' ||
    key === 'anão' ||
    key === 'ferreiro' ||
    key === 'mercador'
  ) {
    return CHARACTER_VOICE_PROFILES.merchant;
  }
  if (Object.prototype.hasOwnProperty.call(CHARACTER_VOICE_PROFILES, key)) {
    return CHARACTER_VOICE_PROFILES[key];
  }
  return CHARACTER_VOICE_PROFILES.hero_captain;
}

export function sanitizeSpeechText(text) {
  if (text == null) return '';
  let cleaned = String(text).trim();
  if (!cleaned) return '';

  cleaned = cleaned.replace(/^(?:syraa|syron)\s*[:\uFF1A]\s*/i, '');
  cleaned = cleaned.replace(/[\[\]]/g, '');
  cleaned = cleaned.replace(/\s*[\u2192\u00B7]\s*/g, ', ');
  cleaned = cleaned.replace(/(?:\s*,\s*){2,}/g, ', ');
  cleaned = cleaned.replace(/\s+,/g, ',');
  cleaned = cleaned.replace(/,\s*([.!?])/g, '$1');
  cleaned = cleaned.replace(/^[,\s]+/, '');
  cleaned = cleaned.replace(/\s+/g, ' ').trim();
  return cleaned;
}

export function parseDotEnvText(content) {
  const result = {};
  if (content == null) return result;
  for (const line of String(content).split(/\r?\n/)) {
    const trimmed = line.trim();
    if (!trimmed || trimmed.startsWith('#')) continue;
    const eq = trimmed.indexOf('=');
    if (eq <= 0) continue;
    const key = trimmed.slice(0, eq).trim();
    if (!key) continue;
    let val = trimmed.slice(eq + 1).trim();
    if (
      val.length >= 2 &&
      ((val.startsWith('"') && val.endsWith('"')) ||
        (val.startsWith("'") && val.endsWith("'")))
    ) {
      val = val.slice(1, -1);
    }
    result[key] = val;
  }
  return result;
}

export function makeVoiceError(message, status = 500, code = 'voice_error') {
  const err = new Error(message);
  err.status = Number.isInteger(status) ? status : 500;
  err.code = String(code || 'voice_error');
  return err;
}

export function buildWavBufferFromPcm16(pcmBuffer, sampleRate = 24000, channels = 1) {
  const pcm = Buffer.isBuffer(pcmBuffer) ? pcmBuffer : Buffer.from(pcmBuffer || []);
  const rate = Math.max(1, Math.trunc(Number(sampleRate) || 24000));
  const ch = Math.max(1, Math.trunc(Number(channels) || 1));
  const bitsPerSample = 16;
  const blockAlign = ch * (bitsPerSample / 8);
  const byteRate = rate * blockAlign;
  const dataSize = pcm.length;

  const header = Buffer.alloc(44);
  header.write('RIFF', 0, 4, 'ascii');
  header.writeUInt32LE(36 + dataSize, 4);
  header.write('WAVE', 8, 4, 'ascii');
  header.write('fmt ', 12, 4, 'ascii');
  header.writeUInt32LE(16, 16);
  header.writeUInt16LE(1, 20);
  header.writeUInt16LE(ch, 22);
  header.writeUInt32LE(rate, 24);
  header.writeUInt32LE(byteRate, 28);
  header.writeUInt16LE(blockAlign, 32);
  header.writeUInt16LE(bitsPerSample, 34);
  header.write('data', 36, 4, 'ascii');
  header.writeUInt32LE(dataSize, 40);

  return Buffer.concat([header, pcm], 44 + dataSize);
}

let _envLoaded = false;

function loadDotEnvSync() {
  if (_envLoaded) return;
  _envLoaded = true;
  try {
    const raw = fs.readFileSync(ENV_PATH, 'utf8');
    const parsed = parseDotEnvText(raw);
    for (const [key, val] of Object.entries(parsed)) {
      if (!process.env[key]) {
        process.env[key] = val;
      }
    }
  } catch {
    // .env opcional se já estiver definido em process.env
  }
}

export async function loadDotEnv() {
  loadDotEnvSync();
}

export function getElevenLabsApiKey() {
  loadDotEnvSync();
  return String(process.env.ELEVENLABS_API_KEY || '').trim();
}

export function isElevenLabsConfigured() {
  return Boolean(getElevenLabsApiKey());
}

export async function getApiKey() {
  await loadDotEnv();
  return String(process.env.ELEVENLABS_API_KEY || '').trim();
}

function resolveTimeoutMs(options) {
  const raw = options?.timeoutMs ?? process.env.ELEVENLABS_TIMEOUT_MS;
  const parsed = Number(raw);
  return Number.isFinite(parsed) && parsed > 0 ? parsed : DEFAULT_TIMEOUT_MS;
}

function resolveApiKeyOption(options) {
  if (options && Object.prototype.hasOwnProperty.call(options, 'apiKey') && options.apiKey !== undefined) {
    return String(options.apiKey ?? '').trim();
  }
  return getElevenLabsApiKey();
}

function sanitizeErrorDetail(detail, apiKey) {
  let clean = String(detail || '');
  if (apiKey) {
    clean = clean.split(apiKey).join('[REDACTED]');
  }
  return clean.replace(/\s+/g, ' ').trim().slice(0, 200);
}

function mapUpstreamHttpError(status, label, rawDetail, apiKey) {
  if (status === 429) {
    return makeVoiceError(`ElevenLabs ${label} rate limited (HTTP 429).`, 429, 'voice_rate_limited');
  }
  if (status === 401 || status === 403) {
    return makeVoiceError(`ElevenLabs ${label} authentication failed (HTTP ${status}).`, 502, 'voice_upstream_auth');
  }
  const snippet = sanitizeErrorDetail(rawDetail, apiKey);
  const suffix = snippet ? `: ${snippet}` : '.';
  return makeVoiceError(`ElevenLabs ${label} failed (HTTP ${status})${suffix}`, 502, 'voice_upstream_error');
}

async function fetchElevenLabsWithTimeout(url, init, { fetchImpl, timeoutMs, apiKey, label, readBody }) {
  const fetchFn = fetchImpl || globalThis.fetch;
  const controller = new AbortController();
  let timedOut = false;
  const timer = setTimeout(() => {
    timedOut = true;
    controller.abort();
  }, timeoutMs);
  if (typeof timer.unref === 'function') timer.unref();

  try {
    const response = await fetchFn(url, {
      ...init,
      signal: controller.signal,
    });

    if (!response.ok) {
      const errText = await response.text().catch(() => '');
      throw mapUpstreamHttpError(response.status, label, errText, apiKey);
    }

    return await readBody(response);
  } catch (err) {
    if (err?.status && err?.code) {
      throw err;
    }
    if (timedOut || err?.name === 'AbortError' || controller.signal.aborted) {
      throw makeVoiceError(`ElevenLabs ${label} timed out after ${timeoutMs}ms.`, 504, 'voice_upstream_timeout');
    }
    throw makeVoiceError(
      `ElevenLabs ${label} network error: ${sanitizeErrorDetail(err?.message, apiKey) || 'request failed'}`,
      502,
      'voice_upstream_error',
    );
  } finally {
    clearTimeout(timer);
  }
}

export async function listElevenLabsVoices(options = {}) {
  const apiKey = resolveApiKeyOption(options);
  if (!apiKey) {
    throw makeVoiceError('ELEVENLABS_API_KEY não configurada no servidor.', 503, 'voice_not_configured');
  }

  const timeoutMs = resolveTimeoutMs(options);
  const data = await fetchElevenLabsWithTimeout(
    `${ELEVENLABS_BASE_URL}/voices`,
    {
      method: 'GET',
      headers: { 'xi-api-key': apiKey },
    },
    {
      fetchImpl: options.fetchImpl,
      timeoutMs,
      apiKey,
      label: '/voices',
      readBody: (res) => res.json(),
    },
  );

  return (data?.voices || []).map((v) => ({
    voiceId: v.voice_id,
    name: v.name,
    category: v.category,
    labels: v.labels || {},
  }));
}

export function buildVoiceCacheKey({ voiceId, modelId, text, stability, similarityBoost, style }) {
  const hash = crypto
    .createHash('sha256')
    .update(JSON.stringify({ voiceId, modelId, text, stability, similarityBoost, style }))
    .digest('hex')
    .slice(0, 24);
  return hash;
}

export async function synthesizeCharacterSpeech(payload = {}, options = {}) {
  const {
    characterId = 'hero_captain',
    text,
    voiceId = null,
    modelId = null,
    stability = null,
    similarityBoost = null,
    style = null,
    outputFormat = 'mp3',
    saveAsUnityAssetName = null,
  } = payload && typeof payload === 'object' ? payload : {};

  const spokenText = sanitizeSpeechText(text);
  if (!spokenText) {
    throw makeVoiceError('Campo "text" é obrigatório para gerar fala.', 400, 'missing_text');
  }

  const normalizedFormat = String(outputFormat || 'mp3').trim().toLowerCase();
  if (normalizedFormat !== 'mp3' && normalizedFormat !== 'wav') {
    throw makeVoiceError('Formato de áudio inválido. Use "mp3" ou "wav".', 400, 'invalid_output_format');
  }

  const apiKey = resolveApiKeyOption(options);
  if (!apiKey) {
    throw makeVoiceError('ELEVENLABS_API_KEY não configurada no servidor.', 503, 'voice_not_configured');
  }

  const profile = resolveVoiceProfile(characterId);
  const resolvedCharacterId = profile.characterId;
  const resolvedVoiceId = voiceId || profile.voiceId;
  const resolvedModelId = modelId || process.env.ELEVENLABS_DEFAULT_MODEL || 'eleven_multilingual_v2';
  const resolvedStability = stability ?? profile.stability;
  const resolvedSimilarity = similarityBoost ?? profile.similarityBoost;
  const resolvedStyle = style ?? profile.style;
  const isWav = normalizedFormat === 'wav';
  const extension = isWav ? 'wav' : 'mp3';
  const mimeType = isWav ? 'audio/wav' : 'audio/mpeg';

  const cacheKey = buildVoiceCacheKey({
    voiceId: resolvedVoiceId,
    modelId: resolvedModelId,
    text: spokenText,
    stability: resolvedStability,
    similarityBoost: resolvedSimilarity,
    style: resolvedStyle,
  });

  const resolvedCacheDir = options.cacheDir || CACHE_DIR;
  await fsp.mkdir(resolvedCacheDir, { recursive: true });
  const cacheFile = path.join(resolvedCacheDir, `${resolvedCharacterId}_${cacheKey}.${extension}`);

  let audioBuffer = null;
  let fromCache = false;
  try {
    const stat = await fsp.stat(cacheFile);
    if (stat.isFile() && stat.size > 0) {
      const cached = await fsp.readFile(cacheFile);
      if (cached.length > 0) {
        audioBuffer = cached;
        fromCache = true;
      } else {
        await fsp.unlink(cacheFile).catch(() => {});
      }
    } else if (stat.isFile()) {
      await fsp.unlink(cacheFile).catch(() => {});
    }
  } catch {
    // Cache miss -> chama ElevenLabs
  }

  if (!audioBuffer) {
    const timeoutMs = resolveTimeoutMs(options);
    const ttsUrl = isWav
      ? `${ELEVENLABS_BASE_URL}/text-to-speech/${encodeURIComponent(resolvedVoiceId)}?output_format=pcm_24000`
      : `${ELEVENLABS_BASE_URL}/text-to-speech/${encodeURIComponent(resolvedVoiceId)}`;
    const rawBuffer = await fetchElevenLabsWithTimeout(
      ttsUrl,
      {
        method: 'POST',
        headers: {
          'xi-api-key': apiKey,
          'Content-Type': 'application/json',
          Accept: isWav ? 'application/octet-stream' : 'audio/mpeg',
        },
        body: JSON.stringify({
          text: spokenText,
          model_id: resolvedModelId,
          voice_settings: {
            stability: resolvedStability,
            similarity_boost: resolvedSimilarity,
            style: resolvedStyle,
            use_speaker_boost: true,
          },
        }),
      },
      {
        fetchImpl: options.fetchImpl,
        timeoutMs,
        apiKey,
        label: 'TTS',
        readBody: async (res) => Buffer.from(await res.arrayBuffer()),
      },
    );

    if (!rawBuffer || rawBuffer.length === 0) {
      throw makeVoiceError('ElevenLabs retornou áudio vazio.', 502, 'voice_empty_audio');
    }

    audioBuffer = isWav ? buildWavBufferFromPcm16(rawBuffer, 24000, 1) : rawBuffer;

    const tmpPath = `${cacheFile}.${process.pid}.${Date.now()}.${crypto.randomBytes(4).toString('hex')}.tmp`;
    try {
      await fsp.writeFile(tmpPath, audioBuffer);
      fs.renameSync(tmpPath, cacheFile);
    } catch (writeErr) {
      await fsp.unlink(tmpPath).catch(() => {});
      throw writeErr;
    }
  }

  const allowAssetWrite =
    options.allowAssetWrite === true ||
    (options.allowAssetWrite === undefined && process.env.ELEVENLABS_ALLOW_ASSET_WRITE === '1');

  let unityAssetPath = null;
  if (saveAsUnityAssetName && allowAssetWrite) {
    const safeName = String(saveAsUnityAssetName).replace(/[^a-zA-Z0-9_\-]/g, '_');
    const unityVoicesDir = path.resolve(__dirname, '..', 'Game', 'Assets', 'Resources', 'Audio', 'Voices');
    await fsp.mkdir(unityVoicesDir, { recursive: true });
    unityAssetPath = path.join(unityVoicesDir, `${safeName}.${extension}`);
    const tmpAssetPath = `${unityAssetPath}.${process.pid}.${Date.now()}.${crypto.randomBytes(4).toString('hex')}.tmp`;
    try {
      await fsp.writeFile(tmpAssetPath, audioBuffer);
      fs.renameSync(tmpAssetPath, unityAssetPath);
    } catch (writeErr) {
      await fsp.unlink(tmpAssetPath).catch(() => {});
      throw writeErr;
    }
  }

  return {
    audioBuffer,
    fromCache,
    cacheKey,
    characterId: resolvedCharacterId,
    voiceId: resolvedVoiceId,
    modelId: resolvedModelId,
    mimeType,
    outputFormat: normalizedFormat,
    unityAssetPath,
  };
}
