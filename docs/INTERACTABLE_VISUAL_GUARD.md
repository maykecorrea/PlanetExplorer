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
| Runtime (editor e development build) | `KharDunSceneRuntimeController`, `MotherShipInteriorRuntimeController` | Verificam a cena toda ao iniciar e cada alvo de prompt. Logam `Debug.LogError("[VISUAL-GUARD] INTERAGÍVEL SEM VISUAL 3D ...")` uma vez por objeto. Em release não custa nada. |
| Pré-build | `Editor/InteractableVisualValidator.cs` → `InteractableVisualBuildGate` (`IPreprocessBuildWithReport`) | **Bloqueia o build** (`BuildFailedException`) se houver qualquer problema. |
| Manual | menu `Planet Discover/Validar/Interagíveis sem visual 3D` ou `-executeMethod PlanetDiscover.EditorTools.InteractableVisualValidator.RunBatch` | Lista os problemas no console. |

Passes de cenário que apagam props, como o `RemoveLooseProps` da Zona A, **não podem** mexer em nada a menos de 3,2 m de um socket com prompt.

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
