using System.Collections.Generic;
using PlanetDiscover.Core.SquadBattle;
using UnityEngine;

namespace PlanetDiscover.Presentation.SquadBattle
{
    /// <summary>
    /// Névoa de guerra no mundo (quad translúcido com bordas suaves e transição animada) + pintura do minimapa
    /// (terreno, névoa, recursos, unidades/construções por facção, trapézio da câmera e pings de alerta).
    /// </summary>
    public sealed class SquadFogAndMinimap
    {
        public Texture2D FogTexture { get; private set; }
        public Texture2D MinimapTexture { get; private set; }
        private readonly SquadBattleSim _sim;
        private readonly SquadFaction _viewer;
        private readonly int _w, _h;
        private readonly float[] _alpha;
        private readonly Color32[] _fogPx;
        private readonly Color32[] _terrainMini;
        private readonly Color32[] _miniPx;
        private readonly int _miniSize;
        private GameObject _quad;
        private Material _fogMat;
        private readonly List<(Vector2 pos, float t, Color32 col)> _pings = new List<(Vector2, float, Color32)>();

        private static readonly Color32 OrganicNodeColor = new Color32(62, 232, 118, 255);
        private static readonly Color32 AllyGroundColor = new Color32(80, 255, 120, 255);
        private static readonly Color32 AllyAirColor = new Color32(86, 218, 255, 255);
        private static readonly Color32 AllyCosmicColor = new Color32(190, 248, 255, 255);
        private static readonly Color32 AllyCloakedColor = new Color32(88, 178, 204, 255);
        private static readonly Color32 EnemyGroundColor = new Color32(255, 60, 90, 255);
        private static readonly Color32 EnemyAirColor = new Color32(255, 128, 52, 255);
        private static readonly Color32 EnemyCosmicColor = new Color32(236, 94, 255, 255);
        private static readonly Color32 NeutralColor32 = new Color32(255, 210, 60, 255);
        private static readonly Color32 DetectorRingColor = new Color32(64, 235, 255, 255);

        public SquadFogAndMinimap(SquadBattleSim sim, SquadFaction viewer, Texture2D groundTexture, Transform parent, int miniSize = 168)
        {
            _sim = sim; _viewer = viewer;
            _w = sim.Grid.Width; _h = sim.Grid.Height;
            _alpha = new float[_w * _h];
            for (int i = 0; i < _alpha.Length; i++) _alpha[i] = 1f;
            _fogPx = new Color32[_w * _h];
            FogTexture = new Texture2D(_w, _h, TextureFormat.RGBA32, false) { name = "SquadFog", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            _miniSize = miniSize;
            MinimapTexture = new Texture2D(miniSize, miniSize, TextureFormat.RGBA32, false) { name = "SquadMinimap", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            _terrainMini = new Color32[miniSize * miniSize];
            _miniPx = new Color32[miniSize * miniSize];
            for (int y = 0; y < miniSize; y++)
                for (int x = 0; x < miniSize; x++)
                {
                    Color c = groundTexture != null
                        ? groundTexture.GetPixelBilinear((x + 0.5f) / miniSize, (y + 0.5f) / miniSize)
                        : new Color(0.2f, 0.32f, 0.28f);
                    int tx = x * _w / miniSize, tz = y * _h / miniSize;
                    if (sim.Grid.IsTerrainBlocked(tx, tz)) c = Color.Lerp(c, new Color(0.08f, 0.08f, 0.1f), 0.6f);
                    _terrainMini[y * miniSize + x] = c * 1.15f;
                }

            float size = sim.Grid.WorldWidth;
            _fogMat = SquadVisualKit.CreateOwnedTransparent(Color.white, FogTexture, false, 10);
            _quad = SquadVisualKit.CreateQuadObject(
                "FogOfWar",
                parent,
                new Vector3(size * 0.5f, 0.35f, size * 0.5f),
                Quaternion.Euler(90f, 0f, 0f),
                new Vector3(size, size, 1f),
                _fogMat,
                castShadows: false,
                receiveShadows: false);
            UpdateFog(10f);
        }

        public void Dispose()
        {
            if (_quad != null)
            {
                SquadVisualKit.SafeDestroy(_quad);
                _quad = null;
            }
            if (_fogMat != null)
            {
                SquadVisualKit.SafeDestroy(_fogMat);
                _fogMat = null;
            }
            if (FogTexture != null)
            {
                SquadVisualKit.SafeDestroy(FogTexture);
                FogTexture = null;
            }
            if (MinimapTexture != null)
            {
                SquadVisualKit.SafeDestroy(MinimapTexture);
                MinimapTexture = null;
            }
        }

        public void SetFogVisible(bool on) { if (_quad != null) _quad.SetActive(on); }

        /// <summary>Transição suave (inexplorado 92% preto, explorado 55%, visível 0%).</summary>
        public void UpdateFog(float dt)
        {
            var raw = _sim.Fog.Raw(_viewer);
            float k = Mathf.Clamp01(dt * 6f);
            for (int i = 0; i < raw.Length; i++)
            {
                float target = !_sim.FogEnabled ? 0f : raw[i] == SquadFog.Visible ? 0f : raw[i] == SquadFog.Explored ? 0.55f : 0.93f;
                _alpha[i] = Mathf.Lerp(_alpha[i], target, k);
                _fogPx[i] = new Color32(4, 6, 12, (byte)(_alpha[i] * 255f));
            }
            FogTexture.SetPixels32(_fogPx);
            FogTexture.Apply(false);
        }

        public void Ping(Vector2 worldXZ) => Ping(worldXZ, new Color(1f, 0.27f, 0.27f, 1f));

        public void Ping(Vector2 worldXZ, Color color)
        {
            color.a = 1f;
            _pings.Add((worldXZ, Time.unscaledTime, (Color32)color));
        }

        private static Color32 CreepCampColor(int level)
        {
            if (level >= 8) return new Color32(218, 92, 255, 255); // Boss
            if (level >= 6) return new Color32(255, 78, 72, 255);  // Vermelho
            if (level >= 4) return new Color32(255, 166, 52, 255); // Laranja
            return new Color32(96, 238, 118, 255);                 // Verde
        }

        public void UpdateMinimap(SquadRtsCamera cam, ICollection<int> selected)
        {
            int n = _miniSize;
            float world = _sim.Grid.WorldWidth;
            var raw = _sim.Fog.Raw(_viewer);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    int tx = x * _w / n, tz = y * _h / n;
                    byte f = _sim.FogEnabled ? raw[tz * _w + tx] : SquadFog.Visible;
                    var c = _terrainMini[y * n + x];
                    float m = f == SquadFog.Visible ? 1f : f == SquadFog.Explored ? 0.5f : 0.12f;
                    _miniPx[y * n + x] = new Color32((byte)(c.r * m), (byte)(c.g * m), (byte)(c.b * m), 255);
                }

            // Aneis de alcance de Detector aliados (antes dos pontos das unidades para nao cobri-los)
            foreach (var e in _sim.Entities)
            {
                if (!e.Alive || e.Faction != _viewer || e.Unit == null) continue;
                if (!e.Unit.IsDetector && (e.Tags & SquadUnitTags.Detector) == 0) continue;
                float detRadiusWorld = e.Unit.DetectionRadius > 0f ? e.Unit.DetectionRadius : e.SightRange;
                if (detRadiusWorld <= 0.5f) continue;
                int cx = Mathf.RoundToInt(e.Pos.X / world * n);
                int cy = Mathf.RoundToInt(e.Pos.Z / world * n);
                float rad = Mathf.Max(3f, detRadiusWorld / world * n);
                int steps = Mathf.Clamp(Mathf.CeilToInt(rad * 6.28f), 20, 64);
                for (int a = 0; a < steps; a++)
                {
                    float an = a / (float)steps * Mathf.PI * 2f;
                    BlendMini(cx + Mathf.RoundToInt(Mathf.Cos(an) * rad), cy + Mathf.RoundToInt(Mathf.Sin(an) * rad), DetectorRingColor, 0.42f);
                }
            }

            // Acampamentos de Creep por tier (Verde / Laranja / Vermelho / Boss) estilo WC3
            if (_sim.Camps != null)
            {
                for (int i = 0; i < _sim.Camps.Count; i++)
                {
                    var camp = _sim.Camps[i];
                    if (camp == null || camp.Cleared) continue;
                    int cx = Mathf.RoundToInt(camp.Center.X / world * n);
                    int cy = Mathf.RoundToInt(camp.Center.Z / world * n);
                    Color32 cc = CreepCampColor(camp.Level);
                    int half = camp.Level >= 8 ? 3 : 2;
                    for (int d = -half; d <= half; d++)
                    {
                        SetMini(cx + d, cy + (half - Mathf.Abs(d)), cc);
                        SetMini(cx + d, cy - (half - Mathf.Abs(d)), cc);
                    }
                    if (camp.Level >= 8)
                    {
                        // Miolo dourado para camp de Boss
                        SetMini(cx, cy, new Color32(255, 224, 96, 255));
                    }
                }
            }

            bool pulseReveal = Mathf.Sin(Time.unscaledTime * 8f) > 0f;
            foreach (var e in _sim.Entities)
            {
                if (!e.Alive) continue;
                if (e.Faction != _viewer && !_sim.IsVisibleTo(_viewer, e)) continue;
                Color32 col;
                int r;
                bool drawDiamond = false;
                if (e.IsResource)
                {
                    col = e.ResourceType == PlanetDiscover.Core.Base.PlanetResourceType.Metals
                        ? (Color32)SquadVisualKit.MetalColor
                        : e.ResourceType == PlanetDiscover.Core.Base.PlanetResourceType.OrganicMatter
                            ? OrganicNodeColor
                            : (Color32)SquadVisualKit.CrystalColor;
                    r = 1;
                }
                else
                {
                    var altLayer = e.EffectiveAltitudeLayer;
                    if (e.Faction == _viewer)
                    {
                        if (e.IsCurrentlyCloaked) col = AllyCloakedColor;
                        else if (altLayer == SquadAltitudeLayer.Cosmic) { col = AllyCosmicColor; drawDiamond = true; }
                        else if (altLayer == SquadAltitudeLayer.Air) col = AllyAirColor;
                        else col = AllyGroundColor;
                    }
                    else if (e.Faction == SquadFaction.Neutral)
                    {
                        col = NeutralColor32;
                    }
                    else
                    {
                        if (e.IsCurrentlyCloaked || e.RevealedTimer > 0f)
                            col = pulseReveal ? new Color32(68, 245, 255, 255) : new Color32(255, 218, 92, 255);
                        else if (altLayer == SquadAltitudeLayer.Cosmic) { col = EnemyCosmicColor; drawDiamond = true; }
                        else if (altLayer == SquadAltitudeLayer.Air) col = EnemyAirColor;
                        else col = EnemyGroundColor;
                    }

                    if (selected != null && selected.Contains(e.Id))
                        col = new Color32(255, 255, 255, 255);

                    r = e.IsBuilding
                        ? Mathf.Max(2, Mathf.RoundToInt(e.Footprint * SquadGrid.TileSize / world * n * 0.5f))
                        : (e.IsHero || altLayer == SquadAltitudeLayer.Cosmic) ? 2 : 1;
                }
                int cx = Mathf.RoundToInt(e.Pos.X / world * n), cy = Mathf.RoundToInt(e.Pos.Z / world * n);
                if (drawDiamond && !e.IsBuilding)
                {
                    for (int dy = -r; dy <= r; dy++)
                        for (int dx = -r; dx <= r; dx++)
                            if (Mathf.Abs(dx) + Mathf.Abs(dy) <= r)
                                SetMini(cx + dx, cy + dy, col);
                }
                else
                {
                    for (int dy = -r; dy <= r; dy++)
                        for (int dx = -r; dx <= r; dx++)
                            SetMini(cx + dx, cy + dy, col);
                }
            }

            // Pings de alerta com cor por tipo de evento
            for (int i = _pings.Count - 1; i >= 0; i--)
            {
                float age = Time.unscaledTime - _pings[i].t;
                if (age > 3f) { _pings.RemoveAt(i); continue; }
                float rad = 3f + (age % 1f) * 10f;
                int cx = Mathf.RoundToInt(_pings[i].pos.x / world * n), cy = Mathf.RoundToInt(_pings[i].pos.y / world * n);
                Color32 pCol = _pings[i].col;
                for (int a = 0; a < 40; a++)
                {
                    float an = a / 40f * Mathf.PI * 2f;
                    SetMini(cx + Mathf.RoundToInt(Mathf.Cos(an) * rad), cy + Mathf.RoundToInt(Mathf.Sin(an) * rad), pCol);
                }
            }
            if (cam != null)
            {
                var fr = cam.GroundFrustum();
                for (int i = 0; i < 4; i++)
                {
                    var a = fr[i]; var b = fr[(i + 1) % 4];
                    DrawLine(a.x / world * n, a.z / world * n, b.x / world * n, b.z / world * n, new Color32(255, 255, 255, 255));
                }
            }
            MinimapTexture.SetPixels32(_miniPx);
            MinimapTexture.Apply(false);
        }

        private void SetMini(int x, int y, Color32 c) { if (x >= 0 && y >= 0 && x < _miniSize && y < _miniSize) _miniPx[y * _miniSize + x] = c; }

        private void BlendMini(int x, int y, Color32 c, float alpha)
        {
            if (x < 0 || y < 0 || x >= _miniSize || y >= _miniSize) return;
            int idx = y * _miniSize + x;
            var dst = _miniPx[idx];
            float inv = 1f - alpha;
            _miniPx[idx] = new Color32(
                (byte)Mathf.Clamp(dst.r * inv + c.r * alpha, 0f, 255f),
                (byte)Mathf.Clamp(dst.g * inv + c.g * alpha, 0f, 255f),
                (byte)Mathf.Clamp(dst.b * inv + c.b * alpha, 0f, 255f),
                255);
        }

        private void DrawLine(float x0, float y0, float x1, float y1, Color32 c)
        {
            int steps = Mathf.CeilToInt(Mathf.Max(Mathf.Abs(x1 - x0), Mathf.Abs(y1 - y0)));
            for (int i = 0; i <= steps; i++)
            {
                float t = steps == 0 ? 0f : i / (float)steps;
                SetMini(Mathf.RoundToInt(Mathf.Lerp(x0, x1, t)), Mathf.RoundToInt(Mathf.Lerp(y0, y1, t)), c);
            }
        }
    }
}
