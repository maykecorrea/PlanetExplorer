using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PlanetDiscover.Core;
using PlanetDiscover.Core.VaelMora;
using PlanetDiscover.Presentation.VaelMora;
using UnityEngine;

namespace PlanetDiscover.Tests.VaelMora
{
    /// <summary>Apresentação do Vael: slots de VFX, orçamento de bloom, lock-on de 2 pontos, falas/legendas, HUD e a luta com arena proxy.</summary>
    public sealed class VaelBossPresentationTests
    {
        sealed class FakeHost : IVaelBossHost
        {
            public Vector3 Feet = new Vector3(0f, 0f, 12f); public float Damage; public Camera Cam;
            public Vector3 HeroFeet => Feet; public bool HeroInvulnerable => false;
            public void DamageHero(float perThousand, Vector3 from) => Damage += perThousand;
            public Camera Camera => Cam; public GameLanguage Language => GameLanguage.BR;
        }

        [Test]
        public void Every_Vfx_Slot_Used_By_The_Presenter_Exists()
        {
            var src = File.ReadAllText(Path.Combine(Application.dataPath, "Scripts/Presentation/VaelMora/VaelBossPresenter.cs"));
            var slots = new HashSet<string>();
            foreach (Match m in Regex.Matches(src, "\"(vael_[a-z_]+)\"")) slots.Add(m.Groups[1].Value);
            Assert.Greater(slots.Count, 25);
            foreach (var s in slots) Assert.IsTrue(VaelVfx.HasSlot(s), "slot de VFX ausente: " + s);
        }

        [Test]
        public void Vfx_Intensity_Budget_Caps_Stacked_Layers()
        {
            var root = new GameObject("t");
            try
            {
                var vfx = VaelVfx.Ensure(root.transform);
                for (int i = 0; i < 20; i++) vfx.Spawn("vael_pend_ring_lit", Vector3.zero, 10f, Color.white, 2f, VaelVfx.Facing.Ground, 2f);
                vfx.Step(0.5f);
                Assert.LessOrEqual(VaelVfx.LastBudgetScale, 1f);
                Assert.AreEqual(VaelVfx.IntensityBudget / (20 * 2f), VaelVfx.LastBudgetScale, 0.02f, "soma limitada ao orçamento");
                Assert.LessOrEqual(VaelVfx.Peak, 1.5f, "teto do tonemap baixo (bloom soma por cima)");
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test]
        public void LockOn_Two_Points_Auto_Chest_At_Distance_And_In_Kneel_Windows()
        {
            Assert.AreEqual(VaelLockTarget.Feet, VaelBossCamera.ResolveLock(VaelLockTarget.Feet, 10f, false));
            Assert.AreEqual(VaelLockTarget.Chest, VaelBossCamera.ResolveLock(VaelLockTarget.Feet, 30f, false), "automático à distância");
            Assert.AreEqual(VaelLockTarget.Chest, VaelBossCamera.ResolveLock(VaelLockTarget.Feet, 5f, true), "janela de ajoelhar/curvar");
            Assert.AreEqual(VaelLockTarget.Chest, VaelBossCamera.ResolveLock(VaelLockTarget.Chest, 5f, false), "manual");
            Assert.AreEqual(1.5f, VaelBossCamera.TransitionSeconds); Assert.That(VaelBossCamera.PullBack, Is.InRange(1.35f, 1.45f));
            Assert.AreEqual(60f, VaelBossCamera.FovFrom); Assert.AreEqual(70f, VaelBossCamera.FovTo);
        }

        [Test]
        public void Hud_Uses_Maykes_Frame_Medallion_And_Hourglass_Art()
        {
            foreach (var path in new[] { VaelBossHud.FrameArt, VaelBossHud.DiamondArt, VaelBossHud.MedallionArt, VaelBossHud.HourglassArt })
                Assert.IsNotNull(Resources.Load<Texture2D>(path), path);
            var fr = Resources.Load<Texture2D>(VaelBossHud.FrameArt);
            Assert.AreEqual(1544, fr.width, "moldura sem redimensionar (9-slice exato)");
            var hud = VaelBossHud.Create(null);
            try { Assert.IsTrue(hud.UsesArt); Assert.AreEqual(0f, hud.FaceGlow(VaelFace.Passado)); }
            finally { Object.DestroyImmediate(hud.gameObject); }
        }

        [Test]
        public void Lines_Have_Maykes_Text_And_Every_Skill_Has_A_Line()
        {
            Assert.AreEqual("Sejam bem-vindos ao meu reino, eu sou Vael. Aqueles que aqui entrarem não retornarão. O tempo de vocês agora é meu.", VaelLines.Get("vael.intro", "pt"));
            Assert.AreEqual("Eons vigiando um relógio quebrado... Malakor corrompeu a própria espiral enquanto eu tentava congelar o erro. Se vieram atravessar meu domínio, provem que habitam o instante — e não a sombra dele.", VaelLines.Get("vael.malakor", "pt"));
            Assert.AreEqual("Você ainda está PRESO AO QUE já acabou.", VaelLines.Get("vael.eco", "pt"));
            Assert.AreEqual("Não corra antes da hora.", VaelLines.Get("vael.sentenca", "pt"));
            Assert.AreEqual("Fique imóvel. Sinta o peso de um segundo que nunca termina.", VaelLines.Get("vael.estase", "pt"));
            Assert.AreEqual("O pêndulo racha... finalmente alguém caminha no ritmo do presente. Mostrem-me se conseguem romper o ciclo!", VaelLines.Get("vael.fasefinal", "pt"));
            Assert.AreEqual("Enfim, poderei seguir no tempo... Estava preso há eons... Adeus...", VaelLines.Get("vael.derrota", "pt"));
            foreach (VaelSkill s in new[] { VaelSkill.EcoDoPassado, VaelSkill.SentencaDoFuturo, VaelSkill.PenduloDaMandala, VaelSkill.MaosDosNichos, VaelSkill.EstaseDasCostelas, VaelSkill.Especial })
            {
                Assert.IsNotNull(VaelLines.Get(VaelBossFight.LineFor(s), "pt"), s.ToString());
                Assert.IsNotNull(VaelLines.Get(VaelBossFight.LineFor(s), "en"), s.ToString());
            }
            Assert.AreEqual(3f, VaelLines.SubtitleSeconds);
        }

        [Test]
        public void Presenter_Runs_Full_Kit_On_Proxy_Arena_With_Hud_Subtitles_And_Dilation()
        {
            var root = new GameObject("arena");
            var camGo = new GameObject("cam"); var cam = camGo.AddComponent<Camera>(); camGo.AddComponent<AudioListener>();
            camGo.transform.position = new Vector3(0f, 10f, 40f);
            try
            {
                var arena = VaelArenaProxy.Build(root.transform, Vector3.zero);
                Assert.AreEqual(5, arena.ArenaRings.Count); Assert.AreEqual(4, arena.NicheCrystals.Count); Assert.IsNotNull(arena.MandalaFloor);
                var host = new FakeHost { Cam = cam };
                var p = VaelBossPresenter.Create(arena, host, root.transform);
                Assert.IsNotNull(p.Model, "modelo do Vael carregado");
                p.Begin();
                Assert.AreEqual(VaelLines.Get("vael.intro", "pt"), p.Hud.LastSubtitle);
                foreach (var s in new[] { VaelSkill.EcoDoPassado, VaelSkill.SentencaDoFuturo, VaelSkill.PenduloDaMandala, VaelSkill.EstaseDasCostelas, VaelSkill.Especial })
                {
                    p.Fight.ForceSkill(s, null);
                    for (int i = 0; i < 700 && p.Fight.Current == s; i++) p.Tick(0.02f);
                }
                // Mãos dos Nichos: herói no feixe → Dilatação −40% e aviso
                host.Feet = new Vector3(arena.NicheCrystals[0].position.x * 0.5f, 0f, arena.NicheCrystals[0].position.z * 0.5f);
                p.Fight.ForceSkill(VaelSkill.MaosDosNichos, null);
                for (int i = 0; i < 80; i++) p.Tick(0.02f);
                Assert.AreEqual(0.6f, p.HeroMoveMultiplier, 1e-3f);
                Assert.Greater(host.Damage, 0f, "golpes chegam ao herói");
                Assert.Greater(VaelVfx.ActiveCount, 0, "VFX ativos");
                Assert.That(p.Hud.HpFill, Is.InRange(0f, 1f));
            }
            finally { Object.DestroyImmediate(root); Object.DestroyImmediate(camGo); foreach (var h in Object.FindObjectsByType<VaelBossHud>(FindObjectsSortMode.None)) Object.DestroyImmediate(h.gameObject); }
        }
    }
}
