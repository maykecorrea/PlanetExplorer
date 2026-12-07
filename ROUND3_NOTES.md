# Round 3 — progresso (branch anim/locomotion-0612, /var/tmp/pe_locomotion)

## 1. Stagger (passo de recuperação) — FEITO
- Commits 928c3c58, 2958d330, 64a64e86 (HumanoidFootPlanting).
- Causa do resto do deslizamento: pin do idle saindo em rampa 0,12 s; dedos girando com o clip com tornozelo travado;
  soltura por deriva quando o outro pé estava no passo; pé de apoio dando o passo em vez do pé descarregado.
- capture14 (pé de toe, m/s) mediana / p90:
  - hero: antes 0.226/6.39 (round2 0.16/5.55) -> 0.000/0.883  (3 passos)
  - monstro (cavern stone): antes 0.198/8.91 (round2 0.18/5.56) -> 0.000/0.184 (2 passos)
  Meta mediana<=0.1, p90<=1.5: OK.

## 3. Passadas medidas (A/B/C) — FEITO (2958d330)
- tools/bake_strides.py: dois métodos concordando (<=20%) -> média; C com ossos de pé nomeados -> C;
  um método só confiável -> ele; dois discordando <=1.5x -> média; senão pula. Relatório: stride_bake_report.txt
- 15 clipes medidos (antes 14). Caranguejo boss: lizard_000000 3.224, lizard_000002 2.802 (C, ossos dos dedos).
- Novos: eclipse knight 0.442 (média B/C), mechanical dragon 0.100 (C).
- Sem medida confiável (seguem na estimativa): abyssal eye (flutua, sem pés), mecha frog, mecha raccoon (~9 alt/s, implausível),
  photon scorpion, rift reaper, shadow inquisitor, slag hound, venom stalker, shroom warden (B 0.22 vs C 0.51).

## 2. Rigs Blender (rigs/rig_*.py, rig_common.py, saída rigs/out, QA rigs/qa/*_sheet_*.png)
- Serpe-Cristal: FEITO e commitado (577ed375). Asas 2x5 ossos + pescoço/cabeça; Idle 1.6 s, Fly 0.8 s.
- Planta: FEITO b09c3caf (cipós presos em Root). QA rigs/qa/plantz_sheet_*.png
- Besta: FEITO f42eb70a (máscara da cabeça corrigida: garras ficavam na cabeça). QA rigs/qa/wolfz2_sheet_*.png
- Depois: RiggedMonsterCheck.Run (rigs_check.txt) + capture do lobo (lava_wolf linhas "blender rig").

## Fila Unity (14:08): rigcheck1 (RiggedMonsterCheck) -> capture15 (foot slide, lobo com rig). Depois: EditMode completo + verificar_locomocao.
- 14:10 rigcheck2: os 3 FBX novos vinham 100x maiores no Unity (export FBX_SCALE_NONE). Corrigido em 48c462de
  (FBX_SCALE_UNITS, UnitScaleFactor 100 = originais). capture15 (lobo com rig em escala errada) descartado.
- Fila 14:25: rigcheck3 -> capture16.
- 14:40 cavern_stone_monster.fbx(+meta) puxado de fix/crust-colossus 67bf3929 (ec3076c8). capture16 = HEAD com cavern ANTIGO (measure_capture16_oldcavern.csv). Lobo com rig: pelve afundava (crouch acumulando sem clip avaliado) -> corrigido. Fila: rigcheck4 -> capture17 (cavern novo).
- 14:45 capture17 (cavern NOVO, HEAD 79562585) reproduz o crust-colossus: jog p90 0.962->1.109, x1.3 0.536->0.743. calib ratio ~1.0
  (velocidade nativa = norma x quadril, já escala com 0.702->0.753) -> o problema não é calibração de velocidade, são picos do dedo.
  Correção 6caf0079: trava de apoio com pivô calcanhar->dedos. Lobo com rig: a captura escolhia "solas" pelo y local da malha
  (nó girado) -> media focinho/cauda; agora por altura de mundo. Fila: capture18; rebuild dos rigs com pose de repouso no export.
- 14:56 capture19 (72062091): cavern novo vs round2(capture16 cavern antigo) p50/p90: walk .098/.623->.092/.507, fwd .205/.734->.098/.377,
  jog .200/.962->.110/.625, x1.3 .098/.536->.178/.738 (único pior), diag .284/.643->.086/.377, backstep .107/.758->.098/.739, strafe .063/.629->.043/.311.
  Lobo com rig: backstep .241/.528->.108/.286, strafe .188/.256->.065/.228, chase ~1.0/1.9 (ainda ruim; procedural r2 0.21/0.31).
  BipedStrideCalibration (db0f6ed8): calib do cavern novo tem razões 0.97-1.07 por clip; tabela será assada de capture20.
  Serpe: "maior" no check era o nó padrão do FBX no 1º quadro do Fly; em pose de repouso no Blender 2.129x1.52x2.138 = original.
- 15:10 capture24 (87dd933f): calibração do cavern aplicada (fator por clip 0.974-1.073, chave = nome do recurso);
  lobo com rig agachando na corrida: chase 1.03/2.02 -> 0.191/1.457. Cavern só x1.3 ainda pior que r2 (.149/.686 vs .098/.536):
  andava a 1.7x por causa da histerese -> ff15be8e limita andar a 1.55x antes do trote. Fila: capture25.

## FECHAMENTO (15:25)
- Item 1 stagger: FECHADO. hero 0.226/6.39 (orig) -> 0.000/0.883; cavern novo 0.000/0.998 (cavern antigo 0.000/0.184).
- Item 2 rigs: FECHADO. 3 FBX no repo, tamanhos = originais (RESULTADO OK). Planta: Hop no esqueleto ok (sobe 0..0.45 m, atraso 0.46 m);
  Serpe: Hover ok (±0.19 m), Idle/Fly tocam. Lobo com rig + IK (capture27): chase .131/.576, backstep .162/.395, strafe .074/.263, turn .162/.207.
  PIOR que as pernas procedurais do round 2 (chase .212/.307, backstep .043/.090, strafe .048/.076, turn .041/.069) em backstep/strafe/turn.
- Item 3 passadas: FECHADO (2958d330), 15 clipes; caranguejo boss 3.224 / 2.802; 9 monstros sem medida confiável (lista acima).
- Item 4 cavern recalibrado: FECHADO. Todos os cenários <= round 2 (capture25/27).
- EditMode editmode_r3 (HEAD 214c6148): 1249 testes, 25 falhas = mesmas 25 do baseline, 0 novas. verificar_locomocao: RESULTADO OK.
