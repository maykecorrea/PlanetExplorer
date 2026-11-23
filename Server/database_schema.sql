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
    last_login_utc              TIMESTAMP NOT NULL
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
    account_id                  VARCHAR(64) UNIQUE NOT NULL REFERENCES accounts(account_id),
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
