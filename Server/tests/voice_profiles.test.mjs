import test from 'node:test';
import assert from 'node:assert/strict';
import {
  CHARACTER_VOICE_PROFILES,
  resolveVoiceProfile,
  sanitizeSpeechText,
} from '../elevenlabs_voice.mjs';

const MALE_SYRON_VOICE_ID = 'JBFqnCBsd6RMkjVDRZzb';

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

test('syraa_anu_ai, syraa, syron_anu_ai, and syron profiles exist with male George voice distinct from hero_captain', () => {
  const syraaProfile = CHARACTER_VOICE_PROFILES.syraa_anu_ai;
  const syraaAlias = CHARACTER_VOICE_PROFILES.syraa;
  const syronProfile = CHARACTER_VOICE_PROFILES.syron_anu_ai;
  const syronAlias = CHARACTER_VOICE_PROFILES.syron;
  const captain = CHARACTER_VOICE_PROFILES.hero_captain;

  assert.ok(syraaProfile);
  assert.ok(syraaAlias);
  assert.ok(syronProfile);
  assert.ok(syronAlias);
  assert.ok(captain);

  assert.equal(captain.gender, 'male');

  for (const [label, profile] of [
    ['syraa_anu_ai', syraaProfile],
    ['syraa', syraaAlias],
    ['syron_anu_ai', syronProfile],
    ['syron', syronAlias],
  ]) {
    assert.equal(profile.characterId, 'syraa_anu_ai', `Expected ${label}.characterId to be syraa_anu_ai`);
    assert.equal(profile.gender, 'male', `Expected ${label}.gender to be male`);
    assert.equal(profile.voiceId, MALE_SYRON_VOICE_ID, `Expected ${label}.voiceId to be George`);
    assert.equal(profile.stability, 0.54, `Expected ${label}.stability to be 0.54`);
    assert.equal(profile.similarityBoost, 0.82, `Expected ${label}.similarityBoost to be 0.82`);
    assert.equal(profile.style, 0.30, `Expected ${label}.style to be 0.30`);
    assert.notEqual(profile.voiceId, captain.voiceId, `Expected ${label} voice to differ from hero_captain`);
  }
});

test('resolveVoiceProfile resolves all SYRON, SYRAA and guide aliases to male syraa_anu_ai profile', () => {
  const aliases = [
    'SYRON',
    'syron',
    'syron_anu_ai',
    'SYRON_ANU_AI',
    'SYRAA',
    'syraa',
    'syraa_anu_ai',
    'SYRAA_ANU_AI',
    'tutorial',
    'guide',
    'anu_ai_guide',
    '  Guide  ',
  ];
  for (const alias of aliases) {
    const resolved = resolveVoiceProfile(alias);
    assert.equal(resolved, CHARACTER_VOICE_PROFILES.syraa_anu_ai, `Expected ${alias} to resolve to syraa_anu_ai`);
    assert.equal(resolved.gender, 'male');
    assert.equal(resolved.voiceId, MALE_SYRON_VOICE_ID);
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

test('merchant profile and dwarf/merchant aliases resolve to tuned male Callum voice for Gurim Korr', () => {
  const merchant = CHARACTER_VOICE_PROFILES.merchant;
  assert.ok(merchant);
  assert.equal(merchant.characterId, 'merchant');
  assert.equal(merchant.gender, 'male');
  assert.equal(merchant.voiceId, 'N2lVS1w4EtoT3dr4eOWO');
  assert.equal(merchant.stability, 0.48);
  assert.equal(merchant.similarityBoost, 0.80);
  assert.equal(merchant.style, 0.44);

  const aliases = [
    'koor',
    'gurim',
    'gurim_korr',
    'koor_dwarf',
    'dwarf',
    'dwarf_merchant',
    'blacksmith',
    'anao',
    'anão',
    'ferreiro',
    'mercador',
    'merchant',
    '  Gurim_Korr  ',
    'ANÃO',
  ];
  for (const alias of aliases) {
    const resolved = resolveVoiceProfile(alias);
    assert.equal(resolved, merchant, `Expected ${alias} to resolve to merchant`);
    assert.equal(resolved.gender, 'male');
    assert.equal(resolved.voiceId, 'N2lVS1w4EtoT3dr4eOWO');
  }

  assert.equal(resolveVoiceProfile('valerius_korr'), CHARACTER_VOICE_PROFILES.valerius_korr);
});

test('sanitizeSpeechText strips SYRON and SYRAA prefixes, brackets, arrows, middle dots and preserves all words', () => {
  for (const prefix of ['SYRON', 'SYRAA']) {
    assert.equal(
      sanitizeSpeechText(`${prefix}: Pressione [TAB] para abrir o mapa \u2192 depois [I] \u00B7 Invent\u00E1rio`),
      'Pressione TAB para abrir o mapa, depois I, Invent\u00E1rio'
    );
    assert.equal(
      sanitizeSpeechText(`${prefix} :   Use [F1]   para    ajuda.`),
      'Use F1 para ajuda.'
    );
    assert.equal(
      sanitizeSpeechText(`${prefix}\uFF1A Ativar escudo \u2192 \u00B7 prontid\u00E3o m\u00E1xima!`),
      'Ativar escudo, prontid\u00E3o m\u00E1xima!'
    );

    const longText =
      `${prefix}: Comandante, detectamos uma anomalia orbital no setor norte. ` +
      'Pressione [TAB] para abrir o painel t\u00E1tico \u2192 selecione a rota segura \u00B7 ' +
      'verifique seus cristais em [I] e mantenha [F1] dispon\u00EDvel caso precise revisar todas as instru\u00E7\u00F5es de voo antes do pouso final.';
    const sanitized = sanitizeSpeechText(longText);
    assert.ok(!sanitized.startsWith(`${prefix}:`));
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
  }

  assert.equal(
    sanitizeSpeechText('   [I] \u00B7 [TAB] \u2192 [F1]   '),
    'I, TAB, F1'
  );
});

test('sanitizeSpeechText handles empty and nullish inputs cleanly', () => {
  assert.equal(sanitizeSpeechText(''), '');
  assert.equal(sanitizeSpeechText('   '), '');
  assert.equal(sanitizeSpeechText('SYRON:   '), '');
  assert.equal(sanitizeSpeechText('SYRON\uFF1A   '), '');
  assert.equal(sanitizeSpeechText('SYRAA:   '), '');
  assert.equal(sanitizeSpeechText('SYRAA\uFF1A   '), '');
  assert.equal(sanitizeSpeechText(null), '');
  assert.equal(sanitizeSpeechText(undefined), '');
});
