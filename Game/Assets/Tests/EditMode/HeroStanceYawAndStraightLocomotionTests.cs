using NUnit.Framework;
using PlanetDiscover.Presentation;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Parado em guarda e parada da corrida com o tronco alinhado ao rumo (&lt; 8°) para Kael e Aelira, sem trocar a pose
    /// de guarda; corrida média = sprint (mesmo clip); NPCs do catálogo sem o andar/corrida tortos do pack Sword &amp; Shield.
    /// </summary>
    public class HeroStanceYawAndStraightLocomotionTests
    {
        private const float Dt = 1f / 30f;

        private static GameObject Spawn(bool female, string profileId, bool combat, out HeroAnimationController anim)
        {
            var prefab = Resources.Load<GameObject>(female ? "Models/Characters/Hero_Female_Base" : "Models/Characters/Hero_Male_Base");
            Assert.IsNotNull(prefab);
            var go = Object.Instantiate(prefab);
            go.transform.rotation = Quaternion.Euler(0f, 37f, 0f); // rumo qualquer: a medida é relativa ao forward
            anim = go.GetComponent<HeroAnimationController>() ?? go.AddComponent<HeroAnimationController>();
            anim.LoadAllClipsFromResources();
            anim.ApplyProfile(profileId, combatStance: combat);
            return go;
        }

        private struct Yaw { public float Hip, Chest, Corr, Weight; }

        private static Yaw MeasureMean(HeroAnimationController anim, int frames, System.Action<int> perFrame = null)
        {
            var a = anim.UnityAnimator;
            Transform root = a.transform;
            Transform lUL = a.GetBoneTransform(HumanBodyBones.LeftUpperLeg), rUL = a.GetBoneTransform(HumanBodyBones.RightUpperLeg);
            Transform lUA = a.GetBoneTransform(HumanBodyBones.LeftUpperArm), rUA = a.GetBoneTransform(HumanBodyBones.RightUpperArm);
            var m = new Yaw();
            for (int i = 0; i < frames; i++)
            {
                perFrame?.Invoke(i);
                anim.EvaluateGraphStepForBatch(Dt);
                Vector3 up = root.up, fwd = root.forward;
                Vector3 hf = Vector3.Cross(Vector3.ProjectOnPlane(rUL.position - lUL.position, up), up);
                Vector3 cf = Vector3.Cross(Vector3.ProjectOnPlane(rUA.position - lUA.position, up), up);
                m.Hip += Vector3.SignedAngle(fwd, hf, up) / frames;
                m.Chest += Vector3.SignedAngle(fwd, cf, up) / frames;
                m.Corr += anim.LastStanceYawCorrectionDeg / frames;
                m.Weight += anim.LastStanceClipWeight / frames;
            }
            return m;
        }

        [TestCase(false, "hero_prince_anu", false)]
        [TestCase(false, "hero_prince_anu", true)]
        [TestCase(true, "hero_princess_anu", false)]
        [TestCase(true, "hero_princess_anu", true)]
        public void GuardIdle_TrunkFacesHeading_Under8Degrees_SameGuardClip(bool female, string profileId, bool combat)
        {
            var go = Spawn(female, profileId, combat, out var anim);
            try
            {
                var prof = CharacterActionProfileCatalog.GetProfile(profileId);
                string guard = combat ? prof.CombatIdleClip : prof.IdleClip;
                Assert.IsTrue(HeroAnimationController.IsStanceYawCorrectedClip(HeroAnimationController.LoadClipByResourceName(guard)), guard);
                Assert.AreSame(HeroAnimationController.LoadClipByResourceName(guard), anim.GetLoadedClip(HeroMotionState.IdleOrStop),
                    "a guarda continua sendo o mesmo clip (só girada)");

                HeroAnimationController.StanceYawCorrectionGlobalEnabled = false;
                var raw = MeasureMean(anim, 20);
                HeroAnimationController.StanceYawCorrectionGlobalEnabled = true;
                var fixd = MeasureMean(anim, 60);
                TestContext.WriteLine($"{profileId} combat={combat} antes quadril={raw.Hip:0.0} tronco={raw.Chest:0.0} | depois quadril={fixd.Hip:0.0} tronco={fixd.Chest:0.0} corr={fixd.Corr:0.0}");
                Assert.LessOrEqual(Mathf.Abs(fixd.Chest), Mathf.Abs(raw.Chest) + 0.5f, "a correção nunca piora o rumo do tronco");
                Assert.Less(Mathf.Abs(fixd.Chest), 8f, "tronco alinhado ao rumo");
                Assert.Less(Mathf.Abs(fixd.Hip), 8f, "quadril alinhado ao rumo");
                Assert.Greater(fixd.Weight, 0.95f);
            }
            finally { HeroAnimationController.StanceYawCorrectionGlobalEnabled = true; Object.DestroyImmediate(go); }
        }

        [TestCase(false, "hero_prince_anu")]
        [TestCase(true, "hero_princess_anu")]
        public void RunStopClip_TrunkFacesHeading_Under8Degrees(bool female, string profileId)
        {
            var go = Spawn(female, profileId, false, out var anim);
            try
            {
                var stop = HeroAnimationController.LoadClipByResourceName(CharacterActionProfileCatalog.GetProfile(profileId).RunStopClip);
                Assert.IsNotNull(stop);
                Assert.IsTrue(HeroAnimationController.IsStanceYawCorrectedClip(stop));
                anim.EvaluateGraphStepForBatch(Dt); // inicializa o grafo
                anim.PlaySpecificClip(stop, instant: true);
                var m = MeasureMean(anim, Mathf.Max(6, Mathf.FloorToInt(stop.length / Dt) - 1));
                TestContext.WriteLine($"{profileId} parada quadril={m.Hip:0.0} tronco={m.Chest:0.0} corr={m.Corr:0.0}");
                Assert.Less(Mathf.Abs(m.Chest), 8f);
                Assert.Less(Mathf.Abs(m.Hip), 8f);
            }
            finally { Object.DestroyImmediate(go); }
        }

        [TestCase(false, "hero_prince_anu")]
        [TestCase(true, "hero_princess_anu")]
        public void IdleToRunToSprint_RunIsUncorrectedAndStraight_SprintUsesSameRunningClip(bool female, string profileId)
        {
            var go = Spawn(female, profileId, false, out var anim);
            try
            {
                MeasureMean(anim, 15);
                var run = MeasureMean(anim, 30, i => anim.SetExplorationLocomotion(1f, false, 0f, Dt, 7f));
                Assert.AreEqual(HeroMotionState.RunForward, anim.CurrentState);
                Assert.AreEqual("Running", HeroAnimationController.GetResourceNameOfClip(anim.GetLoadedClip(HeroMotionState.RunForward)));
                Assert.Less(anim.LastStanceClipWeight, 0.01f, "na corrida não há correção (sai suave da guarda)");
                var sprint = MeasureMean(anim, 30, i => anim.SetExplorationLocomotion(1f, true, 0f, Dt, 7f * 1.38f));
                Assert.AreSame(anim.GetLoadedClip(HeroMotionState.RunForward), anim.GetLoadedClip(HeroMotionState.SprintForward),
                    "sprint continua sendo o clip Running");
                TestContext.WriteLine($"{profileId} corrida tronco={run.Chest:0.0} quadril={run.Hip:0.0} | sprint tronco={sprint.Chest:0.0}");
                Assert.Less(Mathf.Abs(run.Chest), 8f);
                Assert.Less(Mathf.Abs(sprint.Chest), 8f);
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void NoCatalogCharacter_UsesTheTwistedSwordAndShieldWalkOrRun_ForwardLocomotion()
        {
            foreach (var kv in CharacterActionProfileCatalog.AllProfiles)
            {
                var p = kv.Value;
                StringAssert.DoesNotStartWith("Sword_and_Shield_Pack_sword and shield run", p.RunClip ?? "", kv.Key);
                StringAssert.DoesNotStartWith("Sword_and_Shield_Pack_sword and shield walk", p.WalkClip ?? "", kv.Key);
            }
            var ss = WeaponMotionStyleCatalog.GetPreset(WeaponMotionStyle.SwordAndShield);
            Assert.AreEqual("Running", ss.RunForwardClip);
            Assert.AreEqual("ANDARDOHEROI1", ss.WalkForwardClip);
        }

        [Test]
        public void ActorWithoutCatalogProfile_MonsterOrBoss_IsNeverCorrected()
        {
            var prefab = Resources.Load<GameObject>("Models/Characters/Hero_Male_Base");
            var go = Object.Instantiate(prefab);
            try
            {
                var anim = go.GetComponent<HeroAnimationController>() ?? go.AddComponent<HeroAnimationController>();
                anim.LoadAllClipsFromResources();
                anim.EvaluateGraphStepForBatch(Dt);
                anim.PlaySpecificClip(HeroAnimationController.LoadClipByResourceName("Sword_and_Shield_Pack_sword and shield idle"), instant: true);
                for (int i = 0; i < 5; i++) anim.EvaluateGraphStepForBatch(Dt);
                Assert.IsNull(anim.ActiveProfile);
                Assert.AreEqual(0f, anim.LastStanceYawCorrectionDeg);
            }
            finally { Object.DestroyImmediate(go); }
        }

        private static (float hip, float chest) MeasureProfileIdle(string profileId, bool combat, bool corrected, out string clipName, out bool spawned)
        {
            var prof = CharacterActionProfileCatalog.GetProfile(profileId);
            clipName = combat ? prof.CombatIdleClip : prof.IdleClip;
            spawned = false;
            var prefab = Resources.Load<GameObject>(prof.ModelResourcePath);
            if (prefab == null) return (0f, 0f);
            var go = Object.Instantiate(prefab);
            try
            {
                var anim = go.GetComponent<HeroAnimationController>() ?? go.AddComponent<HeroAnimationController>();
                if (anim.UnityAnimator == null || !anim.UnityAnimator.isHuman) return (0f, 0f);
                anim.LoadAllClipsFromResources();
                anim.ApplyProfile(profileId, combatStance: combat);
                spawned = true;
                HeroAnimationController.StanceYawCorrectionGlobalEnabled = corrected;
                var m = MeasureMean(anim, 45);
                return (m.Hip, m.Chest);
            }
            finally { HeroAnimationController.StanceYawCorrectionGlobalEnabled = true; Object.DestroyImmediate(go); }
        }

        [Test]
        public void InquisidorPsionico_OfficialStandingIdle_TrunkUnder8Degrees()
        {
            var raw = MeasureProfileIdle("inquisidor_psionico", false, false, out string clip, out bool ok);
            Assert.IsTrue(ok);
            Assert.AreEqual(CharacterIdlePersonalityCatalog.IdleParadoMasculino, clip);
            var fixd = MeasureProfileIdle("inquisidor_psionico", false, true, out _, out _);
            TestContext.WriteLine($"inquisidor {clip} antes quadril={raw.hip:0.0} tronco={raw.chest:0.0} | depois quadril={fixd.hip:0.0} tronco={fixd.chest:0.0}");
            Assert.Less(Mathf.Abs(fixd.chest), 8f);
            Assert.Less(Mathf.Abs(fixd.hip), 8f);
        }

        /// <summary>Varredura do catálogo inteiro: todo idle e guarda de combate de todo personagem fica a menos de 8° do rumo.</summary>
        [Test]
        public void EveryCatalogCharacter_IdleAndCombatIdle_HipAndTrunkUnder8Degrees()
        {
            var bad = new System.Text.StringBuilder();
            int measured = 0;
            foreach (var kv in CharacterActionProfileCatalog.AllProfiles)
            foreach (bool combat in new[] { false, true })
            {
                if (combat && kv.Value.CombatIdleClip == kv.Value.IdleClip) continue;
                var m = MeasureProfileIdle(kv.Key, combat, true, out string clip, out bool ok);
                if (!ok) continue;
                measured++;
                TestContext.WriteLine($"{kv.Key} {(combat ? "combate" : "parado")} \"{clip}\" quadril={m.hip:0.0} tronco={m.chest:0.0}");
                if (Mathf.Abs(m.hip) >= 8f || Mathf.Abs(m.chest) >= 8f)
                    bad.AppendLine($"{kv.Key} {(combat ? "combate" : "parado")} {clip}: quadril={m.hip:0.0} tronco={m.chest:0.0}");
            }
            Assert.Greater(measured, 20);
            Assert.AreEqual("", bad.ToString(), "idles fora do rumo:\n" + bad);
        }

        [Test]
        public void ProfilelessNpc_OptIn_IsCorrected_ButMonsterWithoutOptIn_IsNot()
        {
            var prefab = Resources.Load<GameObject>("Models/Characters/Hero_Male_Base");
            foreach (bool optIn in new[] { true, false })
            {
                var go = Object.Instantiate(prefab);
                try
                {
                    var anim = go.GetComponent<HeroAnimationController>() ?? go.AddComponent<HeroAnimationController>();
                    anim.LoadAllClipsFromResources();
                    anim.StanceYawCorrectionNpcOptIn = optIn;
                    anim.EvaluateGraphStepForBatch(Dt);
                    anim.PlaySpecificClip(HeroAnimationController.LoadClipByResourceName("IdleSOLDADOPARADO"), instant: true);
                    var m = MeasureMean(anim, 30);
                    if (optIn) { Assert.Less(Mathf.Abs(m.Chest), 8f); Assert.Less(Mathf.Abs(m.Hip), 8f); }
                    else Assert.AreEqual(0f, anim.LastStanceYawCorrectionDeg);
                }
                finally { Object.DestroyImmediate(go); }
            }
        }
    }
}
