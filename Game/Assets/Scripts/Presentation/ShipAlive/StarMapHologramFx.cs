using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.World;
using UnityEngine;

namespace PlanetDiscover.Presentation.ShipAlive
{
    /// <summary>
    /// Mapa holográfico 3D AAA sobre a mesa da Ponte de Comando (Deck 1):
    /// - Emissor holográfico na cúpula de vidro + feixe volumétrico com partículas de dados ascendentes
    /// - Estrela galáctica central multi-camada (fotosfera, coroa pulsante, flare e anel de acreção)
    /// - Disco galáctico espiral duplo + retículo graduado de bússola estelar + 2 anéis astrolábio giroscópicos
    /// - Todos os 11 planetas reais do setor (StarGalaxySystem) vestidos com suas texturas 2K (planet_1..11_albedo),
    ///   inclinação axial + rotação própria, coroa atmosférica Fresnel, anéis estilo Saturno (Mode 4) e luas orbitais
    /// - Rotas de dobra parabólicas (hyperlanes) ligando a posição atual da Nave-Mãe aos mundos vizinhos
    /// - Rótulos billboard sem sobreposição + farol dourado "NAVE-MÃE AQUI".
    /// Mesa real: object_0006_0006_* centro (-32.82, 1.08), tampo y=1.18, cúpula de vidro até y=1.86.
    /// </summary>
    public sealed class StarMapHologramFx
    {
        public static readonly Vector3 TableCenter = new Vector3(-32.82f, 0f, 1.08f);
        public const float TableTopY = 1.18f;
        public const float BowlTopY = 1.86f;
        public const float DiscY = 2.22f;
        public const float MapRadius = 1.7f;
        /// <summary>Escala relativa à primeira versão (raio 1.2): planetas e marcadores acompanham.</summary>
        public const float K = MapRadius / 1.2f;
        /// <summary>Inclinação suave do plano para a câmera da Ponte (baixa, a +Z), sem jogar o disco no teto.</summary>
        public const float TiltDegrees = 18f;
        /// <summary>Raio XZ (mundo) que a tripulação deve respeitar para não entrar no volume do holograma (disco + corpo).</summary>
        public const float CrewExclusionRadius = MapRadius + 0.65f;
        public const float InnerLabelHideFraction = 0.38f;
        public const float MinLabelSeparation = 0.34f;

        private static readonly float[] AxialTiltsDeg = { 23.4f, 14.0f, 26.7f, 11.2f, 19.5f, 16.0f, 9.5f, 21.8f, 28.4f, 15.2f, 7.5f };

        public sealed class PlanetMarker
        {
            public string PlanetId;
            public string Name;
            public bool IsCurrent;
            public Transform Body;
            public Transform Atmosphere;
            public Transform Ring;
            public Transform MoonPivot;
            public TextMesh Label;
            public bool HasRings;
            public bool HasSurfaceTexture;
            public float AxialSpinSpeed;
            public float MoonOrbitSpeed;
        }

        private readonly GameObject _root;
        private readonly Transform _spin;
        private readonly Transform _tilt;
        private readonly List<PlanetMarker> _planets = new List<PlanetMarker>();
        private readonly List<Transform> _billboards = new List<Transform>();
        private readonly Transform _shipMarker, _currentHalo;
        private readonly Transform _coreCorona, _coreAccretion;
        private readonly Transform _gyroRingA, _gyroRingB;
        private readonly Light _emitterLight;
        private readonly Material _haloMat;
        private Vector3 _shipMarkerBase;

        public GameObject Root => _root;
        public IReadOnlyList<PlanetMarker> Planets => _planets;
        public string CurrentPlanetId { get; private set; }
        public int TexturedPlanetCount { get; private set; }
        public int RingedPlanetCount { get; private set; }
        public int MoonCount { get; private set; }
        public int HyperlaneCount { get; private set; }

        /// <summary>Converte a posição estelar do planeta para a posição local no holograma (pura, testável).</summary>
        public static Vector3 MapStarToLocal(float starX, float starY, float starZ, float maxRadialDistance, float mapRadius = MapRadius)
        {
            float s = maxRadialDistance > 0.01f ? (mapRadius * 0.90f) / maxRadialDistance : 0.03f;
            return new Vector3(starX * s, starY * s * 0.85f, starZ * s);
        }

        public static Color BiomeColor(PlanetBiome biome)
        {
            switch (biome)
            {
                case PlanetBiome.Oceanic: return new Color(0.28f, 0.92f, 1.75f, 1f);
                case PlanetBiome.Volcanic: return new Color(1.75f, 0.64f, 0.22f, 1f);
                case PlanetBiome.Crystalline: return new Color(1.25f, 0.62f, 1.80f, 1f);
                case PlanetBiome.Arid: return new Color(1.68f, 1.22f, 0.44f, 1f);
                default: return new Color(0.36f, 1.58f, 1.12f, 1f);
            }
        }

        public static Color BiomeRimColor(PlanetBiome biome)
        {
            switch (biome)
            {
                case PlanetBiome.Oceanic: return new Color(0.72f, 1.65f, 2.00f, 1f);
                case PlanetBiome.Volcanic: return new Color(2.00f, 1.12f, 0.46f, 1f);
                case PlanetBiome.Crystalline: return new Color(1.55f, 1.10f, 2.10f, 1f);
                case PlanetBiome.Arid: return new Color(1.95f, 1.55f, 0.78f, 1f);
                default: return new Color(0.75f, 1.85f, 1.55f, 1f);
            }
        }

        public static string ResolvePlanetTexturePath(int planetIndex)
        {
            int idx = (Mathf.Abs(planetIndex) % 11) + 1;
            return $"Textures/Planets/planet_{idx}_albedo";
        }

        public static bool ShouldHavePlanetaryRings(PlanetNode planet, int planetIndex)
        {
            if (planet == null) return false;
            if (string.Equals(planet.PlanetId, "planet_cristal", StringComparison.OrdinalIgnoreCase)
                || string.Equals(planet.PlanetId, "planet_duna", StringComparison.OrdinalIgnoreCase)
                || string.Equals(planet.PlanetId, "planet_fenda", StringComparison.OrdinalIgnoreCase)
                || string.Equals(planet.PlanetId, "planet_eclipse", StringComparison.OrdinalIgnoreCase)
                || string.Equals(planet.PlanetId, "planet_anu_core", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
            return planet.Biome == PlanetBiome.Crystalline || (planetIndex % 4 == 2);
        }

        public static string ShortName(string name)
        {
            if (string.IsNullOrEmpty(name)) return "?";
            int p = name.IndexOf(" (");
            return p > 0 ? name.Substring(0, p) : name;
        }

        /// <summary>
        /// Layout puro dos rótulos: o planeta atual e os externos ficam visíveis; os internos demais (perto do núcleo)
        /// escondem o nome. Cada rótulo vai para fora do corpo, em anel, e uma passagem resolve sobreposições por rotação em Y.
        /// </summary>
        public static void LayoutLabels(IList<Vector3> planetLocal, IList<bool> isCurrent, IList<string> names, float mapRadius,
            out Vector3[] labelLocal, out bool[] visible)
        {
            int n = planetLocal != null ? planetLocal.Count : 0;
            labelLocal = new Vector3[n];
            visible = new bool[n];
            if (n == 0) return;
            for (int i = 0; i < n; i++)
            {
                Vector3 p = planetLocal[i];
                float r = new Vector2(p.x, p.z).magnitude;
                bool cur = isCurrent != null && i < isCurrent.Count && isCurrent[i];
                visible[i] = cur || r >= mapRadius * InnerLabelHideFraction;
                Vector2 xz = new Vector2(p.x, p.z);
                Vector2 dir = xz.sqrMagnitude > 1e-6f ? xz.normalized : Vector2.up;
                float labelR = cur ? r + 0.28f : Mathf.Max(r + 0.22f, mapRadius + 0.16f);
                labelLocal[i] = new Vector3(dir.x * labelR, p.y + (cur ? 0.16f : 0.11f), dir.y * labelR);
            }
            for (int pass = 0; pass < 8; pass++)
            {
                for (int i = 0; i < n; i++)
                {
                    if (!visible[i]) continue;
                    for (int j = i + 1; j < n; j++)
                    {
                        if (!visible[j]) continue;
                        Vector3 d = labelLocal[j] - labelLocal[i];
                        d.y *= 0.45f;
                        int li = names != null && i < names.Count && names[i] != null ? names[i].Length : 8;
                        int lj = names != null && j < names.Count && names[j] != null ? names[j].Length : 8;
                        float sep = MinLabelSeparation + 0.011f * (li + lj);
                        float mag = d.magnitude;
                        if (mag < 1e-4f)
                            labelLocal[j] = Quaternion.Euler(0f, 18f, 0f) * labelLocal[j];
                        else if (mag < sep)
                        {
                            float ang = (sep - mag + 0.03f) / Mathf.Max(0.25f, new Vector2(labelLocal[j].x, labelLocal[j].z).magnitude) * Mathf.Rad2Deg;
                            if (Vector3.Cross(labelLocal[i], labelLocal[j]).y < 0f) ang = -ang;
                            labelLocal[j] = Quaternion.Euler(0f, ang, 0f) * labelLocal[j];
                        }
                    }
                }
            }
        }

        public StarMapHologramFx(Transform parent, StarGalaxySystem galaxy, ShipAliveTier tier)
            : this(parent, galaxy, tier, deck1Room: null)
        {
        }

        public StarMapHologramFx(Transform parent, StarGalaxySystem galaxy, ShipAliveTier tier, GameObject deck1Room)
        {
            // Garante sempre uma galáxia populada mesmo se a cena for aberta direto sem sessão carregada
            if (galaxy == null || galaxy.Planets == null || galaxy.Planets.Count == 0)
                galaxy = new StarGalaxySystem();

            ResolveTableAnchor(deck1Room, out Vector3 anchorXZ, out float bowlTopY);
            float discY = Mathf.Max(bowlTopY + 0.36f, DiscY);

            _root = new GameObject("ShipAlive_StarMapHologram");
            _root.transform.SetParent(parent, false);
            _root.transform.position = new Vector3(anchorXZ.x, 0f, anchorXZ.z);
            var t = _root.transform;
            var c = _root.transform.position;

            Color cyan = new Color(0.24f, 1.30f, 1.80f, 1f);
            Color rim = new Color(0.68f, 1.60f, 1.95f, 1f);
            Color violet = new Color(0.68f, 0.44f, 1.75f, 1f);
            Color gold = new Color(1.68f, 1.28f, 0.50f, 1f);

            // 1. Emissor holográfico na cúpula de vidro + feixe volumétrico + motes de dados ascendentes + luz ciano
            var emitterMat = ShipAliveKit.Energy("Holo_Emitter", cyan * 0.90f, rim, 1f, alpha: 0.68f);
            ShipAliveKit.CrossGlow("Holo_EmitterGlow", t, new Vector3(c.x, bowlTopY, c.z), 0.48f, emitterMat);

            var emitterRingMat = ShipAliveKit.Energy("Holo_EmitterBaseRings", cyan, gold, 2f, speed: 0.42f, sharp: 2.4f, baseLevel: 0.50f, alpha: 0.92f);
            emitterRingMat.SetVector("_Rings", new Vector4(0.46f, 0.74f, 0.95f, 0f));
            emitterRingMat.SetFloat("_RingWidth", 0.032f);
            emitterRingMat.SetFloat("_Comets", 3f);
            ShipAliveKit.MeshObject("Holo_EmitterBaseRings", t, ShipAliveKit.FlatQuad(1.18f, 1.18f, "HoloEmitterRings"), emitterRingMat, new Vector3(c.x, bowlTopY - 0.01f, c.z));

            float coneHeight = Mathf.Max(0.24f, discY - (bowlTopY - 0.02f));
            var coneMat = ShipAliveKit.Hologram("Holo_ProjectorCone", new Color(0.20f, 0.92f, 1.50f, 1f), rim, 2f, alpha: 0.52f);
            ShipAliveKit.MeshObject("Holo_ProjectorCone", t, ShipAliveKit.Cylinder(0.26f, MapRadius * 0.64f, coneHeight, 48, "HoloCone"), coneMat, new Vector3(c.x, bowlTopY - 0.02f, c.z));

            var coneMoteMat = ShipAliveKit.Energy("Holo_ConeMote", new Color(0.36f, 1.35f, 1.80f, 1f), new Color(1.00f, 1.65f, 1.90f, 1f), 1f, alpha: 0.78f);
            ShipAliveKit.RisingMotes("Holo_ConeMotes", t, new Vector3(c.x, bowlTopY, c.z), 0.44f, Mathf.Max(0.30f, discY - bowlTopY + 0.16f),
                tier == ShipAliveTier.High ? 34 : 14, tier == ShipAliveTier.High ? 11f : 5f, coneMoteMat, Color.white);

            var lightGo = new GameObject("Holo_EmitterLight");
            lightGo.transform.SetParent(t, false);
            lightGo.transform.position = new Vector3(c.x, bowlTopY + 0.18f, c.z);
            _emitterLight = lightGo.AddComponent<Light>();
            _emitterLight.type = LightType.Point;
            _emitterLight.color = new Color(0.26f, 0.92f, 1.00f);
            _emitterLight.intensity = 2.6f;
            _emitterLight.range = 5.2f;
            _emitterLight.shadows = LightShadows.None;

            _spin = new GameObject("Holo_Spin").transform;
            _spin.SetParent(t, false);
            _spin.position = new Vector3(c.x, discY, c.z);
            _tilt = new GameObject("Holo_Tilt").transform;
            _tilt.SetParent(t, false);
            _tilt.position = _spin.position;

            // 2. Disco galáctico espiral duplo (ciano + nebulosa violeta em contra-rotação)
            var discMat = ShipAliveKit.Hologram("Holo_GalaxyDisc", cyan, rim, 1f, alpha: 0.78f);
            ShipAliveKit.MeshObject("Holo_GalaxyDisc", _spin, ShipAliveKit.FlatQuad(MapRadius * 2.06f, MapRadius * 2.06f, "HoloDisc"), discMat, _spin.position);
            if (tier == ShipAliveTier.High)
            {
                var disc2 = ShipAliveKit.Hologram("Holo_GalaxyDisc2", violet * 0.85f, rim, 1f, alpha: 0.28f);
                disc2.SetFloat("_Twist", 3.6f); disc2.SetFloat("_Arms", 2f); disc2.SetFloat("_Spin", -0.09f);
                var d2 = ShipAliveKit.MeshObject("Holo_GalaxyDisc2", _spin, ShipAliveKit.FlatQuad(MapRadius * 1.62f, MapRadius * 1.62f, "HoloDisc2"), disc2, _spin.position + Vector3.up * 0.028f);
                d2.transform.localRotation = Quaternion.Euler(4f, 0f, 2f);

                // Poeira cósmica holográfica flutuando suavemente pelo volume da galáxia
                var dustMat = ShipAliveKit.Energy("Holo_StardustMat", cyan, gold, 1f, alpha: 0.62f);
                ShipAliveKit.RisingMotes("Holo_Stardust", _spin, _spin.position - Vector3.up * 0.14f, MapRadius * 0.86f, 0.44f, 36, 9f, dustMat, Color.white);
            }

            // 3. Estrela Galáctica Central AAA (fotosfera + coroa plasma pulsante + flare + anel de acreção)
            var coreMat = ShipAliveKit.Hologram("Holo_CoreStar", new Color(1.65f, 1.48f, 0.92f, 1f), new Color(0.95f, 1.85f, 2.15f, 1f), 0f, alpha: 1.12f);
            coreMat.SetFloat("_FresnelPow", 1.35f);
            ShipAliveKit.MeshObject("Holo_CoreStar", _spin, ShipAliveKit.Sphere(), coreMat, _spin.position).transform.localScale = Vector3.one * (0.155f * K);

            var coronaMat = ShipAliveKit.Hologram("Holo_CoreCorona", new Color(0.55f, 1.45f, 1.90f, 1f), gold, 0f, alpha: 0.65f);
            coronaMat.SetFloat("_FresnelPow", 1.75f);
            var coronaGo = ShipAliveKit.MeshObject("Holo_CoreCorona", _spin, ShipAliveKit.Sphere(), coronaMat, _spin.position);
            coronaGo.transform.localScale = Vector3.one * (0.255f * K);
            _coreCorona = coronaGo.transform;

            var flareMat = ShipAliveKit.Energy("Holo_CoreFlare", gold * 0.85f, rim, 1f, alpha: 0.52f);
            ShipAliveKit.CrossGlow("Holo_CoreFlare", _spin, _spin.position, 0.48f * K, flareMat);

            var accMat = ShipAliveKit.HologramRing("Holo_CoreAccretion", gold, rim, inner: 0.44f, outer: 0.96f, alpha: 0.72f);
            var accGo = ShipAliveKit.MeshObject("Holo_CoreAccretionRing", _spin, ShipAliveKit.FlatQuad(0.48f * K, 0.48f * K, "HoloCoreAccretion"), accMat, _spin.position);
            accGo.transform.localRotation = Quaternion.Euler(14f, 0f, -10f);
            _coreAccretion = accGo.transform;

            // 4. Borda externa calibrada + 24 marcadores de bússola estelar + 2 anéis giroscópicos astrolábio
            var rimMat = ShipAliveKit.Energy("Holo_EdgeRing", new Color(0.24f, 1.15f, 1.65f, 1f), new Color(0.85f, 1.60f, 1.90f, 1f), 0f, speed: 0.14f, freq: 6f, sharp: 2.4f, baseLevel: 0.56f, alpha: 0.90f, edgeFade: 1f, endFade: 0f, noise: 0f);
            var edge = ShipAliveKit.Line("Holo_EdgeRing", _spin, rimMat, 0.024f, 96, loop: true);
            edge.useWorldSpace = false;
            edge.transform.position = _spin.position;
            for (int i = 0; i < 96; i++)
            {
                float a = i / 96f * Mathf.PI * 2f;
                edge.SetPosition(i, new Vector3(Mathf.Cos(a) * MapRadius * 0.99f, 0f, Mathf.Sin(a) * MapRadius * 0.99f));
            }

            if (tier == ShipAliveTier.High)
            {
                var tickMat = ShipAliveKit.Energy("Holo_CompassTicks", cyan, gold, 0f, speed: 0f, freq: 1f, sharp: 1f, baseLevel: 0.78f, alpha: 0.72f, edgeFade: 1f, endFade: 0.04f, noise: 0f);
                const int tickCount = 24;
                for (int i = 0; i < tickCount; i++)
                {
                    float a = (i / (float)tickCount) * Mathf.PI * 2f;
                    bool cardinal = (i % 6) == 0;
                    float rIn = MapRadius * (cardinal ? 0.91f : 0.95f);
                    float rOut = MapRadius * (cardinal ? 1.045f : 1.015f);
                    var tick = ShipAliveKit.Line("Holo_CompassTick_" + i, _spin, tickMat, cardinal ? 0.011f : 0.0055f, 2);
                    tick.useWorldSpace = false;
                    tick.transform.position = _spin.position;
                    tick.SetPosition(0, new Vector3(Mathf.Cos(a) * rIn, 0f, Mathf.Sin(a) * rIn));
                    tick.SetPosition(1, new Vector3(Mathf.Cos(a) * rOut, 0f, Mathf.Sin(a) * rOut));
                }
            }

            var gyroMatA = ShipAliveKit.Energy("Holo_GyroRingA", cyan, gold, 0f, speed: 0.24f, freq: 8f, sharp: 3.0f, baseLevel: 0.34f, alpha: 0.70f, edgeFade: 1f, endFade: 0f, noise: 0f);
            _gyroRingA = CreateHoloRing(_tilt, "Holo_GyroRingA", _tilt.position, MapRadius * 1.05f, 0.015f, gyroMatA);
            var gyroMatB = ShipAliveKit.Energy("Holo_GyroRingB", violet, rim, 0f, speed: -0.20f, freq: 12f, sharp: 3.2f, baseLevel: 0.28f, alpha: 0.56f, edgeFade: 1f, endFade: 0f, noise: 0f);
            _gyroRingB = CreateHoloRing(_tilt, "Holo_GyroRingB", _tilt.position, MapRadius * 0.84f, 0.012f, gyroMatB);

            // 5. Todos os 11 planetas reais texturizados em 2K + atmosferas Fresnel + anéis estilo Saturno + luas orbitais
            var planets = galaxy.Planets;
            CurrentPlanetId = galaxy.Ship != null && !string.IsNullOrEmpty(galaxy.Ship.CurrentPlanetId)
                ? galaxy.Ship.CurrentPlanetId
                : (planets.Count > 0 ? planets[0].PlanetId : null);

            float maxR = 0.01f;
            for (int i = 0; i < planets.Count; i++)
            {
                var p = planets[i];
                maxR = Mathf.Max(maxR, new Vector2(p.StarX, p.StarZ).magnitude, Mathf.Abs(p.StarY));
            }

            var orbitMat = ShipAliveKit.Energy("Holo_Orbit", new Color(0.20f, 0.88f, 1.42f, 1f), rim, 0f, speed: 0.06f, freq: 36f, sharp: 2f, baseLevel: 0.30f, alpha: 0.46f, edgeFade: 1f, endFade: 0f, noise: 0f);
            var currentOrbitMat = ShipAliveKit.Energy("Holo_OrbitCurrent", gold, new Color(1.80f, 1.50f, 0.75f, 1f), 0f, speed: 0.16f, freq: 12f, sharp: 2.4f, baseLevel: 0.48f, alpha: 0.82f, edgeFade: 1f, endFade: 0f, noise: 0f);
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            var bodyLocal = new List<Vector3>(planets.Count);
            var flags = new List<bool>(planets.Count);
            var names = new List<string>(planets.Count);
            var planetRefs = new List<PlanetNode>(planets.Count);
            var bodies = new List<Transform>(planets.Count);
            var atmosList = new List<Transform>(planets.Count);
            var ringsList = new List<Transform>(planets.Count);
            var moonPivots = new List<Transform>(planets.Count);
            var hasTexFlags = new List<bool>(planets.Count);
            var hasRingFlags = new List<bool>(planets.Count);
            var spinSpeeds = new List<float>(planets.Count);
            var moonSpeeds = new List<float>(planets.Count);
            int currentIdx = -1;

            for (int idx = 0; idx < planets.Count; idx++)
            {
                var p = planets[idx];
                bool current = string.Equals(p.PlanetId, CurrentPlanetId, StringComparison.Ordinal);
                if (current) currentIdx = idx;

                Vector3 local = MapStarToLocal(p.StarX, p.StarY, p.StarZ, maxR);
                Color bCol = BiomeColor(p.Biome);
                Color bRim = BiomeRimColor(p.Biome);
                float tiltDeg = AxialTiltsDeg[idx % AxialTiltsDeg.Length];
                float baseRadius = (current ? 0.165f : (0.098f + (idx % 3) * 0.015f)) * K;

                Texture2D surfTex = Resources.Load<Texture2D>(ResolvePlanetTexturePath(idx));
                bool hasTex = surfTex != null;
                if (hasTex) TexturedPlanetCount++;

                // Pivot do planeta na posição estelar (mantém inclinação axial fixa enquanto o globo gira no eixo Y)
                var planetRoot = new GameObject("Holo_PlanetRoot_" + p.PlanetId).transform;
                planetRoot.SetParent(_spin, false);
                planetRoot.position = _spin.position + local;

                var bodyMat = ShipAliveKit.HologramPlanet(
                    "Holo_Planet_" + p.PlanetId,
                    surfTex,
                    current ? Color.Lerp(bCol, gold, 0.25f) : bCol,
                    current ? gold : bRim,
                    alpha: current ? 1.22f : 1.10f,
                    rotSpeed: 0.04f + (idx % 4) * 0.012f,
                    texBlend: 0.80f);
                var body = ShipAliveKit.MeshObject("Holo_Planet_" + p.PlanetId, planetRoot, ShipAliveKit.Sphere(), bodyMat, planetRoot.position);
                body.transform.localScale = Vector3.one * baseRadius;
                body.transform.localRotation = Quaternion.Euler(tiltDeg, idx * 33f, tiltDeg * 0.35f);

                // Coroa atmosférica Fresnel translúcida envolvendo o planeta
                var atmoMat = ShipAliveKit.Hologram("Holo_Atmo_" + p.PlanetId, bCol * 0.65f, current ? gold : bRim, 0f, alpha: current ? 0.62f : 0.44f);
                atmoMat.SetFloat("_FresnelPow", 2.85f);
                atmoMat.SetFloat("_ScanFreq", 32f);
                var atmo = ShipAliveKit.MeshObject("Holo_Atmo_" + p.PlanetId, planetRoot, ShipAliveKit.Sphere(), atmoMat, planetRoot.position);
                atmo.transform.localScale = Vector3.one * (baseRadius * 1.24f);

                // Anéis planetários estilo Saturno em mundos cristalinos / áridos / gigantes
                Transform ringTr = null;
                bool hasRing = ShouldHavePlanetaryRings(p, idx);
                if (hasRing)
                {
                    RingedPlanetCount++;
                    var ringMat = ShipAliveKit.HologramRing(
                        "Holo_Ring_" + p.PlanetId,
                        Color.Lerp(bCol, cyan, 0.35f),
                        current ? gold : bRim,
                        inner: 0.50f,
                        outer: 0.96f,
                        alpha: 0.88f);
                    float ringSize = baseRadius * 2.55f;
                    var ringGo = ShipAliveKit.MeshObject("Holo_Ring_" + p.PlanetId, planetRoot, ShipAliveKit.FlatQuad(ringSize, ringSize, "HoloPlanetRing"), ringMat, planetRoot.position);
                    ringGo.transform.localRotation = Quaternion.Euler(tiltDeg + 6f, idx * 25f, -tiltDeg * 0.45f);
                    ringTr = ringGo.transform;
                }

                // Lua orbital holográfica em planetas maiores e no planeta atual
                Transform moonPivot = null;
                float moonSpeed = 0f;
                if (current || (tier == ShipAliveTier.High && (idx % 2 == 0)))
                {
                    MoonCount++;
                    moonSpeed = (idx % 2 == 0 ? 1f : -1f) * (34f + (idx % 4) * 11f);
                    moonPivot = new GameObject("Holo_MoonPivot_" + p.PlanetId).transform;
                    moonPivot.SetParent(planetRoot, false);
                    moonPivot.localPosition = Vector3.zero;
                    moonPivot.localRotation = Quaternion.Euler(14f * (idx % 2 == 0 ? 1f : -1f), idx * 45f, 8f);

                    float moonOrbitR = baseRadius * (hasRing ? 1.52f : 1.05f);
                    var moonMat = ShipAliveKit.Hologram("Holo_Moon_" + p.PlanetId, rim, Color.white, 0f, alpha: 0.95f);
                    var moonGo = ShipAliveKit.MeshObject("Holo_Moon_" + p.PlanetId, moonPivot, ShipAliveKit.Sphere(), moonMat, moonPivot.position);
                    moonGo.transform.localPosition = new Vector3(moonOrbitR, 0f, 0f);
                    moonGo.transform.localScale = Vector3.one * (baseRadius * 0.24f);
                }

                // Órbita concêntrica no disco eclíptico + haste vertical de projeção
                float orbitR = new Vector2(local.x, local.z).magnitude;
                if (tier == ShipAliveTier.High || current)
                {
                    var orbit = ShipAliveKit.Line("Holo_Orbit_" + p.PlanetId, _spin, current ? currentOrbitMat : orbitMat, (current ? 0.0095f : 0.0062f) * K, 64, loop: true);
                    orbit.useWorldSpace = false;
                    orbit.transform.position = _spin.position;
                    for (int i = 0; i < 64; i++)
                    {
                        float a = i / 64f * Mathf.PI * 2f;
                        orbit.SetPosition(i, new Vector3(Mathf.Cos(a) * orbitR, 0f, Mathf.Sin(a) * orbitR));
                    }
                }
                if (Mathf.Abs(local.y) > 0.015f)
                {
                    var stem = ShipAliveKit.Line("Holo_Stem_" + p.PlanetId, _spin, current ? currentOrbitMat : orbitMat, 0.0045f * K, 2);
                    stem.useWorldSpace = false;
                    stem.transform.position = _spin.position;
                    stem.SetPosition(0, new Vector3(local.x, 0f, local.z));
                    stem.SetPosition(1, local);
                }

                bodyLocal.Add(local);
                flags.Add(current);
                names.Add(ShortName(p.Name));
                planetRefs.Add(p);
                bodies.Add(body.transform);
                atmosList.Add(atmo.transform);
                ringsList.Add(ringTr);
                moonPivots.Add(moonPivot);
                hasTexFlags.Add(hasTex);
                hasRingFlags.Add(hasRing);
                spinSpeeds.Add(14f + (idx % 5) * 4.5f);
                moonSpeeds.Add(moonSpeed);
            }

            // 6. Rotas de dobra parabólicas (Hyperlanes) saindo do planeta atual para destinos-chave do setor
            if (currentIdx >= 0 && bodyLocal.Count > 1)
            {
                BuildWarpHyperlanes(_spin, bodyLocal, planetRefs, currentIdx, cyan, gold, tier);
            }

            // 7. Rótulos billboard sem sobreposição + linhas-guia + farol dourado "NAVE-MÃE AQUI"
            LayoutLabels(bodyLocal, flags, names, MapRadius, out var labelPos, out var labelVis);
            var leaderMat = ShipAliveKit.Energy("Holo_Leader", new Color(0.28f, 1.05f, 1.50f, 1f), rim, 0f, speed: 0f, freq: 1f, sharp: 1f, baseLevel: 0.78f, alpha: 0.68f, edgeFade: 1f, endFade: 0.05f, noise: 0f);
            for (int i = 0; i < bodyLocal.Count; i++)
            {
                var p = planetRefs[i];
                bool current = flags[i];
                Vector3 local = bodyLocal[i];
                TextMesh tm = null;
                if (labelVis[i])
                {
                    var labelGo = new GameObject("Holo_Label_" + p.PlanetId);
                    labelGo.transform.SetParent(_spin, false);
                    labelGo.transform.position = _spin.position + labelPos[i];
                    tm = labelGo.AddComponent<TextMesh>();
                    if (font != null) tm.font = font;
                    tm.text = current ? ShortName(p.Name).ToUpperInvariant() + "\n<size=24>NAVE-MÃE AQUI</size>" : ShortName(p.Name);
                    tm.richText = true;
                    tm.fontSize = 72;
                    tm.fontStyle = FontStyle.Bold;
                    tm.characterSize = current ? 0.0094f : 0.0074f;
                    tm.anchor = TextAnchor.MiddleCenter;
                    tm.alignment = TextAlignment.Center;
                    tm.color = current ? new Color(1f, 0.92f, 0.56f, 1f) : new Color(0.80f, 0.97f, 1f, 0.98f);
                    var mr = labelGo.GetComponent<MeshRenderer>();
                    if (mr != null)
                    {
                        if (font != null && font.material != null) mr.sharedMaterial = font.material;
                        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                        mr.receiveShadows = false;
                        mr.sortingOrder = 5;
                    }
                    _billboards.Add(labelGo.transform);

                    var leader = ShipAliveKit.Line("Holo_Leader_" + p.PlanetId, _spin, leaderMat, 0.005f, 2);
                    leader.useWorldSpace = false;
                    leader.transform.position = _spin.position;
                    leader.SetPosition(0, local);
                    leader.SetPosition(1, labelPos[i]);
                }

                _planets.Add(new PlanetMarker
                {
                    PlanetId = p.PlanetId,
                    Name = p.Name,
                    IsCurrent = current,
                    Body = bodies[i],
                    Atmosphere = atmosList[i],
                    Ring = ringsList[i],
                    MoonPivot = moonPivots[i],
                    Label = tm,
                    HasRings = hasRingFlags[i],
                    HasSurfaceTexture = hasTexFlags[i],
                    AxialSpinSpeed = spinSpeeds[i],
                    MoonOrbitSpeed = moonSpeeds[i]
                });

                if (current)
                {
                    _haloMat = ShipAliveKit.Energy("Holo_CurrentHalo", gold, new Color(1.75f, 1.42f, 0.65f, 1f), 2f, speed: 0.52f, sharp: 2.2f, baseLevel: 0.56f, alpha: 0.90f);
                    _haloMat.SetVector("_Rings", new Vector4(0.55f, 0.86f, 0f, 0f));
                    _haloMat.SetFloat("_RingWidth", 0.055f);
                    _haloMat.SetFloat("_Comets", 2f);
                    _currentHalo = ShipAliveKit.MeshObject("Holo_CurrentHalo", _spin, ShipAliveKit.FlatQuad(0.36f * K, 0.36f * K, "HoloHalo"), _haloMat, _spin.position + local).transform;

                    var beamMat = ShipAliveKit.Energy("Holo_CurrentBeam", gold, new Color(1.70f, 1.38f, 0.68f, 1f), 0f, speed: 1.1f, freq: 3f, sharp: 2f, baseLevel: 0.46f, alpha: 0.84f, endFade: 0.18f);
                    var beam = ShipAliveKit.Line("Holo_CurrentBeam", _spin, beamMat, 0.013f * K, 2);
                    beam.useWorldSpace = false;
                    beam.transform.position = _spin.position;
                    beam.SetPosition(0, new Vector3(local.x, -0.10f * K, local.z));
                    beam.SetPosition(1, local + Vector3.up * 0.28f * K);

                    var shipMat = ShipAliveKit.Hologram("Holo_ShipMarker", gold, new Color(1.80f, 1.48f, 0.72f, 1f), 0f, alpha: 1.12f);
                    _shipMarker = ShipAliveKit.MeshObject("Holo_ShipMarker", _spin, ShipAliveKit.Octahedron(0.038f * K, "HoloShipMarker"), shipMat, _spin.position + local + Vector3.up * 0.28f * K).transform;
                    _shipMarkerBase = _shipMarker.localPosition;
                }
            }

            _spin.SetParent(_tilt, true);
            _tilt.rotation = Quaternion.Euler(TiltDegrees, 0f, 0f);
        }

        private static void ResolveTableAnchor(GameObject deck1Room, out Vector3 anchorXZ, out float bowlTopY)
        {
            anchorXZ = TableCenter;
            bowlTopY = BowlTopY;
            if (deck1Room == null || !deck1Room.activeInHierarchy) return;

            foreach (var mr in deck1Room.GetComponentsInChildren<MeshRenderer>(false))
            {
                if (mr == null) continue;
                if (!string.Equals(mr.name, "object_0006_0006_2", StringComparison.OrdinalIgnoreCase)) continue;
                var b = mr.bounds;
                if (b.size.y > 0.25f && Vector2.Distance(new Vector2(b.center.x, b.center.z), new Vector2(TableCenter.x, TableCenter.z)) < 3.0f)
                {
                    anchorXZ = new Vector3(b.center.x, 0f, b.center.z);
                    bowlTopY = Mathf.Clamp(b.max.y, 1.65f, 2.05f);
                    return;
                }
            }
        }

        private void BuildWarpHyperlanes(
            Transform parent,
            List<Vector3> bodyLocal,
            List<PlanetNode> planetRefs,
            int currentIdx,
            Color cyan,
            Color gold,
            ShipAliveTier tier)
        {
            Vector3 from = bodyLocal[currentIdx];
            var candidates = new List<(int idx, float dist)>();
            for (int i = 0; i < bodyLocal.Count; i++)
            {
                if (i == currentIdx) continue;
                float d = Vector3.Distance(from, bodyLocal[i]);
                candidates.Add((i, d));
            }
            candidates.Sort((a, b) => a.dist.CompareTo(b.dist));

            int maxRoutes = tier == ShipAliveTier.High ? 4 : 2;
            var picked = new List<int>(maxRoutes);
            for (int i = 0; i < candidates.Count && picked.Count < maxRoutes; i++)
                picked.Add(candidates[i].idx);

            var laneMat = ShipAliveKit.Energy("Holo_Hyperlane", cyan, gold, 0f, speed: 0.65f, freq: 4f, sharp: 3.2f, baseLevel: 0.26f, alpha: 0.72f, edgeFade: 1f, endFade: 0.08f, noise: 0.12f);
            const int segs = 24;
            for (int r = 0; r < picked.Count; r++)
            {
                int targetIdx = picked[r];
                Vector3 to = bodyLocal[targetIdx];
                float dist = Vector3.Distance(from, to);
                float arcHeight = Mathf.Clamp(dist * 0.22f, 0.12f, 0.38f) * K;
                Vector3 ctrl = (from + to) * 0.5f + Vector3.up * arcHeight;

                var lr = ShipAliveKit.Line("Holo_Hyperlane_" + planetRefs[targetIdx].PlanetId, parent, laneMat, 0.0085f * K, segs, loop: false);
                lr.useWorldSpace = false;
                lr.transform.position = parent.position;
                for (int s = 0; s < segs; s++)
                {
                    float u = s / (float)(segs - 1);
                    float inv = 1f - u;
                    Vector3 pt = inv * inv * from + 2f * inv * u * ctrl + u * u * to;
                    lr.SetPosition(s, pt);
                }
                HyperlaneCount++;
            }
        }

        private static Transform CreateHoloRing(Transform parent, string name, Vector3 worldPos, float radius, float width, Material mat)
        {
            var lr = ShipAliveKit.Line(name, parent, mat, width, 72, loop: true);
            lr.useWorldSpace = false;
            lr.transform.position = worldPos;
            for (int i = 0; i < 72; i++)
            {
                float a = i / 72f * Mathf.PI * 2f;
                lr.SetPosition(i, new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius));
            }
            return lr.transform;
        }

        public void Tick(float t, Vector3 cameraPos)
        {
            if (_root == null) return;
            _spin.localRotation = Quaternion.Euler(0f, t * 4.2f, 0f);

            if (_coreCorona != null)
            {
                float pulse = 1f + 0.09f * Mathf.Sin(t * 2.6f);
                _coreCorona.localScale = Vector3.one * (0.255f * K * pulse);
            }
            if (_coreAccretion != null)
                _coreAccretion.localRotation = Quaternion.Euler(14f, t * 28f, -10f);

            if (_gyroRingA != null)
                _gyroRingA.localRotation = Quaternion.Euler(14f * Mathf.Sin(t * 0.45f), t * 9.5f, 12f * Mathf.Cos(t * 0.38f));
            if (_gyroRingB != null)
                _gyroRingB.localRotation = Quaternion.Euler(-18f * Mathf.Cos(t * 0.52f), -t * 13.0f, -15f * Mathf.Sin(t * 0.41f));
            if (_emitterLight != null)
                _emitterLight.intensity = 2.4f + 0.55f * Mathf.Sin(t * 2.8f);

            for (int i = 0; i < _planets.Count; i++)
            {
                var m = _planets[i];
                if (m.Body != null)
                {
                    float tiltDeg = AxialTiltsDeg[i % AxialTiltsDeg.Length];
                    m.Body.localRotation = Quaternion.Euler(tiltDeg, i * 33f + t * m.AxialSpinSpeed, tiltDeg * 0.35f);
                }
                if (m.MoonPivot != null)
                    m.MoonPivot.localRotation = Quaternion.Euler(14f * (i % 2 == 0 ? 1f : -1f), i * 45f + t * m.MoonOrbitSpeed, 8f);
            }

            for (int i = 0; i < _billboards.Count; i++)
            {
                var b = _billboards[i];
                if (b == null) continue;
                Vector3 d = b.position - cameraPos; d.y = 0f;
                if (d.sqrMagnitude > 1e-4f) b.rotation = Quaternion.LookRotation(d.normalized, Vector3.up);
            }

            if (_shipMarker != null)
            {
                _shipMarker.localPosition = _shipMarkerBase + Vector3.up * (0.020f * K * Mathf.Sin(t * 2.4f));
                _shipMarker.localRotation = Quaternion.Euler(0f, t * 96f, 0f);
            }
            if (_currentHalo != null)
            {
                float s = 1f + 0.09f * Mathf.Sin(t * 3.1f);
                _currentHalo.localScale = new Vector3(s, 1f, s);
            }
        }
    }
}
