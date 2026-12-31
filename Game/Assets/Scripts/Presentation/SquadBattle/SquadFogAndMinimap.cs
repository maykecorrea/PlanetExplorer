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
        /// <summary>Quando true, omite o desenho do frustum na textura do minimapa (ex.: quando o HUD desenha overlay vetorial a 60 FPS).</summary>
        public bool ExternalFrustumOverlayActive { get; set; }
        /// <summary>Quando true, omite os farois de rele na textura do minimapa (ex.: quando o HUD desenha icones de rele dedicados).</summary>
        public bool SkipTextureRelays;

        /// <summary>Hook disparado ao solicitar ping manual (ex.: Alt+Clique no minimapa) para tocar SFX.</summary>
        public Action<Vector2> OnManualPingSfx;
        public event Action<Vector2> OnPingSoundRequested;

        private const float DefaultFogHeight = 0.35f;
        private const float DefaultVeilOffset = 2.85f;
        private const float DefaultVeilHeight = DefaultFogHeight + DefaultVeilOffset;
        private const float MinimapMinInterval = 0.055f; // ~18 FPS fluid minimap refresh
        private const float ManualPingCooldown = 0.25f;
        private const int MaxActivePings = 16;

        private readonly SquadBattleSim _sim;
        private readonly SquadFaction _viewer;
        private readonly int _w, _h;
        private readonly float _worldW, _worldH, _invWorldW, _invWorldH;
        private readonly bool _useAlpha8Fog;
        private readonly float[] _alpha;
        private readonly byte[] _fogAlphaBytes;
        private readonly byte[] _veilAlphaBytes;
        private readonly Color32[] _fogPx;
        private readonly Color32[] _veilPx;
        private readonly Color32[] _terrainMini;
        private readonly Color32[] _miniPx;
        private readonly int _miniW, _miniH;
        private readonly Vector3[] _frustumBuf = new Vector3[4];
        private readonly Vector2[] _frustumNormBuf = new Vector2[4];
        private readonly List<int> _resIdx = new List<int>(64);
        private readonly List<int> _bldIdx = new List<int>(32);
        private readonly List<int> _gndIdx = new List<int>(64);
        private readonly List<int> _airIdx = new List<int>(32);
        private readonly List<int> _cosIdx = new List<int>(16);
        private readonly List<int> _heroIdx = new List<int>(8);
        private SquadRtsCamera _lastCamera;
        private GameObject _quad;
        private Material _fogMat;
        private GameObject _veilQuad;
        private Material _veilMat;
        private Texture2D _veilTex;
        private readonly List<(Vector2 pos, float t, Color32 col)> _pings = new List<(Vector2, float, Color32)>();
        private readonly HashSet<int> _exploredResources = new HashSet<int>();
        private bool _fogDirty = true;
        private bool _minimapDirty = true;
        private bool _lastSkipTextureRelays;
        private bool _lastExternalFrustumOverlay;
        private bool _hasCameraYawOverride;
        private float _cameraYawOverrideDegrees;
        private int _fogVersion;
        private int _lastMiniFogVersion = -1;
        private float _lastMiniUpdateTime = float.NegativeInfinity;
        private float _lastManualPingTime = float.NegativeInfinity;
        private int _lastMiniStateHash;

        private static readonly Color FogTintColor = new Color(6f / 255f, 9f / 255f, 18f / 255f, 1f);
        private static readonly Color VeilTintColor = new Color(8f / 255f, 12f / 255f, 24f / 255f, 1f);
        private static readonly Color32 OrganicNodeColor = new Color32(62, 232, 118, 255);
        private static readonly Color32 AllyGroundColor = new Color32(80, 255, 120, 255);
        private static readonly Color32 AllyAirColor = new Color32(86, 218, 255, 255);
        private static readonly Color32 AllyCosmicColor = new Color32(190, 248, 255, 255);
        private static readonly Color32 AllyCloakedColor = new Color32(88, 178, 204, 255);
        private static readonly Color32 EnemyGroundColor = new Color32(255, 60, 90, 255);
        private static readonly Color32 EnemyAirColor = new Color32(255, 128, 52, 255);
        private static readonly Color32 EnemyCosmicColor = new Color32(236, 94, 255, 255);
        private static readonly Color32 NeutralColor32 = new Color32(255, 210, 60, 255);
        private static readonly Color32 AllyRelayColor = new Color32(72, 255, 184, 255);
        private static readonly Color32 EnemyRelayColor = new Color32(255, 68, 92, 255);
        private static readonly Color32 NeutralRelayColor = new Color32(255, 210, 76, 255);
        private static readonly Color32 DetectorRingColor = new Color32(64, 235, 255, 255);
        private static readonly Color32 ManualPingColor = new Color32(88, 224, 255, 255);
        private static readonly Color32 DarkRimColor = new Color32(10, 12, 18, 255);
        private static readonly Color32 SelectionColor = new Color32(255, 255, 255, 255);
        private static readonly Color32 HeroCoreColor = new Color32(255, 244, 196, 255);

        public SquadFogAndMinimap(SquadBattleSim sim, SquadFaction viewer, Texture2D groundTexture, Transform parent, int miniSize = 256)
        {
            _sim = sim; _viewer = viewer;
            _w = Mathf.Max(1, sim.Grid.Width);
            _h = Mathf.Max(1, sim.Grid.Height);
            _worldW = Mathf.Max(0.001f, sim.Grid.WorldWidth);
            _worldH = Mathf.Max(0.001f, sim.Grid.WorldHeight);
            _invWorldW = 1f / _worldW;
            _invWorldH = 1f / _worldH;

            int cellCount = _w * _h;
            _alpha = new float[cellCount];
            for (int i = 0; i < cellCount; i++) _alpha[i] = 1f;
            _fogAlphaBytes = new byte[cellCount];
            _veilAlphaBytes = new byte[cellCount];

            bool supportsAlpha8 = SystemInfo.SupportsTextureFormat(TextureFormat.Alpha8);
            var fogFormat = supportsAlpha8 ? TextureFormat.Alpha8 : TextureFormat.RGBA32;
            FogTexture = new Texture2D(_w, _h, fogFormat, false) { name = "SquadFog", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            _veilTex = new Texture2D(_w, _h, fogFormat, false) { name = "SquadFogVeil", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            _useAlpha8Fog = FogTexture.format == TextureFormat.Alpha8 && _veilTex.format == TextureFormat.Alpha8;
            if (!_useAlpha8Fog)
            {
                _fogPx = new Color32[cellCount];
                _veilPx = new Color32[cellCount];
            }

            int clampedMini = Mathf.Max(16, miniSize);
            _miniW = clampedMini;
            _miniH = clampedMini;
            MinimapTexture = new Texture2D(_miniW, _miniH, TextureFormat.RGBA32, false) { name = "SquadMinimap", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            _terrainMini = new Color32[_miniW * _miniH];
            _miniPx = new Color32[_miniW * _miniH];
            for (int y = 0; y < _miniH; y++)
            {
                int tz = Mathf.Clamp(y * _h / _miniH, 0, _h - 1);
                float v = (y + 0.5f) / _miniH;
                int miniRow = y * _miniW;
                for (int x = 0; x < _miniW; x++)
                {
                    Color c = groundTexture != null
                        ? groundTexture.GetPixelBilinear((x + 0.5f) / _miniW, v)
                        : new Color(0.2f, 0.32f, 0.28f);
                    int tx = Mathf.Clamp(x * _w / _miniW, 0, _w - 1);
                    if (sim.Grid.IsTerrainBlocked(tx, tz)) c = Color.Lerp(c, new Color(0.08f, 0.08f, 0.1f), 0.6f);
                    _terrainMini[miniRow + x] = c * 1.15f;
                }
            }

            _fogMat = SquadVisualKit.CreateOwnedTransparent(FogTintColor, FogTexture, false, 10);
            TuneFogMaterial(_fogMat);
            _quad = SquadVisualKit.CreateQuadObject(
                "FogOfWar",
                parent,
                new Vector3(_worldW * 0.5f, FogHeight, _worldH * 0.5f),
                Quaternion.Euler(90f, 0f, 0f),
                new Vector3(_worldW, _worldH, 1f),
                _fogMat,
                castShadows: false,
                receiveShadows: false);
            _veilMat = SquadVisualKit.CreateOwnedTransparent(VeilTintColor, _veilTex, false, 11);
            TuneFogMaterial(_veilMat);
            _veilQuad = SquadVisualKit.CreateQuadObject(
                "FogOfWarVeil",
                parent,
                new Vector3(_worldW * 0.5f, DefaultVeilHeight, _worldH * 0.5f),
                Quaternion.Euler(90f, 0f, 0f),
                new Vector3(_worldW, _worldH, 1f),
                _veilMat,
                castShadows: false,
                receiveShadows: false);
            UpdateFog(10f);
        }

        private static void TuneFogMaterial(Material m)
        {
            if (m == null) return;
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0f);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
            if (m.HasProperty("_SpecularHighlights")) m.SetFloat("_SpecularHighlights", 0f);
            if (m.HasProperty("_EnvironmentReflections")) m.SetFloat("_EnvironmentReflections", 0f);
            if (m.HasProperty("_ReceiveShadows")) m.SetFloat("_ReceiveShadows", 0f);
        }

        public void Dispose()
        {
            IsDragging = false;
            _lastCamera = null;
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
        public void SetFogHeight(float baseHeight, float veilOffset = DefaultVeilOffset)
        {
            FogHeight = Mathf.Clamp(baseHeight, 0.12f, 2.5f);
            float veilY = Mathf.Clamp(FogHeight + Mathf.Max(0.4f, veilOffset), 0.52f, 6.5f);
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
            worldPos = new Vector3(u * _worldW, 0f, v * _worldH);
            return true;
        }

        public void MarkMinimapDirty() { _minimapDirty = true; }

        /// <summary>Define o Yaw da camera (em graus) para posicionar o indicador cardinal 'N' relativo a orientacao da camera.</summary>
        public void SetCameraYawDegrees(float yaw)
        {
            if (float.IsNaN(yaw) || float.IsInfinity(yaw)) return;
            if (!_hasCameraYawOverride || Mathf.Abs(_cameraYawOverrideDegrees - yaw) > 0.25f)
            {
                _hasCameraYawOverride = true;
                _cameraYawOverrideDegrees = yaw;
                _minimapDirty = true;
            }
        }

        /// <summary>
        /// Retorna os 4 cantos normalizados ([0..1]) do frustum no chao usando a ultima camera passada em UpdateMinimap.
        /// O array retornado e um buffer interno reutilizado de 4 elementos; leia os valores imediatamente sem armazenar a referencia.
        /// </summary>
        public bool TryGetFrustumNormalizedCorners(out Vector2[] corners)
        {
            if (TryGetFrustumNormalizedCorners(_lastCamera, _frustumNormBuf))
            {
                corners = _frustumNormBuf;
                return true;
            }
            corners = null;
            return false;
        }

        /// <summary>Preenche um array de 4 elementos fornecido pelo chamador com os cantos normalizados ([0..1]) do frustum da ultima camera.</summary>
        public bool TryGetFrustumNormalizedCorners(Vector2[] outCorners)
        {
            return TryGetFrustumNormalizedCorners(_lastCamera, outCorners);
        }

        /// <summary>Preenche um array de 4 elementos fornecido pelo chamador com os cantos normalizados ([0..1]) do frustum da camera informada.</summary>
        public bool TryGetFrustumNormalizedCorners(SquadRtsCamera cam, Vector2[] outCorners)
        {
            if (cam == null || outCorners == null || outCorners.Length < 4)
                return false;
            cam.GetGroundFrustum(_frustumBuf);
            for (int i = 0; i < 4; i++)
            {
                Vector3 pt = _frustumBuf[i];
                float u = pt.x * _invWorldW;
                float v = pt.z * _invWorldH;
                if (float.IsNaN(u) || float.IsInfinity(u) || float.IsNaN(v) || float.IsInfinity(v))
                    return false;
                outCorners[i] = new Vector2(Mathf.Clamp01(u), Mathf.Clamp01(v));
            }
            return true;
        }

        /// <summary>Transição suave (inexplorado suave com véu superior, explorado translúcido, visível 0%) em Alpha8 com fallback RGBA32 e dirty-check.</summary>
        public void UpdateFog(float dt)
        {
            var raw = _sim.Fog.Raw(_viewer);
            if (raw == null || raw.Length == 0) return;
            int count = Mathf.Min(_alpha.Length, raw.Length);
            float k = Mathf.Clamp01(dt * 6f);
            float expA = Mathf.Clamp01(ExploredAlpha);
            float unexpA = Mathf.Clamp01(UnexploredAlpha);
            bool dirty = _fogDirty;

            for (int i = 0; i < count; i++)
            {
                float target = !_sim.FogEnabled ? 0f : raw[i] == SquadFog.Visible ? 0f : raw[i] == SquadFog.Explored ? expA : unexpA;
                float prev = _alpha[i];
                float next = Mathf.Abs(prev - target) <= 0.002f ? target : Mathf.Lerp(prev, target, k);
                _alpha[i] = next;

                byte baseAlphaByte = (byte)Mathf.Clamp(Mathf.RoundToInt(next * 255f), 0, 255);
                // Véu superior atua apenas nas regiões profundamente inexploradas, suavizando transições em objetos altos.
                float veilNorm = unexpA > 0.01f ? Mathf.Clamp01((next - expA) / Mathf.Max(0.01f, unexpA - expA)) : 0f;
                byte veilAlphaByte = (byte)Mathf.Clamp(Mathf.RoundToInt(veilNorm * veilNorm * 78f), 0, 255);

                if (_fogAlphaBytes[i] != baseAlphaByte || _veilAlphaBytes[i] != veilAlphaByte)
                {
                    _fogAlphaBytes[i] = baseAlphaByte;
                    _veilAlphaBytes[i] = veilAlphaByte;
                    if (!_useAlpha8Fog)
                    {
                        _fogPx[i] = new Color32(255, 255, 255, baseAlphaByte);
                        _veilPx[i] = new Color32(255, 255, 255, veilAlphaByte);
                    }
                    dirty = true;
                }
            }

            if (!dirty) return;
            _fogDirty = false;
            _fogVersion++;
            if (FogTexture != null)
            {
                if (_useAlpha8Fog)
                    FogTexture.SetPixelData(_fogAlphaBytes, 0);
                else
                    FogTexture.SetPixels32(_fogPx);
                FogTexture.Apply(false);
            }
            if (_veilTex != null)
            {
                if (_useAlpha8Fog)
                    _veilTex.SetPixelData(_veilAlphaBytes, 0);
                else
                    _veilTex.SetPixels32(_veilPx);
                _veilTex.Apply(false);
            }
        }

        public void TriggerPing(Vec2 world, Color color) => Ping(new Vector2(world.X, world.Z), color, invokeSfx: false);

        public void Ping(Vector2 worldXZ) => Ping(worldXZ, new Color(1f, 0.27f, 0.27f, 1f), false);

        public void Ping(Vector2 worldXZ, Color color) => Ping(worldXZ, color, false);

        public void Ping(Vector2 worldXZ, Color color, bool invokeSfx)
        {
            if (float.IsNaN(worldXZ.x) || float.IsInfinity(worldXZ.x) || float.IsNaN(worldXZ.y) || float.IsInfinity(worldXZ.y))
                return;
            color.a = 1f;
            if (_pings.Count >= MaxActivePings)
                _pings.RemoveAt(0);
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

        private float WorldToMiniX(float worldX) => worldX * _invWorldW * (_miniW - 1);
        private float WorldToMiniY(float worldZ) => worldZ * _invWorldH * (_miniH - 1);

        private int ComputeMinimapStateHash(SquadRtsCamera cam, ICollection<int> selected, bool pulseReveal, float now)
        {
            unchecked
            {
                int h = 17;
                h = h * 31 + _fogVersion;
                h = h * 31 + (_sim.FogEnabled ? 1 : 0);
                bool hasPulse = false;

                if (_sim.Entities != null)
                {
                    int entCount = _sim.Entities.Count;
                    h = h * 31 + entCount;
                    for (int i = 0; i < entCount; i++)
                    {
                        var e = _sim.Entities[i];
                        if (e == null) continue;
                        int px = Mathf.RoundToInt(WorldToMiniX(e.Pos.X));
                        int py = Mathf.RoundToInt(WorldToMiniY(e.Pos.Z));
                        int aliveFlag = e.Alive ? 1 : 0;
                        int owner = (int)e.Faction;
                        int cloakFlags = (e.IsCurrentlyCloaked ? 1 : 0) | (e.RevealedTimer > 0f ? 2 : 0);
                        int meta = (e.IsBuilding && e.UnderConstruction ? 1 : 0)
                                 | (e.IsPrimaryCitadel ? 2 : 0)
                                 | (e.IsHero ? 4 : 0)
                                 | (e.IsResource ? 8 : 0)
                                 | ((int)e.EffectiveAltitudeLayer << 4);
                        int resBucket = 0;
                        if (e.IsResource)
                        {
                            resBucket = e.ResourceAmount <= 0
                                ? 0
                                : (e.ResourceMax > 0 && e.ResourceAmount * 4 < e.ResourceMax ? 1 : 2);
                        }
                        else if (e.Alive && e.Faction != _viewer && cloakFlags != 0)
                        {
                            hasPulse = true;
                        }

                        h = h * 31 + e.Id;
                        h = h * 31 + px;
                        h = h * 31 + py;
                        h = h * 31 + (aliveFlag | (owner << 1) | (cloakFlags << 4) | (resBucket << 6));
                        h = h * 31 + meta;
                    }
                }

                if (!SkipTextureRelays && _sim.Relays != null)
                {
                    int relayCount = _sim.Relays.Count;
                    h = h * 31 + relayCount;
                    for (int i = 0; i < relayCount; i++)
                    {
                        var r = _sim.Relays[i];
                        if (r == null) continue;
                        if (r.Contested) hasPulse = true;
                        h = h * 31 + r.Id;
                        h = h * 31 + Mathf.RoundToInt(WorldToMiniX(r.Pos.X));
                        h = h * 31 + Mathf.RoundToInt(WorldToMiniY(r.Pos.Z));
                        h = h * 31 + ((int)r.Owner | ((int)r.CapturingFaction << 3) | (r.Contested ? 64 : 0));
                        h = h * 31 + Mathf.RoundToInt(r.CaptureProgress01 * 20f);
                    }
                }

                if (_sim.Camps != null)
                {
                    int campCount = _sim.Camps.Count;
                    h = h * 31 + campCount;
                    for (int i = 0; i < campCount; i++)
                    {
                        var camp = _sim.Camps[i];
                        if (camp == null) continue;
                        h = h * 31 + camp.Id;
                        h = h * 31 + (camp.Cleared ? 1 : 0);
                        h = h * 31 + camp.Level;
                        h = h * 31 + Mathf.RoundToInt(WorldToMiniX(camp.Center.X));
                        h = h * 31 + Mathf.RoundToInt(WorldToMiniY(camp.Center.Z));
                    }
                }

                if (hasPulse && pulseReveal)
                    h = h * 31 + 1;

                h = h * 31 + (SkipTextureRelays ? 1 : 0);
                h = h * 31 + (ExternalFrustumOverlayActive ? 1 : 0);
                h = h * 31 + (_hasCameraYawOverride ? 1 : 0);
                if (_hasCameraYawOverride)
                    h = h * 31 + Mathf.RoundToInt(_cameraYawOverrideDegrees * 2f);

                if (cam != null && !ExternalFrustumOverlayActive)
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
                    h = h * 31 + Mathf.FloorToInt(now * 18f);
                }
                return h;
            }
        }

        public void UpdateMinimap(SquadRtsCamera cam, ICollection<int> selected)
        {
            _lastCamera = cam;
            if (MinimapTexture == null) return;
            float now = Time.unscaledTime;
            bool pulseReveal = Mathf.Sin(now * 8f) > 0f;
            int stateHash = ComputeMinimapStateHash(cam, selected, pulseReveal, now);
            bool urgentChange = _minimapDirty
                || _fogVersion != _lastMiniFogVersion
                || SkipTextureRelays != _lastSkipTextureRelays
                || ExternalFrustumOverlayActive != _lastExternalFrustumOverlay;
            if (!urgentChange)
            {
                bool elapsedValid = now >= _lastMiniUpdateTime;
                if (_pings.Count == 0 && stateHash == _lastMiniStateHash && elapsedValid && (now - _lastMiniUpdateTime) < 0.28f)
                    return;
                if (elapsedValid && (now - _lastMiniUpdateTime) < MinimapMinInterval)
                    return;
            }
            _minimapDirty = false;
            _lastMiniFogVersion = _fogVersion;
            _lastMiniStateHash = stateHash;
            _lastMiniUpdateTime = now;
            _lastSkipTextureRelays = SkipTextureRelays;
            _lastExternalFrustumOverlay = ExternalFrustumOverlayActive;

            var raw = _sim.Fog.Raw(_viewer);
            bool hasRawFog = raw != null && raw.Length >= _w * _h;

            // Pass 0: Terreno + nevoa de guerra
            for (int y = 0; y < _miniH; y++)
            {
                int tz = Mathf.Clamp(y * _h / _miniH, 0, _h - 1);
                int fogRow = tz * _w;
                int miniRow = y * _miniW;
                for (int x = 0; x < _miniW; x++)
                {
                    int tx = Mathf.Clamp(x * _w / _miniW, 0, _w - 1);
                    byte f = (_sim.FogEnabled && hasRawFog) ? raw[fogRow + tx] : SquadFog.Visible;
                    var c = _terrainMini[miniRow + x];
                    int mByte = f == SquadFog.Visible ? 256 : f == SquadFog.Explored ? 128 : 31;
                    _miniPx[miniRow + x] = new Color32(
                        (byte)((c.r * mByte) >> 8),
                        (byte)((c.g * mByte) >> 8),
                        (byte)((c.b * mByte) >> 8),
                        255);
                }
            }

            // Pass 1: Aneis elipticos de alcance de Detector aliados (antes das unidades para nao cobri-las)
            if (_sim.Entities != null)
            {
                for (int i = 0; i < _sim.Entities.Count; i++)
                {
                    var e = _sim.Entities[i];
                    if (e == null || !e.Alive || e.Faction != _viewer || e.Unit == null) continue;
                    if (!e.Unit.IsDetector && (e.Tags & SquadUnitTags.Detector) == 0) continue;
                    float detRadiusWorld = e.Unit.DetectionRadius > 0f ? e.Unit.DetectionRadius : e.SightRange;
                    if (detRadiusWorld <= 0.5f) continue;
                    int cx = Mathf.RoundToInt(WorldToMiniX(e.Pos.X));
                    int cy = Mathf.RoundToInt(WorldToMiniY(e.Pos.Z));
                    float radX = Mathf.Max(3f, detRadiusWorld * _invWorldW * _miniW);
                    float radY = Mathf.Max(3f, detRadiusWorld * _invWorldH * _miniH);
                    DrawEllipseOutlineBlend(cx, cy, radX, radY, DetectorRingColor, 0.40f);
                }
            }

            // Pass 2: Acampamentos de Creep por tier — ocultos sob nevoa inexplorada
            if (_sim.Camps != null)
            {
                for (int i = 0; i < _sim.Camps.Count; i++)
                {
                    var camp = _sim.Camps[i];
                    if (camp == null || camp.Cleared) continue;
                    int campTx = Mathf.Clamp(Mathf.FloorToInt(camp.Center.X / SquadGrid.TileSize), 0, _w - 1);
                    int campTz = Mathf.Clamp(Mathf.FloorToInt(camp.Center.Z / SquadGrid.TileSize), 0, _h - 1);
                    byte campFog = (_sim.FogEnabled && hasRawFog) ? raw[campTz * _w + campTx] : SquadFog.Visible;
                    if (campFog == SquadFog.Unexplored) continue;

                    int cx = Mathf.RoundToInt(WorldToMiniX(camp.Center.X));
                    int cy = Mathf.RoundToInt(WorldToMiniY(camp.Center.Z));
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

            // Agrupamento em passagem unica para z-order nitido sem alocacao por frame
            _resIdx.Clear();
            _bldIdx.Clear();
            _gndIdx.Clear();
            _airIdx.Clear();
            _cosIdx.Clear();
            _heroIdx.Clear();

            if (_sim.Entities != null)
            {
                for (int i = 0; i < _sim.Entities.Count; i++)
                {
                    var e = _sim.Entities[i];
                    if (e == null) continue;
                    if (e.IsResource)
                    {
                        if (!e.Alive || e.ResourceAmount <= 0)
                        {
                            _exploredResources.Remove(e.Id);
                            continue;
                        }
                        int rtx = Mathf.Clamp(Mathf.FloorToInt(e.Pos.X / SquadGrid.TileSize), 0, _w - 1);
                        int rtz = Mathf.Clamp(Mathf.FloorToInt(e.Pos.Z / SquadGrid.TileSize), 0, _h - 1);
                        byte rFog = (_sim.FogEnabled && hasRawFog) ? raw[rtz * _w + rtx] : SquadFog.Visible;
                        if (rFog != SquadFog.Unexplored)
                            _exploredResources.Add(e.Id);
                        else if (!_exploredResources.Contains(e.Id))
                            continue;
                        _resIdx.Add(i);
                        continue;
                    }

                    if (!e.Alive) continue;
                    if (e.Faction != _viewer && !_sim.IsVisibleTo(_viewer, e)) continue;

                    if (e.IsBuilding) _bldIdx.Add(i);
                    else if (e.IsHero) _heroIdx.Add(i);
                    else
                    {
                        var alt = e.EffectiveAltitudeLayer;
                        if (alt == SquadAltitudeLayer.Cosmic) _cosIdx.Add(i);
                        else if (alt == SquadAltitudeLayer.Air) _airIdx.Add(i);
                        else _gndIdx.Add(i);
                    }
                }
            }

            // Pass 3: Nos de recurso (escondidos se ResourceAmount <= 0; esmaecidos se <25% ou memoria)
            for (int k = 0; k < _resIdx.Count; k++)
            {
                var e = _sim.Entities[_resIdx[k]];
                int etx = Mathf.Clamp(Mathf.FloorToInt(e.Pos.X / SquadGrid.TileSize), 0, _w - 1);
                int etz = Mathf.Clamp(Mathf.FloorToInt(e.Pos.Z / SquadGrid.TileSize), 0, _h - 1);
                byte eFog = (_sim.FogEnabled && hasRawFog) ? raw[etz * _w + etx] : SquadFog.Visible;
                bool foggedMemory = _sim.FogEnabled && eFog != SquadFog.Visible;
                bool isLow = e.ResourceMax > 0 && e.ResourceAmount * 4 < e.ResourceMax;
                Color32 col = e.ResourceType == PlanetDiscover.Core.Base.PlanetResourceType.Metals
                    ? (Color32)SquadVisualKit.MetalColor
                    : e.ResourceType == PlanetDiscover.Core.Base.PlanetResourceType.OrganicMatter
                        ? OrganicNodeColor
                        : (Color32)SquadVisualKit.CrystalColor;
                float dim = (foggedMemory ? 0.55f : 1f) * (isLow ? 0.68f : 1f);
                if (dim < 0.99f)
                    col = DimColor(col, Mathf.Max(0.38f, dim));
                DrawResourcePip(Mathf.RoundToInt(WorldToMiniX(e.Pos.X)), Mathf.RoundToInt(WorldToMiniY(e.Pos.Z)), col);
            }

            // Pass 4: Construcoes (borda escura, cidadela fortalecida, em obras hachurada)
            for (int k = 0; k < _bldIdx.Count; k++)
            {
                var e = _sim.Entities[_bldIdx[k]];
                int etx = Mathf.Clamp(Mathf.FloorToInt(e.Pos.X / SquadGrid.TileSize), 0, _w - 1);
                int etz = Mathf.Clamp(Mathf.FloorToInt(e.Pos.Z / SquadGrid.TileSize), 0, _h - 1);
                byte eFog = (_sim.FogEnabled && hasRawFog) ? raw[etz * _w + etx] : SquadFog.Visible;
                bool foggedMemory = e.Faction != _viewer && _sim.FogEnabled && eFog != SquadFog.Visible;
                bool isSelected = selected != null && selected.Contains(e.Id);
                Color32 col = ResolveEntityColor(e, foggedMemory, pulseReveal);
                if (e.UnderConstruction)
                    col = DimColor(col, 0.70f);
                int rx = Mathf.Max(2, Mathf.RoundToInt(e.Footprint * SquadGrid.TileSize * _invWorldW * _miniW * 0.5f));
                int ry = Mathf.Max(2, Mathf.RoundToInt(e.Footprint * SquadGrid.TileSize * _invWorldH * _miniH * 0.5f));
                if (e.IsPrimaryCitadel)
                {
                    rx = Mathf.Max(rx, 4);
                    ry = Mathf.Max(ry, 4);
                }
                DrawBuildingSilhouette(
                    Mathf.RoundToInt(WorldToMiniX(e.Pos.X)),
                    Mathf.RoundToInt(WorldToMiniY(e.Pos.Z)),
                    rx,
                    ry,
                    col,
                    isSelected,
                    e.IsPrimaryCitadel,
                    e.UnderConstruction);
            }

            // Pass 5: Reles taticos (losango-farol com borda escura, arco de captura e pulso de disputa)
            if (!SkipTextureRelays && _sim.Relays != null)
            {
                for (int i = 0; i < _sim.Relays.Count; i++)
                {
                    var relay = _sim.Relays[i];
                    if (relay == null) continue;
                    DrawRelayBeacon(relay, pulseReveal);
                }
            }

            // Pass 6: Unidades terrestres regulares (quadrado 3x3)
            for (int k = 0; k < _gndIdx.Count; k++)
            {
                var e = _sim.Entities[_gndIdx[k]];
                bool isSelected = selected != null && selected.Contains(e.Id);
                Color32 col = isSelected ? SelectionColor : ResolveEntityColor(e, false, pulseReveal);
                int cx = Mathf.RoundToInt(WorldToMiniX(e.Pos.X));
                int cy = Mathf.RoundToInt(WorldToMiniY(e.Pos.Z));
                for (int dy = -1; dy <= 1; dy++)
                    for (int dx = -1; dx <= 1; dx++)
                        SetMini(cx + dx, cy + dy, col);
            }

            // Pass 7: Unidades aereas regulares (chevron/asa ascendente)
            for (int k = 0; k < _airIdx.Count; k++)
            {
                var e = _sim.Entities[_airIdx[k]];
                bool isSelected = selected != null && selected.Contains(e.Id);
                Color32 col = isSelected ? SelectionColor : ResolveEntityColor(e, false, pulseReveal);
                DrawAirChevron(Mathf.RoundToInt(WorldToMiniX(e.Pos.X)), Mathf.RoundToInt(WorldToMiniY(e.Pos.Z)), col);
            }

            // Pass 8: Unidades cosmicas regulares (losango preenchido com contorno)
            for (int k = 0; k < _cosIdx.Count; k++)
            {
                var e = _sim.Entities[_cosIdx[k]];
                bool isSelected = selected != null && selected.Contains(e.Id);
                Color32 col = ResolveEntityColor(e, false, pulseReveal);
                DrawCosmicDiamond(Mathf.RoundToInt(WorldToMiniX(e.Pos.X)), Mathf.RoundToInt(WorldToMiniY(e.Pos.Z)), col, isSelected);
            }

            // Pass 9: Herois (camada superior de unidades: estrela-brasao com nucleo luminoso)
            for (int k = 0; k < _heroIdx.Count; k++)
            {
                var e = _sim.Entities[_heroIdx[k]];
                bool isSelected = selected != null && selected.Contains(e.Id);
                Color32 col = ResolveEntityColor(e, false, pulseReveal);
                DrawHeroCrest(Mathf.RoundToInt(WorldToMiniX(e.Pos.X)), Mathf.RoundToInt(WorldToMiniY(e.Pos.Z)), col, isSelected);
            }

            // Pass 10: Pings de alerta com anel continuo Bresenham
            for (int i = _pings.Count - 1; i >= 0; i--)
            {
                float age = now - _pings[i].t;
                if (age > 3f) { _pings.RemoveAt(i); continue; }
                float phase = age % 1f;
                int rad = Mathf.Max(1, Mathf.RoundToInt(4f + phase * 12f));
                int cx = Mathf.RoundToInt(WorldToMiniX(_pings[i].pos.x));
                int cy = Mathf.RoundToInt(WorldToMiniY(_pings[i].pos.y));
                Color32 pCol = _pings[i].col;
                DrawCircleOutline(cx, cy, rad, pCol);
                if (rad > 2)
                    DrawCircleOutlineBlend(cx, cy, rad - 1, pCol, 0.35f * (1f - phase * 0.5f));
            }

            // Pass 11: Retangulo do frustum da camera (omitido quando o HUD desenha overlay vetorial a 60 FPS)
            if (cam != null && !ExternalFrustumOverlayActive)
            {
                cam.GetGroundFrustum(_frustumBuf);
                for (int i = 0; i < 4; i++)
                {
                    var a = _frustumBuf[i]; var b = _frustumBuf[(i + 1) % 4];
                    DrawLine(WorldToMiniX(a.x), WorldToMiniY(a.z), WorldToMiniX(b.x), WorldToMiniY(b.z), SelectionColor);
                }
            }

            // Pass 12: Indicador cardinal 'N' em bitmap 5x7
            DrawNorthCompassLabel(_miniW, _miniH);
            MinimapTexture.SetPixels32(_miniPx);
            MinimapTexture.Apply(false);
        }

        private Color32 ResolveEntityColor(SquadEntity e, bool foggedMemory, bool pulseReveal)
        {
            Color32 col;
            var altLayer = e.EffectiveAltitudeLayer;
            if (e.Faction == _viewer)
            {
                if (e.IsCurrentlyCloaked) col = AllyCloakedColor;
                else if (altLayer == SquadAltitudeLayer.Cosmic) col = AllyCosmicColor;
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
                else if (altLayer == SquadAltitudeLayer.Cosmic) col = EnemyCosmicColor;
                else if (altLayer == SquadAltitudeLayer.Air) col = EnemyAirColor;
                else col = EnemyGroundColor;
            }
            return foggedMemory ? DimColor(col, 0.58f) : col;
        }

        private void DrawResourcePip(int cx, int cy, Color32 col)
        {
            BlendMini(cx - 1, cy - 1, DarkRimColor, 0.45f);
            BlendMini(cx + 1, cy - 1, DarkRimColor, 0.45f);
            BlendMini(cx - 1, cy + 1, DarkRimColor, 0.45f);
            BlendMini(cx + 1, cy + 1, DarkRimColor, 0.45f);
            SetMini(cx, cy, col);
            SetMini(cx - 1, cy, col);
            SetMini(cx + 1, cy, col);
            SetMini(cx, cy - 1, col);
            SetMini(cx, cy + 1, col);
        }

        private void DrawBuildingSilhouette(int cx, int cy, int rx, int ry, Color32 fill, bool isSelected, bool isCitadel, bool underConstruction)
        {
            Color32 rim = isSelected ? SelectionColor : DarkRimColor;
            for (int dy = -ry - 1; dy <= ry + 1; dy++)
            {
                bool edgeY = dy == -ry - 1 || dy == ry + 1;
                for (int dx = -rx - 1; dx <= rx + 1; dx++)
                {
                    bool edgeX = dx == -rx - 1 || dx == rx + 1;
                    if (edgeX || edgeY)
                        SetMini(cx + dx, cy + dy, rim);
                    else if (underConstruction && ((dx + dy) & 1) != 0)
                        SetMini(cx + dx, cy + dy, DimColor(fill, 0.55f));
                    else
                        SetMini(cx + dx, cy + dy, fill);
                }
            }

            if (isCitadel)
            {
                Color32 core = Color32.Lerp(fill, HeroCoreColor, 0.65f);
                SetMini(cx, cy, core);
                SetMini(cx - 1, cy, core);
                SetMini(cx + 1, cy, core);
                SetMini(cx, cy - 1, core);
                SetMini(cx, cy + 1, core);
            }
        }

        private static readonly sbyte[] RelayRingDx = { 0, 1, 2, 3, 4, 3, 2, 1, 0, -1, -2, -3, -4, -3, -2, -1 };
        private static readonly sbyte[] RelayRingDy = { 4, 3, 2, 1, 0, -1, -2, -3, -4, -3, -2, -1, 0, 1, 2, 3 };

        private Color32 ResolveRelayColor(SquadFaction f)
        {
            if (f == _viewer) return AllyRelayColor;
            if (f == SquadFaction.Neutral) return NeutralRelayColor;
            return EnemyRelayColor;
        }

        private void DrawRelayBeacon(SquadControlRelay relay, bool pulseReveal)
        {
            int cx = Mathf.RoundToInt(WorldToMiniX(relay.Pos.X));
            int cy = Mathf.RoundToInt(WorldToMiniY(relay.Pos.Z));
            Color32 ownerCol = relay.Contested
                ? (pulseReveal ? SelectionColor : NeutralRelayColor)
                : ResolveRelayColor(relay.Owner);

            bool showCapRing = relay.Contested || (relay.CapturingFaction != SquadFaction.Neutral && relay.CaptureProgress01 > 0.01f && relay.CaptureProgress01 < 0.99f);
            if (relay.CaptureRadius > 0.5f && (relay.Owner == _viewer || showCapRing))
            {
                float radX = Mathf.Max(5f, relay.CaptureRadius * _invWorldW * _miniW);
                float radY = Mathf.Max(5f, relay.CaptureRadius * _invWorldH * _miniH);
                DrawEllipseOutlineBlend(cx, cy, radX, radY, ownerCol, showCapRing ? 0.36f : 0.18f);
            }

            // Contorno escuro externo (distancia Manhattan 5)
            for (int d = -5; d <= 5; d++)
            {
                int ad = Mathf.Abs(d);
                int off = 5 - ad;
                SetMini(cx + d, cy + off, DarkRimColor);
                if (off != 0) SetMini(cx + d, cy - off, DarkRimColor);
            }

            // Anel interno escuro para separar o farol do nucleo
            for (int dy = -3; dy <= 3; dy++)
                for (int dx = -3; dx <= 3; dx++)
                    if (Mathf.Abs(dx) + Mathf.Abs(dy) <= 3)
                        SetMini(cx + dx, cy + dy, DarkRimColor);

            // Anel principal em losango (distancia Manhattan 4) com progresso de captura horario
            int filledCount = 0;
            Color32 capCol = ownerCol;
            if (relay.CapturingFaction != SquadFaction.Neutral && relay.CaptureProgress01 > 0.01f && relay.CaptureProgress01 < 0.99f)
            {
                filledCount = Mathf.Clamp(Mathf.RoundToInt(relay.CaptureProgress01 * RelayRingDx.Length), 1, RelayRingDx.Length);
                capCol = ResolveRelayColor(relay.CapturingFaction);
            }
            for (int i = 0; i < RelayRingDx.Length; i++)
            {
                Color32 pxCol = (filledCount > 0 && i < filledCount) ? capCol : ownerCol;
                SetMini(cx + RelayRingDx[i], cy + RelayRingDy[i], pxCol);
            }

            // Nucleo luminoso do farol
            Color32 core = Color32.Lerp(ownerCol, SelectionColor, 0.45f);
            SetMini(cx, cy, core);
            BlendMini(cx - 1, cy, ownerCol, 0.65f);
            BlendMini(cx + 1, cy, ownerCol, 0.65f);
            BlendMini(cx, cy - 1, ownerCol, 0.65f);
            BlendMini(cx, cy + 1, ownerCol, 0.65f);
        }

        private void DrawAirChevron(int cx, int cy, Color32 col)
        {
            BlendMini(cx, cy - 1, DarkRimColor, 0.50f);
            BlendMini(cx - 1, cy - 1, DarkRimColor, 0.50f);
            BlendMini(cx + 1, cy - 1, DarkRimColor, 0.50f);
            SetMini(cx, cy + 1, col);
            SetMini(cx - 1, cy, col);
            SetMini(cx, cy, col);
            SetMini(cx + 1, cy, col);
            SetMini(cx - 2, cy - 1, col);
            SetMini(cx + 2, cy - 1, col);
        }

        private void DrawCosmicDiamond(int cx, int cy, Color32 col, bool isSelected)
        {
            Color32 rim = isSelected ? SelectionColor : DarkRimColor;
            for (int dy = -3; dy <= 3; dy++)
                for (int dx = -3; dx <= 3; dx++)
                {
                    int dist = Mathf.Abs(dx) + Mathf.Abs(dy);
                    if (dist == 3)
                    {
                        if (isSelected) SetMini(cx + dx, cy + dy, rim);
                        else BlendMini(cx + dx, cy + dy, rim, 0.65f);
                    }
                    else if (dist <= 2)
                    {
                        SetMini(cx + dx, cy + dy, col);
                    }
                }
        }

        private void DrawHeroCrest(int cx, int cy, Color32 col, bool isSelected)
        {
            Color32 rim = isSelected ? SelectionColor : DarkRimColor;
            for (int dy = -4; dy <= 4; dy++)
                for (int dx = -4; dx <= 4; dx++)
                {
                    int dist = Mathf.Abs(dx) + Mathf.Abs(dy);
                    if (dist == 4) SetMini(cx + dx, cy + dy, rim);
                    else if (dist == 3)
                    {
                        bool cardinalTip = dx == 0 || dy == 0;
                        SetMini(cx + dx, cy + dy, cardinalTip ? col : rim);
                    }
                    else if (dist <= 2)
                    {
                        SetMini(cx + dx, cy + dy, col);
                    }
                }
            SetMini(cx, cy, HeroCoreColor);
        }

        private static Color32 DimColor(Color32 c, float factor)
        {
            return new Color32(
                (byte)Mathf.Clamp(c.r * factor, 0f, 255f),
                (byte)Mathf.Clamp(c.g * factor, 0f, 255f),
                (byte)Mathf.Clamp(c.b * factor, 0f, 255f),
                c.a);
        }

        private void DrawEllipseOutlineBlend(int cx, int cy, float radX, float radY, Color32 c, float alpha)
        {
            float maxRad = Mathf.Max(radX, radY);
            int steps = Mathf.Clamp(Mathf.CeilToInt(maxRad * 6.28f), 24, 180);
            for (int a = 0; a < steps; a++)
            {
                float an = a / (float)steps * Mathf.PI * 2f;
                BlendMini(cx + Mathf.RoundToInt(Mathf.Cos(an) * radX), cy + Mathf.RoundToInt(Mathf.Sin(an) * radY), c, alpha);
            }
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

        private void DrawNorthCompassLabel(int w, int h)
        {
            if (w < 20 || h < 20) return;

            int left;
            int top;
            if (_hasCameraYawOverride)
            {
                // Forward da camera em XZ e (sin(yaw), cos(yaw)); Norte (+Z) relativo a camera e (-sin(yaw), cos(yaw)).
                float yawRad = _cameraYawOverrideDegrees * Mathf.Deg2Rad;
                float dirX = -Mathf.Sin(yawRad);
                float dirY = Mathf.Cos(yawRad);
                float maxComp = Mathf.Max(Mathf.Abs(dirX), Mathf.Abs(dirY));
                float sx = maxComp > 1e-4f ? dirX / maxComp : 0f;
                float sy = maxComp > 1e-4f ? dirY / maxComp : 1f;

                float centerX = (w - 1) * 0.5f;
                float centerY = (h - 1) * 0.5f;
                float halfSpanX = Mathf.Max(0f, (w - 10) * 0.5f);
                float halfSpanY = Mathf.Max(0f, (h - 12) * 0.5f);
                int cx = Mathf.RoundToInt(centerX + sx * halfSpanX);
                int cy = Mathf.RoundToInt(centerY + sy * halfSpanY);
                left = Mathf.Clamp(cx - 2, 2, w - 7);
                top = Mathf.Clamp(cy + 3, 8, h - 3);
            }
            else
            {
                left = w / 2 - 2;
                top = h - 3;
            }

            var bg = new Color32(6, 8, 14, 255);
            for (int py = top + 1; py >= top - 7; py--)
                for (int px = left - 1; px <= left + 5; px++)
                    BlendMini(px, py, bg, 0.78f);

            if (_hasCameraYawOverride)
            {
                var rim = new Color32(214, 178, 92, 255);
                for (int px = left - 1; px <= left + 5; px++)
                {
                    BlendMini(px, top + 1, rim, 0.55f);
                    BlendMini(px, top - 7, rim, 0.55f);
                }
                for (int py = top; py >= top - 6; py--)
                {
                    BlendMini(left - 1, py, rim, 0.55f);
                    BlendMini(left + 5, py, rim, 0.55f);
                }
            }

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

        private void SetMini(int x, int y, Color32 c) { if (x >= 0 && y >= 0 && x < _miniW && y < _miniH) _miniPx[y * _miniW + x] = c; }

        private void BlendMini(int x, int y, Color32 c, float alpha)
        {
            if (x < 0 || y < 0 || x >= _miniW || y >= _miniH) return;
            int idx = y * _miniW + x;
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
