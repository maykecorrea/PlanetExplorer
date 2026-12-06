# Passe de arte AAA + performance — Mundo dos Sonhos (notas vivas)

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
- Fonte `LegacyRuntime`: frio só no teste; no fluxo real o HUD já a carregou.

## Slots de arte (base para a arte do Mayke)
- [x] `DreamAssetSlots`: `Resources/DreamAssets/{Models,Materials,VFX,Sky}/[Fase/]<Slot>` → usa o arquivo se existir, senão placeholder;
  LoadAsync no passo "slots" da montagem (<8 ms medido). Peças do kit, props procedurais (renderer do placeholder desligado,
  colisor fica), materiais, skybox, VFX (poeira ×2, fogueira).
- [x] `DreamAssetsImporter` (menu sob demanda, **não** AssetPostprocessor — um postprocessor novo reimportaria o projeto inteiro):
  import padrão, validação por fase com checagem de tamanho, dump de placeholders (batch).
- [x] Teste `DreamAssetSlots_FallBackToPlaceholders_AndResolveTierFirst`.

## Falta
- [ ] Herói: `SpawnOrReplaceRuntimeHero` (código compartilhado) ainda 145–200 ms num frame (prep 46–60, clips 68–70, arma 57 —
  `HeroRuntimeSpawnAndLocomotion.LastSpawnTimings`). Dividir exige fatiar a função compartilhada (fica para decisão).
- [ ] Fonte `LegacyRuntime` fria (111–1028 ms no harness): no fluxo real o próprio loading (`MapTransitionLoadingController`)
  já usa essa fonte antes do sonho montar, então ela chega quente; no harness o sonho é aberto direto.
- [ ] Preload KharDun: chamada 3.4–6.4 ms; 1º frame 231–381 ms (VaelMora: 33 ms) — só-editor (integração de assets não empacotados).
- [x] Suíte completa final (r9, 934204db): 1260 testes, 25 falhas, todas do baseline; 0 novas (o retrato do Valerius passou desta vez).
