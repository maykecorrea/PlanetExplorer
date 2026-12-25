using System.Linq;
using NUnit.Framework;
using PlanetDiscover.Core.VaelMora;
using PlanetDiscover.Presentation.VaelMora;
using UnityEngine;

namespace PlanetDiscover.Tests.VaelMora
{
    /// <summary>Mobs comuns da fase 3 com os modelos do Mayke: posições, regras do caminho final/Covil, catálogo, labirinto, rig e prefabs.</summary>
    public class VaelMoraMobsPhase3Tests
    {
        private static readonly VaelMoraMobKind[] NewKinds = { VaelMoraMobKind.CriaturaDaFossa, VaelMoraMobKind.SlimeBruto, VaelMoraMobKind.SlimeAtirador, VaelMoraMobKind.SlimeRapido, VaelMoraMobKind.GuardiaoCristalBosque };

        [Test]
        public void Placement_ZonesRight_NeverOnFinalPathAcidChasmOrLair()
        {
            var all = VaelMoraMobPlacement.Surface;
            Assert.AreEqual(all.Length, all.Select(p => p.Id).Distinct().Count());
            foreach (var p in all)
            {
                foreach (var q in new[] { p.Pos }.Concat(p.Patrol))
                {
                    Assert.IsTrue(VaelMoraLayout.IsInsideMap(q), p.Id);
                    Assert.IsFalse(VaelMoraMobPlacement.IsForbidden(q), p.Id + " no caminho final/Covil");
                    Assert.IsFalse(VaelMoraLayout.IsAcidWater(q), p.Id + " no ácido");
                    Assert.IsFalse(VaelMoraLayout.IsChasm(q), p.Id + " na ravina");
                }
                switch (p.Zone)
                {
                    case VaelMoraZone.RuinasAfundadas:
                        float dr = VmVec2.Distance(p.Pos, VaelMoraLayout.GetZone(VaelMoraZone.RuinasAfundadas).Center);
                        Assert.That(dr, Is.InRange(30f, 50f), p.Id + " = Ruínas EXTERNAS");
                        Assert.Greater(VmVec2.Distance(p.Pos, VaelMoraLayout.RuinsPrismPedestal), 15f); Assert.Greater(VmVec2.Distance(p.Pos, VaelMoraLayout.RuinsEliteSpot), 15f);
                        break;
                    case VaelMoraZone.AbismoSubmerso:
                        Assert.Less(VmVec2.Distance(p.Pos, VaelMoraLayout.AbyssDivePoint), 80f, p.Id + " na rota do Abismo");
                        Assert.Greater(VaelMoraLayout.GetRoute("ponte_sul").Shape.DistanceTo(p.Pos), 30f);
                        Assert.Greater(new VmCapsule("pier", new VmVec2(VaelMoraLayout.AbyssLagoonCenter.X - 82f, VaelMoraLayout.AbyssLagoonCenter.Z + 28f), VaelMoraLayout.AbyssDivePoint, 2f).DistanceTo(p.Pos), 8f, p.Id + " deixa o píer livre");
                        break;
                    case VaelMoraZone.BosqueDeVidro:
                        Assert.AreEqual(VaelMoraMobKind.GuardiaoCristalBosque, p.Kind);
                        Assert.GreaterOrEqual(p.Patrol.Length, 3, "guardião errante (ronda)");
                        Assert.Less(VmVec2.Distance(p.Pos, VaelMoraLayout.GetZone(VaelMoraZone.BosqueDeVidro).Center), 50f);
                        break;
                    default: Assert.Fail(p.Id + " zona inesperada " + p.Zone); break;
                }
            }
            // os três slimes do Mayke aparecem nas duas regiões de superfície
            foreach (var z in new[] { VaelMoraZone.RuinasAfundadas, VaelMoraZone.AbismoSubmerso })
                foreach (var k in new[] { VaelMoraMobKind.SlimeBruto, VaelMoraMobKind.SlimeAtirador, VaelMoraMobKind.SlimeRapido })
                    Assert.IsTrue(all.Any(p => p.Zone == z && p.Kind == k), z + " " + k);
        }

        [Test]
        public void Placement_PatrolLoops_KeepClearOfTreeTrunks()
        {
            var bad = new System.Collections.Generic.List<string>();
            foreach (var p in VaelMoraMobPlacement.Surface)
            {
                float body = VaelMoraMobPlacement.BodyRadius(p.Kind);
                var pts = p.Patrol.Length > 0 ? p.Patrol : new[] { p.Pos };
                for (int i = 0; i < pts.Length; i++)
                {
                    var a = pts[i]; var b = pts[(i + 1) % pts.Length];
                    int n = System.Math.Max(1, (int)(VmVec2.Distance(a, b) / 0.5f));
                    for (int k = 0; k <= n; k++)
                    {
                        var q = new VmVec2(a.X + (b.X - a.X) * k / n, a.Z + (b.Z - a.Z) * k / n);
                        float c = VaelMoraMobPlacement.TreeClearance(q);
                        if (c < body) { bad.Add($"{p.Id} seg{i} ({q.X:F1},{q.Z:F1}) folga {c:F2}"); break; }
                    }
                }
            }
            Assert.IsEmpty(bad, string.Join("; ", bad));
        }

        [Test]
        public void ForbiddenRule_CoversGateBridgesAndSerpentLair()
        {
            Assert.IsTrue(VaelMoraMobPlacement.IsForbidden(VaelMoraLayout.Center));
            foreach (var r in VaelMoraLayout.Routes.Where(r => r.Kind == VmRouteKind.Ponte || r.Kind == VmRouteKind.PassagemPartida))
                Assert.IsTrue(VaelMoraMobPlacement.IsForbidden(new VmVec2((r.Shape.A.X + r.Shape.B.X) * 0.5f, (r.Shape.A.Z + r.Shape.B.Z) * 0.5f)), r.Id);
            Assert.IsTrue(VaelMoraMobPlacement.IsForbidden(VaelMoraLayout.SerpentAltar));
            Assert.IsTrue(VaelMoraMobPlacement.IsForbidden(VaelMoraLayout.GetZone(VaelMoraZone.CovilDaSerpente).Center));
            Assert.IsFalse(VaelMoraMobPlacement.IsForbidden(VaelMoraLayout.GetZone(VaelMoraZone.BosqueDeVidro).Center));
        }

        [Test]
        public void World_SurfaceSpawns_NoneOnFinalPathOrLair_Phase3MobsPresentWithPatrol()
        {
            var root = new GameObject("VM_Test_Root_Mobs");
            try
            {
                var w = VaelMoraWorldBuilder.Build(root.transform);
                var spawns = w.GetComponentsInChildren<VaelMoraMobSpawn>(true);
                foreach (var s in spawns.Where(s => s.Where == VmMobSpawnKind.Surface))
                {
                    var p = new VmVec2(s.transform.position.x, s.transform.position.z);
                    Assert.IsFalse(VaelMoraMobPlacement.IsForbidden(p), s.Id + " em " + p.X + "," + p.Z);
                }
                foreach (var pl in VaelMoraMobPlacement.Surface)
                {
                    var s = spawns.FirstOrDefault(x => x.Id == pl.Id);
                    Assert.IsNotNull(s, pl.Id); Assert.AreEqual(pl.Kind, s.Kind); Assert.AreEqual(pl.Patrol.Length, s.Patrol.Length);
                }
                Assert.AreEqual(1, spawns.Count(s => s.Kind == VaelMoraMobKind.CriaturaDaFossa && s.Where == VmMobSpawnKind.Abyss));
                Assert.AreEqual(0, w.SerpentRoot.parent.GetComponentsInChildren<VaelMoraMobSpawn>(true).Length, "Covil sem mobs");
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test]
        public void Catalog_NewKinds_Phase3LevelsSlotsAndRoles()
        {
            foreach (var k in NewKinds)
            {
                var d = VaelMoraMobCatalog.Get(k);
                Assert.IsNotNull(d, k.ToString());
                Assert.That(d.Level, Is.InRange(14, 18), k + " nível da fase 3");
                Assert.IsNotNull(VaelMoraAssetSlots.Get(d.AssetSlotId), d.AssetSlotId);
                Assert.Greater(VaelMoraCombatRules.MobMaxHp(d), 0);
            }
            int hp(VaelMoraMobKind k) => VaelMoraCombatRules.MobMaxHp(VaelMoraMobCatalog.Get(k));
            Assert.Greater(hp(VaelMoraMobKind.SlimeBruto), hp(VaelMoraMobKind.SlimeAtirador), "bruto é tanque");
            Assert.Greater(hp(VaelMoraMobKind.SlimeAtirador), hp(VaelMoraMobKind.SlimeRapido), "rápido é frágil");
            Assert.Greater(VaelMoraMobCatalog.Get(VaelMoraMobKind.SlimeRapido).MoveSpeed, VaelMoraMobCatalog.Get(VaelMoraMobKind.SlimeBruto).MoveSpeed * 2f);
            Assert.IsTrue(VaelMoraMobCatalog.Get(VaelMoraMobKind.CriaturaDaFossa).IsElite);
            Assert.Greater(hp(VaelMoraMobKind.CriaturaDaFossa), hp(VaelMoraMobKind.SlimeAcidoComum) * 2);
        }

        [Test]
        public void Labyrinth_FossaCreature_InLowTrench_Reachable_PatrolsAndDashes()
        {
            var ms = VaelMoraAbyssLabyrinth.Markers().Where(m => m.Kind == AbyssMarkerKind.CriaturaDaFossa).ToList();
            Assert.AreEqual(1, ms.Count);
            Assert.GreaterOrEqual(ms[0].Row, 16, "Fossa Baixa");
            Assert.IsTrue(VaelMoraAbyssLabyrinth.IsReachable(2, 1, ms[0].Col, ms[0].Row, false));
            var b = Slime2DBrain.Create(VaelMoraMobKind.CriaturaDaFossa, 0f, 0f, 5f);
            for (int i = 0; i < 10; i++) b.Tick(0.05f, 30f, 0f, null, null, null);
            Assert.AreNotEqual(0f, b.X, "patrulha");
            b.Tick(0.05f, 3f, 0f, null, null, null);
            Assert.AreEqual(SlimeAiState.Telegrafando, b.State, "investida telegrafada");
            Assert.AreEqual(2, VaelMoraAbyssLabyrinth.Markers().Count(m => m.Kind == AbyssMarkerKind.SlimeAcidoComum && m.Row >= 16), "patrulha dupla da Fossa mantida");
        }

        // ------------------------------------------------------------ rig por script (hierarquia sintética, sem arte)
        private static GameObject SyntheticBiped(out Transform armL, out Transform thighL, out Transform root)
        {
            var go = new GameObject("RigTest");
            Transform B(string n, Transform p, Vector3 pos) { var t = new GameObject(n).transform; t.SetParent(p, false); t.position = pos; return t; }
            var arm = B("vm_rig", go.transform, Vector3.zero);
            root = B("root", arm, Vector3.zero);
            var hips = B("hips", root, new Vector3(0, 1, 0)); var spine = B("spine", hips, new Vector3(0, 1.3f, 0)); var chest = B("chest", spine, new Vector3(0, 1.6f, 0));
            B("head", chest, new Vector3(0, 1.9f, 0));
            armL = B("upperarm.L", chest, new Vector3(-0.4f, 1.7f, 0)); var fa = B("forearm.L", armL, new Vector3(-0.45f, 1.3f, 0)); B("hand.L", fa, new Vector3(-0.5f, 0.9f, 0));
            B("upperarm.R", chest, new Vector3(0.4f, 1.7f, 0));
            thighL = B("thigh.L", hips, new Vector3(-0.2f, 1f, 0)); var sh = B("shin.L", thighL, new Vector3(-0.2f, 0.5f, 0)); B("foot.L", sh, new Vector3(-0.2f, 0.05f, 0));
            B("thigh.R", hips, new Vector3(0.2f, 1f, 0));
            return go;
        }

        [Test]
        public void Rig_Walk_Attack_Hit_Death_MoveBonesSensibly()
        {
            var go = SyntheticBiped(out var armL, out var thighL, out var root);
            try
            {
                var rig = go.AddComponent<VaelMoraMobRig>(); rig.Archetype = MobRigArchetype.Biped; rig.Height = 2f; rig.Stride = 1f;
                Assert.IsTrue(rig.Bind());
                var hand = armL.Find("forearm.L/hand.L"); var foot = thighL.Find("shin.L/foot.L");
                rig.Sample(MobAnimState.Idle, 0f);
                float handRestY = hand.position.y; float footRestZ = foot.position.z;
                rig.Sample(MobAnimState.Walk, 0.25f, 2f);
                Assert.Greater(Mathf.Abs(foot.position.z - footRestZ), 0.12f, "andar: a perna balança para frente/trás");
                rig.Sample(MobAnimState.Attack, 0.45f, 0f, 0.5f);
                Assert.Greater(hand.position.y, handRestY + 0.5f, "preparo: braço sobe");
                rig.Sample(MobAnimState.Attack, 0.5f + VaelMoraMobRig.StrikeSeconds, 0f, 0.5f);
                Assert.Less(hand.position.y, handRestY + 0.6f, "golpe: braço desce");
                Assert.Greater(hand.position.z, 0.2f, "golpe à frente (+Z)");
                rig.Sample(MobAnimState.Death, VaelMoraMobRig.DeathSeconds);
                Assert.IsTrue(rig.DeathFinished);
                Assert.Less(go.transform.Find("vm_rig/root/hips/spine/chest/head").position.y, 0.9f, "morte: tomba e afunda");
                rig.ResetAlive(); rig.Sample(MobAnimState.Idle, 0.1f);
                Assert.AreEqual(MobAnimState.Idle, rig.State);
            }
            finally { Object.DestroyImmediate(go); }
        }

        // ------------------------------------------------------------ prefabs gerados (arte do Mayke)
        [Test]
        public void Prefabs_MaykeMobs_SkinnedLods_RigAndSlots()
        {
            foreach (var id in new[] { "vm_mob_slime_rapido", "vm_mob_slime_atirador", "vm_mob_slime_bruto", "vm_mob_criatura_fossa", "vm_mob_guardiao_cristal" })
            {
                var p = Resources.Load<GameObject>("Models/VaelMora/Mobs/" + id);
                Assert.IsNotNull(p, id);
                Assert.IsNotNull(p.GetComponent<VaelMoraMobRig>(), id + " rig");
                var lg = p.GetComponent<LODGroup>(); Assert.IsNotNull(lg); Assert.AreEqual(3, lg.GetLODs().Length, id + " 3 LODs");
                var smr = p.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                Assert.AreEqual(3, smr.Length, id);
                Assert.GreaterOrEqual(smr[0].bones.Length, 15, id + " ossos");
                foreach (var r in smr) Assert.LessOrEqual(r.sharedMesh.triangles.Length / 3, 15000, id + " decimado");
                Assert.IsNotNull(smr[0].sharedMaterial.GetTexture("_BaseMap"), id + " textura do Mayke");
            }
            foreach (var k in NewKinds.Concat(new[] { VaelMoraMobKind.SlimeAcidoComum, VaelMoraMobKind.SlimeEspinhoCristal, VaelMoraMobKind.SlimeDivisorMeduso }))
            {
                var slot = VaelMoraAssetSlots.Get(VaelMoraMobCatalog.Get(k).AssetSlotId);
                var go = Resources.Load<GameObject>(slot.DropInResourcePath);
                Assert.IsNotNull(go, slot.Id + " → arte final");
                Assert.IsNotNull(go.GetComponent<VaelMoraMobRig>(), slot.Id);
            }
        }

        // ------------------------------------------------------------ Grande Caverna da Serpente + 2 Aracnídeos (36 spawns + habilidades + UI-UX)
        [Test]
        public void SerpentCavern_ExpandedBounds_36ArachnidSpawns_AndWorldPlacement()
        {
            Assert.GreaterOrEqual(VaelMoraLayout.SerpentSanctuaryHalfWidth, 60f, "Grande Caverna deve ter largura expandida (>= 120m)");
            Assert.LessOrEqual(VaelMoraLayout.SerpentSanctuaryMinZ, -82f, "Galeria sul da Caverna deve ser estendida");
            Assert.GreaterOrEqual(VaelMoraLayout.SerpentSanctuaryMaxZ, 112f, "Abside do trono da Serpente deve ser estendida");

            var cavern = VaelMoraMobPlacement.SerpentCavern;
            Assert.GreaterOrEqual(cavern.Length, 36, "Grande Caverna deve possuir pelo menos 36 aracnídeos espalhados");
            Assert.AreEqual(cavern.Length, cavern.Select(p => p.Id).Distinct().Count(), "IDs únicos de aracnídeos");
            Assert.GreaterOrEqual(cavern.Count(p => p.Kind == VaelMoraMobKind.AracnideoOsseo), 20, "Aracnídeos Ósseos");
            Assert.GreaterOrEqual(cavern.Count(p => p.Kind == VaelMoraMobKind.AracnideoVenenoCaverna), 12, "Matriarcas Abissais");

            foreach (var p in cavern)
            {
                float body = VaelMoraMobPlacement.BodyRadius(p.Kind);
                foreach (var q in new[] { p.Pos }.Concat(p.Patrol))
                {
                    Assert.IsTrue(VaelMoraLayout.IsInsideMap(q), p.Id);
                    Assert.IsTrue(VaelMoraLayout.IsInsideSerpentSanctuary(q), p.Id + " dentro da Grande Caverna");
                    Assert.IsFalse(VaelMoraSceneRuntimeController.IsCavernMobBlocked(q, body), p.Id + " navegável na Caverna");
                    Assert.IsFalse(VaelMoraLayout.IsAcidWater(q), p.Id + " fora do ácido");
                    Assert.IsFalse(VaelMoraLayout.IsChasm(q), p.Id + " fora da ravina");
                    Assert.GreaterOrEqual(VaelMoraLayout.WorldToSerpentLocal(q).Length, 17f, p.Id + " mantém Altar central limpo");
                }
            }

            var root = new GameObject("VM_Test_CavernArachnids");
            try
            {
                var w = VaelMoraWorldBuilder.Build(root.transform);
                var spawns = w.GetComponentsInChildren<VaelMoraMobSpawn>(true);
                Assert.AreEqual(cavern.Length, spawns.Count(s => s.Where == VmMobSpawnKind.SerpentCavern), "Todos os 36 aracnídeos devem ser instanciados no mundo");
                Assert.AreEqual(0, w.SerpentRoot.parent.GetComponentsInChildren<VaelMoraMobSpawn>(true).Length, "Hierarquia direta do Boss Serpente intacta");
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test]
        public void SerpentCavern_ArachnidModels_PbrTextures_AbilityIcons_VfxDecals_AndBestiary()
        {
            var cavernKinds = new[] { VaelMoraMobKind.AracnideoOsseo, VaelMoraMobKind.AracnideoVenenoCaverna };
            var holder = new GameObject("VM_Test_ArachnidVisuals");
            try
            {
                foreach (var k in cavernKinds)
                {
                    var def = VaelMoraMobCatalog.Get(k);
                    Assert.IsNotNull(def, k.ToString());
                    Assert.IsTrue(VaelMoraSceneRuntimeController.IsCavernArachnidMob(k));
                    Assert.IsTrue(VaelMoraSceneRuntimeController.IsPhase3SurfaceMob(k));
                    var slot = VaelMoraAssetSlots.Get(def.AssetSlotId);
                    Assert.IsNotNull(slot, def.AssetSlotId);

                    var vis = VaelMoraSceneRuntimeController.CreateMobVisual(k, holder.transform, out var rig);
                    Assert.IsNotNull(vis, k + " visual 3D");
                    Assert.IsNotNull(rig, k + " VaelMoraMobRig configurado em runtime");
                    Assert.IsTrue(rig.Bind(), k + " rig.Bind()");
                    var smrs = vis.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                    Assert.GreaterOrEqual(smrs.Length, 3, k + " 3 LODs skinned");
                    Assert.IsNotNull(smrs[0].sharedMaterial?.GetTexture("_BaseMap"), k + " textura PBR _BaseMap");
                }

                // Bestiário + retratos 3D
                Assert.IsNotNull(PlanetDiscover.Core.Monsters.MonsterBestiaryCodex.GetMonster("vaelmora_aracnideoosseo"));
                Assert.IsNotNull(PlanetDiscover.Core.Monsters.MonsterBestiaryCodex.GetMonster("vaelmora_aracnideovenenocaverna"));
                Assert.IsNotNull(Resources.Load<Texture2D>("Textures/UI/Bestiary/vaelmora_aracnideoosseo"));
                Assert.IsNotNull(Resources.Load<Texture2D>("Textures/UI/Bestiary/vaelmora_aracnideovenenocaverna"));

                // 4 ícones AAA de habilidades + moldura da barra de conjuração + 3 decals VFX no chão
                foreach (var path in new[]
                {
                    VaelMoraSceneRuntimeController.CavernIconBonePounce,
                    VaelMoraSceneRuntimeController.CavernIconVenomWeb,
                    VaelMoraSceneRuntimeController.CavernIconBoneSpikes,
                    VaelMoraSceneRuntimeController.CavernIconVenomBarrage,
                    PlanetDiscover.Presentation.UI.CombatTargetHeaderHud.CastBarFrameResource,
                    VaelMoraSceneRuntimeController.CavernVfxWebTrap,
                    VaelMoraSceneRuntimeController.CavernVfxBoneNova,
                    VaelMoraSceneRuntimeController.CavernVfxAcidPool,
                })
                {
                    Assert.IsNotNull(Resources.Load<Texture2D>(path), "Asset 2D UI/VFX ausente em Resources: " + path);
                }
            }
            finally { Object.DestroyImmediate(holder); }
        }

        [Test]
        public void SerpentCavern_EnemyCastBarHud_DisplaysAbilityIconAndCountdown_AndResolvesArachnidPortraits()
        {
            Assert.IsNotNull(PlanetDiscover.Presentation.UI.CombatTargetHeaderHud.ResolveTargetPortrait("cavern_osseo_01", "Aracnídeo Ósseo"));
            Assert.IsNotNull(PlanetDiscover.Presentation.UI.CombatTargetHeaderHud.ResolveTargetPortrait("cavern_veneno_01", "Matriarca Abissal"));

            var canvasGo = new GameObject("VM_Test_CastBarHud");
            canvasGo.AddComponent<Canvas>();
            var hud = canvasGo.AddComponent<PlanetDiscover.Presentation.UI.CombatTargetHeaderHud>();
            try
            {
                hud.Initialize(canvasGo.transform, Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));
                hud.RefreshForWorldTarget(
                    "cavern_veneno_01", "Matriarca Abissal", 17, 1200, 1600, 6.2f, true,
                    "Herói", 16, 0.92f, null,
                    "Erupção de Espinhos", 0.55f, 0.95f,
                    VaelMoraSceneRuntimeController.CavernIconBoneSpikes,
                    new Color(0.74f, 0.32f, 1.0f, 0.96f));

                Assert.IsTrue(hud.IsVisible);
                Assert.IsTrue(hud.IsCastBarVisible, "Barra de conjuração inimiga deve ficar visível durante o cast");
                Assert.IsTrue(hud.IsCastIconVisible, "Ícone da habilidade inimiga deve aparecer acoplado à barra de conjuração");
                StringAssert.Contains("Erupção de Espinhos", hud.DisplayedCastLabel);

                hud.RefreshForWorldTarget("cavern_veneno_01", "Matriarca Abissal", 17, 1200, 1600, 6.2f, true);
                Assert.IsFalse(hud.IsCastBarVisible, "Barra de conjuração deve sumir quando o inimigo não está conjurando");
            }
            finally { Object.DestroyImmediate(canvasGo); }
        }
    }
}
