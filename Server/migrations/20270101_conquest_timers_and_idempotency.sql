-- =============================================================================
-- Migração 2027-01-01 · Timers de Upgrade, Idempotência, Wallet CHECKs & Cascades
-- Escopo:
--   1. Garante player_planet_conquests (incluindo os 3 campos PR #99 para bancos
--      novos e 5 CHECK constraints). NOTA SQLite: SQLite não suporta
--      ALTER TABLE ... ADD COLUMN IF NOT EXISTS; em bancos legados criados antes
--      do PR #99, ensurePlanetConquestSchema(db) inspeciona PRAGMA table_info e
--      adiciona upgrading_target_level, upgrade_started_at_ms e
--      upgrade_completes_at_ms de forma idempotente.
--   2. Garante tabelas auxiliares de conquista:
--      - conquest_battle_sessions (+ índices)
--      - conquest_defeat_cooldowns
--      - conquest_wallet_ledger (com CHECK >= 0 nas colunas de saldo)
--      - conquest_idempotency_keys (+ índice de TTL/pruning)
--   3. Garante índice idx_planet_conquests_siege_exp.
--   4. Atualiza trg_accounts_cascade_campaign_data para também limpar as 4
--      tabelas auxiliares de conquista em bancos legados sem FKs explícitas.
-- =============================================================================

CREATE TABLE IF NOT EXISTS player_planet_conquests (
    account_id                  TEXT NOT NULL REFERENCES accounts(id) ON DELETE CASCADE,
    planet_id                   TEXT NOT NULL,
    stage                       INTEGER NOT NULL DEFAULT 0 CHECK (stage BETWEEN 0 AND 5),
    orbit_cleared               INTEGER NOT NULL DEFAULT 0,
    ground_battle_won           INTEGER NOT NULL DEFAULT 0,
    ground_battles_won_count    INTEGER NOT NULL DEFAULT 0,
    mothership_landed           INTEGER NOT NULL DEFAULT 0,
    landing_tile_x              INTEGER NOT NULL DEFAULT 9,
    landing_tile_z              INTEGER NOT NULL DEFAULT -2,
    conquered_order             INTEGER NOT NULL DEFAULT 0,
    conquered_timestamp_iso     TEXT NOT NULL DEFAULT '',
    colony_level                INTEGER NOT NULL DEFAULT 1 CHECK (colony_level BETWEEN 1 AND 5),
    production_last_collected_ms INTEGER NOT NULL DEFAULT 0,
    accumulated_sovereigns      INTEGER NOT NULL DEFAULT 0,
    accumulated_metals          INTEGER NOT NULL DEFAULT 0,
    accumulated_minerals        INTEGER NOT NULL DEFAULT 0,
    accumulated_organic         INTEGER NOT NULL DEFAULT 0,
    siege_active                INTEGER NOT NULL DEFAULT 0 CHECK (siege_active IN (0, 1)),
    siege_strength              INTEGER NOT NULL DEFAULT 0 CHECK (siege_strength BETWEEN 0 AND 5),
    siege_started_at_iso        TEXT NOT NULL DEFAULT '',
    siege_expires_at_iso        TEXT NOT NULL DEFAULT '',
    siege_last_resolved_at_iso  TEXT NOT NULL DEFAULT '',
    total_battles_fought        INTEGER NOT NULL DEFAULT 0,
    total_creeps_killed         INTEGER NOT NULL DEFAULT 0,
    total_generals_defeated     INTEGER NOT NULL DEFAULT 0,
    upgrading_target_level      INTEGER CHECK (upgrading_target_level IS NULL OR upgrading_target_level BETWEEN 2 AND 5),
    upgrade_started_at_ms       INTEGER,
    upgrade_completes_at_ms     INTEGER,
    updated_at                  TEXT NOT NULL,
    PRIMARY KEY (account_id, planet_id)
);

CREATE INDEX IF NOT EXISTS idx_planet_conquests_acc_stage ON player_planet_conquests(account_id, stage);
CREATE INDEX IF NOT EXISTS idx_planet_conquests_siege_exp ON player_planet_conquests(siege_active, siege_expires_at_iso);

CREATE TABLE IF NOT EXISTS conquest_battle_sessions (
    battle_id                   TEXT PRIMARY KEY,
    account_id                  TEXT NOT NULL REFERENCES accounts(id) ON DELETE CASCADE,
    planet_id                   TEXT NOT NULL,
    session_kind                TEXT NOT NULL DEFAULT 'ground', -- ground | siege
    started_at_ms               INTEGER NOT NULL,
    expires_at_ms               INTEGER NOT NULL,
    used                        INTEGER NOT NULL DEFAULT 0,
    created_at                  TEXT NOT NULL
);

CREATE INDEX IF NOT EXISTS idx_conquest_battle_sessions_acc ON conquest_battle_sessions(account_id, planet_id);
CREATE INDEX IF NOT EXISTS idx_conquest_battle_sessions_exp ON conquest_battle_sessions(expires_at_ms);

CREATE TABLE IF NOT EXISTS conquest_defeat_cooldowns (
    account_id                  TEXT NOT NULL REFERENCES accounts(id) ON DELETE CASCADE,
    planet_id                   TEXT NOT NULL,
    last_reward_at_ms           INTEGER NOT NULL,
    updated_at                  TEXT NOT NULL,
    PRIMARY KEY (account_id, planet_id)
);

CREATE TABLE IF NOT EXISTS conquest_wallet_ledger (
    account_id                  TEXT PRIMARY KEY,
    sovereigns                  INTEGER NOT NULL DEFAULT 0 CHECK (sovereigns >= 0),
    metals                      INTEGER NOT NULL DEFAULT 0 CHECK (metals >= 0),
    minerals                    INTEGER NOT NULL DEFAULT 0 CHECK (minerals >= 0),
    organic                     INTEGER NOT NULL DEFAULT 0 CHECK (organic >= 0),
    updated_at_iso              TEXT NOT NULL,
    FOREIGN KEY (account_id) REFERENCES accounts(id) ON DELETE CASCADE
);

CREATE TABLE IF NOT EXISTS conquest_idempotency_keys (
    account_id                  TEXT NOT NULL REFERENCES accounts(id) ON DELETE CASCADE,
    idempotency_key             TEXT NOT NULL,
    route                       TEXT NOT NULL,
    status_code                 INTEGER NOT NULL,
    response_json               TEXT NOT NULL,
    created_at_ms               INTEGER NOT NULL,
    PRIMARY KEY (account_id, idempotency_key, route)
);

CREATE INDEX IF NOT EXISTS idx_conquest_idempotency_created ON conquest_idempotency_keys(created_at_ms);

-- Trigger de cascade defensivo atualizado (inclui as 4 tabelas auxiliares de conquista)
DROP TRIGGER IF EXISTS trg_accounts_cascade_campaign_data;
CREATE TRIGGER trg_accounts_cascade_campaign_data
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
    DELETE FROM conquest_battle_sessions WHERE account_id = OLD.id;
    DELETE FROM conquest_defeat_cooldowns WHERE account_id = OLD.id;
    DELETE FROM conquest_wallet_ledger WHERE account_id = OLD.id;
    DELETE FROM conquest_idempotency_keys WHERE account_id = OLD.id;
    DELETE FROM player_cosmic_acts WHERE account_id = OLD.id;
    DELETE FROM player_space_bounties WHERE account_id = OLD.id;
    DELETE FROM player_space_bounty_quotes WHERE account_id = OLD.id;
    DELETE FROM account_habitat_discoveries WHERE account_id = OLD.id;
    DELETE FROM account_lore_shrines WHERE account_id = OLD.id;
END;
