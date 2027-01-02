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
- [x] monster_abyssal_eye.fbx — FEITO (m5/m8: `MonsterAuthoredIdleTests` 18/18, flutua)
- [x] monster_abyssal_paladin.fbx — FEITO (m5/m8: `MonsterAuthoredIdleTests` 18/18)
- [x] monster_anu_titan.fbx — FEITO (m5/m8: `MonsterAuthoredIdleTests` 18/18)
- [~] monster_carnivore_plant.fbx — `Idle_Authored_monster_carnivore_plant.fbx` presente em disco (`Game/Assets/Resources/Animations/Monsters/`, commit `fe116b8f4`) e listado em `MonsterAuthoredIdleTests`; falta validação/captura Unity 6.7
- [~] monster_crystal_wyvern.fbx — `Idle_Authored_monster_crystal_wyvern.fbx` presente em disco (`Game/Assets/Resources/Animations/Monsters/`, commit `fe116b8f4`) e listado em `MonsterAuthoredIdleTests`; falta validação/captura Unity 6.7
- [x] monster_eclipse_hollow_knight.fbx — FEITO (m5/m8: `MonsterAuthoredIdleTests` 18/18)
- [x] monster_iron_general.fbx — FEITO (m7/m8: `MonsterAuthoredIdleTests` 18/18; arma embutida w1/f1 PASS)
- [x] monster_mecha_bee.fbx — FEITO (m5/m8: `MonsterAuthoredIdleTests` 18/18)
- [x] monster_mecha_flamingo.fbx — FEITO (m5/m8: `MonsterAuthoredIdleTests` 18/18)
- [x] monster_mecha_frog.fbx — FEITO (m5/m8: `MonsterAuthoredIdleTests` 18/18)
- [x] monster_mecha_raccoon.fbx — FEITO (m5/m8: `MonsterAuthoredIdleTests` 18/18)
- [x] monster_mechanical_dragon.fbx — FEITO (m5/m8: `MonsterAuthoredIdleTests` 18/18)
- [x] monster_obsidian_hound.fbx — FEITO (m7/m8: `MonsterAuthoredIdleTests` 18/18, chão −0,60..0,00 %H)
- [x] monster_photon_scorpion.fbx — FEITO (m5/m8: `MonsterAuthoredIdleTests` 18/18)
- [x] monster_rift_reaper.fbx — FEITO (m7/m8: `MonsterAuthoredIdleTests` 18/18; arma embutida w1/f1 PASS)
- [x] monster_shadow_inquisitor.fbx — FEITO (m5/m8: `MonsterAuthoredIdleTests` 18/18)
- [x] monster_shroom_warden.fbx — FEITO (m5/m8: `MonsterAuthoredIdleTests` 18/18)
- [x] monster_slag_hound.fbx — FEITO (m7/m8: `MonsterAuthoredIdleTests` 18/18, 6,25 %H Unity / 6,28 Blender)
- [x] monster_venom_stalker.fbx — FEITO (m5/m8: `MonsterAuthoredIdleTests` 18/18)
- [x] monster_void_beetle.fbx — FEITO (m5/m8: `MonsterAuthoredIdleTests` 18/18)

## Bosses KharDun (Resources/Models/KharDun): boss_colosso_caranguejo_cosmico, boss_colosso_subterraneo — [ ] a auditar

Total: 2 protagonistas + 10 lendários + 22 classes + 20 monstros (+2 bosses). Feito: 19 (1 herói + 18 monstros validados em m8; `monster_carnivore_plant` e `monster_crystal_wyvern` já possuem `Idle_Authored_*.fbx` em disco desde `fe116b8f4`, pendentes de validação Unity 6.7; seguem em aberto: 33/34 heróis pendentes de validação Unity 6.7, pesos de dedo `FW=0` dos 32 modelos não-protagonistas [Opção A], 2 bosses KharDun e validação/capturas Unity 6.7).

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
- **Dedos — piloto luminar (18:05): REVERTIDO.** `fingers/fw_model.py` move as juntas 2–4 para o centro do dedo da malha (BVH: normal + transversal) e gera pesos de dedo por Bone Heat só na região que já era da mão (`move+heat`; o modo por distância rasga mais). Roundtrip do FBX no Blender 5.3 preserva ossos/vértices/UVs/materiais. Blender: alinhamento 3/15 → 13/15 juntas dentro do dedo; dedos dobrados 30° = 9/11 arestas ruins de ~2,3 mil (55°: 47/66). Unity (`hero_pose_caps/fw_luminar_{before,after}`): testes de retarget/idle, locomoção, skills e combate iguais antes e depois (133/140, mesmas 7 falhas pré-existentes, nenhuma do luminar); corpo idêntico (pés/mãos iguais); o avatar passou a mapear os dedos e eles dobram no idle (RIndex1 65°). **Regressão visual:** o palco de inspeção enquadra pelo `BakeMesh` do SkinnedMeshRenderer e com o FBX novo a câmera ficou só nas pernas (`fw_evidence/luminar_unity_stage_before_after.jpg`). Ou seja, a escala/hierarquia do renderer no Unity mudou com a reexportação, então o luminar foi revertido (nada entrou no repo). Próximo passo antes de outro personagem: reexportar com a mesma codificação de escala do FBX original (Blender 3.3, `UnitScaleFactor`/escala do nó da malha) e conferir `smr.transform.lossyScale` e o enquadramento antes de rodar os testes.

- **Erros de arma antigos (18:30): causa achada.** `unity_grip` no `rig_mixamo_biped.py` convertia o deslocamento da arma (no referencial do osso da mão) para metros com 0,01 fixo, a escala da Armature do Kael. Nos modelos com escala 0,0086 a arma ficava (1 − 0,86) × deslocamento longe (corsário 0,82 m → 11,8 cm previsto, 11,7 medido; terraformador 7,2/7,1; luminar 5,2/5,1). Corrigido usando a escala real da Armature; `approved_report.json` dos 30 ids com escala ≠ 0,01 reescalados uma vez (`unity_scale_fixed`) e catálogo regerado (28 linhas mudaram; cibermonge e tecela não têm deslocamento). Teste novo `AuthoredIdle_WeaponGripAndTip_MatchBlender` (pega e ponta ≤ 3 cm, dados em `Tests/EditMode/Data/authored_weapon_refs.txt`): antes 13 falhas, depois da correção só sobraram falhas de ponta (gêmea/gêmeo/holográfico ~17 cm, saqueador/espectro 6,6, tecela 5,8).

- **Dedos — tentativa 2 no luminar (18:10): parado, nada aplicado.** Reexportei com `FBX_SCALE_UNITS` (mesma codificação do original: UnitScaleFactor 100, Armature 0,0086, malha 1; conferido no dump). A escala e o enquadramento agora batem: `smr=Class_02_Luminar_Mesh:1.0000:2.004` antes e depois, e as imagens da bancada são idênticas no corpo. Os testes também não regrediram: as mesmas falhas antigas, sem relação com os dedos, antes e depois. Mas a mão regrediu visualmente: com os ossos 2–4 movidos para dentro da malha (até ~5 cm) e o peso por calor, os dedos amassam e entortam para fora no idle (fw_luminar_after2/cap/luminar/FW_front_f*.png contra before2). Causa: mover a posição de repouso dos ossos dos dedos muda o eixo de dobra que o avatar humanoide usa, e o peso por calor numa malha de luva fina mistura os dedos vizinhos. Isso não é escala, então trocar a escala de novo não resolve. Foi a 2ª tentativa, então parei os dedos: nenhum FBX de personagem foi trocado no ramo, e a bancada (pe_idles) voltou ao original (md5 igual). Para retomar: manter as posições de repouso e só refazer os pesos, ou corrigir a rolagem (roll) dos ossos com o avatar regerado.

- **Teste de arma fechado (19:30): 154/154** (HeroAuthoredPoseTests + HeroAuthoredBatchTests + CharacterIdlePersonalityTests, wfinal). Em `AuthoredIdle_WeaponGripAndTip_MatchBlender` e no novo `AuthoredIdle_WeaponShape_MatchBlender`, nos 33 idles:
  - pega a ≤ 3 cm;
  - comprimento pega→ponta a ≤ 3 cm;
  - cada ponta do Blender com uma ponta no Unity a ≤ 3 cm;
  - forma: ~150 vértices da arma no Blender, cada um com um vértice no Unity a ≤ 3 cm.
  Os números antigos de ponta (gêmeas/holográfico 17 cm, tecelã 9 cm, saqueador/espectro 6,6 cm) eram erro de medida, não de pose. A ponta era tirada de todas as malhas sob a arma, e o Unity pendura nela a aura do WeaponBladeAuraController: `WeaponBladeAuraSheath` (vfx_shard_spike.fbx) e `WeaponCombatHiltAuraRing` (vfx_ground_disc.fbx). Isso passava a ponta real em 4–5 cm (gêmeas 25,7 contra 21,6). Agora só contam as malhas do FBX da arma (Resources/Models/Weapons), e o comprimento bate ao milímetro (gêmeas 21,6/21,6, corsário 101,6/101,6). A ponta virou o vértice mais longe da pega, no mundo: o "+Y local" não serve, porque o referencial local da arma no Blender não é o do Unity. Com várias pontas (chifres da meia-lua, leque, astrolábio, luva), vale o conjunto a até 3 cm do máximo. Referências: `bl_ref.py` → `Tests/EditMode/Data/authored_weapon_{refs,tips,shape}.txt`.
- **pe_idles fora do ramo:** conferido. `git diff 36cbefbb..HEAD` não tem nada em Hero_Female_Base/Hero_Male_Base .meta, Materials (Mat_Hero_*_V2) nem Textures/HeroPBR. Essas mudanças ficam só na bancada e não são necessárias para nenhum teste deste ramo.

- **Monstros — idle Legacy autorado (19:45).**
  - **Pipeline:** `docs/monster_idle_pipeline/monster_idle.py` + `species.json` (Blender em background, cópia de /var/tmp/monster_idles).
    - Parte do 1º quadro do Idle original e põe camadas de espécie: peso (raiz desce na expiração, troca de apoio), respiração no tronco, olhar/aceno da cabeça e extras (cauda, pescoços, asas, capa, tentáculos, folhas).
    - Pés presos por IK na pose de base. A cadeia nunca entra na espinha; a besta usa pé travado (IK até o tornozelo e a rotação do pé fixa).
    - Exporta só o esqueleto; as malhas viram vazios, para a hierarquia de topo bater.
  - **Unity:**
    - MonsterAnimationController carrega `Animations/Monsters/Idle_Authored_<modelo>`, e "Idle" passa a tocar esse clip.
    - O postprocessor importa o clip como Legacy em loop e só mantém as curvas do esqueleto do modelo, casadas pelo nome. Sem isso, as curvas estáticas de Armature/RootNode/vazios traziam a escala do Blender e encolhiam ou deslocavam o modelo.
  - **MonsterAuthoredIdleTests:** clip Legacy em loop; "Idle" toca o autorado; parte da pose do Idle original (≤ 3 % da altura); malha no chão ao longo do ciclo (≤ 1 %); escala mantida (≤ 5 %); loop fecha; amplitude entre 0,2 % e 10 %.
  - **Resultado (m5):** 14/18 passam e foram para o ramo: abyssal_eye (flutua), abyssal_paladin, anu_titan, eclipse_hollow_knight, mecha_bee, mecha_flamingo, mecha_frog, mecha_raccoon, mechanical_dragon, photon_scorpion, shadow_inquisitor, shroom_warden, venom_stalker, void_beetle.
  - **Pendentes, sem clip no ramo** (o Idle original continua):
    - iron_general e rift_reaper: o clip quase não move a malha no Unity (0,04 % e 0,15 % da altura), embora no Blender o tronco se mova 1–1,4 cm. Os caminhos batem (396/594 curvas mantidas), então a suspeita é que a malha deforma por ossos que o idle não move.
    - slag_hound: no Unity o pé sai 12 % da altura (no Blender, 0). As peças rígidas presas a ossos vêm de outra codificação.
    - obsidian_hound: chão em −2,1..+1,2 % no Unity (limite 1 %).
  - **besta, planta e wyvern:** idles em /var/tmp/monster_idles/out_loco, registrados em /var/tmp/locomotion_caps/COORDINATION.md para a integração (rigs do anim/locomotion-0612 lidos via git show, sem merge).
  - cavern_stone_monster não foi tocado.
- **MonsterBlinkSkill_UsesVisibleSmoothDash: falha antiga, não é deste ramo (19:30).**
  - **Onde falha:** CombatSystemOverhaulTests.cs:130, `Assert.IsNotNull(eye)`. O `GameSession(1010).StartFreeRoamArenaEncounter(3)` não coloca monster_abyssal_eye entre os combatentes. É só lógica de combate, sem animação.
  - **Contra o df1de274:** `git diff df1de274 HEAD` não mexe em nada de Scripts/Backend, Scripts/Core nem nos dados de combate. As mudanças são só Presentation/Editor de animação, testes de pose e assets de animação.
  - **Em outros ramos sem nenhuma mudança deste:** a mesma falha aparece em feat vaelmora (round2 r3, 05/12 22:47), light (edit_full2, 06/12 12:46) e anim/locomotion-0612 (r5 e r6).
  - **Mesma origem provável:** FreeRoamArena_HeightAdvantage… e ThreeShowcaseMonsters… ("Catálogo de batalha deve conter os 3 monstros de teste", 20 em vez de 3) falham do mesmo jeito em todos esses ramos. O catálogo de batalha atual tem 20 monstros e o teste ainda espera o elenco antigo.
  - **Conclusão:** não corrigido aqui, porque é lógica de combate de outro dono.
- **Besta: Idle_Authored no KharDunLavaWolfAnimator depende do rig do anim/locomotion-0612 (19:35).**
  - **Por que não vem para este ramo:** aqui monster_besta_crosta.fbx não tem esqueleto (md5 054ef4f0…, diferente do 39bea329… do locomotion), e o animator só move o corpo inteiro. Os clips por osso (DriveSkeletalClips) só existem lá.
  - **Patch:** /var/tmp/monster_idles/out_loco/besta_authored_idle.patch (dry-run ok contra c400c438), registrado em /var/tmp/locomotion_caps/COORDINATION.md. Nada comitado em código aqui.
- **iron_general e rift_reaper: idle autorado aceito; o "parado" vinha da medição do teste (20:10).**
  - **Pesos por vértice** (diag Blender `weights.py` e Unity `MonsterIdleDiag`, só na bancada), osso dominante, com o nº de vértices:
    - iron_general (KintanLOW.001): Bone.003 939, Bone.036 827, Bone.001 821, Bone.015 820, Bone.023 710, Bone.027 709, Bone.006 709, Bone.014 699, Bone ~690 (pelve).
    - rift_reaper (Monnok_LOW): Bone 1197, Bone.053 714, Bone.031 696, Bone.016 633, Bone.024 621, Bone.018 560.
    - No Unity, todos os 44 e 66 ossos do SMR são animados pelo clip (notAnimated=0, caminhos sem falta). O idle já está nos ossos que a malha segue.
    - O martelo e a vara são MeshFilter soltos na raiz, sem peso nem pai de osso: não seguem a mão, nem no Idle original. É assim no asset e não foi mudado aqui.
  - **Causa real:** `BakeMesh(m, true)` devolve vértices no espaço local do SMR já com a escala dele. O teste montava o mundo com TRS(pos, rot, 1), então nos rigs "Esqueleto" (SMR com escala 36–67) a malha saía cerca de 1/60 do tamanho, e a altura e o movimento medidos eram os da arma.
    - Corrigido para `localToWorldMatrix`. O diag confirmou que BakeMesh(true)+localToWorld = BakeMesh(false)+TRS1 = malha em repouso, com os mesmos limites do Blender: iron 0,066..2,148, rift 0,927..3,127.
  - **m7, com a medição certa:** Unity igual ao Blender.
    - iron_general: amplitude 1,74 %H (Blender 1,76), chão −0,12..−0,05 %H.
    - rift_reaper: amplitude 2,59 %H (Blender 2,64), chão 0.
    - Os 14 anteriores continuam passando, agora com a altura real.
- **obsidian_hound: chão dentro de ±1 % (20:15).**
  - **Antes:** −2,1..+1,2 %H, porque a medição juntava malhas em escalas diferentes. Cubo.008 e Cubo.009, as garras, não têm peso no Blender; no Unity são SMR sob Bone.010/Bone.036 com 100 % de peso em Bone e escala 66,9. Com TRS1 apareciam a −12 m, e a baseH saía 14,8 em vez de 2,32.
  - **m7, com localToWorld:** baseH 2,320 (Blender 2,32), chão −0,60..0,00 %H, amplitude 4,65 %H, desvio da base 0,58 %H. Passa sem mexer no clip.
- **slag_hound: pose base Blender × Unity conferida e idle refeito (20:40).**
  - **Pose base igual nos dois:**
    - Ossos no Unity em rest = 1º quadro do Idle original, e batem com as cabeças no Blender pela troca de eixos (x,y,z)→(−x,z,−y). Ex.: Bone (0,−0,143,1,143) → (0,1,143,0,143); Bone.011 (1,189,0,639,0,717) → (−1,189,0,717,−0,639).
    - Escala da Armature 57,3165 = 0,573 × 100 nos dois. A malha no Unity (localToWorld) vai de 0,000 a 1,650 m, a mesma do Blender. Não há caso de quadril ou avatar como nos heróis.
  - **O "pé 12,6 % fora do chão" era a medição:** baseH 0,743 vinha só dos dentes (MeshFilter Cubo.001/004, nas mandíbulas Bone.001/002), e a mandíbula abrindo descia os dentes.
  - **Problema real, visto também no Blender:** amplitude 19,7 %H. "Bone" é a raiz da cabeça, que avança cerca de 1,4 m; olhar de 8° + aceno de 2° ali varria a boca.
  - **Correção:** species.json com look_deg 2,5 e nod_deg 1,0. Fica em 6,25 %H no Unity (6,28 no Blender), chão −0,01..+0,02 %H, desvio da base 0,87 %H.
  - **m8:** MonsterAuthoredIdleTests 18/18.
- **m6 lido e regressão final m8 (20:45).**
  - **m6** (lista de 14): 14/14 passam. As 3 falhas são as de combate de sempre: MonsterBlink, FreeRoamArena_HeightAdvantage… e ThreeShowcaseMonsters… (20 vs 3). Todas antigas e iguais em vaelmora, light e locomotion; ver a nota do MonsterBlink.
  - **m8** (18 monstros, medição localToWorld): MonsterAuthoredIdleTests 18/18; CombatSystemOverhaulTests + FFXICombatSystemTests sem falha nova (as mesmas 3 antigas).
  - **Ferramentas de diagnóstico** em docs/monster_idle_pipeline: weights.py, bl_bones.py, MonsterIdleDiag.cs (copiado só na bancada e removido depois) e unity_diag.sh.
- **Martelo do iron_general e vara do rift_reaper presos na mão (20:55).**
  - **Antes:** no FBX, as duas armas são malhas soltas na raiz, sem peso nem osso pai. A ação própria de cada uma é estática em todos os clipes. No Blender ficavam paradas ao lado do corpo, a cerca de 0,6 m (martelo) e 1,9 m (vara) da mão (weapon_near.py, weapon_track.py).
  - **Agora:** `MonsterModelImportPostprocessor.OnPostprocessModel` põe a arma como filha do osso da mão, mantendo a orientação do asset, e translada a pega autorada para o centro do punho. A tabela está em `MonsterEmbeddedWeaponGrips`, com o perfil do cabo medido por weapon_shape.py.
    - iron_general: martelo em Bone.016, pega no cabo a 0,19 m da ponta.
    - rift_reaper: vara no fim de Bone.003, pega na haste fina a 0,80 m.
    - As curvas antigas da arma nos clipes (caminho da raiz) ficam sem alvo. Os FBX não foram reexportados.
  - **Library que já existe:** precisa reimportar os 2 modelos (o MonsterWeaponGripCapture faz ForceUpdate). Num import do zero o hook já vale.
  - **Teste MonsterEmbeddedWeaponTests, 2/2 (w1):** em Idle, Idle_Authored, Walk, Attack, Skill, Hit e Death, 13 quadros cada:
    - arma filha da mão;
    - nenhum clipe mexe na pose local da arma;
    - pega a 0,00 cm do punho;
    - vértice da mão mais próximo da pega a 5,8 cm (iron) e 2,2 cm (rift), limite 8 cm;
    - a pega acompanha a mão: Attack 70 / 41 cm, Walk 105 / 48 cm, Death 182 / 92 cm.
  - **Mesma rodada:** MonsterAuthoredIdleTests 18/18.
  - **Capturas:** /var/tmp/monster_idles/runs/w1/caps, 7 clipes × 4 instantes × frente/lado, e folhas sheet_*_{front,side}.png.
  - **Aberto:** em arena, MonsterWeaponCatalog também arma ferrum_iron_general (Map → mangual). MonsterWeaponRig.FindHandBone não acha mão em rigs "Bone.0xx" e prende o mangual na raiz. Não mexido aqui.
- **Sem segunda arma do catálogo nos monstros com arma embutida (21:15).**
  - **Confirmado antes da correção** (f0, sonda MonsterCatalogWeaponProbe só na bancada): `AttachIfArmed` armava ferrum_iron_general com wpn_mon_void_cleaver_axe e rift_dimensional_reaper com wpn_mon_crystal_spear (variante 0). As armas ficavam presas na raiz do modelo, porque FindHandBone dava null nas duas mãos dos rigs "Bone.0xx".
  - **Correção:**
    - `MonsterWeaponRig.AttachIfArmed` não arma (devolve null e limpa o rig) quando `MonsterEmbeddedWeaponGrips.TryFindEmbedded` acha a arma embutida já na mão; funciona também com wrapper. Os chamadores (arena, KharDun, captura) já tratam null.
    - `FindHandBone` usa a tabela de pegas: lado da arma = HandBone (esquerda, −X, o modelo olha para +Z), outro lado = OtherHandBone. iron_general: Bone.016 / Bone.037; rift_reaper: Bone.003 / Bone.040.
  - **Teste MonsterEmbeddedWeaponCatalogTests:** os 2 monstros ficam sem arma do catálogo e com a arma embutida na mão, e as mãos certas são achadas. Controle: o paladino continua armado na mão.
  - **f1:** 37/37, com MonsterWeaponCatalogTests, MonsterWeaponClawTrailTests, MonsterEmbeddedWeaponTests e MonsterAuthoredIdleTests.
  - **Captura como na arena** (wrapper + AttachIfArmed): runs/f1/caps/armed_*.png, só a arma embutida, 0 armas do catálogo.

## 2026-12-31 — Auditoria Automatizada Blender 4.0.2

Auditoria estritamente **read-only** em todos os `.fbx` e `.fbx.meta` (zero arquivos binários alterados, zero vídeos gerados), reproduzível via:

`python3 BlenderSource/Scripts/audit_authored_poses_and_fingers.py`

### 1. Resumo — 35/35 `Idle_Authored_*.fbx` (`Game/Assets/Resources/Animations/Hero/`)

- **Cobertura e formato:** `35/35` aprovados (`PASS`), todos `Kaydara FBX Binary` **v7400** (`1,498,556` a `2,144,108` bytes; total `50.91 MB`), `35/35` com `.fbx.meta` válido (`guid` de 32 hexadecimais lowercase, `firstFrame: 1`, `lastFrame: 204`, `loopTime: 1`, `takeName: Scene`).
- **Esqueleto e escala raiz:** `35/35` com exatamente `1` `Armature` (`0` malhas embutidas), rotação raiz `[90.0, 0.0, 0.0]`, translação `[0.0, 0.0, 0.0]`, escala uniforme positiva (`0.0081..0.0100`) e determinante positivo. **`0` divergências de escala** entre os 34 modelos-base e seus respectivos `Idle_Authored_*.fbx` (e `arconte_eter` coincide com `Class_21_NucleoPrimordial.fbx` em `0.008569`).
- **Contagem de ossos:** `34` clipes com `78` ossos (`78` `mixamorig:*`), incluindo **`arconte_eter`** (`1,504,028` bytes, `78` ossos, `789` fcurves, `RotD 3.62°`, `LocD 23.98 mm`, `seam 0.0000°`, `foot_drift 0.000 mm`, GUID `ef87fd644c6540938443f9c700b9e717`); **`hero_prince_anu`** com `110` ossos (`78` `mixamorig:*` + `32` extras, incluindo cadeias de dreads, `1,109` fcurves, `2,144,108` bytes).
- **Animação real confirmada (não estática):** `35/35` com ação `Armature|Scene`, faixa `2..205` no import Blender 4.0.2 (`30 FPS`, duração `6.767 s`; deslocamento de índice +1 em relação a `1..204` no `.meta`), `789..1,109` fcurves e `78..110` ossos animados. Delta máximo de rotação em pose: **`2.94°..92.84°`**; deslocamento máximo de osso: **`22.57..85.18 mm`**; costura de loop (`seam`): `0.0000°` em 29/35 clipes e `0.0396°..0.0685°` em 6 clipes (`hibrida_draconica`, `lancador_orbital`, `luminar`, `psionico`, `quebradora_sistemas`, `tecela_neon`), com `seam_loc = 0.000 mm` em 35/35; deriva máxima de pés no Blender: `0.000..0.005 mm`.

| ID | Bytes | Ver | Ossos | Frames (BL) | RotD (deg) | LocD (mm) | Seam (deg) | Escala | Pe Drift (mm) | Status |
| :--- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | :--- |
| `arcanista_plasma` | 1,504,668 | 7400 | 78 | 2..205 | 5.74 | 26.74 | 0.0000 | 0.0089 | 0.000 | PASS |
| `arconte_eter` | 1,504,028 | 7400 | 78 | 2..205 | 3.62 | 23.98 | 0.0000 | 0.0086 | 0.000 | PASS |
| `atirador_fotons` | 1,499,756 | 7400 | 78 | 2..205 | 3.57 | 26.14 | 0.0000 | 0.0089 | 0.001 | PASS |
| `bio_alquimista` | 1,501,916 | 7400 | 78 | 2..205 | 3.01 | 25.84 | 0.0000 | 0.0084 | 0.001 | PASS |
| `cavaleiro_vazio` | 1,505,932 | 7400 | 78 | 2..205 | 5.74 | 26.24 | 0.0000 | 0.0086 | 0.000 | PASS |
| `cibermonge` | 1,501,516 | 7400 | 78 | 2..205 | 5.74 | 26.45 | 0.0000 | 0.0091 | 0.000 | PASS |
| `corsario_estelar` | 1,516,844 | 7400 | 78 | 2..205 | 80.07 | 81.10 | 0.0000 | 0.0092 | 0.003 | PASS |
| `cronomante_estelar` | 1,499,180 | 7400 | 78 | 2..205 | 3.47 | 23.01 | 0.0000 | 0.0086 | 0.000 | PASS |
| `emissario` | 1,503,772 | 7400 | 78 | 2..205 | 2.96 | 23.64 | 0.0000 | 0.0085 | 0.000 | PASS |
| `engenheiro_balistico` | 1,514,876 | 7400 | 78 | 2..205 | 80.07 | 83.18 | 0.0000 | 0.0095 | 0.000 | PASS |
| `espectro_fase` | 1,502,588 | 7400 | 78 | 2..205 | 4.15 | 24.02 | 0.0000 | 0.0088 | 0.001 | PASS |
| `gemea_celeste` | 1,513,372 | 7400 | 78 | 2..205 | 38.44 | 47.86 | 0.0000 | 0.0091 | 0.002 | PASS |
| `gemeo_abissal` | 1,519,436 | 7400 | 78 | 2..205 | 86.44 | 85.18 | 0.0000 | 0.0093 | 0.005 | PASS |
| `grao_arquiteto_lamina` | 1,506,092 | 7400 | 78 | 2..205 | 92.84 | 80.40 | 0.0000 | 0.0094 | 0.000 | PASS |
| `hero_prince_anu` | 2,144,108 | 7400 | 110 | 2..205 | 78.65 | 59.82 | 0.0000 | 0.0100 | 0.001 | PASS |
| `hero_princess_anu` | 1,510,876 | 7400 | 78 | 2..205 | 51.27 | 47.40 | 0.0000 | 0.0081 | 0.003 | PASS |
| `hibrida_draconica` | 1,516,220 | 7400 | 78 | 2..205 | 70.47 | 66.89 | 0.0396 | 0.0090 | 0.000 | PASS |
| `holografico` | 1,498,556 | 7400 | 78 | 2..205 | 4.02 | 28.02 | 0.0000 | 0.0091 | 0.001 | PASS |
| `inquisidor_psionico` | 1,520,540 | 7400 | 78 | 2..205 | 54.44 | 54.85 | 0.0000 | 0.0094 | 0.004 | PASS |
| `invocador_cosmico` | 1,500,508 | 7400 | 78 | 2..205 | 2.96 | 25.63 | 0.0000 | 0.0089 | 0.000 | PASS |
| `lancador_orbital` | 1,500,988 | 7400 | 78 | 2..205 | 5.74 | 25.75 | 0.0560 | 0.0085 | 0.001 | PASS |
| `luminar` | 1,508,780 | 7400 | 78 | 2..205 | 3.75 | 23.22 | 0.0396 | 0.0083 | 0.000 | PASS |
| `mercenario_dimensional` | 1,523,244 | 7400 | 78 | 2..205 | 80.07 | 81.96 | 0.0000 | 0.0094 | 0.005 | PASS |
| `nucleo_primordial` | 1,502,092 | 7400 | 78 | 2..205 | 4.81 | 24.50 | 0.0000 | 0.0086 | 0.000 | PASS |
| `oraculo_quantico` | 1,504,012 | 7400 | 78 | 2..205 | 3.02 | 23.36 | 0.0000 | 0.0086 | 0.000 | PASS |
| `paladina_solar` | 1,519,276 | 7400 | 78 | 2..205 | 80.07 | 81.09 | 0.0000 | 0.0093 | 0.000 | PASS |
| `psionico` | 1,499,868 | 7400 | 78 | 2..205 | 2.94 | 25.28 | 0.0396 | 0.0086 | 0.000 | PASS |
| `quebradora_sistemas` | 1,512,300 | 7400 | 78 | 2..205 | 76.87 | 81.91 | 0.0685 | 0.0096 | 0.002 | PASS |
| `ronin_cristal` | 1,499,340 | 7400 | 78 | 2..205 | 5.74 | 22.57 | 0.0000 | 0.0087 | 0.000 | PASS |
| `saqueador` | 1,501,388 | 7400 | 78 | 2..205 | 4.74 | 29.65 | 0.0000 | 0.0086 | 0.000 | PASS |
| `sintetizador` | 1,505,836 | 7400 | 78 | 2..205 | 6.12 | 35.96 | 0.0000 | 0.0086 | 0.001 | PASS |
| `sucateiro` | 1,503,452 | 7400 | 78 | 2..205 | 5.74 | 25.02 | 0.0000 | 0.0086 | 0.001 | PASS |
| `tecela_neon` | 1,505,276 | 7400 | 78 | 2..205 | 4.28 | 37.87 | 0.0560 | 0.0088 | 0.001 | PASS |
| `terraformador` | 1,503,676 | 7400 | 78 | 2..205 | 5.74 | 24.48 | 0.0000 | 0.0087 | 0.000 | PASS |
| `vanguarda` | 1,503,500 | 7400 | 78 | 2..205 | 5.74 | 24.68 | 0.0000 | 0.0087 | 0.000 | PASS |

### 2. Pesos de Dedo e Contenção das Juntas — 34 Modelos-Base (`Models/Characters/`)

- **Integridade:** `34/34` modelos (`2` protagonistas + `10` lendários + `22` classes) em Binary FBX **v7400**, `1` `Armature` e `1` malha skinned (`10,161..31,912` vértices; `20,362..69,567` polígonos), todos com os `50` ossos de dedo presentes (`0` ausentes entre as `30` juntas `Thumb/Index/Middle/Ring/Pinky` `2/3/4` por modelo). Nota: `arconte_eter` reutiliza `Class_21_NucleoPrimordial.fbx`.
- **Evolução real desde 2026-12-06:** os **2 protagonistas** agora possuem `30` vertex groups de dedo (`Hero_Male_Base.fbx`: `421` vértices, `R 15/15`, `L 14/15`; `Hero_Female_Base.fbx`: `1,012` vértices, `R 11/15`, `L 11/15`).
- **Motivo pelo qual os pesos de dedo seguem REVERTIDOS nos demais 32 modelos (`10/10` lendários + `22/22` classes):**
  - **`32/32`** têm **`0` vertex groups de dedo** (`FW = 0`; mão 100% rígida em `mixamorig:RightHand` `383..1,434` vértices e `mixamorig:LeftHand` `386..2,042` vértices).
  - Nos `960` pontos de junta avaliados nesses 32 modelos (`480` por mão), apenas **`138/480` (28.8%)** na direita e **`129/480` (26.9%)** na esquerda ficam dentro da malha pelo teste da normal da superfície mais próxima — e **`123/480` (25.6%)** / **`124/480` (25.8%)** pela maioria de paridade de 5 raios (`267/960 = 27.8%` normal; `247/960 = 25.7%` ray parity).
  - Distância média ao contorno da mão nos 32 modelos: `0.60..16.69 cm` (direita, média `2.30 cm`) e `0.51..17.04 cm` (esquerda, média `2.37 cm`). Maiores desvios: `quebradora_sistemas` (`0/15` em ambas as mãos, `16.69 / 17.04 cm`; centroide da malha `mixamorig:RightHand` fica deslocado do osso `RightHandIndex2` em repouso), `luminar` (`4/15` norm / `0/15` ray a `7.08 cm` R e `0/15` a `6.69 cm` L) e `gemea_celeste` (`2.86 / 4.74 cm`). Aplicar pesos sobre pivôs fora da malha reproduz os rasgos e esmagamentos documentados em 2026-12-06.

Coluna `Dentro (n/r)`: `n` = teste de sinal pela normal mais próxima (equivalente ao `fw_align.py`), `r` = maioria de paridade por 5 raios (`BVHTree.ray_cast`).

| ID | Grupo | Arquivo FBX | Escala | Verts Dedo (FW) | Verts Mao (R/L) | R Dentro (n/r) | R Dist Med/Max (cm) | L Dentro (n/r) | L Dist Med/Max (cm) |
| :--- | :--- | :--- | ---: | ---: | ---: | :---: | :---: | :---: | :---: |
| `hero_prince_anu` | Protagonista | `Hero_Male_Base.fbx` | 0.0100 | 421 | 113/127 | 15/15 (15/15) | 0.64 / 1.09 | 14/15 (14/15) | 0.49 / 1.20 |
| `hero_princess_anu` | Protagonista | `Hero_Female_Base.fbx` | 0.0081 | 1012 | 270/301 | 11/15 (11/15) | 0.41 / 0.78 | 11/15 (11/15) | 0.37 / 0.85 |
| `paladina_solar` | Lendário | `Legendary_01_AngelicaSolis.fbx` | 0.0093 | 0 | 809/707 | 7/15 (7/15) | 0.69 / 1.78 | 7/15 (7/15) | 0.66 / 1.57 |
| `grao_arquiteto_lamina` | Lendário | `Legendary_02_ValeriusKorr.fbx` | 0.0094 | 0 | 407/407 | 8/15 (7/15) | 1.18 / 3.88 | 8/15 (7/15) | 1.18 / 3.88 |
| `engenheiro_balistico` | Lendário | `Legendary_03_DanteFerros.fbx` | 0.0095 | 0 | 912/1239 | 7/15 (7/15) | 1.03 / 1.85 | 4/15 (3/15) | 1.47 / 3.19 |
| `inquisidor_psionico` | Lendário | `Legendary_04_LucienVey.fbx` | 0.0094 | 0 | 417/645 | 9/15 (9/15) | 0.79 / 2.35 | 7/15 (7/15) | 0.54 / 1.19 |
| `hibrida_draconica` | Lendário | `Legendary_05_NyraAstria.fbx` | 0.0090 | 0 | 1170/1397 | 5/15 (4/15) | 1.08 / 2.57 | 4/15 (3/15) | 1.40 / 3.37 |
| `quebradora_sistemas` | Lendário | `Legendary_06_RheaVoss.fbx` | 0.0096 | 0 | 882/869 | 0/15 (0/15) | 16.69 / 20.68 | 0/15 (0/15) | 17.04 / 20.85 |
| `mercenario_dimensional` | Lendário | `Legendary_07_KieranAshvale.fbx` | 0.0094 | 0 | 1434/2042 | 8/15 (6/15) | 1.35 / 2.59 | 0/15 (1/15) | 2.18 / 4.68 |
| `gemea_celeste` | Lendário | `Legendary_08A_SeleneVaelor.fbx` | 0.0091 | 0 | 611/844 | 4/15 (0/15) | 2.86 / 5.15 | 3/15 (1/15) | 4.74 / 7.65 |
| `gemeo_abissal` | Lendário | `Legendary_08B_NoxianVaelor.fbx` | 0.0093 | 0 | 600/975 | 3/15 (2/15) | 2.04 / 4.04 | 2/15 (2/15) | 2.07 / 4.50 |
| `corsario_estelar` | Lendário | `Legendary_09_DarianLocke.fbx` | 0.0092 | 0 | 655/971 | 7/15 (6/15) | 0.87 / 2.30 | 3/15 (2/15) | 1.33 / 3.20 |
| `sucateiro` | Classe | `Class_00_Sucateiro.fbx` | 0.0086 | 0 | 496/392 | 1/15 (1/15) | 2.70 / 5.30 | 1/15 (1/15) | 4.42 / 7.88 |
| `bio_alquimista` | Classe | `Class_01_BioAlquimista.fbx` | 0.0084 | 0 | 759/755 | 2/15 (2/15) | 2.04 / 4.43 | 3/15 (3/15) | 1.28 / 3.24 |
| `luminar` | Classe | `Class_02_Luminar.fbx` | 0.0083 | 0 | 383/386 | 4/15 (0/15) | 7.08 / 11.46 | 0/15 (0/15) | 6.69 / 10.70 |
| `terraformador` | Classe | `Class_03_Terraformador.fbx` | 0.0087 | 0 | 663/683 | 6/15 (6/15) | 1.21 / 2.66 | 12/15 (12/15) | 0.91 / 2.19 |
| `vanguarda` | Classe | `Class_04_Vanguarda.fbx` | 0.0087 | 0 | 954/916 | 7/15 (7/15) | 1.55 / 3.63 | 5/15 (5/15) | 1.57 / 3.48 |
| `emissario` | Classe | `Class_05_Emissario.fbx` | 0.0085 | 0 | 499/504 | 3/15 (3/15) | 2.03 / 4.86 | 2/15 (2/15) | 1.90 / 4.09 |
| `sintetizador` | Classe | `Class_06_Sintetizador.fbx` | 0.0086 | 0 | 681/644 | 1/15 (1/15) | 2.10 / 4.52 | 1/15 (1/15) | 1.86 / 3.60 |
| `lancador_orbital` | Classe | `Class_07_LancadorOrbital.fbx` | 0.0085 | 0 | 547/563 | 2/15 (0/15) | 2.21 / 4.95 | 2/15 (2/15) | 2.67 / 5.69 |
| `cibermonge` | Classe | `Class_08_Cibermonge.fbx` | 0.0091 | 0 | 807/800 | 9/15 (9/15) | 0.60 / 2.33 | 12/15 (12/15) | 0.78 / 2.51 |
| `psionico` | Classe | `Class_09_Psionico.fbx` | 0.0086 | 0 | 624/680 | 6/15 (6/15) | 1.95 / 4.86 | 10/15 (10/15) | 0.51 / 1.72 |
| `cronomante_estelar` | Classe | `Class_10_CronomanteEstelar.fbx` | 0.0086 | 0 | 704/751 | 2/15 (2/15) | 2.84 / 5.35 | 2/15 (2/15) | 2.73 / 5.26 |
| `ronin_cristal` | Classe | `Class_11_RoninCristal.fbx` | 0.0087 | 0 | 598/597 | 1/15 (1/15) | 3.13 / 5.97 | 2/15 (2/15) | 2.04 / 4.22 |
| `saqueador` | Classe | `Class_12_Saqueador.fbx` | 0.0086 | 0 | 970/593 | 0/15 (0/15) | 2.56 / 5.57 | 3/15 (3/15) | 1.48 / 3.78 |
| `cavaleiro_vazio` | Classe | `Class_13_CavaleiroVazio.fbx` | 0.0086 | 0 | 561/595 | 2/15 (2/15) | 1.66 / 4.45 | 2/15 (2/15) | 1.60 / 4.36 |
| `oraculo_quantico` | Classe | `Class_14_OraculoQuantico.fbx` | 0.0086 | 0 | 411/389 | 2/15 (2/15) | 3.11 / 5.65 | 3/15 (3/15) | 1.09 / 2.53 |
| `arcanista_plasma` | Classe | `Class_15_ArcanistaPlasma.fbx` | 0.0089 | 0 | 649/633 | 7/15 (7/15) | 0.95 / 2.14 | 7/15 (7/15) | 0.93 / 2.38 |
| `atirador_fotons` | Classe | `Class_16_AtiradorFotons.fbx` | 0.0089 | 0 | 424/552 | 2/15 (2/15) | 1.21 / 2.70 | 2/15 (2/15) | 2.40 / 4.63 |
| `tecela_neon` | Classe | `Class_17_TecelaNeon.fbx` | 0.0088 | 0 | 721/866 | 0/15 (0/15) | 2.80 / 5.71 | 0/15 (0/15) | 2.51 / 5.09 |
| `espectro_fase` | Classe | `Class_18_EspectroFase.fbx` | 0.0088 | 0 | 914/1160 | 10/15 (11/15) | 0.62 / 1.40 | 8/15 (8/15) | 0.77 / 3.10 |
| `invocador_cosmico` | Classe | `Class_19_InvocadorCosmico.fbx` | 0.0089 | 0 | 565/537 | 2/15 (2/15) | 0.88 / 1.79 | 6/15 (6/15) | 3.09 / 7.21 |
| `holografico` | Classe | `Class_20_Holografico.fbx` | 0.0091 | 0 | 661/684 | 6/15 (6/15) | 0.92 / 3.18 | 4/15 (4/15) | 0.97 / 2.64 |
| `nucleo_primordial` | Classe | `Class_21_NucleoPrimordial.fbx` | 0.0086 | 0 | 432/439 | 5/15 (5/15) | 0.79 / 2.44 | 4/15 (4/15) | 1.11 / 2.81 |

### 3. Matriz de Decisão — Pesos de Dedo (aprovação de arte / dono)

| Opção | Escopo | Qualidade visual / risco | Impacto em avatares Unity e custo | Recomendação |
| :--- | :--- | :--- | :--- | :--- |
| **Opção A** — Manter rígido/revertido (padrão atual) | 32 modelos não-protagonistas mantêm `FW = 0` (`mixamorig:*Hand` rígido); protagonistas preservam seus pesos atuais | **Zero rasgo** e zero deformação nas mãos; pega validada por contato malha-da-mão x cabo; dedos não fecham dinamicamente nos 32 modelos | Nenhum; preserva todos os `.fbx.meta` e avatares Humanoid existentes | **Ativa até nova ordem** (segura para produção) |
| **Opção B** — Refazer rig de repouso dos dedos + regerar avatares Humanoid | Mover ossos `2/3/4` e corrigir `roll` para o centro da malha (especialmente `quebradora_sistemas` e `luminar`), repintar pesos e reexportar com `FBX_SCALE_UNITS` | Único caminho para fechamento anatômico limpo dos dedos sem esmagar a luva; risco de regressão se `roll`/eixo de dobra não for calibrado | **Alto:** exige regenerar os **33** avatares Humanoid históricos (32 sem pesos + revisão opcional dos 4/15 pontos externos de `Hero_Female_Base`), rerodar `HeroAuthoredAvatarSync` e recapturar todo o elenco no Unity 6.7 | Recomendada **somente** se houver aprovação dedicada de arte + rodada Unity 6.7 |
| **Opção C** — Pintura manual direcionada de pesos sem mover ossos de repouso | Weight paint manual por personagem mantendo o `rest pose` atual dos ossos | Evita mexer no eixo de dobra do avatar Humanoid, mas **não resolve** pivôs fora da malha (inviável em `quebradora_sistemas` `16.7 cm` e `luminar` `7.1 cm`; viável apenas em mãos próximas como `cibermonge`/`espectro_fase`/`paladina_solar`) | **Médio:** reexportação dos FBX editados preservando escala/hierarquia (`lossyScale` + `BakeMesh`) e validação visual caso a caso no Unity 6.7 | Parcial; útil apenas como piloto localizado em modelos com boa contenção |

### 4. Pendências que Ainda Exigem Unity 6.7

A auditoria acima cobre exclusivamente estrutura binária, hierarquia, curvas/deltas em espaço Blender e contenção geométrica em repouso. Os itens abaixo **não** podem ser verificados sem o Editor **Unity 6.7** e permanecem pendentes de validação na bancada Unity:

- **`HeroAuthoredAvatarSync`** (`Game/Assets/Scripts/Editor/HeroAuthoredAvatarSync.cs`): confirmar sincronização de `humanDescription.skeleton` (`mixamorig:*` x escala `Armature`) para todos os `35` `Idle_Authored_*.fbx`, incluindo **`arconte_eter`** (`hipsY` após `SaveAndReimport`).
- **Enquadramento `BakeMesh` / `SkinnedMeshRenderer`:** validar `smr.transform.lossyScale` e bounds de câmera após qualquer futura reexportação de modelo (evita regressão de câmera nas pernas observada no piloto `luminar`).
- **Suítes EditMode no Unity 6.7:** executar `HeroAuthoredPoseTests` (incl. `HeroBaseModels_HaveAll30FingerBonesMappedInHumanoidAvatar`, `OfficialGenderIdleClip_IsHumanLoopWithFingerCurves`, `PureGenderIdle_SkipsProceduralLayer_AndKeepsPoseOfTheClip`), `CharacterIdlePersonalityTests` (incl. `EveryCatalogCharacter_HasPersonality_WithExistingLoopClip`, `AllCharacters_UseDistinctProfileIdles_WithHighClipVariety`) e checagens de pega/forma de arma (`AuthoredIdle_WeaponGripAndTip_MatchBlender`, `AuthoredIdle_WeaponShape_MatchBlender`).
- **Capturas de palco (stage captures):** gerar e inspecionar visualmente frente/lado/close de mão para `arconte_eter`, protagonistas (`hero_prince_anu`, `hero_princess_anu`), os 10 lendários e as 22 classes no Unity 6.7 (com armas anexadas e auras ativas).
