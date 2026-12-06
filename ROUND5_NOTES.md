# Round 5 — trava de pé + IK nos rigs dos 7 monstros do pack 2 (sem animação nova)

Medida: `MonsterLegCapture.Run` (Editor; Unity em background com o lock). Sola de cada perna = vértices mais baixos
(2,5% da altura) com peso dominante na cadeia da perna; deslize = velocidade horizontal do centróide da sola nos quadros
em que o pé está apoiado (com IK: `!Planner.IsSwinging`; sapo: fora do salto; antes: sola no chão). 60 fps, 1 s de
aquecimento fora da medida; chase 4,5 m/s, backstep −2,35, strafe 1,8, turn 150°/s, + chase_max 5,4 (maior MoveSpeed).
Saída: /var/tmp/locomotion_caps/r5/metrics_<tag>.csv, frames_<tag>.csv, skin_<tag>.txt, sheet/, contact_<modelo>.png.

## Por que não o stance lock "do herói" puro nos bípedes
O stance lock do HumanoidFootPlanting trava o pé quando o pé DO CLIP está quase parado no mundo (vAnim < 0,75·v + 0,1)
e precisa de Animator humanoide. Nesses FBX o Walk anda no lugar (pernas ±10–13°, e no reaper/venom as pernas nem são
animadas no Walk): o pé do clip anda junto com o corpo e nunca ficaria parado — a trava nunca engataria. Então os
bípedes usam o mesmo QuadrupedFootPlanner do lobo/besta com 2 grupos (um pé por vez) e a passagem direta do round 4
(StepInsteadOfSkid: o pé que passaria do alcance levanta na hora se o outro está no chão; com o outro no ar, segura a
trava até ele pousar) — é o "stance lock com handoff", dirigido pelo planner em vez do clip. Pin de guinada da pata e
passo quando a torção passa de 30° iguais aos do lobo.

## Infra (commits 397bbab6, 34d89ccb, d780356b, 25f2a21c)
- QuadrupedFootPlanner: N pernas (2..8), grupos alternados (4 = diagonais; 2 = um pé por vez); HomeSpeedMax;
  MaxReachOverride (alcance geométrico da cadeia).
- ProceduralQuadrupedRig.TryBuildFromSpec + MonsterLegRigCatalog: cadeias coxa→canela→pé por nome de osso; perna sem
  osso de pé ganha nó IKTip na ponta da canela; dedos/garras abaixo do pé na pose de bind enquanto apoiado; ossos da
  perna que o clip não anima voltam à pose de bind antes do IK (sem isso a torção acumulava e a perna entrava no corpo);
  tornozelo acima da sola (AnkleH) e ponta (TipLocal) medidos no editor — os bounds do renderer não servem (o
  anti-culling do MonsterAnimationController os expande: o reaper ficou com o pé 1,3 m acima do alvo na 1ª medida).
- MonsterAnimationController: monta o rig no Initialize (catálogo, só `Enabled`), IK no LateUpdate depois do clip.
  Stride warping: com IK o Walk toca em 1,0x (tronco/braços no tempo natural) e a passada escala no planner
  (StrideForSpeed: passada e cadência pela velocidade, limitadas ao alcance) — o teto de 1,75x não se aplica.
- Sola repesada (pedido "se a sola tiver peso da canela, refaça só esse peso"): em vez de reexportar os FBX (materiais
  embutidos + clips: risco de quebrar), `ReweightSoles` repesa SÓ os vértices da sola (faixa de 5% da altura acima do
  ponto mais baixo da perna; 100% até 60% da faixa, rampa até 0) para o osso do pé / IKTip numa cópia da malha
  (cache por malha). Precisa de Read/Write: MonsterModelImportPostprocessor forçava isReadable=false em todos os
  monstros — agora lista só slag_hound, shroom_warden, venom_stalker.

## Rift Reaper (bípede) — captura a7
Cadeia Bone.031→.032→.033 / .053→.054→.055 (garra .034/.035/.037 abaixo do pé, travada no apoio). Sola já no osso do
pé/garras (skin: Bone.035 49%, .037 44%, .036 4%, .034 3% — sem canela). Abaixar na corrida 0,15 da perna (0,30
deixava agachado demais no contact sheet). As pernas do Walk não são animadas: todo o passo vem do IK.
Contact sheet: /var/tmp/locomotion_caps/r5/contact_monster_rift_reaper.png.
| cenário | antes med/p90 (m/s) | depois med/p90 | passos | IK erro máx (m) |
|---|---|---|---|---|
| chase | 4.501/4.591 | 0.000/0.000 | 24 | 0.000 |
| backstep | 2.351/2.448 | 0.000/0.000 | 15 | 0.000 |
| strafe | 1.801/2.083 | 0.000/0.000 | 15 | 0.000 |
| turn | 3.376/3.562 | 0.000/0.000 | 17 | 0.000 |
| chase_max | 5.401/5.489 | 0.000/0.000 | 24 | 0.000 |

## Shadow Inquisitor — captura a8
Pela lista é bípede, mas o rig fica de pé em 4 patas de aranha até o chão (frente Bone.013→.020 / .040→.047, trás
.022→.029 / .031→.038; nenhum outro osso toca o chão) — então 4 pernas em pares diagonais (o mesmo planner, só os
grupos mudam). Cadeia: coxa .014/.041/.023/.032 → canela .015/.042/.024/.033 → pé .016/.043/.025/.034; dedos
(.017–.020, .026–.029...) travados no apoio (os de trás são animados no Walk). Sola: dedos 58–60% + 38–41% (sem canela).
Abaixar na corrida 0,15 (com 0,30 o corpo afundava e as patas abriam demais). Contact sheet:
/var/tmp/locomotion_caps/r5/contact_monster_shadow_inquisitor.png.

| cenário | antes med/p90 (m/s) | depois med/p90 | passos | IK erro máx (m) |
|---|---|---|---|---|
| chase | 4.500/7.472 | 0.002/0.003 | 40 | 0.000 |
| backstep | 2.350/5.377 | 0.001/0.002 | 30 | 0.000 |
| strafe | 1.800/5.593 | 0.001/0.002 | 24 | 0.000 |
| turn | 4.469/6.498 | 0.001/0.002 | 42 | 0.000 |
| chase_max | 5.400/8.244 | 0.002/0.004 | 44 | 0.000 |

## Shroom Warden (bípede) — captura a8
Cadeia Thigh→Shin, sem osso de pé: IKTip na ponta da canela (vértice mais baixo com peso dominante na canela).
Skin da sola: Shin 100% → sola repesada (60 vértices) para o IKTip — a sola fica rígida no pé travado em vez de girar
com a canela. Abaixar na corrida 0,30 (com 0,15 a perna não alcançava: backstep p90 0,96, turn 0,23→ falha).
O casaco (Coat.L/R) continua do clip. Contact sheet: /var/tmp/locomotion_caps/r5/contact_monster_shroom_warden.png.

| cenário | antes med/p90 (m/s) | depois med/p90 | passos | IK erro máx (m) |
|---|---|---|---|---|
| chase | 5.379/8.766 | 0.000/0.000 | 24 | 0.000 |
| backstep | 3.277/6.742 | 0.000/0.000 | 16 | 0.075 |
| strafe | 3.655/4.745 | 0.000/0.000 | 15 | 0.009 |
| turn | 2.381/3.389 | 0.000/0.225 | 15 | 0.072 |
| chase_max | 6.278/9.663 | 0.000/0.000 | 24 | 0.000 |

## Slag Hound (quadrúpede) — captura a7
4 patas: cotovelo Bone.012/.018/.010/.016 → canela .013/.019/.011/.017 → IKTip na ponta (sem osso de pé; o ombro
.009/.015 é compartilhado pela pata da frente e a de trás do lado, então a cadeia começa no cotovelo). Pares diagonais,
pin de guinada, passo quando a torção passa de 30°, passagem direta. Skin da sola: canela 100% (as 4) → sola repesada
(602 vértices) para o IKTip. Antes do repeso: chase 0,156/0,368, chase_max 0,182/0,421, turn 0,118/0,462 (falhava).
Abaixar na corrida 0,30. Contact sheet: /var/tmp/locomotion_caps/r5/contact_monster_slag_hound.png.

| cenário | antes med/p90 (m/s) | depois med/p90 | passos | IK erro máx (m) |
|---|---|---|---|---|
| chase | 5.416/6.832 | 0.000/0.000 | 48 | 0.000 |
| backstep | 3.634/5.667 | 0.000/0.000 | 30 | 0.000 |
| strafe | 2.909/6.314 | 0.000/0.000 | 30 | 0.000 |
| turn | 3.760/5.750 | 0.000/0.000 | 44 | 0.000 |
| chase_max | 6.217/7.456 | 0.000/0.000 | 48 | 0.000 |

## Venom Stalker — captura a8
Pela lista é multípede, mas o rig anda em 2 pernas (Bone.006→.007→.008 / .030→.031→.032) + cauda (.009–.014,
.033–.035, não toca o chão) — bípede, 2 grupos. As pernas não são animadas no Walk. Skin da sola: pé 87% + canela 13%
→ só o peso da canela nos vértices da sola foi refeito (1050 vértices → 100% pé). Antes do repeso o turn falhava
(0,232/0,909; o pivô do modelo fica ~1 m ao lado do corpo, girar no lugar = quadris andando em círculo): também passou a
abaixar o corpo pela velocidade das casas (HomeSpeedMax), não só a do corpo lógico. Abaixar 0,30 (0,15: chase p90 1,55).
Contact sheet: /var/tmp/locomotion_caps/r5/contact_monster_venom_stalker.png.

| cenário | antes med/p90 (m/s) | depois med/p90 | passos | IK erro máx (m) |
|---|---|---|---|---|
| chase | 4.500/4.650 | 0.000/0.000 | 24 | 0.000 |
| backstep | 2.357/2.511 | 0.000/0.000 | 18 | 0.000 |
| strafe | 1.802/2.052 | 0.000/0.000 | 15 | 0.000 |
| turn | 3.194/3.465 | 0.000/0.000 | 20 | 0.000 |
| chase_max | 5.400/5.549 | 0.000/0.000 | 24 | 0.000 |

## Photon Scorpion — captura a9
O skin original não tem cadeia de perna: as 4 lâminas que tocam o chão estão pesadas em Pincer/Head/Tail1/LegsBack
(antes ≈ velocidade do corpo, 4,5/5,8 no chase). Sem animação nova e sem reexportar o FBX: em runtime o rig acha as
ilhas de malha (union-find com solda de posição) que encostam no chão (FL/FR/BL/BR), cria um osso R5Spike_c sob o
Thorax na raiz de cada lâmina (Y local = eixo da lâmina) + ponta, e põe 100% do peso da ilha nele (1896 vértices).
A perna-lâmina resolve por mira + esticar no eixo, limitado a ±25% (alcance 0,25 m); os pares/grupos, o pin de yaw e o
step ao passar do limite são os mesmos do wolf/besta. O FBX ganhou isReadable (allowlist do postprocessor). Revisão visual:
lâminas inteiras, pontas no chão, sem rasgar a malha no turn. Contact sheet: /var/tmp/locomotion_caps/r5/contact_monster_photon_scorpion.png.

| cenário | antes med/p90 (m/s) | depois med/p90 | passos | IK erro máx (m) |
|---|---|---|---|---|
| chase | 4.495/5.828 | 0.011/0.019 | 60 | 0.014 |
| backstep | 2.331/3.987 | 0.004/0.010 | 40 | 0.014 |
| strafe | 1.888/3.052 | 0.004/0.013 | 38 | 0.014 |
| turn | 3.120/4.275 | 0.005/0.011 | 50 | 0.014 |
| chase_max | 5.395/6.723 | 0.013/0.023 | 60 | 0.014 |

## Mecha Frog (hop) — captura a9
Padrão hop, sem animação nova: entre saltos as patas ficam plantadas (sem squash horizontal, meio squash vertical),
o yaw no mundo fica preso enquanto plantado; se o erro de yaw passar de 25° pede um salto (HopGaitPlanner.RequestHop) e
gira só no ar, em volta do pivô lógico. Com hop ativo o clip toca em 1,0× (sem cap 1,75×). Revisão visual: patas no chão
entre saltos, giro em saltos (turn = 9 saltos em 4 s). Contact sheet: /var/tmp/locomotion_caps/r5/contact_monster_mecha_frog.png.

| cenário | antes med/p90 (m/s) | depois med/p90 | passos | IK erro máx (m) |
|---|---|---|---|---|
| chase | 4.500/4.500 | 0.000/0.000 | 20 | 0.000 |
| backstep | 2.350/2.350 | 0.000/0.000 | 18 | 0.000 |
| strafe | 1.800/1.800 | 0.000/0.000 | 16 | 0.000 |
| turn | 2.019/2.019 | 0.000/0.000 | 14 | 0.000 |
| chase_max | 5.400/5.400 | 0.000/0.000 | 20 | 0.000 |

