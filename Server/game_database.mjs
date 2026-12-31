import crypto from 'node:crypto';
import fs from 'node:fs/promises';
import path from 'node:path';

const DEV_FALLBACK_MASTER_PEPPER = 'ANU-COSMIC-SOVEREIGN-VAULT-2026-FFXI-119-KEY';

function resolveMasterPepper() {
  const configured = process.env.ANU_DB_MASTER_PEPPER;
  if (typeof configured === 'string' && configured.trim().length > 0) {
    return configured;
  }
  if (process.env.NODE_ENV === 'production') {
    throw new Error(
      'ANU_DB_MASTER_PEPPER must be set to a non-empty value when NODE_ENV=production; ' +
      'refusing insecure boot with the development fallback pepper.'
    );
  }
  return configured || DEV_FALLBACK_MASTER_PEPPER;
}

const MASTER_PEPPER = resolveMasterPepper();

// =============================================================================
// 1. COFRE CRIPTOGRÁFICO (AES-256-GCM + HMAC-SHA256 + SCRYPT/PBKDF2)
// =============================================================================
function deriveKey256(context) {
  return crypto.createHash('sha256').update(`${MASTER_PEPPER}|${context}`, 'utf8').digest();
}

export function computeHmacHex(input, context = '') {
  const key = deriveKey256(`KEYSIGN|${context}`);
  return crypto.createHmac('sha256', key).update(String(input ?? ''), 'utf8').digest('hex');
}

export function constantTimeHexEquals(a, b) {
  if (typeof a !== 'string' || typeof b !== 'string' || a.length !== b.length) return false;
  const bufA = Buffer.from(a, 'utf8');
  const bufB = Buffer.from(b, 'utf8');
  return crypto.timingSafeEqual(bufA, bufB);
}

export function hashPasswordScrypt(plainPassword, existingSaltHex = null) {
  const salt = existingSaltHex ? Buffer.from(existingSaltHex, 'hex') : crypto.randomBytes(16);
  const derived = crypto.scryptSync(`${plainPassword}|${MASTER_PEPPER}`, salt, 32);
  return {
    saltHex: salt.toString('hex'),
    hashHex: derived.toString('hex'),
  };
}

export function verifyPasswordScrypt(plainPassword, saltHex, expectedHashHex) {
  if (!plainPassword || !saltHex || !expectedHashHex) return false;
  const { hashHex } = hashPasswordScrypt(plainPassword, saltHex);
  return constantTimeHexEquals(hashHex, expectedHashHex);
}

export function encryptAes256Gcm(plainObjectOrString, contextSecret = '') {
  const plainText = typeof plainObjectOrString === 'string'
    ? plainObjectOrString
    : JSON.stringify(plainObjectOrString);

  const key = deriveKey256(`AES256GCM|${contextSecret}`);
  const iv = crypto.randomBytes(12);
  const cipher = crypto.createCipheriv('aes-256-gcm', key, iv);
  const encrypted = Buffer.concat([cipher.update(plainText, 'utf8'), cipher.final()]);
  const authTag = cipher.getAuthTag();

  const body = `${iv.toString('base64')}.${encrypted.toString('base64')}.${authTag.toString('base64')}`;
  const hmac = computeHmacHex(body, `ENVELOPE|${contextSecret}`);
  return `${body}.${hmac}`;
}

export function decryptAes256Gcm(envelope, contextSecret = '', parseJson = false) {
  if (!envelope || typeof envelope !== 'string') return { ok: false, error: 'Envelope vazio' };
  const parts = envelope.split('.');
  if (parts.length !== 4) return { ok: false, error: 'Formato criptográfico inválido' };

  const [ivB64, cipherB64, tagB64, providedHmac] = parts;
  const body = `${ivB64}.${cipherB64}.${tagB64}`;
  const expectedHmac = computeHmacHex(body, `ENVELOPE|${contextSecret}`);

  if (!constantTimeHexEquals(providedHmac, expectedHmac)) {
    return { ok: false, error: 'Assinatura HMAC-SHA256 inválida (tentativa de adulteração detectada!)' };
  }

  try {
    const key = deriveKey256(`AES256GCM|${contextSecret}`);
    const decipher = crypto.createDecipheriv('aes-256-gcm', key, Buffer.from(ivB64, 'base64'));
    decipher.setAuthTag(Buffer.from(tagB64, 'base64'));
    const decrypted = Buffer.concat([
      decipher.update(Buffer.from(cipherB64, 'base64')),
      decipher.final(),
    ]).toString('utf8');

    return {
      ok: true,
      data: parseJson ? JSON.parse(decrypted) : decrypted,
    };
  } catch (err) {
    return { ok: false, error: `Falha na descriptografia AES-256-GCM: ${err.message}` };
  }
}

// =============================================================================
// 2. SISTEMA DE KEY DE ATIVAÇÃO CRIPTOGRAFADA (ANU-EEEE-SSSS-GGGG-HHHH)
// =============================================================================
export function generateOfficialActivationKey(editionCode = 'SOVR', serialNumber = 1001) {
  const ed = String(editionCode || 'SOVR').toUpperCase().padEnd(4, 'X').slice(0, 4);
  const ser = String(serialNumber % 10000).padStart(4, '0');
  const payload = `ANU-${ed}-${ser}`;
  const fullHmac = computeHmacHex(payload, 'ACTIVATION-AUTHORITY-V1').toUpperCase();
  const sig1 = fullHmac.slice(0, 4);
  const sig2 = fullHmac.slice(4, 8);
  return `${payload}-${sig1}-${sig2}`;
}

export function verifyActivationKeySignature(activationKey) {
  if (!activationKey || typeof activationKey !== 'string') return false;
  const clean = activationKey.trim().toUpperCase();
  const parts = clean.split('-');
  if (parts.length !== 5 || parts[0] !== 'ANU') return false;
  if (parts.slice(1).some((p) => p.length !== 4)) return false;

  const payload = `${parts[0]}-${parts[1]}-${parts[2]}`;
  const fullHmac = computeHmacHex(payload, 'ACTIVATION-AUTHORITY-V1').toUpperCase();
  return constantTimeHexEquals(parts[3], fullHmac.slice(0, 4))
    && constantTimeHexEquals(parts[4], fullHmac.slice(4, 8));
}

// =============================================================================
// 3. DISCOS DE CHECKPOINT OFICIAIS (SAVE EXCLUSIVO NESSES LOCAIS)
// =============================================================================
export const OFFICIAL_CHECKPOINT_DISCS = [
  {
    discId: 'disc_01_terra_nova_citadel',
    discName: 'Disco de Checkpoint — Cidadela de Terra Nova',
    planetId: 'planet_01_terra_nova',
    posX: 0,
    posY: 0,
    posZ: 0,
    activationRadius: 3.5,
  },
  {
    discId: 'disc_02_terra_nova_wilds',
    discName: 'Disco de Checkpoint — Vale Bioluminescente',
    planetId: 'planet_01_terra_nova',
    posX: 28,
    posY: 0,
    posZ: 16,
    activationRadius: 3.5,
  },
  {
    discId: 'disc_03_aetherion_sanctuary',
    discName: 'Disco de Checkpoint — Santuário de Aetherion',
    planetId: 'planet_02_aetherion',
    posX: 12,
    posY: 0,
    posZ: -8,
    activationRadius: 3.5,
  },
  {
    discId: 'disc_04_pyros_caldera',
    discName: 'Disco de Checkpoint — Bigorna de Pyros IV',
    planetId: 'planet_03_pyros_iv',
    posX: -18,
    posY: 0,
    posZ: 22,
    activationRadius: 3.5,
  },
  {
    discId: 'disc_05_khardun_cenario_a',
    discName: 'Disco de Checkpoint — Khar-Dûn · Entrada das Ruínas',
    planetId: 'planet_khar_dun',
    posX: 0,
    posY: 0,
    posZ: 0,
    activationRadius: 6.0,
  },
  {
    discId: 'disc_06_khardun_cenario_b',
    discName: 'Disco de Checkpoint — Khar-Dûn · Gruta dos Cristais',
    planetId: 'planet_khar_dun',
    posX: 18,
    posY: 0,
    posZ: -12,
    activationRadius: 6.0,
  },
  {
    discId: 'disc_07_khardun_boss_entry',
    discName: 'Disco de Checkpoint — Khar-Dûn · Entrada do Colosso',
    planetId: 'planet_khar_dun',
    posX: 0,
    posY: 0,
    posZ: 36,
    activationRadius: 6.0,
  },
  {
    discId: 'disc_08_mothership_bridge',
    discName: 'Disco de Checkpoint — Nave-Mãe · Ponte & Hangar',
    planetId: 'mothership_base',
    posX: 0,
    posY: 0,
    posZ: 0,
    activationRadius: 6.0,
  },
  {
    discId: 'disc_09_vael_mora_observatory',
    discName: 'Disco de Checkpoint — Vael-Mora · Observatório Áureo',
    planetId: 'planet_vael_mora',
    posX: 0,
    posY: 0,
    posZ: 0,
    activationRadius: 6.0,
  },
  {
    discId: 'disc_10_aurea_nexo_atrium',
    discName: 'Disco de Checkpoint — Áurea-Nexo · Átrio do Soberano',
    planetId: 'planet_aurea_nexo',
    posX: 0,
    posY: 0,
    posZ: 0,
    activationRadius: 8.0,
  },
  {
    discId: 'disc_11_ferrum_ix_refinery',
    discName: 'Disco de Checkpoint — Ferrum-IX · Refinaria Central',
    planetId: 'planet_ferrum',
    posX: 0,
    posY: 0,
    posZ: 0,
    activationRadius: 6.0,
  },
  {
    discId: 'disc_12_no_zero_metronome',
    discName: 'Disco de Checkpoint — Nó-Zero · Torre do Metrônomo',
    planetId: 'planet_cristal',
    posX: 0,
    posY: 0,
    posZ: 0,
    activationRadius: 6.0,
  },
  {
    discId: 'disc_13_miragem_cloister',
    discName: 'Disco de Checkpoint — Miragem de Vidro · Claustro do Xadrez',
    planetId: 'planet_duna',
    posX: 0,
    posY: 0,
    posZ: 0,
    activationRadius: 6.0,
  },
  {
    discId: 'disc_14_selva_vyr_spores',
    discName: 'Disco de Checkpoint — Selva de Vyr · Pântano de Esporos',
    planetId: 'planet_vyr',
    posX: 0,
    posY: 0,
    posZ: 0,
    activationRadius: 6.0,
  },
  {
    discId: 'disc_15_fenda_destrocos_hub',
    discName: 'Disco de Checkpoint — Fenda dos Destroços · Cemitério de Cascos',
    planetId: 'planet_fenda',
    posX: 0,
    posY: 0,
    posZ: 0,
    activationRadius: 6.0,
  },
  {
    discId: 'disc_16_eclipse_sanctuary',
    discName: 'Disco de Checkpoint — Santuário do Eclipse · Altar da Penumbra',
    planetId: 'planet_eclipse',
    posX: 0,
    posY: 0,
    posZ: 0,
    activationRadius: 6.0,
  },
  {
    discId: 'disc_17_mar_nevoa_convoy',
    discName: 'Disco de Checkpoint — Mar de Névoa Ômega · Proa da Maré-Sem-Mapa',
    planetId: 'planet_mar_nevoa',
    posX: 0,
    posY: 0,
    posZ: 0,
    activationRadius: 6.0,
  },
  {
    discId: 'disc_18_coracao_anu_throne',
    discName: 'Disco de Checkpoint — Coração Estilhaçado de ANU · Trono da Convergência',
    planetId: 'planet_anu_core',
    posX: 0,
    posY: 0,
    posZ: 0,
    activationRadius: 8.0,
  },
  {
    discId: 'disc_19_porto_livre_anu',
    discName: 'Disco de Checkpoint — Porto Livre de ANU · Memorial Aberto',
    planetId: 'planet_porto_livre',
    posX: 0,
    posY: 0,
    posZ: 0,
    activationRadius: 8.0,
  },
];

// =============================================================================
// 4. MOTOR COMPLETO DO BANCO DE DADOS (8 TABELAS + ESCUDO ANTI-CHEAT)
// =============================================================================
export function createCompleteGameDatabase(initialVault = null) {
  const db = {
    accounts: initialVault?.accounts || {},                     // accountId -> record
    accountsByUsername: initialVault?.accountsByUsername || {}, // usernameLower -> accountId
    activationKeysVault: initialVault?.activationKeysVault || {}, // keyFingerprint -> record
    checkpointDiscSaves: initialVault?.checkpointDiscSaves || {}, // accountId -> encrypted checkpoint record
    playerProgressionFfxi: initialVault?.playerProgressionFfxi || {}, // accountId -> FFXI 1-119, 22 classes 1-100, 22 Deities, 5 GearSwaps
    playerWeaponsAndCrystals: initialVault?.playerWeaponsAndCrystals || {}, // accountId -> Star Dust, 22 Class Weapons Tier 1-5, Legendary Inheritances
    cosmic4LayersAndPlanets: initialVault?.cosmic4LayersAndPlanets || {}, // accountId -> 4 Layers, 11 Planets, Quests, 9 Legendary Unlocks
    storyAndPlanetaryBase: initialVault?.storyAndPlanetaryBase || {}, // accountId -> Story Chronicles, Puzzles, Base Buildings, Pet
    playerPlanetConquests: initialVault?.playerPlanetConquests || {}, // accountId -> { [planetId]: record }
    playerCosmicActs: initialVault?.playerCosmicActs || {},           // accountId -> { [actId]: record }
    playerSpaceBounties: initialVault?.playerSpaceBounties || {},     // accountId -> { [bountyId]: record }
    securityAuditLog: initialVault?.securityAuditLog || [],
  };

  // Semeia 10 Keys de Ativação Oficiais Criptografadas no Cofre
  for (let serial = 1001; serial <= 1010; serial++) {
    const rawKey = generateOfficialActivationKey('SOVR', serial);
    const fp = computeHmacHex(rawKey, 'KEY-FINGERPRINT');
    if (!db.activationKeysVault[fp]) {
      db.activationKeysVault[fp] = {
        keyFingerprintHash: fp,
        encryptedKeyEnvelope: encryptAes256Gcm(rawKey, 'VAULT-KEY'),
        editionCode: 'SOVR',
        serialNumber: serial,
        boundAccountId: null,
        isConsumed: false,
        isRevoked: false,
        issuedAtUtc: new Date().toISOString(),
        consumedAtUtc: null,
      };
    }
  }

  function recordSecurityAudit(accountId, eventType, severity, details) {
    const entry = {
      eventId: 'sec_' + crypto.randomBytes(6).toString('hex'),
      accountId: accountId || null,
      eventType,
      severity,
      details,
      recordedAtUtc: new Date().toISOString(),
    };
    db.securityAuditLog.push(entry);
    if (accountId && db.accounts[accountId]) {
      db.accounts[accountId].tamperStrikes = (db.accounts[accountId].tamperStrikes || 0) + 1;
      if (db.accounts[accountId].tamperStrikes >= 5) {
        db.accounts[accountId].isBannedForHacking = true;
      }
    }
    return entry;
  }

  function createDefaultCosmic4LayersRecord(accountId, now = new Date().toISOString()) {
    return {
      accountId,
      activeCosmicLayer: 1,
      shipPosX: 14,
      shipPosY: 0,
      shipPosZ: 0,
      visitedPlanetsJson: JSON.stringify(['planet_01_terra_nova']),
      completedQuests2Json: JSON.stringify([]),
      hiddenMissionsJson: JSON.stringify([]),
      unlockedLegendariesJson: JSON.stringify([]),
      defeatedEnemyFleetsJson: JSON.stringify([]),
      updatedAtUtc: now,
    };
  }

  function createDefaultStoryAndBaseRecord(accountId, now = new Date().toISOString()) {
    return {
      accountId,
      currentStoryChapter: 0,
      sovereignSacrificeCarrier: 'PRINCE_OF_ANU',
      solvedPuzzlesJson: JSON.stringify([]),
      lifeDeathChoicesJson: JSON.stringify([]),
      baseBuildingsJson: JSON.stringify({
        baseHub: 1,
        hangar: 1,
        starshipFactory: 1,
        planetaryMine: 1,
        biodome: 1,
        barracks: 1,
        mothershipPad: 1,
        spiderCollectors: 3,
      }),
      equippedPetId: 'pet_roundrover',
      updatedAtUtc: now,
    };
  }

  function initializeDefaultTablesForAccount(accountId) {
    const now = new Date().toISOString();

    db.playerProgressionFfxi[accountId] = {
      accountId,
      characterLevel: 1,
      itemLevel: 1,
      masterLevel: 0,
      subjobLevelCap: 49,
      activeClassId: 'cavaleiro_vazio',
      isLegendaryArchetype: false,
      encryptedClasses100Json: encryptAes256Gcm({ cavaleiro_vazio: { level: 1, jobPoints: 0 } }, accountId),
      encryptedDeities22Json: encryptAes256Gcm({ unlockedDeities: [] }, accountId),
      encryptedGearswaps5Json: encryptAes256Gcm({
        Idle: {},
        TpEngaged: {},
        WeaponSkill: {},
        Precast: {},
        Midcast: {},
      }, accountId),
      updatedAtUtc: now,
    };

    db.playerWeaponsAndCrystals[accountId] = {
      accountId,
      crystalDustBalance: 50,
      galacticCredits: 250,
      metalsOre: 100,
      organicBiomass: 100,
      prismMinerals: 100,
      activeWeaponId: 'wpn_cls_cavaleiro_vazio',
      encryptedWeaponsTierJson: encryptAes256Gcm({
        wpn_cls_cavaleiro_vazio: { tier: 1, level: 1, totalCrystalDustInvested: 0 },
      }, accountId),
      encryptedInheritancesJson: encryptAes256Gcm({ inheritedLegendaryWeapons: [], inheritedUniqueSkills: [] }, accountId),
      encryptedCrystalLootJson: encryptAes256Gcm({ crystalLoots: [] }, accountId),
      updatedAtUtc: now,
    };

    db.cosmic4LayersAndPlanets[accountId] = createDefaultCosmic4LayersRecord(accountId, now);
    db.storyAndPlanetaryBase[accountId] = createDefaultStoryAndBaseRecord(accountId, now);
  }

  return {
    rawState: db,

    registerAccount({ username, password, activationKey = null, displayName, protagonistChoice = 'PRINCE_OF_ANU', preferredLanguage = 'BR' }) {
      if (!username || String(username).trim().length < 3) {
        return { ok: false, error: 'Nome de usuário inválido (mínimo 3 caracteres).' };
      }
      if (!password || String(password).length < 4) {
        return { ok: false, error: 'Senha inválida (mínimo 4 caracteres).' };
      }
      const hasActivationKey = Boolean(activationKey && String(activationKey).trim().length > 0);
      if (hasActivationKey && !verifyActivationKeySignature(activationKey)) {
        recordSecurityAudit(null, 'KEY_FORGERY', 'HIGH', `Tentativa de registro com Key falsificada: ${activationKey}`);
        return { ok: false, error: 'Key de Ativação inválida ou assinatura criptográfica falsificada!' };
      }

      const cleanUser = String(username).trim();
      const userLower = cleanUser.toLowerCase();
      if (db.accountsByUsername[userLower]) {
        return { ok: false, error: 'Usuário já registrado.' };
      }

      let cleanKey = null;
      let keyFp = null;
      let vaultEntry = null;
      if (hasActivationKey) {
        cleanKey = activationKey.trim().toUpperCase();
        keyFp = computeHmacHex(cleanKey, 'KEY-FINGERPRINT');
        vaultEntry = db.activationKeysVault[keyFp];
        if (vaultEntry && (vaultEntry.isConsumed || vaultEntry.isRevoked)) {
          recordSecurityAudit(null, 'KEY_REUSE', 'MEDIUM', `Tentativa de reuso da Key ${keyFp}`);
          return { ok: false, error: 'Esta Key de Ativação já foi utilizada por outra conta!' };
        }
      }

      const accountId = 'acc_' + computeHmacHex(userLower, 'ACCOUNT-ID').slice(0, 12);
      const { saltHex, hashHex } = hashPasswordScrypt(password);
      const now = new Date().toISOString();

      const account = {
        accountId,
        username: cleanUser,
        displayName: displayName || cleanUser,
        passwordSaltHex: saltHex,
        passwordHashHex: hashHex,
        encryptedActivationKey: hasActivationKey ? encryptAes256Gcm(cleanKey, accountId) : null,
        activationKeyFingerprint: keyFp,
        protagonistChoice,
        preferredLanguage,
        isActivated: true,
        isBannedForHacking: false,
        tamperStrikes: 0,
        lastPacketSequence: 0,
        createdAtUtc: now,
        lastLoginUtc: now,
      };

      db.accounts[accountId] = account;
      db.accountsByUsername[userLower] = accountId;

      if (hasActivationKey && keyFp) {
        db.activationKeysVault[keyFp] = {
          keyFingerprintHash: keyFp,
          encryptedKeyEnvelope: encryptAes256Gcm(cleanKey, 'VAULT-KEY'),
          editionCode: cleanKey.split('-')[1],
          serialNumber: Number(cleanKey.split('-')[2]) || 0,
          boundAccountId: accountId,
          isConsumed: true,
          isRevoked: false,
          issuedAtUtc: vaultEntry?.issuedAtUtc || now,
          consumedAtUtc: now,
        };
      }

      initializeDefaultTablesForAccount(accountId);

      // Cria Checkpoint Inicial vinculado ao login do usuário
      this.saveAtCheckpointDisc({
        accountId,
        planetId: 'planet_01_terra_nova',
        playerPos: { x: 0, y: 0, z: 0 },
        statePayload: { note: 'Initial Sovereign Account Record', crystalDust: 50, level: 1 },
      });

      const sessionToken = encryptAes256Gcm({ accountId, username: cleanUser, issuedAt: Date.now() }, 'SESSION-TOKEN');
      return {
        ok: true,
        accountId,
        username: cleanUser,
        displayName: account.displayName,
        sessionToken,
        message: 'Conta criada e vinculada ao Banco de Dados com sucesso!',
      };
    },

    loginAccount({ username, password, activationKey = null }) {
      const userLower = String(username || '').trim().toLowerCase();
      const accountId = db.accountsByUsername[userLower];
      const account = accountId ? db.accounts[accountId] : null;
      if (!account) {
        return { ok: false, error: 'Credenciais inválidas.' };
      }
      if (account.isBannedForHacking) {
        return { ok: false, error: 'Conta banida pelo escudo Anti-Cheat por violação de segurança.' };
      }
      if (!verifyPasswordScrypt(password, account.passwordSaltHex, account.passwordHashHex)) {
        recordSecurityAudit(accountId, 'FAILED_LOGIN', 'LOW', 'Senha incorreta');
        return { ok: false, error: 'Credenciais inválidas.' };
      }

      if (account.encryptedActivationKey) {
        const storedKeyRes = decryptAes256Gcm(account.encryptedActivationKey, accountId, false);
        if (!storedKeyRes.ok) {
          recordSecurityAudit(accountId, 'KEY_ENVELOPE_TAMPER', 'CRITICAL', storedKeyRes.error);
          return { ok: false, error: 'Envelope criptográfico da Key corrompido!' };
        }

        if (activationKey) {
          const cleanKey = String(activationKey).trim().toUpperCase();
          if (!constantTimeHexEquals(cleanKey, storedKeyRes.data)) {
            recordSecurityAudit(accountId, 'KEY_MISMATCH', 'HIGH', 'Key informada não pertence à conta');
            return { ok: false, error: 'A Key de Ativação informada não pertence a esta conta!' };
          }
        }
      }

      account.lastLoginUtc = new Date().toISOString();
      const sessionToken = encryptAes256Gcm({ accountId, username: account.username, issuedAt: Date.now() }, 'SESSION-TOKEN');
      return {
        ok: true,
        accountId,
        username: account.username,
        displayName: account.displayName,
        sessionToken,
        lastCheckpoint: this.getPublicCheckpointSummary(accountId),
      };
    },

    /**
     * REGRA DE OURO DO CHECKPOINT:
     * O jogo SÓ salva se o jogador estiver dentro do raio de um Disco de Checkpoint oficial.
     */
    saveAtCheckpointDisc({ accountId, planetId, playerPos, statePayload, packetSequence = null, campaignId = null }) {
      const account = db.accounts[accountId];
      if (!account) return { ok: false, error: 'Conta não encontrada.' };
      if (account.isBannedForHacking) return { ok: false, error: 'Conta bloqueada por Anti-Cheat.' };

      if (packetSequence !== null) {
        if (Number(packetSequence) <= account.lastPacketSequence) {
          recordSecurityAudit(accountId, 'PACKET_REPLAY', 'HIGH', `Seq ${packetSequence} <= ${account.lastPacketSequence}`);
          return { ok: false, error: 'Replay Attack bloqueado pelo Anti-Cheat!' };
        }
        account.lastPacketSequence = Number(packetSequence);
      }

      const px = Number(playerPos?.x ?? 0);
      const py = Number(playerPos?.y ?? 0);
      const pz = Number(playerPos?.z ?? 0);

      const disc = OFFICIAL_CHECKPOINT_DISCS.find((d) => {
        if (d.planetId !== planetId) return false;
        const dx = px - d.posX;
        const dy = py - d.posY;
        const dz = pz - d.posZ;
        return Math.sqrt(dx * dx + dy * dy + dz * dz) <= d.activationRadius;
      });

      if (!disc) {
        recordSecurityAudit(accountId, 'ILLEGAL_SAVE_OUTSIDE_DISC', 'MEDIUM', `Tentativa de save fora de Disco em ${planetId} (${px},${py},${pz})`);
        return {
          ok: false,
          error: 'BLOQUEADO: O progresso do jogo só pode ser salvo nos Discos de Checkpoint de Anu!',
        };
      }

      // Validação Anti-Cheat dos limites de nível, Divindade e Pó de Estrela no payload
      if (statePayload) {
        const charLv = Number(statePayload.characterLevel ?? 1);
        const clsLv = Number(statePayload.classLevel ?? 1);
        const iLv = Number(statePayload.itemLevel ?? 1);
        if (charLv < 1 || charLv > 99 || clsLv < 1 || clsLv > 100 || iLv > 119) {
          recordSecurityAudit(accountId, 'STAT_HACK', 'CRITICAL', `Níveis ilegais: char=${charLv}, cls=${clsLv}, iLv=${iLv}`);
          return { ok: false, error: 'ANTI-CHEAT: Valores de nível adulterados detectados!' };
        }
        if (statePayload.isLegendaryArchetype && statePayload.hasSupremeDeityActive) {
          recordSecurityAudit(accountId, 'DEITY_HACK', 'CRITICAL', 'Tentativa de ativar Suprema Divindade em Herói Lendário');
          return { ok: false, error: 'ANTI-CHEAT: Arquétipos Lendários não possuem Suprema Divindade!' };
        }
      }

      const prev = db.checkpointDiscSaves[accountId];
      const nextVersion = (prev?.monotonicSaveVersion || 0) + 1;
      const now = new Date().toISOString();
      const cleanCampaignId = campaignId ? String(campaignId).trim().slice(0, 64) : null;

      const snapshotToEncrypt = {
        accountId,
        campaignId: cleanCampaignId,
        discId: disc.discId,
        discName: disc.discName,
        planetId: disc.planetId,
        respawnPos: { x: disc.posX, y: disc.posY, z: disc.posZ },
        monotonicSaveVersion: nextVersion,
        savedAtUtc: now,
        statePayload: statePayload || {},
      };

      const encryptedEnvelope = encryptAes256Gcm(snapshotToEncrypt, `CHECKPOINT|${accountId}`);
      const stateHmac = computeHmacHex(encryptedEnvelope, `CHK-SIG|${accountId}`);

      db.checkpointDiscSaves[accountId] = {
        saveId: `chk_${accountId}_v${nextVersion}`,
        accountId,
        campaignId: cleanCampaignId,
        checkpointDiscId: disc.discId,
        checkpointDiscName: disc.discName,
        planetId: disc.planetId,
        cosmicLayer: 1,
        respawnPosX: disc.posX,
        respawnPosY: disc.posY,
        respawnPosZ: disc.posZ,
        monotonicSaveVersion: nextVersion,
        encryptedStateEnvelope: encryptedEnvelope,
        stateHmacSignature: stateHmac,
        savedAtUtc: now,
      };

      return {
        ok: true,
        banner: `CHECK POINT SAVED — ${disc.discName}`,
        campaignId: cleanCampaignId,
        checkpointDiscId: disc.discId,
        checkpointDiscName: disc.discName,
        planetId: disc.planetId,
        respawnPos: { x: disc.posX, y: disc.posY, z: disc.posZ },
        monotonicSaveVersion: nextVersion,
        savedAtUtc: now,
      };
    },

    /**
     * Chamado quando o jogador MORRE:
     * Valida a assinatura HMAC-SHA256, descriptografa o último Checkpoint em AES-256-GCM
     * e retorna o jogador exatamente para o último Disco de Checkpoint — bloqueando
     * qualquer tentativa de puxar checkpoint de OUTRA campanha quando campaignId diverge!
     */
    respawnAtLastCheckpoint({ accountId, campaignId = null }) {
      const record = db.checkpointDiscSaves[accountId];
      if (!record) {
        const defaultDisc = OFFICIAL_CHECKPOINT_DISCS[0];
        return {
          ok: true,
          checkpointDiscId: defaultDisc.discId,
          checkpointDiscName: defaultDisc.discName,
          planetId: defaultDisc.planetId,
          respawnPos: { x: defaultDisc.posX, y: defaultDisc.posY, z: defaultDisc.posZ },
          restoredState: {},
          message: 'Você morreu! Retornando ao Disco de Checkpoint Inicial.',
        };
      }

      const expectedCampaign = campaignId ? String(campaignId).trim() : '';
      if (expectedCampaign && record.campaignId && record.campaignId.toLowerCase() !== expectedCampaign.toLowerCase()) {
        return {
          ok: false,
          code: 'campaign_mismatch',
          error: 'Checkpoint salvo pertence a outra campanha — restauração cruzada bloqueada.',
          savedCampaignId: record.campaignId,
        };
      }

      const expectedHmac = computeHmacHex(record.encryptedStateEnvelope, `CHK-SIG|${accountId}`);
      if (!constantTimeHexEquals(record.stateHmacSignature, expectedHmac)) {
        recordSecurityAudit(accountId, 'CHECKPOINT_HMAC_TAMPER', 'CRITICAL', 'Assinatura do Checkpoint inválida');
        return { ok: false, error: 'ANTI-CHEAT: O Checkpoint salvo foi adulterado!' };
      }

      const dec = decryptAes256Gcm(record.encryptedStateEnvelope, `CHECKPOINT|${accountId}`, true);
      if (!dec.ok) {
        recordSecurityAudit(accountId, 'CHECKPOINT_DECRYPT_FAIL', 'CRITICAL', dec.error);
        return { ok: false, error: dec.error };
      }

      return {
        ok: true,
        campaignId: record.campaignId ?? null,
        checkpointDiscId: record.checkpointDiscId,
        checkpointDiscName: record.checkpointDiscName,
        planetId: record.planetId,
        respawnPos: { x: record.respawnPosX, y: record.respawnPosY, z: record.respawnPosZ },
        monotonicSaveVersion: record.monotonicSaveVersion,
        restoredState: dec.data.statePayload,
        message: `Você morreu! Renascendo no último Disco de Checkpoint: ${record.checkpointDiscName}.`,
      };
    },

    getPublicCheckpointSummary(accountId) {
      const r = db.checkpointDiscSaves[accountId];
      if (!r) return null;
      return {
        campaignId: r.campaignId ?? null,
        checkpointDiscId: r.checkpointDiscId,
        checkpointDiscName: r.checkpointDiscName,
        planetId: r.planetId,
        respawnPos: { x: r.respawnPosX, y: r.respawnPosY, z: r.respawnPosZ },
        monotonicSaveVersion: r.monotonicSaveVersion,
        savedAtUtc: r.savedAtUtc,
      };
    },

    getFullAccountDatabaseRecord(accountId) {
      const acc = db.accounts[accountId];
      if (!acc) return { ok: false, error: 'Conta não encontrada.' };
      return {
        ok: true,
        account: {
          accountId: acc.accountId,
          username: acc.username,
          displayName: acc.displayName,
          protagonistChoice: acc.protagonistChoice,
          preferredLanguage: acc.preferredLanguage,
          isActivated: acc.isActivated,
          isBannedForHacking: acc.isBannedForHacking,
          tamperStrikes: acc.tamperStrikes,
        },
        lastCheckpoint: this.getPublicCheckpointSummary(accountId),
        ffxiProgression: db.playerProgressionFfxi[accountId] || null,
        weaponsAndCrystals: db.playerWeaponsAndCrystals[accountId] || null,
        cosmic4LayersAndPlanets: db.cosmic4LayersAndPlanets[accountId] || null,
        storyAndPlanetaryBase: db.storyAndPlanetaryBase[accountId] || null,
      };
    },

    upsertStoryAndPlanetaryBase(accountId, patch = {}) {
      if (!accountId) return { ok: false, error: 'accountId obrigatório.' };
      const now = new Date().toISOString();
      const prev = db.storyAndPlanetaryBase[accountId] || createDefaultStoryAndBaseRecord(accountId, now);
      const next = { ...prev, ...patch, accountId, updatedAtUtc: now };
      db.storyAndPlanetaryBase[accountId] = next;
      return { ok: true, storyAndPlanetaryBase: next };
    },

    upsertCosmic4LayersAndPlanets(accountId, patch = {}) {
      if (!accountId) return { ok: false, error: 'accountId obrigatório.' };
      const now = new Date().toISOString();
      const prev = db.cosmic4LayersAndPlanets[accountId] || createDefaultCosmic4LayersRecord(accountId, now);
      const next = { ...prev, ...patch, accountId, updatedAtUtc: now };
      db.cosmic4LayersAndPlanets[accountId] = next;
      return { ok: true, cosmic4LayersAndPlanets: next };
    },

    // @deprecated LEGACY-ONLY: CRUD do cofre JSON em memória (não usado por /api/conquest/*).
    // A fonte autoritativa de conquista planetária é SQLite via Server/planet_conquest.mjs
    // (player_planet_conquests, conquest_battle_sessions, conquest_defeat_cooldowns).
    // Mantido apenas para compatibilidade com testes legados; não adicionar novas chamadas.
    listPlanetConquests(accountId) {
      if (!accountId) return [];
      return Object.values(db.playerPlanetConquests[accountId] || {});
    },

    getPlanetConquest(accountId, planetId) {
      if (!accountId || !planetId) return null;
      return db.playerPlanetConquests[accountId]?.[String(planetId)] || null;
    },

    upsertPlanetConquest(accountId, planetId, patch = {}) {
      if (!accountId || !planetId) return { ok: false, error: 'accountId e planetId obrigatórios.' };
      const key = String(planetId);
      if (!db.playerPlanetConquests[accountId]) db.playerPlanetConquests[accountId] = {};
      const prev = db.playerPlanetConquests[accountId][key] || {
        accountId,
        planetId: key,
        stage: 0,
        orbitCleared: false,
        groundBattleWon: false,
        colonyLevel: 1,
        siegeActive: false,
      };
      const next = { ...prev, ...patch, accountId, planetId: key, updatedAtUtc: new Date().toISOString() };
      db.playerPlanetConquests[accountId][key] = next;
      return { ok: true, record: next };
    },

    deletePlanetConquest(accountId, planetId) {
      if (!accountId || !planetId) return { ok: false, error: 'accountId e planetId obrigatórios.' };
      const map = db.playerPlanetConquests[accountId];
      if (!map || !map[String(planetId)]) return { ok: false, error: 'Registro não encontrado.' };
      delete map[String(planetId)];
      return { ok: true };
    },

    listCosmicActs(accountId) {
      if (!accountId) return [];
      return Object.values(db.playerCosmicActs[accountId] || {});
    },

    getCosmicAct(accountId, actId) {
      if (!accountId || !actId) return null;
      return db.playerCosmicActs[accountId]?.[String(actId)] || null;
    },

    upsertCosmicAct(accountId, actId, patch = {}) {
      if (!accountId || !actId) return { ok: false, error: 'accountId e actId obrigatórios.' };
      const key = String(actId);
      if (!db.playerCosmicActs[accountId]) db.playerCosmicActs[accountId] = {};
      const prev = db.playerCosmicActs[accountId][key] || {
        accountId,
        actId: key,
        clearsCount: 0,
      };
      const next = { ...prev, ...patch, accountId, actId: key, updatedAtUtc: new Date().toISOString() };
      db.playerCosmicActs[accountId][key] = next;
      return { ok: true, record: next };
    },

    listSpaceBounties(accountId) {
      if (!accountId) return [];
      return Object.values(db.playerSpaceBounties[accountId] || {});
    },

    getSpaceBounty(accountId, bountyId) {
      if (!accountId || !bountyId) return null;
      return db.playerSpaceBounties[accountId]?.[String(bountyId)] || null;
    },

    upsertSpaceBounty(accountId, bountyId, patch = {}) {
      if (!accountId || !bountyId) return { ok: false, error: 'accountId e bountyId obrigatórios.' };
      const key = String(bountyId);
      if (!db.playerSpaceBounties[accountId]) db.playerSpaceBounties[accountId] = {};
      const prev = db.playerSpaceBounties[accountId][key] || {
        accountId,
        bountyId: key,
        status: 'active',
        rewardGranted: false,
      };
      const next = { ...prev, ...patch, accountId, bountyId: key, updatedAtUtc: new Date().toISOString() };
      db.playerSpaceBounties[accountId][key] = next;
      return { ok: true, record: next };
    },

    deleteSpaceBounty(accountId, bountyId) {
      if (!accountId || !bountyId) return { ok: false, error: 'accountId e bountyId obrigatórios.' };
      const map = db.playerSpaceBounties[accountId];
      if (!map || !map[String(bountyId)]) return { ok: false, error: 'Bounty não encontrada.' };
      delete map[String(bountyId)];
      return { ok: true };
    },

    getAvailableOfficialKeys() {
      const list = [];
      for (const entry of Object.values(db.activationKeysVault)) {
        if (!entry.isConsumed && !entry.isRevoked) {
          const dec = decryptAes256Gcm(entry.encryptedKeyEnvelope, 'VAULT-KEY', false);
          if (dec.ok) {
            list.push({
              editionCode: entry.editionCode,
              serialNumber: entry.serialNumber,
              activationKey: dec.data,
            });
          }
        }
      }
      return list;
    },

    async saveEncryptedVaultToDisk(filePath) {
      await fs.mkdir(path.dirname(filePath), { recursive: true });
      const encryptedFullDb = encryptAes256Gcm(db, 'MASTER-DISK-VAULT');
      await fs.writeFile(filePath, encryptedFullDb, 'utf8');
    },
  };
}

export async function loadEncryptedVaultFromDisk(filePath) {
  try {
    const raw = await fs.readFile(filePath, 'utf8');
    const res = decryptAes256Gcm(raw.trim(), 'MASTER-DISK-VAULT', true);
    return res.ok ? res.data : null;
  } catch {
    return null;
  }
}
