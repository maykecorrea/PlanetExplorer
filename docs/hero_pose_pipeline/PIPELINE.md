# Pipeline genérico de pose/idle autorado (referência: Kael / hero_prince_anu)

## Lado Unity (já genérico, no branch anim/hero-pose-0612)
- `IdlePersonality.AuthoredPose` + `AuthoredGripOffsetMeters` + `AuthoredGripTwistDegrees` + `Fallback`; `MakeAuthored(personalidade, clip, offset, twist, mood)` no CharacterIdlePersonalityCatalog.Init (a personalidade procedural vira Fallback automaticamente).
- Driver: com AuthoredPose e o clip ativo, nenhuma camada procedural; só encaixa a arma. Sem o FBX → Fallback.
- Perfil: `IdleClip` novo + `IdleClipFallback` (gameplay); AfkClip idem.
- HeroFingerMapper (editor): mapeia 30 dedos Mixamo no avatar Humanoid (importer chama automaticamente para Hero_Male/Female_Base; estender HeroModelPaths para cada FBX Humanoid novo).
- Captura: `HPC_TAG=BEFORE|AFTER HPC_ID=<perfil> -executeMethod PlanetDiscover.Editor.HeroPoseStageCapture.Run` (frente/3-4/lado/costas + medidas); `HeroAuthoredClipVerifier.Verify` compara mão/ponta com o Blender.
- Testes: copiar HeroAuthoredPoseTests, trocar id/limites.
- Unity SEMPRE via `flock /var/tmp/pd_integ_slot.lock` (script /var/tmp/idles_caps/unity_run.sh), em background gravando `.done`.

## Lado Blender (/var/tmp/hero_pose_authored)
1. `pose_hero.py` (hoje específico ao esqueleto mixamorig + Hero_Male_Mesh): resolve pose por IK/FK em coordenadas de mundo (coluna, ombros, braço, mão, dedos em volta do cabo, mão livre), renderiza 4 câmeras + closes das mãos, mede inclinação de coluna, linha de ombros, penetração dedo×cabo.
2. `keyframe.py`: ação `Hero_HeroicIdle_Sword` (frame 1 = 204, respiração no 102).
3. Export com export_hero_idle.py → FBX Humanoid (armature only).
4. Medir no Unity (HeroAuthoredClipVerifier / HeroPoseStageCapture): torção de punho ~12° → AuthoredGripTwistDegrees (-5° compromisso: -11° alinha ponta, -5° mantém cabo na palma).
## Para cada novo herói Humanoid (Mixamo): trocar nomes de objetos (malha, arma, socket), parâmetros de pose por arma/personalidade (CFG), rodar 1-3, revisar renders, wiring MakeAuthored, captura BEFORE/AFTER, commit.
## Monstros: rigs não-humanoides — auditar esqueleto/clips (Generic vs Humanoid) e definir idle por anatomia (asas, cauda, patas) antes de generalizar; script próprio por família (bípede / quadrúpede / voador / inseto / planta).

## T-pose de referência dos idles autorados (2026-12-06)
Depois de `fix_avatar_meta.py` (que cola o bloco humano do Kael), rode `avsync.sh <nome>`: ele troca as posições dos ossos do esqueleto de referência pelas do avatar do próprio modelo e traz os .meta de volta para pe_heropose. Sem isso o corpo afunda pela diferença de altura do quadril em relação ao Kael.
