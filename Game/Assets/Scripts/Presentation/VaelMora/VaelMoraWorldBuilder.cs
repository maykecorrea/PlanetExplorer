using System.Collections.Generic;
using PlanetDiscover.Core.VaelMora;
using UnityEngine;
using static PlanetDiscover.Presentation.VaelMora.VaelMoraVisuals;

namespace PlanetDiscover.Presentation.VaelMora
{
    /// <summary>
    /// Gera Vael-Mora inteiro a partir do layout C# (greybox → arte via slots). Roda no Play e no Editor (capturas).
    /// Nada de mesh-collider de rocha no labirinto: só caixas lisas (Pass 2).
    /// </summary>
    public static class VaelMoraWorldBuilder
    {
        public const float GroundCell = 4f;
        public const float ChannelFloorY = -1.6f;
        public const float AcidSurfaceY = -0.7f;
        public const float RavineY = -40f;
        public static readonly Vector3 LabyrinthOriginWorld = new Vector3(0f, -400f, 0f);
        public static readonly Vector3 GuardianArenaWorld = new Vector3(250f, 0f, 640f);

        public static VaelMoraWorld Build(Transform parent)
        {
            var root = new GameObject("VaelMora_World");
            root.transform.SetParent(parent, false);
            var w = root.AddComponent<VaelMoraWorld>();
            w.Root = root.transform;
            w.SurfaceRoot = new GameObject("10_Surface_500x500").transform; w.SurfaceRoot.SetParent(root.transform, false);
            BuildTerrainAndRiver(w);
            BuildBridgesAndRoutes(w);
            BuildMargem(w);
            BuildBosque(w);
            BuildRuinas(w);
            BuildTemplo(w);
            BuildClareira(w);
            BuildCovil(w);
            BuildAbismoSurface(w);
            BuildGate(w);
            BuildSurfaceSwarmMobs(w);
            BuildLabyrinth(w);
            BuildGuardianArena(w);
            return w;
        }

        // ------------------------------------------------------------------ terreno
        /// <summary>Altar de julgamento da Serpente: altura de cada degrau e raios dos 3 níveis (antes 0,8 m — o herói não subia, ficava "dentro").</summary>
        public const float AltarStep = 0.45f; // topo do nível t = AltarStep·(t+1); < 0,55: o teste de cápsula do TryMove começa 0,55 m acima dos pés
        public static readonly float[] AltarTierRadius = { 9f, 6.5f, 4f };
        /// <summary>Altura do terreno procedural (sem altar/props).</summary>
        public static float TerrainHeight(float x, float z) => GroundHeight(x, z);

        private static float GroundHeight(float x, float z)
        {
            var p = new VmVec2(x, z);
            if (VaelMoraLayout.ClearingChasm.Contains(p)) return RavineY;
            if (VmVec2.Distance(p, VaelMoraLayout.Center) <= VaelMoraLayout.GateIslandRadius + 2f) return 0.15f; // ilha central plana abaixo da plataforma (+0,30 m): evita herói flutuando 40 cm sobre picos de ruído
            if (VaelMoraLayout.IsAcidWater(p, false) && !VaelMoraLayout.IsOnBridge(p, false)) return ChannelFloorY;
            float n = Mathf.PerlinNoise(x * 0.02f, z * 0.02f) * 1.4f + Mathf.PerlinNoise(x * 0.08f, z * 0.08f) * 0.35f;
            // bordas do mapa sobem (moldura natural)
            float edge = Mathf.Min(Mathf.Min(x, 500f - x), Mathf.Min(z, 500f - z));
            if (edge < 18f) n += (18f - edge) * 0.9f;
            return n * 0.6f;
        }

        private static void BuildTerrainAndRiver(VaelMoraWorld w)
        {
            int n = Mathf.RoundToInt(VaelMoraLayout.Size / GroundCell) + 1;
            var verts = new Vector3[n * n];
            var uvs = new Vector2[n * n];
            var cols = new Color[n * n];
            for (int iz = 0; iz < n; iz++)
                for (int ix = 0; ix < n; ix++)
                {
                    float x = ix * GroundCell, z = iz * GroundCell;
                    float h = GroundHeight(x, z);
                    verts[iz * n + ix] = new Vector3(x, h, z);
                    uvs[iz * n + ix] = new Vector2(x / 18f, z / 18f);
                    var zone = VaelMoraLayout.ZoneAt(new VmVec2(x, z));
                    cols[iz * n + ix] = ZoneTint(zone);
                }
            var tris = new List<int>();
            for (int iz = 0; iz < n - 1; iz++)
                for (int ix = 0; ix < n - 1; ix++)
                {
                    int a = iz * n + ix, b = a + 1, c = a + n, d = c + 1;
                    tris.Add(a); tris.Add(c); tris.Add(b); tris.Add(b); tris.Add(c); tris.Add(d);
                }
            var mesh = new Mesh { name = "VM_Ground", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.vertices = verts; mesh.uv = uvs; mesh.colors = cols; mesh.triangles = tris.ToArray();
            mesh.RecalculateNormals(); mesh.RecalculateTangents(); mesh.RecalculateBounds();
            var go = new GameObject("Ground_Terrain_Greybox");
            go.transform.SetParent(w.SurfaceRoot, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = VertexColorLit();
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
            w.PlaceholderLog.Add("env_terreno_vaelmora: procedural PBR");

            var acid = Prim(PrimitiveType.Plane, "Acid_River_Surface", w.SurfaceRoot, new Vector3(250f, AcidSurfaceY, 250f), new Vector3(50f, 1f, 50f), Acid(), false);
            acid.layer = 4; // Water
            var ravine = Prim(PrimitiveType.Plane, "Ravine_Darkness", w.SurfaceRoot, new Vector3(100f, RavineY + 0.5f, 250f), new Vector3(2.2f, 1f, 52f), Lit("ravine", new Color(0.02f, 0.03f, 0.03f)), false);
            // vapor verde sobre o rio (partículas leves)
            foreach (var arm in VaelMoraLayout.RiverArms)
                Vapor(w.SurfaceRoot, new Vector3((arm.A.X + arm.B.X) * 0.5f, AcidSurfaceY + 0.3f, (arm.A.Z + arm.B.Z) * 0.5f), new Vector3(24f, 1f, arm.Length * 0.8f), Quaternion.LookRotation(new Vector3(arm.B.X - arm.A.X, 0f, arm.B.Z - arm.A.Z)));
        }

        private static Color ZoneTint(VaelMoraZone z)
        {
            switch (z)
            {
                case VaelMoraZone.MargemDosDestrocos: return new Color(0.34f, 0.32f, 0.28f);
                case VaelMoraZone.BosqueDeVidro: return new Color(0.26f, 0.36f, 0.34f);
                case VaelMoraZone.RuinasAfundadas: return new Color(0.35f, 0.33f, 0.30f);
                case VaelMoraZone.TemploDoPendulo: return new Color(0.41f, 0.38f, 0.32f);
                case VaelMoraZone.ClareiraAncestral: return new Color(0.22f, 0.32f, 0.20f);
                case VaelMoraZone.CovilDaSerpente: return new Color(0.25f, 0.24f, 0.26f);
                case VaelMoraZone.AbismoSubmerso: return new Color(0.19f, 0.28f, 0.22f);
                case VaelMoraZone.RioAcido: return new Color(0.11f, 0.25f, 0.12f);
                default: return new Color(0.29f, 0.30f, 0.26f);
            }
        }

        private static void Vapor(Transform parent, Vector3 pos, Vector3 box, Quaternion rot)
        {
            var go = new GameObject("FX_AcidVapor");
            go.transform.SetParent(parent, false); go.transform.position = pos; go.transform.rotation = rot;
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main; main.startLifetime = 6f; main.startSpeed = 0.6f; main.startSize = new ParticleSystem.MinMaxCurve(3f, 7f);
            main.startColor = new Color(0.5f, 1f, 0.45f, 0.10f); main.maxParticles = 160; main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = ps.emission; em.rateOverTime = 14f;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = box;
            var r = go.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = Transparent("vapor", new Color(0.5f, 1f, 0.5f, 0.12f), new Color(0.2f, 0.6f, 0.2f));
        }

        // ------------------------------------------------------------------ pontes / rotas
        private static GameObject Deck(Transform parent, string name, VmCapsule c, float y, float thickness, Material m)
        {
            var mid = new Vector3((c.A.X + c.B.X) * 0.5f, y, (c.A.Z + c.B.Z) * 0.5f);
            var dir = new Vector3(c.B.X - c.A.X, 0f, c.B.Z - c.A.Z);
            var go = Prim(PrimitiveType.Cube, name, parent, mid, new Vector3(c.HalfWidth * 2f, thickness, dir.magnitude + c.HalfWidth), m, true, Quaternion.LookRotation(dir));
            return go;
        }

        private static void BuildBridgesAndRoutes(VaelMoraWorld w)
        {
            var root = new GameObject("11_Bridges_And_Routes").transform; root.SetParent(w.SurfaceRoot, false);
            foreach (var r in VaelMoraLayout.Routes)
            {
                switch (r.Kind)
                {
                    case VmRouteKind.Ponte:
                        // topo em y = -0,05 + 0,35 = +0,30 m (nivelado com Gate_Island_Platform) sem invadir o interior da ilha
                        var midP = new Vector3((r.Shape.A.X + r.Shape.B.X) * 0.5f, -0.05f, (r.Shape.A.Z + r.Shape.B.Z) * 0.5f);
                        var dirP = new Vector3(r.Shape.B.X - r.Shape.A.X, 0f, r.Shape.B.Z - r.Shape.A.Z);
                        var d = Prim(PrimitiveType.Cube, "Bridge_" + r.Id, root, midP, new Vector3(r.Shape.HalfWidth * 2f, 0.7f, dirP.magnitude), Stone, true, Quaternion.LookRotation(dirP));
                        for (int s = -1; s <= 1; s += 2) // parapeitos só sobre a água (sem invadir a ilha central)
                        {
                            var rail = Prim(PrimitiveType.Cube, "Rail", d.transform, new Vector3(s * 0.47f, 1.1f, 0.06f), new Vector3(0.06f, 1.6f, 0.84f), Stone, true);
                        }
                        break;
                    case VmRouteKind.PonteDeRaizes:
                        var rb = Deck(root, "RootBridge_" + r.Id, r.Shape, 0.4f, 1.6f, Lit("root_bark", new Color(0.33f, 0.24f, 0.16f), 0.2f));
                        for (int i = 0; i < 5; i++)
                            Prim(PrimitiveType.Cylinder, "Root_" + i, root, new Vector3(Mathf.Lerp(r.Shape.A.X, r.Shape.B.X, i / 4f), -1.5f - i % 2, Mathf.Lerp(r.Shape.A.Z, r.Shape.B.Z, i / 4f) + (i - 2) * 1.6f), new Vector3(1.6f, 6f, 1.6f), Lit("root_bark", new Color(0.33f, 0.24f, 0.16f)), false, Quaternion.Euler(70f + i * 9f, 15f * i, 0f));
                        w.PlaceholderLog.Add("ponte_colossal_raizes: procedural");
                        break;
                    case VmRouteKind.PassagemPartida:
                        Deck(root, "BrokenPassage_" + r.Id, r.Shape, 0.3f, 0.8f, Basalt);
                        break;
                    case VmRouteKind.AtalhoLesteDoTemplo:
                        var eb = Deck(root, "EastShortcutBridge_" + r.Id, r.Shape, 0.25f, 0.7f, Marble);
                        w.EastBridge = eb.transform;
                        eb.SetActive(false); // "desliza do muro leste" quando o Templo termina
                        break;
                    case VmRouteKind.TrilhaElevadaDeRaizes:
                        var tr = Deck(root, "RaisedRootTrail_" + r.Id, r.Shape, 3.2f, 0.6f, Lit("root_bark", new Color(0.33f, 0.24f, 0.16f)));
                        w.HiddenRouteVisuals.Add(Marker(root, r));
                        break;
                    case VmRouteKind.RotaDeFlanco:
                        w.HiddenRouteVisuals.Add(Marker(root, r));
                        break;
                }
            }
            foreach (var g in w.HiddenRouteVisuals) g.SetActive(false);
        }

        /// <summary>Marcas tracejadas no chão (rotas de flanco / ocultas) — aparecem após o Scanner Outpost.</summary>
        private static GameObject Marker(Transform parent, VmRoute r)
        {
            var go = new GameObject("HiddenRoute_" + r.Id); go.transform.SetParent(parent, false);
            int dashes = Mathf.Max(3, Mathf.RoundToInt(r.Shape.Length / 5f));
            for (int i = 0; i < dashes; i++)
            {
                float t = (i + 0.5f) / dashes;
                var p = new Vector3(Mathf.Lerp(r.Shape.A.X, r.Shape.B.X, t), 0f, Mathf.Lerp(r.Shape.A.Z, r.Shape.B.Z, t));
                p.y = GroundHeight(p.x, p.z) + (r.Kind == VmRouteKind.TrilhaElevadaDeRaizes ? 3.6f : 0.12f);
                Prim(PrimitiveType.Cube, "Dash", go.transform, p, new Vector3(0.5f, 0.05f, 2.2f), Lit("route_cyan", new Color(0.3f, 0.9f, 1f), 0.5f, 0f, new Color(0.4f, 1.6f, 2f)), false,
                    Quaternion.LookRotation(new Vector3(r.Shape.B.X - r.Shape.A.X, 0f, r.Shape.B.Z - r.Shape.A.Z)));
            }
            return go;
        }

        private static VaelMoraInteractable Interact(GameObject go, string id, VmInteractKind k, float radius, int index = 0)
        {
            var it = go.AddComponent<VaelMoraInteractable>(); it.Id = id; it.Kind = k; it.Radius = radius; it.Index = index; return it;
        }

        private static GameObject Anchor(Transform parent, string name, Vector3 pos)
        {
            var go = new GameObject(name); go.transform.SetParent(parent, false); go.transform.position = pos; return go;
        }

        private static GameObject SlotOrPrim(VaelMoraWorld w, string slot, Transform parent, Vector3 pos, float height, PrimitiveType fallbackPrim, Vector3 fallbackScale, Material fallbackMat, float yaw = 0f)
        {
            var go = InstantiateSlot(slot, parent, out bool final);
            if (go != null)
            {
                go.transform.position = pos; go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
                FitHeight(go, height);
                w.PlaceholderLog.Add(slot + (final ? ": ARTE FINAL" : ": placeholder do repo"));
                return go;
            }
            w.PlaceholderLog.Add(slot + ": procedural");
            var p = Prim(fallbackPrim, "PROC_" + slot, parent, parent.InverseTransformPoint(pos) + Vector3.up * fallbackScale.y * (fallbackPrim == PrimitiveType.Cylinder || fallbackPrim == PrimitiveType.Capsule ? 1f : 0.5f), fallbackScale, fallbackMat, true, Quaternion.Euler(0f, yaw, 0f));
            return p;
        }

        private static float Gy(VmVec2 p) => GroundHeight(p.X, p.Z);
        private static Vector3 G(float x, float z, float up = 0f) => new Vector3(x, GroundHeight(x, z) + up, z);

        // ------------------------------------------------------------------ 1 Margem dos Destroços
        private static void BuildMargem(VaelMoraWorld w)
        {
            var root = new GameObject("Zone1_MargemDosDestrocos").transform; root.SetParent(w.SurfaceRoot, false);
            var ship = SlotOrPrim(w, "nave_exploracao_pousada", root, G(VaelMoraLayout.LandingShip.X, VaelMoraLayout.LandingShip.Z), 9f, PrimitiveType.Capsule, new Vector3(10f, 6f, 10f), Lit("ship", new Color(0.85f, 0.85f, 0.9f), 0.7f, 0.6f), 180f);
            // Ponto de embarque livre para retorno à Nave-Mãe diretamente no modelo 3D da nave (INTERACTABLE_VISUAL_GUARD)
            if (ship != null)
            {
                Interact(ship, "landing_ship_return", VmInteractKind.BoardLandingShip, 9.5f);
                var beaconPos = G(VaelMoraLayout.LandingShip.X, VaelMoraLayout.LandingShip.Z + 5.5f, 0.08f);
                var pad = Prim(PrimitiveType.Cylinder, "ShipBoardingBeacon", root, beaconPos, new Vector3(3.2f, 0.06f, 3.2f), Fresnel("ship_return_beacon", new Color(0.25f, 0.88f, 1f), 0.55f), false);
                var bLight = new GameObject("ShipBoardingLight").AddComponent<Light>();
                bLight.transform.SetParent(pad.transform, false);
                bLight.transform.localPosition = new Vector3(0f, 2.2f, 0f);
                bLight.type = LightType.Point; bLight.range = 10f; bLight.intensity = 1.8f; bLight.color = new Color(0.35f, 0.90f, 1f);
            }
            var sc = SlotOrPrim(w, "scanner_outpost", root, G(VaelMoraLayout.ScannerOutpost.X, VaelMoraLayout.ScannerOutpost.Z), 2.2f, PrimitiveType.Cylinder, new Vector3(3f, 0.6f, 3f), Stone);
            var mast = Prim(PrimitiveType.Cylinder, "Scanner_Mast", root, G(VaelMoraLayout.ScannerOutpost.X, VaelMoraLayout.ScannerOutpost.Z, 4f), new Vector3(0.35f, 4f, 0.35f), Lit("scan_mast", new Color(0.8f, 0.82f, 0.86f), 0.7f, 0.8f), true);
            var holo = Prim(PrimitiveType.Sphere, "Scanner_Holo", mast.transform, new Vector3(0f, 1.15f, 0f), new Vector3(4f, 0.4f, 4f), Fresnel("scan", new Color(0.25f, 0.9f, 1f), 0.5f), false);
            Interact(mast, "scanner_outpost", VmInteractKind.Scanner, 4.5f);
            var rest = SlotOrPrim(w, "ponto_descanso", root, G(VaelMoraLayout.RestPoint.X, VaelMoraLayout.RestPoint.Z), 3.2f, PrimitiveType.Cube, new Vector3(4f, 2.5f, 4f), Stone);
            Interact(Anchor(root, "Rest_Interact", G(VaelMoraLayout.RestPoint.X, VaelMoraLayout.RestPoint.Z, 1f)), "rest_margem", VmInteractKind.Rest, 4f);
            var crystalSpots = new[] { new VmVec2(210f, 88f), new VmVec2(292f, 96f), new VmVec2(318f, 64f), new VmVec2(186f, 52f), new VmVec2(236f, 112f), new VmVec2(270f, 120f) };
            for (int i = 0; i < crystalSpots.Length; i++)
            {
                var c = SlotOrPrim(w, "cristal_ciano_nodulo", root, G(crystalSpots[i].X, crystalSpots[i].Z), 1.4f, PrimitiveType.Capsule, new Vector3(0.6f, 0.8f, 0.6f), Crystal("ciano", new Color(0.05f, 0.25f, 0.35f), new Color(0.3f, 1.4f, 2f)), i * 47f);
                OverrideMaterials(c, Crystal("ciano", new Color(0.05f, 0.25f, 0.35f), new Color(0.3f, 1.4f, 2f)));
                Interact(c, "cyan_" + i, VmInteractKind.CyanCrystal, 2.4f, i);
            }
            // destroços espalhados
            for (int i = 0; i < 8; i++)
            {
                float x = 170f + i * 22f, z = 30f + (i % 3) * 9f;
                Prim(PrimitiveType.Cube, "Wreck_" + i, root, G(x, z, 0.6f), new Vector3(2.5f + i % 2, 1.2f, 4f), LitPbr("wreck_hull", "Textures/PBR/mat_titanium_hull", new Color(0.55f, 0.58f, 0.62f), new Vector2(1.5f, 1.5f), 0.45f, 0.72f), true, Quaternion.Euler(8f * i, 37f * i, 12f));
            }
        }

        // ------------------------------------------------------------------ 2 Bosque de Vidro
        private static void BuildBosque(VaelMoraWorld w)
        {
            var root = new GameObject("Zone2_BosqueDeVidro").transform; root.SetParent(w.SurfaceRoot, false);
            var rng = new System.Random(2026);
            var glassA = Crystal("glassA", new Color(0.55f, 0.85f, 0.85f), new Color(0.4f, 1.2f, 1.1f));
            var glassB = Crystal("glassB", new Color(0.65f, 0.75f, 0.95f), new Color(0.6f, 0.9f, 1.6f));
            var z2 = VaelMoraLayout.GetZone(VaelMoraZone.BosqueDeVidro);
            for (int i = 0; i < 34; i++)
            {
                double a = rng.NextDouble() * Mathf.PI * 2, r = Mathf.Sqrt((float)rng.NextDouble()) * z2.Radius;
                float x = z2.Center.X + (float)(System.Math.Cos(a) * r), z = z2.Center.Z + (float)(System.Math.Sin(a) * r);
                var p = new VmVec2(x, z);
                if (VaelMoraLayout.IsAcidWater(p) || VaelMoraLayout.IsChasm(p)) continue;
                bool varA = i % 2 == 0;
                var t = SlotOrPrim(w, varA ? "arvore_vidro_a" : "arvore_vidro_b", root, G(x, z), 9f + (float)rng.NextDouble() * 7f, PrimitiveType.Capsule, new Vector3(1.2f, 6f, 1.2f), varA ? glassA : glassB, (float)rng.NextDouble() * 360f);
                OverrideMaterials(t, varA ? glassA : glassB);
            }
            var drone = SlotOrPrim(w, "drone_engolido_pelo_vidro", root, G(VaelMoraLayout.GlassForestSwallowedDrone.X, VaelMoraLayout.GlassForestSwallowedDrone.Z, 2.5f), 2.2f, PrimitiveType.Sphere, new Vector3(2f, 1f, 2f), Lit("drone", new Color(0.3f, 0.3f, 0.35f), 0.5f, 0.8f), 30f);
            if (drone != null) drone.transform.rotation = Quaternion.Euler(0f, 30f, 38f);
            var trunk = Prim(PrimitiveType.Cylinder, "Glass_Tree_Through_Drone", root, G(VaelMoraLayout.GlassForestSwallowedDrone.X, VaelMoraLayout.GlassForestSwallowedDrone.Z, 6f), new Vector3(1.1f, 6f, 1.1f), glassA, true);
            var trunkC = SlotOrPrim(w, "tronco_rachado", root, G(132f, 290f), 4f, PrimitiveType.Cylinder, new Vector3(2f, 2f, 2f), Lit("bark", new Color(0.3f, 0.25f, 0.2f)), 70f);
            var chest = SlotOrPrim(w, "bau_reliquia", root, G(129.5f, 292f), 1.1f, PrimitiveType.Cube, new Vector3(1.2f, 0.8f, 0.8f), Gold(false), 160f);
            Interact(chest, "vm_chest_bosque_tronco", VmInteractKind.Chest, 2.6f);
            AddMob(root, VaelMoraMobKind.DroneOrdemCrepuscular, G(168f, 236f, 3f), "drone_bosque_1");
            AddMob(root, VaelMoraMobKind.DroneOrdemCrepuscular, G(146f, 270f, 3f), "drone_bosque_2");
            AddMob(root, VaelMoraMobKind.BrotoDeVidro, G(150f, 224f, 3.4f), "broto_1");
            AddMob(root, VaelMoraMobKind.BrotoDeVidro, G(156f, 230f, 3.4f), "broto_2");
            AddMob(root, VaelMoraMobKind.BrotoDeVidro, G(162f, 238f, 3.4f), "broto_3");
            AddMob(root, VaelMoraMobKind.TroncoEscudo, G(176f, 262f), "tronco_1");
            AddMob(root, VaelMoraMobKind.FlorEsporoTecelaDeRaiz, G(186f, 270f), "flor_1");
            AddPlacedMobs(root, VaelMoraZone.BosqueDeVidro);
        }

        /// <summary>Mobs comuns da fase 3 (modelos do Mayke) pela tabela <see cref="VaelMoraMobPlacement.Surface"/>.</summary>
        private static void AddPlacedMobs(Transform parent, VaelMoraZone zone)
        {
            foreach (var p in VaelMoraMobPlacement.Surface)
            {
                if (p.Zone != zone) continue;
                AddMob(parent, p.Kind, G(p.Pos.X, p.Pos.Z), p.Id);
                var s = parent.Find("MobSpawn_" + p.Id).GetComponent<VaelMoraMobSpawn>();
                s.Patrol = new Vector3[p.Patrol.Length];
                for (int i = 0; i < p.Patrol.Length; i++) s.Patrol[i] = G(p.Patrol[i].X, p.Patrol[i].Z);
            }
        }

        /// <summary>Enxame 50x (550 monstros extras) distribuídos por toda a superfície caminhável de Vael-Mora.</summary>
        private static void BuildSurfaceSwarmMobs(VaelMoraWorld w)
        {
            var root = new GameObject("15_Surface_Swarm_Mobs").transform;
            root.SetParent(w.SurfaceRoot, false);
            var swarm = VaelMoraMobPlacement.SwarmSurface;
            for (int i = 0; i < swarm.Length; i++)
            {
                var p = swarm[i];
                var go = Anchor(root, "MobSpawn_" + p.Id, G(p.Pos.X, p.Pos.Z));
                var s = go.AddComponent<VaelMoraMobSpawn>();
                s.Kind = p.Kind;
                s.Id = p.Id;
                s.Where = VmMobSpawnKind.Surface;
                if (p.Patrol != null && p.Patrol.Length > 0)
                {
                    s.Patrol = new Vector3[p.Patrol.Length];
                    for (int k = 0; k < p.Patrol.Length; k++)
                        s.Patrol[k] = G(p.Patrol[k].X, p.Patrol[k].Z);
                }
            }
        }

        private static void AddMob(Transform parent, VaelMoraMobKind k, Vector3 pos, string id, VmMobSpawnKind where = VmMobSpawnKind.Surface)
        {
            var go = Anchor(parent, "MobSpawn_" + id, pos);
            var s = go.AddComponent<VaelMoraMobSpawn>(); s.Kind = k; s.Id = id; s.Where = where;
        }

        // ------------------------------------------------------------------ 3 Ruínas Afundadas
        private static void BuildRuinas(VaelMoraWorld w)
        {
            var root = new GameObject("Zone3_RuinasAfundadas").transform; root.SetParent(w.SurfaceRoot, false);
            var spots = new[] { new VmVec2(330f, 230f), new VmVec2(340f, 276f), new VmVec2(366f, 236f), new VmVec2(378f, 258f), new VmVec2(326f, 262f), new VmVec2(356f, 290f), new VmVec2(388f, 228f) };
            for (int i = 0; i < spots.Length; i++)
            {
                var pil = SlotOrPrim(w, "pilar_anu_quebrado", root, G(spots[i].X, spots[i].Z), 6f + (i % 3) * 2.5f, PrimitiveType.Cylinder, new Vector3(2f, 4f, 2f), Stone, i * 33f);
                if (i % 2 == 1 && pil != null) pil.transform.rotation = Quaternion.Euler(0f, i * 33f, 78f); // pilares tombados
            }
            for (int i = 0; i < 6; i++)
                SlotOrPrim(w, "bloco_caido_cobertura", root, G(336f + i * 7f, 246f + (i % 2) * 14f), 2.2f, PrimitiveType.Cube, new Vector3(3f, 2f, 2f), Stone, i * 21f);
            var ped = SlotOrPrim(w, "pedestal_prisma_secundario", root, G(VaelMoraLayout.RuinsPrismPedestal.X, VaelMoraLayout.RuinsPrismPedestal.Z), 1.6f, PrimitiveType.Cylinder, new Vector3(1.4f, 0.8f, 1.4f), Stone);
            for (int i = 0; i < 3; i++)
            {
                var pr = Prim(PrimitiveType.Cube, "Prism_" + i, root, G(VaelMoraLayout.RuinsPrismPedestal.X - 3f + i * 3f, VaelMoraLayout.RuinsPrismPedestal.Z + 4f, 1.4f), new Vector3(0.7f, 1.6f, 0.2f), Crystal("prism", new Color(0.8f, 0.8f, 0.6f), new Color(1.6f, 1.4f, 0.6f)), true);
                w.RuinsPrisms.Add(pr.transform);
                Interact(pr, "ruins_prism_" + i, VmInteractKind.PrismRotate, 2.2f, i);
            }
            var relic = SlotOrPrim(w, "bau_reliquia", root, G(VaelMoraLayout.RuinsPrismPedestal.X, VaelMoraLayout.RuinsPrismPedestal.Z + 10f), 1.1f, PrimitiveType.Cube, new Vector3(1.2f, 0.8f, 0.8f), Gold(false), 180f);
            Interact(relic, "vm_chest_ruinas_prisma", VmInteractKind.Chest, 2.6f);
            var insc = new[] { new VmVec2(334f, 240f), new VmVec2(372f, 280f), new VmVec2(394f, 246f) };
            for (int i = 0; i < 3; i++)
            {
                var t = SlotOrPrim(w, "inscricao_ruinas", root, G(insc[i].X, insc[i].Z), 1.4f, PrimitiveType.Cube, new Vector3(2f, 1.4f, 0.4f), Stone, i * 60f);
                Interact(t, SerpentTribunal.RuinsInscriptionIds[i], VmInteractKind.Inscription, 2.8f, i);
            }
            AddMob(root, VaelMoraMobKind.SentinelaEliteDeAnu, G(VaelMoraLayout.RuinsEliteSpot.X, VaelMoraLayout.RuinsEliteSpot.Z), "elite_ruinas");
            AddPlacedMobs(root, VaelMoraZone.RuinasAfundadas);
            // pegadas militares (narrativa ambiental do banter do Valerius)
            for (int i = 0; i < 10; i++)
                Prim(PrimitiveType.Cube, "BootPrint_" + i, root, G(344f + i * 1.3f, 252f + (i % 2) * 0.5f, 0.03f), new Vector3(0.3f, 0.02f, 0.5f), Lit("print", new Color(0.2f, 0.18f, 0.16f)), false);
        }

        // ------------------------------------------------------------------ 4 Templo do Pêndulo (Sala dos Dois Tempos)
        public const float TempleIslandRadius = 8f;
        public const float TemplePitOuterRadius = 20f;
        public const float TemplePitFloorY = -2.5f;
        public static readonly Vector2 TempleBridgeGapZ = new Vector2(408f, 418f);
        public const float TempleBarrierZ = 423f;

        private static void BuildTemplo(VaelMoraWorld w)
        {
            var c = VaelMoraLayout.TempleHallCenter; float cy = 0f;
            var root = new GameObject("Zone4_TemploDoPendulo").transform; root.SetParent(w.SurfaceRoot, false);
            w.TempleRoot = root;
            var bronzeTrim = LitPbr("temple_bronze_pbr", "Textures/PBR/mat_copper_roof", new Color(0.76f, 0.58f, 0.34f), new Vector2(2f, 1f), 0.62f, 0.78f, 0.9f);
            var pitStone = LitPbr("pit_pbr", "Textures/PBR/mat_basalt_ore", new Color(0.46f, 0.44f, 0.40f), new Vector2(6f, 6f), 0.25f, 0.08f, 1.0f);
            var chainMetal = LitPbr("chain_metal_pbr", "Textures/PBR/mat_gunmetal_steel", new Color(0.44f, 0.46f, 0.50f), new Vector2(1.5f, 2f), 0.68f, 0.88f, 1.1f);
            w.PlaceholderLog.Add("templo_salao_octogonal: procedural PBR arquitetonico");
            // piso do salão em anel + fosso
            for (int i = 0; i < 16; i++)
            {
                float a0 = i * Mathf.PI * 2f / 16f;
                float rm = (TemplePitOuterRadius + VaelMoraLayout.TempleHallRadius) * 0.5f;
                Prim(PrimitiveType.Cube, "HallFloor_" + i, root, new Vector3(c.X + Mathf.Cos(a0) * rm, cy - 0.5f, c.Z + Mathf.Sin(a0) * rm), new Vector3(VaelMoraLayout.TempleHallRadius - TemplePitOuterRadius + 1f, 1f, 9f), Marble, true, Quaternion.Euler(0f, -a0 * Mathf.Rad2Deg + 90f, 0f));
            }
            Prim(PrimitiveType.Cylinder, "PitFloor", root, new Vector3(c.X, TemplePitFloorY - 0.5f, c.Z), new Vector3(TemplePitOuterRadius * 2f, 0.5f, TemplePitOuterRadius * 2f), pitStone, true);
            var island = Prim(PrimitiveType.Cylinder, "CentralIsland", root, new Vector3(c.X, cy - 1.25f, c.Z), new Vector3(TempleIslandRadius * 2f, 1.25f, TempleIslandRadius * 2f), Marble, true);
            // borda bronze ornamental da ilha central (sem colisor)
            Prim(PrimitiveType.Cylinder, "CentralIsland_BronzeRim", root, new Vector3(c.X, cy - 0.04f, c.Z), new Vector3(TempleIslandRadius * 2f + 0.35f, 0.06f, TempleIslandRadius * 2f + 0.35f), bronzeTrim, false);
            // paredes octogonais com pórtico ao sul, porta leste, pilastras de canto e cornijas de bronze
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI / 4f + Mathf.PI / 8f;
                float ang = a * Mathf.Rad2Deg;
                Vector3 pos = new Vector3(c.X + Mathf.Cos(a) * VaelMoraLayout.TempleHallRadius, 5f, c.Z + Mathf.Sin(a) * VaelMoraLayout.TempleHallRadius);
                bool south = Mathf.Abs(Mathf.DeltaAngle(ang, 270f)) < 25f;
                bool east = Mathf.Abs(Mathf.DeltaAngle(ang, 0f)) < 25f;
                float len = 2f * VaelMoraLayout.TempleHallRadius * Mathf.Tan(Mathf.PI / 8f) + 0.5f;
                var wallRot = Quaternion.Euler(0f, -ang + 90f, 0f);
                if (south || east)
                {
                    for (int s = -1; s <= 1; s += 2)
                        Prim(PrimitiveType.Cube, (south ? "Portico_" : "EastWing_") + s, root, pos + wallRot * new Vector3(s * len * 0.36f, 0f, 0f), new Vector3(len * 0.28f, 10f, 1.5f), Marble, true, wallRot);
                    // lintel bronze no topo da passagem
                    Prim(PrimitiveType.Cube, (south ? "PorticoLintel" : "EastLintel"), root, pos + Vector3.up * 4.6f, new Vector3(len * 0.48f, 0.9f, 1.9f), bronzeTrim, false, wallRot);
                }
                else
                {
                    Prim(PrimitiveType.Cube, "Wall_" + i, root, pos, new Vector3(len, 10f, 1.5f), Marble, true, wallRot);
                    Prim(PrimitiveType.Cube, "WallCornice_" + i, root, pos + Vector3.up * 4.85f, new Vector3(len + 0.4f, 0.55f, 2.0f), bronzeTrim, false, wallRot);
                }
                // pilastra octogonal nos vértices externos (sem colisor)
                float cornerA = i * Mathf.PI / 4f;
                Vector3 cornerPos = new Vector3(c.X + Mathf.Cos(cornerA) * (VaelMoraLayout.TempleHallRadius - 0.6f), 5.2f, c.Z + Mathf.Sin(cornerA) * (VaelMoraLayout.TempleHallRadius - 0.6f));
                Prim(PrimitiveType.Cylinder, "CornerPillar_" + i, root, cornerPos, new Vector3(1.65f, 5.2f, 1.65f), Stone, false);
                Prim(PrimitiveType.Cylinder, "CornerCap_" + i, root, cornerPos + Vector3.up * 4.9f, new Vector3(2.2f, 0.35f, 2.2f), bronzeTrim, false);
            }
            Interact(Anchor(root, "Portico_Trigger", new Vector3(c.X, 1f, VaelMoraLayout.TemplePortico.Z + 4f)), "temple_portico", VmInteractKind.GateEnter, 0f).enabled = false; // só marcador

            // ponte principal (trechos firmes nas 2 camadas)
            Prim(PrimitiveType.Cube, "MainBridge_SouthFirm", root, new Vector3(c.X, -0.25f, (402f + TempleBridgeGapZ.x) * 0.5f), new Vector3(4f, 0.5f, TempleBridgeGapZ.x - 402f), Marble, true);
            Prim(PrimitiveType.Cube, "MainBridge_NorthFirm", root, new Vector3(c.X, -0.25f, (TempleBridgeGapZ.y + 424.5f) * 0.5f), new Vector3(4f, 0.5f, 424.5f - TempleBridgeGapZ.y), Marble, true);

            // ===== Layer_Passado =====
            var past = new GameObject("Layer_Passado").transform; past.SetParent(root, false); w.LayerPassado = past;
            var gapPast = Prim(PrimitiveType.Cube, "MainBridge_Gap_Intact", past, new Vector3(c.X, -0.25f, (TempleBridgeGapZ.x + TempleBridgeGapZ.y) * 0.5f), new Vector3(4f, 0.5f, TempleBridgeGapZ.y - TempleBridgeGapZ.x), Marble, true);
            w.PastFloors.Add(gapPast.GetComponent<Renderer>().bounds);
            var ceil = Prim(PrimitiveType.Cylinder, "MarbleCeiling_Closed", past, new Vector3(c.X, 10.5f, c.Z), new Vector3(VaelMoraLayout.TempleHallRadius * 2.1f, 0.4f, VaelMoraLayout.TempleHallRadius * 2.1f), Marble, false);
            var barrier = Prim(PrimitiveType.Cube, "EnergyBarrier_BridgeExit", past, new Vector3(c.X, 1.5f, TempleBarrierZ), new Vector3(4.4f, 3f, 0.3f), Fresnel("barrier", new Color(1f, 0.75f, 0.3f), 0.55f), true);
            w.TempleBarrier = barrier.transform;
            w.PastSolids.Add(barrier.GetComponent<Renderer>().bounds);
            var chain = Prim(PrimitiveType.Cylinder, "HeavyChain_Lock1", past, new Vector3(c.X - TempleIslandRadius + 0.8f, 1.6f, c.Z), new Vector3(0.9f, 1.6f, 0.9f), chainMetal, true);
            // elos metálicos segmentados + braçadeira energética na Corrente Pesada (filhos sem colisor)
            for (int k = 0; k < 6; k++)
            {
                float ly = -0.82f + k * 0.34f;
                Prim(PrimitiveType.Cube, "ChainLink_" + k, chain.transform, new Vector3(0f, ly, 0f), new Vector3(1.25f, 0.24f, 0.55f), chainMetal, false, Quaternion.Euler(0f, k % 2 == 0 ? 0f : 90f, 0f));
            }
            Prim(PrimitiveType.Cylinder, "ChainAnchor_Base", chain.transform, new Vector3(0f, -0.95f, 0f), new Vector3(1.7f, 0.14f, 1.7f), bronzeTrim, false);
            Prim(PrimitiveType.Cylinder, "ChainAnchor_Rune", chain.transform, new Vector3(0f, 0.05f, 0f), new Vector3(1.45f, 0.08f, 1.45f), Gold(true), false);
            w.TempleChain = chain.transform;
            Interact(chain, "temple_chain", VmInteractKind.TempleChain, 4f);
            w.PlaceholderLog.Add("templo_corrente_pesada: procedural PBR elos");
            var warm = new GameObject("PastGoldLight").AddComponent<Light>(); warm.transform.SetParent(past, false); warm.transform.position = new Vector3(c.X, 8f, c.Z); warm.type = LightType.Point; warm.range = 40f; warm.intensity = 2.2f; warm.color = new Color(1f, 0.82f, 0.5f);
            var statue = Prim(PrimitiveType.Capsule, "Statue_ANU_Sage_Standing", past, G(VaelMoraLayout.StatueBridgeSpot.X, VaelMoraLayout.StatueBridgeSpot.Z, 4.5f), new Vector3(2.2f, 4.5f, 2.2f), Stone, true);
            DressSageStatueVisuals(statue.transform, bronzeTrim);
            w.StatueStanding = statue.transform;
            w.PastSolids.Add(statue.GetComponent<Renderer>().bounds);

            // ===== Layer_Presente =====
            var pres = new GameObject("Layer_Presente").transform; pres.SetParent(root, false); w.LayerPresente = pres;
            var acidPit = Prim(PrimitiveType.Cylinder, "PitAcid_Present", pres, new Vector3(c.X, TemplePitFloorY + 0.4f, c.Z), new Vector3(TemplePitOuterRadius * 2f - 0.2f, 0.05f, TemplePitOuterRadius * 2f - 0.2f), Acid(), false);
            for (int i = 0; i < 2; i++) // pontas quebradas da ponte
                Prim(PrimitiveType.Cube, "BrokenBridgeStub_" + i, pres, new Vector3(c.X + (i == 0 ? -0.6f : 0.7f), -0.6f, i == 0 ? TempleBridgeGapZ.x + 0.8f : TempleBridgeGapZ.y - 0.8f), new Vector3(3.6f, 0.5f, 1.6f), Marble, true, Quaternion.Euler(i == 0 ? 18f : -14f, 0f, 6f));
            for (int i = 0; i < 9; i++)
                Prim(PrimitiveType.Cube, "CeilingRubble_" + i, pres, new Vector3(c.X - 14f + i * 3.4f, 0.3f, c.Z + 22f + (i % 3) * 2.5f), new Vector3(2.2f, 1.4f, 1.8f), Marble, true, Quaternion.Euler(i * 23f, i * 41f, i * 17f));
            var sun = new GameObject("SunbeamThroughRoof").AddComponent<Light>(); sun.transform.SetParent(pres, false);
            sun.transform.position = new Vector3(c.X + TempleIslandRadius - 1f, 26f, c.Z); sun.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            sun.type = LightType.Spot; sun.range = 40f; sun.spotAngle = 22f; sun.intensity = 30f; sun.color = new Color(1f, 0.97f, 0.88f);
            w.TempleSunbeam = sun;
            Prim(PrimitiveType.Cylinder, "SunShaft_Visual", pres, new Vector3(c.X + TempleIslandRadius - 1f, 12f, c.Z), new Vector3(3.2f, 12f, 3.2f), Transparent("sunshaft", new Color(1f, 0.95f, 0.75f, 0.10f), new Color(0.6f, 0.55f, 0.4f)), false);
            var fallen = Prim(PrimitiveType.Capsule, "Statue_ANU_Sage_Fallen_Ramp", pres, G(VaelMoraLayout.StatueBridgeSpot.X, VaelMoraLayout.StatueBridgeSpot.Z, 1.4f), new Vector3(2.2f, 4.5f, 2.2f), Stone, true, Quaternion.Euler(0f, 0f, 72f));
            DressSageStatueVisuals(fallen.transform, bronzeTrim);
            w.StatueFallen = fallen.transform;
            w.PresentFloors.Add(fallen.GetComponent<Renderer>().bounds);
            var statueChest = SlotOrPrim(w, "bau_reliquia", pres, G(VaelMoraLayout.StatueBridgeSpot.X - 6f, VaelMoraLayout.StatueBridgeSpot.Z + 3f, 2.6f), 1.1f, PrimitiveType.Cube, new Vector3(1.2f, 0.8f, 0.8f), Gold(false), 180f);
            Interact(statueChest, "vm_chest_estatua_rampa", VmInteractKind.Chest, 2.6f);
            Prim(PrimitiveType.Cube, "Statue_Ledge", root, G(VaelMoraLayout.StatueBridgeSpot.X - 6f, VaelMoraLayout.StatueBridgeSpot.Z + 3f, 1.2f), new Vector3(4f, 2.4f, 4f), Stone, true);

            // ===== compartilhado: redoma, núcleo, travas =====
            var dome = Prim(PrimitiveType.Sphere, "EnergyDome", root, new Vector3(c.X, 0.5f, c.Z), new Vector3(9f, 9f, 9f), Fresnel("dome", new Color(0.55f, 0.75f, 1f), 0.45f), false);
            w.TempleDome = dome.transform;
            var core = SlotOrPrim(w, "templo_nucleo_pendulo", root, new Vector3(c.X, 2.5f, c.Z), 2.6f, PrimitiveType.Sphere, Vector3.one * 1.8f, Crystal("core", new Color(0.8f, 0.7f, 0.2f), new Color(2f, 1.6f, 0.5f)));
            w.PendulumCore = core.transform;
            // Trava 2 — pedestal do prisma solar nas lajes altas (leste) + 4 pedestais de prisma
            for (int i = 0; i < 4; i++)
            {
                float a = i * Mathf.PI * 0.5f;
                var pp = SlotOrPrim(w, "templo_pedestal_prisma", root, new Vector3(c.X + Mathf.Cos(a) * (TempleIslandRadius - 1.5f), 0f, c.Z + Mathf.Sin(a) * (TempleIslandRadius - 1.5f)), 1.5f, PrimitiveType.Cylinder, new Vector3(1.2f, 0.75f, 1.2f), Stone);
                if (i == 0) Interact(pp ?? Anchor(root, "Prism", Vector3.zero), "temple_prism", VmInteractKind.TemplePrism, 3f);
            }
            for (int i = 0; i < 4; i++) // lajes altas no fosso (onde o grupo fica protegido do ácido)
                Prim(PrimitiveType.Cube, "HighSlab_" + i, root, new Vector3(c.X + TempleIslandRadius + 2.5f + (i % 2) * 3.5f, -0.4f, c.Z - 4.5f + i * 3f), new Vector3(3f, 0.8f, 2.6f), Marble, true);
            var lock3 = Prim(PrimitiveType.Cube, "Lock3_Seal", root, new Vector3(c.X, 1.2f, c.Z + TempleIslandRadius - 1.2f), new Vector3(1.4f, 2.4f, 0.6f), Crystal("lock3", new Color(0.3f, 0.2f, 0.4f), new Color(1.2f, 0.6f, 2f)), true);
            Prim(PrimitiveType.Cube, "Lock3_Frame", lock3.transform, new Vector3(0f, -0.45f, 0f), new Vector3(1.35f, 0.14f, 1.45f), bronzeTrim, false);
            Prim(PrimitiveType.Cube, "Lock3_Crown", lock3.transform, new Vector3(0f, 0.52f, 0f), new Vector3(1.20f, 0.12f, 1.35f), Gold(true), false);
            Interact(lock3, "temple_lock3", VmInteractKind.TempleLock3, 3.2f);
            // rampa de saída do fosso (oeste)
            Prim(PrimitiveType.Cube, "PitRamp_West", root, new Vector3(c.X - 15f, -1.3f, c.Z - 6f), new Vector3(3f, 0.4f, 9f), Marble, true, Quaternion.Euler(16f, 0f, 0f));

            AddMob(past, VaelMoraMobKind.SentinelaDeCristal, new Vector3(c.X + 3f, 0.2f, 414f), "sentinela_ponte");
            AddMob(past, VaelMoraMobKind.SentinelaDeCristal, new Vector3(c.X - 12f, 0.2f, c.Z + 14f), "sentinela_salao");
            past.gameObject.SetActive(false);
        }

        private static void DressSageStatueVisuals(Transform statue, Material bronzeTrim)
        {
            // Detalhes escultóricos (sem colisor) que vestem a estátua do Sábio de ANU preservando os bounds exatos do pai
            Prim(PrimitiveType.Cylinder, "Sage_Plinth", statue, new Vector3(0f, -0.92f, 0f), new Vector3(1.35f, 0.12f, 1.35f), Stone, false);
            Prim(PrimitiveType.Cube, "Sage_Shoulders", statue, new Vector3(0f, 0.28f, 0f), new Vector3(1.28f, 0.22f, 0.68f), Stone, false);
            Prim(PrimitiveType.Sphere, "Sage_Head", statue, new Vector3(0f, 0.72f, 0f), new Vector3(0.56f, 0.34f, 0.56f), Stone, false);
            Prim(PrimitiveType.Cylinder, "Sage_HaloCrown", statue, new Vector3(0f, 0.88f, 0f), new Vector3(0.75f, 0.04f, 0.75f), bronzeTrim, false);
        }

        // ------------------------------------------------------------------ 5 Clareira Ancestral
        private static void BuildClareira(VaelMoraWorld w)
        {
            var root = new GameObject("Zone5_ClareiraAncestral").transform; root.SetParent(w.SurfaceRoot, false);
            var a = VaelMoraLayout.GiantTreeArena;
            Prim(PrimitiveType.Cylinder, "Arena_Circle", root, G(a.X, a.Z, 0.05f), new Vector3(36f, 0.05f, 36f), Lit("clearing_moss", new Color(0.28f, 0.45f, 0.26f)), false);
            var tree = SlotOrPrim(w, "boss_gigante_arvore", root, G(a.X, a.Z), 28f, PrimitiveType.Capsule, new Vector3(6f, 14f, 6f), Lit("bark_big", new Color(0.32f, 0.26f, 0.2f)), 90f);
            w.GiantTree = tree.transform;
            if (tree.name.StartsWith("PROC_"))
            {
                tree.GetComponent<Renderer>().enabled = false; // capsula fica só como colisor
                // modelo real (monstro33d): suporte com frente −Z (o runtime gira o suporte para o herói); o FBX olha para +Z
                var holder = new GameObject("Boss_ArvoreAncestral").transform; holder.SetParent(root, false); holder.position = G(a.X, a.Z);
                var model = VaelMoraBossModel.Spawn(VaelMoraBossModels.Tree, holder, Vector3.zero, Quaternion.Euler(0f, 180f, 0f));
                if (model != null) { w.GiantTree = holder; w.PlaceholderLog.Add("boss_gigante_arvore: modelo real boss_arvore_ancestral (28 m, LOD0/1/2)"); }
                else { Object.DestroyImmediate(holder.gameObject); w.GiantTree = BuildTreantPlaceholder(root, G(a.X, a.Z)).transform; }
            }
            Interact(Anchor(root, "Tree_Talk", G(a.X + 9f, a.Z, 1f)), "tree_talk", VmInteractKind.TreeTalk, 7f);
            for (int i = 0; i < VaelMoraLayout.GiantTreeAcidPockets.Length; i++)
            {
                var p = VaelMoraLayout.GiantTreeAcidPockets[i];
                var pocket = Prim(PrimitiveType.Cylinder, "AcidPocket_" + i, root, G(p.X, p.Z, 0.08f), new Vector3(4f, 0.06f, 4f), Lit("pocket", new Color(0.2f, 0.9f, 0.25f), 0.9f, 0f, new Color(0.3f, 1.6f, 0.3f)), false);
                w.AcidPocketRenderers.Add(pocket.GetComponent<Renderer>());
                Interact(pocket, "tree_pocket_" + i, VmInteractKind.AcidPocket, 3f, i);
                // Rastros de Cristal no Solo: veios verdes apontando do centro da clareira para cada foco
                var v = new Vector3(p.X - a.X, 0f, p.Z - a.Z);
                for (int k = 1; k <= 5; k++)
                {
                    var q = new Vector3(a.X, 0f, a.Z) + v * (k / 6f);
                    Prim(PrimitiveType.Cube, "CrystalVein_" + i + "_" + k, root, G(q.x, q.z, 0.04f), new Vector3(0.25f, 0.03f, 2.2f), Lit("vein", new Color(0.3f, 1f, 0.5f), 0.6f, 0f, new Color(0.2f, 1.2f, 0.4f)), false, Quaternion.LookRotation(v));
                }
            }
            w.PlaceholderLog.Add("veios_cristal_solo: procedural");
            AddMob(root, VaelMoraMobKind.TroncoEscudo, G(72f, 300f), "tronco_clareira");
            AddMob(root, VaelMoraMobKind.FlorEsporoTecelaDeRaiz, G(36f, 226f), "flor_clareira");
            AddMob(root, VaelMoraMobKind.BrotoDeVidro, G(80f, 236f), "broto_clareira");
        }

        /// <summary>Placeholder da Árvore Ancestral seguindo o vídeo de intro (Video_Tree_Intro): treant humanoide de casca escura,
        /// cachos de cristal azul nos ombros/coroa, cerne brilhante no peito, cajado de cristal na mão direita, copa de folhas de vidro. ~30 m.</summary>
        private static GameObject BuildTreantPlaceholder(Transform parent, Vector3 feet)
        {
            var t = new GameObject("PROC_boss_gigante_arvore_Treant"); t.transform.SetParent(parent, false); t.transform.position = feet;
            var bark = Lit("treant_bark", new Color(0.16f, 0.13f, 0.11f), 0.25f);
            var moss = Lit("treant_moss", new Color(0.18f, 0.32f, 0.16f), 0.2f);
            var blue = Crystal("treant_crystal", new Color(0.25f, 0.35f, 0.95f), new Color(0.5f, 0.8f, 2.4f));
            var core = Lit("treant_core", new Color(0.7f, 1f, 0.9f), 0.8f, 0f, new Color(1.6f, 2.6f, 2.2f));
            var eye = Lit("treant_eye", Color.cyan, 0.8f, 0f, new Color(0.6f, 2.4f, 2.6f));
            var tr = t.transform;
            Prim(PrimitiveType.Cylinder, "RootBase", tr, new Vector3(0f, 1f, 0f), new Vector3(13f, 1f, 11f), bark, false);
            Prim(PrimitiveType.Capsule, "Leg_L", tr, new Vector3(-2.6f, 5f, 0f), new Vector3(3.4f, 5f, 3.4f), bark, false, Quaternion.Euler(0f, 0f, -8f));
            Prim(PrimitiveType.Capsule, "Leg_R", tr, new Vector3(2.6f, 5f, 0f), new Vector3(3.4f, 5f, 3.4f), bark, false, Quaternion.Euler(0f, 0f, 8f));
            Prim(PrimitiveType.Capsule, "Torso", tr, new Vector3(0f, 15f, 0f), new Vector3(8.5f, 7.5f, 6f), bark, false);
            Prim(PrimitiveType.Sphere, "Moss_Chest", tr, new Vector3(0f, 16f, -1.6f), new Vector3(7f, 6f, 3.5f), moss, false);
            Prim(PrimitiveType.Sphere, "ChestCore", tr, new Vector3(0f, 16.5f, -3f), new Vector3(2.4f, 3f, 1.4f), core, false);
            Prim(PrimitiveType.Sphere, "Head", tr, new Vector3(0f, 24f, -0.4f), new Vector3(4.6f, 5.6f, 4.4f), bark, false);
            Prim(PrimitiveType.Sphere, "Eye_L", tr, new Vector3(-0.9f, 24.6f, -2.4f), new Vector3(0.7f, 0.45f, 0.4f), eye, false);
            Prim(PrimitiveType.Sphere, "Eye_R", tr, new Vector3(0.9f, 24.6f, -2.4f), new Vector3(0.7f, 0.45f, 0.4f), eye, false);
            Prim(PrimitiveType.Capsule, "Arm_L", tr, new Vector3(-6.5f, 15f, -0.5f), new Vector3(2.6f, 6.5f, 2.6f), bark, false, Quaternion.Euler(10f, 0f, -24f));
            Prim(PrimitiveType.Capsule, "Arm_R", tr, new Vector3(6.8f, 16f, -2f), new Vector3(2.6f, 6f, 2.6f), bark, false, Quaternion.Euler(-35f, 0f, 30f));
            Prim(PrimitiveType.Cylinder, "Staff", tr, new Vector3(10.5f, 13f, -5f), new Vector3(1.1f, 13f, 1.1f), moss, false);
            Prim(PrimitiveType.Sphere, "StaffRunes", tr, new Vector3(10.5f, 8f, -5.6f), new Vector3(0.6f, 6f, 0.2f), core, false);
            var rnd = new System.Random(5);
            Vector3[] cl = { new Vector3(-5f, 21f, 0f), new Vector3(5f, 21f, 0f), new Vector3(0f, 27.5f, 0f), new Vector3(-1.8f, 27f, 0.5f), new Vector3(1.8f, 27f, 0.5f), new Vector3(10.5f, 27f, -5f), new Vector3(-4f, 9f, -2f), new Vector3(4.5f, 6f, -2f) };
            foreach (var c in cl)
                for (int k = 0; k < 4; k++)
                {
                    float sz = c.y > 26f ? 1.4f : 1.9f;
                    Prim(PrimitiveType.Cube, "BlueCrystal", tr, c + new Vector3((float)rnd.NextDouble() - 0.5f, (float)rnd.NextDouble(), (float)rnd.NextDouble() - 0.5f) * 1.6f,
                        new Vector3(sz * 0.6f, sz * 2.4f, sz * 0.6f), blue, false, Quaternion.Euler((float)rnd.NextDouble() * 50f - 25f, (float)rnd.NextDouble() * 90f, (float)rnd.NextDouble() * 50f - 25f));
                }
            Prim(PrimitiveType.Sphere, "GlassLeafCanopy", tr, new Vector3(0f, 34f, 3f), new Vector3(34f, 14f, 30f), Fresnel("tree_glass_canopy", new Color(0.7f, 0.95f, 1f), 0.3f), false);
            return t;
        }

        // ------------------------------------------------------------------ 6 Covil da Serpente
        private static void BuildCovil(VaelMoraWorld w)
        {
            var root = new GameObject("Zone6_CovilDaSerpente").transform; root.SetParent(w.SurfaceRoot, false);
            var al = VaelMoraLayout.SerpentAltar;
            for (int t = 0; t < 3; t++) // altar de julgamento em 3 níveis — degraus de AltarStep (< 0,75 m, subida máxima do herói)
            {
                var tier = Prim(PrimitiveType.Cylinder, "JudgmentAltar_Tier" + (t + 1), root, G(al.X, al.Z, AltarStep * 0.5f + t * AltarStep), new Vector3(AltarTierRadius[t] * 2f, AltarStep * 0.5f, AltarTierRadius[t] * 2f), Basalt, true);
                // o CapsuleCollider do cilindro achatado vira uma esfera de raio 9 m (bloqueava/“engolia” o herói): colisor da malha real
                var cc = tier.GetComponent<CapsuleCollider>(); if (cc != null) { Object.DestroyImmediate(cc); tier.AddComponent<MeshCollider>().sharedMesh = tier.GetComponent<MeshFilter>().sharedMesh; }
            }
            Interact(Anchor(root, "Altar_Talk", G(al.X, al.Z, 2.5f)), "serpent_altar", VmInteractKind.SerpentAltar, 6f);
            // Muralhas provisórias removidas: o anel de paredes, pilares, altar, crânio e costelas oficiais (TOCA DA SERPENTE)
            // são montados pelo VaelMoraMapPlan/VaelMoraMapDresser deixando a entrada sul (Entrance_CovilSerpente) totalmente aberta.
            // caminho silencioso: ossos antigos e colunas quebradas (ZERO mobs)
            var path = VaelMoraLayout.GetRoute("passagem_ruinas_covil");
            for (int i = 0; i < 12; i++)
            {
                float t = i / 11f;
                float x = Mathf.Lerp(path.Shape.A.X, path.Shape.B.X, t) + (i % 2 == 0 ? 6f : -6f), z = Mathf.Lerp(path.Shape.A.Z, path.Shape.B.Z, t);
                Prim(PrimitiveType.Capsule, "OldBone_" + i, root, G(x, z, 0.2f), new Vector3(0.35f, 1.4f + (i % 3) * 0.6f, 0.35f), Lit("bone", new Color(0.85f, 0.82f, 0.72f)), false, Quaternion.Euler(90f, i * 37f, 0f));
                if (i % 3 == 0) Prim(PrimitiveType.Cylinder, "BrokenColumn_" + i, root, G(x * 0.98f + 6f, z, 1.5f), new Vector3(1.6f, 1.5f + i % 2, 1.6f), Basalt, true);
            }
            w.PlaceholderLog.Add("covil_ossos_antigos: procedural");
            var sp = new GameObject("Serpent_Colossus").transform; sp.SetParent(root, false);
            w.SerpentRoot = sp;
            var serpRig = VaelMoraSerpentRig.Build(sp, w);
            if (VaelMoraSerpentModel.Attach(serpRig) != null) w.PlaceholderLog.Add("boss_serpente_tres_cabecas: modelo real boss_serpente_cosmica (IK sobre o rig de gameplay)");
        }

        // ------------------------------------------------------------------ 7 Abismo (superfície)
        private static void BuildAbismoSurface(VaelMoraWorld w)
        {
            var root = new GameObject("Zone7_AbismoSubmerso_Surface").transform; root.SetParent(w.SurfaceRoot, false);
            var d = VaelMoraLayout.AbyssDivePoint;
            // píer de pedra basalto PBR da margem seca até o ponto de mergulho (a lagoa em si é ácido letal)
            var pier = Deck(root, "DivePier", new VmCapsule("pier", new VmVec2(332f, 111f), new VmVec2(d.X - 1.5f, d.Z - 1.5f), 2f), 0.25f, 0.7f, Basalt);
            // balizas luminosas de basalto + cristal ciano nas laterais da ponta do píer (sem colisor)
            var pierDir = new Vector3((d.X - 1.5f) - 332f, 0f, (d.Z - 1.5f) - 111f).normalized;
            var pierSide = Vector3.Cross(Vector3.up, pierDir);
            var tipCenter = new Vector3(d.X - 1.5f, 0.6f, d.Z - 1.5f);
            var beaconCrystal = Crystal("pier_beacon", new Color(0.15f, 0.8f, 0.7f), new Color(0.35f, 1.5f, 1.3f));
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 bp = tipCenter + pierSide * (side * 1.9f);
                Prim(PrimitiveType.Cylinder, "DivePier_Pylon_" + (side > 0 ? "R" : "L"), root, bp + Vector3.up * 0.9f, new Vector3(0.45f, 0.9f, 0.45f), Basalt, false);
                Prim(PrimitiveType.Sphere, "DivePier_Lantern_" + (side > 0 ? "R" : "L"), root, bp + Vector3.up * 2.0f, new Vector3(0.42f, 0.56f, 0.42f), beaconCrystal, false);
            }
            w.PlaceholderLog.Add("abismo_pier_mergulho: procedural PBR");
            AddPlacedMobs(root, VaelMoraZone.AbismoSubmerso);
            var ring = Prim(PrimitiveType.Cylinder, "DivePoint_Ring", root, new Vector3(d.X, AcidSurfaceY + 0.1f, d.Z), new Vector3(6f, 0.05f, 6f), Fresnel("dive", new Color(0.3f, 1f, 0.6f), 0.5f), false);
            Interact(ring, "abyss_dive", VmInteractKind.DivePoint, 5f);
            var bubble = Prim(PrimitiveType.Sphere, "PressureBubble_Glimpse", root, new Vector3(VaelMoraLayout.AbyssLagoonCenter.X, -6f, VaelMoraLayout.AbyssLagoonCenter.Z), new Vector3(30f, 14f, 30f), Fresnel("bubble", new Color(0.6f, 0.4f, 1f), 0.35f), false);
            var glow = new GameObject("Abyss_Glow").AddComponent<Light>(); glow.transform.SetParent(root, false);
            glow.transform.position = new Vector3(VaelMoraLayout.AbyssLagoonCenter.X, 2f, VaelMoraLayout.AbyssLagoonCenter.Z); glow.type = LightType.Point; glow.range = 60f; glow.intensity = 3f; glow.color = new Color(0.4f, 1f, 0.7f);
        }

        // ------------------------------------------------------------------ Centro: Portão de Luz
        private static void BuildGate(VaelMoraWorld w)
        {
            var root = new GameObject("Center_PortaoDeLuz").transform; root.SetParent(w.SurfaceRoot, false);
            w.GateRoot = root;
            var c = VaelMoraLayout.Center;
            // Plataforma circular de pedra esculpida (substitui o cilindro liso greybox): topo em y = +0,30 m, MeshCollider caminhável e PBR de lajes concêntricas
            BuildGatePlatform(root, c);
            var arch = SlotOrPrim(w, "portao_de_luz_arco", root, new Vector3(c.X, 0.3f, c.Z + 4f), 12f, PrimitiveType.Cube, new Vector3(8f, 12f, 1.5f), Stone);
            string[] lockPieces = { "vm_gate_lock_tree", "vm_gate_lock_serpent", "vm_gate_lock_glob" };
            bool anyLockArt = false;
            for (int i = 0; i < 3; i++)
            {
                float a = (210f + i * 60f) * Mathf.Deg2Rad;
                var pos = new Vector3(c.X + Mathf.Cos(a) * 7f, 0.3f, c.Z + Mathf.Sin(a) * 7f);
                var sock = Prim(PrimitiveType.Cylinder, "KeySocket_" + i, root, pos + Vector3.up * 0.7f, new Vector3(1.2f, 0.7f, 1.2f), Stone, true);
                var lockPrefab = Resources.Load<GameObject>(VaelMoraMapPlan.ResourceDir + lockPieces[i]);
                if (lockPrefab != null)
                {
                    anyLockArt = true;
                    var sr = sock.GetComponent<Renderer>(); if (sr != null) sr.enabled = false;
                    var art = Object.Instantiate(lockPrefab, root, false);
                    art.name = "ART_" + lockPieces[i];
                    art.transform.position = pos;
                    art.transform.rotation = Quaternion.Euler(0f, Mathf.Atan2(c.X - pos.x, c.Z - pos.z) * Mathf.Rad2Deg + 180f, 0f);
                    foreach (var col in art.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(col);
                    SetupFbxLodGroupIfNeeded(art);
                    ApplyMapPiecePbr(art, lockPieces[i]);
                    FitHeight(art, 2.25f);
                }
                var gem = Prim(PrimitiveType.Sphere, "KeySocketGlow_" + i, sock.transform, new Vector3(0f, 1.45f, 0f), new Vector3(0.48f, 0.72f, 0.48f), Gold(false), false);
                w.KeySocketGlows.Add(gem.GetComponent<Renderer>());
                Interact(sock, "gate_socket_" + i, VmInteractKind.KeySocket, 3f, i);
            }
            w.PlaceholderLog.Add(anyLockArt ? "portao_encaixe_chave: ARTE FINAL (fechaduras Árvore/Serpente/Glob)" : "portao_encaixe_chave: procedural");
            var portal = Prim(PrimitiveType.Quad, "GatePortal_Light", root, new Vector3(c.X, 5.5f, c.Z + 4f), new Vector3(6.2f, 9.5f, 1f), Fresnel("portal", new Color(1f, 0.9f, 0.6f), 0.0f), false);
            portal.SetActive(false);
            Interact(Anchor(root, "Gate_Enter", new Vector3(c.X, 1f, c.Z + 3f)), "gate_enter", VmInteractKind.GateEnter, 3.5f);
            // linhas douradas (3 caminhos dos territórios até o portão)
            BuildGolden(w, VaelMoraGuardian.GiganteArvore, w.GoldenLinesTree, root);
            BuildGolden(w, VaelMoraGuardian.SerpenteTresCabecas, w.GoldenLinesSerpent, root);
            BuildGolden(w, VaelMoraGuardian.SlimeCosmico, w.GoldenLinesSlime, root);
        }

        private static void BuildGolden(VaelMoraWorld w, VaelMoraGuardian g, List<LineRenderer> list, Transform parent)
        {
            var pts = VaelMoraLayout.GoldenLineFor(g);
            var go = new GameObject("GoldenLine_" + g); go.transform.SetParent(parent, false);
            var lr = go.AddComponent<LineRenderer>();
            var world = new List<Vector3>();
            for (int i = 0; i < pts.Length - 1; i++)
                for (int k = 0; k < 8; k++)
                {
                    float t = k / 8f;
                    float x = Mathf.Lerp(pts[i].X, pts[i + 1].X, t), z = Mathf.Lerp(pts[i].Z, pts[i + 1].Z, t);
                    var p = new VmVec2(x, z);
                    float y = VaelMoraLayout.IsOnBridge(p, true) ? 0.65f : Mathf.Max(GroundHeight(x, z), 0f) + 0.12f;
                    world.Add(new Vector3(x, y, z));
                }
            world.Add(VaelMoraVisuals.W(pts[pts.Length - 1], 0.2f));
            lr.positionCount = world.Count; lr.SetPositions(world.ToArray());
            lr.widthMultiplier = 0.45f; lr.sharedMaterial = Gold(false); lr.alignment = LineAlignment.TransformZ;
            go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            lr.useWorldSpace = true;
            list.Add(lr);
            go.SetActive(false);
        }

        private static Mesh _gatePlazaMesh;
        private static Material _gatePlazaMat;

        private static void BuildGatePlatform(Transform root, VmVec2 c)
        {
            const float topY = 0.30f;
            var go = new GameObject("Gate_Island_Platform");
            go.transform.SetParent(root, false);
            go.transform.position = new Vector3(c.X, topY, c.Z);
            var mesh = GetOrCreateGatePlazaMesh(VaelMoraLayout.GateIslandRadius);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = GetOrCreateGatePlazaMaterial();
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            mr.receiveShadows = true;
            var mc = go.AddComponent<MeshCollider>();
            mc.sharedMesh = mesh;
        }

        private static Mesh GetOrCreateGatePlazaMesh(float radius)
        {
            if (_gatePlazaMesh != null) return _gatePlazaMesh;
            const int segs = 64;
            const float bevelW = 0.34f;
            const float bevelDrop = -0.14f;
            const float bottomY = -1.80f;
            float innerR = radius - bevelW;
            float baseR = radius + 0.28f;

            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            // 1) Topo plano caminhável (UV planar 0..1 centrado, sem distorção)
            int centerIdx = verts.Count;
            verts.Add(Vector3.zero);
            norms.Add(Vector3.up);
            uvs.Add(new Vector2(0.5f, 0.5f));

            int topRingStart = verts.Count;
            for (int i = 0; i <= segs; i++)
            {
                float a = i * (Mathf.PI * 2f / segs);
                float ca = Mathf.Cos(a), sa = Mathf.Sin(a);
                float x = ca * innerR, z = sa * innerR;
                verts.Add(new Vector3(x, 0f, z));
                norms.Add(Vector3.up);
                uvs.Add(new Vector2(0.5f + x / (2f * radius), 0.5f + z / (2f * radius)));
            }
            for (int i = 0; i < segs; i++)
            {
                tris.Add(centerIdx);
                tris.Add(topRingStart + i + 1);
                tris.Add(topRingStart + i);
            }

            // 2) Borda chanfrada (coping de pedra ao redor da praça)
            int bevStart = verts.Count;
            for (int i = 0; i <= segs; i++)
            {
                float a = i * (Mathf.PI * 2f / segs);
                float ca = Mathf.Cos(a), sa = Mathf.Sin(a);
                var n = new Vector3(ca * 0.45f, 0.89f, sa * 0.45f).normalized;
                float x0 = ca * innerR, z0 = sa * innerR;
                float x1 = ca * radius, z1 = sa * radius;
                verts.Add(new Vector3(x0, 0f, z0));
                norms.Add(n);
                uvs.Add(new Vector2(0.5f + x0 / (2f * radius), 0.5f + z0 / (2f * radius)));
                verts.Add(new Vector3(x1, bevelDrop, z1));
                norms.Add(n);
                uvs.Add(new Vector2(0.5f + x1 / (2f * radius), 0.5f + z1 / (2f * radius)));
            }
            for (int i = 0; i < segs; i++)
            {
                int k = bevStart + i * 2;
                tris.Add(k); tris.Add(k + 2); tris.Add(k + 1);
                tris.Add(k + 1); tris.Add(k + 2); tris.Add(k + 3);
            }

            // 3) Parede lateral em alvenaria inclinada mergulhando no rio ácido
            int sideStart = verts.Count;
            for (int i = 0; i <= segs; i++)
            {
                float a = i * (Mathf.PI * 2f / segs);
                float ca = Mathf.Cos(a), sa = Mathf.Sin(a);
                var n = new Vector3(ca, 0.14f, sa).normalized;
                float u = (i / (float)segs) * 6f;
                verts.Add(new Vector3(ca * radius, bevelDrop, sa * radius));
                norms.Add(n);
                uvs.Add(new Vector2(u, 0.96f));
                verts.Add(new Vector3(ca * baseR, bottomY, sa * baseR));
                norms.Add(n);
                uvs.Add(new Vector2(u, 0.82f));
            }
            for (int i = 0; i < segs; i++)
            {
                int k = sideStart + i * 2;
                tris.Add(k); tris.Add(k + 2); tris.Add(k + 1);
                tris.Add(k + 1); tris.Add(k + 2); tris.Add(k + 3);
            }

            var mesh = new Mesh { name = "VM_GatePlaza_Mesh" };
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            _gatePlazaMesh = mesh;
            return mesh;
        }

        private static Material GetOrCreateGatePlazaMaterial()
        {
            if (_gatePlazaMat != null) return _gatePlazaMat;

            const int N = 1024;
            var albedo = new Texture2D(N, N, TextureFormat.RGBA32, true)
            {
                name = "VM_GatePlaza_Albedo",
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 8
            };
            var normal = new Texture2D(N, N, TextureFormat.RGBA32, true, true)
            {
                name = "VM_GatePlaza_Normal",
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 8
            };

            var heights = new float[N * N];
            var colors = new Color32[N * N];

            // Anéis concêntricos de lajes esculpidas (raio normalizado 0..1 = 0..15 m)
            float[] ringEdges = { 0.14f, 0.28f, 0.415f, 0.520f, 0.655f, 0.790f, 0.915f, 1.000f };
            int[] ringBlocks = { 8, 16, 24, 24, 32, 40, 48, 48 };
            const float socketRadiusNorm = 7f / 15f; // ~0.4667 (exatamente sob os 3 pedestais de chave)
            float[] socketAngles = { 210f * Mathf.Deg2Rad, 270f * Mathf.Deg2Rad, 330f * Mathf.Deg2Rad };

            for (int py = 0; py < N; py++)
            {
                float v = (py + 0.5f) / N;
                float nz = (v - 0.5f) * 2f; // -1..1 (Z)
                for (int px = 0; px < N; px++)
                {
                    float u = (px + 0.5f) / N;
                    float nx = (u - 0.5f) * 2f; // -1..1 (X)
                    float r = Mathf.Sqrt(nx * nx + nz * nz);
                    float ang = Mathf.Atan2(nz, nx);
                    if (ang < 0f) ang += Mathf.PI * 2f;

                    // Descobre o anel concêntrico e a laje individual
                    int ringIdx = ringEdges.Length - 1;
                    float rMin = 0f, rMax = 1f;
                    for (int k = 0; k < ringEdges.Length; k++)
                    {
                        if (r <= ringEdges[k])
                        {
                            ringIdx = k;
                            rMin = k == 0 ? 0f : ringEdges[k - 1];
                            rMax = ringEdges[k];
                            break;
                        }
                    }

                    int blocks = ringBlocks[ringIdx];
                    float phaseOffset = (ringIdx % 2 == 0) ? 0f : (Mathf.PI / blocks);
                    float aShift = (ang + phaseOffset) % (Mathf.PI * 2f);
                    float sectorSpan = (Mathf.PI * 2f) / blocks;
                    int blockIdx = Mathf.FloorToInt(aShift / sectorSpan);
                    float aFrac = (aShift - blockIdx * sectorSpan) / sectorSpan;

                    // Distância às juntas radiais e concêntricas em unidades do raio
                    float dRadialEdge = Mathf.Min(r - rMin, rMax - r);
                    float arcLen = Mathf.Max(0.05f, r) * sectorSpan;
                    float dAngEdge = Mathf.Min(aFrac, 1f - aFrac) * arcLen;
                    float seamDist = Mathf.Min(dRadialEdge, dAngEdge);

                    // Ruído multi-escala (grão da pedra + veios + manchas de umidade)
                    float nLow = Mathf.PerlinNoise(u * 7.3f + 3.1f, v * 7.3f + 9.4f);
                    float nMid = Mathf.PerlinNoise(u * 23.7f + 12.2f, v * 23.7f + 5.8f);
                    float nHi = Mathf.PerlinNoise(u * 67.1f + 1.9f, v * 67.1f + 17.3f);
                    float warp = (nMid - 0.5f) * 0.0045f;
                    float seamD = seamDist + warp;

                    // Hash determinístico por laje para variação natural de tom e altura
                    float blockHash = Mathf.Sin((ringIdx * 131.7f + blockIdx * 57.3f) * 12.9898f) * 43758.5453f;
                    blockHash -= Mathf.Floor(blockHash);
                    float blockHash2 = Mathf.Sin((ringIdx * 71.3f + blockIdx * 193.1f) * 78.233f) * 19341.123f;
                    blockHash2 -= Mathf.Floor(blockHash2);

                    // Altura da laje (junta funda + chanfro suave + micro-relevo)
                    float seamWidth = (ringIdx == ringEdges.Length - 1) ? 0.0075f : 0.0060f;
                    float bevelWidth = 0.015f;
                    float slabMask = Mathf.Clamp01((seamD - seamWidth) / bevelWidth);
                    slabMask = slabMask * slabMask * (3f - 2f * slabMask);

                    float h = 0.22f + 0.62f * slabMask;
                    h += (blockHash - 0.5f) * 0.07f * slabMask;
                    h += (nMid - 0.5f) * 0.08f + (nHi - 0.5f) * 0.045f;

                    // Anel ritual duplo sob os 3 pedestais de chave (r ≈ 7 m)
                    float dKeyRing = Mathf.Abs(r - socketRadiusNorm);
                    bool inKeyRingGroove = Mathf.Abs(dKeyRing - 0.046f) < 0.0055f || Mathf.Abs(dKeyRing - 0.012f) < 0.0045f;
                    bool inKeyBand = dKeyRing < 0.046f;
                    if (inKeyRingGroove) h -= 0.26f;

                    // Medalhões esculpidos exatamente sob cada pedestal de chave (210°, 270°, 330°)
                    float medalGlow = 0f;
                    for (int s = 0; s < socketAngles.Length; s++)
                    {
                        float sx = Mathf.Cos(socketAngles[s]) * socketRadiusNorm;
                        float sz = Mathf.Sin(socketAngles[s]) * socketRadiusNorm;
                        float ds = Mathf.Sqrt((nx - sx) * (nx - sx) + (nz - sz) * (nz - sz));
                        if (ds < 0.105f)
                        {
                            float ringGroove = Mathf.Abs(ds - 0.088f);
                            if (ringGroove < 0.006f) h -= 0.24f;
                            medalGlow = Mathf.Max(medalGlow, 1f - Mathf.Clamp01(ds / 0.105f));
                        }
                    }

                    // Cor base de calcário/mármore antigo alinhada às 4 pontes (vm_marble_bridge)
                    float tone = 0.54f + 0.13f * blockHash + (nLow - 0.5f) * 0.11f + (nMid - 0.5f) * 0.06f + (nHi - 0.5f) * 0.035f;
                    float rCol = tone * (1.02f + (blockHash2 - 0.5f) * 0.05f);
                    float gCol = tone * (1.00f + (nLow - 0.5f) * 0.03f);
                    float bCol = tone * (0.89f + (blockHash2 - 0.5f) * 0.04f);

                    // Faixa do anel das chaves ligeiramente mais clara com filete bronze/dourado envelhecido
                    if (inKeyBand)
                    {
                        rCol = Mathf.Lerp(rCol, rCol * 1.07f + 0.02f, 0.55f);
                        gCol = Mathf.Lerp(gCol, gCol * 1.05f + 0.015f, 0.55f);
                        bCol = Mathf.Lerp(bCol, bCol * 0.96f, 0.55f);
                    }
                    if (inKeyRingGroove)
                    {
                        rCol = Mathf.Lerp(rCol, 0.50f, 0.55f);
                        gCol = Mathf.Lerp(gCol, 0.43f, 0.55f);
                        bCol = Mathf.Lerp(bCol, 0.25f, 0.55f);
                    }
                    if (medalGlow > 0.01f)
                    {
                        rCol = Mathf.Lerp(rCol, 0.58f, medalGlow * 0.22f);
                        gCol = Mathf.Lerp(gCol, 0.55f, medalGlow * 0.22f);
                        bCol = Mathf.Lerp(bCol, 0.42f, medalGlow * 0.22f);
                    }

                    // Juntas escuras com leve musgo/pátina ácida nas frestas e na borda externa
                    float edgeWeather = Mathf.Clamp01((r - 0.84f) / 0.16f);
                    float moss = Mathf.Clamp01((1f - slabMask) * 0.7f + edgeWeather * nLow * 0.75f);
                    Color jointCol = Color.Lerp(new Color(0.24f, 0.24f, 0.21f), new Color(0.23f, 0.31f, 0.22f), Mathf.Clamp01(nLow * 1.15f));

                    float darkMix = 1f - slabMask;
                    rCol = Mathf.Lerp(rCol, jointCol.r, darkMix * 0.85f);
                    gCol = Mathf.Lerp(gCol, jointCol.g, darkMix * 0.85f);
                    bCol = Mathf.Lerp(bCol, jointCol.b, darkMix * 0.85f);

                    if (edgeWeather > 0.01f)
                    {
                        float ew = edgeWeather * (0.35f + 0.45f * nLow);
                        rCol = Mathf.Lerp(rCol, 0.28f, ew * 0.55f);
                        gCol = Mathf.Lerp(gCol, 0.33f, ew * 0.45f);
                        bCol = Mathf.Lerp(bCol, 0.26f, ew * 0.55f);
                    }
                    else if (moss > 0.45f && slabMask > 0.2f)
                    {
                        float m = (moss - 0.45f) * 0.35f * nLow;
                        rCol = Mathf.Lerp(rCol, 0.30f, m);
                        gCol = Mathf.Lerp(gCol, 0.36f, m);
                        bCol = Mathf.Lerp(bCol, 0.25f, m);
                    }

                    int idx = py * N + px;
                    heights[idx] = Mathf.Clamp01(h);
                    colors[idx] = new Color32(
                        (byte)(Mathf.Clamp01(rCol) * 255f),
                        (byte)(Mathf.Clamp01(gCol) * 255f),
                        (byte)(Mathf.Clamp01(bCol) * 255f),
                        255);
                }
            }

            albedo.SetPixels32(colors);
            albedo.Apply(true, true);

            // Normal map em espaço tangente a partir do heightfield (relevo real nos chanfros e juntas)
            var nPixels = new Color32[N * N];
            const float strength = 4.2f;
            for (int py = 0; py < N; py++)
            {
                int ym = (py - 1 + N) & (N - 1);
                int yp = (py + 1) & (N - 1);
                for (int px = 0; px < N; px++)
                {
                    int xm = (px - 1 + N) & (N - 1);
                    int xp = (px + 1) & (N - 1);
                    float dx = (heights[py * N + xp] - heights[py * N + xm]) * strength;
                    float dy = (heights[yp * N + px] - heights[ym * N + px]) * strength;
                    var nrm = new Vector3(-dx, -dy, 1f).normalized;
                    // Grava X em R e A para compatibilidade tanto com UnpackNormalRGB quanto com DXT5nm (AG) no URP DX11
                    byte nxByte = (byte)((nrm.x * 0.5f + 0.5f) * 255f);
                    nPixels[py * N + px] = new Color32(
                        nxByte,
                        (byte)((nrm.y * 0.5f + 0.5f) * 255f),
                        (byte)((nrm.z * 0.5f + 0.5f) * 255f),
                        nxByte);
                }
            }
            normal.SetPixels32(nPixels);
            normal.Apply(true, true);

            var mat = new Material(VaelMoraVisuals.LitShader) { name = "VM_GatePlaza_Stone" };
            mat.SetColor("_BaseColor", Color.white);
            mat.SetTexture("_BaseMap", albedo);
            mat.SetTexture("_BumpMap", normal);
            mat.SetFloat("_BumpScale", 1.15f);
            mat.EnableKeyword("_NORMALMAP");
            mat.SetFloat("_Smoothness", 0.24f);
            mat.SetFloat("_Metallic", 0.04f);
            _gatePlazaMat = mat;
            return mat;
        }

        // ------------------------------------------------------------------ Labirinto 2.5D + Câmara do Boss
        private static void BuildLabyrinth(VaelMoraWorld w)
        {
            var root = new GameObject("20_Labirinto_Abismo_Acido_2_5D").transform; root.SetParent(w.Root, false);
            root.position = LabyrinthOriginWorld;
            w.LabyrinthRoot = root; w.LabyrinthOrigin = LabyrinthOriginWorld;
            // rodada 2 (leitura no chão): rocha PBR = silhueta ESCURA contra a água mais clara; escurece com a profundidade
            var rockBands = new[]
            {
                LitPbr("abyss_rock_b0_pbr", "Textures/PBR/mat_basalt_ore", new Color(0.22f, 0.32f, 0.30f), new Vector2(1.4f, 1.4f), 0.32f, 0.08f, 1.15f),
                LitPbr("abyss_rock_b1_pbr", "Textures/PBR/mat_basalt_ore", new Color(0.16f, 0.24f, 0.23f), new Vector2(1.4f, 1.4f), 0.30f, 0.08f, 1.15f),
                LitPbr("abyss_rock_b2_pbr", "Textures/PBR/mat_basalt_ore", new Color(0.11f, 0.17f, 0.17f), new Vector2(1.4f, 1.4f), 0.28f, 0.08f, 1.15f),
            };
            var rock = rockBands[0];
            var rockFg = LitPbr("abyss_rock_fg_pbr", "Textures/PBR/mat_basalt_ore", new Color(0.10f, 0.18f, 0.17f), new Vector2(1.2f, 1.2f), 0.22f, 0.05f, 1.0f);
            var mid = new GameObject("Midground_Playable_BoxColliders").transform; mid.SetParent(root, false);
            var fg = new GameObject("Foreground_NoCollision").transform; fg.SetParent(root, false);
            var bg = new GameObject("Background_DeepRuins").transform; bg.SetParent(root, false);
            int W = VaelMoraAbyssLabyrinth.Width, H = VaelMoraAbyssLabyrinth.Height;
            float cs = VaelMoraAbyssLabyrinth.CellSize;
            // rocha: junta corridas horizontais de células sólidas numa única caixa lisa (menos objetos, colisão limpa)
            for (int r = 0; r < H; r++)
            {
                int c = 0;
                while (c < W)
                {
                    if (!IsBuiltRock(c, r)) { c++; continue; }
                    int c0 = c; while (c < W && IsBuiltRock(c, r)) c++;
                    float x0 = c0 * cs, x1 = c * cs;
                    Prim(PrimitiveType.Cube, $"Rock_r{r}_c{c0}", mid, new Vector3((x0 + x1) * 0.5f, -(r + 0.5f) * cs, 0f), new Vector3(x1 - x0, cs, cs * 2f), rockBands[Mathf.Min(2, r * 3 / H)], true);
                }
            }
            BuildRockRimEdges(root, W, H, cs);
            w.PlaceholderLog.Add("labirinto_modulo_rocha_4x4: procedural (caixas lisas)");
            // parede quebrável e névoa do bolsão secreto
            for (int r = 0; r < H; r++) for (int c = 0; c < W; c++)
            {
                char ch = VaelMoraAbyssLabyrinth.CharAt(c, r);
                VaelMoraAbyssLabyrinth.CellCenter(c, r, out float x, out float y);
                if (ch == 'W')
                {
                    var piece = Prim(PrimitiveType.Cube, $"CrackedCrystalWall_{r}", mid, new Vector3(x, y, 0f), new Vector3(cs, cs, cs * 1.6f), Crystal("wall", new Color(0.25f, 0.35f, 0.40f), new Color(0.6f, 1.2f, 1.4f)), true);
                    w.AbyssWallPieces.Add(piece);
                }
                else if (ch == 'T' || ch == 'D') ThermalFx(mid, new Vector3(x, y, 0f), ch == 'T');
            }
            var fog = Prim(PrimitiveType.Cube, "SecretPocket_FogMask", fg, new Vector3(50f * cs + 2f, -3.5f * cs, -2.5f), new Vector3(6f * cs, 4.5f * cs, 0.5f), Lit("secret_fog", new Color(0.04f, 0.10f, 0.09f)), false);
            w.AbyssSecretFog = fog;
            // marcadores
            foreach (var m in VaelMoraAbyssLabyrinth.Markers())
            {
                VaelMoraAbyssLabyrinth.CellCenter(m.Col, m.Row, out float x, out float y);
                var p = new Vector3(x, y, 0f);
                switch (m.Kind)
                {
                    case AbyssMarkerKind.BauDeReliquia:
                        var ch = SlotOrPrim(w, "bau_reliquia", mid, root.TransformPoint(p + Vector3.down * 1.9f), 1.1f, PrimitiveType.Cube, new Vector3(1.2f, 0.8f, 0.8f), Gold(false), 180f);
                        Interact(ch, m.Id, VmInteractKind.AbyssChest, 2.6f);
                        break;
                    case AbyssMarkerKind.AncoraDeLuz:
                        var an = SlotOrPrim(w, "labirinto_ancora_de_luz", mid, root.TransformPoint(p + Vector3.down * 1.9f), 1.2f, PrimitiveType.Cylinder, new Vector3(1.6f, 0.3f, 1.6f), Gold(true));
                        Interact(an, m.Id, VmInteractKind.AbyssAnchor, LightAnchorRules.SafeAuraRadius);
                        var aura = Prim(PrimitiveType.Sphere, "SafeAura", an.transform, Vector3.zero, Vector3.one, Fresnel("anchor", new Color(1f, 0.85f, 0.4f), 0.25f), false);
                        aura.transform.SetParent(mid, true); aura.transform.position = root.TransformPoint(p); aura.transform.localScale = Vector3.one * LightAnchorRules.SafeAuraRadius * 2f;
                        break;
                    case AbyssMarkerKind.ArcoDeAnu:
                        if (VaelMoraAbyssLabyrinth.CharAt(m.Col, m.Row - 1) == 'R') break; // 1 arco por coluna
                        var arch = SlotOrPrim(w, "labirinto_arco_anu", fg, root.TransformPoint(p + new Vector3(0f, -1.9f, -1.6f)), 6.5f, PrimitiveType.Cube, new Vector3(0.8f, 6f, 0.8f), Stone, 90f);
                        var cover = Prim(PrimitiveType.Cube, "ArchCover_ShardBlocker", mid, p, new Vector3(0.8f, cs * 1.6f, 0.4f), null, true);
                        cover.GetComponent<Renderer>().enabled = false; cover.GetComponent<Collider>().isTrigger = true;
                        break;
                    case AbyssMarkerKind.Cristal:
                        var cr = SlotOrPrim(w, "labirinto_parede_cristal", mid, root.TransformPoint(p + Vector3.down * 1.9f), 1.6f, PrimitiveType.Capsule, new Vector3(0.6f, 0.8f, 0.6f), Crystal("abyss", new Color(0.05f, 0.3f, 0.2f), new Color(0.2f, 1.6f, 0.9f)));
                        OverrideMaterials(cr, Crystal("abyss", new Color(0.05f, 0.3f, 0.2f), new Color(0.2f, 1.6f, 0.9f)));
                        break;
                    case AbyssMarkerKind.SlimeAcidoComum: AddMob(mid, VaelMoraMobKind.SlimeAcidoComum, root.TransformPoint(p), m.Id, VmMobSpawnKind.Abyss); break;
                    case AbyssMarkerKind.SlimeEspinhoCristal: AddMob(mid, VaelMoraMobKind.SlimeEspinhoCristal, root.TransformPoint(p + Vector3.up * 1.4f), m.Id, VmMobSpawnKind.Abyss); break;
                    case AbyssMarkerKind.SlimeDivisorMeduso: AddMob(mid, VaelMoraMobKind.SlimeDivisorMeduso, root.TransformPoint(p), m.Id, VmMobSpawnKind.Abyss); break;
                    case AbyssMarkerKind.CriaturaDaFossa: AddMob(mid, VaelMoraMobKind.CriaturaDaFossa, root.TransformPoint(p), m.Id, VmMobSpawnKind.Abyss); break;
                }
            }
            // primeiro plano (sem colisão) e fundo profundo (ruínas na névoa)
            var rng = new System.Random(7);
            for (int i = 0; i < 26; i++)
            {
                float x = (float)rng.NextDouble() * W * cs, y = -(float)rng.NextDouble() * H * cs;
                Prim(PrimitiveType.Sphere, "FG_Rock_" + i, fg, new Vector3(x, (i % 2 == 0 ? -H * cs - 1.5f : 1.5f) + (float)rng.NextDouble() * (i % 2 == 0 ? 3f : -3f), -3.5f - (float)rng.NextDouble()), new Vector3(2.4f, 1.6f, 1.2f) * (0.7f + (float)rng.NextDouble() * 0.6f), rockFg, false);
                var col = SlotOrPrim(w, "labirinto_fundo_ruinas", bg, root.TransformPoint(new Vector3(x, -H * cs, 16f + (float)rng.NextDouble() * 20f)), 18f + (float)rng.NextDouble() * 18f, PrimitiveType.Cylinder, new Vector3(3f, 12f, 3f), Lit("deep_ruin", new Color(0.15f, 0.22f, 0.3f)), (float)rng.NextDouble() * 360f);
                OverrideMaterials(col, Lit("deep_ruin", new Color(0.15f, 0.22f, 0.3f)));
            }
            var back = Prim(PrimitiveType.Quad, "Background_FogGradient", bg, new Vector3(W * cs * 0.5f, -H * cs * 0.5f, 40f), new Vector3(W * cs * 1.6f, H * cs * 1.8f, 1f), Lit("abyss_fog_back", new Color(0.12f, 0.30f, 0.30f), 0f, 0f, new Color(0.06f, 0.20f, 0.19f)), false);
            var amb = new GameObject("Abyss_KeyLight").AddComponent<Light>(); amb.transform.SetParent(root, false);
            amb.type = LightType.Directional; amb.transform.rotation = Quaternion.Euler(70f, 20f, 0f); amb.color = new Color(0.55f, 1f, 0.85f); amb.intensity = 0.6f; amb.enabled = false;
            amb.name = "Abyss_KeyLight";
            BuildBossChamber(w, root);
        }

        /// <summary>
        /// Bordas de leitura da rocha (rodada 2): "lábios" claros nas faces que dão para a água (chão = mais forte, como cáustica
        /// batendo; teto e laterais = mais fracos). Uma malha por intensidade, sem colisão, na frente da caixa (z = −cs).
        /// </summary>
        private static void BuildRockRimEdges(Transform root, int W, int H, float cs)
        {
            var vF = new List<Vector3>(); var nF = new List<Vector3>(); var tF = new List<int>();
            var vS = new List<Vector3>(); var nS = new List<Vector3>(); var tS = new List<int>();
            float z = -cs - 0.06f;
            for (int r = 0; r < H; r++)
                for (int c = 0; c < W; c++)
                {
                    if (!IsBuiltRock(c, r)) continue;
                    float x = (c + 0.5f) * cs, yTop = -r * cs, yBot = -(r + 1) * cs;
                    if (r > 0 && !IsBuiltRock(c, r - 1)) VaelMoraSerpentRig.AddBox(vF, nF, tF, new Vector3(x, yTop - 0.12f, z), Quaternion.identity, new Vector3(cs, 0.24f, 0.12f));
                    if (r < H - 1 && !IsBuiltRock(c, r + 1)) VaelMoraSerpentRig.AddBox(vS, nS, tS, new Vector3(x, yBot + 0.08f, z), Quaternion.identity, new Vector3(cs, 0.16f, 0.12f));
                    if (c > 0 && !IsBuiltRock(c - 1, r)) VaelMoraSerpentRig.AddBox(vS, nS, tS, new Vector3(c * cs + 0.08f, (yTop + yBot) * 0.5f, z), Quaternion.identity, new Vector3(0.16f, cs, 0.12f));
                    if (c < W - 1 && !IsBuiltRock(c + 1, r)) VaelMoraSerpentRig.AddBox(vS, nS, tS, new Vector3((c + 1) * cs - 0.08f, (yTop + yBot) * 0.5f, z), Quaternion.identity, new Vector3(0.16f, cs, 0.12f));
                }
            void Make(string name, List<Vector3> v, List<Vector3> n, List<int> t, Material m)
            {
                var go = new GameObject(name); go.transform.SetParent(root, false);
                var mesh = new Mesh { name = name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetTriangles(t, 0); mesh.RecalculateBounds();
                go.AddComponent<MeshFilter>().sharedMesh = mesh; go.AddComponent<MeshRenderer>().sharedMaterial = m;
            }
            Make("Rock_RimEdges_Floor", vF, nF, tF, Lit("abyss_rim_floor", new Color(0.30f, 0.75f, 0.62f), 0.5f, 0f, new Color(0.25f, 0.95f, 0.75f)));
            Make("Rock_RimEdges_Sides", vS, nS, tS, Lit("abyss_rim_side", new Color(0.16f, 0.36f, 0.32f), 0.4f, 0f, new Color(0.06f, 0.30f, 0.24f)));
        }

        /// <summary>Rocha construída: o mapa inteiro, menos a boca do túnel para a câmara do boss (à direita do 'B').</summary>
        public static bool IsBuiltRock(int c, int r)
        {
            if (VaelMoraAbyssLabyrinth.CharAt(c, r) != '#') return false;
            return !(c == VaelMoraAbyssLabyrinth.Width - 1 && r >= 11 && r <= 13);
        }

        private static void ThermalFx(Transform parent, Vector3 localPos, bool up)
        {
            var go = new GameObject(up ? "ThermalCurrent_Up" : "SecretRoute_DownCurrent");
            go.transform.SetParent(parent, false); go.transform.localPosition = localPos;
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main; main.startLifetime = 1.4f; main.startSpeed = up ? 6f : -6f; main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.25f);
            main.startColor = up ? new Color(0.7f, 1f, 0.9f, 0.7f) : new Color(0.6f, 0.7f, 1f, 0.5f); main.maxParticles = 120;
            var em = ps.emission; em.rateOverTime = 40f;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(3.6f, 0.2f, 1f);
            go.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            go.GetComponent<ParticleSystemRenderer>().sharedMaterial = Transparent("bubble", new Color(0.8f, 1f, 0.95f, 0.5f), new Color(0.3f, 0.6f, 0.5f));
        }

        private static void BuildBossChamber(VaelMoraWorld w, Transform lab)
        {
            var root = new GameObject("21_Camara_Boss_SlimeCosmico").transform; root.SetParent(lab, false);
            float cs = VaelMoraAbyssLabyrinth.CellSize;
            VaelMoraAbyssLabyrinth.BossExitPoint(out float ex, out float ey);
            var center = new Vector3(ex + 26f, ey, 0f);
            root.localPosition = center;
            w.BossChamberRoot = root; w.BossChamberCenter = lab.TransformPoint(center);
            var wallM = Lit("chamber_violet", new Color(0.22f, 0.10f, 0.32f), 0.4f, 0f, new Color(0.10f, 0.03f, 0.18f));
            // túnel do fim do labirinto até a arena (entrada oeste)
            Prim(PrimitiveType.Cube, "Tunnel_Ceiling", root, new Vector3(-24.5f, 5.5f, 0f), new Vector3(7f, 2f, cs * 2f), wallM, true);
            Prim(PrimitiveType.Cube, "Tunnel_Floor", root, new Vector3(-24.5f, -5.5f, 0f), new Vector3(7f, 2f, cs * 2f), wallM, true);
            BuildGlobArena(w, root);
            var slime = BuildGlobPlaceholder(root, new Vector3(GlobKingFight.HomeX, GlobKingFight.HomeY, 0f));
            w.CosmicSlime = slime.transform;
            AttachGlobModel(slime.transform);
            w.PlaceholderLog.Add("boss_rei_glob: procedural (silhueta do Video_04: gigante cristalino ciano/violeta)");
            var key = Prim(PrimitiveType.Cube, "Slime_HeldKey3", slime.transform, new Vector3(0f, 0.1f, 0f), Vector3.one * 0.12f, Gold(true), false);
            var crysPos = new[] { new Vector3(-13f, 9.5f, 0f), new Vector3(8f, 9.5f, 0f), new Vector3(-6f, -5.6f, 0f), new Vector3(6.5f, -3.2f, 0f) }; // sobre as plataformas da arte
            for (int i = 0; i < 4; i++)
            {
                var c = SlotOrPrim(w, "abismo_cristal_ressonante", root, root.TransformPoint(crysPos[i]), 3.2f, PrimitiveType.Capsule, new Vector3(1.2f, 1.6f, 1.2f), Crystal("reson", new Color(0.4f, 0.1f, 0.5f), new Color(1.6f, 0.4f, 2.2f)));
                OverrideMaterials(c, Crystal("reson", new Color(0.4f, 0.1f, 0.5f), new Color(1.6f, 0.4f, 2.2f)));
                w.SlimeChamberCrystals.Add(c.transform);
                Interact(c, "slime_crystal_" + i, VmInteractKind.SlimeCrystal, 3.2f, i);
            }
            var l = new GameObject("Chamber_Light").AddComponent<Light>(); l.transform.SetParent(root, false); l.transform.localPosition = new Vector3(0f, 0f, -8f); l.type = LightType.Point; l.range = 50f; l.intensity = 4f; l.color = new Color(0.7f, 0.4f, 1f);
        }


        // ------------------------------------------------------------------ arena final de Vael (arte do Mayke: nicho/cristal + floor_circle/sky_ceiling)
        /// <summary>Escala colossal (Vael 16–18 m ≈ 10× o herói; cabeça e chifres acima dos arcos de 11,25 m). Iguais ao export do Blender.</summary>
        public const float ArenaWallRadius = 40f, ArenaNicheHeight = 11.25f, ArenaDaisTop = 0.6f, ArenaMandalaRadius = 11f, ArenaNicheBack = 1.79f,
            ArenaPedestalTop = 1.593f, ArenaPedestalFront = 0.138f, ArenaArtPillarRing = 20f, BossHeightMeters = 17f;
        public const int ArenaBays = 36;
        /// <summary>Raios dos anéis de bronze da mandala (0 = centro … 7 = borda) — ArenaRing_i no piso.</summary>
        public static readonly float[] ArenaRingRadii = { 3.6f, 6.6f, 9.6f, 12.5f, 17.6f, 23.6f, 29.6f, 35.6f };
        /// <summary>Boca da passagem sul (barreira) e checkpoint/respawn no vestíbulo, fora da muralha.</summary>
        public static readonly Vector3 ArenaGateLocal = new Vector3(0f, 0f, -40.3f);
        public static readonly Vector3 ArenaCheckpointLocal = new Vector3(0f, 0f, -45.8f);
        /// <summary>Spawn do boss final (centro da mandala), olhando para a entrada sul.</summary>
        public static Vector3 BossSpawnWorld => GuardianArenaWorld + new Vector3(0f, ArenaDaisTop, 0f);
        public const float BossSpawnYaw = 180f;
        public static bool ArenaArtActive { get; private set; }

        private static GameObject ArenaPiece(string slot, Transform parent, Vector3 localPos, float yaw, string name)
        {
            var prefab = Resources.Load<GameObject>(VaelMoraAssetSlots.DropInRoot + slot);
            if (prefab == null) return null;
            var go = Object.Instantiate(prefab, parent, false);
            go.name = name; go.transform.localPosition = localPos; go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f) * prefab.transform.localRotation; // preserva a correção de eixo do FBX (malha única)
            return go;
        }

        private static void BoxFromRenderers(GameObject go)
        {
            var b = new Bounds(); bool has = false;
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null || mf.name.EndsWith("_LOD1")) continue;
                // bounds da malha → espaço do root (o FBX traz rotação/escala de eixo no filho)
                var mb = mf.sharedMesh.bounds; var m = go.transform.worldToLocalMatrix * mf.transform.localToWorldMatrix;
                for (int k = 0; k < 8; k++)
                {
                    var corner = m.MultiplyPoint3x4(mb.center + Vector3.Scale(mb.extents, new Vector3((k & 1) == 0 ? -1 : 1, (k & 2) == 0 ? -1 : 1, (k & 4) == 0 ? -1 : 1)));
                    if (!has) { b = new Bounds(corner, Vector3.zero); has = true; } else b.Encapsulate(corner);
                }
            }
            if (!has) return;
            var bc = go.AddComponent<BoxCollider>(); bc.center = b.center; bc.size = b.size;
        }

        private static void MeshCollidersLod0(GameObject go, string only = null)
        {
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>(true))
                if (mf.sharedMesh != null && !mf.name.EndsWith("_LOD1") && (only == null || mf.name.StartsWith(only))) mf.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
        }

        private static Light ArenaLight(Transform root, string name, LightType type, Vector3 pos, Vector3 lookAt, Color c, float intensity, float range, float angle = 0f, LightShadows sh = LightShadows.None)
        {
            var l = new GameObject(name).AddComponent<Light>(); l.transform.SetParent(root, false);
            l.transform.localPosition = pos; if (type != LightType.Point) l.transform.LookAt(root.TransformPoint(lookAt));
            l.type = type; l.color = c; l.intensity = intensity; l.range = range; l.shadows = sh; if (type == LightType.Spot) { l.spotAngle = angle; l.innerSpotAngle = angle * 0.55f; }
            return l;
        }

        /// <summary>Anel fechado de 36 nichos com cristal (passagem aberta ao sul), mandala com 8 anéis endereçáveis, céu cósmico aberto
        /// girando, raios de luz do alto, 6 pilares de cobertura, vestíbulo com checkpoint e barreira na entrada. Ganchos em <see cref="VaelArenaRig"/>.
        /// Sem os prefabs (Resources/Models/VaelMora/arena_*) devolve false e a arena greybox é montada.</summary>
        private static bool BuildArenaArt(VaelMoraWorld w, Transform root)
        {
            if (Resources.Load<GameObject>(VaelMoraAssetSlots.DropInRoot + "arena_nicho_arco") == null) return false;
            var rig = root.gameObject.AddComponent<VaelArenaRig>(); w.ArenaRig = rig;
            var floor = ArenaPiece("arena_piso_circulo", root, Vector3.zero, ArenaArtYaw, "ART_arena_piso_circulo");
            if (floor != null)
            {
                MeshCollidersLod0(floor, "ArenaFloorStone"); MeshCollidersLod0(floor, "ArenaMandala");
                var rings = new List<Renderer>();
                for (int i = 0; i < ArenaRingRadii.Length; i++) { var t = floor.transform.Find("ArenaRing_" + i); if (t != null) { rings.Add(t.GetComponent<Renderer>()); t.name = "Arena_MandalaRing_" + i; } }
                rig.Rings = rings.ToArray(); rig.RingRadii = ArenaRingRadii;
                var md = floor.transform.Find("ArenaMandala"); if (md != null) { rig.Mandala = md.GetComponent<Renderer>(); md.name = "Arena_Mandala"; }
                var fs = floor.transform.Find("ArenaFloorStone"); if (fs != null) rig.FloorStone = fs.GetComponent<Renderer>();
                var fo = floor.transform.Find("ArenaFloorMandalaOverlay"); if (fo != null) { rig.FloorOverlay = fo.GetComponent<Renderer>(); fo.name = "Arena_FloorMandalaOverlay"; }
            }
            var baseFloor = Prim(PrimitiveType.Cylinder, "Arena_Floor", root, new Vector3(0f, -0.5f, 0f), new Vector3(ArenaWallRadius * 2f + 6f, 0.5f, ArenaWallRadius * 2f + 6f), Stone, true);
            FlatCyl(baseFloor); baseFloor.GetComponent<MeshRenderer>().enabled = false; // colisor base sob as juntas das lajes
            new GameObject("Arena_Dais").transform.SetParent(root, false); // marcador (a mandala é parte do piso)
            var sky = ArenaPiece("arena_ceu_cosmico", root, Vector3.zero, 0f, "Arena_CosmicSky"); // céu aberto, sem teto
            if (sky != null) { foreach (var r in sky.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; rig.Sky = sky.transform; }
            var rays = ArenaPiece("arena_raios_luz", root, Vector3.zero, 0f, "Arena_GodRays");
            if (rays != null) { var rr = rays.GetComponentInChildren<Renderer>(); rr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; rig.GodRays = rr; }
            for (int i = 0; i < ArenaBays; i++)
            {
                float deg = i * 360f / ArenaBays; // 0° = norte (+Z); 180° = entrada sul
                var outward = new Vector3(Mathf.Sin(deg * Mathf.Deg2Rad), 0f, Mathf.Cos(deg * Mathf.Deg2Rad));
                bool passage = Mathf.Abs(Mathf.DeltaAngle(deg, 180f)) < 1f;
                var bay = ArenaPiece(passage ? "arena_passagem_arco" : "arena_nicho_arco", root, outward * ArenaWallRadius, deg + ArenaArtYaw, passage ? "Arena_Gate_Arch" : "Arena_Niche_" + i);
                if (bay == null) continue;
                if (passage) { MeshCollidersLod0(bay); continue; }
                BoxFromRenderers(bay);
                var cr = ArenaPiece("arena_cristal", root, outward * (ArenaWallRadius - ArenaPedestalFront) + Vector3.up * ArenaPedestalTop, deg * 7.3f, "Arena_NicheCrystal_" + i);
                if (cr == null) continue;
                var beam = new GameObject("BeamOrigin").transform; beam.SetParent(cr.transform, false); beam.position = cr.transform.position + Vector3.up * 2.6f;
                // luz do cristal: rebate lilás no interior do nicho e realça o entalhe do arco (sem sombra; Forward+)
                var inward = (root.position - cr.transform.position); inward.y = 0f; inward.Normalize();
                var glow = ArenaLight(root, "Arena_NicheGlow_" + i, LightType.Point, root.InverseTransformPoint(cr.transform.position + Vector3.up * 3.4f + inward * 2.2f), Vector3.zero, new Color(0.66f, 0.56f, 1f), 3f, 8.5f);
                glow.transform.SetParent(cr.transform, true);
                rig.Niches.Add(new VaelArenaNiche { Index = rig.Niches.Count, AngleDeg = deg, Root = bay.transform, Crystal = cr.transform, BeamOrigin = beam, CrystalRenderers = cr.GetComponentsInChildren<Renderer>(true), Glow = glow, GlowBase = glow.intensity });
            }
            // vestíbulo (fora da câmara, céu aberto): piso com o círculo de retorno, 2 nichos de cada lado e o de fundo
            var vest = new GameObject("Arena_Vestibule").transform; vest.SetParent(root, false);
            float v0 = -ArenaWallRadius - ArenaNicheBack;
            var vf = ArenaPiece("arena_vestibulo", vest, new Vector3(0f, 0f, v0), 180f + ArenaArtYaw, "ART_arena_vestibulo"); if (vf != null) MeshCollidersLod0(vf);
            foreach (float z in new[] { v0 - 3.5f, v0 - 10.5f })
                for (int sd = -1; sd <= 1; sd += 2)
                {
                    var n = ArenaPiece("arena_nicho_arco", vest, new Vector3(sd * 5f, 0f, z), (sd > 0 ? 90f : 270f) + ArenaArtYaw, "Vest_Niche"); if (n != null) BoxFromRenderers(n);
                    ArenaPiece("arena_cristal", vest, new Vector3(sd * (5f - ArenaPedestalFront), ArenaPedestalTop, z), z * 13f, "Vest_Crystal");
                }
            var back = ArenaPiece("arena_nicho_arco", vest, new Vector3(0f, 0f, v0 - 14f), 180f + ArenaArtYaw, "Vest_Back"); if (back != null) BoxFromRenderers(back);
            ArenaPiece("arena_cristal", vest, new Vector3(0f, ArenaPedestalTop, v0 - 14f + ArenaPedestalFront), 40f, "Vest_BackCrystal");
            // barreira da entrada (selada durante a luta; o checkpoint fica no vestíbulo, nunca na câmara)
            var portal = new GameObject("Arena_Portal").transform; portal.SetParent(root, false); portal.localPosition = ArenaGateLocal;
            var barrier = Prim(PrimitiveType.Cube, "Arena_Barrier", portal, new Vector3(0f, 4.4f, 0f), new Vector3(4.4f, 8.8f, 0.4f),
                Transparent("arena_barrier", new Color(0.5f, 0.42f, 0.95f, 0.24f), new Color(0.2f, 0.14f, 0.5f)), true);
            barrier.SetActive(false); w.ArenaBarrier = barrier.transform;
            var cp = new GameObject("Arena_Checkpoint").transform; cp.SetParent(root, false); cp.localPosition = ArenaCheckpointLocal; w.ArenaCheckpoint = cp;
            // pilares de cobertura (pedestal torneado + cristal do Mayke)
            w.ArenaPillars.Clear();
            for (int i = 0; i < ArenaPillarCount; i++)
            {
                float t0 = (i + 0.5f) / ArenaPillarCount * Mathf.PI * 2f;
                var pil = new GameObject("Arena_Pillar_" + i).transform; pil.SetParent(root, false);
                pil.localPosition = new Vector3(Mathf.Sin(t0) * ArenaArtPillarRing, 0f, Mathf.Cos(t0) * ArenaArtPillarRing);
                ArenaPiece("arena_pilar_cristal", pil, Vector3.zero, i * 53f, "ART_arena_pilar_cristal");
                var cc = pil.gameObject.AddComponent<CapsuleCollider>(); cc.radius = 1.45f; cc.height = 8f; cc.center = new Vector3(0f, 4f, 0f);
                w.ArenaPillars.Add(pil);
            }
            // luz do cosmos: zênite sobre a mandala (sombras), 2 contraluzes altos (rim no herói e no boss), anel violeta nos nichos
            rig.ZenithLight = ArenaLight(root, "Arena_ZenithLight", LightType.Spot, new Vector3(0f, 70f, 0f), Vector3.zero, new Color(0.78f, 0.84f, 1f), 900f, 120f, 38f, LightShadows.Soft);
            ArenaLight(root, "Arena_RimLight_NE", LightType.Spot, new Vector3(22f, 34f, 30f), new Vector3(0f, 6f, -6f), new Color(0.62f, 0.7f, 1f), 520f, 90f, 50f);
            ArenaLight(root, "Arena_RimLight_NW", LightType.Spot, new Vector3(-22f, 34f, 30f), new Vector3(0f, 6f, -6f), new Color(0.75f, 0.6f, 1f), 420f, 90f, 50f);
            for (int i = 0; i < 8; i++)
            {
                float t0 = i / 8f * Mathf.PI * 2f;
                ArenaLight(root, "Arena_RingLight_" + i, LightType.Point, new Vector3(Mathf.Sin(t0) * 31f, 12f, Mathf.Cos(t0) * 31f), Vector3.zero, new Color(0.62f, 0.55f, 1f), 7f, 22f);
            }
            // luz cósmica rasante na muralha (12 spots altos, de dentro para fora e para baixo): lê o entalhe dos arcos e pilastras
            for (int i = 0; i < 12; i++)
            {
                float t0 = (i + 0.5f) * Mathf.PI * 2f / 12f; var d = new Vector3(Mathf.Sin(t0), 0f, Mathf.Cos(t0));
                ArenaLight(root, "Arena_WallGrazer_" + i, LightType.Spot, d * 31f + Vector3.up * 24f, d * ArenaWallRadius + Vector3.up * 8.5f,
                    i % 2 == 0 ? new Color(0.55f, 0.62f, 1f) : new Color(0.7f, 0.55f, 1f), 230f, 42f, 40f);
            }
            rig.Init();
            w.PlaceholderLog.Add("arena_boss_final: ARTE FINAL (nicho/cristal do Mayke, floor_circle, sky_ceiling)");
            return true;
        }

        /// <summary>Correção do eixo do FBX (Blender −Y = frente do nicho). Medido na captura: ver NOTES.</summary>
        public const float ArenaArtYaw = 0f;

        // ------------------------------------------------------------------ Arena 2.5D do Rei Glob (arte glob_ref do Mayke)
        /// <summary>Plataformas de destroços (colisores reais) casadas com as bordas da arte do meio (x0, x1, topo, espessura) em coordenadas da arena.</summary>
        public static readonly float[][] GlobLedges =
        {
            new[] { -16f, -9f, 2.3f, 0.8f }, new[] { -12.5f, -6f, -0.6f, 0.8f }, new[] { -9.5f, -2.5f, 5.2f, 0.7f }, new[] { 3f, 10f, -4f, 0.8f },
            new[] { -9f, 1f, -6.4f, 1.2f }, new[] { -21f, -16f, -4.5f, 6.5f } // laje do fundo + pilha de sucata à esquerda
        };
        public const float GlobMidZ = 1.5f, GlobFarZ = 60f, GlobFgZ = -5f;

        private static void BuildGlobArena(VaelMoraWorld w, Transform root)
        {
            float fl = GlobKingFight.FloorY, ce = GlobKingFight.CeilY;
            Hidden(Prim(PrimitiveType.Cube, "Glob_Floor", root, new Vector3(1f, fl - 1f, 0f), new Vector3(52f, 2f, 8f), null, true));
            Hidden(Prim(PrimitiveType.Cube, "Glob_Ceiling", root, new Vector3(1f, ce + 1f, 0f), new Vector3(52f, 2f, 8f), null, true));
            Hidden(Prim(PrimitiveType.Cube, "Glob_WallW_Top", root, new Vector3(-22f, (4.5f + ce) * 0.5f, 0f), new Vector3(2f, ce - 4.5f, 8f), null, true));
            Hidden(Prim(PrimitiveType.Cube, "Glob_WallW_Bottom", root, new Vector3(-22f, (fl - 4.5f) * 0.5f, 0f), new Vector3(2f, -4.5f - fl, 8f), null, true));
            Hidden(Prim(PrimitiveType.Cube, "Glob_CaveRock_E", root, new Vector3(GlobKingFight.MaxX + 3.5f, 1f, 0f), new Vector3(7f, 28f, 8f), null, true));
            for (int i = 0; i < GlobLedges.Length; i++)
            {
                var l = GlobLedges[i];
                Hidden(Prim(PrimitiveType.Cube, "Glob_WreckLedge_" + i, root, new Vector3((l[0] + l[1]) * 0.5f, l[2] - l[3] * 0.5f, 0f), new Vector3(l[1] - l[0], l[3], 6f), null, true));
            }
            // camadas de paralaxe (perspectiva real: fundo longe anda menos que a frente)
            EnvPlane(root, "Glob_BG_Far", "glob_bg_far", new Vector3(3f, 4f, GlobFarZ), new Vector2(160f, 89f), true);
            EnvPlane(root, "Glob_BG_Mid", "glob_bg_mid", new Vector3(1f, 0.6f, GlobMidZ), new Vector2(48f, 26.8f), false);
            EnvPlane(root, "Glob_FG", "glob_fg", new Vector3(1f, -1f, GlobFgZ), new Vector2(54f, 30.2f), false);
            // raios de deus + bolhas subindo
            for (int i = 0; i < 4; i++)
            {
                var r = EnvPlane(root, "Glob_GodRay_" + i, "glob_godray", new Vector3(-12f + i * 8.5f, 4f, 8f + i * 3f), new Vector2(7f + i, 30f), false, 1f, new Color(0.45f, 0.95f, 0.9f) * 0.55f);
                r.transform.localRotation = Quaternion.Euler(0f, 0f, -14f + i * 4f);
            }
            var bub = new GameObject("Glob_DriftingBubbles"); bub.transform.SetParent(root, false); bub.transform.localPosition = new Vector3(0f, fl + 0.5f, 3f);
            var ps = bub.AddComponent<ParticleSystem>();
            var main = ps.main; main.startLifetime = 9f; main.startSpeed = 2.4f; main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.35f);
            main.startColor = new Color(0.7f, 1f, 0.95f, 0.55f); main.maxParticles = 220; main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = ps.emission; em.rateOverTime = 22f;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(44f, 0.5f, 6f);
            bub.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            var noise = ps.noise; noise.enabled = true; noise.strength = 0.4f; noise.frequency = 0.3f;
            bub.GetComponent<ParticleSystemRenderer>().sharedMaterial = Transparent("bubble", new Color(0.8f, 1f, 0.95f, 0.5f), new Color(0.3f, 0.6f, 0.5f));
            var l2 = new GameObject("Glob_TealFill").AddComponent<Light>(); l2.transform.SetParent(root, false); l2.transform.localPosition = new Vector3(0f, 10f, -10f);
            l2.type = LightType.Point; l2.range = 60f; l2.intensity = 3f; l2.color = new Color(0.35f, 0.9f, 0.85f);
            w.GlobTitanBackdrop = BuildGlobTitanBackdrop(root);
            w.PlaceholderLog.Add("arena_rei_glob: 2.5D (glob_ref far/mid/fg + silhueta Tita 12x + colisores das plataformas)");
        }

        /// <summary>Silhueta monumental do Rei Glob Titã 12x posicionada no fundo profundo (z=26, atrás do plano médio e na frente de GlobFarZ)
        /// com emissão contida para não estourar o bloom sobre os avisos de ataque.</summary>
        private static GameObject BuildGlobTitanBackdrop(Transform parent)
        {
            var titan = new GameObject("Glob_Titan12x_Backdrop");
            titan.transform.SetParent(parent, false);
            titan.transform.localPosition = new Vector3(4f, 4.2f, 26f);
            var bodyMat = Lit("glob_titan_bg_body", new Color(0.03f, 0.08f, 0.11f), 0.4f, 0.15f, new Color(0.02f, 0.09f, 0.12f));
            var coreMat = Lit("glob_titan_bg_core", new Color(0.18f, 0.72f, 0.82f), 0.85f, 0f, new Color(0.35f, 0.95f, 1.05f));
            var eyeMat = Lit("glob_titan_bg_eye", new Color(0.95f, 0.40f, 0.55f), 0.9f, 0f, new Color(1.05f, 0.25f, 0.45f));
            var hornMat = Lit("glob_titan_bg_crystal", new Color(0.16f, 0.12f, 0.28f), 0.6f, 0.1f, new Color(0.24f, 0.14f, 0.48f));
            var t = titan.transform;
            Prim(PrimitiveType.Sphere, "Titan_Torso", t, new Vector3(0f, -4.5f, 0f), new Vector3(36f, 28f, 10f), bodyMat, false);
            Prim(PrimitiveType.Sphere, "Titan_ShoulderL", t, new Vector3(-16f, 3.5f, 1f), new Vector3(16f, 15f, 9f), bodyMat, false);
            Prim(PrimitiveType.Sphere, "Titan_ShoulderR", t, new Vector3(16f, 3.5f, 1f), new Vector3(16f, 15f, 9f), bodyMat, false);
            Prim(PrimitiveType.Sphere, "Titan_Head", t, new Vector3(0f, 12.5f, -0.5f), new Vector3(17f, 14f, 9f), bodyMat, false);
            Prim(PrimitiveType.Sphere, "Titan_ChestCore", t, new Vector3(0f, -1.5f, -4.8f), new Vector3(7.5f, 8.8f, 2.2f), coreMat, false);
            Prim(PrimitiveType.Sphere, "Titan_EyeL", t, new Vector3(-3.6f, 13.8f, -4.4f), new Vector3(2.4f, 1.1f, 0.8f), eyeMat, false, Quaternion.Euler(0f, 0f, -14f));
            Prim(PrimitiveType.Sphere, "Titan_EyeR", t, new Vector3(3.6f, 13.8f, -4.4f), new Vector3(2.4f, 1.1f, 0.8f), eyeMat, false, Quaternion.Euler(0f, 0f, 14f));
            for (int i = 0; i < 7; i++)
            {
                float frac = (i - 3) / 3f;
                Prim(PrimitiveType.Cube, "Titan_CrownSpike_" + i, t,
                    new Vector3(frac * 15f, 19.5f - Mathf.Abs(frac) * 5.2f, 0.5f),
                    new Vector3(2.2f, 9.5f - Mathf.Abs(frac) * 2.4f, 2.2f),
                    hornMat, false, Quaternion.Euler(0f, 0f, -frac * 34f));
            }
            titan.SetActive(false);
            return titan;
        }

        private static void Hidden(GameObject go) { var r = go.GetComponent<Renderer>(); if (r != null) r.enabled = false; }

        private static Mesh _envQuad;
        private static GameObject EnvPlane(Transform parent, string name, string tex, Vector3 pos, Vector2 size, bool opaque, float additive = 0f, Color? tint = null)
        {
            if (_envQuad == null)
            {
                _envQuad = new Mesh { name = "glob_env_quad" };
                _envQuad.vertices = new[] { new Vector3(-0.5f, -0.5f, 0), new Vector3(0.5f, -0.5f, 0), new Vector3(0.5f, 0.5f, 0), new Vector3(-0.5f, 0.5f, 0) };
                _envQuad.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
                _envQuad.colors = new[] { Color.white, Color.white, Color.white, Color.white };
                _envQuad.triangles = new[] { 0, 2, 1, 0, 3, 2 }; _envQuad.RecalculateBounds();
            }
            var go = new GameObject(name); go.transform.SetParent(parent, false); go.transform.localPosition = pos; go.transform.localScale = new Vector3(size.x, size.y, 1f);
            go.AddComponent<MeshFilter>().sharedMesh = _envQuad;
            var sh = Shader.Find("PlanetDiscover/VFX/TreeSprite");
            var t = Resources.Load<Texture2D>("Textures/Env/Glob/" + tex);
            var m = new Material(sh != null ? sh : Shader.Find("Sprites/Default")) { name = "VM_env_" + tex };
            if (t != null) m.SetTexture("_MainTex", t);
            m.SetColor("_TintColor", tint ?? Color.white); m.SetFloat("_Intensity", 1f); m.SetFloat("_Peak", 4f); m.SetFloat("_Additive", additive); m.SetFloat("_Fade", 1f); m.SetFloat("_UVScale", 1f);
            m.renderQueue = opaque ? 2980 : (pos.z < 0f ? 3100 : (additive > 0f ? 2995 : 2990)); // fundo → meio → (jogo/VFX 3000+) → frente
            go.AddComponent<MeshRenderer>().sharedMaterial = m;
            return go;
        }

        /// <summary>Placeholder do Rei Glob na silhueta do Video_04_GlobForma12x: gigante cristalino ciano/violeta, núcleo no peito, espinhos de cristal.</summary>
        /// <summary>Altura do Glob em unidades da esfera do corpo (a esfera tem 7 m de diâmetro na forma 1): ~6,3 m de altura, ~7,6 m de largura.</summary>
        public const float GlobModelHeightUnits = 1.15f, GlobModelFootUnits = -0.5f;   // do tamanho da esfera+espinhos do placeholder

        /// <summary>Modelo real do Rei Glob (BOSSSLIME) dentro do corpo do placeholder: a esfera vira só colisor/escala da luta
        /// (posição/escala/titã 12x seguem funcionando), o modelo encara a câmera (−Z) com os pés na base da esfera.</summary>
        private static void AttachGlobModel(Transform body)
        {
            var spec = VaelMoraBossModels.Glob;
            var m = VaelMoraBossModel.Spawn(spec, body, new Vector3(0f, GlobModelFootUnits, 0f), Quaternion.Euler(0f, 180f, 0f));
            if (m == null) return;
            m.transform.localScale = Vector3.one * (GlobModelHeightUnits / spec.FbxHeight);
            foreach (var r in body.GetComponentsInChildren<Renderer>(true)) if (!r.transform.IsChildOf(m.transform)) r.enabled = false;
            m.SetTint(VaelMoraBossModels.GlobArenaTint);
            m.EnableRim(VaelMoraBossModels.GlobRim, VaelMoraBossModels.GlobRimBase);
        }

        private static GameObject BuildGlobPlaceholder(Transform parent, Vector3 localPos)
        {
            var body = Lit("glob_body_solid", new Color(0.12f, 0.55f, 0.65f), 0.9f, 0f, new Color(0.15f, 0.9f, 1.1f));
            var g = Prim(PrimitiveType.Sphere, "PROC_boss_rei_glob", parent, localPos, new Vector3(7f, 7f, 5f), body, true);
            var cy = Crystal("glob_crystal", new Color(0.35f, 0.8f, 1f), new Color(0.8f, 2.2f, 2.6f));
            var vi = Crystal("glob_crystal_violet", new Color(0.55f, 0.3f, 0.95f), new Color(1.4f, 0.6f, 2.6f));
            var core = Lit("glob_core", new Color(0.8f, 1f, 1f), 0.9f, 0f, new Color(1.8f, 3f, 3.2f));
            var t = g.transform; // filhos em coordenadas do corpo (esfera unitária)
            Prim(PrimitiveType.Sphere, "Head", t, new Vector3(0f, 0.62f, -0.05f), new Vector3(0.42f, 0.36f, 0.5f), body, false);
            Prim(PrimitiveType.Sphere, "ChestCore", t, new Vector3(0f, 0.1f, -0.42f), new Vector3(0.28f, 0.3f, 0.2f), core, false);
            Prim(PrimitiveType.Sphere, "HeadCore", t, new Vector3(0f, 0.66f, -0.28f), new Vector3(0.14f, 0.12f, 0.1f), core, false);
            Prim(PrimitiveType.Capsule, "Arm_L", t, new Vector3(-0.62f, -0.05f, -0.1f), new Vector3(0.26f, 0.42f, 0.26f), body, false, Quaternion.Euler(0f, 0f, -28f));
            Prim(PrimitiveType.Capsule, "Arm_R", t, new Vector3(0.62f, -0.05f, -0.1f), new Vector3(0.26f, 0.42f, 0.26f), body, false, Quaternion.Euler(0f, 0f, 28f));
            var rnd = new System.Random(9);
            for (int i = 0; i < 26; i++)
            {
                float a = (float)(rnd.NextDouble() * Mathf.PI * 2f), up = (float)rnd.NextDouble() * 0.9f - 0.1f;
                var p = new Vector3(Mathf.Cos(a) * 0.48f, up, Mathf.Sin(a) * 0.3f);
                Prim(PrimitiveType.Cube, "Spike_" + i, t, p, new Vector3(0.07f, 0.22f + (float)rnd.NextDouble() * 0.18f, 0.07f), i % 3 == 0 ? vi : cy, false,
                    Quaternion.LookRotation(p.normalized + Vector3.up * 0.4f) * Quaternion.Euler(90f, 0f, 0f));
            }
            return g;
        }

        // ------------------------------------------------------------------ Arena do Guardião do Cristal (layout jogável, greybox)
        public const float ArenaRadius = 28f, ArenaPillarRing = 15f, ArenaDaisRadius = 6f, ArenaRootRing = 10f;
        public const int ArenaPillarCount = 6, ArenaWallSegments = 28;
        /// <summary>Entrada pelo portal ao sul (local −Z): abertura de 2 segmentos na muralha.</summary>
        public static readonly Vector3 ArenaEntranceLocal = new Vector3(0f, 0f, -24f);

        /// <summary>Cilindro achatado de piso: o primitivo vem com CapsuleCollider (vira uma esfera gigante quando achatado) →
        /// troca por MeshCollider com a malha do cilindro (topo plano andável).</summary>
        private static GameObject FlatCyl(GameObject go)
        {
            var cap = go.GetComponent<CapsuleCollider>();
            if (cap != null) Object.DestroyImmediate(cap);
            if (go.GetComponent<MeshCollider>() == null) go.AddComponent<MeshCollider>().sharedMesh = go.GetComponent<MeshFilter>().sharedMesh;
            return go;
        }

        private static void BuildGuardianArena(VaelMoraWorld w)
        {
            var root = new GameObject("30_Arena_GuardiaoDoCristal").transform; root.SetParent(w.Root, false);
            root.position = GuardianArenaWorld;
            w.GuardianArenaRoot = root; w.GuardianArenaCenter = GuardianArenaWorld;
            var floorMat = Lit("arena_floor", new Color(0.30f, 0.32f, 0.40f), 0.55f);
            var ringMat = Lit("arena_ring", new Color(0.35f, 0.75f, 0.95f), 0.6f, 0f, new Color(0.25f, 0.9f, 1.3f));
            var wallMat = Lit("arena_wall", new Color(0.22f, 0.23f, 0.30f), 0.3f);
            ArenaArtActive = BuildArenaArt(w, root);
            if (!ArenaArtActive)
            {
                // piso circular + anéis luminosos (leitura de distância para os ataques em área)
                FlatCyl(Prim(PrimitiveType.Cylinder, "Arena_Floor", root, new Vector3(0f, -0.5f, 0f), new Vector3(ArenaRadius * 2f + 4f, 0.5f, ArenaRadius * 2f + 4f), floorMat, true));
                foreach (float r in new[] { ArenaDaisRadius + 0.6f, ArenaRootRing, ArenaPillarRing + 3.5f, ArenaRadius - 2f })
                    for (int i = 0; i < 48; i++)
                    {
                        float t0 = i / 48f * Mathf.PI * 2f;
                        Prim(PrimitiveType.Cube, "Arena_FloorRing", root, new Vector3(Mathf.Sin(t0) * r, 0.02f, Mathf.Cos(t0) * r), new Vector3(r * 0.12f, 0.03f, 0.18f), ringMat, false, Quaternion.Euler(0f, t0 * Mathf.Rad2Deg, 0f));
                    }
                // estrado central do Guardião
                FlatCyl(Prim(PrimitiveType.Cylinder, "Arena_Dais", root, new Vector3(0f, 0.3f, 0f), new Vector3(ArenaDaisRadius * 2f, 0.3f, ArenaDaisRadius * 2f), Marble, true));
                FlatCyl(Prim(PrimitiveType.Cylinder, "Arena_DaisStep", root, new Vector3(0f, 0.12f, 0f), new Vector3(ArenaDaisRadius * 2f + 2.4f, 0.12f, ArenaDaisRadius * 2f + 2.4f), Stone, true));
                // muralha externa (segmentos com colisor), abertura ao sul para o portal
                for (int i = 0; i < ArenaWallSegments; i++)
                {
                    float t0 = (i + 0.5f) / ArenaWallSegments * Mathf.PI * 2f;
                    float deg = t0 * Mathf.Rad2Deg;
                    if (Mathf.Abs(Mathf.DeltaAngle(deg, 180f)) < 360f / ArenaWallSegments * 1.01f) continue; // entrada sul
                    float h = 7f + (i % 3) * 1.6f;
                    var pos = new Vector3(Mathf.Sin(t0) * (ArenaRadius + 1f), h * 0.5f, Mathf.Cos(t0) * (ArenaRadius + 1f));
                    Prim(PrimitiveType.Cube, "Arena_Wall_" + i, root, pos, new Vector3(2f * Mathf.PI * (ArenaRadius + 1f) / ArenaWallSegments + 0.3f, h, 2f), wallMat, true, Quaternion.Euler(0f, deg, 0f));
                    Prim(PrimitiveType.Cube, "Arena_WallCap_" + i, root, pos + Vector3.up * (h * 0.5f + 0.15f), new Vector3(2f * Mathf.PI * (ArenaRadius + 1f) / ArenaWallSegments + 0.4f, 0.3f, 2.4f), ringMat, false, Quaternion.Euler(0f, deg, 0f));
                }
                // arco do portal (chegada) na abertura sul
                var portal = new GameObject("Arena_Portal").transform; portal.SetParent(root, false); portal.localPosition = new Vector3(0f, 0f, -ArenaRadius - 1f);
                Prim(PrimitiveType.Cube, "Portal_PillarL", portal, new Vector3(-4.2f, 4.5f, 0f), new Vector3(1.4f, 9f, 2.2f), wallMat, true);
                Prim(PrimitiveType.Cube, "Portal_PillarR", portal, new Vector3(4.2f, 4.5f, 0f), new Vector3(1.4f, 9f, 2.2f), wallMat, true);
                Prim(PrimitiveType.Cube, "Portal_Lintel", portal, new Vector3(0f, 9.4f, 0f), new Vector3(10f, 1.2f, 2.4f), wallMat, false);
                Prim(PrimitiveType.Cube, "Portal_Veil", portal, new Vector3(0f, 4.5f, 0.3f), new Vector3(7f, 8.6f, 0.1f), Transparent("arena_portal_veil", new Color(1f, 0.85f, 0.4f, 0.35f), new Color(1.6f, 1.2f, 0.4f)), false);
                // 6 pilares de cristal (cobertura contra o Feixe Prismático; colisores sólidos)
                w.ArenaPillars.Clear();
                for (int i = 0; i < ArenaPillarCount; i++)
                {
                    float t0 = (i + 0.5f) / ArenaPillarCount * Mathf.PI * 2f;
                    var pil = new GameObject("Arena_Pillar_" + i).transform; pil.SetParent(root, false);
                    pil.localPosition = new Vector3(Mathf.Sin(t0) * ArenaPillarRing, 0f, Mathf.Cos(t0) * ArenaPillarRing);
                    FlatCyl(Prim(PrimitiveType.Cylinder, "Base", pil, new Vector3(0f, 0.4f, 0f), new Vector3(3.2f, 0.4f, 3.2f), Stone, true));
                    Prim(PrimitiveType.Cube, "Crystal", pil, new Vector3(0f, 3.4f, 0f), new Vector3(1.6f, 5.6f, 1.6f), Crystal("arena_pillar", new Color(0.45f, 0.7f, 0.95f), new Color(0.5f, 1.2f, 1.8f)), true, Quaternion.Euler(0f, 45f + i * 17f, 0f));
                    Prim(PrimitiveType.Cube, "CrystalTip", pil, new Vector3(0f, 6.6f, 0f), new Vector3(1.1f, 1.1f, 1.1f), Crystal("arena_pillar", new Color(0.45f, 0.7f, 0.95f), new Color(0.5f, 1.2f, 1.8f)), false, Quaternion.Euler(45f, 45f, 0f));
                    w.ArenaPillars.Add(pil);
                }
            }
            // cobertura viva de raízes (Gigante em paz) — inativas até a luta
            w.ArenaRootCovers.Clear();
            var bark = Lit("arena_root", new Color(0.30f, 0.22f, 0.14f), 0.2f, 0f, new Color(0.05f, 0.25f, 0.08f));
            for (int i = 0; i < 3; i++)
            {
                float t0 = (i / 3f) * Mathf.PI * 2f + Mathf.PI / 2f; // nenhuma raiz na linha portal→Guardião
                var rc = new GameObject("Arena_RootCover_" + i).transform; rc.SetParent(root, false);
                rc.localPosition = new Vector3(Mathf.Sin(t0) * ArenaRootRing, 0f, Mathf.Cos(t0) * ArenaRootRing);
                rc.localRotation = Quaternion.Euler(0f, t0 * Mathf.Rad2Deg, 0f);
                for (int k = 0; k < 5; k++)
                    Prim(PrimitiveType.Capsule, "Root_" + k, rc, new Vector3((k - 2) * 0.9f, 1.4f + (k % 2) * 0.5f, 0f), new Vector3(0.9f, 1.8f + (k % 2) * 0.6f, 0.9f), bark, k == 2, Quaternion.Euler(0f, 0f, (k - 2) * 12f));
                rc.gameObject.SetActive(false);
                w.ArenaRootCovers.Add(rc);
            }
            // Guardião do Cristal (placeholder procedural: núcleo octaédrico + fragmentos + escudo)
            var g = new GameObject("PH_GuardiaoDoCristal").transform; g.SetParent(root, false); g.localPosition = new Vector3(0f, 0.6f, 0f);
            var gm = Crystal("crystal_guardian", new Color(0.55f, 0.55f, 0.95f), new Color(1.3f, 1.3f, 2.4f));
            Prim(PrimitiveType.Cube, "Core", g, new Vector3(0f, 5.2f, 0f), new Vector3(2.6f, 2.6f, 2.6f), gm, false, Quaternion.Euler(45f, 0f, 45f));
            Prim(PrimitiveType.Cube, "Torso", g, new Vector3(0f, 3.0f, 0f), new Vector3(2.2f, 3.4f, 1.4f), gm, true, Quaternion.Euler(0f, 45f, 0f));
            Prim(PrimitiveType.Cube, "Head", g, new Vector3(0f, 7.4f, 0f), new Vector3(1.3f, 1.6f, 1.3f), gm, false, Quaternion.Euler(0f, 45f, 0f));
            for (int s2 = -1; s2 <= 1; s2 += 2)
            {
                Prim(PrimitiveType.Cube, s2 < 0 ? "ArmL" : "ArmR", g, new Vector3(s2 * 2.6f, 4.6f, 0f), new Vector3(0.9f, 3.6f, 0.9f), gm, false, Quaternion.Euler(0f, 0f, s2 * 18f));
                Prim(PrimitiveType.Cube, s2 < 0 ? "BladeL" : "BladeR", g, new Vector3(s2 * 3.3f, 2.2f, 0.4f), new Vector3(0.35f, 2.6f, 1.2f), gm, false, Quaternion.Euler(0f, 0f, s2 * 8f));
            }
            var orbit = new GameObject("Shards").transform; orbit.SetParent(g, false); orbit.localPosition = new Vector3(0f, 5.2f, 0f);
            for (int k = 0; k < 8; k++)
            {
                float t0 = k / 8f * Mathf.PI * 2f;
                Prim(PrimitiveType.Cube, "Shard_" + k, orbit, new Vector3(Mathf.Sin(t0) * 4.2f, Mathf.Sin(t0 * 2f) * 0.8f, Mathf.Cos(t0) * 4.2f), new Vector3(0.4f, 1.2f, 0.4f), gm, false, Quaternion.Euler(30f, k * 45f, 20f));
            }
            var shield = Prim(PrimitiveType.Sphere, "Shield", g, new Vector3(0f, 4.4f, 0f), new Vector3(11f, 11f, 11f), Fresnel("crystal_guardian_shield", new Color(0.5f, 0.85f, 1f), 0.35f), false);
            var gl = new GameObject("Guardian_Light").AddComponent<Light>(); gl.transform.SetParent(g, false); gl.transform.localPosition = new Vector3(0f, 6f, 0f);
            gl.type = LightType.Point; gl.range = 30f; gl.intensity = 5f; gl.color = new Color(0.6f, 0.75f, 1f);
            w.CrystalGuardian = g; w.CrystalGuardianShield = shield.transform;
            // Portal Dourado de Extração + Pedestal do Fragmento 2/7 (ativo após derrotar Vael; INTERACTABLE_VISUAL_GUARD)
            w.ArenaVictoryReturnPortal = BuildArenaVictoryReturnPortal(root);
            // luz ambiente da arena (leitura das silhuetas)
            var key = new GameObject("Arena_KeyLight").AddComponent<Light>(); key.transform.SetParent(root, false);
            key.transform.localPosition = new Vector3(0f, 30f, -20f); key.transform.localRotation = Quaternion.Euler(55f, 20f, 0f);
            key.type = LightType.Spot; key.spotAngle = 110f; key.range = 90f; key.intensity = 6f; key.color = new Color(0.85f, 0.9f, 1f);
            root.gameObject.SetActive(false);
        }

        private static Transform BuildArenaVictoryReturnPortal(Transform arenaRoot)
        {
            var portalRoot = new GameObject("Arena_Victory_ReturnPortal").transform;
            portalRoot.SetParent(arenaRoot, false);
            portalRoot.localPosition = new Vector3(0f, 0.32f, -6.5f);

            // Base ritual de mármore + aro dourado (sem colisor para nunca travar o jogador)
            Prim(PrimitiveType.Cylinder, "VictoryPortal_Dais", portalRoot, new Vector3(0f, 0.14f, 0f), new Vector3(4.8f, 0.14f, 4.8f), Marble, false);
            Prim(PrimitiveType.Cylinder, "VictoryPortal_GoldRing", portalRoot, new Vector3(0f, 0.28f, 0f), new Vector3(4.2f, 0.04f, 4.2f), Gold(true), false);
            Prim(PrimitiveType.Cylinder, "VictoryPortal_PillarL", portalRoot, new Vector3(-2.1f, 2.5f, 0f), new Vector3(0.55f, 2.5f, 0.55f), Marble, false);
            Prim(PrimitiveType.Cylinder, "VictoryPortal_PillarR", portalRoot, new Vector3(2.1f, 2.5f, 0f), new Vector3(0.55f, 2.5f, 0.55f), Marble, false);
            Prim(PrimitiveType.Cube, "VictoryPortal_Arch", portalRoot, new Vector3(0f, 5.15f, 0f), new Vector3(4.9f, 0.55f, 0.7f), Gold(true), false);
            Prim(PrimitiveType.Quad, "VictoryPortal_Veil", portalRoot, new Vector3(0f, 2.65f, 0f), new Vector3(3.6f, 4.7f, 1f), Fresnel("victory_portal_veil", new Color(1.00f, 0.78f, 0.30f), 0.58f), false);

            // Fragmento 2/7 — Cristal da Chama Solar flutuando sobre o altar de extração
            var crystalPrefab = Resources.Load<GameObject>("Models/Crystals/cristal_destino_02");
            if (crystalPrefab != null)
            {
                var cr = Object.Instantiate(crystalPrefab, portalRoot, false);
                cr.name = "VictoryPortal_SolarFlameCrystal";
                cr.transform.localPosition = new Vector3(0f, 2.2f, 0f);
                foreach (var c in cr.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
                FitHeight(cr, 1.55f);
            }
            else
            {
                Prim(PrimitiveType.Cube, "VictoryPortal_SolarFlameCrystal", portalRoot, new Vector3(0f, 2.2f, 0f), new Vector3(0.85f, 1.35f, 0.85f),
                    Crystal("solar_flame_fb", new Color(1.0f, 0.36f, 0.12f), new Color(1.8f, 0.75f, 0.25f)), false, Quaternion.Euler(35f, 45f, 0f));
            }

            var lightGo = new GameObject("VictoryPortal_Light");
            lightGo.transform.SetParent(portalRoot, false);
            lightGo.transform.localPosition = new Vector3(0f, 2.8f, 0f);
            var pt = lightGo.AddComponent<Light>();
            pt.type = LightType.Point; pt.range = 24f; pt.intensity = 4.2f; pt.color = new Color(1.00f, 0.72f, 0.32f);

            Interact(portalRoot.gameObject, "arena_victory_return", VmInteractKind.ArenaVictoryReturn, 5.5f);
            portalRoot.gameObject.SetActive(false);
            return portalRoot;
        }
    }
}
