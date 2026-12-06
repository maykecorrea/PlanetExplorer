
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
