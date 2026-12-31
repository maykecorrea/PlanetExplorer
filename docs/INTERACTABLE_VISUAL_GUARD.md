# Trava: todo interagível precisa de visual 3D

**Origem (29/11/2026):** no Cenário A aparecia `[F] Ativar Checkpoint` no chão, sem nenhum modelo.
O passe da Zona A (`RemoveLooseProps`) apagava todo prop "crystal" longe da caverna, e isso incluía o
`prop_crystal_pedestal` dos checkpoints `Socket_Checkpoint_B` e `Socket_Checkpoint_C` (e as luzes deles).
O socket continuou existindo e o prompt continuou aparecendo.

## A regra (vale para todo módulo novo)

Tudo que mostra prompt de interação precisa ter um **visual renderizável**:
checkpoint, baú, NPC, portal, loot, coletável, console, porta.

Conta como visual:
- um `Renderer` ativo e ligado em si ou nos filhos: MeshRenderer com malha, SkinnedMeshRenderer, SpriteRenderer, partícula ou linha;
- **ou**, no caso de sockets de cena, um prop válido em cima do ponto. A caixa do prop tem que ficar a até 1,5 m no plano XZ (4 m para portais e gatilhos de passagem) e na altura do ponto.

Também reprova:
- material nulo em qualquer slot;
- shader de erro, ausente ou não suportado (rosa);
- MeshRenderer sem malha;
- escala zero.

Chão, terreno, capim e névoa nunca contam como visual. Também não conta nada com mais de 30 m no plano horizontal.

Quem é interagível:
- filhos de `06_Gameplay_Sockets_And_Triggers` (ou `05_...`) que passam em `InteractableVisualGuard.IsPromptSocketName`. É a mesma regra do `ScanNearestInteractable`, porque o controlador usa essas funções;
- qualquer componente que implemente `IWorldInteractable`. Componente novo de interação deve implementar essa interface.

## Onde a trava roda

| Camada | Arquivo | O que faz |
|---|---|---|
| Teste EditMode | `Tests/EditMode/InteractableVisualGuardTests.cs` | Varre todas as cenas do build e todos os prefabs. Falha com a lista do que está sem visual. |
| Teste EditMode (8 cenas procedurais) | `Tests/EditMode/SquadBattle/ProceduralScenesVisualGuardTests.cs` | Guarda pure-Core (zero `UnityEngine`) para as 8 cenas cujos interagíveis/estruturas/landmarks são montados em runtime: valida `.unity` + `.meta` único + `EditorBuildSettings.asset`, e exige que todo interagível, estação, prédio, general/guardião, relé, nó de recurso e prop resolva para um `.fbx`/asset real (>0 bytes + `.meta` com GUID 32-hex válido) ou fallback explícito válido no disco, falhando se qualquer cena inspecionar `0` itens. |
| Runtime (editor e development build) | `KharDunSceneRuntimeController`, `MotherShipInteriorRuntimeController`, `ArchonBaseRuntimeController`, `SecretPlanetSceneRuntimeController` | Verificam a cena toda ao iniciar e cada alvo de prompt. Logam `Debug.LogError("[VISUAL-GUARD] INTERAGÍVEL SEM VISUAL 3D ...")` uma vez por objeto. Em release não custa nada. |
| Pré-build | `Editor/InteractableVisualValidator.cs` → `InteractableVisualBuildGate` (`IPreprocessBuildWithReport`) | **Bloqueia o build** (`BuildFailedException`) se houver qualquer problema. |
| Manual | menu `Planet Discover/Validar/Interagíveis sem visual 3D` ou `-executeMethod PlanetDiscover.EditorTools.InteractableVisualValidator.RunBatch` | Lista os problemas no console. |

Passes de cenário que apagam props, como o `RemoveLooseProps` da Zona A, **não podem** mexer em nada a menos de 3,2 m de um socket com prompt.

## Cenas procedurais cobertas (`ProceduralScenesVisualGuardTests.cs`)

As 8 cenas abaixo constroem seus interagíveis, bases, altares, guardiões e landmarks em runtime, portanto a varredura estática de YAML em `InteractableVisualGuardTests.cs` não enxerga sozinha o que será instanciado. O teste pure-Core `Game/Assets/Tests/EditMode/SquadBattle/ProceduralScenesVisualGuardTests.cs` cobre explicitamente todas as **8**:

1. `Scene_ArchonBase` — 9 prédios plug-and-play (`ArchonBaseWorldData.GetBuildings`), estações interagíveis (`WarTable`, `GeneralsAltar`, `StarshipDock`, `DarkExtractor`, `CitadelPortal`), 6 Generais Arcondes (+ retratos PNG), props cênicos, limite horizontal `MaxInteractableHorizontalExtentMeters < 24 m` e contratos `IWorldInteractable` / `VerifyRuntimeScene` em `ArchonBaseRuntimeController.cs`.
2. `Scene_PlanetaryConquest` — todos os prédios (ANU + Arconde, + `ThumbnailPath`), unidades, 6 Generais (+ retratos PNG), constantes/literais `Models/` de `SquadVisualKit.cs`, `SquadBattleController.cs` (incluindo `Phase11_SharedArenas/cq_{cosmic_dragon_altar,lane_checkpoint_arch,triple_resource_node}`) e `SquadEntityView.cs` (nós de recurso `res_cristal`, `res_metal`, `res_organico`), além de relés táticos, acampamentos e `Decor.Kind` reais gerados por `SquadMapCatalog` nos teatros de campanha.
3. `Scene_Secret_SantuarioEter` (`planet_secret_aether`) — altar, guardião, portal orbital, planeta exterior, props cênicos e texturas PBR (sem portão RTS).
4. `Scene_Secret_OrbeObsidiana` (`cosmos_planet_14`) — altar, guardião, portal orbital, portão de conquista RTS, planeta exterior, props cênicos e texturas PBR.
5. `Scene_Secret_NebulaDraconis` (`cosmos_planet_17`) — altar, guardião, portal orbital, portão de conquista RTS, planeta exterior, props cênicos e texturas PBR.
6. `Scene_Secret_TalassaGelada` (`cosmos_planet_18`) — altar, guardião, portal orbital, portão de conquista RTS, planeta exterior, props glaciais `Phase8/ice_*` e texturas PBR.
7. `Scene_Secret_ForjaEter` (`cosmos_planet_19`) — altar, guardião, portal orbital, portão de conquista RTS, planeta exterior, props cênicos e texturas PBR.
8. `Scene_Secret_TronoEstrelas` (`cosmos_planet_25`) — altar, guardião, portal orbital, portão de conquista RTS, planeta exterior, props cênicos e texturas PBR.

Regras garantidas pela trava procedural:
- Nunca aprova silenciosamente com `0` itens: `AllEightProceduralScenes_SummaryGuard_HasNonZeroInspectedInteractablesPerScene` exige contagem inspecionada `> 0` (interagíveis, assets e total) em **cada uma** das 8 cenas.
- Cada modelo primário ausente (ex.: slots drop-in plug-and-play como `Models/ArchonBase/archon_war_table`) só é aceito quando possui um fallback explícito existente em disco (>0 bytes) com `.meta` e GUID 32-hex válido.
- Arquivos `.unity` e `.unity.meta` das 8 cenas precisam ter cabeçalho `%YAML 1.1`, `SceneRoots:`, GUIDs globalmente únicos em `Game/Assets/**/*.meta`, vínculo correto de `MonoScript` e status `enabled: 1` em `Game/ProjectSettings/EditorBuildSettings.asset`.
- Executa tanto no Unity Test Runner (EditMode) quanto headless via Roslyn + `E2EHarness.dll` (por ser pure-Core, sem referências a `UnityEngine`).

## Checkpoint: Monólito Cósmico

- Prefab: `Resources/Prefabs/World/PD_CheckpointMonolith.prefab`. Ele é gerado por `CheckpointMonolithBaker.EnsureAssets` a partir das malhas procedurais em `CheckpointMonolithMeshes`.
- Partes: plinto octogonal de basalto, 3 garras de pedra, cristal facetado flutuante (`PD_KharDunCrystalFaceted`), 3 lascas orbitando, runas emissivas, círculo de runas no chão (`VFX/GroundRuneDecal`), luz ciano, faíscas subindo e colisor sólido na base.
- Tamanho: ≈2,85 m de altura e base de 1,2 m de raio.
- Estados (`CheckpointMonolithVisual.SetActivated`):
  - **inativo**: brilho fraco;
  - **ativado**: rampa de 1,2 s com clarão, depois um pulso de respiração.
- O controlador acende o monólito ao ativar o checkpoint e restaura o estado pelo save (`ActivatedCheckpointIds`).
- `KharDunZoneAVegetation` não desenha capim num raio de 1,45 m da base.
- Para pôr em checkpoints sem visual: `-executeMethod PlanetDiscover.EditorTools.CheckpointMonolithBaker.ApplyBatch`. Ele só mexe em `Socket_Checkpoint_*` que estejam sem visual.
