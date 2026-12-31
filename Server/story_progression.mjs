// =============================================================================
// Planet Discover — Backend Autoritativo de História, Quests, Diárias & Fases
// SQLite WAL + Bearer Auth + Anti-Skip + Anti-Dupe + Reset Diário UTC + Streak
// =============================================================================
import { CORS_HEADERS, createRateLimiter } from './account_store.mjs';
import {
  ANCHOR_NPCS,
  AUREA_NEXO_CONTRACTS,
  AUREA_NEXO_CONTRACT_SPECS,
  COLONY_PIONEER_QUESTS,
  COSMIC_STORY_ACTS,
  CREW_DIALOGUE_SCENES,
  DAILY_CHEST_SPEC,
  DAILY_TEMPLATES,
  MAIN_STORY_CHAPTERS,
  PLANETARY_FOUR_LAYER_QUESTS,
  SIDE_QUESTS,
  getFullStoryCodexSummary,
} from './story_codex.mjs';
import { createSpaceMissionsStore, ensureSpaceMissionsSchema } from './space_missions.mjs';

const MAX_BODY_BYTES = 32 * 1024;
const PHASE_ID_RE = /^[A-Za-z0-9_\-]{2,64}$/;
const WORLD_ID_RE = /^[A-Za-z0-9_:\-]{2,96}$/;
const STANCE_NONE = 0;
const STANCE_SHORTCUT = 1;
const STANCE_COMPASSION = 2;
const STANCE_THIRD_WAY = 3;
const MAX_HERO_LEVEL_GRACE = 5;

export const HABITAT_DISCOVERY_XP_REWARD = 150;
export const HABITAT_DISCOVERY_DUST_REWARD = 40;
export const MAX_DAILY_PROGRESS_DELTA = 4;
export const MAX_SIDE_PROGRESS_DELTA = 4;

export const CAMPAIGN_RESET_TABLES = Object.freeze([
  'account_anchor_fates',
  'account_quest_progress',
  'account_cosmic_acts',
  'account_phase_progress',
  'account_crew_scenes',
  'account_habitat_discoveries',
  'account_lore_shrines',
  'player_cosmic_acts',
  'player_space_bounties',
  'player_space_bounty_quotes',
  'player_planet_conquests',
  'conquest_battle_sessions',
  'conquest_defeat_cooldowns',
]);

const CHAPTER_BY_ID = new Map(MAIN_STORY_CHAPTERS.map((c) => [c.chapterId, c]));
const CHAPTER_BY_INDEX = new Map(MAIN_STORY_CHAPTERS.map((c) => [c.index, c]));
const ANCHOR_BY_ID = new Map(ANCHOR_NPCS.map((a) => [a.anchorNpcId, a]));
const SIDE_BY_ID = new Map(SIDE_QUESTS.map((q) => [q.questId, q]));
const PIONEER_BY_ID = new Map(COLONY_PIONEER_QUESTS.map((q) => [q.questId, q]));
const PLANETARY_BY_ID = new Map(PLANETARY_FOUR_LAYER_QUESTS.map((q) => [q.questId, q]));
const COSMIC_BY_ID = new Map(COSMIC_STORY_ACTS.map((a) => [a.actId, a]));
const SCENE_BY_ID = new Map(CREW_DIALOGUE_SCENES.map((s) => [s.sceneId, s]));
const DAILY_BY_ID = new Map(DAILY_TEMPLATES.map((t) => [t.templateId, t]));
const AUREA_SET = new Set(AUREA_NEXO_CONTRACTS);
const AUREA_SPEC_BY_ID = new Map(AUREA_NEXO_CONTRACT_SPECS.map((s) => [s.contractId, s]));

function parseJsonArray(raw, fallback = []) {
  try {
    const val = JSON.parse(raw || '[]');
    return Array.isArray(val) ? val : fallback;
  } catch {
    return fallback;
  }
}

function sendJson(res, status, payload, extraHeaders = {}) {
  res.writeHead(status, { 'Content-Type': 'application/json; charset=utf-8', ...CORS_HEADERS, ...extraHeaders });
  res.end(JSON.stringify(payload));
}

async function readJsonBody(req) {
  const chunks = [];
  let total = 0;
  for await (const chunk of req) {
    total += chunk.length;
    if (total > MAX_BODY_BYTES) {
      const err = new Error('Payload muito grande.');
      err.status = 413;
      err.code = 'payload_too_large';
      throw err;
    }
    chunks.push(chunk);
  }
  const raw = Buffer.concat(chunks).toString('utf8').trim();
  if (!raw) return {};
  let parsed;
  try {
    parsed = JSON.parse(raw);
  } catch {
    const err = new Error('JSON inválido.');
    err.status = 400;
    err.code = 'invalid_json';
    throw err;
  }
  if (!parsed || typeof parsed !== 'object' || Array.isArray(parsed)) {
    const err = new Error('Corpo JSON deve ser um objeto.');
    err.status = 400;
    err.code = 'invalid_body';
    throw err;
  }
  return parsed;
}

export function getUtcDayString(nowMs = Date.now()) {
  return new Date(nowMs).toISOString().slice(0, 10);
}

function getPrevUtcDayString(utcDay) {
  const ms = Date.parse(`${utcDay}T00:00:00Z`);
  return new Date(ms - 86400 * 1000).toISOString().slice(0, 10);
}

function pickFiveDailyTemplates(accountId, utcDay) {
  const seedStr = `${accountId}|${utcDay}`;
  let h = 2166136261;
  for (let i = 0; i < seedStr.length; i++) {
    h ^= seedStr.charCodeAt(i);
    h = Math.imul(h, 16777619);
  }
  const pool = [...DAILY_TEMPLATES];
  const picked = [];
  while (picked.length < DAILY_CHEST_SPEC.requiredClaims && pool.length > 0) {
    h = Math.imul(h ^ (h >>> 15), 2246822507);
    const idx = (h >>> 0) % pool.length;
    picked.push(pool.splice(idx, 1)[0]);
  }
  return picked;
}

export function ensureStoryProgressionSchema(db) {
  db.exec(`
    CREATE TABLE IF NOT EXISTS account_story_progress (
      account_id TEXT PRIMARY KEY,
      current_chapter_index INTEGER NOT NULL DEFAULT 0,
      current_chapter_progress INTEGER NOT NULL DEFAULT 0,
      chapter_puzzle_solved INTEGER NOT NULL DEFAULT 0,
      chapter_boss_defeated INTEGER NOT NULL DEFAULT 0,
      chapter_horde_cleared INTEGER NOT NULL DEFAULT 0,
      selected_stance INTEGER NOT NULL DEFAULT 0,
      sword_fragments_collected INTEGER NOT NULL DEFAULT 0,
      sovereign_sacrifice INTEGER NOT NULL DEFAULT 0,
      play_as_angelica INTEGER NOT NULL DEFAULT 0,
      active_bearer_name TEXT NOT NULL DEFAULT 'Kael (Portador de ANU)',
      chronicles_completed INTEGER NOT NULL DEFAULT 0,
      epilogue_monument_id TEXT NOT NULL DEFAULT '',
      completed_chapters_json TEXT NOT NULL DEFAULT '[]',
      recruited_legendaries_json TEXT NOT NULL DEFAULT '[]',
      unlocked_classes_json TEXT NOT NULL DEFAULT '["sucateiro","bio_alquimista"]',
      unlocked_lessons_json TEXT NOT NULL DEFAULT '[]',
      unlocked_cosmetics_json TEXT NOT NULL DEFAULT '[]',
      daily_streak_days INTEGER NOT NULL DEFAULT 0,
      last_daily_chest_day TEXT NOT NULL DEFAULT '',
      crystal_dust_earned_server INTEGER NOT NULL DEFAULT 0,
      sovereigns_earned_server INTEGER NOT NULL DEFAULT 0,
      updated_at TEXT NOT NULL,
      FOREIGN KEY (account_id) REFERENCES accounts(id) ON DELETE CASCADE
    );
    CREATE TABLE IF NOT EXISTS account_anchor_fates (
      account_id TEXT NOT NULL,
      chapter_id TEXT NOT NULL,
      anchor_npc_id TEXT NOT NULL,
      anchor_npc_name TEXT NOT NULL,
      survived INTEGER NOT NULL DEFAULT 0,
      stance_used INTEGER NOT NULL DEFAULT 0,
      note_or_epitaph TEXT NOT NULL DEFAULT '',
      recorded_at TEXT NOT NULL,
      PRIMARY KEY (account_id, chapter_id),
      FOREIGN KEY (account_id) REFERENCES accounts(id) ON DELETE CASCADE
    );
    CREATE TABLE IF NOT EXISTS account_quest_progress (
      account_id TEXT NOT NULL,
      quest_kind TEXT NOT NULL,
      quest_id TEXT NOT NULL,
      status TEXT NOT NULL DEFAULT 'active',
      progress INTEGER NOT NULL DEFAULT 0,
      target INTEGER NOT NULL DEFAULT 1,
      reward_dust INTEGER NOT NULL DEFAULT 0,
      reward_gold INTEGER NOT NULL DEFAULT 0,
      chosen_option_id TEXT NOT NULL DEFAULT '',
      updated_at TEXT NOT NULL,
      PRIMARY KEY (account_id, quest_kind, quest_id),
      FOREIGN KEY (account_id) REFERENCES accounts(id) ON DELETE CASCADE
    );
    CREATE TABLE IF NOT EXISTS account_daily_missions (
      account_id TEXT NOT NULL,
      utc_day TEXT NOT NULL,
      template_id TEXT NOT NULL,
      progress INTEGER NOT NULL DEFAULT 0,
      target INTEGER NOT NULL DEFAULT 1,
      claimed INTEGER NOT NULL DEFAULT 0,
      reward_dust INTEGER NOT NULL DEFAULT 0,
      reward_gold INTEGER NOT NULL DEFAULT 0,
      reward_jp INTEGER NOT NULL DEFAULT 0,
      updated_at TEXT NOT NULL,
      PRIMARY KEY (account_id, utc_day, template_id),
      FOREIGN KEY (account_id) REFERENCES accounts(id) ON DELETE CASCADE
    );
    CREATE TABLE IF NOT EXISTS account_daily_chest_claims (
      account_id TEXT NOT NULL,
      utc_day TEXT NOT NULL,
      streak_days INTEGER NOT NULL DEFAULT 1,
      dust_awarded INTEGER NOT NULL DEFAULT 150,
      gold_awarded INTEGER NOT NULL DEFAULT 500,
      claimed_at TEXT NOT NULL,
      PRIMARY KEY (account_id, utc_day),
      FOREIGN KEY (account_id) REFERENCES accounts(id) ON DELETE CASCADE
    );
    CREATE TABLE IF NOT EXISTS account_cosmic_acts (
      account_id TEXT NOT NULL,
      act_id TEXT NOT NULL,
      enemy_ships_destroyed INTEGER NOT NULL DEFAULT 0,
      revealed_body_id TEXT NOT NULL DEFAULT '',
      completed_at TEXT NOT NULL,
      PRIMARY KEY (account_id, act_id),
      FOREIGN KEY (account_id) REFERENCES accounts(id) ON DELETE CASCADE
    );
    CREATE TABLE IF NOT EXISTS account_phase_progress (
      account_id TEXT NOT NULL,
      phase_id TEXT NOT NULL,
      progress_serialized TEXT NOT NULL DEFAULT '',
      enigma_solved INTEGER NOT NULL DEFAULT 0,
      boss_defeated INTEGER NOT NULL DEFAULT 0,
      dilemma_choice INTEGER NOT NULL DEFAULT 0,
      completed INTEGER NOT NULL DEFAULT 0,
      updated_at TEXT NOT NULL,
      PRIMARY KEY (account_id, phase_id),
      FOREIGN KEY (account_id) REFERENCES accounts(id) ON DELETE CASCADE
    );
    CREATE TABLE IF NOT EXISTS account_crew_scenes (
      account_id TEXT NOT NULL,
      scene_id TEXT NOT NULL,
      reward_dust INTEGER NOT NULL DEFAULT 15,
      reward_jp INTEGER NOT NULL DEFAULT 40,
      watched_at TEXT NOT NULL,
      PRIMARY KEY (account_id, scene_id),
      FOREIGN KEY (account_id) REFERENCES accounts(id) ON DELETE CASCADE
    );
    CREATE TABLE IF NOT EXISTS account_habitat_discoveries (
      account_id TEXT NOT NULL,
      planet_key TEXT NOT NULL,
      habitat_id TEXT NOT NULL,
      xp_reward INTEGER NOT NULL DEFAULT 0,
      dust_reward INTEGER NOT NULL DEFAULT 0,
      discovered_at TEXT NOT NULL,
      PRIMARY KEY (account_id, planet_key, habitat_id),
      FOREIGN KEY (account_id) REFERENCES accounts(id) ON DELETE CASCADE
    );
    CREATE TABLE IF NOT EXISTS account_lore_shrines (
      account_id TEXT NOT NULL,
      planet_key TEXT NOT NULL,
      shrine_id TEXT NOT NULL,
      read_at TEXT NOT NULL,
      PRIMARY KEY (account_id, planet_key, shrine_id),
      FOREIGN KEY (account_id) REFERENCES accounts(id) ON DELETE CASCADE
    );
  `);
}

export function createStoryProgressionStore(db, options = {}) {
  ensureStoryProgressionSchema(db);
  ensureSpaceMissionsSchema(db);
  db.exec(`
    CREATE VIEW IF NOT EXISTS v_unified_cosmic_acts AS
    SELECT
      COALESCE(p.account_id, a.account_id) AS account_id,
      COALESCE(p.act_id, a.act_id) AS act_id,
      COALESCE(p.act_number, 0) AS act_number,
      COALESCE(p.revealed_planet_id, a.revealed_body_id, '') AS revealed_planet_id,
      COALESCE(a.enemy_ships_destroyed, p.best_player_kills, 0) AS ships_destroyed,
      COALESCE(p.clears_count, CASE WHEN a.act_id IS NOT NULL THEN 1 ELSE 0 END) AS clears_count,
      COALESCE(p.first_completed_at, a.completed_at) AS first_completed_at,
      COALESCE(p.last_completed_at, a.completed_at) AS last_completed_at
    FROM player_cosmic_acts p
    LEFT JOIN account_cosmic_acts a
      ON a.account_id = p.account_id AND a.act_id = p.act_id
    UNION ALL
    SELECT
      a.account_id,
      a.act_id,
      0 AS act_number,
      a.revealed_body_id AS revealed_planet_id,
      a.enemy_ships_destroyed AS ships_destroyed,
      1 AS clears_count,
      a.completed_at AS first_completed_at,
      a.completed_at AS last_completed_at
    FROM account_cosmic_acts a
    WHERE NOT EXISTS (
      SELECT 1 FROM player_cosmic_acts p
      WHERE p.account_id = a.account_id AND p.act_id = a.act_id
    );
  `);
  const now = options.now || (() => Date.now());
  const nowIso = () => new Date(now()).toISOString();
  const spaceStore = options.spaceMissionsStore || createSpaceMissionsStore(db, { now });
  const planetConquestStore = options.planetConquestStore || null;

  function tableExists(tableName) {
    const row = db.prepare("SELECT 1 FROM sqlite_master WHERE type = 'table' AND name = ?").get(tableName);
    return Boolean(row);
  }

  function readVerifiedHeroLevel(accountId) {
    let maxLevel = null;
    try {
      if (tableExists('saves')) {
        const r = db.prepare('SELECT MAX(hero_level) AS lvl FROM saves WHERE account_id = ?').get(accountId);
        if (r && Number.isFinite(Number(r.lvl)) && Number(r.lvl) >= 1) {
          maxLevel = Math.max(maxLevel ?? 0, Math.floor(Number(r.lvl)));
        }
      }
      if (tableExists('account_game_profiles')) {
        const r = db.prepare('SELECT MAX(hero_level) AS lvl FROM account_game_profiles WHERE account_id = ?').get(accountId);
        if (r && Number.isFinite(Number(r.lvl)) && Number(r.lvl) >= 1) {
          maxLevel = Math.max(maxLevel ?? 0, Math.floor(Number(r.lvl)));
        }
      }
    } catch {
      return null;
    }
    return maxLevel;
  }

  function ensureAccountRow(accountId) {
    let row = db.prepare('SELECT * FROM account_story_progress WHERE account_id = ?').get(accountId);
    if (!row) {
      db.prepare(`
        INSERT INTO account_story_progress (account_id, updated_at)
        VALUES (?, ?)
      `).run(accountId, nowIso());
      row = db.prepare('SELECT * FROM account_story_progress WHERE account_id = ?').get(accountId);
    }
    return row;
  }

  function hydrateStoryState(accountId) {
    const r = ensureAccountRow(accountId);
    const anchors = db.prepare('SELECT * FROM account_anchor_fates WHERE account_id = ? ORDER BY recorded_at').all(accountId);
    const phases = db.prepare('SELECT * FROM account_phase_progress WHERE account_id = ?').all(accountId);
    const cosmicActs = db.prepare('SELECT act_id FROM v_unified_cosmic_acts WHERE account_id = ? ORDER BY act_number ASC, act_id ASC').all(accountId);
    const crewScenes = db.prepare('SELECT scene_id, watched_at, reward_dust, reward_jp FROM account_crew_scenes WHERE account_id = ?').all(accountId);

    return {
      currentChapterIndex: r.current_chapter_index,
      currentChapterProgress: r.current_chapter_progress,
      chapterPuzzleSolved: r.chapter_puzzle_solved === 1,
      chapterBossDefeated: r.chapter_boss_defeated === 1,
      chapterHordeCleared: r.chapter_horde_cleared === 1,
      selectedStance: r.selected_stance,
      swordFragmentsCollected: r.sword_fragments_collected,
      sovereignSacrificeOccurred: r.sovereign_sacrifice === 1,
      playAsAngelicaSolisBearer: r.play_as_angelica === 1,
      activeBearerName: r.active_bearer_name,
      chroniclesCompleted: r.chronicles_completed === 1,
      epilogueMonumentId: r.epilogue_monument_id,
      completedChapterIds: parseJsonArray(r.completed_chapters_json),
      recruitedLegendaryIds: parseJsonArray(r.recruited_legendaries_json),
      unlockedArcanaClassIds: parseJsonArray(r.unlocked_classes_json, ['sucateiro', 'bio_alquimista']),
      unlockedLifeLessons: parseJsonArray(r.unlocked_lessons_json),
      unlockedCosmeticSignatures: parseJsonArray(r.unlocked_cosmetics_json),
      dailyStreakDays: r.daily_streak_days,
      lastDailyChestDay: r.last_daily_chest_day,
      crystalDustEarnedServer: r.crystal_dust_earned_server,
      sovereignsEarnedServer: r.sovereigns_earned_server,
      savedAnchors: anchors.filter((a) => a.survived === 1),
      fallenMemorial: anchors.filter((a) => a.survived === 0),
      completedCosmicActIds: cosmicActs.map((a) => a.act_id),
      watchedCrewSceneIds: crewScenes.map((s) => s.scene_id),
      phases: Object.fromEntries(phases.map((p) => [p.phase_id, {
        phaseId: p.phase_id,
        progressSerialized: p.progress_serialized,
        enigmaSolved: p.enigma_solved === 1,
        bossDefeated: p.boss_defeated === 1,
        dilemmaChoice: p.dilemma_choice,
        completed: p.completed === 1,
        updatedAt: p.updated_at,
      }])),
    };
  }

  function getStoryState(accountId) {
    return { ok: true, state: hydrateStoryState(accountId) };
  }

  function syncChapterProgress(accountId, body = {}) {
    const r = ensureAccountRow(accountId);
    const chapterIndex = body.chapterIndex !== undefined ? Math.max(0, Math.min(11, Math.floor(Number(body.chapterIndex) || 0))) : r.current_chapter_index;
    const progress = body.currentChapterProgress !== undefined ? Math.max(0, Math.min(999, Math.floor(Number(body.currentChapterProgress) || 0))) : r.current_chapter_progress;
    const puzzleSolved = body.puzzleSolved !== undefined ? (body.puzzleSolved === true ? 1 : 0) : r.chapter_puzzle_solved;
    const bossDefeated = body.bossDefeated !== undefined ? (body.bossDefeated === true ? 1 : 0) : r.chapter_boss_defeated;
    const hordeCleared = body.hordeCleared !== undefined ? (body.hordeCleared === true ? 1 : 0) : r.chapter_horde_cleared;

    if (chapterIndex > r.current_chapter_index) {
      return { status: 409, body: { ok: false, code: 'chapter_skip_forbidden', error: 'Não é permitido pular capítulos sem concluí-los.' } };
    }
    db.prepare(`
      UPDATE account_story_progress
      SET current_chapter_progress = ?, chapter_puzzle_solved = ?, chapter_boss_defeated = ?, chapter_horde_cleared = ?, updated_at = ?
      WHERE account_id = ?
    `).run(progress, puzzleSolved, bossDefeated, hordeCleared, nowIso(), accountId);
    return { status: 200, body: { ok: true, state: hydrateStoryState(accountId) } };
  }

  function selectStance(accountId, body = {}) {
    const r = ensureAccountRow(accountId);
    const stance = Math.floor(Number(body.stance));
    if (![STANCE_SHORTCUT, STANCE_COMPASSION, STANCE_THIRD_WAY].includes(stance)) {
      return { status: 400, body: { ok: false, code: 'invalid_stance', error: 'Postura inválida (use 1=Atalho, 2=Compaixão, 3=Terceira Via).' } };
    }
    const puzzleSolved = r.chapter_puzzle_solved === 1;
    if (stance === STANCE_THIRD_WAY && !puzzleSolved) {
      return { status: 422, body: { ok: false, code: 'enigma_required', error: 'Resolva e sincronize primeiro o Enigma Integrado do capítulo para liberar a Terceira Via.' } };
    }
    db.prepare(`
      UPDATE account_story_progress
      SET selected_stance = ?, updated_at = ?
      WHERE account_id = ?
    `).run(stance, nowIso(), accountId);
    return { status: 200, body: { ok: true, stance, state: hydrateStoryState(accountId) } };
  }

  function completeChapter(accountId, body = {}) {
    const tx = db.transaction(() => {
      const r = ensureAccountRow(accountId);
      const chapter = CHAPTER_BY_ID.get(String(body.chapterId || ''));
      if (!chapter) {
        return { status: 404, body: { ok: false, code: 'chapter_not_found', error: 'Capítulo não encontrado no Codex.' } };
      }

      const completed = parseJsonArray(r.completed_chapters_json);
      if (completed.includes(chapter.chapterId)) {
        return { status: 409, body: { ok: false, code: 'already_completed', error: 'Capítulo já concluído.' } };
      }

      if (chapter.index > r.current_chapter_index) {
        return { status: 409, body: { ok: false, code: 'previous_chapter_required', error: 'Não é permitido pular capítulos sem concluí-los.' } };
      }

      if (chapter.index > 0) {
        const prev = CHAPTER_BY_INDEX.get(chapter.index - 1);
        if (prev && !completed.includes(prev.chapterId)) {
          return { status: 409, body: { ok: false, code: 'previous_chapter_required', error: `Conclua primeiro ${prev.actLabel} (${prev.chapterId}).` } };
        }
      }

      const hasServerProgress =
        r.current_chapter_progress >= 1 ||
        r.chapter_boss_defeated === 1 ||
        r.chapter_horde_cleared === 1 ||
        r.chapter_puzzle_solved === 1;
      if (!hasServerProgress) {
        return { status: 422, body: { ok: false, code: 'chapter_progress_required', error: 'Sincronize o progresso ou derrota do chefe do capítulo antes de concluí-lo.' } };
      }

      const stance = body.stance !== undefined ? Math.floor(Number(body.stance)) : r.selected_stance;
      const serverPuzzleSolved = r.chapter_puzzle_solved === 1;
      if (chapter.anchorNpcId) {
        if (![STANCE_SHORTCUT, STANCE_COMPASSION, STANCE_THIRD_WAY].includes(stance)) {
          return { status: 422, body: { ok: false, code: 'stance_required', error: 'Escolha a postura no Dilema de Peso Real antes de concluir o capítulo.' } };
        }
        if (stance === STANCE_THIRD_WAY && !serverPuzzleSolved) {
          return { status: 422, body: { ok: false, code: 'enigma_required', error: 'Terceira Via exige enigma resolvido e salvo no servidor.' } };
        }
      }

      let dust = chapter.rewardDust;
      let gold = chapter.rewardGold;
      let xp = chapter.rewardXp;
      let jp = chapter.rewardJp;
      if (stance === STANCE_SHORTCUT) {
        gold += chapter.shortcutGold;
        xp += chapter.shortcutXp;
        jp += chapter.shortcutJp;
      } else if (stance === STANCE_COMPASSION) {
        dust += chapter.compassionDust;
      } else if (stance === STANCE_THIRD_WAY) {
        dust += Number(chapter.thirdWayDust || 0);
      }

      const anchor = chapter.anchorNpcId ? ANCHOR_BY_ID.get(chapter.anchorNpcId) : null;
      if (anchor) {
        const survived = stance === STANCE_COMPASSION || stance === STANCE_THIRD_WAY ? 1 : 0;
        db.prepare(`
          INSERT OR REPLACE INTO account_anchor_fates
            (account_id, chapter_id, anchor_npc_id, anchor_npc_name, survived, stance_used, note_or_epitaph, recorded_at)
          VALUES (?, ?, ?, ?, ?, ?, ?, ?)
        `).run(accountId, chapter.chapterId, anchor.anchorNpcId, anchor.name, survived, stance, survived ? anchor.savedNote : anchor.fallenEpitaph, nowIso());
      }

      completed.push(chapter.chapterId);
      const recruited = parseJsonArray(r.recruited_legendaries_json);
      if (chapter.legendaryId && !recruited.includes(chapter.legendaryId)) recruited.push(chapter.legendaryId);
      const classes = parseJsonArray(r.unlocked_classes_json, ['sucateiro', 'bio_alquimista']);
      if (chapter.unlocksClassId && !classes.includes(chapter.unlocksClassId)) classes.push(chapter.unlocksClassId);
      const lessons = parseJsonArray(r.unlocked_lessons_json);
      if (!lessons.some((l) => l.chapterId === chapter.chapterId)) {
        lessons.push({ chapterId: chapter.chapterId, awakenedViaThirdWay: stance === STANCE_THIRD_WAY });
      }
      const cosmetics = parseJsonArray(r.unlocked_cosmetics_json);
      const nextFragmentCount = Math.max(r.sword_fragments_collected, chapter.fragmentNumber || 0);
      let sovereignSacrifice = r.sovereign_sacrifice;
      let playAsAngelica = r.play_as_angelica;
      let bearerName = r.active_bearer_name;
      if (chapter.triggersSovereignSacrifice) {
        sovereignSacrifice = 1;
        if (body.bearerChoice === 'bearer_angelica') {
          playAsAngelica = 1;
          bearerName = 'Angelica Solis (Portadora de ANU)';
        }
      }
      let monument = r.epilogue_monument_id;
      if (chapter.index === 10 && body.monumentOptionId) {
        const allowed = new Set(['mon_brasao_ponte', 'mon_circulo_dez', 'mon_flor_vyr']);
        if (allowed.has(String(body.monumentOptionId))) {
          monument = String(body.monumentOptionId);
          if (!cosmetics.includes(monument)) cosmetics.push(monument);
        }
      }

      const nextChapterIndex = Math.min(12, Math.max(r.current_chapter_index, chapter.index + 1));
      const chroniclesCompleted = chapter.index === 11 ? 1 : r.chronicles_completed;

      db.prepare(`
        UPDATE account_story_progress
        SET current_chapter_index = ?, current_chapter_progress = 0, chapter_puzzle_solved = 0,
            chapter_boss_defeated = 0, chapter_horde_cleared = 0, selected_stance = 0,
            sword_fragments_collected = ?, sovereign_sacrifice = ?, play_as_angelica = ?,
            active_bearer_name = ?, chronicles_completed = ?, epilogue_monument_id = ?,
            completed_chapters_json = ?, recruited_legendaries_json = ?, unlocked_classes_json = ?,
            unlocked_lessons_json = ?, unlocked_cosmetics_json = ?,
            crystal_dust_earned_server = crystal_dust_earned_server + ?,
            sovereigns_earned_server = sovereigns_earned_server + ?, updated_at = ?
        WHERE account_id = ?
      `).run(
        nextChapterIndex, nextFragmentCount, sovereignSacrifice, playAsAngelica,
        bearerName, chroniclesCompleted, monument,
        JSON.stringify(completed), JSON.stringify(recruited), JSON.stringify(classes),
        JSON.stringify(lessons), JSON.stringify(cosmetics),
        dust, gold, nowIso(), accountId,
      );

      return {
        status: 200,
        body: {
          ok: true,
          chapterId: chapter.chapterId,
          rewards: { gold, dust, xp, jp },
          state: hydrateStoryState(accountId),
        },
      };
    });
    return tx();
  }

  function setEpilogueMonument(accountId, body = {}) {
    const r = ensureAccountRow(accountId);
    const monId = String(body.monumentOptionId || '').trim();
    const allowed = new Set(['mon_brasao_ponte', 'mon_circulo_dez', 'mon_flor_vyr']);
    if (!allowed.has(monId)) {
      return { status: 400, body: { ok: false, code: 'invalid_monument', error: 'Monumento inválido.' } };
    }
    const completed = parseJsonArray(r.completed_chapters_json);
    if (!completed.includes('anu_10_coracao_anu')) {
      return { status: 409, body: { ok: false, code: 'chapter_10_required', error: 'Conclua o Capítulo X antes de gravar o Monumento.' } };
    }
    const cosmetics = parseJsonArray(r.unlocked_cosmetics_json);
    if (!cosmetics.includes(monId)) cosmetics.push(monId);
    db.prepare(`
      UPDATE account_story_progress SET epilogue_monument_id = ?, unlocked_cosmetics_json = ?, updated_at = ? WHERE account_id = ?
    `).run(monId, JSON.stringify(cosmetics), nowIso(), accountId);
    return { status: 200, body: { ok: true, monumentOptionId: monId, state: hydrateStoryState(accountId) } };
  }

  function watchCrewScene(accountId, body = {}) {
    const scene = SCENE_BY_ID.get(String(body.sceneId || ''));
    if (!scene) return { status: 404, body: { ok: false, code: 'scene_not_found', error: 'Cena não encontrada.' } };
    const st = hydrateStoryState(accountId);
    if (scene.rule === 'chapter' && scene.requiredChapter > 0) {
      const ch = CHAPTER_BY_INDEX.get(scene.requiredChapter);
      if (!ch || !st.completedChapterIds.includes(ch.chapterId)) {
        return { status: 403, body: { ok: false, code: 'scene_locked', error: 'Avance na campanha para liberar esta cena.' } };
      }
    }
    if (scene.rule === 'any_anchor_saved' && st.savedAnchors.length === 0) {
      return { status: 403, body: { ok: false, code: 'scene_locked', error: 'Salve ao menos 1 Personagem-Âncora para liberar esta cena.' } };
    }
    if (scene.rule === 'any_anchor_fallen' && st.fallenMemorial.length === 0) {
      return { status: 403, body: { ok: false, code: 'scene_locked', error: 'Requer 1 entrada no Memorial de ANU.' } };
    }
    if (scene.rule === 'epilogue' && (!st.chroniclesCompleted || !st.completedChapterIds.includes('anu_11_epilogo'))) {
      return { status: 403, body: { ok: false, code: 'scene_locked', error: 'Conclua o Epílogo para liberar esta cena.' } };
    }
    const existing = db.prepare('SELECT 1 FROM account_crew_scenes WHERE account_id = ? AND scene_id = ?').get(accountId, scene.sceneId);
    if (existing) {
      return { status: 200, body: { ok: true, firstWatch: false, rewards: { dust: 0, jp: 0 }, state: hydrateStoryState(accountId) } };
    }
    db.prepare('INSERT INTO account_crew_scenes (account_id, scene_id, reward_dust, reward_jp, watched_at) VALUES (?, ?, ?, ?, ?)').run(accountId, scene.sceneId, scene.rewardDust, scene.rewardJp, nowIso());
    db.prepare('UPDATE account_story_progress SET crystal_dust_earned_server = crystal_dust_earned_server + ?, updated_at = ? WHERE account_id = ?').run(scene.rewardDust, nowIso(), accountId);
    return { status: 200, body: { ok: true, firstWatch: true, rewards: { dust: scene.rewardDust, jp: scene.rewardJp }, state: hydrateStoryState(accountId) } };
  }

  function getQuestsState(accountId) {
    ensureAccountRow(accountId);
    const rows = db.prepare('SELECT * FROM account_quest_progress WHERE account_id = ?').all(accountId);
    return {
      ok: true,
      quests: rows.map((q) => ({
        kind: q.quest_kind,
        questId: q.quest_id,
        status: q.status,
        progress: q.progress,
        target: q.target,
        rewardDust: q.reward_dust,
        rewardGold: q.reward_gold,
        chosenOptionId: q.chosen_option_id,
        updatedAt: q.updated_at,
      })),
    };
  }

  function acceptSideQuest(accountId, body = {}) {
    const q = SIDE_BY_ID.get(String(body.questId || ''));
    if (!q) return { status: 404, body: { ok: false, code: 'quest_not_found', error: 'Quest secundária não encontrada.' } };
    const r = ensureAccountRow(accountId);
    if (r.current_chapter_index < q.requiredChapter) {
      return { status: 403, body: { ok: false, code: 'chapter_locked', error: `Requer Capítulo ${q.requiredChapter} da História Principal.` } };
    }
    const existing = db.prepare("SELECT * FROM account_quest_progress WHERE account_id = ? AND quest_kind = 'side' AND quest_id = ?").get(accountId, q.questId);
    if (existing) {
      return { status: 200, body: { ok: true, alreadyAccepted: true, quest: existing } };
    }
    db.prepare(`
      INSERT INTO account_quest_progress (account_id, quest_kind, quest_id, status, progress, target, reward_dust, reward_gold, updated_at)
      VALUES (?, 'side', ?, 'accepted', 0, ?, ?, ?, ?)
    `).run(accountId, q.questId, q.requiredCount, q.rewardDust, q.rewardGold, nowIso());
    return { status: 200, body: { ok: true, questId: q.questId, status: 'accepted' } };
  }

  function progressSideQuest(accountId, body = {}) {
    const q = SIDE_BY_ID.get(String(body.questId || ''));
    if (!q) return { status: 404, body: { ok: false, code: 'quest_not_found', error: 'Quest secundária não encontrada.' } };
    const r = ensureAccountRow(accountId);
    if (r.current_chapter_index < q.requiredChapter) {
      return { status: 403, body: { ok: false, code: 'chapter_locked', error: `Requer Capítulo ${q.requiredChapter} da História Principal.` } };
    }
    const existing = db.prepare("SELECT * FROM account_quest_progress WHERE account_id = ? AND quest_kind = 'side' AND quest_id = ?").get(accountId, q.questId);
    if (!existing) {
      return { status: 409, body: { ok: false, code: 'quest_not_accepted', error: 'Aceite a quest secundária antes de registrar progresso.' } };
    }
    if (existing.status === 'claimed') {
      return { status: 409, body: { ok: false, code: 'already_claimed', error: 'Quest já resgatada.' } };
    }
    const rawAmt = body.amount === undefined ? 1 : Number(body.amount);
    if (!Number.isFinite(rawAmt) || rawAmt <= 0) {
      return { status: 400, body: { ok: false, code: 'invalid_amount', error: 'amount deve ser um número positivo.' } };
    }
    const delta = Math.max(1, Math.min(MAX_SIDE_PROGRESS_DELTA, q.requiredCount, Math.floor(rawAmt)));
    const nextProg = Math.min(q.requiredCount, existing.progress + delta);
    const nextStatus = nextProg >= q.requiredCount ? 'completed' : 'accepted';
    db.prepare(`
      UPDATE account_quest_progress
      SET progress = ?, status = ?, updated_at = ?
      WHERE account_id = ? AND quest_kind = 'side' AND quest_id = ?
    `).run(nextProg, nextStatus, nowIso(), accountId, q.questId);
    return { status: 200, body: { ok: true, questId: q.questId, status: nextStatus, progress: nextProg, target: q.requiredCount } };
  }

  function claimSideQuest(accountId, body = {}) {
    const q = SIDE_BY_ID.get(String(body.questId || ''));
    if (!q) return { status: 404, body: { ok: false, code: 'quest_not_found', error: 'Quest secundária não encontrada.' } };
    const r = ensureAccountRow(accountId);
    const existing = db.prepare("SELECT * FROM account_quest_progress WHERE account_id = ? AND quest_kind = 'side' AND quest_id = ?").get(accountId, q.questId);
    if (!existing) {
      return { status: 409, body: { ok: false, code: 'quest_not_accepted', error: 'Aceite e conclua a quest secundária antes de resgatá-la.' } };
    }
    if (existing.status === 'claimed') {
      return { status: 409, body: { ok: false, code: 'already_claimed', error: 'Quest já resgatada.' } };
    }
    if (r.current_chapter_index < q.requiredChapter) {
      return { status: 403, body: { ok: false, code: 'chapter_locked', error: 'Capítulo insuficiente para resgatar esta prova.' } };
    }
    // NAO confia em body.progress: valida exclusivamente o progresso gravado no servidor.
    if (existing.progress < q.requiredCount) {
      return { status: 422, body: { ok: false, code: 'objective_incomplete', error: `Objetivo incompleto (${existing.progress}/${q.requiredCount}).` } };
    }
    db.prepare(`
      UPDATE account_quest_progress
      SET status = 'claimed', progress = ?, target = ?, updated_at = ?
      WHERE account_id = ? AND quest_kind = 'side' AND quest_id = ?
    `).run(q.requiredCount, q.requiredCount, nowIso(), accountId, q.questId);
    const classes = parseJsonArray(r.unlocked_classes_json, ['sucateiro', 'bio_alquimista']);
    if (q.unlocksClassId && !classes.includes(q.unlocksClassId)) classes.push(q.unlocksClassId);
    db.prepare(`
      UPDATE account_story_progress
      SET unlocked_classes_json = ?, crystal_dust_earned_server = crystal_dust_earned_server + ?,
          sovereigns_earned_server = sovereigns_earned_server + ?, updated_at = ?
      WHERE account_id = ?
    `).run(JSON.stringify(classes), q.rewardDust, q.rewardGold, nowIso(), accountId);
    return { status: 200, body: { ok: true, questId: q.questId, unlockedClassId: q.unlocksClassId, rewards: { gold: q.rewardGold, dust: q.rewardDust, xp: q.rewardXp, jp: q.rewardJp } } };
  }

  function progressPioneerQuest(accountId, body = {}) {
    const q = PIONEER_BY_ID.get(String(body.questId || ''));
    if (!q) return { status: 404, body: { ok: false, code: 'quest_not_found', error: 'Missão Pioneira não encontrada.' } };
    const r = ensureAccountRow(accountId);
    const reqChapter = Math.max(0, (q.chapterNumber || 1) - 1);
    if (r.current_chapter_index < reqChapter) {
      return { status: 403, body: { ok: false, code: 'chapter_locked', error: `Requer Capítulo ${reqChapter} da História Principal.` } };
    }
    const existing = db.prepare("SELECT * FROM account_quest_progress WHERE account_id = ? AND quest_kind = 'pioneer' AND quest_id = ?").get(accountId, q.questId);
    if (existing?.status === 'claimed') {
      return { status: 409, body: { ok: false, code: 'already_claimed', error: 'Missão Pioneira já resgatada.' } };
    }
    const rawAmt = body.amount === undefined ? 1 : Number(body.amount);
    if (!Number.isFinite(rawAmt) || rawAmt <= 0) {
      return { status: 400, body: { ok: false, code: 'invalid_amount', error: 'amount deve ser um número positivo.' } };
    }
    const delta = Math.max(1, Math.min(MAX_SIDE_PROGRESS_DELTA, q.requiredCount, Math.floor(rawAmt)));
    const nextProg = Math.min(q.requiredCount, (existing?.progress || 0) + delta);
    const nextStatus = nextProg >= q.requiredCount ? 'completed' : 'accepted';
    db.prepare(`
      INSERT OR REPLACE INTO account_quest_progress (account_id, quest_kind, quest_id, status, progress, target, reward_dust, reward_gold, chosen_option_id, updated_at)
      VALUES (?, 'pioneer', ?, ?, ?, ?, 0, ?, ?, ?)
    `).run(accountId, q.questId, nextStatus, nextProg, q.requiredCount, q.rewardGold, String(body.chosenOptionId || existing?.chosen_option_id || ''), nowIso());
    return { status: 200, body: { ok: true, questId: q.questId, status: nextStatus, progress: nextProg, target: q.requiredCount } };
  }

  function claimPioneerQuest(accountId, body = {}) {
    const q = PIONEER_BY_ID.get(String(body.questId || ''));
    if (!q) return { status: 404, body: { ok: false, code: 'quest_not_found', error: 'Missão Pioneira não encontrada.' } };
    const r = ensureAccountRow(accountId);
    const existing = db.prepare("SELECT * FROM account_quest_progress WHERE account_id = ? AND quest_kind = 'pioneer' AND quest_id = ?").get(accountId, q.questId);
    if (existing?.status === 'claimed') {
      return { status: 409, body: { ok: false, code: 'already_claimed', error: 'Missão Pioneira já resgatada.' } };
    }
    const reqChapter = Math.max(0, (q.chapterNumber || 1) - 1);
    if (r.current_chapter_index < reqChapter) {
      return { status: 403, body: { ok: false, code: 'chapter_locked', error: `Requer Capítulo ${reqChapter} da História Principal.` } };
    }
    if (!existing) {
      return { status: 409, body: { ok: false, code: 'quest_not_accepted', error: 'Registre o progresso da Missão Pioneira antes de resgatá-la.' } };
    }
    if (existing.status !== 'completed' && existing.progress < q.requiredCount) {
      return { status: 422, body: { ok: false, code: 'objective_incomplete', error: `Missão Pioneira incompleta (${existing.progress}/${q.requiredCount}).` } };
    }
    db.prepare(`
      UPDATE account_quest_progress
      SET status = 'claimed', progress = ?, target = ?, chosen_option_id = ?, updated_at = ?
      WHERE account_id = ? AND quest_kind = 'pioneer' AND quest_id = ?
    `).run(q.requiredCount, q.requiredCount, String(body.chosenOptionId || existing.chosen_option_id || ''), nowIso(), accountId, q.questId);
    db.prepare('UPDATE account_story_progress SET sovereigns_earned_server = sovereigns_earned_server + ?, updated_at = ? WHERE account_id = ?').run(q.rewardGold, nowIso(), accountId);
    return { status: 200, body: { ok: true, questId: q.questId, rewards: { gold: q.rewardGold, xp: q.rewardXp, jp: q.rewardJp } } };
  }

  function progressPlanetaryQuest(accountId, body = {}) {
    const q = PLANETARY_BY_ID.get(String(body.questId || ''));
    if (!q) return { status: 404, body: { ok: false, code: 'quest_not_found', error: 'Quest planetária não encontrada.' } };
    const r = ensureAccountRow(accountId);
    const reqChapter = q.requiredChapter ?? 0;
    if (r.current_chapter_index < reqChapter) {
      return { status: 403, body: { ok: false, code: 'chapter_locked', error: `Requer Capítulo ${reqChapter} da História Principal para acessar ${q.planetId}.` } };
    }
    const existing = db.prepare("SELECT * FROM account_quest_progress WHERE account_id = ? AND quest_kind = ? AND quest_id = ?").get(accountId, q.kind, q.questId);
    if (existing?.status === 'claimed') {
      return { status: 200, body: { ok: true, questId: q.questId, status: 'claimed' } };
    }
    db.prepare(`
      INSERT OR REPLACE INTO account_quest_progress (account_id, quest_kind, quest_id, status, progress, target, reward_dust, reward_gold, updated_at)
      VALUES (?, ?, ?, 'completed', 1, 1, ?, ?, ?)
    `).run(accountId, q.kind, q.questId, q.rewardDust, q.rewardGold, nowIso());
    return { status: 200, body: { ok: true, questId: q.questId, planetId: q.planetId, status: 'completed' } };
  }

  function claimPlanetaryQuest(accountId, body = {}) {
    const q = PLANETARY_BY_ID.get(String(body.questId || ''));
    if (!q) return { status: 404, body: { ok: false, code: 'quest_not_found', error: 'Quest planetária não encontrada.' } };
    const r = ensureAccountRow(accountId);
    const existing = db.prepare("SELECT * FROM account_quest_progress WHERE account_id = ? AND quest_kind = ? AND quest_id = ?").get(accountId, q.kind, q.questId);
    if (existing?.status === 'claimed') {
      return { status: 409, body: { ok: false, code: 'already_claimed', error: 'Quest planetária já resgatada.' } };
    }
    const reqChapter = q.requiredChapter ?? 0;
    if (r.current_chapter_index < reqChapter) {
      return { status: 403, body: { ok: false, code: 'chapter_locked', error: `Requer Capítulo ${reqChapter} da História Principal para resgatar ${q.questId}.` } };
    }
    if (existing?.status !== 'completed') {
      return { status: 422, body: { ok: false, code: 'quest_not_completed', error: 'Conclua e registre o progresso da quest planetária antes de resgatá-la.' } };
    }
    db.prepare(`
      UPDATE account_quest_progress
      SET status = 'claimed', progress = 1, target = 1, updated_at = ?
      WHERE account_id = ? AND quest_kind = ? AND quest_id = ?
    `).run(nowIso(), accountId, q.kind, q.questId);
    const recruited = parseJsonArray(r.recruited_legendaries_json);
    if (q.unlocksLegendaryId && !recruited.includes(q.unlocksLegendaryId)) recruited.push(q.unlocksLegendaryId);
    db.prepare(`
      UPDATE account_story_progress
      SET recruited_legendaries_json = ?, crystal_dust_earned_server = crystal_dust_earned_server + ?,
          sovereigns_earned_server = sovereigns_earned_server + ?, updated_at = ?
      WHERE account_id = ?
    `).run(JSON.stringify(recruited), q.rewardDust, q.rewardGold, nowIso(), accountId);
    return { status: 200, body: { ok: true, questId: q.questId, planetId: q.planetId, unlockedLegendaryId: q.unlocksLegendaryId || null, rewards: { dust: q.rewardDust, gold: q.rewardGold } } };
  }

  function acceptAureaContract(accountId, body = {}) {
    const id = String(body.contractId || '');
    if (!AUREA_SET.has(id)) return { status: 404, body: { ok: false, code: 'contract_not_found', error: 'Contrato de Áurea-Nexo inválido.' } };
    const spec = AUREA_SPEC_BY_ID.get(id);
    const verifiedLv = readVerifiedHeroLevel(accountId);
    const maxAllowedLv = verifiedLv !== null ? verifiedLv + MAX_HERO_LEVEL_GRACE : 1;
    if (maxAllowedLv < spec.minLevel) {
      return { status: 403, body: { ok: false, code: 'level_required', error: `Contrato exige Herói Nível ${spec.minLevel} (atual: Nv. ${verifiedLv ?? 1}).` } };
    }
    const existing = db.prepare("SELECT * FROM account_quest_progress WHERE account_id = ? AND quest_kind = 'aurea' AND quest_id = ?").get(accountId, id);
    if (existing?.status === 'claimed') return { status: 409, body: { ok: false, code: 'already_claimed', error: 'Contrato já concluído.' } };
    if (existing) return { status: 200, body: { ok: true, contractId: id, alreadyAccepted: true, status: existing.status } };
    db.prepare(`
      INSERT INTO account_quest_progress (account_id, quest_kind, quest_id, status, progress, target, reward_dust, reward_gold, updated_at)
      VALUES (?, 'aurea', ?, 'accepted', 0, 1, ?, ?, ?)
    `).run(accountId, id, spec.rewardDust, spec.rewardGold, nowIso());
    return { status: 200, body: { ok: true, contractId: id, status: 'accepted' } };
  }

  function completeAureaContract(accountId, body = {}) {
    const id = String(body.contractId || '');
    if (!AUREA_SET.has(id)) return { status: 404, body: { ok: false, code: 'contract_not_found', error: 'Contrato de Áurea-Nexo inválido.' } };
    const existing = db.prepare("SELECT * FROM account_quest_progress WHERE account_id = ? AND quest_kind = 'aurea' AND quest_id = ?").get(accountId, id);
    if (!existing) return { status: 409, body: { ok: false, code: 'contract_not_accepted', error: 'Aceite o contrato de Áurea-Nexo antes de concluí-lo.' } };
    if (existing.status === 'claimed') return { status: 409, body: { ok: false, code: 'already_claimed', error: 'Contrato já concluído.' } };
    db.prepare(`
      UPDATE account_quest_progress SET status = 'completed', progress = 1, updated_at = ?
      WHERE account_id = ? AND quest_kind = 'aurea' AND quest_id = ?
    `).run(nowIso(), accountId, id);
    return { status: 200, body: { ok: true, contractId: id, status: 'completed' } };
  }

  function claimAureaContract(accountId, body = {}) {
    const id = String(body.contractId || '');
    if (!AUREA_SET.has(id)) return { status: 404, body: { ok: false, code: 'contract_not_found', error: 'Contrato de Áurea-Nexo inválido.' } };
    const spec = AUREA_SPEC_BY_ID.get(id);
    const verifiedLv = readVerifiedHeroLevel(accountId);
    const maxAllowedLv = verifiedLv !== null ? verifiedLv + MAX_HERO_LEVEL_GRACE : 1;
    if (maxAllowedLv < spec.minLevel) {
      return { status: 403, body: { ok: false, code: 'level_required', error: `Contrato exige Herói Nível ${spec.minLevel} (atual: Nv. ${verifiedLv ?? 1}).` } };
    }
    const existing = db.prepare("SELECT * FROM account_quest_progress WHERE account_id = ? AND quest_kind = 'aurea' AND quest_id = ?").get(accountId, id);
    if (!existing) return { status: 409, body: { ok: false, code: 'contract_not_accepted', error: 'Aceite e conclua o contrato de Áurea-Nexo antes de resgatá-lo.' } };
    if (existing.status === 'claimed') return { status: 409, body: { ok: false, code: 'already_claimed', error: 'Contrato já concluído.' } };
    if (existing.status !== 'completed') return { status: 422, body: { ok: false, code: 'contract_not_completed', error: 'Contrato ainda não foi concluído.' } };
    db.prepare(`
      UPDATE account_quest_progress
      SET status = 'claimed', progress = 1, target = 1, reward_dust = ?, reward_gold = ?, updated_at = ?
      WHERE account_id = ? AND quest_kind = 'aurea' AND quest_id = ?
    `).run(spec.rewardDust, spec.rewardGold, nowIso(), accountId, id);
    ensureAccountRow(accountId);
    db.prepare('UPDATE account_story_progress SET crystal_dust_earned_server = crystal_dust_earned_server + ?, sovereigns_earned_server = sovereigns_earned_server + ?, updated_at = ? WHERE account_id = ?').run(spec.rewardDust, spec.rewardGold, nowIso(), accountId);
    return { status: 200, body: { ok: true, contractId: id, rewards: { dust: spec.rewardDust, gold: spec.rewardGold, xp: spec.rewardXp } } };
  }

  function ensureDailyBoardForToday(accountId, utcDay) {
    ensureAccountRow(accountId);
    let rows = db.prepare('SELECT * FROM account_daily_missions WHERE account_id = ? AND utc_day = ?').all(accountId, utcDay);
    if (rows.length === 0) {
      const picked = pickFiveDailyTemplates(accountId, utcDay);
      const ins = db.prepare(`
        INSERT OR IGNORE INTO account_daily_missions (account_id, utc_day, template_id, progress, target, claimed, reward_dust, reward_gold, reward_jp, updated_at)
        VALUES (?, ?, ?, 0, ?, 0, ?, ?, ?, ?)
      `);
      for (const t of picked) {
        ins.run(accountId, utcDay, t.templateId, t.targetCount, t.rewardDust, t.rewardGold, t.rewardJp, nowIso());
      }
      rows = db.prepare('SELECT * FROM account_daily_missions WHERE account_id = ? AND utc_day = ?').all(accountId, utcDay);
    }
    return rows;
  }

  function getDailiesToday(accountId) {
    const utcDay = getUtcDayString(now());
    const r = ensureAccountRow(accountId);
    const rows = ensureDailyBoardForToday(accountId, utcDay);
    const chestRow = db.prepare('SELECT * FROM account_daily_chest_claims WHERE account_id = ? AND utc_day = ?').get(accountId, utcDay);
    const claimedCount = rows.filter((x) => x.claimed === 1).length;
    const prevDay = getPrevUtcDayString(utcDay);
    const effectiveStreak = (r.last_daily_chest_day === utcDay || r.last_daily_chest_day === prevDay) ? r.daily_streak_days : 0;
    const streakMult = 1 + Math.min(DAILY_CHEST_SPEC.maxStreakBonusPercent, effectiveStreak * DAILY_CHEST_SPEC.streakStepPercent) / 100;
    return {
      ok: true,
      utcDay,
      streakDays: effectiveStreak,
      streakMultiplier: Number(streakMult.toFixed(2)),
      claimedCount,
      requiredCount: DAILY_CHEST_SPEC.requiredClaims,
      chestClaimed: Boolean(chestRow),
      chestReady: !chestRow && claimedCount >= DAILY_CHEST_SPEC.requiredClaims,
      missions: rows.map((m) => ({
        templateId: m.template_id,
        title: DAILY_BY_ID.get(m.template_id)?.title || m.template_id,
        progress: m.progress,
        target: m.target,
        claimed: m.claimed === 1,
        rewardDust: m.reward_dust,
        rewardGold: m.reward_gold,
        rewardJp: m.reward_jp,
      })),
    };
  }

  function progressDaily(accountId, body = {}) {
    const utcDay = getUtcDayString(now());
    ensureDailyBoardForToday(accountId, utcDay);
    const templateId = String(body.templateId || '');
    const row = db.prepare('SELECT * FROM account_daily_missions WHERE account_id = ? AND utc_day = ? AND template_id = ?').get(accountId, utcDay, templateId);
    if (!row) return { status: 404, body: { ok: false, code: 'daily_not_assigned', error: 'Missão diária não sorteada para hoje.' } };
    if (row.claimed === 1) return { status: 409, body: { ok: false, code: 'already_claimed', error: 'Missão diária já resgatada.' } };
    const rawAmt = body.amount === undefined ? 1 : Number(body.amount);
    if (!Number.isFinite(rawAmt) || rawAmt < 0) {
      return { status: 400, body: { ok: false, code: 'invalid_amount', error: 'amount inválido para progresso diário.' } };
    }
    const delta = Math.max(0, Math.min(MAX_DAILY_PROGRESS_DELTA, row.target, Math.floor(rawAmt)));
    const nextProg = Math.min(row.target, row.progress + delta);
    db.prepare('UPDATE account_daily_missions SET progress = ?, updated_at = ? WHERE account_id = ? AND utc_day = ? AND template_id = ?').run(nextProg, nowIso(), accountId, utcDay, templateId);
    return { status: 200, body: { ok: true, utcDay, templateId, progress: nextProg, target: row.target } };
  }

  function claimDaily(accountId, body = {}) {
    const utcDay = getUtcDayString(now());
    ensureDailyBoardForToday(accountId, utcDay);
    const templateId = String(body.templateId || '');
    const row = db.prepare('SELECT * FROM account_daily_missions WHERE account_id = ? AND utc_day = ? AND template_id = ?').get(accountId, utcDay, templateId);
    if (!row) return { status: 404, body: { ok: false, code: 'daily_not_assigned', error: 'Missão diária não sorteada para hoje.' } };
    if (row.claimed === 1) return { status: 409, body: { ok: false, code: 'already_claimed', error: 'Missão diária já resgatada.' } };
    if (row.progress < row.target) return { status: 422, body: { ok: false, code: 'daily_incomplete', error: `Diária incompleta (${row.progress}/${row.target}).` } };

    const r = ensureAccountRow(accountId);
    const prevDay = getPrevUtcDayString(utcDay);
    const effectiveStreak = (r.last_daily_chest_day === utcDay || r.last_daily_chest_day === prevDay) ? r.daily_streak_days : 0;
    const mult = 1 + Math.min(DAILY_CHEST_SPEC.maxStreakBonusPercent, effectiveStreak * DAILY_CHEST_SPEC.streakStepPercent) / 100;
    const dust = Math.round(row.reward_dust * mult);
    db.prepare('UPDATE account_daily_missions SET claimed = 1, updated_at = ? WHERE account_id = ? AND utc_day = ? AND template_id = ?').run(nowIso(), accountId, utcDay, templateId);
    db.prepare('UPDATE account_story_progress SET crystal_dust_earned_server = crystal_dust_earned_server + ?, sovereigns_earned_server = sovereigns_earned_server + ?, updated_at = ? WHERE account_id = ?').run(dust, row.reward_gold, nowIso(), accountId);
    return { status: 200, body: { ok: true, utcDay, templateId, rewards: { dust, gold: row.reward_gold, jp: row.reward_jp } } };
  }

  function claimDailyChest(accountId) {
    const utcDay = getUtcDayString(now());
    const rows = ensureDailyBoardForToday(accountId, utcDay);
    const existing = db.prepare('SELECT * FROM account_daily_chest_claims WHERE account_id = ? AND utc_day = ?').get(accountId, utcDay);
    if (existing) return { status: 409, body: { ok: false, code: 'already_claimed', error: 'Baú Diário 5/5 já resgatado hoje.' } };
    const claimedCount = rows.filter((x) => x.claimed === 1).length;
    if (claimedCount < DAILY_CHEST_SPEC.requiredClaims) {
      return { status: 422, body: { ok: false, code: 'chest_not_ready', error: `Resgate todas as 5 diárias primeiro (${claimedCount}/5).` } };
    }
    const r = ensureAccountRow(accountId);
    const prevDay = getPrevUtcDayString(utcDay);
    const newStreak = r.last_daily_chest_day === prevDay ? r.daily_streak_days + 1 : 1;
    const mult = 1 + Math.min(DAILY_CHEST_SPEC.maxStreakBonusPercent, newStreak * DAILY_CHEST_SPEC.streakStepPercent) / 100;
    const dust = Math.round(DAILY_CHEST_SPEC.baseDust * mult);
    const gold = DAILY_CHEST_SPEC.baseGold;
    db.prepare('INSERT INTO account_daily_chest_claims (account_id, utc_day, streak_days, dust_awarded, gold_awarded, claimed_at) VALUES (?, ?, ?, ?, ?, ?)').run(accountId, utcDay, newStreak, dust, gold, nowIso());
    db.prepare('UPDATE account_story_progress SET daily_streak_days = ?, last_daily_chest_day = ?, crystal_dust_earned_server = crystal_dust_earned_server + ?, sovereigns_earned_server = sovereigns_earned_server + ?, updated_at = ? WHERE account_id = ?').run(newStreak, utcDay, dust, gold, nowIso(), accountId);
    return { status: 200, body: { ok: true, utcDay, streakDays: newStreak, rewards: { dust, gold, bonusItemId: DAILY_CHEST_SPEC.bonusItemId } } };
  }

  function completeCosmicAct(accountId, body = {}) {
    ensureAccountRow(accountId);
    return spaceStore.completeAct(accountId, body);
  }

  function updatePhaseProgress(accountId, phaseId, body = {}) {
    if (!PHASE_ID_RE.test(phaseId)) {
      return { status: 400, body: { ok: false, code: 'invalid_phase_id', error: 'PhaseId inválido.' } };
    }
    const MAX_PHASE_PROGRESS_CHARS = 65536;
    const rawSerialized = String(body.progressSerialized || '');
    if (rawSerialized.length > MAX_PHASE_PROGRESS_CHARS) {
      return {
        status: 413,
        body: {
          ok: false,
          code: 'progress_payload_too_large',
          error: `progressSerialized excede o limite seguro de ${MAX_PHASE_PROGRESS_CHARS} caracteres (recebido: ${rawSerialized.length}).`,
          maxLength: MAX_PHASE_PROGRESS_CHARS,
          receivedLength: rawSerialized.length,
        },
      };
    }
    const serialized = rawSerialized;
    const enigmaSolved = body.enigmaSolved === true ? 1 : 0;
    const bossDefeated = body.bossDefeated === true ? 1 : 0;
    const dilemmaChoice = Math.max(0, Math.min(3, Math.floor(Number(body.dilemmaChoice) || 0)));
    const completed = body.completed === true ? 1 : 0;
    db.prepare(`
      INSERT OR REPLACE INTO account_phase_progress
        (account_id, phase_id, progress_serialized, enigma_solved, boss_defeated, dilemma_choice, completed, updated_at)
      VALUES (?, ?, ?, ?, ?, ?, ?, ?)
    `).run(accountId, phaseId, serialized, enigmaSolved, bossDefeated, dilemmaChoice, completed, nowIso());
    return { status: 200, body: { ok: true, phaseId, enigmaSolved: enigmaSolved === 1, bossDefeated: bossDefeated === 1, dilemmaChoice, completed: completed === 1 } };
  }

  function getWorldHabitats(accountId) {
    ensureAccountRow(accountId);
    const habitats = db.prepare(`
      SELECT planet_key, habitat_id, xp_reward, dust_reward, discovered_at
      FROM account_habitat_discoveries
      WHERE account_id = ?
      ORDER BY discovered_at, planet_key, habitat_id
    `).all(accountId);
    const shrines = db.prepare(`
      SELECT planet_key, shrine_id, read_at
      FROM account_lore_shrines
      WHERE account_id = ?
      ORDER BY read_at, planet_key, shrine_id
    `).all(accountId);

    return {
      ok: true,
      discoveredHabitats: habitats.map((h) => ({
        planetKey: h.planet_key,
        habitatId: h.habitat_id,
        xpReward: h.xp_reward,
        dustReward: h.dust_reward,
        discoveredAt: h.discovered_at,
      })),
      readShrines: shrines.map((s) => ({
        planetKey: s.planet_key,
        shrineId: s.shrine_id,
        readAt: s.read_at,
      })),
      totalHabitatsDiscovered: habitats.length,
      totalShrinesRead: shrines.length,
    };
  }

  function discoverHabitat(accountId, body = {}) {
    const planetKey = typeof body?.planetKey === 'string' ? body.planetKey.trim() : '';
    const habitatId = typeof body?.habitatId === 'string' ? body.habitatId.trim() : '';
    if (!WORLD_ID_RE.test(planetKey) || !WORLD_ID_RE.test(habitatId)) {
      return { status: 400, body: { ok: false, code: 'invalid_world_id', error: 'planetKey ou habitatId inválido.' } };
    }
    // Ignora xpReward/dustReward enviados pelo cliente; usa sempre constantes server-side.
    const xpReward = HABITAT_DISCOVERY_XP_REWARD;
    const dustReward = HABITAT_DISCOVERY_DUST_REWARD;

    const tx = db.transaction(() => {
      ensureAccountRow(accountId);
      const ts = nowIso();
      const info = db.prepare(`
        INSERT OR IGNORE INTO account_habitat_discoveries
          (account_id, planet_key, habitat_id, xp_reward, dust_reward, discovered_at)
        VALUES (?, ?, ?, ?, ?, ?)
      `).run(accountId, planetKey, habitatId, xpReward, dustReward, ts);
      const isFirst = info.changes > 0;
      if (isFirst) {
        db.prepare(`
          UPDATE account_story_progress
          SET crystal_dust_earned_server = crystal_dust_earned_server + ?, updated_at = ?
          WHERE account_id = ?
        `).run(dustReward, ts, accountId);
      }
      const totalRow = db.prepare(
        'SELECT COUNT(*) AS cnt FROM account_habitat_discoveries WHERE account_id = ?'
      ).get(accountId);
      return {
        status: 200,
        body: {
          ok: true,
          isFirst,
          planetKey,
          habitatId,
          xpReward: isFirst ? xpReward : 0,
          dustReward: isFirst ? dustReward : 0,
          totalHabitatsDiscovered: totalRow ? totalRow.cnt : 0,
        },
      };
    });
    return tx();
  }

  function readLoreShrine(accountId, body = {}) {
    const planetKey = typeof body?.planetKey === 'string' ? body.planetKey.trim() : '';
    const shrineId = typeof body?.shrineId === 'string' ? body.shrineId.trim() : '';
    if (!WORLD_ID_RE.test(planetKey) || !WORLD_ID_RE.test(shrineId)) {
      return { status: 400, body: { ok: false, code: 'invalid_world_id', error: 'planetKey ou shrineId inválido.' } };
    }
    const info = db.prepare(`
      INSERT OR IGNORE INTO account_lore_shrines
        (account_id, planet_key, shrine_id, read_at)
      VALUES (?, ?, ?, ?)
    `).run(accountId, planetKey, shrineId, nowIso());
    const isFirst = info.changes > 0;
    const totalRow = db.prepare(
      'SELECT COUNT(*) AS cnt FROM account_lore_shrines WHERE account_id = ?'
    ).get(accountId);
    return {
      status: 200,
      body: {
        ok: true,
        isFirst,
        planetKey,
        shrineId,
        totalShrinesRead: totalRow ? totalRow.cnt : 0,
      },
    };
  }

  function resetStoryCampaign(accountId) {
    const tx = db.transaction(() => {
      // Preserva streak/baú diário UTC para impedir farm de baú diário via reset de campanha.
      const prev = db.prepare(
        'SELECT daily_streak_days, last_daily_chest_day FROM account_story_progress WHERE account_id = ?'
      ).get(accountId);
      const streakDays = prev ? prev.daily_streak_days : 0;
      const lastChestDay = prev ? prev.last_daily_chest_day : '';

      const clearedTables = [];
      for (const tbl of CAMPAIGN_RESET_TABLES) {
        if (!tableExists(tbl)) continue;
        db.prepare(`DELETE FROM ${tbl} WHERE account_id = ?`).run(accountId);
        clearedTables.push(tbl);
      }
      if (planetConquestStore && typeof planetConquestStore.clearAccountState === 'function') {
        planetConquestStore.clearAccountState(accountId);
      }

      db.prepare('DELETE FROM account_story_progress WHERE account_id = ?').run(accountId);
      db.prepare(`
        INSERT INTO account_story_progress (account_id, daily_streak_days, last_daily_chest_day, updated_at)
        VALUES (?, ?, ?, ?)
      `).run(accountId, streakDays, lastChestDay, nowIso());
      clearedTables.push('account_story_progress');

      return {
        status: 200,
        body: {
          ok: true,
          reset: true,
          clearedTables,
          state: hydrateStoryState(accountId),
        },
      };
    });
    return tx();
  }

  return {
    getStoryState,
    syncChapterProgress,
    selectStance,
    completeChapter,
    setEpilogueMonument,
    watchCrewScene,
    resetStoryCampaign,
    getQuestsState,
    acceptSideQuest,
    progressSideQuest,
    claimSideQuest,
    progressPioneerQuest,
    claimPioneerQuest,
    progressPlanetaryQuest,
    claimPlanetaryQuest,
    acceptAureaContract,
    completeAureaContract,
    claimAureaContract,
    getDailiesToday,
    progressDaily,
    claimDaily,
    claimDailyChest,
    completeCosmicAct,
    updatePhaseProgress,
    getWorldHabitats,
    discoverHabitat,
    readLoreShrine,
    getCodex: getFullStoryCodexSummary,
  };
}

const STORY_ROUTE_METHODS = Object.freeze({
  '/api/story/state': Object.freeze(['GET']),
  '/api/quests/state': Object.freeze(['GET']),
  '/api/dailies/today': Object.freeze(['GET']),
  '/api/world/habitats': Object.freeze(['GET']),
  '/api/story/chapter/sync': Object.freeze(['POST']),
  '/api/story/chapter/stance': Object.freeze(['POST']),
  '/api/story/chapter/complete': Object.freeze(['POST']),
  '/api/story/epilogue/monument': Object.freeze(['POST']),
  '/api/story/crew-scene/watch': Object.freeze(['POST']),
  '/api/story/reset': Object.freeze(['POST']),
  '/api/quests/side/accept': Object.freeze(['POST']),
  '/api/quests/side/progress': Object.freeze(['POST']),
  '/api/quests/side/claim': Object.freeze(['POST']),
  '/api/quests/pioneer/progress': Object.freeze(['POST']),
  '/api/quests/pioneer/claim': Object.freeze(['POST']),
  '/api/quests/planetary/progress': Object.freeze(['POST']),
  '/api/quests/planetary/claim': Object.freeze(['POST']),
  '/api/quests/aurea/accept': Object.freeze(['POST']),
  '/api/quests/aurea/progress': Object.freeze(['POST']),
  '/api/quests/aurea/claim': Object.freeze(['POST']),
  '/api/dailies/progress': Object.freeze(['POST']),
  '/api/dailies/claim': Object.freeze(['POST']),
  '/api/dailies/chest/claim': Object.freeze(['POST']),
  '/api/cosmic/act/complete': Object.freeze(['POST']),
  '/api/world/habitats/discover': Object.freeze(['POST']),
  '/api/world/shrines/read': Object.freeze(['POST']),
});

export function createStoryProgressionHttpHandler(accountStore, storyStore, options = {}) {
  const limiter = options.limiter || createRateLimiter();

  return async function handleStoryProgressionHttp(req, res, pathname) {
    if (
      pathname !== '/api/codex/story' &&
      !pathname.startsWith('/api/story') &&
      !pathname.startsWith('/api/quests') &&
      !pathname.startsWith('/api/dailies') &&
      !pathname.startsWith('/api/cosmic') &&
      !pathname.startsWith('/api/phases/') &&
      !pathname.startsWith('/api/world/')
    ) {
      return false;
    }

    // Público: Codex completo
    if (pathname === '/api/codex/story') {
      if (req.method !== 'GET') {
        sendJson(
          res,
          405,
          { ok: false, code: 'method_not_allowed', error: `Método ${req.method} não permitido para esta rota.` },
          { Allow: 'GET' },
        );
        return true;
      }
      sendJson(res, 200, { ok: true, ...storyStore.getCodex() });
      return true;
    }

    // Rotas autenticadas
    const mAuth = /^Bearer\s+([A-Za-z0-9_\-]{20,200})$/.exec(req.headers.authorization || '');
    const auth = mAuth ? accountStore.authenticate(mAuth[1]) : null;
    if (!auth) {
      sendJson(res, 401, { ok: false, code: 'unauthorized', error: 'Autenticação Bearer obrigatória.' });
      return true;
    }
    const rl = limiter.hit(`story:${auth.account.id}`, 120, 10_000);
    if (!rl.allowed) {
      const retryAfterSec = Math.max(1, Number(rl.retryAfterSec) || 1);
      sendJson(
        res,
        429,
        { ok: false, code: 'rate_limited', error: 'Muitas requisições de história. Aguarde.', retryAfterSec },
        { 'Retry-After': String(retryAfterSec) },
      );
      return true;
    }

    const phaseMatch = /^\/api\/phases\/([^/]+)\/progress$/.exec(pathname);
    const allowedMethods = phaseMatch
      ? Object.freeze(['POST'])
      : (Object.prototype.hasOwnProperty.call(STORY_ROUTE_METHODS, pathname) ? STORY_ROUTE_METHODS[pathname] : null);
    if (!allowedMethods) {
      sendJson(res, 404, { ok: false, code: 'not_found', error: 'Rota de história não encontrada.' });
      return true;
    }
    if (!allowedMethods.includes(req.method)) {
      sendJson(
        res,
        405,
        { ok: false, code: 'method_not_allowed', error: `Método ${req.method} não permitido para esta rota.` },
        { Allow: allowedMethods.join(', ') },
      );
      return true;
    }

    try {
      const accountId = auth.account.id;
      if (req.method === 'GET' && pathname === '/api/story/state') { sendJson(res, 200, storyStore.getStoryState(accountId)); return true; }
      if (req.method === 'GET' && pathname === '/api/quests/state') { sendJson(res, 200, storyStore.getQuestsState(accountId)); return true; }
      if (req.method === 'GET' && pathname === '/api/dailies/today') { sendJson(res, 200, storyStore.getDailiesToday(accountId)); return true; }
      if (req.method === 'GET' && pathname === '/api/world/habitats') { sendJson(res, 200, storyStore.getWorldHabitats(accountId)); return true; }

      const body = req.method === 'POST' ? await readJsonBody(req) : {};
      let out = null;

      if (req.method === 'POST' && pathname === '/api/story/chapter/sync') out = storyStore.syncChapterProgress(accountId, body);
      else if (req.method === 'POST' && pathname === '/api/story/chapter/stance') out = storyStore.selectStance(accountId, body);
      else if (req.method === 'POST' && pathname === '/api/story/chapter/complete') out = storyStore.completeChapter(accountId, body);
      else if (req.method === 'POST' && pathname === '/api/story/epilogue/monument') out = storyStore.setEpilogueMonument(accountId, body);
      else if (req.method === 'POST' && pathname === '/api/story/crew-scene/watch') out = storyStore.watchCrewScene(accountId, body);
      else if (req.method === 'POST' && pathname === '/api/story/reset') out = storyStore.resetStoryCampaign(accountId);
      else if (req.method === 'POST' && pathname === '/api/quests/side/accept') out = storyStore.acceptSideQuest(accountId, body);
      else if (req.method === 'POST' && pathname === '/api/quests/side/progress') out = storyStore.progressSideQuest(accountId, body);
      else if (req.method === 'POST' && pathname === '/api/quests/side/claim') out = storyStore.claimSideQuest(accountId, body);
      else if (req.method === 'POST' && pathname === '/api/quests/pioneer/progress') out = storyStore.progressPioneerQuest(accountId, body);
      else if (req.method === 'POST' && pathname === '/api/quests/pioneer/claim') out = storyStore.claimPioneerQuest(accountId, body);
      else if (req.method === 'POST' && pathname === '/api/quests/planetary/progress') out = storyStore.progressPlanetaryQuest(accountId, body);
      else if (req.method === 'POST' && pathname === '/api/quests/planetary/claim') out = storyStore.claimPlanetaryQuest(accountId, body);
      else if (req.method === 'POST' && pathname === '/api/quests/aurea/accept') out = storyStore.acceptAureaContract(accountId, body);
      else if (req.method === 'POST' && pathname === '/api/quests/aurea/progress') out = storyStore.completeAureaContract(accountId, body);
      else if (req.method === 'POST' && pathname === '/api/quests/aurea/claim') out = storyStore.claimAureaContract(accountId, body);
      else if (req.method === 'POST' && pathname === '/api/dailies/progress') out = storyStore.progressDaily(accountId, body);
      else if (req.method === 'POST' && pathname === '/api/dailies/claim') out = storyStore.claimDaily(accountId, body);
      else if (req.method === 'POST' && pathname === '/api/dailies/chest/claim') out = storyStore.claimDailyChest(accountId);
      else if (req.method === 'POST' && pathname === '/api/cosmic/act/complete') out = storyStore.completeCosmicAct(accountId, body);
      else if (req.method === 'POST' && pathname === '/api/world/habitats/discover') out = storyStore.discoverHabitat(accountId, body);
      else if (req.method === 'POST' && pathname === '/api/world/shrines/read') out = storyStore.readLoreShrine(accountId, body);
      else if (req.method === 'POST' && phaseMatch) {
        out = storyStore.updatePhaseProgress(accountId, decodeURIComponent(phaseMatch[1]), body);
      }

      if (out) {
        sendJson(res, out.status, out.body);
        return true;
      }
      sendJson(res, 404, { ok: false, code: 'not_found', error: 'Rota de história não encontrada.' });
      return true;
    } catch (err) {
      if (err instanceof URIError) {
        sendJson(res, 400, { ok: false, code: 'invalid_uri', error: 'URL ou parâmetro inválido.' });
        return true;
      }
      if (err && Number.isInteger(err.status) && err.status >= 400 && err.status < 500) {
        sendJson(res, err.status, {
          ok: false,
          code: err.code || 'bad_request',
          error: err.message || 'Requisição inválida.',
        });
        return true;
      }
      sendJson(res, 500, {
        ok: false,
        code: 'internal_error',
        error: 'Erro interno no servidor de história.',
      });
      return true;
    }
  };
}
