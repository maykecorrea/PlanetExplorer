using System;
using System.Collections.Generic;
using PlanetDiscover.Core.SquadBattle;
using UnityEngine;

namespace PlanetDiscover.Presentation.SquadBattle
{
    /// <summary>
    /// Névoa de guerra no mundo (camada baixa alinhada ao terreno + véu suave superior para minimizar corte seco
    /// em estruturas altas) + pintura do minimapa com dirty-check/throttle, drag-latch e ping manual (Alt+Clique).
    /// </summary>
    public sealed class SquadFogAndMinimap
    {
        public Texture2D FogTexture { get; private set; }
        public Texture2D MinimapTexture { get; private set; }
        public bool IsDragging { get; private set; }
        public float FogHeight { get; private set; } = DefaultFogHeight;
        public float ExploredAlpha { get; set; } = 0.46f;
        public float UnexploredAlpha { get; set; } = 0.88f;

        /// <summary>Hook disparado ao solicitar ping manual (ex.: Alt+Clique no minimapa) para tocar SFX.</summary>
        public Action<Vector2> OnManualPingSfx;
        public event Action<Vector2> OnPingSoundRequested;

        private const float DefaultFogHeight = 0.18f;
        private const float DefaultVeilHeight = 2.4f;
        private const float MinimapMinInterval = 0.09f;
        private const float ManualPingCooldown = 0.25f;

        private readonly SquadBattleSim _sim;
        private readonly SquadFaction _viewer;
        private readonly int _w, _h;
        private readonly float[] _alpha;
        private readonly Color32[] _fogPx;
        private readonly Color32[] _veilPx;
        private readonly Color32[] _terrainMini;
        private readonly Color32[] _miniPx;
        private readonly int _miniSize;
        private readonly Vector3[] _frustumBuf = new Vector3[4];
        private GameObject _quad;
        private Material _fogMat;
        private GameObject _veilQuad;
        private Material _veilMat;
        private Texture2D _veilTex;
        private readonly List<(Vector2 pos, float t, Color32 col)> _pings = new List<(Vector2, float, Color32)>();
        private readonly HashSet<int> _exploredResources = new HashSet<int>();
        private bool _fogDirty = true;
        private bool _minimapDirty = true;
        private int _fogVersion;
        private int _lastMiniFogVersion = -1;
        private float _lastMiniUpdateTime = float.NegativeInfinity;
        private float _lastManualPingTime = float.NegativeInfinity;
        private int _lastMiniStateHash;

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
        private static readonly Color32 ManualPingColor = new Color32(88, 224, 255, 255);

        public SquadFogAndMinimap(SquadBattleSim sim, SquadFaction viewer, Texture2D groundTexture, Transform parent, int miniSize = 168)
        {
            _sim = sim; _viewer = viewer;
            _w = sim.Grid.Width; _h = sim.Grid.Height;
            _alpha = new float[_w * _h];
            for (int i = 0; i < _alpha.Length; i++) _alpha[i] = 1f;
            _fogPx = new Color32[_w * _h];
            _veilPx = new Color32[_w * _h];
            FogTexture = new Texture2D(_w, _h, TextureFormat.RGBA32, false) { name = "SquadFog", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            _veilTex = new Texture2D(_w, _h, TextureFormat.RGBA32, false) { name = "SquadFogVeil", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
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
                new Vector3(size * 0.5f, FogHeight, size * 0.5f),
                Quaternion.Euler(90f, 0f, 0f),
                new Vector3(size, size, 1f),
                _fogMat,
                castShadows: false,
                receiveShadows: false);
            _veilMat = SquadVisualKit.CreateOwnedTransparent(Color.white, _veilTex, false, 11);
            _veilQuad = SquadVisualKit.CreateQuadObject(
                "FogOfWarVeil",
                parent,
                new Vector3(size * 0.5f, DefaultVeilHeight, size * 0.5f),
                Quaternion.Euler(90f, 0f, 0f),
                new Vector3(size, size, 1f),
                _veilMat,
                castShadows: false,
                receiveShadows: false);
            UpdateFog(10f);
        }

        public void Dispose()
        {
            IsDragging = false;
            if (_veilQuad != null)
            {
                SquadVisualKit.SafeDestroy(_veilQuad);
                _veilQuad = null;
            }
            if (_veilMat != null)
            {
                SquadVisualKit.SafeDestroy(_veilMat);
                _veilMat = null;
            }
            if (_veilTex != null)
            {
                SquadVisualKit.SafeDestroy(_veilTex);
                _veilTex = null;
            }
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

        public void SetFogVisible(bool on)
        {
            if (_quad != null) _quad.SetActive(on);
            if (_veilQuad != null) _veilQuad.SetActive(on);
        }

        /// <summary>Ajusta a altura base da camada de névoa e do véu superior suave.</summary>
        public void SetFogHeight(float baseHeight, float veilOffset = 2.2f)
        {
            FogHeight = Mathf.Clamp(baseHeight, 0.06f, 2.5f);
            float veilY = Mathf.Clamp(FogHeight + Mathf.Max(0.4f, veilOffset), 0.5f, 6f);
            if (_quad != null)
            {
                var p = _quad.transform.localPosition;
                _quad.transform.localPosition = new Vector3(p.x, FogHeight, p.z);
            }
            if (_veilQuad != null)
            {
                var p = _veilQuad.transform.localPosition;
                _veilQuad.transform.localPosition = new Vector3(p.x, veilY, p.z);
            }
        }

        public bool IsWorldVisible(Vector3 worldPos)
        {
            if (_sim == null || !_sim.FogEnabled) return true;
            return _sim.IsTileVisible(_viewer, _sim.Grid.TileX(worldPos.x), _sim.Grid.TileZ(worldPos.z));
        }

        public void BeginDrag() { IsDragging = true; }
        public void EndDrag() { IsDragging = false; }

        public bool BeginDragIfInside(RectTransform minimapRect, Vector2 screenPos, Camera uiCamera = null)
        {
            if (minimapRect == null || !RectTransformUtility.RectangleContainsScreenPoint(minimapRect, screenPos, uiCamera))
                return false;
            IsDragging = true;
            return true;
        }

        /// <summary>Converte ponto de tela em XZ do mundo. Quando IsDragging está ativo, continua preso às bordas mesmo fora do MinimapRect.</summary>
        public bool TryGetWorldPointFromMinimap(RectTransform minimapRect, Vector2 screenPos, out Vector3 worldPos, Camera uiCamera = null, bool clampWhenDragging = true)
        {
            worldPos = Vector3.zero;
            if (minimapRect == null) return false;
            bool inside = RectTransformUtility.RectangleContainsScreenPoint(minimapRect, screenPos, uiCamera);
            if (!inside && !(IsDragging && clampWhenDragging)) return false;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(minimapRect, screenPos, uiCamera, out Vector2 local))
                return false;
            var r = minimapRect.rect;
            if (r.width <= 0.001f || r.height <= 0.001f) return false;
            float u = Mathf.Clamp01((local.x - r.xMin) / r.width);
            float v = Mathf.Clamp01((local.y - r.yMin) / r.height);
            float size = _sim.Grid.WorldWidth;
            worldPos = new Vector3(u * size, 0f, v * size);
            return true;
        }

        public void MarkMinimapDirty() { _minimapDirty = true; }

        /// <summary>Transição suave (inexplorado suave com véu superior, explorado translúcido, visível 0%) com dirty-check para evitar uploads GPU redundantes.</summary>
        public void UpdateFog(float dt)
        {
            var raw = _sim.Fog.Raw(_viewer);
            float k = Mathf.Clamp01(dt * 6f);
            float expA = Mathf.Clamp01(ExploredAlpha);
            float unexpA = Mathf.Clamp01(UnexploredAlpha);
            bool dirty = _fogDirty;

            for (int i = 0; i < raw.Length; i++)
            {
                float target = !_sim.FogEnabled ? 0f : raw[i] == SquadFog.Visible ? 0f : raw[i] == SquadFog.Explored ? expA : unexpA;
                float prev = _alpha[i];
                float next = Mathf.Abs(prev - target) <= 0.002f ? target : Mathf.Lerp(prev, target, k);
                _alpha[i] = next;

                byte baseAlphaByte = (byte)Mathf.Clamp(Mathf.RoundToInt(next * 255f), 0, 255);
                // Véu superior atua apenas nas regiões profundamente inexploradas, suavizando transições em objetos altos.
                float veilNorm = unexpA > 0.01f ? Mathf.Clamp01((next - expA) / Mathf.Max(0.01f, unexpA - expA)) : 0f;
                byte veilAlphaByte = (byte)Mathf.Clamp(Mathf.RoundToInt(veilNorm * veilNorm * 78f), 0, 255);

                if (_fogPx[i].a != baseAlphaByte || _veilPx[i].a != veilAlphaByte)
                {
                    _fogPx[i] = new Color32(6, 9, 18, baseAlphaByte);
                    _veilPx[i] = new Color32(8, 12, 24, veilAlphaByte);
                    dirty = true;
                }
            }

            if (!dirty) return;
            _fogDirty = false;
            _fogVersion++;
            if (FogTexture != null)
            {
                FogTexture.SetPixels32(_fogPx);
                FogTexture.Apply(false);
            }
            if (_veilTex != null)
            {
                _veilTex.SetPixels32(_veilPx);
                _veilTex.Apply(false);
            }
        }

        public void Ping(Vector2 worldXZ) => Ping(worldXZ, new Color(1f, 0.27f, 0.27f, 1f), false);

        public void Ping(Vector2 worldXZ, Color color) => Ping(worldXZ, color, false);

        public void Ping(Vector2 worldXZ, Color color, bool invokeSfx)
        {
            color.a = 1f;
            _pings.Add((worldXZ, Time.unscaledTime, (Color32)color));
            _minimapDirty = true;
            if (invokeSfx)
            {
                OnManualPingSfx?.Invoke(worldXZ);
                OnPingSoundRequested?.Invoke(worldXZ);
            }
        }

        /// <summary>Suporte a ping manual via Alt+Clique no minimapa com throttle anti-spam e disparo de hook SFX.</summary>
        public bool TryManualPing(Vector2 worldXZ, bool altHeld)
        {
            if (!altHeld) return false;
            float now = Time.unscaledTime;
            if (now >= _lastManualPingTime && (now - _lastManualPingTime) < ManualPingCooldown)
                return false;
            _lastManualPingTime = now;
            Ping(worldXZ, ManualPingColor, invokeSfx: true);
            return true;
        }

        private static Color32 CreepCampColor(int level)
        {
            if (level >= 8) return new Color32(218, 92, 255, 255); // Boss
            if (level >= 6) return new Color32(255, 78, 72, 255);  // Vermelho
            if (level >= 4) return new Color32(255, 166, 52, 255); // Laranja
            return new Color32(96, 238, 118, 255);                 // Verde
        }

        private int ComputeMinimapStateHash(SquadRtsCamera cam, ICollection<int> selected, bool pulseReveal)
        {
            unchecked
            {
                int h = 17;
                h = h * 31 + _fogVersion;
                h = h * 31 + (_sim.FogEnabled ? 1 : 0);
                h = h * 31 + (_sim.Entities != null ? _sim.Entities.Count : 0);
                h = h * 31 + (pulseReveal ? 1 : 0);
                if (cam != null)
                {
                    h = h * 31 + Mathf.RoundToInt(cam.Focus.x * 2f);
                    h = h * 31 + Mathf.RoundToInt(cam.Focus.z * 2f);
                    h = h * 31 + Mathf.RoundToInt(cam.Zoom * 100f);
                    h = h * 31 + Mathf.RoundToInt(cam.Yaw * 2f);
                }
                if (selected != null)
                {
                    h = h * 31 + selected.Count;
                    int selXor = 0;
                    foreach (int id in selected) selXor ^= (id * 397);
                    h = h * 31 + selXor;
                }
                if (_pings.Count > 0)
                {
                    h = h * 31 + _pings.Count;
                    h = h * 31 + Mathf.FloorToInt(Time.unscaledTime * 15f);
                }
                return h;
            }
        }

        public void UpdateMinimap(SquadRtsCamera cam, ICollection<int> selected)
        {
            if (MinimapTexture == null) return;
            bool pulseReveal = Mathf.Sin(Time.unscaledTime * 8f) > 0f;
            float now = Time.unscaledTime;
            int stateHash = ComputeMinimapStateHash(cam, selected, pulseReveal);
            bool urgentChange = _minimapDirty || _fogVersion != _lastMiniFogVersion || _pings.Count > 0;
            if (!urgentChange)
            {
                if (stateHash == _lastMiniStateHash && (now - _lastMiniUpdateTime) < 0.28f)
                    return;
                if ((now - _lastMiniUpdateTime) < MinimapMinInterval)
                    return;
            }
            _minimapDirty = false;
            _lastMiniFogVersion = _fogVersion;
            _lastMiniStateHash = stateHash;
            _lastMiniUpdateTime = now;

            int n = _miniSize;
            float world = _sim.Grid.WorldWidth;
            var raw = _sim.Fog.Raw(_viewer);
            for (int y = 0; y < n; y++)
            {
                int tz = y * _h / n;
                int fogRow = tz * _w;
                int miniRow = y * n;
                for (int x = 0; x < n; x++)
                {
                    int tx = x * _w / n;
                    byte f = _sim.FogEnabled ? raw[fogRow + tx] : SquadFog.Visible;
                    var c = _terrainMini[miniRow + x];
                    int mByte = f == SquadFog.Visible ? 256 : f == SquadFog.Explored ? 128 : 31;
                    _miniPx[miniRow + x] = new Color32(
                        (byte)((c.r * mByte) >> 8),
                        (byte)((c.g * mByte) >> 8),
                        (byte)((c.b * mByte) >> 8),
                        255);
                }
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
                int steps = Mathf.Clamp(Mathf.CeilToInt(rad * 6.28f), 24, 160);
                for (int a = 0; a < steps; a++)
                {
                    float an = a / (float)steps * Mathf.PI * 2f;
                    BlendMini(cx + Mathf.RoundToInt(Mathf.Cos(an) * rad), cy + Mathf.RoundToInt(Mathf.Sin(an) * rad), DetectorRingColor, 0.42f);
                }
            }

            // Acampamentos de Creep por tier (Verde / Laranja / Vermelho / Boss) estilo WC3 — ocultos sob nevoa inexplorada
            if (_sim.Camps != null)
            {
                for (int i = 0; i < _sim.Camps.Count; i++)
                {
                    var camp = _sim.Camps[i];
                    if (camp == null || camp.Cleared) continue;
                    int campTx = Mathf.Clamp(Mathf.FloorToInt(camp.Center.X / SquadGrid.TileSize), 0, _w - 1);
                    int campTz = Mathf.Clamp(Mathf.FloorToInt(camp.Center.Z / SquadGrid.TileSize), 0, _h - 1);
                    byte campFog = _sim.FogEnabled ? raw[campTz * _w + campTx] : SquadFog.Visible;
                    if (campFog == SquadFog.Unexplored) continue;

                    int cx = Mathf.RoundToInt(camp.Center.X / world * n);
                    int cy = Mathf.RoundToInt(camp.Center.Z / world * n);
                    Color32 cc = CreepCampColor(camp.Level);
                    if (campFog == SquadFog.Explored)
                        cc = DimColor(cc, 0.62f);
                    int half = camp.Level >= 8 ? 3 : 2;
                    for (int d = -half; d <= half; d++)
                    {
                        SetMini(cx + d, cy + (half - Mathf.Abs(d)), cc);
                        SetMini(cx + d, cy - (half - Mathf.Abs(d)), cc);
                    }
                    if (camp.Level >= 8)
                    {
                        Color32 coreCol = campFog == SquadFog.Explored
                            ? DimColor(new Color32(255, 224, 96, 255), 0.62f)
                            : new Color32(255, 224, 96, 255);
                        SetMini(cx, cy, coreCol);
                    }
                }
            }

            foreach (var e in _sim.Entities)
            {
                if (!e.Alive)
                {
                    if (e.IsResource) _exploredResources.Remove(e.Id);
                    continue;
                }
                int etx = Mathf.Clamp(Mathf.FloorToInt(e.Pos.X / SquadGrid.TileSize), 0, _w - 1);
                int etz = Mathf.Clamp(Mathf.FloorToInt(e.Pos.Z / SquadGrid.TileSize), 0, _h - 1);
                byte eFog = _sim.FogEnabled ? raw[etz * _w + etx] : SquadFog.Visible;
                bool foggedMemory = false;

                if (e.IsResource)
                {
                    if (eFog != SquadFog.Unexplored)
                        _exploredResources.Add(e.Id);
                    else if (!_exploredResources.Contains(e.Id))
                        continue;
                    foggedMemory = _sim.FogEnabled && eFog != SquadFog.Visible;
                }
                else
                {
                    if (e.Faction != _viewer && !_sim.IsVisibleTo(_viewer, e)) continue;
                    if (e.IsBuilding && e.Faction != _viewer && _sim.FogEnabled && eFog != SquadFog.Visible)
                        foggedMemory = true;
                }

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
                    if (foggedMemory)
                        col = DimColor(col, 0.55f);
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
                    if (foggedMemory)
                        col = DimColor(col, 0.58f);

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

            // Pings de alerta com anel continuo Bresenham (zero falhas em raios grandes)
            for (int i = _pings.Count - 1; i >= 0; i--)
            {
                float age = Time.unscaledTime - _pings[i].t;
                if (age > 3f) { _pings.RemoveAt(i); continue; }
                float phase = age % 1f;
                int rad = Mathf.Max(1, Mathf.RoundToInt(3f + phase * 10f));
                int cx = Mathf.RoundToInt(_pings[i].pos.x / world * n), cy = Mathf.RoundToInt(_pings[i].pos.y / world * n);
                Color32 pCol = _pings[i].col;
                DrawCircleOutline(cx, cy, rad, pCol);
                if (rad > 2)
                    DrawCircleOutlineBlend(cx, cy, rad - 1, pCol, 0.35f * (1f - phase * 0.5f));
            }
            if (cam != null)
            {
                cam.GetGroundFrustum(_frustumBuf);
                for (int i = 0; i < 4; i++)
                {
                    var a = _frustumBuf[i]; var b = _frustumBuf[(i + 1) % 4];
                    DrawLine(a.x / world * n, a.z / world * n, b.x / world * n, b.z / world * n, new Color32(255, 255, 255, 255));
                }
            }
            DrawNorthCompassLabel(n);
            MinimapTexture.SetPixels32(_miniPx);
            MinimapTexture.Apply(false);
        }

        private static Color32 DimColor(Color32 c, float factor)
        {
            return new Color32(
                (byte)Mathf.Clamp(c.r * factor, 0f, 255f),
                (byte)Mathf.Clamp(c.g * factor, 0f, 255f),
                (byte)Mathf.Clamp(c.b * factor, 0f, 255f),
                c.a);
        }

        private void DrawCircleOutline(int cx, int cy, int r, Color32 c)
        {
            if (r <= 0) { SetMini(cx, cy, c); return; }
            int x = r, y = 0, err = 1 - r;
            while (x >= y)
            {
                SetMini(cx + x, cy + y, c);
                SetMini(cx + y, cy + x, c);
                SetMini(cx - y, cy + x, c);
                SetMini(cx - x, cy + y, c);
                SetMini(cx - x, cy - y, c);
                SetMini(cx - y, cy - x, c);
                SetMini(cx + y, cy - x, c);
                SetMini(cx + x, cy - y, c);
                y++;
                if (err < 0) err += 2 * y + 1;
                else { x--; err += 2 * (y - x + 1); }
            }
        }

        private void DrawCircleOutlineBlend(int cx, int cy, int r, Color32 c, float alpha)
        {
            if (r <= 0) { BlendMini(cx, cy, c, alpha); return; }
            int x = r, y = 0, err = 1 - r;
            while (x >= y)
            {
                BlendMini(cx + x, cy + y, c, alpha);
                BlendMini(cx + y, cy + x, c, alpha);
                BlendMini(cx - y, cy + x, c, alpha);
                BlendMini(cx - x, cy + y, c, alpha);
                BlendMini(cx - x, cy - y, c, alpha);
                BlendMini(cx - y, cy - x, c, alpha);
                BlendMini(cx + y, cy - x, c, alpha);
                BlendMini(cx + x, cy - y, c, alpha);
                y++;
                if (err < 0) err += 2 * y + 1;
                else { x--; err += 2 * (y - x + 1); }
            }
        }

        private static readonly byte[] GlyphN =
        {
            0b10001,
            0b11001,
            0b10101,
            0b10011,
            0b10001,
            0b10001,
            0b10001
        };

        private void DrawNorthCompassLabel(int n)
        {
            if (n < 20) return;
            int left = n / 2 - 2;
            int top = n - 3;
            var bg = new Color32(6, 8, 14, 255);
            for (int py = top + 1; py >= top - 7; py--)
                for (int px = left - 1; px <= left + 5; px++)
                    BlendMini(px, py, bg, 0.78f);

            var fg = new Color32(255, 224, 138, 255);
            for (int row = 0; row < 7; row++)
            {
                byte bits = GlyphN[row];
                int y = top - row;
                for (int col = 0; col < 5; col++)
                {
                    if ((bits & (1 << (4 - col))) != 0)
                        SetMini(left + col, y, fg);
                }
            }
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
