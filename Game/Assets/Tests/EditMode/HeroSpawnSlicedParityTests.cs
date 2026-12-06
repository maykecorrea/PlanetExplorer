using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using NUnit.Framework;
using PlanetDiscover.Backend;
using PlanetDiscover.Presentation;
using PlanetDiscover.Presentation.Loading;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// t562u: o spawn fatiado (corrotina) do herói tem que produzir o MESMO herói do caminho síncrono antigo —
    /// componentes, arma, clips, materiais e posição.
    /// </summary>
    public class HeroSpawnSlicedParityTests
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();

        [TearDown]
        public void Cleanup()
        {
            foreach (var go in _spawned) if (go != null) UnityEngine.Object.DestroyImmediate(go);
            _spawned.Clear();
        }

        private static string Fingerprint(HeroRuntimeSpawnAndLocomotion.SpawnedHeroRig rig)
        {
            var sb = new StringBuilder();
            sb.Append("profile=").Append(rig.ProfileId).Append(" model=").Append(rig.ModelResourcePath).Append(" female=").Append(rig.IsFemale)
              .Append(" foot=").Append(rig.FootOffsetY.ToString("0.0000")).Append('\n');
            var t = rig.Transform;
            sb.Append("name=").Append(t.name).Append(" pos=").Append(t.position.ToString("F4")).Append(" rot=").Append(t.rotation.eulerAngles.ToString("F3"))
              .Append(" scale=").Append(t.localScale.ToString("F4")).Append(" parent=").Append(t.parent != null ? t.parent.name : "-").Append('\n');
            // componentes de toda a hierarquia (caminho + tipo), na ordem
            foreach (var c in t.GetComponentsInChildren<Component>(true))
            {
                if (c == null) continue;
                sb.Append(Path(c.transform, t)).Append(':').Append(c.GetType().FullName);
                if (c is Renderer r) sb.Append(" mats=").Append(string.Join(",", r.sharedMaterials.Select(m => m != null ? m.name : "null")))
                                       .Append(" shadows=").Append(r.shadowCastingMode);
                if (c is Transform tr && tr != t) sb.Append(" lp=").Append(tr.localPosition.ToString("F4")).Append(" ls=").Append(tr.localScale.ToString("F4"));
                sb.Append('\n');
            }
            // clips por estado
            var anim = rig.AnimatorController;
            if (anim != null)
                foreach (HeroMotionState s in Enum.GetValues(typeof(HeroMotionState)))
                {
                    var clip = anim.GetLoadedClip(s);
                    sb.Append("clip.").Append(s).Append('=').Append(clip != null ? clip.name : "-").Append('\n');
                }
            sb.Append("profileActive=").Append(anim != null && anim.ActiveProfile != null ? anim.ActiveProfile.ProfileId + " combat=" + anim.IsInCombatStance : "-").Append('\n');
            // arma
            var w = rig.WeaponController;
            sb.Append("weapon.right=").Append(w != null ? w.ActiveRightModelPath : "-").Append(" obj=").Append(w != null && w.RightHandWeapon != null ? Path(w.RightHandWeapon.transform, t) : "-").Append('\n');
            sb.Append("weapon.left=").Append(w != null ? w.ActiveLeftModelPath : "-").Append(" obj=").Append(w != null && w.LeftHandWeaponOrShield != null ? Path(w.LeftHandWeaponOrShield.transform, t) : "-").Append('\n');
            return sb.ToString();
        }

        private static string Path(Transform x, Transform root)
        {
            var parts = new List<string>();
            for (var c = x; c != null && c != root; c = c.parent) parts.Add(c.name);
            parts.Reverse();
            return "/" + string.Join("/", parts);
        }

        private HeroRuntimeSpawnAndLocomotion.SpawnedHeroRig SpawnSync(GameSession session, bool combat)
        {
            var rig = HeroRuntimeSpawnAndLocomotion.SpawnOrReplaceRuntimeHero(null, new Vector3(3f, 0.5f, -2f), 37f, session, null, combat, true);
            Assert.IsNotNull(rig); _spawned.Add(rig.RootObject);
            return rig;
        }

        private HeroRuntimeSpawnAndLocomotion.SpawnedHeroRig SpawnSliced(GameSession session, bool combat, out int steps)
        {
            HeroRuntimeSpawnAndLocomotion.SpawnedHeroRig rig = null;
            var it = HeroRuntimeSpawnAndLocomotion.SpawnOrReplaceRuntimeHeroSliced(null, new Vector3(3f, 0.5f, -2f), 37f, session, r => rig = r,
                null, combat, true, budgetMs: 0f); // orçamento 0: cede o frame em TODA fronteira de etapa
            steps = 0;
            var stack = new Stack<System.Collections.IEnumerator>(); stack.Push(it);
            while (stack.Count > 0 && steps < 10000)
            {
                var e = stack.Peek();
                if (!e.MoveNext()) { stack.Pop(); continue; }
                steps++;
                if (e.Current is System.Collections.IEnumerator sub) stack.Push(sub);
            }
            Assert.IsNotNull(rig, "o spawn fatiado não entregou o rig"); _spawned.Add(rig.RootObject);
            return rig;
        }

        private void AssertSame(GameSession session, bool combat)
        {
            var a = SpawnSync(session, combat);
            string fa = Fingerprint(a);
            string timingsSync = HeroRuntimeSpawnAndLocomotion.LastSpawnTimings;
            UnityEngine.Object.DestroyImmediate(a.RootObject);
            var b = SpawnSliced(session, combat, out int steps);
            string fb = Fingerprint(b);
            Assert.Greater(steps, 4, "o caminho fatiado deveria ceder o frame entre as etapas");
            Assert.Greater(HeroRuntimeSpawnAndLocomotion.LastSpawnFrames, 4);
            if (fa != fb)
            {
                var la = fa.Split('\n'); var lb = fb.Split('\n');
                for (int i = 0; i < Math.Min(la.Length, lb.Length); i++)
                    if (la[i] != lb[i]) Assert.Fail($"diferença na linha {i}:\n sync  : {la[i]}\n fatiado: {lb[i]}\n(linhas {la.Length} vs {lb.Length})");
                Assert.Fail($"nº de linhas difere: {la.Length} vs {lb.Length}");
            }
            Assert.IsNotEmpty(timingsSync);
            StringAssert.Contains("weapon=", HeroRuntimeSpawnAndLocomotion.LastSpawnTimings);
        }

        [Test]
        public void SlicedSpawn_MatchesSyncSpawn_NoSession()
        {
            AssertSame(null, false);
        }

        [Test]
        public void SlicedSpawn_MatchesSyncSpawn_WithSessionAndCombatStance()
        {
            var session = new GameSession(9001);
            AssertSame(session, true);
        }

        [Test]
        public void SlicedSpawn_HasWeaponAndClips()
        {
            var b = SpawnSliced(new GameSession(9002), false, out _);
            Assert.IsNotNull(b.AnimatorController);
            Assert.IsNotNull(b.WeaponController);
            Assert.IsNotNull(b.WeaponController.RightHandWeapon, "arma não montada no caminho fatiado");
            Assert.IsNotNull(b.AnimatorController.GetLoadedClip(HeroMotionState.IdleOrStop));
            Assert.AreEqual(37f, b.Transform.eulerAngles.y, 0.01f);
            Assert.AreEqual(3f, b.Transform.position.x, 1e-4f);
            Assert.AreEqual(-2f, b.Transform.position.z, 1e-4f);
        }

        [Test]
        public void PredictedWeaponPaths_MatchWhatGetsAttached()
        {
            var session = new GameSession(9003);
            var a = SpawnSync(session, false);
            var predicted = CharacterWeaponAttachmentController.PredictLoadoutModelPaths(session.PlayerSquad[0], a.ProfileId);
            Assert.IsNotEmpty(predicted);
            Assert.AreEqual(a.WeaponController.ActiveRightModelPath, predicted[0]);
        }

        [Test]
        public void DreamFontWarmup_PutsAllLabelGlyphsInTheAtlas()
        {
            var it = LoadingWarmup.WarmDreamFont(budgetMs: 0.0);
            int frames = 0;
            while (it.MoveNext() && frames < 100000) frames++;
            Assert.IsTrue(LoadingWarmup.FontWarm);
            var font = LoadingWarmup.LabelFont;
            Assert.IsNotNull(font);
            // garante que estão no atlas agora (re-pedir não muda nada se já estiverem)
            font.RequestCharactersInTexture(LoadingWarmup.LabelGlyphs, LoadingWarmup.LabelFontSize);
            foreach (char c in LoadingWarmup.LabelGlyphs)
                Assert.IsTrue(font.GetCharacterInfo(c, out _, LoadingWarmup.LabelFontSize), $"glifo '{c}' fora do atlas");
            Assert.Greater(frames, 1, "o aquecimento deveria se espalhar por frames");
            StringAssert.Contains("[FontWarm]", LoadingWarmup.LastFontReport);
        }
    }
}
