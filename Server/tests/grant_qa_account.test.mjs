import test from 'node:test';
import assert from 'node:assert/strict';
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import Database from 'better-sqlite3';
import { openAccountDatabase } from '../account_store.mjs';
import { ensurePortalStoreSchema } from '../portal_store.mjs';
import {
  DEFAULT_GRANT_AMOUNT,
  DEFAULT_MANIFEST_PATH,
  encryptAndSignPayload,
  grantQaAccountInDatabase,
  verifyAndDecryptPayload,
} from '../scripts/grant_qa_account.mjs';

test('CryptoVault Node.js AES-256-CBC + HMAC-SHA256 roundtrip and tamper rejection', () => {
  const payload = JSON.stringify({ ok: true, gold: 9999999, label: 'Éter Partido' });
  const env = encryptAndSignPayload(payload, 'save_slot_1');
  assert.equal(verifyAndDecryptPayload(env, 'save_slot_1'), payload);
  assert.equal(verifyAndDecryptPayload(env, 'save_slot_2'), null);
  assert.equal(verifyAndDecryptPayload(env.slice(0, -1) + (env.endsWith('0') ? '1' : '0'), 'save_slot_1'), null);
});

test('qa_catalog_manifest.json contains only weapons, shields, hidden weapons, and armor pieces', () => {
  const manifest = JSON.parse(fs.readFileSync(DEFAULT_MANIFEST_PATH, 'utf8'));
  assert.ok(manifest.equipment.length > 80, 'Expected > 80 equipment pieces in official manifest');
  assert.ok(manifest.arcanaClassIds.length >= 23, 'Expected >= 23 Arcana classes (22 + arconte_eter)');
  assert.ok(manifest.arcanaClassIds.includes('arconte_eter'));

  const allowedSlots = new Set([
    'Weapon', 'Shield', 'HiddenWeapon', 'Armor', 'Headpiece', 'Forearm', 'Arm', 'Gloves', 'LegShinKnee', 'Feet',
  ]);
  for (const eq of manifest.equipment) {
    assert.ok(allowedSlots.has(eq.slot), `Disallowed slot in QA manifest: ${eq.id} (${eq.slot})`);
    assert.ok(eq.w >= 1 && eq.h >= 1);
  }
});

test('grantQaAccountInDatabase updates ENC1 and CHK1 saves, unlocks all classes, enables InfiniteBackpack, grants all equipment & 9999999 resources idempotently', () => {
  const tmpDir = fs.mkdtempSync(path.join(os.tmpdir(), 'pd-qa-grant-'));
  const dbPath = path.join(tmpDir, 'accounts.sqlite');
  try {
    const db = openAccountDatabase(dbPath);
    ensurePortalStoreSchema(db);
    const now = '2026-12-18T12:00:00.000Z';
    const accountId = 'acc_qa_001';
    db.prepare(`
      INSERT INTO accounts (id, username, username_norm, display_name, password_hash, created_at, updated_at, last_login_at, email, is_premium)
      VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, 0)
    `).run(accountId, 'tester2', 'tester2', 'Tester 2', 'hash', now, now, now, '2@gmail.com');

    db.prepare(`
      INSERT INTO account_game_profiles (account_id, hero_name, hero_level, sovereigns, synced_at)
      VALUES (?, 'HeroQA', 5, 400, ?)
    `).run(accountId, now);

    const makeSnapshot = (equippedWeapon) => ({
      Version: 7,
      CampaignId: 'camp_qa',
      AccountId: accountId,
      SavedAtIso: now,
      Inventory: {
        Gold: 500,
        MaxSlots: 48,
        MaxWeight: 175,
        InfiniteBackpack: false,
        Stacks: [{ ItemId: 'potion_hp_small', Quality: 0, Quantity: 3 }],
        GridPlacements: [
          { PlacementId: 'p1', ItemId: 'potion_hp_small', Quality: 0, Quantity: 3, GridX: 0, GridY: 0, Width: 1, Height: 1 },
        ],
        OverflowMailbox: [{ ItemId: 'ore_iron', Quality: 0, Quantity: 2 }],
      },
      SideQuests: {
        AcceptedQuests: [],
        CompletedQuestIds: [],
        UnlockedArcanaClassIds: ['sucateiro', 'bio_alquimista'],
      },
      Squad: [
        {
          UnitId: 'hero',
          Name: 'HeroQA',
          IsPlayerTeam: true,
          ActiveJob: 0,
          Level: 5,
          JobPoints: 120,
          UnspentAttributePoints: 4,
          EquippedWeaponId: equippedWeapon,
          StudiedUnlockedJobs: [],
          JobProgress: [{ Job: 0, TotalJpEarned: 120, AvailableJp: 120, JobLevel: 1, IsMastered: false }],
        },
      ],
      ReserveSquad: [],
    });

    const manifest = JSON.parse(fs.readFileSync(DEFAULT_MANIFEST_PATH, 'utf8'));
    const alreadyEquippedWeapon = manifest.equipment.find((e) => e.slot === 'Weapon').id;

    // Slot 1: ENC1 manual save
    const enc1Raw = 'ENC1:' + encryptAndSignPayload(JSON.stringify(makeSnapshot(alreadyEquippedWeapon)), 'save_slot_1');
    const enc1Data = JSON.stringify({ format: 'pd-raw-v1', content: enc1Raw });
    db.prepare(`
      INSERT INTO saves (account_id, slot, data, version, size_bytes, updated_at, campaign_id, slot_kind)
      VALUES (?, 'save_slot_1', ?, 3, ?, ?, 'camp_qa', 'manual')
    `).run(accountId, enc1Data, Buffer.byteLength(enc1Data), now);

    // Slot 2: CHK1 checkpoint save
    const chkInner = `1|disc_01|planet_khardun|${JSON.stringify(makeSnapshot(''))}`;
    const chkRaw = 'CHK1:' + encryptAndSignPayload(chkInner, accountId);
    const chkData = JSON.stringify({ format: 'pd-raw-v1', content: chkRaw });
    db.prepare(`
      INSERT INTO saves (account_id, slot, data, version, size_bytes, updated_at, campaign_id, slot_kind)
      VALUES (?, 'cp_camp_qa', ?, 1, ?, ?, 'camp_qa', 'campaign_checkpoint')
    `).run(accountId, chkData, Buffer.byteLength(chkData), now);
    db.close();

    // Dry run must NOT modify DB or create backup
    const dryRes = grantQaAccountInDatabase({ dbPath, email: '2@GMAIL.COM', dryRun: true });
    assert.equal(dryRes.ok, true);
    assert.equal(dryRes.backupPath, null);
    assert.equal(dryRes.slots.length, 2);
    assert.equal(dryRes.slots[0].status, 'would_update');

    // Real run
    const res = grantQaAccountInDatabase({ dbPath, email: '2@gmail.com' });
    assert.equal(res.ok, true);
    assert.ok(res.backupPath && fs.existsSync(res.backupPath), 'Backup file should be created');
    assert.equal(res.profileUpdated, true);
    assert.equal(res.slots.length, 2);

    // Verify DB state directly
    const verifyDb = new Database(dbPath, { readonly: true });
    const accRow = verifyDb.prepare('SELECT is_premium, premium_until FROM accounts WHERE id = ?').get(accountId);
    assert.equal(accRow.is_premium, 1);
    assert.equal(accRow.premium_until, null);

    const profRow = verifyDb.prepare('SELECT sovereigns FROM account_game_profiles WHERE account_id = ?').get(accountId);
    assert.equal(profRow.sovereigns, DEFAULT_GRANT_AMOUNT);

    // Verify ENC1 slot
    const s1 = verifyDb.prepare('SELECT * FROM saves WHERE account_id = ? AND slot = ?').get(accountId, 'save_slot_1');
    assert.equal(s1.version, 4);
    const s1Obj = JSON.parse(s1.data);
    assert.ok(s1Obj.content.startsWith('ENC1:'));
    const s1Snap = JSON.parse(verifyAndDecryptPayload(s1Obj.content.slice(5), 'save_slot_1'));
    assert.equal(s1Snap.Inventory.InfiniteBackpack, true);
    assert.equal(s1Snap.Inventory.Gold, DEFAULT_GRANT_AMOUNT);
    assert.equal(s1Snap.Inventory.OverflowMailbox.length, 0);
    assert.equal(s1Snap.Inventory.Stacks.length, s1Snap.Inventory.GridPlacements.length);
    // Original potion + reclaimed ore + (all equipment - 1 already equipped weapon)
    assert.equal(s1Snap.Inventory.Stacks.length, 2 + manifest.equipment.length - 1);
    assert.equal(s1Snap.SideQuests.UnlockedArcanaClassIds.length, manifest.arcanaClassIds.length);
    assert.equal(s1Snap.Squad[0].UnspentAttributePoints, DEFAULT_GRANT_AMOUNT);
    assert.equal(s1Snap.Squad[0].JobPoints, DEFAULT_GRANT_AMOUNT);
    assert.equal(s1Snap.Squad[0].JobProgress.length, manifest.jobTypes.length);
    for (const jp of s1Snap.Squad[0].JobProgress) {
      assert.equal(jp.AvailableJp, DEFAULT_GRANT_AMOUNT);
    }

    // Verify zero cell overlaps on dynamic grid
    const seenCells = new Set();
    for (const gp of s1Snap.Inventory.GridPlacements) {
      assert.ok(gp.GridX >= 0 && gp.GridX + gp.Width <= 10);
      assert.ok(gp.GridY >= 0);
      for (let dy = 0; dy < gp.Height; dy++) {
        for (let dx = 0; dx < gp.Width; dx++) {
          const k = `${gp.GridX + dx},${gp.GridY + dy}`;
          assert.ok(!seenCells.has(k), `Overlap detected at ${k}`);
          seenCells.add(k);
        }
      }
    }

    // Verify CHK1 slot
    const s2 = verifyDb.prepare('SELECT * FROM saves WHERE account_id = ? AND slot = ?').get(accountId, 'cp_camp_qa');
    assert.equal(s2.version, 2);
    const s2Obj = JSON.parse(s2.data);
    assert.ok(s2Obj.content.startsWith('CHK1:'));
    const s2Unwrapped = verifyAndDecryptPayload(s2Obj.content.slice(5), accountId);
    assert.ok(s2Unwrapped.startsWith('1|disc_01|planet_khardun|'));
    const s2Snap = JSON.parse(s2Unwrapped.slice('1|disc_01|planet_khardun|'.length));
    assert.equal(s2Snap.Inventory.InfiniteBackpack, true);
    assert.equal(s2Snap.Inventory.Stacks.length, 2 + manifest.equipment.length);
    verifyDb.close();

    // Idempotency check on second run
    const res2 = grantQaAccountInDatabase({ dbPath, email: '2@gmail.com', skipBackup: true });
    assert.equal(res2.slots[0].equipmentAdded, 0);
    assert.equal(res2.slots[0].classesAdded, 0);
    assert.equal(res2.slots[1].equipmentAdded, 0);
    assert.equal(res2.slots[1].classesAdded, 0);
  } finally {
    fs.rmSync(tmpDir, { recursive: true, force: true });
  }
});
