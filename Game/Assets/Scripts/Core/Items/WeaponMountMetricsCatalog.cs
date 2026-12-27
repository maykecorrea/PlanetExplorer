using System;
using System.Collections.Generic;

namespace PlanetDiscover.Core.Items
{
    /// <summary>Arquétipo oficial de acoplamento em bainha (quadril Hips / costas Spine2 / sem bainha) para todas as 84 armas e escudos.</summary>
    public enum WeaponHolsterArchetype
    {
        NoHolsterFloatingOrGlove = 0,
        HipSword = 1,
        HipCurvedBlade = 2,
        HipDagger = 3,
        HipAxeOrMace = 4,
        HipFanOrWand = 5,
        HipPistol = 6,
        BackGreatswordHiltUp = 7,
        BackPolearmOrHeavy = 8,
        BackRifle = 9,
        BackBow = 10,
        BackShield = 11
    }

    /// <summary>Vetor 3D puro (zero dependência de UnityEngine) em convenção Unity Left-Handed (metros).</summary>
    public readonly struct MountVec3
    {
        public readonly float X;
        public readonly float Y;
        public readonly float Z;

        public MountVec3(float x, float y, float z)
        {
            X = x;
            Y = y;
            Z = z;
        }

        public static MountVec3 Zero => new MountVec3(0f, 0f, 0f);
        public float Magnitude => (float)Math.Sqrt(X * X + Y * Y + Z * Z);
        public bool IsFinite => !float.IsNaN(X) && !float.IsInfinity(X) && !float.IsNaN(Y) && !float.IsInfinity(Y) && !float.IsNaN(Z) && !float.IsInfinity(Z);

        public static MountVec3 operator +(MountVec3 a, MountVec3 b) => new MountVec3(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
        public static MountVec3 operator -(MountVec3 a, MountVec3 b) => new MountVec3(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
        public static MountVec3 operator *(MountVec3 a, float s) => new MountVec3(a.X * s, a.Y * s, a.Z * s);

        public static float Dot(MountVec3 a, MountVec3 b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;

        /// <summary>Produto vetorial compatível com UnityEngine.Vector3.Cross (eixos ortonormais com det = +1).</summary>
        public static MountVec3 Cross(MountVec3 a, MountVec3 b) => new MountVec3(
            a.Y * b.Z - a.Z * b.Y,
            a.Z * b.X - a.X * b.Z,
            a.X * b.Y - a.Y * b.X);

        public MountVec3 Normalized
        {
            get
            {
                float m = Magnitude;
                return m > 1e-6f ? new MountVec3(X / m, Y / m, Z / m) : Zero;
            }
        }

        public override string ToString() => $"({X:0.###}, {Y:0.###}, {Z:0.###})";
    }

    /// <summary>Quatérnion puro compatível bit-a-bit com UnityEngine.Quaternion (Hamilton Rodrigues).</summary>
    public readonly struct MountQuat
    {
        public readonly float X;
        public readonly float Y;
        public readonly float Z;
        public readonly float W;

        public MountQuat(float x, float y, float z, float w)
        {
            X = x;
            Y = y;
            Z = z;
            W = w;
        }

        public static MountQuat Identity => new MountQuat(0f, 0f, 0f, 1f);
        public bool IsFinite => !float.IsNaN(X) && !float.IsInfinity(X) && !float.IsNaN(Y) && !float.IsInfinity(Y) && !float.IsNaN(Z) && !float.IsInfinity(Z) && !float.IsNaN(W) && !float.IsInfinity(W);

        public MountVec3 Rotate(MountVec3 v)
        {
            MountVec3 qv = new MountVec3(X, Y, Z);
            MountVec3 t = MountVec3.Cross(qv, v) * 2f;
            return v + t * W + MountVec3.Cross(qv, t);
        }

        public static MountQuat operator *(MountQuat a, MountQuat b) => new MountQuat(
            a.W * b.X + a.X * b.W + a.Y * b.Z - a.Z * b.Y,
            a.W * b.Y - a.X * b.Z + a.Y * b.W + a.Z * b.X,
            a.W * b.Z + a.X * b.Y - a.Y * b.X + a.Z * b.W,
            a.W * b.W - a.X * b.X - a.Y * b.Y - a.Z * b.Z);

        /// <summary>Constrói um quatérnion SO(3) cujas colunas são (colX, colY, colZ) com det = +1.</summary>
        public static MountQuat FromBasis(MountVec3 colX, MountVec3 colY, MountVec3 colZ)
        {
            float m00 = colX.X, m01 = colY.X, m02 = colZ.X;
            float m10 = colX.Y, m11 = colY.Y, m12 = colZ.Y;
            float m20 = colX.Z, m21 = colY.Z, m22 = colZ.Z;
            float trace = m00 + m11 + m22;
            float x, y, z, w;
            if (trace > 0f)
            {
                float s = (float)Math.Sqrt(trace + 1f) * 2f;
                w = 0.25f * s;
                x = (m21 - m12) / s;
                y = (m02 - m20) / s;
                z = (m10 - m01) / s;
            }
            else if (m00 > m11 && m00 > m22)
            {
                float s = (float)Math.Sqrt(1f + m00 - m11 - m22) * 2f;
                w = (m21 - m12) / s;
                x = 0.25f * s;
                y = (m01 + m10) / s;
                z = (m02 + m20) / s;
            }
            else if (m11 > m22)
            {
                float s = (float)Math.Sqrt(1f + m11 - m00 - m22) * 2f;
                w = (m02 - m20) / s;
                x = (m01 + m10) / s;
                y = 0.25f * s;
                z = (m12 + m21) / s;
            }
            else
            {
                float s = (float)Math.Sqrt(1f + m22 - m00 - m11) * 2f;
                w = (m10 - m01) / s;
                x = (m02 + m20) / s;
                y = (m12 + m21) / s;
                z = 0.25f * s;
            }
            float inv = 1f / (float)Math.Sqrt(x * x + y * y + z * z + w * w);
            return new MountQuat(x * inv, y * inv, z * inv, w * inv);
        }

        /// <summary>Equivalente exato a UnityEngine.Quaternion.Euler(xDeg, yDeg, zDeg) (ordem Z, X, Y).</summary>
        public static MountQuat FromEulerDegrees(float xDeg, float yDeg, float zDeg)
        {
            const float d2r = (float)(Math.PI / 180.0);
            float hx = xDeg * d2r * 0.5f;
            float hy = yDeg * d2r * 0.5f;
            float hz = zDeg * d2r * 0.5f;
            var qx = new MountQuat((float)Math.Sin(hx), 0f, 0f, (float)Math.Cos(hx));
            var qy = new MountQuat(0f, (float)Math.Sin(hy), 0f, (float)Math.Cos(hy));
            var qz = new MountQuat(0f, 0f, (float)Math.Sin(hz), (float)Math.Cos(hz));
            return qy * qx * qz;
        }
    }

    /// <summary>Transformação de acoplamento em metros no espaço local do osso de destino (rootScale = 1.0).</summary>
    public readonly struct MountPoseMeters
    {
        public readonly MountVec3 LocalPositionMeters;
        public readonly MountQuat LocalRotation;
        public readonly float WorldScale;
        public readonly float SurfaceClearanceMeters;
        public readonly float AnchorSurfaceMeters;
        public readonly WeaponHolsterArchetype Archetype;

        public MountPoseMeters(
            MountVec3 localPositionMeters,
            MountQuat localRotation,
            float worldScale,
            float surfaceClearanceMeters,
            float anchorSurfaceMeters,
            WeaponHolsterArchetype archetype)
        {
            LocalPositionMeters = localPositionMeters;
            LocalRotation = localRotation;
            WorldScale = worldScale;
            SurfaceClearanceMeters = surfaceClearanceMeters;
            AnchorSurfaceMeters = anchorSurfaceMeters;
            Archetype = archetype;
        }
    }

    /// <summary>Métricas anatômicas exatas medidas em Blender para cada um dos 48 personagens Mixamo (Unity LH, metros).</summary>
    public sealed class RigHolsterMetrics
    {
        public readonly string RigId;
        public readonly bool IsFemale;
        public readonly float TotalHeightM;
        public readonly float HipsWorldY;
        public readonly float HipHalfX;
        public readonly float HipLeftHalfX;
        public readonly float HipRightHalfX;
        public readonly float HipCenterX;
        public readonly float HipBeltY;
        public readonly float HipFwdZ;
        public readonly float HipBackZ;
        public readonly float ThighHalfX;
        public readonly float Spine2WorldY;
        public readonly float SpineCenterX;
        public readonly float BackDepthZ;
        public readonly float BackDepthZp50;
        public readonly float ShoulderHalfX;
        public readonly float LeftHipSignX;
        public readonly float FwdSignZ;
        public readonly float BackSignZ;
        public readonly float RightSignX;
        public readonly float RightPalmY;
        public readonly float RightPalmInnerZ;
        public readonly float LeftPalmY;
        public readonly float LeftPalmInnerZ;
        public readonly float LeftForearmCenterX;
        public readonly float LeftForearmAttachY;
        public readonly float LeftForearmOuterNegZ;

        public RigHolsterMetrics(
            string rigId, bool isFemale, float totalHeightM, float hipsWorldY,
            float hipHalfX, float hipLeftHalfX, float hipRightHalfX, float hipCenterX,
            float hipBeltY, float hipFwdZ, float hipBackZ, float thighHalfX,
            float spine2WorldY, float spineCenterX, float backDepthZ, float backDepthZp50, float shoulderHalfX,
            float leftHipSignX, float fwdSignZ, float backSignZ, float rightSignX,
            float rightPalmY, float rightPalmInnerZ, float leftPalmY, float leftPalmInnerZ,
            float leftForearmCenterX, float leftForearmAttachY, float leftForearmOuterNegZ)
        {
            RigId = rigId;
            IsFemale = isFemale;
            TotalHeightM = totalHeightM;
            HipsWorldY = hipsWorldY;
            HipHalfX = hipHalfX;
            HipLeftHalfX = hipLeftHalfX;
            HipRightHalfX = hipRightHalfX;
            HipCenterX = hipCenterX;
            HipBeltY = hipBeltY;
            HipFwdZ = hipFwdZ;
            HipBackZ = hipBackZ;
            ThighHalfX = thighHalfX;
            Spine2WorldY = spine2WorldY;
            SpineCenterX = spineCenterX;
            BackDepthZ = backDepthZ;
            BackDepthZp50 = backDepthZp50;
            ShoulderHalfX = shoulderHalfX;
            LeftHipSignX = leftHipSignX;
            FwdSignZ = fwdSignZ;
            BackSignZ = backSignZ;
            RightSignX = rightSignX;
            RightPalmY = rightPalmY;
            RightPalmInnerZ = rightPalmInnerZ;
            LeftPalmY = leftPalmY;
            LeftPalmInnerZ = leftPalmInnerZ;
            LeftForearmCenterX = leftForearmCenterX;
            LeftForearmAttachY = leftForearmAttachY;
            LeftForearmOuterNegZ = leftForearmOuterNegZ;
        }
    }

    /// <summary>Métricas geométricas exatas medidas em Blender para cada uma das 84 armas e escudos (Unity LH, metros).</summary>
    public sealed class WeaponMountMetrics
    {
        public readonly string Key;
        public readonly WeaponHolsterArchetype Archetype;
        public readonly char ThinAxis;
        public readonly float HalfThickness;
        public readonly float HalfThicknessOverall;
        public readonly float MinX, MaxX, MinY, MaxY, MinZ, MaxZ;
        public readonly float CenterX, CenterY, CenterZ;
        public readonly float GripX, GripY, GripZ;
        public readonly float MeasuredGripX, MeasuredGripY, MeasuredGripZ;
        public readonly int CurveSignX;
        public readonly float SagittaX;
        public readonly float TipOffsetFromGripX;
        public readonly int EdgeSignX;
        public readonly bool IsShield;
        public readonly bool IsFirearm;
        public readonly bool IsBow;
        public readonly bool IsInvertedFirearmX;
        public readonly bool IsGlove;
        public readonly bool IsFloatingRelic;
        public readonly bool IsDagger;
        public readonly bool IsPistol;
        public readonly float ShieldScaleMale;
        public readonly float ShieldScaleFemale;
        public readonly float ShieldBackWallDepthMeters;
        public readonly float ShieldForearmYOffsetMeters;
        public readonly int ShieldFrontFaceSignZ;

        public float TotalLength => MaxY - MinY;
        public MountVec3 GripLocal => new MountVec3(GripX, GripY, GripZ);
        public MountVec3 MeasuredGripLocal => new MountVec3(MeasuredGripX, MeasuredGripY, MeasuredGripZ);
        public MountVec3 CenterLocal => new MountVec3(CenterX, CenterY, CenterZ);
        public bool IsBackArchetype =>
            Archetype == WeaponHolsterArchetype.BackGreatswordHiltUp
            || Archetype == WeaponHolsterArchetype.BackPolearmOrHeavy
            || Archetype == WeaponHolsterArchetype.BackRifle
            || Archetype == WeaponHolsterArchetype.BackBow
            || Archetype == WeaponHolsterArchetype.BackShield;
        public bool CanHolster => Archetype != WeaponHolsterArchetype.NoHolsterFloatingOrGlove;

        public WeaponMountMetrics(
            string key, WeaponHolsterArchetype archetype, char thinAxis, float halfThickness, float halfThicknessOverall,
            float minX, float maxX, float minY, float maxY, float minZ, float maxZ,
            float centerX, float centerY, float centerZ,
            float gripX, float gripY, float gripZ, float measuredGripX, float measuredGripY, float measuredGripZ,
            int curveSignX, float sagittaX, float tipOffsetFromGripX, int edgeSignX,
            bool isShield, bool isFirearm, bool isBow, bool isInvertedFirearmX,
            bool isGlove, bool isFloatingRelic, bool isDagger, bool isPistol,
            float shieldScaleMale, float shieldScaleFemale, float shieldBackWallDepthMeters, float shieldForearmYOffsetMeters, int shieldFrontFaceSignZ)
        {
            Key = key;
            Archetype = archetype;
            ThinAxis = thinAxis;
            HalfThickness = halfThickness;
            HalfThicknessOverall = halfThicknessOverall;
            MinX = minX; MaxX = maxX;
            MinY = minY; MaxY = maxY;
            MinZ = minZ; MaxZ = maxZ;
            CenterX = centerX; CenterY = centerY; CenterZ = centerZ;
            GripX = gripX; GripY = gripY; GripZ = gripZ;
            MeasuredGripX = measuredGripX; MeasuredGripY = measuredGripY; MeasuredGripZ = measuredGripZ;
            CurveSignX = curveSignX;
            SagittaX = sagittaX;
            TipOffsetFromGripX = tipOffsetFromGripX;
            EdgeSignX = edgeSignX;
            IsShield = isShield;
            IsFirearm = isFirearm;
            IsBow = isBow;
            IsInvertedFirearmX = isInvertedFirearmX;
            IsGlove = isGlove;
            IsFloatingRelic = isFloatingRelic;
            IsDagger = isDagger;
            IsPistol = isPistol;
            ShieldScaleMale = shieldScaleMale;
            ShieldScaleFemale = shieldScaleFemale;
            ShieldBackWallDepthMeters = shieldBackWallDepthMeters;
            ShieldForearmYOffsetMeters = shieldForearmYOffsetMeters;
            ShieldFrontFaceSignZ = shieldFrontFaceSignZ;
        }
    }

    /// <summary>
    /// Catálogo oficial puro-Core (zero UnityEngine) com medições reais em Blender de TODOS os 48 rigs e 84 armas/escudos
    /// + funções matemáticas determinísticas de bainha de quadril (Hips), bainha dorsal (Spine2) e empunhadura em mão.
    /// Fonte: measure_48_rigs_holster_metrics.py e audit_all_84_weapons_geometry.py.
    /// </summary>
    public static class WeaponMountMetricsCatalog
    {
        public const int ExpectedRigCount = 48;
        public const int ExpectedWeaponCount = 84;
        public const int ExpectedShieldCount = 15;

        public const float HipFlushClearanceMeters = 0.010f;
        public const float BackFlushClearanceMeters = 0.012f;
        public const float HipBeltLiftMeters = 0.030f;
        public const float HipForwardOffsetMeters = 0.020f;
        public const float MinHipTipWorldYMeters = 0.140f;
        public const float MaxHipTipLiftMeters = 0.120f;

        public const float HipSwordSweepBelowHorizDeg = 52f;
        public const float HipCurvedBladeSweepBelowHorizDeg = 50f;
        public const float HipDaggerSweepBelowHorizDeg = 54f;
        public const float HipAxeOrMaceSweepBelowHorizDeg = 55f;
        public const float HipFanOrWandSweepBelowHorizDeg = 52f;
        public const float HipPistolSweepBelowHorizDeg = 76f;

        public const float BackDiagonalAngleDeg = 32f;
        public const float BackBowDiagonalAngleDeg = 26f;
        public const float BackPitchAwayDeg = 4f;
        public const float BackShieldTiltDeg = 8f;
        public const float BackGreatswordGripYOffset = 0.19f;
        public const float BackGreatswordLateralX = 0.10f;
        public const float BackHolsterScaleFactor = 0.96f;

        public const float DaggerScaleMale = 0.70f;
        public const float DaggerScaleFemale = 0.64f;
        public const float StandardWeaponScaleMale = 0.84f;
        public const float StandardWeaponScaleFemale = 0.76f;
        public const float BowScaleMale = 0.92f;
        public const float BowScaleFemale = 0.84f;
        public const float PistolScaleMale = 0.96f;
        public const float PistolScaleFemale = 0.88f;

        private const float Deg2Rad = (float)(Math.PI / 180.0);

        private static readonly Dictionary<string, RigHolsterMetrics> Rigs = new Dictionary<string, RigHolsterMetrics>(StringComparer.OrdinalIgnoreCase)
        {
            { "arcanista_plasma", new RigHolsterMetrics("arcanista_plasma", false, 1.9292f, 0.8731f, 0.2131f, 0.2096f, 0.2154f, 0.0035f, 0.08f, 0.13f, 0.1728f, 0.2288f, 1.2363f, 0.002f, 0.2754f, 0.1741f, 0.3016f, -1f, 1f, -1f, 1f, 0.0458f, 0.034f, 0.0443f, 0.034f, -0.0197f, 0.1466f, 0.0902f) },
            { "atirador_fotons", new RigHolsterMetrics("atirador_fotons", true, 1.9613f, 0.8684f, 0.2405f, 0.2281f, 0.2493f, 0.0105f, 0.02f, 0.1288f, 0.1651f, 0.2557f, 1.2297f, -0.0053f, 0.1865f, 0.1109f, 0.2895f, -1f, 1f, -1f, 1f, 0.0456f, 0.034f, 0.0441f, 0.0238f, 0.0144f, 0.1374f, 0.0663f) },
            { "avatar_f01", new RigHolsterMetrics("avatar_f01", true, 1.7199f, 0.8518f, 0.1788f, 0.1634f, 0.1911f, 0.0092f, 0.035f, 0.0841f, 0.1371f, 0.196f, 1.2061f, 0.0093f, 0.0865f, 0.0672f, 0.1792f, -1f, 1f, -1f, 1f, 0.0447f, 0.018f, 0.0433f, 0.0185f, 0.008f, 0.1346f, 0.0431f) },
            { "avatar_f02", new RigHolsterMetrics("avatar_f02", true, 1.7201f, 0.8518f, 0.1748f, 0.151f, 0.1894f, 0.0221f, 0.08f, 0.0855f, 0.1338f, 0.1838f, 1.2061f, 0.0189f, 0.0907f, 0.0685f, 0.1818f, -1f, 1f, -1f, 1f, 0.0447f, 0.018f, 0.0433f, 0.034f, 0.0207f, 0.1346f, 0.0283f) },
            { "avatar_f03", new RigHolsterMetrics("avatar_f03", true, 1.7201f, 0.8518f, 0.1713f, 0.1699f, 0.173f, 0.001f, 0.08f, 0.1022f, 0.1491f, 0.1869f, 1.2061f, -0.0027f, 0.0901f, 0.0663f, 0.1914f, -1f, 1f, -1f, 1f, 0.0447f, 0.0236f, 0.0433f, 0.0198f, -0.0024f, 0.1346f, 0.0504f) },
            { "avatar_f04", new RigHolsterMetrics("avatar_f04", true, 1.72f, 0.8518f, 0.1772f, 0.1622f, 0.1888f, 0.0133f, 0.08f, 0.0886f, 0.1338f, 0.1851f, 1.2061f, 0.0103f, 0.0853f, 0.061f, 0.1811f, -1f, 1f, -1f, 1f, 0.0447f, 0.018f, 0.0433f, 0.0325f, 0.0195f, 0.1346f, 0.0317f) },
            { "avatar_f05", new RigHolsterMetrics("avatar_f05", true, 1.7199f, 0.8518f, 0.1744f, 0.1701f, 0.1858f, 0.0044f, 0.08f, 0.0843f, 0.1331f, 0.1821f, 1.2061f, 0.0057f, 0.0867f, 0.0602f, 0.1725f, -1f, 1f, -1f, 1f, 0.0447f, 0.018f, 0.0433f, 0.018f, 0.0183f, 0.1346f, 0.0384f) },
            { "avatar_f06", new RigHolsterMetrics("avatar_f06", true, 1.7198f, 0.8518f, 0.1743f, 0.1689f, 0.1822f, 0.0071f, 0.08f, 0.0903f, 0.1364f, 0.1815f, 1.2061f, -0.0006f, 0.0873f, 0.0597f, 0.1862f, -1f, 1f, -1f, 1f, 0.0447f, 0.0206f, 0.0433f, 0.0217f, 0.013f, 0.1346f, 0.036f) },
            { "avatar_f07", new RigHolsterMetrics("avatar_f07", true, 1.7201f, 0.8518f, 0.1726f, 0.176f, 0.1722f, -0.0025f, 0.08f, 0.0902f, 0.1457f, 0.1844f, 1.2061f, -0.0046f, 0.0845f, 0.0613f, 0.1907f, -1f, 1f, -1f, 1f, 0.0447f, 0.0261f, 0.0433f, 0.018f, 0.0258f, 0.1346f, 0.048f) },
            { "avatar_m01", new RigHolsterMetrics("avatar_m01", false, 1.8201f, 0.9184f, 0.1899f, 0.1922f, 0.1879f, -0.0014f, 0.075f, 0.11f, 0.1583f, 0.2055f, 1.3005f, 0.0001f, 0.1381f, 0.1234f, 0.2219f, -1f, 1f, -1f, 1f, 0.0482f, 0.0278f, 0.0466f, 0.0241f, -0.002f, 0.1465f, 0.0589f) },
            { "avatar_m02", new RigHolsterMetrics("avatar_m02", false, 1.8143f, 0.9184f, 0.1926f, 0.1666f, 0.1975f, 0.0143f, 0.03f, 0.1055f, 0.152f, 0.1969f, 1.3005f, 0.004f, 0.1303f, 0.115f, 0.2218f, -1f, 1f, -1f, 1f, 0.0482f, 0.018f, 0.0467f, 0.0216f, 0.0088f, 0.1465f, 0.0393f) },
            { "avatar_m03", new RigHolsterMetrics("avatar_m03", false, 1.8202f, 0.9184f, 0.1884f, 0.1916f, 0.1858f, -0.0011f, 0.055f, 0.1099f, 0.1622f, 0.2075f, 1.3005f, -0.0005f, 0.1394f, 0.1239f, 0.2181f, -1f, 1f, -1f, 1f, 0.0482f, 0.0218f, 0.0467f, 0.018f, 0.0006f, 0.1465f, 0.0632f) },
            { "avatar_m04", new RigHolsterMetrics("avatar_m04", false, 1.8198f, 0.9184f, 0.175f, 0.1693f, 0.1799f, 0.0056f, 0.05f, 0.106f, 0.1551f, 0.1896f, 1.3005f, -0.0016f, 0.1299f, 0.1144f, 0.2197f, -1f, 1f, -1f, 1f, 0.0482f, 0.018f, 0.0466f, 0.018f, 0.0003f, 0.1465f, 0.0558f) },
            { "avatar_m05", new RigHolsterMetrics("avatar_m05", false, 1.8198f, 0.9184f, 0.1926f, 0.1666f, 0.1975f, 0.0143f, 0.03f, 0.1055f, 0.152f, 0.1969f, 1.3005f, 0.004f, 0.1303f, 0.115f, 0.2218f, -1f, 1f, -1f, 1f, 0.0482f, 0.018f, 0.0467f, 0.0216f, 0.0088f, 0.1465f, 0.0393f) },
            { "avatar_m06", new RigHolsterMetrics("avatar_m06", false, 1.8197f, 0.9184f, 0.184f, 0.1595f, 0.188f, 0.0151f, 0.055f, 0.1006f, 0.1554f, 0.1946f, 1.3005f, 0.0023f, 0.1318f, 0.1175f, 0.2194f, -1f, 1f, -1f, 1f, 0.0482f, 0.018f, 0.0466f, 0.034f, -0.0048f, 0.1465f, 0.0352f) },
            { "avatar_m07", new RigHolsterMetrics("avatar_m07", false, 1.82f, 0.9184f, 0.1913f, 0.1567f, 0.1968f, 0.0199f, 0.065f, 0.1055f, 0.1483f, 0.1996f, 1.3005f, 0.0079f, 0.125f, 0.1096f, 0.2237f, -1f, 1f, -1f, 1f, 0.0482f, 0.018f, 0.0466f, 0.034f, 0.0246f, 0.1465f, 0.035f) },
            { "bio_alquimista", new RigHolsterMetrics("bio_alquimista", true, 1.864f, 0.8261f, 0.1913f, 0.1923f, 0.1932f, 0.0019f, 0.07f, 0.1186f, 0.143f, 0.2357f, 1.1698f, 0.0033f, 0.1259f, 0.0509f, 0.262f, -1f, 1f, -1f, 1f, 0.0433f, 0.034f, 0.042f, 0.0278f, 0.0086f, 0.1317f, 0.0516f) },
            { "cavaleiro_vazio", new RigHolsterMetrics("cavaleiro_vazio", false, 1.9751f, 0.8449f, 0.2765f, 0.2619f, 0.3073f, 0f, 0.03f, 0.1648f, 0.2049f, 0.3484f, 1.1964f, 0.002f, 0.1588f, 0.1155f, 0.3144f, -1f, 1f, -1f, 1f, 0.0443f, 0.034f, 0.0429f, 0.034f, 0.013f, 0.1437f, 0.0796f) },
            { "cibermonge", new RigHolsterMetrics("cibermonge", false, 1.8678f, 0.888f, 0.1891f, 0.1875f, 0.1904f, 0.0017f, 0.055f, 0.1359f, 0.1793f, 0.2105f, 1.2575f, 0.0046f, 0.2595f, 0.1439f, 0.2589f, -1f, 1f, -1f, 1f, 0.0499f, 0.034f, 0.0483f, 0.034f, -0.0317f, 0.1631f, 0.0727f) },
            { "corsario_estelar", new RigHolsterMetrics("corsario_estelar", false, 1.8817f, 0.9041f, 0.2649f, 0.1982f, 0.2849f, 0.0351f, 0.08f, 0.1314f, 0.187f, 0.2491f, 1.2802f, -0.0079f, 0.165f, 0.1429f, 0.2889f, -1f, 1f, -1f, 1f, 0.0483f, 0.0279f, 0.0467f, 0.034f, -0.0226f, 0.1468f, 0.067f) },
            { "cronomante_estelar", new RigHolsterMetrics("cronomante_estelar", false, 1.8519f, 0.8449f, 0.2007f, 0.1971f, 0.207f, 0.0033f, 0.03f, 0.1244f, 0.1605f, 0.2443f, 1.1964f, -0.0003f, 0.1633f, 0.1052f, 0.3016f, -1f, 1f, -1f, 1f, 0.0443f, 0.034f, 0.0429f, 0.034f, 0.006f, 0.1353f, 0.0734f) },
            { "emissario", new RigHolsterMetrics("emissario", false, 1.9787f, 0.8355f, 0.2003f, 0.2017f, 0.201f, -0.0024f, 0.035f, 0.1507f, 0.1924f, 0.2319f, 1.1831f, 0.005f, 0.1347f, 0.0768f, 0.2793f, -1f, 1f, -1f, 1f, 0.0438f, 0.0257f, 0.0424f, 0.0217f, 0.029f, 0.1357f, 0.0625f) },
            { "engenheiro_balistico", new RigHolsterMetrics("engenheiro_balistico", false, 1.8538f, 0.9297f, 0.2227f, 0.2111f, 0.2352f, 0.0091f, 0.06f, 0.1499f, 0.182f, 0.2652f, 1.3165f, -0.0185f, 0.2182f, 0.1557f, 0.333f, -1f, 1f, -1f, 1f, 0.0488f, 0.018f, 0.0472f, 0.034f, 0.0016f, 0.1493f, 0.0764f) },
            { "espectro_fase", new RigHolsterMetrics("espectro_fase", false, 1.8917f, 0.859f, 0.2251f, 0.2089f, 0.2271f, 0.008f, 0.08f, 0.1448f, 0.1282f, 0.2283f, 1.2164f, -0.009f, 0.1041f, 0.0737f, 0.2871f, -1f, 1f, -1f, 1f, 0.0451f, 0.034f, 0.0436f, 0.034f, -0.0115f, 0.1383f, 0.052f) },
            { "gemea_celeste", new RigHolsterMetrics("gemea_celeste", true, 1.8781f, 0.888f, 0.2608f, 0.1942f, 0.2929f, 0.036f, 0.065f, 0.1245f, 0.1674f, 0.219f, 1.2575f, 0.0041f, 0.1227f, 0.0847f, 0.253f, -1f, 1f, -1f, 1f, 0.0458f, 0.034f, 0.0443f, 0.034f, 0.017f, 0.1392f, 0.0445f) },
            { "gemeo_abissal", new RigHolsterMetrics("gemeo_abissal", false, 1.9321f, 0.9137f, 0.2362f, 0.2278f, 0.2401f, 0.0045f, 0.08f, 0.1283f, 0.1731f, 0.2634f, 1.2938f, -0.009f, 0.1635f, 0.1291f, 0.3006f, -1f, 1f, -1f, 1f, 0.0479f, 0.034f, 0.0464f, 0.034f, 0.0006f, 0.1471f, 0.0525f) },
            { "hero_female", new RigHolsterMetrics("hero_female", true, 1.7408f, 0.7945f, 0.3f, 0.2971f, 0.3032f, 0.0024f, 0.08f, 0.2526f, 0.2911f, 0.2186f, 1.1251f, -0.0019f, 0.1344f, 0.0625f, 0.1754f, -1f, 1f, -1f, 1f, 0.033f, 0.018f, 0.033f, 0.018f, 0.0006f, 0.148f, 0.0491f) },
            { "hero_male", new RigHolsterMetrics("hero_male", false, 1.8194f, 0.9675f, 0.2022f, 0.1754f, 0.2162f, 0.0174f, 0.04f, 0.1427f, 0.1786f, 0.2402f, 1.37f, -0.0285f, 0.1676f, 0.1408f, 0.2742f, -1f, 1f, -1f, 1f, 0.0525f, 0.0289f, 0.0499f, 0.0314f, -0.0047f, 0.1633f, 0.0569f) },
            { "hibrida_draconica", new RigHolsterMetrics("hibrida_draconica", true, 1.8716f, 0.8848f, 0.2019f, 0.1985f, 0.2103f, 0.0035f, 0.08f, 0.0773f, 0.1492f, 0.1889f, 1.253f, -0.005f, 0.1413f, 0.0815f, 0.2924f, -1f, 1f, -1f, 1f, 0.0448f, 0.018f, 0.0434f, 0.0281f, 0.0238f, 0.1358f, 0.0437f) },
            { "holografico", new RigHolsterMetrics("holografico", false, 1.8103f, 0.8966f, 0.1857f, 0.1856f, 0.1889f, 0.0001f, 0.08f, 0.1027f, 0.1459f, 0.2079f, 1.2695f, 0.0003f, 0.1571f, 0.0984f, 0.2846f, -1f, 1f, -1f, 1f, 0.047f, 0.0277f, 0.0455f, 0.0299f, 0.0112f, 0.1416f, 0.0568f) },
            { "inquisidor_psionico", new RigHolsterMetrics("inquisidor_psionico", false, 1.8937f, 0.9169f, 0.2629f, 0.2598f, 0.267f, 0.0078f, 0.07f, 0.1738f, 0.2103f, 0.2756f, 1.2984f, 0.0063f, 0.153f, 0.1171f, 0.3205f, -1f, 1f, -1f, 1f, 0.0494f, 0.018f, 0.0478f, 0.018f, 0.025f, 0.15f, 0.0907f) },
            { "invocador_cosmico", new RigHolsterMetrics("invocador_cosmico", true, 1.9177f, 0.8707f, 0.3014f, 0.3061f, 0.3005f, 0.0088f, 0.08f, 0.1221f, 0.2084f, 0.3269f, 1.233f, 0.0015f, 0.1684f, 0.1302f, 0.2942f, -1f, 1f, -1f, 1f, 0.0457f, 0.0304f, 0.0442f, 0.034f, 0.0155f, 0.1383f, 0.0382f) },
            { "lancador_orbital", new RigHolsterMetrics("lancador_orbital", false, 1.8343f, 0.8308f, 0.2401f, 0.2429f, 0.2402f, -0.0004f, 0.045f, 0.1085f, 0.1544f, 0.2321f, 1.1765f, -0.0097f, 0.391f, 0.1017f, 0.2878f, -1f, 1f, -1f, 1f, 0.0436f, 0.034f, 0.0422f, 0.034f, 0.0186f, 0.1313f, 0.0704f) },
            { "luminar", new RigHolsterMetrics("luminar", true, 1.945f, 0.8168f, 0.2128f, 0.2159f, 0.2139f, -0.0005f, 0.08f, 0.1471f, 0.1733f, 0.2098f, 1.1565f, 0.0014f, 0.1233f, 0.0803f, 0.2528f, -1f, 1f, -1f, 1f, 0.0429f, 0.034f, 0.0415f, 0.034f, 0.0687f, 0.1293f, 0.028f) },
            { "mercenario_dimensional", new RigHolsterMetrics("mercenario_dimensional", false, 1.8682f, 0.9169f, 0.1963f, 0.1549f, 0.203f, 0.0235f, 0.08f, 0.1115f, 0.1629f, 0.1914f, 1.2984f, -0.0194f, 0.2029f, 0.1389f, 0.3191f, -1f, 1f, -1f, 1f, 0.0481f, 0.0259f, 0.0466f, 0.034f, -0.0145f, 0.1504f, 0.0774f) },
            { "nucleo_primordial", new RigHolsterMetrics("nucleo_primordial", true, 1.901f, 0.8402f, 0.24f, 0.2138f, 0.2439f, 0.0142f, 0.065f, 0.1087f, 0.2587f, 0.2633f, 1.1898f, -0.0083f, 0.2283f, 0.1468f, 0.3048f, -1f, 1f, -1f, 1f, 0.0441f, 0.018f, 0.0427f, 0.025f, -0.0057f, 0.1354f, 0.0477f) },
            { "oraculo_quantico", new RigHolsterMetrics("oraculo_quantico", true, 1.8445f, 0.8449f, 0.2368f, 0.2315f, 0.251f, 0.0127f, 0.08f, 0.1314f, 0.1504f, 0.3247f, 1.1964f, -0.0002f, 0.0755f, 0.0397f, 0.2548f, -1f, 1f, -1f, 1f, 0.0443f, 0.034f, 0.0429f, 0.0254f, -0.0032f, 0.1348f, 0.0432f) },
            { "paladina_solar", new RigHolsterMetrics("paladina_solar", true, 1.913f, 0.9073f, 0.2496f, 0.2471f, 0.258f, 0.0014f, 0.065f, 0.1467f, 0.1969f, 0.2758f, 1.2847f, 0.0101f, 0.1453f, 0.1173f, 0.2941f, -1f, 1f, -1f, 1f, 0.0484f, 0.018f, 0.0469f, 0.0313f, -0.0169f, 0.1484f, 0.0501f) },
            { "psionico", new RigHolsterMetrics("psionico", false, 1.8838f, 0.8449f, 0.1853f, 0.187f, 0.185f, 0.0004f, 0.08f, 0.1583f, 0.1946f, 0.1948f, 1.1964f, 0.0051f, 0.1668f, 0.1343f, 0.2783f, -1f, 1f, -1f, 1f, 0.0443f, 0.034f, 0.0429f, 0.0215f, -0.0067f, 0.1349f, 0.0529f) },
            { "quebradora_sistemas", new RigHolsterMetrics("quebradora_sistemas", true, 1.8471f, 0.9393f, 0.231f, 0.2264f, 0.2377f, 0.0043f, 0.08f, 0.1033f, 0.1785f, 0.2681f, 1.3301f, 0.0042f, 0.1611f, 0.1282f, 0.2345f, -1f, 1f, -1f, 1f, 0.0541f, 0.034f, 0.0537f, 0.034f, -0.01f, 0.1573f, 0.046f) },
            { "ronin_cristal", new RigHolsterMetrics("ronin_cristal", false, 1.8695f, 0.8543f, 0.2387f, 0.2398f, 0.2407f, 0.0037f, 0.08f, 0.1696f, 0.2049f, 0.2667f, 1.2097f, 0.0085f, 0.1981f, 0.1644f, 0.2964f, -1f, 1f, -1f, 1f, 0.0448f, 0.034f, 0.0434f, 0.034f, -0.0069f, 0.1348f, 0.0705f) },
            { "saqueador", new RigHolsterMetrics("saqueador", true, 1.8318f, 0.8449f, 0.2618f, 0.2159f, 0.2821f, 0.0246f, 0.02f, 0.0935f, 0.1066f, 0.2053f, 1.1964f, 0.0284f, 0.2183f, 0.1138f, 0.2612f, -1f, 1f, -1f, 1f, 0.0443f, 0.034f, 0.0429f, 0.034f, 0.0205f, 0.135f, 0.0369f) },
            { "sintetizador", new RigHolsterMetrics("sintetizador", false, 1.8291f, 0.8449f, 0.1933f, 0.1929f, 0.196f, 0.0005f, 0.08f, 0.1041f, 0.1461f, 0.2171f, 1.1964f, -0.0004f, 0.1495f, 0.0816f, 0.3138f, -1f, 1f, -1f, 1f, 0.0443f, 0.0255f, 0.0429f, 0.0191f, 0.0088f, 0.1373f, 0.0593f) },
            { "sucateiro", new RigHolsterMetrics("sucateiro", false, 1.9316f, 0.8454f, 0.195f, 0.203f, 0.2024f, -0.0009f, 0.02f, 0.1762f, 0.1522f, 0.2099f, 1.1971f, -0.0069f, 0.1039f, 0.0672f, 0.2891f, -1f, 1f, -1f, 1f, 0.0444f, 0.0215f, 0.0429f, 0.034f, 0.009f, 0.1338f, 0.0526f) },
            { "tecela_neon", new RigHolsterMetrics("tecela_neon", true, 1.887f, 0.859f, 0.4512f, 0.458f, 0.4455f, 0.0007f, 0.06f, 0.1551f, 0.2219f, 0.365f, 1.2164f, 0.0201f, 0.0175f, 0.0065f, 0.2506f, -1f, 1f, -1f, 1f, 0.0451f, 0.0259f, 0.0436f, 0.0183f, -0.0651f, 0.1373f, 0.0518f) },
            { "terraformador", new RigHolsterMetrics("terraformador", false, 1.9178f, 0.8543f, 0.2199f, 0.2205f, 0.2201f, 0.0012f, 0.08f, 0.1177f, 0.1671f, 0.2374f, 1.2097f, 0.0016f, 0.1937f, 0.1384f, 0.3034f, -1f, 1f, -1f, 1f, 0.0448f, 0.034f, 0.0434f, 0.0306f, -0.0078f, 0.1378f, 0.1009f) },
            { "valerius_korr", new RigHolsterMetrics("valerius_korr", false, 1.8846f, 0.9265f, 0.3022f, 0.2796f, 0.3142f, 0.019f, 0.08f, 0.2407f, 0.2715f, 0.3208f, 1.312f, 0.0011f, 0.2381f, 0.1606f, 0.3353f, -1f, 1f, -1f, 1f, 0.0503f, 0.034f, 0.0487f, 0.034f, 0.0086f, 0.1534f, 0.0982f) },
            { "vanguarda", new RigHolsterMetrics("vanguarda", false, 1.9127f, 0.8496f, 0.2677f, 0.2627f, 0.2712f, 0.0069f, 0.08f, 0.1637f, 0.201f, 0.2683f, 1.2031f, 0.0037f, 0.2843f, 0.1952f, 0.3116f, -1f, 1f, -1f, 1f, 0.0446f, 0.034f, 0.0432f, 0.034f, -0.0106f, 0.1406f, 0.0788f) },
        };

        private static readonly Dictionary<string, string> RigAliases = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "aelira", "hero_female" },
            { "ally_aelira_anu", "hero_female" },
            { "ally_kael_anu", "hero_male" },
            { "angelica_solis", "paladina_solar" },
            { "aurelia", "paladina_solar" },
            { "aurelia_solis", "paladina_solar" },
            { "dante_ferros", "engenheiro_balistico" },
            { "darian_locke", "corsario_estelar" },
            { "f01", "avatar_f01" },
            { "f02", "avatar_f02" },
            { "f03", "avatar_f03" },
            { "f04", "avatar_f04" },
            { "f05", "avatar_f05" },
            { "f06", "avatar_f06" },
            { "f07", "avatar_f07" },
            { "gemeos_anomalia", "gemeo_abissal" },
            { "grao_arconte_lamina", "valerius_korr" },
            { "grao_arquiteto_lamina", "valerius_korr" },
            { "hero_avatar", "hero_male" },
            { "hero_captain", "hero_male" },
            { "hero_prince_anu", "hero_male" },
            { "hero_princess_anu", "hero_female" },
            { "kael", "hero_male" },
            { "kieran_ashvale", "mercenario_dimensional" },
            { "lucien_vey", "inquisidor_psionico" },
            { "m01", "avatar_m01" },
            { "m02", "avatar_m02" },
            { "m03", "avatar_m03" },
            { "m04", "avatar_m04" },
            { "m05", "avatar_m05" },
            { "m06", "avatar_m06" },
            { "m07", "avatar_m07" },
            { "noxian_vaelor", "gemeo_abissal" },
            { "nyra_astria", "hibrida_draconica" },
            { "party_aelira", "hero_female" },
            { "party_angelica", "paladina_solar" },
            { "party_aurelia", "paladina_solar" },
            { "party_aurelia_solis", "paladina_solar" },
            { "party_cibermonge", "cibermonge" },
            { "party_dante", "engenheiro_balistico" },
            { "party_darian", "corsario_estelar" },
            { "party_kael", "hero_male" },
            { "party_kieran", "mercenario_dimensional" },
            { "party_lucien", "inquisidor_psionico" },
            { "party_nyra", "hibrida_draconica" },
            { "party_rhea", "quebradora_sistemas" },
            { "party_valerius", "valerius_korr" },
            { "rhea_voss", "quebradora_sistemas" },
            { "selene_vaelor", "gemea_celeste" },
        };

        private static readonly Dictionary<string, WeaponMountMetrics> Weapons = new Dictionary<string, WeaponMountMetrics>(StringComparer.OrdinalIgnoreCase)
        {
            { "boss_escudo_fornalha_kargos", new WeaponMountMetrics("boss_escudo_fornalha_kargos", WeaponHolsterArchetype.BackShield, 'Z', 0.1366f, 0.2033f, -0.4265f, 0.4265f, -0.7177f, 0.7223f, -0.228f, 0.1786f, 0f, 0.0023f, -0.0247f, 0f, 0f, 0f, 0f, 0f, 0f, 0, 0f, 0f, 0, true, false, false, false, false, false, false, false, 0.72f, 0.64f, 0.052f, 0.012f, -1) },
            { "eq_escudo_do_destino", new WeaponMountMetrics("eq_escudo_do_destino", WeaponHolsterArchetype.BackShield, 'Z', 0.0731f, 0.1115f, -0.2785f, 0.2785f, -0.3902f, 0.3902f, -0.1115f, 0.1115f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0, 0.0004f, -0.0009f, 0, true, false, false, false, false, false, false, false, 0.78f, 0.68f, 0.036f, 0f, -1) },
            { "eq_shield_aegis", new WeaponMountMetrics("eq_shield_aegis", WeaponHolsterArchetype.BackShield, 'Z', 0.1075f, 0.1241f, -0.2722f, 0.2722f, -0.4f, 0.4f, -0.1241f, 0.1241f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0, 0.0002f, 0.0001f, 0, true, false, false, false, false, false, false, false, 0.76f, 0.66f, 0.022f, 0f, -1) },
            { "eq_t4_escudo_lendario", new WeaponMountMetrics("eq_t4_escudo_lendario", WeaponHolsterArchetype.BackShield, 'Z', 0.0458f, 0.0647f, -0.2926f, 0.2926f, -0.38f, 0.38f, -0.0647f, 0.0647f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 1, -0.0299f, 0.0664f, 1, true, false, false, false, false, false, false, false, 0.78f, 0.68f, 0.054f, 0.004f, 1) },
            { "eq_ultra_escudo_nacar", new WeaponMountMetrics("eq_ultra_escudo_nacar", WeaponHolsterArchetype.BackShield, 'Z', 0.095f, 0.1128f, -0.3622f, 0.3622f, -0.39f, 0.39f, -0.1128f, 0.1128f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 1, -0.0149f, 0.036f, -1, true, false, false, false, false, false, false, false, 0.76f, 0.66f, 0.045f, 0f, -1) },
            { "esc_2m_t5_monolito_runico", new WeaponMountMetrics("esc_2m_t5_monolito_runico", WeaponHolsterArchetype.BackShield, 'Z', 0.1813f, 0.2288f, -0.3495f, 0.3442f, -0.6436f, 0.6375f, -0.2265f, 0.231f, -0.0026f, -0.003f, 0.0022f, 0f, 0f, 0f, 0f, 0f, 0f, 0, -0.0006f, 0.0008f, 0, true, false, false, false, false, false, false, false, 0.86f, 0.76f, 0.128f, 0.018f, -1) },
            { "esc_t1_broquel_titanio", new WeaponMountMetrics("esc_t1_broquel_titanio", WeaponHolsterArchetype.BackShield, 'Z', 0.0818f, 0.124f, -0.1929f, 0.1938f, -0.3089f, 0.3081f, -0.1241f, 0.1239f, 0.0004f, -0.0004f, -0.0001f, 0f, 0f, 0f, 0f, 0f, 0f, 0, -0.0028f, 0.0014f, 0, true, false, false, false, false, false, false, false, 0.8f, 0.7f, 0.015f, 0f, -1) },
            { "esc_t1_escotilha_blindada", new WeaponMountMetrics("esc_t1_escotilha_blindada", WeaponHolsterArchetype.BackShield, 'Z', 0.0868f, 0.1196f, -0.2475f, 0.2475f, -0.44f, 0.44f, -0.1196f, 0.1196f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0, -0.0001f, 0.0009f, 0, true, false, false, false, false, false, false, false, 0.74f, 0.65f, 0.032f, 0f, -1) },
            { "esc_t2_casco_tartaruga_viva", new WeaponMountMetrics("esc_t2_casco_tartaruga_viva", WeaponHolsterArchetype.BackShield, 'Z', 0.1194f, 0.1646f, -0.295f, 0.2949f, -0.3899f, 0.3913f, -0.1653f, 0.1639f, 0f, 0.0007f, -0.0007f, 0f, 0f, 0f, 0f, 0f, 0f, 0, -0.0003f, 0.0006f, 0, true, false, false, false, false, false, false, false, 0.78f, 0.68f, 0.018f, 0f, -1) },
            { "esc_t2_escudo_safira", new WeaponMountMetrics("esc_t2_escudo_safira", WeaponHolsterArchetype.BackShield, 'Z', 0.1352f, 0.1703f, -0.2747f, 0.2752f, -0.3834f, 0.3806f, -0.1712f, 0.1694f, 0.0002f, -0.0014f, -0.0009f, 0f, 0f, 0f, 0f, 0f, 0f, 0, -0.0001f, -0.0002f, 0, true, false, false, false, false, false, false, false, 0.78f, 0.68f, 0.034f, 0f, -1) },
            { "esc_t3_egide_obsidiana", new WeaponMountMetrics("esc_t3_egide_obsidiana", WeaponHolsterArchetype.BackShield, 'Z', 0.1387f, 0.1823f, -0.2977f, 0.2998f, -0.4182f, 0.4224f, -0.1844f, 0.1801f, 0.0011f, 0.0021f, -0.0021f, 0f, 0f, 0f, 0f, 0f, 0f, 0, 0.0009f, 0.0003f, 0, true, false, false, false, false, false, false, false, 0.76f, 0.66f, 0.038f, 0f, -1) },
            { "esc_t3_olho_observador", new WeaponMountMetrics("esc_t3_olho_observador", WeaponHolsterArchetype.BackShield, 'Z', 0.1402f, 0.1833f, -0.3903f, 0.3902f, -0.3887f, 0.3884f, -0.1843f, 0.1823f, -0.0001f, -0.0002f, -0.001f, 0f, 0f, 0f, 0f, 0f, 0f, 0, 0.001f, -0.0016f, 0, true, false, false, false, false, false, false, false, 0.74f, 0.65f, 0.012f, 0f, -1) },
            { "esc_t4_sarcofago_farao", new WeaponMountMetrics("esc_t4_sarcofago_farao", WeaponHolsterArchetype.BackShield, 'Z', 0.0946f, 0.1344f, -0.2563f, 0.2566f, -0.5298f, 0.5303f, -0.1347f, 0.1342f, 0.0002f, 0.0002f, -0.0003f, 0f, 0f, 0f, 0f, 0f, 0f, 0, -0.0001f, 0.0006f, 0, true, false, false, false, false, false, false, false, 0.72f, 0.63f, 0.068f, 0.006f, -1) },
            { "esc_t5_baluarte_cranio_abissal", new WeaponMountMetrics("esc_t5_baluarte_cranio_abissal", WeaponHolsterArchetype.BackShield, 'Z', 0.1667f, 0.2168f, -0.301f, 0.3013f, -0.4706f, 0.4709f, -0.2167f, 0.217f, 0.0001f, 0.0001f, 0.0002f, 0f, 0f, 0f, 0f, 0f, 0f, 0, -0.002f, 0.0003f, 1, true, false, false, false, false, false, false, false, 0.7f, 0.62f, 0.096f, 0.005f, -1) },
            { "esc_t6_baluarte_eterno", new WeaponMountMetrics("esc_t6_baluarte_eterno", WeaponHolsterArchetype.BackShield, 'Z', 0.1158f, 0.1516f, -0.3094f, 0.3089f, -0.4863f, 0.492f, -0.1537f, 0.1496f, -0.0003f, 0.0029f, -0.002f, 0f, 0f, 0f, 0f, 0f, 0f, 0, 0.0012f, -0.0031f, 0, true, false, false, false, false, false, false, false, 0.74f, 0.65f, 0.012f, 0.004f, -1) },
            { "void_greatsword", new WeaponMountMetrics("void_greatsword", WeaponHolsterArchetype.BackGreatswordHiltUp, 'Z', 0.0219f, 0.1734f, -0.1738f, 0.1738f, -0.222f, 1.258f, -0.1734f, 0.1734f, 0f, 0.518f, 0f, -0.0001f, 0f, 0.0001f, -0.0001f, 0f, 0.0001f, 0, -0.0078f, 0.0156f, 0, false, false, false, false, false, false, false, false, 0f, 0f, 0f, 0f, -1) },
            { "w1m_t1_adaga_obsidiana", new WeaponMountMetrics("w1m_t1_adaga_obsidiana", WeaponHolsterArchetype.HipDagger, 'Z', 0.0254f, 0.0468f, -0.1145f, 0.1146f, -0.1365f, 0.4833f, -0.0467f, 0.0468f, 0f, 0.1734f, 0f, 0f, 0f, 0.003f, 0f, 0f, 0.003f, 0, 0.0007f, -0.0009f, 1, false, false, false, false, false, false, true, false, 0f, 0f, 0f, 0f, -1) },
            { "w1m_t1_lamina_titanio", new WeaponMountMetrics("w1m_t1_lamina_titanio", WeaponHolsterArchetype.HipCurvedBlade, 'Z', 0.0549f, 0.0773f, -0.3739f, 0.2158f, -0.134f, 0.8851f, -0.0743f, 0.0804f, -0.079f, 0.3755f, 0.003f, 0.046f, 0.076f, 0.0031f, 0.046f, 0.076f, 0.0031f, 1, 0.0727f, -0.1158f, -1, false, false, false, false, false, false, false, false, 0f, 0f, 0f, 0f, -1) },
            { "w1m_t1_maca_fungo_lunar", new WeaponMountMetrics("w1m_t1_maca_fungo_lunar", WeaponHolsterArchetype.HipAxeOrMace, 'X', 0.0798f, 0.3038f, -0.3038f, 0.3038f, -0.1839f, 0.736f, -0.3264f, 0.3265f, 0f, 0.2761f, 0.0001f, 0.0141f, 0f, 0.0164f, 0.0141f, 0f, 0.0164f, 0, -0.0136f, -0.0127f, 0, false, false, false, false, false, false, false, false, 0f, 0f, 0f, 0f, -1) },
            { "w1m_t1_machadinha_mercurio", new WeaponMountMetrics("w1m_t1_machadinha_mercurio", WeaponHolsterArchetype.HipAxeOrMace, 'Z', 0.0334f, 0.0698f, -0.2202f, 0.2204f, -0.2091f, 0.741f, -0.0698f, 0.0698f, 0.0001f, 0.266f, 0f, 0.0981f, 0f, -0.0064f, 0.0981f, 0f, -0.0064f, 1, 0.0546f, -0.1154f, -1, false, false, false, false, false, false, false, false, 0f, 0f, 0f, 0f, -1) },
            { "w1m_t2_adaga_ametista", new WeaponMountMetrics("w1m_t2_adaga_ametista", WeaponHolsterArchetype.HipDagger, 'Z', 0.0366f, 0.0439f, -0.0837f, 0.0838f, -0.1454f, 0.5144f, -0.0439f, 0.0439f, 0.0001f, 0.1845f, 0f, -0.0004f, 0f, -0.0008f, -0.0004f, 0f, -0.0008f, 0, -0.0016f, 0.0019f, -1, false, false, false, false, false, false, true, false, 0f, 0f, 0f, 0f, -1) },
            { "w1m_t2_adaga_veneno", new WeaponMountMetrics("w1m_t2_adaga_veneno", WeaponHolsterArchetype.HipDagger, 'Z', 0.0313f, 0.0522f, -0.1027f, 0.1031f, -0.1634f, 0.5172f, -0.0521f, 0.0523f, 0.0002f, 0.1769f, 0.0001f, 0.0171f, 0f, 0.0016f, 0.0171f, 0f, 0.0016f, -1, 0.0367f, -0.0662f, -1, false, false, false, false, false, false, true, false, 0f, 0f, 0f, 0f, -1) },
            { "w1m_t2_espada_dente_marinho", new WeaponMountMetrics("w1m_t2_espada_dente_marinho", WeaponHolsterArchetype.HipCurvedBlade, 'Z', 0.0243f, 0.0486f, -0.2203f, 0.2208f, -0.1792f, 0.9412f, -0.0484f, 0.0488f, 0.0003f, 0.381f, 0.0002f, -0.0002f, 0f, -0.0008f, -0.0002f, 0f, -0.0008f, 1, -0.0383f, 0.0787f, 1, false, false, false, false, false, false, false, false, 0f, 0f, 0f, 0f, -1) },
            { "w1m_t2_machadinha_fossil", new WeaponMountMetrics("w1m_t2_machadinha_fossil", WeaponHolsterArchetype.HipAxeOrMace, 'Z', 0.0289f, 0.0551f, -0.2265f, 0.2267f, -0.2245f, 0.7957f, -0.055f, 0.0552f, 0.0001f, 0.2856f, 0.0001f, 0.0546f, 0f, -0.0028f, 0.0546f, 0f, -0.0028f, -1, 0.0148f, -0.1865f, -1, false, false, false, false, false, false, false, false, 0f, 0f, 0f, 0f, -1) },
            { "w1m_t2_sabre_foton", new WeaponMountMetrics("w1m_t2_sabre_foton", WeaponHolsterArchetype.HipCurvedBlade, 'Z', 0.0327f, 0.0642f, -0.2071f, 0.2034f, -0.1513f, 0.918f, -0.0699f, 0.0585f, -0.0019f, 0.3834f, -0.0057f, -0.0008f, 0f, -0.005f, -0.0008f, 0f, -0.005f, 0, -0.0013f, -0.0009f, 1, false, false, false, false, false, false, false, false, 0f, 0f, 0f, 0f, -1) },
            { "w1m_t3_espada_coral_sangue", new WeaponMountMetrics("w1m_t3_espada_coral_sangue", WeaponHolsterArchetype.HipSword, 'Z', 0.0324f, 0.0666f, -0.1785f, 0.1784f, -0.189f, 0.991f, -0.0667f, 0.0666f, 0f, 0.401f, 0f, 0.0005f, 0f, 0.0013f, 0.0005f, 0f, 0.0013f, 0, 0.0001f, -0.0008f, 0, false, false, false, false, false, false, false, false, 0f, 0f, 0f, 0f, -1) },
            { "w1m_t3_espada_magma_quebrada", new WeaponMountMetrics("w1m_t3_espada_magma_quebrada", WeaponHolsterArchetype.HipSword, 'Z', 0.0216f, 0.0424f, -0.1453f, 0.1452f, -0.1858f, 0.9747f, -0.0425f, 0.0422f, -0.0001f, 0.3944f, -0.0001f, 0.0003f, 0f, 0.0003f, 0.0003f, 0f, 0.0003f, 0, -0.0142f, 0.015f, -1, false, false, false, false, false, false, false, false, 0f, 0f, 0f, 0f, -1) },
            { "w1m_t3_katana_prisma", new WeaponMountMetrics("w1m_t3_katana_prisma", WeaponHolsterArchetype.HipCurvedBlade, 'Z', 0.0198f, 0.0983f, -0.1076f, 0.124f, -0.1484f, 1.0039f, -0.0994f, 0.0973f, 0.0082f, 0.4278f, -0.0011f, 0.0018f, 0f, -0.001f, 0.0018f, 0f, -0.001f, 1, -0.0234f, 0.0652f, 1, false, false, false, false, false, false, false, false, 0f, 0f, 0f, 0f, -1) },
            { "w1m_t3_maca_lagrimas_ouro", new WeaponMountMetrics("w1m_t3_maca_lagrimas_ouro", WeaponHolsterArchetype.HipAxeOrMace, 'Z', 0.1164f, 0.1706f, -0.229f, 0.2288f, -0.1962f, 0.7839f, -0.1709f, 0.1704f, -0.0001f, 0.2939f, -0.0002f, 0.0147f, 0f, -0.0003f, 0.0147f, 0f, -0.0003f, -1, -0.0259f, 0.0041f, -1, false, false, false, false, false, false, false, false, 0f, 0f, 0f, 0f, -1) },
            { "w1m_t3_maca_sino_vazio", new WeaponMountMetrics("w1m_t3_maca_sino_vazio", WeaponHolsterArchetype.HipAxeOrMace, 'Z', 0.0684f, 0.2315f, -0.2522f, 0.2522f, -0.2288f, 0.8112f, -0.2315f, 0.2315f, 0f, 0.2912f, 0f, 0f, 0f, 0.021f, 0f, 0f, 0.021f, 0, 0.0051f, 0f, 0, false, false, false, false, false, false, false, false, 0f, 0f, 0f, 0f, -1) },
            { "w1m_t4_espada_esqueleto", new WeaponMountMetrics("w1m_t4_espada_esqueleto", WeaponHolsterArchetype.HipSword, 'Z', 0.0511f, 0.0726f, -0.1932f, 0.1934f, -0.195f, 1.0251f, -0.0724f, 0.0728f, 0.0001f, 0.4151f, 0.0002f, 0.0011f, 0f, 0.0035f, 0.0011f, 0f, 0.0035f, 0, -0.0005f, 0.0021f, 0, false, false, false, false, false, false, false, false, 0f, 0f, 0f, 0f, -1) },
            { "w1r_t1_grimorio_mumia", new WeaponMountMetrics("w1r_t1_grimorio_mumia", WeaponHolsterArchetype.NoHolsterFloatingOrGlove, 'Z', 0.0659f, 0.0793f, -0.1715f, 0.1717f, -0.2101f, 0.2099f, -0.0793f, 0.0794f, 0.0001f, -0.0001f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0, 0.0047f, -0.0037f, 0, false, false, false, false, false, true, false, false, 0f, 0f, 0f, 0f, -1) },
            { "w1r_t1_pistola_caracol_acido", new WeaponMountMetrics("w1r_t1_pistola_caracol_acido", WeaponHolsterArchetype.HipPistol, 'Z', 0.0533f, 0.0756f, -0.097f, 0.2496f, -0.097f, 0.3432f, -0.0756f, 0.0756f, 0.0763f, 0.1231f, 0f, -0.0223f, -0.087f, 0.0001f, -0.0223f, -0.087f, 0.0001f, 1, 0.0474f, 0.1696f, -1, false, true, false, false, false, false, false, true, 0f, 0f, 0f, 0f, -1) },
            { "w1r_t1_pistola_pulso", new WeaponMountMetrics("w1r_t1_pistola_pulso", WeaponHolsterArchetype.HipPistol, 'Z', 0.057f, 0.0822f, -0.0746f, 0.2152f, -0.1013f, 0.3589f, -0.0807f, 0.0837f, 0.0703f, 0.1288f, 0.0015f, -0.0498f, 0.0087f, 0.0014f, -0.0498f, 0.0087f, 0.0014f, 1, 0.0569f, 0.135f, -1, false, true, false, false, false, false, false, true, 0f, 0f, 0f, 0f, -1) },
            { "w1r_t2_grimorio_colmeia_dourada", new WeaponMountMetrics("w1r_t2_grimorio_colmeia_dourada", WeaponHolsterArchetype.NoHolsterFloatingOrGlove, 'Z', 0.0876f, 0.0952f, -0.1929f, 0.1929f, -0.2201f, 0.2201f, -0.0949f, 0.0955f, 0f, 0f, 0.0003f, 0f, 0f, 0f, 0f, 0f, 0f, 0, 0.0068f, -0.0071f, 0, false, false, false, false, false, true, false, false, 0f, 0f, 0f, 0f, -1) },
            { "w1r_t2_orbe_safira", new WeaponMountMetrics("w1r_t2_orbe_safira", WeaponHolsterArchetype.NoHolsterFloatingOrGlove, 'Z', 0.0946f, 0.1224f, -0.1308f, 0.1305f, -0.1904f, 0.188f, -0.123f, 0.1219f, -0.0001f, -0.0012f, -0.0005f, 0f, 0f, 0f, 0f, 0f, 0f, 0, 0f, 0.0003f, 0, false, false, false, false, false, true, false, false, 0f, 0f, 0f, 0f, -1) },
            { "w1r_t2_pistola_polvo_tinta", new WeaponMountMetrics("w1r_t2_pistola_polvo_tinta", WeaponHolsterArchetype.HipPistol, 'Z', 0.0916f, 0.0975f, -0.1168f, 0.3002f, -0.0969f, 0.3431f, -0.0974f, 0.0976f, 0.0917f, 0.1231f, 0.0001f, -0.0688f, -0.0069f, 0.0224f, -0.0688f, -0.0069f, 0.0224f, 1, 0.0171f, 0.2487f, -1, false, true, false, false, false, false, false, true, 0f, 0f, 0f, 0f, -1) },
            { "w1r_t3_grimorio_olho_abissal", new WeaponMountMetrics("w1r_t3_grimorio_olho_abissal", WeaponHolsterArchetype.NoHolsterFloatingOrGlove, 'Z', 0.0756f, 0.0891f, -0.1724f, 0.1724f, -0.2199f, 0.2196f, -0.0893f, 0.089f, 0f, -0.0002f, -0.0001f, 0f, 0f, 0f, 0f, 0f, 0f, -1, 0f, -0.0002f, -1, false, false, false, false, false, true, false, false, 0f, 0f, 0f, 0f, -1) },
            { "w1r_t3_pistola_coracao_carmesim", new WeaponMountMetrics("w1r_t3_pistola_coracao_carmesim", WeaponHolsterArchetype.HipPistol, 'Z', 0.0448f, 0.0606f, -0.0959f, 0.2465f, -0.101f, 0.3587f, -0.0605f, 0.0607f, 0.0753f, 0.1288f, 0.0001f, -0.0195f, -0.091f, -0.0003f, -0.0195f, -0.091f, -0.0003f, 1, 0.0114f, 0.195f, -1, false, true, false, false, false, false, false, true, 0f, 0f, 0f, 0f, -1) },
            { "w1r_t3_pistolas_quanticas", new WeaponMountMetrics("w1r_t3_pistolas_quanticas", WeaponHolsterArchetype.HipPistol, 'Z', 0.0455f, 0.0565f, -0.0806f, 0.2308f, -0.0967f, 0.341f, -0.054f, 0.059f, 0.0751f, 0.1221f, 0.0025f, -0.0106f, -0.0867f, 0.002f, -0.0106f, -0.0867f, 0.002f, 1, 0.0321f, 0.1373f, -1, false, true, false, false, false, false, false, true, 0f, 0f, 0f, 0f, -1) },
            { "w1r_t3_varinha_mao_luz", new WeaponMountMetrics("w1r_t3_varinha_mao_luz", WeaponHolsterArchetype.HipFanOrWand, 'Z', 0.05f, 0.1089f, -0.1285f, 0.1285f, -0.2303f, 0.7303f, -0.1088f, 0.1091f, 0f, 0.25f, 0.0002f, -0.0037f, 0f, -0.0016f, -0.0037f, 0f, -0.0016f, 0, 0.0036f, 0.0078f, 0, false, false, false, false, false, false, false, false, 0f, 0f, 0f, 0f, -1) },
            { "w1r_t4_grimorio_singular", new WeaponMountMetrics("w1r_t4_grimorio_singular", WeaponHolsterArchetype.NoHolsterFloatingOrGlove, 'Z', 0.0797f, 0.0919f, -0.1505f, 0.1516f, -0.2204f, 0.2205f, -0.092f, 0.0918f, 0.0005f, 0f, -0.0001f, 0f, 0f, 0f, 0f, 0f, 0f, 0, 0.0005f, 0.0004f, 0, false, false, false, false, false, true, false, false, 0f, 0f, 0f, 0f, -1) },
            { "w2m_t1_machado_orbital", new WeaponMountMetrics("w2m_t1_machado_orbital", WeaponHolsterArchetype.BackPolearmOrHeavy, 'Z', 0.0463f, 0.1082f, -0.4104f, 0.2896f, -0.4439f, 1.1306f, -0.1093f, 0.1072f, -0.0604f, 0.3434f, -0.001f, -0.0014f, 0f, -0.0032f, -0.0014f, 0f, -0.0032f, 1, 0.0525f, -0.2028f, -1, false, false, false, false, false, false, false, false, 0f, 0f, 0f, 0f, -1) },
            { "w2m_t1_marreta_forja_solar", new WeaponMountMetrics("w2m_t1_marreta_forja_solar", WeaponHolsterArchetype.BackPolearmOrHeavy, 'Z', 0.0673f, 0.1832f, -0.3808f, 0.3808f, -0.3408f, 1.0792f, -0.1832f, 0.1832f, 0f, 0.3692f, 0f, -0.0489f, 0f, 0.0482f, -0.0489f, 0f, 0.0482f, 1, -0.0058f, 0.0612f, 1, false, false, false, false, false, false, false, false, 0f, 0f, 0f, 0f, -1) },
            { "w2m_t2_machado_gelo_glacial", new WeaponMountMetrics("w2m_t2_machado_gelo_glacial", WeaponHolsterArchetype.BackPolearmOrHeavy, 'Z', 0.0746f, 0.1461f, -0.4286f, 0.4285f, -0.3594f, 1.1404f, -0.146f, 0.1462f, -0.0001f, 0.3905f, 0.0001f, 0.159f, 0f, 0.0002f, 0.159f, 0f, 0.0002f, -1, -0.0586f, -0.2449f, -1, false, false, false, false, false, false, false, false, 0f, 0f, 0f, 0f, -1) },
            { "w2m_t2_marreta_gravidade", new WeaponMountMetrics("w2m_t2_marreta_gravidade", WeaponHolsterArchetype.BackPolearmOrHeavy, 'X', 0.0699f, 0.3689f, -0.3689f, 0.3689f, -0.3504f, 1.1095f, -0.2551f, 0.2551f, 0f, 0.3795f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0, -0.0094f, 0.0086f, 0, false, false, false, false, false, false, false, false, 0f, 0f, 0f, 0f, -1) },
            { "w2m_t3_espada_brasa_vulcanica", new WeaponMountMetrics("w2m_t3_espada_brasa_vulcanica", WeaponHolsterArchetype.BackGreatswordHiltUp, 'Z', 0.0488f, 0.089f, -0.1907f, 0.191f, -0.2337f, 1.2264f, -0.089f, 0.0889f, 0.0002f, 0.4963f, 0f, 0f, 0f, 0.0023f, 0f, 0f, 0.0023f, -1, 0.0178f, -0.0282f, -1, false, false, false, false, false, false, false, false, 0f, 0f, 0f, 0f, -1) },
            { "w2m_t3_machado_plasma", new WeaponMountMetrics("w2m_t3_machado_plasma", WeaponHolsterArchetype.BackPolearmOrHeavy, 'Z', 0.0425f, 0.1184f, -0.3665f, 0.4314f, -0.4542f, 1.1657f, -0.116f, 0.1208f, 0.0324f, 0.3558f, 0.0024f, 0.0015f, 0f, 0.0026f, 0.0015f, 0f, 0.0026f, 1, -0.0268f, 0.1485f, 1, false, false, false, false, false, false, false, false, 0f, 0f, 0f, 0f, -1) },
            { "w2m_t3_machado_presa_predador", new WeaponMountMetrics("w2m_t3_machado_presa_predador", WeaponHolsterArchetype.BackPolearmOrHeavy, 'Z', 0.0716f, 0.1142f, -0.4385f, 0.438f, -0.3699f, 1.1704f, -0.1142f, 0.1142f, -0.0003f, 0.4002f, 0f, 0.1481f, 0f, -0.0007f, 0.1481f, 0f, -0.0007f, -1, -0.0554f, -0.2664f, -1, false, false, false, false, false, false, false, false, 0f, 0f, 0f, 0f, -1) },
            { "w2m_t4_machado_mariposa_eclipse", new WeaponMountMetrics("w2m_t4_machado_mariposa_eclipse", WeaponHolsterArchetype.BackPolearmOrHeavy, 'Z', 0.0931f, 0.1346f, -0.6064f, 0.606f, -0.374f, 1.1845f, -0.1345f, 0.1347f, -0.0002f, 0.4053f, 0.0001f, 0.0218f, -0.069f, -0.0023f, 0.0218f, -0.069f, -0.0023f, -1, 0.021f, -0.022f, -1, false, false, false, false, false, false, false, false, 0f, 0f, 0f, 0f, -1) },
            { "w2m_t4_martelo_tubarao_abissal", new WeaponMountMetrics("w2m_t4_martelo_tubarao_abissal", WeaponHolsterArchetype.BackPolearmOrHeavy, 'Z', 0.0756f, 0.1089f, -0.4735f, 0.474f, -0.4115f, 1.169f, -0.1093f, 0.1086f, 0.0003f, 0.3787f, -0.0003f, -0.002f, 0f, -0.0045f, -0.002f, 0f, -0.0045f, 0, 0.0086f, 0.0024f, 0, false, false, false, false, false, false, false, false, 0f, 0f, 0f, 0f, -1) },
            { "w2m_t4_totem_tres_senhores", new WeaponMountMetrics("w2m_t4_totem_tres_senhores", WeaponHolsterArchetype.BackPolearmOrHeavy, 'Z', 0.1052f, 0.1347f, -0.2632f, 0.2641f, -0.3431f, 1.2174f, -0.1346f, 0.1349f, 0.0005f, 0.4371f, 0.0001f, -0.0043f, 0f, -0.0131f, -0.0043f, 0f, -0.0131f, 0, -0.0009f, 0.0027f, 0, false, false, false, false, false, false, false, false, 0f, 0f, 0f, 0f, -1) },
            { "w2r_t1_arco_composto", new WeaponMountMetrics("w2r_t1_arco_composto", WeaponHolsterArchetype.BackBow, 'Z', 0.1166f, 0.1325f, -0.2117f, 0.2348f, -0.7064f, 0.7042f, -0.1322f, 0.1327f, 0.0115f, -0.0011f, 0.0003f, -0.0027f, 0f, 0.0006f, -0.0027f, 0f, 0.0006f, -1, -0.2483f, 0.1863f, -1, false, false, true, false, false, false, false, false, 0f, 0f, 0f, 0f, -1) },
            { "w2r_t1_arco_ossos_primitivo", new WeaponMountMetrics("w2r_t1_arco_ossos_primitivo", WeaponHolsterArchetype.BackBow, 'Z', 0.0464f, 0.0735f, -0.2343f, 0.2343f, -0.69f, 0.6903f, -0.0735f, 0.0735f, 0f, 0.0002f, 0f, -0.1402f, 0f, -0.0001f, -0.1402f, 0f, -0.0001f, -1, -0.255f, 0.2487f, -1, false, false, true, false, false, false, false, false, 0f, 0f, 0f, 0f, -1) },
            { "w2r_t1_rifle_repeticao_laton", new WeaponMountMetrics("w2r_t1_rifle_repeticao_laton", WeaponHolsterArchetype.BackRifle, 'X', 0.0884f, 0.1792f, -0.1004f, 0.2579f, -0.3308f, 0.7697f, -0.1178f, 0.1178f, 0.0787f, 0.2194f, 0f, -0.0271f, -0.0008f, -0.0004f, -0.0271f, -0.0008f, -0.0004f, 1, 0.0334f, 0.2063f, 1, false, true, false, false, false, false, false, false, 0f, 0f, 0f, 0f, -1) },
            { "w2r_t2_arco_galhada_ancestral", new WeaponMountMetrics("w2r_t2_arco_galhada_ancestral", WeaponHolsterArchetype.BackBow, 'Z', 0.0479f, 0.0808f, -0.288f, 0.2873f, -0.7205f, 0.7194f, -0.0805f, 0.0811f, -0.0004f, -0.0005f, 0.0003f, -0.0304f, 0f, 0.0004f, -0.0304f, 0f, 0.0004f, -1, -0.0737f, 0.069f, -1, false, false, true, false, false, false, false, false, 0f, 0f, 0f, 0f, -1) },
            { "w2r_t2_cajado_eter", new WeaponMountMetrics("w2r_t2_cajado_eter", WeaponHolsterArchetype.BackPolearmOrHeavy, 'Z', 0.0703f, 0.1723f, -0.1733f, 0.1734f, -0.712f, 0.9877f, -0.2056f, 0.1389f, 0.0001f, 0.1379f, -0.0334f, 0.0087f, 0f, 0.0025f, 0.0087f, 0f, 0.0025f, -1, 0.0056f, -0.0176f, -1, false, false, false, false, false, false, false, false, 0f, 0f, 0f, 0f, -1) },
            { "w2r_t2_rifle_sonoro_osso", new WeaponMountMetrics("w2r_t2_rifle_sonoro_osso", WeaponHolsterArchetype.BackRifle, 'Z', 0.061f, 0.1259f, -0.1214f, 0.3114f, -0.3426f, 0.7987f, -0.1263f, 0.1254f, 0.095f, 0.2281f, -0.0004f, -0.0406f, -0.0126f, -0.0001f, -0.0406f, -0.0126f, -0.0001f, 1, 0.0774f, 0.1489f, -1, false, true, false, false, false, false, false, false, 0f, 0f, 0f, 0f, -1) },
            { "w2r_t3_arco_escorpiao_veneno", new WeaponMountMetrics("w2r_t3_arco_escorpiao_veneno", WeaponHolsterArchetype.BackBow, 'Z', 0.0616f, 0.0852f, -0.27f, 0.2693f, -0.7304f, 0.7303f, -0.0852f, 0.0852f, -0.0003f, 0f, 0f, -0.1423f, 0f, 0f, -0.1423f, 0f, 0f, -1, -0.3087f, 0.2953f, 1, false, false, true, false, false, false, false, false, 0f, 0f, 0f, 0f, -1) },
            { "w2r_t3_cajado_mao_destruicao", new WeaponMountMetrics("w2r_t3_cajado_mao_destruicao", WeaponHolsterArchetype.BackPolearmOrHeavy, 'Z', 0.0546f, 0.1264f, -0.1692f, 0.1694f, -0.7055f, 0.9744f, -0.1264f, 0.1264f, 0.0001f, 0.1344f, 0f, 0.013f, 0f, 0.034f, 0.013f, 0f, 0.034f, 0, 0.0045f, -0.0066f, -1, false, false, false, false, false, false, false, false, 0f, 0f, 0f, 0f, -1) },
            { "w2r_t3_rifle_arraia_estelar", new WeaponMountMetrics("w2r_t3_rifle_arraia_estelar", WeaponHolsterArchetype.BackRifle, 'Z', 0.1166f, 0.324f, -0.111f, 0.2847f, -0.3541f, 0.826f, -0.324f, 0.324f, 0.0868f, 0.236f, 0f, -0.0515f, -0.0041f, -0.0025f, -0.0515f, -0.0041f, -0.0025f, 1, -0.0056f, 0.1937f, -1, false, true, false, false, false, false, false, false, 0f, 0f, 0f, 0f, -1) },
            { "w2r_t3_rifle_pulso_pesado", new WeaponMountMetrics("w2r_t3_rifle_pulso_pesado", WeaponHolsterArchetype.BackRifle, 'Z', 0.1258f, 0.2729f, -0.1378f, 0.3606f, -0.3115f, 0.807f, -0.2675f, 0.2783f, 0.1114f, 0.2477f, 0.0054f, -0.0549f, -0.0015f, 0.005f, -0.0549f, -0.0015f, 0.005f, 1, 0.0248f, 0.1602f, 1, false, true, false, false, false, false, false, false, 0f, 0f, 0f, 0f, -1) },
            { "w2r_t5_arco_nebula_eterna", new WeaponMountMetrics("w2r_t5_arco_nebula_eterna", WeaponHolsterArchetype.BackBow, 'Z', 0.1086f, 0.1578f, -0.1724f, 0.4767f, -0.7633f, 0.7612f, -0.1484f, 0.1671f, 0.1521f, -0.0011f, 0.0093f, 0f, 0f, 0f, 0f, 0f, 0f, -1, -0.1976f, 0.2116f, 1, false, false, true, false, false, false, false, false, 0f, 0f, 0f, 0f, -1) },
            { "wpn_kael_asa_borboleta", new WeaponMountMetrics("wpn_kael_asa_borboleta", WeaponHolsterArchetype.HipSword, 'Z', 0.0468f, 0.0685f, -0.3828f, 0.3828f, -0.1988f, 1.2212f, -0.0685f, 0.0685f, 0f, 0.5112f, 0f, -0.0605f, -0.0288f, -0.0038f, -0.0605f, -0.0288f, -0.0038f, 1, -0.0083f, 0.0358f, 1, false, false, false, false, false, false, false, false, 0f, 0f, 0f, 0f, -1) },
            { "wpn_leg_corsario", new WeaponMountMetrics("wpn_leg_corsario", WeaponHolsterArchetype.BackPolearmOrHeavy, 'Z', 0.0382f, 0.0717f, -0.4486f, 0.4486f, -0.341f, 1.209f, -0.0717f, 0.0717f, 0f, 0.434f, 0f, 0.0095f, 0f, 0.0095f, 0.0095f, -0.281f, 0.0095f, -1, -0.0105f, -0.0066f, -1, false, false, false, false, false, false, false, false, 0f, 0f, 0f, 0f, -1) },
            { "wpn_leg_engenheiro", new WeaponMountMetrics("wpn_leg_engenheiro", WeaponHolsterArchetype.BackRifle, 'Z', 0.0551f, 0.0865f, -0.2732f, 0.2732f, -0.2596f, 0.9204f, -0.0865f, 0.0865f, 0f, 0.3304f, 0f, 0.0225f, -0.0096f, -0.0138f, 0.0225f, -0.0096f, -0.0138f, -1, -0.0375f, -0.1795f, -1, false, true, false, true, false, false, false, false, 0f, 0f, 0f, 0f, -1) },
            { "wpn_leg_gemeos", new WeaponMountMetrics("wpn_leg_gemeos", WeaponHolsterArchetype.NoHolsterFloatingOrGlove, 'Z', 0.1614f, 0.1783f, -0.21f, 0.21f, -0.1904f, 0.1904f, -0.1783f, 0.1783f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, -1, 0.0013f, -0.0209f, -1, false, false, false, false, false, true, false, false, 0f, 0f, 0f, 0f, -1) },
            { "wpn_leg_grao_arquiteto", new WeaponMountMetrics("wpn_leg_grao_arquiteto", WeaponHolsterArchetype.BackGreatswordHiltUp, 'Z', 0.1527f, 0.2727f, -0.2891f, 0.2891f, -0.1932f, 1.1868f, -0.2727f, 0.2727f, 0f, 0.4968f, 0f, 0.004f, 0f, 0.0001f, 0.004f, 0f, 0.0001f, -1, 0.0032f, -0.0051f, -1, false, false, false, false, false, false, false, false, 0f, 0f, 0f, 0f, -1) },
            { "wpn_leg_hibrida", new WeaponMountMetrics("wpn_leg_hibrida", WeaponHolsterArchetype.HipCurvedBlade, 'Z', 0.069f, 0.0934f, -0.4093f, 0.4093f, -0.156f, 1.144f, -0.0934f, 0.0934f, 0f, 0.494f, 0f, 0.0124f, 0.044f, 0.0001f, 0.0124f, 0.044f, 0.0001f, -1, -0.1065f, 0.0782f, -1, false, false, false, false, false, false, false, false, 0f, 0f, 0f, 0f, -1) },
            { "wpn_leg_inquisidor", new WeaponMountMetrics("wpn_leg_inquisidor", WeaponHolsterArchetype.HipSword, 'Z', 0.0489f, 0.124f, -0.2077f, 0.2077f, -0.2196f, 1.0004f, -0.124f, 0.124f, 0f, 0.3904f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 1, -0.0048f, 0.0318f, 1, false, false, false, false, false, false, false, false, 0f, 0f, 0f, 0f, -1) },
            { "wpn_leg_mercenario", new WeaponMountMetrics("wpn_leg_mercenario", WeaponHolsterArchetype.BackGreatswordHiltUp, 'Z', 0.0479f, 0.0677f, -0.6347f, 0.6347f, -0.57f, 0.93f, -0.0677f, 0.0677f, 0f, 0.18f, 0f, 0.0629f, 0f, 0.0186f, 0.0629f, 0f, 0.0186f, -1, -0.0674f, -0.0808f, 1, false, false, false, false, false, false, false, false, 0f, 0f, 0f, 0f, -1) },
            { "wpn_leg_paladina_solar", new WeaponMountMetrics("wpn_leg_paladina_solar", WeaponHolsterArchetype.BackPolearmOrHeavy, 'Z', 0.0402f, 0.087f, -0.267f, 0.267f, -0.882f, 1.638f, -0.0885f, 0.0856f, 0f, 0.378f, -0.0014f, 0.0001f, 0f, -0.0001f, 0.0001f, 0f, -0.0001f, 0, -0.0014f, 0.0034f, 1, false, false, false, false, false, false, false, false, 0f, 0f, 0f, 0f, -1) },
            { "wpn_leg_quebradora", new WeaponMountMetrics("wpn_leg_quebradora", WeaponHolsterArchetype.BackGreatswordHiltUp, 'Z', 0.1527f, 0.2727f, -0.2891f, 0.2891f, -0.1932f, 1.1868f, -0.2727f, 0.2727f, 0f, 0.4968f, 0f, 0.004f, 0f, 0.0001f, 0.004f, 0f, 0.0001f, -1, 0.0032f, -0.0051f, -1, false, false, false, false, false, false, false, false, 0f, 0f, 0f, 0f, -1) },
            { "wpn_t4_cajado_lendario", new WeaponMountMetrics("wpn_t4_cajado_lendario", WeaponHolsterArchetype.BackPolearmOrHeavy, 'Z', 0.0256f, 0.0768f, -0.1956f, 0.1956f, -0.7224f, 0.9976f, -0.0768f, 0.0768f, 0f, 0.1376f, 0f, 0f, 0f, -0.0018f, 0f, 0f, -0.0018f, 0, 0.0021f, -0.0011f, 0, false, false, false, false, false, false, false, false, 0f, 0f, 0f, 0f, -1) },
            { "wpn_t4_espada_1m", new WeaponMountMetrics("wpn_t4_espada_1m", WeaponHolsterArchetype.HipSword, 'Z', 0.0258f, 0.0396f, -0.1601f, 0.1601f, -0.1652f, 1.0148f, -0.0396f, 0.0396f, 0f, 0.4248f, 0f, 0.0057f, 0f, 0f, 0.0057f, 0f, 0f, 0, 0.0014f, 0.0092f, 1, false, false, false, false, false, false, false, false, 0f, 0f, 0f, 0f, -1) },
            { "wpn_t4_espada_2m", new WeaponMountMetrics("wpn_t4_espada_2m", WeaponHolsterArchetype.BackGreatswordHiltUp, 'Z', 0.0284f, 0.064f, -0.2145f, 0.2145f, -0.2072f, 1.2728f, -0.064f, 0.064f, 0f, 0.5328f, 0f, -0.0353f, 0f, 0.0142f, -0.0353f, 0f, 0.0142f, 0, -0.0017f, -0.0029f, 0, false, false, false, false, false, false, false, false, 0f, 0f, 0f, 0f, -1) },
            { "wpn_t4_lanca_lendaria", new WeaponMountMetrics("wpn_t4_lanca_lendaria", WeaponHolsterArchetype.BackPolearmOrHeavy, 'Z', 0.0292f, 0.0757f, -0.2013f, 0.2013f, -0.6052f, 1.1748f, -0.0757f, 0.0757f, 0f, 0.2848f, 0f, -0.0024f, 0f, 0.0013f, -0.0024f, 0f, 0.0013f, 0, 0.0005f, 0.0021f, 0, false, false, false, false, false, false, false, false, 0f, 0f, 0f, 0f, -1) },
            { "wpn_t4_luva_lendaria", new WeaponMountMetrics("wpn_t4_luva_lendaria", WeaponHolsterArchetype.NoHolsterFloatingOrGlove, 'Z', 0.0319f, 0.0368f, -0.0827f, 0.0827f, -0.147f, 0.273f, -0.0368f, 0.0368f, 0f, 0.063f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0, 0.0177f, -0.007f, 0, false, false, false, false, true, false, false, false, 0f, 0f, 0f, 0f, -1) },
            { "wpn_t4_rifle_lendario", new WeaponMountMetrics("wpn_t4_rifle_lendario", WeaponHolsterArchetype.BackRifle, 'Z', 0.0339f, 0.0957f, -0.1775f, 0.1775f, -0.276f, 0.874f, -0.0957f, 0.0957f, 0f, 0.299f, 0f, 0.0338f, 0f, 0.0005f, -0.1368f, -0.006f, 0.0005f, 1, -0.0021f, 0.182f, 1, false, true, false, false, false, false, false, false, 0f, 0f, 0f, 0f, -1) },
            { "wpn_ultra_espada_lira", new WeaponMountMetrics("wpn_ultra_espada_lira", WeaponHolsterArchetype.BackGreatswordHiltUp, 'Z', 0.0119f, 0.0225f, -0.1214f, 0.1214f, -0.1888f, 0.9912f, -0.0225f, 0.0225f, 0f, 0.4012f, 0f, -0.0059f, 0f, 0f, -0.0059f, 0f, 0f, -1, 0.0289f, -0.0575f, -1, false, false, false, false, false, false, false, false, 0f, 0f, 0f, 0f, -1) },
            { "wpn_ultra_foice_abissal", new WeaponMountMetrics("wpn_ultra_foice_abissal", WeaponHolsterArchetype.BackPolearmOrHeavy, 'Z', 0.0276f, 0.0621f, -0.3343f, 0.3343f, -0.444f, 1.036f, -0.0621f, 0.0621f, 0f, 0.296f, 0f, -0.1228f, 0.116f, 0.0004f, -0.1228f, 0.116f, 0.0004f, -1, -0.0558f, 0.0834f, 1, false, false, false, false, false, false, false, false, 0f, 0f, 0f, 0f, -1) },
            { "wpn_ultra_foice_ampulheta", new WeaponMountMetrics("wpn_ultra_foice_ampulheta", WeaponHolsterArchetype.BackPolearmOrHeavy, 'X', 0.1036f, 0.1289f, -0.1289f, 0.1289f, -0.483f, 0.667f, -0.5266f, 0.5266f, 0f, 0.092f, 0f, 0.0025f, 0.022f, 0.0743f, 0.0025f, 0.022f, 0.0743f, 0, 0f, -0.0025f, 0, false, false, false, false, false, false, false, false, 0f, 0f, 0f, 0f, -1) },
            { "wpn_ultra_leques_eclipse", new WeaponMountMetrics("wpn_ultra_leques_eclipse", WeaponHolsterArchetype.HipFanOrWand, 'Z', 0.0107f, 0.0167f, -0.26f, 0.26f, -0.068f, 0.3854f, -0.0167f, 0.0167f, 0f, 0.1587f, 0f, -0.0785f, -0.058f, 0.0041f, -0.0785f, -0.058f, 0.0041f, 1, -0.0002f, 0.0303f, 1, false, false, false, false, false, false, false, false, 0f, 0f, 0f, 0f, -1) },
            { "wpn_ultra_meialua_runica", new WeaponMountMetrics("wpn_ultra_meialua_runica", WeaponHolsterArchetype.HipCurvedBlade, 'Z', 0.017f, 0.0205f, -0.2916f, 0.2916f, -0.39f, 0.39f, -0.0205f, 0.0205f, 0f, 0f, 0f, -0.1688f, 0f, 0f, -0.1688f, 0f, 0f, -1, -0.2245f, 0.2238f, -1, false, false, false, false, false, false, false, false, 0f, 0f, 0f, 0f, -1) },
        };

        public static int RigCount => Rigs.Count;
        public static int WeaponCount => Weapons.Count;
        public static IEnumerable<RigHolsterMetrics> AllRigs => Rigs.Values;
        public static IEnumerable<WeaponMountMetrics> AllWeapons => Weapons.Values;

        public static string ExtractBaseName(string resourcePathOrKey)
        {
            if (string.IsNullOrWhiteSpace(resourcePathOrKey)) return null;
            string p = resourcePathOrKey.Trim().Replace('\\', '/');
            int slash = p.LastIndexOf('/');
            if (slash >= 0) p = p.Substring(slash + 1);
            int dot = p.LastIndexOf('.');
            if (dot > 0) p = p.Substring(0, dot);
            return p.ToLowerInvariant();
        }

        public static string ResolveCanonicalRigId(string rigOrProfileId)
        {
            if (string.IsNullOrWhiteSpace(rigOrProfileId)) return null;
            string low = rigOrProfileId.Trim().ToLowerInvariant();
            if (low.Length == 3 && (low[0] == 'm' || low[0] == 'f') && char.IsDigit(low[1]) && char.IsDigit(low[2]))
                low = "avatar_" + low;
            if (Rigs.ContainsKey(low)) return low;
            if (RigAliases.TryGetValue(low, out string canonical)) return canonical;
            return null;
        }

        public static bool TryGetRigMetrics(string rigOrProfileId, out RigHolsterMetrics metrics)
        {
            metrics = null;
            string canon = ResolveCanonicalRigId(rigOrProfileId);
            return canon != null && Rigs.TryGetValue(canon, out metrics);
        }

        public static RigHolsterMetrics ResolveRigMetricsOrFallback(string rigOrProfileId, bool isFemaleFrame)
        {
            if (TryGetRigMetrics(rigOrProfileId, out var exact))
                return exact;
            return Rigs[isFemaleFrame ? "avatar_f01" : "avatar_m01"];
        }

        public static bool TryGetWeaponMetrics(string resourcePathOrKey, out WeaponMountMetrics metrics)
        {
            metrics = null;
            string key = ExtractBaseName(resourcePathOrKey);
            return key != null && Weapons.TryGetValue(key, out metrics);
        }

        public static WeaponHolsterArchetype ResolveHolsterArchetype(string resourcePathOrKey, bool isShield = false, bool isAttachToBothSides = false)
        {
            if (isShield) return WeaponHolsterArchetype.BackShield;
            if (TryGetWeaponMetrics(resourcePathOrKey, out var wm))
            {
                if (isAttachToBothSides && wm.IsBackArchetype && !wm.IsShield)
                    return wm.IsPistol ? WeaponHolsterArchetype.HipPistol : WeaponHolsterArchetype.HipSword;
                return wm.Archetype;
            }
            string low = (ExtractBaseName(resourcePathOrKey) ?? string.Empty);
            if (low.Contains("luva") || low.Contains("grimorio") || low.Contains("orbe_safira") || low.Contains("gemeos"))
                return WeaponHolsterArchetype.NoHolsterFloatingOrGlove;
            if (low.Contains("pistola")) return WeaponHolsterArchetype.HipPistol;
            if (low.Contains("adaga")) return WeaponHolsterArchetype.HipDagger;
            if (low.Contains("machadinha") || low.Contains("maca_")) return WeaponHolsterArchetype.HipAxeOrMace;
            if (low.Contains("leque") || low.Contains("varinha")) return WeaponHolsterArchetype.HipFanOrWand;
            if (low.Contains("meialua") || low.Contains("katana") || low.Contains("sabre") || low.Contains("dente_marinho") || low.Contains("lamina_titanio"))
                return WeaponHolsterArchetype.HipCurvedBlade;
            if (low.Contains("espada_2m") || low.Contains("void_greatsword") || low.Contains("espada_lira") || low.Contains("espada_brasa") || low.Contains("grao_arquiteto") || low.Contains("quebradora") || low.Contains("mercenario"))
                return WeaponHolsterArchetype.BackGreatswordHiltUp;
            if (low.Contains("rifle") || low.Contains("canhao") || low.Contains("engenheiro"))
                return WeaponHolsterArchetype.BackRifle;
            if (low.Contains("arco") && !low.Contains("sarcofago"))
                return WeaponHolsterArchetype.BackBow;
            if (low.Contains("w2m_") || low.Contains("w2r_") || low.Contains("cajado") || low.Contains("lanca") || low.Contains("foice") || low.Contains("marreta") || low.Contains("totem") || low.Contains("machado") || low.Contains("paladina_solar") || low.Contains("corsario"))
                return WeaponHolsterArchetype.BackPolearmOrHeavy;
            return WeaponHolsterArchetype.HipSword;
        }

        public static float ResolveDrawnWeaponScale(WeaponMountMetrics weapon, bool isFemaleFrame)
        {
            if (weapon == null) return isFemaleFrame ? StandardWeaponScaleFemale : StandardWeaponScaleMale;
            if (weapon.IsShield) return isFemaleFrame ? weapon.ShieldScaleFemale : weapon.ShieldScaleMale;
            if (weapon.IsBow) return isFemaleFrame ? BowScaleFemale : BowScaleMale;
            if (weapon.IsPistol) return isFemaleFrame ? PistolScaleFemale : PistolScaleMale;
            if (weapon.IsDagger) return isFemaleFrame ? DaggerScaleFemale : DaggerScaleMale;
            return isFemaleFrame ? StandardWeaponScaleFemale : StandardWeaponScaleMale;
        }

        public static float ResolveHipSweepBelowHorizontalDegrees(WeaponHolsterArchetype archetype)
        {
            switch (archetype)
            {
                case WeaponHolsterArchetype.HipCurvedBlade: return HipCurvedBladeSweepBelowHorizDeg;
                case WeaponHolsterArchetype.HipDagger: return HipDaggerSweepBelowHorizDeg;
                case WeaponHolsterArchetype.HipAxeOrMace: return HipAxeOrMaceSweepBelowHorizDeg;
                case WeaponHolsterArchetype.HipFanOrWand: return HipFanOrWandSweepBelowHorizDeg;
                case WeaponHolsterArchetype.HipPistol: return HipPistolSweepBelowHorizDeg;
                default: return HipSwordSweepBelowHorizDeg;
            }
        }

        /// <summary>
        /// Calcula o deslocamento local de empunhadura na mão (palma real do rig + compensação 3D do cabo da arma).
        /// </summary>
        public static MountVec3 ComputeHandGripOffset(
            RigHolsterMetrics rig,
            WeaponMountMetrics weapon,
            bool isLeftHand,
            MountQuat handRotation,
            float drawnScale)
        {
            float palmX = isLeftHand ? 0.006f : -0.006f;
            float palmY = rig != null ? (isLeftHand ? rig.LeftPalmY : rig.RightPalmY) : 0.046f;
            float palmZ = rig != null ? (isLeftHand ? rig.LeftPalmInnerZ : rig.RightPalmInnerZ) : 0.026f;
            var palm = new MountVec3(palmX, palmY, palmZ);
            if (weapon == null) return palm;
            var scaledGrip = weapon.GripLocal * drawnScale;
            return palm - handRotation.Rotate(scaledGrip);
        }

        /// <summary>
        /// Largura lateral efetiva do quadril incluindo coxa/glúteo logo abaixo do cinto (evita clipping de
        /// leques/lâminas em avatares cuja coxa é mais larga que a cintura, ex.: avatar_f01), com teto de +55mm
        /// sobre o quadril para não criar folga excessiva em vestes muito largas.
        /// </summary>
        public static float ResolveEffectiveHipSurfaceX(RigHolsterMetrics rig, float sideSign)
        {
            float hipSide = sideSign < 0f ? rig.HipLeftHalfX : rig.HipRightHalfX;
            return Math.Max(hipSide, Math.Min(rig.ThighHalfX, hipSide + 0.055f));
        }

        /// <summary>
        /// Calcula a pose exata de bainha no osso Hips (metros, espaço local do osso com rootScale = 1.0).
        /// Alinha a face chata da lâmina (ThinAxis) paralela à normal lateral do quadril (±X), varre a ponta
        /// para trás e para baixo em ~50-55° abaixo da horizontal a partir da linha do cinto (hipBeltY + 0.03m),
        /// respeita coxa/glúteo, compensa espelhamento X em pistolas esquerdas e mantém folga rente de 10mm.
        /// </summary>
        public static MountPoseMeters ComputeHipHolsterTransform(
            RigHolsterMetrics rig,
            WeaponMountMetrics weapon,
            bool isLeftHand,
            float hipArmorExtraMeters = 0f,
            float drawnScaleOverride = -1f,
            bool mirrorScaleX = false)
        {
            rig = rig ?? Rigs["avatar_m01"];
            float armorExtra = Math.Max(0f, Math.Min(0.08f, hipArmorExtraMeters));
            float leftHipSign = rig.LeftHipSignX >= 0f ? 1f : -1f;
            float fwdSign = rig.FwdSignZ >= 0f ? 1f : -1f;
            float sideSign = isLeftHand ? -leftHipSign : leftHipSign;

            WeaponHolsterArchetype arch = weapon != null ? weapon.Archetype : WeaponHolsterArchetype.HipSword;
            bool isPistol = arch == WeaponHolsterArchetype.HipPistol;
            bool thinIsX = weapon != null && weapon.ThinAxis == 'X';

            float drawnScale = drawnScaleOverride > 0f ? drawnScaleOverride : ResolveDrawnWeaponScale(weapon, rig.IsFemale);
            float holsterScale = drawnScale * BackHolsterScaleFactor;
            float halfThick = (weapon != null ? weapon.HalfThickness : 0.025f) * holsterScale;

            float sweepDeg = ResolveHipSweepBelowHorizontalDegrees(arch);
            float theta = sweepDeg * Deg2Rad;
            float s = (float)Math.Sin(theta);
            float c = (float)Math.Cos(theta);

            // +Y da arma (cabo -> ponta/cano) desce para trás no plano sagital (Y-Z)
            var dirY = new MountVec3(0f, -s, -c * fwdSign).Normalized;
            MountQuat rot;
            if (thinIsX)
            {
                // Ex.: w1m_t1_maca_fungo_lunar: alinha o eixo fino X com a normal externa do quadril (±X)
                var dirX = new MountVec3(sideSign, 0f, 0f);
                var dirZ = MountVec3.Cross(dirX, dirY).Normalized;
                rot = MountQuat.FromBasis(dirX, dirY, dirZ);
            }
            else
            {
                // Padrão das lâminas/curvas/pistolas: face plana (Z) 100% paralela ao quadril (±X),
                // largura/curva (X) contida no plano sagital (Y-Z) — zero "garra de caranguejo"!
                var dirX = isPistol
                    ? new MountVec3(0f, -c, s * fwdSign).Normalized   // Topo/mira da pistola para frente, coronha para trás
                    : new MountVec3(0f, c, -s * fwdSign).Normalized;  // Curva/chifres varrem limpos para trás e para cima
                var dirZ = MountVec3.Cross(dirX, dirY).Normalized;
                rot = MountQuat.FromBasis(dirX, dirY, dirZ);
            }

            float hipSurfaceX = ResolveEffectiveHipSurfaceX(rig, sideSign) + armorExtra;
            float targetX = sideSign * (hipSurfaceX + halfThick + HipFlushClearanceMeters);
            float targetY = rig.HipBeltY + HipBeltLiftMeters;
            float targetZ = HipForwardOffsetMeters * fwdSign;

            // Meia-lua larga compacta (ex.: wpn_ultra_meialua_runica, len=0.78m, maxX-gripX > 0.35m): abaixa o arco
            // para repousar entre coxa e cintura em vez de subir até a axila (excluindo lâminas longas como wpn_leg_hibrida!).
            bool isWideCrescent = weapon != null
                && arch == WeaponHolsterArchetype.HipCurvedBlade
                && weapon.TotalLength < 0.95f
                && (weapon.MaxX - weapon.GripX) > 0.35f;
            if (isWideCrescent)
                targetY -= 0.24f;

            // Evita arrastar a ponta de espadas longas no chão (elevação máxima controlada de 12cm no cinto)
            if (weapon != null && !isPistol && !isWideCrescent)
            {
                float tipDist = Math.Max(0f, weapon.MaxY - weapon.GripY) * holsterScale;
                float predictedTipWorldY = rig.HipsWorldY + targetY - tipDist * s;
                if (predictedTipWorldY < MinHipTipWorldYMeters)
                {
                    float lift = Math.Min(MaxHipTipLiftMeters, MinHipTipWorldYMeters - predictedTipWorldY);
                    targetY += lift;
                }
            }

            var grip = weapon != null ? weapon.GripLocal : MountVec3.Zero;
            if (mirrorScaleX)
                grip = new MountVec3(-grip.X, grip.Y, grip.Z);
            var scaledGrip = grip * holsterScale;
            var localPos = new MountVec3(targetX, targetY, targetZ) - rot.Rotate(scaledGrip);

            return new MountPoseMeters(localPos, rot, holsterScale, HipFlushClearanceMeters, hipSurfaceX, arch);
        }

        /// <summary>
        /// Calcula a pose exata de bainha no osso Spine2 (metros, espaço local do osso com rootScale = 1.0).
        /// Espadões (BackGreatswordHiltUp) ficam com o PUNHO PARA CIMA sobre o ombro direito (+Y apontando para
        /// baixo-esquerda rumo ao quadril esquerdo); armas com ThinAxis='X' giram 90° em Y para ficarem chatas nas costas;
        /// escudos (incluindo boss_escudo_fornalha_kargos) ficam centralizados a 12mm da parede traseira interna.
        /// </summary>
        public static MountPoseMeters ComputeBackHolsterTransform(
            RigHolsterMetrics rig,
            WeaponMountMetrics weapon,
            bool isLeftHand,
            float chestBackArmorExtraMeters = 0f,
            float drawnScaleOverride = -1f)
        {
            rig = rig ?? Rigs["avatar_m01"];
            float armorExtra = Math.Max(0f, Math.Min(0.08f, chestBackArmorExtraMeters));
            float backSign = rig.BackSignZ <= 0f ? -1f : 1f;
            float rightSign = rig.RightSignX >= 0f ? 1f : -1f;
            float backSurfaceZ = Math.Max(0.015f, rig.BackDepthZ) + armorExtra;

            WeaponHolsterArchetype arch = weapon != null ? weapon.Archetype : WeaponHolsterArchetype.BackPolearmOrHeavy;
            float drawnScale = drawnScaleOverride > 0f ? drawnScaleOverride : ResolveDrawnWeaponScale(weapon, rig.IsFemale);
            float holsterScale = drawnScale * BackHolsterScaleFactor;

            if (arch == WeaponHolsterArchetype.BackShield)
            {
                bool kiteFrontPosZ = weapon != null && weapon.ShieldFrontFaceSignZ > 0;
                float backWall = (weapon != null ? weapon.ShieldBackWallDepthMeters : 0.036f) * holsterScale;
                float outZ = (backSurfaceZ + backWall + BackFlushClearanceMeters) * backSign;
                var sPos = new MountVec3(rig.SpineCenterX, 0.045f, outZ);
                var sRot = MountQuat.FromEulerDegrees(BackShieldTiltDeg * -backSign, kiteFrontPosZ ? 180f : 0f, 0f);
                return new MountPoseMeters(sPos, sRot, holsterScale, BackFlushClearanceMeters, backSurfaceZ, arch);
            }

            bool thinIsX = weapon != null && weapon.ThinAxis == 'X';
            float halfThick = (weapon != null ? weapon.HalfThickness : 0.032f) * holsterScale;
            float outBackZ = (backSurfaceZ + halfThick + BackFlushClearanceMeters) * backSign;

            if (arch == WeaponHolsterArchetype.BackGreatswordHiltUp)
            {
                // PUNHO PARA CIMA sobre o ombro direito (+X, +Y); lâmina (+Y local) aponta para BAIXO-ESQUERDA (-X, -Y)
                float rollRad = BackDiagonalAngleDeg * Deg2Rad;
                float pitchRad = BackPitchAwayDeg * Deg2Rad;
                float sx = isLeftHand ? 1f : -1f; // right-hand sword tilts tip toward left (-X)
                var dirY = new MountVec3(
                    sx * (float)Math.Sin(rollRad) * rightSign,
                    -(float)Math.Cos(rollRad),
                    (float)Math.Sin(pitchRad) * backSign).Normalized;
                var dirZ = new MountVec3(0f, 0f, backSign);
                var dirX = MountVec3.Cross(dirY, dirZ).Normalized;
                dirZ = MountVec3.Cross(dirX, dirY).Normalized;
                MountQuat rot = MountQuat.FromBasis(dirX, dirY, dirZ);

                float lateralX = rig.SpineCenterX + (isLeftHand ? -BackGreatswordLateralX : BackGreatswordLateralX) * rightSign;
                float gripTargetY = BackGreatswordGripYOffset;
                if (weapon != null)
                {
                    float tipDrop = Math.Max(0f, weapon.MaxY - weapon.GripY) * holsterScale * (float)Math.Cos(rollRad);
                    float predictedTipWorldY = rig.Spine2WorldY + gripTargetY - tipDrop;
                    if (predictedTipWorldY < 0.25f)
                        gripTargetY += Math.Min(0.14f, 0.25f - predictedTipWorldY);
                }

                var grip = weapon != null ? weapon.GripLocal : MountVec3.Zero;
                var rotGrip = rot.Rotate(grip * holsterScale);
                var pos = new MountVec3(lateralX - rotGrip.X, gripTargetY - rotGrip.Y, outBackZ - rotGrip.Z);
                return new MountPoseMeters(pos, rot, holsterScale, BackFlushClearanceMeters, backSurfaceZ, arch);
            }

            // Demais armas 2M (machados, marretas, cajados, lanças, foices, arcos, rifles): diagonal plana sobre escápulas
            bool isBow = arch == WeaponHolsterArchetype.BackBow;
            bool isRifle = arch == WeaponHolsterArchetype.BackRifle;
            float dRoll = (isBow ? BackBowDiagonalAngleDeg : BackDiagonalAngleDeg) * Deg2Rad;
            float dPitch = BackPitchAwayDeg * Deg2Rad;
            float signX = isLeftHand ? -1f : 1f;
            var pDirY = new MountVec3(
                signX * (float)Math.Sin(dRoll) * rightSign,
                (float)Math.Cos(dRoll),
                (float)Math.Sin(dPitch) * backSign).Normalized;
            MountQuat pRot;
            if (thinIsX)
            {
                // Ex.: wpn_ultra_foice_ampulheta (lâmina larga em Z, fina em X): deita chata nas costas em vez de espetar 53cm!
                var pDirX = new MountVec3(0f, 0f, backSign);
                var pDirZ = MountVec3.Cross(pDirX, pDirY).Normalized;
                pDirX = MountVec3.Cross(pDirY, pDirZ).Normalized;
                pRot = MountQuat.FromBasis(pDirX, pDirY, pDirZ);
            }
            else
            {
                var pDirZ = new MountVec3(0f, 0f, backSign);
                var pDirX = MountVec3.Cross(pDirY, pDirZ).Normalized;
                pDirZ = MountVec3.Cross(pDirX, pDirY).Normalized;
                pRot = MountQuat.FromBasis(pDirX, pDirY, pDirZ);
            }

            float worldLen = weapon != null ? weapon.TotalLength * holsterScale : 1.30f;
            float anchorLat = rig.SpineCenterX + (isLeftHand ? -0.020f : 0.020f) * rightSign;
            float anchorY = worldLen > 1.85f ? -0.060f : -0.010f;
            // Marretas/foices maciças deitadas (ThinAxis='X'): desce levemente a âncora para afastar a cabeça da nuca!
            if (thinIsX && arch == WeaponHolsterArchetype.BackPolearmOrHeavy)
                anchorY -= worldLen > 1.05f ? 0.090f : 0.050f;
            float xCenterWeight = (isBow || isRifle) ? 1.0f : 0.35f;

            var center = weapon != null ? weapon.CenterLocal : MountVec3.Zero;
            var weightedCenter = new MountVec3(center.X * xCenterWeight, center.Y, center.Z) * holsterScale;
            var rotCenter = pRot.Rotate(weightedCenter);
            var anchor = new MountVec3(anchorLat, anchorY, outBackZ);
            // Para armas ThinAxis=X, compensa o centro de profundidade (GripX, CenterY, CenterZ) rotacionado para Z dorsal
            float zRef = thinIsX
                ? pRot.Rotate(new MountVec3((weapon != null ? weapon.GripX : 0f) * holsterScale, center.Y * holsterScale, center.Z * holsterScale)).Z
                : rotCenter.Z;
            var finalPos = new MountVec3(anchor.X - rotCenter.X, anchor.Y - rotCenter.Y, anchor.Z - zRef);

            return new MountPoseMeters(finalPos, pRot, holsterScale, BackFlushClearanceMeters, backSurfaceZ, arch);
        }

        /// <summary>Calcula folga esperada da superfície traseira/interna ao corpo para testes exaustivos 84x48.</summary>
        public static float ComputeSurfaceClearanceMeters(RigHolsterMetrics rig, WeaponMountMetrics weapon, MountPoseMeters pose, bool isLeftHand, bool mirrorScaleX = false)
        {
            if (weapon == null || rig == null) return pose.SurfaceClearanceMeters;
            if (!weapon.IsBackArchetype)
            {
                float leftHipSign = rig.LeftHipSignX >= 0f ? 1f : -1f;
                float sideSign = isLeftHand ? -leftHipSign : leftHipSign;
                float hipSurface = ResolveEffectiveHipSurfaceX(rig, sideSign);
                var grip = weapon.GripLocal;
                if (mirrorScaleX) grip = new MountVec3(-grip.X, grip.Y, grip.Z);
                var gripWorld = pose.LocalPositionMeters + pose.LocalRotation.Rotate(grip * pose.WorldScale);
                float halfThick = weapon.HalfThickness * pose.WorldScale;
                return Math.Abs(gripWorld.X) - halfThick - hipSurface;
            }
            else
            {
                float backSurface = Math.Max(0.015f, rig.BackDepthZ);
                if (weapon.Archetype == WeaponHolsterArchetype.BackShield)
                {
                    float backWall = weapon.ShieldBackWallDepthMeters * pose.WorldScale;
                    return Math.Abs(pose.LocalPositionMeters.Z) - backWall - backSurface;
                }
                float halfThick = weapon.HalfThickness * pose.WorldScale;
                if (weapon.Archetype == WeaponHolsterArchetype.BackGreatswordHiltUp)
                {
                    var gripWorld = pose.LocalPositionMeters + pose.LocalRotation.Rotate(weapon.GripLocal * pose.WorldScale);
                    return Math.Abs(gripWorld.Z) - halfThick - backSurface;
                }
                var refLocal = weapon.ThinAxis == 'X'
                    ? new MountVec3(weapon.GripX * pose.WorldScale, weapon.CenterY * pose.WorldScale, weapon.CenterZ * pose.WorldScale)
                    : weapon.CenterLocal * pose.WorldScale;
                var refWorld = pose.LocalPositionMeters + pose.LocalRotation.Rotate(refLocal);
                return Math.Abs(refWorld.Z) - halfThick - backSurface;
            }
        }
    }
}
