# Arquitetura de Itens Descartados no Chão (Offline + Online Multiplayer)

> **Escopo:** Quando o jogador clica em **Descartar** no Inventário (`SplitCharacterModalPanel.cs`), o item/pilha sai da mochila e cai fisicamente em 3D no chão perto do herói, permanece lá enquanto o jogador estiver no mapa e é limpo ao sair do mapa — com arquitetura **server-authoritative anti-dupe** pronta para a versão online.

---

## 1. Visão Geral das Camadas

| Camada | Arquivo | Responsabilidade |
| :--- | :--- | :--- |
| **Core Puro (C#, zero Unity)** | `Game/Assets/Scripts/Core/Items/WorldGroundDropSystem.cs` | Registro por zona (`ZoneInstanceId`), GUID (`DropId`), idempotência (`IdempotencyKey`), trava de dono (`OwnerProtectionSeconds = 45s`), expiração por TTL (`MaxTtlSeconds`), claim atômico single-winner (`TryClaimDrop`), validação anti-descarte de itens históricos/Pets (`HistoricalItemRules.CanDiscard`) e regras de saída de zona privada vs compartilhada. |
| **Apresentação 3D & Ponte Cliente** | `Game/Assets/Scripts/Presentation/WorldGroundDroppedItemsController.cs` | Spawna `WorldGroundDropPickup3D` (`IWorldInteractable` 100% validado pelo `InteractableVisualGuard`, usando modelo 3D real via `Item3DModelResolver` ou mock 3D PBR via `Item3DMockFactory` + anel/feixe de raridade), coleta via `[F]` (`WorldInteractPromptView`) ou clique direto, limpeza automática em `sceneUnloaded`/`activeSceneChanged`/`OnDestroy` e ponte HTTP `WorldGroundDropApiBridge`. |
| **Gancho de UI (Inventário)** | `Game/Assets/Scripts/Presentation/UI/SplitCharacterModalPanel.cs` | `DiscardInventoryItem(...)` + menu de contexto (`Descartar` / `Descartar Pilha ×N`) removem da mochila e chamam `WorldGroundDroppedItemsController.DropDiscardedItemForActiveScene(...)`. |
| **Servidor Autoritativo (Node + SQLite WAL)** | `Server/world_ground_drops.mjs` + `Server/server.mjs` | Rotas autenticadas (Bearer) `/api/world/zones/:zoneId/{drops,drops/:dropId/claim,leave}` com transação SQLite WAL atômica, validação de itens protegidos (`gem_sockets.mjs`), presença de zona e purga periódica de TTL. |
| **Testes Automatizados** | `Game/Assets/Tests/EditMode/WorldGroundDropTests.cs` e `Server/tests/world_ground_drops.test.mjs` | Cobertura Core (.NET 8), Unity EditMode (`InteractableVisualGuard`, UI, 3D, ponte mockada) e integração HTTP + SQLite (`node --test`). |

---

## 2. Como Funciona no Modo Offline vs Online Multiplayer

### 2.1. Modo Offline / Instância Privada (`IsPrivateInstance = true`)
Aplica-se a mapas solo/instanciados (Khar-Dûn A/B/C, Nave-Mãe, Hangar 360°, Vael-Mora, Mundo dos Sonhos, Terra Nova solo):
- `ZoneInstanceId` segue o formato `priv:{accountId}:{sceneName}`.
- **Isolamento:** apenas o dono enxerga e pode coletar drops da sua instância privada (no servidor, outra conta recebe `403 private_zone_forbidden` / `owner_protected`).
- **Permanência no mapa:** `MaxTtlSeconds = 0` por padrão no modo privado/offline — o item fica no chão indefinidamente enquanto o jogador permanecer no mapa atual.
- **Saída do mapa:** ao trocar ou descarregar a cena (`SceneManager.sceneUnloaded`, `SceneManager.activeSceneChanged`, `OnDestroy`), o cliente destrói 100% dos GameObjects 3D locais, limpa o registro local (`ClearZoneDrops`) e, se online, envia `POST /api/world/zones/:zoneId/leave` fazendo o servidor limpar **100%** dos drops da instância privada imediatamente (`zoneCleared = true`).

### 2.2. Modo Online em Zona Pública Compartilhada (`IsPrivateInstance = false`)
Aplica-se a hubs/zonas compartilhadas com múltiplos jogadores (ex.: Capital Orbital `Scene_AureaNexo` → `pub:Scene_AureaNexo:ch1`):
1. **Proteção de Dono (45s):** quando o Jogador A descarta um item em zona pública, o servidor grava `owner_protected_until_ms = created_at_ms + 45_000`. Durante 45s, apenas o Jogador A pode pegá-lo de volta (evita furto imediato em caso de descarte acidental; outros jogadores veem `"Protegido (Xs)"` e recebem `403 owner_protected`). Após 45s, o item torna-se público para qualquer jogador presente na zona.
2. **TTL Máximo (300s) & Teto Anti-Flood:** em zonas públicas, cada drop expira após `300s` (5 min) e o servidor limita `24` drops ativos por jogador / `96` por zona (reciclando os mais antigos) + rate limit HTTP (`40 drops / 10s`), impedindo spam/DDoS visual no chão.
3. **O que acontece quando um jogador sai de uma zona online compartilhada?**
   - **No cliente de quem saiu:** `SceneManager.sceneUnloaded` / `activeSceneChanged` destrói **100%** dos GameObjects 3D da cena descarregada imediatamente (zero vazamento de objetos entre mapas).
   - **No servidor (`POST /api/world/zones/:zoneId/leave`):**
     - Remove o jogador da tabela `world_zone_presence` (presença com heartbeat e expiração em `120s`).
     - **Se a zona ficou vazia (`remainingPlayers == 0`):** o servidor limpa **100%** de todos os drops da zona imediatamente (`zoneCleared = true`).
     - **Se ainda há outros jogadores na zona (`remainingPlayers > 0`):** os drops dos **outros jogadores permanecem intactos** (ninguém tem seu loot apagado só porque outro jogador saiu do mapa!), e os drops abandonados por quem saiu têm a trava de dono de 45s **liberada antecipadamente** (`owner_protected_until_ms = nowMs`), ficando imediatamente coletáveis por quem permaneceu na zona até o término do TTL (ou removidos imediatamente se o cliente/modo solicitar `clearOwnerDrops = true`).
4. **Sincronização Incremental:** clientes em zona compartilhada consultam `GET /api/world/zones/:zoneId/drops?isPrivate=0&sinceRevision=N` periodicamente (`3,5s`), reconciliando drops de outros jogadores e despawnando itens já coletados/expirados.

---

## 3. Segurança Anti-Dupe & Integridade Econômica

1. **Claim Atômico Single-Winner:**
   - No Core C#: `WorldGroundDropSystem.TryClaimDrop` usa seção crítica sincronizada (`lock`) com promoção imediata para tombstones `ClaimedTombstones`.
   - No Servidor: `POST /api/world/zones/:zoneId/drops/:dropId/claim` executa dentro de `db.transaction(...)` um `UPDATE` condicional estrito:
     ```sql
     UPDATE world_ground_drops
        SET status = 'claimed', claimed_by_account_id = ?, claimed_at_ms = ?, revision = ?
      WHERE drop_id = ? AND zone_instance_id = ? AND status = 'active'
        AND (expires_at_ms <= 0 OR expires_at_ms > ?)
     ```
     Exatamente **1** requisição obtém `changes === 1` (`200 OK`); qualquer requisição concorrente ou repetida recebe `409 already_claimed`.
2. **Sem Crédito Otimista em Modo Online:**
   - O cliente **nunca** credita o item na mochila antes do `200 OK` do servidor; além disso trava `IsClaimInFlight = true` (bloqueia duplo clique/duplo `[F]`) e pré-verifica peso/espaço na bolsa para não desperdiçar um claim com inventário cheio.
   - Em caso de queda de rede (`Status = 0`), o fallback local **nunca** é usado em zonas públicas compartilhadas (bloqueando o exploit clássico de "puxar o cabo para duplicar item").
3. **Idempotência de Drop (`IdempotencyKey`):**
   - Cada descarte gera `discard:{accountId}:{guid}`. Se a requisição sofrer retry por latência/timeout, o índice único `(owner_account_id, idempotency_key)` retorna `200 idempotentReplay: true` com o mesmo `dropId`, impedindo criação de itens fantasmas.
4. **Validação de Alcance & Itens Protegidos:**
   - Claim online rejeita posições acima de `8,0 m` (`422 out_of_range`).
   - Itens históricos (`HistoricalItemRules`) e Pets são recusados tanto no cliente (`SplitCharacterModalPanel` / `WorldGroundDropZoneRules`) quanto no servidor (`gemRules.validateItemAction({ action: 'discard', itemId })` → `422 item_protected`).

---

## 4. Endpoints REST Autoritativos (`Server/world_ground_drops.mjs`)

Todos exigem `Authorization: Bearer <token>`:

- `GET /api/world/zones/:zoneId/drops?isPrivate=0|1&sinceRevision=0` — Atualiza presença na zona, purga expirados e retorna os drops ativos + `revision` + `activePlayersCount`.
- `POST /api/world/zones/:zoneId/drops` — Registra item/pilha descartada (idempotente por `idempotencyKey`, valida item protegido e caps anti-flood).
- `POST /api/world/zones/:zoneId/drops/:dropId/claim` — Claim atômico single-winner (valida instância privada, proteção de dono 45s, TTL e alcance).
- `POST /api/world/zones/:zoneId/leave` — Registra saída do mapa (limpa 100% em instância privada ou zona vazia; libera trava de dono dos drops abandonados em zona compartilhada populada).

---

## 5. Conformidade Visual 3D (`docs/INTERACTABLE_VISUAL_GUARD.md`)

- `WorldGroundDropPickup3D` implementa `IWorldInteractable` (`VisualSearchRadiusMeters = 0.85f`).
- Instancia o `.fbx` real via `Item3DModelResolver.InstantiateItemVisual` (com PBR URP via `EquipmentPbrMaterialBinder` / `AAAVisualMaterialUpgrader`) ou o mock 3D procedural PBR via `Item3DMockFactory`, com fallback garantido caso `InteractableVisualGuard.CheckOwnVisual` detecte qualquer malha/material inválido.
- Chama `InteractableVisualGuard.VerifyRuntime` em todo spawn e usa `SphereCollider` com `isTrigger = true` para clique direto sem travar o herói.
