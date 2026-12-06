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

## Cavern Stone Monster (task 2)
- 394152d2: FBX recomposto em T-pose (Blender, `build_cavern.py`), pesos refeitos, UnitScaleFactor=100; meta humanDescription vazio (Unity regenera).
- Em andamento: emissão ciano nos veios (cavern_stone_monster_emission.png + material), MonsterEmberGlow por perfil (Colosso = lub-dub 48 bpm carmesim; Caverna = respiração 5,2 s ciano), testes CavernStoneMonsterGlowAndRigTests, captura genérica (CRUST_CAP_SPECIES), run `unity_chain_cavern.sh cav1`.
- Falta: auditoria dos outros FBX, rerun do verificar_locomocao (DS-15), nota para DS-68.
