# Round 4 — notas (branch anim/locomotion-0612)

## 1. besta_crosta (lobo, rig real do Blender)
Metas: mediana ≤0,1 e p90 ≤0,3 (m/s, pata plantada) em todos os cenários; não pior que o round 2 procedural
(chase 0.163/0.314, backstep 0.043/0.091, strafe 0.049/0.076, turn 0.041/0.069).

- Correção da MEDIÇÃO (importante): no rig do Blender a pose de bind não tem as 4 patas na mesma altura e os 3% de
  vértices mais baixos caíam todos numa pata só — as "4 patas" do round 3 eram uma pata dividida em 4, e todas usavam o
  "plantado" da perna 0. Agora: sola = mais baixos de cada quadrante, casamento 1:1 com as pernas do rig por permutação
  (ca39c8b0, 88fb24d7). Os números do round 3 do lobo real não são comparáveis.
- Tentativa 1 (5921db10): pata plantada presa na guinada do mundo em que pousou (pin igual ao lobo procedural) + passo
  procedural quando a torção passa de 30° (QuadrupedFootPlanner.RequestStep).
  Medido com a captura corrigida: turn 0.182/0.296 (torção girava em torno da sola e deslocava o tornozelo ~4 cm).
- Tentativa 2 (2fcc5545): eixo da torção passa pelo tornozelo resolvido.
  chase 0.069/0.246, backstep 0.053/0.215, strafe 0.044/0.100, turn 0.017/0.050 → meta batida nos 4.
  Ainda pior que o round 2 em p90 de backstep (0.215 vs 0.091) e strafe (0.100 vs 0.076): o pico é na pata dianteira
  esquerda/traseira direita no fim do apoio, com IK exato (erro 0) → é o skin: a sola tinha peso da canela.
- Ajuste de skin (rig_wolf.py): vértices abaixo do pulso/jarrete só no osso do pé.
- Resultado com o skin corrigido (f1f0a7af), capture r4_wolf3 — p50/p90 m/s da pata plantada:
  | cenário | round 2 procedural | round 4 tent. 2 | round 4 final (rig real) |
  |---|---|---|---|
  | chase | 0.163 / 0.314 | 0.069 / 0.246 | 0.002 / 0.005 |
  | backstep | 0.043 / 0.091 | 0.053 / 0.215 | 0.002 / 0.005 |
  | strafe | 0.049 / 0.076 | 0.044 / 0.100 | 0.002 / 0.004 |
  | turn | 0.041 / 0.069 | 0.017 / 0.050 | 0.002 / 0.004 |
  Meta batida e melhor que o round 2 em todos; híbrido não foi necessário. Erro do IK = 0 (≤1 mm), torção ≤32° com
  passo pedido acima de 30°.
- Trava de apoio com passagem direta (bbd77ed4): no rig real, pata apoiada que passaria do alcance (empurrão) levanta o
  par na hora em vez de ser arrastada (QuadrupedFootPlanner.StepInsteadOfSkid; testes QuadrupedPlannerHandoffTests).

## 2. Monstros sem passada confiável (9)
- Método D (df219d54): pela MALHA — BakeMesh a cada quadro, pernas = grupos de vértices pelo osso dono, contato = vértice
  mais baixo da perna perto do mínimo dela, velocidade = deslocamento do vértice que tocou, do toque à saída.
  Coluna extra: deriva da pelve (todas 0 — nenhum clip tem root motion solto).
- Regra (tools/bake_strides.py, só para quem não fechou no round 3): D entra; valores crus de B/C/D com ≥2 pernas e
  CV ≤0,35; aplica onde ≥2 concordam em ≤20%.
  - mecha_raccoon: B 9.379, C 9.147, D 9.289 h/s (CV ≤0,04) → 9.27 aplicado. Pernas giram 360° (sonda do clip: UpperLeg/Foot
    180°); o ponto de contato anda na velocidade do "aro". Antes a heurística dava 0,96 h/s → playback batia no teto 1,75x
    e as pernas giravam ~10x mais rápido que o chão.
  - os outros 7 não concordam (scorpion C .010/D .015, inquisitor B .026/D .041, slag B .041/D .055, venom A .063/D .008,
    shroom B .218/C .514, frog e reaper sem contato).
- Abyssal eye: Float permanente (+1 m todo quadro no renderer), sem passada na tabela, sem IK/trava de pé, sem marcha de
  chão — AbyssalEyeHoverTests (9909c01e).
- Os 7 que não fecharam: MonsterSlideSheet (varredura + contact sheets). Onion skin de 8 quadros de uma volta do clip com a
  câmera parada, corpo a 0/0,25/0,5/0,75/1/1,5x da velocidade atual (heurística 0,8×altura/ciclo):
  /var/tmp/locomotion_caps/slide_onion/<modelo>.png. Borrão na faixa dos pés (dif. média quadro a quadro, 40% de baixo):
  | modelo | x0 | x0.25 | x0.5 | x1 (antes) |
  |---|---|---|---|---|
  | mecha_frog | 0.08 | 1.13 | 1.70 | 2.45 |
  | photon_scorpion | 0.94 | 1.32 | 1.56 | 1.66 |
  | rift_reaper | 0.00 | 0.01 | 0.02 | 0.02 |
  | shadow_inquisitor | 3.38 | 5.65 | 7.08 | 7.93 |
  | shroom_warden | 1.31 | 1.45 | 1.73 | 2.27 |
  | slag_hound | 4.13 | 4.48 | 5.88 | 7.38 |
  | venom_stalker | 0.33 | 0.59 | 0.75 | 0.94 |
  Em todos o borrão cresce com a velocidade: os clips de Walk desses 7 pisam praticamente no lugar (pernas ±10–13°,
  sonda do clip). Aplicado x0,25 (o menor fator com deslocamento) → 0,2 h/s (frog 0,24). Efeito no jogo: a cadência chega
  ao teto 1,75x já em velocidades baixas; nas velocidades de combate (3,7–5,4 m/s) o playback já estava no teto, então o
  deslize que sobra só some com IK/trava de pé nesses rigs ou clips de andar refeitos (não feito neste round).

## Verificação final (16:18 UTC-3)
- Passagem direta refinada (19bc2daf): se o outro par está no ar, segura a trava (≤1,35× alcance) e passa o passo quando
  ele pousa (≥85%); só arrasta além disso. (A versão anterior arrastava o 2º par — pego pelo teste novo.)
- EditMode: 1252 testes, 26 falhas em editmode_r4 (25 de baseline + o teste de passagem direta) → editmode_r4b: só as
  25 de baseline, nenhuma nova. Testes novos passando: AbyssalEyeHoverTests, QuadrupedPlannerHandoffTests (2).
- LocomotionAndCombatTimingVerificationRunner: RESULTADO OK.
- Captura final: lobo chase 0.002/0.005, backstep 0.002/0.005, strafe 0.002/0.004, turn 0.002/0.004; herói e
  cavern_stone_monster (todos os cenários + stagger) idênticos à capture27.
