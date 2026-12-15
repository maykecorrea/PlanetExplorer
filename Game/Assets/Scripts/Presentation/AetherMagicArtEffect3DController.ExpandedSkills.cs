using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Coreografias 3D Exclusivas AAA para as 143 Skills Desmembradas, Núcleo Primordial,
    /// Heróis Lendários Desmembrados, Graduação &amp; Espécies (ZERO fallback, ZERO duplicatas!).
    /// Usa os 10 Meshes Blender AAA em Pool + 4 Shaders HLSL HDR + 14 Texturas Flow + Geometria 3D Dinâmica.
    /// </summary>
    public sealed partial class MagicArtEffectRunner
    {
        private void AddAaaAccent(
            VfxMeshKind mesh, VfxShaderKind shader, VfxTextureKind tex,
            Color col, Vector3 p0, Vector3 p1, Quaternion rot, Vector3 spin,
            Vector3 s0, Vector3 sMid, Vector3 s1, float delay, float dur, float power = 3.0f, float arc = 0f)
        {
            Color core = new Color(col.r * 2.4f + 0.7f, col.g * 2.4f + 0.7f, col.b * 2.4f + 0.7f, 1f);
            AddPooledMeshFx(mesh, shader, tex, VfxTextureKind.VoronoiEnergy, col, core, power,
                p0, p1, arc, rot, spin, s0, sMid, s1, delay, dur, animateDissolve: true, shaderSpinSpeed: 0.9f);
        }

        private bool TryBuildExpandedSkillPattern(SkillChoreographySpec spec, Vector3 cGround, Vector3 tGround, Quaternion lookRot, Color c1, Color c2)
        {
            switch (spec.VfxPattern)
            {
                // ==================== 1. SUCATEIRO (4) ====================
                case MagicArtEffectPattern.ShrapnelKineticArc:
                    for (int i = 0; i < 3; i++)
                    {
                        Vector3 off = _rightFlat * ((i - 1) * 0.24f);
                        AddAaaAccent(VfxMeshKind.ShardSpike, VfxShaderKind.ErosionSlash, VfxTextureKind.PierceStreak,
                            i == 1 ? c2 : c1, _caster + off, _target + off * 0.4f, lookRot * Quaternion.Euler(90f, 0f, i * 40f),
                            new Vector3(0f, 0f, 720f), Vector3.one * 0.28f, Vector3.one * (0.42f * _scale), Vector3.zero, i * 0.05f, 0.34f, 3.2f, 0.9f + i * 0.2f);
                    }
                    AddRing(_target, lookRot * Quaternion.Euler(90f, 0f, 0f), 16, 0.10f, 1.05f * _scale, 0f, 0f, 0.10f, 260f, c1, 0.24f, 0.36f);
                    AddBurst(_target, c2, 22, 0.14f, 4.4f, 0.45f);
                    return true;

                case MagicArtEffectPattern.FieldSutureSpray:
                    AddBeam(_caster, _target, 12, 0.35f, 0.04f, 0.16f, 0.04f, true, c2, 0f, 0.44f);
                    AddAaaAccent(VfxMeshKind.RibbonSpiral, VfxShaderKind.EnergyFresnel, VfxTextureKind.FluidWisps,
                        c2, tGround, tGround + Vector3.up * 0.4f, Quaternion.identity, new Vector3(0f, 260f, 0f),
                        Vector3.one * 0.45f, Vector3.one * (1.15f * _scale), Vector3.one * 1.4f, 0.16f, 0.72f, 2.6f);
                    AddBurst(_target, c1, 24, 0.18f, 2.2f, 0.72f);
                    return true;

                case MagicArtEffectPattern.TitaniumPlateAdapt:
                    for (int i = 0; i < 6; i++)
                    {
                        float a = i * 60f * Mathf.Deg2Rad;
                        Vector3 pOut = _caster + new Vector3(Mathf.Cos(a), 0.15f, Mathf.Sin(a)) * (1.35f * _scale);
                        Vector3 pIn = _caster + new Vector3(Mathf.Cos(a), 0.05f, Mathf.Sin(a)) * (0.58f * _scale);
                        AddProp(PrimitiveType.Cube, pOut, pIn, 0f, new Vector3(0.32f, 0.48f, 0.07f), new Vector3(0.36f, 0.56f, 0.08f), Vector3.zero,
                            new Vector3(0f, i * 60f, 0f), i % 2 == 0 ? c1 : c2, i * 0.04f, 0.68f);
                    }
                    AddAaaAccent(VfxMeshKind.DomeHemi, VfxShaderKind.EnergyFresnel, VfxTextureKind.AnuCircle,
                        c2, cGround, cGround, Quaternion.identity, new Vector3(0f, 120f, 0f),
                        Vector3.one * 0.5f, Vector3.one * (1.28f * _scale), Vector3.one * 1.45f, 0.18f, 0.75f, 2.8f);
                    return true;

                case MagicArtEffectPattern.ZeroPointLastStand:
                    AddAaaAccent(VfxMeshKind.DomeHemi, VfxShaderKind.EnergyFresnel, VfxTextureKind.ImpactStar,
                        c2, cGround, cGround, Quaternion.identity, new Vector3(0f, 220f, 0f),
                        Vector3.one * 0.2f, Vector3.one * (2.2f * _scale), Vector3.one * (2.8f * _scale), 0f, 0.72f, 3.8f);
                    AddAaaAccent(VfxMeshKind.ShockwaveTorus, VfxShaderKind.ShockwaveRing, VfxTextureKind.ShockwaveRing,
                        c1, cGround + Vector3.up * 0.2f, cGround + Vector3.up * 0.25f, Quaternion.identity, new Vector3(0f, -260f, 0f),
                        Vector3.one * 0.3f, Vector3.one * (2.4f * _scale), Vector3.one * (3.2f * _scale), 0.12f, 0.65f, 3.6f);
                    AddHelix(cGround, 0.4f, 1.55f * _scale, 2.6f, 3.0f, 0f, 340f, 0.14f, false, c2, 0.04f, 0.85f);
                    AddBurst(_caster, c1, 44, 0.22f, 6.2f, 0.85f);
                    return true;

                // ==================== 2. BIO-ALQUIMISTA (6) ====================
                case MagicArtEffectPattern.NanosoroEmeraldSplash:
                    AddProp(PrimitiveType.Capsule, _caster, _target, 1.5f, Vector3.one * 0.16f, Vector3.one * 0.22f, Vector3.zero, new Vector3(520f, 200f, 340f), c1, 0f, 0.40f);
                    AddAaaAccent(VfxMeshKind.DomeHemi, VfxShaderKind.EnergyFresnel, VfxTextureKind.CausticsFine,
                        c1, tGround, tGround, Quaternion.identity, new Vector3(0f, 180f, 0f),
                        Vector3.one * 0.2f, Vector3.one * (1.25f * _scale), Vector3.one * 1.5f, 0.36f, 0.62f, 2.8f);
                    AddBurst(_target, c2, 32, 0.18f, 3.2f, 0.75f);
                    return true;

                case MagicArtEffectPattern.CorrosiveAcidAmpoule:
                    AddProp(PrimitiveType.Capsule, _caster, _target, 1.35f, Vector3.one * 0.18f, Vector3.one * 0.24f, Vector3.zero, new Vector3(-480f, 320f, 260f), c1, 0f, 0.38f);
                    AddAaaAccent(VfxMeshKind.GroundDisc, VfxShaderKind.GroundRuneDecal, VfxTextureKind.SmokeDissolve,
                        c1, tGround + Vector3.up * 0.04f, tGround + Vector3.up * 0.04f, Quaternion.identity, new Vector3(0f, 110f, 0f),
                        Vector3.one * 0.3f, Vector3.one * (1.85f * _scale), Vector3.one * (2.1f * _scale), 0.34f, 0.85f, 3.2f);
                    AddAaaAccent(VfxMeshKind.VortexFunnel, VfxShaderKind.EnergyFresnel, VfxTextureKind.FluidWisps,
                        c2, tGround, tGround + Vector3.up * 0.4f, Quaternion.identity, new Vector3(0f, -240f, 0f),
                        Vector3.one * 0.35f, Vector3.one * (1.3f * _scale), Vector3.one * 1.6f, 0.36f, 0.75f, 3.0f);
                    AddBurst(_target, c1, 30, 0.20f, 3.6f, 0.72f);
                    return true;

                case MagicArtEffectPattern.AntitoxinCrystalMist:
                    AddAaaAccent(VfxMeshKind.RibbonSpiral, VfxShaderKind.EnergyFresnel, VfxTextureKind.CausticsFine,
                        c2, tGround, tGround + Vector3.up * 1.1f, Quaternion.identity, new Vector3(0f, 290f, 0f),
                        Vector3.one * 0.9f, Vector3.one * (1.2f * _scale), Vector3.one * 0.3f, 0f, 0.80f, 2.8f);
                    AddRing(tGround, Quaternion.identity, 28, 1.25f * _scale, 0.18f, 1.8f, 0.1f, 0.11f, -260f, c1, 0.06f, 0.76f);
                    AddBurst(_target, c1, 24, 0.16f, 2.6f, 0.74f);
                    return true;

                case MagicArtEffectPattern.EterCellBlueInjection:
                    AddProp(PrimitiveType.Cylinder, _caster, _target + Vector3.up * 0.4f, 1.1f, new Vector3(0.11f, 0.24f, 0.11f), new Vector3(0.15f, 0.28f, 0.15f), Vector3.zero, new Vector3(420f, 420f, 0f), c1, 0f, 0.38f);
                    AddAaaAccent(VfxMeshKind.VortexFunnel, VfxShaderKind.EnergyFresnel, VfxTextureKind.VoronoiEnergy,
                        c1, tGround, tGround + Vector3.up * 0.6f, Quaternion.identity, new Vector3(0f, 320f, 0f),
                        Vector3.one * 0.3f, Vector3.one * (1.15f * _scale), Vector3.one * 0.2f, 0.32f, 0.78f, 3.0f);
                    AddHelix(tGround, 0.85f, 0.35f, 2.2f, 3.0f, 0f, 240f, 0.10f, false, c2, 0.34f, 0.82f);
                    return true;

                case MagicArtEffectPattern.QuantumDefibPulse:
                    for (int i = 0; i < 4; i++)
                        AddBeam(_target + Vector3.up * 1.8f + _rightFlat * ((i - 1.5f) * 0.35f), tGround, 10, 0f, 0.20f, 0.12f, 0.03f, false, i % 2 == 0 ? c1 : c2, i * 0.09f, 0.42f);
                    AddAaaAccent(VfxMeshKind.ShockwaveTorus, VfxShaderKind.ShockwaveRing, VfxTextureKind.LightningArc,
                        c2, tGround + Vector3.up * 0.25f, tGround + Vector3.up * 1.6f, Quaternion.identity, new Vector3(0f, 320f, 0f),
                        Vector3.one * 0.35f, Vector3.one * (1.45f * _scale), Vector3.one * (1.85f * _scale), 0.14f, 0.68f, 3.4f);
                    AddBurst(_target, c1, 32, 0.16f, 4.2f, 0.68f);
                    return true;

                case MagicArtEffectPattern.ConvergencePanaceaDome:
                    AddAaaAccent(VfxMeshKind.DomeHemi, VfxShaderKind.EnergyFresnel, VfxTextureKind.AnuCircle,
                        c1, cGround, cGround, Quaternion.identity, new Vector3(0f, 95f, 0f),
                        Vector3.one * 0.4f, Vector3.one * (2.6f * _scale), Vector3.one * (3.1f * _scale), 0f, 1.05f, 3.0f);
                    AddAaaAccent(VfxMeshKind.GroundDisc, VfxShaderKind.GroundRuneDecal, VfxTextureKind.AnuCircle,
                        c2, cGround + Vector3.up * 0.04f, cGround + Vector3.up * 0.04f, Quaternion.identity, new Vector3(0f, -110f, 0f),
                        Vector3.one * 0.6f, Vector3.one * (2.8f * _scale), Vector3.one * (3.2f * _scale), 0.08f, 0.98f, 2.8f);
                    AddHelix(cGround, 2.1f * _scale, 0.8f * _scale, 2.6f, 2.5f, 0f, 180f, 0.12f, false, c2, 0.10f, 0.95f);
                    AddBurst(_caster, c1, 38, 0.20f, 4.0f, 0.95f);
                    return true;

                // ==================== 3. VANGUARDA (6) ====================
                case MagicArtEffectPattern.BastionGravityCrest:
                    AddAaaAccent(VfxMeshKind.GroundDisc, VfxShaderKind.GroundRuneDecal, VfxTextureKind.AnuCircle,
                        c1, cGround + Vector3.up * 0.05f, cGround + Vector3.up * 0.05f, Quaternion.identity, new Vector3(0f, 140f, 0f),
                        Vector3.one * 0.4f, Vector3.one * (2.3f * _scale), Vector3.one * (2.6f * _scale), 0f, 0.88f, 3.2f);
                    AddRing(cGround, Quaternion.identity, 28, 2.6f * _scale, 0.35f, 0.55f, 0.25f, 0.18f, -240f, c2, 0.08f, 0.70f);
                    AddRing(cGround, Quaternion.identity, 28, 0.35f, 2.4f * _scale, 0.25f, 0.85f, 0.14f, 240f, c1, 0.18f, 0.65f);
                    return true;

                case MagicArtEffectPattern.CopperWeaponFracture:
                    AddAaaAccent(VfxMeshKind.SlashDoubleCross, VfxShaderKind.ErosionSlash, VfxTextureKind.SlashBrush,
                        c1, _target, _target, lookRot * Quaternion.Euler(25f, 0f, 45f), new Vector3(0f, 0f, 160f),
                        Vector3.one * 0.6f, Vector3.one * (1.55f * _scale), Vector3.one * 1.85f, 0f, 0.45f, 3.4f);
                    AddAaaAccent(VfxMeshKind.ShockwaveTorus, VfxShaderKind.ShockwaveRing, VfxTextureKind.ShatterRing,
                        c2, _target, _target, lookRot * Quaternion.Euler(90f, 0f, 0f), new Vector3(0f, 0f, -240f),
                        Vector3.one * 0.2f, Vector3.one * (1.4f * _scale), Vector3.one * 1.7f, 0.10f, 0.46f, 3.2f);
                    AddBurst(_target, c1, 28, 0.16f, 5.2f, 0.52f);
                    return true;

                case MagicArtEffectPattern.PlateArmorShatterImpact:
                    AddSlash(_target, lookRot * Quaternion.Euler(78f, 0f, -15f), 1.65f * _scale, -120f, 240f, 0.24f, c1, 0f, 0.42f);
                    for (int i = 0; i < 8; i++)
                    {
                        float a = i * 45f * Mathf.Deg2Rad;
                        Vector3 end = _target + new Vector3(Mathf.Cos(a), 0.25f + (i % 3) * 0.25f, Mathf.Sin(a)) * (1.65f * _scale);
                        AddProp(PrimitiveType.Cube, _target, end, 0.35f, new Vector3(0.22f, 0.14f, 0.06f), new Vector3(0.28f, 0.18f, 0.08f), Vector3.zero,
                            new Vector3(480f, 360f, 540f), i % 2 == 0 ? c2 : c1, 0.10f, 0.62f);
                    }
                    AddAaaAccent(VfxMeshKind.GroundDisc, VfxShaderKind.GroundRuneDecal, VfxTextureKind.GroundCrack,
                        c1, tGround + Vector3.up * 0.04f, tGround + Vector3.up * 0.04f, Quaternion.identity, Vector3.zero,
                        Vector3.one * 0.4f, Vector3.one * (1.7f * _scale), Vector3.one * 1.85f, 0.12f, 0.72f, 3.0f);
                    return true;

                case MagicArtEffectPattern.KineticIronFootSeal:
                    AddAaaAccent(VfxMeshKind.ChronoRings, VfxShaderKind.EnergyFresnel, VfxTextureKind.AnuCircle,
                        c1, tGround + Vector3.up * 0.18f, tGround + Vector3.up * 0.12f, Quaternion.identity, new Vector3(0f, -280f, 0f),
                        Vector3.one * 1.45f, Vector3.one * (0.85f * _scale), Vector3.one * 0.75f, 0f, 0.78f, 3.0f);
                    for (int i = 0; i < 4; i++)
                    {
                        float a = (i * 90f + 45f) * Mathf.Deg2Rad;
                        Vector3 p = tGround + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (0.75f * _scale);
                        AddAaaAccent(VfxMeshKind.ShardSpike, VfxShaderKind.EnergyFresnel, VfxTextureKind.VoronoiEnergy,
                            c2, p + Vector3.up * 1.3f, p + Vector3.up * 0.15f, Quaternion.Euler(180f, i * 90f, 15f), Vector3.zero,
                            Vector3.one * 0.25f, Vector3.one * 0.55f, Vector3.one * 0.48f, 0.08f + i * 0.04f, 0.64f, 3.2f);
                    }
                    return true;

                case MagicArtEffectPattern.MagneticEtherDrainSlash:
                    AddAaaAccent(VfxMeshKind.SlashArc, VfxShaderKind.ErosionSlash, VfxTextureKind.LightningArc,
                        c1, _target, _target, lookRot * Quaternion.Euler(65f, 0f, 30f), new Vector3(0f, 240f, 0f),
                        Vector3.one * 0.7f, Vector3.one * (1.55f * _scale), Vector3.one * 1.8f, 0f, 0.42f, 3.4f);
                    AddBeam(_target, _caster, 14, 0.65f, 0.09f, 0.16f, 0.04f, true, c2, 0.16f, 0.62f);
                    AddBeam(_target + Vector3.up * 0.4f, _caster + Vector3.up * 0.2f, 14, -0.35f, 0.07f, 0.10f, 0.03f, true, c1, 0.22f, 0.58f);
                    AddBurst(_caster, c2, 20, 0.14f, 2.8f, 0.55f);
                    return true;

                case MagicArtEffectPattern.TitanSeismicCraterSlam:
                    AddAaaAccent(VfxMeshKind.GroundDisc, VfxShaderKind.GroundRuneDecal, VfxTextureKind.GroundCrack,
                        c1, tGround + Vector3.up * 0.05f, tGround + Vector3.up * 0.05f, Quaternion.identity, Vector3.zero,
                        Vector3.one * 0.5f, Vector3.one * (2.8f * _scale), Vector3.one * (3.1f * _scale), 0.10f, 0.95f, 3.6f);
                    AddAaaAccent(VfxMeshKind.ShockwaveTorus, VfxShaderKind.ShockwaveRing, VfxTextureKind.ShockwaveRing,
                        c2, tGround + Vector3.up * 0.2f, tGround + Vector3.up * 0.35f, Quaternion.identity, new Vector3(0f, 180f, 0f),
                        Vector3.one * 0.4f, Vector3.one * (2.6f * _scale), Vector3.one * (3.4f * _scale), 0.12f, 0.72f, 3.8f);
                    for (int i = 0; i < 8; i++)
                    {
                        float a = i * 45f * Mathf.Deg2Rad;
                        Vector3 p = tGround + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (1.45f * _scale);
                        AddAaaAccent(VfxMeshKind.ShardSpike, VfxShaderKind.EnergyFresnel, VfxTextureKind.GroundCrack,
                            i % 2 == 0 ? c1 : c2, p - Vector3.up * 0.4f, p + Vector3.up * 0.55f, Quaternion.Euler(-18f, i * 45f, 0f), Vector3.zero,
                            Vector3.one * 0.35f, Vector3.one * (0.85f * _scale), Vector3.one * 0.2f, 0.14f + i * 0.02f, 0.68f, 3.2f);
                    }
                    AddBurst(_target, c1, 42, 0.22f, 6.4f, 0.75f);
                    return true;

                // ==================== 4. ATIRADOR DE FÓTONS (6) ====================
                case MagicArtEffectPattern.SolarRingFocusedArrow:
                    AddAaaAccent(VfxMeshKind.ChronoRings, VfxShaderKind.EnergyFresnel, VfxTextureKind.AnuCircle,
                        c1, _caster + _dirFlat * 0.65f, _caster + _dirFlat * 0.65f, lookRot * Quaternion.Euler(90f, 0f, 0f),
                        new Vector3(0f, 0f, 420f), Vector3.one * 1.15f, Vector3.one * 0.25f, Vector3.zero, 0f, 0.34f, 3.4f);
                    AddBeam(_caster, _target + _dirFlat * 0.8f, 8, 0f, 0f, 0.26f * _scale, 0.03f, true, c2, 0.18f, 0.44f);
                    AddAaaAccent(VfxMeshKind.ShockwaveTorus, VfxShaderKind.ShockwaveRing, VfxTextureKind.ImpactStar,
                        c1, _target, _target, lookRot * Quaternion.Euler(90f, 0f, 0f), Vector3.zero,
                        Vector3.one * 0.15f, Vector3.one * (1.35f * _scale), Vector3.one * 1.65f, 0.24f, 0.44f, 3.4f);
                    return true;

                case MagicArtEffectPattern.StasisKneeLockBeam:
                    Vector3 kneePos = tGround + Vector3.up * 0.45f;
                    AddBeam(_caster, kneePos, 8, 0f, 0.02f, 0.14f, 0.03f, true, c1, 0f, 0.32f);
                    AddAaaAccent(VfxMeshKind.ChronoRings, VfxShaderKind.EnergyFresnel, VfxTextureKind.QuantumClock,
                        c2, kneePos, kneePos, Quaternion.identity, new Vector3(0f, -340f, 0f),
                        Vector3.one * 1.25f, Vector3.one * 0.65f, Vector3.one * 0.55f, 0.16f, 0.74f, 3.2f);
                    AddBurst(kneePos, c1, 20, 0.12f, 3.8f, 0.48f);
                    return true;

                case MagicArtEffectPattern.TwinRecoilVaultShot:
                    AddBeam(_caster + _rightFlat * 0.20f, _target + _rightFlat * 0.12f, 6, 0f, 0f, 0.15f, 0.03f, true, c1, 0f, 0.30f);
                    AddBeam(_caster - _rightFlat * 0.20f, _target - _rightFlat * 0.12f, 6, 0f, 0f, 0.15f, 0.03f, true, c2, 0.12f, 0.30f);
                    AddAaaAccent(VfxMeshKind.RibbonSpiral, VfxShaderKind.ErosionSlash, VfxTextureKind.PierceStreak,
                        c2, _caster, _caster - _dirFlat * 1.2f + Vector3.up * 0.6f, lookRot, new Vector3(0f, 0f, 480f),
                        Vector3.one * 0.4f, Vector3.one * 0.95f, Vector3.zero, 0.05f, 0.48f, 3.0f, 0.55f);
                    AddBurst(_target, c2, 24, 0.14f, 4.6f, 0.45f);
                    return true;

                case MagicArtEffectPattern.PhotonArmorPierceRay:
                    Vector3 pierceEnd = _target + _dirFlat * (3.2f * _scale);
                    AddBeam(_caster, pierceEnd, 8, 0f, 0f, 0.36f * _scale, 0.04f, false, c1, 0.04f, 0.52f);
                    AddBeam(_caster, pierceEnd, 8, 0f, 0.01f, 0.18f * _scale, 0.02f, false, c2, 0.04f, 0.56f);
                    for (int i = 0; i < 3; i++)
                    {
                        Vector3 p = Vector3.Lerp(_caster, pierceEnd, 0.30f + i * 0.28f);
                        AddAaaAccent(VfxMeshKind.ShockwaveTorus, VfxShaderKind.ShockwaveRing, VfxTextureKind.ShockwaveRing,
                            c2, p, p, lookRot * Quaternion.Euler(90f, 0f, 0f), Vector3.zero,
                            Vector3.one * 0.2f, Vector3.one * (1.25f * _scale), Vector3.one * 1.55f, 0.08f + i * 0.06f, 0.42f, 3.6f);
                    }
                    return true;

                case MagicArtEffectPattern.HoloHeadshotReticle:
                    Vector3 head = _target + Vector3.up * 0.65f;
                    AddAaaAccent(VfxMeshKind.ChronoRings, VfxShaderKind.EnergyFresnel, VfxTextureKind.QuantumClock,
                        c2, head, head, lookRot * Quaternion.Euler(90f, 0f, 0f), new Vector3(0f, 0f, 360f),
                        Vector3.one * 1.35f, Vector3.one * 0.32f, Vector3.one * 0.15f, 0f, 0.34f, 3.6f);
                    AddBeam(_caster + Vector3.up * 0.25f, head, 6, 0f, 0f, 0.20f, 0.02f, true, c1, 0.26f, 0.32f);
                    AddAaaAccent(VfxMeshKind.GroundDisc, VfxShaderKind.ShockwaveRing, VfxTextureKind.ImpactStar,
                        c1, head, head, lookRot * Quaternion.Euler(90f, 0f, 0f), new Vector3(0f, 0f, -240f),
                        Vector3.one * 0.2f, Vector3.one * (1.45f * _scale), Vector3.one * 1.8f, 0.32f, 0.42f, 4.0f);
                    AddBurst(head, c1, 34, 0.16f, 6.2f, 0.55f);
                    return true;

                case MagicArtEffectPattern.OrbitalPhotonRainDiamond:
                    for (int i = 0; i < 9; i++)
                    {
                        float a = i * 40f * Mathf.Deg2Rad;
                        float rad = (i == 0 ? 0f : (i % 2 == 0 ? 1.55f : 0.85f)) * _scale;
                        Vector3 hit = tGround + new Vector3(Mathf.Cos(a) * rad, 0.06f, Mathf.Sin(a) * rad);
                        Vector3 sky = hit + new Vector3(0.4f, 5.2f, -0.4f);
                        float d = i * 0.05f;
                        AddBeam(sky, hit, 6, 0f, 0f, 0.18f, 0.03f, true, i % 2 == 0 ? c1 : c2, d, 0.36f);
                        AddAaaAccent(VfxMeshKind.ShockwaveTorus, VfxShaderKind.ShockwaveRing, VfxTextureKind.ImpactStar,
                            c2, hit, hit, Quaternion.identity, Vector3.zero,
                            Vector3.one * 0.15f, Vector3.one * 0.95f, Vector3.one * 1.25f, d + 0.22f, 0.38f, 3.2f);
                    }
                    AddAaaAccent(VfxMeshKind.GroundDisc, VfxShaderKind.GroundRuneDecal, VfxTextureKind.AnuCircle,
                        c1, tGround + Vector3.up * 0.05f, tGround + Vector3.up * 0.05f, Quaternion.identity, new Vector3(0f, 120f, 0f),
                        Vector3.one * 0.5f, Vector3.one * (2.5f * _scale), Vector3.one * 2.8f, 0.05f, 0.92f, 3.0f);
                    return true;

                // ==================== 5. SAQUEADOR (5) ====================
                case MagicArtEffectPattern.SilverBackstabTwinArc:
                    AddAaaAccent(VfxMeshKind.SlashDoubleCross, VfxShaderKind.ErosionSlash, VfxTextureKind.SlashBrush,
                        c1, _target, _target, lookRot * Quaternion.Euler(15f, 25f, -35f), new Vector3(0f, 340f, 0f),
                        Vector3.one * 0.6f, Vector3.one * (1.45f * _scale), Vector3.one * 1.7f, 0f, 0.34f, 3.6f);
                    AddSlash(_target, lookRot * Quaternion.Euler(-20f, 180f, 35f), 1.45f * _scale, -120f, 220f, 0.18f, c2, 0.10f, 0.32f);
                    AddBurst(_target, c2, 24, 0.12f, 5.4f, 0.42f);
                    return true;

                case MagicArtEffectPattern.GoldenCreditSiphonLine:
                    AddBeam(_caster, _target, 10, 0.12f, 0.02f, 0.09f, 0.05f, true, c1, 0f, 0.30f);
                    for (int i = 0; i < 5; i++)
                        AddProp(PrimitiveType.Cylinder, _target, _caster, 0.45f + i * 0.14f, new Vector3(0.16f, 0.04f, 0.16f), new Vector3(0.20f, 0.05f, 0.20f), Vector3.zero,
                            new Vector3(360f, 540f, 180f), i % 2 == 0 ? c1 : c2, 0.18f + i * 0.06f, 0.48f);
                    AddBurst(_caster, c1, 20, 0.14f, 3.0f, 0.55f);
                    return true;

                case MagicArtEffectPattern.OpticalSmokePhaseDash:
                    AddAaaAccent(VfxMeshKind.DomeHemi, VfxShaderKind.EnergyFresnel, VfxTextureKind.SmokeDissolve,
                        c1, cGround, cGround, Quaternion.identity, new Vector3(0f, 210f, 0f),
                        Vector3.one * 0.3f, Vector3.one * (1.55f * _scale), Vector3.one * 2.1f, 0f, 0.64f, 2.4f);
                    AddBeam(_caster, _target, 10, 0.2f, 0.08f, 0.32f, 0.04f, true, c2, 0.06f, 0.36f);
                    AddBurst(_caster, c1, 26, 0.24f, 3.8f, 0.60f);
                    return true;

                case MagicArtEffectPattern.MagneticGearExtraction:
                    AddBeam(_caster, _target, 12, 0.22f, 0.04f, 0.11f, 0.07f, true, c1, 0f, 0.34f);
                    AddAaaAccent(VfxMeshKind.ShockwaveTorus, VfxShaderKind.ShockwaveRing, VfxTextureKind.ShatterRing,
                        c2, _target, _target, lookRot * Quaternion.Euler(90f, 0f, 0f), new Vector3(0f, 0f, 320f),
                        Vector3.one * 0.2f, Vector3.one * (1.3f * _scale), Vector3.one * 1.55f, 0.20f, 0.42f, 3.4f);
                    AddBeam(_target, _caster, 12, 0.55f, 0.06f, 0.14f, 0.04f, true, c2, 0.26f, 0.48f);
                    return true;

                case MagicArtEffectPattern.QuantumPhantomHeistBlades:
                    for (int i = 0; i < 6; i++)
                    {
                        float a = i * 60f * Mathf.Deg2Rad;
                        Vector3 from = _target + new Vector3(Mathf.Cos(a), 0.25f, Mathf.Sin(a)) * (1.9f * _scale);
                        Vector3 to = _target - new Vector3(Mathf.Cos(a), -0.15f, Mathf.Sin(a)) * (1.3f * _scale);
                        AddBeam(from, to, 6, 0f, 0.02f, 0.18f, 0.03f, true, i % 2 == 0 ? c1 : c2, i * 0.06f, 0.32f);
                    }
                    AddAaaAccent(VfxMeshKind.SlashDoubleCross, VfxShaderKind.ErosionSlash, VfxTextureKind.SlashBrush,
                        c1, _target, _target, Quaternion.Euler(20f, 45f, 15f), new Vector3(0f, 480f, 0f),
                        Vector3.one * 0.6f, Vector3.one * (2.0f * _scale), Vector3.one * 2.4f, 0.34f, 0.48f, 3.8f);
                    AddBurst(_target, c2, 42, 0.18f, 6.8f, 0.68f);
                    return true;

                // ==================== 6. LUMINAR (5) ====================
                case MagicArtEffectPattern.SolarEclipseRestorePillar:
                    AddAaaAccent(VfxMeshKind.VortexFunnel, VfxShaderKind.EnergyFresnel, VfxTextureKind.CausticsFine,
                        c1, tGround, tGround + Vector3.up * 0.5f, Quaternion.identity, new Vector3(0f, 160f, 0f),
                        Vector3.one * 0.45f, Vector3.one * (1.45f * _scale), Vector3.one * 1.1f, 0f, 0.90f, 3.0f);
                    AddAaaAccent(VfxMeshKind.GroundDisc, VfxShaderKind.GroundRuneDecal, VfxTextureKind.AnuCircle,
                        c2, tGround + Vector3.up * 0.04f, tGround + Vector3.up * 0.04f, Quaternion.identity, new Vector3(0f, -120f, 0f),
                        Vector3.one * 0.3f, Vector3.one * (1.85f * _scale), Vector3.one * 2.1f, 0.06f, 0.85f, 2.8f);
                    AddBurst(_target, c2, 26, 0.18f, 2.8f, 0.85f);
                    return true;

                case MagicArtEffectPattern.SolarGoldPhysicalAegis:
                    AddAaaAccent(VfxMeshKind.DomeHemi, VfxShaderKind.EnergyFresnel, VfxTextureKind.AnuCircle,
                        c1, tGround, tGround, Quaternion.identity, new Vector3(0f, 120f, 0f),
                        Vector3.one * 0.35f, Vector3.one * (1.45f * _scale), Vector3.one * 1.6f, 0f, 0.92f, 3.2f);
                    AddRing(tGround, Quaternion.Euler(45f, 0f, 0f), 32, 0.4f, 1.4f * _scale, 0.9f, 0.9f, 0.11f, 200f, c2, 0.10f, 0.82f);
                    return true;

                case MagicArtEffectPattern.SilverVioletArcaneShell:
                    AddAaaAccent(VfxMeshKind.DomeHemi, VfxShaderKind.EnergyFresnel, VfxTextureKind.VoronoiEnergy,
                        c2, tGround, tGround, Quaternion.identity, new Vector3(0f, -150f, 0f),
                        Vector3.one * 0.35f, Vector3.one * (1.48f * _scale), Vector3.one * 1.62f, 0f, 0.94f, 3.2f);
                    AddAaaAccent(VfxMeshKind.ChronoRings, VfxShaderKind.EnergyFresnel, VfxTextureKind.AnuCircle,
                        c1, tGround + Vector3.up * 0.95f, tGround + Vector3.up * 0.95f, Quaternion.Euler(35f, 0f, 35f),
                        new Vector3(0f, 220f, 0f), Vector3.one * 0.5f, Vector3.one * (1.35f * _scale), Vector3.one * 1.45f, 0.08f, 0.86f, 2.8f);
                    return true;

                case MagicArtEffectPattern.PureLightPurifyWave:
                    AddAaaAccent(VfxMeshKind.ShockwaveTorus, VfxShaderKind.ShockwaveRing, VfxTextureKind.ShockwaveRing,
                        c1, tGround + Vector3.up * 0.15f, tGround + Vector3.up * 1.85f, Quaternion.identity, new Vector3(0f, 240f, 0f),
                        Vector3.one * 0.3f, Vector3.one * (1.7f * _scale), Vector3.one * (2.2f * _scale), 0f, 0.78f, 3.2f);
                    AddBurst(_target, c2, 30, 0.16f, 3.4f, 0.78f);
                    return true;

                case MagicArtEffectPattern.CelestialAuroraResurrect:
                    AddAaaAccent(VfxMeshKind.VortexFunnel, VfxShaderKind.EnergyFresnel, VfxTextureKind.CausticsFine,
                        c2, tGround, tGround + Vector3.up * 1.2f, Quaternion.identity, new Vector3(0f, 190f, 0f),
                        Vector3.one * 0.4f, Vector3.one * (1.75f * _scale), Vector3.one * 0.9f, 0f, 1.10f, 3.4f);
                    for (int side = -1; side <= 1; side += 2)
                        for (int f = 0; f < 4; f++)
                            AddBeam(_target + _rightFlat * (side * 0.2f) + Vector3.up * (0.25f + f * 0.18f),
                                _target + _rightFlat * (side * (1.35f + f * 0.32f) * _scale) + Vector3.up * (0.95f + f * 0.34f),
                                8, 0.35f, 0.02f, 0.17f, 0.03f, true, f % 2 == 0 ? c1 : c2, 0.10f + f * 0.06f, 0.95f);
                    AddBurst(_target, c1, 36, 0.20f, 3.6f, 1.0f);
                    return true;

                // ==================== 7. ARCANISTA DE PLASMA (1) ====================
                case MagicArtEffectPattern.QuantumTransmuteRay:
                    AddBeam(_caster, _target, 16, 0.25f, 0.12f, 0.22f, 0.05f, true, c1, 0f, 0.46f);
                    AddAaaAccent(VfxMeshKind.RibbonSpiral, VfxShaderKind.EnergyFresnel, VfxTextureKind.VoronoiEnergy,
                        c2, tGround, tGround + Vector3.up * 0.6f, Quaternion.identity, new Vector3(0f, -380f, 0f),
                        Vector3.one * 1.25f, Vector3.one * (0.75f * _scale), Vector3.one * 0.25f, 0.20f, 0.72f, 3.4f);
                    AddBurst(_target, c2, 28, 0.18f, 3.4f, 0.65f);
                    return true;

                // ==================== 8. PSIÔNICO (4) ====================
                case MagicArtEffectPattern.IndigoOpticalBlindMist:
                    Vector3 eyeLvl = _target + Vector3.up * 0.55f;
                    AddAaaAccent(VfxMeshKind.DomeHemi, VfxShaderKind.EnergyFresnel, VfxTextureKind.SmokeDissolve,
                        c1, eyeLvl - Vector3.up * 0.35f, eyeLvl - Vector3.up * 0.2f, Quaternion.identity, new Vector3(0f, 220f, 0f),
                        Vector3.one * 0.3f, Vector3.one * (1.15f * _scale), Vector3.one * 1.4f, 0f, 0.82f, 2.8f);
                    AddRing(eyeLvl, Quaternion.Euler(20f, 0f, 15f), 24, 1.2f * _scale, 0.25f, 0f, 0f, 0.10f, 280f, c2, 0.08f, 0.68f);
                    return true;

                case MagicArtEffectPattern.CrimsonVocalSealCross:
                    Vector3 mouth = _target + Vector3.up * 0.45f;
                    AddAaaAccent(VfxMeshKind.SlashDoubleCross, VfxShaderKind.ErosionSlash, VfxTextureKind.SlashBrush,
                        c1, mouth, mouth, lookRot * Quaternion.Euler(0f, 0f, 45f), new Vector3(0f, 0f, 90f),
                        Vector3.one * 0.3f, Vector3.one * (1.2f * _scale), Vector3.one * 1.35f, 0f, 0.68f, 3.4f);
                    AddRing(mouth, lookRot * Quaternion.Euler(90f, 0f, 0f), 16, 1.3f * _scale, 0.38f, 0f, 0f, 0.12f, -260f, c2, 0.10f, 0.65f);
                    return true;

                case MagicArtEffectPattern.NeuralShortCircuitWave:
                    Vector3 brain = _target + Vector3.up * 0.70f;
                    for (int i = 0; i < 3; i++)
                        AddRing(brain, Quaternion.Euler(i * 55f, i * 40f, 0f), 24, 0.25f, (1.1f + i * 0.3f) * _scale, 0f, 0f, 0.11f, (i % 2 == 0 ? 1 : -1) * 340f, i % 2 == 0 ? c1 : c2, i * 0.08f, 0.68f);
                    AddBeam(brain + _rightFlat * 0.8f, brain - _rightFlat * 0.8f, 12, 0.15f, 0.22f, 0.12f, 0.03f, false, c2, 0.12f, 0.56f);
                    AddBurst(brain, c1, 26, 0.15f, 3.8f, 0.64f);
                    return true;

                case MagicArtEffectPattern.SignalCutoffGreyAura:
                    AddAaaAccent(VfxMeshKind.DomeHemi, VfxShaderKind.EnergyFresnel, VfxTextureKind.SmokeDissolve,
                        c1, tGround, tGround, Quaternion.identity, new Vector3(0f, -90f, 0f),
                        Vector3.one * 1.65f, Vector3.one * (1.05f * _scale), Vector3.one * 0.25f, 0f, 0.85f, 2.2f);
                    AddRing(tGround, Quaternion.identity, 28, 1.8f * _scale, 0.2f, 0.9f, 0.15f, 0.14f, -180f, c2, 0.06f, 0.78f);
                    return true;

                // ==================== 9. CRONOMANTE ESTELAR (4) ====================
                case MagicArtEffectPattern.IndigoAstrolabeSlow:
                    AddAaaAccent(VfxMeshKind.ChronoRings, VfxShaderKind.GroundRuneDecal, VfxTextureKind.QuantumClock,
                        c1, tGround + Vector3.up * 0.08f, tGround + Vector3.up * 0.08f, Quaternion.identity, new Vector3(0f, -95f, 0f),
                        Vector3.one * 1.6f, Vector3.one * (1.35f * _scale), Vector3.one * 1.2f, 0f, 0.92f, 3.0f);
                    AddRing(tGround, Quaternion.identity, 32, 1.55f * _scale, 0.55f, 1.6f, 0.1f, 0.12f, -120f, c2, 0.12f, 0.82f);
                    return true;

                case MagicArtEffectPattern.AntiGravityLevitateField:
                    AddAaaAccent(VfxMeshKind.GroundDisc, VfxShaderKind.GroundRuneDecal, VfxTextureKind.CausticsFine,
                        c1, tGround + Vector3.up * 0.05f, tGround + Vector3.up * 0.05f, Quaternion.identity, new Vector3(0f, 140f, 0f),
                        Vector3.one * 0.3f, Vector3.one * (1.5f * _scale), Vector3.one * 1.65f, 0f, 0.88f, 2.8f);
                    for (int i = 0; i < 6; i++)
                    {
                        float a = i * 60f * Mathf.Deg2Rad;
                        Vector3 p0 = tGround + new Vector3(Mathf.Cos(a) * 0.75f, 0.08f, Mathf.Sin(a) * 0.75f);
                        AddProp(PrimitiveType.Cube, p0, p0 + Vector3.up * (1.25f + (i % 2) * 0.45f), 0f, Vector3.one * 0.12f, Vector3.one * 0.18f, Vector3.zero,
                            new Vector3(120f, 240f, 180f), i % 2 == 0 ? c1 : c2, i * 0.05f, 0.85f);
                    }
                    return true;

                case MagicArtEffectPattern.TriPrismPhaseReflect:
                    for (int i = 0; i < 3; i++)
                    {
                        float a = i * 120f * Mathf.Deg2Rad;
                        Vector3 p = tGround + new Vector3(Mathf.Cos(a) * 0.95f * _scale, 0.95f, Mathf.Sin(a) * 0.95f * _scale);
                        AddAaaAccent(VfxMeshKind.ShardSpike, VfxShaderKind.EnergyFresnel, VfxTextureKind.CausticsFine,
                            i % 2 == 0 ? c1 : c2, p, p + Vector3.up * 0.15f, Quaternion.Euler(0f, i * 120f, 0f),
                            new Vector3(0f, 240f, 0f), Vector3.one * 0.2f, new Vector3(0.55f, 0.95f, 0.18f) * _scale, Vector3.zero, i * 0.06f, 0.92f, 3.2f);
                    }
                    AddRing(tGround, Quaternion.identity, 24, 0.85f * _scale, 1.15f * _scale, 0.95f, 0.95f, 0.10f, 260f, c2, 0.05f, 0.90f);
                    return true;

                case MagicArtEffectPattern.SingularityGravityWell:
                    AddAaaAccent(VfxMeshKind.VortexFunnel, VfxShaderKind.EnergyFresnel, VfxTextureKind.VoronoiEnergy,
                        c1, _target + Vector3.up * 0.5f, _target + Vector3.up * 0.35f, Quaternion.Euler(180f, 0f, 0f), new Vector3(0f, -420f, 0f),
                        Vector3.one * (2.1f * _scale), Vector3.one * 0.45f, Vector3.one * (1.8f * _scale), 0f, 0.86f, 3.6f);
                    AddProp(PrimitiveType.Sphere, _target + Vector3.up * 0.45f, _target + Vector3.up * 0.45f, 0f, Vector3.one * 0.25f, Vector3.one * (0.95f * _scale), Vector3.zero,
                        new Vector3(0f, -360f, 0f), c2, 0.05f, 0.82f);
                    AddRing(tGround, Quaternion.identity, 36, 2.4f * _scale, 0.2f, 0.2f, 0.45f, 0.18f, -380f, c1, 0f, 0.72f);
                    return true;

                // ==================== 10. TERRAFORMADOR (6) ====================
                case MagicArtEffectPattern.TectonicAmberStonePillars:
                    for (int i = 0; i < 5; i++)
                    {
                        float a = i * 72f * Mathf.Deg2Rad;
                        Vector3 p = tGround + new Vector3(Mathf.Cos(a) * 0.95f * _scale, 0f, Mathf.Sin(a) * 0.95f * _scale);
                        AddAaaAccent(VfxMeshKind.ShardSpike, VfxShaderKind.EnergyFresnel, VfxTextureKind.GroundCrack,
                            i % 2 == 0 ? c1 : c2, p - Vector3.up * 0.45f, p + Vector3.up * 0.75f, Quaternion.Euler(0f, i * 72f, 0f), Vector3.zero,
                            Vector3.one * 0.35f, new Vector3(0.55f, 1.35f, 0.55f) * _scale, Vector3.one * 0.15f, i * 0.05f, 0.74f, 3.0f);
                    }
                    AddAaaAccent(VfxMeshKind.GroundDisc, VfxShaderKind.GroundRuneDecal, VfxTextureKind.GroundCrack,
                        c2, tGround + Vector3.up * 0.04f, tGround + Vector3.up * 0.04f, Quaternion.identity, Vector3.zero,
                        Vector3.one * 0.4f, Vector3.one * (2.0f * _scale), Vector3.one * 2.2f, 0.04f, 0.82f, 3.0f);
                    return true;

                case MagicArtEffectPattern.CrystalTurquoiseTidalWave:
                    AddAaaAccent(VfxMeshKind.SlashArc, VfxShaderKind.EnergyFresnel, VfxTextureKind.CausticsFine,
                        c1, cGround + Vector3.up * 0.55f, tGround + _dirFlat * 0.9f + Vector3.up * 0.55f, lookRot, Vector3.zero,
                        new Vector3(1.1f, 0.8f, 0.8f) * _scale, new Vector3(2.2f, 1.45f, 1.4f) * _scale, new Vector3(2.6f, 0.4f, 1.8f) * _scale, 0f, 0.68f, 3.2f);
                    AddRing(tGround, Quaternion.identity, 32, 0.25f, 2.2f * _scale, 0.1f, 0.35f, 0.16f, 180f, c2, 0.20f, 0.62f);
                    AddBurst(_target, c2, 34, 0.20f, 4.6f, 0.68f);
                    return true;

                case MagicArtEffectPattern.EmeraldVioletSporeCloud:
                    AddAaaAccent(VfxMeshKind.DomeHemi, VfxShaderKind.EnergyFresnel, VfxTextureKind.SmokeDissolve,
                        c1, tGround, tGround, Quaternion.identity, new Vector3(0f, 120f, 0f),
                        Vector3.one * 0.4f, Vector3.one * (1.85f * _scale), Vector3.one * 2.2f, 0f, 0.92f, 2.8f);
                    AddHelix(tGround, 1.25f * _scale, 0.55f * _scale, 2.2f, 2.5f, 0f, 170f, 0.11f, false, c2, 0.08f, 0.88f);
                    AddBurst(_target, c2, 36, 0.16f, 2.6f, 0.95f);
                    return true;

                case MagicArtEffectPattern.GoldenSolarWindFlare:
                    AddAaaAccent(VfxMeshKind.VortexFunnel, VfxShaderKind.ErosionSlash, VfxTextureKind.FluidWisps,
                        c1, _caster, _target + _dirFlat * 1.1f, lookRot * Quaternion.Euler(90f, 0f, 0f), new Vector3(0f, 0f, 360f),
                        Vector3.one * 0.55f, Vector3.one * (1.75f * _scale), Vector3.one * 2.2f, 0f, 0.62f, 3.6f);
                    AddBurst(_target, c2, 32, 0.20f, 5.8f, 0.64f);
                    return true;

                case MagicArtEffectPattern.GlacialCryoBloomSpikes:
                    for (int i = 0; i < 7; i++)
                    {
                        float a = i * (360f / 7f) * Mathf.Deg2Rad;
                        Vector3 p = tGround + new Vector3(Mathf.Cos(a) * 1.05f * _scale, 0f, Mathf.Sin(a) * 1.05f * _scale);
                        AddAaaAccent(VfxMeshKind.ShardSpike, VfxShaderKind.EnergyFresnel, VfxTextureKind.CausticsFine,
                            i % 2 == 0 ? c1 : c2, p - Vector3.up * 0.3f, p + Vector3.up * 0.65f, Quaternion.Euler(-22f, i * 51f, 0f), Vector3.zero,
                            Vector3.one * 0.25f, new Vector3(0.45f, 1.25f, 0.45f) * _scale, Vector3.one * 0.12f, i * 0.04f, 0.80f, 3.2f);
                    }
                    AddRing(tGround, Quaternion.identity, 6, 0.25f, 1.95f * _scale, 0.06f, 0.06f, 0.14f, 90f, c2, 0.10f, 0.78f);
                    return true;

                case MagicArtEffectPattern.PlanetaryTriBiomePulse:
                    // 3 ondas sucessivas: Raízes Esmeralda -> Magma Solar -> Cristal Ciano
                    AddAaaAccent(VfxMeshKind.ShockwaveTorus, VfxShaderKind.ShockwaveRing, VfxTextureKind.AnuCircle,
                        c1, tGround + Vector3.up * 0.15f, tGround + Vector3.up * 0.25f, Quaternion.identity, new Vector3(0f, 180f, 0f),
                        Vector3.one * 0.4f, Vector3.one * (2.6f * _scale), Vector3.one * (3.4f * _scale), 0f, 0.65f, 3.4f);
                    AddAaaAccent(VfxMeshKind.ShockwaveTorus, VfxShaderKind.ShockwaveRing, VfxTextureKind.GroundCrack,
                        c2, tGround + Vector3.up * 0.22f, tGround + Vector3.up * 0.35f, Quaternion.identity, new Vector3(0f, -210f, 0f),
                        Vector3.one * 0.4f, Vector3.one * (2.8f * _scale), Vector3.one * (3.6f * _scale), 0.18f, 0.65f, 3.6f);
                    AddAaaAccent(VfxMeshKind.DomeHemi, VfxShaderKind.EnergyFresnel, VfxTextureKind.CausticsFine,
                        Color.cyan, tGround, tGround, Quaternion.identity, new Vector3(0f, 150f, 0f),
                        Vector3.one * 0.5f, Vector3.one * (2.5f * _scale), Vector3.one * (3.2f * _scale), 0.34f, 0.72f, 3.6f);
                    AddBurst(_target, c2, 48, 0.22f, 6.8f, 0.85f);
                    return true;

                // ==================== 11. LANÇADOR ORBITAL (6) ====================
                case MagicArtEffectPattern.PiercingLanceTwinBeam:
                    Vector3 endPos = _target + _dirFlat * (2.2f * _scale);
                    AddBeam(_caster, endPos, 8, 0f, 0f, 0.24f * _scale, 0.03f, true, c1, 0f, 0.38f);
                    AddAaaAccent(VfxMeshKind.ShardSpike, VfxShaderKind.ErosionSlash, VfxTextureKind.PierceStreak,
                        c2, _caster, endPos, lookRot * Quaternion.Euler(90f, 0f, 0f), new Vector3(0f, 0f, 540f),
                        Vector3.one * 0.35f, new Vector3(0.45f, 1.4f, 0.45f) * _scale, Vector3.zero, 0.02f, 0.36f, 3.4f);
                    return true;

                case MagicArtEffectPattern.TacticalThrusterLowJump:
                    AddAaaAccent(VfxMeshKind.VortexFunnel, VfxShaderKind.ErosionSlash, VfxTextureKind.PierceStreak,
                        c1, _target + Vector3.up * 3.2f, tGround + Vector3.up * 0.15f, Quaternion.Euler(180f, 0f, 0f), new Vector3(0f, 420f, 0f),
                        Vector3.one * 0.45f, Vector3.one * (1.25f * _scale), Vector3.one * 0.25f, 0f, 0.42f, 3.4f);
                    AddRing(tGround, Quaternion.identity, 24, 0.2f, 1.75f * _scale, 0.08f, 0.08f, 0.14f, 240f, c2, 0.28f, 0.46f);
                    return true;

                case MagicArtEffectPattern.AntiAirSkyPierceLance:
                    AddBeam(tGround, tGround + Vector3.up * (4.8f * _scale), 10, 0f, 0.08f, 0.28f * _scale, 0.04f, true, c1, 0f, 0.46f);
                    AddAaaAccent(VfxMeshKind.ShockwaveTorus, VfxShaderKind.ShockwaveRing, VfxTextureKind.LightningArc,
                        c2, tGround + Vector3.up * 0.4f, tGround + Vector3.up * 3.4f, Quaternion.identity, new Vector3(0f, 360f, 0f),
                        Vector3.one * 0.3f, Vector3.one * (1.35f * _scale), Vector3.one * 1.6f, 0.08f, 0.52f, 3.4f);
                    return true;

                case MagicArtEffectPattern.SupersonicMachSweep360:
                    AddAaaAccent(VfxMeshKind.SlashArc, VfxShaderKind.ErosionSlash, VfxTextureKind.SlashBrush,
                        c1, _caster, _caster, Quaternion.identity, new Vector3(0f, 720f, 0f),
                        Vector3.one * 0.6f, Vector3.one * (2.4f * _scale), Vector3.one * (2.8f * _scale), 0f, 0.48f, 3.4f);
                    AddAaaAccent(VfxMeshKind.ShockwaveTorus, VfxShaderKind.ShockwaveRing, VfxTextureKind.ShockwaveRing,
                        c2, cGround + Vector3.up * 0.7f, cGround + Vector3.up * 0.7f, Quaternion.identity, new Vector3(0f, -480f, 0f),
                        Vector3.one * 0.4f, Vector3.one * (2.3f * _scale), Vector3.one * (2.9f * _scale), 0.06f, 0.50f, 3.4f);
                    return true;

                case MagicArtEffectPattern.OrbitalDropMachCone:
                    AddAaaAccent(VfxMeshKind.VortexFunnel, VfxShaderKind.EnergyFresnel, VfxTextureKind.PierceStreak,
                        c2, tGround + Vector3.up * 4.8f, tGround + Vector3.up * 0.1f, Quaternion.Euler(180f, 0f, 0f), new Vector3(0f, 520f, 0f),
                        Vector3.one * 0.6f, Vector3.one * (1.9f * _scale), Vector3.one * 0.3f, 0f, 0.48f, 3.8f);
                    AddAaaAccent(VfxMeshKind.GroundDisc, VfxShaderKind.GroundRuneDecal, VfxTextureKind.GroundCrack,
                        c1, tGround + Vector3.up * 0.05f, tGround + Vector3.up * 0.05f, Quaternion.identity, Vector3.zero,
                        Vector3.one * 0.5f, Vector3.one * (2.6f * _scale), Vector3.one * 2.9f, 0.32f, 0.75f, 3.6f);
                    AddBurst(_target, c1, 38, 0.20f, 6.2f, 0.65f);
                    return true;

                case MagicArtEffectPattern.CometLanceOrbitalImpact:
                    Vector3 cometSky = tGround + new Vector3(-1.4f, 6.0f, -1.4f);
                    AddBeam(cometSky, tGround, 12, 0f, 0.05f, 0.44f * _scale, 0.08f, true, c1, 0f, 0.52f);
                    AddAaaAccent(VfxMeshKind.DomeHemi, VfxShaderKind.EnergyFresnel, VfxTextureKind.ImpactStar,
                        c2, tGround, tGround, Quaternion.identity, new Vector3(0f, 240f, 0f),
                        Vector3.one * 0.4f, Vector3.one * (2.7f * _scale), Vector3.one * (3.5f * _scale), 0.32f, 0.74f, 4.0f);
                    AddAaaAccent(VfxMeshKind.ShockwaveTorus, VfxShaderKind.ShockwaveRing, VfxTextureKind.ShockwaveRing,
                        c1, tGround + Vector3.up * 0.15f, tGround + Vector3.up * 0.2f, Quaternion.identity, new Vector3(0f, -260f, 0f),
                        Vector3.one * 0.4f, Vector3.one * (3.0f * _scale), Vector3.one * (3.8f * _scale), 0.34f, 0.70f, 3.8f);
                    AddBurst(_target, c2, 52, 0.24f, 7.2f, 0.85f);
                    return true;

                // ==================== 12. EMISSÁRIO (6) ====================
                case MagicArtEffectPattern.CourageGoldenSoundRings:
                    for (int i = 0; i < 4; i++)
                        AddRing(Vector3.Lerp(_caster, _target, i / 3f), lookRot * Quaternion.Euler(90f, 0f, 0f), 28, 0.25f, (0.95f + i * 0.25f) * _scale, 0f, 0f, 0.10f, 220f, i % 2 == 0 ? c1 : c2, i * 0.08f, 0.56f);
                    AddBurst(_target, c1, 22, 0.16f, 2.8f, 0.65f);
                    return true;

                case MagicArtEffectPattern.DreadCrimsonShockPulse:
                    AddAaaAccent(VfxMeshKind.ShockwaveTorus, VfxShaderKind.ShockwaveRing, VfxTextureKind.ShatterRing,
                        c1, _caster + _dirFlat * 0.5f, _target, lookRot * Quaternion.Euler(90f, 0f, 0f), new Vector3(0f, 0f, -320f),
                        Vector3.one * 0.35f, Vector3.one * (1.65f * _scale), Vector3.one * 2.1f, 0f, 0.54f, 3.4f);
                    AddBurst(_target, c2, 26, 0.16f, 4.4f, 0.55f);
                    return true;

                case MagicArtEffectPattern.CrystalTuningForkAttune:
                    AddAaaAccent(VfxMeshKind.ChronoRings, VfxShaderKind.EnergyFresnel, VfxTextureKind.CausticsFine,
                        c1, _target + Vector3.up * 0.55f, _target + Vector3.up * 0.65f, Quaternion.identity, new Vector3(0f, 320f, 0f),
                        Vector3.one * 0.25f, Vector3.one * (1.15f * _scale), Vector3.one * 1.4f, 0f, 0.78f, 3.0f);
                    AddHelix(tGround, 0.75f, 0.25f, 2.1f, 3.0f, 0f, 280f, 0.08f, false, c2, 0.06f, 0.80f);
                    return true;

                case MagicArtEffectPattern.AlphaSleepSpiralWave:
                    AddAaaAccent(VfxMeshKind.RibbonSpiral, VfxShaderKind.EnergyFresnel, VfxTextureKind.FluidWisps,
                        c1, tGround + Vector3.up * 1.6f, tGround + Vector3.up * 0.1f, Quaternion.identity, new Vector3(0f, -210f, 0f),
                        Vector3.one * 1.3f, Vector3.one * (0.85f * _scale), Vector3.one * 0.35f, 0f, 0.92f, 2.8f);
                    AddRing(tGround, Quaternion.identity, 28, 1.4f * _scale, 0.3f, 1.5f, 0.2f, 0.10f, -150f, c2, 0.12f, 0.85f);
                    return true;

                case MagicArtEffectPattern.NeuralFuryRedPulse:
                    AddAaaAccent(VfxMeshKind.VortexFunnel, VfxShaderKind.ErosionSlash, VfxTextureKind.LightningArc,
                        c1, tGround, tGround + Vector3.up * 0.5f, Quaternion.identity, new Vector3(0f, 380f, 0f),
                        Vector3.one * 0.35f, Vector3.one * (1.35f * _scale), Vector3.one * 1.65f, 0f, 0.68f, 3.6f);
                    AddBurst(_target + Vector3.up * 0.5f, c2, 28, 0.16f, 4.6f, 0.62f);
                    return true;

                case MagicArtEffectPattern.CosmicBellVerdictDoom:
                    Vector3 bellTop = tGround + Vector3.up * 2.6f;
                    AddAaaAccent(VfxMeshKind.DomeHemi, VfxShaderKind.EnergyFresnel, VfxTextureKind.QuantumClock,
                        c1, bellTop, bellTop - Vector3.up * 0.35f, Quaternion.identity, new Vector3(0f, 140f, 0f),
                        Vector3.one * 0.25f, Vector3.one * (1.35f * _scale), Vector3.one * 0.4f, 0f, 0.95f, 3.4f);
                    AddAaaAccent(VfxMeshKind.GroundDisc, VfxShaderKind.GroundRuneDecal, VfxTextureKind.QuantumClock,
                        c2, tGround + Vector3.up * 0.05f, tGround + Vector3.up * 0.05f, Quaternion.identity, new Vector3(0f, -180f, 0f),
                        Vector3.one * 0.4f, Vector3.one * (2.2f * _scale), Vector3.one * 2.5f, 0.18f, 0.92f, 3.2f);
                    AddRing(tGround, Quaternion.identity, 36, 0.3f, 2.5f * _scale, 0.15f, 0.15f, 0.18f, 240f, c1, 0.26f, 0.74f);
                    return true;

                // ==================== 13. INVOCADOR CÓSMICO (8) ====================
                case MagicArtEffectPattern.SummonValkyrieCryoStorm:
                    AddAaaAccent(VfxMeshKind.VortexFunnel, VfxShaderKind.EnergyFresnel, VfxTextureKind.CausticsFine,
                        c1, tGround + Vector3.up * 3.8f, tGround + Vector3.up * 0.2f, Quaternion.Euler(180f, 0f, 0f), new Vector3(0f, 360f, 0f),
                        Vector3.one * 0.5f, Vector3.one * (2.1f * _scale), Vector3.one * 1.4f, 0f, 0.90f, 3.4f);
                    for (int i = 0; i < 6; i++)
                    {
                        float a = i * 60f * Mathf.Deg2Rad;
                        Vector3 p = tGround + new Vector3(Mathf.Cos(a) * 1.35f * _scale, 0f, Mathf.Sin(a) * 1.35f * _scale);
                        AddAaaAccent(VfxMeshKind.ShardSpike, VfxShaderKind.EnergyFresnel, VfxTextureKind.CausticsFine,
                            c2, p + Vector3.up * 2.8f, p + Vector3.up * 0.2f, Quaternion.Euler(180f, i * 60f, 0f), Vector3.zero,
                            Vector3.one * 0.3f, new Vector3(0.45f, 1.3f, 0.45f), Vector3.one * 0.15f, 0.16f + i * 0.05f, 0.68f, 3.4f);
                    }
                    return true;

                case MagicArtEffectPattern.SummonVoltaicSkyArchitect:
                    AddAaaAccent(VfxMeshKind.GroundDisc, VfxShaderKind.GroundRuneDecal, VfxTextureKind.AnuCircle,
                        c1, tGround + Vector3.up * 4.4f, tGround + Vector3.up * 4.4f, Quaternion.identity, new Vector3(0f, 240f, 0f),
                        Vector3.one * 0.5f, Vector3.one * (2.4f * _scale), Vector3.one * 0.2f, 0f, 0.92f, 3.6f);
                    for (int i = 0; i < 5; i++)
                    {
                        float a = i * 72f * Mathf.Deg2Rad;
                        Vector3 hit = tGround + new Vector3(Mathf.Cos(a) * 1.2f * _scale, 0.05f, Mathf.Sin(a) * 1.2f * _scale);
                        AddBeam(hit + Vector3.up * 4.5f, hit, 14, 0f, 0.28f, 0.24f, 0.05f, false, i % 2 == 0 ? c1 : c2, 0.12f + i * 0.06f, 0.52f);
                    }
                    AddBurst(_target, c1, 40, 0.22f, 6.2f, 0.72f);
                    return true;

                case MagicArtEffectPattern.SummonSolarTitanStrike:
                    AddAaaAccent(VfxMeshKind.DomeHemi, VfxShaderKind.EnergyFresnel, VfxTextureKind.VoronoiEnergy,
                        c1, tGround, tGround, Quaternion.identity, new Vector3(0f, 180f, 0f),
                        Vector3.one * 0.4f, Vector3.one * (2.5f * _scale), Vector3.one * (3.1f * _scale), 0.16f, 0.85f, 3.8f);
                    AddBeam(tGround + Vector3.up * 5.2f, tGround, 10, 0f, 0.06f, 0.55f * _scale, 0.12f, true, c2, 0f, 0.58f);
                    AddAaaAccent(VfxMeshKind.GroundDisc, VfxShaderKind.GroundRuneDecal, VfxTextureKind.GroundCrack,
                        c1, tGround + Vector3.up * 0.05f, tGround + Vector3.up * 0.05f, Quaternion.identity, Vector3.zero,
                        Vector3.one * 0.5f, Vector3.one * (2.8f * _scale), Vector3.one * 3.1f, 0.18f, 0.95f, 3.4f);
                    return true;

                case MagicArtEffectPattern.SummonPrismAegisGuardian:
                    AddAaaAccent(VfxMeshKind.DomeHemi, VfxShaderKind.EnergyFresnel, VfxTextureKind.AnuCircle,
                        c2, cGround, cGround, Quaternion.identity, new Vector3(0f, 110f, 0f),
                        Vector3.one * 0.4f, Vector3.one * (2.7f * _scale), Vector3.one * (3.2f * _scale), 0f, 1.05f, 3.2f);
                    AddAaaAccent(VfxMeshKind.ChronoRings, VfxShaderKind.EnergyFresnel, VfxTextureKind.AnuCircle,
                        c1, cGround + Vector3.up * 1.4f, cGround + Vector3.up * 1.6f, Quaternion.Euler(25f, 0f, 25f),
                        new Vector3(0f, -200f, 0f), Vector3.one * 0.6f, Vector3.one * (2.2f * _scale), Vector3.one * 2.5f, 0.12f, 0.95f, 3.0f);
                    return true;

                case MagicArtEffectPattern.SummonObsidianColossus:
                    AddAaaAccent(VfxMeshKind.GroundDisc, VfxShaderKind.GroundRuneDecal, VfxTextureKind.GroundCrack,
                        c1, tGround + Vector3.up * 0.05f, tGround + Vector3.up * 0.05f, Quaternion.identity, Vector3.zero,
                        Vector3.one * 0.6f, Vector3.one * (3.1f * _scale), Vector3.one * 3.4f, 0.10f, 1.0f, 3.6f);
                    for (int i = 0; i < 8; i++)
                    {
                        float a = i * 45f * Mathf.Deg2Rad;
                        Vector3 p = tGround + new Vector3(Mathf.Cos(a) * 1.65f * _scale, 0f, Mathf.Sin(a) * 1.65f * _scale);
                        AddAaaAccent(VfxMeshKind.ShardSpike, VfxShaderKind.EnergyFresnel, VfxTextureKind.GroundCrack,
                            i % 2 == 0 ? c2 : c1, p - Vector3.up * 0.5f, p + Vector3.up * 1.15f, Quaternion.Euler(-15f, i * 45f, 0f), Vector3.zero,
                            Vector3.one * 0.4f, new Vector3(0.7f, 1.7f, 0.7f) * _scale, Vector3.one * 0.2f, 0.12f + i * 0.03f, 0.85f, 3.4f);
                    }
                    return true;

                case MagicArtEffectPattern.SummonAbyssalLeviathanWave:
                    AddAaaAccent(VfxMeshKind.VortexFunnel, VfxShaderKind.EnergyFresnel, VfxTextureKind.CausticsFine,
                        c1, tGround, tGround + Vector3.up * 0.8f, Quaternion.identity, new Vector3(0f, 320f, 0f),
                        Vector3.one * 0.5f, Vector3.one * (2.6f * _scale), Vector3.one * (3.2f * _scale), 0f, 1.0f, 3.4f);
                    AddHelix(tGround, 2.2f * _scale, 0.9f * _scale, 3.4f, 3.5f, 0f, 320f, 0.18f, false, c2, 0.08f, 0.95f);
                    AddBurst(_target, c2, 46, 0.22f, 6.2f, 0.85f);
                    return true;

                case MagicArtEffectPattern.SummonStellarPhoenixRebirth:
                    AddAaaAccent(VfxMeshKind.DomeHemi, VfxShaderKind.EnergyFresnel, VfxTextureKind.FluidWisps,
                        c1, cGround, cGround, Quaternion.identity, new Vector3(0f, 220f, 0f),
                        Vector3.one * 0.4f, Vector3.one * (2.8f * _scale), Vector3.one * (3.5f * _scale), 0.10f, 1.05f, 3.8f);
                    for (int side = -1; side <= 1; side += 2)
                        for (int f = 0; f < 4; f++)
                            AddBeam(_caster + _rightFlat * (side * 0.3f) + Vector3.up * (0.4f + f * 0.25f),
                                _caster + _rightFlat * (side * (1.8f + f * 0.45f) * _scale) + Vector3.up * (1.3f + f * 0.42f),
                                10, 0.45f, 0.05f, 0.22f, 0.04f, true, f % 2 == 0 ? c1 : c2, 0.06f + f * 0.05f, 0.98f);
                    AddHelix(cGround, 0.6f, 2.4f * _scale, 3.2f, 3.0f, 0f, 280f, 0.16f, false, c2, 0.08f, 1.0f);
                    return true;

                case MagicArtEffectPattern.SummonNebulaBahamutBeam:
                    Vector3 portalSky = tGround + Vector3.up * 5.6f;
                    AddAaaAccent(VfxMeshKind.GroundDisc, VfxShaderKind.GroundRuneDecal, VfxTextureKind.AnuCircle,
                        c2, portalSky, portalSky, Quaternion.identity, new Vector3(0f, -220f, 0f),
                        Vector3.one * 0.6f, Vector3.one * (3.4f * _scale), Vector3.one * 0.4f, 0f, 1.15f, 4.0f);
                    AddBeam(portalSky, tGround, 14, 0f, 0.08f, 0.72f * _scale, 0.16f, true, c1, 0.18f, 0.72f);
                    AddBeam(portalSky, tGround, 14, 0f, 0.16f, 0.36f * _scale, 0.08f, true, c2, 0.20f, 0.74f);
                    AddAaaAccent(VfxMeshKind.DomeHemi, VfxShaderKind.EnergyFresnel, VfxTextureKind.ImpactStar,
                        c1, tGround, tGround, Quaternion.identity, new Vector3(0f, 300f, 0f),
                        Vector3.one * 0.4f, Vector3.one * (3.2f * _scale), Vector3.one * (4.0f * _scale), 0.38f, 0.85f, 4.2f);
                    AddAaaAccent(VfxMeshKind.ShockwaveTorus, VfxShaderKind.ShockwaveRing, VfxTextureKind.ShockwaveRing,
                        c2, tGround + Vector3.up * 0.2f, tGround + Vector3.up * 0.3f, Quaternion.identity, new Vector3(0f, -320f, 0f),
                        Vector3.one * 0.5f, Vector3.one * (3.4f * _scale), Vector3.one * (4.4f * _scale), 0.40f, 0.80f, 4.0f);
                    AddBurst(_target, c1, 60, 0.26f, 8.2f, 0.95f);
                    return true;

                // ==================== 14. RONIN DE CRISTAL (6) ====================
                case MagicArtEffectPattern.AshuraCrystalCrescent:
                    AddAaaAccent(VfxMeshKind.SlashArc, VfxShaderKind.ErosionSlash, VfxTextureKind.SlashBrush,
                        c1, _target, _target, lookRot * Quaternion.Euler(8f, 0f, 12f), new Vector3(0f, 280f, 0f),
                        Vector3.one * 0.7f, Vector3.one * (1.85f * _scale), Vector3.one * 2.2f, 0f, 0.42f, 3.6f);
                    AddBurst(_target, c2, 28, 0.16f, 5.2f, 0.55f);
                    return true;

                case MagicArtEffectPattern.MurasameTurquoiseDroplets:
                    AddAaaAccent(VfxMeshKind.RibbonSpiral, VfxShaderKind.EnergyFresnel, VfxTextureKind.CausticsFine,
                        c1, cGround + Vector3.up * 2.2f, cGround + Vector3.up * 0.1f, Quaternion.identity, new Vector3(0f, 240f, 0f),
                        Vector3.one * 1.4f, Vector3.one * (1.8f * _scale), Vector3.one * 2.1f, 0f, 0.88f, 3.0f);
                    AddBurst(_caster + Vector3.up * 1.2f, c2, 34, 0.16f, 3.4f, 0.85f);
                    return true;

                case MagicArtEffectPattern.KiyomoriQuartzShieldRing:
                    AddAaaAccent(VfxMeshKind.ShockwaveTorus, VfxShaderKind.EnergyFresnel, VfxTextureKind.AnuCircle,
                        c2, cGround + Vector3.up * 0.9f, cGround + Vector3.up * 0.9f, Quaternion.identity, new Vector3(0f, 220f, 0f),
                        Vector3.one * 0.5f, Vector3.one * (1.95f * _scale), Vector3.one * 2.3f, 0f, 0.88f, 3.2f);
                    AddAaaAccent(VfxMeshKind.DomeHemi, VfxShaderKind.EnergyFresnel, VfxTextureKind.CausticsFine,
                        c1, cGround, cGround, Quaternion.identity, new Vector3(0f, -120f, 0f),
                        Vector3.one * 0.5f, Vector3.one * (1.9f * _scale), Vector3.one * 2.1f, 0.08f, 0.85f, 3.0f);
                    return true;

                case MagicArtEffectPattern.KikuGoldenGroundFissure:
                    Vector3 fissureEnd = tGround + _dirFlat * (2.6f * _scale);
                    AddBeam(cGround + Vector3.up * 0.10f, fissureEnd + Vector3.up * 0.10f, 14, 0f, 0.12f, 0.34f * _scale, 0.06f, true, c1, 0f, 0.58f);
                    AddAaaAccent(VfxMeshKind.GroundDisc, VfxShaderKind.GroundRuneDecal, VfxTextureKind.GroundCrack,
                        c1, tGround + Vector3.up * 0.04f, fissureEnd + Vector3.up * 0.04f, lookRot, Vector3.zero,
                        Vector3.one * 0.4f, new Vector3(1.2f, 1f, 2.4f) * _scale, new Vector3(1.4f, 1f, 2.8f) * _scale, 0.06f, 0.72f, 3.6f);
                    AddBurst(_target, c2, 30, 0.18f, 5.4f, 0.58f);
                    return true;

                case MagicArtEffectPattern.MuramasaCrimsonPetals:
                    AddAaaAccent(VfxMeshKind.VortexFunnel, VfxShaderKind.ErosionSlash, VfxTextureKind.SlashBrush,
                        c1, tGround, tGround + Vector3.up * 0.6f, Quaternion.identity, new Vector3(0f, -420f, 0f),
                        Vector3.one * 0.5f, Vector3.one * (1.85f * _scale), Vector3.one * 2.2f, 0f, 0.72f, 3.6f);
                    AddSlash(_target, Quaternion.Euler(24f, 45f, 0f), 1.85f * _scale, -140f, 260f, 0.22f, c2, 0.12f, 0.44f);
                    AddBurst(_target, c1, 36, 0.16f, 5.6f, 0.70f);
                    return true;

                case MagicArtEffectPattern.MasamuneThousandCuts:
                    for (int i = 0; i < 6; i++)
                        AddAaaAccent(VfxMeshKind.SlashDoubleCross, VfxShaderKind.ErosionSlash, VfxTextureKind.SlashBrush,
                            i % 2 == 0 ? c1 : c2, _target + Vector3.up * ((i % 3) * 0.25f - 0.2f), _target,
                            Quaternion.Euler(i * 35f, i * 60f, i * 25f), new Vector3(0f, 320f, 0f),
                            Vector3.one * 0.6f, Vector3.one * (2.1f * _scale), Vector3.one * 2.5f, i * 0.06f, 0.36f, 3.8f);
                    AddAaaAccent(VfxMeshKind.ShockwaveTorus, VfxShaderKind.ShockwaveRing, VfxTextureKind.ImpactStar,
                        c1, tGround + Vector3.up * 0.3f, tGround + Vector3.up * 0.35f, Quaternion.identity, Vector3.zero,
                        Vector3.one * 0.4f, Vector3.one * (2.8f * _scale), Vector3.one * (3.4f * _scale), 0.36f, 0.62f, 4.0f);
                    return true;

                // ==================== 15. ESPECTRO DE FASE (6) ====================
                case MagicArtEffectPattern.PhaseNeonShurikenDisc:
                    AddAaaAccent(VfxMeshKind.ShockwaveTorus, VfxShaderKind.ErosionSlash, VfxTextureKind.ShatterRing,
                        c1, _caster, _target, Quaternion.identity, new Vector3(0f, 1080f, 0f),
                        Vector3.one * 0.38f, Vector3.one * (0.65f * _scale), Vector3.one * 0.95f, 0f, 0.36f, 3.6f, 0.18f);
                    AddBurst(_target, c2, 22, 0.12f, 4.8f, 0.42f);
                    return true;

                case MagicArtEffectPattern.NeurotoxinVenomBlades:
                    AddAaaAccent(VfxMeshKind.SlashDoubleCross, VfxShaderKind.ErosionSlash, VfxTextureKind.FluidWisps,
                        c1, _target, _target, lookRot * Quaternion.Euler(20f, 0f, 25f), new Vector3(0f, 260f, 0f),
                        Vector3.one * 0.55f, Vector3.one * (1.45f * _scale), Vector3.one * 1.75f, 0f, 0.44f, 3.4f);
                    AddAaaAccent(VfxMeshKind.GroundDisc, VfxShaderKind.GroundRuneDecal, VfxTextureKind.SmokeDissolve,
                        c2, tGround + Vector3.up * 0.04f, tGround + Vector3.up * 0.04f, Quaternion.identity, new Vector3(0f, 140f, 0f),
                        Vector3.one * 0.3f, Vector3.one * (1.4f * _scale), Vector3.one * 1.65f, 0.12f, 0.72f, 3.0f);
                    return true;

                case MagicArtEffectPattern.PhotonFlashGrenadeBurst:
                    AddProp(PrimitiveType.Sphere, _caster, _target, 1.55f, Vector3.one * 0.16f, Vector3.one * 0.24f, Vector3.zero, new Vector3(360f, 480f, 0f), c1, 0f, 0.34f);
                    AddAaaAccent(VfxMeshKind.DomeHemi, VfxShaderKind.EnergyFresnel, VfxTextureKind.ImpactStar,
                        c1, tGround, tGround, Quaternion.identity, new Vector3(0f, 280f, 0f),
                        Vector3.one * 0.25f, Vector3.one * (2.2f * _scale), Vector3.one * (2.7f * _scale), 0.30f, 0.56f, 4.0f);
                    AddBurst(_target, c2, 38, 0.20f, 6.2f, 0.62f);
                    return true;

                case MagicArtEffectPattern.UtsusemiTriplePhaseClone:
                    for (int i = 0; i < 3; i++)
                    {
                        float a = i * 120f * Mathf.Deg2Rad;
                        Vector3 p = cGround + new Vector3(Mathf.Cos(a) * 1.15f * _scale, 0.9f, Mathf.Sin(a) * 1.15f * _scale);
                        AddAaaAccent(VfxMeshKind.VortexFunnel, VfxShaderKind.EnergyFresnel, VfxTextureKind.PierceStreak,
                            i % 2 == 0 ? c1 : c2, p - Vector3.up * 0.6f, p, Quaternion.identity, new Vector3(0f, 220f, 0f),
                            new Vector3(0.35f, 0.95f, 0.35f), new Vector3(0.55f, 1.45f, 0.55f) * _scale, new Vector3(0.15f, 1.6f, 0.15f), i * 0.06f, 0.85f, 3.2f);
                    }
                    AddRing(cGround, Quaternion.identity, 28, 0.3f, 1.5f * _scale, 0.12f, 0.12f, 0.10f, 260f, c2, 0.08f, 0.78f);
                    return true;

                case MagicArtEffectPattern.LunarShadowBlinkStep:
                    AddAaaAccent(VfxMeshKind.VortexFunnel, VfxShaderKind.EnergyFresnel, VfxTextureKind.SmokeDissolve,
                        c2, cGround, cGround + Vector3.up * 0.3f, Quaternion.identity, new Vector3(0f, -380f, 0f),
                        Vector3.one * 0.9f, Vector3.one * 0.25f, Vector3.zero, 0f, 0.36f, 3.0f);
                    AddBeam(_caster, _target, 8, 0.1f, 0.05f, 0.22f, 0.04f, true, c1, 0.06f, 0.30f);
                    AddAaaAccent(VfxMeshKind.SlashArc, VfxShaderKind.ErosionSlash, VfxTextureKind.SlashBrush,
                        c1, _target, _target, lookRot * Quaternion.Euler(20f, 180f, 30f), new Vector3(0f, 360f, 0f),
                        Vector3.one * 0.6f, Vector3.one * (1.65f * _scale), Vector3.one * 1.95f, 0.16f, 0.40f, 3.6f);
                    return true;

                case MagicArtEffectPattern.QuantumBladeVortexBarrage:
                    AddAaaAccent(VfxMeshKind.VortexFunnel, VfxShaderKind.ErosionSlash, VfxTextureKind.SlashBrush,
                        c2, tGround, tGround + Vector3.up * 0.8f, Quaternion.identity, new Vector3(0f, 620f, 0f),
                        Vector3.one * 0.5f, Vector3.one * (2.3f * _scale), Vector3.one * (2.8f * _scale), 0f, 0.78f, 3.8f);
                    for (int i = 0; i < 5; i++)
                        AddSlash(_target + Vector3.up * (i * 0.22f - 0.3f), Quaternion.Euler(15f * i, i * 72f, 20f), 1.95f * _scale, -120f, 240f, 0.18f, i % 2 == 0 ? c1 : c2, i * 0.07f, 0.38f);
                    AddBurst(_target, c2, 46, 0.20f, 7.0f, 0.75f);
                    return true;

                // ==================== 16. SINTETIZADOR (6) ====================
                case MagicArtEffectPattern.HarmonicHarpVitalRibbons:
                    AddAaaAccent(VfxMeshKind.RibbonSpiral, VfxShaderKind.EnergyFresnel, VfxTextureKind.CausticsFine,
                        c1, cGround, cGround + Vector3.up * 1.4f, Quaternion.identity, new Vector3(0f, 220f, 0f),
                        Vector3.one * 0.6f, Vector3.one * (1.8f * _scale), Vector3.one * 2.2f, 0f, 0.95f, 3.0f);
                    AddHelix(cGround, 1.4f * _scale, 0.6f * _scale, 2.5f, 3.0f, Mathf.PI, -200f, 0.11f, false, c2, 0.08f, 0.92f);
                    return true;

                case MagicArtEffectPattern.SapphireEtherSoundWave:
                    for (int i = 0; i < 3; i++)
                        AddAaaAccent(VfxMeshKind.ShockwaveTorus, VfxShaderKind.ShockwaveRing, VfxTextureKind.CausticsFine,
                            i % 2 == 0 ? c1 : c2, cGround + Vector3.up * (0.25f + i * 0.45f), cGround + Vector3.up * (0.55f + i * 0.45f),
                            Quaternion.identity, new Vector3(0f, 180f, 0f), Vector3.one * 0.35f, Vector3.one * (2.1f * _scale), Vector3.one * 2.6f, i * 0.12f, 0.72f, 3.0f);
                    return true;

                case MagicArtEffectPattern.GoldenTempoScoreRings:
                    AddAaaAccent(VfxMeshKind.ChronoRings, VfxShaderKind.EnergyFresnel, VfxTextureKind.QuantumClock,
                        c1, cGround + Vector3.up * 0.5f, cGround + Vector3.up * 1.5f, Quaternion.identity, new Vector3(0f, 380f, 0f),
                        Vector3.one * 0.5f, Vector3.one * (1.95f * _scale), Vector3.one * 2.3f, 0f, 0.85f, 3.2f);
                    AddBurst(_caster, c2, 30, 0.16f, 4.0f, 0.78f);
                    return true;

                case MagicArtEffectPattern.SolarCrimsonPowerChord:
                    AddAaaAccent(VfxMeshKind.ShockwaveTorus, VfxShaderKind.ShockwaveRing, VfxTextureKind.LightningArc,
                        c1, cGround + Vector3.up * 0.8f, cGround + Vector3.up * 0.9f, Quaternion.identity, new Vector3(0f, 340f, 0f),
                        Vector3.one * 0.3f, Vector3.one * (2.3f * _scale), Vector3.one * 2.9f, 0f, 0.70f, 3.6f);
                    AddRing(cGround, Quaternion.Euler(30f, 0f, 0f), 28, 0.3f, 2.2f * _scale, 0.9f, 0.9f, 0.15f, -260f, c2, 0.10f, 0.68f);
                    return true;

                case MagicArtEffectPattern.TripleMelodyBarrierRings:
                    for (int i = 0; i < 3; i++)
                        AddRing(cGround, Quaternion.Euler(i * 38f - 38f, i * 50f, 0f), 32, 0.5f, (1.8f + i * 0.25f) * _scale, 0.85f, 0.85f, 0.12f, (i % 2 == 0 ? 1 : -1) * 220f, i % 2 == 0 ? c1 : c2, i * 0.08f, 0.92f);
                    AddAaaAccent(VfxMeshKind.DomeHemi, VfxShaderKind.EnergyFresnel, VfxTextureKind.AnuCircle,
                        c2, cGround, cGround, Quaternion.identity, new Vector3(0f, 100f, 0f),
                        Vector3.one * 0.5f, Vector3.one * (2.2f * _scale), Vector3.one * 2.5f, 0.10f, 0.92f, 2.8f);
                    return true;

                case MagicArtEffectPattern.CosmicSymphonySkyOrchestra:
                    AddAaaAccent(VfxMeshKind.GroundDisc, VfxShaderKind.GroundRuneDecal, VfxTextureKind.AnuCircle,
                        c1, cGround + Vector3.up * 3.8f, cGround + Vector3.up * 3.8f, Quaternion.identity, new Vector3(0f, 160f, 0f),
                        Vector3.one * 0.6f, Vector3.one * (3.4f * _scale), Vector3.one * 3.8f, 0f, 1.12f, 3.6f);
                    for (int i = 0; i < 6; i++)
                    {
                        float a = i * 60f * Mathf.Deg2Rad;
                        Vector3 p = cGround + new Vector3(Mathf.Cos(a) * 1.9f * _scale, 0f, Mathf.Sin(a) * 1.9f * _scale);
                        AddBeam(p + Vector3.up * 3.8f, p, 8, 0f, 0.02f, 0.22f, 0.04f, false, i % 2 == 0 ? c1 : c2, 0.08f + i * 0.06f, 0.92f);
                    }
                    AddBurst(_caster + Vector3.up * 1.4f, c1, 52, 0.22f, 5.4f, 1.0f);
                    return true;

                // ==================== 17. TECELÃ DE NÉON (6) ====================
                case MagicArtEffectPattern.MagentaSiphonVeilDance:
                    AddAaaAccent(VfxMeshKind.RibbonSpiral, VfxShaderKind.EnergyFresnel, VfxTextureKind.FluidWisps,
                        c1, _target, _caster, Quaternion.identity, new Vector3(0f, 360f, 0f),
                        Vector3.one * 1.2f, Vector3.one * (0.95f * _scale), Vector3.one * 0.4f, 0f, 0.78f, 3.4f, 0.5f);
                    AddBeam(_target, _caster, 14, 0.55f, 0.08f, 0.14f, 0.04f, true, c2, 0.14f, 0.64f);
                    return true;

                case MagicArtEffectPattern.IndigoFiberSlowWaltz:
                    for (int i = 0; i < 3; i++)
                        AddRing(tGround, Quaternion.Euler(12f * i, 0f, -12f * i), 32, (1.9f - i * 0.25f) * _scale, 0.4f, 1.8f - i * 0.4f, 0.15f, 0.11f, -200f, i % 2 == 0 ? c1 : c2, i * 0.10f, 0.82f);
                    AddAaaAccent(VfxMeshKind.GroundDisc, VfxShaderKind.GroundRuneDecal, VfxTextureKind.QuantumClock,
                        c1, tGround + Vector3.up * 0.05f, tGround + Vector3.up * 0.05f, Quaternion.identity, new Vector3(0f, -140f, 0f),
                        Vector3.one * 0.4f, Vector3.one * (1.8f * _scale), Vector3.one * 2.0f, 0.06f, 0.85f, 3.0f);
                    return true;

                case MagicArtEffectPattern.NeonWeakenGuardStep:
                    AddAaaAccent(VfxMeshKind.SlashDoubleCross, VfxShaderKind.ErosionSlash, VfxTextureKind.SlashBrush,
                        c1, _target, _target, lookRot * Quaternion.Euler(10f, 0f, 35f), new Vector3(0f, 300f, 0f),
                        Vector3.one * 0.5f, Vector3.one * (1.65f * _scale), Vector3.one * 1.95f, 0f, 0.48f, 3.6f);
                    AddRing(_target, lookRot * Quaternion.Euler(90f, 0f, 0f), 20, 0.2f, 1.45f * _scale, 0f, 0f, 0.12f, 280f, c2, 0.12f, 0.50f);
                    return true;

                case MagicArtEffectPattern.PrismaticChaosRibbonWrap:
                    AddHelix(tGround + Vector3.up * 0.5f, 1.2f * _scale, 0.35f * _scale, 1.6f, 4.0f, 0f, 340f, 0.11f, false, c1, 0f, 0.88f);
                    AddHelix(tGround + Vector3.up * 0.5f, 0.35f * _scale, 1.2f * _scale, 1.6f, 4.0f, Mathf.PI, -340f, 0.11f, false, c2, 0.06f, 0.86f);
                    AddBurst(_target + Vector3.up * 0.6f, c1, 28, 0.16f, 3.6f, 0.78f);
                    return true;

                case MagicArtEffectPattern.CycleResetNeonVortex:
                    AddAaaAccent(VfxMeshKind.VortexFunnel, VfxShaderKind.EnergyFresnel, VfxTextureKind.QuantumClock,
                        c1, tGround, tGround + Vector3.up * 0.4f, Quaternion.identity, new Vector3(0f, -480f, 0f),
                        Vector3.one * (2.0f * _scale), Vector3.one * 0.6f, Vector3.one * (1.8f * _scale), 0f, 0.88f, 3.6f);
                    AddAaaAccent(VfxMeshKind.ChronoRings, VfxShaderKind.EnergyFresnel, VfxTextureKind.QuantumClock,
                        c2, tGround + Vector3.up * 0.9f, tGround + Vector3.up * 0.9f, Quaternion.Euler(35f, 0f, 0f),
                        new Vector3(0f, -420f, 0f), Vector3.one * 0.6f, Vector3.one * (1.7f * _scale), Vector3.one * 0.4f, 0.10f, 0.82f, 3.4f);
                    return true;

                case MagicArtEffectPattern.EntropyStarSpiralFans:
                    AddAaaAccent(VfxMeshKind.RibbonSpiral, VfxShaderKind.ErosionSlash, VfxTextureKind.SlashBrush,
                        c1, cGround, cGround + Vector3.up * 0.8f, Quaternion.identity, new Vector3(0f, 520f, 0f),
                        Vector3.one * 0.6f, Vector3.one * (2.8f * _scale), Vector3.one * (3.5f * _scale), 0f, 0.95f, 3.8f);
                    AddAaaAccent(VfxMeshKind.ShockwaveTorus, VfxShaderKind.ShockwaveRing, VfxTextureKind.ShockwaveRing,
                        c2, cGround + Vector3.up * 0.35f, cGround + Vector3.up * 0.5f, Quaternion.identity, new Vector3(0f, -380f, 0f),
                        Vector3.one * 0.5f, Vector3.one * (3.0f * _scale), Vector3.one * (3.8f * _scale), 0.16f, 0.85f, 3.6f);
                    AddBurst(_caster, c1, 50, 0.22f, 6.8f, 0.90f);
                    return true;

                // ==================== 18. HOLOGRÁFICO (5) ====================
                case MagicArtEffectPattern.HoloCyanDecoySilhouette:
                    AddAaaAccent(VfxMeshKind.VortexFunnel, VfxShaderKind.EnergyFresnel, VfxTextureKind.PierceStreak,
                        c1, tGround, tGround + Vector3.up * 0.6f, Quaternion.identity, new Vector3(0f, 180f, 0f),
                        new Vector3(0.45f, 0.15f, 0.45f), new Vector3(0.75f, 1.75f, 0.75f) * _scale, new Vector3(0.65f, 1.85f, 0.65f) * _scale, 0f, 0.92f, 3.4f);
                    AddRing(tGround, Quaternion.identity, 24, 0.25f, 1.25f * _scale, 0.08f, 1.8f, 0.09f, 240f, c2, 0.05f, 0.88f);
                    return true;

                case MagicArtEffectPattern.RefractedRainbowPrismBeam:
                    Vector3 bounce = _target + _rightFlat * (1.35f * _scale);
                    AddBeam(_caster, _target, 8, 0f, 0f, 0.22f, 0.05f, true, c1, 0f, 0.42f);
                    AddBeam(_target, bounce, 8, 0f, 0f, 0.18f, 0.03f, true, c2, 0.18f, 0.40f);
                    AddBeam(_target, _target - _rightFlat * (1.35f * _scale), 8, 0f, 0f, 0.18f, 0.03f, true, Color.yellow, 0.22f, 0.40f);
                    AddAaaAccent(VfxMeshKind.ShardSpike, VfxShaderKind.EnergyFresnel, VfxTextureKind.CausticsFine,
                        c1, _target, _target, Quaternion.identity, new Vector3(0f, 360f, 0f),
                        Vector3.one * 0.25f, Vector3.one * (0.95f * _scale), Vector3.zero, 0.12f, 0.56f, 3.6f);
                    return true;

                case MagicArtEffectPattern.DualScanlinePhaseSwap:
                    AddAaaAccent(VfxMeshKind.VortexFunnel, VfxShaderKind.EnergyFresnel, VfxTextureKind.PierceStreak,
                        c1, cGround, cGround + Vector3.up * 0.5f, Quaternion.identity, new Vector3(0f, 320f, 0f),
                        new Vector3(0.75f, 1.6f, 0.75f), new Vector3(0.95f, 1.9f, 0.95f) * _scale, Vector3.zero, 0f, 0.68f, 3.4f);
                    AddAaaAccent(VfxMeshKind.VortexFunnel, VfxShaderKind.EnergyFresnel, VfxTextureKind.PierceStreak,
                        c2, tGround, tGround + Vector3.up * 0.5f, Quaternion.identity, new Vector3(0f, -320f, 0f),
                        new Vector3(0.75f, 1.6f, 0.75f), new Vector3(0.95f, 1.9f, 0.95f) * _scale, Vector3.zero, 0f, 0.68f, 3.4f);
                    AddBeam(_caster, _target, 12, 0.85f, 0.04f, 0.16f, 0.04f, true, c1, 0.08f, 0.48f);
                    return true;

                case MagicArtEffectPattern.SpecularFacetMirrorShield:
                    for (int i = 0; i < 4; i++)
                    {
                        float a = i * 90f * Mathf.Deg2Rad;
                        Vector3 p = tGround + new Vector3(Mathf.Cos(a) * 1.05f * _scale, 0.95f, Mathf.Sin(a) * 1.05f * _scale);
                        AddProp(PrimitiveType.Cube, p, p, 0f, new Vector3(0.55f, 0.95f, 0.06f), new Vector3(0.68f, 1.15f, 0.08f) * _scale, Vector3.zero,
                            new Vector3(0f, i * 90f + 180f, 0f), i % 2 == 0 ? c1 : c2, i * 0.05f, 0.88f);
                    }
                    AddAaaAccent(VfxMeshKind.DomeHemi, VfxShaderKind.EnergyFresnel, VfxTextureKind.CausticsFine,
                        c2, tGround, tGround, Quaternion.identity, new Vector3(0f, 180f, 0f),
                        Vector3.one * 0.4f, Vector3.one * (1.45f * _scale), Vector3.one * 1.6f, 0.08f, 0.85f, 3.2f);
                    return true;

                case MagicArtEffectPattern.TriSingularityCloneVolley:
                    for (int i = -1; i <= 1; i++)
                    {
                        Vector3 origin = _caster + _rightFlat * (i * 1.15f * _scale);
                        AddAaaAccent(VfxMeshKind.VortexFunnel, VfxShaderKind.EnergyFresnel, VfxTextureKind.PierceStreak,
                            c1, origin - Vector3.up * 0.7f, origin - Vector3.up * 0.4f, Quaternion.identity, new Vector3(0f, 240f, 0f),
                            new Vector3(0.4f, 1.2f, 0.4f), new Vector3(0.65f, 1.6f, 0.65f), Vector3.zero, 0f, 0.62f, 3.2f);
                        AddBeam(origin, _target, 8, 0f, 0.03f, 0.24f * _scale, 0.04f, true, i == 0 ? c2 : c1, 0.14f + Mathf.Abs(i) * 0.06f, 0.48f);
                    }
                    AddAaaAccent(VfxMeshKind.ShockwaveTorus, VfxShaderKind.ShockwaveRing, VfxTextureKind.ImpactStar,
                        c2, _target, _target, Quaternion.identity, Vector3.zero,
                        Vector3.one * 0.3f, Vector3.one * (2.4f * _scale), Vector3.one * 3.0f, 0.30f, 0.56f, 3.8f);
                    return true;

                // ==================== 19. CAVALEIRO DO VAZIO (1) ====================
                case MagicArtEffectPattern.ObsidianCrimsonArmorPact:
                    AddAaaAccent(VfxMeshKind.DomeHemi, VfxShaderKind.EnergyFresnel, VfxTextureKind.GroundCrack,
                        c1, cGround, cGround, Quaternion.identity, new Vector3(0f, -200f, 0f),
                        Vector3.one * 0.4f, Vector3.one * (1.7f * _scale), Vector3.one * 2.0f, 0f, 0.88f, 3.6f);
                    AddHelix(cGround, 1.35f * _scale, 0.55f * _scale, 2.4f, 3.5f, 0f, -320f, 0.14f, false, c1, 0.06f, 0.85f);
                    AddRing(cGround, Quaternion.identity, 28, 2.0f * _scale, 0.35f, 0.2f, 0.6f, 0.16f, -280f, c2, 0.10f, 0.78f);
                    return true;

                // ==================== 20. NÚCLEO PRIMORDIAL (6) ====================
                case MagicArtEffectPattern.OriginPearlAuroraStrike:
                    AddAaaAccent(VfxMeshKind.SlashArc, VfxShaderKind.ErosionSlash, VfxTextureKind.SlashBrush,
                        c1, _target, _target, lookRot * Quaternion.Euler(22f, 0f, -18f), new Vector3(0f, 320f, 0f),
                        Vector3.one * 0.65f, Vector3.one * (1.9f * _scale), Vector3.one * 2.3f, 0f, 0.44f, 3.8f);
                    AddAaaAccent(VfxMeshKind.ShockwaveTorus, VfxShaderKind.ShockwaveRing, VfxTextureKind.ImpactStar,
                        c2, _target, _target, lookRot * Quaternion.Euler(90f, 0f, 0f), Vector3.zero,
                        Vector3.one * 0.2f, Vector3.one * (1.65f * _scale), Vector3.one * 2.0f, 0.08f, 0.46f, 3.6f);
                    return true;

                case MagicArtEffectPattern.PrimordialWhiteGoldPulse:
                    AddAaaAccent(VfxMeshKind.ShockwaveTorus, VfxShaderKind.ShockwaveRing, VfxTextureKind.AnuCircle,
                        c2, cGround + Vector3.up * 0.2f, cGround + Vector3.up * 0.35f, Quaternion.identity, new Vector3(0f, 200f, 0f),
                        Vector3.one * 0.35f, Vector3.one * (2.6f * _scale), Vector3.one * 3.2f, 0f, 0.82f, 3.6f);
                    AddAaaAccent(VfxMeshKind.GroundDisc, VfxShaderKind.GroundRuneDecal, VfxTextureKind.AnuCircle,
                        c1, cGround + Vector3.up * 0.05f, cGround + Vector3.up * 0.05f, Quaternion.identity, new Vector3(0f, -140f, 0f),
                        Vector3.one * 0.5f, Vector3.one * (2.5f * _scale), Vector3.one * 2.9f, 0.06f, 0.88f, 3.2f);
                    return true;

                case MagicArtEffectPattern.ZeroPointAuroraMantle:
                    AddAaaAccent(VfxMeshKind.DomeHemi, VfxShaderKind.EnergyFresnel, VfxTextureKind.CausticsFine,
                        c1, cGround, cGround, Quaternion.identity, new Vector3(0f, 140f, 0f),
                        Vector3.one * 0.4f, Vector3.one * (1.8f * _scale), Vector3.one * 2.0f, 0f, 0.96f, 3.4f);
                    AddAaaAccent(VfxMeshKind.ChronoRings, VfxShaderKind.EnergyFresnel, VfxTextureKind.AnuCircle,
                        c2, cGround + Vector3.up * 1.1f, cGround + Vector3.up * 1.1f, Quaternion.Euler(40f, 0f, -35f),
                        new Vector3(0f, -240f, 0f), Vector3.one * 0.5f, Vector3.one * (1.7f * _scale), Vector3.one * 1.9f, 0.08f, 0.90f, 3.2f);
                    return true;

                case MagicArtEffectPattern.PerfectEquinoxTwinHalves:
                    AddAaaAccent(VfxMeshKind.SlashArc, VfxShaderKind.ErosionSlash, VfxTextureKind.SlashBrush,
                        c1, _target, _target, Quaternion.Euler(0f, 0f, 18f), new Vector3(0f, 340f, 0f),
                        Vector3.one * 0.7f, Vector3.one * (2.2f * _scale), Vector3.one * 2.6f, 0f, 0.64f, 3.8f);
                    AddAaaAccent(VfxMeshKind.SlashArc, VfxShaderKind.ErosionSlash, VfxTextureKind.SlashBrush,
                        c2, _target, _target, Quaternion.Euler(0f, 180f, -18f), new Vector3(0f, -340f, 0f),
                        Vector3.one * 0.7f, Vector3.one * (2.2f * _scale), Vector3.one * 2.6f, 0.06f, 0.64f, 3.8f);
                    AddBurst(_target, c1, 40, 0.20f, 5.8f, 0.75f);
                    return true;

                case MagicArtEffectPattern.SevenCrystalCrownForge:
                    for (int i = 0; i < 7; i++)
                    {
                        float a = i * (360f / 7f) * Mathf.Deg2Rad;
                        Vector3 p = cGround + new Vector3(Mathf.Cos(a) * 1.35f * _scale, 1.9f, Mathf.Sin(a) * 1.35f * _scale);
                        AddAaaAccent(VfxMeshKind.ShardSpike, VfxShaderKind.EnergyFresnel, VfxTextureKind.CausticsFine,
                            i % 2 == 0 ? c1 : c2, p + Vector3.up * 0.4f, p, Quaternion.Euler(180f, i * 51f, 0f),
                            new Vector3(0f, 260f, 0f), Vector3.one * 0.25f, new Vector3(0.45f, 0.95f, 0.45f) * _scale, Vector3.zero, i * 0.05f, 0.92f, 3.6f);
                        AddBeam(p, _caster + Vector3.up * 0.4f, 6, 0f, 0.03f, 0.09f, 0.02f, false, c2, 0.12f + i * 0.04f, 0.72f);
                    }
                    AddRing(cGround, Quaternion.identity, 36, 0.4f, 2.0f * _scale, 1.9f, 1.9f, 0.12f, 220f, c2, 0.08f, 0.88f);
                    return true;

                case MagicArtEffectPattern.CosmicGenesisBigBang:
                    AddProp(PrimitiveType.Sphere, _target + Vector3.up * 0.9f, _target + Vector3.up * 0.9f, 0f, Vector3.one * 1.6f, Vector3.one * 0.15f, Vector3.one * (3.6f * _scale),
                        new Vector3(0f, 480f, 0f), c1, 0f, 0.92f);
                    AddAaaAccent(VfxMeshKind.DomeHemi, VfxShaderKind.EnergyFresnel, VfxTextureKind.ImpactStar,
                        c2, tGround, tGround, Quaternion.identity, new Vector3(0f, 260f, 0f),
                        Vector3.one * 0.3f, Vector3.one * (3.5f * _scale), Vector3.one * (4.4f * _scale), 0.34f, 0.92f, 4.4f);
                    AddAaaAccent(VfxMeshKind.ChronoRings, VfxShaderKind.EnergyFresnel, VfxTextureKind.AnuCircle,
                        c1, _target + Vector3.up * 0.9f, _target + Vector3.up * 0.9f, Quaternion.Euler(35f, 0f, 25f),
                        new Vector3(120f, 360f, 120f), Vector3.one * 0.4f, Vector3.one * (3.2f * _scale), Vector3.one * (4.0f * _scale), 0.34f, 0.88f, 4.0f);
                    AddAaaAccent(VfxMeshKind.ShockwaveTorus, VfxShaderKind.ShockwaveRing, VfxTextureKind.ShockwaveRing,
                        c2, tGround + Vector3.up * 0.25f, tGround + Vector3.up * 0.35f, Quaternion.identity, new Vector3(0f, -320f, 0f),
                        Vector3.one * 0.5f, Vector3.one * (3.8f * _scale), Vector3.one * (4.8f * _scale), 0.38f, 0.85f, 4.2f);
                    AddBurst(_target + Vector3.up * 0.8f, c1, 64, 0.26f, 8.8f, 1.0f);
                    return true;

                // ==================== 21. HERÓIS LENDÁRIOS DESMEMBRADOS (23) ====================
                case MagicArtEffectPattern.ValeriusSolarLightningCleave:
                    AddBeam(tGround + Vector3.up * 5.2f, tGround, 12, 0f, 0.24f, 0.34f * _scale, 0.06f, false, c2, 0f, 0.48f);
                    AddAaaAccent(VfxMeshKind.SlashArc, VfxShaderKind.ErosionSlash, VfxTextureKind.LightningHeavy,
                        c1, _target, _target, lookRot * Quaternion.Euler(88f, 0f, 0f), new Vector3(0f, 0f, 160f),
                        Vector3.one * 0.7f, Vector3.one * (2.2f * _scale), Vector3.one * 2.6f, 0.08f, 0.48f, 3.8f);
                    return true;

                case MagicArtEffectPattern.ValeriusShadowVoidSiphon:
                    AddAaaAccent(VfxMeshKind.SlashArc, VfxShaderKind.ErosionSlash, VfxTextureKind.SmokeDissolve,
                        c1, _target, _target, lookRot * Quaternion.Euler(25f, 0f, -35f), new Vector3(0f, -320f, 0f),
                        Vector3.one * 0.65f, Vector3.one * (2.0f * _scale), Vector3.one * 2.3f, 0f, 0.46f, 3.6f);
                    AddBeam(_target, _caster, 14, 0.6f, 0.10f, 0.20f, 0.05f, true, c2, 0.14f, 0.62f);
                    return true;

                case MagicArtEffectPattern.ValeriusSilverArmorRupture:
                    for (int i = 0; i < 3; i++)
                        AddAaaAccent(VfxMeshKind.ShockwaveTorus, VfxShaderKind.ShockwaveRing, VfxTextureKind.ShatterRing,
                            i % 2 == 0 ? c1 : c2, _target, _target, lookRot * Quaternion.Euler(90f, 0f, i * 40f), new Vector3(0f, 0f, 300f),
                            Vector3.one * 0.3f, Vector3.one * ((1.5f + i * 0.4f) * _scale), Vector3.one * 2.4f, i * 0.08f, 0.50f, 3.6f);
                    AddBurst(_target, c1, 34, 0.18f, 5.8f, 0.60f);
                    return true;

                case MagicArtEffectPattern.ValeriusTrinityStormArena:
                    AddAaaAccent(VfxMeshKind.SlashDoubleCross, VfxShaderKind.ErosionSlash, VfxTextureKind.LightningHeavy,
                        c1, _target, _target, Quaternion.Euler(15f, 0f, 0f), new Vector3(0f, 480f, 0f),
                        Vector3.one * 0.8f, Vector3.one * (2.9f * _scale), Vector3.one * (3.6f * _scale), 0f, 0.65f, 4.0f);
                    AddAaaAccent(VfxMeshKind.VortexFunnel, VfxShaderKind.EnergyFresnel, VfxTextureKind.VoronoiEnergy,
                        c2, tGround, tGround + Vector3.up * 0.9f, Quaternion.identity, new Vector3(0f, -380f, 0f),
                        Vector3.one * 0.7f, Vector3.one * (2.7f * _scale), Vector3.one * (3.3f * _scale), 0.12f, 0.85f, 3.8f);
                    AddBeam(tGround + Vector3.up * 5.6f, tGround, 14, 0f, 0.22f, 0.48f * _scale, 0.10f, false, c2, 0.24f, 0.62f);
                    AddBurst(_target, c1, 56, 0.24f, 7.6f, 0.88f);
                    return true;

                case MagicArtEffectPattern.DanteSupersonicHeadshot:
                    Vector3 targetHead = _target + Vector3.up * 0.62f;
                    AddAaaAccent(VfxMeshKind.ChronoRings, VfxShaderKind.EnergyFresnel, VfxTextureKind.QuantumClock,
                        c1, targetHead, targetHead, lookRot * Quaternion.Euler(90f, 0f, 0f), new Vector3(0f, 0f, -420f),
                        Vector3.one * 1.5f, Vector3.one * 0.28f, Vector3.zero, 0f, 0.30f, 3.8f);
                    AddBeam(_caster + Vector3.up * 0.3f, targetHead + _dirFlat * 1.8f, 8, 0f, 0f, 0.28f * _scale, 0.03f, true, c2, 0.22f, 0.38f);
                    AddAaaAccent(VfxMeshKind.ShockwaveTorus, VfxShaderKind.ShockwaveRing, VfxTextureKind.ImpactStar,
                        c1, targetHead, targetHead, lookRot * Quaternion.Euler(90f, 0f, 0f), Vector3.zero,
                        Vector3.one * 0.25f, Vector3.one * (1.7f * _scale), Vector3.one * 2.2f, 0.26f, 0.46f, 4.0f);
                    return true;

                case MagicArtEffectPattern.LucienEclipseIndigoScythe:
                    AddAaaAccent(VfxMeshKind.SlashArc, VfxShaderKind.ErosionSlash, VfxTextureKind.SmokeDissolve,
                        c1, _target, _target, lookRot * Quaternion.Euler(12f, 0f, -25f), new Vector3(0f, -420f, 0f),
                        Vector3.one * 0.7f, Vector3.one * (2.0f * _scale), Vector3.one * 2.4f, 0f, 0.48f, 3.6f);
                    AddAaaAccent(VfxMeshKind.DomeHemi, VfxShaderKind.EnergyFresnel, VfxTextureKind.SmokeDissolve,
                        c2, tGround, tGround, Quaternion.identity, new Vector3(0f, 180f, 0f),
                        Vector3.one * 0.3f, Vector3.one * (1.45f * _scale), Vector3.one * 1.7f, 0.14f, 0.68f, 3.0f);
                    return true;

                case MagicArtEffectPattern.LucienQuartzSpiralSentence:
                    AddAaaAccent(VfxMeshKind.RibbonSpiral, VfxShaderKind.EnergyFresnel, VfxTextureKind.VoronoiEnergy,
                        c1, tGround, tGround + Vector3.up * 0.8f, Quaternion.identity, new Vector3(0f, 320f, 0f),
                        Vector3.one * 1.3f, Vector3.one * (0.95f * _scale), Vector3.one * 0.45f, 0f, 0.84f, 3.4f);
                    for (int i = 0; i < 5; i++)
                    {
                        float a = i * 72f * Mathf.Deg2Rad;
                        Vector3 p = tGround + new Vector3(Mathf.Cos(a) * 0.75f * _scale, 0f, Mathf.Sin(a) * 0.75f * _scale);
                        AddAaaAccent(VfxMeshKind.ShardSpike, VfxShaderKind.EnergyFresnel, VfxTextureKind.CausticsFine,
                            c2, p - Vector3.up * 0.2f, p + Vector3.up * 0.85f, Quaternion.Euler(-16f, i * 72f, 0f), Vector3.zero,
                            Vector3.one * 0.3f, new Vector3(0.42f, 1.3f, 0.42f) * _scale, Vector3.one * 0.25f, 0.16f + i * 0.05f, 0.76f, 3.2f);
                    }
                    return true;

                case MagicArtEffectPattern.NyraDraconicCryoBreath:
                    AddAaaAccent(VfxMeshKind.VortexFunnel, VfxShaderKind.EnergyFresnel, VfxTextureKind.CausticsFine,
                        c1, _caster + _dirFlat * 0.4f, _target + _dirFlat * 1.2f, lookRot * Quaternion.Euler(90f, 0f, 0f), new Vector3(0f, 0f, 280f),
                        Vector3.one * 0.45f, Vector3.one * (1.85f * _scale), Vector3.one * 2.3f, 0f, 0.68f, 3.4f);
                    AddBurst(_target, c2, 40, 0.20f, 5.4f, 0.74f);
                    return true;

                case MagicArtEffectPattern.NyraDraconicSolarBreath:
                    AddAaaAccent(VfxMeshKind.VortexFunnel, VfxShaderKind.ErosionSlash, VfxTextureKind.FluidWisps,
                        c2, _caster + _dirFlat * 0.4f, _target + _dirFlat * 1.5f, lookRot * Quaternion.Euler(90f, 0f, 0f), new Vector3(0f, 0f, -340f),
                        Vector3.one * 0.5f, Vector3.one * (2.05f * _scale), Vector3.one * 2.5f, 0f, 0.68f, 3.8f);
                    AddBeam(_caster, _target + _dirFlat * 1.6f, 10, 0f, 0.08f, 0.34f * _scale, 0.06f, true, c1, 0.06f, 0.56f);
                    return true;

                case MagicArtEffectPattern.NyraDraconicVoltBreath:
                    for (int i = -1; i <= 1; i++)
                        AddBeam(_caster, _target + _dirFlat * 1.4f + _rightFlat * (i * 0.85f * _scale), 14, 0.1f, 0.26f, 0.24f * _scale, 0.04f, false, i == 0 ? c2 : c1, Mathf.Abs(i) * 0.06f, 0.56f);
                    AddAaaAccent(VfxMeshKind.ShockwaveTorus, VfxShaderKind.ShockwaveRing, VfxTextureKind.LightningHeavy,
                        c1, tGround + Vector3.up * 0.2f, tGround + Vector3.up * 0.3f, Quaternion.identity, new Vector3(0f, 360f, 0f),
                        Vector3.one * 0.3f, Vector3.one * (2.1f * _scale), Vector3.one * 2.6f, 0.14f, 0.58f, 3.8f);
                    return true;

                case MagicArtEffectPattern.RheaCrimsonVisorShatter:
                    Vector3 visor = _target + Vector3.up * 0.58f;
                    AddAaaAccent(VfxMeshKind.ShockwaveTorus, VfxShaderKind.ShockwaveRing, VfxTextureKind.ShatterRing,
                        c1, visor, visor, lookRot * Quaternion.Euler(90f, 0f, 0f), new Vector3(0f, 0f, 360f),
                        Vector3.one * 0.2f, Vector3.one * (1.45f * _scale), Vector3.one * 1.8f, 0f, 0.48f, 3.6f);
                    AddBurst(visor, c2, 30, 0.15f, 5.6f, 0.55f);
                    return true;

                case MagicArtEffectPattern.RheaVolcanicCarapaceCrack:
                    AddAaaAccent(VfxMeshKind.GroundDisc, VfxShaderKind.GroundRuneDecal, VfxTextureKind.GroundCrack,
                        c1, tGround + Vector3.up * 0.05f, tGround + Vector3.up * 0.05f, Quaternion.identity, Vector3.zero,
                        Vector3.one * 0.4f, Vector3.one * (2.2f * _scale), Vector3.one * 2.5f, 0.06f, 0.82f, 3.6f);
                    AddAaaAccent(VfxMeshKind.SlashDoubleCross, VfxShaderKind.ErosionSlash, VfxTextureKind.SlashBrush,
                        c2, _target, _target, lookRot, new Vector3(0f, 0f, 220f),
                        Vector3.one * 0.6f, Vector3.one * (1.8f * _scale), Vector3.one * 2.1f, 0f, 0.48f, 3.6f);
                    return true;

                case MagicArtEffectPattern.RheaRubyWeaponDisarm:
                    AddAaaAccent(VfxMeshKind.SlashArc, VfxShaderKind.ErosionSlash, VfxTextureKind.ShatterRing,
                        c1, _target, _target, lookRot * Quaternion.Euler(45f, 0f, -45f), new Vector3(0f, 380f, 0f),
                        Vector3.one * 0.6f, Vector3.one * (1.75f * _scale), Vector3.one * 2.1f, 0f, 0.46f, 3.6f);
                    AddRing(_target, lookRot * Quaternion.Euler(90f, 0f, 0f), 20, 1.5f * _scale, 0.25f, 0f, 0f, 0.14f, -340f, c2, 0.10f, 0.50f);
                    return true;

                case MagicArtEffectPattern.RheaSystemCrashNova360:
                    AddAaaAccent(VfxMeshKind.DomeHemi, VfxShaderKind.EnergyFresnel, VfxTextureKind.ShatterRing,
                        c1, cGround, cGround, Quaternion.identity, new Vector3(0f, 280f, 0f),
                        Vector3.one * 0.4f, Vector3.one * (2.9f * _scale), Vector3.one * (3.6f * _scale), 0f, 0.78f, 4.0f);
                    AddAaaAccent(VfxMeshKind.ShockwaveTorus, VfxShaderKind.ShockwaveRing, VfxTextureKind.ShockwaveRing,
                        c2, cGround + Vector3.up * 0.25f, cGround + Vector3.up * 0.35f, Quaternion.identity, new Vector3(0f, -320f, 0f),
                        Vector3.one * 0.4f, Vector3.one * (3.2f * _scale), Vector3.one * (4.0f * _scale), 0.12f, 0.74f, 4.0f);
                    AddBurst(_caster, c1, 52, 0.22f, 7.2f, 0.80f);
                    return true;

                case MagicArtEffectPattern.KieranTurquoiseCrossIdeogram:
                    AddAaaAccent(VfxMeshKind.SlashDoubleCross, VfxShaderKind.ErosionSlash, VfxTextureKind.SlashBrush,
                        c1, _target, _target, lookRot * Quaternion.Euler(0f, 0f, 45f), Vector3.zero,
                        Vector3.one * 0.7f, Vector3.one * (2.05f * _scale), Vector3.one * 2.35f, 0f, 0.52f, 3.8f);
                    AddSlash(_target, lookRot * Quaternion.Euler(90f, 0f, 0f), 2.1f * _scale, -110f, 220f, 0.22f, c2, 0.14f, 0.46f);
                    AddAaaAccent(VfxMeshKind.ChronoRings, VfxShaderKind.EnergyFresnel, VfxTextureKind.AnuCircle,
                        c2, tGround + Vector3.up * 0.25f, tGround + Vector3.up * 0.25f, Quaternion.identity, new Vector3(0f, 240f, 0f),
                        Vector3.one * 1.6f, Vector3.one * 0.9f, Vector3.one * 0.8f, 0.18f, 0.68f, 3.2f);
                    return true;

                case MagicArtEffectPattern.KieranMatterCometRainSix:
                    for (int i = 0; i < 6; i++)
                    {
                        float a = i * 60f * Mathf.Deg2Rad;
                        Vector3 hit = tGround + new Vector3(Mathf.Cos(a) * 1.45f * _scale, 0.06f, Mathf.Sin(a) * 1.45f * _scale);
                        Vector3 sky = hit + new Vector3(-1.1f, 5.4f, 1.1f);
                        float d = i * 0.08f;
                        AddProp(PrimitiveType.Sphere, sky, hit, 0f, Vector3.one * 0.34f, Vector3.one * 0.48f, Vector3.zero, Vector3.zero, i % 2 == 0 ? c1 : c2, d, 0.40f);
                        AddBeam(sky, hit, 8, 0f, 0.04f, 0.18f, 0.03f, true, c2, d, 0.40f);
                        AddAaaAccent(VfxMeshKind.ShockwaveTorus, VfxShaderKind.ShockwaveRing, VfxTextureKind.ImpactStar,
                            c1, hit, hit, Quaternion.identity, Vector3.zero, Vector3.one * 0.2f, Vector3.one * 1.25f, Vector3.one * 1.55f, d + 0.32f, 0.42f, 3.6f);
                    }
                    return true;

                case MagicArtEffectPattern.KieranOmnislashPureBurst:
                    for (int i = 0; i < 8; i++)
                        AddAaaAccent(VfxMeshKind.SlashArc, VfxShaderKind.ErosionSlash, VfxTextureKind.SlashBrush,
                            i % 2 == 0 ? c1 : c2, _target + Vector3.up * ((i % 3) * 0.25f - 0.2f), _target,
                            Quaternion.Euler(i * 42f - 70f, i * 48f, i * 33f), new Vector3(0f, 360f, 0f),
                            Vector3.one * 0.7f, Vector3.one * (2.3f * _scale), Vector3.one * 2.8f, i * 0.06f, 0.34f, 4.0f);
                    AddAaaAccent(VfxMeshKind.DomeHemi, VfxShaderKind.EnergyFresnel, VfxTextureKind.ImpactStar,
                        c2, tGround, tGround, Quaternion.identity, new Vector3(0f, 320f, 0f),
                        Vector3.one * 0.3f, Vector3.one * (3.2f * _scale), Vector3.one * (4.0f * _scale), 0.48f, 0.70f, 4.2f);
                    AddBurst(_target, c1, 58, 0.24f, 8.0f, 0.88f);
                    return true;

                case MagicArtEffectPattern.SeleneCelestialAuroraPillars:
                    for (int i = 0; i < 4; i++)
                    {
                        float a = i * 90f * Mathf.Deg2Rad;
                        Vector3 p = tGround + new Vector3(Mathf.Cos(a) * 1.25f * _scale, 0f, Mathf.Sin(a) * 1.25f * _scale);
                        AddBeam(p + Vector3.up * 4.8f, p, 8, 0f, 0.02f, 0.32f * _scale, 0.06f, false, i % 2 == 0 ? c1 : c2, i * 0.06f, 0.76f);
                    }
                    AddAaaAccent(VfxMeshKind.GroundDisc, VfxShaderKind.GroundRuneDecal, VfxTextureKind.AnuCircle,
                        c2, tGround + Vector3.up * 0.05f, tGround + Vector3.up * 0.05f, Quaternion.identity, new Vector3(0f, 160f, 0f),
                        Vector3.one * 0.5f, Vector3.one * (2.5f * _scale), Vector3.one * 2.8f, 0.04f, 0.88f, 3.4f);
                    return true;

                case MagicArtEffectPattern.NoxianAbyssalVoidRifts:
                    for (int i = 0; i < 4; i++)
                    {
                        float a = (i * 90f + 45f) * Mathf.Deg2Rad;
                        Vector3 p = tGround + new Vector3(Mathf.Cos(a) * 1.25f * _scale, 0.05f, Mathf.Sin(a) * 1.25f * _scale);
                        AddAaaAccent(VfxMeshKind.VortexFunnel, VfxShaderKind.EnergyFresnel, VfxTextureKind.SmokeDissolve,
                            c1, p, p + Vector3.up * 0.6f, Quaternion.identity, new Vector3(0f, -380f, 0f),
                            Vector3.one * 0.4f, Vector3.one * (1.25f * _scale), Vector3.one * 1.55f, i * 0.07f, 0.74f, 3.6f);
                    }
                    AddBurst(_target, c1, 38, 0.20f, 5.8f, 0.72f);
                    return true;

                case MagicArtEffectPattern.TwinsAsuraDualElemental:
                    for (int i = 0; i < 5; i++)
                    {
                        float a = i * 72f * Mathf.Deg2Rad;
                        Vector3 p = tGround + new Vector3(Mathf.Cos(a) * 1.35f * _scale, 0f, Mathf.Sin(a) * 1.35f * _scale);
                        AddBeam(p + Vector3.up * 4.6f, p, 12, 0f, i % 2 == 0 ? 0.04f : 0.24f, 0.30f * _scale, 0.06f, false, i % 2 == 0 ? c1 : c2, i * 0.07f, 0.64f);
                    }
                    AddAaaAccent(VfxMeshKind.ShockwaveTorus, VfxShaderKind.ShockwaveRing, VfxTextureKind.LightningHeavy,
                        c2, tGround + Vector3.up * 0.2f, tGround + Vector3.up * 0.3f, Quaternion.identity, new Vector3(0f, 280f, 0f),
                        Vector3.one * 0.4f, Vector3.one * (2.6f * _scale), Vector3.one * 3.2f, 0.24f, 0.66f, 3.8f);
                    return true;

                case MagicArtEffectPattern.TwinsYinYangEclipseNova:
                    AddAaaAccent(VfxMeshKind.SlashArc, VfxShaderKind.ErosionSlash, VfxTextureKind.ImpactStar,
                        c1, _target + _rightFlat * 1.4f, _target, Quaternion.Euler(0f, 0f, 0f), new Vector3(0f, 360f, 0f),
                        Vector3.one * 1.1f, Vector3.one * (2.4f * _scale), Vector3.one * 0.5f, 0f, 0.52f, 4.0f);
                    AddAaaAccent(VfxMeshKind.SlashArc, VfxShaderKind.ErosionSlash, VfxTextureKind.SmokeDissolve,
                        c2, _target - _rightFlat * 1.4f, _target, Quaternion.Euler(0f, 180f, 0f), new Vector3(0f, -360f, 0f),
                        Vector3.one * 1.1f, Vector3.one * (2.4f * _scale), Vector3.one * 0.5f, 0f, 0.52f, 4.0f);
                    AddAaaAccent(VfxMeshKind.DomeHemi, VfxShaderKind.EnergyFresnel, VfxTextureKind.ImpactStar,
                        c1, tGround, tGround, Quaternion.identity, new Vector3(0f, 240f, 0f),
                        Vector3.one * 0.4f, Vector3.one * (3.3f * _scale), Vector3.one * (4.2f * _scale), 0.38f, 0.85f, 4.2f);
                    AddBurst(_target, c2, 58, 0.25f, 8.2f, 0.92f);
                    return true;

                case MagicArtEffectPattern.DarianCompassContainmentShot:
                    AddBeam(_caster, _target, 8, 0f, 0f, 0.18f, 0.03f, true, c1, 0f, 0.34f);
                    AddAaaAccent(VfxMeshKind.GroundDisc, VfxShaderKind.GroundRuneDecal, VfxTextureKind.QuantumClock,
                        c2, tGround + Vector3.up * 0.06f, tGround + Vector3.up * 0.06f, Quaternion.identity, new Vector3(0f, 220f, 0f),
                        Vector3.one * 1.6f, Vector3.one * (1.1f * _scale), Vector3.one * 0.95f, 0.14f, 0.78f, 3.2f);
                    return true;

                case MagicArtEffectPattern.DarianFrigateOrbitalSalvo:
                    for (int i = 0; i < 6; i++)
                    {
                        float off = (i - 2.5f) * 0.65f * _scale;
                        Vector3 hit = tGround + _rightFlat * off + _dirFlat * ((i % 2 == 0 ? 0.5f : -0.5f) * _scale);
                        Vector3 sky = hit + new Vector3(1.2f, 5.8f, -1.2f);
                        float d = i * 0.07f;
                        AddBeam(sky, hit, 8, 0f, 0.03f, 0.28f * _scale, 0.06f, true, i % 2 == 0 ? c1 : c2, d, 0.44f);
                        AddAaaAccent(VfxMeshKind.ShockwaveTorus, VfxShaderKind.ShockwaveRing, VfxTextureKind.ShockwaveRing,
                            c2, hit + Vector3.up * 0.08f, hit + Vector3.up * 0.12f, Quaternion.identity, Vector3.zero,
                            Vector3.one * 0.2f, Vector3.one * 1.45f, Vector3.one * 1.85f, d + 0.26f, 0.46f, 3.6f);
                    }
                    AddBurst(_target, c1, 52, 0.24f, 7.4f, 0.85f);
                    return true;

                // ==================== 22. SKILLS BASE DE JOB, GRADUAÇÃO & ESPÉCIES (17) ====================
                case MagicArtEffectPattern.JobBioFirstAidGlow:
                    AddAaaAccent(VfxMeshKind.RibbonSpiral, VfxShaderKind.EnergyFresnel, VfxTextureKind.CausticsFine,
                        c1, tGround, tGround + Vector3.up * 1.1f, Quaternion.identity, new Vector3(0f, 210f, 0f),
                        Vector3.one * 0.45f, Vector3.one * (1.15f * _scale), Vector3.one * 1.35f, 0f, 0.78f, 2.8f);
                    AddBurst(_target, c2, 22, 0.16f, 2.4f, 0.75f);
                    return true;

                case MagicArtEffectPattern.JobShieldBashImpact:
                    AddAaaAccent(VfxMeshKind.ShockwaveTorus, VfxShaderKind.ShockwaveRing, VfxTextureKind.ImpactStar,
                        c1, _target, _target, lookRot * Quaternion.Euler(90f, 0f, 0f), Vector3.zero,
                        Vector3.one * 0.2f, Vector3.one * (1.45f * _scale), Vector3.one * 1.85f, 0f, 0.48f, 3.4f);
                    AddBurst(_target, c2, 24, 0.15f, 4.8f, 0.50f);
                    return true;

                case MagicArtEffectPattern.JobAegisGuardDome:
                    AddAaaAccent(VfxMeshKind.DomeHemi, VfxShaderKind.EnergyFresnel, VfxTextureKind.AnuCircle,
                        c1, cGround, cGround, Quaternion.identity, new Vector3(0f, 130f, 0f),
                        Vector3.one * 0.35f, Vector3.one * (1.45f * _scale), Vector3.one * 1.65f, 0f, 0.88f, 3.0f);
                    return true;

                case MagicArtEffectPattern.JobFlareCrossBurst:
                    AddAaaAccent(VfxMeshKind.DomeHemi, VfxShaderKind.EnergyFresnel, VfxTextureKind.VoronoiEnergy,
                        c1, tGround, tGround, Quaternion.identity, new Vector3(0f, 220f, 0f),
                        Vector3.one * 0.3f, Vector3.one * (2.0f * _scale), Vector3.one * 2.4f, 0f, 0.72f, 3.6f);
                    AddBeam(tGround - _rightFlat * 1.9f, tGround + _rightFlat * 1.9f, 6, 0f, 0.05f, 0.24f, 0.04f, false, c2, 0.06f, 0.58f);
                    AddBeam(tGround - _dirFlat * 1.9f, tGround + _dirFlat * 1.9f, 6, 0f, 0.05f, 0.24f, 0.04f, false, c2, 0.06f, 0.58f);
                    return true;

                case MagicArtEffectPattern.JobVoltChainDiamond:
                    for (int i = 0; i < 4; i++)
                    {
                        float a = i * 90f * Mathf.Deg2Rad;
                        Vector3 p = tGround + new Vector3(Mathf.Cos(a) * 1.35f * _scale, 0.1f, Mathf.Sin(a) * 1.35f * _scale);
                        AddBeam(p + Vector3.up * 4.2f, p, 12, 0f, 0.24f, 0.22f, 0.04f, false, i % 2 == 0 ? c1 : c2, i * 0.06f, 0.50f);
                    }
                    AddRing(tGround, Quaternion.identity, 4, 0.3f, 2.0f * _scale, 0.12f, 0.12f, 0.14f, 0f, c1, 0.10f, 0.58f);
                    return true;

                case MagicArtEffectPattern.JobOrbitalSniperLine:
                    AddBeam(_caster, _target + _dirFlat * 1.5f, 8, 0f, 0f, 0.20f * _scale, 0.02f, true, c1, 0f, 0.38f);
                    AddAaaAccent(VfxMeshKind.ShockwaveTorus, VfxShaderKind.ShockwaveRing, VfxTextureKind.ImpactStar,
                        c2, _target, _target, lookRot * Quaternion.Euler(90f, 0f, 0f), Vector3.zero,
                        Vector3.one * 0.2f, Vector3.one * (1.35f * _scale), Vector3.one * 1.65f, 0.14f, 0.42f, 3.6f);
                    return true;

                case MagicArtEffectPattern.JobHastePulseRings:
                    for (int i = 0; i < 3; i++)
                        AddAaaAccent(VfxMeshKind.ShockwaveTorus, VfxShaderKind.ShockwaveRing, VfxTextureKind.QuantumClock,
                            i % 2 == 0 ? c1 : c2, tGround + Vector3.up * (0.2f + i * 0.5f), tGround + Vector3.up * (1.5f + i * 0.2f),
                            Quaternion.identity, new Vector3(0f, 360f, 0f), Vector3.one * 0.35f, Vector3.one * (1.4f * _scale), Vector3.one * 1.7f, i * 0.09f, 0.62f, 3.2f);
                    return true;

                case MagicArtEffectPattern.JobStarHolyNovaCross:
                    AddAaaAccent(VfxMeshKind.DomeHemi, VfxShaderKind.EnergyFresnel, VfxTextureKind.AnuCircle,
                        c1, tGround, tGround, Quaternion.identity, new Vector3(0f, 180f, 0f),
                        Vector3.one * 0.4f, Vector3.one * (2.4f * _scale), Vector3.one * 2.9f, 0f, 0.85f, 3.8f);
                    AddBeam(tGround + Vector3.up * 5.0f, tGround, 10, 0f, 0.02f, 0.42f * _scale, 0.08f, false, c2, 0.06f, 0.72f);
                    AddBurst(_target, c1, 40, 0.20f, 5.8f, 0.80f);
                    return true;

                case MagicArtEffectPattern.JobVoidMeteorDiamondDrop:
                    Vector3 mSky = tGround + new Vector3(1.2f, 5.6f, -1.2f);
                    AddProp(PrimitiveType.Sphere, mSky, tGround + Vector3.up * 0.2f, 0f, Vector3.one * 0.55f, Vector3.one * (0.95f * _scale), Vector3.zero, new Vector3(240f, 360f, 180f), c2, 0f, 0.46f);
                    AddBeam(mSky, tGround, 10, 0f, 0.06f, 0.32f, 0.06f, true, c1, 0f, 0.46f);
                    AddAaaAccent(VfxMeshKind.GroundDisc, VfxShaderKind.GroundRuneDecal, VfxTextureKind.GroundCrack,
                        c2, tGround + Vector3.up * 0.05f, tGround + Vector3.up * 0.05f, Quaternion.identity, Vector3.zero,
                        Vector3.one * 0.4f, Vector3.one * (2.7f * _scale), Vector3.one * 3.1f, 0.36f, 0.82f, 3.8f);
                    return true;

                case MagicArtEffectPattern.GradTier1PrecisionStrike:
                    AddAaaAccent(VfxMeshKind.SlashArc, VfxShaderKind.ErosionSlash, VfxTextureKind.PierceStreak,
                        c1, _target, _target, lookRot * Quaternion.Euler(15f, 0f, 25f), new Vector3(0f, 340f, 0f),
                        Vector3.one * 0.5f, Vector3.one * (1.65f * _scale), Vector3.one * 1.95f, 0f, 0.42f, 3.4f);
                    AddRing(_target, lookRot * Quaternion.Euler(90f, 0f, 0f), 16, 0.2f, 1.25f * _scale, 0f, 0f, 0.10f, 240f, c2, 0.10f, 0.42f);
                    return true;

                case MagicArtEffectPattern.GradTier2TacticalRupture:
                    AddAaaAccent(VfxMeshKind.SlashDoubleCross, VfxShaderKind.ErosionSlash, VfxTextureKind.SlashBrush,
                        c1, _target, _target, lookRot, new Vector3(0f, 220f, 0f),
                        Vector3.one * 0.6f, Vector3.one * (2.05f * _scale), Vector3.one * 2.4f, 0f, 0.54f, 3.6f);
                    AddAaaAccent(VfxMeshKind.DomeHemi, VfxShaderKind.EnergyFresnel, VfxTextureKind.AnuCircle,
                        c2, cGround, cGround, Quaternion.identity, new Vector3(0f, 140f, 0f),
                        Vector3.one * 0.4f, Vector3.one * (1.5f * _scale), Vector3.one * 1.7f, 0.14f, 0.68f, 3.0f);
                    return true;

                case MagicArtEffectPattern.GradTier3StellarJudgement:
                    AddBeam(tGround + Vector3.up * 6.0f, tGround, 12, 0f, 0.05f, 0.58f * _scale, 0.12f, true, c1, 0f, 0.66f);
                    AddAaaAccent(VfxMeshKind.ChronoRings, VfxShaderKind.EnergyFresnel, VfxTextureKind.AnuCircle,
                        c2, tGround + Vector3.up * 0.8f, tGround + Vector3.up * 0.8f, Quaternion.Euler(20f, 0f, 20f),
                        new Vector3(0f, 320f, 0f), Vector3.one * 0.6f, Vector3.one * (2.8f * _scale), Vector3.one * 3.4f, 0.18f, 0.82f, 4.0f);
                    AddAaaAccent(VfxMeshKind.ShockwaveTorus, VfxShaderKind.ShockwaveRing, VfxTextureKind.ImpactStar,
                        c1, tGround + Vector3.up * 0.2f, tGround + Vector3.up * 0.25f, Quaternion.identity, Vector3.zero,
                        Vector3.one * 0.4f, Vector3.one * (3.2f * _scale), Vector3.one * 4.0f, 0.24f, 0.76f, 4.0f);
                    AddBurst(_target, c2, 54, 0.24f, 7.6f, 0.88f);
                    return true;

                case MagicArtEffectPattern.SpeciesAcidGelSplash:
                    AddProp(PrimitiveType.Sphere, _caster, _target, 1.25f, Vector3.one * 0.24f, Vector3.one * 0.36f, Vector3.zero, new Vector3(240f, 360f, 0f), c1, 0f, 0.38f);
                    AddAaaAccent(VfxMeshKind.GroundDisc, VfxShaderKind.GroundRuneDecal, VfxTextureKind.SmokeDissolve,
                        c2, tGround + Vector3.up * 0.04f, tGround + Vector3.up * 0.04f, Quaternion.identity, new Vector3(0f, 120f, 0f),
                        Vector3.one * 0.3f, Vector3.one * (1.65f * _scale), Vector3.one * 1.9f, 0.32f, 0.78f, 3.0f);
                    return true;

                case MagicArtEffectPattern.SpeciesPrismShardCross:
                    for (int i = 0; i < 4; i++)
                    {
                        float a = i * 90f * Mathf.Deg2Rad;
                        Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                        AddAaaAccent(VfxMeshKind.ShardSpike, VfxShaderKind.EnergyFresnel, VfxTextureKind.CausticsFine,
                            i % 2 == 0 ? c1 : c2, _target, _target + dir * (1.65f * _scale), Quaternion.LookRotation(dir) * Quaternion.Euler(90f, 0f, 0f),
                            new Vector3(0f, 0f, 360f), Vector3.one * 0.3f, new Vector3(0.45f, 1.25f, 0.45f) * _scale, Vector3.zero, i * 0.04f, 0.56f, 3.4f);
                    }
                    return true;

                case MagicArtEffectPattern.SpeciesMagmaEruptionDiamond:
                    AddAaaAccent(VfxMeshKind.VortexFunnel, VfxShaderKind.EnergyFresnel, VfxTextureKind.GroundCrack,
                        c1, tGround - Vector3.up * 0.2f, tGround + Vector3.up * 0.8f, Quaternion.identity, new Vector3(0f, 240f, 0f),
                        Vector3.one * 0.4f, Vector3.one * (2.1f * _scale), Vector3.one * 2.5f, 0f, 0.76f, 3.8f);
                    AddBurst(_target, c2, 42, 0.22f, 6.4f, 0.75f);
                    return true;

                case MagicArtEffectPattern.SpeciesAbyssalTidalSurge:
                    AddAaaAccent(VfxMeshKind.ShockwaveTorus, VfxShaderKind.ShockwaveRing, VfxTextureKind.CausticsFine,
                        c1, cGround + Vector3.up * 0.25f, tGround + _dirFlat * 0.8f + Vector3.up * 0.25f, Quaternion.identity, new Vector3(0f, 180f, 0f),
                        Vector3.one * 0.45f, Vector3.one * (2.1f * _scale), Vector3.one * 2.6f, 0f, 0.70f, 3.2f);
                    AddBurst(_target, c2, 34, 0.20f, 4.8f, 0.68f);
                    return true;

                case MagicArtEffectPattern.SpeciesVoidRiftLightning:
                    AddBeam(tGround + Vector3.up * 5.2f, tGround, 14, 0f, 0.28f, 0.36f * _scale, 0.08f, false, c1, 0f, 0.56f);
                    AddAaaAccent(VfxMeshKind.VortexFunnel, VfxShaderKind.EnergyFresnel, VfxTextureKind.LightningHeavy,
                        c2, tGround, tGround + Vector3.up * 0.5f, Quaternion.identity, new Vector3(0f, -380f, 0f),
                        Vector3.one * 0.4f, Vector3.one * (2.2f * _scale), Vector3.one * 2.7f, 0.08f, 0.68f, 3.8f);
                    AddBurst(_target, c1, 40, 0.22f, 6.2f, 0.74f);
                    return true;

                // ==================== 23. RAIZ DO CLONE — SOL, VAZIO & ETERNO (21 PADRÕES 3D EXCLUSIVOS) ====================
                case MagicArtEffectPattern.CloneSolChamaAurora:
                    AddProp(PrimitiveType.Sphere, _caster, _target, 0.65f, Vector3.one * 0.22f, Vector3.one * (0.56f * _scale), Vector3.zero, new Vector3(320f, 440f, 0f), c1, 0f, 0.42f);
                    AddAaaAccent(VfxMeshKind.ShockwaveTorus, VfxShaderKind.ShockwaveRing, VfxTextureKind.ImpactStar,
                        c1, tGround + Vector3.up * 0.2f, tGround + Vector3.up * 0.25f, Quaternion.identity, new Vector3(0f, 260f, 0f),
                        Vector3.one * 0.3f, Vector3.one * (1.8f * _scale), Vector3.one * 2.2f, 0.36f, 0.52f, 3.6f);
                    AddBurst(_target, c2, 34, 0.18f, 5.2f, 0.68f);
                    return true;

                case MagicArtEffectPattern.CloneSolRaioHelio:
                    AddBeam(_caster + Vector3.up * 0.1f, _target + _dirFlat * 1.4f, 16, 0f, 0.16f, 0.34f * _scale, 0.06f, false, c1, 0f, 0.58f);
                    AddAaaAccent(VfxMeshKind.RibbonSpiral, VfxShaderKind.ErosionSlash, VfxTextureKind.PierceStreak,
                        c2, _caster, _target, lookRot, new Vector3(0f, 0f, 540f),
                        Vector3.one * 0.45f, Vector3.one * (1.55f * _scale), Vector3.one * 1.9f, 0.04f, 0.54f, 3.8f);
                    AddBurst(_target, c1, 36, 0.20f, 5.6f, 0.66f);
                    return true;

                case MagicArtEffectPattern.CloneSolBencaoAlvorada:
                    AddBeam(cGround + Vector3.up * 5.6f, cGround, 14, 0f, 0.24f, 0.42f * _scale, 0.14f, false, c1, 0f, 0.72f);
                    AddAaaAccent(VfxMeshKind.DomeHemi, VfxShaderKind.EnergyFresnel, VfxTextureKind.AnuCircle,
                        c2, cGround, cGround + Vector3.up * 0.2f, Quaternion.identity, new Vector3(0f, 150f, 0f),
                        Vector3.one * 0.35f, Vector3.one * (1.75f * _scale), Vector3.one * 2.15f, 0.08f, 0.76f, 3.2f);
                    AddBurst(_caster, c2, 30, 0.18f, 3.4f, 0.78f);
                    return true;

                case MagicArtEffectPattern.CloneSolPilaresFogo:
                    for (int i = 0; i < 3; i++)
                    {
                        float a = i * 120f * Mathf.Deg2Rad;
                        Vector3 p = tGround + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (1.15f * _scale);
                        AddBeam(p + Vector3.up * 5.0f, p, 12, 0f, 0.22f, 0.32f * _scale, 0.08f, false, i % 2 == 0 ? c1 : c2, i * 0.10f, 0.58f);
                    }
                    AddAaaAccent(VfxMeshKind.GroundDisc, VfxShaderKind.GroundRuneDecal, VfxTextureKind.ImpactStar,
                        c1, tGround + Vector3.up * 0.05f, tGround + Vector3.up * 0.05f, Quaternion.identity, new Vector3(0f, 160f, 0f),
                        Vector3.one * 0.4f, Vector3.one * (2.3f * _scale), Vector3.one * 2.7f, 0.05f, 0.82f, 3.6f);
                    AddBurst(_target, c1, 42, 0.22f, 6.2f, 0.76f);
                    return true;

                case MagicArtEffectPattern.CloneSolMantoSolar:
                    AddAaaAccent(VfxMeshKind.ShockwaveTorus, VfxShaderKind.EnergyFresnel, VfxTextureKind.AnuCircle,
                        c1, cGround + Vector3.up * 0.9f, cGround + Vector3.up * 1.1f, Quaternion.identity, new Vector3(0f, 300f, 0f),
                        Vector3.one * 0.45f, Vector3.one * (1.65f * _scale), Vector3.one * 1.95f, 0f, 0.82f, 3.4f);
                    AddHelix(cGround, 0.6f, 1.45f * _scale, 2.2f, 2.6f, 0f, 320f, 0.12f, false, c2, 0.06f, 0.84f);
                    AddBurst(_caster, c1, 32, 0.18f, 4.0f, 0.76f);
                    return true;

                case MagicArtEffectPattern.CloneSolJulgamentoRadiante:
                    AddAaaAccent(VfxMeshKind.DomeHemi, VfxShaderKind.ErosionSlash, VfxTextureKind.ImpactStar,
                        c1, cGround + Vector3.up * 0.3f, tGround + _dirFlat * 0.9f, lookRot, new Vector3(0f, 180f, 0f),
                        Vector3.one * 0.4f, Vector3.one * (2.2f * _scale), Vector3.one * 2.7f, 0f, 0.70f, 3.8f);
                    AddRing(tGround, Quaternion.identity, 28, 0.35f, 2.3f * _scale, 0.2f, 0.4f, 0.14f, 220f, c2, 0.12f, 0.66f);
                    AddBurst(_target, c2, 40, 0.20f, 5.8f, 0.72f);
                    return true;

                case MagicArtEffectPattern.CloneSolSupernovaEterna:
                    AddAaaAccent(VfxMeshKind.DomeHemi, VfxShaderKind.EnergyFresnel, VfxTextureKind.ImpactStar,
                        c1, cGround, cGround, Quaternion.identity, new Vector3(0f, 240f, 0f),
                        Vector3.one * 0.3f, Vector3.one * (3.2f * _scale), Vector3.one * (3.9f * _scale), 0f, 0.95f, 4.4f);
                    AddAaaAccent(VfxMeshKind.ShockwaveTorus, VfxShaderKind.ShockwaveRing, VfxTextureKind.ShockwaveRing,
                        c2, cGround + Vector3.up * 0.25f, cGround + Vector3.up * 0.3f, Quaternion.identity, new Vector3(0f, -320f, 0f),
                        Vector3.one * 0.35f, Vector3.one * (3.4f * _scale), Vector3.one * (4.2f * _scale), 0.12f, 0.88f, 4.2f);
                    AddBurst(_caster, c1, 56, 0.25f, 8.2f, 0.94f);
                    return true;

                case MagicArtEffectPattern.CloneVazToqueEntropia:
                    AddAaaAccent(VfxMeshKind.ShardSpike, VfxShaderKind.ErosionSlash, VfxTextureKind.PierceStreak,
                        c1, _caster, _target, lookRot * Quaternion.Euler(90f, 0f, 25f), new Vector3(0f, 0f, 640f),
                        Vector3.one * 0.35f, Vector3.one * (1.25f * _scale), Vector3.zero, 0f, 0.44f, 3.4f);
                    AddBurst(_target, c2, 28, 0.18f, 4.6f, 0.60f);
                    return true;

                case MagicArtEffectPattern.CloneVazNevoaVenenosa:
                    AddAaaAccent(VfxMeshKind.GroundDisc, VfxShaderKind.GroundRuneDecal, VfxTextureKind.SmokeDissolve,
                        c1, tGround + Vector3.up * 0.05f, tGround + Vector3.up * 0.05f, Quaternion.identity, new Vector3(0f, 120f, 0f),
                        Vector3.one * 0.4f, Vector3.one * (2.2f * _scale), Vector3.one * 2.6f, 0f, 0.86f, 3.3f);
                    AddAaaAccent(VfxMeshKind.VortexFunnel, VfxShaderKind.EnergyFresnel, VfxTextureKind.FluidWisps,
                        c2, tGround, tGround + Vector3.up * 0.7f, Quaternion.identity, new Vector3(0f, -220f, 0f),
                        Vector3.one * 0.35f, Vector3.one * (1.65f * _scale), Vector3.one * 2.0f, 0.08f, 0.78f, 3.2f);
                    AddBurst(_target, c1, 34, 0.19f, 4.2f, 0.76f);
                    return true;

                case MagicArtEffectPattern.CloneVazInvocarEspectro:
                    AddAaaAccent(VfxMeshKind.VortexFunnel, VfxShaderKind.EnergyFresnel, VfxTextureKind.AnuCircle,
                        c1, cGround + _dirFlat * 1.4f, cGround + _dirFlat * 1.4f + Vector3.up * 1.2f, Quaternion.identity, new Vector3(0f, 340f, 0f),
                        Vector3.one * 0.3f, Vector3.one * (1.7f * _scale), Vector3.one * 2.1f, 0f, 0.84f, 3.6f);
                    AddHelix(cGround + _dirFlat * 1.4f, 0.3f, 1.35f * _scale, 2.5f, 3.2f, 0f, -340f, 0.12f, false, c2, 0.06f, 0.80f);
                    AddBurst(_caster + _dirFlat * 1.4f, c1, 36, 0.20f, 4.8f, 0.78f);
                    return true;

                case MagicArtEffectPattern.CloneVazMaldicaoAbissal:
                    AddAaaAccent(VfxMeshKind.GroundDisc, VfxShaderKind.GroundRuneDecal, VfxTextureKind.AnuCircle,
                        c1, tGround + Vector3.up * 0.06f, tGround + Vector3.up * 0.06f, Quaternion.identity, new Vector3(0f, -190f, 0f),
                        Vector3.one * 0.35f, Vector3.one * (2.3f * _scale), Vector3.one * 2.7f, 0f, 0.82f, 3.5f);
                    AddBeam(_target, _caster, 12, 0.4f, 0.06f, 0.18f, 0.05f, true, c2, 0.14f, 0.56f);
                    AddBurst(_target, c2, 34, 0.19f, 4.8f, 0.72f);
                    return true;

                case MagicArtEffectPattern.CloneVazChuvaMeteoros:
                    for (int i = 0; i < 4; i++)
                    {
                        float a = i * 90f * Mathf.Deg2Rad;
                        Vector3 dst = tGround + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (1.25f * _scale);
                        AddProp(PrimitiveType.Sphere, dst + new Vector3(-2.4f, 6.2f, -1.6f), dst, 0f, Vector3.one * 0.45f, Vector3.one * 0.65f, Vector3.zero, new Vector3(420f, 360f, 240f), i % 2 == 0 ? c1 : c2, i * 0.09f, 0.48f);
                    }
                    AddAaaAccent(VfxMeshKind.ShockwaveTorus, VfxShaderKind.ShockwaveRing, VfxTextureKind.GroundCrack,
                        c1, tGround + Vector3.up * 0.1f, tGround + Vector3.up * 0.15f, Quaternion.identity, new Vector3(0f, 220f, 0f),
                        Vector3.one * 0.4f, Vector3.one * (2.5f * _scale), Vector3.one * 3.1f, 0.24f, 0.70f, 3.8f);
                    AddBurst(_target, c2, 46, 0.22f, 6.8f, 0.80f);
                    return true;

                case MagicArtEffectPattern.CloneVazBuracoNegro:
                    AddAaaAccent(VfxMeshKind.VortexFunnel, VfxShaderKind.EnergyFresnel, VfxTextureKind.VoronoiEnergy,
                        c1, tGround + Vector3.up * 0.7f, tGround + Vector3.up * 0.5f, Quaternion.identity, new Vector3(0f, -460f, 0f),
                        Vector3.one * 2.4f, Vector3.one * (1.8f * _scale), Vector3.one * 0.5f, 0f, 0.88f, 4.0f);
                    AddRing(tGround + Vector3.up * 0.4f, Quaternion.identity, 32, 2.8f * _scale, 0.25f, 0.4f, 0.4f, 0.16f, -420f, c2, 0.04f, 0.84f);
                    AddBurst(_target, c1, 44, 0.22f, 6.4f, 0.82f);
                    return true;

                case MagicArtEffectPattern.CloneVazColapsoApocalipse:
                    AddAaaAccent(VfxMeshKind.VortexFunnel, VfxShaderKind.EnergyFresnel, VfxTextureKind.VoronoiEnergy,
                        c1, tGround + Vector3.up * 1.0f, tGround + Vector3.up * 0.6f, Quaternion.identity, new Vector3(0f, -540f, 0f),
                        Vector3.one * 3.2f, Vector3.one * (2.6f * _scale), Vector3.one * 0.7f, 0f, 0.98f, 4.5f);
                    AddAaaAccent(VfxMeshKind.ShockwaveTorus, VfxShaderKind.ShockwaveRing, VfxTextureKind.ShockwaveRing,
                        c2, tGround + Vector3.up * 0.25f, tGround + Vector3.up * 0.35f, Quaternion.identity, new Vector3(0f, 360f, 0f),
                        Vector3.one * 0.4f, Vector3.one * (3.5f * _scale), Vector3.one * (4.3f * _scale), 0.14f, 0.88f, 4.4f);
                    AddBurst(_target, c2, 58, 0.26f, 8.6f, 0.96f);
                    return true;

                case MagicArtEffectPattern.CloneEteLaminaCronos:
                    AddAaaAccent(VfxMeshKind.ShardSpike, VfxShaderKind.ErosionSlash, VfxTextureKind.PierceStreak,
                        c1, _caster, _target, lookRot * Quaternion.Euler(90f, 0f, -35f), new Vector3(0f, 0f, 720f),
                        Vector3.one * 0.35f, Vector3.one * (1.35f * _scale), Vector3.zero, 0f, 0.44f, 3.6f);
                    AddRing(_target, lookRot * Quaternion.Euler(90f, 0f, 0f), 20, 0.15f, 1.3f * _scale, 0f, 0f, 0.10f, 300f, c2, 0.14f, 0.42f);
                    AddBurst(_target, c1, 28, 0.18f, 4.6f, 0.58f);
                    return true;

                case MagicArtEffectPattern.CloneEtePulsoAceleracao:
                    AddRing(cGround, Quaternion.identity, 28, 0.3f, 2.2f * _scale, 0.15f, 1.9f, 0.12f, 480f, c1, 0f, 0.74f);
                    AddAaaAccent(VfxMeshKind.RibbonSpiral, VfxShaderKind.EnergyFresnel, VfxTextureKind.AnuCircle,
                        c2, cGround, cGround + Vector3.up * 0.6f, Quaternion.identity, new Vector3(0f, 420f, 0f),
                        Vector3.one * 0.4f, Vector3.one * (1.8f * _scale), Vector3.one * 2.2f, 0.06f, 0.72f, 3.4f);
                    AddBurst(_caster, c1, 32, 0.18f, 4.4f, 0.70f);
                    return true;

                case MagicArtEffectPattern.CloneEteCampoEstase:
                    AddAaaAccent(VfxMeshKind.DomeHemi, VfxShaderKind.EnergyFresnel, VfxTextureKind.AnuCircle,
                        c1, tGround, tGround, Quaternion.identity, new Vector3(0f, -140f, 0f),
                        Vector3.one * 0.35f, Vector3.one * (2.2f * _scale), Vector3.one * 2.5f, 0f, 0.86f, 3.5f);
                    AddRing(tGround + Vector3.up * 0.15f, Quaternion.identity, 30, 2.3f * _scale, 0.3f, 0.15f, 0.15f, 0.14f, -240f, c2, 0.08f, 0.78f);
                    AddBurst(_target, c2, 34, 0.19f, 4.4f, 0.76f);
                    return true;

                case MagicArtEffectPattern.CloneEteDobraRealidade:
                    AddAaaAccent(VfxMeshKind.VortexFunnel, VfxShaderKind.ErosionSlash, VfxTextureKind.PierceStreak,
                        c2, cGround, cGround + Vector3.up * 1.1f, Quaternion.identity, new Vector3(0f, 520f, 0f),
                        Vector3.one * 0.45f, Vector3.one * (1.45f * _scale), Vector3.zero, 0f, 0.56f, 3.6f);
                    AddBeam(_caster, _target, 14, 0f, 0.14f, 0.24f * _scale, 0.05f, false, c1, 0f, 0.46f);
                    AddBurst(_target, c1, 36, 0.20f, 5.6f, 0.64f);
                    return true;

                case MagicArtEffectPattern.CloneEteFraturaEspaco:
                    AddBeam(_caster, _target + _dirFlat * 1.6f, 16, 0f, 0.20f, 0.36f * _scale, 0.08f, false, c1, 0f, 0.64f);
                    AddAaaAccent(VfxMeshKind.ShardSpike, VfxShaderKind.ErosionSlash, VfxTextureKind.LightningHeavy,
                        c2, _caster, _target, lookRot, new Vector3(0f, 0f, -480f),
                        Vector3.one * 0.45f, Vector3.one * (1.85f * _scale), Vector3.one * 2.3f, 0.14f, 0.62f, 3.9f);
                    AddBurst(_target, c2, 42, 0.22f, 6.2f, 0.74f);
                    return true;

                case MagicArtEffectPattern.CloneEteReversaoQuantica:
                    AddHelix(cGround, 1.55f * _scale, 0.25f, 2.4f, 3.0f, 0f, -420f, 0.13f, false, c1, 0f, 0.84f);
                    AddAaaAccent(VfxMeshKind.DomeHemi, VfxShaderKind.EnergyFresnel, VfxTextureKind.CausticsFine,
                        c2, cGround, cGround + Vector3.up * 0.2f, Quaternion.identity, new Vector3(0f, -240f, 0f),
                        Vector3.one * 1.85f, Vector3.one * (1.25f * _scale), Vector3.one * 1.95f, 0.08f, 0.80f, 3.4f);
                    AddBurst(_caster, c2, 34, 0.19f, 4.2f, 0.80f);
                    return true;

                case MagicArtEffectPattern.CloneEteJuizoEternidade:
                    AddAaaAccent(VfxMeshKind.DomeHemi, VfxShaderKind.EnergyFresnel, VfxTextureKind.AnuCircle,
                        c1, cGround, cGround, Quaternion.identity, new Vector3(0f, -320f, 0f),
                        Vector3.one * 0.35f, Vector3.one * (3.3f * _scale), Vector3.one * (4.1f * _scale), 0f, 0.98f, 4.5f);
                    AddAaaAccent(VfxMeshKind.ShockwaveTorus, VfxShaderKind.ShockwaveRing, VfxTextureKind.ShockwaveRing,
                        c2, cGround + Vector3.up * 0.35f, cGround + Vector3.up * 0.4f, Quaternion.identity, new Vector3(0f, 380f, 0f),
                        Vector3.one * 0.4f, Vector3.one * (3.5f * _scale), Vector3.one * (4.3f * _scale), 0.12f, 0.90f, 4.4f);
                    AddBurst(_caster, c2, 58, 0.25f, 8.4f, 0.96f);
                    return true;

                default:
                    return false;
            }
        }
    }
}
