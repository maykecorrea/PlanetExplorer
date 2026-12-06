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
