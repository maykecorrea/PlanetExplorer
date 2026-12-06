# fix/crust-colossus — estado (base df1de274, nada empurrado, sem build)
Monstro: Colosso de Pedra da Crosta (`monster_colosso_pedra_general`). Pedido [pt535u]: luz no coração + ranhuras; corpo deformado.

## Causa da deformação
O FBX original tinha a MALHA em A-pose (braços ~45° p/ baixo, só 8,9 mil vértices, pesos de braço ruins) mas o ESQUELETO em T (braço 0°,
antebraço -16°). Os clipes Mixamo (retarget Humanoid) giram os ossos a partir do T → a malha em A "arrasta"/estica os braços (lâminas).
## Correção (Blender, /var/tmp/crust_work/build.py → out/monster_colosso_pedra_general.fbx)
Malha original recomposta em T-pose (19,4 mil vértices), esqueleto T refeito, pesos de braço novos por classificação geométrica,
export com FBX_SCALE_UNITS (UnitScaleFactor=100, igual ao original => mesh.bounds em metros). .meta: humanDescription regenerada pelo Unity.
## Luz
- Material: emissão HDR (`_EmissionColor` 3.2) + mapa `monster_colosso_pedra_general_emission.png` (fissuras + coração).
- `MonsterEmberGlow` (Presentation): pulso lub-dub 48 bpm no emissivo (MPB) + 1 point light no osso Spine2 (sem sombra), fade na morte.
- A luz se registra por REFLEXÃO em `KharDunEnvLight` (fx/env-lights-monsters) se o tipo existir (modo Steady, prioridade 2, corte 30 m): entra
  no orçamento Forward+; sem o tipo, funciona sozinha. `KharDunMonsterReadability` pula materiais de emissivo forte.
- Ganchos: KharDunWorldCombatController.cs (spawn + OnEnemyKilled) e .DarkSpawn.cs (AcquireWaveVisual). git merge-tree com fx/env-lights-monsters: limpo.
## Coordenação
- DS-15 (anim/locomotion-0612): avatar é Humanoid válido (isHuman) → HumanoidFootPlanting liga sozinho. Se os pés/dedos mapearem estranho,
  desligar FootPlanting.GroundAdaptEnabled/PinEnabled/StanceLockEnabled só para essa espécie, sem mexer no rig.
- DS-68 (postura/idles dos monstros): rig no T-pose; clipes de idle devem partir do T (braços do Colosso seguem o retarget Mixamo).
## Capturas / testes
Unity só via /var/tmp/crust_colossus_caps/unity_chain.sh <tag> (flock + overlay). Saída: out_<tag>/*.png + resumo.txt; logs/<tag>_tests.xml.
Testes EditMode: Tests/EditMode/CrustColossusGlowAndRigTests.cs (6/6 passam).
NOTA captura: em batch sem frames o skinning de GPU fica preso na 1ª pose → Shot() renderiza a malha assada (BakeMesh) num proxy.
## Resultado final
- Capturas finais: /var/tmp/crust_colossus_caps/out_run7/ (before_*/after_*), grade /var/tmp/crust_colossus_caps/before_after_grid.png
- EditMode completo (full1): 1227 testes, 26 falhas = as 25 do baseline + GemSocketRulesTests.ServerCatalogJson (overlay sem /Server; ambiental). CrustColossus*: 6/6.

## Cavern Stone Monster (task 2) — FEITO
Commits (um por etapa): 394152d2 FBX T-pose/pesos · 67bf3929 meta humanDescription regenerado (Unity, 22 ossos humanos) · ff4d9344 emissivo ciano HDR (mapa 2048 + material) · b916d29d MonsterEmberGlow por perfil + testes + captura genérica.
- Causa: igual ao Colosso (malha em A-pose sobre esqueleto em T) e pior: antebraço/lâminas pendurados a ~70° abaixo da horizontal a partir do cotovelo (x≈±1,45) e pesos das lâminas/placa em ossos de perna/cabeça. Os clipes Mixamo giram os ossos a partir do T → lâminas esticadas.
- Correção (Blender `/var/tmp/crust_work/build_cavern.py`): LBS A→T por envelope de ossos + classificação geométrica das regiões, ≤4 influências, UnitScaleFactor=100 (`export3.py`, FBX_SCALE_UNITS). 6537 vértices (7419 no Unity por split de UV), 22 grupos, altura 2,00 m, largura T 5,8 m.
- Brilho: cavern_stone_monster_emission.png (veios ciano, ~14% da textura) + _EmissionColor HDR (1.5,3.0,3.4). Perfil da Caverna: respiração lenta 5,2 s (swell suave + leve tremor), emissão 0,45–1,30, luz point ciano (0.18,0.85,1.0) 1,0–2,3, alcance 2,4 m, no peito (0,-0.20,1.45 da malha, Spine2). Colosso fica carmesim lub-dub 48 bpm → não é clone.
- Wave/DarkSpawn já chama AttachIfSupported por espécie (70% das ondas são cavern_stone_monster) → ganham brilho; objetos em pool (OnEnable zera _dying); luz entra no orçamento KharDunEnvLight por reflexão se existir (branch fx/env-lights-monsters).
- Testes: CavernStoneMonsterGlowAndRigTests (5) + CrustColossus* (6) passam; EditMode completo 1232 testes, 26 falhas = as 25 do baseline + GemSocketRules...ServerCatalogJson (sem /Server no overlay), nenhuma nova.
- Capturas: /var/tmp/crust_colossus_caps/out_cav3 (before_*/after_*), cavern_before_after_crop_grid.png, cavern_before_after_grid2.png.
- Auditoria dos outros FBX (Mixamo humanoide 78 ossos): scouts forte/fraco, dwarf_merchant, miner_a, scavenger_b renderizados em T/braços para baixo/guarda (`audit/aud_grid.png`): NÃO têm lâminas esticadas; só mantos/mangas do scavenger_b e dwarf abrem em "asas" no T-pose (drapeado de pano, não aparece em clipes de braço baixo) → sem alteração. Demais rigs não são Mixamo humanoide (clipes próprios).
- DS-15 (LocomotionFootSlideCapture.Run, HEAD e250dd6a deles, overlay próprio): FBX antigo reproduz exatamente o measure.csv deles; ver resultados no relatório final / loco/before2 x loco/after1. Stagger toe-foot: 0.000/0.184 → 0.000/0.998 (meta ≤0.1/≤1.5 ok). Escala normalizada por ScaleToHeight muda ~4% (altura medida 2,08 → 2,00).
