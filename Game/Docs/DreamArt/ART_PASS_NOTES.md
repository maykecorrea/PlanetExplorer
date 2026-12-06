# Passe de arte AAA + performance — Mundo dos Sonhos (notas vivas)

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

## Medições (editor, batchmode)
- Passe 2: chamada StartParked = 4.65 ms (KharDun) / 8.53 ms (VaelMora). 1º frame durante: 235.6 ms (KharDun) vs 33.3 ms (VaelMora)
  → custo proporcional à cena parqueada = integração de cena no editor (assets não empacotados); só-editor.
- Montagem do sonho (play): 38 frames, trabalho 2.18 s, maior unidade = "actors" 1.86 s (instanciação do herói + upgrader de
  materiais + compilação de variantes de shader na 1ª vez no editor). Passe 3: atores divididos em unidades/frames separados com tempo por ator no log.
- EditMode (teste de orçamento): maior unidade "portals" 533 ms → passe 3 subdivide (mesh/particles/label/teleporter) para achar o culpado.

## Falta
- [ ] Passe 3: recapturar, revisar sheets (Pesadelo ainda lavado de vermelho no chão; ilhas com fundo muito preto).
- [ ] Repartir a maior unidade restante (>4 ms) se não for só-editor.
- [ ] Suíte EditMode completa (esperado 26 falhas do baseline).
- [ ] Atualizar `Docs/DREAM_WORLD.md` com resumo final.
