-- =============================================================================
-- PLANET DISCOVER: CRÔNICAS DE ANU — SCHEMA COMPLETO DO BANCO DE DADOS OFICIAL
-- Criptografia: AES-256-GCM / AES-256-CBC + HMAC-SHA256 + PBKDF2/scrypt
-- Regra de Save: EXCLUSIVO EM DISCOS DE CHECKPOINT (Checkpoint-Only Save & Respawn)
-- =============================================================================

CREATE TABLE IF NOT EXISTS accounts (
    account_id                   VARCHAR(64) PRIMARY KEY,
    username                    VARCHAR(64) UNIQUE NOT NULL,
    display_name                VARCHAR(64) NOT NULL,
    password_salt_hex           VARCHAR(128) NOT NULL,
    password_hash_hex           VARCHAR(256) NOT NULL,
    encrypted_activation_key    TEXT NOT NULL,          -- AES-256-GCM + HMAC-SHA256
    activation_key_fingerprint  VARCHAR(128) UNIQUE NOT NULL,
    protagonist_choice          VARCHAR(32) DEFAULT 'PRINCE_OF_ANU',
    preferred_language          VARCHAR(16) DEFAULT 'BR',
    is_activated                BOOLEAN DEFAULT TRUE,
    is_banned_for_hacking       BOOLEAN DEFAULT FALSE,
    tamper_strikes              INTEGER DEFAULT 0,
    last_packet_sequence        BIGINT DEFAULT 0,
    created_at_utc              TIMESTAMP NOT NULL,
    last_login_utc              TIMESTAMP NOT NULL,
    is_premium                  BOOLEAN NOT NULL DEFAULT FALSE,  -- Premium: engaste/fusão de gemas pelo menu em qualquer lugar
    premium_until               TIMESTAMP                        -- NULL = sem validade; vencido = volta a só no Anão
);

CREATE TABLE IF NOT EXISTS activation_keys_vault (
    key_fingerprint_hash        VARCHAR(128) PRIMARY KEY,
    encrypted_key_envelope      TEXT NOT NULL,          -- AES-256-GCM + HMAC-SHA256
    edition_code                VARCHAR(16) NOT NULL,   -- SOVR, DEIT, TEST
    serial_number               INTEGER NOT NULL,
    bound_account_id            VARCHAR(64) REFERENCES accounts(account_id),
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
    account_id                  VARCHAR(64) PRIMARY KEY REFERENCES accounts(account_id),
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
    account_id                  VARCHAR(64) PRIMARY KEY REFERENCES accounts(account_id),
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
    account_id                  VARCHAR(64) PRIMARY KEY REFERENCES accounts(account_id),
    active_cosmic_layer         INTEGER NOT NULL DEFAULT 1 CHECK (active_cosmic_layer BETWEEN 1 AND 4),
    ship_pos_x                  REAL NOT NULL DEFAULT 0,
    ship_pos_y                  REAL NOT NULL DEFAULT 0,
    ship_pos_z                  REAL NOT NULL DEFAULT 0,
    visited_planets_json        TEXT NOT NULL,          -- 11 Planetas 3D visitados
    completed_quests_2_json     TEXT NOT NULL,          -- Quests Secundárias concluídas
    hidden_missions_json        TEXT NOT NULL,          -- Missões Escondidas descobertas/concluídas
    unlocked_legendaries_json   TEXT NOT NULL,          -- 9 Heróis Lendários desbloqueados após missão planetária
    defeated_enemy_fleets_json  TEXT NOT NULL,          -- Frotas de Naves Inimigas 3D derrotadas
    updated_at_utc              TIMESTAMP NOT NULL
);

CREATE TABLE IF NOT EXISTS story_and_planetary_base (
    account_id                  VARCHAR(64) PRIMARY KEY REFERENCES accounts(account_id),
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


