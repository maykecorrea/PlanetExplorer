# Round 6 (branch anim/locomotion-0612 = DS-15) — 2026-12-06, a partir de 18:00 (UTC-3)

## Item 1 — captura de editor com sola pela cadeia da perna (como em Play)
- `LocomotionFootSlideCapture.CaptureWolf`: sola = vértices com osso dominante (maior peso) sob `Leg_{FL,FR,BL,BR}_Upper`,
  3% mais baixos de cada perna (antes: mais baixos de cada quadrante). Cadeia c = perna c do rig (sem permutação). Vale para
  antes e depois. Os outros 7 (MonsterLegCapture) já mediam pela cadeia — iguais (c1 = b1).
- **Correção da nota do round 5:** a explicação "a sola por quadrante media canela" estava errada. Com a sola por cadeia o
  número do editor quase não mudou (chase p90 1,436 → 1,434). Diagnóstico com osso do pé + pé do planner por quadro (loco2):
  no fim do balanço a perna NÃO alcançava o pouso (erro do IK 0,03–0,07 m nos 2 quadros finais) e o tornozelo "chegava" no
  1º quadro apoiado (2,3 m/s, depois 0,6). Depende da fase do quique do clip Run em relação ao pouso (a 4,5 m/s acontece,
  a 5,6 m/s quase não — Play tinha um resto de 0,3–0,5 m/s no pouso com erro 0,011). Com abaixar 0,30 sobrava altura; com
  0,12 a margem acabou. Era real no jogo em algumas velocidades, não artefato da captura.
- Correção (ProceduralQuadrupedRig, rig de esqueleto com pelve): **abaixar por alcance** — se no quadro anterior alguma perna
  não alcançou o alvo, a pelve desce esse tanto (×1,25) rápido (6 L/s), segura 0,6 s sem erro e volta devagar (0,35 L/s);
  teto 0,18 L. Também saiu a exigência de `Animation.isPlaying` para abaixar (o guarda no espaço local já impede acumular).
  O visual da corrida continua o de 0,12 (cabeça 0,76 → 0,54 em Play; antes 0,56).
- Resultado editor (r6/loco4 vs round 4 r5/wolfreg): besta chase 0,001/0,005 (era 1,434 com 0,12; 0,002/0,005 no round 4),
  backstep 0,001/0,004, strafe 0,001/0,004, turn 0,001/0,004. Nenhuma outra linha mudou (herói, cavern, slag legado,
  caranguejo, stagger idênticos). Linhas "before" da besta variam na 3ª casa (sola nova, sem IK).
- Os outros 7 (MonsterLegCapture c2 vs b1): iguais, exceto shroom_warden turn p90 0,225 → 0,021 (melhorou: o abaixar por alcance
  também age no rig dele). Meta ≤0,1/≤0,3 em todos os 8.
- Play (r6_play2): deslize do osso 0/0 nos 3 cenários, sola da malha p90 0,004. No empurrão o corpo agacha mais
  (pelve 0,58 → 0,37 em 5 quadros, volta em ~1 s): lê como "firmar" contra o golpe.

## Item 2 — besta cinza nas capturas
- MonsterMaterialAudit (r6/mat/audit.txt + render): o FBX cru tem 3 materiais URP/Lit sem textura (Basalt and Magma
  branco + 2 Magma Vent) — igual no FBX ORIGINAL de antes do rig (f42eb70a^, testado no overlay e apagado depois).
  No jogo os dois caminhos de spawn (sockets L289 e pool do DarkSpawn) chamam `ApplyKharDunMonsterTexturesIfUntextured`, que põe
  `Prop_monster_besta_crosta` (albedo 2048 + normal); o rig (Attach) mantém. Era só a captura (não chamava isso).
  Agora a captura em Play e a LocomotionFootSlideCapture usam o mesmo material do jogo. Nada a corrigir no jogo.

## Item 3 — escopo DS-15 relido (notas R1–R6 + COORDINATION + audit.csv): o que falta
Já feito: besta (rig esquelético, foot lock, Play), caranguejo, 7 monstros R5, IK de chão humanoide (GroundAdapt),
pets com passada medida (MonsterStrideTable), planta e wyvern (R3), passada do chefe caranguejo, olho abissal (hover),
verificação de timing de combate (runner exit 0), flinch suave da besta.

Pendências, em ordem de execução (um commit por item):
- B. 10 monstros do roster sem medição de backstep/strafe/turn: obsidian_hound, eclipse_hollow_knight, anu_titan,
  iron_general, void_beetle, abyssal_paladin, mecha_flamingo, mecha_bee, mechanical_dragon, mecha_raccoon
  (MonsterBattleLogicSystem; paladin e dragon também no Chapter01/GameSession). Medir (r6_cap_d1) e pôr IK de catálogo
  onde passar da meta, como no R5.
- A. Herói e humanoides (cavern, inimigos, companheiros) acima da meta andando (herói forward 0,115/0,411, jog 0,157/0,518,
  backstep 0,109/0,923, diagonal p90 0,415, backdiag 0,486, strafe 0,336, walk 0,251; cavern parecido). Turn e uneven ok.
  Trabalho: trava de apoio / stride warping no HumanoidFootPlanting sem piorar nada.
- C. Voadores (mecha_bee, mechanical_dragon): tratamento de hover (sem pé no chão) — depende do resultado de B.
- D. Colosso Subterrâneo: lacuna de arte (precisa de rig de artista, nunca locomove). Fora de alcance sem asset — bloqueado.
- E. Combate AAA / skillchain: o runner de timing passa; o skillchain é pergunta aberta para o Mayke
  (COMBATE_DIABLO_PLANO.md). Não achei texto escrito do ticket DS-15 na máquina — precisa de decisão.

### Item B — monstros do roster (r6_cap_d1 = antes de todos: todos deslizam na velocidade do corpo, ex. chase med ≈ 4,5 m/s)
Infra (commit anterior): FootFollow = ossos que seguem o pé sem serem filhos (robôs: Foot.L/R solto na armature; dedos irmãos).

## Abyssal Paladin (bípede digitígrado) — captura e1
Cadeia l/r.thigh → shin → foot (tornozelo a 0,586 m: AnkleH medido), dedo filho travado no apoio. Abaixar 0,15. Contact sheet: /var/tmp/locomotion_caps/r5/contact_monster_abyssal_paladin.png (pernas no chão, passada normal).

| cenário | antes med/p90 (m/s) | depois med/p90 | passos | IK erro máx (m) |
|---|---|---|---|---|
| chase | 3.753/8.461 | 0.000/0.000 | 20 | 0.000 |
| backstep | 2.443/6.412 | 0.000/0.000 | 15 | 0.000 |
| strafe | 2.583/4.008 | 0.000/0.000 | 12 | 0.000 |
| turn | 1.528/2.636 | 0.000/0.000 | 10 | 0.000 |
| chase_max | 4.652/9.359 | 0.000/0.000 | 22 | 0.000 |

## Obsidian Hound (anda em 2 pernas) — captura e2
Cadeia Bone.009 → .010 → .011 (dedo irmão .012 segue o pé: FootFollow). Pelve = armature Esqueleto.003. Abaixar 0,15. Contact sheet: /var/tmp/locomotion_caps/r5/contact_monster_obsidian_hound.png.

| cenário | antes med/p90 (m/s) | depois med/p90 | passos | IK erro máx (m) |
|---|---|---|---|---|
| chase | 4.502/7.667 | 0.048/0.061 | 23 | 0.000 |
| backstep | 2.541/5.368 | 0.022/0.029 | 15 | 0.000 |
| strafe | 2.349/3.930 | 0.014/0.020 | 15 | 0.000 |
| turn | 2.016/2.705 | 0.016/0.022 | 15 | 0.000 |
| chase_max | 5.403/8.547 | 0.060/0.076 | 24 | 0.000 |

## Mecha Bee (robô) — captura e3
UpperLeg → LowerLeg → LowerLeg_end; Foot.L/R solto na armature segue a ponta (FootFollow). O Walk traz FK sem o IK do Blender assado (pernas abertas/esticadas no clip) → BindPoseLegs: coxa/canela partem do bind (joelho para a frente, como no Idle). Sem isso o corpo "deitava". Anda no chão (não é voador no clip): o item C (hover) não se aplica à abelha. Contact sheet: /var/tmp/locomotion_caps/r5/contact_monster_mecha_bee.png.

| cenário | antes med/p90 (m/s) | depois med/p90 | passos | IK erro máx (m) |
|---|---|---|---|---|
| chase | 2.098/6.735 | 0.000/0.000 | 23 | 0.000 |
| backstep | 0.941/3.524 | 0.000/0.000 | 15 | 0.000 |
| strafe | 2.039/2.666 | 0.000/0.000 | 15 | 0.000 |
| turn | 2.297/3.332 | 0.000/0.000 | 15 | 0.000 |
| chase_max | 2.879/8.103 | 0.000/0.000 | 24 | 0.000 |

## Mecha Flamingo (robô) — captura e3
Mesmo rig dos robôs (FootFollow + BindPoseLegs). Sem BindPoseLegs o chase dava p90 0,64 (joelho invertendo). Contact sheet: /var/tmp/locomotion_caps/r5/contact_monster_mecha_flamingo.png.

| cenário | antes med/p90 (m/s) | depois med/p90 | passos | IK erro máx (m) |
|---|---|---|---|---|
| chase | 2.907/6.726 | 0.019/0.038 | 24 | 0.000 |
| backstep | 1.454/4.298 | 0.020/0.032 | 15 | 0.000 |
| strafe | 2.106/3.356 | 0.013/0.040 | 15 | 0.000 |
| turn | 3.412/4.639 | 0.016/0.028 | 15 | 0.000 |
| chase_max | 3.339/8.040 | 0.021/0.039 | 24 | 0.000 |

## Mecha Raccoon (panda-vermelho, robô) — captura e3
Mesmo rig dos robôs (FootFollow + BindPoseLegs). Contact sheet: /var/tmp/locomotion_caps/r5/contact_monster_mecha_raccoon.png.

| cenário | antes med/p90 (m/s) | depois med/p90 | passos | IK erro máx (m) |
|---|---|---|---|---|
| chase | 1.647/3.679 | 0.000/0.000 | 24 | 0.000 |
| backstep | 1.582/3.732 | 0.000/0.000 | 15 | 0.000 |
| strafe | 5.633/6.395 | 0.000/0.000 | 15 | 0.000 |
| turn | 3.799/7.616 | 0.000/0.000 | 15 | 0.000 |
| chase_max | 0.774/4.579 | 0.000/0.000 | 24 | 0.000 |

## Anu Titan — captura e2
Cadeia coxa .018/.043 → canela .019/.044 → pé .020/.045 (asa do quadril .017 fica com o clip); 3 dedos irmãos seguem o pé (FootFollow). Pelve = Esqueleto.007. Contact sheet: /var/tmp/locomotion_caps/r5/contact_monster_anu_titan.png.

| cenário | antes med/p90 (m/s) | depois med/p90 | passos | IK erro máx (m) |
|---|---|---|---|---|
| chase | 4.587/5.557 | 0.002/0.003 | 24 | 0.000 |
| backstep | 2.490/3.294 | 0.000/0.001 | 15 | 0.000 |
| strafe | 1.814/2.378 | 0.000/0.001 | 15 | 0.000 |
| turn | 1.819/2.277 | 0.001/0.001 | 15 | 0.000 |
| chase_max | 5.486/6.453 | 0.002/0.003 | 24 | 0.000 |

## Iron General — captura e2
Cadeia coxa .006/.027 → canela .007/.028 → pé .008/.029 (dedos filhos, travados no apoio). Pelve = armature Esqueleto. Contact sheet: /var/tmp/locomotion_caps/r5/contact_monster_iron_general.png.

| cenário | antes med/p90 (m/s) | depois med/p90 | passos | IK erro máx (m) |
|---|---|---|---|---|
| chase | 4.691/5.576 | 0.000/0.000 | 24 | 0.000 |
| backstep | 2.846/3.711 | 0.000/0.000 | 15 | 0.000 |
| strafe | 2.073/3.838 | 0.000/0.000 | 15 | 0.010 |
| turn | 3.120/3.676 | 0.000/0.000 | 16 | 0.000 |
| chase_max | 5.523/6.453 | 0.000/0.000 | 24 | 0.000 |

## Void Beetle (6 patas, trípodes) — captura e3
Coxa → tíbia → ponta por pata (FL, FR, ML, MR, BL, BR; grupos FL+MR+BL / FR+ML+BR), ponta irmã segue (FootFollow). No strafe a pata da frente pousava 2–3 cm aquém do alvo (fora do alcance) e escorregava até ele no quadro seguinte (p90 1,59); com o Replant (infra) ela fica onde tocou: 0,002/0,005. Contact sheet: /var/tmp/locomotion_caps/r5/contact_monster_void_beetle.png.

| cenário | antes med/p90 (m/s) | depois med/p90 | passos | IK erro máx (m) |
|---|---|---|---|---|
| chase | 4.500/4.549 | 0.002/0.013 | 132 | 0.019 |
| backstep | 2.350/2.352 | 0.001/0.002 | 102 | 0.020 |
| strafe | 1.800/1.931 | 0.002/0.005 | 105 | 0.101 |
| turn | 1.138/1.896 | 0.002/0.005 | 90 | 0.041 |
| chase_max | 5.400/5.449 | 0.002/0.015 | 132 | 0.019 |

## Eclipse Hollow Knight — captura e2
Thigh → Shin, sola na ponta da canela (IKTip, TipLocal medido; sem repeso da sola — o .fbx não tem Read/Write e a meta já passa: strafe 0,088/0,128 é o pior). Contact sheet: /var/tmp/locomotion_caps/r5/contact_monster_eclipse_hollow_knight.png.

| cenário | antes med/p90 (m/s) | depois med/p90 | passos | IK erro máx (m) |
|---|---|---|---|---|
| chase | -/- | 0.023/0.047 | 24 | 0.000 |
| backstep | -/- | 0.022/0.049 | 15 | 0.024 |
| strafe | -/- | 0.088/0.128 | 15 | 0.038 |
| turn | -/- | 0.020/0.067 | 11 | 0.021 |
| chase_max | -/- | 0.033/0.055 | 24 | 0.000 |


### Item A (passo 1) — herói / humanoides: trava de apoio (HumanoidFootPlanting)
Diagnóstico (captura nova biped_frames.csv por quadro: trava, peso, deriva, velocidade do pé do clip): ~85% dos quadros
> 0,3 m/s eram com a trava já inteira (lockW = 1). Duas causas:
1. Saída do passo (calcanhar subindo): a ponta travada era puxada a cada quadro para a ponta que gira com o clip
   (`Lerp(heelToe, lockToe, w)` com 0 < w < 1) → dedos varrendo o chão 0,1–0,4 m/s. Agora congela: com o calcanhar
   apoiado a ponta acompanha; quando ele sobe, a ponta fica e o tornozelo vai para onde ela manda (sem salto na troca).
2. Pouso: a trava entrava em rampa de 0,06 s com o pé do clip ainda a ~1,3 m/s → 0,3–0,5 m/s nos 3–4 quadros do pouso.
   Andando (não no empurrão) a trava entra inteira no quadro em que engata — a posição travada é a do clip naquele quadro,
   então não salta (`InstantMoveLock`).
Testados e descartados (piores): troca calcanhar/ponta pelas alturas mínimas (r6/loco6), congelar a ponta com o tornozelo
em rampa (loco7), congelar sem a entrada imediata (loco8).

| herói (med/p90 m/s) | round 4 | agora (r6/loco5) |  | cavern | round 4 | agora |
|---|---|---|---|---|---|---|
| walk | 0.057/0.251 | **0.087**/0.236 | | walk | 0.089/0.437 | 0.085/0.228 |
| forward | 0.115/0.411 | 0.026/0.215 | | forward | 0.076/0.466 | 0.032/0.277 |
| jog | 0.157/0.518 | 0.041/0.290 | | jog | 0.089/0.530 | 0.012/0.309 |
| speedx1_3 | 0.093/0.349 | 0.033/0.165 | | speedx1_3 | 0.071/0.394 | 0.031/0.166 |
| diagonal | 0.097/0.415 | 0.000/0.344 | | diagonal | 0.087/0.510 | 0.000/0.486 |
| backdiag | 0.077/0.486 | 0.067/0.474 | | backdiag | — | (ver measure) |
| backstep | 0.109/0.923 | 0.105/0.730 | | backstep | 0.107/0.628 | 0.085/0.613 |
| strafe | 0.046/0.336 | 0.032/0.151 | | strafe | 0.049/0.363 | 0.040/0.148 |
Piorou 1 número: mediana do walk do herói 0,057 → 0,087 (ainda ≤ 0,1; p90 melhorou). Por quadro o walk é igual ou melhor
na saída do passo do pé esquerdo, mas no direito o tornozelo comandado pela ponta congelada estica a perna de trás (0,03–0,06
em vez de 0,005–0,04) — é o preço do item 1 acima; as alternativas que evitam isso pioram todo o resto.
Ainda fora da meta (p90 > 0,3): diagonal/backdiag/backstep (herói e cavern) e jog do cavern (0,309). No backstep o pé pousa de
ponta e o pivô (que supõe calcanhar primeiro) não entra — próximo passo do item A.

### Item B — Mechanical Dragon: BLOQUEADO (asset)
Hidra de 4 patas com cada pata em 1 osso só (Leg_FL/FR/BL/BR). Tentado como o escorpião (ilhas da malha no chão → osso
próprio; precisa de Read/Write): a malha tem 6 ilhas no chão e o skin está quebrado — a pata traseira esquerda não toca o
chão na pose de bind e a ilha mais perto dela tem peso dominante no Leg_FL (34%); as solas misturam patas (FL 72% / BL 15% /
FR 14%). No jogo essa pata deve se mover junto com a da frente. Precisa de reskin no Blender (artista) — mesma categoria do
Colosso Subterrâneo. Tudo revertido (spec, Read/Write no .meta, agrupamento de ilhas por osso): árvore limpa.
Medida "antes" (d1): chase 4,43/5,62, backstep 2,26/3,50, strafe 1,87/2,66, turn 2,09/3,96.

### Item C — voadores: não se aplica
A abelha anda no chão (pernas animadas no Walk, toca o chão; IK feito acima) e o dragão é uma hidra de 4 patas.
Os voadores reais (olho abissal, wyvern) já foram feitos nos rounds anteriores.

### Regressão final com todo o código do round 6 (6 dez, 18:51–18:57 UTC-3, HEAD ebbc47c5)
- MonsterLegCapture f1 (`r5/metrics_f1.csv`), 16 monstros × 5 cenários = 80 linhas "after": todas dentro da meta
  (mediana ≤ 0,1, p90 ≤ 0,3). Nenhuma piorou (> +0,005) em relação à última referência de cada uma (c2 para os 7 do R5,
  e1–e6 para os novos). Replant, BindPoseLegs e FootFollow não afetaram os monstros do R5.
- LocomotionFootSlideCapture loco9 = loco5 (58 linhas, nenhuma mudou). Contra loco4 (round 4), a única piora continua
  sendo hero walk mediana 0,057 → 0,087 (p90 0,251 → 0,236), já registrada no item A.
- Besta em Play (r6_play3 contra r6_play2): med/p90 = 0 nos três cenários. Pico do chase 1,018 → 0. Pico do push
  5,33 → 5,04, que é o empurrão (knockback), não deslize.
- Verify runner LocomotionAndCombatTimingVerificationRunner: exit 0.
- EditMode r6_editmode.xml: 1252 / 1227 / 25 falhas. Mesmo conjunto do baseline editmode_r4b (nenhuma nova, nenhuma corrigida).
- COORDINATION.md atualizado com os arquivos compartilhados tocados no round 6.

### Ainda falta no DS-15 (fora deste round)
- A, passo 2: backstep (pé pousa de ponta e o pivô não entra), diagonal/backdiag p90 0,34–0,49 e cavern jog p90 0,309.
- Assets: mechanical_dragon (skin) e Colosso Subterrâneo (sem rig) → precisam de re-export/rig no Blender.
- E (skillchain/sincronia com combate): depende de decisão do Mayke.
