-- =============================================================================
-- PLANET DISCOVER: CRÔNICAS DE ANU — SCHEMA COMPLETO DO BANCO DE DADOS OFICIAL
-- Criptografia: AES-256-GCM / AES-256-CBC + HMAC-SHA256 + PBKDF2/scrypt
-- Regra de Save: EXCLUSIVO EM DISCOS DE CHECKPOINT (Checkpoint-Only Save & Respawn)
-- =============================================================================

CREATE TABLE IF NOT EXISTS accounts (
    id                          TEXT PRIMARY KEY,       -- Coluna canonica SQLite = accounts(id) (Server/account_store.mjs)
    username                    TEXT NOT NULL,
    username_norm               TEXT NOT NULL UNIQUE,
    display_name                TEXT NOT NULL,
    password_hash               TEXT NOT NULL,          -- argon2id (m=12 MiB, t=3, p=1)
    created_at                  TEXT NOT NULL,
    updated_at                  TEXT NOT NULL,
    last_login_at               TEXT,
    email                       TEXT,                   -- UNIQUE NOCASE via idx_accounts_email (WHERE email IS NOT NULL)
    steam_id                    TEXT,                   -- UNIQUE via idx_accounts_steam_id (WHERE steam_id IS NOT NULL)
    is_premium                  INTEGER NOT NULL DEFAULT 0, -- Premium: engaste/fusão de gemas pelo menu em qualquer lugar
    premium_until               TEXT                    -- NULL = sem validade; vencido = volta a só no Anão
);

-- Sessões e cofres legados/auxiliares (account_store.mjs)
CREATE TABLE IF NOT EXISTS sessions (
    id                          INTEGER PRIMARY KEY AUTOINCREMENT,
    account_id                  TEXT NOT NULL REFERENCES accounts(id) ON DELETE CASCADE,
    token_hash                  TEXT NOT NULL UNIQUE,
    remember                    INTEGER NOT NULL DEFAULT 0,
    created_at                  TEXT NOT NULL,
    expires_at                  TEXT NOT NULL,
    last_used_at                TEXT
);

CREATE TABLE IF NOT EXISTS activation_keys_vault (
    key_fingerprint_hash        VARCHAR(128) PRIMARY KEY,
    encrypted_key_envelope      TEXT NOT NULL,          -- AES-256-GCM + HMAC-SHA256
    edition_code                VARCHAR(16) NOT NULL,   -- SOVR, DEIT, TEST
    serial_number               INTEGER NOT NULL,
    bound_account_id            VARCHAR(64) REFERENCES accounts(id),
    is_consumed                 BOOLEAN DEFAULT FALSE,
    is_revoked                  BOOLEAN DEFAULT FALSE,
    issued_at_utc               TIMESTAMP NOT NULL,
    consumed_at_utc             TIMESTAMP
);

CREATE TABLE IF NOT EXISTS checkpoint_disc_saves (
    save_id                     VARCHAR(64) PRIMARY KEY,
    account_id                  VARCHAR(64) UNIQUE NOT NULL REFERENCES accounts(id),
    campaign_id                 VARCHAR(64),            -- Isola checkpoint por campanha (impede puxar checkpoint de outro jogo)
    checkpoint_disc_id          VARCHAR(64) NOT NULL,
    checkpoint_disc_name        VARCHAR(128) NOT NULL,
    planet_id                   VARCHAR(64) NOT NULL,
    cosmic_layer                INTEGER NOT NULL DEFAULT 1,
    respawn_pos_x               REAL NOT NULL,
    respawn_pos_y               REAL NOT NULL,
    respawn_pos_z               REAL NOT NULL,
    monotonic_save_version      INTEGER NOT NULL DEFAULT 1,
    encrypted_state_envelope    TEXT NOT NULL,          -- Snapshot completo em AES-256 + HMAC-SHA256
    state_hmac_signature        VARCHAR(128) NOT NULL,
    saved_at_utc                TIMESTAMP NOT NULL
);

-- Slots de save da VPS (SQLite WAL em Server/account_store.mjs) + isolamento por CampaignId
CREATE TABLE IF NOT EXISTS saves (
    account_id                  TEXT NOT NULL REFERENCES accounts(id) ON DELETE CASCADE,
    slot                        TEXT NOT NULL,          -- save_slot_1..4 | cp_<campaignId> | boss_autocheckpoint | checkpoint_slot_1
    data                        TEXT NOT NULL,          -- JSON cifrado (ENC1/CHK1) + manifesto de gemas
    version                     INTEGER NOT NULL,
    size_bytes                  INTEGER NOT NULL,
    updated_at                  TEXT NOT NULL,
    campaign_id                 TEXT,                   -- ID único da campanha (impede sobrescrita/carregamento cruzado)
    hero_name                   TEXT,
    hero_level                  INTEGER,
    location_label              TEXT,
    scene_name                  TEXT,
    slot_kind                   TEXT DEFAULT 'manual',  -- manual | campaign_checkpoint | boss_autocheckpoint | disc_checkpoint
    content_sha256              TEXT,
    client_saved_at             TEXT,
    PRIMARY KEY (account_id, slot)
);

CREATE TABLE IF NOT EXISTS checkpoint_history (
    id                          INTEGER PRIMARY KEY AUTOINCREMENT,
    account_id                  TEXT NOT NULL REFERENCES accounts(id) ON DELETE CASCADE,
    campaign_id                 TEXT NOT NULL DEFAULT '',
    slot                        TEXT NOT NULL,
    version                     INTEGER NOT NULL,
    location_label              TEXT NOT NULL DEFAULT '',
    scene_name                  TEXT NOT NULL DEFAULT '',
    hero_name                   TEXT NOT NULL DEFAULT '',
    hero_level                  INTEGER NOT NULL DEFAULT 1,
    content_sha256              TEXT NOT NULL DEFAULT '',
    created_at                  TEXT NOT NULL
);

CREATE TABLE IF NOT EXISTS player_progression_ffxi (
    account_id                  VARCHAR(64) PRIMARY KEY REFERENCES accounts(id),
    character_level             INTEGER NOT NULL DEFAULT 1 CHECK (character_level BETWEEN 1 AND 99),
    item_level                  INTEGER NOT NULL DEFAULT 1 CHECK (item_level BETWEEN 1 AND 119),
    master_level                INTEGER NOT NULL DEFAULT 0 CHECK (master_level BETWEEN 0 AND 50),
    subjob_level_cap            INTEGER NOT NULL DEFAULT 49 CHECK (subjob_level_cap BETWEEN 49 AND 59),
    active_class_id             VARCHAR(64) NOT NULL DEFAULT 'cavaleiro_vazio',
    is_legendary_archetype      BOOLEAN NOT NULL DEFAULT FALSE,
    encrypted_classes_100_json  TEXT NOT NULL,          -- 22 Classes Arcanas (Nv 1..100 + 2100 JP)
    encrypted_deities_22_json   TEXT NOT NULL,          -- 22 Supremas Divindades desbloqueadas no Nv 100
    encrypted_gearswaps_5_json  TEXT NOT NULL,          -- 5 Conjuntos de GearSwap (Idle, TP, WS, Precast, Midcast)
    updated_at_utc              TIMESTAMP NOT NULL
);

CREATE TABLE IF NOT EXISTS player_weapons_and_crystals (
    account_id                  VARCHAR(64) PRIMARY KEY REFERENCES accounts(id),
    crystal_dust_balance        INTEGER NOT NULL DEFAULT 50 CHECK (crystal_dust_balance >= 0),
    galactic_credits            INTEGER NOT NULL DEFAULT 250 CHECK (galactic_credits >= 0),
    metals_ore                  INTEGER NOT NULL DEFAULT 100,
    organic_biomass             INTEGER NOT NULL DEFAULT 100,
    prism_minerals              INTEGER NOT NULL DEFAULT 100,
    active_weapon_id            VARCHAR(64) NOT NULL DEFAULT 'wpn_cls_cavaleiro_vazio',
    encrypted_weapons_tier_json TEXT NOT NULL,          -- 22 Armas de Classe (Tiers 1..5 / Níveis 1..100) + 9 Armas Lendárias
    encrypted_inheritances_json TEXT NOT NULL,          -- Heranças de Cristais Lendários (Arma + Habilidade Única herdada)
    encrypted_crystal_loot_json TEXT NOT NULL,          -- Loots de Cristal coletados em combate
    updated_at_utc              TIMESTAMP NOT NULL
);

CREATE TABLE IF NOT EXISTS cosmic_4layers_and_planets (
    account_id                  VARCHAR(64) PRIMARY KEY REFERENCES accounts(id),
    active_cosmic_layer         INTEGER NOT NULL DEFAULT 1 CHECK (active_cosmic_layer BETWEEN 1 AND 4),
    ship_pos_x                  REAL NOT NULL DEFAULT 0,
    ship_pos_y                  REAL NOT NULL DEFAULT 0,
    ship_pos_z                  REAL NOT NULL DEFAULT 0,
    visited_planets_json        TEXT NOT NULL,          -- 27 Planetas 3D visitados
    completed_quests_2_json     TEXT NOT NULL,          -- Quests Secundárias concluídas
    hidden_missions_json        TEXT NOT NULL,          -- Missões Escondidas descobertas/concluídas
    unlocked_legendaries_json   TEXT NOT NULL,          -- 9 Heróis Lendários desbloqueados após missão planetária
    defeated_enemy_fleets_json  TEXT NOT NULL,          -- Frotas de Naves Inimigas 3D derrotadas
    updated_at_utc              TIMESTAMP NOT NULL
);

CREATE TABLE IF NOT EXISTS story_and_planetary_base (
    account_id                  VARCHAR(64) PRIMARY KEY REFERENCES accounts(id),
    current_story_chapter       INTEGER NOT NULL DEFAULT 0,
    sovereign_sacrifice_carrier VARCHAR(32) DEFAULT 'PRINCE_OF_ANU',
    solved_puzzles_json         TEXT NOT NULL,          -- 10 Puzzles Táticos das Crônicas de Anu
    life_death_choices_json     TEXT NOT NULL,          -- 10 Decisões de Vida ou Morte
    base_buildings_json         TEXT NOT NULL,          -- Níveis das construções da Base Principal + Coletores
    equipped_pet_id             VARCHAR(64) DEFAULT 'pet_roundrover',
    updated_at_utc              TIMESTAMP NOT NULL
);

CREATE TABLE IF NOT EXISTS security_audit_log (
    event_id                    VARCHAR(64) PRIMARY KEY,
    account_id                  VARCHAR(64),
    event_type                  VARCHAR(64) NOT NULL,   -- MEMORY_TAMPER, INVALID_HMAC, SPEEDHACK, ILLEGAL_SAVE_OUTSIDE_DISC, KEY_FORGERY
    severity                    VARCHAR(16) NOT NULL,
    details                     TEXT NOT NULL,
    recorded_at_utc             TIMESTAMP NOT NULL
);

-- =============================================================================
-- SISTEMA SOCIAL ONLINE: CHAT GLOBAL (CHAT · TRADE · CLAN) & CLÃS
-- =============================================================================
CREATE TABLE IF NOT EXISTS clans (
    id                          TEXT PRIMARY KEY,
    name                        TEXT NOT NULL,
    name_norm                   TEXT NOT NULL UNIQUE,
    tag                         TEXT NOT NULL,
    tag_norm                    TEXT NOT NULL UNIQUE,
    emblem_id                   TEXT NOT NULL DEFAULT 'crest_clan_solar_crown',
    accent_hex                  TEXT NOT NULL DEFAULT '#38E8FF',
    description                 TEXT NOT NULL DEFAULT '',
    motd                        TEXT NOT NULL DEFAULT '',
    recruitment_mode            TEXT NOT NULL DEFAULT 'open', -- open | approval | invite_only
    faction_id                  TEXT NOT NULL DEFAULT 'terran_union', -- terran_union | aqua_guild | pyro_forge | crystal_conclave | nomad_freefolk
    faction_changed_at          TEXT NOT NULL DEFAULT '',
    level                       INTEGER NOT NULL DEFAULT 1,
    xp                          INTEGER NOT NULL DEFAULT 0,
    treasury_sovereigns         INTEGER NOT NULL DEFAULT 0,
    war_points                  INTEGER NOT NULL DEFAULT 0,
    war_wins                    INTEGER NOT NULL DEFAULT 0,
    war_losses                  INTEGER NOT NULL DEFAULT 0,
    territories_held            INTEGER NOT NULL DEFAULT 0,
    max_members                 INTEGER NOT NULL DEFAULT 30,
    leader_account_id           TEXT NOT NULL REFERENCES accounts(id),
    created_at                  TEXT NOT NULL,
    updated_at                  TEXT NOT NULL
);

CREATE TABLE IF NOT EXISTS clan_members (
    clan_id                     TEXT NOT NULL REFERENCES clans(id) ON DELETE CASCADE,
    account_id                  TEXT NOT NULL UNIQUE REFERENCES accounts(id) ON DELETE CASCADE,
    hero_name                   TEXT NOT NULL,
    role                        TEXT NOT NULL DEFAULT 'member', -- leader | officer | veteran | member
    hero_level                  INTEGER NOT NULL DEFAULT 1,
    power_score                 INTEGER NOT NULL DEFAULT 100,
    contribution_xp             INTEGER NOT NULL DEFAULT 0,
    donated_sovereigns          INTEGER NOT NULL DEFAULT 0,
    joined_at                   TEXT NOT NULL,
    last_seen_at                TEXT NOT NULL,
    PRIMARY KEY (clan_id, account_id)
);

CREATE TABLE IF NOT EXISTS clan_join_requests (
    id                          INTEGER PRIMARY KEY AUTOINCREMENT,
    clan_id                     TEXT NOT NULL REFERENCES clans(id) ON DELETE CASCADE,
    account_id                  TEXT NOT NULL REFERENCES accounts(id) ON DELETE CASCADE,
    hero_name                   TEXT NOT NULL,
    hero_level                  INTEGER NOT NULL DEFAULT 1,
    note                        TEXT NOT NULL DEFAULT '',
    status                      TEXT NOT NULL DEFAULT 'pending', -- pending | approved | rejected
    created_at                  TEXT NOT NULL
);

CREATE TABLE IF NOT EXISTS clan_invites (
    id                          INTEGER PRIMARY KEY AUTOINCREMENT,
    clan_id                     TEXT NOT NULL REFERENCES clans(id) ON DELETE CASCADE,
    target_account_id           TEXT NOT NULL REFERENCES accounts(id) ON DELETE CASCADE,
    invited_by_account_id       TEXT NOT NULL,
    invited_by_name             TEXT NOT NULL DEFAULT '',
    status                      TEXT NOT NULL DEFAULT 'pending', -- pending | accepted | declined
    created_at                  TEXT NOT NULL
);

CREATE TABLE IF NOT EXISTS clan_activity_log (
    id                          INTEGER PRIMARY KEY AUTOINCREMENT,
    clan_id                     TEXT NOT NULL REFERENCES clans(id) ON DELETE CASCADE,
    event_type                  TEXT NOT NULL, -- clan_founded | member_joined | member_left | donation | level_up | faction_aligned | sector_captured | war_declared | war_started | war_won | war_lost
    actor_name                  TEXT NOT NULL DEFAULT '',
    summary                     TEXT NOT NULL,
    created_at                  TEXT NOT NULL
);

CREATE TABLE IF NOT EXISTS chat_messages (
    id                          INTEGER PRIMARY KEY AUTOINCREMENT,
    channel                     TEXT NOT NULL, -- chat | trade | clan
    clan_id                     TEXT,
    sender_account_id           TEXT NOT NULL,
    sender_name                 TEXT NOT NULL,
    sender_clan_tag             TEXT NOT NULL DEFAULT '',
    sender_clan_role            TEXT NOT NULL DEFAULT '',
    sender_level                INTEGER NOT NULL DEFAULT 1,
    message                     TEXT NOT NULL,
    trade_item_id               TEXT NOT NULL DEFAULT '',
    trade_item_name             TEXT NOT NULL DEFAULT '',
    trade_price                 INTEGER NOT NULL DEFAULT 0,
    is_system                   INTEGER NOT NULL DEFAULT 0,
    created_at                  TEXT NOT NULL
);

CREATE TABLE IF NOT EXISTS online_presence (
    account_id                  TEXT PRIMARY KEY,
    hero_name                   TEXT NOT NULL,
    location_label              TEXT NOT NULL DEFAULT '',
    last_ping_at                TEXT NOT NULL
);

-- =============================================================================
-- CONFLITO DE FACÇÕES GALÁCTICAS & GUERRAS DE CLÃS (5 FACÇÕES · 6 SETORES)
-- =============================================================================
CREATE TABLE IF NOT EXISTS faction_seasons (
    id                          TEXT PRIMARY KEY,
    season_number               INTEGER NOT NULL UNIQUE,
    title                       TEXT NOT NULL,
    status                      TEXT NOT NULL DEFAULT 'active', -- active | finished
    starts_at                   TEXT NOT NULL,
    ends_at                     TEXT NOT NULL,
    winning_faction_id          TEXT NOT NULL DEFAULT '',
    created_at                  TEXT NOT NULL
);

CREATE TABLE IF NOT EXISTS faction_sectors (
    sector_id                   TEXT PRIMARY KEY,
    planet_id                   TEXT NOT NULL,
    name                        TEXT NOT NULL,
    region_label                TEXT NOT NULL DEFAULT '',
    tier                        INTEGER NOT NULL DEFAULT 1,
    bonus_type                  TEXT NOT NULL DEFAULT 'xp_boost',
    bonus_label                 TEXT NOT NULL DEFAULT '',
    controlling_faction_id      TEXT NOT NULL DEFAULT 'neutral',
    controlling_clan_id         TEXT NOT NULL DEFAULT '',
    controlling_clan_tag        TEXT NOT NULL DEFAULT '',
    controlling_clan_name       TEXT NOT NULL DEFAULT '',
    capture_threshold           INTEGER NOT NULL DEFAULT 600,
    is_contested                INTEGER NOT NULL DEFAULT 0,
    last_captured_at            TEXT NOT NULL DEFAULT '',
    updated_at                  TEXT NOT NULL
);

CREATE TABLE IF NOT EXISTS faction_sector_influence (
    season_id                   TEXT NOT NULL REFERENCES faction_seasons(id) ON DELETE CASCADE,
    sector_id                   TEXT NOT NULL REFERENCES faction_sectors(sector_id) ON DELETE CASCADE,
    faction_id                  TEXT NOT NULL,
    influence_points            INTEGER NOT NULL DEFAULT 0,
    updated_at                  TEXT NOT NULL,
    PRIMARY KEY (season_id, sector_id, faction_id)
);

CREATE TABLE IF NOT EXISTS player_factions (
    account_id                  TEXT PRIMARY KEY REFERENCES accounts(id) ON DELETE CASCADE,
    faction_id                  TEXT NOT NULL,
    hero_name                   TEXT NOT NULL DEFAULT '',
    season_merit                INTEGER NOT NULL DEFAULT 0,
    lifetime_merit              INTEGER NOT NULL DEFAULT 0,
    contributions_count         INTEGER NOT NULL DEFAULT 0,
    sectors_captured            INTEGER NOT NULL DEFAULT 0,
    pledged_at                  TEXT NOT NULL,
    last_switched_at            TEXT NOT NULL DEFAULT '',
    updated_at                  TEXT NOT NULL
);

CREATE TABLE IF NOT EXISTS faction_contributions (
    id                          INTEGER PRIMARY KEY AUTOINCREMENT,
    season_id                   TEXT NOT NULL REFERENCES faction_seasons(id) ON DELETE CASCADE,
    sector_id                   TEXT NOT NULL REFERENCES faction_sectors(sector_id) ON DELETE CASCADE,
    account_id                  TEXT NOT NULL REFERENCES accounts(id) ON DELETE CASCADE,
    hero_name                   TEXT NOT NULL DEFAULT '',
    faction_id                  TEXT NOT NULL,
    clan_id                     TEXT NOT NULL DEFAULT '',
    action_type                 TEXT NOT NULL, -- skirmish | boss_kill | fleet_clear | pvp_win | raid | supply_drop
    influence_delta             INTEGER NOT NULL DEFAULT 0,
    merit_awarded               INTEGER NOT NULL DEFAULT 0,
    sovereigns_spent            INTEGER NOT NULL DEFAULT 0,
    created_at                  TEXT NOT NULL
);

CREATE TABLE IF NOT EXISTS clan_wars (
    id                          INTEGER PRIMARY KEY AUTOINCREMENT,
    season_id                   TEXT NOT NULL REFERENCES faction_seasons(id) ON DELETE CASCADE,
    attacker_clan_id            TEXT NOT NULL REFERENCES clans(id) ON DELETE CASCADE,
    defender_clan_id            TEXT NOT NULL REFERENCES clans(id) ON DELETE CASCADE,
    attacker_faction_id         TEXT NOT NULL DEFAULT 'terran_union',
    defender_faction_id         TEXT NOT NULL DEFAULT 'terran_union',
    status                      TEXT NOT NULL DEFAULT 'pending', -- pending | active | finished | declined | expired
    wager_sovereigns            INTEGER NOT NULL DEFAULT 0,
    target_score                INTEGER NOT NULL DEFAULT 500,
    attacker_score              INTEGER NOT NULL DEFAULT 0,
    defender_score              INTEGER NOT NULL DEFAULT 0,
    winner_clan_id              TEXT NOT NULL DEFAULT '',
    declared_by_account_id      TEXT NOT NULL DEFAULT '',
    accepted_by_account_id      TEXT NOT NULL DEFAULT '',
    starts_at                   TEXT NOT NULL DEFAULT '',
    ends_at                     TEXT NOT NULL DEFAULT '',
    finished_at                 TEXT NOT NULL DEFAULT '',
    created_at                  TEXT NOT NULL
);

-- =============================================================================
-- CRÔNICAS DE ANU — PROGRESSÃO HISTÓRICA, ANCORAS, QUESTS, DIÁRIAS & FASES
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
    quest_kind                  TEXT NOT NULL, -- side | pioneer | planetary | hidden | aurea
    quest_id                    TEXT NOT NULL,
    status                      TEXT NOT NULL DEFAULT 'active', -- accepted | active | completed | claimed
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

-- =============================================================================
-- CONQUISTA PLANETÁRIA (COLÔNIAS, TRIBUTOS & CERCOS) E MISSÕES ESPACIAIS (ATOS I-X & BOUNTIES)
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
    bounty_type                 TEXT NOT NULL, -- corsair_hunt | distress_beacon | convoy_intercept | anomaly_scan
    utc_day                     TEXT NOT NULL,
    sector_key                  TEXT NOT NULL DEFAULT '',
    pilot_level                 INTEGER NOT NULL DEFAULT 1,
    chapter_order               INTEGER NOT NULL DEFAULT 0,
    status                      TEXT NOT NULL DEFAULT 'active', -- active | completed | failed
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

-- =============================================================================
-- MUNDO ABERTO — DESCOBERTAS DE HABITATS & SANTUÁRIOS DE LORE
-- =============================================================================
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

-- =============================================================================
-- UNIFICACAO DOCUMENTADA: account_cosmic_acts (story_progression.mjs) vs
-- player_cosmic_acts (space_missions.mjs). Ambas as tabelas permanecem ativas
-- para compatibilidade integral com migrations e testes; esta view consolida
-- leitura unica por (account_id, act_id).
-- =============================================================================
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

-- =============================================================================
-- MERCADO GLOBAL / CASA DE LEILOES (Server/global_market.mjs)
-- Sem FK estrita em accounts(id) para suportar anuncios iniciais NPC
-- ('npc_global_exchange') e preservar historico apos exclusao de conta.
-- =============================================================================
CREATE TABLE IF NOT EXISTS market_listings (
    id                          TEXT PRIMARY KEY,
    seller_account_id           TEXT NOT NULL,
    seller_name                 TEXT NOT NULL,
    item_id                     TEXT NOT NULL,
    item_name                   TEXT NOT NULL,
    category                    TEXT NOT NULL,
    quality                     INTEGER NOT NULL DEFAULT 0,
    quantity                    INTEGER NOT NULL,
    remaining_qty               INTEGER NOT NULL,
    unit_price_sob              INTEGER NOT NULL,
    status                      TEXT NOT NULL,          -- active | sold | cancelled | expired
    expires_at                  INTEGER NOT NULL,
    created_at                  INTEGER NOT NULL,
    updated_at                  INTEGER NOT NULL,
    equip_slot                  TEXT NOT NULL DEFAULT '',
    rarity_tier                 INTEGER NOT NULL DEFAULT 0,
    required_level              INTEGER NOT NULL DEFAULT 0,
    meta_json                   TEXT NOT NULL DEFAULT '{}'
);

CREATE INDEX IF NOT EXISTS idx_market_listings_status_cat_price ON market_listings(status, category, unit_price_sob);
CREATE INDEX IF NOT EXISTS idx_market_listings_browse_slot ON market_listings(status, category, equip_slot, unit_price_sob);
CREATE INDEX IF NOT EXISTS idx_market_listings_seller_status ON market_listings(seller_account_id, status);
CREATE INDEX IF NOT EXISTS idx_market_listings_item_status ON market_listings(item_id, status);

CREATE TABLE IF NOT EXISTS market_sales_history (
    id                          TEXT PRIMARY KEY,
    listing_id                  TEXT NOT NULL,
    item_id                     TEXT NOT NULL,
    item_name                   TEXT NOT NULL,
    category                    TEXT NOT NULL,
    quality                     INTEGER NOT NULL,
    quantity                    INTEGER NOT NULL,
    unit_price_sob              INTEGER NOT NULL,
    total_sob                   INTEGER NOT NULL,
    fee_sob                     INTEGER NOT NULL,
    seller_account_id           TEXT NOT NULL,
    seller_name                 TEXT NOT NULL,
    buyer_account_id            TEXT NOT NULL,
    buyer_name                  TEXT NOT NULL,
    sold_at                     INTEGER NOT NULL,
    equip_slot                  TEXT NOT NULL DEFAULT '',
    rarity_tier                 INTEGER NOT NULL DEFAULT 0,
    required_level              INTEGER NOT NULL DEFAULT 0,
    meta_json                   TEXT NOT NULL DEFAULT '{}'
);

CREATE INDEX IF NOT EXISTS idx_market_sales_item_sold_at ON market_sales_history(item_id, sold_at);
CREATE INDEX IF NOT EXISTS idx_market_sales_seller_sold_at ON market_sales_history(seller_account_id, sold_at);
CREATE INDEX IF NOT EXISTS idx_market_sales_buyer_sold_at ON market_sales_history(buyer_account_id, sold_at);

CREATE TABLE IF NOT EXISTS market_mailbox (
    id                          TEXT PRIMARY KEY,
    account_id                  TEXT NOT NULL,
    kind                        TEXT NOT NULL,          -- proceeds | item_return | purchase_overflow | bid_refund | order_refund
    listing_id                  TEXT NOT NULL DEFAULT '',
    item_id                     TEXT NOT NULL DEFAULT '',
    item_name                   TEXT NOT NULL DEFAULT '',
    category                    TEXT NOT NULL DEFAULT 'other',
    quality                     INTEGER NOT NULL DEFAULT 0,
    quantity                    INTEGER NOT NULL DEFAULT 0,
    sob_amount                  INTEGER NOT NULL DEFAULT 0,
    note                        TEXT NOT NULL DEFAULT '',
    created_at                  INTEGER NOT NULL,
    claimed_at                  INTEGER,
    equip_slot                  TEXT NOT NULL DEFAULT '',
    rarity_tier                 INTEGER NOT NULL DEFAULT 0,
    required_level              INTEGER NOT NULL DEFAULT 0,
    meta_json                   TEXT NOT NULL DEFAULT '{}'
);

CREATE INDEX IF NOT EXISTS idx_market_mailbox_account_claimed ON market_mailbox(account_id, claimed_at);

CREATE TABLE IF NOT EXISTS market_merchant_progress (
    account_id                  TEXT PRIMARY KEY REFERENCES accounts(id) ON DELETE CASCADE,
    total_listings_created      INTEGER NOT NULL DEFAULT 0 CHECK (total_listings_created >= 0),
    total_purchases             INTEGER NOT NULL DEFAULT 0 CHECK (total_purchases >= 0),
    total_sales                 INTEGER NOT NULL DEFAULT 0 CHECK (total_sales >= 0),
    total_volume_sob            INTEGER NOT NULL DEFAULT 0 CHECK (total_volume_sob >= 0),
    total_deals_sniped          INTEGER NOT NULL DEFAULT 0 CHECK (total_deals_sniped >= 0),
    bonus_mission_xp            INTEGER NOT NULL DEFAULT 0 CHECK (bonus_mission_xp >= 0),
    streak_days                 INTEGER NOT NULL DEFAULT 0 CHECK (streak_days >= 0),
    last_trade_day_utc          TEXT NOT NULL DEFAULT '',
    daily_day_utc               TEXT NOT NULL DEFAULT '',
    daily_missions_json         TEXT NOT NULL DEFAULT '[]',
    unlocked_badges_json        TEXT NOT NULL DEFAULT '[]',
    updated_at                  INTEGER NOT NULL DEFAULT 0
);

CREATE TABLE IF NOT EXISTS market_merchant_counted_events (
    account_id                  TEXT NOT NULL REFERENCES accounts(id) ON DELETE CASCADE,
    event_kind                  TEXT NOT NULL CHECK (event_kind IN ('listing', 'purchase', 'sale', 'mission_claim')),
    event_id                    TEXT NOT NULL,
    created_at                  INTEGER NOT NULL,
    PRIMARY KEY (account_id, event_kind, event_id)
);

CREATE TABLE IF NOT EXISTS market_auctions (
    id                          TEXT PRIMARY KEY,
    seller_account_id           TEXT NOT NULL,
    seller_name                 TEXT NOT NULL,
    item_id                     TEXT NOT NULL,
    item_name                   TEXT NOT NULL,
    category                    TEXT NOT NULL,
    quantity                    INTEGER NOT NULL,
    starting_bid_sob            INTEGER NOT NULL,
    min_increment_sob           INTEGER NOT NULL DEFAULT 1,
    buyout_price_sob            INTEGER NOT NULL DEFAULT 0,
    current_bid_sob             INTEGER NOT NULL DEFAULT 0,
    current_bidder_account_id   TEXT NOT NULL DEFAULT '',
    current_bidder_name         TEXT NOT NULL DEFAULT '',
    bid_count                   INTEGER NOT NULL DEFAULT 0,
    equip_slot                  TEXT NOT NULL DEFAULT '',
    rarity_tier                 INTEGER NOT NULL DEFAULT 0,
    required_level              INTEGER NOT NULL DEFAULT 0,
    meta_json                   TEXT NOT NULL DEFAULT '{}',
    status                      TEXT NOT NULL CHECK (status IN ('active', 'settled', 'cancelled', 'expired')),
    ends_at                     INTEGER NOT NULL,
    created_at                  INTEGER NOT NULL,
    updated_at                  INTEGER NOT NULL
);

CREATE INDEX IF NOT EXISTS idx_market_auctions_status_cat_ends ON market_auctions(status, category, ends_at);
CREATE INDEX IF NOT EXISTS idx_market_auctions_seller_status ON market_auctions(seller_account_id, status);
CREATE INDEX IF NOT EXISTS idx_market_auctions_item_status ON market_auctions(item_id, status);
CREATE INDEX IF NOT EXISTS idx_market_auctions_status_ends ON market_auctions(status, ends_at);

CREATE TABLE IF NOT EXISTS market_auction_bids (
    id                          TEXT PRIMARY KEY,
    auction_id                  TEXT NOT NULL REFERENCES market_auctions(id) ON DELETE CASCADE,
    bidder_account_id           TEXT NOT NULL,
    bidder_name                 TEXT NOT NULL,
    amount_sob                  INTEGER NOT NULL,
    created_at                  INTEGER NOT NULL,
    refunded_at                 INTEGER
);

CREATE INDEX IF NOT EXISTS idx_market_auction_bids_auction_created ON market_auction_bids(auction_id, created_at);
CREATE INDEX IF NOT EXISTS idx_market_auction_bids_bidder_created ON market_auction_bids(bidder_account_id, created_at);

CREATE TABLE IF NOT EXISTS market_buy_orders (
    id                          TEXT PRIMARY KEY,
    buyer_account_id            TEXT NOT NULL,
    buyer_name                  TEXT NOT NULL,
    item_id                     TEXT NOT NULL,
    item_name                   TEXT NOT NULL,
    category                    TEXT NOT NULL,
    quantity                    INTEGER NOT NULL,
    remaining_qty               INTEGER NOT NULL,
    unit_offer_sob              INTEGER NOT NULL,
    equip_slot                  TEXT NOT NULL DEFAULT '',
    rarity_tier                 INTEGER NOT NULL DEFAULT 0,
    required_level              INTEGER NOT NULL DEFAULT 0,
    status                      TEXT NOT NULL CHECK (status IN ('active', 'fulfilled', 'cancelled', 'expired')),
    expires_at                  INTEGER NOT NULL,
    created_at                  INTEGER NOT NULL,
    updated_at                  INTEGER NOT NULL
);

CREATE INDEX IF NOT EXISTS idx_market_buy_orders_status_cat_price ON market_buy_orders(status, category, unit_offer_sob);
CREATE INDEX IF NOT EXISTS idx_market_buy_orders_buyer_status ON market_buy_orders(buyer_account_id, status);
CREATE INDEX IF NOT EXISTS idx_market_buy_orders_item_status ON market_buy_orders(item_id, status);
CREATE INDEX IF NOT EXISTS idx_market_buy_orders_status_expires ON market_buy_orders(status, expires_at);

CREATE TABLE IF NOT EXISTS market_wishlist (
    account_id                  TEXT NOT NULL REFERENCES accounts(id) ON DELETE CASCADE,
    item_id                     TEXT NOT NULL,
    item_name                   TEXT NOT NULL,
    target_max_price_sob        INTEGER NOT NULL DEFAULT 0,
    created_at                  INTEGER NOT NULL,
    PRIMARY KEY (account_id, item_id)
);

CREATE INDEX IF NOT EXISTS idx_market_wishlist_item ON market_wishlist(item_id);

CREATE TABLE IF NOT EXISTS market_notifications (
    id                          INTEGER PRIMARY KEY AUTOINCREMENT,
    account_id                  TEXT NOT NULL REFERENCES accounts(id) ON DELETE CASCADE,
    kind                        TEXT NOT NULL,
    payload_json                TEXT NOT NULL,
    read_at                     INTEGER,
    created_at                  INTEGER NOT NULL
);

CREATE INDEX IF NOT EXISTS idx_market_notifications_account_id ON market_notifications(account_id, id);
CREATE INDEX IF NOT EXISTS idx_market_notifications_account_read ON market_notifications(account_id, read_at);
