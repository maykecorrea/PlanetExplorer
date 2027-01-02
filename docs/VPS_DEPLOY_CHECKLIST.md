# Planet Discover — VPS Deploy Checklist

Operational runbook for deploying the Planet Discover authoritative Node.js backend (`Server/`) behind Nginx (`167-172-205-195.sslip.io`, upstream `127.0.0.1:4180`, PM2 process `planet-discover-api`, SQLite DB `/opt/planet-discover/server/data/accounts.sqlite`), covering Tasks 1–5 (including Global Market SSE `/api/market/stream`, real-time PvP WebSocket `/ws/pvp`, and the optional ElevenLabs voice dubbing CLI).

**Security note:** This document lists **environment variable names only**. Never commit API keys, peppers, tokens, passwords, or `Server/.env` files to Git.

---

## 1. Runtime Prerequisites

| Requirement | Verified Spec / Source | Notes |
| :--- | :--- | :--- |
| Node.js | `>=20` (`Server/package.json` `engines.node`) | ESM (`"type": "module"`). Verified with Node 22 (`node --test Server/tests/*.test.mjs`, `26` test files / **`200`** tests total, incl. `game_database_pepper.test.mjs` and `planet_conquest_loot.test.mjs`). |
| npm dependencies | Strictly 2 production deps: `argon2` (`^0.45.2`) and `better-sqlite3` (`^12.11.1`) | Both are native addons listed in `allowScripts` (`Server/package.json`). No `devDependencies`. |
| Build toolchain (if prebuilds unavailable) | `python3`, `make`, `g++` | Required only if `npm ci --omit=dev` needs to compile `argon2` or `better-sqlite3` from source on the VPS OS/arch. |
| SSE / WebSocket dependencies | **Zero extra npm packages** | `/api/market/stream` (SSE) uses Node `http` response streaming (`Server/global_market.mjs`). `/ws/pvp` (RFC 6455 WebSocket) uses pure Node `node:crypto` + raw HTTP `upgrade` (`Server/pvp_websocket.mjs`). |
| Process manager | `pm2` | Process name referenced in `Server/deploy/nginx-planet-discover-api.conf`: `planet-discover-api`. `Server/server.mjs` detects PM2 via `process.env.pm_id !== undefined`. |
| Reverse proxy & TLS | `nginx` + Let's Encrypt (`certbot`) | Certs at `/etc/letsencrypt/live/167-172-205-195.sslip.io/{fullchain,privkey}.pem`; ACME webroot `/var/www/certbot-pd`. |
| OS utilities for backup & rotation | `sqlite3` CLI, `gzip`, `ionice` (`util-linux`), `find`, `cron`, `logrotate` | Required by `Server/scripts/pd-db-backup.sh`, `Server/deploy/cron-pd-db-backup`, and `Server/deploy/logrotate-pd-db-backup`. |
| Optional smoke-test tools | `curl` (HTTP/1.1 + `--http1.1`), `node` / `openssl` | For health, REST, SSE stream, and WebSocket `Upgrade` handshake checks (Section 8). |

Install production dependencies on the VPS (never copy `node_modules/` across platforms):

```bash
cd /opt/planet-discover/server
npm ci --omit=dev
```

---

## 2. Complete File Inventory

Deploy the contents of `Server/` to `/opt/planet-discover/server/` (excluding `node_modules/`, local `.env`, and runtime `data/` files).

### 2.1 Core Runtime Modules (`Server/*.mjs` — 19 files)

| File | Responsibility |
| :--- | :--- |
| `Server/server.mjs` | HTTP entrypoint (`:4180`), mounts all route handlers, `/api/health`, `/api/client/version`, legacy auth/checkpoint/codex/gems/base/PvP/cloud/voice routes, and attaches `/ws/pvp`. |
| `Server/account_store.mjs` | SQLite WAL opener (`openAccountDatabase`), `argon2` auth, sessions, saves, `password_resets`, `checkpoint_history`, `migrateAccountsSchema`, rate limiter, CORS headers (`Access-Control-Allow-Headers` includes `Content-Type, Authorization, Last-Event-ID, Idempotency-Key, X-Internal-Key`). |
| `Server/aether_codex.mjs` | Codex REST data (25 status effects, 23 Arcana classes, 9 legendaries). |
| `Server/elevenlabs_voice.mjs` | ElevenLabs TTS wrapper and 14 `CHARACTER_VOICE_PROFILES`; reads `Server/.env` lazily via `loadDotEnv()`. |
| `Server/faction_conflict.mjs` | Faction seasons, sectors, influence, player factions, contributions, and clan wars (`/api/factions/*`, `/api/clans/*`). |
| `Server/game_database.mjs` | Encrypted game DB vault (`AES-256-GCM` + `HMAC`), official activation keys, checkpoint discs. Includes `NODE_ENV=production` startup guard (`resolveMasterPepper()`): throws refusing boot if `ANU_DB_MASTER_PEPPER` is unset/empty/whitespace. |
| `Server/gem_sockets.mjs` | Server-side gem socket rules mirror using `Server/catalog/gem_socket_catalog.json` + Premium venue validation (`PD_GEM_VALIDATION`). |
| `Server/global_market.mjs` | Global Market store & HTTP handler (`/api/market/*`): listings, auctions, buy orders, wishlist, notifications, mailbox, merchant progress, and SSE `/api/market/stream`. |
| `Server/planet_conquest.mjs` | Planetary conquest colonies, upgrade timers, idempotency (`Idempotency-Key`), tributes, battles (nonce validation + `planet_conquest_loot.mjs`), and sieges (`/api/conquest/*`). |
| `Server/planet_conquest_loot.mjs` | Pure JS deterministic conquest battle loot & rank module (`BigInt` FNV-1a + SplitMix64 PRNG mirroring `SquadConquestLootCatalog.cs` 1:1; zero `Math.random`, zero DB deps). |
| `Server/portal_store.mjs` | Web portal store, orders, titles, and account game profiles (`/api/store/*`, `/api/account/*`). |
| `Server/pvp_websocket.mjs` | Pure Node RFC 6455 WebSocket server attached on `upgrade` at `/ws/pvp` (heartbeat, room subscriptions, action dispatch, connection caps). |
| `Server/resend_email.mjs` | Password-recovery transactional email via Resend API; reads `Server/.env` lazily via `ensureServerDotEnvLoaded()`. |
| `Server/social_chat_clans.mjs` | Global online chat, trade chat, clans, invites, activity log, and online presence (`/api/chat/*`, `/api/clans/*`). |
| `Server/space_missions.mjs` | Space Acts I-X and deterministic UTC bounties (`/api/space/*`). |
| `Server/story_codex.mjs` | Authoritative story/quest/daily/cosmos/phase codex constants mirroring C# Core. |
| `Server/story_progression.mjs` | Story progress, anchor fates, quests, dailies, daily chests, cosmic acts, phases, crew scenes, habitats, and lore shrines. |
| `Server/terra_nova_base.mjs` | Server-side Terra Nova planetary base validation and simulation (`/api/base/{catalog,validate,simulate}`). |
| `Server/world_ground_drops.mjs` | Online authoritative ground drops, zone presence, and revisions (`/api/world/zones/*`). |

### 2.2 Catalogs (`Server/catalog/`)

| File | Responsibility |
| :--- | :--- |
| `Server/catalog/gem_socket_catalog.json` | Exported Unity gem socket catalog consumed by `Server/gem_sockets.mjs`. Keys: `version`, `generatedBy`, `maxSocketsPerItem`, `uniqueWeaponUnlockLevels`, `gems`, `items`, `destinySwordId`, `destinySocketBase`, `destinyCrystals`, `protectedItems`. |
| `Server/catalog/voice_lines_manifest.json` | Dubbing manifest (`schemaVersion: 1`, `defaultModelId: "eleven_multilingual_v2"`, `14` profiles, `28` lines, `7` languages: `br`, `pt`, `en`, `fr`, `al`, `ch`, `ar` -> `196` clips; `outputDirectory: "Game/Assets/Resources/Audio/Voices"`, `resourcesPrefix: "Audio/Voices/"`, `outputExtension: ".mp3"`). |

### 2.3 Download Portal (`Server/download_portal/`)

| File | Responsibility |
| :--- | :--- |
| `Server/download_portal/index.html` | Static download portal page (`Planets Discover — Download Oficial Desktop AAA (Portal · Windows · Linux)`). |
| `Server/download_portal/favicon.ico` | Portal favicon (ICO). |
| `Server/download_portal/favicon.png` | Portal favicon (PNG). |

### 2.4 Deploy Configs (`Server/deploy/`)

| File | Target Path on VPS |
| :--- | :--- |
| `Server/deploy/nginx-planet-discover-api.conf` | `/etc/nginx/sites-available/planet-discover-api` (symlinked to `sites-enabled/`). |
| `Server/deploy/cron-pd-db-backup` | `/etc/cron.d/pd-db-backup` |
| `Server/deploy/logrotate-pd-db-backup` | `/etc/logrotate.d/pd-db-backup` |

### 2.5 Operational Scripts (`Server/scripts/`)

| File | Target / Usage |
| :--- | :--- |
| `Server/scripts/deploy-smoke-test.sh` | Executable post-deploy smoke test (landed in PR `#91`): checks public Market/PvP endpoints (`200 ok:true`), unauthenticated `401` guards on `/api/market/my`, `/api/market/stream`, and `WS /ws/pvp`, and optional authenticated SSE `text/event-stream` headers via `BEARER_TOKEN`. |
| `Server/scripts/pd-db-backup.sh` | Install at `/usr/local/bin/pd-db-backup.sh` (`chmod 750`). Online SQLite backup + `PRAGMA integrity_check` + `gzip -9` + retention cleanup. |
| `Server/scripts/generate_voice_dubbing.mjs` | Optional CLI validator/generator for `voice_lines_manifest.json` via ElevenLabs API. Safe default: `--dry-run`. |
| `Server/scripts/grant_qa_account.mjs` | Manual QA sandbox grant script targeting `/opt/planet-discover/server/data/accounts.sqlite` (creates timestamped backup before writing). |
| `Server/scripts/qa_catalog_manifest.json` | Catalog manifest consumed by `grant_qa_account.mjs`. |

### 2.6 Package, Reference Schema, Migrations & Tests

- `Server/package.json`, `Server/package-lock.json`, `Server/.gitignore`, `Server/.env.example` (name-only template; `server.mjs` does **not** auto-load `.env` — inject runtime env vars via PM2/systemd)
- `Server/database_schema.sql` (full reference schema, including `10` `market_*` tables and `21` `idx_market_*` indexes)
- `Server/migrations/*.sql` (`4` files):
  - `Server/migrations/20261215_gem_workbench_premium.sql`
  - `Server/migrations/20261225_campaign_and_open_world_habitats.sql`
  - `Server/migrations/20261228_story_integrity_and_cascades.sql`
  - `Server/migrations/20270101_conquest_timers_and_idempotency.sql`
- `Server/tests/*.test.mjs` (`26` test files / `200` tests, incl. `game_database_pepper.test.mjs` and `planet_conquest_loot.test.mjs`; optional on VPS; run in CI/dev before deploy)

### 2.7 Runtime Data Directory (Do Not Overwrite)

Preserve `/opt/planet-discover/server/data/` during deploys:
- `accounts.sqlite` (plus `-wal` and `-shm` files while running in WAL mode)
- `db.json` (PvP profiles and legacy cloud saves)
- `encrypted_game_db.vault` (encrypted vault persisted atomically by `server.mjs`)

---

## 3. Environment Variables (Names Only)

> **Template:** See `Server/.env.example` (added in Batch A; zero real secrets) for the complete reference of environment variable names, defaults, and required-vs-optional flags.
>
> **CRITICAL `.env` CAVEAT:** `Server/server.mjs` does **NOT** load `Server/.env` (there is no `dotenv` dependency). **ONLY** these three files read `Server/.env`, and only lazily when invoked:
> 1. `Server/elevenlabs_voice.mjs` (`loadDotEnv()`)
> 2. `Server/resend_email.mjs` (`ensureServerDotEnvLoaded()`)
> 3. `Server/scripts/generate_voice_dubbing.mjs` (calls `getApiKey()` from `elevenlabs_voice.mjs`)
>
> All core runtime variables (`NODE_ENV`, `PORT`, `HOST`, `PD_ACCOUNTS_DB_PATH`, `PD_TRUST_PROXY`, `PD_ENABLE_DEV_ROUTES`, `PD_GEM_VALIDATION`, `PD_ALLOW_LEGACY_NO_NONCE`, `PD_INTERNAL_API_KEY`, `ANU_DB_MASTER_PEPPER`) **MUST be injected into the process environment via `pm2` (`ecosystem.config.cjs` / `--update-env`) or `systemd` (`EnvironmentFile=` / `Environment=`).** Putting them only in `Server/.env` will have NO effect on `server.mjs`.

### 3.1 Backend Server Variables

| Name | Default | Required in Prod | Read By | Purpose |
| :--- | :--- | :--- | :--- | :--- |
| `NODE_ENV` | Unset (dev/test behavior) | **Recommended (`production`)** | `Server/game_database.mjs` | When set to `production`, enforces the strict `ANU_DB_MASTER_PEPPER` startup guard below (refusing boot with the development fallback pepper). |
| `PORT` | `4180` | No | `Server/server.mjs` | HTTP + WS listen port (must match Nginx upstream `127.0.0.1:4180`). |
| `HOST` | `0.0.0.0` | No (recommend `127.0.0.1` if firewall permits) | `Server/server.mjs` | Bind interface. Use `127.0.0.1` when Nginx is local and direct `:4180` exposure is unwanted. |
| `PD_ACCOUNTS_DB_PATH` | `Server/data/accounts.sqlite` | Recommended | `Server/server.mjs` | Path to the shared SQLite WAL database (`/opt/planet-discover/server/data/accounts.sqlite` on VPS). |
| `PD_TRUST_PROXY` | Unset (disabled) | Conditional | `Server/server.mjs` | Set to `1` to trust `X-Forwarded-For` from non-loopback proxies. Note: loopback Nginx `X-Real-IP` is always read. |
| `PD_ENABLE_DEV_ROUTES` | Unset (disabled) | **MUST be unset / not `1`** | `Server/server.mjs`, `Server/pvp_websocket.mjs`, `Server/planet_conquest.mjs` | When `1`: exposes `/api/auth/sample-keys`, bypasses `authorizeLegacyRoute` auth (incl. `devOnly` routes), allows unauthenticated `/ws/pvp` upgrades, and authorizes `POST /api/conquest/trigger-siege`. Never enable on public VPS. |
| `PD_GEM_VALIDATION` | `enforce` | No | `Server/gem_sockets.mjs` | Gem socket manifest mode: `enforce` (reject invalid / non-Premium menu edits), `report` (warn only), or `off`. |
| `PD_ALLOW_LEGACY_NO_NONCE` | Unset (nonce required) | **Leave unset** | `Server/planet_conquest.mjs` | When `1`, relaxes battle nonce requirement for legacy clients. Keep unset in production. |
| `PD_INTERNAL_API_KEY` | Empty | Conditional | `Server/planet_conquest.mjs` | Shared secret checked via `X-Internal-Key` header on `POST /api/conquest/trigger-siege` (legacy fallback names also checked: `PD_INTERNAL_KEY`, `INTERNAL_API_KEY`). |
| `ANU_DB_MASTER_PEPPER` | Dev fallback when `NODE_ENV !== 'production'`; **throws on boot** if unset/empty/whitespace in `production` | **Yes (enforced when `NODE_ENV=production`)** | `Server/game_database.mjs` (`resolveMasterPepper()`) | Master pepper for the encrypted vault. When `NODE_ENV=production`, startup throws an `Error` refusing insecure boot unless set to a non-empty secret via `pm2`/`systemd` (covered by `Server/tests/game_database_pepper.test.mjs`). |
| `ELEVENLABS_API_KEY` | Empty | Optional | `Server/elevenlabs_voice.mjs`, `Server/scripts/generate_voice_dubbing.mjs` | Needed only for live `/api/voice/*` synthesis and live dubbing generation. May be stored in `Server/.env` (mode `600`) or injected via `pm2`/`systemd`. |
| `ELEVENLABS_DEFAULT_MODEL` | `eleven_multilingual_v2` | No | `Server/elevenlabs_voice.mjs`, `Server/scripts/generate_voice_dubbing.mjs` | Default ElevenLabs TTS model ID override. |
| `RESEND_API_KEY` | Empty | Optional (for password reset emails) | `Server/resend_email.mjs` | Resend API key for transactional password recovery emails. May be stored in `Server/.env` (mode `600`) or injected via `pm2`/`systemd`. |
| `RESEND_FROM_EMAIL` | `Planet Discover <onboarding@resend.dev>` | Optional (use verified domain in prod) | `Server/resend_email.mjs` | Sender address for Resend password-recovery emails. |
| `pm_id` | Set by PM2 | Auto | `Server/server.mjs` | Runtime flag used to detect PM2 launch. Do not set manually. |

### 3.2 Backup Script Variables (`Server/scripts/pd-db-backup.sh`)

| Name | Default | Required | Purpose |
| :--- | :--- | :--- | :--- |
| `PD_DB` | `/opt/planet-discover/server/data/accounts.sqlite` | No | Source SQLite file path for online `.backup`. |
| `PD_BACKUP_DIR` | `/root/backups/pd-db` | No | Destination directory for gzipped `.sqlite.gz` backups. |
| `PD_KEEP_DAYS` | `14` | No | Retention window in days (`-mtime +"$((KEEP_DAYS - 1))"`). |

---

## 4. SQLite Schema & Migrations

`openAccountDatabase()` (`Server/account_store.mjs`) opens SQLite with:
- `journal_mode = WAL`
- `synchronous = NORMAL`
- `foreign_keys = ON`
- `busy_timeout = 3000`
- Directory mode `0700` and DB file mode `0600`

### 4.1 Auto-Applied Idempotent Schemas on Boot

Every store module creates/migrates its own schema automatically during `startStandalone()` (`Server/server.mjs`):

| Module | Function | Tables / Views / Evolution Auto-Applied |
| :--- | :--- | :--- |
| `Server/account_store.mjs` | `openAccountDatabase` + `migrateAccountsSchema` | Tables: `accounts`, `sessions`, `saves`, `password_resets`, `checkpoint_history`. Additive `ALTER TABLE` columns if missing: `email`, `steam_id`, `is_premium`, `premium_until` (`accounts`); `campaign_id`, `hero_name`, `hero_level`, `location_label`, `scene_name`, `slot_kind`, `content_sha256`, `client_saved_at` (`saves`). Indexes: `idx_sessions_account`, `idx_sessions_expires`, `idx_saves_account_campaign`, `idx_accounts_email`, `idx_accounts_steam_id`, `idx_pwreset_account`, `idx_pwreset_email`, `idx_cp_history_acc_camp`. |
| `Server/portal_store.mjs` | `ensurePortalStoreSchema` | `portal_store_orders`, `account_portal_titles`, `account_game_profiles`. |
| `Server/social_chat_clans.mjs` | `ensureSocialSchema` | `clans`, `clan_members`, `clan_join_requests`, `clan_invites`, `clan_activity_log`, `chat_messages`, `online_presence`. |
| `Server/faction_conflict.mjs` | `ensureFactionConflictSchema` | `faction_seasons`, `faction_sectors`, `faction_sector_influence`, `player_factions`, `faction_contributions`, `clan_wars` (+ ensures `clan_activity_log`). |
| `Server/world_ground_drops.mjs` | `ensureGroundDropsSchema` | `world_ground_drops`, `world_zone_presence`, `world_zone_revisions`. |
| `Server/story_progression.mjs` | `ensureStoryProgressionSchema` | `account_story_progress`, `account_anchor_fates`, `account_quest_progress`, `account_daily_missions`, `account_daily_chest_claims`, `account_cosmic_acts`, `account_phase_progress`, `account_crew_scenes`, `account_habitat_discoveries`, `account_lore_shrines`, plus view `v_unified_cosmic_acts`. |
| `Server/space_missions.mjs` | `ensureSpaceMissionsSchema` | `player_cosmic_acts`, `player_space_bounties`, `player_space_bounty_quotes`. |
| `Server/planet_conquest.mjs` | `ensurePlanetConquestSchema` | `player_planet_conquests` (incl. `CHECK` constraints and additive `ALTER TABLE` columns `upgrading_target_level`, `upgrade_started_at_ms`, `upgrade_completes_at_ms`), `conquest_battle_sessions`, `conquest_defeat_cooldowns`, `conquest_wallet_ledger`, `conquest_idempotency_keys`. Indexes: `idx_planet_conquests_acc_stage`, `idx_planet_conquests_siege_exp`, `idx_conquest_battle_sessions_acc`, `idx_conquest_battle_sessions_exp`, `idx_conquest_idempotency_created`. |
| `Server/global_market.mjs` | `ensureGlobalMarketSchema` | **10 `market_*` tables** and **21 `idx_market_*` indexes** (listed below). Also adds equipment columns (`equip_slot`, `rarity_tier`, `required_level`, `meta_json`) to `market_listings`, `market_sales_history`, and `market_mailbox` if missing, and drops 7 legacy indexes (`idx_market_listings_browse`, `idx_market_listings_seller`, `idx_market_listings_item`, `idx_market_sales_item`, `idx_market_sales_seller`, `idx_market_sales_buyer`, `idx_market_mailbox_account`). |

**Exact 10 `market_*` tables (Task 3, `Server/global_market.mjs`):**
1. `market_listings`
2. `market_sales_history`
3. `market_mailbox`
4. `market_merchant_progress`
5. `market_merchant_counted_events`
6. `market_auctions`
7. `market_auction_bids`
8. `market_buy_orders`
9. `market_wishlist`
10. `market_notifications`

**Exact 21 `idx_market_*` indexes (Task 3, `Server/global_market.mjs`):**
1. `idx_market_listings_status_cat_price`
2. `idx_market_listings_browse_slot`
3. `idx_market_listings_seller_status`
4. `idx_market_listings_item_status`
5. `idx_market_sales_item_sold_at`
6. `idx_market_sales_seller_sold_at`
7. `idx_market_sales_buyer_sold_at`
8. `idx_market_mailbox_account_claimed`
9. `idx_market_auctions_status_cat_ends`
10. `idx_market_auctions_seller_status`
11. `idx_market_auctions_item_status`
12. `idx_market_auctions_status_ends`
13. `idx_market_auction_bids_auction_created`
14. `idx_market_auction_bids_bidder_created`
15. `idx_market_buy_orders_status_cat_price`
16. `idx_market_buy_orders_buyer_status`
17. `idx_market_buy_orders_item_status`
18. `idx_market_buy_orders_status_expires`
19. `idx_market_wishlist_item`
20. `idx_market_notifications_account_id`
21. `idx_market_notifications_account_read`

Note: No SQL migration needs to be run manually for Task 3 (`global_market.mjs`) or Task 4 (`pvp_websocket.mjs` uses in-memory rooms over `state.matches` + existing `accounts`/`sessions`).

### 4.2 Manual / Legacy SQL Files (`Server/migrations/*.sql` — 4 files)

| File | Idempotent? | Status vs Boot Code | Action |
| :--- | :--- | :--- | :--- |
| `Server/migrations/20261215_gem_workbench_premium.sql` | **No** (`ALTER TABLE ADD COLUMN` fails if columns exist) | `is_premium` and `premium_until` are already auto-applied by `migrateAccountsSchema()`. `idx_accounts_premium` exists only in this SQL file. | Audit reference only. Do **not** run blindly on an existing DB; check `PRAGMA table_info(accounts);` first. |
| `Server/migrations/20261225_campaign_and_open_world_habitats.sql` | **Yes** (`CREATE TABLE/VIEW IF NOT EXISTS`) | All 14 tables and `v_unified_cosmic_acts` are already auto-applied by `story_progression.mjs`, `planet_conquest.mjs`, and `space_missions.mjs`. | Safe to run for audit/manual verification; redundant after normal boot. |
| `Server/migrations/20261228_story_integrity_and_cascades.sql` | **Yes** (`IF NOT EXISTS`) | Adds **migration-only** extras not created on boot: 8 indexes (`idx_anchor_fates_acc_survived`, `idx_quest_progress_acc_kind_status`, `idx_daily_missions_acc_day`, `idx_cosmic_acts_acc_num`, `idx_planet_conquests_acc_stage`, `idx_space_bounties_acc_status`, `idx_habitat_disc_acc_planet`, `idx_lore_shrines_acc_planet`) and defensive trigger `trg_accounts_cascade_campaign_data` (`AFTER DELETE ON accounts`) for legacy DBs created before explicit FKs. | **Optional manual apply** after backup on legacy production DBs if you want the trigger and 8 indexes: `sqlite3 /opt/planet-discover/server/data/accounts.sqlite < Server/migrations/20261228_story_integrity_and_cascades.sql`. (If applying both, run `20270101` after `20261228` so the updated trigger is kept.) |
| `Server/migrations/20270101_conquest_timers_and_idempotency.sql` | **Yes** (`IF NOT EXISTS` + `DROP/CREATE TRIGGER`) | All 5 conquest tables (incl. `conquest_idempotency_keys` and wallet `CHECK >= 0`), indexes (`idx_planet_conquests_acc_stage`, `idx_planet_conquests_siege_exp`, `idx_conquest_battle_sessions_*`, `idx_conquest_idempotency_created`), and the 3 PR `#99` upgrade-timer columns (`upgrading_target_level`, `upgrade_started_at_ms`, `upgrade_completes_at_ms` via `PRAGMA table_info` + additive `ALTER TABLE`) are auto-applied by `ensurePlanetConquestSchema()`. Updates `trg_accounts_cascade_campaign_data` to also clear the 4 auxiliary conquest tables (`conquest_battle_sessions`, `conquest_defeat_cooldowns`, `conquest_wallet_ledger`, `conquest_idempotency_keys`). | **Optional manual apply** after backup on legacy DBs without explicit FKs if you want the updated cascade trigger: `sqlite3 /opt/planet-discover/server/data/accounts.sqlite < Server/migrations/20270101_conquest_timers_and_idempotency.sql`. (Note: SQLite lacks `ALTER TABLE ... ADD COLUMN IF NOT EXISTS`; pre-PR `#99` DBs rely on boot-time `ensurePlanetConquestSchema()` for those 3 columns.) |

Post-deploy SQLite check (counts must show `10` tables and `21` indexes):

```bash
sqlite3 /opt/planet-discover/server/data/accounts.sqlite \
  "SELECT count(*) AS market_tables FROM sqlite_master WHERE type='table' AND name LIKE 'market_%';" \
  "SELECT count(*) AS market_indexes FROM sqlite_master WHERE type='index' AND name LIKE 'idx_market_%';"
```

---

## 5. Nginx Config for Tasks 3 & 4

As of PR `#91`, `Server/deploy/nginx-planet-discover-api.conf` **already includes** both `location` blocks below above `location /`. Sync that file to `/etc/nginx/sites-available/planet-discover-api` on the VPS so:
- **Task 3 SSE (`/api/market/stream`)** disables buffering and compression (`proxy_buffering off;`, `gzip off;`) and stays open (`proxy_read_timeout 3600s;`).
- **Task 4 WebSocket (`/ws/pvp`)** passes RFC 6455 `Upgrade` / `Connection "upgrade"` headers with `proxy_buffering off;` and `proxy_read_timeout 3600s;` / `proxy_send_timeout 3600s;`.

### 5.1 Live `location` Blocks (Synced with `Server/deploy/nginx-planet-discover-api.conf`)

Both blocks live inside `server { listen 443 ssl http2; ... }` **above** `location /`:

```nginx
    location = /api/market/stream {
        proxy_pass http://planet_discover_api_upstream;
        proxy_http_version 1.1;
        proxy_set_header Connection "";
        proxy_buffering off;
        proxy_cache off;
        gzip off;
        proxy_connect_timeout 5s;
        proxy_read_timeout 3600s;
        proxy_send_timeout 3600s;
        proxy_hide_header X-Accel-Buffering;
        add_header X-Accel-Buffering no;
        proxy_set_header Host $host;
        proxy_set_header X-Real-IP $remote_addr;
        proxy_set_header X-Forwarded-For $remote_addr;
        proxy_set_header X-Forwarded-Proto https;
    }

    location = /ws/pvp {
        proxy_pass http://planet_discover_api_upstream;
        proxy_http_version 1.1;
        proxy_set_header Upgrade $http_upgrade;
        proxy_set_header Connection "upgrade";
        proxy_buffering off;
        proxy_connect_timeout 5s;
        proxy_read_timeout 3600s;
        proxy_send_timeout 3600s;
        proxy_set_header Host $host;
        proxy_set_header X-Real-IP $remote_addr;
        proxy_set_header X-Forwarded-For $remote_addr;
        proxy_set_header X-Forwarded-Proto https;
    }
```

Notes:
- `Server/global_market.mjs` already sends `Content-Type: text/event-stream; charset=utf-8`, `Cache-Control: no-cache`, `Connection: keep-alive`, and `X-Accel-Buffering: no`, with `: keepalive\n\n` every `20_000 ms` (`20s`), ring buffer size `100`, and `3` max concurrent streams per account (`429 too_many_streams`). `gzip off;` prevents Nginx from buffering compressed chunks, and `proxy_hide_header X-Accel-Buffering;` avoids emitting a duplicate header alongside `add_header X-Accel-Buffering no;`.
- `Server/pvp_websocket.mjs` sends WebSocket `PING` frames every `25000 ms` (`25s`), comfortably under `proxy_read_timeout 3600s;`, with max payload `16384` bytes (`16 KiB`), max `4` concurrent connections per key (`acct:<id>` or `ip:<ip>`), and max `8` match subscriptions per socket.
- Keep `http2` enabled for REST if desired, and ensure WebSocket clients negotiate HTTP/1.1 ALPN (standard `wss://` clients and `curl --http1.1` do).
- Validate and reload Nginx without dropping connections:

```bash
sudo nginx -t && sudo systemctl reload nginx
```

---

## 6. Pre-Deploy Backup, Deploy / Restart (`pm2`), Cron & Logrotate Verification

### 6.1 Pre-Deploy Backup

Run the installed backup script **before** pulling new code or restarting PM2:

```bash
sudo /usr/local/bin/pd-db-backup.sh
ls -lh /root/backups/pd-db/accounts-*.sqlite.gz | tail -n 5
tail -n 10 /var/log/pd-db-backup.log
```

Expected output line from `pd-db-backup.sh`: `<UTC-ISO> ok accounts-<YYYYMMDD-HHMMSS>.sqlite.gz <N>KB` (after passing `PRAGMA integrity_check;`).

Also snapshot the current `Server/` code and Nginx config so rollback is instant:

```bash
TS=$(date -u +%Y%m%d-%H%M%S)
sudo cp -a /opt/planet-discover/server "/root/backups/pd-server-code-$TS"
sudo cp -a /etc/nginx/sites-available/planet-discover-api "/root/backups/nginx-pd-api-$TS.conf"
```

### 6.2 Deploy & Restart (`pm2`)

1. Sync/update repository files into `/opt/planet-discover/server/` (preserving `data/` and `.env` with mode `600`).
2. Install dependencies if `package.json` / `package-lock.json` changed:
   ```bash
   cd /opt/planet-discover/server && npm ci --omit=dev
   ```
3. Ensure PM2 env vars (Section 3.1) are configured (`ecosystem.config.cjs` or existing PM2 env): verify `PD_ENABLE_DEV_ROUTES` is **unset**, and when running with `NODE_ENV=production`, ensure `ANU_DB_MASTER_PEPPER` is set to a non-empty secret (otherwise `Server/game_database.mjs` throws on boot).
4. Restart the process and save the PM2 process list:
   ```bash
   pm2 restart planet-discover-api --update-env
   pm2 save
   pm2 logs planet-discover-api --lines 40 --nostream
   ```
   Confirm startup log shows:
   `Planet Discover PvP, Loja & Dashboard Portal, Chat Global, Clãs, Conflito de Facções, Codex, Voice & Cloud Server ativo em http://<HOST>:<PORT>`
5. Sync `Server/deploy/nginx-planet-discover-api.conf` (Section 5) to `/etc/nginx/sites-available/planet-discover-api` and reload:
   ```bash
   sudo nginx -t && sudo systemctl reload nginx
   ```

### 6.3 Cron & Logrotate Verification

Confirm the repo deploy files are installed with exact expected contents and permissions:

```bash
# Backup script
ls -la /usr/local/bin/pd-db-backup.sh
# Cron (runs daily at 06:17 UTC = 03:17 BRT)
cat /etc/cron.d/pd-db-backup
# Expected:
#   17 6 * * * root /usr/local/bin/pd-db-backup.sh >> /var/log/pd-db-backup.log 2>&1

# Logrotate (monthly, rotate 3, compress, missingok, notifempty)
cat /etc/logrotate.d/pd-db-backup
sudo logrotate -d /etc/logrotate.d/pd-db-backup
```

If installing or updating them from the repo:

```bash
sudo install -m 0750 Server/scripts/pd-db-backup.sh /usr/local/bin/pd-db-backup.sh
sudo install -m 0644 Server/deploy/cron-pd-db-backup /etc/cron.d/pd-db-backup
sudo install -m 0644 Server/deploy/logrotate-pd-db-backup /etc/logrotate.d/pd-db-backup
sudo systemctl status cron --no-pager
```

---

## 7. Optional Post-Deploy Dubbing CLI Step

Run this only when generating production MP3 voice clips into `Game/Assets/Resources/Audio/Voices/` (manifest: `Server/catalog/voice_lines_manifest.json` — `14` profiles, `28` lines, `7` languages: `br`, `pt`, `en`, `fr`, `al`, `ch`, `ar`, `196` clips total).

1. **Always run dry-run first** (no API key needed, no API calls, no files written):
   ```bash
   node Server/scripts/generate_voice_dubbing.mjs --dry-run
   ```
   Expected summary (before any clips are generated):
   `[voice-dubbing] Dry-run complete: existing=0, missing=196, wouldGenerate=196, failed=0.`

2. **Once `ELEVENLABS_API_KEY` is configured** in `process.env` or `Server/.env` (mode `600`; optionally override `ELEVENLABS_DEFAULT_MODEL`, default `eleven_multilingual_v2`), test with a single clip first, then run live:
   ```bash
   # Small canary (1 clip, PT-BR only)
   node Server/scripts/generate_voice_dubbing.mjs --lang=br --limit=1

   # Full generation (skips already existing non-empty .mp3 clips)
   node Server/scripts/generate_voice_dubbing.mjs
   ```
   Available flags: `--dry-run`, `--lang=<code>` (comma-separated allowed), `--profile=<id>`, `--limit=<n>`, `--force`, `--manifest=<path>`, `--out-dir=<path>`, `--help` / `-h`.

3. After generating `.mp3` clips, open Unity 6.7 to generate `.mp3.meta` files and verify playback (never commit mock audio).

---

## 8. Smoke Tests & Clean Rollback Procedure

### 8.0 Automated Smoke Test Script (`Server/scripts/deploy-smoke-test.sh`, PR `#91`)

Run the bundled executable smoke test script immediately after restarting PM2 and reloading Nginx (defaults to `http://127.0.0.1:4180`; never prints or hardcodes tokens):

```bash
# Public + unauthenticated security checks (local loopback or public HTTPS)
./Server/scripts/deploy-smoke-test.sh https://167-172-205-195.sslip.io

# Include authenticated SSE header check (/api/market/stream -> 200 text/event-stream)
BEARER_TOKEN="$PD_TOKEN" ./Server/scripts/deploy-smoke-test.sh https://167-172-205-195.sslip.io
```

Checks covered automatically:
- `GET /api/market/listings`, `/api/market/auctions`, `/api/market/buy-orders`, `/api/pvp/leaderboard` -> HTTP `200` with `"ok":true`
- `GET /api/market/my` (no token) -> HTTP `401`
- `GET /api/market/stream` (no token) -> HTTP `401`
- `WS /ws/pvp` (no token, HTTP/1.1 `Upgrade: websocket`) -> HTTP `401`
- Optional with `BEARER_TOKEN`: `GET /api/market/stream` -> HTTP `200` + `Content-Type: text/event-stream`

Exit code is `0` when all checks pass (`1` if any check fails). Follow with the manual deep checks below for `/api/health`, `/api/client/version`, `/api/auth/sample-keys` (`404`), SSE `: keepalive`, and authenticated WS `101 Switching Protocols`.

### 8.1 Public HTTP Smoke Tests (Manual `curl`)

```bash
BASE="https://167-172-205-195.sslip.io"

# Health & version
curl -sf "$BASE/api/health" && echo
curl -sf "$BASE/api/client/version" && echo

# Task 3 — Global Market public reads (expect HTTP 200 and "ok":true)
curl -sf "$BASE/api/market/listings?limit=5" && echo
curl -sf "$BASE/api/market/auctions?status=active&limit=5" && echo
curl -sf "$BASE/api/market/buy-orders?status=active&limit=5" && echo

# Security check: dev-only route must return 404 in production
curl -s -o /dev/null -w "sample-keys HTTP %{http_code}\n" "$BASE/api/auth/sample-keys"
# Expected: sample-keys HTTP 404

# Security check: unauthenticated SSE & WS must return 401
curl -s -o /dev/null -w "sse-unauth HTTP %{http_code}\n" "$BASE/api/market/stream"
# Expected: sse-unauth HTTP 401
```

### 8.2 Authenticated SSE Stream Check (`/api/market/stream`)

Export a test account token into `PD_TOKEN` in your shell without printing it:

```bash
# Check response headers + initial ": connected" comment + keepalive (20s)
# Pass token via Authorization header (query ?token= is also supported by global_market.mjs).
curl -iN --http1.1 --max-time 25 \
  -H "Authorization: Bearer $PD_TOKEN" \
  "$BASE/api/market/stream"
```

Pass criteria:
- HTTP `200 OK`
- `Content-Type: text/event-stream; charset=utf-8`
- `Cache-Control: no-cache`
- `X-Accel-Buffering: no` (single header, not duplicated)
- First line arrives immediately: `: connected`
- Within ~20 seconds: `: keepalive` arrives without buffering or early disconnect.

### 8.3 WebSocket `Upgrade` Handshake Check (`/ws/pvp`)

```bash
# 1) Unauthenticated check (must return HTTP 401 when PD_ENABLE_DEV_ROUTES is unset)
WS_KEY=$(node -e "console.log(require('crypto').randomBytes(16).toString('base64'))")
curl -i --http1.1 --max-time 5 \
  -H "Connection: Upgrade" \
  -H "Upgrade: websocket" \
  -H "Sec-WebSocket-Version: 13" \
  -H "Sec-WebSocket-Key: $WS_KEY" \
  "$BASE/ws/pvp"
# Expected: HTTP/1.1 401 Unauthorized

# 2) Authenticated RFC 6455 Upgrade handshake (must return HTTP 101 + matching Sec-WebSocket-Accept)
WS_KEY=$(node -e "console.log(require('crypto').randomBytes(16).toString('base64'))")
curl -iN --http1.1 --max-time 5 \
  -H "Authorization: Bearer $PD_TOKEN" \
  -H "Connection: Upgrade" \
  -H "Upgrade: websocket" \
  -H "Sec-WebSocket-Version: 13" \
  -H "Sec-WebSocket-Key: $WS_KEY" \
  "$BASE/ws/pvp"
# Expected: HTTP/1.1 101 Switching Protocols, Upgrade: websocket, Connection: Upgrade, Sec-WebSocket-Accept: <base64>
```

Check optional `Sec-WebSocket-Accept` computation (RFC 6455):

```bash
node -e "const c=require('crypto'); console.log(c.createHash('sha1').update(process.argv[1]+'258EAFA5-E914-47DA-95CA-C5AB0DC85B11','ascii').digest('base64'));" "$WS_KEY"
```

### 8.4 Clean Rollback Procedure

If smoke tests fail or errors spike after deploy:

1. **Inspect logs first:**
   ```bash
   pm2 logs planet-discover-api --lines 100 --nostream
   sudo tail -n 50 /var/log/nginx/planet-discover-api.error.log
   ```
2. **Rollback Nginx config (if Nginx changes caused errors):**
   ```bash
   sudo cp -a /root/backups/nginx-pd-api-<TS>.conf /etc/nginx/sites-available/planet-discover-api
   sudo nginx -t && sudo systemctl reload nginx
   ```
3. **Rollback Node server code:**
   ```bash
   pm2 stop planet-discover-api
   sudo rm -rf /opt/planet-discover/server.failed
   sudo mv /opt/planet-discover/server /opt/planet-discover/server.failed
   sudo cp -a /root/backups/pd-server-code-<TS> /opt/planet-discover/server
   pm2 restart planet-discover-api --update-env
   ```
4. **Restore SQLite ONLY if DB corruption or bad data write occurred** (skip if rollback is code-only, since Task 3 schema additions are additive and backward-compatible):
   ```bash
   pm2 stop planet-discover-api
   # Remove stale WAL/SHM before restoring a backup snapshot
   rm -f /opt/planet-discover/server/data/accounts.sqlite-wal /opt/planet-discover/server/data/accounts.sqlite-shm
   gzip -dc /root/backups/pd-db/accounts-<TS>.sqlite.gz > /opt/planet-discover/server/data/accounts.sqlite
   chmod 600 /opt/planet-discover/server/data/accounts.sqlite
   sqlite3 /opt/planet-discover/server/data/accounts.sqlite 'PRAGMA integrity_check;'
   pm2 start planet-discover-api --update-env
   ```
5. Re-run `curl -sf "$BASE/api/health"` and confirm `ok: true` and expected log output.

---

## 9. Unity 6.7 Play Mode Manual QA Checklist

Items below require the **Unity 6.7 Editor** (EditMode/Play Mode/visual inspection) and could not be executed in the headless Linux VM.

### 9.1 Compile, EditMode Gates & Project Hygiene
- [ ] Open `Game/` in Unity 6.7 and confirm **0 console compile errors** (specifically verifying `PlanetaryConquestBriefingModalView.cs`, `PlanetaryConquestBaseUpgradeModalView.cs`, `GlobalMarketPanel*.cs`, `PvPWebSocketClient.cs`, and `Unity67IdCompat.cs`).
- [ ] Run EditMode suites:
  - [ ] `NoBrokenUnicodeIconsInUiTests` (zero broken glyphs / missing-glyph tofu boxes in TMP/UI).
  - [ ] `InteractableVisualGuard` tests (every `[F]` interactable has a renderable 3D model).
  - [ ] `Task1AssetsAndAudioCompletionTests`
  - [ ] `Task2SlotsThemeVideosTests`
  - [ ] `GlobalMarketSystemTests`
  - [ ] `Task4PvPRealtimeAndVoiceManifestTests`
- [ ] Confirm all generated `.meta` files import cleanly with zero duplicate GUID warnings.

### 9.2 Task 1 — Assets, Bestiary, Conquest Units & Audio
- [ ] Inspect the 5 `void_*` units (`Models/ArchonBase/Units/`) and 15 Bestiary `Models/Monsters/*.fbx` in-scene for scale, orientation, textures, and materials.
- [ ] Equip/inspect the 3 boss uniques wired in `BossUniqueItemRules.cs` and the 3 new Bestiary portraits (+ 2 aliases) in UI.
- [ ] Listen to `Audio/BGM/bgm_glacial.ogg` in glacial zone transitions and trigger all 5 `gen_ui_gem_*.ogg` SFX in the gem workbench UI (socket, unsocket, fuse success, fuse fail, destiny socket).

### 9.3 Task 2 — Vael-Mora, Khar-Dun, Eclipse, UI Theme & Loading Videos
- [ ] Enter Vael-Mora and confirm the 24 newly populated `VaelMoraAssetSlots` assets render properly (incl. `env_rio_acido.mat` PBR acid river) with zero procedural fallbacks.
- [ ] Inspect the 4 `KharDun` props and 6 `EclipsePerpetuo` FBXs (bosses + monsters) for lighting, grounded placement, and animations.
- [ ] Open the **Settings** screen to verify `CosmicThemeApplier` theme styling (no longer in `Deferred`) and verify `icon_ui_star_ornament.png` replaces any glyph stars cleanly with crisp transparency.
- [ ] Play through all `22` loading videos (`Videos/Loading/*.mp4`, `1080p30`, silent, `+faststart`) and confirm smooth decode with no black frames, audio pops, or stall.

### 9.4 Task 3 — Global Market Live (Against Deployed VPS)
- [ ] Open the Global Market modal while logged in online; verify all `44` PNG icons under `Textures/UI/Market/` render cleanly with no missing sprites or tofu box characters.
- [ ] Browse Listings, inspect the price history chart (`GlobalMarketPanel.PriceChart.cs`), create/buy/cancel a listing, and claim from Mailbox.
- [ ] Test **Auctions** tab: create auction, bid (verify soft-close/outbid notification), buyout, and cancel.
- [ ] Test **Buy Orders** tab: create order, fulfill order, and cancel.
- [ ] Test **Wishlist & Notifications** tab: add/remove wishlist item, verify live SSE push arrives via `MarketSseClient.cs` (`/api/market/stream`) without polling lag and survives reconnect (`Last-Event-ID`).
- [ ] Click a trade link in `GlobalOnlineChatOverlay.cs` and verify it navigates directly to the matching Market listing/item.

### 9.5 Task 4 — Real-Time PvP WebSocket, Voice Dubbing & Character Poses
- [ ] Matchmake two authenticated clients and confirm `PvPWebSocketClient.cs` connects to `wss://167-172-205-195.sslip.io/ws/pvp` (`101 Switching Protocols`), sends `subscribe`, receives `match_state` + `presence`, exchanges real-time `action`/`action_applied` updates, handles `ping`/`pong`, and finishes cleanly with `match_finished`.
- [ ] Verify reconnect catch-up using `sinceSeq` after a brief network toggle, and confirm clean teardown when leaving the match or exiting Play Mode (no leaked sockets/background errors).
- [ ] After running live `generate_voice_dubbing.mjs`, import generated `.mp3` files under `Game/Assets/Resources/Audio/Voices/` and verify `VoiceDubbingManifestCatalog.cs` resolves and plays clips across languages.
- [ ] Character poses & finger rig audit (`docs/hero_pose_pipeline/CHARACTER_POSE_STATUS.md`):
  - [ ] Run `HeroAuthoredAvatarSync` (`Game/Assets/Scripts/Editor/HeroAuthoredAvatarSync.cs`) and confirm `humanDescription.skeleton` sync for all `35` `Idle_Authored_*.fbx` (incl. `arconte_eter` `hipsY`).
  - [ ] Validate `BakeMesh` / `SkinnedMeshRenderer` framing and `lossyScale`.
  - [ ] Run `HeroAuthoredPoseTests`, `CharacterIdlePersonalityTests`, `AuthoredIdle_WeaponGripAndTip_MatchBlender`, and `AuthoredIdle_WeaponShape_MatchBlender`.
  - [ ] Inspect stage captures (front/side/hand close-up) for `arconte_eter`, protagonists (`hero_prince_anu`, `hero_princess_anu`), 10 legendaries, and 22 classes with weapons and auras active.

### 9.6 Task 5 — Planetary Conquest Modals & Mouse Handling
- [ ] Open `PlanetaryConquestBriefingModalView` and `PlanetaryConquestBaseUpgradeModalView` in Play Mode; confirm cursor lock/visibility toggles cleanly (`UnityEngine.Cursor`) on open/close with zero ambiguous UI behavior.
