import test from 'node:test';
import assert from 'node:assert/strict';
import fs from 'node:fs/promises';
import os from 'node:os';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import {
  buildWavBufferFromPcm16,
  isElevenLabsConfigured,
  listElevenLabsVoices,
  makeVoiceError,
  parseDotEnvText,
  resolveVoiceProfile,
  synthesizeCharacterSpeech,
} from '../elevenlabs_voice.mjs';
import { createMatchApp, createPvPServerState } from '../server.mjs';

const __dirname = path.dirname(fileURLToPath(import.meta.url));
const SERVER_DIR = path.resolve(__dirname, '..');
const SERVER_MJS_PATH = path.join(SERVER_DIR, 'server.mjs');
const UNITY_VOICES_DIR = path.resolve(SERVER_DIR, '..', 'Game', 'Assets', 'Resources', 'Audio', 'Voices');
const GEORGE_VOICE_ID = 'JBFqnCBsd6RMkjVDRZzb';
const FAKE_API_KEY = 'sk_test_fake_elevenlabs_secret_987654';

async function withTempCacheDir(fn) {
  const cacheDir = await fs.mkdtemp(path.join(os.tmpdir(), 'pd-voice-pipeline-'));
  try {
    return await fn(cacheDir);
  } finally {
    await fs.rm(cacheDir, { recursive: true, force: true });
  }
}

async function withEnvValue(key, value, fn) {
  const hadKey = Object.prototype.hasOwnProperty.call(process.env, key);
  const previous = process.env[key];
  if (value === undefined) delete process.env[key];
  else process.env[key] = value;
  try {
    return await fn();
  } finally {
    if (hadKey) process.env[key] = previous;
    else delete process.env[key];
  }
}

function makeFakeAudioResponse(bytes, headers = {}) {
  const buf = Buffer.from(bytes);
  return {
    ok: true,
    status: 200,
    headers: {
      get(name) {
        return headers[String(name).toLowerCase()] ?? null;
      },
    },
    async arrayBuffer() {
      return buf.buffer.slice(buf.byteOffset, buf.byteOffset + buf.byteLength);
    },
    async text() {
      return buf.toString('utf8');
    },
  };
}

function makeFakeErrorResponse(status, bodyText) {
  return {
    ok: false,
    status,
    async text() {
      return bodyText;
    },
    async arrayBuffer() {
      return Buffer.from(bodyText).buffer;
    },
  };
}

function makeHangingAbortFetch(abortMessage = 'The operation was aborted.') {
  return async (_url, init) => new Promise((_resolve, reject) => {
    // Keep the event loop ref'd like a real network socket since production timeout calls timer.unref().
    const socketKeepAlive = setTimeout(() => {}, 5000);
    init.signal.addEventListener('abort', () => {
      clearTimeout(socketKeepAlive);
      const abortErr = new Error(abortMessage);
      abortErr.name = 'AbortError';
      reject(abortErr);
    }, { once: true });
  });
}

function assertValidWavHeader(wavBuf, expectedPcm, expectedSampleRate = 24000, expectedChannels = 1) {
  const blockAlign = expectedChannels * 2;
  const byteRate = expectedSampleRate * blockAlign;
  assert.ok(Buffer.isBuffer(wavBuf), 'Expected WAV output to be a Buffer');
  assert.equal(wavBuf.length, 44 + expectedPcm.length);
  assert.equal(wavBuf.toString('ascii', 0, 4), 'RIFF');
  assert.equal(wavBuf.readUInt32LE(4), 36 + expectedPcm.length);
  assert.equal(wavBuf.toString('ascii', 8, 12), 'WAVE');
  assert.equal(wavBuf.toString('ascii', 12, 16), 'fmt ');
  assert.equal(wavBuf.readUInt32LE(16), 16);
  assert.equal(wavBuf.readUInt16LE(20), 1);
  assert.equal(wavBuf.readUInt16LE(22), expectedChannels);
  assert.equal(wavBuf.readUInt32LE(24), expectedSampleRate);
  assert.equal(wavBuf.readUInt32LE(28), byteRate);
  assert.equal(wavBuf.readUInt16LE(32), blockAlign);
  assert.equal(wavBuf.readUInt16LE(34), 16);
  assert.equal(wavBuf.toString('ascii', 36, 40), 'data');
  assert.equal(wavBuf.readUInt32LE(40), expectedPcm.length);
  assert.deepEqual(wavBuf.subarray(44), expectedPcm);
}

test('parseDotEnvText handles quotes, comments, CRLF, whitespace, equals in values, and nullish input', () => {
  const raw = [
    '# Full line comment',
    '   ',
    'PLAIN=value123',
    'DOUBLE_QUOTED = "hello world"',
    "SINGLE_QUOTED = 'secret=abc=='",
    '  SPACED_KEY  =   trimmed value   ',
    'MISMATCHED="starts_only',
    'EMPTY_VALUE=""',
    'SINGLE_QUOTE_CHAR="',
    'INVALID_LINE_NO_EQUALS',
    '=missing_key',
    '   # indented comment',
  ].join('\r\n');

  const parsed = parseDotEnvText(raw);
  assert.deepEqual(parsed, {
    PLAIN: 'value123',
    DOUBLE_QUOTED: 'hello world',
    SINGLE_QUOTED: 'secret=abc==',
    SPACED_KEY: 'trimmed value',
    MISMATCHED: '"starts_only',
    EMPTY_VALUE: '',
    SINGLE_QUOTE_CHAR: '"',
  });

  assert.deepEqual(parseDotEnvText(null), {});
  assert.deepEqual(parseDotEnvText(undefined), {});
  assert.deepEqual(parseDotEnvText(''), {});
});

test('makeVoiceError sets Error message, integer status, and code with safe defaults', () => {
  const err = makeVoiceError('Rate limit hit', 429, 'voice_rate_limited');
  assert.ok(err instanceof Error);
  assert.equal(err.message, 'Rate limit hit');
  assert.equal(err.status, 429);
  assert.equal(err.code, 'voice_rate_limited');

  const defaulted = makeVoiceError('Fallback');
  assert.equal(defaulted.status, 500);
  assert.equal(defaulted.code, 'voice_error');

  const badStatus = makeVoiceError('Bad status', '503', '');
  assert.equal(badStatus.status, 500);
  assert.equal(badStatus.code, 'voice_error');
});

test('isElevenLabsConfigured returns a boolean and never leaks the API key', async () => {
  // Use whitespace so loadDotEnvSync() cannot overwrite process.env if a local .env exists.
  await withEnvValue('ELEVENLABS_API_KEY', '   ', () => {
    const configured = isElevenLabsConfigured();
    assert.strictEqual(configured, false);
  });

  await withEnvValue('ELEVENLABS_API_KEY', FAKE_API_KEY, () => {
    const configured = isElevenLabsConfigured();
    assert.strictEqual(configured, true);
    assert.notEqual(String(configured), FAKE_API_KEY);
    assert.ok(!String(configured).includes('sk_test_'));
  });
});

test('buildWavBufferFromPcm16 emits valid RIFF/WAVE PCM16 LE headers and payload', () => {
  const pcmMono = Buffer.from([0x00, 0x00, 0x34, 0x12, 0xcc, 0xed, 0xff, 0x7f]);
  assertValidWavHeader(buildWavBufferFromPcm16(pcmMono), pcmMono, 24000, 1);

  const pcmStereo = Buffer.from([1, 2, 3, 4, 5, 6, 7, 8]);
  assertValidWavHeader(buildWavBufferFromPcm16(pcmStereo, 44100, 2), pcmStereo, 44100, 2);

  const emptyPcm = Buffer.alloc(0);
  assertValidWavHeader(buildWavBufferFromPcm16(emptyPcm, 16000, 1), emptyPcm, 16000, 1);

  const typedArray = new Uint8Array([0xaa, 0xbb, 0xcc, 0xdd]);
  assertValidWavHeader(buildWavBufferFromPcm16(typedArray, 24000, 1), Buffer.from(typedArray), 24000, 1);
});

test('synthesizeCharacterSpeech validates missing text, invalid outputFormat, and missing apiKey without calling fetch', async () => {
  await withTempCacheDir(async (cacheDir) => {
    let fetchCalls = 0;
    const fetchImpl = async () => {
      fetchCalls++;
      return makeFakeAudioResponse(Buffer.from('never'));
    };

    for (const badText of ['', '   ', 'SYRON:   ', null, undefined]) {
      await assert.rejects(
        () => synthesizeCharacterSpeech({ characterId: 'syron', text: badText }, { fetchImpl, cacheDir, apiKey: FAKE_API_KEY }),
        (err) => err.status === 400 && err.code === 'missing_text',
      );
    }

    await assert.rejects(
      () => synthesizeCharacterSpeech({ characterId: 'syron', text: 'Oi', outputFormat: 'flac' }, { fetchImpl, cacheDir, apiKey: FAKE_API_KEY }),
      (err) => err.status === 400 && err.code === 'invalid_output_format',
    );

    for (const emptyKey of ['', '   ']) {
      await assert.rejects(
        () => synthesizeCharacterSpeech({ characterId: 'syron', text: 'Oi' }, { fetchImpl, cacheDir, apiKey: emptyKey }),
        (err) => err.status === 503 && err.code === 'voice_not_configured',
      );
    }

    assert.equal(fetchCalls, 0);
  });
});

test('synthesizeCharacterSpeech maps upstream HTTP errors and redacts API key', async () => {
  await withTempCacheDir(async (cacheDir) => {
    const cases = [
      { upstreamStatus: 429, body: `Quota exceeded for ${FAKE_API_KEY}`, status: 429, code: 'voice_rate_limited' },
      { upstreamStatus: 401, body: `Invalid key ${FAKE_API_KEY}`, status: 502, code: 'voice_upstream_auth' },
      { upstreamStatus: 403, body: `Forbidden ${FAKE_API_KEY}`, status: 502, code: 'voice_upstream_auth' },
      { upstreamStatus: 500, body: `Server failure echoing ${FAKE_API_KEY}`, status: 502, code: 'voice_upstream_error' },
    ];

    for (let i = 0; i < cases.length; i++) {
      const c = cases[i];
      const fetchImpl = async () => makeFakeErrorResponse(c.upstreamStatus, c.body);
      await assert.rejects(
        () => synthesizeCharacterSpeech(
          { characterId: 'syron', text: `Falha upstream caso ${i}` },
          { fetchImpl, cacheDir, apiKey: FAKE_API_KEY },
        ),
        (err) => {
          assert.equal(err.status, c.status);
          assert.equal(err.code, c.code);
          assert.ok(!err.message.includes(FAKE_API_KEY), `Error message leaked api key for HTTP ${c.upstreamStatus}`);
          return true;
        },
      );
    }

    assert.deepEqual(await fs.readdir(cacheDir), []);
  });
});

test('synthesizeCharacterSpeech returns 504 voice_upstream_timeout on abort/timeout', async () => {
  await withTempCacheDir(async (cacheDir) => {
    const fetchImpl = makeHangingAbortFetch('The operation was aborted.');

    await assert.rejects(
      () => synthesizeCharacterSpeech(
        { characterId: 'syron', text: 'Teste de timeout do sintetizador.' },
        { fetchImpl, cacheDir, apiKey: FAKE_API_KEY, timeoutMs: 25 },
      ),
      (err) => err.status === 504 && err.code === 'voice_upstream_timeout',
    );

    assert.deepEqual(await fs.readdir(cacheDir), []);
  });
});

test('synthesizeCharacterSpeech rejects empty audio body in mp3 and wav modes without caching', async () => {
  await withTempCacheDir(async (cacheDir) => {
    const fetchImpl = async () => makeFakeAudioResponse(Buffer.alloc(0));

    for (const outputFormat of ['mp3', 'wav']) {
      await assert.rejects(
        () => synthesizeCharacterSpeech(
          { characterId: 'syron', text: 'Audio vazio teste.', outputFormat },
          { fetchImpl, cacheDir, apiKey: FAKE_API_KEY },
        ),
        (err) => err.status === 502 && err.code === 'voice_empty_audio',
      );
    }

    assert.deepEqual(await fs.readdir(cacheDir), []);
  });
});

test('synthesizeCharacterSpeech rejects 0-byte cached mp3, regenerates atomically without leftover .tmp files, and caches subsequent calls', async () => {
  await withTempCacheDir(async (cacheDir) => {
    const payload = { characterId: 'syron', text: 'Pressione TAB para abrir o mapa.' };
    const expectedAudio = Buffer.from([0x49, 0x44, 0x33, 0x03, 0x00, 0x00, 0x01, 0x02, 0x03]);
    let fetchCalls = 0;

    const firstFetch = async () => {
      fetchCalls++;
      return makeFakeAudioResponse(expectedAudio);
    };

    // Prime once to learn exact cache file path, then corrupt it to 0 bytes.
    const primed = await synthesizeCharacterSpeech(payload, { fetchImpl: firstFetch, cacheDir, apiKey: FAKE_API_KEY });
    assert.equal(primed.fromCache, false);
    assert.equal(primed.mimeType, 'audio/mpeg');
    assert.equal(primed.outputFormat, 'mp3');
    const cacheFile = path.join(cacheDir, `${primed.characterId}_${primed.cacheKey}.mp3`);
    await fs.writeFile(cacheFile, Buffer.alloc(0));
    assert.equal((await fs.stat(cacheFile)).size, 0);

    fetchCalls = 0;
    const regenerated = await synthesizeCharacterSpeech(payload, { fetchImpl: firstFetch, cacheDir, apiKey: FAKE_API_KEY });
    assert.equal(regenerated.fromCache, false);
    assert.equal(fetchCalls, 1);
    assert.deepEqual(regenerated.audioBuffer, expectedAudio);
    assert.deepEqual(await fs.readFile(cacheFile), expectedAudio);

    const files = await fs.readdir(cacheDir);
    assert.deepEqual(files, [path.basename(cacheFile)]);
    assert.ok(files.every((name) => !name.endsWith('.tmp')), `Unexpected leftover .tmp files: ${files.join(', ')}`);

    const cached = await synthesizeCharacterSpeech(payload, { fetchImpl: firstFetch, cacheDir, apiKey: FAKE_API_KEY });
    assert.equal(cached.fromCache, true);
    assert.equal(fetchCalls, 1);
    assert.deepEqual(cached.audioBuffer, expectedAudio);
  });
});

test('synthesizeCharacterSpeech outputFormat wav requests pcm_24000, returns valid RIFF/WAVE audio/wav, and hits wav cache', async () => {
  await withTempCacheDir(async (cacheDir) => {
    const pcmBytes = Buffer.from([0x10, 0x00, 0x20, 0x00, 0xfe, 0xff, 0x01, 0x00, 0x40, 0x02]);
    const calls = [];
    const fetchImpl = async (url, init) => {
      calls.push({ url, init });
      return makeFakeAudioResponse(pcmBytes);
    };

    const payload = { characterId: 'syron', text: 'Rota segura confirmada.', outputFormat: 'wav' };
    const first = await synthesizeCharacterSpeech(payload, { fetchImpl, cacheDir, apiKey: FAKE_API_KEY });
    assert.equal(first.fromCache, false);
    assert.equal(first.mimeType, 'audio/wav');
    assert.equal(first.outputFormat, 'wav');
    assertValidWavHeader(first.audioBuffer, pcmBytes, 24000, 1);
    assert.equal(calls.length, 1);
    assert.ok(calls[0].url.includes(`/text-to-speech/${GEORGE_VOICE_ID}?output_format=pcm_24000`));
    assert.equal(calls[0].init.headers.Accept, 'application/octet-stream');

    const files = await fs.readdir(cacheDir);
    assert.deepEqual(files, [`${first.characterId}_${first.cacheKey}.wav`]);

    const second = await synthesizeCharacterSpeech(payload, { fetchImpl, cacheDir, apiKey: FAKE_API_KEY });
    assert.equal(second.fromCache, true);
    assert.equal(second.mimeType, 'audio/wav');
    assert.equal(calls.length, 1);
    assertValidWavHeader(second.audioBuffer, pcmBytes, 24000, 1);
  });
});

test('synthesizeCharacterSpeech does not write Unity asset files when allowAssetWrite is false even if env var is set', async () => {
  await withTempCacheDir(async (cacheDir) => {
    const assetName = `zz_test_voice_guard_${process.pid}_${Date.now()}`;
    const targetMp3 = path.join(UNITY_VOICES_DIR, `${assetName}.mp3`);
    const targetWav = path.join(UNITY_VOICES_DIR, `${assetName}.wav`);
    const fetchImpl = async () => makeFakeAudioResponse(Buffer.from([0x49, 0x44, 0x33, 0x04]));

    try {
      const result = await withEnvValue('ELEVENLABS_ALLOW_ASSET_WRITE', '1', () =>
        synthesizeCharacterSpeech(
          { characterId: 'syron', text: 'Teste de bloqueio de escrita.', saveAsUnityAssetName: assetName },
          { fetchImpl, cacheDir, apiKey: FAKE_API_KEY, allowAssetWrite: false },
        ),
      );
      assert.equal(result.unityAssetPath, null);
      await assert.rejects(() => fs.access(targetMp3));
      await assert.rejects(() => fs.access(targetWav));
    } finally {
      await fs.rm(targetMp3, { force: true });
      await fs.rm(targetWav, { force: true });
    }
  });
});

test('syron, syron_anu_ai, syraa, and syraa_anu_ai all resolve and synthesize using George voiceId', async () => {
  await withTempCacheDir(async (cacheDir) => {
    const aliases = ['syron', 'syron_anu_ai', 'syraa', 'syraa_anu_ai'];
    const requestedUrls = [];
    const fetchImpl = async (url) => {
      requestedUrls.push(url);
      return makeFakeAudioResponse(Buffer.from([0x49, 0x44, 0x33, 0x05]));
    };

    for (const alias of aliases) {
      const profile = resolveVoiceProfile(alias);
      assert.equal(profile.voiceId, GEORGE_VOICE_ID, `Expected ${alias} profile to use George voiceId`);
      assert.equal(profile.characterId, 'syraa_anu_ai');

      const result = await synthesizeCharacterSpeech(
        { characterId: alias, text: 'Sistemas online.' },
        { fetchImpl, cacheDir, apiKey: FAKE_API_KEY },
      );
      assert.equal(result.voiceId, GEORGE_VOICE_ID);
      assert.equal(result.characterId, 'syraa_anu_ai');
    }

    assert.equal(requestedUrls.length, 1, 'All four SYRON/SYRAA aliases should share the same cached audio');
    assert.ok(requestedUrls[0].endsWith(`/text-to-speech/${GEORGE_VOICE_ID}`));
  });
});

test('listElevenLabsVoices supports mocked fetchImpl, missing key, auth error, and timeout', async () => {
  await assert.rejects(
    () => listElevenLabsVoices({ apiKey: '' }),
    (err) => err.status === 503 && err.code === 'voice_not_configured',
  );

  const voices = await listElevenLabsVoices({
    apiKey: FAKE_API_KEY,
    fetchImpl: async () => ({
      ok: true,
      status: 200,
      async json() {
        return {
          voices: [{ voice_id: GEORGE_VOICE_ID, name: 'George', category: 'premade', labels: { accent: 'british' } }],
        };
      },
    }),
  });
  assert.deepEqual(voices, [
    { voiceId: GEORGE_VOICE_ID, name: 'George', category: 'premade', labels: { accent: 'british' } },
  ]);

  await assert.rejects(
    () => listElevenLabsVoices({
      apiKey: FAKE_API_KEY,
      fetchImpl: async () => makeFakeErrorResponse(401, `bad ${FAKE_API_KEY}`),
    }),
    (err) => err.status === 502 && err.code === 'voice_upstream_auth' && !err.message.includes(FAKE_API_KEY),
  );

  await assert.rejects(
    () => listElevenLabsVoices({
      apiKey: FAKE_API_KEY,
      timeoutMs: 20,
      fetchImpl: makeHangingAbortFetch('aborted'),
    }),
    (err) => err.status === 504 && err.code === 'voice_upstream_timeout',
  );
});

test('server.mjs voice routes return configured flag and structured errors without touching ElevenLabs', async () => {
  await withEnvValue('ELEVENLABS_API_KEY', '   ', async () => {
    const state = createPvPServerState();
    const server = createMatchApp(state);
    await new Promise((resolve) => server.listen(0, '127.0.0.1', resolve));
    const { port } = server.address();
    const base = `http://127.0.0.1:${port}`;
    const originalConsoleError = console.error;
    const capturedLogs = [];
    console.error = (...args) => capturedLogs.push(args.join(' '));

    try {
      const profilesRes = await fetch(`${base}/api/voice/profiles`);
      assert.equal(profilesRes.status, 200);
      const profilesBody = await profilesRes.json();
      assert.equal(profilesBody.ok, true);
      assert.strictEqual(profilesBody.configured, false);
      assert.ok(Array.isArray(profilesBody.profiles) && profilesBody.profiles.length > 0);

      const missingTextRes = await fetch(`${base}/api/voice/speak`, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ characterId: 'syron', text: '   ' }),
      });
      assert.equal(missingTextRes.status, 400);
      assert.ok(missingTextRes.headers.get('access-control-allow-origin'));
      const missingTextBody = await missingTextRes.json();
      assert.equal(missingTextBody.ok, false);
      assert.equal(missingTextBody.code, 'missing_text');

      const unconfiguredRes = await fetch(`${base}/api/voice/speak`, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ characterId: 'syron', text: 'Teste sem chave.' }),
      });
      assert.equal(unconfiguredRes.status, 503);
      assert.ok(unconfiguredRes.headers.get('access-control-allow-origin'));
      const unconfiguredBody = await unconfiguredRes.json();
      assert.equal(unconfiguredBody.ok, false);
      assert.equal(unconfiguredBody.code, 'voice_not_configured');

      assert.ok(capturedLogs.some((line) => line.includes('[voice]') && line.includes('voice_not_configured')));
    } finally {
      console.error = originalConsoleError;
      await new Promise((resolve) => server.close(resolve));
    }
  });
});

test('server.mjs source enforces voice security, CORS, MIME type, cache headers, and error logging', async () => {
  const src = await fs.readFile(SERVER_MJS_PATH, 'utf8');
  assert.match(src, /configured:\s*isElevenLabsConfigured\(\)/, 'GET /api/voice/profiles must expose configured: isElevenLabsConfigured()');
  assert.match(src, /delete\s+safeBody\.saveAsUnityAssetName\s*;/, 'POST /api/voice/speak must strip saveAsUnityAssetName');
  assert.match(
    src,
    /synthesizeCharacterSpeech\(\s*safeBody\s*,\s*\{\s*allowAssetWrite:\s*false\s*\}\s*\)/,
    'POST /api/voice/speak must pass allowAssetWrite: false',
  );
  assert.match(src, /'Content-Type':\s*result\.mimeType\s*\|\|\s*'audio\/mpeg'/, 'POST /api/voice/speak must return result.mimeType');
  assert.match(src, /'X-Voice-Cache':\s*result\.fromCache\s*\?\s*'HIT'\s*:\s*'MISS'/, 'POST /api/voice/speak must set X-Voice-Cache header');

  const voiceRouteStart = src.indexOf("if (pathname.startsWith('/api/voice/'))");
  assert.ok(voiceRouteStart >= 0, 'Expected /api/voice/ route block in server.mjs');
  const voiceBlock = src.slice(voiceRouteStart, voiceRouteStart + 2500);
  assert.match(voiceBlock, /\.\.\.CORS_HEADERS/, 'POST /api/voice/speak must spread CORS_HEADERS');
  assert.match(voiceBlock, /console\.error\(\s*'\[voice\]'/, 'Voice route catch block must log errors via console.error');
});
