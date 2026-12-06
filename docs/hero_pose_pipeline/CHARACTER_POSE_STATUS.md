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
- [~] Legendary_08A_SeleneVaelor.fbx (perfil gemea_celeste) — orbe: rotação corrigida (det +1), re-export; falta Unity do lote
- [~] Legendary_08B_NoxianVaelor.fbx (perfil gemeo_abissal) — orbe: rotação corrigida (det +1), re-export; falta Unity do lote
- [~] Legendary_09_DarianLocke.fbx (perfil corsario_estelar) — pose autorada Blender aprovada (tridente em pé com a base no chão, quadril caído, mão na cintura) → Idle_Authored_corsario_estelar; falta Unity do lote 2

## Classes (Resources/Models/Characters/Classes)
- [~] Class_00_Sucateiro.fbx (perfil sucateiro) — pose autorada Blender aprovada (Sucateiro (O Louco): peso numa perna, espada baixa e solta, cabeça virada curiosa, braço livre pendente); falta Unity do lote
- [~] Class_01_BioAlquimista.fbx (perfil bio_alquimista) — pose autorada Blender aprovada (Bio-Alquimista (O Mago): haste viva na diagonal numa mão, a outra aberta à frente examinando, cabeça inclinada); falta Unity do lote
- [~] Class_02_Luminar.fbx (perfil luminar) — pose autorada Blender aprovada (Luminar (A Sacerdotisa): cajado em pé ao lado, queixo erguido, braço livre sereno pendente); falta Unity do lote
- [~] Class_03_Terraformador.fbx (perfil terraformador) — terraformador: pega movida para a haste fina (handle_y_R 0.36, pole_hand z 0.914); palma a 2,3 cm do eixo real da haste no Blender (antes 4,4 cm na raiz da lâmina). Teste da haste passa a medir o eixo real (centro da malha na altura da palma): a haste desse cajado fica ~10 cm fora da origem do modelo; limite 7 cm mantido.
- [~] Class_04_Vanguarda.fbx (perfil vanguarda) — pose autorada Blender aprovada (Vanguarda (O Imperador): escudo junto ao peito, lâmina em guarda alta, peito aberto); falta Unity do lote
- [~] Class_05_Emissario.fbx (perfil emissario) — pose autorada Blender aprovada (Emissário (O Hierofante): rifle apoiado no ombro, a outra mão aberta argumenta); falta Unity do lote
- [~] Class_06_Sintetizador.fbx (perfil sintetizador) — pose autorada Blender aprovada (Sintetizador (Os Enamorados): espada-lira em pé ao lado, quadril marcado, mão livre aberta baixa); falta Unity do lote
- [~] Class_07_LancadorOrbital.fbx (perfil lancador_orbital) — pose autorada Blender aprovada (Lançador Orbital (O Carro): lança em pé com o braço alto, joelhos carregados, punho livre baixo); falta Unity do lote
- [~] Class_08_Cibermonge.fbx (perfil cibermonge) — pose autorada Blender aprovada (Cibermonge (A Força): guarda de punhos erguida à frente do peito, base de luta); falta Unity do lote
- [~] Class_09_Psionico.fbx (perfil psionico) — pose autorada Blender aprovada (Psiônico (O Eremita): haste atravessada nas duas mãos, cabeça baixa recolhida); falta Unity do lote
- [~] Class_10_CronomanteEstelar.fbx (perfil cronomante_estelar) — pose autorada Blender aprovada (Cronomante (A Roda da Fortuna): foice-ampulheta erguida em pé, mão livre aberta à frente, tempo dilatado); falta Unity do lote
- [~] Class_11_RoninCristal.fbx (perfil ronin_cristal) — pose autorada Blender aprovada (Ronin de Cristal (A Justiça): zanshin, lâmina longa recuada e baixa, braço livre pendente, imóvel); falta Unity do lote
- [~] Class_12_Saqueador.fbx (perfil saqueador) — saqueador: mão esquerda (fist_low) com cotovelo a 128° (fist_low_pos 0,25/0,16/1,0); vsaq 88/88, mão esquerda 0,0 cm do alvo; esqueleto de referência do próprio modelo.
- [~] Class_13_CavaleiroVazio.fbx (perfil cavaleiro_vazio) — pose autorada Blender aprovada (Cavaleiro do Vazio (A Morte): espada negra cravada à frente, as duas mãos no pomo, cabeça baixa ameaçadora); falta Unity do lote
- [~] Class_14_OraculoQuantico.fbx (perfil oraculo_quantico) — pose autorada Blender aprovada (Oráculo Quântico (A Temperança): foice-ampulheta em guarda alta e equilibrada, palma livre aberta); falta Unity do lote
- [~] Class_15_ArcanistaPlasma.fbx (perfil arcanista_plasma) — pose autorada Blender aprovada (Arcanista de Plasma (O Diabo): cajado em pé, mão livre baixa à frente canalizando, ombros largos); falta Unity do lote
- [~] Class_16_AtiradorFotons.fbx (perfil atirador_fotons) — pose autorada Blender aprovada (Atirador de Fótons (A Torre): rifle baixo nas duas mãos com o cano à frente, base quadrada); falta Unity do lote
- [~] Class_17_TecelaNeon.fbx (perfil tecela_neon) — pose autorada Blender aprovada (Tecelã Neon (A Estrela): um leque aberto erguido, o outro braço solto, quadril em contrapeso); falta Unity do lote
- [~] Class_18_EspectroFase.fbx (perfil espectro_fase) — pose autorada Blender aprovada (Espectro de Fase (A Lua): leve, lâmina recuada, mão livre aberta flutuando); falta Unity do lote
- [~] Class_19_InvocadorCosmico.fbx (perfil invocador_cosmico) — pose autorada Blender aprovada (Invocador Cósmico (O Sol): cajado em pé, peito aberto, mão livre aberta erguida ao lado); falta Unity do lote
- [~] Class_20_Holografico.fbx (perfil holografico) — pose autorada Blender aprovada (Holográfico (O Julgamento): orbe estendido à frente, mão livre na cintura); falta Unity do lote
- [~] Class_21_NucleoPrimordial.fbx (perfil nucleo_primordial) — pose autorada Blender aprovada (Núcleo Primordial (O Mundo): soberano, ponta da espada à frente ao centro, escudo erguido junto ao corpo); falta Unity do lote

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
- **Pesos de dedo (decisão de arte autorizada, tentativa 2026-12-06): NÃO aplicados — não melhora e rasga.** `finger_weights.py` (região da mão abaixo do punho com peso Hand → pesos por distância aos segmentos das falanges Mixamo existentes, 2 passes de suavização, máx. 4 influências, normalizado; parcela de antebraço preservada) + `fw_render.py` (close antes/depois de cada mão + métrica de rasgo: arestas esticadas >1,6× / <0,5× e faces colapsadas na pose aprovada). `fw_align.py` mostrou a causa: os ossos de dedo do esqueleto **não ficam dentro dos dedos da malha** em nenhum dos 33 modelos (Kael excluído): das 15 juntas 2/3/4 por mão, 0–10 ficam dentro da malha, distância média 0,6–13,5 cm (ex.: sucateiro R 1/15 e 2,8 cm; emissario 0/15 e 13,5 cm; paladina R 2/15 e 6,5 cm). Os dedos da malha foram modelados relaxados/curvos e o esqueleto auto-rig tem dedos retos noutra posição, então o dedo da malha giraria em torno de um pivô fora dele. Testado em sucateiro, vanguarda, corsario_estelar e invocador_cosmico (os mais alinhados): visual praticamente igual ou deformado, arestas ruins 35→92 (corsario R), 38→68 e pior razão 5,1→14,1 (vanguarda L), 2→33 (sucateiro R). Ficou como está: pega avaliada pelo contato malha-da-mão × cabo. Para fechar a mão de verdade seria preciso refazer o rig dos dedos (mover o rest dos ossos para dentro da malha) e reimportar o modelo — mexe no avatar Humanoid dos 33 modelos, fora do escopo sem nova ordem. Evidência: `docs/hero_pose_pipeline/fw_evidence/<id>_before_after.jpg` (`work/<id>/fw/cmp.png`) (linha de cima antes, de baixo depois) e `*_tear.json`; levantamento em `work/fw_align.txt`.
- **Altura do corpo no Unity (RESOLVIDO 2026-12-06 17:25, ver abaixo; histórico):** causa principal achada — `Assets/Editor/HeroAvatarStandardizer.cs` (AssetPostprocessor) forçava TODO clip de Animations/Hero a CopyFromOther Hero_Male_Base, desfazendo o avatar escolhido no .meta; agora pula `Idle_Authored_*` (o `HeroModelAndAnimationImporter` também respeita o avatar do .meta). `export_idle.py` grava a T-pose do modelo como pose de ligação (antes gravava a pose do frame corrente). Testes no Unity (batch10–13, mesmos 11 ids): avatar do PRÓPRIO MODELO (CopyFromOther, `fix_avatar_meta.py` padrão) reproduz a pose do Blender exatamente (mãos 0,0 cm, pernas/base iguais) mas o corpo inteiro fica deslocado só na vertical pela altura do tornozelo (paladina 12,1 cm, grão 9,8, princesa 4,8, quebradora 0) — igual com altura Feet ou Original. CreateFromThisModel acerta a altura mas muda a base dos pés (5–13 cm). O ajuste de chão do driver (`gshift`) mede 0 na captura (restFoot ≈ 0,009 m = ponta do pé). Próximo passo: achar de onde vem o deslocamento vertical (driver/teste x avatar), sem afrouxar o teste de tornozelo. Legendários seguem [~] até isso.
- **Classes (2026-12-06 16:45):** as 22 posadas (c2; emissario c3 depois da correção do rifle: trecho fino a >6 cm da origem — o cano — não é mais tomado como pega), exportadas com T-pose de ligação e ligadas uma por commit via `AuthoredClassIdles` (CharacterActionProfileCatalog; fallback = idle antigo). Folhas de contato: `sheets/cls_approved_a.jpg`, `sheets/cls_approved_b.jpg`. Unity em lotes cls1–cls4 (resultado em /var/tmp/hero_pose_caps/clsN/tests.xml). Pesos de dedo: não aplicados em nenhuma classe (ver item acima). Contato malha×cabo não se aplica a rifle (pega de pistola fora do eixo do cano).
- **Unity cls1 (16:34, sucateiro…emissario + princesa/lendários):** 40/56. Mão/arma/clip/fiação passam nos 6. Falhas: tornozelo ≈0 em todos menos princesa e quebradora (o deslocamento vertical em aberto, acima) e `PoleCarry_StaffStandsUp…HandOnShaft(terraformador)`: mão a 10,5 cm do eixo da haste (limite 7 cm), porque a pega autorada fica mais alta na haste do que o teste antigo espera. Rever o terraformador depois do ajuste de altura. cls2–cls4 enfileirados (`queue_cls.sh`).
- **Causa do deslocamento vertical (resolvido, 17:25):** o bloco `humanDescription.skeleton` colado do Kael no .meta de cada `Idle_Authored_*` (T-pose de referência) tinha o quadril a 0,9805 m. O Unity normaliza a altura do corpo do clip por essa T-pose: altura no Unity = altura no Blender × (quadril em repouso do modelo / 0,9805). Bate com as capturas: paladina 0,8109×0,842/0,9805 = 0,696 (Unity 0,690), sucateiro 0,684 (0,677), princesa 0,813 (0,813). A quebradora (e o saqueador) têm escala de Armature 0,01, quadril igual ao do Kael, por isso dava 0. Não era Root Y Feet/Original, applyRootMotion (False), offset do prefab (0) nem o avatar (pé ~ tornozelo, `leftFeetBottomHeight` 0,111 paladina / 0,130 quebradora). Correção: `Scripts/Editor/HeroAuthoredAvatarSync.cs` (batch, `avsync.sh`) troca só as posições dos ossos `mixamorig:*` desse esqueleto pelas do avatar do próprio modelo (× escala do nó Armature); mapeamento humano e rotações do Kael ficam. Copiar a descrição humana inteira do modelo foi testado e quebrou a pose (princesa com quadril a 0,01 m), descartado. Captura vfix1 (paladina, quebradora, princesa, sucateiro, terraformador): quadril/cabeça/pés a ≤ 0,7 cm do Blender (resíduo de 0,7 cm para baixo nos modelos de escala 0,0086, quebradora 0,0), mãos 0,0 cm. Testes vfix1: 87/88, todos os tornozelos passam com o limite de sempre (> 3 cm); a única falha é a mão esquerda do saqueador (abaixo).
- **Saqueador, mão esquerda (fist_low):** braço esquerdo esticado a 177,9° no Blender; o IK do Unity para 3,9 cm antes do alvo (limite 1,5 cm). Novo parâmetro `fist_low_pos` no rig; saqueador usa (0,25, 0,14, 0,96): cotovelo a 145,6°.
- **Terraformador (haste):** a haste do cajado fica ~10 cm fora da origem do modelo da arma, então o teste media até uma reta que não passa pela haste. O teste agora mede até o centro da malha da arma na altura da palma (limite de 7 cm mantido). A pega foi para a parte fina da haste (`handle_y_R` 0,36, `pole_hand` z 0,914): palma a 2,3 cm do eixo real no Blender. vfix1 passa.
- rig_mixamo_biped.py: cabo detectado pelo perfil da malha (trecho fino contínuo perto da guarda); escalas normalizadas pelo Kael (cabeça 1,548 m, mão 0,1029 m); regressão do Kael reproduz a pose aprovada; encaixe livre (`free_grip`) gera offset+rotação para o Unity (`unity` no report).

- **Revalidação pós-correção (vleg + vclsA, 17:40):** tornozelos passam nos 22 ids capturados (pé a 10–13 cm do chão, antes afundavam 5–13 cm). Erro de pose ≤ 0,9 cm no corpo (0,0 na quebradora). Mãos no alvo. Saqueador: 1,57 cm na primeira tentativa; com `fist_low_pos` (0,25, 0,16, 1,0), cotovelo 128°, vsaq deu 88/88 (todos os 34 ids). Grip/tip de alguns (corsario 11,7 cm, gemeã/gemeo 11,9 na ponta) já existiam antes (batch10/11) e não vieram da correção de altura.
- **Dedos (piloto luminar, em curso):** `fingers/fw_model.py` move as juntas 2–4 para o centro do dedo da malha (BVH) e tenta pesos (`weights` distância = rasga; `heat` = Bone Heat só na região da mão). Roundtrip do FBX do modelo preserva ossos/vértices/UVs/mats. Luminar: alinhamento 3/15 → 13/15. Curl 30°: heat bad_edges 9/11 vs 0 no original (moved_p90 ~4,5 cm, ou seja, a mão passa a fechar). Visual: original não deforma (sem pesos de dedo); heat fecha mas ainda pinca. Antes/depois Unity enfileirados (`fw_luminar_{before,after}`). Kael fora. Um personagem por vez; reverter se regredir.
