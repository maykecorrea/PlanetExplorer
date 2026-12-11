using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PlanetDiscover.Core.Navigation;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Presentation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Valida o que o bake do editor gravou de fato na cena/assets do Cenário C (câmara ampliada do Colosso),
    /// a coroa removida da malha do Boss e a barreira (2 acessos) sem depender de remodelagem em runtime.
    /// </summary>
    public class CenarioCBossArenaBakeTests
    {
        static KharDunCenarioCGridData Grid() => KharDunCenarioCGridData.Build();

        static Vector3 W(KharDunCenarioCGridData g, int gx, int gy) =>
            new Vector3(KharDunCenarioCGridData.GridToWorldX(gx), g.GetWorldYAt(gx, gy), KharDunCenarioCGridData.GridToWorldZ(gy));

        static WalkGridNavGraph Nav(KharDunCenarioCGridData g) =>
            new WalkGridNavGraph(KharDunCenarioCGridData.Width, KharDunCenarioCGridData.Height,
                KharDunCenarioCGridData.TileSizeMeters, KharDunCenarioCGridData.HeightStepMeters,
                (x, y) => g.Walkable[x, y], (x, y) => g.ElevationSteps[x, y],
                KharDunCenarioCGridData.WorldOriginX, KharDunCenarioCGridData.WorldOriginZ);

        static bool Reachable(KharDunCenarioCGridData g, int sx, int sy, int tx, int ty, bool blockGates)
        {
            var nav = Nav(g);
            if (blockGates)
                for (int x = 0; x < KharDunCenarioCGridData.Width; x++)
                for (int y = 0; y < KharDunCenarioCGridData.Height; y++)
                    if (KharDunCenarioCGridData.IsAnyBossArenaGateTile(x, y)) nav.SetPropBlocked(x, y, true);
            var path = new List<NavPoint>();
            return nav.FindPath(sx, sy, tx, ty, path, 20000);
        }

        // ---------- grid / acessos ----------

        [Test]
        public void A_camara_so_tem_os_dois_acessos_selados_pela_barreira()
        {
            var g = Grid();
            var entry = g.FindSocket("Socket_Checkpoint_BossEntry");
            var boss = g.FindSocket("Socket_Boss_ColossoSubterraneo");
            Assert.IsTrue(Reachable(g, entry.GridX, entry.GridY, boss.GridX, boss.GridY, false), "sem barreira o herói chega ao Boss");
            Assert.IsFalse(Reachable(g, entry.GridX, entry.GridY, boss.GridX, boss.GridY, true),
                "com a barreira fechada nenhum caminho de fora pode chegar ao Boss (portão do vestíbulo E boca da galeria)");
            // galeria também isolada da câmara
            var gal = g.FindSocket("Socket_CollapsingGallery_Korr");
            Assert.IsFalse(Reachable(g, gal.GridX, gal.GridY, boss.GridX, boss.GridY, true));
        }

        [Test]
        public void Cada_acesso_tem_chao_andavel_nos_dois_lados_e_nenhum_e_chao_de_luta()
        {
            var g = Grid();
            for (int i = 0; i < KharDunCenarioCGridData.BossArenaGateCount; i++)
            {
                KharDunCenarioCGridData.GetBossArenaGate(i, out var x0, out var y0, out var x1, out var y1);
                for (int y = y0; y <= y1; y++)
                {
                    Assert.IsTrue(g.Walkable[x0, y], $"acesso {i} ({x0},{y}) andável");
                    Assert.IsFalse(g.IsBossFightCell(x0, y), $"acesso {i} não é chão da luta (o jogador nunca fica preso no portão)");
                    Assert.IsTrue(g.IsBossFightCell(x0 - 1, y) && g.Walkable[x0 - 1, y], $"acesso {i}: lado de dentro ({x0 - 1},{y}) é a câmara");
                    Assert.IsTrue(g.Walkable[x1 + 1, y] && !g.IsBossFightCell(x1 + 1, y), $"acesso {i}: lado de fora ({x1 + 1},{y}) fora da luta");
                }
            }
        }

        [Test]
        public void Do_vestibulo_ao_Boss_o_caminho_sem_barreira_passa_pelo_portao_e_o_clamp_da_IA_deixa_anel_andavel()
        {
            var g = Grid();
            var nav = Nav(g);
            var entry = g.FindSocket("Socket_Checkpoint_BossEntry");
            var boss = g.FindSocket("Socket_Boss_ColossoSubterraneo");
            var path = new List<NavPoint>();
            Assert.IsTrue(nav.FindPathWorld(W(g, entry.GridX, entry.GridY).x, W(g, entry.GridX, entry.GridY).z,
                W(g, boss.GridX, boss.GridY).x, W(g, boss.GridX, boss.GridY).z, path));

            // O clamp da IA (inset) mantém o Boss a >= BossArenaWallInsetMeters da parede: em qualquer extremo, o anel de
            // aproximação do herói (raio ~2.5 m) ainda tem pontos andáveis na câmara (auto-ataque não pode ficar sem destino).
            g.GetBossArenaWorldAabb(out float minX, out float minZ, out float maxX, out float maxZ);
            float inset = KharDunWorldCombatController.BossArenaWallInsetMeters;
            var corners = new[]
            {
                new Vector2(minX + inset, minZ + inset), new Vector2(minX + inset, maxZ - inset),
                new Vector2(maxX - inset, minZ + inset), new Vector2(maxX - inset, maxZ - inset),
            };
            foreach (var c in corners)
            {
                int walk = 0;
                for (int k = 0; k < 16; k++)
                {
                    float a = k * Mathf.PI / 8f;
                    float px = c.x + Mathf.Cos(a) * 2.5f, pz = c.y + Mathf.Sin(a) * 2.5f;
                    if (nav.WorldToCell(px, pz, out var gx, out var gy) && nav.IsWalkable(gx, gy)) walk++;
                }
                Assert.GreaterOrEqual(walk, 4, $"anel de aproximação no extremo ({c.x:F1},{c.y:F1}) tem só {walk}/16 pontos andáveis");
            }
        }

        // ---------- barreira ----------

        [Test]
        public void Barreira_sela_os_dois_acessos_no_nav_e_no_colisor_e_abre_sem_residuo()
        {
            var g = Grid();
            var nav = Nav(g);
            var host = new GameObject("TEST_Barrier");
            try
            {
                var b = CenarioCBossArenaBarrierView.Ensure(host.transform, nav);
                Assert.AreEqual(KharDunCenarioCGridData.BossArenaGateCount, b.SegmentCount);
                Assert.IsFalse(b.IsSolid);
                Assert.IsFalse(b.ColliderEnabled);
                b.SetSolid(true, instant: true);
                Assert.IsTrue(b.IsSolid);
                Assert.IsTrue(b.ColliderEnabled);
                Assert.IsTrue(b.IsVisible);
                for (int i = 0; i < KharDunCenarioCGridData.BossArenaGateCount; i++)
                {
                    KharDunCenarioCGridData.GetBossArenaGate(i, out var x0, out var y0, out var x1, out var y1);
                    for (int y = y0; y <= y1; y++) Assert.IsTrue(nav.IsPropBlocked(x0, y), $"nav bloqueado no acesso {i} ({x0},{y})");
                }
                b.SetSolid(false, instant: true);
                Assert.IsFalse(b.IsSolid);
                Assert.IsFalse(b.ColliderEnabled);
                for (int i = 0; i < KharDunCenarioCGridData.BossArenaGateCount; i++)
                {
                    KharDunCenarioCGridData.GetBossArenaGate(i, out var x0, out var y0, out var x1, out var y1);
                    for (int y = y0; y <= y1; y++) Assert.IsFalse(nav.IsPropBlocked(x0, y), $"nav liberado no acesso {i} ({x0},{y})");
                }
            }
            finally { Object.DestroyImmediate(host); }
        }

        [Test]
        public void Shader_do_campo_de_forca_existe_e_compila_sem_mensagens()
        {
            var sh = Shader.Find(CenarioCBossArenaBarrierView.ShaderName);
            Assert.NotNull(sh, "shader do campo de força precisa estar em Resources/Shaders (entra no build)");
            Assert.IsTrue(sh.isSupported);
            Assert.AreEqual(0, ShaderUtil.GetShaderMessageCount(sh), "shader sem erros nem avisos");
            foreach (var prop in new[] { "_CoreColor", "_EdgeColor", "_Fade", "_Dissolve", "_Height", "_BaseY", "_HexScale", "_Intensity", "_PlaneX", "_CenterZ", "_HalfWidth", "_Mode" })
                Assert.GreaterOrEqual(sh.FindPropertyIndex(prop), 0, prop);
        }

        // ---------- Boss sem coroa (malha + prefab gerados) ----------

        static SkinnedMeshRenderer Smr(GameObject go) => go.GetComponentInChildren<SkinnedMeshRenderer>(true);

        [Test]
        public void Prefab_limpo_do_Boss_existe_sem_coroa_e_com_rig_e_animacoes_intactos()
        {
            var fbx = Resources.Load<GameObject>("Models/KharDun/boss_colosso_caranguejo_cosmico");
            var clean = Resources.Load<GameObject>(KharDunCrabRules.BossCleanPrefabResource);
            Assert.NotNull(fbx);
            Assert.NotNull(clean, "prefab limpo precisa existir em Resources (gerado por KharDunBossCrownMeshBaker)");
            var so = Smr(fbx); var sc = Smr(clean);
            Assert.NotNull(so); Assert.NotNull(sc);
            Assert.AreEqual(1, sc.sharedMesh.subMeshCount);
            long triOrig = so.sharedMesh.GetIndexCount(0) / 3;
            long triClean = sc.sharedMesh.GetIndexCount(0) / 3;
            long removed = triOrig - triClean;
            Assert.Greater(removed, 0, "a coroa foi removida da malha");
            Assert.LessOrEqual(removed, triOrig * 0.12, $"remoção de {removed}/{triOrig} tri é grande demais: o casco não pode ser comido");
            Assert.AreEqual(so.sharedMesh.bindposeCount, sc.sharedMesh.bindposeCount, "rig (bindposes) intacto");
            Assert.AreEqual(so.bones.Length, sc.bones.Length, "mesmos ossos no SMR");
            Assert.AreEqual(so.sharedMesh.vertexCount > sc.sharedMesh.vertexCount, true, "vértices órfãos da coroa descartados");

            // sem vértice órfão: todo vértice é usado por algum triângulo
            var idx = sc.sharedMesh.GetIndices(0);
            Assert.AreEqual(sc.sharedMesh.vertexCount, idx.Distinct().Count(), "malha limpa sem vértices órfãos");
            Assert.IsTrue(sc.sharedMesh.boneWeights.Length == sc.sharedMesh.vertexCount, "pesos de pele por vértice");

            var ao = fbx.GetComponentInChildren<Animation>(true);
            var ac = clean.GetComponentInChildren<Animation>(true);
            if (ao != null)
            {
                Assert.NotNull(ac, "Animation (clips) preservado no prefab limpo");
                Assert.AreEqual(ao.GetClipCount(), ac.GetClipCount());
            }
            Assert.AreEqual(so.sharedMaterials.Length, sc.sharedMaterials.Length);
        }

        // ---------- cena assada ----------

        // Os testes de cena abrem o Cenário C; sem restaurar, os colisores dele vazam para os testes seguintes (ex.: varredura da Nave-Mãe).
        SceneSetup[] _savedSetup;

        [SetUp]
        public void SaveSceneSetup() => _savedSetup = EditorSceneManager.GetSceneManagerSetup();

        [TearDown]
        public void RestoreSceneSetup()
        {
            if (_savedSetup != null && _savedSetup.Length > 0) EditorSceneManager.RestoreSceneManagerSetup(_savedSetup);
            else EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }

        static UnityEngine.SceneManagement.Scene OpenC() =>
            EditorSceneManager.OpenScene("Assets/Scenes/Scene_KharDun_CenarioC.unity", OpenSceneMode.Single);

        static Transform FindDeep(UnityEngine.SceneManagement.Scene s, string name)
        {
            foreach (var r in s.GetRootGameObjects())
                foreach (var t in r.GetComponentsInChildren<Transform>(true))
                    if (t.name == name) return t;
            return null;
        }

        [Test]
        public void Cena_C_tem_chao_continuo_e_sem_rocha_dentro_da_camara()
        {
            var g = Grid();
            OpenC();
            KharDunCenarioCExpansionBuilder.EnsureInScene(null, g);
            Physics.SyncTransforms();
            var holes = new List<string>(); var blocked = new List<string>();
            g.GetBossArenaCellBounds(out int minGx, out int minGy, out int maxGx, out int maxGy);
            for (int x = minGx; x <= maxGx; x++)
            for (int y = minGy; y <= maxGy; y++)
            {
                if (!g.Walkable[x, y] || !g.IsBossFightCell(x, y)) continue;
                var p = W(g, x, y);
                var hits = Physics.RaycastAll(p + Vector3.up * 8f, Vector3.down, 12f, ~0, QueryTriggerInteraction.Ignore);
                if (!hits.Any(h => Mathf.Abs(h.point.y - p.y) < 0.12f)) holes.Add($"({x},{y})");
                // o cristal da fenda de magma é interagível e sólido de propósito: ignora a vizinhança dele
                var crystal = g.FindSocket("Socket_MagmaRift_CrystalDrop");
                if (crystal != null && Mathf.Abs(x - crystal.GridX) <= 2 && Mathf.Abs(y - crystal.GridY) <= 3) continue;
                var cols = Physics.OverlapCapsule(p + Vector3.up * 0.7f, p + Vector3.up * 1.9f, 0.35f, ~0, QueryTriggerInteraction.Ignore);
                if (cols.Length > 0) blocked.Add($"({x},{y}):{cols[0].name}");
            }
            Assert.IsEmpty(holes, "tiles andáveis da câmara sem colisor de piso na altura certa: " + string.Join(" ", holes.Take(20)));
            Assert.IsEmpty(blocked, "tiles andáveis da câmara com rocha/prop sólido no meio: " + string.Join(" ", blocked.Take(20)));
        }

        [Test]
        public void Cena_C_sockets_luzes_e_pilares_batem_com_o_grid_novo()
        {
            var g = Grid();
            var scene = OpenC();
            KharDunCenarioCExpansionBuilder.EnsureInScene(null, g);
            foreach (var s in g.Sockets)
            {
                var t = FindDeep(scene, s.Name);
                if (t == null) continue; // nem todo socket vira objeto
                var w = W(g, s.GridX, s.GridY);
                Assert.Less(Vector2.Distance(new Vector2(t.position.x, t.position.z), new Vector2(w.x, w.z)), 0.05f, $"{s.Name} fora do tile do grid");
            }
            var lights = FindDeep(scene, "BossArena_FightLights");
            Assert.NotNull(lights, "luzes de luta na Cidadela Final");
            g.GetBossArenaWorldAabb(out float minX, out float minZ, out float maxX, out float maxZ);
            var ls = lights.GetComponentsInChildren<Light>(true);
            Assert.GreaterOrEqual(ls.Length, 8);
            foreach (var l in ls)
            {
                Assert.AreEqual(LightShadows.None, l.shadows, "luzes de luta não projetam sombra (orçamento)");
                Assert.That(l.transform.position.x, Is.InRange(minX, maxX)); Assert.That(l.transform.position.z, Is.InRange(minZ, maxZ));
            }
            // cobertura: todo tile de luta tem uma luz de luta a <= 14 m
            g.GetBossArenaCellBounds(out int minGx, out int minGy, out int maxGx, out int maxGy);
            for (int x = minGx; x <= maxGx; x++)
            for (int y = minGy; y <= maxGy; y++)
            {
                if (!g.Walkable[x, y] || !g.IsBossFightCell(x, y)) continue;
                var w = W(g, x, y);
                Assert.IsTrue(ls.Any(l => Vector2.Distance(new Vector2(l.transform.position.x, l.transform.position.z), new Vector2(w.x, w.z)) <= 14f), $"({x},{y}) sem luz de luta");
            }
            for (int i = 0; i < KharDunCenarioCGridData.BossArenaGateCount; i++)
            {
                Assert.NotNull(FindDeep(scene, $"BossGate{i}_Pylon_North"), $"pilar norte do acesso {i}");
                Assert.NotNull(FindDeep(scene, $"BossGate{i}_Pylon_South"), $"pilar sul do acesso {i}");
            }
        }

        [Test]
        public void Cena_C_nao_tem_monolito_de_checkpoint_no_chao_da_luta()
        {
            var g = Grid();
            var scene = OpenC();
            KharDunCenarioCExpansionBuilder.EnsureInScene(null, g);
            foreach (var r in scene.GetRootGameObjects())
                foreach (var t in r.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name != CheckpointMonolithVisual.InstanceName) continue;
                    var nav = Nav(g);
                    if (nav.WorldToCell(t.position.x, t.position.z, out var gx, out var gy))
                        Assert.IsFalse(g.IsBossFightCell(gx, gy), $"monólito de checkpoint em ({gx},{gy}) dentro da câmara");
                }
        }
    }
}
