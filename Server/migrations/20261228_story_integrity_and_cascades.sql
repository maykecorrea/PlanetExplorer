-- =============================================================================
-- Migração 2026-12-28 · Integridade Referencial, Índices & Cascades da Campanha
-- Escopo:
--   1. Garante todas as 14 tabelas de campanha/space/conquest/habitats com
--      REFERENCES accounts(id) ON DELETE CASCADE (para bancos novos).
--   2. Cria índices de consulta/integridade (100% idempotente).
--   3. Garante a view unificada v_unified_cosmic_acts (player_cosmic_acts canônico).
--   4. Cria trigger AFTER DELETE ON accounts para cascade seguro em bancos
--      legados criados antes das FKs explícitas.
-- =============================================================================

CREATE TABLE IF NOT EXISTS account_story_progress (
    account_id                  TEXT PRIMARY KEY REFERENCES accounts(id) ON DELETE CASCADE,
    current_chapter_index       INTEGER NOT NULL DEFAULT 0,
    current_chapter_progress    INTEGER NOT NULL DEFAULT 0,
    chapter_puzzle_solved       INTEGER NOT NULL DEFAULT 0,
    chapter_boss_defeated       INTEGER NOT NULL DEFAULT 0,
    chapter_horde_cleared       INTEGER NOT NULL DEFAULT 0,
    selected_stance             INTEGER NOT NULL DEFAULT 0,
    sword_fragments_collected   INTEGER NOT NULL DEFAULT 0,
    sovereign_sacrifice         INTEGER NOT NULL DEFAULT 0,
    play_as_angelica            INTEGER NOT NULL DEFAULT 0,
    active_bearer_name          TEXT NOT NULL DEFAULT 'Kael (Portador de ANU)',
    chronicles_completed        INTEGER NOT NULL DEFAULT 0,
    epilogue_monument_id        TEXT NOT NULL DEFAULT '',
    completed_chapters_json     TEXT NOT NULL DEFAULT '[]',
    recruited_legendaries_json  TEXT NOT NULL DEFAULT '[]',
    unlocked_classes_json       TEXT NOT NULL DEFAULT '["sucateiro","bio_alquimista"]',
    unlocked_lessons_json       TEXT NOT NULL DEFAULT '[]',
    unlocked_cosmetics_json     TEXT NOT NULL DEFAULT '[]',
    daily_streak_days           INTEGER NOT NULL DEFAULT 0,
    last_daily_chest_day        TEXT NOT NULL DEFAULT '',
    crystal_dust_earned_server  INTEGER NOT NULL DEFAULT 0,
    sovereigns_earned_server    INTEGER NOT NULL DEFAULT 0,
    updated_at                  TEXT NOT NULL
);

CREATE TABLE IF NOT EXISTS account_anchor_fates (
    account_id                  TEXT NOT NULL REFERENCES accounts(id) ON DELETE CASCADE,
    chapter_id                  TEXT NOT NULL,
    anchor_npc_id               TEXT NOT NULL,
    anchor_npc_name             TEXT NOT NULL,
    survived                    INTEGER NOT NULL DEFAULT 0,
    stance_used                 INTEGER NOT NULL DEFAULT 0,
    note_or_epitaph             TEXT NOT NULL DEFAULT '',
    recorded_at                 TEXT NOT NULL,
    PRIMARY KEY (account_id, chapter_id)
);

CREATE TABLE IF NOT EXISTS account_quest_progress (
    account_id                  TEXT NOT NULL REFERENCES accounts(id) ON DELETE CASCADE,
    quest_kind                  TEXT NOT NULL,
    quest_id                    TEXT NOT NULL,
    status                      TEXT NOT NULL DEFAULT 'active',
    progress                    INTEGER NOT NULL DEFAULT 0,
    target                      INTEGER NOT NULL DEFAULT 1,
    reward_dust                 INTEGER NOT NULL DEFAULT 0,
    reward_gold                 INTEGER NOT NULL DEFAULT 0,
    chosen_option_id            TEXT NOT NULL DEFAULT '',
    updated_at                  TEXT NOT NULL,
    PRIMARY KEY (account_id, quest_kind, quest_id)
);

CREATE TABLE IF NOT EXISTS account_daily_missions (
    account_id                  TEXT NOT NULL REFERENCES accounts(id) ON DELETE CASCADE,
    utc_day                     TEXT NOT NULL,
    template_id                 TEXT NOT NULL,
    progress                    INTEGER NOT NULL DEFAULT 0,
    target                      INTEGER NOT NULL DEFAULT 1,
    claimed                     INTEGER NOT NULL DEFAULT 0,
    reward_dust                 INTEGER NOT NULL DEFAULT 0,
    reward_gold                 INTEGER NOT NULL DEFAULT 0,
    reward_jp                   INTEGER NOT NULL DEFAULT 0,
    updated_at                  TEXT NOT NULL,
    PRIMARY KEY (account_id, utc_day, template_id)
);

CREATE TABLE IF NOT EXISTS account_daily_chest_claims (
    account_id                  TEXT NOT NULL REFERENCES accounts(id) ON DELETE CASCADE,
    utc_day                     TEXT NOT NULL,
    streak_days                 INTEGER NOT NULL DEFAULT 1,
    dust_awarded                INTEGER NOT NULL DEFAULT 150,
    gold_awarded                INTEGER NOT NULL DEFAULT 500,
    claimed_at                  TEXT NOT NULL,
    PRIMARY KEY (account_id, utc_day)
);

CREATE TABLE IF NOT EXISTS account_cosmic_acts (
    account_id                  TEXT NOT NULL REFERENCES accounts(id) ON DELETE CASCADE,
    act_id                      TEXT NOT NULL,
    enemy_ships_destroyed       INTEGER NOT NULL DEFAULT 0,
    revealed_body_id            TEXT NOT NULL DEFAULT '',
    completed_at                TEXT NOT NULL,
    PRIMARY KEY (account_id, act_id)
);

CREATE TABLE IF NOT EXISTS account_phase_progress (
    account_id                  TEXT NOT NULL REFERENCES accounts(id) ON DELETE CASCADE,
    phase_id                    TEXT NOT NULL,
    progress_serialized         TEXT NOT NULL DEFAULT '',
    enigma_solved               INTEGER NOT NULL DEFAULT 0,
    boss_defeated               INTEGER NOT NULL DEFAULT 0,
    dilemma_choice              INTEGER NOT NULL DEFAULT 0,
    completed                   INTEGER NOT NULL DEFAULT 0,
    updated_at                  TEXT NOT NULL,
    PRIMARY KEY (account_id, phase_id)
);

CREATE TABLE IF NOT EXISTS account_crew_scenes (
    account_id                  TEXT NOT NULL REFERENCES accounts(id) ON DELETE CASCADE,
    scene_id                    TEXT NOT NULL,
    reward_dust                 INTEGER NOT NULL DEFAULT 15,
    reward_jp                   INTEGER NOT NULL DEFAULT 40,
    watched_at                  TEXT NOT NULL,
    PRIMARY KEY (account_id, scene_id)
);

CREATE TABLE IF NOT EXISTS player_planet_conquests (
    account_id                  TEXT NOT NULL REFERENCES accounts(id) ON DELETE CASCADE,
    planet_id                   TEXT NOT NULL,
    stage                       INTEGER NOT NULL DEFAULT 0,
    orbit_cleared               INTEGER NOT NULL DEFAULT 0,
    ground_battle_won           INTEGER NOT NULL DEFAULT 0,
    ground_battles_won_count    INTEGER NOT NULL DEFAULT 0,
    mothership_landed           INTEGER NOT NULL DEFAULT 0,
    landing_tile_x              INTEGER NOT NULL DEFAULT 9,
    landing_tile_z              INTEGER NOT NULL DEFAULT -2,
    conquered_order             INTEGER NOT NULL DEFAULT 0,
    conquered_timestamp_iso     TEXT NOT NULL DEFAULT '',
    colony_level                INTEGER NOT NULL DEFAULT 1,
    production_last_collected_ms INTEGER NOT NULL DEFAULT 0,
    accumulated_sovereigns      INTEGER NOT NULL DEFAULT 0,
    accumulated_metals          INTEGER NOT NULL DEFAULT 0,
    accumulated_minerals        INTEGER NOT NULL DEFAULT 0,
    accumulated_organic         INTEGER NOT NULL DEFAULT 0,
    siege_active                INTEGER NOT NULL DEFAULT 0,
    siege_strength              INTEGER NOT NULL DEFAULT 0,
    siege_started_at_iso        TEXT NOT NULL DEFAULT '',
    siege_expires_at_iso        TEXT NOT NULL DEFAULT '',
    siege_last_resolved_at_iso  TEXT NOT NULL DEFAULT '',
    total_battles_fought        INTEGER NOT NULL DEFAULT 0,
    total_creeps_killed         INTEGER NOT NULL DEFAULT 0,
    total_generals_defeated     INTEGER NOT NULL DEFAULT 0,
    updated_at                  TEXT NOT NULL,
    PRIMARY KEY (account_id, planet_id)
);

CREATE TABLE IF NOT EXISTS player_cosmic_acts (
    account_id                  TEXT NOT NULL REFERENCES accounts(id) ON DELETE CASCADE,
    act_id                      TEXT NOT NULL,
    act_number                  INTEGER NOT NULL DEFAULT 0,
    best_player_kills           INTEGER NOT NULL DEFAULT 0,
    best_objective_integrity01  REAL NOT NULL DEFAULT 0,
    best_duration_seconds       REAL NOT NULL DEFAULT 0,
    clears_count                INTEGER NOT NULL DEFAULT 1,
    revealed_planet_id          TEXT NOT NULL DEFAULT '',
    first_reward_granted        INTEGER NOT NULL DEFAULT 1,
    total_sovereigns_awarded    INTEGER NOT NULL DEFAULT 0,
    total_crystal_dust_awarded  INTEGER NOT NULL DEFAULT 0,
    first_completed_at          TEXT NOT NULL,
    last_completed_at           TEXT NOT NULL,
    PRIMARY KEY (account_id, act_id)
);

CREATE TABLE IF NOT EXISTS player_space_bounties (
    account_id                  TEXT NOT NULL REFERENCES accounts(id) ON DELETE CASCADE,
    bounty_id                   TEXT NOT NULL,
    bounty_type                 TEXT NOT NULL,
    utc_day                     TEXT NOT NULL,
    sector_key                  TEXT NOT NULL DEFAULT '',
    pilot_level                 INTEGER NOT NULL DEFAULT 1,
    chapter_order               INTEGER NOT NULL DEFAULT 0,
    status                      TEXT NOT NULL DEFAULT 'active',
    reward_sovereigns           INTEGER NOT NULL DEFAULT 0,
    reward_pilot_xp             INTEGER NOT NULL DEFAULT 0,
    reward_crystal_dust         INTEGER NOT NULL DEFAULT 0,
    reward_blueprint_id         TEXT NOT NULL DEFAULT '',
    elapsed_seconds             REAL NOT NULL DEFAULT 0,
    reward_granted              INTEGER NOT NULL DEFAULT 0,
    accepted_at                 TEXT NOT NULL,
    completed_at                TEXT NOT NULL DEFAULT '',
    updated_at                  TEXT NOT NULL,
    PRIMARY KEY (account_id, bounty_id)
);

CREATE TABLE IF NOT EXISTS player_space_bounty_quotes (
    account_id                  TEXT NOT NULL REFERENCES accounts(id) ON DELETE CASCADE,
    utc_day                     TEXT NOT NULL,
    chapter_order               INTEGER NOT NULL DEFAULT 0,
    pilot_level                 INTEGER NOT NULL DEFAULT 1,
    updated_at                  TEXT NOT NULL,
    PRIMARY KEY (account_id, utc_day, chapter_order)
);

CREATE TABLE IF NOT EXISTS account_habitat_discoveries (
    account_id                  TEXT NOT NULL REFERENCES accounts(id) ON DELETE CASCADE,
    planet_key                  TEXT NOT NULL,
    habitat_id                  TEXT NOT NULL,
    xp_reward                   INTEGER NOT NULL DEFAULT 0,
    dust_reward                 INTEGER NOT NULL DEFAULT 0,
    discovered_at               TEXT NOT NULL,
    PRIMARY KEY (account_id, planet_key, habitat_id)
);

CREATE TABLE IF NOT EXISTS account_lore_shrines (
    account_id                  TEXT NOT NULL REFERENCES accounts(id) ON DELETE CASCADE,
    planet_key                  TEXT NOT NULL,
    shrine_id                   TEXT NOT NULL,
    read_at                     TEXT NOT NULL,
    PRIMARY KEY (account_id, planet_key, shrine_id)
);

-- Índices de integridade & consulta
CREATE INDEX IF NOT EXISTS idx_anchor_fates_acc_survived ON account_anchor_fates(account_id, survived);
CREATE INDEX IF NOT EXISTS idx_quest_progress_acc_kind_status ON account_quest_progress(account_id, quest_kind, status);
CREATE INDEX IF NOT EXISTS idx_daily_missions_acc_day ON account_daily_missions(account_id, utc_day);
CREATE INDEX IF NOT EXISTS idx_cosmic_acts_acc_num ON player_cosmic_acts(account_id, act_number);
CREATE INDEX IF NOT EXISTS idx_planet_conquests_acc_stage ON player_planet_conquests(account_id, stage);
CREATE INDEX IF NOT EXISTS idx_space_bounties_acc_status ON player_space_bounties(account_id, status);
CREATE INDEX IF NOT EXISTS idx_habitat_disc_acc_planet ON account_habitat_discoveries(account_id, planet_key);
CREATE INDEX IF NOT EXISTS idx_lore_shrines_acc_planet ON account_lore_shrines(account_id, planet_key);

-- View unificada (player_cosmic_acts é o ledger canônico único)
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

-- Trigger de cascade defensivo para bancos SQLite pré-existentes sem FKs na definição original
CREATE TRIGGER IF NOT EXISTS trg_accounts_cascade_campaign_data
AFTER DELETE ON accounts
BEGIN
    DELETE FROM account_story_progress WHERE account_id = OLD.id;
    DELETE FROM account_anchor_fates WHERE account_id = OLD.id;
    DELETE FROM account_quest_progress WHERE account_id = OLD.id;
    DELETE FROM account_daily_missions WHERE account_id = OLD.id;
    DELETE FROM account_daily_chest_claims WHERE account_id = OLD.id;
    DELETE FROM account_cosmic_acts WHERE account_id = OLD.id;
    DELETE FROM account_phase_progress WHERE account_id = OLD.id;
    DELETE FROM account_crew_scenes WHERE account_id = OLD.id;
    DELETE FROM player_planet_conquests WHERE account_id = OLD.id;
    DELETE FROM player_cosmic_acts WHERE account_id = OLD.id;
    DELETE FROM player_space_bounties WHERE account_id = OLD.id;
    DELETE FROM player_space_bounty_quotes WHERE account_id = OLD.id;
    DELETE FROM account_habitat_discoveries WHERE account_id = OLD.id;
    DELETE FROM account_lore_shrines WHERE account_id = OLD.id;
END;
