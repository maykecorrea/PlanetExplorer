import test from 'node:test';
import assert from 'node:assert/strict';
import {
  CHARACTER_VOICE_PROFILES,
  resolveVoiceProfile,
  sanitizeSpeechText,
} from '../elevenlabs_voice.mjs';

const FEMALE_SYRAA_VOICE_ID = 'EXAVITQu4vr4xnSDxMaL';

test('every character voice profile declares valid gender', () => {
  const entries = Object.entries(CHARACTER_VOICE_PROFILES);
  assert.ok(entries.length > 0);
  for (const [key, profile] of entries) {
    assert.ok(
      profile.gender === 'female' || profile.gender === 'male',
      `Profile "${key}" must have gender 'female' or 'male', got ${String(profile.gender)}`
    );
  }
});

test('syraa_anu_ai and syraa profiles exist with female Sarah voice distinct from hero_captain', () => {
  const syraaProfile = CHARACTER_VOICE_PROFILES.syraa_anu_ai;
  const syraaAlias = CHARACTER_VOICE_PROFILES.syraa;
  const captain = CHARACTER_VOICE_PROFILES.hero_captain;

  assert.ok(syraaProfile);
  assert.ok(syraaAlias);
  assert.ok(captain);

  assert.equal(syraaProfile.gender, 'female');
  assert.equal(syraaProfile.voiceId, FEMALE_SYRAA_VOICE_ID);
  assert.equal(syraaProfile.stability, 0.54);
  assert.equal(syraaProfile.similarityBoost, 0.82);
  assert.equal(syraaProfile.style, 0.30);

  assert.equal(syraaAlias.gender, 'female');
  assert.equal(syraaAlias.voiceId, FEMALE_SYRAA_VOICE_ID);

  assert.equal(captain.gender, 'male');
  assert.notEqual(syraaProfile.voiceId, captain.voiceId);
  assert.notEqual(syraaAlias.voiceId, captain.voiceId);
});

test('resolveVoiceProfile resolves all SYRAA and guide aliases to female syraa_anu_ai profile', () => {
  const aliases = ['SYRAA', 'syraa', 'syraa_anu_ai', 'tutorial', 'guide', 'anu_ai_guide', '  Guide  ', 'SYRAA_ANU_AI'];
  for (const alias of aliases) {
    const resolved = resolveVoiceProfile(alias);
    assert.equal(resolved, CHARACTER_VOICE_PROFILES.syraa_anu_ai, `Expected ${alias} to resolve to syraa_anu_ai`);
    assert.equal(resolved.gender, 'female');
    assert.equal(resolved.voiceId, FEMALE_SYRAA_VOICE_ID);
    assert.notEqual(resolved.voiceId, CHARACTER_VOICE_PROFILES.hero_captain.voiceId);
  }
});

test('resolveVoiceProfile resolves known profiles and falls back safely for unknown ids', () => {
  assert.equal(resolveVoiceProfile('hero_aria').gender, 'female');
  assert.equal(resolveVoiceProfile('hero_captain').gender, 'male');
  assert.equal(resolveVoiceProfile('unknown_speaker_xyz'), CHARACTER_VOICE_PROFILES.hero_captain);
  assert.equal(resolveVoiceProfile(''), CHARACTER_VOICE_PROFILES.hero_captain);
  assert.equal(resolveVoiceProfile(null), CHARACTER_VOICE_PROFILES.hero_captain);
});

test('sanitizeSpeechText strips SYRAA prefixes, brackets, arrows, middle dots and preserves all words', () => {
  assert.equal(
    sanitizeSpeechText('SYRAA: Pressione [TAB] para abrir o mapa \u2192 depois [I] \u00B7 Invent\u00E1rio'),
    'Pressione TAB para abrir o mapa, depois I, Invent\u00E1rio'
  );
  assert.equal(
    sanitizeSpeechText('SYRAA :   Use [F1]   para    ajuda.'),
    'Use F1 para ajuda.'
  );
  assert.equal(
    sanitizeSpeechText('SYRAA\uFF1A Ativar escudo \u2192 \u00B7 prontid\u00E3o m\u00E1xima!'),
    'Ativar escudo, prontid\u00E3o m\u00E1xima!'
  );
  assert.equal(
    sanitizeSpeechText('   [I] \u00B7 [TAB] \u2192 [F1]   '),
    'I, TAB, F1'
  );

  const longText =
    'SYRAA: Comandante, detectamos uma anomalia orbital no setor norte. ' +
    'Pressione [TAB] para abrir o painel t\u00E1tico \u2192 selecione a rota segura \u00B7 ' +
    'verifique seus cristais em [I] e mantenha [F1] dispon\u00EDvel caso precise revisar todas as instru\u00E7\u00F5es de voo antes do pouso final.';
  const sanitized = sanitizeSpeechText(longText);
  assert.ok(!sanitized.startsWith('SYRAA:'));
  assert.ok(!sanitized.includes('['));
  assert.ok(!sanitized.includes(']'));
  assert.ok(!sanitized.includes('\u2192'));
  assert.ok(!sanitized.includes('\u00B7'));
  assert.ok(!sanitized.includes('  '));
  assert.ok(sanitized.startsWith('Comandante, detectamos uma anomalia orbital'));
  assert.ok(sanitized.endsWith('antes do pouso final.'));
  for (const word of ['TAB', 'I', 'F1', 'Comandante', 'cristais', 'pouso', 'final.']) {
    assert.ok(sanitized.includes(word), `Expected sanitized text to preserve "${word}"`);
  }
});

test('sanitizeSpeechText handles empty and nullish inputs cleanly', () => {
  assert.equal(sanitizeSpeechText(''), '');
  assert.equal(sanitizeSpeechText('   '), '');
  assert.equal(sanitizeSpeechText('SYRAA:   '), '');
  assert.equal(sanitizeSpeechText(null), '');
  assert.equal(sanitizeSpeechText(undefined), '');
});
