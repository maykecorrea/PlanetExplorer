import assert from 'node:assert/strict';
import { createCompleteGameDatabase } from '../game_database.mjs';

const db = createCompleteGameDatabase();
const keys = db.getAvailableOfficialKeys();
assert.equal(keys.length, 10, 'Deve semear 10 Keys oficiais criptografadas');
console.log('Seeded Official Keys:', keys.length, 'Sample Key 1:', keys[0].activationKey);

// 1. Key falsificada deve ser rejeitada pelo HMAC-SHA256
const badReg = db.registerAccount({
  username: 'hacker_clone',
  password: 'Password123',
  activationKey: 'ANU-SOVR-1001-0000-0000',
});
assert.equal(badReg.ok, false, 'Key falsificada deve falhar');

// 2. Registro com Key oficial assinada + Login com verificação AES-256-GCM + scrypt
const reg = db.registerAccount({
  username: 'kael_anu',
  password: 'AnuPassword#2026',
  activationKey: keys[0].activationKey,
  displayName: 'Kael Sovereign',
});
assert.equal(reg.ok, true, reg.error);
console.log('Account Registered:', reg.accountId);

// Tentativa de reutilizar a mesma Key em outra conta deve ser bloqueada
const reuseReg = db.registerAccount({
  username: 'second_user',
  password: 'AnuPassword#2026',
  activationKey: keys[0].activationKey,
});
assert.equal(reuseReg.ok, false, 'Reuso da mesma Key deve ser bloqueado');

const login = db.loginAccount({
  username: 'kael_anu',
  password: 'AnuPassword#2026',
  activationKey: keys[0].activationKey,
});
assert.equal(login.ok, true, login.error);

// 3. Tentar salvar fora de um Disco de Checkpoint -> BLOQUEADO!
const badSave = db.saveAtCheckpointDisc({
  accountId: reg.accountId,
  planetId: 'planet_01_terra_nova',
  playerPos: { x: 999, y: 0, z: 999 },
  statePayload: { crystalDust: 500 },
});
assert.equal(badSave.ok, false, 'Save fora do Disco de Checkpoint deve ser bloqueado');
console.log('Outside Checkpoint Save Blocked:', badSave.error);

// 4. Salvar em cima do Disco de Checkpoint 02 (x=28, z=16) -> CHECK POINT SAVED!
const goodSave = db.saveAtCheckpointDisc({
  accountId: reg.accountId,
  planetId: 'planet_01_terra_nova',
  playerPos: { x: 28.2, y: 0, z: 16.1 },
  statePayload: { crystalDust: 1850, characterLevel: 50, classLevel: 60, itemLevel: 119 },
  packetSequence: 1,
});
assert.equal(goodSave.ok, true, goodSave.error);
console.log('Checkpoint Saved:', goodSave.banner);

// 5. Jogador morre longe -> Renasce exatamente no último Disco de Checkpoint 02 com o estado salvo lá!
const respawn = db.respawnAtLastCheckpoint({ accountId: reg.accountId });
assert.equal(respawn.ok, true);
assert.equal(respawn.checkpointDiscId, 'disc_02_terra_nova_wilds');
assert.equal(respawn.restoredState.crystalDust, 1850);
console.log('Death Respawn Verified:', respawn.message, '| Restored CrystalDust:', respawn.restoredState.crystalDust);

// 6. Isolamento por campanha em Discos de Checkpoint oficiais (Khar-Dûn): outra campanha não pode puxar o checkpoint!
const kharDunSave = db.saveAtCheckpointDisc({
  accountId: reg.accountId,
  planetId: 'planet_khar_dun',
  campaignId: 'camp_khardun_alpha',
  playerPos: { x: 0.5, y: 0, z: -0.5 },
  statePayload: { crystalDust: 3200, characterLevel: 12, classLevel: 15, itemLevel: 40 },
  packetSequence: 2,
});
assert.equal(kharDunSave.ok, true, kharDunSave.error);
assert.equal(kharDunSave.checkpointDiscId, 'disc_05_khardun_cenario_a');
assert.equal(kharDunSave.campaignId, 'camp_khardun_alpha');

const crossCampaignRespawn = db.respawnAtLastCheckpoint({
  accountId: reg.accountId,
  campaignId: 'camp_khardun_other',
});
assert.equal(crossCampaignRespawn.ok, false, 'Outra campanha não pode puxar checkpoint de outro jogo');
assert.equal(crossCampaignRespawn.code, 'campaign_mismatch');

const sameCampaignRespawn = db.respawnAtLastCheckpoint({
  accountId: reg.accountId,
  campaignId: 'camp_khardun_alpha',
});
assert.equal(sameCampaignRespawn.ok, true, sameCampaignRespawn.error);
assert.equal(sameCampaignRespawn.restoredState.crystalDust, 3200);
console.log('ALL_DATABASE_AND_SECURITY_TESTS_PASSED_100_PERCENT');
