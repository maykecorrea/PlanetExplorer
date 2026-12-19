#!/usr/bin/env node
// =============================================================================
// Planet Discover — Concessão direta no BD da conta QA/Testes (2@gmail.com)
// - Faz backup automático com timestamp do SQLite antes de qualquer escrita.
// - Ativa is_premium = 1 e atualiza account_game_profiles.sovereigns (se existir).
// - Decifra cada save (ENC1: / CHK1: / JSON puro), aplica de forma idempotente:
//     * Todas as classes Arcana (22 + arconte_eter) + todos os Jobs base (0..6)
//     * Mochila Infinita (InfiniteBackpack = true, MaxSlots = 999999, MaxWeight = 9999999)
//     * Todos os equipamentos (armas, escudos, armas ocultas e armaduras em geral;
//       SEM poções, comidas, joias/anéis/colares, gemas, pets ou peças de nave)
//     * 9.999.999 Soberanos (Gold), 9.999.999 Pontos de Status e 9.999.999 JB em todos os Jobs
// - Re-empacota a grade (10 colunas × linhas dinâmicas) e re-criptografa com AES-256-CBC + HMAC-SHA256
//   no formato exato do CryptoVault, incrementando version para sincronizar na nuvem no próximo login.
// =============================================================================
import crypto from 'node:crypto';
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import Database from 'better-sqlite3';

const __filename = fileURLToPath(import.meta.url);
const __dirname = path.dirname(__filename);

export const DEFAULT_DB_PATH = '/opt/planet-discover/server/data/accounts.sqlite';
export const DEFAULT_MANIFEST_PATH = path.join(__dirname, 'qa_catalog_manifest.json');
export const DEFAULT_GRANT_AMOUNT = 9999999;
export const INFINITE_MAX_SLOTS = 999999;
export const INFINITE_MAX_WEIGHT = 9999999;
const GRID_COLUMNS = 10;
const GRID_MIN_ROWS = 8;
const MASTER_DOMAIN_PEPPER = 'ANU-COSMIC-SOVEREIGN-VAULT-2026-FFXI-119-KEY';

function deriveKey256(seed) {
  return crypto.createHash('sha256').update(seed, 'utf8').digest();
}

export function encryptAndSignPayload(plainText, contextSecret = '') {
  const text = plainText == null ? '' : String(plainText);
  const aesKey = deriveKey256(`${MASTER_DOMAIN_PEPPER}|AES|${contextSecret}`);
  const hmacKey = deriveKey256(`${MASTER_DOMAIN_PEPPER}|HMAC|${contextSecret}`);
  const iv = crypto.randomBytes(16);
  const cipher = crypto.createCipheriv('aes-256-cbc', aesKey, iv);
  const cipherBytes = Buffer.concat([cipher.update(Buffer.from(text, 'utf8')), cipher.final()]);
  const dataToSign = `${iv.toString('base64')}.${cipherBytes.toString('base64')}`;
  const sigHex = crypto.createHmac('sha256', hmacKey).update(dataToSign, 'utf8').digest('hex');
  return `${dataToSign}.${sigHex}`;
}

export function verifyAndDecryptPayload(encryptedEnvelope, contextSecret = '') {
  if (!encryptedEnvelope || typeof encryptedEnvelope !== 'string') return null;
  const parts = encryptedEnvelope.trim().split('.');
  if (parts.length !== 3) return null;
  const [ivB64, cipherB64, providedSigHex] = parts;
  const aesKey = deriveKey256(`${MASTER_DOMAIN_PEPPER}|AES|${contextSecret}`);
  const hmacKey = deriveKey256(`${MASTER_DOMAIN_PEPPER}|HMAC|${contextSecret}`);
  const dataToVerify = `${ivB64}.${cipherB64}`;
  const expectedSigHex = crypto.createHmac('sha256', hmacKey).update(dataToVerify, 'utf8').digest('hex');
  const a = Buffer.from(providedSigHex, 'utf8');
  const b = Buffer.from(expectedSigHex, 'utf8');
  if (a.length !== b.length || !crypto.timingSafeEqual(a, b)) return null;
  try {
    const iv = Buffer.from(ivB64, 'base64');
    const cipherBytes = Buffer.from(cipherB64, 'base64');
    const decipher = crypto.createDecipheriv('aes-256-cbc', aesKey, iv);
    const plainBytes = Buffer.concat([decipher.update(cipherBytes), decipher.final()]);
    return plainBytes.toString('utf8');
  } catch {
    return null;
  }
}

function sha256Hex(str) {
  return crypto.createHash('sha256').update(str, 'utf8').digest('hex');
}

function loadManifest(manifestPath = DEFAULT_MANIFEST_PATH) {
  const raw = fs.readFileSync(manifestPath, 'utf8');
  const parsed = JSON.parse(raw);
  if (!Array.isArray(parsed.equipment) || !Array.isArray(parsed.arcanaClassIds) || !Array.isArray(parsed.jobTypes)) {
    throw new Error(`Manifesto QA inválido em ${manifestPath}`);
  }
  return parsed;
}

function collectEquippedItemIds(units, outSet) {
  if (!Array.isArray(units)) return;
  const fields = [
    'EquippedWeaponId',
    'EquippedShieldOrOffhandId',
    'EquippedArmorId',
    'EquippedForearmId',
    'EquippedArmId',
    'EquippedLegShinKneeId',
    'EquippedFeetId',
    'EquippedHeadpieceId',
    'EquippedNecklaceId',
    'EquippedRingId',
    'EquippedRing2Id',
    'EquippedGlovesId',
    'EquippedHiddenWeaponId',
    'EquippedPetId',
  ];
  for (const unit of units) {
    if (!unit || typeof unit !== 'object') continue;
    for (const f of fields) {
      const val = unit[f];
      if (typeof val === 'string' && val.trim()) outSet.add(val.trim().toLowerCase());
    }
  }
}

function applyUnitGrants(units, jobTypes, grantAmount) {
  if (!Array.isArray(units)) return 0;
  let updatedUnits = 0;
  for (const unit of units) {
    if (!unit || typeof unit !== 'object') continue;
    if (unit.IsPlayerTeam === false) continue;

    unit.UnspentAttributePoints = Math.max(Number(unit.UnspentAttributePoints) || 0, grantAmount);
    unit.JobPoints = Math.max(Number(unit.JobPoints) || 0, grantAmount);

    if (!Array.isArray(unit.StudiedUnlockedJobs)) unit.StudiedUnlockedJobs = [];
    for (const jt of jobTypes) {
      if (!unit.StudiedUnlockedJobs.includes(jt)) unit.StudiedUnlockedJobs.push(jt);
    }

    if (!Array.isArray(unit.JobProgress)) unit.JobProgress = [];
    for (const jt of jobTypes) {
      let prog = unit.JobProgress.find((p) => p && Number(p.Job) === jt);
      if (!prog) {
        prog = { Job: jt, TotalJpEarned: grantAmount, AvailableJp: grantAmount, JobLevel: 8, IsMastered: false };
        unit.JobProgress.push(prog);
      } else {
        prog.AvailableJp = Math.max(Number(prog.AvailableJp) || 0, grantAmount);
        prog.TotalJpEarned = Math.max(Number(prog.TotalJpEarned) || 0, grantAmount);
        prog.JobLevel = Math.max(Number(prog.JobLevel) || 1, 8);
      }
    }
    updatedUnits++;
  }
  return updatedUnits;
}

function packDynamicGridPlacements(stacks, existingDimsByItemId, catalogDimsByItemId) {
  let rows = Math.max(GRID_MIN_ROWS, Math.ceil(stacks.length / GRID_COLUMNS) + 8);
  const occupied = [];
  const ensureRows = (needed) => {
    while (occupied.length < needed) {
      occupied.push(new Uint8Array(GRID_COLUMNS));
    }
    rows = occupied.length;
  };
  ensureRows(rows);

  const canPlace = (gx, gy, w, h) => {
    if (gx < 0 || gy < 0 || gx + w > GRID_COLUMNS) return false;
    ensureRows(gy + h);
    for (let dy = 0; dy < h; dy++) {
      for (let dx = 0; dx < w; dx++) {
        if (occupied[gy + dy][gx + dx]) return false;
      }
    }
    return true;
  };

  const mark = (gx, gy, w, h) => {
    ensureRows(gy + h);
    for (let dy = 0; dy < h; dy++) {
      for (let dx = 0; dx < w; dx++) {
        occupied[gy + dy][gx + dx] = 1;
      }
    }
  };

  const placements = [];
  for (let i = 0; i < stacks.length; i++) {
    const st = stacks[i];
    const key = String(st.ItemId || '').toLowerCase();
    const dim = catalogDimsByItemId.get(key) || existingDimsByItemId.get(key) || { w: 1, h: 1 };
    const w = Math.max(1, Math.min(GRID_COLUMNS, dim.w || 1));
    const h = Math.max(1, dim.h || 1);

    let placedX = -1;
    let placedY = -1;
    let gy = 0;
    while (placedX < 0) {
      ensureRows(gy + h);
      for (let gx = 0; gx <= GRID_COLUMNS - w; gx++) {
        if (canPlace(gx, gy, w, h)) {
          placedX = gx;
          placedY = gy;
          break;
        }
      }
      gy++;
    }

    mark(placedX, placedY, w, h);
    placements.push({
      PlacementId: crypto.randomBytes(5).toString('hex'),
      ItemId: st.ItemId,
      Quality: Number(st.Quality) || 0,
      Quantity: Number(st.Quantity) || 1,
      GridX: placedX,
      GridY: placedY,
      Width: w,
      Height: h,
    });
  }
  return placements;
}

export function mutateSnapshotForQa(snap, manifest, { grantAmount = DEFAULT_GRANT_AMOUNT, nowIso = new Date().toISOString() } = {}) {
  if (!snap || typeof snap !== 'object') throw new Error('Snapshot JSON inválido.');
  snap.SavedAtIso = nowIso;

  // 1. Todas as classes Arcana (22 + Arconte do Éter)
  if (!snap.SideQuests || typeof snap.SideQuests !== 'object') {
    snap.SideQuests = { AcceptedQuests: [], CompletedQuestIds: [], UnlockedArcanaClassIds: [] };
  }
  if (!Array.isArray(snap.SideQuests.UnlockedArcanaClassIds)) {
    snap.SideQuests.UnlockedArcanaClassIds = [];
  }
  const existingClasses = new Set(snap.SideQuests.UnlockedArcanaClassIds.map((c) => String(c).toLowerCase()));
  let classesAdded = 0;
  for (const cid of manifest.arcanaClassIds) {
    if (!existingClasses.has(cid.toLowerCase())) {
      snap.SideQuests.UnlockedArcanaClassIds.push(cid);
      existingClasses.add(cid.toLowerCase());
      classesAdded++;
    }
  }

  // 2. Pontos de Status + JB (9.999.999) + Jobs desbloqueados em Squad e ReserveSquad
  const equippedSet = new Set();
  collectEquippedItemIds(snap.Squad, equippedSet);
  collectEquippedItemIds(snap.ReserveSquad, equippedSet);
  const squadUnitsUpdated = applyUnitGrants(snap.Squad, manifest.jobTypes, grantAmount);
  const reserveUnitsUpdated = applyUnitGrants(snap.ReserveSquad, manifest.jobTypes, grantAmount);

  // 3. Mochila infinita + 9.999.999 Ouro + todos os equipamentos (armas/escudos/armaduras)
  if (!snap.Inventory || typeof snap.Inventory !== 'object') {
    snap.Inventory = {
      Gold: grantAmount,
      MaxSlots: INFINITE_MAX_SLOTS,
      MaxWeight: INFINITE_MAX_WEIGHT,
      InfiniteBackpack: true,
      PreferredLanguage: 0,
      Stacks: [],
      GridPlacements: [],
      OverflowMailbox: [],
    };
  }
  const inv = snap.Inventory;
  inv.InfiniteBackpack = true;
  inv.MaxSlots = Math.max(Number(inv.MaxSlots) || 0, INFINITE_MAX_SLOTS);
  inv.MaxWeight = Math.max(Number(inv.MaxWeight) || 0, INFINITE_MAX_WEIGHT);
  inv.Gold = Math.max(Number(inv.Gold) || 0, grantAmount);
  if (!Array.isArray(inv.Stacks)) inv.Stacks = [];
  if (!Array.isArray(inv.GridPlacements)) inv.GridPlacements = [];
  if (!Array.isArray(inv.OverflowMailbox)) inv.OverflowMailbox = [];

  // Preserva dimensões de itens já presentes na grade antes de reempacotar
  const existingDims = new Map();
  for (const gp of inv.GridPlacements) {
    if (gp && gp.ItemId) {
      existingDims.set(String(gp.ItemId).toLowerCase(), {
        w: Math.max(1, Number(gp.Width) || 1),
        h: Math.max(1, Number(gp.Height) || 1),
      });
    }
  }

  // Reabsorve qualquer item previamente preso em OverflowMailbox
  let reclaimedOverflow = 0;
  for (const ov of inv.OverflowMailbox) {
    if (ov && ov.ItemId && Number(ov.Quantity) > 0) {
      inv.Stacks.push({ ItemId: ov.ItemId, Quality: Number(ov.Quality) || 0, Quantity: Number(ov.Quantity) });
      reclaimedOverflow++;
    }
  }
  inv.OverflowMailbox = [];

  // Filtra entradas inválidas e registra itens já possuídos
  inv.Stacks = inv.Stacks.filter((s) => s && typeof s.ItemId === 'string' && s.ItemId.trim() && Number(s.Quantity) > 0);
  const ownedSet = new Set(inv.Stacks.map((s) => s.ItemId.trim().toLowerCase()));

  const catalogDims = new Map();
  let equipmentAdded = 0;
  for (const eq of manifest.equipment) {
    const key = eq.id.toLowerCase();
    catalogDims.set(key, { w: Math.max(1, Number(eq.w) || 1), h: Math.max(1, Number(eq.h) || 1) });
    if (ownedSet.has(key) || equippedSet.has(key)) continue;
    inv.Stacks.push({ ItemId: eq.id, Quality: 0, Quantity: 1 });
    ownedSet.add(key);
    equipmentAdded++;
  }

  inv.GridPlacements = packDynamicGridPlacements(inv.Stacks, existingDims, catalogDims);

  return {
    classesAdded,
    totalClasses: snap.SideQuests.UnlockedArcanaClassIds.length,
    equipmentAdded,
    reclaimedOverflow,
    totalInventoryStacks: inv.Stacks.length,
    gold: inv.Gold,
    squadUnitsUpdated,
    reserveUnitsUpdated,
  };
}

function unwrapSaveContent(rawContent, slot, account) {
  if (typeof rawContent !== 'string' || !rawContent.trim()) {
    return { ok: false, error: 'empty_content' };
  }
  if (rawContent.startsWith('ENC1:')) {
    const plain = verifyAndDecryptPayload(rawContent.slice(5), slot);
    if (!plain) return { ok: false, error: `enc1_decrypt_failed(slot=${slot})` };
    return { ok: true, mode: 'ENC1', contextSecret: slot, snapshot: JSON.parse(plain) };
  }
  if (rawContent.startsWith('CHK1:')) {
    const envelope = rawContent.slice(5).trim();
    const candidates = [
      account.id,
      'DEFAULT_ACC',
      account.username,
      account.username_norm,
      slot,
    ].filter((c, idx, arr) => typeof c === 'string' && c.length > 0 && arr.indexOf(c) === idx);
    for (const secret of candidates) {
      const unwrapped = verifyAndDecryptPayload(envelope, secret);
      if (!unwrapped) continue;
      const p1 = unwrapped.indexOf('|');
      const p2 = p1 >= 0 ? unwrapped.indexOf('|', p1 + 1) : -1;
      const p3 = p2 >= 0 ? unwrapped.indexOf('|', p2 + 1) : -1;
      if (p3 < 0) return { ok: false, error: 'chk1_malformed_header' };
      const prefix = unwrapped.slice(0, p3 + 1);
      const plainJson = unwrapped.slice(p3 + 1);
      return { ok: true, mode: 'CHK1', contextSecret: secret, chkPrefix: prefix, snapshot: JSON.parse(plainJson) };
    }
    return { ok: false, error: `chk1_decrypt_failed(slot=${slot})` };
  }
  if (rawContent.trim().startsWith('{')) {
    return { ok: true, mode: 'PLAIN', snapshot: JSON.parse(rawContent) };
  }
  return { ok: false, error: 'unknown_save_format' };
}

function rewrapSaveContent(unwrappedInfo, updatedSnapshot) {
  const plainJson = JSON.stringify(updatedSnapshot);
  if (unwrappedInfo.mode === 'ENC1') {
    return 'ENC1:' + encryptAndSignPayload(plainJson, unwrappedInfo.contextSecret);
  }
  if (unwrappedInfo.mode === 'CHK1') {
    const payload = `${unwrappedInfo.chkPrefix}${plainJson}`;
    return 'CHK1:' + encryptAndSignPayload(payload, unwrappedInfo.contextSecret);
  }
  return plainJson;
}

export function grantQaAccountInDatabase({
  dbPath = DEFAULT_DB_PATH,
  email,
  manifestPath = DEFAULT_MANIFEST_PATH,
  grantAmount = DEFAULT_GRANT_AMOUNT,
  dryRun = false,
  skipBackup = false,
}) {
  if (!email || !String(email).trim()) throw new Error('Parâmetro --email é obrigatório.');
  const cleanEmail = String(email).trim().toLowerCase();
  const manifest = loadManifest(manifestPath);

  if (!fs.existsSync(dbPath)) {
    throw new Error(`Banco SQLite não encontrado em ${dbPath}`);
  }

  let backupPath = null;
  if (!dryRun && !skipBackup) {
    const stamp = new Date().toISOString().replace(/[:.]/g, '-');
    backupPath = `${dbPath}.bak-qa-${stamp}`;
    fs.copyFileSync(dbPath, backupPath);
  }

  const db = new Database(dbPath, { readonly: dryRun });
  try {
    const account = db.prepare('SELECT * FROM accounts WHERE email = ? COLLATE NOCASE').get(cleanEmail);
    if (!account) {
      throw new Error(`Nenhuma conta encontrada com o e-mail "${cleanEmail}".`);
    }

    const saves = db.prepare('SELECT * FROM saves WHERE account_id = ? ORDER BY slot').all(account.id);
    const nowIso = new Date().toISOString();
    const slotReports = [];
    const preparedUpdates = [];

    for (const row of saves) {
      let dataObj;
      try {
        dataObj = JSON.parse(row.data);
      } catch {
        slotReports.push({ slot: row.slot, status: 'skipped', reason: 'invalid_outer_json' });
        continue;
      }

      const isWrappedEnvelope = dataObj && typeof dataObj === 'object' && typeof dataObj.content === 'string';
      const rawContent = isWrappedEnvelope ? dataObj.content : row.data;
      const unwrapped = unwrapSaveContent(rawContent, row.slot, account);
      if (!unwrapped.ok) {
        slotReports.push({ slot: row.slot, status: 'skipped', reason: unwrapped.error });
        continue;
      }

      const stats = mutateSnapshotForQa(unwrapped.snapshot, manifest, { grantAmount, nowIso });
      const newContent = rewrapSaveContent(unwrapped, unwrapped.snapshot);
      const newDataObj = isWrappedEnvelope ? { ...dataObj, content: newContent } : JSON.parse(newContent);
      const newDataText = JSON.stringify(newDataObj);
      const newSizeBytes = Buffer.byteLength(newDataText, 'utf8');
      const newContentHash = sha256Hex(newDataText);

      preparedUpdates.push({
        slot: row.slot,
        oldVersion: row.version,
        newVersion: Number(row.version) + 1,
        newDataText,
        newSizeBytes,
        newContentHash,
        stats,
      });
      slotReports.push({
        slot: row.slot,
        mode: unwrapped.mode,
        status: dryRun ? 'would_update' : 'updated',
        version: `${row.version} -> ${Number(row.version) + 1}`,
        sizeBytes: newSizeBytes,
        ...stats,
      });
    }

    let profileUpdated = false;
    if (!dryRun) {
      const hasProfilesTable = !!db.prepare("SELECT name FROM sqlite_master WHERE type = 'table' AND name = 'account_game_profiles'").get();
      const accountCols = new Set(db.prepare('PRAGMA table_info(accounts)').all().map((c) => c.name));
      const saveCols = new Set(db.prepare('PRAGMA table_info(saves)').all().map((c) => c.name));

      const tx = db.transaction(() => {
        if (accountCols.has('is_premium') && accountCols.has('premium_until')) {
          db.prepare('UPDATE accounts SET is_premium = 1, premium_until = NULL, updated_at = ? WHERE id = ?').run(nowIso, account.id);
        }

        for (const u of preparedUpdates) {
          if (saveCols.has('content_sha256') && saveCols.has('client_saved_at')) {
            db.prepare(`
              UPDATE saves
              SET data = ?, version = ?, size_bytes = ?, updated_at = ?, content_sha256 = ?, client_saved_at = ?
              WHERE account_id = ? AND slot = ?
            `).run(u.newDataText, u.newVersion, u.newSizeBytes, nowIso, u.newContentHash, nowIso, account.id, u.slot);
          } else {
            db.prepare(`
              UPDATE saves
              SET data = ?, version = ?, size_bytes = ?, updated_at = ?
              WHERE account_id = ? AND slot = ?
            `).run(u.newDataText, u.newVersion, u.newSizeBytes, nowIso, account.id, u.slot);
          }
        }

        if (hasProfilesTable) {
          const profCols = new Set(db.prepare('PRAGMA table_info(account_game_profiles)').all().map((c) => c.name));
          const prof = db.prepare('SELECT account_id, sovereigns FROM account_game_profiles WHERE account_id = ?').get(account.id);
          if (prof) {
            const nextSob = Math.max(Number(prof.sovereigns) || 0, grantAmount);
            if (profCols.has('synced_at')) {
              db.prepare('UPDATE account_game_profiles SET sovereigns = ?, synced_at = ? WHERE account_id = ?').run(nextSob, nowIso, account.id);
            } else {
              db.prepare('UPDATE account_game_profiles SET sovereigns = ? WHERE account_id = ?').run(nextSob, account.id);
            }
            profileUpdated = true;
          }
        }
      });
      tx();
    }

    return {
      ok: true,
      dryRun,
      dbPath,
      backupPath,
      account: {
        id: account.id,
        username: account.username,
        email: account.email,
        premiumEnabled: !dryRun ? true : Boolean(account.is_premium),
      },
      manifestStats: {
        equipmentCatalogCount: manifest.equipment.length,
        arcanaClassesCount: manifest.arcanaClassIds.length,
        jobTypesCount: manifest.jobTypes.length,
      },
      profileUpdated,
      savesFound: saves.length,
      slots: slotReports,
    };
  } finally {
    db.close();
  }
}

function parseCliArgs(argv) {
  const args = {
    dbPath: DEFAULT_DB_PATH,
    email: '2@gmail.com',
    manifestPath: DEFAULT_MANIFEST_PATH,
    grantAmount: DEFAULT_GRANT_AMOUNT,
    dryRun: false,
    skipBackup: false,
  };
  for (let i = 0; i < argv.length; i++) {
    const a = argv[i];
    if (a === '--db' && argv[i + 1]) args.dbPath = argv[++i];
    else if (a === '--email' && argv[i + 1]) args.email = argv[++i];
    else if (a === '--manifest' && argv[i + 1]) args.manifestPath = argv[++i];
    else if (a === '--amount' && argv[i + 1]) args.grantAmount = Number(argv[++i]);
    else if (a === '--dry-run') args.dryRun = true;
    else if (a === '--skip-backup') args.skipBackup = true;
  }
  return args;
}

if (process.argv[1] && path.resolve(process.argv[1]) === path.resolve(__filename)) {
  try {
    const opts = parseCliArgs(process.argv.slice(2));
    const result = grantQaAccountInDatabase(opts);
    console.log(JSON.stringify(result, null, 2));
  } catch (err) {
    console.error(`[grant_qa_account] ERRO: ${err.message}`);
    process.exit(1);
  }
}
