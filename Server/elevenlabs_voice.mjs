// ==============================================================================
// PLANET DISCOVER — ElevenLabs Voice Synthesis Backend Service
// Gera e faz cache em disco de falas dos personagens (PT-BR / Multilingual v2)
// ==============================================================================
import fs from 'node:fs/promises';
import path from 'node:path';
import crypto from 'node:crypto';
import { fileURLToPath } from 'node:url';

const __dirname = path.dirname(fileURLToPath(import.meta.url));
const ENV_PATH = path.join(__dirname, '.env');
const CACHE_DIR = path.join(__dirname, 'data', 'voice_cache');
const ELEVENLABS_BASE_URL = 'https://api.elevenlabs.io/v1';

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

let _envLoaded = false;

export async function loadDotEnv() {
  if (_envLoaded) return;
  _envLoaded = true;
  try {
    const raw = await fs.readFile(ENV_PATH, 'utf8');
    for (const line of raw.split(/\r?\n/)) {
      const trimmed = line.trim();
      if (!trimmed || trimmed.startsWith('#')) continue;
      const eq = trimmed.indexOf('=');
      if (eq <= 0) continue;
      const key = trimmed.slice(0, eq).trim();
      const val = trimmed.slice(eq + 1).trim();
      if (!process.env[key]) {
        process.env[key] = val;
      }
    }
  } catch {
    // .env opcional se já estiver definido em process.env
  }
}

export async function getApiKey() {
  await loadDotEnv();
  return process.env.ELEVENLABS_API_KEY || '';
}

export async function listElevenLabsVoices() {
  const apiKey = await getApiKey();
  if (!apiKey) {
    throw new Error('ELEVENLABS_API_KEY não configurada no servidor.');
  }

  const res = await fetch(`${ELEVENLABS_BASE_URL}/voices`, {
    method: 'GET',
    headers: { 'xi-api-key': apiKey },
  });

  if (!res.ok) {
    const detail = await res.text();
    throw new Error(`ElevenLabs /voices falhou (${res.status}): ${detail}`);
  }

  const data = await res.json();
  return (data.voices || []).map((v) => ({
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

export async function synthesizeCharacterSpeech({
  characterId = 'hero_captain',
  text,
  voiceId = null,
  modelId = null,
  stability = null,
  similarityBoost = null,
  style = null,
  saveAsUnityAssetName = null,
}) {
  const spokenText = sanitizeSpeechText(text);
  if (!spokenText) {
    throw new Error('Campo "text" é obrigatório para gerar fala.');
  }

  const apiKey = await getApiKey();
  if (!apiKey) {
    throw new Error('ELEVENLABS_API_KEY não configurada no servidor.');
  }

  const profile = resolveVoiceProfile(characterId);
  const resolvedCharacterId = profile.characterId;
  const resolvedVoiceId = voiceId || profile.voiceId;
  const resolvedModelId = modelId || process.env.ELEVENLABS_DEFAULT_MODEL || 'eleven_multilingual_v2';
  const resolvedStability = stability ?? profile.stability;
  const resolvedSimilarity = similarityBoost ?? profile.similarityBoost;
  const resolvedStyle = style ?? profile.style;

  const cacheKey = buildVoiceCacheKey({
    voiceId: resolvedVoiceId,
    modelId: resolvedModelId,
    text: spokenText,
    stability: resolvedStability,
    similarityBoost: resolvedSimilarity,
    style: resolvedStyle,
  });

  await fs.mkdir(CACHE_DIR, { recursive: true });
  const cacheFile = path.join(CACHE_DIR, `${resolvedCharacterId}_${cacheKey}.mp3`);

  let audioBuffer = null;
  let fromCache = false;
  try {
    audioBuffer = await fs.readFile(cacheFile);
    fromCache = true;
  } catch {
    // Cache miss -> chama ElevenLabs
  }

  if (!audioBuffer) {
    const response = await fetch(`${ELEVENLABS_BASE_URL}/text-to-speech/${encodeURIComponent(resolvedVoiceId)}`, {
      method: 'POST',
      headers: {
        'xi-api-key': apiKey,
        'Content-Type': 'application/json',
        Accept: 'audio/mpeg',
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
    });

    if (!response.ok) {
      const errText = await response.text();
      throw new Error(`ElevenLabs TTS falhou (${response.status}): ${errText}`);
    }

    const arrayBuf = await response.arrayBuffer();
    audioBuffer = Buffer.from(arrayBuf);
    await fs.writeFile(cacheFile, audioBuffer);
  }

  let unityAssetPath = null;
  if (saveAsUnityAssetName) {
    const safeName = saveAsUnityAssetName.replace(/[^a-zA-Z0-9_\-]/g, '_');
    const unityVoicesDir = path.resolve(__dirname, '..', 'Game', 'Assets', 'Resources', 'Audio', 'Voices');
    await fs.mkdir(unityVoicesDir, { recursive: true });
    unityAssetPath = path.join(unityVoicesDir, `${safeName}.mp3`);
    await fs.writeFile(unityAssetPath, audioBuffer);
  }

  return {
    audioBuffer,
    fromCache,
    cacheKey,
    characterId: resolvedCharacterId,
    voiceId: resolvedVoiceId,
    modelId: resolvedModelId,
    unityAssetPath,
  };
}
