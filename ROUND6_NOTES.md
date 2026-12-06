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
