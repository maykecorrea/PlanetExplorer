using System.Collections.Generic;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.World;
using UnityEngine;

namespace PlanetDiscover.Presentation.ShipAlive
{
    /// <summary>
    /// Mapa holográfico 3D REAL sobre a mesa da Ponte de Comando (Deck 1): cone de projeção, disco galáctico com braços
    /// espirais, os planetas do setor nas posições reais (StarGalaxySystem.Planets: StarX/StarY/StarZ, cor por bioma),
    /// órbitas, rótulos com linhas-guia (layout radial sem sobreposição) e a posição atual da Nave-Mãe destacada.
    /// Material aditivo ciano controlado (HDR ~1.2–1.6, sem camadas empilhadas no núcleo) com varredura e flicker.
    /// Mesa real: object_0006_0006_* centro (-32.82, 1.08), tampo y=1.18, cúpula de vidro até y=1.86.
    /// </summary>
    public sealed class StarMapHologramFx
    {
        public static readonly Vector3 TableCenter = new Vector3(-32.82f, 0f, 1.08f);
        public const float TableTopY = 1.18f;
        public const float DiscY = 2.38f;
        public const float MapRadius = 1.7f;
        /// <summary>Escala relativa à primeira versão (raio 1.2): planetas e marcadores acompanham.</summary>
        public const float K = MapRadius / 1.2f;
        /// <summary>Inclinação suave do plano para a câmera da Ponte (baixa, a +Z), sem jogar o disco no teto.</summary>
        public const float TiltDegrees = 18f;
        /// <summary>Raio XZ (mundo) que a tripulação deve respeitar para não entrar no volume do holograma (disco + corpo).</summary>
        public const float CrewExclusionRadius = MapRadius + 0.65f;
        public const float InnerLabelHideFraction = 0.38f;
        public const float MinLabelSeparation = 0.34f;

        public sealed class PlanetMarker
        {
            public string PlanetId;
            public string Name;
            public bool IsCurrent;
            public Transform Body;
            public TextMesh Label;
        }

        private readonly GameObject _root;
        private readonly Transform _spin;
        private readonly Transform _tilt;
        private readonly List<PlanetMarker> _planets = new List<PlanetMarker>();
        private readonly List<Transform> _billboards = new List<Transform>();
        private readonly Transform _shipMarker, _currentHalo, _beam;
        private readonly Transform _gyroRingA, _gyroRingB;
        private readonly Light _emitterLight;
        private readonly Material _haloMat;
        private Vector3 _shipMarkerBase;

        public GameObject Root => _root;
        public IReadOnlyList<PlanetMarker> Planets => _planets;
        public string CurrentPlanetId { get; private set; }

        /// <summary>Converte a posição estelar do planeta para a posição local no holograma (pura, testável).</summary>
        public static Vector3 MapStarToLocal(float starX, float starY, float starZ, float maxRadialDistance, float mapRadius = MapRadius)
        {
            float s = maxRadialDistance > 0.01f ? (mapRadius * 0.92f) / maxRadialDistance : 0.03f;
            return new Vector3(starX * s, starY * s * 0.9f, starZ * s);
        }

        public static Color BiomeColor(PlanetBiome biome)
        {
            switch (biome)
            {
                case PlanetBiome.Oceanic: return new Color(0.25f, 0.75f, 1.6f, 1f);
                case PlanetBiome.Volcanic: return new Color(1.6f, 0.6f, 0.2f, 1f);
                case PlanetBiome.Crystalline: return new Color(1.2f, 0.55f, 1.6f, 1f);
                case PlanetBiome.Arid: return new Color(1.6f, 1.15f, 0.4f, 1f);
                default: return new Color(0.35f, 1.5f, 1.0f, 1f);
            }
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
                labelLocal[i] = new Vector3(dir.x * labelR, p.y + (cur ? 0.14f : 0.10f), dir.y * labelR);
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
        {
            _root = new GameObject("ShipAlive_StarMapHologram");
            _root.transform.SetParent(parent, false);
            _root.transform.position = new Vector3(TableCenter.x, 0f, TableCenter.z);
            var t = _root.transform;
            Color cyan = new Color(0.24f, 1.25f, 1.70f, 1f);
            Color rim = new Color(0.62f, 1.50f, 1.75f, 1f);
            Color gold = new Color(1.55f, 1.18f, 0.48f, 1f);
            var c = _root.transform.position;

            // emissor holográfico sobre a cúpula 3D + luz ciano iluminando o vidro + cone de projeção + motes no feixe
            var emitterMat = ShipAliveKit.Energy("Holo_Emitter", cyan * 0.85f, rim * 0.9f, 1f, alpha: 0.58f);
            ShipAliveKit.CrossGlow("Holo_EmitterGlow", t, new Vector3(c.x, 1.86f, c.z), 0.42f, emitterMat);
            var emitterRingMat = ShipAliveKit.Energy("Holo_EmitterBaseRings", cyan, gold, 2f, speed: 0.35f, sharp: 2.2f, baseLevel: 0.45f, alpha: 0.85f);
            emitterRingMat.SetVector("_Rings", new Vector4(0.55f, 0.85f, 0.96f, 0f));
            emitterRingMat.SetFloat("_RingWidth", 0.035f);
            emitterRingMat.SetFloat("_Comets", 3f);
            ShipAliveKit.MeshObject("Holo_EmitterBaseRings", t, ShipAliveKit.FlatQuad(1.05f, 1.05f, "HoloEmitterRings"), emitterRingMat, new Vector3(c.x, 1.85f, c.z));

            var coneMat = ShipAliveKit.Hologram("Holo_ProjectorCone", new Color(0.18f, 0.82f, 1.35f, 1f), rim, 2f, alpha: 0.46f);
            ShipAliveKit.MeshObject("Holo_ProjectorCone", t, ShipAliveKit.Cylinder(0.22f, MapRadius * 0.62f, DiscY - 1.84f, 48, "HoloCone"), coneMat, new Vector3(c.x, 1.84f, c.z));
            var coneMoteMat = ShipAliveKit.Energy("Holo_ConeMote", new Color(0.32f, 1.25f, 1.65f, 1f), new Color(0.85f, 1.55f, 1.75f, 1f), 1f, alpha: 0.70f);
            ShipAliveKit.RisingMotes("Holo_ConeMotes", t, new Vector3(c.x, 1.86f, c.z), 0.38f, DiscY - 1.90f,
                tier == ShipAliveTier.High ? 28 : 12, tier == ShipAliveTier.High ? 9f : 4f, coneMoteMat, Color.white);

            var lightGo = new GameObject("Holo_EmitterLight");
            lightGo.transform.SetParent(t, false);
            lightGo.transform.position = new Vector3(c.x, 1.98f, c.z);
            _emitterLight = lightGo.AddComponent<Light>();
            _emitterLight.type = LightType.Point;
            _emitterLight.color = new Color(0.22f, 0.90f, 1.00f);
            _emitterLight.intensity = 2.2f;
            _emitterLight.range = 4.4f;
            _emitterLight.shadows = LightShadows.None;

            _spin = new GameObject("Holo_Spin").transform;
            _spin.SetParent(t, false);
            _spin.position = new Vector3(c.x, DiscY, c.z);
            _tilt = new GameObject("Holo_Tilt").transform;
            _tilt.SetParent(t, false);
            _tilt.position = _spin.position;

            // disco galáctico principal + segunda camada espiral sutil
            var discMat = ShipAliveKit.Hologram("Holo_GalaxyDisc", cyan, rim, 1f, alpha: 0.72f);
            ShipAliveKit.MeshObject("Holo_GalaxyDisc", _spin, ShipAliveKit.FlatQuad(MapRadius * 2.05f, MapRadius * 2.05f, "HoloDisc"), discMat, _spin.position);
            if (tier == ShipAliveTier.High)
            {
                var disc2 = ShipAliveKit.Hologram("Holo_GalaxyDisc2", new Color(0.28f, 0.55f, 1.35f, 1f), rim, 1f, alpha: 0.22f);
                disc2.SetFloat("_Twist", 3.5f); disc2.SetFloat("_Arms", 2f); disc2.SetFloat("_Spin", -0.08f);
                var d2 = ShipAliveKit.MeshObject("Holo_GalaxyDisc2", _spin, ShipAliveKit.FlatQuad(MapRadius * 1.55f, MapRadius * 1.55f, "HoloDisc2"), disc2, _spin.position + Vector3.up * 0.03f);
                d2.transform.localRotation = Quaternion.Euler(5f, 0f, 2f);
            }

            // núcleo galáctico + anel externo + 2 anéis giroscópicos holográficos orbitando o mapa
            var coreMat = ShipAliveKit.Energy("Holo_CoreStar", new Color(0.50f, 1.30f, 1.65f, 1f), new Color(0.85f, 1.55f, 1.75f, 1f), 1f, alpha: 0.85f);
            ShipAliveKit.MeshObject("Holo_CoreStar", _spin, ShipAliveKit.Sphere(), coreMat, _spin.position).transform.localScale = Vector3.one * 0.13f;
            var rimMat = ShipAliveKit.Energy("Holo_EdgeRing", new Color(0.24f, 1.05f, 1.50f, 1f), new Color(0.80f, 1.50f, 1.75f, 1f), 0f, speed: 0.14f, freq: 6f, sharp: 2.4f, baseLevel: 0.52f, alpha: 0.85f, edgeFade: 1f, endFade: 0f, noise: 0f);
            var edge = ShipAliveKit.Line("Holo_EdgeRing", _spin, rimMat, 0.024f, 96, loop: true);
            edge.useWorldSpace = false;
            edge.transform.position = _spin.position;
            for (int i = 0; i < 96; i++)
            {
                float a = i / 96f * Mathf.PI * 2f;
                edge.SetPosition(i, new Vector3(Mathf.Cos(a) * MapRadius * 0.99f, 0f, Mathf.Sin(a) * MapRadius * 0.99f));
            }

            var gyroMatA = ShipAliveKit.Energy("Holo_GyroRingA", cyan, gold, 0f, speed: 0.22f, freq: 8f, sharp: 3.0f, baseLevel: 0.30f, alpha: 0.65f, edgeFade: 1f, endFade: 0f, noise: 0f);
            _gyroRingA = CreateHoloRing(_tilt, "Holo_GyroRingA", _tilt.position, MapRadius * 1.04f, 0.014f, gyroMatA);
            var gyroMatB = ShipAliveKit.Energy("Holo_GyroRingB", new Color(0.22f, 0.90f, 1.45f, 1f), rim, 0f, speed: -0.18f, freq: 12f, sharp: 3.2f, baseLevel: 0.24f, alpha: 0.52f, edgeFade: 1f, endFade: 0f, noise: 0f);
            _gyroRingB = CreateHoloRing(_tilt, "Holo_GyroRingB", _tilt.position, MapRadius * 0.82f, 0.011f, gyroMatB);

            var planets = galaxy != null ? galaxy.Planets : null;
            CurrentPlanetId = galaxy != null && galaxy.Ship != null ? galaxy.Ship.CurrentPlanetId : null;
            float maxR = 0.01f;
            if (planets != null)
                foreach (var p in planets) maxR = Mathf.Max(maxR, new Vector2(p.StarX, p.StarZ).magnitude, Mathf.Abs(p.StarY));
            var orbitMat = ShipAliveKit.Energy("Holo_Orbit", new Color(0.18f, 0.82f, 1.32f, 1f), rim, 0f, speed: 0.05f, freq: 40f, sharp: 2f, baseLevel: 0.28f, alpha: 0.42f, edgeFade: 1f, endFade: 0f, noise: 0f);
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            var bodyLocal = new List<Vector3>();
            var flags = new List<bool>();
            var names = new List<string>();
            var planetRefs = new List<PlanetNode>();
            var bodies = new List<Transform>();
            if (planets != null)
            {
                foreach (var p in planets)
                {
                    bool current = p.PlanetId == CurrentPlanetId;
                    Vector3 local = MapStarToLocal(p.StarX, p.StarY, p.StarZ, maxR);
                    var bodyMat = ShipAliveKit.Hologram("Holo_Planet_" + p.PlanetId, BiomeColor(p.Biome) * 0.90f, BiomeColor(p.Biome), 0f, alpha: 1.05f);
                    var body = ShipAliveKit.MeshObject("Holo_Planet_" + p.PlanetId, _spin, ShipAliveKit.Sphere(), bodyMat, _spin.position + local);
                    body.transform.localScale = Vector3.one * (current ? 0.135f : 0.088f) * K;
                    float orbitR = new Vector2(local.x, local.z).magnitude;
                    if (tier == ShipAliveTier.High || current)
                    {
                        var orbit = ShipAliveKit.Line("Holo_Orbit_" + p.PlanetId, _spin, orbitMat, 0.0065f * K, 64, loop: true);
                        orbit.useWorldSpace = false;
                        orbit.transform.position = _spin.position;
                        for (int i = 0; i < 64; i++)
                        {
                            float a = i / 64f * Mathf.PI * 2f;
                            orbit.SetPosition(i, new Vector3(Mathf.Cos(a) * orbitR, 0f, Mathf.Sin(a) * orbitR));
                        }
                    }
                    if (Mathf.Abs(local.y) > 0.02f)
                    {
                        var stem = ShipAliveKit.Line("Holo_Stem_" + p.PlanetId, _spin, orbitMat, 0.0045f * K, 2);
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
                }
            }

            LayoutLabels(bodyLocal, flags, names, MapRadius, out var labelPos, out var labelVis);
            var leaderMat = ShipAliveKit.Energy("Holo_Leader", new Color(0.24f, 0.96f, 1.35f, 1f), rim, 0f, speed: 0f, freq: 1f, sharp: 1f, baseLevel: 0.75f, alpha: 0.65f, edgeFade: 1f, endFade: 0.05f, noise: 0f);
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
                    tm.characterSize = current ? 0.0092f : 0.0074f;
                    tm.anchor = TextAnchor.MiddleCenter;
                    tm.alignment = TextAlignment.Center;
                    tm.color = current ? new Color(1f, 0.90f, 0.52f, 1f) : new Color(0.76f, 0.96f, 1f, 0.98f);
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
                _planets.Add(new PlanetMarker { PlanetId = p.PlanetId, Name = p.Name, IsCurrent = current, Body = bodies[i], Label = tm });

                if (current)
                {
                    _haloMat = ShipAliveKit.Energy("Holo_CurrentHalo", gold, new Color(1.65f, 1.35f, 0.60f, 1f), 2f, speed: 0.5f, sharp: 2f, baseLevel: 0.52f, alpha: 0.85f);
                    _haloMat.SetVector("_Rings", new Vector4(0.55f, 0.85f, 0f, 0f));
                    _haloMat.SetFloat("_RingWidth", 0.06f);
                    _haloMat.SetFloat("_Comets", 2f);
                    _currentHalo = ShipAliveKit.MeshObject("Holo_CurrentHalo", _spin, ShipAliveKit.FlatQuad(0.32f * K, 0.32f * K, "HoloHalo"), _haloMat, _spin.position + local).transform;
                    var beamMat = ShipAliveKit.Energy("Holo_CurrentBeam", gold, new Color(1.60f, 1.30f, 0.62f, 1f), 0f, speed: 1.0f, freq: 3f, sharp: 2f, baseLevel: 0.42f, alpha: 0.80f, endFade: 0.2f);
                    var beam = ShipAliveKit.Line("Holo_CurrentBeam", _spin, beamMat, 0.012f * K, 2);
                    beam.useWorldSpace = false;
                    beam.transform.position = _spin.position;
                    beam.SetPosition(0, new Vector3(local.x, -0.10f * K, local.z));
                    beam.SetPosition(1, local + Vector3.up * 0.24f * K);
                    _beam = beam.transform;
                    var shipMat = ShipAliveKit.Hologram("Holo_ShipMarker", gold, new Color(1.60f, 1.35f, 0.65f, 1f), 0f, alpha: 1.05f);
                    _shipMarker = ShipAliveKit.MeshObject("Holo_ShipMarker", _spin, ShipAliveKit.Octahedron(0.032f * K, "HoloShipMarker"), shipMat, _spin.position + local + Vector3.up * 0.24f * K).transform;
                    _shipMarkerBase = _shipMarker.localPosition;
                }
            }

            _spin.SetParent(_tilt, true);
            _tilt.rotation = Quaternion.Euler(TiltDegrees, 0f, 0f);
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
            _spin.localRotation = Quaternion.Euler(0f, t * 4.5f, 0f);
            if (_gyroRingA != null)
                _gyroRingA.localRotation = Quaternion.Euler(14f * Mathf.Sin(t * 0.45f), t * 9.5f, 12f * Mathf.Cos(t * 0.38f));
            if (_gyroRingB != null)
                _gyroRingB.localRotation = Quaternion.Euler(-18f * Mathf.Cos(t * 0.52f), -t * 13.0f, -15f * Mathf.Sin(t * 0.41f));
            if (_emitterLight != null)
                _emitterLight.intensity = 2.0f + 0.45f * Mathf.Sin(t * 2.8f);
            for (int i = 0; i < _billboards.Count; i++)
            {
                var b = _billboards[i];
                if (b == null) continue;
                Vector3 d = b.position - cameraPos; d.y = 0f;
                if (d.sqrMagnitude > 1e-4f) b.rotation = Quaternion.LookRotation(d.normalized, Vector3.up);
            }
            if (_shipMarker != null)
            {
                _shipMarker.localPosition = _shipMarkerBase + Vector3.up * (0.018f * K * Mathf.Sin(t * 2.2f));
                _shipMarker.localRotation = Quaternion.Euler(0f, t * 90f, 0f);
            }
            if (_currentHalo != null)
            {
                float s = 1f + 0.08f * Mathf.Sin(t * 3.1f);
                _currentHalo.localScale = new Vector3(s, 1f, s);
            }
        }
    }
}
