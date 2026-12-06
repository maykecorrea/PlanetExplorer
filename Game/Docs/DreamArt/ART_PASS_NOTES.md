# Passe de arte AAA + performance — Mundo dos Sonhos (notas vivas)

> **ESCOPO VIGENTE (confirmado pelo Mayke, 06/12 17:00): só a BASE.** Nós fazemos sistemas, layout com placeholders,
> teleportes, fases, loading e performance. **Todos os assets do Mundo dos Sonhos são do Mayke.** Nenhum passe de arte.
> Tudo o que existe hoje (modelos do `DreamKit`, materiais procedurais, céu, VFX, props) é **placeholder**, carregado
> pelos slots `Resources/DreamAssets/...` (`DreamAssetSlots`): quando o arquivo do Mayke existir, ele substitui o placeholder.
> Rim/fill dos personagens é sistema de luz (perfil por fase), não asset. As seções abaixo sobre geometria/materiais
> são histórico do período anterior à mudança.

> **Mudança de escopo (06/12, 15:32, ordem do Mayke):** ele cria todos os assets do sonho. Modelagem Blender,
> materiais/texturas novas e passe de arte/paleta **parados**; o que já está em commit fica como **placeholder**.
> Continuam só a base: montagem fatiada, travadas do preload, rim/fill dos atores, suíte EditMode.
> Arte do Mayke entra por slots: `Docs/DREAM_WORLD_ASSETS_NEEDED.md` (`DreamAssetSlots` + `DreamAssetsImporter`).

Atualizado a cada etapa. Capturas/sheets: `/var/tmp/dream_caps` (fora do repo).

## Feito
- [x] Geometria Blender própria por script (`Docs/DreamArt/dream_world_assets.py` → `Resources/Models/Dream/DreamKit.fbx`):
  DoorFrame/DoorLeaf ornamentadas, WallPanel com nichos/medalhão, StairStep da escada espiral impossível,
  HourglassFrame (colunas torcidas, pés, finials), Cocoon orgânico (fios em espiral, raízes), IslandA/B/C erodidas
  + raízes penduradas, livros, baú, chave, viga, pilar. Bevels, AO e máscara de aresta assados em vertex color, LOD1 (decimate).
- [x] Materiais `PD_DreamIridescent`: relevo de ruído triplanar, rachaduras com domínio torcido só em manchas
  (passe 2: removida a "grade hexagonal"), cavidades escuras (AO assado), rim emissivo fino na aresta ponderado por fresnel,
  rebote nas faces viradas para baixo (`_DreamBounce`), respeita light layers.
- [x] Personagens: rim + fill que seguem o herói numa light layer exclusiva dos atores (herói, Koor, pet) —
  o mundo não recebe o "holofote"; cubemap de reflexo gerado da paleta (metais não viram buraco preto); trilight ambiente por fase.
- [x] Paleta por fase (`DreamPalette`): Errante violeta/azul + ouro; Lúcido ciano/turquesa + prata;
  Pesadelo carmesim escuro/preto + verde-doentio/âmbar (passe 2/3: meios-tons levantados, véus vermelhos e região menos saturados,
  fissuras do chão finas e apagadas). Fissuras do céu raras e finas.
- [x] Atmosfera: 3 camadas de névoa com depth-soft, god rays cruzados a partir da lua, poeira de sonho (2 sistemas), lua com limbo/craterização.
- [x] Montagem fatiada: `DreamBudget.Run(…, 4 ms)`; portão `LoadingSceneReadyGate` segura o fade até a cena terminar.
- [x] Preload: caminho real = `LoadSceneAsync` (director/controller); `Resources.Load`/`Shader.Find` do início trocados por
  `LoadAsync` + warm-up espalhado (nebulosa, shaders do sonho: shadersSync=0).
- [x] Suíte EditMode completa (r3, 8e54197e): 1259 testes, 26 falhas = exatamente o conjunto do baseline (`results_chain5.xml`).
- [x] Sheets antes/depois: `/var/tmp/dream_caps/{sheet,compare}_*.png`, `before/sheet_*.png`.

## Medições (editor, batchmode, 30 fps de referência = 33.3 ms)
| Rodada | trabalho total | pior fatia | maior culpado |
|---|---|---|---|
| r2 (antes do fatiamento de atores) | 2184 ms | 1862 ms | spawn do Koor num frame |
| r4 | 2428 ms | 1781 ms | Koor `config` 1757 ms |
| r5 | 2271 ms | 1645 ms | `LavaBladeLook` textura Voronoi 256² (Koor/espada) |
| r6 | 664–764 ms | 165–172 ms | spawn do herói (~160 ms) / rasterização da fonte (122–171 ms) |
| r7 | 683 ms | 146 ms | herói 145 ms / fonte 134 ms |
| r9 (final, a4e8c2cb+) | 719 ms | 200 ms | herói 200 ms (prep 60 · clips 70 · arma 57) / fonte 126 ms (frio: 111–1028 ms) |

- Preload `StartParked` (LoadSceneAsync): chamada 4.7–5.0 ms. 1º frame durante: KharDun 241 ms, VaelMora 33 ms →
  o pico escala com a cena parqueada (integração de assets não empacotados do editor; no player a carga roda em thread
  de loading com `allowSceneActivation=false`). Medido; considerado só-editor.
- `pior_frame_play` (~3.4 s) é o 1º frame da cena (ativação no editor + compilação de shaders), não da montagem.
- Fonte `LegacyRuntime`: agora aquecida explicitamente sob o loading (ver r10e abaixo).

## Slots de arte (base para a arte do Mayke)
- [x] `DreamAssetSlots`: `Resources/DreamAssets/{Models,Materials,VFX,Sky}/[Fase/]<Slot>` → usa o arquivo se existir, senão placeholder;
  LoadAsync no passo "slots" da montagem (<8 ms medido). Peças do kit, props procedurais (renderer do placeholder desligado,
  colisor fica), materiais, skybox, VFX (poeira ×2, fogueira).
- [x] `DreamAssetsImporter` (menu sob demanda, **não** AssetPostprocessor — um postprocessor novo reimportaria o projeto inteiro):
  import padrão, validação por fase com checagem de tamanho, dump de placeholders (batch).
- [x] Teste `DreamAssetSlots_FallBackToPlaceholders_AndResolveTierFirst`.

## Fechamento da base (t562u, decisões do Mayke)
- [x] **Spawn do herói fatiado**: `HeroRuntimeSpawnAndLocomotion.SpawnOrReplaceRuntimeHeroSliced` (corrotina). O síncrono antigo
  (`SpawnOrReplaceRuntimeHero`) roda **o mesmo núcleo** (`SpawnCore`) sem pausas → herói final igual. Fatiado: LoadAsync do modelo,
  texturas PBR (`AAAVisualMaterialUpgrader.PredictCharacterTexturePaths`), clips do perfil + do estilo da arma
  (`HeroAnimationController.PredictClipResourcePaths/PredictWeaponStyleClipPaths`) e modelo da arma
  (`CharacterWeaponAttachmentController.PredictLoadoutModelPaths`), pedidos em lotes dentro do orçamento; etapas
  instanciar / materiais+escala / Awake da animação / perfil / componentes / arma (instanciar · rastro · aura · estilo) / aterrar
  em frames separados. O sonho usa o fatiado; capturas/EditMode usam o síncrono.
- [x] Testes `HeroSpawnSlicedParityTests`: impressão digital completa (componentes de toda a hierarquia, materiais, clips por
  estado, perfil, arma direita/esquerda, posição/rotação/escala, pé) igual nos dois caminhos, com e sem sessão/postura de combate.
- [x] **Aquecimento sob o loading** (`Loading/LoadingWarmup`, chamado pelo `MapTransitionLoadingController` antes da cena entrar na
  fila): glifos do rótulo (LegacyRuntime 48) e da HUD do sonho (4 tamanhos/estilos), um glifo por chamada, ≤ 4 ms/frame; e
  pré-carregamento dos assets do spawn do herói (vale para TODAS as transições: as cenas que ainda chamam o spawn síncrono
  — Khar-Dûn, Nave-Mãe, Vael'Mora — passam a acertar o cache).
- [x] **Pesadelo**: rim 15→24 (alcance 7.5→10 m), fill 9→18 (9→14 m), e rim/fill próprios seguindo Koor (22/28) e o pet (metade)
  — só no perfil do Pesadelo (`CompanionRim/FillIntensity = 0` nos outros).
- [x] Medição do caminho real: `DreamLoadingPathProbe` + `DreamWorldCapture.RunLoadingPath` (cena vazia → `BeginDream` → loading →
  sonho → opcional acordar em Khar-Dûn), frame time sem teto.

### Caminho real loading → sonho (r10e, editor batch, frame time sem teto)
| item | antes (r9) | depois |
|---|---|---|
| fonte do rótulo/HUD | 126 ms numa unidade (`font.raster`) | aquecida no loading: 10–14 ms em 3 frames, maior chamada 2–3 ms, maior frame 5–7 ms; some da montagem |
| spawn do herói no sonho | 200 ms num frame | 165–169 ms de trabalho em 11 frames, maior fatia 14–20 ms |
| spawn do herói ao acordar (Khar-Dûn, síncrono) | — | ~3 ms no total (assets já quentes) |
| montagem do sonho | 719 ms / pior fatia 200 ms | 412–421 ms / pior fatia 38 ms (`hud`) |
| sonho jogável (240 frames) | — | média 1,0 ms, pior 4,7–9 ms |

## Falta
- [ ] Fatias restantes > 16 ms no editor: instanciar a arma 14–15 ms, `hud` 38 ms, Koor `profile`/`bladetex` 14–20 ms.
- [ ] Picos da ativação de cena (não da montagem): 1º frame do sonho 315–403 ms, integração no loading 135–345 ms, e ao acordar
  4,1 s (ativação de Khar-Dûn) — acontecem sob o vídeo; medidos só no editor (sem build, não verificado no player).
- [ ] `HeroWarm` tem um 1º frame de ~20 ms no primeiro loading (inicialização a frio dos catálogos/LoadAsync); nos seguintes ~1 ms.
- [ ] Preload KharDun: chamada 3.4–6.4 ms; 1º frame 231–381 ms (VaelMora: 33 ms) — só-editor (integração de assets não empacotados).
- [x] Suíte completa final (r9, 934204db): 1260 testes, 25 falhas, todas do baseline; 0 novas (o retrato do Valerius passou desta vez).
- [x] Suíte completa após t562u (r10f, 05782f14): 1265 testes (+5 novos), 1240 ok, 25 falhas = exatamente as 25 do baseline r9; 0 novas, 0 consertadas.
- Escopo (Mayke): no sonho só a BASE (sistemas, layout com placeholders, teleportes, fases, loading, performance). Nenhum passe de arte;
  o que existe é placeholder e é trocado pelos slots `Resources/DreamAssets`. O rim/fill do Pesadelo é sistema de luz (perfil), não asset.

## t563u — ativação gradual, vídeo sem travar, spawn ≤ 16 ms (medição r12f, editor batch + llvmpipe)

Caminho real (cena vazia → loading → sonho → acordar em Khar-Dûn), 2 voltas (`PD_DREAM_LAPS=2`, `path_r12f.txt` em /var/tmp/dream_caps).

| métrica | antes | volta 1 (fria) | volta 2 (quente) |
|---|---|---|---|
| frame ao acordar em Khar-Dûn | ~4100 ms | pior 562 ms | pior 132 ms |
| 1º frame do sonho (Gate) | 315–403 ms | 72.5 ms | 18.1 ms |
| fase Dream | — | pior 6.4 ms | pior 2.2 ms |
| frames > 50 ms com vídeo visível | — | 14 | 7 |
| spawn do herói, maior fatia | 145–200 ms → 27 ms (t562u) | 9.9 ms | 0.9 ms |

O que entrou:
- Troca de cena aditiva (`AdditiveSceneSwap`): carrega a nova cena em Additive, desativa as raízes antigas filho a filho com orçamento, move objetos soltos, troca a cena ativa e descarrega a antiga com `UnloadSceneAsync`. Some o `GC.Collect` + `UnloadUnusedAssets` de 321 ms do `LoadSceneMode.Single`. `UnloadUnusedAssets` roda antes de o overlay aparecer; a integração roda com `backgroundLoadingPriority=BelowNormal`.
- Warm-up durante o loading: glyphs do overlay, blit em tamanho real da nebulosa antes de ficar visível, ícones CosmicNeon fatiados (`WarmAllSliced`), shaders do sonho via `ShaderVariantCollection.WarmUpProgressively` (`LoadingShaderPrewarm`; URP fica de fora no editor porque lá compila de forma síncrona). Câmeras da cena antiga pausadas enquanto o overlay está opaco.
- Inicialização de Khar-Dûn fatiada em coroutines: HUD/modais, baús, vitals, GameplayUi (theme/stage/…/journal), Hero3DInspectionStage (rig → probe → modelo → arma+animação → 1º render), trilho direito/minimapa (UI → bake), party.
- Spawn do herói: texturas de arma, clipes (cache `FirstClipCache`) e trilha pré-aquecidos; materiais da arma aplicados num frame separado; preparar/escalar e clipes/perfil/postura em frames separados. O comportamento final é o mesmo do caminho síncrono (testes de paridade).

O que ainda passa de 50 ms, e por quê (não sai num player com GPU real):
- volta 1: custo de primeira vez do editor (JIT, `FontAsset.OnValidate` do UITK, compilação dos shaders URP, 1º render da StageCamera).
- volta 2: `Graphics.Blit` da nebulosa e `Canvas.PreRender` de 109–132 ms são a CPU esperando o llvmpipe, que rasteriza na CPU; o 1º render da StageCamera (SSAO/Copy Color, ~50 ms de DrawProcedural) é a mesma coisa; `EditorLoop` de 114–153 ms é só do editor; `GC.MarkDependencies` de 47–54 ms no descarregamento cresce com o número de objetos carregados no editor. Sobra um passo do init de Khar-Dûn com ~50 ms de script próprio, que ainda dá para fatiar.
- Fechar de verdade a meta de 50 ms exige medir num player de desenvolvimento com GPU (não feito aqui: sem build).

## t564u — picos do jogo sob o vídeo (medição r13c, volta 2 quente; editor batch + llvmpipe)

Cada frame > 50 ms leva um rótulo `PD|volta|fase|vid|etapa da transição|passo do init` e uma categoria
(`/var/tmp/dream_caps/path_r13c_profile.txt`, topo): **JOGO** = o que sobra tirando editor e GPU de software passa de
50 ms; **SÓ-EDITOR** = EditorLoop, Mono.JIT, OnValidate, compilação de shader, static batching do OnProcessScene;
**SWRAST** = CPU esperando o llvmpipe (Graphics.Blit, render de câmera).

| volta 2, frames > 50 ms | JOGO | SÓ-EDITOR | SWRAST |
|---|---|---|---|
| com o vídeo na tela (vid=1) | **0** (antes: 3, de 50–72 ms) | 4 | 3 |
| sem vídeo (vid=0) | 2 (limpeza de assets depois do fade, 63–77 ms) | 0 | 1 (1º render do palco, depois do overlay) |

Volta 2, vídeo na tela: pior frame de jogo = 43 ms (SWRAST 50.6 ms: RT do palco + Blit). Init de Khar-Dûn, pior frame
= 38 ms (stage.rt). Gate (1º frame do sonho) 27 ms; Fade 27 ms.

Só-editor / swrast listados à parte (ficam): EditorLoop 129–153 ms (show/load), Mono.JIT 61 ms, static batching do
OnProcessScene 10 ms no frame de ativação (no player vem pronto do build), Blit da nebulosa 65–71 ms (a nebulosa é o
próprio loading aqui, porque não há MP4 em StreamingAssets/Videos/Loading).

O que mudou:
1. Passo de ~50 ms do startup = bake por pixel do minimapa (`KharDunHudMinimap.BakeBase`). Agora `RebakeSliced`
   ≤ 4 ms/frame (teste: bake em pedaços == bake inteiro). Party: UI montada um painel por frame. Palco: RT MSAA num
   frame próprio.
2. Nada de unload síncrono sob o vídeo: o `Resources.UnloadUnusedAssets` da troca aditiva roda depois que o loading
   fechou e o fade terminou (se outra transição vier antes, roda no começo dela, antes do overlay). O GC gerenciado já
   é incremental (`gcIncremental: 1`); o GC de assets (`GC.MarkDependencies`) não tem modo incremental, por isso foi
   adiado. As texturas do cursor são pedidas de forma assíncrona e mantidas vivas (o `Resources.Load` síncrono no meio
   do loading esperava a fila: 18–20 ms).
3. Com o overlay opaco, nada do mundo é desenhado: as câmeras da cena que sai são desligadas, os Canvas raiz dela são
   desativados e os Canvas raiz da cena que entra são desligados conforme ela os cria. Tudo volta um por frame, ainda
   sob o overlay, antes do fade. Com vídeo, a nebulosa fica no quadro pré-renderizado no Show e só anima quando ela é o
   loading.
4. O 1º render da StageCamera só acontece depois que o overlay fecha.

A volta 1 (fria) ainda tem frames grandes de 1ª execução (UITK/fonte/JIT no HUD, 1º render). Parte deles o
classificador ainda chama de JOGO, porque os marcadores do editor não aparecem na hierarquia sem deep profile. A meta
é a volta 2. Os números de player com GPU real são validados na integração, no PC do Mayke.
