# DS-15 — Round 7 (2026-12-06, UTC-3)

## Item E — skillchain nas skills de classe
- Novo `Core/Combat/FFXI/ClassSkillChainRules.cs`: propriedade de skillchain derivada do elemento da skill
  (Fire→Liquefaction, Ice→Induration, Wind→Detonation, Earth→Scission, Lightning→Impaction, Water→Reverberation,
  Light→Transfixion, Dark→Compression, Cosmic→Gravitation+Fragmentation, Physical→Scission+Detonation; básico só a primária).
  Janela de chain 4 s (fecha na hora), janela de Magic Burst 5 s, MB ×1.30 (não vale para o ataque básico).
- `KharDunWorldCombatController.SkillEffects.cs`: estado de chain por inimigo, aplicado em `ApplyLedgerPart` após o dano
  (ignora cura/buff), popups "Magic Burst!" / "Skillchain: <nome>!", golpe que fecha vira crítico, evento `SkillchainFormed`.
- Testes `ClassSkillChainRulesTests` (4).
- **Por quê (2 linhas):** propriedade por elemento cobre todas as classes e skills futuras sem tabela por skill (zero manutenção, previsível pro jogador);
  janela de 4 s com fechamento instantâneo + burst de 5 s casa com combate de ação em tempo real (os 8 s/atraso de 3 s do FFXI ficam lentos e pouco responsivos).

## Item A passo 2 — HumanoidFootPlanting (biped)
- `ToePivotFlatRef`: pivô calcanhar/dedo escolhido pela altura do tornozelo acima do mínimo de pé chato (contínuo nos dois sentidos).
- `LockYawEnabled` + soltura: o pé plantado mantém a guinada do momento da trava; o peso cai a 0 em 0,12 s na fase de dedo (gira em torno do dedo fixo, sem estalo).
- `ToeDownPivot`: aterrissagem de ponta (backstep) → pivô no dedo quando o pé aponta abaixo do chato (> 0,012·hipH).
- `LockGateByContact`: a trava engata por min(vel. tornozelo, vel. dedo) do clip (pouso de ponta com tornozelo rápido).
- `PivotMode` 1 (pivô por contato) testado e pior → padrão 0.
- Captura (mediana/p90 m/s, loco5 → r7):
  hero walk 0.087/0.236 → 0.027/0.159 · diagonal 0.000/0.344 → 0.000/0.083 · backdiag 0.067/0.474 → 0.000/0.031 · backstep 0.105/0.730 → 0.012/0.146
  cavern walk 0.085/0.228 → 0.033/0.236 · jog 0.012/0.309 → 0.000/0.297 · diagonal 0.000/0.486 → 0.000/0.096 · backdiag 0.077/0.431 → 0.000/0.060 · backstep 0.085/0.613 → 0.011/0.079
- Único p90 levemente pior: cavern walk 0.228 → 0.236 (mediana caiu 61%; piores amostras são quadros de saída de dedo com ~50° de guinada no clip/alcance do IK).
- Captura completa (r7/full): lobo, stagger, legacy, caranguejo idênticos ao loco5.

## Item 2 — mechanical_dragon (Hidra): pesos + trava de pé
- Script `BlenderSource/Scripts/locomotion_rigs/fix_mechanical_dragon.py` (fix técnico, sem arte nova; a malha é assimétrica — escultura
  em meio-passo, espelho não serve → repintura por posição):
  1. peso total de perna de cada vértice vai para a perna do seu lado/metade (antes: dianteira esquerda com 15–36% de Leg_BL);
  2. canela/pé sem peso do corpo (traseira direita tinha 11–30% de Tail_1/Tail_2 na sola — o rabo animado arrastava o pé):
     abaixo de z 0,45 tudo na perna, rampa até 0,65;
  3. ossos novos `Leg_X_Lower` (joelho→tornozelo) e `Leg_X_Foot` (tornozelo→dedo) filhos de `Leg_X`; split 1/d⁶ e sola 100% no Foot.
  Export com `FBX_SCALE_UNITS` (UnitScaleFactor 100, 24 fps, como o original); clips "HydraArmature|<Clip>" → `takeName` no .meta.
- Catálogo: spec `Leg_FL_Lower` (4 pernas, AnkleH 0,09, pelve Torso).
- Captura (MonsterLegCapture, mediana/p90 m/s): antes (clip) chase 4,19/6,41 → depois 0,000/0,000 em chase, backstep, strafe, turn, chase_max (IK err ≤ 0,088 m).
  Iterações: só repintura 0,102/0,837 (pé traseiro dir. preso ao rabo) → sem peso do corpo 0,184/0,410 (sola meio na canela) → sola rígida 0/0.

## Item 3 — Colosso Subterrâneo: rig por script + trava de pé
- `BlenderSource/Scripts/locomotion_rigs/rig_colosso_subterraneo.py` (sem arte nova): malha estática ganhou `ColossoSubterraneo_Armature`
  — Hips → Spine → Chest → Neck → Head e UpperLeg → LowerLeg → Foot .L/.R com juntas tiradas da geometria (quadril z 0,70, joelho 0,39,
  tornozelo 0,13); braços no Chest; skin 1/d⁴ por região + suavização; sola 100% no Foot. Export UnitScaleFactor 100, texturas embutidas
  como no original; .meta (Generic, sem clips) inalterado. QA: r7/colosso/qa_{rest,pose}_{front,side}.png.
- Catálogo: spec `ColossoSubterraneo_Armature` (2 pernas, AnkleH 0,13, pelve Hips).
- Código: `ProceduralRiglessGait.WantsGait` → false quando há spec no catálogo (antes o "salto" de malha sem clip também mexia/escalava o
  nó do esqueleto por cima do IK: p90 3,5); `ProceduralQuadrupedRig` abaixa a pelve também sem clip (pernas esticadas no bind não
  alcançavam passo nenhum: backstep 0,334/1,092, IK err 0,08).
- Captura: chase/backstep/strafe/turn/chase_max 0,000/0,000 (IK err ≤ 0,007 m).
- Observação: na captura a malha sai branca — o .fbx original também não tem .fbm extraído no projeto; material segue o mesmo caminho do original.
- `MonsterLegCapture`: nome de sheet com "/" → "_", log `[R5Sig]` (assinatura de malha) e diagnóstico opcional `PD_R5_DIAGBONE`.

## Regressão (r7_f1, 20:10 UTC-3)
- 16 monstros do f1 + dragão + colosso: 90 linhas dentro da meta (≤0,1/≤0,3), nenhuma pior que o f1 do round 6.
- MonsterStrideTable: chave do dragão 20262 → 20214 vértices (mesmo Walk, mesmo valor).

## Regressão final (20:21 UTC-3)
- Captura de locomoção completa (r7/final) = r7/full: 0 piores (lobo, stagger, legacy, caranguejo inalterados vs loco5).
- EditMode: 1256 / 1231 / 25 falhas — mesmo conjunto do baseline; os 4 testes novos de skillchain passam.
- LocomotionAndCombatTimingVerificationRunner: exit 0.
- Sem build, sem push.

## Colosso: "branco" na captura — verificado (20:24 UTC-3)
- `ColossoVisualCapture` (editor): Cenário C, socket `Socket_Boss_ColossoSubterraneo`, luz da cena; FBX pré-rig (cópia só no overlay) × rigado,
  cru e pelo caminho de material do jogo (`KharDunMonsterVisuals` → `Prop_boss_colosso_subterraneo.mat`).
- Malha: pré 19 402 vértices × rigada 19 415 (costuras de normal); UV0 presente nas duas, mesmo intervalo 0..1; sem UV1 e sem cores de vértice em
  **nenhuma** das duas (o original já não tinha); 1 submalha, mesmo material importado `Material_0.005`.
- O branco é do import cru — igual no FBX original (material importado sem textura). No caminho do jogo as duas saem com
  `boss_colosso_subterraneo_albedo` e ficam iguais. Nada perdido → sem correção no asset.
- Imagem antes/depois: /var/tmp/locomotion_caps/r7/colosso/vis/colosso_before_after.png (pre_raw, rig_raw / pre_game, rig_game).
