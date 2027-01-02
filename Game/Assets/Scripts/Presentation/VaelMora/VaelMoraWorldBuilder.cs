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
        public const float GroundCell = 4.0f;
        public const float ChannelFloorY = -1.6f;
        public const float AcidSurfaceY = -0.7f;
        public const float RavineY = -40f;
        public static readonly Vector3 LabyrinthOriginWorld = new Vector3(0f, -400f, 0f);
        public static readonly Vector3 GuardianArenaWorld = new Vector3(500f, 0f, 2400f);

        public static VaelMoraWorld Build(Transform parent)
        {
            var root = new GameObject("VaelMora_World");
            root.transform.SetParent(parent, false);
            var w = root.AddComponent<VaelMoraWorld>();
            w.Root = root.transform;
            w.SurfaceRoot = new GameObject("10_Surface_2000x2000").transform; w.SurfaceRoot.SetParent(root.transform, false);
            var mainCam = Camera.main;
            float minFarClip = Mathf.Max(6400f, PlanetDiscover.Core.World.EndlessHorizonVistaRules.MinFarClipMeters);
            if (mainCam != null && mainCam.farClipPlane < minFarClip)
                mainCam.farClipPlane = minFarClip;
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
            AttachHabitats(w, session: null, heroPosProvider: null, toastCallback: null, isEnglish: false);
            return w;
        }

        /// <summary>Anexa ou reinicializa o diretor de habitats (10 regioes + 6 santuarios de lore) em Vael-Mora 1000x1000.</summary>
        public static PlanetaryHabitatRuntimeDirector AttachHabitats(
            VaelMoraWorld w,
            PlanetDiscover.Backend.GameSession session,
            System.Func<Vector3> heroPosProvider,
            System.Action<string, float> toastCallback = null,
            bool isEnglish = false)
        {
            if (w == null) return null;
            var shrinesRoot = w.SurfaceRoot != null ? w.SurfaceRoot.Find("14_Habitat_LoreShrines") : null;
            if (shrinesRoot == null && w.SurfaceRoot != null)
            {
                shrinesRoot = new GameObject("14_Habitat_LoreShrines").transform;
                shrinesRoot.SetParent(w.SurfaceRoot, false);
            }
            var director = w.gameObject.GetComponent<PlanetaryHabitatRuntimeDirector>()
                ?? w.gameObject.AddComponent<PlanetaryHabitatRuntimeDirector>();
            director.Initialize(
                session,
                VaelMoraIds.LoadingMapId,
                VaelMoraLayout.GetPlanetaryHabitats(),
                VaelMoraLayout.GetLoreShrines(),
                heroPosProvider,
                toastCallback,
                isEnglish,
                shrinesRoot,
                TerrainHeight);
            return director;
        }

        // ------------------------------------------------------------------ terreno
        /// <summary>Altar de julgamento da Serpente: altura de cada degrau e raios dos 3 níveis (antes 0,8 m — o herói não subia, ficava "dentro").</summary>
        public const float AltarStep = 0.45f; // topo do nível t = AltarStep·(t+1); < 0,55: o teste de cápsula do TryMove começa 0,55 m acima dos pés
        public static readonly float[] AltarTierRadius = { 9f, 6.5f, 4f };
        /// <summary>Altura do terreno procedural (sem altar/props).</summary>
        public static float TerrainHeight(float x, float z) => GroundHeight(x, z);

        private static float GroundHeight(float x, float z)
        {
            return VaelMoraTerrainSculptRules.SampleVaelMoraSurfaceHeight(x, z);
        }

        private static void BuildTerrainAndRiver(VaelMoraWorld w)
        {
            float origin = VaelMoraLayout.OuterWorldOrigin;
            float outerSize = VaelMoraLayout.OuterWorldSize;
            int n = Mathf.RoundToInt(outerSize / GroundCell) + 1;
            var verts = new Vector3[n * n];
            var uvs = new Vector2[n * n];
            var cols = new Color[n * n];
            for (int iz = 0; iz < n; iz++)
                for (int ix = 0; ix < n; ix++)
                {
                    float x = origin + ix * GroundCell, z = origin + iz * GroundCell;
                    float h = GroundHeight(x, z);
                    verts[iz * n + ix] = new Vector3(x, h, z);
                    uvs[iz * n + ix] = new Vector2((x - origin) / 18f, (z - origin) / 18f);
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

            var acid = new GameObject("Acid_River_Surface");
            acid.transform.SetParent(w.SurfaceRoot, false);
            acid.transform.position = new Vector3(0f, AcidSurfaceY, 0f);
            acid.transform.localScale = Vector3.one;
            acid.layer = 4; // Water
            acid.AddComponent<MeshFilter>().sharedMesh = RealisticWaterSurfaceLibrary.CreateFilteredWaterGridMesh(
                "VM_AcidRiverMesh",
                VaelMoraLayout.Size,
                VaelMoraLayout.Size,
                2.0f,
                IsRiverWaterMeshCell);
            var acidRenderer = acid.AddComponent<MeshRenderer>();
            acidRenderer.sharedMaterial = Acid();
            acidRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            acidRenderer.receiveShadows = true;
            var ravine = Sculpt(PrimitiveType.Plane, "Ravine_Darkness", w.SurfaceRoot, new Vector3(VaelMoraLayout.ClearingChasm.A.X, RavineY + 0.5f, VaelMoraLayout.Center.Z), new Vector3(2.4f, 1f, VaelMoraLayout.Size / 10f + 4f), Lit("ravine", new Color(0.02f, 0.03f, 0.03f)), false);
            // vapor verde sobre o rio (partículas leves)
            foreach (var arm in VaelMoraLayout.RiverArms)
                Vapor(w.SurfaceRoot, new Vector3((arm.A.X + arm.B.X) * 0.5f, AcidSurfaceY + 0.3f, (arm.A.Z + arm.B.Z) * 0.5f), new Vector3(24f, 1f, arm.Length * 0.8f), Quaternion.LookRotation(new Vector3(arm.B.X - arm.A.X, 0f, arm.B.Z - arm.A.Z)));

            // Limites invisíveis (camada Ignore Raycast) mantendo o horizonte 360° aberto sem paredão visível
            BuildOpenHorizonPerimeterColliders(w.SurfaceRoot);
        }

        private static void BuildOpenHorizonPerimeterColliders(Transform surfaceRoot)
        {
            var root = new GameObject("VM_OpenHorizon_PerimeterColliders");
            root.transform.SetParent(surfaceRoot, false);
            root.layer = 2; // Ignore Raycast
            const float origin = VaelMoraLayout.OuterWorldOrigin;
            const float size = VaelMoraLayout.OuterWorldSize;
            const float centerCoord = origin + size * 0.5f;
            const float minEdge = VaelMoraLayout.OuterWorldMinWalkable;
            const float maxEdge = VaelMoraLayout.OuterWorldMaxWalkable;
            const float thick = 6f;
            const float height = 40f;
            void Wall(string n, Vector3 center, Vector3 box)
            {
                var go = new GameObject(n);
                go.layer = 2;
                go.transform.SetParent(root.transform, false);
                go.transform.position = center;
                go.AddComponent<BoxCollider>().size = box;
            }
            Wall("VM_Limit_South", new Vector3(centerCoord, height * 0.5f - 6f, minEdge - thick * 0.5f), new Vector3(size, height, thick));
            Wall("VM_Limit_North", new Vector3(centerCoord, height * 0.5f - 6f, maxEdge + thick * 0.5f), new Vector3(size, height, thick));
            Wall("VM_Limit_West", new Vector3(minEdge - thick * 0.5f, height * 0.5f - 6f, centerCoord), new Vector3(thick, height, size));
            Wall("VM_Limit_East", new Vector3(maxEdge + thick * 0.5f, height * 0.5f - 6f, centerCoord), new Vector3(thick, height, size));
        }

        private static bool IsRiverWaterMeshCell(float cx, float cz)
        {
            var p = new VmVec2(cx, cz);
            if (VaelMoraLayout.ClearingChasm.Contains(p)) return false;
            if (VaelMoraLayout.IsAcidWater(p, false)) return true;
            // Margem de 12m para encaixar a água sob as encostas sem frestas nas bordas
            const float m1 = 6f;
            const float m2 = 12f;
            for (int k = 0; k < 8; k++)
            {
                float a = k * (Mathf.PI * 0.25f);
                float ca = Mathf.Cos(a), sa = Mathf.Sin(a);
                if (VaelMoraLayout.IsAcidWater(new VmVec2(cx + ca * m1, cz + sa * m1), false)) return true;
                if (VaelMoraLayout.IsAcidWater(new VmVec2(cx + ca * m2, cz + sa * m2), false)) return true;
            }
            return false;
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
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(4.2f, 6.8f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(2.2f, 4.6f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.30f, 0.78f, 0.46f, 0.20f),
                new Color(0.48f, 0.88f, 0.58f, 0.26f));
            main.maxParticles = 140;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = ps.emission; em.rateOverTime = 11f;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = box;
            var vel = ps.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-0.25f, 0.35f);
            vel.y = new ParticleSystem.MinMaxCurve(0.32f, 0.72f);
            vel.z = new ParticleSystem.MinMaxCurve(-0.25f, 0.35f);
            var sol = ps.sizeOverLifetime; sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.55f, 1f, 1.45f));
            var rol = ps.rotationOverLifetime; rol.enabled = true;
            rol.z = new ParticleSystem.MinMaxCurve(-0.32f, 0.32f);
            var col = ps.colorOverLifetime; col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.22f), new GradientAlphaKey(0.85f, 0.62f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;
            var noise = ps.noise; noise.enabled = true; noise.strength = 0.35f; noise.frequency = 0.25f; noise.scrollSpeed = 0.18f;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = SoftParticle("vapor", Color.white, softness: 2.4f, bubbleStyle: false);
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            ps.Play();
        }

        // ------------------------------------------------------------------ pontes / rotas
        private static GameObject Deck(Transform parent, string name, VmCapsule c, float y, float thickness, Material m)
        {
            var mid = new Vector3((c.A.X + c.B.X) * 0.5f, y, (c.A.Z + c.B.Z) * 0.5f);
            var dir = new Vector3(c.B.X - c.A.X, 0f, c.B.Z - c.A.Z);
            var go = Sculpt(PrimitiveType.Cube, name, parent, mid, new Vector3(c.HalfWidth * 2f, thickness, dir.magnitude + c.HalfWidth), m, true, Quaternion.LookRotation(dir));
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
                        var d = Sculpt(PrimitiveType.Cube, "Bridge_" + r.Id, root, midP, new Vector3(r.Shape.HalfWidth * 2f, 0.7f, dirP.magnitude), Stone, true, Quaternion.LookRotation(dirP));
                        for (int s = -1; s <= 1; s += 2) // parapeitos só sobre a água (sem invadir a ilha central)
                        {
                            var rail = Sculpt(PrimitiveType.Cube, "Rail", d.transform, new Vector3(s * 0.47f, 1.1f, 0.06f), new Vector3(0.06f, 1.6f, 0.84f), Stone, true);
                        }
                        break;
                    case VmRouteKind.PonteDeRaizes:
                        var rb = Deck(root, "RootBridge_" + r.Id, r.Shape, 0.4f, 1.6f, Lit("root_bark", new Color(0.33f, 0.24f, 0.16f), 0.2f));
                        for (int i = 0; i < 5; i++)
                            Sculpt(PrimitiveType.Cylinder, "Root_" + i, root, new Vector3(Mathf.Lerp(r.Shape.A.X, r.Shape.B.X, i / 4f), -1.5f - i % 2, Mathf.Lerp(r.Shape.A.Z, r.Shape.B.Z, i / 4f) + (i - 2) * 1.6f), new Vector3(1.6f, 6f, 1.6f), Lit("root_bark", new Color(0.33f, 0.24f, 0.16f)), false, Quaternion.Euler(70f + i * 9f, 15f * i, 0f));
                        w.PlaceholderLog.Add("ponte_colossal_raizes: procedural");
                        break;
                    case VmRouteKind.PassagemPartida:
                        Deck(root, "BrokenPassage_" + r.Id, r.Shape, 0.3f, 0.8f, Basalt);
                        break;
                    case VmRouteKind.AtalhoLesteDoTemplo:
                    {
                        float maxBankY = 0.25f;
                        for (int s = 0; s <= 12; s++)
                        {
                            float t = s / 12f;
                            float sx = Mathf.Lerp(r.Shape.A.X, r.Shape.B.X, t);
                            float sz = Mathf.Lerp(r.Shape.A.Z, r.Shape.B.Z, t);
                            float gh = GroundHeight(sx, sz);
                            if (gh > AcidSurfaceY) maxBankY = Mathf.Max(maxBankY, gh);
                        }
                        float bridgeTopY = Mathf.Max(maxBankY + 0.16f, 0.72f);
                        const float thick = 0.60f;
                        var ebRoot = new GameObject("EastShortcutBridge_" + r.Id);
                        ebRoot.transform.SetParent(root, false);
                        Deck(ebRoot.transform, "EastBridge_Deck", r.Shape, bridgeTopY - thick * 0.5f, thick, Marble);
                        var dirE = new Vector3(r.Shape.B.X - r.Shape.A.X, 0f, r.Shape.B.Z - r.Shape.A.Z);
                        var fwdE = dirE.normalized;
                        var sideE = Vector3.Cross(Vector3.up, fwdE);
                        float hwE = r.Shape.HalfWidth;
                        // Rampas suaves nas duas cabeceiras (encaixe físico no terreno sem degrau nem corte do morro)
                        BuildSlopedApproachRamp(ebRoot.transform, "EastBridge_RampA",
                            new Vector3(r.Shape.A.X, 0f, r.Shape.A.Z) - fwdE * 3.4f,
                            new Vector3(r.Shape.A.X, 0f, r.Shape.A.Z) + fwdE * 0.6f,
                            bridgeTopY, hwE * 2f, Marble, false);
                        BuildSlopedApproachRamp(ebRoot.transform, "EastBridge_RampB",
                            new Vector3(r.Shape.B.X, 0f, r.Shape.B.Z) + fwdE * 3.4f,
                            new Vector3(r.Shape.B.X, 0f, r.Shape.B.Z) - fwdE * 0.6f,
                            bridgeTopY, hwE * 2f, Marble, false);
                        // Pilares de sustentação ancorados no leito do rio (nunca flutua sobre o ácido)
                        foreach (float t in new[] { 0.36f, 0.50f, 0.64f, 0.78f })
                        {
                            float px = Mathf.Lerp(r.Shape.A.X, r.Shape.B.X, t);
                            float pz = Mathf.Lerp(r.Shape.A.Z, r.Shape.B.Z, t);
                            float baseY = ChannelFloorY - 1.5f;
                            float topSupport = bridgeTopY - thick * 0.45f;
                            float colH = Mathf.Max(0.8f, topSupport - baseY);
                            for (int side = -1; side <= 1; side += 2)
                            {
                                var wp = new Vector3(px, baseY + colH * 0.5f, pz) + sideE * (side * (hwE - 0.55f));
                                Sculpt(PrimitiveType.Cube, "EastBridge_Pier_" + Mathf.RoundToInt(t * 100f) + "_" + (side > 0 ? "R" : "L"), ebRoot.transform, wp, new Vector3(0.85f, colH, 0.85f), Marble, false);
                            }
                        }
                        w.EastBridge = ebRoot.transform;
                        ebRoot.SetActive(false); // "desliza do muro leste" quando o Templo termina
                        break;
                    }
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

        /// <summary>
        /// Cria rampa de pedra suavemente inclinada do terreno em <paramref name="lowWorldXZ"/> até o topo <paramref name="highTopY"/>
        /// em <paramref name="highWorldXZ"/> (com degraus ornamentais opcionais sem colisor para subida 100% lisa).
        /// </summary>
        private static GameObject BuildSlopedApproachRamp(
            Transform parent, string name, Vector3 lowWorldXZ, Vector3 highWorldXZ,
            float highTopY, float width, Material mat, bool decorativeSteps)
        {
            float lowGroundY = GroundHeight(lowWorldXZ.x, lowWorldXZ.z) - 0.08f;
            Vector3 loTop = new Vector3(lowWorldXZ.x, lowGroundY, lowWorldXZ.z);
            Vector3 hiTop = new Vector3(highWorldXZ.x, highTopY, highWorldXZ.z);
            Vector3 span = hiTop - loTop;
            float horiz = new Vector2(span.x, span.z).magnitude;
            float length = Mathf.Max(0.8f, span.magnitude);
            float pitchDeg = -Mathf.Atan2(span.y, Mathf.Max(0.1f, horiz)) * Mathf.Rad2Deg;
            float yawDeg = Mathf.Atan2(span.x, span.z) * Mathf.Rad2Deg;
            const float thick = 0.55f;
            Quaternion rot = Quaternion.Euler(pitchDeg, yawDeg, 0f);
            Vector3 midTop = (loTop + hiTop) * 0.5f;
            Vector3 centerWorld = midTop - (rot * Vector3.up) * (thick * 0.5f);

            var ramp = Sculpt(PrimitiveType.Cube, name, null, centerWorld, new Vector3(width, thick, length), mat, true, rot);
            if (parent != null) ramp.transform.SetParent(parent, true);

            if (decorativeSteps)
            {
                const int steps = 4;
                Vector3 fwdFlat = new Vector3(span.x, 0f, span.z).normalized;
                Quaternion flatRot = Quaternion.LookRotation(fwdFlat, Vector3.up);
                for (int i = 0; i < steps; i++)
                {
                    float t = (i + 0.5f) / steps;
                    Vector3 sp = Vector3.Lerp(loTop, hiTop, t);
                    float stepH = Mathf.Max(0.18f, sp.y - (lowGroundY - 0.25f));
                    var st = Sculpt(PrimitiveType.Cube, name + "_Step_" + i, null,
                        new Vector3(sp.x, sp.y - stepH * 0.5f - 0.02f, sp.z),
                        new Vector3(width * 0.96f, stepH, (horiz / steps) * 1.15f), mat, false, flatRot);
                    if (parent != null) st.transform.SetParent(parent, true);
                }
            }
            return ramp;
        }

        /// <summary>Adiciona colisor sólido ajustado aos limites reais da malha (evita atravessar nave, abrigo, baús e ruínas).</summary>
        private static void AddSnugBoxCollider(GameObject go, float xzScale = 0.78f, float yScale = 0.96f)
        {
            if (go == null || go.GetComponent<Collider>() != null) return;
            if (!TryComputeExactWorldBounds(go, out Bounds wb)) return;
            var bc = go.AddComponent<BoxCollider>();
            Vector3 localCenter = go.transform.InverseTransformPoint(wb.center);
            Vector3 ls = go.transform.lossyScale;
            float sx = Mathf.Max(0.01f, Mathf.Abs(ls.x));
            float sy = Mathf.Max(0.01f, Mathf.Abs(ls.y));
            float sz = Mathf.Max(0.01f, Mathf.Abs(ls.z));
            bc.center = localCenter;
            bc.size = new Vector3(
                Mathf.Max(0.25f, wb.size.x * xzScale) / sx,
                Mathf.Max(0.25f, wb.size.y * yScale) / sy,
                Mathf.Max(0.25f, wb.size.z * xzScale) / sz);
        }

        /// <summary>Adiciona BoxCollider ajustado no espaço local do objeto (preserva a geometria real em pivots rotacionados).</summary>
        private static void AddLocalBoxCollider(GameObject go, float xzScale = 0.85f, float yScale = 0.96f)
        {
            if (go == null || go.GetComponent<Collider>() != null) return;
            Matrix4x4 toLocal = go.transform.worldToLocalMatrix;
            bool has = false;
            Bounds lb = default;
            var filters = go.GetComponentsInChildren<MeshFilter>(true);
            for (int i = 0; i < filters.Length; i++)
            {
                var mf = filters[i];
                if (mf == null || mf.sharedMesh == null) continue;
                var mr = mf.GetComponent<MeshRenderer>();
                if (mr != null && !mr.enabled) continue;
                Bounds mb = mf.sharedMesh.bounds;
                Matrix4x4 m = toLocal * mf.transform.localToWorldMatrix;
                for (int c = 0; c < 8; c++)
                {
                    Vector3 corner = mb.center + Vector3.Scale(mb.extents, new Vector3(
                        (c & 1) == 0 ? -1f : 1f,
                        (c & 2) == 0 ? -1f : 1f,
                        (c & 4) == 0 ? -1f : 1f));
                    Vector3 lp = m.MultiplyPoint3x4(corner);
                    if (!has) { lb = new Bounds(lp, Vector3.zero); has = true; }
                    else lb.Encapsulate(lp);
                }
            }
            if (!has || lb.size.sqrMagnitude <= 1e-6f) return;
            var bc = go.AddComponent<BoxCollider>();
            bc.center = lb.center;
            bc.size = new Vector3(
                Mathf.Max(0.25f, lb.size.x * xzScale),
                Mathf.Max(0.25f, lb.size.y * yScale),
                Mathf.Max(0.25f, lb.size.z * xzScale));
        }

        private static void AddTrunkCollider(GameObject go, float radiusWorld = 0.55f, float heightWorld = 6.5f)
        {
            if (go == null || go.GetComponent<Collider>() != null) return;
            Vector3 ls = go.transform.lossyScale;
            float sXZ = Mathf.Max(0.05f, Mathf.Max(Mathf.Abs(ls.x), Mathf.Abs(ls.z)));
            float sY = Mathf.Max(0.05f, Mathf.Abs(ls.y));
            var cc = go.AddComponent<CapsuleCollider>();
            cc.radius = radiusWorld / sXZ;
            cc.height = heightWorld / sY;
            cc.center = new Vector3(0f, (heightWorld * 0.5f) / sY, 0f);
        }

        private static void ReseatWorldBoundsOnGround(GameObject go, float groundY, float embedDepth = 0.12f)
        {
            if (go == null) return;
            if (!TryComputeExactWorldBounds(go, out Bounds wb)) return;
            go.transform.position += Vector3.up * ((groundY - embedDepth) - wb.min.y);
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
                Sculpt(PrimitiveType.Cube, "Dash", go.transform, p, new Vector3(0.5f, 0.05f, 2.2f), Lit("route_cyan", new Color(0.3f, 0.9f, 1f), 0.5f, 0f, new Color(0.4f, 1.6f, 2f)), false,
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
            var p = Sculpt(fallbackPrim, "PROC_" + slot, parent, parent.InverseTransformPoint(pos) + Vector3.up * fallbackScale.y * (fallbackPrim == PrimitiveType.Cylinder || fallbackPrim == PrimitiveType.Capsule ? 1f : 0.5f), fallbackScale, fallbackMat, true, Quaternion.Euler(0f, yaw, 0f));
            return p;
        }

        private static float Gy(VmVec2 p) => GroundHeight(p.X, p.Z);
        private static Vector3 G(float x, float z, float up = 0f) => new Vector3(x, GroundHeight(x, z) + up, z);

        // ------------------------------------------------------------------ 1 Margem dos Destroços
        private static void BuildMargem(VaelMoraWorld w)
        {
            var root = new GameObject("Zone1_MargemDosDestrocos").transform; root.SetParent(w.SurfaceRoot, false);
            var shipPos = G(VaelMoraLayout.LandingShip.X, VaelMoraLayout.LandingShip.Z);
            // Nave orientada corretamente para frente/NE (+Z do modelo = proa apontando para a clareira de pouso,
            // não mais de costas com yaw=180°!), inclinada levemente pelo impacto e assentada firmemente no solo.
            var ship = SlotOrPrim(w, "nave_exploracao_pousada", root, shipPos, 6.8f, PrimitiveType.Capsule, new Vector3(10f, 6f, 10f), Lit("ship", new Color(0.85f, 0.85f, 0.9f), 0.7f, 0.6f), 16f);
            // Ponto de embarque livre para retorno à Nave-Mãe diretamente no modelo 3D da nave (INTERACTABLE_VISUAL_GUARD)
            if (ship != null)
            {
                ship.transform.rotation = Quaternion.Euler(-5.5f, 16f, 4.5f);
                ReseatWorldBoundsOnGround(ship, shipPos.y, embedDepth: 0.55f);
                AddSnugBoxCollider(ship, 0.72f);
                Interact(ship, "landing_ship_return", VmInteractKind.BoardLandingShip, 9.5f);

                // Marca de impacto / vala escurecida atrás e sob o casco da nave
                var scarMat = Lit("crash_scar", new Color(0.14f, 0.13f, 0.11f), 0.12f, 0.05f);
                Sculpt(PrimitiveType.Cylinder, "ShipCrashCrater", root, G(VaelMoraLayout.LandingShip.X - 1.2f, VaelMoraLayout.LandingShip.Z - 3.6f, 0.04f),
                    new Vector3(11.5f, 0.08f, 16.0f), scarMat, false, Quaternion.Euler(0f, 16f, 0f));

                // Beacon holográfico da rampa de embarque à frente-direita da nave
                var beaconPos = G(VaelMoraLayout.LandingShip.X + 4.4f, VaelMoraLayout.LandingShip.Z + 5.6f, 0.08f);
                var pad = Sculpt(PrimitiveType.Cylinder, "ShipBoardingBeacon", root, beaconPos, new Vector3(3.2f, 0.06f, 3.2f), Fresnel("ship_return_beacon", new Color(0.25f, 0.88f, 1f), 0.55f), false);
                var bLight = new GameObject("ShipBoardingLight").AddComponent<Light>();
                bLight.transform.SetParent(pad.transform, false);
                bLight.transform.localPosition = new Vector3(0f, 2.2f, 0f);
                bLight.type = LightType.Point; bLight.range = 12f; bLight.intensity = 2.0f; bLight.color = new Color(0.35f, 0.90f, 1f);
            }
            var sc = SlotOrPrim(w, "scanner_outpost", root, G(VaelMoraLayout.ScannerOutpost.X, VaelMoraLayout.ScannerOutpost.Z), 2.2f, PrimitiveType.Cylinder, new Vector3(3f, 0.6f, 3f), Stone);
            var mast = Sculpt(PrimitiveType.Cylinder, "Scanner_Mast", root, G(VaelMoraLayout.ScannerOutpost.X, VaelMoraLayout.ScannerOutpost.Z, 4f), new Vector3(0.35f, 4f, 0.35f), Lit("scan_mast", new Color(0.8f, 0.82f, 0.86f), 0.7f, 0.8f), true);
            var holo = Sculpt(PrimitiveType.Sphere, "Scanner_Holo", mast.transform, new Vector3(0f, 1.15f, 0f), new Vector3(4f, 0.4f, 4f), Fresnel("scan", new Color(0.25f, 0.9f, 1f), 0.5f), false);
            Interact(mast, "scanner_outpost", VmInteractKind.Scanner, 4.5f);
            var rest = SlotOrPrim(w, "ponto_descanso", root, G(VaelMoraLayout.RestPoint.X, VaelMoraLayout.RestPoint.Z), 3.2f, PrimitiveType.Cube, new Vector3(4f, 2.5f, 4f), Stone);
            AddSnugBoxCollider(rest, 0.74f);
            Interact(Anchor(root, "Rest_Interact", G(VaelMoraLayout.RestPoint.X, VaelMoraLayout.RestPoint.Z, 1f)), "rest_margem", VmInteractKind.Rest, 4f);
            var sOff = VaelMoraLayout.LandingShip;
            var crystalSpots = new[]
            {
                new VmVec2(sOff.X - 40f, sOff.Z + 54f), new VmVec2(sOff.X + 42f, sOff.Z + 62f), new VmVec2(sOff.X + 68f, sOff.Z + 30f),
                new VmVec2(sOff.X - 64f, sOff.Z + 18f), new VmVec2(sOff.X - 14f, sOff.Z + 78f), new VmVec2(sOff.X + 20f, sOff.Z + 86f)
            };
            for (int i = 0; i < crystalSpots.Length; i++)
            {
                var c = SlotOrPrim(w, "cristal_ciano_nodulo", root, G(crystalSpots[i].X, crystalSpots[i].Z), 1.4f, PrimitiveType.Capsule, new Vector3(0.6f, 0.8f, 0.6f), Crystal("ciano", new Color(0.05f, 0.25f, 0.35f), new Color(0.3f, 1.4f, 2f)), i * 47f);
                OverrideMaterials(c, Crystal("ciano", new Color(0.05f, 0.25f, 0.35f), new Color(0.3f, 1.4f, 2f)));
                Interact(c, "cyan_" + i, VmInteractKind.CyanCrystal, 2.4f, i);
            }

            // Cenário AAA da Margem dos Destroços: formações rochosas, muralhas antigas em ruínas,
            // estruturas de posto avançado, placas de fuselagem e pilones de sinalização ao redor da chegada.
            BuildMargemCrashSiteArchitecture(w, root);
            // Mobs iniciais ao redor dos destroços (fora da zona segura imediata da nave/spawn)
            AddMargemOutskirtsMobs(root);
            // Vegetação, árvores frondosas, pedras de basalto e flora bioluminescente na Margem dos Destroços
            BuildMargemNaturalProps(root);
        }

        private static void BuildMargemCrashSiteArchitecture(VaelMoraWorld w, Transform root)
        {
            var scenRoot = new GameObject("Margem_CrashSiteScenario").transform;
            scenRoot.SetParent(root, false);

            var basaltMat = LitPbr("margem_basalt", "Textures/VaelMoraMap/T_Map_Layer_stone", new Color(0.36f, 0.38f, 0.36f), new Vector2(2f, 2f), 0.18f, 0.08f);
            var ruinWallMat = LitPbr("margem_ruin_wall", "Textures/VaelMoraMap/T_Map_Layer_stone", new Color(0.46f, 0.45f, 0.40f), new Vector2(2.4f, 1.4f), 0.24f, 0.12f);
            var hullMat = LitPbr("wreck_hull", "Textures/PBR/mat_titanium_hull", new Color(0.55f, 0.58f, 0.62f), new Vector2(1.5f, 1.5f), 0.45f, 0.72f);
            var beaconMat = Crystal("margem_beacon", new Color(0.08f, 0.32f, 0.42f), new Color(0.35f, 1.45f, 1.95f));
            float shipDx = VaelMoraLayout.LandingShip.X - 250f;
            float shipDz = VaelMoraLayout.LandingShip.Z - 34f;
            float spawnDx = VaelMoraLayout.PlayerSpawn.X - 250f;
            float spawnDz = VaelMoraLayout.PlayerSpawn.Z - 58f;

            // 1) Afloramentos rochosos e grandes pedras emoldurando a clareira de chegada (esquerda, direita e fundo da nave)
            var rockClusters = new (float x, float z, float sx, float sy, float sz, float yaw)[]
            {
                (226f + shipDx, 44f + shipDz, 4.8f, 2.8f, 3.9f, 22f),
                (222f + shipDx, 48f + shipDz, 3.1f, 1.9f, 2.8f, 68f),
                (232f + shipDx, 32f + shipDz, 5.4f, 3.2f, 4.2f, 114f),
                (274f + shipDx, 42f + shipDz, 5.2f, 3.1f, 4.0f, 35f),
                (279f + shipDx, 48f + shipDz, 3.4f, 2.0f, 2.9f, 145f),
                (268f + shipDx, 28f + shipDz, 5.6f, 3.4f, 4.4f, 82f),
                (218f + spawnDx, 70f + spawnDz, 5.8f, 3.6f, 4.6f, 18f),
                (213f + spawnDx, 76f + spawnDz, 3.6f, 2.1f, 3.2f, 110f),
                (284f + spawnDx, 72f + spawnDz, 5.6f, 3.4f, 4.2f, 152f),
                (290f + spawnDx, 78f + spawnDz, 3.8f, 2.2f, 3.4f, 42f),
                (228f + spawnDx, 96f + spawnDz, 4.4f, 2.6f, 3.8f, 76f),
                (276f + spawnDx, 98f + spawnDz, 4.6f, 2.8f, 3.6f, 128f),
                (204f + spawnDx, 60f + spawnDz, 6.4f, 4.1f, 5.0f, 55f),
                (298f + spawnDx, 62f + spawnDz, 6.2f, 3.9f, 4.8f, 165f),
            };
            for (int i = 0; i < rockClusters.Length; i++)
            {
                var r = rockClusters[i];
                var rock = Sculpt(PrimitiveType.Sphere, "MargemRock_" + i, scenRoot,
                    G(r.x, r.z, r.sy * 0.28f), new Vector3(r.sx, r.sy, r.sz), basaltMat, true,
                    Quaternion.Euler(6f * (i % 3), r.yaw, -5f + 4f * (i % 2)));
                // Pedra secundária encostada na base para silhueta natural escalonada
                Sculpt(PrimitiveType.Sphere, "MargemRockSub_" + i, scenRoot,
                    G(r.x + Mathf.Cos(r.yaw * Mathf.Deg2Rad) * (r.sx * 0.48f), r.z + Mathf.Sin(r.yaw * Mathf.Deg2Rad) * (r.sz * 0.48f), r.sy * 0.16f),
                    new Vector3(r.sx * 0.56f, r.sy * 0.52f, r.sz * 0.60f), basaltMat, true,
                    Quaternion.Euler(10f, r.yaw + 42f, 8f));
                if (rock != null) AddSnugBoxCollider(rock, 0.80f);
            }

            // 2) Muralhas quebradas e pilares antigos de ANU formando um corredor monumental de entrada (longe da linha dourada central!)
            var walls = new (float x, float z, float wLen, float hWall, float thick, float yaw)[]
            {
                (234f + spawnDx, 74f + spawnDz, 8.5f, 3.6f, 1.3f, 78f),
                (266f + spawnDx, 74f + spawnDz, 8.5f, 3.4f, 1.3f, -78f),
                (224f + spawnDx, 88f + spawnDz, 9.2f, 4.2f, 1.4f, 58f),
                (278f + spawnDx, 88f + spawnDz, 9.0f, 4.0f, 1.4f, -58f),
                (237f + spawnDx, 118f + spawnDz, 7.6f, 3.8f, 1.3f, 86f),
                (263f + spawnDx, 118f + spawnDz, 7.6f, 3.8f, 1.3f, -86f),
                (212f + shipDx, 46f + shipDz, 10.5f, 4.6f, 1.6f, 32f),
                (288f + shipDx, 46f + shipDz, 10.5f, 4.4f, 1.6f, -32f),
            };
            for (int i = 0; i < walls.Length; i++)
            {
                var wl = walls[i];
                var wallGo = Sculpt(PrimitiveType.Cube, "MargemRuinWall_" + i, scenRoot,
                    G(wl.x, wl.z, wl.hWall * 0.42f), new Vector3(wl.wLen, wl.hWall, wl.thick), ruinWallMat, true,
                    Quaternion.Euler(0f, wl.yaw, (i % 2 == 0 ? 1.8f : -1.8f)));
                // Bloco superior quebrado + pilar de canto para silhueta arquitetônica real
                Sculpt(PrimitiveType.Cube, "MargemRuinCap_" + i, scenRoot,
                    G(wl.x, wl.z, wl.hWall * 0.88f), new Vector3(wl.wLen * 0.48f, wl.hWall * 0.34f, wl.thick * 1.15f), ruinWallMat, false,
                    Quaternion.Euler(0f, wl.yaw + 3f, 0f));
                if (wallGo != null) AddSnugBoxCollider(wallGo, 0.92f);
            }

            // 3) Pilares quebrados com arte real de Vael-Mora emoldurando a avenida da nave até a ponte sul
            var pillarSpots = new (float x, float z, float h, float yaw)[]
            {
                (238f + spawnDx, 62f + spawnDz, 5.4f, 18f), (262f + spawnDx, 62f + spawnDz, 5.8f, 198f),
                (236f + spawnDx, 92f + spawnDz, 6.2f, 42f), (264f + spawnDx, 92f + spawnDz, 5.6f, 222f),
                (238f + spawnDx, 134f + spawnDz, 6.5f, 12f), (262f + spawnDx, 134f + spawnDz, 6.0f, 192f),
            };
            for (int i = 0; i < pillarSpots.Length; i++)
            {
                var ps = pillarSpots[i];
                var pil = SlotOrPrim(w, "pilar_anu_quebrado", scenRoot, G(ps.x, ps.z, -0.1f), ps.h,
                    PrimitiveType.Cylinder, new Vector3(1.5f, ps.h * 0.5f, 1.5f), ruinWallMat, ps.yaw);
                if (pil != null) AddSnugBoxCollider(pil, 0.72f);
            }

            // 4) Estruturas de sinalização e destroços metálicos da nave (caixas de carga, placas inclinadas e balizas ciano)
            var wreckSpots = new (float x, float z, float sx, float sy, float sz, float yaw, bool hasBeacon)[]
            {
                (234f + shipDx, 48f + shipDz, 3.4f, 1.3f, 2.2f, 28f, true),
                (266f + shipDx, 46f + shipDz, 3.8f, 1.4f, 2.4f, -34f, true),
                (228f + shipDx, 60f + shipDz, 2.6f, 1.1f, 3.8f, 64f, false),
                (272f + shipDx, 62f + shipDz, 2.8f, 1.2f, 3.6f, -52f, false),
                (218f + shipDx, 36f + shipDz, 4.2f, 1.5f, 2.6f, 15f, false),
                (282f + shipDx, 38f + shipDz, 4.0f, 1.4f, 2.8f, 148f, false),
                (242f + shipDx, 22f + shipDz, 3.2f, 1.2f, 4.4f, 82f, false),
                (258f + shipDx, 22f + shipDz, 3.4f, 1.1f, 4.0f, -74f, false),
            };
            for (int i = 0; i < wreckSpots.Length; i++)
            {
                var ws = wreckSpots[i];
                var hull = Sculpt(PrimitiveType.Cube, "WreckPlate_" + i, scenRoot,
                    G(ws.x, ws.z, ws.sy * 0.42f), new Vector3(ws.sx, ws.sy, ws.sz), hullMat, true,
                    Quaternion.Euler(6f + (i % 3) * 3f, ws.yaw, -8f + (i % 2) * 14f));
                if (hull != null) AddSnugBoxCollider(hull, 0.85f);
                if (ws.hasBeacon)
                {
                    Sculpt(PrimitiveType.Cylinder, "EmergencyPylon_" + i, scenRoot,
                        G(ws.x + 1.8f, ws.z + 1.2f, 1.1f), new Vector3(0.22f, 1.1f, 0.22f), hullMat, false);
                    Sculpt(PrimitiveType.Sphere, "EmergencyOrb_" + i, scenRoot,
                        G(ws.x + 1.8f, ws.z + 1.2f, 2.35f), new Vector3(0.42f, 0.42f, 0.42f), beaconMat, false);
                }
            }
        }

        private static void AddMargemOutskirtsMobs(Transform parent)
        {
            foreach (var p in VaelMoraMobPlacement.MargemEarlyOutskirts)
            {
                AddMob(parent, p.Kind, G(p.Pos.X, p.Pos.Z), p.Id, VmMobSpawnKind.Surface, p.DepthLevelBonus);
                var s = parent.Find("MobSpawn_" + p.Id)?.GetComponent<VaelMoraMobSpawn>();
                if (s != null && p.Patrol != null && p.Patrol.Length > 0)
                {
                    s.Patrol = new Vector3[p.Patrol.Length];
                    for (int k = 0; k < p.Patrol.Length; k++)
                        s.Patrol[k] = G(p.Patrol[k].X, p.Patrol[k].Z);
                }
            }
        }

        private static void BuildMargemNaturalProps(Transform root)
        {
            const string boulder1Path = "Models/EnvironmentKit/Phase2/vm_rock_07";
            const string boulder2Path = "Models/EnvironmentKit/Phase2/vm_rock_09";
            const string lush1Path    = "Models/EnvironmentKit/Phase2/vm_banyan_tree";
            const string lush2Path    = "Models/EnvironmentKit/Phase2/vm_jacaranda_tree";
            const string deadPath     = "Models/EnvironmentKit/Phase2/vm_tree_willow_glass";
            const string flw1Path     = "Models/EnvironmentKit/Phase2/vm_flower_bio";
            const string flw2Path     = "Models/EnvironmentKit/Phase2/vm_flower_glass_lily";
            const string mush1Path    = "Models/EnvironmentKit/Phase2/vm_fern_clump";
            const string mush2Path    = "Models/EnvironmentKit/Phase2/vm_lupine_bush";

            var boulder1Pf = Resources.Load<GameObject>(boulder1Path);
            var boulder2Pf = Resources.Load<GameObject>(boulder2Path);
            var lush1Pf    = Resources.Load<GameObject>(lush1Path);
            var lush2Pf    = Resources.Load<GameObject>(lush2Path);
            var deadPf     = Resources.Load<GameObject>(deadPath);
            var flw1Pf     = Resources.Load<GameObject>(flw1Path);
            var flw2Pf     = Resources.Load<GameObject>(flw2Path);
            var mush1Pf    = Resources.Load<GameObject>(mush1Path);
            var mush2Pf    = Resources.Load<GameObject>(mush2Path);

            var propsRoot = new GameObject("Margem_FloraAndRocks").transform;
            propsRoot.SetParent(root, false);
            var rng = new System.Random(4242);
            var margemCenter = new VmVec2(VaelMoraLayout.PlayerSpawn.X, VaelMoraLayout.PlayerSpawn.Z + 42f);

            bool SafeSpot(VmVec2 p, float pathMin)
            {
                if (VmVec2.Distance(p, margemCenter) > 88f) return false;
                if (VaelMoraLayout.IsAcidWater(p) || VaelMoraLayout.IsChasm(p) || VaelMoraLayout.IsOnBridge(p, true)) return false;
                if (VaelMoraMapPlan.DistanceToGoldenPaths(p) < pathMin) return false;
                if (VmVec2.Distance(p, VaelMoraLayout.PlayerSpawn) < 9.5f) return false;
                if (VmVec2.Distance(p, VaelMoraLayout.LandingShip) < 15f) return false;
                if (VmVec2.Distance(p, VaelMoraLayout.RestPoint) < 7f) return false;
                if (VmVec2.Distance(p, VaelMoraLayout.ScannerOutpost) < 7f) return false;
                if (VmVec2.Distance(p, VaelMoraLayout.AureliaEncounterSpot) < 9f) return false;
                return true;
            }

            void SpawnProp(GameObject prefab, string resourcePath, string name, VmVec2 p, float targetH, float yaw, bool addCollider, bool isTrunk = false)
            {
                if (prefab == null) return;
                var go = Object.Instantiate(prefab, propsRoot, false);
                PlanetDiscover.Presentation.Environment.PlanetaryDriveKitDresserBase.EnsureEnvironmentKitMaterialsHaveTextures(go, resourcePath);
                go.name = name;
                go.transform.SetPositionAndRotation(G(p.X, p.Z, -0.08f), Quaternion.Euler(0f, yaw, 0f));
                VaelMoraVisuals.FitHeight(go, targetH);
                if (addCollider)
                {
                    if (isTrunk) AddTrunkCollider(go, 0.55f, 5.5f);
                    else AddSnugBoxCollider(go, 0.78f);
                }
            }

            // 1) 18 Árvores frondosas / antigas quebrando o horizonte da praça inicial
            int trees = 0;
            for (int tries = 0; tries < 280 && trees < 18; tries++)
            {
                var p = new VmVec2((margemCenter.X - 76f) + (float)rng.NextDouble() * 152f, (margemCenter.Z - 60f) + (float)rng.NextDouble() * 140f);
                if (!SafeSpot(p, 5.8f)) continue;
                GameObject pf;
                string pfPath;
                if (trees % 3 == 0) { pf = lush1Pf; pfPath = lush1Path; }
                else if (trees % 3 == 1) { pf = lush2Pf; pfPath = lush2Path; }
                else { pf = deadPf; pfPath = deadPath; }
                if (pf == null) continue;
                float h = 6.2f + (float)rng.NextDouble() * 4.2f;
                SpawnProp(pf, pfPath, "Margem_Tree_" + trees, p, h, (float)rng.NextDouble() * 360f, true, isTrunk: true);
                trees++;
            }

            // 2) 26 Pedras/rochas de basalto formando relevo e cobertura natural
            int rocks = 0;
            for (int tries = 0; tries < 320 && rocks < 26; tries++)
            {
                var p = new VmVec2((margemCenter.X - 78f) + (float)rng.NextDouble() * 156f, (margemCenter.Z - 62f) + (float)rng.NextDouble() * 144f);
                if (!SafeSpot(p, 5.0f)) continue;
                bool useAlt = (rocks % 2 == 1) && boulder2Pf != null;
                GameObject pf = useAlt ? boulder2Pf : boulder1Pf;
                string pfPath = useAlt ? boulder2Path : boulder1Path;
                if (pf == null) continue;
                float h = 1.15f + (float)rng.NextDouble() * 2.1f;
                SpawnProp(pf, pfPath, "Margem_Boulder_" + rocks, p, h, (float)rng.NextDouble() * 360f, true);
                rocks++;
            }

            // 3) 48 Flores alienígenas e cogumelos bioluminescentes (decorativos, sem colisor para não prender passos)
            int flora = 0;
            for (int tries = 0; tries < 420 && flora < 48; tries++)
            {
                var p = new VmVec2((margemCenter.X - 78f) + (float)rng.NextDouble() * 156f, (margemCenter.Z - 62f) + (float)rng.NextDouble() * 144f);
                if (!SafeSpot(p, 3.6f)) continue;
                GameObject pf;
                string pfPath;
                switch (flora % 4)
                {
                    case 0: pf = flw1Pf; pfPath = flw1Path; break;
                    case 1: pf = flw2Pf; pfPath = flw2Path; break;
                    case 2: pf = mush1Pf; pfPath = mush1Path; break;
                    default: pf = mush2Pf; pfPath = mush2Path; break;
                }
                if (pf == null) continue;
                float h = 0.65f + (float)rng.NextDouble() * 0.85f;
                SpawnProp(pf, pfPath, "Margem_Flora_" + flora, p, h, (float)rng.NextDouble() * 360f, false);
                flora++;
            }
        }

        // ------------------------------------------------------------------ 2 Bosque de Vidro
        private static void BuildBosque(VaelMoraWorld w)
        {
            VaelMoraMobObstacles.ClearRuntimeObstacles();
            var root = new GameObject("Zone2_BosqueDeVidro").transform; root.SetParent(w.SurfaceRoot, false);
            var rng = new System.Random(2026);
            var glassA = Crystal("glassA", new Color(0.55f, 0.85f, 0.85f), new Color(0.4f, 1.2f, 1.1f));
            var glassB = Crystal("glassB", new Color(0.65f, 0.75f, 0.95f), new Color(0.6f, 0.9f, 1.6f));
            var z2 = VaelMoraLayout.GetZone(VaelMoraZone.BosqueDeVidro);
            var rootTrail = VaelMoraLayout.GetRoute("flanco_raizes_bosque");
            for (int i = 0; i < 34; i++)
            {
                double a = rng.NextDouble() * Mathf.PI * 2, r = Mathf.Sqrt((float)rng.NextDouble()) * z2.Radius;
                float x = z2.Center.X + (float)(System.Math.Cos(a) * r), z = z2.Center.Z + (float)(System.Math.Sin(a) * r);
                var p = new VmVec2(x, z);
                bool varA = i % 2 == 0;
                float hTree = 9f + (float)rng.NextDouble() * 7f;
                float yawTree = (float)rng.NextDouble() * 360f;
                // Mantém o fluxo de rng determinístico e impede árvores sobre rios, pontes, trilha de raízes, corredor ou linha dourada
                if (VaelMoraLayout.IsAcidWater(p) || VaelMoraLayout.IsChasm(p) || VaelMoraLayout.IsOnBridge(p, true)) continue;
                if (rootTrail != null && rootTrail.Shape.DistanceTo(p) < rootTrail.Shape.HalfWidth + 5.5f) continue;
                if (Mathf.Abs(p.Z - VaelMoraLayout.Center.Z) < 6.5f && p.X > VaelMoraLayout.ClearingChasm.A.X + 12f && p.X < VaelMoraLayout.Center.X - 80f) continue;
                if (VaelMoraMapPlan.DistanceToGoldenPaths(p) < VaelMoraMapPlan.PathClearance) continue;
                var t = SlotOrPrim(w, varA ? "arvore_vidro_a" : "arvore_vidro_b", root, G(x, z, -0.14f), hTree, PrimitiveType.Capsule, new Vector3(1.2f, 6f, 1.2f), varA ? glassA : glassB, yawTree);
                if (t != null && t.name.StartsWith("PROC_"))
                    OverrideMaterials(t, varA ? glassA : glassB);
                float rootColR = Mathf.Clamp(hTree * 0.115f, 1.15f, 1.85f);
                AddTrunkCollider(t, rootColR, 7.0f);
                VaelMoraMobObstacles.RegisterRuntimeObstacle(x, z, rootColR + 0.55f);
            }
            var drone = SlotOrPrim(w, "drone_engolido_pelo_vidro", root, G(VaelMoraLayout.GlassForestSwallowedDrone.X, VaelMoraLayout.GlassForestSwallowedDrone.Z, 2.5f), 2.2f, PrimitiveType.Sphere, new Vector3(2f, 1f, 2f), Lit("drone", new Color(0.3f, 0.3f, 0.35f), 0.5f, 0.8f), 30f);
            if (drone != null) drone.transform.rotation = Quaternion.Euler(0f, 30f, 38f);
            var trunk = Sculpt(PrimitiveType.Cylinder, "Glass_Tree_Through_Drone", root, G(VaelMoraLayout.GlassForestSwallowedDrone.X, VaelMoraLayout.GlassForestSwallowedDrone.Z, 6f), new Vector3(1.1f, 6f, 1.1f), glassA, true);
            VaelMoraMobObstacles.RegisterRuntimeObstacle(VaelMoraLayout.GlassForestSwallowedDrone.X, VaelMoraLayout.GlassForestSwallowedDrone.Z, 1.9f);
            float bx = z2.Center.X - 158f;
            float bz = z2.Center.Z - 252f;
            var trunkC = SlotOrPrim(w, "tronco_rachado", root, G(132f + bx, 290f + bz), 4f, PrimitiveType.Cylinder, new Vector3(2f, 2f, 2f), Lit("bark", new Color(0.3f, 0.25f, 0.2f)), 70f);
            AddSnugBoxCollider(trunkC, 0.78f);
            VaelMoraMobObstacles.RegisterRuntimeObstacle(132f + bx, 290f + bz, 2.4f);
            var chest = SlotOrPrim(w, "bau_reliquia", root, G(135.4f + bx, 291.2f + bz), 1.1f, PrimitiveType.Cube, new Vector3(1.2f, 0.8f, 0.8f), Gold(false), 160f);
            AddSnugBoxCollider(chest, 0.80f);
            Interact(chest, "vm_chest_bosque_tronco", VmInteractKind.Chest, 2.6f);
            AddMob(root, VaelMoraMobKind.DroneOrdemCrepuscular, G(168f + bx, 236f + bz, 3f), "drone_bosque_1");
            AddMob(root, VaelMoraMobKind.DroneOrdemCrepuscular, G(146f + bx, 270f + bz, 3f), "drone_bosque_2");
            AddMob(root, VaelMoraMobKind.BrotoDeVidro, G(150f + bx, 224f + bz, 3.4f), "broto_1");
            AddMob(root, VaelMoraMobKind.BrotoDeVidro, G(156f + bx, 230f + bz, 3.4f), "broto_2");
            AddMob(root, VaelMoraMobKind.BrotoDeVidro, G(162f + bx, 238f + bz, 3.4f), "broto_3");
            AddMob(root, VaelMoraMobKind.TroncoEscudo, G(176f + bx, 262f + bz), "tronco_1");
            AddMob(root, VaelMoraMobKind.FlorEsporoTecelaDeRaiz, G(186f + bx, 270f + bz), "flor_1");
            AddPlacedMobs(root, VaelMoraZone.BosqueDeVidro);
        }

        /// <summary>Mobs comuns da fase 3 (modelos do Mayke) pela tabela <see cref="VaelMoraMobPlacement.Surface"/>.</summary>
        private static void AddPlacedMobs(Transform parent, VaelMoraZone zone)
        {
            foreach (var p in VaelMoraMobPlacement.Surface)
            {
                if (p.Zone != zone) continue;
                AddMob(parent, p.Kind, G(p.Pos.X, p.Pos.Z), p.Id, VmMobSpawnKind.Surface, p.DepthLevelBonus);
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
                s.DepthLevelBonus = p.DepthLevelBonus;
                if (p.Patrol != null && p.Patrol.Length > 0)
                {
                    s.Patrol = new Vector3[p.Patrol.Length];
                    for (int k = 0; k < p.Patrol.Length; k++)
                        s.Patrol[k] = G(p.Patrol[k].X, p.Patrol[k].Z);
                }
            }

            // 36 Aracnídeos (22 Aracnídeos Ósseos + 14 Matriarcas Abissais) espalhados por toda a Grande Caverna da Serpente
            var cavRoot = new GameObject("16_SerpentCavern_Arachnid_Mobs").transform;
            cavRoot.SetParent(w.SurfaceRoot, false);
            var cavernMobs = VaelMoraMobPlacement.SerpentCavern;
            for (int i = 0; i < cavernMobs.Length; i++)
            {
                var p = cavernMobs[i];
                var go = Anchor(cavRoot, "MobSpawn_" + p.Id, G(p.Pos.X, p.Pos.Z, 0.04f));
                var s = go.AddComponent<VaelMoraMobSpawn>();
                s.Kind = p.Kind;
                s.Id = p.Id;
                s.Where = VmMobSpawnKind.SerpentCavern;
                s.DepthLevelBonus = p.DepthLevelBonus;
                if (p.Patrol != null && p.Patrol.Length > 0)
                {
                    s.Patrol = new Vector3[p.Patrol.Length];
                    for (int k = 0; k < p.Patrol.Length; k++)
                        s.Patrol[k] = G(p.Patrol[k].X, p.Patrol[k].Z, 0.04f);
                }
            }
        }

        private static void AddMob(Transform parent, VaelMoraMobKind k, Vector3 pos, string id, VmMobSpawnKind where = VmMobSpawnKind.Surface, int? explicitDepthBonus = null)
        {
            var go = Anchor(parent, "MobSpawn_" + id, pos);
            var s = go.AddComponent<VaelMoraMobSpawn>();
            s.Kind = k;
            s.Id = id;
            s.Where = where;
            if (explicitDepthBonus.HasValue)
            {
                s.DepthLevelBonus = explicitDepthBonus.Value;
            }
            else if (where == VmMobSpawnKind.SerpentCavern)
            {
                s.DepthLevelBonus = PlanetDiscover.Core.Combat.MapDepthLevelRules.ComputeVaelMoraSerpentCavernDepthBonusFromWorld(pos.x, pos.z);
            }
            else if (where == VmMobSpawnKind.Abyss)
            {
                Vector3 lp = pos - LabyrinthOriginWorld;
                s.DepthLevelBonus = PlanetDiscover.Core.Combat.MapDepthLevelRules.ComputeVaelMoraAbyssDepthBonusFromLocalPos(lp.x, lp.y);
            }
            else
            {
                s.DepthLevelBonus = PlanetDiscover.Core.Combat.MapDepthLevelRules.ComputeVaelMoraSurfaceDepthBonus(pos.x, pos.z);
            }
        }

        // ------------------------------------------------------------------ 3 Ruínas Afundadas
        private static void BuildRuinas(VaelMoraWorld w)
        {
            var root = new GameObject("Zone3_RuinasAfundadas").transform; root.SetParent(w.SurfaceRoot, false);
            float rx = VaelMoraLayout.RuinsPrismPedestal.X - 352f;
            float rz = VaelMoraLayout.RuinsPrismPedestal.Z - 236f;
            var spots = new[]
            {
                new VmVec2(330f + rx, 230f + rz), new VmVec2(340f + rx, 276f + rz), new VmVec2(366f + rx, 236f + rz),
                new VmVec2(378f + rx, 258f + rz), new VmVec2(326f + rx, 262f + rz), new VmVec2(356f + rx, 290f + rz), new VmVec2(388f + rx, 228f + rz)
            };
            for (int i = 0; i < spots.Length; i++)
            {
                float gx = spots[i].X, gz = spots[i].Z;
                var pil = SlotOrPrim(w, "pilar_anu_quebrado", root, G(gx, gz), 6f + (i % 3) * 2.5f, PrimitiveType.Cylinder, new Vector3(2f, 4f, 2f), Stone, i * 33f);
                if (i % 2 == 1 && pil != null)
                {
                    pil.transform.rotation = Quaternion.Euler(0f, i * 33f, 78f); // pilares tombados assentados no chão real
                    ReseatWorldBoundsOnGround(pil, GroundHeight(gx, gz), 0.18f);
                }
                AddSnugBoxCollider(pil, 0.78f);
            }
            for (int i = 0; i < 6; i++)
            {
                var blk = SlotOrPrim(w, "bloco_caido_cobertura", root, G(336f + rx + i * 7f, 246f + rz + (i % 2) * 14f, -0.10f), 2.2f, PrimitiveType.Cube, new Vector3(3f, 2f, 2f), Stone, i * 21f);
                AddSnugBoxCollider(blk, 0.80f);
            }
            var ped = SlotOrPrim(w, "pedestal_prisma_secundario", root, G(VaelMoraLayout.RuinsPrismPedestal.X, VaelMoraLayout.RuinsPrismPedestal.Z), 1.6f, PrimitiveType.Cylinder, new Vector3(1.4f, 0.8f, 1.4f), Stone);
            AddSnugBoxCollider(ped, 0.78f);
            for (int i = 0; i < 3; i++)
            {
                float px = VaelMoraLayout.RuinsPrismPedestal.X - 3f + i * 3f;
                float pz = VaelMoraLayout.RuinsPrismPedestal.Z + 4f;
                // Pedestal de pedra assentado no solo sob cada prisma (antes os prismas flutuavam 60 cm no ar!)
                Sculpt(PrimitiveType.Cube, "PrismBase_" + i, root, G(px, pz, 0.30f), new Vector3(0.95f, 0.72f, 0.95f), Stone, true);
                var pr = Sculpt(PrimitiveType.Cube, "Prism_" + i, root, G(px, pz, 1.44f), new Vector3(0.7f, 1.6f, 0.2f), Crystal("prism", new Color(0.8f, 0.8f, 0.6f), new Color(1.6f, 1.4f, 0.6f)), true);
                w.RuinsPrisms.Add(pr.transform);
                Interact(pr, "ruins_prism_" + i, VmInteractKind.PrismRotate, 2.2f, i);
            }
            var relic = SlotOrPrim(w, "bau_reliquia", root, G(VaelMoraLayout.RuinsPrismPedestal.X + 2.0f, VaelMoraLayout.RuinsPrismPedestal.Z + 10f), 1.1f, PrimitiveType.Cube, new Vector3(1.2f, 0.8f, 0.8f), Gold(false), 180f);
            AddSnugBoxCollider(relic, 0.80f);
            Interact(relic, "vm_chest_ruinas_prisma", VmInteractKind.Chest, 2.6f);
            var insc = new[] { new VmVec2(334f + rx, 240f + rz), new VmVec2(372f + rx, 280f + rz), new VmVec2(394f + rx, 246f + rz) };
            for (int i = 0; i < 3; i++)
            {
                var t = SlotOrPrim(w, "inscricao_ruinas", root, G(insc[i].X, insc[i].Z), 1.4f, PrimitiveType.Cube, new Vector3(2f, 1.4f, 0.4f), Stone, i * 60f);
                AddSnugBoxCollider(t, 0.78f);
                Interact(t, SerpentTribunal.RuinsInscriptionIds[i], VmInteractKind.Inscription, 2.8f, i);
            }
            AddMob(root, VaelMoraMobKind.SentinelaEliteDeAnu, G(VaelMoraLayout.RuinsEliteSpot.X, VaelMoraLayout.RuinsEliteSpot.Z), "elite_ruinas");
            AddPlacedMobs(root, VaelMoraZone.RuinasAfundadas);
            // pegadas militares (narrativa ambiental do banter do Valerius)
            for (int i = 0; i < 10; i++)
                Sculpt(PrimitiveType.Cube, "BootPrint_" + i, root, G(344f + rx + i * 1.3f, 252f + rz + (i % 2) * 0.5f, 0.03f), new Vector3(0.3f, 0.02f, 0.5f), Lit("print", new Color(0.2f, 0.18f, 0.16f)), false);

            BuildRuinsHouseCheckpoint(w, root);
        }

        /// <summary>Altura exata do piso interno de pedra da casa hexagonal vm_temple_arch em escala 1,15 (0,419 m × 1,15).</summary>
        public const float RuinsHouseFloorOffsetY = 0.48f;
        public const string RuinsHouseCheckpointId = "Socket_Checkpoint_VaelMora_Ruinas";

        private static void BuildRuinsHouseCheckpoint(VaelMoraWorld w, Transform ruinasRoot)
        {
            var cp = VaelMoraLayout.RuinsHouseCheckpoint;
            float baseGroundY = GroundHeight(cp.X, cp.Z);
            float floorY = baseGroundY + RuinsHouseFloorOffsetY;

            // Piso caminhável invisível rente à laje de pedra da casa hexagonal (degrau de 0,48 m < 0,75 m: o herói entra sem afundar os pés!)
            var floorGo = new GameObject("RuinsHouse_FloorCollider");
            floorGo.transform.SetParent(ruinasRoot, false);
            floorGo.transform.position = new Vector3(cp.X, floorY - 0.30f, cp.Z);
            var floorCol = floorGo.AddComponent<BoxCollider>();
            floorCol.size = new Vector3(10.0f, 0.60f, 10.6f);

            // Socket oficial do Monólito Cósmico de Checkpoint bem no centro da casa (100% em conformidade com INTERACTABLE_VISUAL_GUARD)
            var socketGo = new GameObject(RuinsHouseCheckpointId);
            socketGo.transform.SetParent(ruinasRoot, false);
            socketGo.transform.position = new Vector3(cp.X, floorY, cp.Z);

            var monolithPrefab = Resources.Load<GameObject>(CheckpointMonolithVisual.PrefabResourcePath);
            CheckpointMonolithVisual vis = null;
            if (monolithPrefab != null)
            {
                var inst = Object.Instantiate(monolithPrefab, socketGo.transform, false);
                inst.name = CheckpointMonolithVisual.InstanceName;
                inst.transform.localPosition = Vector3.zero;
                inst.transform.localRotation = Quaternion.Euler(0f, 270f, 0f); // voltado para o arco oeste (entrada pela Ponte Leste)
                vis = inst.GetComponentInChildren<CheckpointMonolithVisual>(true);
                if (vis != null) vis.SetActivated(false, instant: true);
                w.PlaceholderLog.Add("checkpoint_casa_ruinas: PD_CheckpointMonolith (oficial)");
            }
            else
            {
                // Fallback 3D renderizável garantido (INTERACTABLE_VISUAL_GUARD) caso o prefab não esteja disponível no ambiente de teste
                Sculpt(PrimitiveType.Cylinder, "CheckpointPlinth_Fallback", socketGo.transform, new Vector3(0f, 0.28f, 0f), new Vector3(2.2f, 0.28f, 2.2f), Basalt, true);
                var cr = Sculpt(PrimitiveType.Capsule, "CheckpointCrystal_Fallback", socketGo.transform, new Vector3(0f, 1.65f, 0f), new Vector3(0.55f, 0.85f, 0.55f),
                    Crystal("cp_ruinas_crystal", new Color(0.14f, 0.72f, 0.96f), new Color(0.35f, 1.45f, 2.1f)), false);
                var lightGo = new GameObject("CheckpointGlow_Fallback");
                lightGo.transform.SetParent(socketGo.transform, false);
                lightGo.transform.localPosition = new Vector3(0f, 1.85f, 0f);
                var l = lightGo.AddComponent<Light>();
                l.type = LightType.Point; l.range = 8f; l.intensity = 2.6f; l.color = new Color(0.32f, 0.88f, 1f);
                w.PlaceholderLog.Add("checkpoint_casa_ruinas: procedural fallback");
            }

            Interact(socketGo, RuinsHouseCheckpointId, VmInteractKind.Checkpoint, 4.2f);
            w.RuinsHouseCheckpoint = socketGo.transform;
            w.RuinsHouseCheckpointVisual = vis;
        }

        // ------------------------------------------------------------------ 4 Templo do Pêndulo (Sala dos Dois Tempos)
        public const float TempleIslandRadius = 8f;
        public const float TemplePitOuterRadius = 20f;
        public const float TemplePitFloorY = -2.5f;
        public static readonly Vector2 TempleBridgeGapZ = new Vector2(VaelMoraLayout.TempleHallCenter.Z - 24f, VaelMoraLayout.TempleHallCenter.Z - 14f);
        public static readonly float TempleBarrierZ = VaelMoraLayout.TempleHallCenter.Z - 9f;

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
                Sculpt(PrimitiveType.Cube, "HallFloor_" + i, root, new Vector3(c.X + Mathf.Cos(a0) * rm, cy - 0.5f, c.Z + Mathf.Sin(a0) * rm), new Vector3(VaelMoraLayout.TempleHallRadius - TemplePitOuterRadius + 1f, 1f, 9f), Marble, true, Quaternion.Euler(0f, -a0 * Mathf.Rad2Deg + 90f, 0f));
            }
            Sculpt(PrimitiveType.Cylinder, "PitFloor", root, new Vector3(c.X, TemplePitFloorY - 0.5f, c.Z), new Vector3(TemplePitOuterRadius * 2f, 0.5f, TemplePitOuterRadius * 2f), pitStone, true);
            var island = Sculpt(PrimitiveType.Cylinder, "CentralIsland", root, new Vector3(c.X, cy - 1.25f, c.Z), new Vector3(TempleIslandRadius * 2f, 1.25f, TempleIslandRadius * 2f), Marble, true);
            // borda bronze ornamental da ilha central (sem colisor)
            Sculpt(PrimitiveType.Cylinder, "CentralIsland_BronzeRim", root, new Vector3(c.X, cy - 0.04f, c.Z), new Vector3(TempleIslandRadius * 2f + 0.35f, 0.06f, TempleIslandRadius * 2f + 0.35f), bronzeTrim, false);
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
                        Sculpt(PrimitiveType.Cube, (south ? "Portico_" : "EastWing_") + s, root, pos + wallRot * new Vector3(s * len * 0.36f, 0f, 0f), new Vector3(len * 0.28f, 10f, 1.5f), Marble, true, wallRot);
                    // lintel bronze no topo da passagem
                    Sculpt(PrimitiveType.Cube, (south ? "PorticoLintel" : "EastLintel"), root, pos + Vector3.up * 4.6f, new Vector3(len * 0.48f, 0.9f, 1.9f), bronzeTrim, false, wallRot);
                }
                else
                {
                    Sculpt(PrimitiveType.Cube, "Wall_" + i, root, pos, new Vector3(len, 10f, 1.5f), Marble, true, wallRot);
                    Sculpt(PrimitiveType.Cube, "WallCornice_" + i, root, pos + Vector3.up * 4.85f, new Vector3(len + 0.4f, 0.55f, 2.0f), bronzeTrim, false, wallRot);
                }
                // pilastra octogonal nos vértices externos (sem colisor)
                float cornerA = i * Mathf.PI / 4f;
                Vector3 cornerPos = new Vector3(c.X + Mathf.Cos(cornerA) * (VaelMoraLayout.TempleHallRadius - 0.6f), 5.2f, c.Z + Mathf.Sin(cornerA) * (VaelMoraLayout.TempleHallRadius - 0.6f));
                Sculpt(PrimitiveType.Cylinder, "CornerPillar_" + i, root, cornerPos, new Vector3(1.65f, 5.2f, 1.65f), Stone, false);
                Sculpt(PrimitiveType.Cylinder, "CornerCap_" + i, root, cornerPos + Vector3.up * 4.9f, new Vector3(2.2f, 0.35f, 2.2f), bronzeTrim, false);
            }
            Interact(Anchor(root, "Portico_Trigger", new Vector3(c.X, 1f, VaelMoraLayout.TemplePortico.Z + 4f)), "temple_portico", VmInteractKind.GateEnter, 0f).enabled = false; // só marcador

            // ponte principal (trechos firmes nas 2 camadas)
            float bridgeSouthZ = c.Z - 30f;
            float bridgeNorthZ = c.Z - 7.5f;
            Sculpt(PrimitiveType.Cube, "MainBridge_SouthFirm", root, new Vector3(c.X, -0.25f, (bridgeSouthZ + TempleBridgeGapZ.x) * 0.5f), new Vector3(4f, 0.5f, TempleBridgeGapZ.x - bridgeSouthZ), Marble, true);
            Sculpt(PrimitiveType.Cube, "MainBridge_NorthFirm", root, new Vector3(c.X, -0.25f, (TempleBridgeGapZ.y + bridgeNorthZ) * 0.5f), new Vector3(4f, 0.5f, bridgeNorthZ - TempleBridgeGapZ.y), Marble, true);

            // ===== Layer_Passado =====
            var past = new GameObject("Layer_Passado").transform; past.SetParent(root, false); w.LayerPassado = past;
            var gapPast = Sculpt(PrimitiveType.Cube, "MainBridge_Gap_Intact", past, new Vector3(c.X, -0.25f, (TempleBridgeGapZ.x + TempleBridgeGapZ.y) * 0.5f), new Vector3(4f, 0.5f, TempleBridgeGapZ.y - TempleBridgeGapZ.x), Marble, true);
            w.PastFloors.Add(gapPast.GetComponent<Renderer>().bounds);
            var ceil = Sculpt(PrimitiveType.Cylinder, "MarbleCeiling_Closed", past, new Vector3(c.X, 10.5f, c.Z), new Vector3(VaelMoraLayout.TempleHallRadius * 2.1f, 0.4f, VaelMoraLayout.TempleHallRadius * 2.1f), Marble, false);
            var barrier = Sculpt(PrimitiveType.Cube, "EnergyBarrier_BridgeExit", past, new Vector3(c.X, 1.5f, TempleBarrierZ), new Vector3(4.4f, 3f, 0.3f), Fresnel("barrier", new Color(1f, 0.75f, 0.3f), 0.55f), true);
            w.TempleBarrier = barrier.transform;
            w.PastSolids.Add(barrier.GetComponent<Renderer>().bounds);
            var chain = Sculpt(PrimitiveType.Cylinder, "HeavyChain_Lock1", past, new Vector3(c.X - TempleIslandRadius + 0.8f, 1.6f, c.Z), new Vector3(0.9f, 1.6f, 0.9f), chainMetal, true);
            // elos metálicos segmentados + braçadeira energética na Corrente Pesada (filhos sem colisor)
            for (int k = 0; k < 6; k++)
            {
                float ly = -0.82f + k * 0.34f;
                Sculpt(PrimitiveType.Cube, "ChainLink_" + k, chain.transform, new Vector3(0f, ly, 0f), new Vector3(1.25f, 0.24f, 0.55f), chainMetal, false, Quaternion.Euler(0f, k % 2 == 0 ? 0f : 90f, 0f));
            }
            Sculpt(PrimitiveType.Cylinder, "ChainAnchor_Base", chain.transform, new Vector3(0f, -0.95f, 0f), new Vector3(1.7f, 0.14f, 1.7f), bronzeTrim, false);
            Sculpt(PrimitiveType.Cylinder, "ChainAnchor_Rune", chain.transform, new Vector3(0f, 0.05f, 0f), new Vector3(1.45f, 0.08f, 1.45f), Gold(true), false);
            w.TempleChain = chain.transform;
            Interact(chain, "temple_chain", VmInteractKind.TempleChain, 4f);
            w.PlaceholderLog.Add("templo_corrente_pesada: procedural PBR elos");
            var warm = new GameObject("PastGoldLight").AddComponent<Light>(); warm.transform.SetParent(past, false); warm.transform.position = new Vector3(c.X, 8f, c.Z); warm.type = LightType.Point; warm.range = 40f; warm.intensity = 2.2f; warm.color = new Color(1f, 0.82f, 0.5f);
            var statue = SlotOrPrim(w, "estatua_sabio_anu", past, G(VaelMoraLayout.StatueBridgeSpot.X, VaelMoraLayout.StatueBridgeSpot.Z, 0f), 9.0f, PrimitiveType.Capsule, new Vector3(2.2f, 4.5f, 2.2f), Stone, 0f);
            statue.name = "Statue_ANU_Sage_Standing";
            AddSnugBoxCollider(statue, 0.80f);
            w.StatueStanding = statue.transform;
            if (TryComputeExactWorldBounds(statue, out Bounds statueStandingBounds))
                w.PastSolids.Add(statueStandingBounds);

            // ===== Layer_Presente =====
            var pres = new GameObject("Layer_Presente").transform; pres.SetParent(root, false); w.LayerPresente = pres;
            var acidPit = new GameObject("PitAcid_Present");
            acidPit.transform.SetParent(pres, false);
            acidPit.transform.position = new Vector3(c.X, TemplePitFloorY + 0.42f, c.Z);
            acidPit.transform.localScale = Vector3.one;
            acidPit.layer = 4; // Water
            acidPit.AddComponent<MeshFilter>().sharedMesh = RealisticWaterSurfaceLibrary.CreateSubdividedDiscMesh(
                "VM_PitAcidMesh",
                TemplePitOuterRadius - 0.1f,
                14,
                48);
            var acidPitRenderer = acidPit.AddComponent<MeshRenderer>();
            acidPitRenderer.sharedMaterial = Acid();
            acidPitRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            acidPitRenderer.receiveShadows = true;
            for (int i = 0; i < 2; i++) // pontas quebradas da ponte
                Sculpt(PrimitiveType.Cube, "BrokenBridgeStub_" + i, pres, new Vector3(c.X + (i == 0 ? -0.6f : 0.7f), -0.6f, i == 0 ? TempleBridgeGapZ.x + 0.8f : TempleBridgeGapZ.y - 0.8f), new Vector3(3.6f, 0.5f, 1.6f), Marble, true, Quaternion.Euler(i == 0 ? 18f : -14f, 0f, 6f));
            for (int i = 0; i < 9; i++)
                Sculpt(PrimitiveType.Cube, "CeilingRubble_" + i, pres, new Vector3(c.X - 14f + i * 3.4f, 0.3f, c.Z + 22f + (i % 3) * 2.5f), new Vector3(2.2f, 1.4f, 1.8f), Marble, true, Quaternion.Euler(i * 23f, i * 41f, i * 17f));
            var sun = new GameObject("SunbeamThroughRoof").AddComponent<Light>(); sun.transform.SetParent(pres, false);
            sun.transform.position = new Vector3(c.X + TempleIslandRadius - 1f, 26f, c.Z); sun.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            sun.type = LightType.Spot; sun.range = 40f; sun.spotAngle = 22f; sun.intensity = 30f; sun.color = new Color(1f, 0.97f, 0.88f);
            w.TempleSunbeam = sun;
            Sculpt(PrimitiveType.Cylinder, "SunShaft_Visual", pres, new Vector3(c.X + TempleIslandRadius - 1f, 12f, c.Z), new Vector3(3.2f, 12f, 3.2f), Transparent("sunshaft", new Color(1f, 0.95f, 0.75f, 0.10f), new Color(0.6f, 0.55f, 0.4f)), false);
            var fallenPivot = new GameObject("Statue_ANU_Sage_Fallen_Ramp");
            fallenPivot.transform.SetParent(pres, false);
            fallenPivot.transform.position = G(VaelMoraLayout.StatueBridgeSpot.X, VaelMoraLayout.StatueBridgeSpot.Z, 1.4f);
            fallenPivot.transform.rotation = Quaternion.Euler(0f, 0f, 72f);
            var fallenArt = SlotOrPrim(w, "estatua_sabio_anu", fallenPivot.transform, fallenPivot.transform.position, 9.0f, PrimitiveType.Capsule, new Vector3(2.2f, 4.5f, 2.2f), Stone, 0f);
            if (fallenArt != null)
            {
                fallenArt.transform.localPosition = new Vector3(0f, -4.5f, 0f);
                fallenArt.transform.localRotation = Quaternion.identity;
            }
            AddLocalBoxCollider(fallenPivot, 0.85f, 0.96f);
            w.StatueFallen = fallenPivot.transform;
            if (TryComputeExactWorldBounds(fallenPivot, out Bounds fallenStatueBounds))
                w.PresentFloors.Add(fallenStatueBounds);
            var statueChest = SlotOrPrim(w, "bau_reliquia", pres, G(VaelMoraLayout.StatueBridgeSpot.X - 6f, VaelMoraLayout.StatueBridgeSpot.Z + 3f, 2.40f), 1.1f, PrimitiveType.Cube, new Vector3(1.2f, 0.8f, 0.8f), Gold(false), 180f);
            AddSnugBoxCollider(statueChest, 0.80f);
            Interact(statueChest, "vm_chest_estatua_rampa", VmInteractKind.Chest, 2.6f);
            Sculpt(PrimitiveType.Cube, "Statue_Ledge", pres, G(VaelMoraLayout.StatueBridgeSpot.X - 6f, VaelMoraLayout.StatueBridgeSpot.Z + 3f, 1.2f), new Vector3(4f, 2.4f, 4f), Stone, true);

            // ===== compartilhado: redoma, núcleo, travas =====
            var dome = Sculpt(PrimitiveType.Sphere, "EnergyDome", root, new Vector3(c.X, 0.5f, c.Z), new Vector3(9f, 9f, 9f), Fresnel("dome", new Color(0.55f, 0.75f, 1f), 0.45f), false);
            w.TempleDome = dome.transform;
            var core = SlotOrPrim(w, "templo_nucleo_pendulo", root, new Vector3(c.X, 2.5f, c.Z), 2.6f, PrimitiveType.Sphere, Vector3.one * 1.8f, Crystal("core", new Color(0.8f, 0.7f, 0.2f), new Color(2f, 1.6f, 0.5f)));
            w.PendulumCore = core.transform;
            PlanetDiscover.Presentation.Vfx.EtherealAssetMistAuraController.Attach(
                core, PlanetDiscover.Core.World.EtherealMistTheme.SolarGoldRelic, 1.15f, 0.92f);
            // Trava 2 — pedestal do prisma solar nas lajes altas (leste) + 4 pedestais de prisma
            for (int i = 0; i < 4; i++)
            {
                float a = i * Mathf.PI * 0.5f;
                var pp = SlotOrPrim(w, "templo_pedestal_prisma", root, new Vector3(c.X + Mathf.Cos(a) * (TempleIslandRadius - 1.5f), 0f, c.Z + Mathf.Sin(a) * (TempleIslandRadius - 1.5f)), 1.5f, PrimitiveType.Cylinder, new Vector3(1.2f, 0.75f, 1.2f), Stone);
                AddSnugBoxCollider(pp, 0.75f);
                if (i == 0) Interact(pp ?? Anchor(root, "Prism", Vector3.zero), "temple_prism", VmInteractKind.TemplePrism, 3f);
            }
            for (int i = 0; i < 4; i++) // lajes altas no fosso (onde o grupo fica protegido do ácido)
                Sculpt(PrimitiveType.Cube, "HighSlab_" + i, root, new Vector3(c.X + TempleIslandRadius + 2.5f + (i % 2) * 3.5f, -0.4f, c.Z - 4.5f + i * 3f), new Vector3(3f, 0.8f, 2.6f), Marble, true);
            var lock3 = Sculpt(PrimitiveType.Cube, "Lock3_Seal", root, new Vector3(c.X, 1.2f, c.Z + TempleIslandRadius - 1.2f), new Vector3(1.4f, 2.4f, 0.6f), Crystal("lock3", new Color(0.3f, 0.2f, 0.4f), new Color(1.2f, 0.6f, 2f)), true);
            Sculpt(PrimitiveType.Cube, "Lock3_Frame", lock3.transform, new Vector3(0f, -0.45f, 0f), new Vector3(1.35f, 0.14f, 1.45f), bronzeTrim, false);
            Sculpt(PrimitiveType.Cube, "Lock3_Crown", lock3.transform, new Vector3(0f, 0.52f, 0f), new Vector3(1.20f, 0.12f, 1.35f), Gold(true), false);
            Interact(lock3, "temple_lock3", VmInteractKind.TempleLock3, 3.2f);
            // rampa de saída do fosso (oeste): ponta baixa no PitFloor (-2,5 m) e ponta alta encaixada no HallFloor (r = 20,8 m, y ≈ 0,0 m)
            Sculpt(PrimitiveType.Cube, "PitRamp_West", root, new Vector3(c.X - 15f, -1.42f, c.Z - 9.0f), new Vector3(3f, 0.4f, 11.2f), Marble, true, Quaternion.Euler(13.5f, 0f, 0f));

            AddMob(past, VaelMoraMobKind.SentinelaDeCristal, new Vector3(c.X + 3f, 0.2f, c.Z - 18f), "sentinela_ponte");
            AddMob(past, VaelMoraMobKind.SentinelaDeCristal, new Vector3(c.X - 12f, 0.2f, c.Z + 14f), "sentinela_salao");
            past.gameObject.SetActive(false);
        }

        // ------------------------------------------------------------------ 5 Clareira Ancestral
        private static void BuildClareira(VaelMoraWorld w)
        {
            var root = new GameObject("Zone5_ClareiraAncestral").transform; root.SetParent(w.SurfaceRoot, false);
            var a = VaelMoraLayout.GiantTreeArena;
            // Substitui o cilindro verde chapado (Arena_Circle) por anel natural de pedras rúnicas de basalto/musgo
            // embutido no terreno PBR real da clareira (sem placa verde artificial sob as raízes do boss!)
            var arenaRing = new GameObject("Arena_Circle").transform;
            arenaRing.SetParent(root, false);
            arenaRing.position = G(a.X, a.Z, 0f);
            var runeVeinMat = Crystal("clearing_rune_vein", new Color(0.14f, 0.72f, 0.44f), new Color(0.18f, 1.05f, 0.52f));
            const int ringStones = 18;
            const float ringRadius = 18.2f;
            for (int i = 0; i < ringStones; i++)
            {
                float ang = i / (float)ringStones * Mathf.PI * 2f;
                // Abertura leste (ang ≈ 0) livre para chegada pela ponte de raízes
                if (Mathf.Abs(Mathf.DeltaAngle(ang * Mathf.Rad2Deg, 0f)) < 20f) continue;
                float sx = a.X + Mathf.Cos(ang) * ringRadius;
                float sz = a.Z + Mathf.Sin(ang) * ringRadius;
                float wScale = 1.6f + (i % 3) * 0.45f;
                float hScale = 0.42f + (i % 4) * 0.16f;
                Sculpt(PrimitiveType.Cube, "Clearing_BoundaryStone_" + i, arenaRing,
                    G(sx, sz, hScale * 0.25f) - arenaRing.position,
                    new Vector3(wScale, hScale, 1.15f),
                    i % 2 == 0 ? Basalt : Stone,
                    false,
                    Quaternion.Euler((i % 3 - 1) * 5f, -ang * Mathf.Rad2Deg + 90f, (i % 2 == 0 ? 4f : -4f)));
                if (i % 2 == 0)
                {
                    Sculpt(PrimitiveType.Cube, "Clearing_RuneInlay_" + i, arenaRing,
                        G(sx, sz, 0.03f) - arenaRing.position,
                        new Vector3(1.1f, 0.04f, 0.22f),
                        runeVeinMat,
                        false,
                        Quaternion.Euler(0f, -ang * Mathf.Rad2Deg + 90f, 0f));
                }
            }
            // Tenta sempre o modelo real rigado boss_arvore_ancestral.fbx (12 clipes, LOD0/1/2) ANTES do slot estatico
            // boss_gigante_arvore.fbx (179 KB sem rig) ou do fallback procedural PROC_boss_gigante_arvore.
            // Suporte com frente -Z (o runtime gira o suporte para o heroi); o FBX olha para +Z.
            // Rotacao inicial -90 graus faz a frente (-Z do holder) encarar o Leste (+X), de frente para quem chega pela Ponte de Raizes.
            var treePos = G(a.X, a.Z);
            var holder = new GameObject("Boss_ArvoreAncestral").transform;
            holder.SetParent(root, false);
            holder.position = treePos;
            holder.rotation = Quaternion.Euler(0f, -90f, 0f);
            var model = VaelMoraBossModel.Spawn(VaelMoraBossModels.Tree, holder, Vector3.zero, Quaternion.Euler(0f, 180f, 0f));
            if (model != null)
            {
                AddTrunkCollider(holder.gameObject, 3.0f, 28f);
                w.GiantTree = holder;
                w.PlaceholderLog.Add("boss_gigante_arvore: modelo real boss_arvore_ancestral (28 m, LOD0/1/2)");
            }
            else
            {
                Object.DestroyImmediate(holder.gameObject);
                var tree = SlotOrPrim(w, "boss_gigante_arvore", root, treePos, 28f, PrimitiveType.Capsule, new Vector3(6f, 14f, 6f), Lit("bark_big", new Color(0.32f, 0.26f, 0.2f)), 90f);
                if (tree.name.StartsWith("PROC_"))
                {
                    if (tree.TryGetComponent<Renderer>(out var pr)) pr.enabled = false;
                    foreach (var c in tree.GetComponentsInChildren<Collider>(true)) c.enabled = false;
                    var treant = BuildTreantPlaceholder(root, treePos);
                    AddTrunkCollider(treant, 3.0f, 28f);
                    w.GiantTree = treant.transform;
                    Object.DestroyImmediate(tree);
                }
                else
                {
                    AddTrunkCollider(tree, 3.0f, 28f);
                    w.GiantTree = tree.transform;
                }
            }
            var treeTalkGo = Anchor(root, "Tree_Talk", G(a.X + 9f, a.Z, 1f));
            Sculpt(PrimitiveType.Cylinder, "TreeTalk_RuneBase", treeTalkGo.transform, new Vector3(0f, -0.82f, 0f), new Vector3(1.5f, 0.04f, 1.5f), Gold(false), false);
            Interact(treeTalkGo, "tree_talk", VmInteractKind.TreeTalk, 7f);
            var pocketWaterMesh = RealisticWaterSurfaceLibrary.CreateSubdividedDiscMesh("VM_AcidPocketMesh", 2.0f, 8, 28);
            var pocketMat = Acid();
            for (int i = 0; i < VaelMoraLayout.GiantTreeAcidPockets.Length; i++)
            {
                var p = VaelMoraLayout.GiantTreeAcidPockets[i];
                var pocket = new GameObject("AcidPocket_" + i);
                pocket.transform.SetParent(root, false);
                pocket.transform.position = G(p.X, p.Z, 0.06f);
                pocket.layer = 4;
                pocket.AddComponent<MeshFilter>().sharedMesh = pocketWaterMesh;
                var pocketMr = pocket.AddComponent<MeshRenderer>();
                pocketMr.sharedMaterial = pocketMat;
                pocketMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                // Anel de pedras de basalto moldurando a poça ácida no terreno
                for (int rIdx = 0; rIdx < 8; rIdx++)
                {
                    float ra = rIdx / 8f * Mathf.PI * 2f;
                    Sculpt(PrimitiveType.Cube, "PocketRim_" + rIdx, pocket.transform,
                        new Vector3(Mathf.Cos(ra) * 2.05f, -0.02f, Mathf.Sin(ra) * 2.05f),
                        new Vector3(0.65f, 0.24f, 0.48f),
                        Basalt, false, Quaternion.Euler(0f, -ra * Mathf.Rad2Deg, 0f));
                }
                w.AcidPocketRenderers.Add(pocketMr);
                Interact(pocket, "tree_pocket_" + i, VmInteractKind.AcidPocket, 3f, i);
                // Rastros de Cristal no Solo: veios esmeralda facetados apontando do centro da clareira para cada foco
                var v = new Vector3(p.X - a.X, 0f, p.Z - a.Z);
                for (int k = 1; k <= 5; k++)
                {
                    var q = new Vector3(a.X, 0f, a.Z) + v * (k / 6f);
                    Sculpt(PrimitiveType.Cube, "CrystalVein_" + i + "_" + k, root, G(q.x, q.z, 0.03f), new Vector3(0.22f, 0.03f, 2.0f), runeVeinMat, false, Quaternion.LookRotation(v));
                }
            }
            w.PlaceholderLog.Add("veios_cristal_solo: procedural");
            AddMob(root, VaelMoraMobKind.TroncoEscudo, G(a.X + 17f, a.Z + 38f), "tronco_clareira");
            AddMob(root, VaelMoraMobKind.FlorEsporoTecelaDeRaiz, G(a.X - 19f, a.Z - 36f), "flor_clareira");
            AddMob(root, VaelMoraMobKind.BrotoDeVidro, G(a.X + 25f, a.Z - 26f), "broto_clareira");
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
            Sculpt(PrimitiveType.Cylinder, "RootBase", tr, new Vector3(0f, 1f, 0f), new Vector3(13f, 1f, 11f), bark, false);
            Sculpt(PrimitiveType.Capsule, "Leg_L", tr, new Vector3(-2.6f, 5f, 0f), new Vector3(3.4f, 5f, 3.4f), bark, false, Quaternion.Euler(0f, 0f, -8f));
            Sculpt(PrimitiveType.Capsule, "Leg_R", tr, new Vector3(2.6f, 5f, 0f), new Vector3(3.4f, 5f, 3.4f), bark, false, Quaternion.Euler(0f, 0f, 8f));
            Sculpt(PrimitiveType.Capsule, "Torso", tr, new Vector3(0f, 15f, 0f), new Vector3(8.5f, 7.5f, 6f), bark, false);
            Sculpt(PrimitiveType.Sphere, "Moss_Chest", tr, new Vector3(0f, 16f, -1.6f), new Vector3(7f, 6f, 3.5f), moss, false);
            Sculpt(PrimitiveType.Sphere, "ChestCore", tr, new Vector3(0f, 16.5f, -3f), new Vector3(2.4f, 3f, 1.4f), core, false);
            Sculpt(PrimitiveType.Sphere, "Head", tr, new Vector3(0f, 24f, -0.4f), new Vector3(4.6f, 5.6f, 4.4f), bark, false);
            Sculpt(PrimitiveType.Sphere, "Eye_L", tr, new Vector3(-0.9f, 24.6f, -2.4f), new Vector3(0.7f, 0.45f, 0.4f), eye, false);
            Sculpt(PrimitiveType.Sphere, "Eye_R", tr, new Vector3(0.9f, 24.6f, -2.4f), new Vector3(0.7f, 0.45f, 0.4f), eye, false);
            Sculpt(PrimitiveType.Capsule, "Arm_L", tr, new Vector3(-6.5f, 15f, -0.5f), new Vector3(2.6f, 6.5f, 2.6f), bark, false, Quaternion.Euler(10f, 0f, -24f));
            Sculpt(PrimitiveType.Capsule, "Arm_R", tr, new Vector3(6.8f, 16f, -2f), new Vector3(2.6f, 6f, 2.6f), bark, false, Quaternion.Euler(-35f, 0f, 30f));
            Sculpt(PrimitiveType.Cylinder, "Staff", tr, new Vector3(10.5f, 13f, -5f), new Vector3(1.1f, 13f, 1.1f), moss, false);
            Sculpt(PrimitiveType.Sphere, "StaffRunes", tr, new Vector3(10.5f, 8f, -5.6f), new Vector3(0.6f, 6f, 0.2f), core, false);
            var rnd = new System.Random(5);
            Vector3[] cl = { new Vector3(-5f, 21f, 0f), new Vector3(5f, 21f, 0f), new Vector3(0f, 27.5f, 0f), new Vector3(-1.8f, 27f, 0.5f), new Vector3(1.8f, 27f, 0.5f), new Vector3(10.5f, 27f, -5f), new Vector3(-4f, 9f, -2f), new Vector3(4.5f, 6f, -2f) };
            foreach (var c in cl)
                for (int k = 0; k < 4; k++)
                {
                    float sz = c.y > 26f ? 1.4f : 1.9f;
                    Sculpt(PrimitiveType.Cube, "BlueCrystal", tr, c + new Vector3((float)rnd.NextDouble() - 0.5f, (float)rnd.NextDouble(), (float)rnd.NextDouble() - 0.5f) * 1.6f,
                        new Vector3(sz * 0.6f, sz * 2.4f, sz * 0.6f), blue, false, Quaternion.Euler((float)rnd.NextDouble() * 50f - 25f, (float)rnd.NextDouble() * 90f, (float)rnd.NextDouble() * 50f - 25f));
                }
            Sculpt(PrimitiveType.Sphere, "GlassLeafCanopy", tr, new Vector3(0f, 34f, 3f), new Vector3(34f, 14f, 30f), Fresnel("tree_glass_canopy", new Color(0.7f, 0.95f, 1f), 0.3f), false);
            return t;
        }

        // ------------------------------------------------------------------ 6 Covil da Serpente — Santuário Monumental Gigante ("Casa Gigantesca")
        private static void BuildCovil(VaelMoraWorld w)
        {
            var root = new GameObject("Zone6_CovilDaSerpente").transform; root.SetParent(w.SurfaceRoot, false);
            var al = VaelMoraLayout.SerpentAltar;
            var toCliff = VaelMoraLayout.SerpentBodyBase - al;
            float baseYaw = Mathf.Atan2(toCliff.X, toCliff.Z) * Mathf.Rad2Deg;

            // 1) Arquitetura monumental do Santuário no frame local da Serpente (+Z = Trono, +X = Leste)
            //    Piso inteiramente pavimentado em basalto/mármore esculpido (82×76 m salão + 104×62 m terraço do trono),
            //    sempre abaixo de y = 0,035 m para todos os decais/telegraphs de combate (y = 0,05 m+) lerem 100% nítidos!
            var arch = new GameObject("SerpentSanctuary_Architecture").transform;
            arch.SetParent(root, false);
            arch.position = new Vector3(al.X, 0f, al.Z);
            arch.rotation = Quaternion.Euler(0f, baseYaw, 0f);

            var floorBaseMat = LitPbr("serp_sanctuary_base_pbr", "Textures/PBR/mat_basalt_ore", new Color(0.24f, 0.25f, 0.28f), new Vector2(16f, 15f), 0.34f, 0.14f, 1.15f);
            var floorTileDark = LitPbr("serp_sanctuary_slate_pbr", "Textures/PBR/mat_basalt_ore", new Color(0.18f, 0.20f, 0.24f), new Vector2(3.5f, 3.5f), 0.42f, 0.18f, 1.10f);
            var floorTileLight = LitPbr("serp_sanctuary_marble_pbr", "Textures/PBR/ground_rock", new Color(0.36f, 0.36f, 0.39f), new Vector2(2.8f, 2.8f), 0.48f, 0.10f, 0.95f);
            var carpetMat = LitPbr("serp_sanctuary_carpet_pbr", "Textures/PBR/mat_basalt_ore", new Color(0.11f, 0.15f, 0.16f), new Vector2(2.5f, 10f), 0.52f, 0.24f, 1.05f);
            var bronzeTrim = LitPbr("serp_sanctuary_bronze_pbr", "Textures/PBR/mat_copper_roof", new Color(0.76f, 0.60f, 0.34f), new Vector2(3f, 1f), 0.66f, 0.80f, 0.90f);
            var runeVeinMat = Crystal("serp_sanctuary_rune_vein", new Color(0.16f, 0.84f, 0.56f), new Color(0.28f, 1.55f, 0.92f));
            var brazierFlameMat = Crystal("serp_brazier_flame", new Color(0.35f, 1.0f, 0.62f), new Color(0.65f, 1.85f, 0.95f));

            // Fundação sólida caminhável do Salão Colossal da Caverna (120 m × 116 m, lz ∈ [-76..+40], topo em y = +0,015 m) + Terraço do Trono (128 m × 74 m)
            Sculpt(PrimitiveType.Cube, "Sanctuary_HallFloor_Plinth", arch, new Vector3(0f, -0.735f, -18f), new Vector3(120f, 1.50f, 116f), floorBaseMat, true);
            Sculpt(PrimitiveType.Cube, "Sanctuary_ThroneDais_Plinth", arch, new Vector3(0f, -0.735f, 75f), new Vector3(128f, 1.50f, 74f), floorBaseMat, true);
            // Soleiras monumentais de chegada no Portal Sul (lz = -80) e no Túnel Oeste (lx = -61, lz = +15)
            Sculpt(PrimitiveType.Cube, "Sanctuary_SouthPortal_Apron", arch, new Vector3(0f, -0.735f, -80f), new Vector3(30f, 1.50f, 14f), floorTileLight, true);
            Sculpt(PrimitiveType.Cube, "Sanctuary_WestPortal_Apron", arch, new Vector3(-61f, -0.735f, 15.5f), new Vector3(14f, 1.50f, 22f), floorTileLight, true);

            // Mosaico arquitetônico em 8×8 baias monumentais de pedra esculpida cobrindo toda a caverna (visual puro, caminhada 100% lisa)
            for (int ix = 0; ix < 8; ix++)
            {
                float bx = -45.5f + ix * 13f;
                for (int iz = 0; iz < 8; iz++)
                {
                    float bz = -64f + iz * 13f;
                    bool lightSlab = ((ix + iz) & 1) == 0;
                    Sculpt(PrimitiveType.Cube, $"Sanctuary_FloorBay_{ix}_{iz}", arch,
                        new Vector3(bx, -0.008f, bz),
                        new Vector3(12.2f, 0.06f, 12.2f),
                        lightSlab ? floorTileLight : floorTileDark,
                        false);
                }
            }

            // Passadeira Processional Central (106 m do Portal Sul até o Altar e Trono) + Transepto amplo (110 m) com trilhos de bronze e veios esmeralda
            Sculpt(PrimitiveType.Cube, "Sanctuary_ProcessionalCarpet", arch, new Vector3(0f, 0.003f, -21f), new Vector3(14.5f, 0.05f, 106f), carpetMat, false);
            Sculpt(PrimitiveType.Cube, "Sanctuary_TranseptCarpet", arch, new Vector3(-2f, 0.002f, 15.5f), new Vector3(110f, 0.048f, 11.2f), carpetMat, false);
            for (int side = -1; side <= 1; side += 2)
            {
                Sculpt(PrimitiveType.Cube, side < 0 ? "Sanctuary_CarpetTrim_L" : "Sanctuary_CarpetTrim_R", arch,
                    new Vector3(side * 7.5f, 0.010f, -21f), new Vector3(0.48f, 0.04f, 106f), bronzeTrim, false);
                Sculpt(PrimitiveType.Cube, side < 0 ? "Sanctuary_RuneChannel_L" : "Sanctuary_RuneChannel_R", arch,
                    new Vector3(side * 6.75f, 0.014f, -21f), new Vector3(0.26f, 0.04f, 104f), runeVeinMat, false);
                // Rodapés de pedra sob as muralhas colossais Leste/Oeste e borda externa do salão
                Sculpt(PrimitiveType.Cube, side < 0 ? "Sanctuary_PlinthSkirt_W_S" : "Sanctuary_PlinthSkirt_E", arch,
                    new Vector3(side * 55.5f, 0.24f, side < 0 ? -34f : -18f),
                    new Vector3(3.4f, 0.52f, side < 0 ? 78f : 112f),
                    floorTileDark, false);
                // Rodapé da fachada Sul flanqueando o grande Portal Sul aberto (lx ∈ [-11, +11])
                Sculpt(PrimitiveType.Cube, side < 0 ? "Sanctuary_PlinthSkirt_S_L" : "Sanctuary_PlinthSkirt_S_R", arch,
                    new Vector3(side * 34f, 0.24f, -74f), new Vector3(44f, 0.52f, 3.4f), floorTileDark, false);
            }
            // Moldura de bronze contornando a borda do grande salão pavimentado
            Sculpt(PrimitiveType.Cube, "Sanctuary_FloorBorder_N", arch, new Vector3(0f, 0.012f, 37.8f), new Vector3(114f, 0.045f, 0.72f), bronzeTrim, false);
            Sculpt(PrimitiveType.Cube, "Sanctuary_FloorBorder_E", arch, new Vector3(54.2f, 0.012f, -18f), new Vector3(0.72f, 0.045f, 112f), bronzeTrim, false);
            Sculpt(PrimitiveType.Cube, "Sanctuary_FloorBorder_W", arch, new Vector3(-54.2f, 0.012f, -18f), new Vector3(0.72f, 0.045f, 112f), bronzeTrim, false);

            // 20 Braseiros Cerimoniais de Basalto + Bronze + Chama Cósmica Esmeralda iluminando toda a caverna
            var brazierSpots = new[]
            {
                new Vector2(-12.5f, -70f), new Vector2(12.5f, -70f),
                new Vector2(-24.0f, -56f), new Vector2(24.0f, -56f),
                new Vector2(-24.0f, -40f), new Vector2(24.0f, -40f),
                new Vector2(-24.0f, -24f), new Vector2(24.0f, -24f),
                new Vector2(-24.0f,  -8f), new Vector2(24.0f,  -8f),
                new Vector2(-24.0f,   8f), new Vector2(24.0f,   8f),
                new Vector2(-24.0f,  26f), new Vector2(24.0f,  26f),
                new Vector2(-46.0f, -58f), new Vector2(46.0f, -58f),
                new Vector2(-46.0f, -26f), new Vector2(46.0f, -26f),
                new Vector2(-46.0f,  26f), new Vector2(46.0f,  26f),
            };
            for (int i = 0; i < brazierSpots.Length; i++)
            {
                float bx = brazierSpots[i].x, bz = brazierSpots[i].y;
                var br = new GameObject("Sanctuary_Brazier_" + i).transform;
                br.SetParent(arch, false);
                br.localPosition = new Vector3(bx, 0.02f, bz);
                Sculpt(PrimitiveType.Cylinder, "Pedestal", br, new Vector3(0f, 1.25f, 0f), new Vector3(1.75f, 1.25f, 1.75f), floorTileDark, true);
                Sculpt(PrimitiveType.Cylinder, "BronzeBowl", br, new Vector3(0f, 2.60f, 0f), new Vector3(2.25f, 0.28f, 2.25f), bronzeTrim, false);
                Sculpt(PrimitiveType.Sphere, "FlameCore", br, new Vector3(0f, 3.18f, 0f), new Vector3(1.28f, 1.65f, 1.28f), brazierFlameMat, false);
                if (i % 2 == 0)
                {
                    var bl = new GameObject("BrazierLight").AddComponent<Light>();
                    bl.transform.SetParent(br, false);
                    bl.transform.localPosition = new Vector3(0f, 4.2f, 0f);
                    bl.type = LightType.Point;
                    bl.range = 32f;
                    bl.intensity = 2.8f;
                    bl.color = new Color(0.42f, 0.96f, 0.70f);
                }
            }

            // Iluminação dramática AAA sobre o Altar Central, Galeria de Entrada e Trono da Serpente Cósmica
            var altarGlow = new GameObject("Sanctuary_AltarLight").AddComponent<Light>();
            altarGlow.transform.SetParent(arch, false);
            altarGlow.transform.localPosition = new Vector3(0f, 16f, 0f);
            altarGlow.type = LightType.Point; altarGlow.range = 48f; altarGlow.intensity = 4.0f; altarGlow.color = new Color(0.66f, 0.95f, 0.84f);

            var naveGlow = new GameObject("Sanctuary_SouthNaveLight").AddComponent<Light>();
            naveGlow.transform.SetParent(arch, false);
            naveGlow.transform.localPosition = new Vector3(0f, 22f, -46f);
            naveGlow.type = LightType.Point; naveGlow.range = 62f; naveGlow.intensity = 3.2f; naveGlow.color = new Color(0.36f, 0.72f, 0.66f);

            var throneLight = new GameObject("Sanctuary_SerpentThroneLight").AddComponent<Light>();
            throneLight.transform.SetParent(arch, false);
            throneLight.transform.localPosition = new Vector3(0f, 32f, 48f);
            throneLight.type = LightType.Point; throneLight.range = 88f; throneLight.intensity = 5.6f; throneLight.color = new Color(0.88f, 0.94f, 0.76f);

            // 2) Grande Caverna Subterrânea Colossal envolvendo TODO o Santuário (198 m de extensão, 138 m de altura, paredes rochosas de 30–48 m!):
            BuildSerpentGreatCavern(arch, bronzeTrim, floorTileDark, floorTileLight);

            // 2b) Poças de Água Subterrânea Realistas e Ultra-Leves dentro da Grande Caverna (estilo AAA dark-fantasy + gotas do teto!)
            BuildSerpentCavernWaterPools(arch);

            // 3) Altar de Julgamento em 3 níveis — degraus exatos de AltarStep (0,45 m) e raios {9, 6,5, 4} com acabamento em bronze e runas!
            for (int t = 0; t < 3; t++)
            {
                float tierCenterY = AltarStep * 0.5f + t * AltarStep;
                float tierTopY = (t + 1) * AltarStep;
                var tier = Sculpt(PrimitiveType.Cylinder, "JudgmentAltar_Tier" + (t + 1), root, G(al.X, al.Z, tierCenterY), new Vector3(AltarTierRadius[t] * 2f, AltarStep * 0.5f, AltarTierRadius[t] * 2f), Basalt, true);
                var cc = tier.GetComponent<CapsuleCollider>(); if (cc != null) { Object.DestroyImmediate(cc); tier.AddComponent<MeshCollider>().sharedMesh = tier.GetComponent<MeshFilter>().sharedMesh; }
                Sculpt(PrimitiveType.Cylinder, "JudgmentAltar_BronzeRim_" + (t + 1), root, G(al.X, al.Z, tierTopY - 0.03f), new Vector3(AltarTierRadius[t] * 2f + 0.22f, 0.035f, AltarTierRadius[t] * 2f + 0.22f), bronzeTrim, false);
                Sculpt(PrimitiveType.Cylinder, "JudgmentAltar_RuneRing_" + (t + 1), root, G(al.X, al.Z, tierTopY - 0.01f), new Vector3(AltarTierRadius[t] * 2f - 0.28f, 0.02f, AltarTierRadius[t] * 2f - 0.28f), runeVeinMat, false);
            }
            var altarTalk = Anchor(root, "Altar_Talk", G(al.X, al.Z, 2.5f));
            Sculpt(PrimitiveType.Cube, "Altar_JudgmentSeal", altarTalk.transform, new Vector3(0f, 1.35f, 0f), new Vector3(0.55f, 0.55f, 0.55f), runeVeinMat, false, Quaternion.Euler(45f, 45f, 45f));
            Interact(altarTalk, "serpent_altar", VmInteractKind.SerpentAltar, 6f);
            PlanetDiscover.Presentation.Vfx.EtherealAssetMistAuraController.Attach(
                altarTalk, PlanetDiscover.Core.World.EtherealMistTheme.CrimsonMonolith, 1.35f, 0.92f);

            // 4) Caminho silencioso exterior (Passagem Partida): ossos antigos apenas FORA da Grande Caverna
            var path = VaelMoraLayout.GetRoute("passagem_ruinas_covil");
            for (int i = 0; i < 12; i++)
            {
                float t = i / 11f;
                float x = Mathf.Lerp(path.Shape.A.X, path.Shape.B.X, t) + (i % 2 == 0 ? 6f : -6f), z = Mathf.Lerp(path.Shape.A.Z, path.Shape.B.Z, t);
                if (VaelMoraLayout.IsInsideSerpentSanctuary(new VmVec2(x, z), 2f)) continue;
                Sculpt(PrimitiveType.Capsule, "OldBone_" + i, root, G(x, z, 0.12f), new Vector3(0.35f, 1.4f + (i % 3) * 0.6f, 0.35f), Lit("bone", new Color(0.85f, 0.82f, 0.72f)), false, Quaternion.Euler(90f, i * 37f, 0f));
                if (i % 3 == 0 && !VaelMoraLayout.IsInsideSerpentSanctuary(new VmVec2(x * 0.98f + 6f, z), 2f))
                    Sculpt(PrimitiveType.Cylinder, "BrokenColumn_" + i, root, G(x * 0.98f + 6f, z, 1.5f), new Vector3(1.6f, 1.5f + i % 2, 1.6f), Basalt, true);
            }
            w.PlaceholderLog.Add("covil_grande_caverna: caverna rochosa colossal 198x126x138 m com paredoes de 30-48 m + claraboia + god rays + 36 aracnideos");
            var sp = new GameObject("Serpent_Colossus").transform; sp.SetParent(root, false);
            w.SerpentRoot = sp;
            var serpRig = VaelMoraSerpentRig.Build(sp, w);
            if (VaelMoraSerpentModel.Attach(serpRig) != null) w.PlaceholderLog.Add("boss_serpente_tres_cabecas: modelo real boss_serpente_cosmica (IK estabilizado sobre o rig de gameplay)");
        }

        private static Mesh _serpentCavernInnerMesh;
        private static Mesh _serpentCavernOuterMesh;
        private static Mesh _serpentCavernFacadeMesh;
        private static Material _serpentCavernRockMat;
        private static Texture2D _serpentGodRayTex;
        private static Material _serpentGodRayMat;

        private static void BuildSerpentGreatCavern(Transform arch, Material bronzeTrim, Material darkStone, Material carvedStone)
        {
            var cavernRoot = new GameObject("SerpentCavern_GreatGrotto").transform;
            cavernRoot.SetParent(arch, false);

            var rockMat = GetOrCreateSerpentCavernRockMaterial();

            // 1) Casca interna esculpida colossal (paredes de rocha + abóbada de 138 m + claraboia natural + túnel oeste)
            var innerGo = new GameObject("SerpentCavern_InnerVault");
            innerGo.transform.SetParent(cavernRoot, false);
            innerGo.AddComponent<MeshFilter>().sharedMesh = GetOrCreateSerpentCavernVaultMesh(outerShell: false);
            var innerMr = innerGo.AddComponent<MeshRenderer>();
            innerMr.sharedMaterial = rockMat;
            innerMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.TwoSided;
            innerMr.receiveShadows = true;

            // 2) Maciço rochoso externo (montanha colossal de basalto de 154 m envolvendo o covil inteiro)
            var outerGo = new GameObject("SerpentCavern_OuterMountain");
            outerGo.transform.SetParent(cavernRoot, false);
            outerGo.AddComponent<MeshFilter>().sharedMesh = GetOrCreateSerpentCavernVaultMesh(outerShell: true);
            var outerMr = outerGo.AddComponent<MeshRenderer>();
            outerMr.sharedMaterial = rockMat;
            outerMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            outerMr.receiveShadows = true;

            // 3) Fachada rochosa Sul monumental (lz = -82..-78) fechando a boca da montanha com grande portal escavado de 24×26 m
            var facadeGo = new GameObject("SerpentCavern_SouthMountainFacade");
            facadeGo.transform.SetParent(cavernRoot, false);
            facadeGo.AddComponent<MeshFilter>().sharedMesh = GetOrCreateSerpentCavernSouthFacadeMesh();
            var facadeMr = facadeGo.AddComponent<MeshRenderer>();
            facadeMr.sharedMaterial = rockMat;
            facadeMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            facadeMr.receiveShadows = true;

            // 4) Grande Arco de Pedra Esculpida na Entrada Sul + Cipós Musgosos (túnel de 11 m de espessura!)
            BuildCavernPortalArchway(cavernRoot, "Cavern_SouthPortalArch", new Vector3(0f, 0f, -79.5f), 0f,
                openingHalfW: 12.0f, jambH: 15.0f, archRadius: 12.0f, depth: 11.0f, carvedStone, darkStone, bronzeTrim, addVines: true);

            // 5) Arco de Pedra do Túnel Oeste (atravessa toda a espessura da montanha até a caverna, recebendo Atalho Leste do Templo em lz = +15,5)
            BuildCavernPortalArchway(cavernRoot, "Cavern_WestPortalArch", new Vector3(-66.5f, 0f, 15.5f), 90f,
                openingHalfW: 8.6f, jambH: 10.5f, archRadius: 8.6f, depth: 18.0f, carvedStone, darkStone, bronzeTrim, addVines: true);

            // 6) Estalactites monumentais (34 formações pendendo de 16–32 m ao longo de toda a abóbada de 198 m!)
            var stalRoot = new GameObject("Cavern_Stalactites").transform;
            stalRoot.SetParent(cavernRoot, false);
            var stalMat = LitPbr("serp_cavern_stalactite_pbr", "Textures/PBR/mat_basalt_ore", new Color(0.20f, 0.22f, 0.25f), new Vector2(1.5f, 3f), 0.22f, 0.08f, 1.30f);
            var stalCoords = new[]
            {
                new Vector4(-36f, 102f, -64f, 22f), new Vector4( 37f, 101f, -62f, 21f),
                new Vector4(-18f, 108f, -54f, 19f), new Vector4( 19f, 107f, -52f, 20f),
                new Vector4(-44f,  96f, -44f, 24f), new Vector4( 45f,  95f, -42f, 23f),
                new Vector4(-28f, 118f, -34f, 22f), new Vector4( 29f, 117f, -32f, 21f),
                new Vector4(-46f, 102f, -22f, 26f), new Vector4( 47f, 101f, -20f, 25f),
                new Vector4(-30f, 124f,  -8f, 24f), new Vector4( 31f, 123f,  -6f, 23f),
                new Vector4(-48f, 104f,   6f, 26f), new Vector4( 49f, 103f,   8f, 25f),
                new Vector4(-32f, 128f,  22f, 26f), new Vector4( 33f, 127f,  24f, 25f),
                new Vector4(-48f, 110f,  40f, 28f), new Vector4( 49f, 109f,  42f, 27f),
                new Vector4(-36f, 126f,  58f, 26f), new Vector4( 37f, 125f,  60f, 25f),
                new Vector4(-30f, 122f,  76f, 24f), new Vector4( 31f, 121f,  78f, 23f),
                new Vector4(-12f, 128f,  86f, 22f), new Vector4( 14f, 127f,  88f, 21f),
                new Vector4(  0f, 104f, -66f, 18f), new Vector4( -4f, 114f, -40f, 20f),
                new Vector4(  6f, 122f, -18f, 18f), new Vector4(-52f,  84f, -54f, 22f),
                new Vector4( 53f,  83f, -52f, 21f), new Vector4(-54f,  82f, -12f, 24f),
                new Vector4( 55f,  81f, -10f, 23f), new Vector4(-54f,  84f,  26f, 24f),
                new Vector4( 55f,  83f,  28f, 23f), new Vector4(  0f, 124f,  94f, 20f),
            };
            for (int i = 0; i < stalCoords.Length; i++)
            {
                var sc = stalCoords[i];
                float len = sc.w;
                float r = 2.4f + (i % 3) * 0.95f;
                Sculpt(PrimitiveType.Cylinder, "Stalactite_" + i, stalRoot,
                    new Vector3(sc.x, sc.y - len * 0.45f, sc.z),
                    new Vector3(r * 2f, len * 0.5f, r * 1.85f),
                    stalMat, false, Quaternion.Euler((i % 3 - 1) * 5f, i * 37f, (i % 2 == 0 ? 4f : -4f)));
                Sculpt(PrimitiveType.Capsule, "StalactiteTip_" + i, stalRoot,
                    new Vector3(sc.x, sc.y - len * 0.92f, sc.z),
                    new Vector3(r * 1.15f, len * 0.28f, r * 1.15f),
                    stalMat, false, Quaternion.Euler(0f, i * 41f, 0f));
            }

            // 7) Paredões rochosos colossais + Contrafortes de 32–52 m + Estalagmites + Cristais Bioluminescentes (imersão 100% subterrânea!)
            var buttRoot = new GameObject("Cavern_RockButtresses").transform;
            buttRoot.SetParent(cavernRoot, false);
            var crystalGlowMat = Crystal("serp_cavern_crystal_emerald", new Color(0.16f, 0.92f, 0.62f), new Color(0.28f, 1.55f, 0.95f));
            var buttZ = new[] { -68f, -54f, -40f, -26f, -12f, 0f, 28f, 44f, 60f, 76f };
            for (int i = 0; i < buttZ.Length; i++)
            {
                float bz = buttZ[i];
                for (int side = -1; side <= 1; side += 2)
                {
                    if (side < 0 && bz >= 4f && bz <= 26f) continue; // mantém o Túnel Oeste livre
                    float bx = side * (bz > 38f ? 62.5f : 59.5f);
                    float bh = bz > 38f ? 52f : 36f + (i % 3) * 7f;
                    Sculpt(PrimitiveType.Cube, $"RockButtress_{(side < 0 ? "W" : "E")}_{i}", buttRoot,
                        new Vector3(bx, bh * 0.46f, bz),
                        new Vector3(11.5f, bh, 14.5f),
                        stalMat, false, Quaternion.Euler((i % 2 == 0 ? 5f : -4f), side * 12f, side * -11f));

                    // Estalagmite rochosa + aglomerado de cristal esmeralda na base da parede da caverna
                    float sx = side * 52.5f;
                    float sh = 4.2f + (i % 3) * 2.4f;
                    Sculpt(PrimitiveType.Capsule, $"Stalagmite_{(side < 0 ? "W" : "E")}_{i}", buttRoot,
                        new Vector3(sx, sh * 0.44f, bz + (side * 3.2f)),
                        new Vector3(2.4f + (i % 2) * 0.8f, sh * 0.55f, 2.2f),
                        stalMat, true, Quaternion.Euler(0f, i * 29f, side * -6f));
                    if (i % 2 == 0 && bz < 36f)
                    {
                        Sculpt(PrimitiveType.Cube, $"CavernCrystal_{(side < 0 ? "W" : "E")}_{i}", buttRoot,
                            new Vector3(sx - side * 1.4f, 1.4f, bz + (side * 1.1f)),
                            new Vector3(0.75f, 2.8f + (i % 3) * 0.7f, 0.75f),
                            crystalGlowMat, false, Quaternion.Euler(14f, i * 47f, side * 18f));
                    }
                }
            }
            // Arcos rochosos naturais atravessando o alto da caverna (sensação claustrofóbica e épica de teto subterrâneo)
            foreach (float ribZ in new[] { -62f, -38f, -14f, 14f })
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    Sculpt(PrimitiveType.Cube, $"CavernCeilingRib_{(side < 0 ? "W" : "E")}_{ribZ:F0}", buttRoot,
                        new Vector3(side * 42f, 52f, ribZ),
                        new Vector3(26f, 7.5f, 7.2f),
                        stalMat, false, Quaternion.Euler(0f, 0f, side * -44f));
                }
            }

            // 8) Raios de Luz Volumétricos descendo da Claraboia Natural direto sobre a Serpente e o Altar (como Video_Serpent_Intro.mp4!)
            BuildCavernSkylightGodRays(cavernRoot);

            // 8b) Sistema AAA unificado de Feixes Diagonais Multi-Raios sobre todas as 8 poças, Névoas Esmeralda & Violeta,
            //     12 Braseiros / Tochas quentes com halos no piso e campos de Vaga-lumes/Esporos cobrindo toda a Grande Caverna!
            var poolLocals = new Vector3[SerpentCavernPoolSpecs.Length];
            for (int i = 0; i < SerpentCavernPoolSpecs.Length; i++)
                poolLocals[i] = new Vector3(SerpentCavernPoolSpecs[i].lx, SerpentCavernWaterY, SerpentCavernPoolSpecs[i].lz);
            PlanetDiscover.Presentation.Environment.CavernAtmosphereVfxController.BuildForVaelMoraSerpentCavern(cavernRoot, poolLocals);

            // 9) Iluminação cinematográfica 3-tons da Grande Caverna (feixe solar principal pela claraboia + rebatimento violeta-índigo/esmeralda nas abóbadas)
            var skySpot = new GameObject("Cavern_SkylightSpotLight").AddComponent<Light>();
            skySpot.transform.SetParent(cavernRoot, false);
            skySpot.transform.localPosition = new Vector3(-12f, 134f, 34f);
            skySpot.transform.localRotation = Quaternion.LookRotation(new Vector3(12f, -92f, 18f).normalized, Vector3.up);
            skySpot.type = LightType.Spot;
            skySpot.spotAngle = 68f;
            skySpot.innerSpotAngle = 38f;
            skySpot.range = 205f;
            skySpot.intensity = 26f;
            skySpot.color = new Color(0.96f, 0.98f, 0.84f);

            var fillPositions = new[]
            {
                new Vector3(-36f, 28f, -54f), new Vector3( 36f, 28f, -54f),
                new Vector3(-38f, 30f, -18f), new Vector3( 38f, 30f, -18f),
                new Vector3(-42f, 40f,  34f), new Vector3( 42f, 40f,  34f),
            };
            for (int i = 0; i < fillPositions.Length; i++)
            {
                var fl = new GameObject("Cavern_RockFillLight_" + i).AddComponent<Light>();
                fl.transform.SetParent(cavernRoot, false);
                fl.transform.localPosition = fillPositions[i];
                fl.type = LightType.Point;
                fl.range = 82f;
                fl.intensity = 3.1f;
                // Alterna rebatimento místico violeta-índigo nas rochas com brilho esmeralda das poças
                fl.color = (i % 2 == 0)
                    ? new Color(0.46f, 0.34f, 0.84f)
                    : new Color(0.24f, 0.74f, 0.60f);
            }

            // 10) Contenção física silenciosa ao redor de toda a Grande Caverna (paredes L/O, sul fora do portal e fundo da abside)
            Hidden(Sculpt(PrimitiveType.Cube, "Cavern_BackCliff_Collider", cavernRoot, new Vector3(0f, 22f, 108f), new Vector3(132f, 44f, 6f), null, true));
            Hidden(Sculpt(PrimitiveType.Cube, "Cavern_ApseWallW_Collider", cavernRoot, new Vector3(-62f, 22f, 74f), new Vector3(6f, 44f, 72f), null, true));
            Hidden(Sculpt(PrimitiveType.Cube, "Cavern_ApseWallE_Collider", cavernRoot, new Vector3( 62f, 22f, 74f), new Vector3(6f, 44f, 72f), null, true));
            Hidden(Sculpt(PrimitiveType.Cube, "Cavern_HallWallE_Collider", cavernRoot, new Vector3( 59f, 22f, -18f), new Vector3(5f, 44f, 118f), null, true));
            Hidden(Sculpt(PrimitiveType.Cube, "Cavern_HallWallW_South_Collider", cavernRoot, new Vector3(-59f, 22f, -35f), new Vector3(5f, 44f, 82f), null, true));
            Hidden(Sculpt(PrimitiveType.Cube, "Cavern_HallWallW_North_Collider", cavernRoot, new Vector3(-59f, 22f,  33f), new Vector3(5f, 44f, 16f), null, true));
            Hidden(Sculpt(PrimitiveType.Cube, "Cavern_SouthFacadeL_Collider", cavernRoot, new Vector3(-37f, 22f, -77f), new Vector3(48f, 44f, 5f), null, true));
            Hidden(Sculpt(PrimitiveType.Cube, "Cavern_SouthFacadeR_Collider", cavernRoot, new Vector3( 37f, 22f, -77f), new Vector3(48f, 44f, 5f), null, true));
        }

        public const float SerpentCavernWaterY = 0.044f;

        /// <summary>
        /// 8 poças rasas de água subterrânea distribuídas em depressões úmidas da Grande Caverna da Serpente
        /// (lx, lz, radiusX, radiusZ, yawDeg) — 100% fora do Altar central, com 1 material compartilhado ultra-leve.
        /// </summary>
        private static readonly (float lx, float lz, float rx, float rz, float yaw)[] SerpentCavernPoolSpecs =
        {
            (-25f, -58f, 11.5f,  8.5f,  18f), // Entrada Oeste logo após o Portal Sul
            ( 26f, -55f, 10.5f,  8.0f, -22f), // Entrada Leste
            (-42f, -32f, 10.0f, 13.5f,  12f), // Nave Oeste sob as estalactites
            ( 42f, -26f, 10.5f, 13.0f, -14f), // Nave Leste
            (-26f, -14f,  9.0f,  8.0f,  28f), // Bacia úmida sudoeste
            (-40f,  15f,  9.5f,  7.5f,  -8f), // Infiltração do Túnel Oeste
            ( 38f,  18f, 10.0f,  8.5f,  24f), // Transepto Leste
            ( 25f,  31f,  9.5f,  7.0f, -19f), // Flanco Leste rumo ao Trono da Serpente
        };

        /// <summary>Retorna true quando <paramref name="worldPos"/> está sobre alguma poça rasa de água dentro da Grande Caverna da Serpente (para wakes nos pés).</summary>
        public static bool IsPointInSerpentCavernWater(Vector3 worldPos, out float surfaceY)
        {
            surfaceY = SerpentCavernWaterY;
            if (worldPos.y > 1.25f) return false;
            var loc = VaelMoraLayout.WorldToSerpentLocal(new VmVec2(worldPos.x, worldPos.z));
            for (int i = 0; i < SerpentCavernPoolSpecs.Length; i++)
            {
                var p = SerpentCavernPoolSpecs[i];
                float dx = (loc.X - p.lx) / Mathf.Max(1f, p.rx);
                float dz = (loc.Z - p.lz) / Mathf.Max(1f, p.rz);
                if (dx * dx + dz * dz <= 0.92f)
                    return true;
            }
            return false;
        }

        private static void BuildSerpentCavernWaterPools(Transform arch)
        {
            var poolsRoot = new GameObject("SerpentCavern_WaterPools").transform;
            poolsRoot.SetParent(arch, false);

            var waterMat = RealisticWaterSurfaceLibrary.CreateWaterMaterial(
                RealisticWaterPreset.CavernDampEmerald,
                "VM_SerpentCavern_ShallowWater",
                useUvEdgeFallback: true);
            var wetUnderlayMat = RealisticWaterSurfaceLibrary.CreateCavernWetStoneUnderlayMaterial("VM_SerpentCavern_WetRockRim");

            for (int i = 0; i < SerpentCavernPoolSpecs.Length; i++)
            {
                var sp = SerpentCavernPoolSpecs[i];
                RealisticWaterSurfaceLibrary.SpawnCavernWaterPool(
                    poolsRoot,
                    "CavernWaterPool_" + i,
                    new Vector3(sp.lx, SerpentCavernWaterY, sp.lz),
                    sp.yaw,
                    sp.rx,
                    sp.rz,
                    waterMat,
                    wetUnderlayMat);
            }

            // Gotas finas caindo lentamente das estalactites sobre as poças (máx. 14 partículas — <0,01 ms!)
            RealisticWaterSurfaceLibrary.CreateCavernWaterDripFX(
                poolsRoot,
                "Cavern_WaterDrips_FX",
                new Vector3(0f, 28f, -18f),
                new Vector3(88f, 0.5f, 92f),
                new Color(0.68f, 0.88f, 0.82f, 0.42f),
                maxParticles: 14);
        }

        private static void BuildCavernPortalArchway(
            Transform parent, string name, Vector3 localPos, float localYaw,
            float openingHalfW, float jambH, float archRadius, float depth,
            Material carvedStone, Material darkStone, Material bronzeTrim, bool addVines)
        {
            var root = new GameObject(name).transform;
            root.SetParent(parent, false);
            root.localPosition = localPos;
            root.localRotation = Quaternion.Euler(0f, localYaw, 0f);

            // Ombreiras monumentais de pedra esculpida (colisores sólidos apenas nas colunas laterais — o vão central fica 100% livre!)
            float jambW = 3.2f;
            for (int s = -1; s <= 1; s += 2)
            {
                Sculpt(PrimitiveType.Cube, s < 0 ? "ArchJamb_L" : "ArchJamb_R", root,
                    new Vector3(s * (openingHalfW + jambW * 0.5f), jambH * 0.5f, 0f),
                    new Vector3(jambW, jambH, depth), carvedStone, true);
                Sculpt(PrimitiveType.Cube, s < 0 ? "ArchBase_L" : "ArchBase_R", root,
                    new Vector3(s * (openingHalfW + jambW * 0.5f), 0.75f, 0f),
                    new Vector3(jambW + 0.8f, 1.5f, depth + 0.8f), darkStone, false);
                Sculpt(PrimitiveType.Cube, s < 0 ? "ArchCapital_L" : "ArchCapital_R", root,
                    new Vector3(s * (openingHalfW + jambW * 0.5f), jambH + 0.45f, 0f),
                    new Vector3(jambW + 0.9f, 1.1f, depth + 0.9f), bronzeTrim, false);
            }

            // 11 Aduelas radiais formando o arco monumental de pedra esculpida + chave central em bronze
            const int segs = 11;
            float ringR = archRadius + 1.35f;
            float arcStep = Mathf.PI / segs;
            float blockLen = ringR * arcStep * 1.18f;
            for (int i = 0; i < segs; i++)
            {
                float a = (i + 0.5f) * arcStep; // 0 (direita) → π (esquerda)
                float x = Mathf.Cos(a) * ringR;
                float y = jambH + Mathf.Sin(a) * ringR;
                bool keystone = i == segs / 2;
                float thick = keystone ? 3.5f : 2.65f;
                float d = keystone ? depth + 0.7f : depth;
                float rotZ = (a - Mathf.PI * 0.5f) * Mathf.Rad2Deg;
                Sculpt(PrimitiveType.Cube, keystone ? "Arch_Keystone" : "Arch_Voussoir_" + i, root,
                    new Vector3(x, y, 0f),
                    new Vector3(blockLen, thick, d),
                    keystone ? bronzeTrim : (i % 2 == 0 ? carvedStone : darkStone),
                    false, Quaternion.Euler(0f, 0f, rotZ));
            }
            // Cornija esculpida unindo o topo do arco à rocha da montanha
            Sculpt(PrimitiveType.Cube, "Arch_BrowCornice", root,
                new Vector3(0f, jambH + ringR + 2.2f, 0f),
                new Vector3((openingHalfW + jambW + 2.5f) * 2f, 2.2f, depth + 1.0f),
                darkStone, false);

            if (!addVines) return;
            var vineMat = Lit("cavern_hanging_vine", new Color(0.11f, 0.24f, 0.13f), 0.22f, 0f, new Color(0.02f, 0.06f, 0.03f));
            var vineAngles = new[] { 0.22f, 0.34f, 0.42f, 0.56f, 0.65f, 0.74f, 0.82f };
            for (int i = 0; i < vineAngles.Length; i++)
            {
                float a = vineAngles[i] * Mathf.PI;
                float vx = Mathf.Cos(a) * (archRadius - 0.15f);
                float vy = jambH + Mathf.Sin(a) * (archRadius - 0.15f);
                for (int face = -1; face <= 1; face += 2)
                {
                    float len = 3.2f + ((i * 3 + (face > 0 ? 2 : 0)) % 5) * 1.15f;
                    Sculpt(PrimitiveType.Capsule, $"ArchVine_{i}_{(face > 0 ? "In" : "Out")}", root,
                        new Vector3(vx + face * 0.35f, vy - len * 0.5f, face * (depth * 0.46f)),
                        new Vector3(0.24f, len * 0.5f, 0.24f),
                        vineMat, false, Quaternion.Euler(0f, 0f, (i % 2 == 0 ? 4f : -4f)));
                }
            }
        }

        private static void BuildCavernSkylightGodRays(Transform cavernRoot)
        {
            var raysRoot = new GameObject("Cavern_GodRays").transform;
            raysRoot.SetParent(cavernRoot, false);
            var rayMat = GetOrCreateCavernGodRayMaterial();

            // 5 feixes volumétricos inclinados da claraboia natural até a Serpente e o Altar (cada feixe com 2 planos cruzados)
            var raySpecs = new[]
            {
                // (topX, topZ, botX, botZ, width)
                new Vector4(-11f, 28f,  -2f, 44f),
                new Vector4( -5f, 34f,   4f, 50f),
                new Vector4(  1f, 38f,  10f, 54f),
                new Vector4( -8f, 20f,   0f, 30f),
                new Vector4(  6f, 26f,  15f, 42f),
            };
            float[] widths = { 16f, 20f, 15f, 14f, 13f };
            var quadMesh = GetOrCreateUnitQuadMesh();

            for (int i = 0; i < raySpecs.Length; i++)
            {
                var top = new Vector3(raySpecs[i].x, 102f, raySpecs[i].y);
                var bot = new Vector3(raySpecs[i].z, 4f, raySpecs[i].w);
                Vector3 span = top - bot;
                Vector3 mid = (top + bot) * 0.5f;
                float len = span.magnitude;
                Vector3 upDir = span / Mathf.Max(0.01f, len);

                for (int plane = 0; plane < 2; plane++)
                {
                    var go = new GameObject($"Cavern_GodRay_{i}_{plane}");
                    go.transform.SetParent(raysRoot, false);
                    go.transform.localPosition = mid;
                    Vector3 refSide = plane == 0 ? Vector3.right : Vector3.forward;
                    Vector3 fwd = Vector3.Cross(refSide, upDir).normalized;
                    go.transform.localRotation = Quaternion.LookRotation(fwd, upDir);
                    go.transform.localScale = new Vector3(widths[i], len, 1f);
                    go.AddComponent<MeshFilter>().sharedMesh = quadMesh;
                    var mr = go.AddComponent<MeshRenderer>();
                    mr.sharedMaterial = rayMat;
                    mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    mr.receiveShadows = false;
                }
            }

            // Partículas sutis de poeira/cinzas luminosas flutuando no feixe da claraboia (máscara circular orgânica)
            var dust = new GameObject("Cavern_SunbeamDust_FX");
            dust.transform.SetParent(raysRoot, false);
            dust.transform.localPosition = new Vector3(0f, 32f, 36f);
            var ps = dust.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(6.5f, 11.0f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.28f, 0.85f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.95f, 0.96f, 0.80f, 0.34f),
                new Color(0.65f, 0.98f, 0.86f, 0.22f));
            main.maxParticles = 160;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            var em = ps.emission; em.rateOverTime = 16f;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(36f, 54f, 44f);
            var vel = ps.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.Local;
            vel.x = new ParticleSystem.MinMaxCurve(-0.25f, 0.45f);
            vel.y = new ParticleSystem.MinMaxCurve(-0.85f, -0.25f);
            vel.z = new ParticleSystem.MinMaxCurve(-0.25f, 0.35f);
            var col = ps.colorOverLifetime; col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.22f), new GradientAlphaKey(0.9f, 0.72f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;
            var pr = dust.GetComponent<ParticleSystemRenderer>();
            pr.sharedMaterial = SoftParticle("cavern_sunbeam_dust", Color.white, softness: 2.0f, bubbleStyle: false);
            pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            pr.receiveShadows = false;
            ps.Play();
        }

        private static Mesh GetOrCreateUnitQuadMesh()
        {
            if (_envQuad != null) return _envQuad;
            _envQuad = new Mesh { name = "glob_env_quad" };
            _envQuad.vertices = new[] { new Vector3(-0.5f, -0.5f, 0), new Vector3(0.5f, -0.5f, 0), new Vector3(0.5f, 0.5f, 0), new Vector3(-0.5f, 0.5f, 0) };
            _envQuad.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
            _envQuad.colors = new[] { Color.white, Color.white, Color.white, Color.white };
            _envQuad.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            _envQuad.RecalculateNormals();
            _envQuad.RecalculateBounds();
            return _envQuad;
        }

        private static Material GetOrCreateCavernGodRayMaterial()
        {
            if (_serpentGodRayMat != null) return _serpentGodRayMat;

            // Prefere o novo shader procedural volumétrico multi-raios com Fresnel + depth-soft!
            var volSh = Resources.Load<Shader>(PlanetDiscover.Presentation.Environment.CavernAtmosphereVfxController.GodRayShaderResource)
                     ?? Shader.Find(PlanetDiscover.Presentation.Environment.CavernAtmosphereVfxController.GodRayShaderName);
            if (volSh != null)
            {
                var vm = new Material(volSh) { name = "VM_SerpentCavern_GodRay_Volumetric", renderQueue = 3045 };
                vm.SetColor("_Color", new Color(0.76f, 1.00f, 0.80f, 1f));
                vm.SetColor("_SecondaryColor", new Color(1.00f, 0.96f, 0.78f, 1f));
                vm.SetFloat("_Intensity", 0.78f);
                vm.SetFloat("_StreakCount", 3.6f);
                vm.SetFloat("_StreakContrast", 0.62f);
                vm.SetFloat("_EdgePower", 1.75f);
                vm.SetFloat("_DustAmount", 0.68f);
                vm.SetFloat("_SoftDepth", 4.5f);
                _serpentGodRayMat = vm;
                return _serpentGodRayMat;
            }

            if (_serpentGodRayTex == null)
            {
                const int N = 128;
                _serpentGodRayTex = new Texture2D(N, N, TextureFormat.RGBA32, false)
                {
                    name = "VM_CavernGodRayTex",
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Bilinear
                };
                var px = new Color[N * N];
                for (int y = 0; y < N; y++)
                {
                    float v = y / (float)(N - 1); // 0 = base perto do chão, 1 = topo na claraboia
                    float vFade = Mathf.SmoothStep(0f, 0.38f, v) * Mathf.SmoothStep(1f, 0.80f, v);
                    for (int x = 0; x < N; x++)
                    {
                        float u = x / (float)(N - 1);
                        float bell = Mathf.Pow(Mathf.Sin(u * Mathf.PI), 2.2f);
                        float streak = 0.72f + 0.28f * Mathf.PerlinNoise(u * 9.5f + 2.3f, v * 1.4f + 0.7f);
                        float a = Mathf.Clamp01(bell * vFade * streak);
                        px[y * N + x] = new Color(1f, 1f, 1f, a);
                    }
                }
                _serpentGodRayTex.SetPixels(px);
                _serpentGodRayTex.Apply(false, true);
            }
            var sh = Resources.Load<Shader>(TreeVfx.ShaderResource) ?? Shader.Find("PlanetDiscover/VFX/TreeSprite");
            if (sh != null)
            {
                var m = new Material(sh) { name = "VM_SerpentCavern_GodRay", renderQueue = 3045 };
                m.SetTexture("_MainTex", _serpentGodRayTex);
                m.SetColor("_TintColor", new Color(0.86f, 0.94f, 0.84f, 0.26f));
                m.SetFloat("_Intensity", 0.72f);
                m.SetFloat("_Peak", 1.25f);
                m.SetFloat("_Additive", 1f);
                m.SetFloat("_Fade", 1f);
                m.SetFloat("_UVScale", 1f);
                _serpentGodRayMat = m;
            }
            else
            {
                _serpentGodRayMat = Transparent("serp_cavern_godray_fb", new Color(0.86f, 0.94f, 0.84f, 0.14f), new Color(0.55f, 0.65f, 0.55f));
            }
            return _serpentGodRayMat;
        }

        private static Material GetOrCreateSerpentCavernRockMaterial()
        {
            if (_serpentCavernRockMat != null && _serpentCavernRockMat.shader != null) return _serpentCavernRockMat;
            var sh = Resources.Load<Shader>("Shaders/VaelMoraMap/PD_VaelMoraAbyssRockAAA")
                  ?? Shader.Find("PlanetDiscover/VaelMora/PD_VaelMoraAbyssRockAAA")
                  ?? Shader.Find("Universal Render Pipeline/Lit")
                  ?? LitShader;
            var m = new Material(sh) { name = "VM_SerpentCavern_Rock" };
            var basalt = Resources.Load<Texture2D>("Textures/PBR/mat_basalt_ore") ?? Resources.Load<Texture2D>("Textures/PBR/ground_rock");
            var basaltN = Resources.Load<Texture2D>("Textures/PBR/mat_basalt_ore_normal") ?? Resources.Load<Texture2D>("Textures/PBR/ground_rock_normal");
            var stone = Resources.Load<Texture2D>("Textures/VaelMoraMap/T_Map_Layer_stone") ?? Resources.Load<Texture2D>("Textures/PBR/ground_rock") ?? basalt;
            var stoneN = Resources.Load<Texture2D>("Textures/VaelMoraMap/T_Map_Layer_stone_N") ?? Resources.Load<Texture2D>("Textures/PBR/ground_rock_normal") ?? basaltN;
            var sand = Resources.Load<Texture2D>("Textures/VaelMoraMap/T_Map_Layer_sand") ?? stone;
            var sandN = Resources.Load<Texture2D>("Textures/VaelMoraMap/T_Map_Layer_sand_N") ?? stoneN;
            var moss = Resources.Load<Texture2D>("Textures/VaelMoraMap/T_Map_Layer_moss") ?? stone;
            var mossN = Resources.Load<Texture2D>("Textures/VaelMoraMap/T_Map_Layer_moss_N") ?? stoneN;

            if (basalt != null && m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", basalt);
            if (basalt != null && m.HasProperty("_MainTex")) m.SetTexture("_MainTex", basalt);

            if (sh != null && sh.name == "PlanetDiscover/VaelMora/PD_VaelMoraAbyssRockAAA")
            {
                // Contraste mineral ardósia-violeta triplanar (sem Particles/Lit preto, sem cáusticas subaquáticas na montanha seca)
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", new Color(1.12f, 1.06f, 1.24f, 1f));
                if (basalt != null && m.HasProperty("_Layer0Map")) m.SetTexture("_Layer0Map", basalt);
                if (basaltN != null && m.HasProperty("_Layer0Normal")) m.SetTexture("_Layer0Normal", basaltN);
                if (m.HasProperty("_Layer0Tint")) m.SetColor("_Layer0Tint", new Color(0.40f, 0.37f, 0.48f, 1f));
                if (m.HasProperty("_Layer0Scale")) m.SetFloat("_Layer0Scale", 8.5f);
                if (m.HasProperty("_Layer0Smoothness")) m.SetFloat("_Layer0Smoothness", 0.26f);

                if (stone != null && m.HasProperty("_Layer1Map")) m.SetTexture("_Layer1Map", stone);
                if (stoneN != null && m.HasProperty("_Layer1Normal")) m.SetTexture("_Layer1Normal", stoneN);
                if (m.HasProperty("_Layer1Tint")) m.SetColor("_Layer1Tint", new Color(0.34f, 0.33f, 0.40f, 1f));
                if (m.HasProperty("_Layer1Scale")) m.SetFloat("_Layer1Scale", 7.2f);
                if (m.HasProperty("_Layer1Smoothness")) m.SetFloat("_Layer1Smoothness", 0.22f);

                if (sand != null && m.HasProperty("_Layer2Map")) m.SetTexture("_Layer2Map", sand);
                if (sandN != null && m.HasProperty("_Layer2Normal")) m.SetTexture("_Layer2Normal", sandN);
                if (m.HasProperty("_Layer2Tint")) m.SetColor("_Layer2Tint", new Color(0.30f, 0.30f, 0.32f, 1f));
                if (m.HasProperty("_Layer2Scale")) m.SetFloat("_Layer2Scale", 9.0f);
                if (m.HasProperty("_Layer2Smoothness")) m.SetFloat("_Layer2Smoothness", 0.18f);

                if (moss != null && m.HasProperty("_Layer3Map")) m.SetTexture("_Layer3Map", moss);
                if (mossN != null && m.HasProperty("_Layer3Normal")) m.SetTexture("_Layer3Normal", mossN);
                if (m.HasProperty("_Layer3Tint")) m.SetColor("_Layer3Tint", new Color(0.22f, 0.34f, 0.28f, 1f));
                if (m.HasProperty("_Layer3Scale")) m.SetFloat("_Layer3Scale", 6.5f);
                if (m.HasProperty("_Layer3Smoothness")) m.SetFloat("_Layer3Smoothness", 0.24f);

                if (m.HasProperty("_NormalStrength")) m.SetFloat("_NormalStrength", 1.35f);
                if (m.HasProperty("_TriplanarSharpness")) m.SetFloat("_TriplanarSharpness", 4.0f);
                if (m.HasProperty("_WetSmoothnessBoost")) m.SetFloat("_WetSmoothnessBoost", 0.06f);
                if (m.HasProperty("_CausticsIntensity")) m.SetFloat("_CausticsIntensity", 0.0f);
                if (m.HasProperty("_BioRimColor")) m.SetColor("_BioRimColor", new Color(0.24f, 0.62f, 0.56f, 1f));
                if (m.HasProperty("_BioRimPower")) m.SetFloat("_BioRimPower", 3.6f);
                if (m.HasProperty("_BioRimIntensity")) m.SetFloat("_BioRimIntensity", 0.14f);
                if (m.HasProperty("_BioVeinIntensity")) m.SetFloat("_BioVeinIntensity", 0.04f);
                if (m.HasProperty("_DepthRefY")) m.SetFloat("_DepthRefY", -10f);
                if (m.HasProperty("_DepthFadeDistance")) m.SetFloat("_DepthFadeDistance", 120f);
                if (m.HasProperty("_DepthTintStrength")) m.SetFloat("_DepthTintStrength", 0.0f);
            }
            else
            {
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", new Color(0.42f, 0.39f, 0.48f, 1f));
                if (basaltN != null && m.HasProperty("_BumpMap"))
                {
                    m.SetTexture("_BumpMap", basaltN);
                    if (m.HasProperty("_BumpScale")) m.SetFloat("_BumpScale", 1.45f);
                    m.EnableKeyword("_NORMALMAP");
                }
                if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.26f);
                if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0.08f);
                if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 0f);
            }
            _serpentCavernRockMat = m;
            return m;
        }

        private static bool IsInCavernSkylight(float lx, float lz, float y)
        {
            if (y < 104f) return false;
            float cx = 0f, cz = 37f;
            float dx = (lx - cx) / 24f;
            float dz = (lz - cz) / 28f;
            float ang = Mathf.Atan2(dz, dx);
            float jag = 0.84f + 0.28f * Mathf.PerlinNoise(Mathf.Cos(ang) * 2.2f + 5.1f, Mathf.Sin(ang) * 2.2f + 9.3f);
            return (dx * dx + dz * dz) < jag * jag;
        }

        private static bool IsInCavernWestTunnel(float lx, float lz, float y)
        {
            if (lx > -42f || y > 21.0f) return false;
            float dz = (lz - 15.5f) / 10.5f;
            if (Mathf.Abs(dz) >= 1f) return false;
            if (y <= 12.0f) return true;
            float dy = (y - 12.0f) / 9.0f;
            return dz * dz + dy * dy < 1f;
        }

        private static bool IsInCavernSouthMouth(float lx, float y)
        {
            float ax = Mathf.Abs(lx) / 12.2f;
            if (ax >= 1f) return false;
            if (y <= 15.0f) return true;
            float ay = (y - 15.0f) / 12.2f;
            return ax * ax + ay * ay < 1f;
        }

        private static Mesh GetOrCreateSerpentCavernVaultMesh(bool outerShell)
        {
            if (!outerShell && _serpentCavernInnerMesh != null) return _serpentCavernInnerMesh;
            if (outerShell && _serpentCavernOuterMesh != null) return _serpentCavernOuterMesh;

            const int NZ = 56;
            const int NT = 52;
            const float zStart = -80f;
            const float zEnd = 118f;
            int stride = NT + 1;
            int vCount = (NZ + 1) * stride;
            var verts = new Vector3[vCount];
            var uvs = new Vector2[vCount];
            var cols = new Color[vCount];

            for (int iz = 0; iz <= NZ; iz++)
            {
                float tz = iz / (float)NZ;
                float lz = Mathf.Lerp(zStart, zEnd, tz);

                // Largura: 63 m no salão colossal (envolve muralhas lx = ±56 e paredões rochosos!), abre para 69 m na abside e fecha em cúpula no fundo
                float apseBlend = Mathf.SmoothStep(24f, 54f, lz);
                float baseW = Mathf.Lerp(63.5f, 69.5f, apseBlend);
                float baseH = Mathf.Lerp(94f, 138f, Mathf.SmoothStep(-80f, -20f, lz));
                if (lz > 92f)
                {
                    float backT = Mathf.Clamp01((lz - 92f) / (zEnd - 92f));
                    float cap = Mathf.Cos(backT * Mathf.PI * 0.5f);
                    baseW *= cap;
                    baseH *= Mathf.Pow(cap, 0.85f);
                }
                if (outerShell)
                {
                    baseW += 15.0f;
                    baseH += 14.5f;
                }

                for (int it = 0; it <= NT; it++)
                {
                    float tt = it / (float)NT;
                    float theta = tt * Mathf.PI; // 0 = base leste, π/2 = topo da abóbada, π = base oeste
                    float cosT = Mathf.Cos(theta);
                    float sinT = Mathf.Sin(theta);

                    float crag = (Mathf.PerlinNoise(lz * 0.042f + 3.7f, tt * 7.2f + 1.9f) - 0.5f) * 8.4f
                               + (Mathf.PerlinNoise(lz * 0.11f + 11.1f, tt * 16.0f + 4.3f) - 0.5f) * 2.9f;
                    float strata = Mathf.Sin(sinT * 28f + lz * 0.065f) * 1.45f;
                    float radialNoise = (crag + strata) * Mathf.Sin(Mathf.Clamp01(sinT) * Mathf.PI * 0.85f + 0.15f);
                    if (lz < -72f) radialNoise *= 0.25f; // junta limpa com a fachada sul

                    float rW = Mathf.Max(0f, baseW + radialNoise);
                    float rH = Mathf.Max(0f, baseH + radialNoise * 0.72f);
                    float lx = cosT * rW;
                    float y = Mathf.Pow(Mathf.Max(0f, sinT), 0.78f) * rH;
                    if (it == 0 || it == NT) y = -2.5f; // mergulha abaixo do piso para nunca deixar fresta

                    int idx = iz * stride + it;
                    verts[idx] = new Vector3(lx, y, lz);
                    uvs[idx] = new Vector2(tt * 18f, tz * 24f);

                    // Cor de vértice: AO escuro e dramático no interior subterrâneo + brilho solar na borda da claraboia
                    float skyDist = Mathf.Sqrt(Mathf.Pow((lx - 0f) / 32f, 2f) + Mathf.Pow((lz - 37f) / 38f, 2f));
                    float skyRim = Mathf.Clamp01(1f - Mathf.Abs(skyDist - 0.92f) / 0.45f) * Mathf.SmoothStep(76f, 124f, y);
                    float ao = Mathf.Lerp(0.11f, 0.31f, Mathf.Clamp01(y / 128f));
                    float nCol = Mathf.PerlinNoise(lz * 0.055f + 7.2f, tt * 9.5f);
                    Color c;
                    if (outerShell)
                    {
                        float hFrac = Mathf.Clamp01(y / 145f);
                        c = Color.Lerp(new Color(0.19f, 0.20f, 0.22f), new Color(0.32f, 0.34f, 0.37f), hFrac) * (0.84f + 0.30f * nCol);
                    }
                    else
                    {
                        c = new Color(ao * 0.86f, ao * 0.98f, ao * 1.08f) * (0.80f + 0.36f * nCol);
                        c = Color.Lerp(c, new Color(0.64f, 0.72f, 0.62f), skyRim * 0.85f);
                    }
                    c.a = 1f;
                    cols[idx] = c;
                }
            }

            var tris = new List<int>(NZ * NT * 6);
            for (int iz = 0; iz < NZ; iz++)
            {
                for (int it = 0; it < NT; it++)
                {
                    int a = iz * stride + it;
                    int b = (iz + 1) * stride + it;
                    int c = iz * stride + (it + 1);
                    int d = (iz + 1) * stride + (it + 1);
                    Vector3 mid = (verts[a] + verts[b] + verts[c] + verts[d]) * 0.25f;
                    if (IsInCavernSkylight(mid.x, mid.z, mid.y)) continue;
                    if (IsInCavernWestTunnel(mid.x, mid.z, mid.y)) continue;
                    if (outerShell)
                    {
                        tris.Add(a); tris.Add(c); tris.Add(b);
                        tris.Add(b); tris.Add(c); tris.Add(d);
                    }
                    else
                    {
                        tris.Add(a); tris.Add(b); tris.Add(c);
                        tris.Add(b); tris.Add(d); tris.Add(c);
                    }
                }
            }

            var mesh = new Mesh { name = outerShell ? "VM_SerpentCavern_OuterMountain" : "VM_SerpentCavern_InnerVault", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.colors = cols;
            mesh.triangles = tris.ToArray();
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            if (outerShell) _serpentCavernOuterMesh = mesh; else _serpentCavernInnerMesh = mesh;
            return mesh;
        }

        private static Mesh GetOrCreateSerpentCavernSouthFacadeMesh()
        {
            if (_serpentCavernFacadeMesh != null) return _serpentCavernFacadeMesh;

            const int NX = 44;
            const int NY = 32;
            const float xMin = -80f, xMax = 80f;
            const float yMin = -2.5f, yMax = 112f;
            int stride = NX + 1;
            int faceVerts = (NY + 1) * stride;
            var verts = new Vector3[faceVerts * 2];
            var uvs = new Vector2[faceVerts * 2];
            var cols = new Color[faceVerts * 2];

            for (int f = 0; f < 2; f++)
            {
                bool inner = f == 1;
                float zBase = inner ? -78.2f : -83.4f;
                int vOff = f * faceVerts;
                for (int iy = 0; iy <= NY; iy++)
                {
                    float ty = iy / (float)NY;
                    float y = Mathf.Lerp(yMin, yMax, ty);
                    for (int ix = 0; ix <= NX; ix++)
                    {
                        float tx = ix / (float)NX;
                        float lx = Mathf.Lerp(xMin, xMax, tx);
                        float cragZ = (Mathf.PerlinNoise(tx * 8.0f + 2.1f, ty * 7.0f + 4.3f) - 0.5f) * 4.2f;
                        if (Mathf.Abs(lx) < 16f && y < 30f) cragZ *= 0.22f;
                        int idx = vOff + iy * stride + ix;
                        verts[idx] = new Vector3(lx, y, zBase + (inner ? cragZ * 0.5f : -Mathf.Abs(cragZ)));
                        uvs[idx] = new Vector2(tx * 16f, ty * 11f);
                        float hFrac = Mathf.Clamp01(y / 106f);
                        float nCol = Mathf.PerlinNoise(tx * 10f + 1.7f, ty * 8f);
                        Color c = inner
                            ? new Color(0.15f, 0.18f, 0.21f) * (0.84f + 0.32f * nCol)
                            : Color.Lerp(new Color(0.20f, 0.21f, 0.23f), new Color(0.32f, 0.34f, 0.37f), hFrac) * (0.85f + 0.28f * nCol);
                        c.a = 1f;
                        cols[idx] = c;
                    }
                }
            }

            var tris = new List<int>(NX * NY * 12);
            for (int f = 0; f < 2; f++)
            {
                bool inner = f == 1;
                int vOff = f * faceVerts;
                float ellW = inner ? 64.5f : 79.0f;
                float ellH = inner ? 95.5f : 109.5f;
                for (int iy = 0; iy < NY; iy++)
                {
                    for (int ix = 0; ix < NX; ix++)
                    {
                        int a = vOff + iy * stride + ix;
                        int b = a + 1;
                        int c = a + stride;
                        int d = c + 1;
                        Vector3 mid = (verts[a] + verts[b] + verts[c] + verts[d]) * 0.25f;
                        float nx = mid.x / ellW;
                        float ny = Mathf.Max(0f, mid.y) / ellH;
                        if (nx * nx + ny * ny > 1.03f) continue;
                        if (IsInCavernSouthMouth(mid.x, mid.y)) continue;
                        if (inner)
                        {
                            tris.Add(a); tris.Add(b); tris.Add(c);
                            tris.Add(b); tris.Add(d); tris.Add(c);
                        }
                        else
                        {
                            tris.Add(a); tris.Add(c); tris.Add(b);
                            tris.Add(b); tris.Add(c); tris.Add(d);
                        }
                    }
                }
            }

            var mesh = new Mesh { name = "VM_SerpentCavern_SouthFacade", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.colors = cols;
            mesh.triangles = tris.ToArray();
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            _serpentCavernFacadeMesh = mesh;
            return mesh;
        }

        // ------------------------------------------------------------------ 7 Abismo (superfície)
        private static void BuildAbismoSurface(VaelMoraWorld w)
        {
            var root = new GameObject("Zone7_AbismoSubmerso_Surface").transform; root.SetParent(w.SurfaceRoot, false);
            var d = VaelMoraLayout.AbyssDivePoint;
            // Píer/escada de basalto PBR posicionado exatamente na borda seca da lagoa (350,120 → ponto de mergulho),
            // com topo acima de qualquer ondulação da margem, escada suave de entrada e pilares fincados no leito do rio!
            var pierA = new VmVec2(VaelMoraLayout.AbyssLagoonCenter.X - 82f, VaelMoraLayout.AbyssLagoonCenter.Z + 28f);
            var pierB = new VmVec2(d.X - 1.5f, d.Z - 1.5f);
            float shoreMaxY = 0.35f;
            for (int i = 0; i <= 8; i++)
            {
                float t = i / 8f * 0.42f;
                float gh = GroundHeight(Mathf.Lerp(pierA.X, pierB.X, t), Mathf.Lerp(pierA.Z, pierB.Z, t));
                if (gh > AcidSurfaceY) shoreMaxY = Mathf.Max(shoreMaxY, gh);
            }
            float pierTopY = Mathf.Max(shoreMaxY + 0.16f, 0.72f);
            const float pierThick = 0.60f;
            const float pierHalfW = 2.15f;
            var pierDir = new Vector3(pierB.X - pierA.X, 0f, pierB.Z - pierA.Z).normalized;
            var pierSide = Vector3.Cross(Vector3.up, pierDir);

            // Tabuleiro principal do píer sobre o canal ácido até a ponta de mergulho
            Deck(root, "DivePier", new VmCapsule("pier", pierA, pierB, pierHalfW), pierTopY - pierThick * 0.5f, pierThick, Basalt);

            // Escada/rampa suave na margem seca (conecta o chão firme ao topo do píer sem corte de terra nem degrau brusco)
            BuildSlopedApproachRamp(root, "DivePier_EntryRamp",
                new Vector3(pierA.X, 0f, pierA.Z) - pierDir * 3.8f,
                new Vector3(pierA.X, 0f, pierA.Z) + pierDir * 0.5f,
                pierTopY, pierHalfW * 2f, Basalt, decorativeSteps: true);

            // Pilares de basalto ancorados no leito do rio (física sólida — o píer nunca flutua sobre o ácido)
            foreach (float t in new[] { 0.22f, 0.48f, 0.74f, 0.96f })
            {
                float px = Mathf.Lerp(pierA.X, pierB.X, t);
                float pz = Mathf.Lerp(pierA.Z, pierB.Z, t);
                float baseY = ChannelFloorY - 1.5f;
                float topSupport = pierTopY - pierThick * 0.45f;
                float colH = Mathf.Max(0.8f, topSupport - baseY);
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector3 sp = new Vector3(px, baseY + colH * 0.5f, pz) + pierSide * (side * (pierHalfW - 0.35f));
                    Sculpt(PrimitiveType.Cube, "DivePier_Support_" + Mathf.RoundToInt(t * 100f) + "_" + (side > 0 ? "R" : "L"), root, sp, new Vector3(0.55f, colH, 0.55f), Basalt, false);
                }
            }

            // Balizas luminosas de basalto + cristal ciano assentadas diretamente no topo real da ponta do píer
            var tipCenter = new Vector3(pierB.X, pierTopY, pierB.Z);
            var beaconCrystal = Crystal("pier_beacon", new Color(0.15f, 0.8f, 0.7f), new Color(0.35f, 1.5f, 1.3f));
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 bp = tipCenter + pierSide * (side * (pierHalfW - 0.22f));
                Sculpt(PrimitiveType.Cylinder, "DivePier_Pylon_" + (side > 0 ? "R" : "L"), root, bp + Vector3.up * 0.9f, new Vector3(0.45f, 0.9f, 0.45f), Basalt, false);
                Sculpt(PrimitiveType.Sphere, "DivePier_Lantern_" + (side > 0 ? "R" : "L"), root, bp + Vector3.up * 2.0f, new Vector3(0.42f, 0.56f, 0.42f), beaconCrystal, false);
            }
            w.PlaceholderLog.Add("abismo_pier_mergulho: procedural PBR (escada + pilares no leito)");
            AddPlacedMobs(root, VaelMoraZone.AbismoSubmerso);
            var ring = Sculpt(PrimitiveType.Cylinder, "DivePoint_Ring", root, new Vector3(d.X, AcidSurfaceY + 0.1f, d.Z), new Vector3(6f, 0.05f, 6f), Fresnel("dive", new Color(0.3f, 1f, 0.6f), 0.5f), false);
            Interact(ring, "abyss_dive", VmInteractKind.DivePoint, 5f);
            // Domo de pressão submerso abaixo da superfície ácida (antes subia +1,7 m acima do rio parecendo um disco branco flutuando!)
            var bubble = Sculpt(PrimitiveType.Sphere, "PressureBubble_Glimpse", root, new Vector3(VaelMoraLayout.AbyssLagoonCenter.X, -8.6f, VaelMoraLayout.AbyssLagoonCenter.Z), new Vector3(28f, 12f, 28f), Fresnel("bubble", new Color(0.6f, 0.4f, 1f), 0.35f), false);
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
            // Piso sólido caminhável rente à laje de mármore interna do vm_temple_arch (0,420 m × 12/9 = +0,56 m sobre topY = 0,30 m → y = 0,86 m)
            // + 4 rampas suaves nas entradas para subir sem degrau brusco e nunca afundar os joelhos no templo!
            const float gateArchFloorTopY = 0.86f;
            var archFloorGo = new GameObject("GateArch_FloorCollider");
            archFloorGo.transform.SetParent(root, false);
            archFloorGo.transform.position = new Vector3(c.X, gateArchFloorTopY - 0.30f, c.Z + 4f);
            var archFloorCol = archFloorGo.AddComponent<BoxCollider>();
            archFloorCol.size = new Vector3(11.8f, 0.60f, 12.2f);
            AddGateArchStepRamp(root, "GateArch_Ramp_South", new Vector3(c.X, 0.56f, c.Z + 4f - 6.85f), new Vector3(6.6f, 0.24f, 2.3f), Quaternion.Euler(-14f, 0f, 0f));
            AddGateArchStepRamp(root, "GateArch_Ramp_North", new Vector3(c.X, 0.56f, c.Z + 4f + 6.85f), new Vector3(6.6f, 0.24f, 2.3f), Quaternion.Euler(14f, 0f, 0f));
            AddGateArchStepRamp(root, "GateArch_Ramp_West", new Vector3(c.X - 6.65f, 0.56f, c.Z + 4f), new Vector3(2.3f, 0.24f, 6.6f), Quaternion.Euler(0f, 0f, 14f));
            AddGateArchStepRamp(root, "GateArch_Ramp_East", new Vector3(c.X + 6.65f, 0.56f, c.Z + 4f), new Vector3(2.3f, 0.24f, 6.6f), Quaternion.Euler(0f, 0f, -14f));

            string[] lockPieces = { "vm_gate_lock_tree", "vm_gate_lock_serpent", "vm_gate_lock_glob" };
            bool anyLockArt = false;
            for (int i = 0; i < 3; i++)
            {
                float a = (210f + i * 60f) * Mathf.Deg2Rad;
                var pos = new Vector3(c.X + Mathf.Cos(a) * 7f, 0.3f, c.Z + Mathf.Sin(a) * 7f);
                var sock = Sculpt(PrimitiveType.Cylinder, "KeySocket_" + i, root, pos + Vector3.up * 0.7f, new Vector3(1.2f, 0.7f, 1.2f), Stone, true);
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
                var gem = Sculpt(PrimitiveType.Sphere, "KeySocketGlow_" + i, sock.transform, new Vector3(0f, 1.45f, 0f), new Vector3(0.48f, 0.72f, 0.48f), Gold(false), false);
                w.KeySocketGlows.Add(gem.GetComponent<Renderer>());
                var lockTheme = i == 0
                    ? PlanetDiscover.Core.World.EtherealMistTheme.EmeraldGrove
                    : (i == 1 ? PlanetDiscover.Core.World.EtherealMistTheme.CrimsonMonolith : PlanetDiscover.Core.World.EtherealMistTheme.TemporalAmethyst);
                PlanetDiscover.Presentation.Vfx.EtherealAssetMistAuraController.Attach(sock, lockTheme, 0.92f, 0.78f);
                Interact(sock, "gate_socket_" + i, VmInteractKind.KeySocket, 3f, i);
            }
            w.PlaceholderLog.Add(anyLockArt ? "portao_encaixe_chave: ARTE FINAL (fechaduras Árvore/Serpente/Glob)" : "portao_encaixe_chave: procedural");
            var portal = Sculpt(PrimitiveType.Quad, "GatePortal_Light", root, new Vector3(c.X, 5.8f, c.Z + 4f), new Vector3(6.2f, 9.5f, 1f), Fresnel("portal", new Color(1f, 0.9f, 0.6f), 0.0f), false);
            portal.SetActive(false);
            var gateEnterGo = Anchor(root, "Gate_Enter", new Vector3(c.X, 1.45f, c.Z + 3f));
            Sculpt(PrimitiveType.Cylinder, "GateEnter_RuneThreshold", gateEnterGo.transform, new Vector3(0f, -1.36f, 0f), new Vector3(2.2f, 0.05f, 2.2f), Gold(false), false);
            Interact(gateEnterGo, "gate_enter", VmInteractKind.GateEnter, 3.5f);
            // linhas douradas (3 caminhos dos territórios até o portão)
            BuildGolden(w, VaelMoraGuardian.GiganteArvore, w.GoldenLinesTree, root);
            BuildGolden(w, VaelMoraGuardian.SerpenteTresCabecas, w.GoldenLinesSerpent, root);
            BuildGolden(w, VaelMoraGuardian.SlimeCosmico, w.GoldenLinesSlime, root);
        }

        private static void AddGateArchStepRamp(Transform parent, string name, Vector3 pos, Vector3 size, Quaternion rot)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.rotation = rot;
            var bc = go.AddComponent<BoxCollider>();
            bc.size = size;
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
                    Sculpt(PrimitiveType.Cube, $"Rock_r{r}_c{c0}", mid, new Vector3((x0 + x1) * 0.5f, -(r + 0.5f) * cs, 0f), new Vector3(x1 - x0, cs, cs * 2f), rockBands[Mathf.Min(2, r * 3 / H)], true);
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
                    var piece = Sculpt(PrimitiveType.Cube, $"CrackedCrystalWall_{r}", mid, new Vector3(x, y, 0f), new Vector3(cs, cs, cs * 1.6f), Crystal("wall", new Color(0.25f, 0.35f, 0.40f), new Color(0.6f, 1.2f, 1.4f)), true);
                    w.AbyssWallPieces.Add(piece);
                }
                else if (ch == 'T' || ch == 'D') ThermalFx(mid, new Vector3(x, y, 0f), ch == 'T');
            }
            var fog = Sculpt(PrimitiveType.Cube, "SecretPocket_FogMask", fg, new Vector3(50f * cs + 2f, -3.5f * cs, -2.5f), new Vector3(6f * cs, 4.5f * cs, 0.5f), Lit("secret_fog", new Color(0.04f, 0.10f, 0.09f)), false);
            w.AbyssSecretFog = fog;
            // marcadores
            foreach (var m in VaelMoraAbyssLabyrinth.Markers())
            {
                VaelMoraAbyssLabyrinth.CellCenter(m.Col, m.Row, out float x, out float y);
                var p = new Vector3(x, y, 0f);
                switch (m.Kind)
                {
                    case AbyssMarkerKind.BauDeReliquia:
                        var ch = SlotOrPrim(w, "bau_reliquia", mid, root.TransformPoint(p + Vector3.down * 1.97f), 1.1f, PrimitiveType.Cube, new Vector3(1.2f, 0.8f, 0.8f), Gold(false), 180f);
                        Interact(ch, m.Id, VmInteractKind.AbyssChest, 2.6f);
                        break;
                    case AbyssMarkerKind.AncoraDeLuz:
                        var an = SlotOrPrim(w, "labirinto_ancora_de_luz", mid, root.TransformPoint(p + Vector3.down * 1.9f), 1.2f, PrimitiveType.Cylinder, new Vector3(1.6f, 0.3f, 1.6f), Gold(true));
                        Interact(an, m.Id, VmInteractKind.AbyssAnchor, LightAnchorRules.SafeAuraRadius);
                        var aura = Sculpt(PrimitiveType.Sphere, "SafeAura", an.transform, Vector3.zero, Vector3.one, Fresnel("anchor", new Color(1f, 0.85f, 0.4f), 0.25f), false);
                        aura.transform.SetParent(mid, true); aura.transform.position = root.TransformPoint(p); aura.transform.localScale = Vector3.one * LightAnchorRules.SafeAuraRadius * 2f;
                        break;
                    case AbyssMarkerKind.ArcoDeAnu:
                        if (VaelMoraAbyssLabyrinth.CharAt(m.Col, m.Row - 1) == 'R') break; // 1 arco por coluna
                        var arch = SlotOrPrim(w, "labirinto_arco_anu", fg, root.TransformPoint(p + new Vector3(0f, -1.9f, -1.6f)), 6.5f, PrimitiveType.Cube, new Vector3(0.8f, 6f, 0.8f), Stone, 90f);
                        var cover = Sculpt(PrimitiveType.Cube, "ArchCover_ShardBlocker", mid, p, new Vector3(0.8f, cs * 1.6f, 0.4f), null, true);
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
                Sculpt(PrimitiveType.Sphere, "FG_Rock_" + i, fg, new Vector3(x, (i % 2 == 0 ? -H * cs - 1.5f : 1.5f) + (float)rng.NextDouble() * (i % 2 == 0 ? 3f : -3f), -3.5f - (float)rng.NextDouble()), new Vector3(2.4f, 1.6f, 1.2f) * (0.7f + (float)rng.NextDouble() * 0.6f), rockFg, false);
                var col = SlotOrPrim(w, "labirinto_fundo_ruinas", bg, root.TransformPoint(new Vector3(x, -H * cs, 16f + (float)rng.NextDouble() * 20f)), 18f + (float)rng.NextDouble() * 18f, PrimitiveType.Cylinder, new Vector3(3f, 12f, 3f), Lit("deep_ruin", new Color(0.15f, 0.22f, 0.3f)), (float)rng.NextDouble() * 360f);
                OverrideMaterials(col, Lit("deep_ruin", new Color(0.15f, 0.22f, 0.3f)));
            }
            var back = Sculpt(PrimitiveType.Quad, "Background_FogGradient", bg, new Vector3(W * cs * 0.5f, -H * cs * 0.5f, 40f), new Vector3(W * cs * 1.6f, H * cs * 1.8f, 1f), Lit("abyss_fog_back", new Color(0.12f, 0.30f, 0.30f), 0f, 0f, new Color(0.06f, 0.20f, 0.19f)), false);
            var amb = new GameObject("Abyss_KeyLight").AddComponent<Light>(); amb.transform.SetParent(root, false);
            amb.type = LightType.Directional; amb.transform.rotation = Quaternion.Euler(70f, 20f, 0f); amb.color = new Color(0.55f, 1f, 0.85f); amb.intensity = 0.6f; amb.enabled = false;
            amb.name = "Abyss_KeyLight";
            BuildBossChamber(w, root);
            VaelMoraAbyssRealisticDresser.EnsureDressed(w);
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
            var col = ps.colorOverLifetime; col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.18f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;
            go.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = SoftParticle("bubble", Color.white, softness: 0.65f, bubbleStyle: true);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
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
            Sculpt(PrimitiveType.Cube, "Tunnel_Ceiling", root, new Vector3(-24.5f, 5.5f, 0f), new Vector3(7f, 2f, cs * 2f), wallM, true);
            Sculpt(PrimitiveType.Cube, "Tunnel_Floor", root, new Vector3(-24.5f, -5.5f, 0f), new Vector3(7f, 2f, cs * 2f), wallM, true);
            BuildGlobArena(w, root);
            var slime = BuildGlobPlaceholder(root, new Vector3(GlobKingFight.HomeX, GlobKingFight.HomeY, 0f));
            w.CosmicSlime = slime.transform;
            AttachGlobModel(slime.transform);
            w.PlaceholderLog.Add("boss_rei_glob: procedural (silhueta do Video_04: gigante cristalino ciano/violeta)");
            var key = Sculpt(PrimitiveType.Cube, "Slime_HeldKey3", slime.transform, new Vector3(0f, 0.1f, 0f), Vector3.one * 0.12f, Gold(true), false);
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
            var baseFloor = Sculpt(PrimitiveType.Cylinder, "Arena_Floor", root, new Vector3(0f, -0.5f, 0f), new Vector3(ArenaWallRadius * 2f + 6f, 0.5f, ArenaWallRadius * 2f + 6f), Stone, true);
            FlatCyl(baseFloor); baseFloor.GetComponent<MeshRenderer>().enabled = false; // colisor base sob as juntas das lajes
            new GameObject("Arena_Dais").transform.SetParent(root, false); // marcador (a mandala é parte do piso)
            var sky = ArenaPiece("arena_ceu_cosmico", root, Vector3.zero, 0f, "Arena_CosmicSky"); // céu aberto, sem teto
            if (sky != null) { foreach (var r in sky.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; rig.Sky = sky.transform; }
            var rays = ArenaPiece("arena_raios_luz", root, Vector3.zero, 0f, "Arena_GodRays");
            if (rays != null) { var rr = rays.GetComponentInChildren<Renderer>(); rr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; rig.GodRays = rr; }
            var crystalMpb = new MaterialPropertyBlock();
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

                // Os 31 nichos passivos usam emissão HDR nos cristais (zero custo Forward+); só os 4 nichos diagonais ativos recebem luz real quente/fria!
                bool isActiveDiagonal = Mathf.Abs(Mathf.DeltaAngle(deg, 40f)) < 1f
                                     || Mathf.Abs(Mathf.DeltaAngle(deg, 130f)) < 1f
                                     || Mathf.Abs(Mathf.DeltaAngle(deg, 220f)) < 1f
                                     || Mathf.Abs(Mathf.DeltaAngle(deg, 310f)) < 1f;
                bool northCool = Mathf.Cos(deg * Mathf.Deg2Rad) >= 0f;
                Color crystalHdr = isActiveDiagonal
                    ? (northCool ? new Color(0.45f, 1.15f, 1.85f) : new Color(1.65f, 0.98f, 0.38f))
                    : new Color(0.36f, 0.44f, 1.32f);
                var crystalRenderers = cr.GetComponentsInChildren<Renderer>(true);
                foreach (var rend in crystalRenderers)
                {
                    if (rend == null) continue;
                    var mats = rend.sharedMaterials;
                    for (int s = 0; s < mats.Length; s++)
                    {
                        if (mats[s] == null || !mats[s].IsKeywordEnabled("_EMISSION")) continue;
                        crystalMpb.Clear();
                        rend.GetPropertyBlock(crystalMpb, s);
                        crystalMpb.SetColor("_EmissionColor", crystalHdr);
                        rend.SetPropertyBlock(crystalMpb, s);
                    }
                }

                Light glow = null;
                if (isActiveDiagonal)
                {
                    var inward = (root.position - cr.transform.position); inward.y = 0f; inward.Normalize();
                    Color keyCol = northCool ? new Color(0.30f, 0.64f, 1.00f) : new Color(1.00f, 0.68f, 0.30f);
                    glow = ArenaLight(root, "Arena_NicheGlow_" + i, LightType.Point, root.InverseTransformPoint(cr.transform.position + Vector3.up * 3.8f + inward * 3.0f), Vector3.zero, keyCol, 14f, 24f);
                    glow.transform.SetParent(cr.transform, true);
                }
                rig.Niches.Add(new VaelArenaNiche { Index = rig.Niches.Count, AngleDeg = deg, Root = bay.transform, Crystal = cr.transform, BeamOrigin = beam, CrystalRenderers = crystalRenderers, Glow = glow, GlowBase = glow != null ? glow.intensity : 0f });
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
            var barrier = Sculpt(PrimitiveType.Cube, "Arena_Barrier", portal, new Vector3(0f, 4.4f, 0f), new Vector3(4.4f, 8.8f, 0.4f),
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
            // Contraste dramático frio/quente: zênite dourado-âmbar no altar, rim ciano e índigo recortando Boss Vael (+ 4 nichos diagonais = 7 luzes totais vs 60 antes!)
            rig.ZenithLight = ArenaLight(root, "Arena_ZenithLight", LightType.Spot, new Vector3(0f, 70f, 0f), Vector3.zero, new Color(1.00f, 0.88f, 0.66f), 980f, 120f, 34f, LightShadows.Soft);
            ArenaLight(root, "Arena_RimLight_NE", LightType.Spot, new Vector3(22f, 34f, 30f), new Vector3(0f, 6f, -6f), new Color(0.26f, 0.88f, 1.00f), 620f, 90f, 48f);
            ArenaLight(root, "Arena_RimLight_NW", LightType.Spot, new Vector3(-22f, 34f, 30f), new Vector3(0f, 6f, -6f), new Color(0.50f, 0.36f, 1.00f), 480f, 90f, 48f);
            rig.Init();
            w.PlaceholderLog.Add("arena_boss_final: ARTE FINAL (nicho/cristal HDR + 7 luzes chave quente/frio)");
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
        public const float GlobMidZ = 12.0f, GlobFarZ = 60f, GlobFgZ = -5f;

        private static void BuildGlobArena(VaelMoraWorld w, Transform root)
        {
            float fl = GlobKingFight.FloorY, ce = GlobKingFight.CeilY;
            Hidden(Sculpt(PrimitiveType.Cube, "Glob_Floor", root, new Vector3(1f, fl - 1f, 0f), new Vector3(52f, 2f, 8f), null, true));
            Hidden(Sculpt(PrimitiveType.Cube, "Glob_Ceiling", root, new Vector3(1f, ce + 1f, 0f), new Vector3(52f, 2f, 8f), null, true));
            Hidden(Sculpt(PrimitiveType.Cube, "Glob_WallW_Top", root, new Vector3(-22f, (4.5f + ce) * 0.5f, 0f), new Vector3(2f, ce - 4.5f, 8f), null, true));
            Hidden(Sculpt(PrimitiveType.Cube, "Glob_WallW_Bottom", root, new Vector3(-22f, (fl - 4.5f) * 0.5f, 0f), new Vector3(2f, -4.5f - fl, 8f), null, true));
            Hidden(Sculpt(PrimitiveType.Cube, "Glob_CaveRock_E", root, new Vector3(GlobKingFight.MaxX + 3.5f, 1f, 0f), new Vector3(7f, 28f, 8f), null, true));
            for (int i = 0; i < GlobLedges.Length; i++)
            {
                var l = GlobLedges[i];
                Hidden(Sculpt(PrimitiveType.Cube, "Glob_WreckLedge_" + i, root, new Vector3((l[0] + l[1]) * 0.5f, l[2] - l[3] * 0.5f, 0f), new Vector3(l[1] - l[0], l[3], 6f), null, true));
            }
            // camadas de paralaxe (perspectiva real: fundo longe anda menos que a frente; GlobMidZ = 12 m evita sobrepor backWallZ = 4.6 m!)
            EnvPlane(root, "Glob_BG_Far", "glob_bg_far", new Vector3(3f, 4f, GlobFarZ), new Vector2(160f, 89f), true);
            EnvPlane(root, "Glob_BG_Mid", "glob_bg_mid", new Vector3(1f, 0.6f, GlobMidZ), new Vector2(52.5f, 29.3f), false);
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
            var col = ps.colorOverLifetime; col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.16f), new GradientAlphaKey(0.85f, 0.78f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;
            var bubR = bub.GetComponent<ParticleSystemRenderer>();
            bubR.sharedMaterial = SoftParticle("bubble", Color.white, softness: 0.65f, bubbleStyle: true);
            bubR.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; bubR.receiveShadows = false;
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
            Sculpt(PrimitiveType.Sphere, "Titan_Torso", t, new Vector3(0f, -4.5f, 0f), new Vector3(36f, 28f, 10f), bodyMat, false);
            Sculpt(PrimitiveType.Sphere, "Titan_ShoulderL", t, new Vector3(-16f, 3.5f, 1f), new Vector3(16f, 15f, 9f), bodyMat, false);
            Sculpt(PrimitiveType.Sphere, "Titan_ShoulderR", t, new Vector3(16f, 3.5f, 1f), new Vector3(16f, 15f, 9f), bodyMat, false);
            Sculpt(PrimitiveType.Sphere, "Titan_Head", t, new Vector3(0f, 12.5f, -0.5f), new Vector3(17f, 14f, 9f), bodyMat, false);
            Sculpt(PrimitiveType.Sphere, "Titan_ChestCore", t, new Vector3(0f, -1.5f, -4.8f), new Vector3(7.5f, 8.8f, 2.2f), coreMat, false);
            Sculpt(PrimitiveType.Sphere, "Titan_EyeL", t, new Vector3(-3.6f, 13.8f, -4.4f), new Vector3(2.4f, 1.1f, 0.8f), eyeMat, false, Quaternion.Euler(0f, 0f, -14f));
            Sculpt(PrimitiveType.Sphere, "Titan_EyeR", t, new Vector3(3.6f, 13.8f, -4.4f), new Vector3(2.4f, 1.1f, 0.8f), eyeMat, false, Quaternion.Euler(0f, 0f, 14f));
            for (int i = 0; i < 7; i++)
            {
                float frac = (i - 3) / 3f;
                Sculpt(PrimitiveType.Cube, "Titan_CrownSpike_" + i, t,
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
            var g = Sculpt(PrimitiveType.Sphere, "PROC_boss_rei_glob", parent, localPos, new Vector3(7f, 7f, 5f), body, true);
            var cy = Crystal("glob_crystal", new Color(0.35f, 0.8f, 1f), new Color(0.8f, 2.2f, 2.6f));
            var vi = Crystal("glob_crystal_violet", new Color(0.55f, 0.3f, 0.95f), new Color(1.4f, 0.6f, 2.6f));
            var core = Lit("glob_core", new Color(0.8f, 1f, 1f), 0.9f, 0f, new Color(1.8f, 3f, 3.2f));
            var t = g.transform; // filhos em coordenadas do corpo (esfera unitária)
            Sculpt(PrimitiveType.Sphere, "Head", t, new Vector3(0f, 0.62f, -0.05f), new Vector3(0.42f, 0.36f, 0.5f), body, false);
            Sculpt(PrimitiveType.Sphere, "ChestCore", t, new Vector3(0f, 0.1f, -0.42f), new Vector3(0.28f, 0.3f, 0.2f), core, false);
            Sculpt(PrimitiveType.Sphere, "HeadCore", t, new Vector3(0f, 0.66f, -0.28f), new Vector3(0.14f, 0.12f, 0.1f), core, false);
            Sculpt(PrimitiveType.Capsule, "Arm_L", t, new Vector3(-0.62f, -0.05f, -0.1f), new Vector3(0.26f, 0.42f, 0.26f), body, false, Quaternion.Euler(0f, 0f, -28f));
            Sculpt(PrimitiveType.Capsule, "Arm_R", t, new Vector3(0.62f, -0.05f, -0.1f), new Vector3(0.26f, 0.42f, 0.26f), body, false, Quaternion.Euler(0f, 0f, 28f));
            var rnd = new System.Random(9);
            for (int i = 0; i < 26; i++)
            {
                float a = (float)(rnd.NextDouble() * Mathf.PI * 2f), up = (float)rnd.NextDouble() * 0.9f - 0.1f;
                var p = new Vector3(Mathf.Cos(a) * 0.48f, up, Mathf.Sin(a) * 0.3f);
                Sculpt(PrimitiveType.Cube, "Spike_" + i, t, p, new Vector3(0.07f, 0.22f + (float)rnd.NextDouble() * 0.18f, 0.07f), i % 3 == 0 ? vi : cy, false,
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
                FlatCyl(Sculpt(PrimitiveType.Cylinder, "Arena_Floor", root, new Vector3(0f, -0.5f, 0f), new Vector3(ArenaRadius * 2f + 4f, 0.5f, ArenaRadius * 2f + 4f), floorMat, true));
                foreach (float r in new[] { ArenaDaisRadius + 0.6f, ArenaRootRing, ArenaPillarRing + 3.5f, ArenaRadius - 2f })
                    for (int i = 0; i < 48; i++)
                    {
                        float t0 = i / 48f * Mathf.PI * 2f;
                        Sculpt(PrimitiveType.Cube, "Arena_FloorRing", root, new Vector3(Mathf.Sin(t0) * r, 0.02f, Mathf.Cos(t0) * r), new Vector3(r * 0.12f, 0.03f, 0.18f), ringMat, false, Quaternion.Euler(0f, t0 * Mathf.Rad2Deg, 0f));
                    }
                // estrado central do Guardião
                FlatCyl(Sculpt(PrimitiveType.Cylinder, "Arena_Dais", root, new Vector3(0f, 0.3f, 0f), new Vector3(ArenaDaisRadius * 2f, 0.3f, ArenaDaisRadius * 2f), Marble, true));
                FlatCyl(Sculpt(PrimitiveType.Cylinder, "Arena_DaisStep", root, new Vector3(0f, 0.12f, 0f), new Vector3(ArenaDaisRadius * 2f + 2.4f, 0.12f, ArenaDaisRadius * 2f + 2.4f), Stone, true));
                // muralha externa (segmentos com colisor), abertura ao sul para o portal
                for (int i = 0; i < ArenaWallSegments; i++)
                {
                    float t0 = (i + 0.5f) / ArenaWallSegments * Mathf.PI * 2f;
                    float deg = t0 * Mathf.Rad2Deg;
                    if (Mathf.Abs(Mathf.DeltaAngle(deg, 180f)) < 360f / ArenaWallSegments * 1.01f) continue; // entrada sul
                    float h = 7f + (i % 3) * 1.6f;
                    var pos = new Vector3(Mathf.Sin(t0) * (ArenaRadius + 1f), h * 0.5f, Mathf.Cos(t0) * (ArenaRadius + 1f));
                    Sculpt(PrimitiveType.Cube, "Arena_Wall_" + i, root, pos, new Vector3(2f * Mathf.PI * (ArenaRadius + 1f) / ArenaWallSegments + 0.3f, h, 2f), wallMat, true, Quaternion.Euler(0f, deg, 0f));
                    Sculpt(PrimitiveType.Cube, "Arena_WallCap_" + i, root, pos + Vector3.up * (h * 0.5f + 0.15f), new Vector3(2f * Mathf.PI * (ArenaRadius + 1f) / ArenaWallSegments + 0.4f, 0.3f, 2.4f), ringMat, false, Quaternion.Euler(0f, deg, 0f));
                }
                // arco do portal (chegada) na abertura sul
                var portal = new GameObject("Arena_Portal").transform; portal.SetParent(root, false); portal.localPosition = new Vector3(0f, 0f, -ArenaRadius - 1f);
                Sculpt(PrimitiveType.Cube, "Portal_PillarL", portal, new Vector3(-4.2f, 4.5f, 0f), new Vector3(1.4f, 9f, 2.2f), wallMat, true);
                Sculpt(PrimitiveType.Cube, "Portal_PillarR", portal, new Vector3(4.2f, 4.5f, 0f), new Vector3(1.4f, 9f, 2.2f), wallMat, true);
                Sculpt(PrimitiveType.Cube, "Portal_Lintel", portal, new Vector3(0f, 9.4f, 0f), new Vector3(10f, 1.2f, 2.4f), wallMat, false);
                Sculpt(PrimitiveType.Cube, "Portal_Veil", portal, new Vector3(0f, 4.5f, 0.3f), new Vector3(7f, 8.6f, 0.1f), Transparent("arena_portal_veil", new Color(1f, 0.85f, 0.4f, 0.35f), new Color(1.6f, 1.2f, 0.4f)), false);
                // 6 pilares de cristal (cobertura contra o Feixe Prismático; colisores sólidos)
                w.ArenaPillars.Clear();
                for (int i = 0; i < ArenaPillarCount; i++)
                {
                    float t0 = (i + 0.5f) / ArenaPillarCount * Mathf.PI * 2f;
                    var pil = new GameObject("Arena_Pillar_" + i).transform; pil.SetParent(root, false);
                    pil.localPosition = new Vector3(Mathf.Sin(t0) * ArenaPillarRing, 0f, Mathf.Cos(t0) * ArenaPillarRing);
                    FlatCyl(Sculpt(PrimitiveType.Cylinder, "Base", pil, new Vector3(0f, 0.4f, 0f), new Vector3(3.2f, 0.4f, 3.2f), Stone, true));
                    Sculpt(PrimitiveType.Cube, "Crystal", pil, new Vector3(0f, 3.4f, 0f), new Vector3(1.6f, 5.6f, 1.6f), Crystal("arena_pillar", new Color(0.45f, 0.7f, 0.95f), new Color(0.5f, 1.2f, 1.8f)), true, Quaternion.Euler(0f, 45f + i * 17f, 0f));
                    Sculpt(PrimitiveType.Cube, "CrystalTip", pil, new Vector3(0f, 6.6f, 0f), new Vector3(1.1f, 1.1f, 1.1f), Crystal("arena_pillar", new Color(0.45f, 0.7f, 0.95f), new Color(0.5f, 1.2f, 1.8f)), false, Quaternion.Euler(45f, 45f, 0f));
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
                    Sculpt(PrimitiveType.Capsule, "Root_" + k, rc, new Vector3((k - 2) * 0.9f, 1.4f + (k % 2) * 0.5f, 0f), new Vector3(0.9f, 1.8f + (k % 2) * 0.6f, 0.9f), bark, k == 2, Quaternion.Euler(0f, 0f, (k - 2) * 12f));
                rc.gameObject.SetActive(false);
                w.ArenaRootCovers.Add(rc);
            }
            // Guardião do Cristal (placeholder procedural: núcleo octaédrico + fragmentos + escudo)
            var g = new GameObject("PH_GuardiaoDoCristal").transform; g.SetParent(root, false); g.localPosition = new Vector3(0f, 0.6f, 0f);
            bool hasRealGuardianBoss =
                Resources.Load<GameObject>(VaelMoraCrystalGuardianBoss.PrefabResourcePath) != null
                || Resources.Load<GameObject>(VaelMoraCrystalGuardianBoss.ModelResourcePath) != null;
            var gm = Crystal("crystal_guardian", new Color(0.55f, 0.55f, 0.95f), new Color(1.3f, 1.3f, 2.4f));
            Sculpt(PrimitiveType.Cube, "Core", g, new Vector3(0f, 5.2f, 0f), new Vector3(2.6f, 2.6f, 2.6f), gm, false, Quaternion.Euler(45f, 0f, 45f));
            // Quando o modelo real boss_guardiao_cristal está ativo, omite o BoxCollider fantasma do placeholder Torso.
            Sculpt(PrimitiveType.Cube, "Torso", g, new Vector3(0f, 3.0f, 0f), new Vector3(2.2f, 3.4f, 1.4f), gm, !hasRealGuardianBoss, Quaternion.Euler(0f, 45f, 0f));
            Sculpt(PrimitiveType.Cube, "Head", g, new Vector3(0f, 7.4f, 0f), new Vector3(1.3f, 1.6f, 1.3f), gm, false, Quaternion.Euler(0f, 45f, 0f));
            for (int s2 = -1; s2 <= 1; s2 += 2)
            {
                Sculpt(PrimitiveType.Cube, s2 < 0 ? "ArmL" : "ArmR", g, new Vector3(s2 * 2.6f, 4.6f, 0f), new Vector3(0.9f, 3.6f, 0.9f), gm, false, Quaternion.Euler(0f, 0f, s2 * 18f));
                Sculpt(PrimitiveType.Cube, s2 < 0 ? "BladeL" : "BladeR", g, new Vector3(s2 * 3.3f, 2.2f, 0.4f), new Vector3(0.35f, 2.6f, 1.2f), gm, false, Quaternion.Euler(0f, 0f, s2 * 8f));
            }
            var orbit = new GameObject("Shards").transform; orbit.SetParent(g, false); orbit.localPosition = new Vector3(0f, 5.2f, 0f);
            for (int k = 0; k < 8; k++)
            {
                float t0 = k / 8f * Mathf.PI * 2f;
                Sculpt(PrimitiveType.Cube, "Shard_" + k, orbit, new Vector3(Mathf.Sin(t0) * 4.2f, Mathf.Sin(t0 * 2f) * 0.8f, Mathf.Cos(t0) * 4.2f), new Vector3(0.4f, 1.2f, 0.4f), gm, false, Quaternion.Euler(30f, k * 45f, 20f));
            }
            var shield = Sculpt(PrimitiveType.Sphere, "Shield", g, new Vector3(0f, 4.4f, 0f), new Vector3(11f, 11f, 11f), Fresnel("crystal_guardian_shield", new Color(0.5f, 0.85f, 1f), 0.35f), false);
            var gl = new GameObject("Guardian_Light").AddComponent<Light>(); gl.transform.SetParent(g, false); gl.transform.localPosition = new Vector3(0f, 6f, 0f);
            gl.type = LightType.Point; gl.range = 30f; gl.intensity = 5f; gl.color = new Color(0.6f, 0.75f, 1f);
            w.CrystalGuardian = g; w.CrystalGuardianShield = shield.transform;
            // Portal Dourado de Extração + Pedestal do Fragmento 2/7 (ativo após derrotar Vael; INTERACTABLE_VISUAL_GUARD)
            w.ArenaVictoryReturnPortal = BuildArenaVictoryReturnPortal(root);
            // luz ambiente da arena greybox (desligada quando a arte final ativa já usa zênite quente + rims frio/índigo)
            if (!ArenaArtActive)
            {
                var key = new GameObject("Arena_KeyLight").AddComponent<Light>(); key.transform.SetParent(root, false);
                key.transform.localPosition = new Vector3(0f, 30f, -20f); key.transform.localRotation = Quaternion.Euler(55f, 20f, 0f);
                key.type = LightType.Spot; key.spotAngle = 110f; key.range = 90f; key.intensity = 6f; key.color = new Color(0.85f, 0.9f, 1f);
            }
            root.gameObject.SetActive(false);
        }

        private static Transform BuildArenaVictoryReturnPortal(Transform arenaRoot)
        {
            var portalRoot = new GameObject("Arena_Victory_ReturnPortal").transform;
            portalRoot.SetParent(arenaRoot, false);
            portalRoot.localPosition = new Vector3(0f, 0.32f, -6.5f);

            // Base ritual de mármore + aro dourado (sem colisor para nunca travar o jogador)
            Sculpt(PrimitiveType.Cylinder, "VictoryPortal_Dais", portalRoot, new Vector3(0f, 0.14f, 0f), new Vector3(4.8f, 0.14f, 4.8f), Marble, false);
            Sculpt(PrimitiveType.Cylinder, "VictoryPortal_GoldRing", portalRoot, new Vector3(0f, 0.28f, 0f), new Vector3(4.2f, 0.04f, 4.2f), Gold(true), false);
            Sculpt(PrimitiveType.Cylinder, "VictoryPortal_PillarL", portalRoot, new Vector3(-2.1f, 2.5f, 0f), new Vector3(0.55f, 2.5f, 0.55f), Marble, false);
            Sculpt(PrimitiveType.Cylinder, "VictoryPortal_PillarR", portalRoot, new Vector3(2.1f, 2.5f, 0f), new Vector3(0.55f, 2.5f, 0.55f), Marble, false);
            Sculpt(PrimitiveType.Cube, "VictoryPortal_Arch", portalRoot, new Vector3(0f, 5.15f, 0f), new Vector3(4.9f, 0.55f, 0.7f), Gold(true), false);
            Sculpt(PrimitiveType.Quad, "VictoryPortal_Veil", portalRoot, new Vector3(0f, 2.65f, 0f), new Vector3(3.6f, 4.7f, 1f), Fresnel("victory_portal_veil", new Color(1.00f, 0.78f, 0.30f), 0.58f), false);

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
                Sculpt(PrimitiveType.Cube, "VictoryPortal_SolarFlameCrystal", portalRoot, new Vector3(0f, 2.2f, 0f), new Vector3(0.85f, 1.35f, 0.85f),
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
