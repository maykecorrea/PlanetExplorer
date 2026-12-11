using NUnit.Framework;
using PlanetDiscover.Core.VaelMora;
using PlanetDiscover.Presentation.VaelMora;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetDiscover.Tests.VaelMora
{
    /// <summary>
    /// Valida o layout AAA de todos os Bosses (HUDs no corredor superior central sem colidir com Party/Minimapa,
    /// máscaras pontiagudas sem cantos vazando, visibilidade exclusiva, e arena 3D da Árvore sem cilindro verde chapado).
    /// </summary>
    public sealed class BossLayoutAndHudAuditTests
    {
        [Test]
        public void AllVaelMoraBossHuds_FitInsideSafeTopCorridor_AndUseChevronMasks()
        {
            // Em 1920×1080: Party/Herói + buffs ocupam x ∈ [0..510], Minimapa ocupa x ∈ [1540..1920].
            // Barras de boss refinadas: imponentes, mas contidas no centro (meia-largura <= 340 px) com folga ampla!
            const float maxBalancedHalfWidth = 340f;

            var tree = AncestralTreeHud.Create(null);
            var serp = CosmicSerpentHud.Create(null);
            var glob = GlobKingHud.Create(null);
            var vael = VaelBossHud.Create(null);
            try
            {
                // 1) Árvore Ancestral (grande mas equilibrada: 440×24; moldura ~593px)
                tree.Show(true);
                Assert.IsTrue(tree.Visible);
                Assert.That(AncestralTreeHud.BarWidth, Is.InRange(380f, 480f), "Barra da Árvore deve ser imponente mas não gigante.");
                Assert.IsNotNull(tree.GetComponentInChildren<Mask>(true), "AncestralTreeHud deve mascarar preenchimento no vão pontiagudo.");
                var treeFrame = tree.transform.Find("TreeBossBar/MaykeFrame") as RectTransform;
                Assert.IsNotNull(treeFrame);
                Assert.LessOrEqual(treeFrame.sizeDelta.x * 0.5f, maxBalancedHalfWidth, "Moldura da Árvore deve ficar bem contida no centro sem encostar na Party/Buffs.");
                var soldierIcon = tree.transform.Find("TreeBossBar/SoldierIcon") as RectTransform;
                Assert.IsNotNull(soldierIcon);
                Assert.Less(soldierIcon.anchoredPosition.y, 0f, "Contador de soldados deve ficar centralizado abaixo da barra, nunca sobre o cartão da party.");
                float soldierLeft = 960f + soldierIcon.anchoredPosition.x - soldierIcon.sizeDelta.x * 0.5f;
                Assert.GreaterOrEqual(soldierLeft, 700f, $"Ícone de soldado ({soldierLeft:F0}px) deve ficar centralizado longe do cartão da party.");

                // 2) Serpente Cósmica
                serp.Show(true);
                Assert.IsTrue(serp.Visible);
                Assert.That(CosmicSerpentHud.BarWidth, Is.InRange(420f, 540f));
                Assert.IsNotNull(serp.GetComponentInChildren<Mask>(true), "CosmicSerpentHud deve mascarar preenchimento no vão do mármore.");
                var serpFrame = serp.transform.Find("SerpentBossBar/MaykeFrame") as RectTransform;
                Assert.IsNotNull(serpFrame);
                Assert.LessOrEqual(serpFrame.sizeDelta.x * 0.5f, maxBalancedHalfWidth, "Moldura da Serpente não pode invadir Party/Minimapa.");
                var head0 = serp.transform.Find("SerpentBossBar/HeadIcon_0") as RectTransform;
                Assert.IsNotNull(head0);
                Assert.Less(head0.anchoredPosition.y, 0f, "Ícones das 3 cabeças devem ficar centralizados abaixo da barra, longe do cartão do herói.");
                float headLeft = 960f + head0.anchoredPosition.x - head0.sizeDelta.x * 0.5f;
                Assert.GreaterOrEqual(headLeft, 700f, "Ícones da Serpente não podem invadir o cartão do herói.");

                // 3) Rei Glob
                glob.Show(true);
                Assert.IsTrue(glob.Visible);
                Assert.IsNotNull(glob.GetComponentInChildren<Mask>(true), "GlobKingHud deve mascarar preenchimento no vão hexagonal.");
                var globBar = glob.transform.Find("GlobBossBar") as RectTransform;
                var globFrame = glob.transform.Find("GlobBossBar/MaykeFrame") as RectTransform;
                var globTitle = glob.transform.Find("GlobBossBar/Title") as RectTransform;
                Assert.IsNotNull(globBar);
                Assert.IsNotNull(globFrame);
                Assert.IsNotNull(globTitle);
                Assert.LessOrEqual(globFrame.sizeDelta.x * 0.5f, maxBalancedHalfWidth, "Moldura do Glob não pode invadir Party/Minimapa.");
                Assert.Greater(globTitle.anchoredPosition.y, 50f, "Título do Rei Glob deve ficar limpo ACIMA da moldura (nunca dentro do ferro).");
                // Borda superior da arte visível (y_top_outer=116/504 -> 0.270 acima do centro) não pode cortar acima do topo da tela (y=0)
                float globVisibleTop = globBar.anchoredPosition.y + globFrame.sizeDelta.y * ((252f - 116f) / 504f);
                Assert.LessOrEqual(globVisibleTop, -8f, $"Moldura do Glob não pode cortar no topo da tela (topo={globVisibleTop:F1}px).");

                // 4) Vael — O Mestre do Tempo
                vael.SetVisible(true);
                Assert.IsTrue(vael.Visible);
                Assert.That(VaelBossHud.BarWidthFraction, Is.InRange(0.26f, 0.34f), "Barra do Vael deve ser imponente mas equilibrada no corredor central.");
                var med = vael.transform.Find("Medallion") as RectTransform;
                Assert.IsNotNull(med);
                float medLeft = 1920f * (0.5f - VaelBossHud.BarWidthFraction * 0.5f) + med.offsetMin.x;
                Assert.GreaterOrEqual(medLeft, 460f, $"Medalhão do Vael ({medLeft:F0}px) deve ter folga ampla do cartão do herói.");
                var hg = vael.transform.Find("Hourglass") as RectTransform;
                Assert.IsNotNull(hg);
                Assert.GreaterOrEqual(hg.offsetMin.y, 85f, "Ampulheta do Vael deve ficar acima da barra cósmica de EXP.");
            }
            finally
            {
                Object.DestroyImmediate(tree.gameObject);
                Object.DestroyImmediate(serp.gameObject);
                Object.DestroyImmediate(glob.gameObject);
                Object.DestroyImmediate(vael.gameObject);
            }
        }

        [Test]
        public void AncestralTreeAndSoldiers_AreTargetableAndTakeDamage_ThroughUnifiedBossCombat()
        {
            var go = new GameObject("VaelMoraBossCombatAudit");
            var heroGo = new GameObject("TestHero");
            var worldGo = new GameObject("TestWorld");
            var treeGo = new GameObject("TestGiantTree");
            try
            {
                var ctrl = go.AddComponent<VaelMoraSceneRuntimeController>();
                ctrl.AutoInitialize = false;
                ctrl.Session = new PlanetDiscover.Backend.GameSession(9191);

                var world = worldGo.AddComponent<VaelMoraWorld>();
                world.SurfaceRoot = worldGo.transform;
                treeGo.transform.SetParent(worldGo.transform, false);
                treeGo.transform.position = new Vector3(VaelMoraLayout.GiantTreeArena.X, 0f, VaelMoraLayout.GiantTreeArena.Z);
                world.GiantTree = treeGo.transform;
                heroGo.transform.position = treeGo.transform.position + new Vector3(6.5f, 1.0f, 0f);

                var tCtrl = typeof(VaelMoraSceneRuntimeController);
                var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public;
                tCtrl.GetProperty("World", flags)?.SetValue(ctrl, world);
                tCtrl.GetField("_hero", flags)?.SetValue(ctrl, heroGo.transform);
                tCtrl.GetMethod("InitCombatBridge", flags)?.Invoke(ctrl, null);

                // Entra em combate com a Árvore Ancestral e inicializa TreeFight
                ctrl.Tree.StartCombat();
                var treeFight = new AncestralTreeFight();
                tCtrl.GetProperty("TreeFight", flags)?.SetValue(ctrl, treeFight);

                Assert.IsTrue(ctrl.IsBossTargetValid(VmBossTargetKind.AncestralTree, 0), "Árvore Ancestral deve ser um alvo válido em combate.");
                int hpBefore = ctrl.Tree.Hp;
                int dealt = ctrl.ApplyHeroDamageToBoss(VmBossTargetKind.AncestralTree, 0, 1.0f, false, false, PlanetDiscover.Core.Combat.ElementType.Physical, false);
                Assert.Greater(dealt, 0, "Golpe unificado do herói deve causar dano positivo na Árvore Ancestral.");
                Assert.Less(ctrl.Tree.Hp, hpBefore, "HP da Árvore Ancestral deve diminuir ao ser atingida.");

                // Invoca Soldados da Clareira e valida que cada soldado é alvejável e sofre dano
                var ev = new System.Collections.Generic.List<TreeEvent>();
                treeFight.Force(TreeSkill.ChamadoClareira, 6.5f, 0f, ev);
                Assert.Greater(treeFight.Soldiers.Count, 0, "Chamado da Clareira deve invocar soldados.");
                var sol = treeFight.Soldiers[0];
                Assert.IsTrue(ctrl.IsBossTargetValid(VmBossTargetKind.TreeSoldier, sol.Id), "Soldado da Clareira deve ser alvo válido.");
                int solHpBefore = sol.Hp;
                int solDealt = ctrl.ApplyHeroDamageToBoss(VmBossTargetKind.TreeSoldier, sol.Id, 1.0f, false, false, PlanetDiscover.Core.Combat.ElementType.Physical, false);
                Assert.Greater(solDealt, 0, "Golpe no Soldado da Clareira deve causar dano.");
                Assert.Less(sol.Hp, solHpBefore, "HP do Soldado deve cair ao ser golpeado.");
            }
            finally
            {
                Object.DestroyImmediate(treeGo);
                Object.DestroyImmediate(worldGo);
                Object.DestroyImmediate(heroGo);
                Object.DestroyImmediate(go);
                Physics.SyncTransforms();
            }
        }

        [Test]
        public void AncestralTreeArena_HasNoFlatSolidGreenCylinder_AndUsesSculptedBoundaryAndWaterPockets()
        {
            var root = new GameObject("BossArenaAudit");
            try
            {
                var w = VaelMoraWorldBuilder.Build(root.transform);
                var arenaCircle = VaelMoraMapDresser.FindDeep(w.SurfaceRoot, "Arena_Circle");
                Assert.IsNotNull(arenaCircle, "Container Arena_Circle deve existir na Clareira Ancestral.");
                Assert.IsNull(arenaCircle.GetComponent<MeshRenderer>(), "Arena_Circle não pode mais ser um cilindro verde sólido chapado!");
                Assert.GreaterOrEqual(arenaCircle.childCount, 12, "Arena_Circle deve conter pedras rúnicas esculpidas no perímetro da clareira.");

                Assert.GreaterOrEqual(w.AcidPocketRenderers.Count, 3, "Focos ácidos da clareira devem existir.");
                foreach (var r in w.AcidPocketRenderers)
                {
                    Assert.IsNotNull(r?.sharedMaterial);
                    Assert.AreEqual(PlanetDiscover.Presentation.RealisticWaterSurfaceLibrary.UnifiedWaterShaderName, r.sharedMaterial.shader.name,
                        "Focos ácidos da Clareira devem usar a água verde física realista padronizada.");
                }
            }
            finally
            {
                Object.DestroyImmediate(root);
                Physics.SyncTransforms();
            }
        }
    }
}
