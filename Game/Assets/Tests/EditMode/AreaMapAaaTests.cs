using System.Collections.Generic;
using NUnit.Framework;
using PlanetDiscover.Core.Navigation;
using PlanetDiscover.Presentation;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>Mapa de área grande (N): tela grande/responsiva, pan/zoom limitados, recentrar, relevo 3D leve e marcos da cena.</summary>
    public sealed class AreaMapAaaTests
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            foreach (var go in _spawned) if (go != null) Object.DestroyImmediate(go);
            _spawned.Clear();
            HudSafeArea.ResetForTests();
            KharDunHudMinimap.ClearFogMemoryForTests();
        }

        private sealed class Src : IKharDunMinimapSource, IKharDunMinimapLandmarkSource
        {
            public WalkGridNavGraph Nav { get; set; }
            public string ZoneTitle => "Cidade do Koor";
            public bool IsCave => true;
            public Transform Hero { get; set; }
            public Transform Partner => null;
            public float CameraYawDegrees => 0f;
            public void CollectMarkers(List<KharDunHudMinimap.Marker> into) { }
            public void CollectLandmarks(List<KharDunMapLandmark> into)
            {
                into.Add(new KharDunMapLandmark { Kind = KharDunLandmarkKind.Crystal, WorldX = 10f, WorldZ = 10f, Radius = 1f, Height = 3f });
                into.Add(new KharDunMapLandmark { Kind = KharDunLandmarkKind.Pillar, WorldX = 20f, WorldZ = 25f, Radius = 0.8f, Height = 5f });
            }
        }

        private KharDunHudMinimap Make(out Transform canvas, out WalkGridNavGraph nav)
        {
            var go = new GameObject("TestCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            _spawned.Add(go);
            go.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            canvas = go.transform;
            var hero = new GameObject("Hero"); _spawned.Add(hero);
            nav = new WalkGridNavGraph(60, 40, 3.2f, 0.45f, (x, y) => x >= 3 && y >= 3 && x < 57 && y < 37, (x, y) => 0);
            hero.transform.position = new Vector3(nav.CellCenterX(20), 0f, nav.CellCenterZ(20));
            return KharDunHudMinimap.Build(canvas, null, new Src { Nav = nav, Hero = hero.transform });
        }

        [Test]
        public void Expanded_IsLargeAndResponsive_NotTheOld760Box()
        {
            var mm = Make(out var canvas, out _);
            mm.SetMode(KharDunMinimapMode.Expanded);
            var size = mm.Root.sizeDelta;
            Assert.Greater(size.x, KharDunHudMinimap.ExpandedWidth, "bem maior que o antigo 760 px");
            Assert.Greater(size.y, 600f, "ocupa a maior parte da altura");
            Assert.IsNotNull(mm.DragSurface);
            Assert.IsTrue(mm.DragSurface.gameObject.activeSelf, "superfície de arrastar ativa no mapa grande");
            mm.SetMode(KharDunMinimapMode.Corner);
            Assert.IsFalse(mm.DragSurface.gameObject.activeSelf, "minimapa do canto não captura mouse");
            Assert.AreEqual(HudRightRailStyle.MinimapWidth, mm.Root.sizeDelta.x, 0.01f);
        }

        [Test]
        public void Expanded_ZoomIsLimited_PanClamped_AndRecenterWorks()
        {
            var mm = Make(out _, out var nav);
            mm.SetMode(KharDunMinimapMode.Expanded);
            Assert.AreEqual(1f, mm.UserZoom, 0.001f);
            for (int i = 0; i < 30; i++) mm.ZoomIn();
            Assert.AreEqual(KharDunHudMinimap.ExpMaxZoom, mm.ZoomTarget, 0.001f, "zoom máximo");
            for (int i = 0; i < 60; i++) mm.ZoomOut();
            Assert.AreEqual(KharDunHudMinimap.ExpMinZoom, mm.ZoomTarget, 0.001f, "zoom mínimo = mapa inteiro");

            mm.SetExpandedZoom(3f);
            mm.PanBy(new Vector2(9999f, -9999f));
            var lim = KharDunHudMinimap.ClampPanTo(new Vector2(9999f, -9999f), nav, 3f);
            Assert.AreEqual(lim.x, mm.PanCells.x, 0.01f);
            Assert.AreEqual(lim.y, mm.PanCells.y, 0.01f);
            Assert.Less(lim.x, nav.Width * 0.5f + 1f);

            mm.RecenterOnHero();
            Assert.GreaterOrEqual(mm.ZoomTarget, 2.2f);
            Assert.AreEqual(20f + 0.5f - nav.Width * 0.5f, mm.PanCells.x, 0.6f, "centrado no herói (x)");
        }

        [Test]
        public void Expanded_HasRelief3D_AndLandmarkSilhouettes_FromSource()
        {
            var mm = Make(out _, out _);
            mm.SetMode(KharDunMinimapMode.Expanded);
            mm.Tick(0f, true);
            Assert.AreEqual(2, mm.LandmarkCount);
            var root = mm.Root;
            Assert.IsNotNull(root.Find("Well/Mask/WallTop"), "topo das paredes (extrusão)");
            Assert.IsNotNull(root.Find("Well/Mask/WallSide"), "lado escuro das paredes");
            Assert.IsNotNull(root.Find("Well/Mask/WallShadow"), "sombra suave");
            var lm = root.Find("Well/Mask/Landmarks");
            Assert.IsNotNull(lm);
            int active = 0;
            for (int i = 0; i < lm.childCount; i++) if (lm.GetChild(i).gameObject.activeSelf) active++;
            Assert.AreEqual(4, active, "2 silhuetas + 2 sombras");
        }

        [TestCase("Crystal_Cluster_03", KharDunLandmarkKind.Crystal)]
        [TestCase("CristalAzul", KharDunLandmarkKind.Crystal)]
        [TestCase("Pilar_Antigo", KharDunLandmarkKind.Pillar)]
        [TestCase("Cavern5x_FinalBossGatePylons", KharDunLandmarkKind.Pillar)]
        [TestCase("BossGate", KharDunLandmarkKind.Gate)]
        [TestCase("OldTree", KharDunLandmarkKind.Tree)]
        [TestCase("prop_crystal_cluster_5x_03(Clone)", KharDunLandmarkKind.Crystal)]
        [TestCase("prop_crystal_lantern_5x_1", KharDunLandmarkKind.Crystal)]
        [TestCase("prop_crystal_pedestal_5x_2", KharDunLandmarkKind.Crystal)]
        [TestCase("cristal_destino_01", KharDunLandmarkKind.Crystal)]
        [TestCase("prop_basalt_columns", KharDunLandmarkKind.Pillar)]
        [TestCase("prop_stalagmite_a", KharDunLandmarkKind.Pillar)]
        [TestCase("cave_entrance_arch_khardun", KharDunLandmarkKind.Gate)]
        [TestCase("prop_mine_support_arch", KharDunLandmarkKind.Gate)]
        [TestCase("prop_sword_rock_a", KharDunLandmarkKind.Statue)]
        [TestCase("floor_inscription_tablet", KharDunLandmarkKind.Statue)]
        [TestCase("camp_shelter_khardun", KharDunLandmarkKind.Building)]
        public void Landmarks_ClassifiedByName(string name, KharDunLandmarkKind expected)
        {
            Assert.IsTrue(KharDunMapLandmarks.TryClassify(name, out var k), name);
            Assert.AreEqual(expected, k);
        }

        [TestCase("Street_01")]
        [TestCase("CrystalGlow_Light")]
        [TestCase("Floor")]
        [TestCase("Enemy_Crystal_Golem")]
        public void Landmarks_RejectNonLandmarks(string name)
        {
            Assert.IsFalse(KharDunMapLandmarks.TryClassify(name, out _), name);
        }

        [Test]
        public void Landmarks_ClusterMergesPiecesOfSameObject()
        {
            var d = new Dictionary<long, KharDunMapLandmark>();
            KharDunMapLandmarks.AddClustered(d, KharDunLandmarkKind.Pillar, new Bounds(new Vector3(10.2f, 1f, 10.2f), new Vector3(1f, 2f, 1f)));
            KharDunMapLandmarks.AddClustered(d, KharDunLandmarkKind.Pillar, new Bounds(new Vector3(10.6f, 3f, 10.4f), new Vector3(1.4f, 3f, 1.4f)));
            Assert.AreEqual(1, d.Count);
            foreach (var kv in d) { Assert.AreEqual(3f, kv.Value.Height, 0.01f); Assert.AreEqual(0.7f, kv.Value.Radius, 0.01f); }
        }
    }
}
