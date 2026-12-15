-- =============================================================================
-- Migração 2026-12-15 · Premium no Engaste de Gemas
-- Regra: engastar, remover e fundir/aprimorar gemas pelo MENU em qualquer lugar é exclusivo Premium.
-- Jogadores normais só fazem isso no Anão (Oficina do Anão, Sala de Máquinas, Deck 02).
-- A VPS aplica isto sozinha em account_store.mjs → migrateAccountsSchema (aditivo, idempotente).
-- Este arquivo existe para auditoria / aplicação manual. NÃO foi aplicado em produção.
-- SQLite (better-sqlite3). Rodar uma única vez; ALTER TABLE ADD COLUMN falha se a coluna já existir.
-- =============================================================================

ALTER TABLE accounts ADD COLUMN is_premium INTEGER NOT NULL DEFAULT 0;   -- 1 = Premium ativo
ALTER TABLE accounts ADD COLUMN premium_until TEXT;                      -- ISO-8601 UTC; NULL = sem validade

CREATE INDEX IF NOT EXISTS idx_accounts_premium ON accounts(is_premium) WHERE is_premium = 1;

-- Validação no PUT /api/account/saves/:slot (account_store.mjs → putSave):
--   se os engastes mudaram em relação ao save anterior do mesmo slot, data.gemsVenue = 'menu'
--   e a conta não é Premium ativa → 403 { code: 'premium_required' } (modo PD_GEM_VALIDATION=enforce).
--   data.gemsVenue = 'dwarf_workshop' é sempre aceito; clientes antigos sem o campo recebem só aviso.
