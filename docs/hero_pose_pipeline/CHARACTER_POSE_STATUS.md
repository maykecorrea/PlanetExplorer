# Pose/idle autorados por personagem — status (atualizado 2026-12-06)

Pipeline: ver PIPELINE.md. Cada linha vira commit local próprio quando concluída.

## Heróis protagonistas
- [x] hero_prince_anu — Resources/Models/Characters/Hero_Male_Base.fbx — Espada do Destino — FEITO (f286b041, 4ef8e456, 0d4d21fc: mindinho 0,9 mm, IK de mão = Blender ±0,1 cm, testes 19/19)
- [~] hero_princess_anu — Hero_Female_Base.fbx — void_greatsword + escudo nácar — pose autorada (Blender aprovado: peso numa perna, cabeça inclinada, ponta no chão ao lado do pé, escudo baixo junto ao quadril; palma toca o cabo sem penetrar) → Idle_Authored_hero_princess_anu.fbx, MakeAuthored+HandTargets, IdleClip/AfkClip com fallback. FALTA: validação Unity (captura+teste) no lote 1

## Lendários (Resources/Models/Characters/Legendaries)
- [~] Legendary_01_AngelicaSolis.fbx (perfil paladina_solar) — pose autorada Blender aprovada (base quadrada, ponta da espada no chão à frente do pé, escudo ao lado, queixo erguido) → Idle_Authored_paladina_solar + MakeAuthored/HandTargets/GripRotation; falta Unity do lote 1
- [~] Legendary_02_ValeriusKorr.fbx (perfil grao_arquiteto_lamina) — pose autorada Blender aprovada (lâmina cravada à frente, as duas mãos no pomo, base firme) → Idle_Authored_grao_arquiteto_lamina; falta Unity do lote 1
- [~] Legendary_03_DanteFerros.fbx (perfil engenheiro_balistico) — pose autorada Blender aprovada (rifle baixo atravessado nas duas mãos, quadril girado, olhar varrendo) → Idle_Authored_engenheiro_balistico; falta Unity do lote 1
- [~] Legendary_04_LucienVey.fbx (perfil inquisidor_psionico) — pose autorada Blender aprovada (haste atravessada à frente nas duas mãos, queixo alto, base estreita) → Idle_Authored_inquisidor_psionico; falta Unity do lote 1
- [~] Legendary_05_NyraAstria.fbx (perfil hibrida_draconica) — pose autorada Blender aprovada (base larga, haste viva atravessada à frente nas duas mãos) → Idle_Authored_hibrida_draconica; falta Unity do lote 2
- [~] Legendary_06_RheaVoss.fbx (perfil quebradora_sistemas) — pose autorada Blender aprovada (martelo pesado no ombro, base larga, ombros soltos) → Idle_Authored_quebradora_sistemas; falta Unity do lote 1
- [~] Legendary_07_KieranAshvale.fbx (perfil mercenario_dimensional) — pose autorada Blender aprovada (foice larga no ombro, quadril solto, mão na cintura, cabeça de lado) → Idle_Authored_mercenario_dimensional; falta Unity do lote 2
- [~] Legendary_08A_SeleneVaelor.fbx (perfil gemea_celeste) — pose autorada Blender aprovada (astrolábio sobre a palma direita erguida, mão esquerda aberta abaixo, serena) → Idle_Authored_gemea_celeste; falta Unity do lote 2
- [~] Legendary_08B_NoxianVaelor.fbx (perfil gemeo_abissal) — pose autorada Blender aprovada (astrolábio baixo ao lado do quadril, peito aberto, braço livre pendente tenso) → Idle_Authored_gemeo_abissal; falta Unity do lote 2
- [~] Legendary_09_DarianLocke.fbx (perfil corsario_estelar) — pose autorada Blender aprovada (tridente em pé com a base no chão, quadril caído, mão na cintura) → Idle_Authored_corsario_estelar; falta Unity do lote 2

## Classes (Resources/Models/Characters/Classes)
- [ ] Class_00_Sucateiro.fbx
- [ ] Class_01_BioAlquimista.fbx
- [ ] Class_02_Luminar.fbx
- [ ] Class_03_Terraformador.fbx
- [ ] Class_04_Vanguarda.fbx
- [ ] Class_05_Emissario.fbx
- [ ] Class_06_Sintetizador.fbx
- [ ] Class_07_LancadorOrbital.fbx
- [ ] Class_08_Cibermonge.fbx
- [ ] Class_09_Psionico.fbx
- [ ] Class_10_CronomanteEstelar.fbx
- [ ] Class_11_RoninCristal.fbx
- [ ] Class_12_Saqueador.fbx
- [ ] Class_13_CavaleiroVazio.fbx
- [ ] Class_14_OraculoQuantico.fbx
- [ ] Class_15_ArcanistaPlasma.fbx
- [ ] Class_16_AtiradorFotons.fbx
- [ ] Class_17_TecelaNeon.fbx
- [ ] Class_18_EspectroFase.fbx
- [ ] Class_19_InvocadorCosmico.fbx
- [ ] Class_20_Holografico.fbx
- [ ] Class_21_NucleoPrimordial.fbx

## Monstros (Resources/Models/Monsters) — rigs não-Humanoid/variados; auditar rig+clips antes
- [ ] monster_abyssal_eye.fbx
- [ ] monster_abyssal_paladin.fbx
- [ ] monster_anu_titan.fbx
- [ ] monster_carnivore_plant.fbx
- [ ] monster_crystal_wyvern.fbx
- [ ] monster_eclipse_hollow_knight.fbx
- [ ] monster_iron_general.fbx
- [ ] monster_mecha_bee.fbx
- [ ] monster_mecha_flamingo.fbx
- [ ] monster_mecha_frog.fbx
- [ ] monster_mecha_raccoon.fbx
- [ ] monster_mechanical_dragon.fbx
- [ ] monster_obsidian_hound.fbx
- [ ] monster_photon_scorpion.fbx
- [ ] monster_rift_reaper.fbx
- [ ] monster_shadow_inquisitor.fbx
- [ ] monster_shroom_warden.fbx
- [ ] monster_slag_hound.fbx
- [ ] monster_venom_stalker.fbx
- [ ] monster_void_beetle.fbx

## Bosses KharDun (Resources/Models/KharDun): boss_colosso_caranguejo_cosmico, boss_colosso_subterraneo — [ ] a auditar

Total: 2 protagonistas + 10 lendários + 22 classes + 20 monstros (+2 bosses). Feito: 1.

## Achados (2026-12-06)
- NENHUM dos 34 FBX de personagem tem pesos de dedo (só `mixamorig:*Hand`): dedos são modelados rígidos na mão. O fit/penetração de dedo por osso não muda o visual; a pega é avaliada pelo contato malha-da-mão × cabo (`contact` no report: touch/inside/gap_mm). Kael tem mão modelada fechada (punho), Princesa e demais têm mão aberta/relaxada. Fechar a mão de verdade exige adicionar pesos de dedo no FBX dos modelos — mudança de arte, aguardando decisão do Mayke.
- rig_mixamo_biped.py: cabo detectado pelo perfil da malha (trecho fino contínuo perto da guarda); escalas normalizadas pelo Kael (cabeça 1,548 m, mão 0,1029 m); regressão do Kael reproduz a pose aprovada; encaixe livre (`free_grip`) gera offset+rotação para o Unity (`unity` no report).
