using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Presentation;
using UnityEditor;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Caranguejo comum rigado (feat/crab-rig): FBX com esqueleto (8 pernas com IK assado, 2 pinças com dedo móvel)
    /// e clipes idle/walk/attack/hit/death; o KharDunCrabCreatureAnimator toca os clipes quando existem e cai no
    /// movimento por código quando não existem. Impacto da pinçada em 0,45 s.
    /// </summary>
    public class KharDunCrabRigTests
    {
        private const string FbxPath = "Assets/Resources/Models/KharDun/monster_devorador_crosta.fbx";
        private readonly List<Object> _spawned = new List<Object>();

        [TearDown]
        public void Cleanup()
        {
            foreach (var o in _spawned) if (o != null) Object.DestroyImmediate(o);
            _spawned.Clear();
            KharDunCrabClipRig.ResetCache();
        }

        // ===== Regras puras =====

        [Test]
        public void Nome_do_take_vira_estado_e_previas_sao_ignoradas()
        {
            Assert.IsTrue(KharDunCrabClipRules.TryParseClipName("idle", out var c)); Assert.AreEqual(CrabClip.Idle, c);
            Assert.IsTrue(KharDunCrabClipRules.TryParseClipName("monster_devorador_crosta|walk", out c)); Assert.AreEqual(CrabClip.Walk, c);
            Assert.IsTrue(KharDunCrabClipRules.TryParseClipName("Armature|ATTACK", out c)); Assert.AreEqual(CrabClip.Attack, c);
            Assert.IsTrue(KharDunCrabClipRules.TryParseClipName("hit", out c)); Assert.AreEqual(CrabClip.Hit, c);
            Assert.IsTrue(KharDunCrabClipRules.TryParseClipName("death", out c)); Assert.AreEqual(CrabClip.Death, c);
            Assert.IsFalse(KharDunCrabClipRules.TryParseClipName("__preview__idle", out _), "prévia do Editor");
            Assert.IsFalse(KharDunCrabClipRules.TryParseClipName("run", out _));
            Assert.IsFalse(KharDunCrabClipRules.TryParseClipName(null, out _));
            for (int i = 0; i < KharDunCrabClipRules.ClipCount; i++)
                Assert.AreEqual((CrabClip)i, KharDunCrabClipRules.TryParseClipName(KharDunCrabClipRules.ClipName((CrabClip)i), out c) ? c : (CrabClip)(-1));
        }

        [Test]
        public void Impacto_da_pincada_e_em_0_45s_igual_ao_combate_e_ao_procedural()
        {
            Assert.AreEqual(0.45f, KharDunCrabClipRules.AttackImpactSeconds, 1e-5f);
            Assert.AreEqual(27, KharDunCrabClipRules.AttackImpactFrame, "quadro 27 a 60 fps");
            Assert.AreEqual(KharDunCrabRules.AttackWindupSeconds + KharDunCrabRules.AttackLungeSeconds, KharDunCrabClipRules.AttackImpactSeconds, 1e-5f,
                "clipe e movimento por código batem no mesmo instante");
            Assert.AreEqual(KharDunCrabRules.AttackTotalSeconds, KharDunCrabClipRules.AttackClipSeconds, 1e-5f, "clipe do bote dura o golpe inteiro");
            Assert.IsTrue(KharDunCrabClipRules.CrossesImpact(0.44f, 0.46f));
            Assert.IsTrue(KharDunCrabClipRules.CrossesImpact(0.44f, 0.45f));
            Assert.IsFalse(KharDunCrabClipRules.CrossesImpact(0.45f, 0.47f), "não dispara duas vezes");
            Assert.IsFalse(KharDunCrabClipRules.CrossesImpact(0.30f, 0.40f));
        }

        [Test]
        public void Mistura_por_estado_soma_1_e_cada_estado_usa_o_seu_clipe()
        {
            var idle = KharDunCrabClipRules.EvaluateMix(0f, -1f, -1f, -1f, 1.5f);
            Assert.AreEqual(1f, idle.Idle, 1e-4f, "parado = idle");
            Assert.AreEqual(0f, idle.SideYawTargetDeg, 1e-4f, "parado encara o alvo");

            var walk = KharDunCrabClipRules.EvaluateMix(KharDunCrabRules.CommonCrabMoveSpeed, -1f, -1f, -1f, 1.5f);
            Assert.AreEqual(1f, walk.Walk, 1e-4f, "andando = walk");
            Assert.AreEqual(KharDunCrabClipRules.SideWalkYawDeg, walk.SideYawTargetDeg, 1e-4f, "anda de lado");

            var atk = KharDunCrabClipRules.EvaluateMix(4.8f, KharDunCrabClipRules.AttackImpactSeconds, -1f, -1f, 1.5f);
            Assert.AreEqual(1f, atk.Attack, 1e-4f, "no impacto o bote está com peso total");
            Assert.AreEqual(0f, atk.SideYawTargetDeg, 1e-4f, "no bote encara o alvo");

            var hit = KharDunCrabClipRules.EvaluateMix(0f, -1f, 0.1f, -1f, 1.5f);
            Assert.AreEqual(1f, hit.Hit, 1e-4f);
            var hitDuringAttack = KharDunCrabClipRules.EvaluateMix(0f, 0.2f, 0.1f, -1f, 1.5f);
            Assert.Greater(hitDuringAttack.Attack, 0.4f, "levar golpe não cancela o bote");
            Assert.Greater(hitDuringAttack.Hit, 0.4f);

            var dead = KharDunCrabClipRules.EvaluateMix(4.8f, 0.3f, 0.1f, 0.5f, 1.5f);
            Assert.AreEqual(1f, dead.Death, 1e-4f, "morte domina tudo");

            for (float sp = 0f; sp < 6f; sp += 0.7f)
            for (float a = -1f; a < 1f; a += 0.13f)
            for (float h = -1f; h < 0.5f; h += 0.21f)
            for (float d = -1f; d < 2f; d += 0.37f)
            {
                var m = KharDunCrabClipRules.EvaluateMix(sp, a, h, d, 1.5f);
                Assert.AreEqual(1f, m.Sum, 1e-4f);
                Assert.GreaterOrEqual(m.Idle, -1e-5f); Assert.GreaterOrEqual(m.Walk, -1e-5f);
                Assert.GreaterOrEqual(m.Attack, -1e-5f); Assert.GreaterOrEqual(m.Hit, -1e-5f); Assert.GreaterOrEqual(m.Death, -1e-5f);
            }
        }

        [Test]
        public void Passo_do_walk_casa_com_a_velocidade_real_da_IA()
        {
            float scale = 1.5478903f; // escala dos caranguejos nas cenas
            foreach (float speed in new[] { 0.8f, 1.5f, 2.5f, KharDunCrabRules.CommonCrabMoveSpeed })
            {
                float rate = KharDunCrabClipRules.WalkPlaybackRate(speed, scale);
                Assert.AreEqual(speed, rate * KharDunCrabClipRules.WalkStrideUnitsPerSecond * scale, 1e-3f, "pé não escorrega a " + speed + " m/s");
            }
            Assert.AreEqual(KharDunCrabClipRules.MinWalkRate, KharDunCrabClipRules.WalkPlaybackRate(0.01f, scale), 1e-5f);
            Assert.AreEqual(KharDunCrabClipRules.MaxWalkRate, KharDunCrabClipRules.WalkPlaybackRate(99f, scale), 1e-5f);
            Assert.LessOrEqual(KharDunCrabClipRules.MaxWalkRate, 3.0f + 1e-5f, "teto do walk ~3x");
        }

        [Test]
        public void Caranguejo_comum_persegue_a_3_2_m_s_e_o_walk_nunca_bate_no_teto()
        {
            Assert.AreEqual(3.2f, KharDunCrabRules.CommonCrabMoveSpeed, 1e-5f);
            Assert.AreEqual(3.2f, KharDunCrabRules.EnemyMoveSpeed(true, false), 1e-5f);
            Assert.AreEqual(3.2f, KharDunCrabRules.EnemyMoveSpeed(true, true), 1e-5f, "General com o mesmo FBX também");
            Assert.AreEqual(KharDunCrabRules.DefaultEnemyMoveSpeed, KharDunCrabRules.EnemyMoveSpeed(false, false), 1e-5f, "outros comuns: velocidade padrão (5,4 m/s desde fix/monster-attack-speed)");
            Assert.AreEqual(KharDunCrabRules.GeneralEnemyMoveSpeed, KharDunCrabRules.EnemyMoveSpeed(false, true), 1e-5f, "outros Generais: velocidade padrão de General");
            float scale = 1.5478903f;
            float needed = KharDunCrabRules.CommonCrabMoveSpeed / (KharDunCrabClipRules.WalkStrideUnitsPerSecond * scale);
            Assert.Less(needed, KharDunCrabClipRules.MaxWalkRate, "na velocidade máxima o walk fica abaixo do teto (sem patinar)");
            Assert.AreEqual(needed, KharDunCrabClipRules.WalkPlaybackRate(KharDunCrabRules.CommonCrabMoveSpeed, scale), 1e-4f);
            // o movimento por código também chega ao passo cheio na velocidade máxima do caranguejo
            var full = KharDunCrabRules.EvaluatePose(1.234f, KharDunCrabRules.CommonCrabMoveSpeed, -1f, -1f, -1f, 1.85f);
            var over = KharDunCrabRules.EvaluatePose(1.234f, 9f, -1f, -1f, -1f, 1.85f);
            Assert.AreEqual(over.RollDeg, full.RollDeg, 1e-4f);
        }

        [Test]
        public void Morte_para_no_ultimo_quadro()
        {
            Assert.AreEqual(KharDunCrabClipRules.DeathClipSeconds, KharDunCrabClipRules.OneShotTime(CrabClip.Death, 9f), 1e-5f);
            Assert.AreEqual(0.3f, KharDunCrabClipRules.OneShotTime(CrabClip.Death, 0.3f), 1e-5f);
            Assert.IsFalse(KharDunCrabClipRules.IsLooping(CrabClip.Death));
            Assert.IsTrue(KharDunCrabClipRules.IsLooping(CrabClip.Idle));
            Assert.IsTrue(KharDunCrabClipRules.IsLooping(CrabClip.Walk));
        }

        // ===== Fallback =====

        [Test]
        public void Sem_clipes_cai_no_movimento_por_codigo_e_desliga_o_Animator_vazio()
        {
            KharDunCrabClipRig.ClipProvider = () => null;
            var parent = Track(new GameObject("Actors"));
            var visual = Track(new GameObject(KharDunCrabRules.CommonCrabAssetId));
            visual.transform.SetParent(parent.transform, false);
            var animator = visual.AddComponent<Animator>();
            var crab = KharDunCrabCreatureAnimator.Attach(visual.transform);
            Assert.IsFalse(crab.UsingClips);
            Assert.IsFalse(animator.enabled, "Animator sem controller fica desligado no fallback");
            Assert.AreEqual(KharDunCrabRules.DeathSeconds, crab.DeathDurationSeconds, 1e-5f);

            Vector3 basePos = visual.transform.localPosition;
            for (int i = 0; i < 20; i++) { crab.transform.position += new Vector3(0.16f, 0f, 0f); crab.Step(1f / 30f); }
            Assert.AreNotEqual(basePos, visual.transform.localPosition, "pose procedural continua");
        }

        [Test]
        public void Rig_incompleto_nao_liga()
        {
            var clips = MakeClips();
            Assert.IsNotNull(KharDunCrabClipRig.ResolveClips(clips));
            var four = clips.Where(c => c.name != "death").ToArray();
            Assert.IsNull(KharDunCrabClipRig.ResolveClips(four), "faltando a morte: fica no procedural");
            Assert.IsNull(KharDunCrabClipRig.ResolveClips(null));
            var withPreview = clips.Concat(new[] { Track(new AnimationClip { name = "__preview__walk" }) }).ToArray();
            var map = KharDunCrabClipRig.ResolveClips(withPreview);
            Assert.AreEqual("walk", map[(int)CrabClip.Walk].name);
        }

        // ===== Com clipes =====

        [Test]
        public void Com_clipes_toca_o_estado_certo_anda_de_lado_e_o_impacto_cai_em_0_45s()
        {
            var clips = MakeClips();
            KharDunCrabClipRig.ClipProvider = () => clips;
            var parent = Track(new GameObject("Actors"));
            var visual = Track(new GameObject(KharDunCrabRules.CommonCrabAssetId));
            visual.transform.SetParent(parent.transform, false);
            var body = new GameObject("body").transform; body.SetParent(visual.transform, false);
            visual.AddComponent<Animator>();

            var crab = KharDunCrabCreatureAnimator.Attach(visual.transform);
            Assert.IsTrue(crab.UsingClips, "Animator + 5 clipes = rig ligado");
            Assert.IsNotNull(visual.GetComponent<KharDunCrabAnimEventReceiver>(), "receptor do evento Impact no Animator");
            Assert.AreEqual(KharDunCrabClipRules.DeathClipSeconds, crab.DeathDurationSeconds, 1e-5f);

            // parado: idle
            for (int i = 0; i < 10; i++) crab.Step(1f / 60f);
            Assert.AreEqual(1f, crab.ClipRig.LastMix.Idle, 1e-3f);
            Assert.Greater(crab.ClipRig.ClipTime(CrabClip.Idle), 0.1, "o idle avança com o grafo manual");
            Assert.AreEqual(Vector3.zero, visual.transform.localPosition, "sem pose procedural por cima do clipe");

            // andando PARA ONDE ENCARA (como a IA com faceMove): walk e corpo de lado.
            // (andar perpendicular ao rosto agora gira o flanco para a direção real — ver LocomotionFootSlideTests)
            for (int i = 0; i < 60; i++) { crab.transform.position += crab.transform.forward * (KharDunCrabRules.CommonCrabMoveSpeed / 60f); crab.Step(1f / 60f); }
            Assert.Greater(crab.ClipRig.LastMix.Walk, 0.95f);
            Assert.Less(crab.SideYawDeg, -80f, "gira de lado andando");
            Assert.Greater(crab.ClipRig.LastMix.WalkRate, 1f, "3,2 m/s acelera o passo");
            Assert.LessOrEqual(crab.ClipRig.LastMix.WalkRate, KharDunCrabClipRules.MaxWalkRate + 1e-4f, "nunca passa do teto");

            // bote: para de andar, encara o alvo, impacto uma vez em 0,45 s
            int impacts = 0; float impactAt = -1f, clock = 0f;
            crab.AttackImpact += () => { impacts++; impactAt = clock; };
            crab.PlayAttack();
            const float dt = 1f / 60f;
            for (int i = 0; i < 60; i++)
            {
                clock += dt; crab.Step(dt);
                if (Mathf.Abs(clock - 0.45f) < dt * 0.5f)
                {
                    Assert.AreEqual(1f, crab.ClipRig.LastMix.Attack, 1e-3f, "no impacto o clipe do bote domina");
                    Assert.AreEqual(0.45f, (float)crab.ClipRig.ClipTime(CrabClip.Attack), 0.01f, "quadro do clipe = relógio do golpe");
                }
            }
            Assert.AreEqual(1, impacts, "um impacto por bote");
            var recv = visual.GetComponent<KharDunCrabAnimEventReceiver>();
            Assert.IsNotNull(recv);
            Debug.Log("CRABRIG_ANIMEVENT_IMPACTS " + recv.ImpactCount);
            Assert.LessOrEqual(recv.ImpactCount, 1, "o evento Impact do clipe nunca dispara duas vezes no mesmo bote");
            Assert.AreEqual(0.45f, impactAt, dt + 1e-4f);
            Assert.Greater(crab.SideYawDeg, -10f, "encarou o alvo");

            // hit e morte
            crab.PlayHit(); crab.Step(dt); crab.Step(dt); crab.Step(dt);
            Assert.Greater(crab.ClipRig.LastMix.Hit, 0.5f);
            crab.PlayDeath();
            for (int i = 0; i < 200; i++) crab.Step(dt);
            Assert.AreEqual(1f, crab.ClipRig.LastMix.Death, 1e-3f);
            Assert.AreEqual(KharDunCrabClipRules.DeathClipSeconds, (float)crab.ClipRig.ClipTime(CrabClip.Death), 0.01f, "morte termina parada no último quadro");

            crab.ResetAlive();
            crab.Step(dt);
            Assert.AreEqual(1f, crab.ClipRig.LastMix.Idle, 1e-3f, "renasce no idle");
            Assert.AreEqual(0f, crab.SideYawDeg, 1f);

            crab.Frozen = true;
            double t0 = crab.ClipRig.ClipTime(CrabClip.Idle);
            crab.Step(0.3f);
            Assert.AreEqual(t0, crab.ClipRig.ClipTime(CrabClip.Idle), 1e-6, "Stop/Petrify congela o clipe");
        }

        [Test]
        public void EvaluateMixWithAlert_NaoTemSaltoDe90GrausAoAcelerarEmCombate()
        {
            // Regressão: com CombatAlert=1, cruzar WalkFullSpeed (0,90 m/s) não pode saltar SideYawTargetDeg de 0° para -90°!
            const float scale = 1.5478903f;
            float prevYaw = 0f;
            for (int i = 0; i <= 150; i++)
            {
                float speed = i * 0.01f;
                var m = KharDunCrabClipRules.EvaluateMixWithAlert(speed, -1f, -1f, -1f, scale, 1f, out _);
                Assert.AreEqual(1f, m.Sum, 1e-4f, "soma 1 em " + speed);
                if (i > 0)
                    Assert.LessOrEqual(Mathf.Abs(m.SideYawTargetDeg - prevYaw), 4f,
                        $"salto brusco de SideYaw em speed={speed:F2} ({prevYaw:F1} -> {m.SideYawTargetDeg:F1})");
                prevYaw = m.SideYawTargetDeg;
            }
            var below = KharDunCrabClipRules.EvaluateMixWithAlert(0.89f, -1f, -1f, -1f, scale, 1f, out _);
            var above = KharDunCrabClipRules.EvaluateMixWithAlert(0.91f, -1f, -1f, -1f, scale, 1f, out _);
            Assert.Less(Mathf.Abs(above.SideYawTargetDeg - below.SideYawTargetDeg), 1f, "contínuo em WalkFullSpeed");
            Assert.Less(below.SideYawTargetDeg, -85f, "a 0,89 m/s andando quase cheio já está virado de lado");
        }

        [Test]
        public void SideYawForMove_NuncaDaPiruetaDe360AoPararOuRecuar()
        {
            // Parar depois de acumular giro além de ±180° escolhe o múltiplo de 360° mais próximo (≤ 90°, sem pião)
            float stopFromNeg270 = KharDunCrabClipRules.SideYawForMove(0f, 0f, -270f);
            Assert.LessOrEqual(Mathf.Abs(stopFromNeg270 - (-270f)), 90.01f, "menor arco de -270° até 0° mod 360°");
            Assert.AreEqual(0f, Mathf.DeltaAngle(0f, stopFromNeg270), 1e-3f);

            float stopFromPos270 = KharDunCrabClipRules.SideYawForMove(0f, 0f, 270f);
            Assert.LessOrEqual(Mathf.Abs(stopFromPos270 - 270f), 90.01f, "menor arco de +270° até 0° mod 360°");
            Assert.AreEqual(0f, Mathf.DeltaAngle(0f, stopFromPos270), 1e-3f);

            // Recuo parcial em -170° normaliza (-90 + -170 = +100°) ANTES de multiplicar por walkW (0,5 → +50°, não -130°)
            float halfBack = KharDunCrabClipRules.SideYawForMove(KharDunCrabClipRules.SideWalkYawDeg * 0.5f, -170f, 0f);
            Assert.AreEqual(50f, halfBack, 1e-3f, "interpola pelo menor quadrante durante marcha parcial");
        }

        [Test]
        public void ApplyTurnInPlaceWalk_MexePernasAoGirarNoLugarSemVazarNoIdleParado()
        {
            var idle = KharDunCrabClipRules.EvaluateMix(0f, -1f, -1f, -1f, 1.548f);
            var still = KharDunCrabClipRules.ApplyTurnInPlaceWalk(idle, 0f, 1.548f, false);
            Assert.AreEqual(1f, still.Idle, 1e-4f, "parado sem girar permanece 100% Idle");
            Assert.AreEqual(0f, still.Walk, 1e-4f);

            var turning = KharDunCrabClipRules.ApplyTurnInPlaceWalk(idle, 140f, 1.548f, false);
            Assert.Greater(turning.Walk, 0.5f, "girando no lugar aciona passos das pernas");
            Assert.AreEqual(1f, turning.Sum, 1e-4f, "pesos continuam somando 1");
            Assert.AreEqual(0f, turning.SideYawTargetDeg, 1e-4f, "nunca realimenta SideYawTargetDeg");

            var duringAttack = KharDunCrabClipRules.ApplyTurnInPlaceWalk(idle, 200f, 1.548f, true);
            Assert.AreEqual(0f, duringAttack.Walk, 1e-4f, "não interfere em one-shots (attack/hit/death)");
        }

        [Test]
        public void SyncPosition_E_AttackLunge_NaoInjetamVelocidadeDeCaminhada()
        {
            var clips = MakeClips();
            KharDunCrabClipRig.ClipProvider = () => clips;
            var parent = Track(new GameObject("Actors"));
            var visual = Track(new GameObject(KharDunCrabRules.CommonCrabAssetId));
            visual.transform.SetParent(parent.transform, false);
            var body = new GameObject("body").transform; body.SetParent(visual.transform, false);
            var animator = visual.AddComponent<Animator>();

            var crab = KharDunCrabCreatureAnimator.Attach(visual.transform);
            Assert.AreEqual(AnimatorCullingMode.AlwaysAnimate, animator.cullingMode, "nunca congela pernas na borda da câmera");

            // Snap de spawn/teleporte de 4 metros sincronizado não pode disparar Walk/SideYaw
            crab.transform.position += new Vector3(4f, 0f, 0f);
            crab.SyncPosition();
            crab.Step(1f / 60f);
            Assert.Less(crab.CurrentSpeed, 0.05f, "SyncPosition zera velocidade após snap no terreno");
            Assert.AreEqual(0f, crab.SideYawDeg, 1f);

            // Deslocamento do bote (StepStrikeTowards) durante PlayAttack não pode contaminar _speed
            crab.PlayAttack();
            for (int i = 0; i < 20; i++)
            {
                crab.transform.position += crab.transform.forward * 0.06f;
                crab.Step(1f / 60f);
            }
            Assert.Less(crab.CurrentSpeed, 0.1f, "avanço do bote não vira velocidade de caminhada lateral");
        }

        // ===== Asset importado =====

        [Test]
        public void FBX_rigado_tem_os_5_clipes_com_loops_e_evento_Impact()
        {
            var clips = AssetDatabase.LoadAllAssetsAtPath(FbxPath).OfType<AnimationClip>()
                .Where(c => !c.name.StartsWith("__preview__")).ToArray();
            var map = KharDunCrabClipRig.ResolveClips(clips);
            Assert.IsNotNull(map, "idle, walk, attack, hit e death no FBX: " + string.Join(",", clips.Select(c => c.name)));
            for (int i = 0; i < KharDunCrabClipRules.ClipCount; i++)
            {
                var c = (CrabClip)i;
                Assert.AreEqual(KharDunCrabClipRules.ClipSeconds(c), map[i].length, 1f / 60f + 1e-3f, c + " duração");
                Assert.AreEqual(KharDunCrabClipRules.IsLooping(c), map[i].isLooping, c + " loop");
            }
            var ev = AnimationUtility.GetAnimationEvents(map[(int)CrabClip.Attack]);
            Assert.IsTrue(ev.Any(e => e.functionName == KharDunCrabClipRules.ImpactEventName && Mathf.Abs(e.time - 0.45f) < 0.01f), "evento Impact em 0,45 s");
            Assert.IsNotNull(KharDunCrabClipRig.ResolveClips(Resources.LoadAll<AnimationClip>(KharDunCrabClipRig.ResourcesModelPath)), "o player acha os clipes por Resources");

            var imp = (ModelImporter)AssetImporter.GetAtPath(FbxPath);
            Assert.AreEqual(ModelImporterAnimationType.Generic, imp.animationType);
            Assert.IsTrue(imp.importAnimation);
        }

        [Test]
        public void FBX_rigado_tem_esqueleto_completo_e_mesma_escala_eixo_e_pivo_do_estatico()
        {
            var root = AssetDatabase.LoadAssetAtPath<GameObject>(FbxPath);
            Assert.IsNotNull(root);
            Assert.AreEqual(KharDunCrabRules.CommonCrabAssetId, root.name);
            Assert.AreEqual(Vector3.zero, root.transform.localPosition);
            Assert.Less(Quaternion.Angle(Quaternion.identity, root.transform.localRotation), 0.01f, "raiz sem rotação (a cena sobrescreve só o giro Y)");
            Assert.AreEqual(Vector3.one, root.transform.localScale);
            Assert.IsNotNull(root.GetComponent<Animator>(), "Generic: Animator na raiz");

            var smr = root.GetComponentInChildren<SkinnedMeshRenderer>(true);
            Assert.IsNotNull(smr, "malha com skin");
            var names = new HashSet<string>(smr.bones.Where(b => b != null).Select(b => b.name));
            foreach (var leg in new[] { "L1", "L2", "L3", "L4", "R1", "R2", "R3", "R4" })
                foreach (var seg in new[] { "_thigh", "_shin", "_foot" })
                    Assert.IsTrue(names.Contains(leg + seg), leg + seg);
            foreach (var cl in new[] { "CL", "CR" })
                foreach (var seg in new[] { "_arm", "_fore", "_hand", "_finger" })
                    Assert.IsTrue(names.Contains(cl + seg), cl + seg);
            Assert.IsTrue(names.Contains("body") && names.Contains("carapace"));
            Assert.IsFalse(names.Any(n => n.EndsWith("_ik") || n.EndsWith("_pole")), "controles de IK não vão para o jogo (IK assado em FK)");

            // bounds no espaço da RAIZ iguais aos da malha estática original importada pelo Unity
            // (medido no Unity: min (-1.0044, -0.0017, -0.7707), max (1.0045, 1.0643, 0.7840); pinças para +Z)
            Assert.Greater(smr.sharedMesh.vertexCount, 3000, "mesma malha (o Unity solda vértices: 5886 no Blender)");
            Vector3 mn = Vector3.one * 99f, mx = -Vector3.one * 99f;
            foreach (var v in smr.sharedMesh.vertices)
            {
                Vector3 w = root.transform.InverseTransformPoint(smr.transform.TransformPoint(v));
                mn = Vector3.Min(mn, w); mx = Vector3.Max(mx, w);
            }
            Assert.AreEqual(-1.0044f, mn.x, 0.005f, "x min"); Assert.AreEqual(1.0045f, mx.x, 0.005f, "x max");
            Assert.AreEqual(0f, mn.y, 0.01f, "pés no chão (y=0)"); Assert.AreEqual(1.064f, mx.y, 0.01f, "altura");
            Assert.AreEqual(-0.7707f, mn.z, 0.005f, "traseira"); Assert.AreEqual(0.784f, mx.z, 0.005f, "frente (pinças) para +Z, como o estático");
            Assert.AreEqual("Prop_monster_devorador_crosta", smr.sharedMaterial != null ? smr.sharedMaterial.name : "", "material remapeado");
        }

        [Test]
        public void Cenas_continuam_ligadas_a_raiz_do_FBX()
        {
            // As instâncias nas cenas A e C sobrescrevem posição/escala/giro/nome pela raiz do FBX (fileIDs abaixo).
            var root = AssetDatabase.LoadAssetAtPath<GameObject>(FbxPath);
            Assert.IsTrue(AssetDatabase.TryGetGUIDAndLocalFileIdentifier(root, out string guid, out long goId));
            Assert.AreEqual("1f14c96016f9c4b4093d148aceb5c648", guid, "GUID do .meta original mantido");
            Assert.AreEqual(919132149155446097L, goId, "GameObject raiz");
            Assert.IsTrue(AssetDatabase.TryGetGUIDAndLocalFileIdentifier(root.transform, out _, out long trId));
            Assert.AreEqual(-8679921383154817045L, trId, "Transform raiz");
        }

        [Test]
        public void Cenas_A_e_C_so_referenciam_objetos_que_existem_no_FBX_rigado()
        {
            // Toda referência das cenas ao FBX (overrides m_Modifications, objetos "stripped", LODGroup) tem que apontar para
            // um objeto que existe no FBX rigado e com o tipo certo. O MeshRenderer da raiz virou SkinnedMeshRenderer no filho:
            // as cenas precisam apontar para o fileID do SkinnedMeshRenderer, senão o override de material se perde.
            const string guid = "1f14c96016f9c4b4093d148aceb5c648";
            var ids = new Dictionary<long, string>();
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath(FbxPath))
                if (o != null && AssetDatabase.TryGetGUIDAndLocalFileIdentifier(o, out _, out long id)) ids[id] = o.GetType().Name + ":" + o.name;
            var smr = AssetDatabase.LoadAssetAtPath<GameObject>(FbxPath).GetComponentInChildren<SkinnedMeshRenderer>(true);
            Assert.IsTrue(AssetDatabase.TryGetGUIDAndLocalFileIdentifier(smr, out _, out long smrId));
            string table = "SkinnedMeshRenderer fileID=" + smrId + " | " + string.Join(" ; ", ids.Select(kv => kv.Key + "=" + kv.Value));
            Debug.Log("CRABRIG_FILEIDS " + table);

            var refRx = new System.Text.RegularExpressions.Regex(@"\{fileID: (-?\d+), guid: " + guid + @", type: 3\}");
            var strippedRx = new System.Text.RegularExpressions.Regex(@"--- !u!(\d+) &\d+ stripped\n(\w+):\n  m_CorrespondingSourceObject: \{fileID: (-?\d+), guid: " + guid);
            foreach (var scene in new[] { "Scene_KharDun_CenarioA", "Scene_KharDun_CenarioC" })
            {
                string text = System.IO.File.ReadAllText(System.IO.Path.Combine(Application.dataPath, "Scenes", scene + ".unity"));
                int n = 0;
                foreach (System.Text.RegularExpressions.Match m in refRx.Matches(text))
                {
                    long id = long.Parse(m.Groups[1].Value);
                    if (id == 100100000) continue; // a própria instância de prefab do modelo
                    n++;
                    Assert.IsTrue(ids.ContainsKey(id), scene + ": referência a fileID " + id + " que não existe no FBX. " + table);
                }
                Assert.Greater(n, 0, scene + " usa o caranguejo");
                foreach (System.Text.RegularExpressions.Match m in strippedRx.Matches(text))
                {
                    long id = long.Parse(m.Groups[3].Value);
                    Assert.IsTrue(ids.TryGetValue(id, out string what), scene + ": stripped " + m.Groups[2].Value + " -> " + id);
                    Assert.IsTrue(what.StartsWith(m.Groups[2].Value + ":"), scene + ": objeto stripped " + m.Groups[2].Value + " aponta para " + what);
                }
                Assert.IsFalse(text.Contains("fileID: -7511558181221131132, guid: " + guid), scene + ": ainda aponta para o MeshRenderer do FBX estático");
            }
            // o material especial de uma das instâncias da cena A continua lá (override no SkinnedMeshRenderer)
            string a = System.IO.File.ReadAllText(System.IO.Path.Combine(Application.dataPath, "Scenes", "Scene_KharDun_CenarioA.unity"));
            Assert.IsTrue(a.Contains("{fileID: " + smrId + ", guid: " + guid + ", type: 3}\n      propertyPath: 'm_Materials.Array.data[0]'\n      value: \n      objectReference: {fileID: 2100000, guid: c29983be54a301246bc3a038be90d17f"),
                "override do material especial (Prop_monster_devorador_crosta_em_5861) agora no SkinnedMeshRenderer");
        }

        // ===== util =====

        private T Track<T>(T o) where T : Object { _spawned.Add(o); return o; }

        private AnimationClip[] MakeClips()
        {
            var list = new List<AnimationClip>();
            for (int i = 0; i < KharDunCrabClipRules.ClipCount; i++)
            {
                var c = (CrabClip)i;
                var clip = new AnimationClip { name = KharDunCrabClipRules.ClipName(c), frameRate = 60f };
                float len = KharDunCrabClipRules.ClipSeconds(c);
                clip.SetCurve("body", typeof(Transform), "localPosition.y", AnimationCurve.Linear(0f, 0.1f * i, len, 0.1f * i + 0.05f));
                if (KharDunCrabClipRules.IsLooping(c))
                {
                    var s = AnimationUtility.GetAnimationClipSettings(clip); s.loopTime = true; AnimationUtility.SetAnimationClipSettings(clip, s);
                }
                if (c == CrabClip.Attack)
                    AnimationUtility.SetAnimationEvents(clip, new[] { new AnimationEvent { functionName = KharDunCrabClipRules.ImpactEventName, time = KharDunCrabClipRules.AttackImpactSeconds } });
                list.Add(Track(clip));
            }
            return list.ToArray();
        }
    }
}
