using System.Collections.Generic;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.World;
using UnityEngine;

namespace PlanetDiscover.Presentation.ShipAlive
{
    /// <summary>
    /// Mapa holográfico 3D REAL sobre a mesa da Ponte de Comando (Deck 1): cone de projeção, disco galáctico com braços
    /// espirais, os planetas do setor nas posições reais (StarGalaxySystem.Planets: StarX/StarY/StarZ, cor por bioma),
    /// órbitas, rótulos flutuantes virados para a câmera e a posição atual da Nave-Mãe destacada (anel + feixe + marcador).
    /// Material aditivo ciano com linhas de varredura e flicker (shader ShipAliveHologram).
    /// Mesa real: object_0006_0006_* centro (-32.82, 1.08), tampo y=1.18, cúpula de vidro até y=1.86.
    /// </summary>
    public sealed class StarMapHologramFx
    {
        public static readonly Vector3 TableCenter = new Vector3(-32.82f, 0f, 1.08f);
        public const float TableTopY = 1.18f;
        public const float DiscY = 2.95f;
        public const float MapRadius = 2.1f;
        /// <summary>Escala relativa à primeira versão (raio 1.2): todos os elementos (planetas, rótulos, linhas) acompanham.</summary>
        public const float K = MapRadius / 1.2f;
        /// <summary>Inclinação do plano do holograma em direção à câmera padrão da Ponte (que fica baixa, a +Z), para o mapa ler como mapa e não como linha.</summary>
        public const float TiltDegrees = 30f;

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
                case PlanetBiome.Oceanic: return new Color(0.25f, 0.75f, 2.4f, 1f);
                case PlanetBiome.Volcanic: return new Color(2.6f, 0.75f, 0.2f, 1f);
                case PlanetBiome.Crystalline: return new Color(1.4f, 0.6f, 2.6f, 1f);
                case PlanetBiome.Arid: return new Color(2.4f, 1.6f, 0.45f, 1f);
                default: return new Color(0.4f, 2.2f, 1.2f, 1f);
            }
        }

        public static string ShortName(string name)
        {
            if (string.IsNullOrEmpty(name)) return "?";
            int p = name.IndexOf(" (");
            return p > 0 ? name.Substring(0, p) : name;
        }

        public StarMapHologramFx(Transform parent, StarGalaxySystem galaxy, ShipAliveTier tier)
        {
            _root = new GameObject("ShipAlive_StarMapHologram");
            _root.transform.SetParent(parent, false);
            _root.transform.position = new Vector3(TableCenter.x, 0f, TableCenter.z);
            var t = _root.transform;
            Color cyan = new Color(0.22f, 1.25f, 2.0f, 1f);
            Color rim = new Color(0.9f, 2.4f, 3.0f, 1f);
            Color gold = new Color(2.6f, 1.7f, 0.5f, 1f);
            var c = _root.transform.position;

            // emissor e cone de projeção
            var emitterMat = ShipAliveKit.Energy("Holo_Emitter", cyan * 0.6f, rim * 0.5f, 1f, alpha: 0.85f);
            ShipAliveKit.CrossGlow("Holo_EmitterGlow", t, new Vector3(c.x, 1.90f, c.z), 0.75f, emitterMat);
            var coneMat = ShipAliveKit.Hologram("Holo_ProjectorCone", new Color(0.18f, 0.95f, 1.7f, 1f), rim, 2f, alpha: 0.62f);
            ShipAliveKit.MeshObject("Holo_ProjectorCone", t, ShipAliveKit.Cylinder(0.22f, MapRadius * 0.62f, DiscY - 1.86f - 0.05f, 48, "HoloCone"), coneMat, new Vector3(c.x, 1.86f, c.z));
            // poeira/partículas de luz subindo dentro do feixe do projetor
            var coneMoteMat = ShipAliveKit.Energy("Holo_ConeMote", new Color(0.4f, 1.7f, 2.6f, 1f), new Color(2.2f, 3f, 3.4f, 1f), 1f, alpha: 0.9f);
            ShipAliveKit.RisingMotes("Holo_ConeMotes", t, new Vector3(c.x, 1.90f, c.z), 0.42f, DiscY - 1.98f, tier == ShipAliveTier.High ? 44 : 14, tier == ShipAliveTier.High ? 16f : 5f, coneMoteMat, Color.white);

            _spin = new GameObject("Holo_Spin").transform;
            _spin.SetParent(t, false);
            _spin.position = new Vector3(c.x, DiscY, c.z);
            _tilt = new GameObject("Holo_Tilt").transform;
            _tilt.SetParent(t, false);
            _tilt.position = _spin.position;

            // disco galáctico (braços espirais + grade polar + estrelas) e um segundo disco tênue levemente inclinado
            var discMat = ShipAliveKit.Hologram("Holo_GalaxyDisc", cyan * 1.15f, new Color(1.8f, 2.8f, 3.4f, 1f), 1f, alpha: 0.95f);
            ShipAliveKit.MeshObject("Holo_GalaxyDisc", _spin, ShipAliveKit.FlatQuad(MapRadius * 2.1f, MapRadius * 2.1f, "HoloDisc"), discMat, _spin.position);
            if (tier == ShipAliveTier.High)
            {
                var disc2 = ShipAliveKit.Hologram("Holo_GalaxyDisc2", new Color(0.4f, 0.6f, 1.8f, 1f), rim, 1f, alpha: 0.25f);
                disc2.SetFloat("_Twist", 3.5f); disc2.SetFloat("_Arms", 2f); disc2.SetFloat("_Spin", -0.08f);
                var d2 = ShipAliveKit.MeshObject("Holo_GalaxyDisc2", _spin, ShipAliveKit.FlatQuad(MapRadius * 1.7f, MapRadius * 1.7f, "HoloDisc2"), disc2, _spin.position + Vector3.up * 0.04f);
                d2.transform.localRotation = Quaternion.Euler(6f, 0f, 3f);
            }

            // estrela central do setor
            var coreMat = ShipAliveKit.Energy("Holo_CoreStar", new Color(0.7f, 1.1f, 1.5f, 1f), new Color(1.5f, 1.35f, 1.1f, 1f), 1f, alpha: 0.55f);
            ShipAliveKit.CrossGlow("Holo_CoreStar", _spin, _spin.position, 0.28f, coreMat);
            // véu de brilho suave sob o disco e anel de borda brilhante (leitura de longe + bloom tasteful)
            var hazeMat = ShipAliveKit.Energy("Holo_Haze", new Color(0.12f, 0.7f, 1.3f, 1f), new Color(0.4f, 1.4f, 2.2f, 1f), 1f, alpha: 0.20f);
            ShipAliveKit.CrossGlow("Holo_Haze", _spin, _spin.position, MapRadius * 1.5f, hazeMat);
            var rimMat = ShipAliveKit.Energy("Holo_EdgeRing", new Color(0.3f, 1.5f, 2.4f, 1f), new Color(2.0f, 2.9f, 3.3f, 1f), 0f, speed: 0.15f, freq: 6f, sharp: 2.5f, baseLevel: 0.55f, alpha: 0.95f, edgeFade: 1f, endFade: 0f, noise: 0f);
            var edge = ShipAliveKit.Line("Holo_EdgeRing", _spin, rimMat, 0.022f, 96, loop: true);
            edge.useWorldSpace = false;
            edge.transform.position = _spin.position;
            for (int i = 0; i < 96; i++) { float a = i / 96f * Mathf.PI * 2f; edge.SetPosition(i, new Vector3(Mathf.Cos(a) * MapRadius * 0.99f, 0f, Mathf.Sin(a) * MapRadius * 0.99f)); }

            // planetas do jogo nas posições reais
            var planets = galaxy != null ? galaxy.Planets : null;
            CurrentPlanetId = galaxy != null && galaxy.Ship != null ? galaxy.Ship.CurrentPlanetId : null;
            float maxR = 0.01f;
            if (planets != null)
                foreach (var p in planets) maxR = Mathf.Max(maxR, new Vector2(p.StarX, p.StarZ).magnitude, Mathf.Abs(p.StarY));
            var orbitMat = ShipAliveKit.Energy("Holo_Orbit", new Color(0.15f, 0.8f, 1.4f, 1f), rim, 0f, speed: 0.05f, freq: 40f, sharp: 2f, baseLevel: 0.25f, alpha: 0.35f, edgeFade: 1f, endFade: 0f, noise: 0f);
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (planets != null)
            {
                foreach (var p in planets)
                {
                    bool current = p.PlanetId == CurrentPlanetId;
                    Vector3 local = MapStarToLocal(p.StarX, p.StarY, p.StarZ, maxR);
                    Vector3 world = _spin.position + local;
                    var bodyMat = ShipAliveKit.Hologram("Holo_Planet_" + p.PlanetId, BiomeColor(p.Biome) * 0.8f, BiomeColor(p.Biome) * 1.4f, 0f, alpha: 1.1f);
                    var body = ShipAliveKit.MeshObject("Holo_Planet_" + p.PlanetId, _spin, ShipAliveKit.Sphere(), bodyMat, world);
                    body.transform.localScale = Vector3.one * (current ? 0.13f : 0.085f) * K;
                    // órbita (círculo no plano do disco pelo raio do planeta) + haste até o plano
                    float orbitR = new Vector2(local.x, local.z).magnitude;
                    if (tier == ShipAliveTier.High || current)
                    {
                        var orbit = ShipAliveKit.Line("Holo_Orbit_" + p.PlanetId, _spin, orbitMat, 0.006f * K, 64, loop: true);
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
                        var stem = ShipAliveKit.Line("Holo_Stem_" + p.PlanetId, _spin, orbitMat, 0.004f * K, 2);
                        stem.useWorldSpace = false;
                        stem.transform.position = _spin.position;
                        stem.SetPosition(0, new Vector3(local.x, 0f, local.z));
                        stem.SetPosition(1, local);
                    }
                    // rótulo
                    var labelGo = new GameObject("Holo_Label_" + p.PlanetId);
                    labelGo.transform.SetParent(_spin, false);
                    labelGo.transform.position = world + Vector3.up * ((current ? 0.17f : 0.10f) + (current ? 0f : (_planets.Count % 3) * 0.06f)) * K;
                    var tm = labelGo.AddComponent<TextMesh>();
                    tm.font = font;
                    tm.text = current ? ShortName(p.Name).ToUpperInvariant() + "\n<size=24>NAVE-MÃE AQUI</size>" : ShortName(p.Name);
                    tm.richText = true;
                    tm.fontSize = 48;
                    tm.characterSize = (current ? 0.0105f : 0.0078f) * K * 1.45f;
                    tm.anchor = TextAnchor.LowerCenter;
                    tm.alignment = TextAlignment.Center;
                    tm.color = current ? new Color(1f, 0.86f, 0.42f, 1f) : new Color(0.62f, 0.95f, 1f, 0.92f);
                    var mr = labelGo.GetComponent<MeshRenderer>();
                    if (font != null) mr.sharedMaterial = font.material;
                    mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    _billboards.Add(labelGo.transform);
                    _planets.Add(new PlanetMarker { PlanetId = p.PlanetId, Name = p.Name, IsCurrent = current, Body = body.transform, Label = tm });

                    if (current)
                    {
                        _haloMat = ShipAliveKit.Energy("Holo_CurrentHalo", gold, new Color(3f, 2.4f, 1.2f, 1f), 2f, speed: 0.6f, sharp: 2f, baseLevel: 0.6f, alpha: 1f);
                        _haloMat.SetVector("_Rings", new Vector4(0.55f, 0.85f, 0f, 0f));
                        _haloMat.SetFloat("_RingWidth", 0.06f);
                        _haloMat.SetFloat("_Comets", 2f);
                        _currentHalo = ShipAliveKit.MeshObject("Holo_CurrentHalo", _spin, ShipAliveKit.FlatQuad(0.36f * K, 0.36f * K, "HoloHalo"), _haloMat, world).transform;
                        var beamMat = ShipAliveKit.Energy("Holo_CurrentBeam", gold, new Color(3f, 2.6f, 1.6f, 1f), 0f, speed: 1.2f, freq: 3f, sharp: 2f, baseLevel: 0.4f, alpha: 0.9f, endFade: 0.2f);
                        var beam = ShipAliveKit.Line("Holo_CurrentBeam", _spin, beamMat, 0.012f * K, 2);
                        beam.useWorldSpace = false;
                        beam.transform.position = _spin.position;
                        beam.SetPosition(0, new Vector3(local.x, -0.12f * K, local.z));
                        beam.SetPosition(1, local + Vector3.up * 0.32f * K);
                        _beam = beam.transform;
                        var shipMat = ShipAliveKit.Hologram("Holo_ShipMarker", gold, new Color(3f, 2.6f, 1.4f, 1f), 0f, alpha: 1.2f);
                        _shipMarker = ShipAliveKit.MeshObject("Holo_ShipMarker", _spin, ShipAliveKit.Octahedron(0.035f * K, "HoloShipMarker"), shipMat, world + Vector3.up * 0.32f * K).transform;
                        _shipMarkerBase = _shipMarker.localPosition;
                    }
                }
            }

            // inclina o plano do mapa para a câmera da Ponte (os filhos acompanham rigidamente)
            _spin.SetParent(_tilt, true);
            _tilt.rotation = Quaternion.Euler(TiltDegrees, 0f, 0f);
        }

        public void Tick(float t, Vector3 cameraPos)
        {
            if (_root == null) return;
            _spin.localRotation = Quaternion.Euler(0f, t * 4.5f, 0f);
            for (int i = 0; i < _billboards.Count; i++)
            {
                var b = _billboards[i];
                if (b == null) continue;
                Vector3 d = b.position - cameraPos; d.y = 0f;
                if (d.sqrMagnitude > 1e-4f) b.rotation = Quaternion.LookRotation(d.normalized, Vector3.up);
            }
            if (_shipMarker != null)
            {
                _shipMarker.localPosition = _shipMarkerBase + Vector3.up * (0.025f * K * Mathf.Sin(t * 2.2f));
                _shipMarker.localRotation = Quaternion.Euler(0f, t * 90f, 0f);
            }
            if (_currentHalo != null)
            {
                float s = 1f + 0.12f * Mathf.Sin(t * 3.1f);
                _currentHalo.localScale = new Vector3(s, 1f, s);
            }
        }
    }
}
