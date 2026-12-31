using System;
using System.Collections.Generic;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Base;
using PlanetDiscover.Core.SquadBattle;
using UnityEngine;

namespace PlanetDiscover.Presentation.SquadBattle
{
    /// <summary>
    /// Ghost Placement 3D nivel WC3 / StarCraft 2:
    /// - Avaliacao por tile via SquadPlacementRules.Evaluate (Emerald=Ok, Crimson=Bloqueado/Ocupado, Amber=Nevoa/LinhaMineral, Magenta=Inimigo, Purple=CriaturaNeutra).
    /// - Aneis 3D de alcance (AttackRange, SplashRadius interno, AuraOrGatherRadius).
    /// - Linhas 3D de vinculo para ResourceLinks proximos (cristais/metais).
    /// - Marcadores numerados 3D para fila Shift de construcoes pendentes dos coletores.
    /// - Feixe 3D de Rally Point conectando o predio selecionado ate o ponto de encontro.
    /// </summary>
    public sealed partial class SquadBattleController
    {
        private const int GhostQueueOffset = 14;
        private const int TileQueueOffset = 15;
        private const int RingAuraQueueOffset = 14;
        private const int RingAttackQueueOffset = 14;
        private const int RingSplashQueueOffset = 14;
        private const int ShiftPadQueueOffset = 14;
        private const int ResourceLinkQueueOffset = 16;
        private const int RallyBeamQueueOffset = 17;
        private const int ShiftBadgeQueueOffset = 18;
        private const int ShiftTextQueueOffset = 19;
        private const int TargetReticleQueueOffset = 19;
        private const int TargetReticleInnerQueueOffset = 20;
        private const float RangeRingCenterRadius = 0.955f;

        private static readonly Color GhostEmerald = new Color(0.16f, 0.96f, 0.56f, 0.48f);
        private static readonly Color GhostCrimson = new Color(0.98f, 0.22f, 0.28f, 0.54f);
        private static readonly Color GhostAmber = new Color(0.98f, 0.74f, 0.18f, 0.52f);
        private static readonly Color GhostMagenta = new Color(0.90f, 0.26f, 0.96f, 0.54f);
        private static readonly Color GhostPurple = new Color(0.58f, 0.28f, 0.98f, 0.54f);

        private static readonly Color RingAttackValidColor = new Color(0.26f, 0.94f, 1.00f, 0.92f);
        private static readonly Color RingSplashValidColor = new Color(1.00f, 0.56f, 0.22f, 0.92f);
        private static readonly Color RingAuraValidColor = new Color(0.22f, 0.98f, 0.62f, 0.90f);
        private static readonly Color RingInvalidCrimson = new Color(0.98f, 0.22f, 0.28f, 0.92f);
        private static readonly Color RingInvalidSplashCrimson = new Color(1.00f, 0.36f, 0.18f, 0.90f);
        private static readonly Color RingInvalidAuraCrimson = new Color(0.96f, 0.30f, 0.42f, 0.88f);
        private static readonly Color RingWarningAmber = new Color(1.00f, 0.74f, 0.18f, 0.92f);
        private static readonly Color RingWarningSplashAmber = new Color(1.00f, 0.56f, 0.14f, 0.90f);
        private static readonly Color RingWarningAuraAmber = new Color(0.96f, 0.82f, 0.28f, 0.88f);

        private enum TileDecalPattern
        {
            OkCheck = 0,
            InvalidCross = 1,
            WarningStripes = 2,
            EnemyDiamond = 3,
            CreepRing = 4
        }

        private sealed class GhostHoloRendererEntry
        {
            public Renderer Renderer;
            public Material[] SharedMaterials;
            public bool[] IsFallbackSlot;
            public bool[] HasBaseColor;
            public bool[] HasColor;
            public bool[] HasTintColor;
            public bool[] HasEmissionColor;
            public float[] BaseAlpha;
        }

        private GameObject _ghost;
        private string _ghostId;
        private readonly List<GameObject> _ghostTiles = new List<GameObject>();
        private readonly List<Renderer> _ghostRenderers = new List<Renderer>();
        private readonly List<GhostHoloRendererEntry> _ghostHoloRenderers = new List<GhostHoloRendererEntry>();
        private readonly List<Material> _ghostHoloOwnedMats = new List<Material>();
        private MaterialPropertyBlock _ghostHoloMpb;
        private bool _hasLastGhostReason;
        private SquadPlacementFailReason _lastGhostReason;
        private bool _ghostCanPlace;
        public bool LastGhostCanPlace => _ghostCanPlace;

        private Texture2D _tileTexOk, _tileTexInvalid, _tileTexAmber, _tileTexEnemy, _tileTexCreep;
        private Texture2D _rangeRingTex;
        private Texture2D _shiftPillTex;

        private Material _ghostOkMat, _ghostCrimsonMat, _ghostAmberMat, _ghostMagentaMat, _ghostPurpleMat;
        private Material _tileOkMat, _tileCrimsonMat, _tileAmberMat, _tileMagentaMat, _tilePurpleMat;
        private Material _ringAttackMat, _ringSplashMat, _ringAuraMat;
        private Material _resourceLinkMat;
        private Material _rallyBeamMat;
        private Material _shiftMarkerMat;
        private Material _shiftBadgeMat;
        private Material _shiftTextMat;

        private GameObject _ringAttackGo, _ringSplashGo, _ringAuraGo;
        private GameObject _targetReticleGo, _targetReticleInnerGo;
        private Material _targetReticleMat, _targetReticleInnerMat;
        private float _ghostAnimTime;
        private readonly List<LineRenderer> _resourceLinkLines = new List<LineRenderer>();
        private LineRenderer _rallyBeam;
        private GameObject _cachedRallyMarkerRoot;
        private Transform _rallyMarkerBobTarget;
        private Vector3 _rallyMarkerBobBaseLocalPos;
        private Quaternion _rallyMarkerBobBaseLocalRot = Quaternion.identity;

        private void EnsureGhostMaterials()
        {
            if (_tileTexOk == null) _tileTexOk = CreateTileDecalTexture("GhostTile_Ok", TileDecalPattern.OkCheck);
            if (_tileTexInvalid == null) _tileTexInvalid = CreateTileDecalTexture("GhostTile_Invalid", TileDecalPattern.InvalidCross);
            if (_tileTexAmber == null) _tileTexAmber = CreateTileDecalTexture("GhostTile_Amber", TileDecalPattern.WarningStripes);
            if (_tileTexEnemy == null) _tileTexEnemy = CreateTileDecalTexture("GhostTile_Enemy", TileDecalPattern.EnemyDiamond);
            if (_tileTexCreep == null) _tileTexCreep = CreateTileDecalTexture("GhostTile_Creep", TileDecalPattern.CreepRing);
            if (_rangeRingTex == null) _rangeRingTex = CreateRangeRingTexture();
            if (_shiftPillTex == null) _shiftPillTex = CreateShiftPillTexture();

            if (_ghostOkMat == null)
                _ghostOkMat = SquadVisualKit.CreateOwnedTransparent(GhostEmerald, null, false, GhostQueueOffset);
            if (_ghostCrimsonMat == null)
                _ghostCrimsonMat = SquadVisualKit.CreateOwnedTransparent(GhostCrimson, null, false, GhostQueueOffset);
            if (_ghostAmberMat == null)
                _ghostAmberMat = SquadVisualKit.CreateOwnedTransparent(GhostAmber, null, false, GhostQueueOffset);
            if (_ghostMagentaMat == null)
                _ghostMagentaMat = SquadVisualKit.CreateOwnedTransparent(GhostMagenta, null, false, GhostQueueOffset);
            if (_ghostPurpleMat == null)
                _ghostPurpleMat = SquadVisualKit.CreateOwnedTransparent(GhostPurple, null, false, GhostQueueOffset);

            // Alpha alta no material preserva contraste das bordas/glifos; preenchimento interno fica sutil na textura.
            if (_tileOkMat == null)
                _tileOkMat = SquadVisualKit.CreateOwnedTransparent(new Color(0.18f, 0.96f, 0.56f, 0.92f), _tileTexOk, false, TileQueueOffset);
            if (_tileCrimsonMat == null)
                _tileCrimsonMat = SquadVisualKit.CreateOwnedTransparent(new Color(1.00f, 0.24f, 0.28f, 0.94f), _tileTexInvalid, false, TileQueueOffset);
            if (_tileAmberMat == null)
                _tileAmberMat = SquadVisualKit.CreateOwnedTransparent(new Color(1.00f, 0.78f, 0.18f, 0.94f), _tileTexAmber, false, TileQueueOffset);
            if (_tileMagentaMat == null)
                _tileMagentaMat = SquadVisualKit.CreateOwnedTransparent(new Color(0.95f, 0.30f, 1.00f, 0.94f), _tileTexEnemy, false, TileQueueOffset);
            if (_tilePurpleMat == null)
                _tilePurpleMat = SquadVisualKit.CreateOwnedTransparent(new Color(0.68f, 0.34f, 1.00f, 0.94f), _tileTexCreep, false, TileQueueOffset);

            // Alpha blend (nao aditivo) mantem aneis nitidos em neve, areia, magma e obsidiana.
            if (_ringAttackMat == null)
                _ringAttackMat = SquadVisualKit.CreateOwnedTransparent(RingAttackValidColor, _rangeRingTex, false, RingAttackQueueOffset);
            if (_ringSplashMat == null)
                _ringSplashMat = SquadVisualKit.CreateOwnedTransparent(RingSplashValidColor, _rangeRingTex, false, RingSplashQueueOffset);
            if (_ringAuraMat == null)
                _ringAuraMat = SquadVisualKit.CreateOwnedTransparent(RingAuraValidColor, _rangeRingTex, false, RingAuraQueueOffset);
            if (_targetReticleMat == null)
                _targetReticleMat = SquadVisualKit.CreateOwnedTransparent(new Color(1.0f, 0.34f, 0.34f, 0.88f), SquadVisualKit.RingTexture, true, TargetReticleQueueOffset);
            if (_targetReticleInnerMat == null)
                _targetReticleInnerMat = SquadVisualKit.CreateOwnedTransparent(new Color(1.0f, 0.88f, 0.42f, 0.78f), SquadVisualKit.RingTexture, true, TargetReticleInnerQueueOffset);
            if (_resourceLinkMat == null)
                _resourceLinkMat = SquadVisualKit.CreateOwnedTransparent(new Color(0.36f, 0.96f, 1.0f, 0.90f), null, true, ResourceLinkQueueOffset);
            if (_rallyBeamMat == null)
                _rallyBeamMat = SquadVisualKit.CreateOwnedTransparent(new Color(1.0f, 0.82f, 0.34f, 0.90f), null, true, RallyBeamQueueOffset);
            if (_shiftMarkerMat == null)
                _shiftMarkerMat = SquadVisualKit.CreateOwnedTransparent(new Color(0.32f, 0.88f, 1.0f, 0.50f), SquadVisualKit.RingTexture, true, ShiftPadQueueOffset);
            if (_shiftBadgeMat == null)
                _shiftBadgeMat = SquadVisualKit.CreateOwnedTransparent(Color.white, _shiftPillTex, false, ShiftBadgeQueueOffset);
        }

        private static float SmoothStep(float edge0, float edge1, float x)
        {
            float t = Mathf.Clamp01((x - edge0) / Mathf.Max(0.00001f, edge1 - edge0));
            return t * t * (3f - 2f * t);
        }

        private static float SegmentDist(float px, float py, float ax, float ay, float bx, float by)
        {
            float vx = bx - ax, vy = by - ay;
            float wx = px - ax, wy = py - ay;
            float lenSq = vx * vx + vy * vy;
            float t = lenSq > 0.000001f ? Mathf.Clamp01((wx * vx + wy * vy) / lenSq) : 0f;
            float dx = px - (ax + t * vx);
            float dy = py - (ay + t * vy);
            return Mathf.Sqrt(dx * dx + dy * dy);
        }

        private static void BlendOver(ref float outR, ref float outG, ref float outB, ref float outA, float srcR, float srcG, float srcB, float srcA)
        {
            srcA = Mathf.Clamp01(srcA);
            if (srcA <= 0.0001f) return;
            float inv = 1f - srcA;
            float resA = srcA + outA * inv;
            if (resA > 0.0001f)
            {
                outR = (srcR * srcA + outR * outA * inv) / resA;
                outG = (srcG * srcA + outG * outA * inv) / resA;
                outB = (srcB * srcA + outB * outA * inv) / resA;
            }
            outA = resA;
        }

        private static Texture2D CreateTileDecalTexture(string texName, TileDecalPattern pattern)
        {
            const int n = 64;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false)
            {
                name = texName,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                anisoLevel = 4
            };
            var px = new Color32[n * n];

            for (int y = 0; y < n; y++)
            {
                float v = (y + 0.5f) / n;
                for (int x = 0; x < n; x++)
                {
                    float u = (x + 0.5f) / n;
                    float edge = Mathf.Min(Mathf.Min(u, 1f - u), Mathf.Min(v, 1f - v));

                    float r = 0f, g = 0f, b = 0f, a = 0f;

                    // 1. Preenchimento sutil de base para o terreno continuar visivel.
                    float baseFill = pattern == TileDecalPattern.OkCheck ? 0.24f : 0.30f;
                    BlendOver(ref r, ref g, ref b, ref a, 1f, 1f, 1f, baseFill);

                    // 2. Padrao interno acessivel para daltonismo (halo escuro + traco claro).
                    float glyphDark = 0f;
                    float glyphLight = 0f;
                    if (pattern == TileDecalPattern.OkCheck)
                    {
                        float d1 = SegmentDist(u, v, 0.27f, 0.48f, 0.43f, 0.31f);
                        float d2 = SegmentDist(u, v, 0.43f, 0.31f, 0.74f, 0.69f);
                        float d = Mathf.Min(d1, d2);
                        glyphDark = (1f - SmoothStep(0.055f, 0.088f, d)) * 0.85f;
                        glyphLight = (1f - SmoothStep(0.028f, 0.052f, d)) * 0.98f;
                    }
                    else if (pattern == TileDecalPattern.InvalidCross)
                    {
                        float dMain = Mathf.Min(
                            SegmentDist(u, v, 0.21f, 0.21f, 0.79f, 0.79f),
                            SegmentDist(u, v, 0.21f, 0.79f, 0.79f, 0.21f));
                        glyphDark = (1f - SmoothStep(0.060f, 0.095f, dMain)) * 0.88f;
                        glyphLight = (1f - SmoothStep(0.032f, 0.056f, dMain)) * 0.98f;

                        // Hachura sutil de fundo para reforcar bloqueio em tiles grandes.
                        float h1 = Mathf.Abs(Mathf.Repeat((u + v) * 4f, 1f) - 0.5f);
                        float hatch = (1f - SmoothStep(0.04f, 0.09f, h1)) * 0.28f;
                        if (edge > 0.12f) glyphLight = Mathf.Max(glyphLight, hatch);
                    }
                    else if (pattern == TileDecalPattern.WarningStripes)
                    {
                        float stripe = Mathf.Abs(Mathf.Repeat((u - v) * 3.5f + 0.5f, 1f) - 0.5f);
                        float bandMask = edge > 0.11f ? 1f : 0f;
                        glyphDark = (1f - SmoothStep(0.16f, 0.22f, stripe)) * 0.55f * bandMask;
                        glyphLight = (1f - SmoothStep(0.075f, 0.135f, stripe)) * 0.82f * bandMask;
                    }
                    else if (pattern == TileDecalPattern.EnemyDiamond)
                    {
                        float md = Mathf.Abs(u - 0.5f) + Mathf.Abs(v - 0.5f);
                        float ringDist = Mathf.Abs(md - 0.27f);
                        float centerDist = Mathf.Sqrt((u - 0.5f) * (u - 0.5f) + (v - 0.5f) * (v - 0.5f));
                        float d = Mathf.Min(ringDist, Mathf.Max(0f, centerDist - 0.04f));
                        glyphDark = (1f - SmoothStep(0.052f, 0.086f, d)) * 0.88f;
                        glyphLight = (1f - SmoothStep(0.025f, 0.048f, d)) * 0.98f;
                    }
                    else if (pattern == TileDecalPattern.CreepRing)
                    {
                        float cd = Mathf.Sqrt((u - 0.5f) * (u - 0.5f) + (v - 0.5f) * (v - 0.5f));
                        float ringDist = Mathf.Abs(cd - 0.23f);
                        float dotDist = Mathf.Min(
                            Mathf.Min(
                                Mathf.Sqrt((u - 0.26f) * (u - 0.26f) + (v - 0.26f) * (v - 0.26f)),
                                Mathf.Sqrt((u - 0.74f) * (u - 0.74f) + (v - 0.26f) * (v - 0.26f))),
                            Mathf.Min(
                                Mathf.Sqrt((u - 0.26f) * (u - 0.26f) + (v - 0.74f) * (v - 0.74f)),
                                Mathf.Sqrt((u - 0.74f) * (u - 0.74f) + (v - 0.74f) * (v - 0.74f))));
                        glyphDark = Mathf.Max(
                            (1f - SmoothStep(0.052f, 0.084f, ringDist)) * 0.88f,
                            (1f - SmoothStep(0.055f, 0.085f, dotDist)) * 0.80f);
                        glyphLight = Mathf.Max(
                            (1f - SmoothStep(0.026f, 0.048f, ringDist)) * 0.98f,
                            (1f - SmoothStep(0.030f, 0.050f, dotDist)) * 0.92f);
                    }

                    // 3. Borda distinta por motivo (solida / tracejada / cantoneira / pontilhada).
                    float borderBand = 1f - SmoothStep(0.085f, 0.115f, edge);
                    float outerDark = (1f - SmoothStep(0.032f, 0.052f, edge)) * 0.88f;
                    float innerLine = (1f - SmoothStep(0.015f, 0.032f, Mathf.Abs(edge - 0.068f))) * 0.98f;

                    float cornerDist = Mathf.Max(Mathf.Min(u, 1f - u), Mathf.Min(v, 1f - v));
                    bool isCorner = cornerDist < 0.25f;
                    float perim = (Mathf.Abs(edge - u) < 0.0001f || Mathf.Abs(edge - (1f - u)) < 0.0001f) ? v : u;

                    if (pattern == TileDecalPattern.WarningStripes)
                    {
                        float dash = Mathf.Repeat(perim * 6f, 1f) < 0.56f ? 1f : 0.18f;
                        innerLine *= dash;
                    }
                    else if (pattern == TileDecalPattern.EnemyDiamond)
                    {
                        float bracket = isCorner ? 1f : 0.30f;
                        innerLine *= bracket;
                    }
                    else if (pattern == TileDecalPattern.CreepRing)
                    {
                        float dot = Mathf.Repeat(perim * 8f, 1f) < 0.45f ? 1f : 0.14f;
                        innerLine *= dot;
                    }

                    float darkHalo = Mathf.Max(glyphDark, Mathf.Max(outerDark, borderBand * 0.34f));
                    BlendOver(ref r, ref g, ref b, ref a, 0.10f, 0.10f, 0.10f, darkHalo);
                    BlendOver(ref r, ref g, ref b, ref a, 1f, 1f, 1f, Mathf.Max(glyphLight, innerLine));

                    px[y * n + x] = new Color32(
                        (byte)Mathf.RoundToInt(Mathf.Clamp01(r) * 255f),
                        (byte)Mathf.RoundToInt(Mathf.Clamp01(g) * 255f),
                        (byte)Mathf.RoundToInt(Mathf.Clamp01(b) * 255f),
                        (byte)Mathf.RoundToInt(Mathf.Clamp01(a) * 255f));
                }
            }

            tex.SetPixels32(px);
            tex.Apply(false, true);
            return tex;
        }

        private static Texture2D CreateRangeRingTexture()
        {
            const int n = 256;
            const float sector = Mathf.PI * 0.25f;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false)
            {
                name = "GhostRangeRing256",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                anisoLevel = 4
            };
            var px = new Color32[n * n];

            for (int y = 0; y < n; y++)
            {
                float dy = (y + 0.5f) / n * 2f - 1f;
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n * 2f - 1f;
                    float rad = Mathf.Sqrt(dx * dx + dy * dy);
                    float d = Mathf.Abs(rad - RangeRingCenterRadius);

                    float core = 1f - SmoothStep(0.0055f, 0.0135f, d);
                    float feather = rad < RangeRingCenterRadius
                        ? (1f - SmoothStep(0.010f, 0.042f, RangeRingCenterRadius - rad)) * 0.22f
                        : 0f;
                    float fill = rad < RangeRingCenterRadius - 0.012f
                        ? Mathf.Lerp(0.025f, 0.080f, Mathf.Clamp01(rad / RangeRingCenterRadius))
                        : 0f;

                    float ang = Mathf.Atan2(dy, dx);
                    float aMod = Mathf.Abs(Mathf.Repeat(ang + sector * 0.5f, sector) - sector * 0.5f);
                    float arcDist = aMod * rad;
                    float tick = (rad <= RangeRingCenterRadius && rad >= RangeRingCenterRadius - 0.046f)
                        ? (1f - SmoothStep(0.005f, 0.011f, arcDist)) * SmoothStep(RangeRingCenterRadius - 0.046f, RangeRingCenterRadius - 0.032f, rad) * 0.90f
                        : 0f;

                    float rimDark = (1f - SmoothStep(0.003f, 0.009f, Mathf.Abs(d - 0.0175f))) * 0.52f;
                    float whiteA = Mathf.Clamp01(Mathf.Max(Mathf.Max(core, tick), Mathf.Max(feather, fill)));

                    float r = 0f, g = 0f, b = 0f, a = 0f;
                    BlendOver(ref r, ref g, ref b, ref a, 0.09f, 0.09f, 0.09f, rimDark);
                    BlendOver(ref r, ref g, ref b, ref a, 1f, 1f, 1f, whiteA);

                    px[y * n + x] = new Color32(
                        (byte)Mathf.RoundToInt(Mathf.Clamp01(r) * 255f),
                        (byte)Mathf.RoundToInt(Mathf.Clamp01(g) * 255f),
                        (byte)Mathf.RoundToInt(Mathf.Clamp01(b) * 255f),
                        (byte)Mathf.RoundToInt(Mathf.Clamp01(a) * 255f));
                }
            }

            tex.SetPixels32(px);
            tex.Apply(false, true);
            return tex;
        }

        private static Texture2D CreateShiftPillTexture()
        {
            const int w = 128;
            const int h = 64;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                name = "GhostShiftPill",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var px = new Color32[w * h];

            // SDF de capsula/pilula em coordenadas normalizadas ao eixo Y.
            float halfW = (w / (float)h) - 0.14f;
            float rad = 0.86f;
            float capX = Mathf.Max(0f, halfW - rad);

            for (int y = 0; y < h; y++)
            {
                float ny = (y + 0.5f) / h * 2f - 1f;
                for (int x = 0; x < w; x++)
                {
                    float nx = ((x + 0.5f) / w * 2f - 1f) * (w / (float)h);
                    float cx = Mathf.Clamp(nx, -capX, capX);
                    float dist = Mathf.Sqrt((nx - cx) * (nx - cx) + ny * ny) - rad;

                    float bodyA = (1f - SmoothStep(-0.04f, 0.04f, dist)) * 0.92f;
                    float borderA = (1f - SmoothStep(0.025f, 0.075f, Mathf.Abs(dist + 0.065f))) * 0.96f;

                    float r = 0f, g = 0f, b = 0f, a = 0f;
                    BlendOver(ref r, ref g, ref b, ref a, 8f / 255f, 10f / 255f, 15f / 255f, bodyA);
                    BlendOver(ref r, ref g, ref b, ref a, 216f / 255f, 180f / 255f, 108f / 255f, borderA);

                    px[y * w + x] = new Color32(
                        (byte)Mathf.RoundToInt(Mathf.Clamp01(r) * 255f),
                        (byte)Mathf.RoundToInt(Mathf.Clamp01(g) * 255f),
                        (byte)Mathf.RoundToInt(Mathf.Clamp01(b) * 255f),
                        (byte)Mathf.RoundToInt(Mathf.Clamp01(a) * 255f));
                }
            }

            tex.SetPixels32(px);
            tex.Apply(false, true);
            return tex;
        }

        private static void ApplyMatColor(Material mat, Color col)
        {
            if (mat == null) return;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", col);
            mat.color = col;
        }

        private static Color GhostBaseColorForReason(SquadPlacementFailReason reason)
        {
            switch (reason)
            {
                case SquadPlacementFailReason.Ok:
                    return GhostEmerald;
                case SquadPlacementFailReason.FogUnexplored:
                case SquadPlacementFailReason.TooCloseToMineralLine:
                    return GhostAmber;
                case SquadPlacementFailReason.BlockedByEnemyUnit:
                    return GhostMagenta;
                case SquadPlacementFailReason.BlockedByNeutralCreep:
                    return GhostPurple;
                default:
                    return GhostCrimson;
            }
        }

        private Material GhostMatForReason(SquadPlacementFailReason reason)
        {
            switch (reason)
            {
                case SquadPlacementFailReason.Ok:
                    return _ghostOkMat;
                case SquadPlacementFailReason.FogUnexplored:
                case SquadPlacementFailReason.TooCloseToMineralLine:
                    return _ghostAmberMat;
                case SquadPlacementFailReason.BlockedByEnemyUnit:
                    return _ghostMagentaMat;
                case SquadPlacementFailReason.BlockedByNeutralCreep:
                    return _ghostPurpleMat;
                default:
                    return _ghostCrimsonMat;
            }
        }

        private Material TileMatForReason(SquadPlacementFailReason reason)
        {
            switch (reason)
            {
                case SquadPlacementFailReason.Ok:
                    return _tileOkMat;
                case SquadPlacementFailReason.FogUnexplored:
                case SquadPlacementFailReason.TooCloseToMineralLine:
                    return _tileAmberMat;
                case SquadPlacementFailReason.BlockedByEnemyUnit:
                    return _tileMagentaMat;
                case SquadPlacementFailReason.BlockedByNeutralCreep:
                    return _tilePurpleMat;
                default:
                    return _tileCrimsonMat;
            }
        }

        private static string LocalizedPlacementFailReason(SquadPlacementFailReason reason)
        {
            switch (reason)
            {
                case SquadPlacementFailReason.Ok:
                    return "";
                case SquadPlacementFailReason.InvalidDef:
                    return ConquestLocalization.T("ghost.fail.invalid_def", "Estrutura inválida para esta facção.", "Invalid structure for this faction.");
                case SquadPlacementFailReason.MissingRequirement:
                    return ConquestLocalization.T("ghost.fail.missing_req", "Requisito de tecnologia ou estrutura não cumprido.", "Technology or structure requirement not met.");
                case SquadPlacementFailReason.NotEnoughMinerals:
                    return ConquestLocalization.T("ghost.fail.minerals", "Cristais insuficientes.", "Not enough Crystals.");
                case SquadPlacementFailReason.NotEnoughMetals:
                    return ConquestLocalization.T("ghost.fail.metals", "Metal insuficiente.", "Not enough Metal.");
                case SquadPlacementFailReason.OutOfBounds:
                    return ConquestLocalization.T("ghost.fail.out_of_bounds", "Fora dos limites do mapa.", "Out of map bounds.");
                case SquadPlacementFailReason.UnwalkableTerrain:
                    return ConquestLocalization.T("ghost.fail.terrain", "Terreno bloqueado ou intransponível.", "Blocked or unwalkable terrain.");
                case SquadPlacementFailReason.FogUnexplored:
                    return ConquestLocalization.T("ghost.fail.fog", "Área não explorada pela sua facção.", "Area not yet explored by your faction.");
                case SquadPlacementFailReason.OccupiedByBuilding:
                    return ConquestLocalization.T("ghost.fail.building", "Espaço ocupado por outra estrutura.", "Space occupied by another structure.");
                case SquadPlacementFailReason.OccupiedByResource:
                    return ConquestLocalization.T("ghost.fail.resource", "Espaço ocupado por depósito de recurso.", "Space occupied by a resource node.");
                case SquadPlacementFailReason.TooCloseToMineralLine:
                    return ConquestLocalization.T("ghost.fail.mineral_line", "Muito próximo da linha mineral (mínimo 2,5 células).", "Too close to the mineral line (minimum 2.5 tiles).");
                case SquadPlacementFailReason.BlockedByEnemyUnit:
                    return ConquestLocalization.T("ghost.fail.enemy_unit", "Bloqueado por unidade inimiga.", "Blocked by an enemy unit.");
                case SquadPlacementFailReason.BlockedByNeutralCreep:
                    return ConquestLocalization.T("ghost.fail.neutral_creep", "Bloqueado por criatura neutra.", "Blocked by a neutral creature.");
                default:
                    string pt = SquadPlacementRules.FailReasonTextPt(reason);
                    return !string.IsNullOrEmpty(pt)
                        ? pt
                        : ConquestLocalization.T("ghost.fail.default", "Não é possível construir aqui.", "Cannot build here.");
            }
        }

        private bool ShouldHidePlacementGhost() => _ended || AnyModalOpen || IsExternalModalOpen();

        private void HideGhostForSuppressedState()
        {
            _ghostCanPlace = false;
            if (_ended || _mode == Mode.None)
                DestroyGhost();
            else
                SetGhostGroupVisible(false);

            if (_ended)
                DestroyTargetReticle();
            else
                SetTargetReticleVisible(false);
        }

        private void UpdateGhost(Vector3? ground)
        {
            if (ShouldHidePlacementGhost())
            {
                HideGhostForSuppressedState();
                return;
            }

            if (!IsMatchPaused)
                _ghostAnimTime += Mathf.Min(0.1f, Time.unscaledDeltaTime);

            if (_mode == Mode.Target)
            {
                DestroyGhost();
                UpdateTargetReticle(ground);
                return;
            }

            SetTargetReticleVisible(false);

            if (_mode != Mode.Place || string.IsNullOrEmpty(_placeId) || !ground.HasValue || Sim == null || _world == null)
            {
                _ghostCanPlace = false;
                if (_mode != Mode.Place || string.IsNullOrEmpty(_placeId) || Sim == null || _world == null)
                    DestroyGhost();
                else
                    SetGhostGroupVisible(false);
                return;
            }

            var d = SquadCatalog.Building(_placeId);
            if (d == null)
            {
                _ghostCanPlace = false;
                DestroyGhost();
                return;
            }

            EnsureGhostMaterials();

            if (_ghost == null || _ghostId != _placeId)
            {
                DestroyGhost();
                EnsureGhostMaterials();
                _ghostId = _placeId;
                _ghost = new GameObject("PlacementGhost");
                _ghost.transform.SetParent(_world, false);
                SquadVisualKit.BuildBuildingVisual(d, _ghost.transform);

                Transform holoRoot = null;
                var holoPrefab = Resources.Load<GameObject>(SquadVisualKit.TnBuildGhostHoloPath);
                if (holoPrefab != null)
                {
                    var holo = Instantiate(holoPrefab, _ghost.transform);
                    holo.name = "GhostHoloBase";
                    holoRoot = holo.transform;
                    foreach (var col in holo.GetComponentsInChildren<Collider>(true)) SquadVisualKit.SafeDestroy(col);
                    float fpSize = d.FootprintTiles * SquadGrid.TileSize;
                    SquadVisualKit.FitToFootprint(holo.transform, fpSize * 1.05f, 0.9f);
                }

                _ghostRenderers.Clear();
                _ghostHoloRenderers.Clear();
                Dictionary<Material, Material> holoCloneMap = null;
                foreach (var r in _ghost.GetComponentsInChildren<Renderer>(true))
                {
                    if (r == null) continue;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    bool isHolo = holoRoot != null && (r.transform == holoRoot || r.transform.IsChildOf(holoRoot));
                    if (!isHolo)
                    {
                        var mats = new Material[Math.Max(1, r.sharedMaterials.Length)];
                        for (int i = 0; i < mats.Length; i++) mats[i] = _ghostOkMat;
                        r.sharedMaterials = mats;
                        _ghostRenderers.Add(r);
                        continue;
                    }

                    // Preserva shader/texturas/blend originais do GhostHoloBase:
                    // clona uma unica vez cada material valido (sem tocar/destruir assets compartilhados)
                    // e aplica tint/emissao via MaterialPropertyBlock.
                    var origMats = r.sharedMaterials;
                    int slotCount = Math.Max(1, origMats != null ? origMats.Length : 0);
                    var entry = new GhostHoloRendererEntry
                    {
                        Renderer = r,
                        SharedMaterials = new Material[slotCount],
                        IsFallbackSlot = new bool[slotCount],
                        HasBaseColor = new bool[slotCount],
                        HasColor = new bool[slotCount],
                        HasTintColor = new bool[slotCount],
                        HasEmissionColor = new bool[slotCount],
                        BaseAlpha = new float[slotCount]
                    };

                    for (int mi = 0; mi < slotCount; mi++)
                    {
                        Material src = (origMats != null && mi < origMats.Length) ? origMats[mi] : null;
                        if (src != null && src.shader != null && !InteractableVisualGuard.IsErrorShader(src.shader))
                        {
                            if (holoCloneMap == null)
                                holoCloneMap = new Dictionary<Material, Material>();
                            if (!holoCloneMap.TryGetValue(src, out Material cloned))
                            {
                                cloned = new Material(src) { name = src.name + "_GhostHoloOwned" };
                                if (cloned.HasProperty("_EmissionColor"))
                                    cloned.EnableKeyword("_EMISSION");
                                if (cloned.renderQueue >= (int)UnityEngine.Rendering.RenderQueue.Transparent &&
                                    cloned.renderQueue < 3000 + GhostQueueOffset)
                                {
                                    cloned.renderQueue = 3000 + GhostQueueOffset;
                                }
                                holoCloneMap[src] = cloned;
                                _ghostHoloOwnedMats.Add(cloned);
                            }

                            entry.SharedMaterials[mi] = cloned;
                            entry.IsFallbackSlot[mi] = false;
                            entry.HasBaseColor[mi] = cloned.HasProperty("_BaseColor");
                            entry.HasColor[mi] = cloned.HasProperty("_Color");
                            entry.HasTintColor[mi] = cloned.HasProperty("_TintColor");
                            entry.HasEmissionColor[mi] = cloned.HasProperty("_EmissionColor");
                            entry.BaseAlpha[mi] = entry.HasBaseColor[mi]
                                ? cloned.GetColor("_BaseColor").a
                                : (entry.HasColor[mi] ? cloned.GetColor("_Color").a : GhostEmerald.a);
                        }
                        else
                        {
                            entry.SharedMaterials[mi] = _ghostOkMat;
                            entry.IsFallbackSlot[mi] = true;
                            entry.BaseAlpha[mi] = GhostEmerald.a;
                        }
                    }

                    r.sharedMaterials = entry.SharedMaterials;
                    _ghostHoloRenderers.Add(entry);
                }
                _hasLastGhostReason = false;

                int tileCount = d.FootprintTiles * d.FootprintTiles;
                for (int i = 0; i < tileCount; i++)
                    _ghostTiles.Add(SquadVisualKit.GroundQuad("GhostTile_" + i, _world, SquadGrid.TileSize * 0.96f, _tileOkMat, 0.085f));

                _ringAttackGo = SquadVisualKit.GroundQuad("GhostRangeAttack", _world, 1f, _ringAttackMat, 0.065f);
                _ringSplashGo = SquadVisualKit.GroundQuad("GhostRangeSplash", _world, 1f, _ringSplashMat, 0.070f);
                _ringAuraGo = SquadVisualKit.GroundQuad("GhostRangeAura", _world, 1f, _ringAuraMat, 0.060f);

                SetLayerRecursive(_ghost, WorldLayer);
                foreach (var t in _ghostTiles) SetLayerRecursive(t, WorldLayer);
                SetLayerRecursive(_ringAttackGo, WorldLayer);
                SetLayerRecursive(_ringSplashGo, WorldLayer);
                SetLayerRecursive(_ringAuraGo, WorldLayer);
            }

            SetGhostGroupVisible(true);

            var rawPos = new Vec2(ground.Value.x, ground.Value.z);
            var eval = SquadPlacementRules.Evaluate(Sim, Human, _placeId, rawPos);
            _ghostCanPlace = eval.CanPlace;
            Vector3 centerWorld = ToWorld(eval.SnappedCenter);
            _ghost.transform.position = centerWorld;

            // 1. Tiles coloridos individualmente por motivo (Emerald / Crimson / Amber / Magenta / Purple)
            for (int i = 0; i < _ghostTiles.Count; i++)
            {
                var q = _ghostTiles[i];
                if (i < eval.Tiles.Count)
                {
                    q.SetActive(true);
                    var ti = eval.Tiles[i];
                    var tc = Sim.Grid.TileCenter(ti.Tx, ti.Tz);
                    q.transform.position = new Vector3(tc.X, 0.085f, tc.Z);
                    var mr = q.GetComponent<MeshRenderer>();
                    if (mr != null) mr.sharedMaterial = TileMatForReason(ti.Reason);
                }
                else
                {
                    q.SetActive(false);
                }
            }

            // 2. Material global do fantasma conforme OverallReason + pulso holografico suave
            Color baseCol = GhostBaseColorForReason(eval.OverallReason);
            float pulseWave = Mathf.Sin(_ghostAnimTime * 4.5f);
            float pulseAlpha = Mathf.Clamp01(baseCol.a + 0.08f * pulseWave);
            var tint = new Color(baseCol.r, baseCol.g, baseCol.b, pulseAlpha);
            var activeGhostMat = GhostMatForReason(eval.OverallReason);
            ApplyMatColor(activeGhostMat, tint);

            bool reasonChanged = !_hasLastGhostReason || _lastGhostReason != eval.OverallReason;
            if (reasonChanged)
            {
                for (int ri = 0; ri < _ghostRenderers.Count; ri++)
                {
                    var r = _ghostRenderers[ri];
                    if (r == null) continue;
                    var mats = r.sharedMaterials;
                    bool needsSwap = false;
                    for (int mi = 0; mi < mats.Length; mi++)
                    {
                        if (mats[mi] != activeGhostMat)
                        {
                            mats[mi] = activeGhostMat;
                            needsSwap = true;
                        }
                    }
                    if (needsSwap) r.sharedMaterials = mats;
                }
            }

            if (_ghostHoloRenderers.Count > 0)
            {
                if (_ghostHoloMpb == null)
                    _ghostHoloMpb = new MaterialPropertyBlock();
                float holoGlow = 0.85f + 0.25f * (0.5f + 0.5f * pulseWave);
                Color holoEmission = new Color(baseCol.r * holoGlow, baseCol.g * holoGlow, baseCol.b * holoGlow, 1f);
                for (int hi = 0; hi < _ghostHoloRenderers.Count; hi++)
                {
                    var entry = _ghostHoloRenderers[hi];
                    if (entry == null || entry.Renderer == null) continue;
                    bool fallbackDirty = false;
                    for (int mi = 0; mi < entry.SharedMaterials.Length; mi++)
                    {
                        if (entry.IsFallbackSlot[mi])
                        {
                            if (reasonChanged && entry.SharedMaterials[mi] != activeGhostMat)
                            {
                                entry.SharedMaterials[mi] = activeGhostMat;
                                fallbackDirty = true;
                            }
                            continue;
                        }

                        entry.Renderer.GetPropertyBlock(_ghostHoloMpb, mi);
                        float origAlpha = entry.BaseAlpha[mi];
                        float slotAlpha = (origAlpha > 0.01f && origAlpha < 0.99f)
                            ? Mathf.Clamp01(origAlpha + 0.08f * pulseWave)
                            : pulseAlpha;
                        Color slotTint = new Color(baseCol.r, baseCol.g, baseCol.b, slotAlpha);
                        if (entry.HasBaseColor[mi]) _ghostHoloMpb.SetColor("_BaseColor", slotTint);
                        if (entry.HasColor[mi]) _ghostHoloMpb.SetColor("_Color", slotTint);
                        if (entry.HasTintColor[mi]) _ghostHoloMpb.SetColor("_TintColor", slotTint);
                        if (entry.HasEmissionColor[mi]) _ghostHoloMpb.SetColor("_EmissionColor", holoEmission);
                        entry.Renderer.SetPropertyBlock(_ghostHoloMpb, mi);
                    }
                    if (fallbackDirty)
                        entry.Renderer.sharedMaterials = entry.SharedMaterials;
                }
            }
            _lastGhostReason = eval.OverallReason;
            _hasLastGhostReason = true;

            // 3. Aneis 3D de alcance nitidos (256x256 AA): ciano/esmeralda quando valido, carmesim/ambar quando invalido
            bool isWarningReason = eval.OverallReason == SquadPlacementFailReason.FogUnexplored
                || eval.OverallReason == SquadPlacementFailReason.TooCloseToMineralLine;
            Color attackRingCol = eval.CanPlace
                ? RingAttackValidColor
                : (isWarningReason ? RingWarningAmber : RingInvalidCrimson);
            Color splashRingCol = eval.CanPlace
                ? RingSplashValidColor
                : (isWarningReason ? RingWarningSplashAmber : RingInvalidSplashCrimson);
            Color auraRingCol = eval.CanPlace
                ? RingAuraValidColor
                : (isWarningReason ? RingWarningAuraAmber : RingInvalidAuraCrimson);
            float ringAlphaShift = 0.06f * pulseWave;
            ApplyMatColor(_ringAttackMat, new Color(attackRingCol.r, attackRingCol.g, attackRingCol.b, Mathf.Clamp01(attackRingCol.a + ringAlphaShift)));
            ApplyMatColor(_ringSplashMat, new Color(splashRingCol.r, splashRingCol.g, splashRingCol.b, Mathf.Clamp01(splashRingCol.a + ringAlphaShift)));
            ApplyMatColor(_ringAuraMat, new Color(auraRingCol.r, auraRingCol.g, auraRingCol.b, Mathf.Clamp01(auraRingCol.a + ringAlphaShift)));

            SyncPreviewRing(_ringAttackGo, centerWorld, eval.AttackRange, 0.065f);
            SyncPreviewRing(_ringSplashGo, centerWorld, eval.SplashRadius, 0.070f);
            SyncPreviewRing(_ringAuraGo, centerWorld, eval.AuraOrGatherRadius, 0.060f);

            // 4. Linhas 3D de vinculo para ResourceLinks proximos
            SyncResourceLinkLines(centerWorld, eval.ResourceLinks);

            // 5. Dica central detalhada com motivo exato e custo (predios nunca exibem Organica)
            if (_hud != null)
            {
                string costStr = d.CostMetals > 0
                    ? ConquestLocalization.Format("ghost.cost_both", "{0} Minerais, {1} Metais", "{0} Minerals, {1} Metals", d.CostMinerals, d.CostMetals)
                    : ConquestLocalization.Format("ghost.cost_minerals", "{0} Minerais", "{0} Minerals", d.CostMinerals);
                if (eval.CanPlace)
                {
                    _hud.SetCenterHint(ConquestLocalization.Format(
                        "ghost.place_ok",
                        "{0} ({1}) - Clique esquerdo confirma | Shift encadeia fila | Botão direito cancela",
                        "{0} ({1}) - Left-click confirms | Shift queues | Right-click cancels",
                        d.NamePt, costStr));
                }
                else
                {
                    string reasonText = LocalizedPlacementFailReason(eval.OverallReason);
                    _hud.SetCenterHint(ConquestLocalization.Format(
                        "ghost.place_blocked",
                        "{0} ({1}) - BLOQUEADO: {2}",
                        "{0} ({1}) - BLOCKED: {2}",
                        d.NamePt, costStr, reasonText));
                }
            }
        }

        private static void SyncPreviewRing(GameObject ringGo, Vector3 centerWorld, float radius, float y)
        {
            if (ringGo == null) return;
            bool show = radius > 0.25f;
            if (ringGo.activeSelf != show) ringGo.SetActive(show);
            if (!show) return;
            ringGo.transform.position = new Vector3(centerWorld.x, y, centerWorld.z);
            float diameter = (radius * 2f) / RangeRingCenterRadius;
            ringGo.transform.localScale = new Vector3(diameter, diameter, 1f);
        }

        private void SyncResourceLinkLines(Vector3 originWorld, List<Vec2> links)
        {
            int count = links != null ? links.Count : 0;
            while (_resourceLinkLines.Count < count)
            {
                var go = new GameObject("GhostResourceLink_" + _resourceLinkLines.Count);
                go.transform.SetParent(_world, false);
                var lr = go.AddComponent<LineRenderer>();
                lr.positionCount = 2;
                lr.startWidth = 0.22f;
                lr.endWidth = 0.14f;
                lr.useWorldSpace = true;
                lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                lr.receiveShadows = false;
                lr.sharedMaterial = _resourceLinkMat;
                lr.startColor = new Color(0.28f, 0.96f, 1f, 0.95f);
                lr.endColor = new Color(1f, 0.86f, 0.34f, 0.88f);
                SetLayerRecursive(go, WorldLayer);
                _resourceLinkLines.Add(lr);
            }

            for (int i = 0; i < _resourceLinkLines.Count; i++)
            {
                var lr = _resourceLinkLines[i];
                if (lr == null) continue;
                bool active = i < count;
                if (lr.gameObject.activeSelf != active) lr.gameObject.SetActive(active);
                if (!active) continue;
                var lp = links[i];
                lr.SetPosition(0, new Vector3(originWorld.x, 0.45f, originWorld.z));
                lr.SetPosition(1, new Vector3(lp.X, 0.55f, lp.Z));
            }
        }

        private void SetGhostGroupVisible(bool visible)
        {
            if (_ghost != null && _ghost.activeSelf != visible) _ghost.SetActive(visible);
            for (int i = 0; i < _ghostTiles.Count; i++)
                if (_ghostTiles[i] != null && _ghostTiles[i].activeSelf != visible) _ghostTiles[i].SetActive(visible);
            if (!visible)
            {
                if (_ringAttackGo != null) _ringAttackGo.SetActive(false);
                if (_ringSplashGo != null) _ringSplashGo.SetActive(false);
                if (_ringAuraGo != null) _ringAuraGo.SetActive(false);
                for (int i = 0; i < _resourceLinkLines.Count; i++)
                    if (_resourceLinkLines[i] != null) _resourceLinkLines[i].gameObject.SetActive(false);
            }
        }

        private void DestroyGhost()
        {
            _ghostCanPlace = false;
            if (_ghost != null) SquadVisualKit.SafeDestroy(_ghost);
            _ghost = null;
            _ghostId = null;
            _ghostRenderers.Clear();
            _ghostHoloRenderers.Clear();
            for (int i = 0; i < _ghostHoloOwnedMats.Count; i++)
            {
                if (_ghostHoloOwnedMats[i] != null)
                    SquadVisualKit.SafeDestroy(_ghostHoloOwnedMats[i]);
            }
            _ghostHoloOwnedMats.Clear();
            _hasLastGhostReason = false;

            foreach (var t in _ghostTiles) if (t != null) SquadVisualKit.SafeDestroy(t);
            _ghostTiles.Clear();

            if (_ringAttackGo != null) { SquadVisualKit.SafeDestroy(_ringAttackGo); _ringAttackGo = null; }
            if (_ringSplashGo != null) { SquadVisualKit.SafeDestroy(_ringSplashGo); _ringSplashGo = null; }
            if (_ringAuraGo != null) { SquadVisualKit.SafeDestroy(_ringAuraGo); _ringAuraGo = null; }

            foreach (var lr in _resourceLinkLines) if (lr != null) SquadVisualKit.SafeDestroy(lr.gameObject);
            _resourceLinkLines.Clear();
        }

        // ── Marcadores numerados 3D para fila Shift de obras pendentes ──────

        private sealed class ShiftMarkerView
        {
            public GameObject Root;
            public Transform Pad;
            public Transform LabelTr;
            public Transform BadgeTr;
            public TextMesh Label;
        }

        private readonly List<ShiftMarkerView> _shiftQueueMarkerViews = new List<ShiftMarkerView>();
        private readonly List<(Vec2 pos, int fp, int index)> _pendingBuildScratch = new List<(Vec2, int, int)>();
        private bool _queuedBuildMarkersDirty = true;
        private int _lastQueuedBuildSignature = int.MinValue;
        private float _queuedBuildCheckTimer;

        private void MarkQueuedBuildMarkersDirty()
        {
            _queuedBuildMarkersDirty = true;
        }

        private int ComputeQueuedBuildSignature()
        {
            if (Sim == null || Sim.Entities == null) return 0;
            unchecked
            {
                int hash = 17;
                for (int i = 0; i < Sim.Entities.Count; i++)
                {
                    var e = Sim.Entities[i];
                    if (e == null || !e.Alive || e.Faction != Human || !e.IsWorker) continue;
                    if (e.Order.Type == SquadOrderType.Build)
                    {
                        hash = hash * 31 + e.Id;
                        hash = hash * 31 + Mathf.RoundToInt(e.Order.Point.X * 10f);
                        hash = hash * 31 + Mathf.RoundToInt(e.Order.Point.Z * 10f);
                        hash = hash * 31 + (e.Order.BuildingId != null ? e.Order.BuildingId.GetHashCode() : 0);
                    }
                    for (int qi = 0; qi < e.Queue.Count; qi++)
                    {
                        var q = e.Queue[qi];
                        if (q.Type != SquadOrderType.Build) continue;
                        hash = hash * 31 + e.Id + qi * 13;
                        hash = hash * 31 + Mathf.RoundToInt(q.Point.X * 10f);
                        hash = hash * 31 + Mathf.RoundToInt(q.Point.Z * 10f);
                        hash = hash * 31 + (q.BuildingId != null ? q.BuildingId.GetHashCode() : 0);
                    }
                }
                return hash;
            }
        }

        private void RefreshQueuedBuildMarkers(bool force = false)
        {
            if (ShouldHidePlacementGhost())
            {
                HideGhostForSuppressedState();
                if (_ended) SetShiftMarkersVisible(false);
                return;
            }
            if (Sim == null || _world == null) return;

            if (!force && !_queuedBuildMarkersDirty)
            {
                _queuedBuildCheckTimer -= Time.unscaledDeltaTime;
                if (_queuedBuildCheckTimer > 0f)
                {
                    UpdateShiftMarkerBillboards();
                    return;
                }
            }
            _queuedBuildCheckTimer = 0.2f;

            int sig = ComputeQueuedBuildSignature();
            if (!force && !_queuedBuildMarkersDirty && sig == _lastQueuedBuildSignature)
            {
                UpdateShiftMarkerBillboards();
                return;
            }
            _queuedBuildMarkersDirty = false;
            _lastQueuedBuildSignature = sig;

            EnsureGhostMaterials();
            _pendingBuildScratch.Clear();
            int idx = 1;
            for (int i = 0; i < Sim.Entities.Count; i++)
            {
                var e = Sim.Entities[i];
                if (e == null || !e.Alive || e.Faction != Human || !e.IsWorker) continue;
                if (e.Order.Type == SquadOrderType.Build)
                {
                    var def = SquadCatalog.Building(e.Order.BuildingId);
                    _pendingBuildScratch.Add((e.Order.Point, def != null ? def.FootprintTiles : 2, idx++));
                }
                for (int qi = 0; qi < e.Queue.Count; qi++)
                {
                    var q = e.Queue[qi];
                    if (q.Type != SquadOrderType.Build) continue;
                    var def = SquadCatalog.Building(q.BuildingId);
                    _pendingBuildScratch.Add((q.Point, def != null ? def.FootprintTiles : 2, idx++));
                }
            }

            while (_shiftQueueMarkerViews.Count < _pendingBuildScratch.Count)
            {
                var root = new GameObject("ShiftBuildMarker_" + _shiftQueueMarkerViews.Count);
                root.transform.SetParent(_world, false);
                var pad = SquadVisualKit.GroundQuad("Pad", root.transform, 1f, _shiftMarkerMat, 0.09f);
                var lblGo = new GameObject("NumLabel");
                lblGo.transform.SetParent(root.transform, false);
                lblGo.transform.localPosition = new Vector3(0f, 1.35f, 0f);
                var tm = lblGo.AddComponent<TextMesh>();
                tm.anchor = TextAnchor.MiddleCenter;
                tm.alignment = TextAlignment.Center;
                tm.fontSize = 48;
                tm.fontStyle = FontStyle.Bold;
                tm.characterSize = 0.22f;
                tm.color = new Color(0.98f, 0.96f, 0.90f, 1f);
                Font digitFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                if (digitFont == null) digitFont = Resources.GetBuiltinResource<Font>("Arial.ttf");
                if (digitFont != null)
                {
                    tm.font = digitFont;
                    digitFont.RequestCharactersInTexture("0123456789", tm.fontSize, tm.fontStyle);
                }
                var textMr = lblGo.GetComponent<MeshRenderer>();
                if (textMr != null)
                {
                    textMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    textMr.receiveShadows = false;
                    var srcTextMat = textMr.sharedMaterial;
                    if (_shiftTextMat == null && srcTextMat != null && srcTextMat.shader != null && !InteractableVisualGuard.IsErrorShader(srcTextMat.shader))
                    {
                        _shiftTextMat = new Material(srcTextMat) { name = "GhostShiftTextOwned" };
                        _shiftTextMat.renderQueue = 3000 + ShiftTextQueueOffset;
                    }
                    else if (_shiftTextMat != null && srcTextMat != null && srcTextMat.mainTexture != null && _shiftTextMat.mainTexture == null)
                    {
                        _shiftTextMat.mainTexture = srcTextMat.mainTexture;
                    }
                    if (_shiftTextMat != null)
                        textMr.sharedMaterial = _shiftTextMat;
                }

                // Pilula escura de obsidiana com borda dourada atras do numero (local +Z afasta da camera).
                var badgeGo = SquadVisualKit.CreateQuadObject(
                    "NumBadge",
                    lblGo.transform,
                    new Vector3(0f, 0f, 0.05f),
                    Quaternion.identity,
                    new Vector3(1.18f, 1.15f, 1f),
                    _shiftBadgeMat,
                    castShadows: false,
                    receiveShadows: false);

                SetLayerRecursive(root, WorldLayer);
                _shiftQueueMarkerViews.Add(new ShiftMarkerView
                {
                    Root = root,
                    Pad = pad.transform,
                    LabelTr = lblGo.transform,
                    BadgeTr = badgeGo.transform,
                    Label = tm
                });
            }

            Quaternion camRot = (_cam != null && _cam.Cam != null) ? _cam.Cam.transform.rotation : Quaternion.identity;
            for (int i = 0; i < _shiftQueueMarkerViews.Count; i++)
            {
                var mv = _shiftQueueMarkerViews[i];
                if (mv == null || mv.Root == null) continue;
                bool active = i < _pendingBuildScratch.Count;
                if (mv.Root.activeSelf != active) mv.Root.SetActive(active);
                if (!active) continue;
                var item = _pendingBuildScratch[i];
                mv.Root.transform.position = new Vector3(item.pos.X, 0f, item.pos.Z);
                if (mv.Pad != null)
                {
                    float sz = item.fp * SquadGrid.TileSize * 0.96f;
                    mv.Pad.localScale = new Vector3(sz, sz, 1f);
                }
                if (mv.Label != null) mv.Label.text = item.index.ToString();
                if (mv.BadgeTr != null)
                {
                    float badgeW = item.index >= 100 ? 2.05f : (item.index >= 10 ? 1.60f : 1.18f);
                    mv.BadgeTr.localScale = new Vector3(badgeW, 1.15f, 1f);
                }
                if (mv.LabelTr != null && _cam != null && _cam.Cam != null)
                    mv.LabelTr.rotation = camRot;
            }
        }

        private void UpdateShiftMarkerBillboards()
        {
            if (_cam == null || _cam.Cam == null || _shiftQueueMarkerViews.Count == 0) return;
            Quaternion camRot = _cam.Cam.transform.rotation;
            for (int i = 0; i < _shiftQueueMarkerViews.Count; i++)
            {
                var mv = _shiftQueueMarkerViews[i];
                if (mv != null && mv.Root != null && mv.Root.activeSelf && mv.LabelTr != null)
                    mv.LabelTr.rotation = camRot;
            }
        }

        private void SetShiftMarkersVisible(bool visible)
        {
            for (int i = 0; i < _shiftQueueMarkerViews.Count; i++)
            {
                var mv = _shiftQueueMarkerViews[i];
                if (mv != null && mv.Root != null && mv.Root.activeSelf != visible)
                    mv.Root.SetActive(visible);
            }
        }

        // ── Feixe 3D de Rally Point (predio selecionado -> RallyPoint) ───────

        private void UpdateRallyBeam()
        {
            if (ShouldHidePlacementGhost())
            {
                HideGhostForSuppressedState();
                if (_ended && _rallyBeam != null && _rallyBeam.gameObject.activeSelf)
                    _rallyBeam.gameObject.SetActive(false);
                return;
            }
            if (Sim == null || _world == null || ActiveSelection == null)
            {
                if (_rallyBeam != null && _rallyBeam.gameObject.activeSelf) _rallyBeam.gameObject.SetActive(false);
                return;
            }
            var prim = ActiveSelection.Primary(Sim, _subgroup);
            bool show = prim != null && prim.Alive && prim.IsBuilding && prim.Faction == Human && prim.HasRally && prim.Building.Trains.Length > 0;
            if (!show)
            {
                if (_rallyBeam != null && _rallyBeam.gameObject.activeSelf) _rallyBeam.gameObject.SetActive(false);
                return;
            }
            EnsureGhostMaterials();
            if (_rallyBeam == null)
            {
                var go = new GameObject("RallyPointBeam");
                go.transform.SetParent(_world, false);
                _rallyBeam = go.AddComponent<LineRenderer>();
                _rallyBeam.positionCount = 12;
                _rallyBeam.startWidth = 0.24f;
                _rallyBeam.endWidth = 0.14f;
                _rallyBeam.useWorldSpace = true;
                _rallyBeam.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _rallyBeam.receiveShadows = false;
                _rallyBeam.sharedMaterial = _rallyBeamMat;
                _rallyBeam.startColor = new Color(0.32f, 0.94f, 1f, 0.90f);
                _rallyBeam.endColor = new Color(1f, 0.86f, 0.34f, 0.95f);
                SetLayerRecursive(go, WorldLayer);
            }
            if (!_rallyBeam.gameObject.activeSelf) _rallyBeam.gameObject.SetActive(true);
            Vector3 from = new Vector3(prim.Pos.X, 1.3f, prim.Pos.Z);
            Vector3 to = new Vector3(prim.RallyPoint.X, 0.55f, prim.RallyPoint.Z);
            float dist = Vector3.Distance(from, to);
            float pulse = 0.5f + 0.5f * Mathf.Sin(_ghostAnimTime * 4.5f);
            float arcH = Mathf.Clamp(dist * 0.12f, 0.8f, 3.8f) + pulse * 0.22f;
            float phase = _ghostAnimTime * 2.2f;
            int segs = _rallyBeam.positionCount;
            for (int i = 0; i < segs; i++)
            {
                float t = i / (float)(segs - 1);
                Vector3 pt = Vector3.Lerp(from, to, t);
                float ripple = Mathf.Sin((t * 3f - phase) * Mathf.PI) * 0.12f * Mathf.Sin(t * Mathf.PI);
                pt.y += Mathf.Sin(t * Mathf.PI) * arcH + ripple;
                _rallyBeam.SetPosition(i, pt);
            }
            float wPulse = 0.88f + 0.22f * pulse;
            _rallyBeam.startWidth = 0.24f * wPulse;
            _rallyBeam.endWidth = 0.14f * (1.15f - 0.18f * pulse);
            if (_rallyBeamMat != null)
            {
                Color beamCol = new Color(
                    Mathf.Lerp(0.85f, 1.0f, pulse),
                    Mathf.Lerp(0.76f, 0.92f, pulse),
                    Mathf.Lerp(0.28f, 0.55f, pulse),
                    Mathf.Lerp(0.68f, 0.96f, pulse));
                if (_rallyBeamMat.HasProperty("_BaseColor")) _rallyBeamMat.SetColor("_BaseColor", beamCol);
                _rallyBeamMat.color = beamCol;
            }
            if (_rallyMarker != null && _rallyMarker.activeSelf)
            {
                Vector3 cur = _rallyMarker.transform.position;
                if (Mathf.Abs(cur.x - prim.RallyPoint.X) > 0.0001f || Mathf.Abs(cur.z - prim.RallyPoint.Z) > 0.0001f)
                    _rallyMarker.transform.position = new Vector3(prim.RallyPoint.X, cur.y, prim.RallyPoint.Z);

                var bobTarget = ResolveRallyMarkerBobTarget();
                if (bobTarget != null)
                {
                    float parentScaleY = Mathf.Max(0.01f, Mathf.Abs(_rallyMarker.transform.localScale.y));
                    float bobOffsetLocal = (0.08f * pulse) / parentScaleY;
                    bobTarget.localPosition = new Vector3(
                        _rallyMarkerBobBaseLocalPos.x,
                        _rallyMarkerBobBaseLocalPos.y + bobOffsetLocal,
                        _rallyMarkerBobBaseLocalPos.z);
                    bobTarget.localRotation = Quaternion.Euler(0f, _ghostAnimTime * 68f, 0f) * _rallyMarkerBobBaseLocalRot;
                }
            }
        }

        private Transform ResolveRallyMarkerBobTarget()
        {
            if (_rallyMarker == null)
            {
                _cachedRallyMarkerRoot = null;
                _rallyMarkerBobTarget = null;
                return null;
            }

            if (_rallyMarker == _cachedRallyMarkerRoot && _rallyMarkerBobTarget != null)
                return _rallyMarkerBobTarget;

            _cachedRallyMarkerRoot = _rallyMarker;
            _rallyMarkerBobTarget = null;

            Transform rootTr = _rallyMarker.transform;
            Transform existingRig = rootTr.Find("RallyBobRig");
            if (existingRig != null)
            {
                _rallyMarkerBobTarget = existingRig;
                _rallyMarkerBobBaseLocalPos = Vector3.zero;
                _rallyMarkerBobBaseLocalRot = Quaternion.identity;
                return _rallyMarkerBobTarget;
            }

            var rigGo = new GameObject("RallyBobRig");
            rigGo.transform.SetParent(rootTr, false);
            rigGo.transform.localPosition = Vector3.zero;
            rigGo.transform.localRotation = Quaternion.identity;
            rigGo.transform.localScale = Vector3.one;
            rigGo.layer = WorldLayer;

            // Move filhos existentes para o rig dedicado para nao brigar com Controller.cs no y=0 da raiz.
            int childCount = rootTr.childCount;
            var toMove = new List<Transform>(childCount);
            for (int i = 0; i < childCount; i++)
            {
                var ch = rootTr.GetChild(i);
                if (ch != rigGo.transform)
                    toMove.Add(ch);
            }
            for (int i = 0; i < toMove.Count; i++)
                toMove[i].SetParent(rigGo.transform, false);

            // Marcador fallback tem MeshFilter/MeshRenderer direto na raiz: espelha no filho e oculta a raiz.
            var rootMf = _rallyMarker.GetComponent<MeshFilter>();
            var rootMr = _rallyMarker.GetComponent<MeshRenderer>();
            if (rootMf != null && rootMr != null && rootMr.enabled && rootMf.sharedMesh != null)
            {
                var meshGo = new GameObject("RallyBobMesh");
                meshGo.transform.SetParent(rigGo.transform, false);
                meshGo.transform.localPosition = Vector3.zero;
                meshGo.transform.localRotation = Quaternion.identity;
                meshGo.transform.localScale = Vector3.one;
                meshGo.layer = WorldLayer;
                var mf = meshGo.AddComponent<MeshFilter>();
                mf.sharedMesh = rootMf.sharedMesh;
                var mr = meshGo.AddComponent<MeshRenderer>();
                mr.sharedMaterials = rootMr.sharedMaterials;
                mr.shadowCastingMode = rootMr.shadowCastingMode;
                mr.receiveShadows = rootMr.receiveShadows;
                rootMr.enabled = false;
            }

            _rallyMarkerBobTarget = rigGo.transform;
            _rallyMarkerBobBaseLocalPos = Vector3.zero;
            _rallyMarkerBobBaseLocalRot = Quaternion.identity;
            return _rallyMarkerBobTarget;
        }

        // ── Retícula 3D de alvo para Mode.Target ────────────────────────────

        private void UpdateTargetReticle(Vector3? ground)
        {
            if (!ground.HasValue || Sim == null || _world == null)
            {
                SetTargetReticleVisible(false);
                return;
            }

            EnsureGhostMaterials();
            if (_targetReticleGo == null)
            {
                _targetReticleGo = SquadVisualKit.GroundQuad("TargetReticleOuter", _world, 1f, _targetReticleMat, 0.080f);
                SetLayerRecursive(_targetReticleGo, WorldLayer);
            }
            if (_targetReticleInnerGo == null)
            {
                _targetReticleInnerGo = SquadVisualKit.GroundQuad("TargetReticleInner", _world, 1f, _targetReticleInnerMat, 0.085f);
                SetLayerRecursive(_targetReticleInnerGo, WorldLayer);
            }

            ResolveTargetReticleVisual(out Color outerCol, out Color innerCol, out float outerRadius, out float innerRadius);
            float pulse = 1f + 0.06f * Mathf.Sin(_ghostAnimTime * 7.0f);
            float innerPulse = 1f - 0.08f * Mathf.Sin(_ghostAnimTime * 7.0f);

            Vector3 pos = ground.Value;
            _targetReticleGo.SetActive(true);
            _targetReticleGo.transform.position = new Vector3(pos.x, 0.080f, pos.z);
            float outerDiam = Mathf.Max(1.6f, outerRadius * 2f) * pulse;
            _targetReticleGo.transform.localScale = new Vector3(outerDiam, outerDiam, 1f);
            ApplyMatColor(_targetReticleMat, new Color(outerCol.r, outerCol.g, outerCol.b, Mathf.Clamp01(0.76f + 0.16f * Mathf.Sin(_ghostAnimTime * 7.0f))));

            _targetReticleInnerGo.SetActive(true);
            _targetReticleInnerGo.transform.position = new Vector3(pos.x, 0.085f, pos.z);
            float innerDiam = Mathf.Max(0.9f, innerRadius * 2f) * innerPulse;
            _targetReticleInnerGo.transform.localScale = new Vector3(innerDiam, innerDiam, 1f);
            ApplyMatColor(_targetReticleInnerMat, new Color(innerCol.r, innerCol.g, innerCol.b, 0.85f));
        }

        private void ResolveTargetReticleVisual(out Color outerCol, out Color innerCol, out float outerRadius, out float innerRadius)
        {
            switch (_targetKind)
            {
                case TargetKind.OrbitalStrike:
                    outerCol = new Color(0.32f, 0.96f, 1.0f);
                    innerCol = new Color(1.0f, 0.88f, 0.36f);
                    outerRadius = SquadBattleSim.OrbitalStrikeRadius;
                    innerRadius = Mathf.Max(1.4f, SquadBattleSim.OrbitalStrikeRadius * 0.34f);
                    return;
                case TargetKind.AttackMove:
                    outerCol = new Color(1.0f, 0.28f, 0.28f);
                    innerCol = new Color(1.0f, 0.72f, 0.30f);
                    outerRadius = 2.4f;
                    innerRadius = 1.0f;
                    return;
                case TargetKind.Patrol:
                    outerCol = new Color(0.42f, 0.80f, 1.0f);
                    innerCol = new Color(0.82f, 0.94f, 1.0f);
                    outerRadius = 2.2f;
                    innerRadius = 0.95f;
                    return;
                case TargetKind.Repair:
                    outerCol = new Color(0.28f, 0.96f, 0.72f);
                    innerCol = new Color(0.84f, 1.0f, 0.90f);
                    outerRadius = 2.3f;
                    innerRadius = 1.05f;
                    return;
                case TargetKind.Gather:
                    outerCol = SquadVisualKit.CrystalColor;
                    innerCol = new Color(1.0f, 0.92f, 0.45f);
                    outerRadius = 2.1f;
                    innerRadius = 0.9f;
                    return;
                case TargetKind.Rally:
                    outerCol = new Color(1.0f, 0.84f, 0.34f);
                    innerCol = new Color(0.36f, 0.94f, 1.0f);
                    outerRadius = 2.4f;
                    innerRadius = 1.0f;
                    return;
                case TargetKind.Cast:
                {
                    float r = 2.6f;
                    var caster = Sim != null ? Sim.GetAlive(_castHeroId) : null;
                    if (caster != null)
                    {
                        var ab = Sim.GetAbilityAtSlot(caster, _castSlot);
                        if (ab != null && ab.Radius > 0.25f) r = ab.Radius;
                    }
                    outerCol = new Color(0.82f, 0.42f, 1.0f);
                    innerCol = new Color(0.40f, 0.96f, 1.0f);
                    outerRadius = r;
                    innerRadius = Mathf.Max(0.9f, r * 0.35f);
                    return;
                }
                case TargetKind.Move:
                default:
                    outerCol = new Color(0.34f, 1.0f, 0.52f);
                    innerCol = new Color(0.82f, 1.0f, 0.88f);
                    outerRadius = 1.9f;
                    innerRadius = 0.8f;
                    return;
            }
        }

        private void SetTargetReticleVisible(bool visible)
        {
            if (_targetReticleGo != null && _targetReticleGo.activeSelf != visible)
                _targetReticleGo.SetActive(visible);
            if (_targetReticleInnerGo != null && _targetReticleInnerGo.activeSelf != visible)
                _targetReticleInnerGo.SetActive(visible);
        }

        private void DestroyTargetReticle()
        {
            if (_targetReticleGo != null) { SquadVisualKit.SafeDestroy(_targetReticleGo); _targetReticleGo = null; }
            if (_targetReticleInnerGo != null) { SquadVisualKit.SafeDestroy(_targetReticleInnerGo); _targetReticleInnerGo = null; }
        }

        private void DestroyPlacementVisuals()
        {
            DestroyGhost();
            DestroyTargetReticle();
            for (int i = 0; i < _shiftQueueMarkerViews.Count; i++)
            {
                var mv = _shiftQueueMarkerViews[i];
                if (mv != null && mv.Root != null) SquadVisualKit.SafeDestroy(mv.Root);
            }
            _shiftQueueMarkerViews.Clear();
            _pendingBuildScratch.Clear();
            _queuedBuildMarkersDirty = true;
            _lastQueuedBuildSignature = int.MinValue;
            if (_rallyBeam != null) { SquadVisualKit.SafeDestroy(_rallyBeam.gameObject); _rallyBeam = null; }
            _cachedRallyMarkerRoot = null;
            _rallyMarkerBobTarget = null;
            _ghostCanPlace = false;

            DestroyOwnedMat(ref _ghostOkMat);
            DestroyOwnedMat(ref _ghostCrimsonMat);
            DestroyOwnedMat(ref _ghostAmberMat);
            DestroyOwnedMat(ref _ghostMagentaMat);
            DestroyOwnedMat(ref _ghostPurpleMat);
            DestroyOwnedMat(ref _tileOkMat);
            DestroyOwnedMat(ref _tileCrimsonMat);
            DestroyOwnedMat(ref _tileAmberMat);
            DestroyOwnedMat(ref _tileMagentaMat);
            DestroyOwnedMat(ref _tilePurpleMat);
            DestroyOwnedMat(ref _ringAttackMat);
            DestroyOwnedMat(ref _ringSplashMat);
            DestroyOwnedMat(ref _ringAuraMat);
            DestroyOwnedMat(ref _targetReticleMat);
            DestroyOwnedMat(ref _targetReticleInnerMat);
            DestroyOwnedMat(ref _resourceLinkMat);
            DestroyOwnedMat(ref _rallyBeamMat);
            DestroyOwnedMat(ref _shiftMarkerMat);
            DestroyOwnedMat(ref _shiftBadgeMat);
            DestroyOwnedMat(ref _shiftTextMat);

            DestroyOwnedTex(ref _tileTexOk);
            DestroyOwnedTex(ref _tileTexInvalid);
            DestroyOwnedTex(ref _tileTexAmber);
            DestroyOwnedTex(ref _tileTexEnemy);
            DestroyOwnedTex(ref _tileTexCreep);
            DestroyOwnedTex(ref _rangeRingTex);
            DestroyOwnedTex(ref _shiftPillTex);
        }

        private static void DestroyOwnedMat(ref Material m)
        {
            if (m != null) { SquadVisualKit.SafeDestroy(m); m = null; }
        }

        private static void DestroyOwnedTex(ref Texture2D t)
        {
            if (t != null) { SquadVisualKit.SafeDestroy(t); t = null; }
        }
    }
}
