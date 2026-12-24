using PlanetDiscover.Core.Combat;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Coreografias 3D Exclusivas AAA para as 143 Skills Desmembradas, Núcleo Primordial,
    /// Heróis Lendários Desmembrados, Graduação &amp; Espécies (ZERO fallback, ZERO duplicatas, ZERO tornadinho!).
    /// Usa os Meshes Blender AAA em Pool + Shaders HLSL HDR + Texturas Flow + Biblioteca de 12 Arquétipos AAA.
    /// </summary>
    public sealed partial class MagicArtEffectRunner
    {
        private bool _antiTornadoSanitized;
        private SkillVfxArchetype _resolvedArchetype = SkillVfxArchetype.CrescentSlashArc;

        private void Start()
        {
            if (!_antiTornadoSanitized)
                SanitizeAntiTornadoAndScaleLimits();
        }

        private void LateUpdate()
        {
            if (!_antiTornadoSanitized)
                SanitizeAntiTornadoAndScaleLimits();
        }

        private void AddAaaAccent(
            VfxMeshKind mesh, VfxShaderKind shader, VfxTextureKind tex,
            Color col, Vector3 p0, Vector3 p1, Quaternion rot, Vector3 spin,
            Vector3 s0, Vector3 sMid, Vector3 s1, float delay, float dur, float power = 2.6f, float arc = 0f)
        {
            // Trava absoluta anti-cone/anti-tornadinho
            if (mesh == VfxMeshKind.VortexFunnel)
            {
                mesh = VfxMeshKind.RibbonSpiral;
                s0 = ClampSpiralScale(s0);
                sMid = ClampSpiralScale(sMid);
                s1 = ClampSpiralScale(s1);
            }

            float cappedPower = Mathf.Min(power, SkillVfxArchetypeCatalog.MaxControlledEmissionPower);
            Color safeCol = new Color(col.r, col.g, col.b, Mathf.Min(col.a <= 0f ? 0.68f : col.a, SkillVfxArchetypeCatalog.MaxSkillMeshAlpha));
            Color core = new Color(
                Mathf.Min(2.4f, safeCol.r * 1.65f + 0.45f),
                Mathf.Min(2.4f, safeCol.g * 1.65f + 0.45f),
                Mathf.Min(2.4f, safeCol.b * 1.65f + 0.45f),
                1f);
            VfxTextureKind noiseTex = tex == VfxTextureKind.SmokeDissolve || tex == VfxTextureKind.FluidWisps
                ? VfxTextureKind.FluidWisps
                : (tex == VfxTextureKind.CausticsFine ? VfxTextureKind.CausticsFine : VfxTextureKind.VoronoiEnergy);

            int before = _pooledMeshes.Count;
            AddPooledMeshFx(mesh, shader, tex, noiseTex, safeCol, core, cappedPower,
                p0, p1, arc, rot, spin, s0, sMid, s1, delay, dur, animateDissolve: true, shaderSpinSpeed: 0.75f);

            if (_pooledMeshes.Count > before && shader == VfxShaderKind.EnergyFresnel)
            {
                var pm = _pooledMeshes[before];
                if (pm.FresnelPower <= 0f) pm.FresnelPower = 3.0f;
                _pooledMeshes[before] = pm;
            }
        }

        private static Vector3 ClampSpiralScale(Vector3 s)
        {
            return new Vector3(
                Mathf.Clamp(s.x, 0.15f, 1.35f),
                Mathf.Clamp(s.y, 0.12f, 0.72f),
                Mathf.Clamp(s.z, 0.15f, 1.35f));
        }

        private void AddTranslucentRibbonCoil(Vector3 groundPos, Color col, float radiusScale, float heightScale, float spinY, float delay, float dur)
        {
            float r = Mathf.Clamp(radiusScale, 0.35f, 1.28f);
            float h = Mathf.Clamp(heightScale, 0.22f, 0.68f);
            Color soft = new Color(col.r, col.g, col.b, Mathf.Min(col.a, 0.48f));
            int before = _pooledMeshes.Count;
            AddAaaAccent(VfxMeshKind.RibbonSpiral, VfxShaderKind.EnergyFresnel, VfxTextureKind.FluidWisps,
                soft, groundPos + Vector3.up * 0.06f, groundPos + Vector3.up * 0.24f, Quaternion.identity,
                new Vector3(0f, spinY, 0f),
                new Vector3(r * 0.55f, h * 0.45f, r * 0.55f),
                new Vector3(r, h, r),
                new Vector3(r * 1.12f, h * 1.05f, r * 1.12f),
                delay, dur, 2.2f);
            if (_pooledMeshes.Count > before)
                TryBindEnergyRibbonMaterial(_pooledMeshes[before].Node);
        }

        private static void TryBindEnergyRibbonMaterial(VfxObjectPoolAndLibrary.PooledVfxNode node)
        {
            if (node == null || node.Mr == null) return;
            var ribbonMat = SkillWorldVfx.EnergyRibbonMaterial();
            if (ribbonMat != null && ribbonMat.shader != null &&
                ribbonMat.shader.name == SkillWorldVfx.EnergyRibbonShaderName)
            {
                node.Mr.sharedMaterial = ribbonMat;
            }
        }

        private bool TryBuildExpandedSkillPattern(SkillChoreographySpec spec, Vector3 cGround, Vector3 tGround, Quaternion lookRot, Color c1, Color c2)
        {
            if (spec != null && !string.IsNullOrEmpty(spec.SkillId))
                _resolvedArchetype = SkillVfxArchetypeCatalog.ResolveForSkill(spec.SkillId);

            bool handled = TryBuildExpandedSkillPatternCore(spec, cGround, tGround, lookRot, c1, c2);
            if (handled)
                SanitizeAntiTornadoAndScaleLimits(spec != null ? spec.SkillId : null);
            return handled;
        }

        private bool TryBuildExpandedSkillPatternCore(SkillChoreographySpec spec, Vector3 cGround, Vector3 tGround, Quaternion lookRot, Color c1, Color c2)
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
                            new Vector3(0f, 0f, 720f), Vector3.one * 0.28f, Vector3.one * (0.42f * _scale), Vector3.zero, i * 0.05f, 0.34f, 2.6f, 0.9f + i * 0.2f);
                    }
                    AddRing(_target, lookRot * Quaternion.Euler(90f, 0f, 0f), 16, 0.10f, 1.05f * _scale, 0f, 0f, 0.10f, 260f, c1, 0.24f, 0.36f);
                    AddBurst(_target, c2, 22, 0.14f, 4.4f, 0.45f);
                    return true;

                case MagicArtEffectPattern.FieldSutureSpray:
                    AddBeam(_caster, _target, 12, 0.35f, 0.04f, 0.16f, 0.04f, true, c2, 0f, 0.44f);
                    AddTranslucentRibbonCoil(tGround, c2, 0.92f * _scale, 0.50f, 240f, 0.16f, 0.72f);
                    AddBurst(_target, c1, 24, 0.18f, 2.2f, 0.72f);
                    return true;

                case MagicArtEffectPattern.TitaniumPlateAdapt:
                    for (int i = 0; i < 6; i++)
                    {
                        float a = i * 60f * Mathf.Deg2Rad;
                        Vector3 pOut = _caster + new Vector3(Mathf.Cos(a), 0.15f, Mathf.Sin(a)) * (1.35f * _scale);
                        Vector3 pIn = _caster + new Vector3(Mathf.Cos(a), 0.05f, Mathf.Sin(a)) * (0.58f * _scale);
                        Vector3 plateOutDir = pOut - _caster;
                        Quaternion plateRot = plateOutDir.sqrMagnitude > 0.001f ? Quaternion.LookRotation(plateOutDir.normalized, Vector3.up) : Quaternion.identity;
                        AddAaaAccent(VfxMeshKind.HexBarrierPanel, VfxShaderKind.EnergyFresnel, VfxTextureKind.HexShieldMask,
                            i % 2 == 0 ? c1 : c2, pOut, pIn, plateRot, new Vector3(0f, 25f, 0f),
                            new Vector3(0.32f, 0.42f, 0.50f), new Vector3(0.38f, 0.50f, 0.60f), Vector3.zero, i * 0.04f, 0.68f, 2.5f);
                    }
                    AddAaaAccent(VfxMeshKind.ChronoRings, VfxShaderKind.EnergyFresnel, VfxTextureKind.AnuCircle,
                        c2, cGround + Vector3.up * 0.55f, cGround + Vector3.up * 0.55f, Quaternion.identity, new Vector3(0f, 120f, 0f),
                        Vector3.one * 0.5f, Vector3.one * (1.15f * _scale), Vector3.one * 1.25f, 0.18f, 0.75f, 2.4f);
                    return true;

                case MagicArtEffectPattern.ZeroPointLastStand:
                    AddAaaAccent(VfxMeshKind.GroundDisc, VfxShaderKind.GroundRuneDecal, VfxTextureKind.GroundCrack,
                        c1, cGround + Vector3.up * 0.04f, cGround + Vector3.up * 0.04f, Quaternion.identity, Vector3.zero,
                        Vector3.one * 0.45f, Vector3.one * (2.2f * _scale), Vector3.one * (2.5f * _scale), 0f, 0.85f, 2.8f);
                    AddAaaAccent(VfxMeshKind.ShockwaveTorus, VfxShaderKind.ShockwaveRing, VfxTextureKind.ShockwaveRing,
                        c2, cGround + Vector3.up * 0.18f, cGround + Vector3.up * 0.24f, Quaternion.identity, new Vector3(0f, -240f, 0f),
                        Vector3.one * 0.3f, Vector3.one * (2.1f * _scale), Vector3.one * (2.6f * _scale), 0.10f, 0.65f, 2.8f);
                    AddTranslucentRibbonCoil(cGround, c2, 1.15f * _scale, 0.62f, 280f, 0.04f, 0.80f);
                    AddBurst(_caster, c1, 36, 0.20f, 5.4f, 0.80f);
                    return true;

                // ==================== 2. BIO-ALQUIMISTA (6) ====================
                case MagicArtEffectPattern.NanosoroEmeraldSplash:
                    AddAaaAccent(VfxMeshKind.AlchemicalVial, VfxShaderKind.EnergyFresnel, VfxTextureKind.CausticsFine,
                        c1, _caster, _target, lookRot, new Vector3(520f, 200f, 340f),
                        Vector3.one * 0.36f, Vector3.one * 0.48f, Vector3.zero, 0f, 0.38f, 2.6f, 1.35f);
                    AddAaaAccent(VfxMeshKind.GroundDisc, VfxShaderKind.GroundRuneDecal, VfxTextureKind.CausticsFine,
                        c1, tGround + Vector3.up * 0.04f, tGround + Vector3.up * 0.04f, Quaternion.identity, new Vector3(0f, 140f, 0f),
                        Vector3.one * 0.28f, Vector3.one * (1.45f * _scale), Vector3.one * (1.70f * _scale), 0.34f, 0.72f, 2.3f);
                    AddAaaAccent(VfxMeshKind.ShockwaveTorus, VfxShaderKind.ShockwaveRing, VfxTextureKind.FluidWisps,
                        c2, tGround + Vector3.up * 0.18f, tGround + Vector3.up * 0.42f, Quaternion.identity, new Vector3(0f, -160f, 0f),
                        Vector3.one * 0.22f, Vector3.one * (1.15f * _scale), Vector3.one * (1.45f * _scale), 0.35f, 0.56f, 2.2f);
                    AddBurst(_target, c2, 28, 0.16f, 3.2f, 0.72f);
                    return true;

                case MagicArtEffectPattern.CorrosiveAcidAmpoule:
                    // Frasco alquímico + nuvem tóxica baixa orgânica rente ao chão (0.2..1.5 m) — ZERO cone!
                    AddAaaAccent(VfxMeshKind.AlchemicalVial, VfxShaderKind.EnergyFresnel, VfxTextureKind.SmokeDissolve,
                        c1, _caster, _target, lookRot, new Vector3(-480f, 320f, 260f),
                        Vector3.one * 0.38f, Vector3.one * 0.50f, Vector3.zero, 0f, 0.36f, 2.5f, 1.25f);
                    AddAaaAccent(VfxMeshKind.GroundDisc, VfxShaderKind.GroundRuneDecal, VfxTextureKind.SmokeDissolve,
                        new Color(c1.r, c1.g, c1.b, 0.52f), tGround + Vector3.up * 0.04f, tGround + Vector3.up * 0.04f, Quaternion.identity, new Vector3(0f, 75f, 0f),
                        Vector3.one * 0.35f, Vector3.one * (1.70f * _scale), Vector3.one * (1.95f * _scale), 0.32f, 0.88f, 2.2f);
                    AddAaaAccent(VfxMeshKind.ShockwaveTorus, VfxShaderKind.ShockwaveRing, VfxTextureKind.FluidWisps,
                        new Color(c2.r, c2.g, c2.b, 0.42f), tGround + Vector3.up * 0.18f, tGround + Vector3.up * 0.52f, Quaternion.identity, new Vector3(0f, -120f, 0f),
                        new Vector3(0.35f, 0.25f, 0.35f), new Vector3(1.20f, 0.45f, 1.20f) * _scale, new Vector3(1.50f, 0.55f, 1.50f), 0.35f, 0.72f, 2.0f);
                    AddBurst(tGround + Vector3.up * 0.45f, c1, 26, 0.18f, 2.4f, 0.78f);
                    return true;

                case MagicArtEffectPattern.AntitoxinCrystalMist:
                    AddTranslucentRibbonCoil(tGround, c2, 0.96f * _scale, 0.54f, 240f, 0f, 0.80f);
                    AddRing(tGround, Quaternion.identity, 28, 1.25f * _scale, 0.22f, 1.3f, 0.12f, 0.10f, -220f, c1, 0.06f, 0.76f);
                    AddBurst(_target, c1, 22, 0.15f, 2.4f, 0.74f);
                    return true;

                case MagicArtEffectPattern.EterCellBlueInjection:
                    AddAaaAccent(VfxMeshKind.AlchemicalVial, VfxShaderKind.EnergyFresnel, VfxTextureKind.VoronoiEnergy,
                        c1, _caster, _target + Vector3.up * 0.4f, lookRot, new Vector3(420f, 420f, 0f),
                        new Vector3(0.30f, 0.48f, 0.30f), new Vector3(0.38f, 0.58f, 0.38f), Vector3.zero, 0f, 0.36f, 2.6f, 1.0f);
                    AddAaaAccent(VfxMeshKind.ChronoRings, VfxShaderKind.EnergyFresnel, VfxTextureKind.QuantumClock,
                        c1, tGround + Vector3.up * 0.22f, tGround + Vector3.up * 0.85f, Quaternion.identity, new Vector3(0f, 280f, 0f),
                        Vector3.one * 0.35f, Vector3.one * (0.95f * _scale), Vector3.one * 0.35f, 0.32f, 0.76f, 2.4f);
                    AddTranslucentRibbonCoil(tGround, c2, 0.78f * _scale, 0.48f, -220f, 0.34f, 0.76f);
                    return true;

                case MagicArtEffectPattern.QuantumDefibPulse:
                    for (int i = 0; i < 4; i++)
                        AddBeam(_target + Vector3.up * 1.7f + _rightFlat * ((i - 1.5f) * 0.35f), tGround, 10, 0f, 0.20f, 0.12f, 0.03f, false, i % 2 == 0 ? c1 : c2, i * 0.09f, 0.42f);
                    AddAaaAccent(VfxMeshKind.ShockwaveTorus, VfxShaderKind.ShockwaveRing, VfxTextureKind.LightningArc,
                        c2, tGround + Vector3.up * 0.25f, tGround + Vector3.up * 1.45f, Quaternion.identity, new Vector3(0f, 300f, 0f),
                        Vector3.one * 0.35f, Vector3.one * (1.35f * _scale), Vector3.one * (1.65f * _scale), 0.14f, 0.66f, 2.8f);
                    AddBurst(_target, c1, 28, 0.15f, 4.0f, 0.64f);
                    return true;

                case MagicArtEffectPattern.ConvergencePanaceaDome:
                    AddAaaAccent(VfxMeshKind.BeamTube, VfxShaderKind.ErosionSlash, VfxTextureKind.CausticsFine,
                        new Color(c1.r, c1.g, c1.b, 0.58f), cGround + Vector3.up * 3.3f, cGround + Vector3.up * 3.3f,
                        Quaternion.LookRotation(Vector3.down, Vector3.forward), new Vector3(0f, 0f, 160f),
                        new Vector3(0.45f, 0.45f, 3.3f), new Vector3(0.75f, 0.75f, 3.3f), new Vector3(0.18f, 0.18f, 3.3f), 0f, 0.85f, 2.6f);
                    AddAaaAccent(VfxMeshKind.GroundDisc, VfxShaderKind.GroundRuneDecal, VfxTextureKind.AnuCircle,
                        c2, cGround + Vector3.up * 0.04f, cGround + Vector3.up * 0.04f, Quaternion.identity, new Vector3(0f, -110f, 0f),
                        Vector3.one * 0.6f, Vector3.one * (2.3f * _scale), Vector3.one * (2.6f * _scale), 0.06f, 0.95f, 2.4f);
                    AddTranslucentRibbonCoil(cGround, c2, 1.15f * _scale, 0.58f, 180f, 0.10f, 0.90f);
                    AddBurst(_caster, c1, 32, 0.18f, 3.6f, 0.90f);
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
                        AddAaaAccent(VfxMeshKind.HexBarrierPanel, VfxShaderKind.ErosionSlash, VfxTextureKind.ShatterRing,
                            i % 2 == 0 ? c2 : c1, _target, end, Quaternion.Euler(25f, i * 45f, 0f), new Vector3(480f, 360f, 540f),
                            new Vector3(0.20f, 0.16f, 0.38f), new Vector3(0.28f, 0.22f, 0.52f), Vector3.zero, 0.10f, 0.62f, 2.7f, 0.35f);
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
                        AddAaaAccent(VfxMeshKind.RuneCastCircle3D, VfxShaderKind.ErosionSlash, VfxTextureKind.AnuCircle,
                            i % 2 == 0 ? c1 : c2, _target, _caster, Quaternion.identity, new Vector3(360f, 540f, 180f),
                            new Vector3(0.11f, 0.35f, 0.11f), new Vector3(0.15f, 0.45f, 0.15f), Vector3.zero, 0.18f + i * 0.06f, 0.48f, 2.7f, 0.45f + i * 0.14f);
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
                    // Feixe solar estreito focalizado (<= 3.1m) + Lótus dourado esculpido 3D + Selo celeste azul-ciano + cruz radiante no chão
                    AddAaaAccent(VfxMeshKind.BeamTube, VfxShaderKind.ErosionSlash, VfxTextureKind.CausticsFine,
                        c1, tGround + Vector3.up * 3.1f, tGround + Vector3.up * 3.1f, Quaternion.LookRotation(Vector3.down, Vector3.forward), new Vector3(0f, 0f, 110f),
                        new Vector3(0.24f, 0.24f, 3.1f), new Vector3(0.46f, 0.46f, 3.1f), new Vector3(0.10f, 0.10f, 3.1f), 0f, 0.86f, 2.7f);
                    AddAaaAccent(VfxMeshKind.PetalLotusBloom, VfxShaderKind.EnergyFresnel, VfxTextureKind.ImpactStar,
                        c1, tGround + Vector3.up * 0.06f, tGround + Vector3.up * 0.22f, Quaternion.identity, new Vector3(0f, 48f, 0f),
                        Vector3.one * 0.36f, Vector3.one * (1.12f * _scale), Vector3.one * (1.28f * _scale), 0.04f, 0.92f, 2.6f);
                    AddAaaAccent(VfxMeshKind.RuneCastCircle3D, VfxShaderKind.GroundRuneDecal, VfxTextureKind.AnuCircle,
                        c2, tGround + Vector3.up * 0.05f, tGround + Vector3.up * 0.05f, Quaternion.identity, new Vector3(0f, -72f, 0f),
                        Vector3.one * 0.35f, Vector3.one * (1.68f * _scale), Vector3.one * (1.92f * _scale), 0.02f, 0.96f, 2.5f);
                    for (int arm = 0; arm < 4; arm++)
                    {
                        float a = arm * 90f * Mathf.Deg2Rad;
                        Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                        AddBeam(tGround + Vector3.up * 0.12f, tGround + dir * (1.55f * _scale) + Vector3.up * 0.12f,
                            6, 0f, 0f, 0.12f, 0.03f, true, arm % 2 == 0 ? c1 : c2, 0.06f + arm * 0.03f, 0.72f);
                    }
                    AddBurst(_target + Vector3.up * 0.35f, c1, 22, 0.15f, 2.4f, 0.85f);
                    return true;

                case MagicArtEffectPattern.SolarGoldPhysicalAegis:
                    AddAaaAccent(VfxMeshKind.DomeHemi, VfxShaderKind.EnergyFresnel, VfxTextureKind.AnuCircle,
                        c1, tGround, tGround, Quaternion.identity, new Vector3(0f, 120f, 0f),
                        Vector3.one * 0.35f, Vector3.one * (1.45f * _scale), Vector3.one * 1.6f, 0f, 0.92f, 2.6f);
                    AddRing(tGround, Quaternion.Euler(45f, 0f, 0f), 32, 0.4f, 1.4f * _scale, 0.9f, 0.9f, 0.11f, 200f, c2, 0.10f, 0.82f);
                    return true;

                case MagicArtEffectPattern.SilverVioletArcaneShell:
                    AddAaaAccent(VfxMeshKind.DomeHemi, VfxShaderKind.EnergyFresnel, VfxTextureKind.VoronoiEnergy,
                        c2, tGround, tGround, Quaternion.identity, new Vector3(0f, -150f, 0f),
                        Vector3.one * 0.35f, Vector3.one * (1.48f * _scale), Vector3.one * 1.62f, 0f, 0.94f, 2.6f);
                    AddAaaAccent(VfxMeshKind.ChronoRings, VfxShaderKind.EnergyFresnel, VfxTextureKind.AnuCircle,
                        c1, tGround + Vector3.up * 0.95f, tGround + Vector3.up * 0.95f, Quaternion.Euler(35f, 0f, 35f),
                        new Vector3(0f, 220f, 0f), Vector3.one * 0.5f, Vector3.one * (1.35f * _scale), Vector3.one * 1.45f, 0.08f, 0.86f, 2.5f);
                    return true;

                case MagicArtEffectPattern.PureLightPurifyWave:
                    AddAaaAccent(VfxMeshKind.ShockwaveTorus, VfxShaderKind.ShockwaveRing, VfxTextureKind.ShockwaveRing,
                        c1, tGround + Vector3.up * 0.15f, tGround + Vector3.up * 1.65f, Quaternion.identity, new Vector3(0f, 240f, 0f),
                        Vector3.one * 0.3f, Vector3.one * (1.65f * _scale), Vector3.one * (2.05f * _scale), 0f, 0.78f, 2.7f);
                    AddBurst(_target, c2, 28, 0.16f, 3.2f, 0.78f);
                    return true;

                case MagicArtEffectPattern.CelestialAuroraResurrect:
                    // Lança solar estreita e focalizada + asas de luz (ZERO cone!)
                    AddAaaAccent(VfxMeshKind.BeamTube, VfxShaderKind.ErosionSlash, VfxTextureKind.CausticsFine,
                        c2, tGround + Vector3.up * 3.4f, tGround + Vector3.up * 3.4f, Quaternion.LookRotation(Vector3.down, Vector3.forward), new Vector3(0f, 0f, 180f),
                        new Vector3(0.32f, 0.32f, 3.4f), new Vector3(0.54f, 0.54f, 3.4f), new Vector3(0.14f, 0.14f, 3.4f), 0f, 0.98f, 2.8f);
                    AddAaaAccent(VfxMeshKind.GroundDisc, VfxShaderKind.GroundRuneDecal, VfxTextureKind.AnuCircle,
                        c1, tGround + Vector3.up * 0.05f, tGround + Vector3.up * 0.05f, Quaternion.identity, new Vector3(0f, 140f, 0f),
                        Vector3.one * 0.4f, Vector3.one * (1.95f * _scale), Vector3.one * 2.2f, 0.04f, 1.0f, 2.6f);
                    for (int side = -1; side <= 1; side += 2)
                        for (int f = 0; f < 4; f++)
                            AddBeam(_target + _rightFlat * (side * 0.2f) + Vector3.up * (0.25f + f * 0.18f),
                                _target + _rightFlat * (side * (1.35f + f * 0.32f) * _scale) + Vector3.up * (0.95f + f * 0.34f),
                                8, 0.35f, 0.02f, 0.17f, 0.03f, true, f % 2 == 0 ? c1 : c2, 0.10f + f * 0.06f, 0.95f);
                    AddBurst(_target, c1, 32, 0.18f, 3.4f, 1.0f);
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
                        AddAaaAccent(VfxMeshKind.RefractivePrismMonolith, VfxShaderKind.EnergyFresnel, VfxTextureKind.CausticsFine,
                            i % 2 == 0 ? c1 : c2, p0, p0 + Vector3.up * (1.25f + (i % 2) * 0.45f), Quaternion.Euler(15f, i * 60f, 0f),
                            new Vector3(120f, 240f, 180f), Vector3.one * 0.15f, Vector3.one * 0.22f, Vector3.zero, i * 0.05f, 0.85f, 2.5f);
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
                    // Anéis gravitacionais finos colapsando para um ponto + estilhaços violetas (ZERO cone!)
                    AddAaaAccent(VfxMeshKind.ChronoRings, VfxShaderKind.EnergyFresnel, VfxTextureKind.VoronoiEnergy,
                        c1, _target + Vector3.up * 0.35f, _target + Vector3.up * 0.35f, Quaternion.Euler(22f, 0f, -14f), new Vector3(0f, -380f, 0f),
                        Vector3.one * (1.55f * _scale), Vector3.one * 0.42f, Vector3.one * 0.18f, 0f, 0.84f, 2.7f);
                    for (int i = 0; i < 4; i++)
                    {
                        float a = i * 90f * Mathf.Deg2Rad;
                        Vector3 pOut = _target + new Vector3(Mathf.Cos(a) * 1.4f * _scale, 0.45f, Mathf.Sin(a) * 1.4f * _scale);
                        AddAaaAccent(VfxMeshKind.ShardSpike, VfxShaderKind.ErosionSlash, VfxTextureKind.PierceStreak,
                            i % 2 == 0 ? c1 : c2, pOut, _target + Vector3.up * 0.35f, Quaternion.LookRotation(_target - pOut) * Quaternion.Euler(90f, 0f, 0f),
                            new Vector3(0f, 0f, 420f), Vector3.one * 0.25f, Vector3.one * 0.45f, Vector3.zero, i * 0.05f, 0.56f, 2.6f);
                    }
                    AddRing(tGround, Quaternion.identity, 36, 2.2f * _scale, 0.2f, 0.16f, 0.32f, 0.14f, -340f, c1, 0f, 0.72f);
                    return true;

                // ==================== 10. TERRAFORMADOR (6) ====================
                case MagicArtEffectPattern.TectonicAmberStonePillars:
                    for (int i = 0; i < 5; i++)
                    {
                        float a = i * 72f * Mathf.Deg2Rad;
                        Vector3 p = tGround + new Vector3(Mathf.Cos(a) * 0.95f * _scale, 0f, Mathf.Sin(a) * 0.95f * _scale);
                        AddAaaAccent(VfxMeshKind.ShardSpike, VfxShaderKind.EnergyFresnel, VfxTextureKind.GroundCrack,
                            i % 2 == 0 ? c1 : c2, p - Vector3.up * 0.45f, p + Vector3.up * 0.75f, Quaternion.Euler(0f, i * 72f, 0f), Vector3.zero,
                            Vector3.one * 0.35f, new Vector3(0.55f, 1.35f, 0.55f) * _scale, Vector3.one * 0.15f, i * 0.05f, 0.74f, 2.6f);
                    }
                    AddAaaAccent(VfxMeshKind.GroundDisc, VfxShaderKind.GroundRuneDecal, VfxTextureKind.GroundCrack,
                        c2, tGround + Vector3.up * 0.04f, tGround + Vector3.up * 0.04f, Quaternion.identity, Vector3.zero,
                        Vector3.one * 0.4f, Vector3.one * (2.0f * _scale), Vector3.one * 2.2f, 0.04f, 0.82f, 2.5f);
                    return true;

                case MagicArtEffectPattern.CrystalTurquoiseTidalWave:
                    AddAaaAccent(VfxMeshKind.SlashArc, VfxShaderKind.EnergyFresnel, VfxTextureKind.CausticsFine,
                        c1, cGround + Vector3.up * 0.55f, tGround + _dirFlat * 0.9f + Vector3.up * 0.55f, lookRot, Vector3.zero,
                        new Vector3(1.1f, 0.8f, 0.8f) * _scale, new Vector3(2.2f, 1.45f, 1.4f) * _scale, new Vector3(2.6f, 0.4f, 1.8f) * _scale, 0f, 0.68f, 2.6f);
                    AddRing(tGround, Quaternion.identity, 32, 0.25f, 2.2f * _scale, 0.1f, 0.35f, 0.16f, 180f, c2, 0.20f, 0.62f);
                    AddBurst(_target, c2, 34, 0.20f, 4.6f, 0.68f);
                    return true;

                case MagicArtEffectPattern.EmeraldVioletSporeCloud:
                    // Nuvem baixa orgânica de esporos rente ao chão (0.2..1.6 m) + anel de corrosão sutil!
                    AddAaaAccent(VfxMeshKind.GroundDisc, VfxShaderKind.GroundRuneDecal, VfxTextureKind.SmokeDissolve,
                        new Color(c1.r, c1.g, c1.b, 0.50f), tGround + Vector3.up * 0.04f, tGround + Vector3.up * 0.04f, Quaternion.identity, new Vector3(0f, 65f, 0f),
                        Vector3.one * 0.4f, Vector3.one * (1.85f * _scale), Vector3.one * 2.15f, 0f, 0.92f, 2.2f);
                    AddAaaAccent(VfxMeshKind.ShockwaveTorus, VfxShaderKind.ShockwaveRing, VfxTextureKind.FluidWisps,
                        new Color(c2.r, c2.g, c2.b, 0.42f), tGround + Vector3.up * 0.22f, tGround + Vector3.up * 0.62f, Quaternion.identity, new Vector3(0f, -110f, 0f),
                        new Vector3(0.4f, 0.24f, 0.4f), new Vector3(1.35f, 0.45f, 1.35f) * _scale, new Vector3(1.65f, 0.55f, 1.65f), 0.08f, 0.84f, 2.1f);
                    AddBurst(tGround + Vector3.up * 0.55f, c2, 32, 0.18f, 2.2f, 0.90f);
                    return true;

                case MagicArtEffectPattern.GoldenSolarWindFlare:
                    // Arco cortante solar direcional + anel de choque térmico (ZERO cone invertido!)
                    AddAaaAccent(VfxMeshKind.SlashArc, VfxShaderKind.ErosionSlash, VfxTextureKind.FluidWisps,
                        c1, _caster + _dirFlat * 0.4f, _target + _dirFlat * 0.9f, lookRot * Quaternion.Euler(12f, 0f, 10f), new Vector3(0f, 240f, 0f),
                        Vector3.one * 0.65f, Vector3.one * (1.65f * _scale), Vector3.one * 1.95f, 0f, 0.52f, 2.7f);
                    AddAaaAccent(VfxMeshKind.ShockwaveTorus, VfxShaderKind.ShockwaveRing, VfxTextureKind.ShockwaveRing,
                        c2, _target, _target + _dirFlat * 0.5f, lookRot * Quaternion.Euler(90f, 0f, 0f), new Vector3(0f, 0f, 240f),
                        Vector3.one * 0.28f, Vector3.one * (1.25f * _scale), Vector3.one * 1.65f, 0.08f, 0.48f, 2.6f);
                    AddBurst(_target, c2, 28, 0.18f, 5.2f, 0.60f);
                    return true;

                case MagicArtEffectPattern.GlacialCryoBloomSpikes:
                    for (int i = 0; i < 7; i++)
                    {
                        float a = i * (360f / 7f) * Mathf.Deg2Rad;
                        Vector3 p = tGround + new Vector3(Mathf.Cos(a) * 1.05f * _scale, 0f, Mathf.Sin(a) * 1.05f * _scale);
                        AddAaaAccent(VfxMeshKind.ShardSpike, VfxShaderKind.EnergyFresnel, VfxTextureKind.CausticsFine,
                            i % 2 == 0 ? c1 : c2, p - Vector3.up * 0.3f, p + Vector3.up * 0.65f, Quaternion.Euler(-22f, i * 51f, 0f), Vector3.zero,
                            Vector3.one * 0.25f, new Vector3(0.45f, 1.25f, 0.45f) * _scale, Vector3.one * 0.12f, i * 0.04f, 0.80f, 2.6f);
                    }
                    AddRing(tGround, Quaternion.identity, 6, 0.25f, 1.95f * _scale, 0.06f, 0.06f, 0.14f, 90f, c2, 0.10f, 0.78f);
                    return true;

                case MagicArtEffectPattern.PlanetaryTriBiomePulse:
                    // 3 ondas sucessivas: Raízes Esmeralda -> Magma Solar -> Cristal Ciano
                    AddAaaAccent(VfxMeshKind.ShockwaveTorus, VfxShaderKind.ShockwaveRing, VfxTextureKind.AnuCircle,
                        c1, tGround + Vector3.up * 0.15f, tGround + Vector3.up * 0.25f, Quaternion.identity, new Vector3(0f, 180f, 0f),
                        Vector3.one * 0.4f, Vector3.one * (2.2f * _scale), Vector3.one * (2.8f * _scale), 0f, 0.65f, 2.7f);
                    AddAaaAccent(VfxMeshKind.ShockwaveTorus, VfxShaderKind.ShockwaveRing, VfxTextureKind.GroundCrack,
                        c2, tGround + Vector3.up * 0.22f, tGround + Vector3.up * 0.35f, Quaternion.identity, new Vector3(0f, -210f, 0f),
                        Vector3.one * 0.4f, Vector3.one * (2.4f * _scale), Vector3.one * (3.0f * _scale), 0.18f, 0.65f, 2.8f);
                    AddAaaAccent(VfxMeshKind.GroundDisc, VfxShaderKind.GroundRuneDecal, VfxTextureKind.CausticsFine,
                        Color.cyan, tGround + Vector3.up * 0.05f, tGround + Vector3.up * 0.05f, Quaternion.identity, new Vector3(0f, 150f, 0f),
                        Vector3.one * 0.5f, Vector3.one * (2.3f * _scale), Vector3.one * (2.7f * _scale), 0.30f, 0.72f, 2.6f);
                    AddBurst(_target, c2, 42, 0.20f, 6.2f, 0.85f);
                    return true;

                // ==================== 11. LANÇADOR ORBITAL (6) ====================
                case MagicArtEffectPattern.PiercingLanceTwinBeam:
                    Vector3 endPos = _target + _dirFlat * (2.2f * _scale);
                    AddBeam(_caster, endPos, 8, 0f, 0f, 0.24f * _scale, 0.03f, true, c1, 0f, 0.38f);
                    AddAaaAccent(VfxMeshKind.ShardSpike, VfxShaderKind.ErosionSlash, VfxTextureKind.PierceStreak,
                        c2, _caster, endPos, lookRot * Quaternion.Euler(90f, 0f, 0f), new Vector3(0f, 0f, 540f),
                        Vector3.one * 0.35f, new Vector3(0.45f, 1.4f, 0.45f) * _scale, Vector3.zero, 0.02f, 0.36f, 2.7f);
                    return true;

                case MagicArtEffectPattern.TacticalThrusterLowJump:
                    // Disparo propulsor focalizado + anel de impacto sísmico (ZERO funil!)
                    AddAaaAccent(VfxMeshKind.BeamTube, VfxShaderKind.ErosionSlash, VfxTextureKind.PierceStreak,
                        c1, tGround + Vector3.up * 3.1f, tGround + Vector3.up * 3.1f, Quaternion.LookRotation(Vector3.down, Vector3.forward), new Vector3(0f, 0f, 360f),
                        new Vector3(0.28f, 0.28f, 3.1f), new Vector3(0.46f, 0.46f, 3.1f), new Vector3(0.10f, 0.10f, 3.1f), 0f, 0.42f, 2.7f);
                    AddRing(tGround, Quaternion.identity, 24, 0.2f, 1.75f * _scale, 0.08f, 0.08f, 0.14f, 240f, c2, 0.24f, 0.46f);
                    return true;

                case MagicArtEffectPattern.AntiAirSkyPierceLance:
                    AddBeam(tGround, tGround + Vector3.up * 3.4f, 10, 0f, 0.08f, 0.26f * _scale, 0.04f, true, c1, 0f, 0.46f);
                    AddAaaAccent(VfxMeshKind.ShockwaveTorus, VfxShaderKind.ShockwaveRing, VfxTextureKind.LightningArc,
                        c2, tGround + Vector3.up * 0.4f, tGround + Vector3.up * 2.6f, Quaternion.identity, new Vector3(0f, 360f, 0f),
                        Vector3.one * 0.3f, Vector3.one * (1.35f * _scale), Vector3.one * 1.6f, 0.08f, 0.52f, 2.7f);
                    return true;

                case MagicArtEffectPattern.SupersonicMachSweep360:
                    AddAaaAccent(VfxMeshKind.SlashArc, VfxShaderKind.ErosionSlash, VfxTextureKind.SlashBrush,
                        c1, _caster, _caster, Quaternion.identity, new Vector3(0f, 720f, 0f),
                        Vector3.one * 0.6f, Vector3.one * (2.1f * _scale), Vector3.one * (2.5f * _scale), 0f, 0.48f, 2.8f);
                    AddAaaAccent(VfxMeshKind.ShockwaveTorus, VfxShaderKind.ShockwaveRing, VfxTextureKind.ShockwaveRing,
                        c2, cGround + Vector3.up * 0.7f, cGround + Vector3.up * 0.7f, Quaternion.identity, new Vector3(0f, -480f, 0f),
                        Vector3.one * 0.4f, Vector3.one * (2.1f * _scale), Vector3.one * (2.6f * _scale), 0.06f, 0.50f, 2.7f);
                    return true;

                case MagicArtEffectPattern.OrbitalDropMachCone:
                    // Mira tática fina no solo + disparo orbital focalizado estreito + anel Mach (ZERO cone!)
                    AddAaaAccent(VfxMeshKind.GroundDisc, VfxShaderKind.GroundRuneDecal, VfxTextureKind.QuantumClock,
                        c1, tGround + Vector3.up * 0.04f, tGround + Vector3.up * 0.04f, Quaternion.identity, new Vector3(0f, 180f, 0f),
                        Vector3.one * 0.5f, Vector3.one * (2.1f * _scale), Vector3.one * 2.3f, 0f, 0.65f, 2.6f);
                    AddAaaAccent(VfxMeshKind.BeamTube, VfxShaderKind.ErosionSlash, VfxTextureKind.PierceStreak,
                        c2, tGround + Vector3.up * 3.45f, tGround + Vector3.up * 3.45f, Quaternion.LookRotation(Vector3.down, Vector3.forward), new Vector3(0f, 0f, 420f),
                        new Vector3(0.32f, 0.32f, 3.45f), new Vector3(0.55f, 0.55f, 3.45f), new Vector3(0.12f, 0.12f, 3.45f), 0.12f, 0.44f, 2.9f);
                    AddAaaAccent(VfxMeshKind.ShockwaveTorus, VfxShaderKind.ShockwaveRing, VfxTextureKind.ShockwaveRing,
                        c1, tGround + Vector3.up * 0.18f, tGround + Vector3.up * 0.28f, Quaternion.identity, new Vector3(0f, -260f, 0f),
                        Vector3.one * 0.35f, Vector3.one * (2.1f * _scale), Vector3.one * 2.6f, 0.24f, 0.55f, 2.8f);
                    AddBurst(_target, c1, 32, 0.18f, 5.8f, 0.62f);
                    return true;

                case MagicArtEffectPattern.CometLanceOrbitalImpact:
                    Vector3 cometSky = tGround + new Vector3(-0.9f, 3.45f, -0.9f);
                    AddBeam(cometSky, tGround, 12, 0f, 0.05f, 0.38f * _scale, 0.06f, true, c1, 0f, 0.52f);
                    AddAaaAccent(VfxMeshKind.GroundDisc, VfxShaderKind.GroundRuneDecal, VfxTextureKind.GroundCrack,
                        c2, tGround + Vector3.up * 0.04f, tGround + Vector3.up * 0.04f, Quaternion.identity, Vector3.zero,
                        Vector3.one * 0.4f, Vector3.one * (2.4f * _scale), Vector3.one * (2.8f * _scale), 0.28f, 0.78f, 2.8f);
                    AddAaaAccent(VfxMeshKind.ShockwaveTorus, VfxShaderKind.ShockwaveRing, VfxTextureKind.ShockwaveRing,
                        c1, tGround + Vector3.up * 0.15f, tGround + Vector3.up * 0.22f, Quaternion.identity, new Vector3(0f, -260f, 0f),
                        Vector3.one * 0.4f, Vector3.one * (2.4f * _scale), Vector3.one * (3.0f * _scale), 0.30f, 0.68f, 2.9f);
                    AddBurst(_target, c2, 42, 0.22f, 6.4f, 0.80f);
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
                        Vector3.one * 0.35f, Vector3.one * (1.65f * _scale), Vector3.one * 2.1f, 0f, 0.54f, 2.7f);
                    AddBurst(_target, c2, 26, 0.16f, 4.4f, 0.55f);
                    return true;

                case MagicArtEffectPattern.CrystalTuningForkAttune:
                    AddAaaAccent(VfxMeshKind.ChronoRings, VfxShaderKind.EnergyFresnel, VfxTextureKind.CausticsFine,
                        c1, _target + Vector3.up * 0.55f, _target + Vector3.up * 0.65f, Quaternion.identity, new Vector3(0f, 320f, 0f),
                        Vector3.one * 0.25f, Vector3.one * (1.15f * _scale), Vector3.one * 1.4f, 0f, 0.78f, 2.5f);
                    AddTranslucentRibbonCoil(tGround, c2, 0.78f * _scale, 0.52f, 260f, 0.06f, 0.78f);
                    return true;

                case MagicArtEffectPattern.AlphaSleepSpiralWave:
                    AddTranslucentRibbonCoil(tGround, c1, 0.95f * _scale, 0.52f, -190f, 0f, 0.88f);
                    AddRing(tGround, Quaternion.identity, 28, 1.4f * _scale, 0.3f, 1.3f, 0.2f, 0.10f, -150f, c2, 0.12f, 0.85f);
                    return true;

                case MagicArtEffectPattern.NeuralFuryRedPulse:
                    // Ondas concêntricas horizontais + íris psíquica carmesim (ZERO cone!)
                    AddAaaAccent(VfxMeshKind.ShockwaveTorus, VfxShaderKind.ShockwaveRing, VfxTextureKind.LightningArc,
                        c1, tGround + Vector3.up * 0.35f, tGround + Vector3.up * 0.65f, Quaternion.identity, new Vector3(0f, 320f, 0f),
                        Vector3.one * 0.35f, Vector3.one * (1.45f * _scale), Vector3.one * 1.85f, 0f, 0.62f, 2.7f);
                    AddAaaAccent(VfxMeshKind.ChronoRings, VfxShaderKind.ErosionSlash, VfxTextureKind.ImpactStar,
                        c2, tGround + Vector3.up * 0.85f, tGround + Vector3.up * 0.95f, Quaternion.Euler(18f, 0f, -14f), new Vector3(0f, -260f, 0f),
                        Vector3.one * 0.3f, Vector3.one * (1.15f * _scale), Vector3.one * 1.4f, 0.08f, 0.58f, 2.6f);
                    AddBurst(_target + Vector3.up * 0.5f, c2, 26, 0.16f, 4.4f, 0.62f);
                    return true;

                case MagicArtEffectPattern.CosmicBellVerdictDoom:
                    Vector3 bellTop = tGround + Vector3.up * 2.2f;
                    AddAaaAccent(VfxMeshKind.ChronoRings, VfxShaderKind.EnergyFresnel, VfxTextureKind.QuantumClock,
                        c1, bellTop, bellTop - Vector3.up * 0.35f, Quaternion.identity, new Vector3(0f, 140f, 0f),
                        Vector3.one * 0.25f, Vector3.one * (1.25f * _scale), Vector3.one * 0.4f, 0f, 0.90f, 2.7f);
                    AddAaaAccent(VfxMeshKind.GroundDisc, VfxShaderKind.GroundRuneDecal, VfxTextureKind.QuantumClock,
                        c2, tGround + Vector3.up * 0.05f, tGround + Vector3.up * 0.05f, Quaternion.identity, new Vector3(0f, -180f, 0f),
                        Vector3.one * 0.4f, Vector3.one * (2.1f * _scale), Vector3.one * 2.4f, 0.16f, 0.90f, 2.6f);
                    AddRing(tGround, Quaternion.identity, 36, 0.3f, 2.3f * _scale, 0.15f, 0.15f, 0.16f, 240f, c1, 0.24f, 0.72f);
                    return true;

                // ==================== 13. INVOCADOR CÓSMICO (8) ====================
                case MagicArtEffectPattern.SummonValkyrieCryoStorm:
                    // Runa glacial no solo + chuva de 6 lanças cristalinas direcionais (ZERO cone!)
                    AddAaaAccent(VfxMeshKind.GroundDisc, VfxShaderKind.GroundRuneDecal, VfxTextureKind.ShatterRing,
                        c1, tGround + Vector3.up * 0.05f, tGround + Vector3.up * 0.05f, Quaternion.identity, new Vector3(0f, 140f, 0f),
                        Vector3.one * 0.45f, Vector3.one * (2.1f * _scale), Vector3.one * 2.35f, 0f, 0.88f, 2.6f);
                    AddAaaAccent(VfxMeshKind.ShockwaveTorus, VfxShaderKind.ShockwaveRing, VfxTextureKind.CausticsFine,
                        c2, tGround + Vector3.up * 0.22f, tGround + Vector3.up * 0.45f, Quaternion.identity, new Vector3(0f, -240f, 0f),
                        Vector3.one * 0.35f, Vector3.one * (1.85f * _scale), Vector3.one * 2.25f, 0.08f, 0.76f, 2.6f);
                    for (int i = 0; i < 6; i++)
                    {
                        float a = i * 60f * Mathf.Deg2Rad;
                        Vector3 p = tGround + new Vector3(Mathf.Cos(a) * 1.25f * _scale, 0f, Mathf.Sin(a) * 1.25f * _scale);
                        AddAaaAccent(VfxMeshKind.ShardSpike, VfxShaderKind.EnergyFresnel, VfxTextureKind.CausticsFine,
                            c2, p + Vector3.up * 2.4f, p + Vector3.up * 0.2f, Quaternion.Euler(180f, i * 60f, 0f), Vector3.zero,
                            Vector3.one * 0.3f, new Vector3(0.42f, 1.2f, 0.42f), Vector3.one * 0.15f, 0.14f + i * 0.05f, 0.66f, 2.7f);
                    }
                    return true;

                case MagicArtEffectPattern.SummonVoltaicSkyArchitect:
                    AddAaaAccent(VfxMeshKind.GroundDisc, VfxShaderKind.GroundRuneDecal, VfxTextureKind.AnuCircle,
                        c1, tGround + Vector3.up * 3.2f, tGround + Vector3.up * 3.2f, Quaternion.identity, new Vector3(0f, 240f, 0f),
                        Vector3.one * 0.5f, Vector3.one * (2.1f * _scale), Vector3.one * 0.2f, 0f, 0.90f, 2.8f);
                    for (int i = 0; i < 5; i++)
                    {
                        float a = i * 72f * Mathf.Deg2Rad;
                        Vector3 hit = tGround + new Vector3(Mathf.Cos(a) * 1.2f * _scale, 0.05f, Mathf.Sin(a) * 1.2f * _scale);
                        AddBeam(hit + Vector3.up * 3.3f, hit, 14, 0f, 0.26f, 0.22f, 0.05f, false, i % 2 == 0 ? c1 : c2, 0.12f + i * 0.06f, 0.52f);
                    }
                    AddBurst(_target, c1, 36, 0.20f, 5.8f, 0.72f);
                    return true;

                case MagicArtEffectPattern.SummonSolarTitanStrike:
                    AddAaaAccent(VfxMeshKind.ShockwaveTorus, VfxShaderKind.ShockwaveRing, VfxTextureKind.ShockwaveRing,
                        c1, tGround + Vector3.up * 0.2f, tGround + Vector3.up * 0.35f, Quaternion.identity, new Vector3(0f, 180f, 0f),
                        Vector3.one * 0.4f, Vector3.one * (2.3f * _scale), Vector3.one * (2.8f * _scale), 0.14f, 0.80f, 2.8f);
                    AddBeam(tGround + Vector3.up * 3.45f, tGround, 10, 0f, 0.06f, 0.46f * _scale, 0.10f, true, c2, 0f, 0.58f);
                    AddAaaAccent(VfxMeshKind.GroundDisc, VfxShaderKind.GroundRuneDecal, VfxTextureKind.GroundCrack,
                        c1, tGround + Vector3.up * 0.05f, tGround + Vector3.up * 0.05f, Quaternion.identity, Vector3.zero,
                        Vector3.one * 0.5f, Vector3.one * (2.4f * _scale), Vector3.one * 2.7f, 0.16f, 0.92f, 2.7f);
                    return true;

                case MagicArtEffectPattern.SummonPrismAegisGuardian:
                    AddAaaAccent(VfxMeshKind.DomeHemi, VfxShaderKind.EnergyFresnel, VfxTextureKind.AnuCircle,
                        new Color(c2.r, c2.g, c2.b, 0.42f), cGround, cGround, Quaternion.identity, new Vector3(0f, 110f, 0f),
                        Vector3.one * 0.4f, Vector3.one * (1.85f * _scale), Vector3.one * (2.15f * _scale), 0f, 1.0f, 2.4f);
                    AddAaaAccent(VfxMeshKind.ChronoRings, VfxShaderKind.EnergyFresnel, VfxTextureKind.AnuCircle,
                        c1, cGround + Vector3.up * 1.1f, cGround + Vector3.up * 1.25f, Quaternion.Euler(25f, 0f, 25f),
                        new Vector3(0f, -200f, 0f), Vector3.one * 0.6f, Vector3.one * (1.8f * _scale), Vector3.one * 2.0f, 0.12f, 0.92f, 2.5f);
                    return true;

                case MagicArtEffectPattern.SummonObsidianColossus:
                    AddAaaAccent(VfxMeshKind.GroundDisc, VfxShaderKind.GroundRuneDecal, VfxTextureKind.GroundCrack,
                        c1, tGround + Vector3.up * 0.05f, tGround + Vector3.up * 0.05f, Quaternion.identity, Vector3.zero,
                        Vector3.one * 0.6f, Vector3.one * (2.5f * _scale), Vector3.one * 2.8f, 0.10f, 0.95f, 2.8f);
                    for (int i = 0; i < 8; i++)
                    {
                        float a = i * 45f * Mathf.Deg2Rad;
                        Vector3 p = tGround + new Vector3(Mathf.Cos(a) * 1.55f * _scale, 0f, Mathf.Sin(a) * 1.55f * _scale);
                        AddAaaAccent(VfxMeshKind.ShardSpike, VfxShaderKind.EnergyFresnel, VfxTextureKind.GroundCrack,
                            i % 2 == 0 ? c2 : c1, p - Vector3.up * 0.45f, p + Vector3.up * 0.95f, Quaternion.Euler(-15f, i * 45f, 0f), Vector3.zero,
                            Vector3.one * 0.4f, new Vector3(0.65f, 1.45f, 0.65f) * _scale, Vector3.one * 0.2f, 0.12f + i * 0.03f, 0.82f, 2.7f);
                    }
                    return true;

                case MagicArtEffectPattern.SummonAbyssalLeviathanWave:
                    // Dupla onda oceânica horizontal translúcida + fitas espirais baixas (ZERO cone gigante!)
                    AddAaaAccent(VfxMeshKind.SlashArc, VfxShaderKind.EnergyFresnel, VfxTextureKind.CausticsFine,
                        c1, tGround + Vector3.up * 0.45f, tGround + Vector3.up * 0.65f, Quaternion.identity, new Vector3(0f, 280f, 0f),
                        Vector3.one * 0.6f, Vector3.one * (2.1f * _scale), Vector3.one * (2.5f * _scale), 0f, 0.92f, 2.6f);
                    AddAaaAccent(VfxMeshKind.ShockwaveTorus, VfxShaderKind.ShockwaveRing, VfxTextureKind.CausticsFine,
                        c2, tGround + Vector3.up * 0.25f, tGround + Vector3.up * 0.85f, Quaternion.identity, new Vector3(0f, -240f, 0f),
                        Vector3.one * 0.45f, Vector3.one * (2.2f * _scale), Vector3.one * (2.7f * _scale), 0.08f, 0.86f, 2.6f);
                    AddTranslucentRibbonCoil(tGround, c2, 1.20f * _scale, 0.64f, 260f, 0.08f, 0.88f);
                    AddBurst(_target, c2, 38, 0.20f, 5.4f, 0.82f);
                    return true;

                case MagicArtEffectPattern.SummonStellarPhoenixRebirth:
                    AddAaaAccent(VfxMeshKind.GroundDisc, VfxShaderKind.GroundRuneDecal, VfxTextureKind.AnuCircle,
                        c1, cGround + Vector3.up * 0.05f, cGround + Vector3.up * 0.05f, Quaternion.identity, new Vector3(0f, 180f, 0f),
                        Vector3.one * 0.45f, Vector3.one * (2.3f * _scale), Vector3.one * (2.7f * _scale), 0.04f, 0.98f, 2.7f);
                    for (int side = -1; side <= 1; side += 2)
                        for (int f = 0; f < 4; f++)
                            AddBeam(_caster + _rightFlat * (side * 0.3f) + Vector3.up * (0.4f + f * 0.22f),
                                _caster + _rightFlat * (side * (1.7f + f * 0.38f) * _scale) + Vector3.up * (1.2f + f * 0.36f),
                                10, 0.40f, 0.05f, 0.20f, 0.04f, true, f % 2 == 0 ? c1 : c2, 0.06f + f * 0.05f, 0.94f);
                    AddTranslucentRibbonCoil(cGround, c2, 1.18f * _scale, 0.64f, 240f, 0.08f, 0.94f);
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
                    // Duplo arco cortante carmesim + pétalas (ZERO cone!)
                    AddAaaAccent(VfxMeshKind.SlashArc, VfxShaderKind.ErosionSlash, VfxTextureKind.SlashBrush,
                        c1, _target, _target, Quaternion.Euler(14f, 0f, -22f), new Vector3(0f, -340f, 0f),
                        Vector3.one * 0.55f, Vector3.one * (1.55f * _scale), Vector3.one * 1.85f, 0f, 0.50f, 2.7f);
                    AddSlash(_target, Quaternion.Euler(24f, 45f, 0f), 1.65f * _scale, -140f, 260f, 0.18f, c2, 0.10f, 0.44f);
                    AddBurst(_target, c1, 32, 0.16f, 5.2f, 0.68f);
                    return true;

                case MagicArtEffectPattern.MasamuneThousandCuts:
                    for (int i = 0; i < 6; i++)
                        AddAaaAccent(VfxMeshKind.SlashDoubleCross, VfxShaderKind.ErosionSlash, VfxTextureKind.SlashBrush,
                            i % 2 == 0 ? c1 : c2, _target + Vector3.up * ((i % 3) * 0.25f - 0.2f), _target,
                            Quaternion.Euler(i * 35f, i * 60f, i * 25f), new Vector3(0f, 320f, 0f),
                            Vector3.one * 0.6f, Vector3.one * (1.85f * _scale), Vector3.one * 2.15f, i * 0.06f, 0.36f, 2.8f);
                    AddAaaAccent(VfxMeshKind.ShockwaveTorus, VfxShaderKind.ShockwaveRing, VfxTextureKind.ImpactStar,
                        c1, tGround + Vector3.up * 0.3f, tGround + Vector3.up * 0.35f, Quaternion.identity, Vector3.zero,
                        Vector3.one * 0.4f, Vector3.one * (2.2f * _scale), Vector3.one * (2.7f * _scale), 0.36f, 0.62f, 2.9f);
                    return true;

                // ==================== 15. ESPECTRO DE FASE (6) ====================
                case MagicArtEffectPattern.PhaseNeonShurikenDisc:
                    AddAaaAccent(VfxMeshKind.ShockwaveTorus, VfxShaderKind.ErosionSlash, VfxTextureKind.ShatterRing,
                        c1, _caster, _target, Quaternion.identity, new Vector3(0f, 1080f, 0f),
                        Vector3.one * 0.38f, Vector3.one * (0.65f * _scale), Vector3.one * 0.95f, 0f, 0.36f, 2.8f, 0.18f);
                    AddBurst(_target, c2, 22, 0.12f, 4.8f, 0.42f);
                    return true;

                case MagicArtEffectPattern.NeurotoxinVenomBlades:
                    AddAaaAccent(VfxMeshKind.SlashDoubleCross, VfxShaderKind.ErosionSlash, VfxTextureKind.FluidWisps,
                        c1, _target, _target, lookRot * Quaternion.Euler(20f, 0f, 25f), new Vector3(0f, 260f, 0f),
                        Vector3.one * 0.55f, Vector3.one * (1.45f * _scale), Vector3.one * 1.75f, 0f, 0.44f, 2.6f);
                    AddAaaAccent(VfxMeshKind.GroundDisc, VfxShaderKind.GroundRuneDecal, VfxTextureKind.SmokeDissolve,
                        c2, tGround + Vector3.up * 0.04f, tGround + Vector3.up * 0.04f, Quaternion.identity, new Vector3(0f, 140f, 0f),
                        Vector3.one * 0.3f, Vector3.one * (1.4f * _scale), Vector3.one * 1.65f, 0.12f, 0.72f, 2.4f);
                    return true;

                case MagicArtEffectPattern.PhotonFlashGrenadeBurst:
                    AddAaaAccent(VfxMeshKind.VoidSingularityOrb, VfxShaderKind.EnergyFresnel, VfxTextureKind.ImpactStar,
                        c1, _caster, _target, Quaternion.identity, new Vector3(360f, 480f, 0f),
                        Vector3.one * 0.14f, Vector3.one * 0.22f, Vector3.zero, 0f, 0.34f, 2.8f, 1.45f);
                    AddAaaAccent(VfxMeshKind.ShockwaveTorus, VfxShaderKind.ShockwaveRing, VfxTextureKind.ImpactStar,
                        c1, tGround + Vector3.up * 0.25f, tGround + Vector3.up * 0.45f, Quaternion.identity, new Vector3(0f, 280f, 0f),
                        Vector3.one * 0.25f, Vector3.one * (1.9f * _scale), Vector3.one * (2.3f * _scale), 0.30f, 0.56f, 2.8f);
                    AddBurst(_target, c2, 34, 0.18f, 5.8f, 0.60f);
                    return true;

                case MagicArtEffectPattern.UtsusemiTriplePhaseClone:
                    // 3 clones espectrais feitos de fitas translúcidas compactas + anel de fase (ZERO cone!)
                    for (int i = 0; i < 3; i++)
                    {
                        float a = i * 120f * Mathf.Deg2Rad;
                        Vector3 p = cGround + new Vector3(Mathf.Cos(a) * 1.10f * _scale, 0.08f, Mathf.Sin(a) * 1.10f * _scale);
                        AddTranslucentRibbonCoil(p, i % 2 == 0 ? c1 : c2, 0.48f * _scale, 0.52f, 220f, i * 0.06f, 0.80f);
                    }
                    AddRing(cGround, Quaternion.identity, 28, 0.3f, 1.5f * _scale, 0.12f, 0.12f, 0.10f, 260f, c2, 0.08f, 0.78f);
                    return true;

                case MagicArtEffectPattern.LunarShadowBlinkStep:
                    // Anel de desaparecimento + feixe sombrio + corte crescente no alvo (ZERO cone!)
                    AddAaaAccent(VfxMeshKind.ShockwaveTorus, VfxShaderKind.ShockwaveRing, VfxTextureKind.SmokeDissolve,
                        c2, cGround + Vector3.up * 0.25f, cGround + Vector3.up * 0.45f, Quaternion.identity, new Vector3(0f, -320f, 0f),
                        Vector3.one * 0.9f, Vector3.one * 0.28f, Vector3.zero, 0f, 0.34f, 2.4f);
                    AddBeam(_caster, _target, 8, 0.1f, 0.05f, 0.20f, 0.04f, true, c1, 0.06f, 0.30f);
                    AddAaaAccent(VfxMeshKind.SlashArc, VfxShaderKind.ErosionSlash, VfxTextureKind.SlashBrush,
                        c1, _target, _target, lookRot * Quaternion.Euler(20f, 180f, 30f), new Vector3(0f, 360f, 0f),
                        Vector3.one * 0.6f, Vector3.one * (1.55f * _scale), Vector3.one * 1.85f, 0.16f, 0.40f, 2.7f);
                    return true;

                case MagicArtEffectPattern.QuantumBladeVortexBarrage:
                    // 5 lâminas espectrais direcionais translúcidas cruzando o alvo + anel de impacto (ZERO cone!)
                    AddAaaAccent(VfxMeshKind.ShockwaveTorus, VfxShaderKind.ShockwaveRing, VfxTextureKind.SlashBrush,
                        c2, tGround + Vector3.up * 0.25f, tGround + Vector3.up * 0.55f, Quaternion.identity, new Vector3(0f, 480f, 0f),
                        Vector3.one * 0.45f, Vector3.one * (1.85f * _scale), Vector3.one * (2.25f * _scale), 0f, 0.68f, 2.7f);
                    for (int i = 0; i < 5; i++)
                        AddSlash(_target + Vector3.up * (i * 0.20f - 0.28f), Quaternion.Euler(15f * i, i * 72f, 20f), 1.65f * _scale, -120f, 240f, 0.16f, i % 2 == 0 ? c1 : c2, i * 0.07f, 0.38f);
                    AddBurst(_target, c2, 38, 0.18f, 6.2f, 0.72f);
                    return true;

                // ==================== 16. SINTETIZADOR (6) ====================
                case MagicArtEffectPattern.HarmonicHarpVitalRibbons:
                    AddTranslucentRibbonCoil(cGround, c1, 1.05f * _scale, 0.56f, 220f, 0f, 0.92f);
                    AddTranslucentRibbonCoil(cGround + Vector3.up * 0.12f, c2, 0.82f * _scale, 0.50f, -200f, 0.08f, 0.88f);
                    return true;

                case MagicArtEffectPattern.SapphireEtherSoundWave:
                    for (int i = 0; i < 3; i++)
                        AddAaaAccent(VfxMeshKind.ShockwaveTorus, VfxShaderKind.ShockwaveRing, VfxTextureKind.CausticsFine,
                            i % 2 == 0 ? c1 : c2, cGround + Vector3.up * (0.25f + i * 0.45f), cGround + Vector3.up * (0.55f + i * 0.45f),
                            Quaternion.identity, new Vector3(0f, 180f, 0f), Vector3.one * 0.35f, Vector3.one * (1.85f * _scale), Vector3.one * 2.25f, i * 0.12f, 0.72f, 2.5f);
                    return true;

                case MagicArtEffectPattern.GoldenTempoScoreRings:
                    AddAaaAccent(VfxMeshKind.ChronoRings, VfxShaderKind.EnergyFresnel, VfxTextureKind.QuantumClock,
                        c1, cGround + Vector3.up * 0.5f, cGround + Vector3.up * 1.25f, Quaternion.identity, new Vector3(0f, 340f, 0f),
                        Vector3.one * 0.5f, Vector3.one * (1.65f * _scale), Vector3.one * 1.95f, 0f, 0.85f, 2.6f);
                    AddBurst(_caster, c2, 28, 0.16f, 3.8f, 0.78f);
                    return true;

                case MagicArtEffectPattern.SolarCrimsonPowerChord:
                    AddAaaAccent(VfxMeshKind.ShockwaveTorus, VfxShaderKind.ShockwaveRing, VfxTextureKind.LightningArc,
                        c1, cGround + Vector3.up * 0.8f, cGround + Vector3.up * 0.9f, Quaternion.identity, new Vector3(0f, 340f, 0f),
                        Vector3.one * 0.3f, Vector3.one * (2.0f * _scale), Vector3.one * 2.5f, 0f, 0.70f, 2.8f);
                    AddRing(cGround, Quaternion.Euler(30f, 0f, 0f), 28, 0.3f, 2.0f * _scale, 0.9f, 0.9f, 0.14f, -260f, c2, 0.10f, 0.68f);
                    return true;

                case MagicArtEffectPattern.TripleMelodyBarrierRings:
                    for (int i = 0; i < 3; i++)
                        AddRing(cGround, Quaternion.Euler(i * 38f - 38f, i * 50f, 0f), 32, 0.5f, (1.65f + i * 0.22f) * _scale, 0.85f, 0.85f, 0.11f, (i % 2 == 0 ? 1 : -1) * 220f, i % 2 == 0 ? c1 : c2, i * 0.08f, 0.92f);
                    AddAaaAccent(VfxMeshKind.DomeHemi, VfxShaderKind.EnergyFresnel, VfxTextureKind.AnuCircle,
                        new Color(c2.r, c2.g, c2.b, 0.42f), cGround, cGround, Quaternion.identity, new Vector3(0f, 100f, 0f),
                        Vector3.one * 0.5f, Vector3.one * (1.75f * _scale), Vector3.one * 2.0f, 0.10f, 0.92f, 2.3f);
                    return true;

                case MagicArtEffectPattern.CosmicSymphonySkyOrchestra:
                    AddAaaAccent(VfxMeshKind.GroundDisc, VfxShaderKind.GroundRuneDecal, VfxTextureKind.AnuCircle,
                        c1, cGround + Vector3.up * 3.1f, cGround + Vector3.up * 3.1f, Quaternion.identity, new Vector3(0f, 160f, 0f),
                        Vector3.one * 0.6f, Vector3.one * (2.6f * _scale), Vector3.one * 2.9f, 0f, 1.05f, 2.7f);
                    for (int i = 0; i < 6; i++)
                    {
                        float a = i * 60f * Mathf.Deg2Rad;
                        Vector3 p = cGround + new Vector3(Mathf.Cos(a) * 1.8f * _scale, 0f, Mathf.Sin(a) * 1.8f * _scale);
                        AddBeam(p + Vector3.up * 3.1f, p, 8, 0f, 0.02f, 0.20f, 0.04f, false, i % 2 == 0 ? c1 : c2, 0.08f + i * 0.06f, 0.88f);
                    }
                    AddBurst(_caster + Vector3.up * 1.2f, c1, 44, 0.20f, 5.0f, 0.95f);
                    return true;

                // ==================== 17. TECELÃ DE NÉON (6) ====================
                case MagicArtEffectPattern.MagentaSiphonVeilDance:
                    AddAaaAccent(VfxMeshKind.RibbonSpiral, VfxShaderKind.EnergyFresnel, VfxTextureKind.FluidWisps,
                        c1, _target, _caster, Quaternion.identity, new Vector3(0f, 340f, 0f),
                        new Vector3(0.95f, 0.52f, 0.95f), new Vector3(0.85f, 0.48f, 0.85f) * _scale, Vector3.one * 0.35f, 0f, 0.78f, 2.6f, 0.45f);
                    AddBeam(_target, _caster, 14, 0.55f, 0.08f, 0.14f, 0.04f, true, c2, 0.14f, 0.64f);
                    return true;

                case MagicArtEffectPattern.IndigoFiberSlowWaltz:
                    for (int i = 0; i < 3; i++)
                        AddRing(tGround, Quaternion.Euler(12f * i, 0f, -12f * i), 32, (1.8f - i * 0.25f) * _scale, 0.4f, 1.5f - i * 0.35f, 0.15f, 0.10f, -200f, i % 2 == 0 ? c1 : c2, i * 0.10f, 0.82f);
                    AddAaaAccent(VfxMeshKind.GroundDisc, VfxShaderKind.GroundRuneDecal, VfxTextureKind.QuantumClock,
                        c1, tGround + Vector3.up * 0.05f, tGround + Vector3.up * 0.05f, Quaternion.identity, new Vector3(0f, -140f, 0f),
                        Vector3.one * 0.4f, Vector3.one * (1.8f * _scale), Vector3.one * 2.0f, 0.06f, 0.85f, 2.5f);
                    return true;

                case MagicArtEffectPattern.NeonWeakenGuardStep:
                    AddAaaAccent(VfxMeshKind.SlashDoubleCross, VfxShaderKind.ErosionSlash, VfxTextureKind.SlashBrush,
                        c1, _target, _target, lookRot * Quaternion.Euler(10f, 0f, 35f), new Vector3(0f, 300f, 0f),
                        Vector3.one * 0.5f, Vector3.one * (1.55f * _scale), Vector3.one * 1.85f, 0f, 0.48f, 2.7f);
                    AddRing(_target, lookRot * Quaternion.Euler(90f, 0f, 0f), 20, 0.2f, 1.45f * _scale, 0f, 0f, 0.12f, 280f, c2, 0.12f, 0.50f);
                    return true;

                case MagicArtEffectPattern.PrismaticChaosRibbonWrap:
                    AddTranslucentRibbonCoil(tGround + Vector3.up * 0.2f, c1, 0.92f * _scale, 0.54f, 300f, 0f, 0.84f);
                    AddTranslucentRibbonCoil(tGround + Vector3.up * 0.25f, c2, 0.78f * _scale, 0.48f, -300f, 0.06f, 0.82f);
                    AddBurst(_target + Vector3.up * 0.6f, c1, 26, 0.16f, 3.4f, 0.76f);
                    return true;

                case MagicArtEffectPattern.CycleResetNeonVortex:
                    // Astrolábio contra-rotativo + pulso temporal no solo (ZERO cone invertido!)
                    AddAaaAccent(VfxMeshKind.GroundDisc, VfxShaderKind.GroundRuneDecal, VfxTextureKind.QuantumClock,
                        c1, tGround + Vector3.up * 0.05f, tGround + Vector3.up * 0.05f, Quaternion.identity, new Vector3(0f, -360f, 0f),
                        Vector3.one * (1.8f * _scale), Vector3.one * 0.75f, Vector3.one * (1.6f * _scale), 0f, 0.86f, 2.7f);
                    AddAaaAccent(VfxMeshKind.ChronoRings, VfxShaderKind.EnergyFresnel, VfxTextureKind.QuantumClock,
                        c2, tGround + Vector3.up * 0.85f, tGround + Vector3.up * 0.85f, Quaternion.Euler(28f, 0f, 0f),
                        new Vector3(0f, -380f, 0f), Vector3.one * 0.6f, Vector3.one * (1.55f * _scale), Vector3.one * 0.45f, 0.08f, 0.80f, 2.6f);
                    return true;

                case MagicArtEffectPattern.EntropyStarSpiralFans:
                    AddTranslucentRibbonCoil(cGround, c1, 1.25f * _scale, 0.62f, 420f, 0f, 0.92f);
                    AddAaaAccent(VfxMeshKind.ShockwaveTorus, VfxShaderKind.ShockwaveRing, VfxTextureKind.ShockwaveRing,
                        c2, cGround + Vector3.up * 0.35f, cGround + Vector3.up * 0.5f, Quaternion.identity, new Vector3(0f, -340f, 0f),
                        Vector3.one * 0.5f, Vector3.one * (2.3f * _scale), Vector3.one * (2.8f * _scale), 0.14f, 0.82f, 2.8f);
                    AddBurst(_caster, c1, 42, 0.20f, 6.2f, 0.88f);
                    return true;

                // ==================== 18. HOLOGRÁFICO (5) ====================
                case MagicArtEffectPattern.HoloCyanDecoySilhouette:
                    // Projetor holográfico com anéis concêntricos de scanline (ZERO cone!)
                    AddAaaAccent(VfxMeshKind.GroundDisc, VfxShaderKind.GroundRuneDecal, VfxTextureKind.AnuCircle,
                        c1, tGround + Vector3.up * 0.04f, tGround + Vector3.up * 0.04f, Quaternion.identity, new Vector3(0f, 160f, 0f),
                        Vector3.one * 0.4f, Vector3.one * (1.35f * _scale), Vector3.one * 1.55f, 0f, 0.90f, 2.5f);
                    AddAaaAccent(VfxMeshKind.ChronoRings, VfxShaderKind.EnergyFresnel, VfxTextureKind.PierceStreak,
                        c1, tGround + Vector3.up * 0.25f, tGround + Vector3.up * 1.45f, Quaternion.identity, new Vector3(0f, 220f, 0f),
                        new Vector3(0.55f, 0.45f, 0.55f), new Vector3(0.85f, 0.85f, 0.85f) * _scale, new Vector3(0.70f, 0.70f, 0.70f), 0f, 0.88f, 2.6f);
                    AddRing(tGround, Quaternion.identity, 24, 0.25f, 1.25f * _scale, 0.08f, 1.6f, 0.09f, 240f, c2, 0.05f, 0.86f);
                    return true;

                case MagicArtEffectPattern.RefractedRainbowPrismBeam:
                    Vector3 bounce = _target + _rightFlat * (1.35f * _scale);
                    AddBeam(_caster, _target, 8, 0f, 0f, 0.22f, 0.05f, true, c1, 0f, 0.42f);
                    AddBeam(_target, bounce, 8, 0f, 0f, 0.18f, 0.03f, true, c2, 0.18f, 0.40f);
                    AddBeam(_target, _target - _rightFlat * (1.35f * _scale), 8, 0f, 0f, 0.18f, 0.03f, true, Color.yellow, 0.22f, 0.40f);
                    AddAaaAccent(VfxMeshKind.ShardSpike, VfxShaderKind.EnergyFresnel, VfxTextureKind.CausticsFine,
                        c1, _target, _target, Quaternion.identity, new Vector3(0f, 360f, 0f),
                        Vector3.one * 0.25f, Vector3.one * (0.95f * _scale), Vector3.zero, 0.12f, 0.56f, 2.7f);
                    return true;

                case MagicArtEffectPattern.DualScanlinePhaseSwap:
                    // Duplos anéis de varredura holográfica subindo em caster e alvo (ZERO cone!)
                    AddAaaAccent(VfxMeshKind.ShockwaveTorus, VfxShaderKind.ShockwaveRing, VfxTextureKind.PierceStreak,
                        c1, cGround + Vector3.up * 0.12f, cGround + Vector3.up * 1.65f, Quaternion.identity, new Vector3(0f, 320f, 0f),
                        new Vector3(0.75f, 0.35f, 0.75f), new Vector3(0.95f, 0.45f, 0.95f) * _scale, Vector3.zero, 0f, 0.64f, 2.7f);
                    AddAaaAccent(VfxMeshKind.ShockwaveTorus, VfxShaderKind.ShockwaveRing, VfxTextureKind.PierceStreak,
                        c2, tGround + Vector3.up * 0.12f, tGround + Vector3.up * 1.65f, Quaternion.identity, new Vector3(0f, -320f, 0f),
                        new Vector3(0.75f, 0.35f, 0.75f), new Vector3(0.95f, 0.45f, 0.95f) * _scale, Vector3.zero, 0f, 0.64f, 2.7f);
                    AddBeam(_caster, _target, 12, 0.85f, 0.04f, 0.16f, 0.04f, true, c1, 0.08f, 0.48f);
                    return true;

                case MagicArtEffectPattern.SpecularFacetMirrorShield:
                    for (int i = 0; i < 4; i++)
                    {
                        float a = i * 90f * Mathf.Deg2Rad;
                        Vector3 p = tGround + new Vector3(Mathf.Cos(a) * 1.05f * _scale, 0.95f, Mathf.Sin(a) * 1.05f * _scale);
                        AddAaaAccent(VfxMeshKind.HexBarrierPanel, VfxShaderKind.EnergyFresnel, VfxTextureKind.HexShieldMask,
                            i % 2 == 0 ? c1 : c2, p, p, Quaternion.Euler(0f, i * 90f, 0f), new Vector3(0f, 120f, 0f),
                            new Vector3(0.46f, 0.78f, 0.50f), new Vector3(0.56f * _scale, 0.94f * _scale, 0.60f), Vector3.zero, i * 0.05f, 0.88f, 2.5f);
                    }
                    AddAaaAccent(VfxMeshKind.DomeHemi, VfxShaderKind.EnergyFresnel, VfxTextureKind.CausticsFine,
                        new Color(c2.r, c2.g, c2.b, 0.42f), tGround, tGround, Quaternion.identity, new Vector3(0f, 180f, 0f),
                        Vector3.one * 0.4f, Vector3.one * (1.45f * _scale), Vector3.one * 1.6f, 0.08f, 0.85f, 2.5f);
                    return true;

                case MagicArtEffectPattern.TriSingularityCloneVolley:
                    for (int i = -1; i <= 1; i++)
                    {
                        Vector3 origin = _caster + _rightFlat * (i * 1.15f * _scale);
                        AddAaaAccent(VfxMeshKind.ChronoRings, VfxShaderKind.EnergyFresnel, VfxTextureKind.PierceStreak,
                            c1, origin, origin + Vector3.up * 0.25f, lookRot * Quaternion.Euler(90f, 0f, 0f), new Vector3(0f, 0f, 260f),
                            Vector3.one * 0.35f, Vector3.one * 0.65f, Vector3.zero, 0f, 0.56f, 2.6f);
                        AddBeam(origin, _target, 8, 0f, 0.03f, 0.22f * _scale, 0.04f, true, i == 0 ? c2 : c1, 0.14f + Mathf.Abs(i) * 0.06f, 0.48f);
                    }
                    AddAaaAccent(VfxMeshKind.ShockwaveTorus, VfxShaderKind.ShockwaveRing, VfxTextureKind.ImpactStar,
                        c2, _target, _target, Quaternion.identity, Vector3.zero,
                        Vector3.one * 0.3f, Vector3.one * (2.1f * _scale), Vector3.one * 2.5f, 0.30f, 0.56f, 2.8f);
                    return true;

                // ==================== 19. CAVALEIRO DO VAZIO (1) ====================
                case MagicArtEffectPattern.ObsidianCrimsonArmorPact:
                    AddAaaAccent(VfxMeshKind.ChronoRings, VfxShaderKind.EnergyFresnel, VfxTextureKind.GroundCrack,
                        c1, cGround + Vector3.up * 0.55f, cGround + Vector3.up * 0.55f, Quaternion.identity, new Vector3(0f, -200f, 0f),
                        Vector3.one * 0.4f, Vector3.one * (1.45f * _scale), Vector3.one * 1.65f, 0f, 0.88f, 2.7f);
                    AddTranslucentRibbonCoil(cGround, c1, 1.05f * _scale, 0.56f, -280f, 0.06f, 0.84f);
                    AddRing(cGround, Quaternion.identity, 28, 1.9f * _scale, 0.35f, 0.2f, 0.6f, 0.15f, -260f, c2, 0.10f, 0.78f);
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
                    AddAaaAccent(VfxMeshKind.VoidSingularityOrb, VfxShaderKind.EnergyFresnel, VfxTextureKind.ImpactStar,
                        c1, _target + Vector3.up * 0.9f, _target + Vector3.up * 0.9f, Quaternion.identity, new Vector3(0f, 480f, 0f),
                        Vector3.one * 0.95f, Vector3.one * 0.14f, Vector3.one * Mathf.Min(1.75f, 1.45f * _scale), 0f, 0.92f, 3.0f);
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
                        c1, _target, _target, Quaternion.Euler(15f, 0f, 0f), new Vector3(0f, 440f, 0f),
                        Vector3.one * 0.75f, Vector3.one * (2.2f * _scale), Vector3.one * (2.6f * _scale), 0f, 0.62f, 2.9f);
                    AddAaaAccent(VfxMeshKind.ShockwaveTorus, VfxShaderKind.ShockwaveRing, VfxTextureKind.LightningArc,
                        c2, tGround + Vector3.up * 0.25f, tGround + Vector3.up * 0.45f, Quaternion.identity, new Vector3(0f, -340f, 0f),
                        Vector3.one * 0.55f, Vector3.one * (2.2f * _scale), Vector3.one * (2.7f * _scale), 0.10f, 0.78f, 2.8f);
                    AddBeam(tGround + Vector3.up * 3.45f, tGround, 14, 0f, 0.22f, 0.40f * _scale, 0.08f, false, c2, 0.20f, 0.60f);
                    AddBurst(_target, c1, 44, 0.22f, 6.8f, 0.85f);
                    return true;

                case MagicArtEffectPattern.ValeriusPhantomIaidoDash:
                    // 3 pós-imagens diagonais de espada + raio dourado ligando a investida ao impacto
                    for (int i = 0; i < 3; i++)
                    {
                        Vector3 lane = Vector3.Lerp(_caster, _target, (i + 1) / 3.0f);
                        float roll = -26f + i * 26f;
                        AddAaaAccent(VfxMeshKind.SlashArc, VfxShaderKind.ErosionSlash, VfxTextureKind.LightningHeavy,
                            i == 1 ? Color.white : c1, lane + Vector3.up * 0.25f, lane + Vector3.up * 0.35f,
                            lookRot * Quaternion.Euler(14f, 0f, roll), new Vector3(0f, 0f, 360f),
                            Vector3.one * 0.55f, Vector3.one * ((1.55f + i * 0.25f) * _scale), Vector3.one * (2.2f * _scale),
                            i * 0.07f, 0.44f, 3.6f);
                    }
                    AddBeam(_caster + Vector3.up * 0.4f, _target + Vector3.up * 0.3f, 12, 0.35f, 0.16f, 0.24f * _scale, 0.04f, false, c2, 0.04f, 0.42f);
                    AddBurst(_target, c1, 32, 0.16f, 6.4f, 0.55f);
                    return true;

                case MagicArtEffectPattern.ValeriusRiftDominionSlash:
                    // Portal dimensional violeta/dourado rasgando o espaço + corte duplo atravessando escudos + estilhaços
                    AddAaaAccent(VfxMeshKind.ShockwaveTorus, VfxShaderKind.ShockwaveRing, VfxTextureKind.ShatterRing,
                        c1, _target + Vector3.up * 0.35f, _target + Vector3.up * 0.45f,
                        lookRot * Quaternion.Euler(90f, 0f, 0f), new Vector3(0f, 0f, -220f),
                        Vector3.one * 0.35f, Vector3.one * (2.1f * _scale), Vector3.one * (2.6f * _scale),
                        0f, 0.68f, 3.4f);
                    AddAaaAccent(VfxMeshKind.SlashDoubleCross, VfxShaderKind.ErosionSlash, VfxTextureKind.LightningHeavy,
                        c2, _target + Vector3.up * 0.2f, _target + Vector3.up * 0.3f,
                        lookRot * Quaternion.Euler(18f, 0f, 12f), new Vector3(0f, 380f, 0f),
                        Vector3.one * 0.6f, Vector3.one * (2.35f * _scale), Vector3.one * (2.8f * _scale),
                        0.08f, 0.58f, 3.6f);
                    AddBeam(tGround + Vector3.up * 4.4f, tGround, 14, 0f, 0.20f, 0.34f * _scale, 0.07f, false, c1, 0.12f, 0.56f);
                    AddBurst(_target, c2, 38, 0.20f, 6.6f, 0.72f);
                    return true;

                case MagicArtEffectPattern.DanteSupersonicHeadshot:
                    Vector3 targetHead = _target + Vector3.up * 0.62f;
                    AddAaaAccent(VfxMeshKind.ChronoRings, VfxShaderKind.EnergyFresnel, VfxTextureKind.QuantumClock,
                        c1, targetHead, targetHead, lookRot * Quaternion.Euler(90f, 0f, 0f), new Vector3(0f, 0f, -420f),
                        Vector3.one * 1.5f, Vector3.one * 0.28f, Vector3.zero, 0f, 0.30f, 2.8f);
                    AddBeam(_caster + Vector3.up * 0.3f, targetHead + _dirFlat * 1.8f, 8, 0f, 0f, 0.28f * _scale, 0.03f, true, c2, 0.22f, 0.38f);
                    AddAaaAccent(VfxMeshKind.ShockwaveTorus, VfxShaderKind.ShockwaveRing, VfxTextureKind.ImpactStar,
                        c1, targetHead, targetHead, lookRot * Quaternion.Euler(90f, 0f, 0f), Vector3.zero,
                        Vector3.one * 0.25f, Vector3.one * (1.7f * _scale), Vector3.one * 2.2f, 0.26f, 0.46f, 2.9f);
                    return true;

                case MagicArtEffectPattern.LucienEclipseIndigoScythe:
                    AddAaaAccent(VfxMeshKind.SlashArc, VfxShaderKind.ErosionSlash, VfxTextureKind.SmokeDissolve,
                        c1, _target, _target, lookRot * Quaternion.Euler(12f, 0f, -25f), new Vector3(0f, -420f, 0f),
                        Vector3.one * 0.7f, Vector3.one * (2.0f * _scale), Vector3.one * 2.4f, 0f, 0.48f, 2.8f);
                    AddAaaAccent(VfxMeshKind.GroundDisc, VfxShaderKind.GroundRuneDecal, VfxTextureKind.SmokeDissolve,
                        c2, tGround + Vector3.up * 0.04f, tGround + Vector3.up * 0.04f, Quaternion.identity, new Vector3(0f, 180f, 0f),
                        Vector3.one * 0.3f, Vector3.one * (1.45f * _scale), Vector3.one * 1.7f, 0.14f, 0.68f, 2.5f);
                    return true;

                case MagicArtEffectPattern.LucienQuartzSpiralSentence:
                    AddTranslucentRibbonCoil(tGround, c1, 0.95f * _scale, 0.56f, 300f, 0f, 0.84f);
                    for (int i = 0; i < 5; i++)
                    {
                        float a = i * 72f * Mathf.Deg2Rad;
                        Vector3 p = tGround + new Vector3(Mathf.Cos(a) * 0.75f * _scale, 0f, Mathf.Sin(a) * 0.75f * _scale);
                        AddAaaAccent(VfxMeshKind.ShardSpike, VfxShaderKind.EnergyFresnel, VfxTextureKind.CausticsFine,
                            c2, p - Vector3.up * 0.2f, p + Vector3.up * 0.85f, Quaternion.Euler(-16f, i * 72f, 0f), Vector3.zero,
                            Vector3.one * 0.3f, new Vector3(0.42f, 1.3f, 0.42f) * _scale, Vector3.one * 0.25f, 0.16f + i * 0.05f, 0.76f, 2.7f);
                    }
                    return true;

                case MagicArtEffectPattern.NyraDraconicCryoBreath:
                    // Leque dracônico de ondas glaciais horizontais (ZERO cone invertido!)
                    for (int i = 0; i < 3; i++)
                    {
                        AddAaaAccent(VfxMeshKind.SlashArc, VfxShaderKind.EnergyFresnel, VfxTextureKind.CausticsFine,
                            i % 2 == 0 ? c1 : c2, _caster + _dirFlat * (0.4f + i * 0.45f), _target + _dirFlat * (0.8f + i * 0.3f),
                            lookRot * Quaternion.Euler(8f * (i - 1), 0f, 0f), new Vector3(0f, 140f, 0f),
                            Vector3.one * (0.55f + i * 0.12f), Vector3.one * ((1.35f + i * 0.22f) * _scale), Vector3.one * 1.95f, i * 0.07f, 0.58f, 2.6f);
                    }
                    AddBurst(_target, c2, 34, 0.18f, 5.0f, 0.70f);
                    return true;

                case MagicArtEffectPattern.NyraDraconicSolarBreath:
                    // Feixe solar dracônico + arcos ígneos varrendo à frente (ZERO cone!)
                    AddBeam(_caster, _target + _dirFlat * 1.5f, 10, 0f, 0.08f, 0.32f * _scale, 0.06f, true, c1, 0.02f, 0.56f);
                    for (int i = 0; i < 2; i++)
                    {
                        AddAaaAccent(VfxMeshKind.SlashArc, VfxShaderKind.ErosionSlash, VfxTextureKind.FluidWisps,
                            i == 0 ? c2 : c1, _caster + _dirFlat * 0.5f, _target + _dirFlat * 1.2f,
                            lookRot * Quaternion.Euler(0f, 0f, i == 0 ? 18f : -18f), new Vector3(0f, 220f, 0f),
                            Vector3.one * 0.6f, Vector3.one * (1.65f * _scale), Vector3.one * 2.0f, i * 0.08f, 0.56f, 2.8f);
                    }
                    return true;

                case MagicArtEffectPattern.NyraDraconicVoltBreath:
                    for (int i = -1; i <= 1; i++)
                        AddBeam(_caster, _target + _dirFlat * 1.4f + _rightFlat * (i * 0.85f * _scale), 14, 0.1f, 0.26f, 0.24f * _scale, 0.04f, false, i == 0 ? c2 : c1, Mathf.Abs(i) * 0.06f, 0.56f);
                    AddAaaAccent(VfxMeshKind.ShockwaveTorus, VfxShaderKind.ShockwaveRing, VfxTextureKind.LightningHeavy,
                        c1, tGround + Vector3.up * 0.2f, tGround + Vector3.up * 0.3f, Quaternion.identity, new Vector3(0f, 360f, 0f),
                        Vector3.one * 0.3f, Vector3.one * (2.0f * _scale), Vector3.one * 2.4f, 0.14f, 0.58f, 2.8f);
                    return true;

                case MagicArtEffectPattern.RheaCrimsonVisorShatter:
                    Vector3 visor = _target + Vector3.up * 0.58f;
                    AddAaaAccent(VfxMeshKind.ShockwaveTorus, VfxShaderKind.ShockwaveRing, VfxTextureKind.ShatterRing,
                        c1, visor, visor, lookRot * Quaternion.Euler(90f, 0f, 0f), new Vector3(0f, 0f, 360f),
                        Vector3.one * 0.2f, Vector3.one * (1.45f * _scale), Vector3.one * 1.8f, 0f, 0.48f, 2.7f);
                    AddBurst(visor, c2, 30, 0.15f, 5.6f, 0.55f);
                    return true;

                case MagicArtEffectPattern.RheaVolcanicCarapaceCrack:
                    AddAaaAccent(VfxMeshKind.GroundDisc, VfxShaderKind.GroundRuneDecal, VfxTextureKind.GroundCrack,
                        c1, tGround + Vector3.up * 0.05f, tGround + Vector3.up * 0.05f, Quaternion.identity, Vector3.zero,
                        Vector3.one * 0.4f, Vector3.one * (2.2f * _scale), Vector3.one * 2.5f, 0.06f, 0.82f, 2.7f);
                    AddAaaAccent(VfxMeshKind.SlashDoubleCross, VfxShaderKind.ErosionSlash, VfxTextureKind.SlashBrush,
                        c2, _target, _target, lookRot, new Vector3(0f, 0f, 220f),
                        Vector3.one * 0.6f, Vector3.one * (1.8f * _scale), Vector3.one * 2.1f, 0f, 0.48f, 2.7f);
                    return true;

                case MagicArtEffectPattern.RheaRubyWeaponDisarm:
                    AddAaaAccent(VfxMeshKind.SlashArc, VfxShaderKind.ErosionSlash, VfxTextureKind.ShatterRing,
                        c1, _target, _target, lookRot * Quaternion.Euler(45f, 0f, -45f), new Vector3(0f, 380f, 0f),
                        Vector3.one * 0.6f, Vector3.one * (1.75f * _scale), Vector3.one * 2.1f, 0f, 0.46f, 2.7f);
                    AddRing(_target, lookRot * Quaternion.Euler(90f, 0f, 0f), 20, 1.5f * _scale, 0.25f, 0f, 0f, 0.14f, -340f, c2, 0.10f, 0.50f);
                    return true;

                case MagicArtEffectPattern.RheaSystemCrashNova360:
                    AddAaaAccent(VfxMeshKind.GroundDisc, VfxShaderKind.GroundRuneDecal, VfxTextureKind.ShatterRing,
                        c1, cGround + Vector3.up * 0.05f, cGround + Vector3.up * 0.05f, Quaternion.identity, new Vector3(0f, 240f, 0f),
                        Vector3.one * 0.4f, Vector3.one * (2.5f * _scale), Vector3.one * (2.9f * _scale), 0f, 0.78f, 2.8f);
                    AddAaaAccent(VfxMeshKind.ShockwaveTorus, VfxShaderKind.ShockwaveRing, VfxTextureKind.ShockwaveRing,
                        c2, cGround + Vector3.up * 0.25f, cGround + Vector3.up * 0.35f, Quaternion.identity, new Vector3(0f, -300f, 0f),
                        Vector3.one * 0.4f, Vector3.one * (2.6f * _scale), Vector3.one * (3.1f * _scale), 0.12f, 0.74f, 2.9f);
                    AddBurst(_caster, c1, 44, 0.20f, 6.6f, 0.78f);
                    return true;

                case MagicArtEffectPattern.KieranTurquoiseCrossIdeogram:
                    AddAaaAccent(VfxMeshKind.SlashDoubleCross, VfxShaderKind.ErosionSlash, VfxTextureKind.SlashBrush,
                        c1, _target, _target, lookRot * Quaternion.Euler(0f, 0f, 45f), Vector3.zero,
                        Vector3.one * 0.7f, Vector3.one * (1.95f * _scale), Vector3.one * 2.25f, 0f, 0.52f, 2.8f);
                    AddSlash(_target, lookRot * Quaternion.Euler(90f, 0f, 0f), 1.95f * _scale, -110f, 220f, 0.20f, c2, 0.14f, 0.46f);
                    AddAaaAccent(VfxMeshKind.ChronoRings, VfxShaderKind.EnergyFresnel, VfxTextureKind.AnuCircle,
                        c2, tGround + Vector3.up * 0.25f, tGround + Vector3.up * 0.25f, Quaternion.identity, new Vector3(0f, 240f, 0f),
                        Vector3.one * 1.5f, Vector3.one * 0.9f, Vector3.one * 0.8f, 0.18f, 0.68f, 2.6f);
                    return true;

                case MagicArtEffectPattern.KieranMatterCometRainSix:
                    for (int i = 0; i < 6; i++)
                    {
                        float a = i * 60f * Mathf.Deg2Rad;
                        Vector3 hit = tGround + new Vector3(Mathf.Cos(a) * 1.45f * _scale, 0.06f, Mathf.Sin(a) * 1.45f * _scale);
                        Vector3 sky = hit + new Vector3(-0.9f, 3.4f, 0.9f);
                        float d = i * 0.08f;
                        AddAaaAccent(VfxMeshKind.MeteorRockFaceted, VfxShaderKind.EnergyFresnel, VfxTextureKind.SmokeDissolve,
                            i % 2 == 0 ? c1 : c2, sky, hit, Quaternion.identity, new Vector3(320f, 420f, 180f),
                            Vector3.one * 0.30f, Vector3.one * 0.42f, Vector3.zero, d, 0.40f, 2.8f);
                        AddBeam(sky, hit, 8, 0f, 0.04f, 0.18f, 0.03f, true, c2, d, 0.40f);
                        AddAaaAccent(VfxMeshKind.ShockwaveTorus, VfxShaderKind.ShockwaveRing, VfxTextureKind.ImpactStar,
                            c1, hit, hit, Quaternion.identity, Vector3.zero, Vector3.one * 0.2f, Vector3.one * 1.25f, Vector3.one * 1.55f, d + 0.32f, 0.42f, 2.8f);
                    }
                    return true;

                case MagicArtEffectPattern.KieranOmnislashPureBurst:
                    for (int i = 0; i < 8; i++)
                        AddAaaAccent(VfxMeshKind.SlashArc, VfxShaderKind.ErosionSlash, VfxTextureKind.SlashBrush,
                            i % 2 == 0 ? c1 : c2, _target + Vector3.up * ((i % 3) * 0.25f - 0.2f), _target,
                            Quaternion.Euler(i * 42f - 70f, i * 48f, i * 33f), new Vector3(0f, 360f, 0f),
                            Vector3.one * 0.65f, Vector3.one * (2.0f * _scale), Vector3.one * 2.4f, i * 0.06f, 0.34f, 2.9f);
                    AddAaaAccent(VfxMeshKind.ShockwaveTorus, VfxShaderKind.ShockwaveRing, VfxTextureKind.ImpactStar,
                        c2, tGround + Vector3.up * 0.25f, tGround + Vector3.up * 0.35f, Quaternion.identity, new Vector3(0f, 300f, 0f),
                        Vector3.one * 0.3f, Vector3.one * (2.5f * _scale), Vector3.one * (3.0f * _scale), 0.48f, 0.68f, 2.9f);
                    AddBurst(_target, c1, 46, 0.22f, 7.2f, 0.85f);
                    return true;

                case MagicArtEffectPattern.SeleneCelestialAuroraPillars:
                    for (int i = 0; i < 4; i++)
                    {
                        float a = i * 90f * Mathf.Deg2Rad;
                        Vector3 p = tGround + new Vector3(Mathf.Cos(a) * 1.25f * _scale, 0f, Mathf.Sin(a) * 1.25f * _scale);
                        AddBeam(p + Vector3.up * 3.4f, p, 8, 0f, 0.02f, 0.30f * _scale, 0.06f, false, i % 2 == 0 ? c1 : c2, i * 0.06f, 0.76f);
                    }
                    AddAaaAccent(VfxMeshKind.GroundDisc, VfxShaderKind.GroundRuneDecal, VfxTextureKind.AnuCircle,
                        c2, tGround + Vector3.up * 0.05f, tGround + Vector3.up * 0.05f, Quaternion.identity, new Vector3(0f, 160f, 0f),
                        Vector3.one * 0.5f, Vector3.one * (2.3f * _scale), Vector3.one * 2.6f, 0.04f, 0.88f, 2.7f);
                    return true;

                case MagicArtEffectPattern.NoxianAbyssalVoidRifts:
                    // 4 fendas entrópicas no solo + estilhaços violetas emergindo (ZERO cone!)
                    for (int i = 0; i < 4; i++)
                    {
                        float a = (i * 90f + 45f) * Mathf.Deg2Rad;
                        Vector3 p = tGround + new Vector3(Mathf.Cos(a) * 1.25f * _scale, 0.05f, Mathf.Sin(a) * 1.25f * _scale);
                        AddAaaAccent(VfxMeshKind.GroundDisc, VfxShaderKind.GroundRuneDecal, VfxTextureKind.SmokeDissolve,
                            c1, p, p, Quaternion.identity, new Vector3(0f, -260f, 0f),
                            Vector3.one * 0.35f, Vector3.one * (1.15f * _scale), Vector3.one * 1.35f, i * 0.07f, 0.74f, 2.6f);
                        AddAaaAccent(VfxMeshKind.ShardSpike, VfxShaderKind.ErosionSlash, VfxTextureKind.PierceStreak,
                            c2, p, p + Vector3.up * 0.85f, Quaternion.Euler(-14f, i * 90f, 0f), new Vector3(0f, 280f, 0f),
                            Vector3.one * 0.25f, new Vector3(0.45f, 1.1f, 0.45f) * _scale, Vector3.zero, i * 0.07f + 0.05f, 0.62f, 2.7f);
                    }
                    AddBurst(_target, c1, 34, 0.18f, 5.2f, 0.72f);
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
                    Vector3 mSky = tGround + new Vector3(1.1f, 3.45f, -1.1f);
                    AddAaaAccent(VfxMeshKind.MeteorRockFaceted, VfxShaderKind.EnergyFresnel, VfxTextureKind.VoronoiEnergy,
                        c2, mSky, tGround + Vector3.up * 0.2f, Quaternion.identity, new Vector3(240f, 360f, 180f),
                        Vector3.one * 0.48f, Vector3.one * Mathf.Min(1.4f, 0.85f * _scale), Vector3.zero, 0f, 0.46f, 2.9f);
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
                    AddAaaAccent(VfxMeshKind.MeteorRockFaceted, VfxShaderKind.EnergyFresnel, VfxTextureKind.FluidWisps,
                        c1, _caster, _target, Quaternion.identity, new Vector3(240f, 360f, 0f),
                        Vector3.one * 0.24f, Vector3.one * 0.34f, Vector3.zero, 0f, 0.38f, 2.5f, 1.25f);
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
                    // Rachaduras incandescentes no solo + detritos vulcânicos subindo (ZERO cone!)
                    AddAaaAccent(VfxMeshKind.GroundDisc, VfxShaderKind.GroundRuneDecal, VfxTextureKind.GroundCrack,
                        c1, tGround + Vector3.up * 0.04f, tGround + Vector3.up * 0.04f, Quaternion.identity, Vector3.zero,
                        Vector3.one * 0.45f, Vector3.one * (2.0f * _scale), Vector3.one * 2.3f, 0f, 0.80f, 2.7f);
                    for (int i = 0; i < 5; i++)
                    {
                        float a = i * 72f * Mathf.Deg2Rad;
                        Vector3 p = tGround + new Vector3(Mathf.Cos(a) * 0.85f * _scale, 0f, Mathf.Sin(a) * 0.85f * _scale);
                        AddAaaAccent(VfxMeshKind.ShardSpike, VfxShaderKind.EnergyFresnel, VfxTextureKind.GroundCrack,
                            i % 2 == 0 ? c1 : c2, p - Vector3.up * 0.25f, p + Vector3.up * 0.95f, Quaternion.Euler(-18f, i * 72f, 0f), Vector3.zero,
                            Vector3.one * 0.30f, new Vector3(0.45f, 1.15f, 0.45f) * _scale, Vector3.zero, i * 0.04f, 0.68f, 2.7f);
                    }
                    AddBurst(_target, c2, 34, 0.20f, 5.6f, 0.72f);
                    return true;

                case MagicArtEffectPattern.SpeciesAbyssalTidalSurge:
                    AddAaaAccent(VfxMeshKind.ShockwaveTorus, VfxShaderKind.ShockwaveRing, VfxTextureKind.CausticsFine,
                        c1, cGround + Vector3.up * 0.25f, tGround + _dirFlat * 0.8f + Vector3.up * 0.25f, Quaternion.identity, new Vector3(0f, 180f, 0f),
                        Vector3.one * 0.45f, Vector3.one * (2.0f * _scale), Vector3.one * 2.4f, 0f, 0.70f, 2.6f);
                    AddBurst(_target, c2, 30, 0.18f, 4.4f, 0.68f);
                    return true;

                case MagicArtEffectPattern.SpeciesVoidRiftLightning:
                    AddBeam(tGround + Vector3.up * 3.4f, tGround, 14, 0f, 0.28f, 0.32f * _scale, 0.07f, false, c1, 0f, 0.56f);
                    AddAaaAccent(VfxMeshKind.ShockwaveTorus, VfxShaderKind.ShockwaveRing, VfxTextureKind.LightningHeavy,
                        c2, tGround + Vector3.up * 0.22f, tGround + Vector3.up * 0.42f, Quaternion.identity, new Vector3(0f, -340f, 0f),
                        Vector3.one * 0.35f, Vector3.one * (1.9f * _scale), Vector3.one * 2.35f, 0.08f, 0.64f, 2.8f);
                    AddBurst(_target, c1, 34, 0.20f, 5.8f, 0.72f);
                    return true;

                // ==================== 23. RAIZ DO CLONE — SOL, VAZIO & ETERNO (21 PADRÕES 3D EXCLUSIVOS) ====================
                case MagicArtEffectPattern.CloneSolChamaAurora:
                    AddAaaAccent(VfxMeshKind.VoidSingularityOrb, VfxShaderKind.EnergyFresnel, VfxTextureKind.ImpactStar,
                        c1, _caster, _target, Quaternion.identity, new Vector3(320f, 440f, 0f),
                        Vector3.one * 0.18f, Vector3.one * (0.42f * _scale), Vector3.zero, 0f, 0.42f, 2.8f, 0.65f);
                    AddAaaAccent(VfxMeshKind.ShockwaveTorus, VfxShaderKind.ShockwaveRing, VfxTextureKind.ImpactStar,
                        c1, tGround + Vector3.up * 0.2f, tGround + Vector3.up * 0.25f, Quaternion.identity, new Vector3(0f, 260f, 0f),
                        Vector3.one * 0.3f, Vector3.one * (1.75f * _scale), Vector3.one * 2.1f, 0.36f, 0.52f, 2.7f);
                    AddBurst(_target, c2, 30, 0.18f, 4.8f, 0.68f);
                    return true;

                case MagicArtEffectPattern.CloneSolRaioHelio:
                    AddBeam(_caster + Vector3.up * 0.1f, _target + _dirFlat * 1.4f, 16, 0f, 0.16f, 0.30f * _scale, 0.06f, false, c1, 0f, 0.58f);
                    AddAaaAccent(VfxMeshKind.SlashArc, VfxShaderKind.ErosionSlash, VfxTextureKind.PierceStreak,
                        c2, _caster, _target, lookRot, new Vector3(0f, 0f, 320f),
                        Vector3.one * 0.45f, Vector3.one * (1.45f * _scale), Vector3.one * 1.75f, 0.04f, 0.52f, 2.8f);
                    AddBurst(_target, c1, 32, 0.18f, 5.2f, 0.66f);
                    return true;

                case MagicArtEffectPattern.CloneSolBencaoAlvorada:
                    AddBeam(cGround + Vector3.up * 3.4f, cGround, 14, 0f, 0.18f, 0.34f * _scale, 0.10f, false, c1, 0f, 0.70f);
                    AddAaaAccent(VfxMeshKind.GroundDisc, VfxShaderKind.GroundRuneDecal, VfxTextureKind.AnuCircle,
                        c2, cGround + Vector3.up * 0.05f, cGround + Vector3.up * 0.05f, Quaternion.identity, new Vector3(0f, 150f, 0f),
                        Vector3.one * 0.35f, Vector3.one * (1.75f * _scale), Vector3.one * 2.05f, 0.06f, 0.78f, 2.5f);
                    AddBurst(_caster, c2, 28, 0.16f, 3.2f, 0.76f);
                    return true;

                case MagicArtEffectPattern.CloneSolPilaresFogo:
                    for (int i = 0; i < 3; i++)
                    {
                        float a = i * 120f * Mathf.Deg2Rad;
                        Vector3 p = tGround + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (1.15f * _scale);
                        AddBeam(p + Vector3.up * 3.35f, p, 12, 0f, 0.20f, 0.28f * _scale, 0.07f, false, i % 2 == 0 ? c1 : c2, i * 0.10f, 0.56f);
                    }
                    AddAaaAccent(VfxMeshKind.GroundDisc, VfxShaderKind.GroundRuneDecal, VfxTextureKind.GroundCrack,
                        c1, tGround + Vector3.up * 0.05f, tGround + Vector3.up * 0.05f, Quaternion.identity, new Vector3(0f, 140f, 0f),
                        Vector3.one * 0.4f, Vector3.one * (2.1f * _scale), Vector3.one * 2.4f, 0.05f, 0.80f, 2.7f);
                    AddBurst(_target, c1, 36, 0.20f, 5.6f, 0.74f);
                    return true;

                case MagicArtEffectPattern.CloneSolMantoSolar:
                    AddAaaAccent(VfxMeshKind.ChronoRings, VfxShaderKind.EnergyFresnel, VfxTextureKind.AnuCircle,
                        c1, cGround + Vector3.up * 0.85f, cGround + Vector3.up * 1.05f, Quaternion.identity, new Vector3(0f, 260f, 0f),
                        Vector3.one * 0.45f, Vector3.one * (1.45f * _scale), Vector3.one * 1.65f, 0f, 0.82f, 2.6f);
                    AddTranslucentRibbonCoil(cGround, c2, 1.05f * _scale, 0.54f, 280f, 0.06f, 0.82f);
                    AddBurst(_caster, c1, 28, 0.16f, 3.8f, 0.74f);
                    return true;

                case MagicArtEffectPattern.CloneSolJulgamentoRadiante:
                    for (int i = 0; i < 3; i++)
                    {
                        AddAaaAccent(VfxMeshKind.SlashArc, VfxShaderKind.ErosionSlash, VfxTextureKind.ImpactStar,
                            i % 2 == 0 ? c1 : c2, cGround + Vector3.up * (0.45f + i * 0.22f), tGround + _dirFlat * 0.7f + Vector3.up * (0.45f + i * 0.22f),
                            lookRot * Quaternion.Euler(14f * (i - 1), 0f, 18f * (i - 1)), new Vector3(0f, 220f, 0f),
                            Vector3.one * 0.45f, Vector3.one * (1.75f * _scale), Vector3.one * 2.1f, i * 0.06f, 0.60f, 2.7f);
                    }
                    AddRing(tGround, Quaternion.identity, 28, 0.35f, 2.1f * _scale, 0.2f, 0.4f, 0.13f, 220f, c2, 0.12f, 0.64f);
                    AddBurst(_target, c2, 34, 0.18f, 5.4f, 0.70f);
                    return true;

                case MagicArtEffectPattern.CloneSolSupernovaEterna:
                    AddAaaAccent(VfxMeshKind.GroundDisc, VfxShaderKind.GroundRuneDecal, VfxTextureKind.AnuCircle,
                        c1, cGround + Vector3.up * 0.05f, cGround + Vector3.up * 0.05f, Quaternion.identity, new Vector3(0f, 200f, 0f),
                        Vector3.one * 0.4f, Vector3.one * (2.6f * _scale), Vector3.one * (3.0f * _scale), 0f, 0.92f, 2.8f);
                    AddAaaAccent(VfxMeshKind.ShockwaveTorus, VfxShaderKind.ShockwaveRing, VfxTextureKind.ShockwaveRing,
                        c2, cGround + Vector3.up * 0.22f, cGround + Vector3.up * 0.30f, Quaternion.identity, new Vector3(0f, -280f, 0f),
                        Vector3.one * 0.35f, Vector3.one * (2.6f * _scale), Vector3.one * (3.1f * _scale), 0.10f, 0.84f, 2.9f);
                    AddBurst(_caster, c1, 46, 0.22f, 7.0f, 0.90f);
                    return true;

                case MagicArtEffectPattern.CloneVazToqueEntropia:
                    // Arquétipo EntropyRiftPulse: anéis gravitacionais finos colapsando para o ponto + 4 estilhaços violetas!
                    AddAaaAccent(VfxMeshKind.ChronoRings, VfxShaderKind.EnergyFresnel, VfxTextureKind.VoronoiEnergy,
                        new Color(c1.r, c1.g, c1.b, 0.56f), _target + Vector3.up * 0.10f, _target + Vector3.up * 0.10f,
                        Quaternion.Euler(20f, 0f, -15f), new Vector3(0f, -380f, 0f),
                        Vector3.one * (1.45f * _scale), Vector3.one * 0.48f, Vector3.one * 0.18f, 0f, 0.62f, 2.5f);
                    for (int i = 0; i < 4; i++)
                    {
                        float a = (i * 90f + 22f) * Mathf.Deg2Rad;
                        Vector3 pFrom = _target + new Vector3(Mathf.Cos(a) * 1.15f * _scale, 0.18f, Mathf.Sin(a) * 1.15f * _scale);
                        AddAaaAccent(VfxMeshKind.ShardSpike, VfxShaderKind.ErosionSlash, VfxTextureKind.PierceStreak,
                            i % 2 == 0 ? c1 : c2, pFrom, _target, Quaternion.LookRotation(_target - pFrom) * Quaternion.Euler(90f, 0f, 0f),
                            new Vector3(0f, 0f, 520f), Vector3.one * 0.24f, Vector3.one * (0.48f * _scale), Vector3.zero, i * 0.04f, 0.42f, 2.6f);
                    }
                    AddAaaAccent(VfxMeshKind.GroundDisc, VfxShaderKind.GroundRuneDecal, VfxTextureKind.ShatterRing,
                        new Color(c1.r, c1.g, c1.b, 0.48f), tGround + Vector3.up * 0.04f, tGround + Vector3.up * 0.04f, Quaternion.identity, new Vector3(0f, -180f, 0f),
                        Vector3.one * (1.25f * _scale), Vector3.one * 0.65f, Vector3.one * 0.95f, 0.04f, 0.58f, 2.3f);
                    AddBurst(_target, c2, 22, 0.15f, 3.8f, 0.55f);
                    return true;

                case MagicArtEffectPattern.CloneVazNevoaVenenosa:
                    // Arquétipo ToxicSporeCloud: nuvem orgânica baixa esmeralda rente ao chão (0.2..1.5 m) + anel corrosivo (ZERO cone roxo gigante!)
                    AddAaaAccent(VfxMeshKind.GroundDisc, VfxShaderKind.GroundRuneDecal, VfxTextureKind.SmokeDissolve,
                        new Color(c1.r, c1.g, c1.b, 0.48f), tGround + Vector3.up * 0.04f, tGround + Vector3.up * 0.04f, Quaternion.identity, new Vector3(0f, 75f, 0f),
                        Vector3.one * 0.45f, Vector3.one * (1.85f * _scale), Vector3.one * 2.15f, 0f, 0.92f, 2.1f);
                    AddAaaAccent(VfxMeshKind.ShockwaveTorus, VfxShaderKind.ShockwaveRing, VfxTextureKind.FluidWisps,
                        new Color(c1.r, c1.g, c1.b, 0.38f), tGround + Vector3.up * 0.20f, tGround + Vector3.up * 0.58f, Quaternion.identity, new Vector3(0f, -110f, 0f),
                        new Vector3(0.45f, 0.22f, 0.45f), new Vector3(1.45f, 0.42f, 1.45f) * _scale, new Vector3(1.75f, 0.50f, 1.75f), 0.06f, 0.84f, 2.0f);
                    AddAaaAccent(VfxMeshKind.ShockwaveTorus, VfxShaderKind.ShockwaveRing, VfxTextureKind.SmokeDissolve,
                        new Color(c2.r, c2.g, c2.b, 0.30f), tGround + Vector3.up * 0.32f, tGround + Vector3.up * 0.82f, Quaternion.identity, new Vector3(0f, 85f, 0f),
                        new Vector3(0.35f, 0.20f, 0.35f), new Vector3(1.15f, 0.38f, 1.15f) * _scale, new Vector3(1.45f, 0.46f, 1.45f), 0.14f, 0.76f, 1.9f);
                    AddBurst(tGround + Vector3.up * 0.55f, c1, 28, 0.18f, 2.2f, 0.82f);
                    return true;

                case MagicArtEffectPattern.CloneVazInvocarEspectro:
                    // Arquétipo SpectralBladeFlurry: selo espectral no chão + 4 lâminas espectrais direcionais translúcidas (ZERO cone gigante!)
                    Vector3 summonPt = cGround + _dirFlat * 1.4f;
                    AddAaaAccent(VfxMeshKind.GroundDisc, VfxShaderKind.GroundRuneDecal, VfxTextureKind.AnuCircle,
                        new Color(c1.r, c1.g, c1.b, 0.54f), summonPt + Vector3.up * 0.04f, summonPt + Vector3.up * 0.04f, Quaternion.identity, new Vector3(0f, 180f, 0f),
                        Vector3.one * 0.35f, Vector3.one * (1.45f * _scale), Vector3.one * 1.65f, 0f, 0.84f, 2.4f);
                    for (int i = 0; i < 4; i++)
                    {
                        float yaw = i * 90f + 25f;
                        float pitch = (i % 2 == 0 ? 18f : -18f);
                        Vector3 slashCenter = summonPt + Vector3.up * (0.65f + i * 0.22f);
                        AddAaaAccent(VfxMeshKind.SlashArc, VfxShaderKind.ErosionSlash, VfxTextureKind.SlashBrush,
                            new Color((i % 2 == 0 ? c1 : c2).r, (i % 2 == 0 ? c1 : c2).g, (i % 2 == 0 ? c1 : c2).b, 0.62f),
                            slashCenter, slashCenter + Vector3.up * 0.18f, Quaternion.Euler(pitch, yaw, 28f * (i - 1.5f)), new Vector3(0f, 340f, 0f),
                            Vector3.one * 0.40f, Vector3.one * (1.15f * _scale), Vector3.one * 1.38f, i * 0.06f, 0.48f, 2.6f);
                    }
                    AddBurst(summonPt + Vector3.up * 0.9f, c2, 26, 0.16f, 3.8f, 0.72f);
                    return true;

                case MagicArtEffectPattern.CloneVazMaldicaoAbissal:
                    AddAaaAccent(VfxMeshKind.GroundDisc, VfxShaderKind.GroundRuneDecal, VfxTextureKind.AnuCircle,
                        c1, tGround + Vector3.up * 0.06f, tGround + Vector3.up * 0.06f, Quaternion.identity, new Vector3(0f, -190f, 0f),
                        Vector3.one * 0.35f, Vector3.one * (2.0f * _scale), Vector3.one * 2.35f, 0f, 0.82f, 2.6f);
                    AddBeam(_target, _caster, 12, 0.4f, 0.06f, 0.18f, 0.05f, true, c2, 0.14f, 0.56f);
                    AddBurst(_target, c2, 30, 0.18f, 4.4f, 0.70f);
                    return true;

                case MagicArtEffectPattern.CloneVazChuvaMeteoros:
                    for (int i = 0; i < 4; i++)
                    {
                        float a = i * 90f * Mathf.Deg2Rad;
                        Vector3 dst = tGround + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (1.25f * _scale);
                        AddAaaAccent(VfxMeshKind.MeteorRockFaceted, VfxShaderKind.EnergyFresnel, VfxTextureKind.SmokeDissolve,
                            i % 2 == 0 ? c1 : c2, dst + new Vector3(-1.2f, 3.4f, -0.9f), dst, Quaternion.identity, new Vector3(420f, 360f, 240f),
                            Vector3.one * 0.32f, Vector3.one * 0.46f, Vector3.zero, i * 0.09f, 0.46f, 2.8f);
                    }
                    AddAaaAccent(VfxMeshKind.ShockwaveTorus, VfxShaderKind.ShockwaveRing, VfxTextureKind.GroundCrack,
                        c1, tGround + Vector3.up * 0.1f, tGround + Vector3.up * 0.15f, Quaternion.identity, new Vector3(0f, 220f, 0f),
                        Vector3.one * 0.4f, Vector3.one * (2.2f * _scale), Vector3.one * 2.7f, 0.24f, 0.70f, 2.8f);
                    AddBurst(_target, c2, 38, 0.20f, 6.0f, 0.78f);
                    return true;

                case MagicArtEffectPattern.CloneVazBuracoNegro:
                    // Horizonte de eventos plano com anéis de astrolábio gravitacionais contra-rotativos (ZERO cone gigante!)
                    AddAaaAccent(VfxMeshKind.ChronoRings, VfxShaderKind.EnergyFresnel, VfxTextureKind.VoronoiEnergy,
                        new Color(c1.r, c1.g, c1.b, 0.58f), tGround + Vector3.up * 0.55f, tGround + Vector3.up * 0.45f, Quaternion.Euler(18f, 0f, 0f), new Vector3(0f, -420f, 0f),
                        Vector3.one * (1.85f * _scale), Vector3.one * (1.15f * _scale), Vector3.one * 0.35f, 0f, 0.86f, 2.7f);
                    AddAaaAccent(VfxMeshKind.GroundDisc, VfxShaderKind.GroundRuneDecal, VfxTextureKind.QuantumClock,
                        c2, tGround + Vector3.up * 0.05f, tGround + Vector3.up * 0.05f, Quaternion.identity, new Vector3(0f, 340f, 0f),
                        Vector3.one * (2.1f * _scale), Vector3.one * (1.35f * _scale), Vector3.one * 0.45f, 0.04f, 0.84f, 2.6f);
                    AddRing(tGround + Vector3.up * 0.35f, Quaternion.identity, 32, 2.3f * _scale, 0.25f, 0.35f, 0.35f, 0.14f, -380f, c2, 0.04f, 0.82f);
                    AddBurst(_target, c1, 36, 0.20f, 5.6f, 0.80f);
                    return true;

                case MagicArtEffectPattern.CloneVazColapsoApocalipse:
                    // Fissura abissal no solo + anéis gravitacionais colapsando + onda de choque controlada (ZERO cone gigante!)
                    AddAaaAccent(VfxMeshKind.GroundDisc, VfxShaderKind.GroundRuneDecal, VfxTextureKind.GroundCrack,
                        c1, tGround + Vector3.up * 0.05f, tGround + Vector3.up * 0.05f, Quaternion.identity, new Vector3(0f, -240f, 0f),
                        Vector3.one * 0.55f, Vector3.one * (2.5f * _scale), Vector3.one * (2.9f * _scale), 0f, 0.95f, 2.8f);
                    AddAaaAccent(VfxMeshKind.ChronoRings, VfxShaderKind.EnergyFresnel, VfxTextureKind.VoronoiEnergy,
                        new Color(c1.r, c1.g, c1.b, 0.56f), tGround + Vector3.up * 0.70f, tGround + Vector3.up * 0.45f, Quaternion.Euler(24f, 0f, -18f), new Vector3(0f, -440f, 0f),
                        Vector3.one * (2.0f * _scale), Vector3.one * (1.35f * _scale), Vector3.one * 0.45f, 0.04f, 0.88f, 2.8f);
                    AddAaaAccent(VfxMeshKind.ShockwaveTorus, VfxShaderKind.ShockwaveRing, VfxTextureKind.ShockwaveRing,
                        c2, tGround + Vector3.up * 0.22f, tGround + Vector3.up * 0.32f, Quaternion.identity, new Vector3(0f, 340f, 0f),
                        Vector3.one * 0.4f, Vector3.one * (2.6f * _scale), Vector3.one * (3.1f * _scale), 0.12f, 0.84f, 2.9f);
                    AddBurst(_target, c2, 46, 0.22f, 7.2f, 0.90f);
                    return true;

                case MagicArtEffectPattern.CloneEteLaminaCronos:
                    AddAaaAccent(VfxMeshKind.ShardSpike, VfxShaderKind.ErosionSlash, VfxTextureKind.PierceStreak,
                        c1, _caster, _target, lookRot * Quaternion.Euler(90f, 0f, -35f), new Vector3(0f, 0f, 720f),
                        Vector3.one * 0.35f, Vector3.one * (1.35f * _scale), Vector3.zero, 0f, 0.44f, 2.7f);
                    AddRing(_target, lookRot * Quaternion.Euler(90f, 0f, 0f), 20, 0.15f, 1.3f * _scale, 0f, 0f, 0.10f, 300f, c2, 0.14f, 0.42f);
                    AddBurst(_target, c1, 26, 0.16f, 4.4f, 0.58f);
                    return true;

                case MagicArtEffectPattern.CloneEtePulsoAceleracao:
                    AddRing(cGround, Quaternion.identity, 28, 0.3f, 2.0f * _scale, 0.15f, 1.6f, 0.11f, 420f, c1, 0f, 0.74f);
                    AddTranslucentRibbonCoil(cGround, c2, 1.05f * _scale, 0.54f, 380f, 0.06f, 0.72f);
                    AddBurst(_caster, c1, 28, 0.16f, 4.0f, 0.70f);
                    return true;

                case MagicArtEffectPattern.CloneEteCampoEstase:
                    AddAaaAccent(VfxMeshKind.ChronoRings, VfxShaderKind.EnergyFresnel, VfxTextureKind.QuantumClock,
                        c1, tGround + Vector3.up * 0.55f, tGround + Vector3.up * 0.55f, Quaternion.identity, new Vector3(0f, -140f, 0f),
                        Vector3.one * 0.35f, Vector3.one * (1.75f * _scale), Vector3.one * 2.0f, 0f, 0.86f, 2.6f);
                    AddRing(tGround + Vector3.up * 0.15f, Quaternion.identity, 30, 2.1f * _scale, 0.3f, 0.15f, 0.15f, 0.13f, -240f, c2, 0.08f, 0.78f);
                    AddBurst(_target, c2, 30, 0.18f, 4.2f, 0.76f);
                    return true;

                case MagicArtEffectPattern.CloneEteDobraRealidade:
                    // Onda psíquica-temporal horizontal + feixe de dobra espacial (ZERO cone!)
                    AddAaaAccent(VfxMeshKind.ShockwaveTorus, VfxShaderKind.ShockwaveRing, VfxTextureKind.PierceStreak,
                        c2, cGround + Vector3.up * 0.35f, cGround + Vector3.up * 1.15f, Quaternion.identity, new Vector3(0f, 420f, 0f),
                        Vector3.one * 0.45f, Vector3.one * (1.45f * _scale), Vector3.zero, 0f, 0.54f, 2.7f);
                    AddBeam(_caster, _target, 14, 0f, 0.14f, 0.24f * _scale, 0.05f, false, c1, 0f, 0.46f);
                    AddBurst(_target, c1, 32, 0.18f, 5.2f, 0.64f);
                    return true;

                case MagicArtEffectPattern.CloneEteFraturaEspaco:
                    AddBeam(_caster, _target + _dirFlat * 1.6f, 16, 0f, 0.20f, 0.32f * _scale, 0.07f, false, c1, 0f, 0.62f);
                    AddAaaAccent(VfxMeshKind.ShardSpike, VfxShaderKind.ErosionSlash, VfxTextureKind.LightningHeavy,
                        c2, _caster, _target, lookRot, new Vector3(0f, 0f, -440f),
                        Vector3.one * 0.45f, Vector3.one * (1.55f * _scale), Vector3.one * 1.9f, 0.14f, 0.60f, 2.8f);
                    AddBurst(_target, c2, 36, 0.20f, 5.8f, 0.72f);
                    return true;

                case MagicArtEffectPattern.CloneEteReversaoQuantica:
                    AddTranslucentRibbonCoil(cGround, c1, 1.05f * _scale, 0.56f, -380f, 0f, 0.82f);
                    AddAaaAccent(VfxMeshKind.GroundDisc, VfxShaderKind.GroundRuneDecal, VfxTextureKind.QuantumClock,
                        c2, cGround + Vector3.up * 0.05f, cGround + Vector3.up * 0.05f, Quaternion.identity, new Vector3(0f, -240f, 0f),
                        Vector3.one * 1.75f, Vector3.one * (1.25f * _scale), Vector3.one * 1.85f, 0.06f, 0.80f, 2.6f);
                    AddBurst(_caster, c2, 30, 0.18f, 4.0f, 0.78f);
                    return true;

                case MagicArtEffectPattern.CloneEteJuizoEternidade:
                    AddAaaAccent(VfxMeshKind.GroundDisc, VfxShaderKind.GroundRuneDecal, VfxTextureKind.QuantumClock,
                        c1, cGround + Vector3.up * 0.05f, cGround + Vector3.up * 0.05f, Quaternion.identity, new Vector3(0f, -280f, 0f),
                        Vector3.one * 0.45f, Vector3.one * (2.6f * _scale), Vector3.one * (3.0f * _scale), 0f, 0.94f, 2.8f);
                    AddAaaAccent(VfxMeshKind.ShockwaveTorus, VfxShaderKind.ShockwaveRing, VfxTextureKind.ShockwaveRing,
                        c2, cGround + Vector3.up * 0.30f, cGround + Vector3.up * 0.38f, Quaternion.identity, new Vector3(0f, 320f, 0f),
                        Vector3.one * 0.4f, Vector3.one * (2.6f * _scale), Vector3.one * (3.1f * _scale), 0.12f, 0.88f, 2.9f);
                    AddBurst(_caster, c2, 46, 0.22f, 7.2f, 0.92f);
                    return true;

                default:
                    return false;
            }
        }

        // ==================== CONSTRUTOR DIRETO DOS 12 ARQUÉTIPOS AAA ====================

        /// <summary>
        /// Constrói diretamente qualquer um dos 12 arquétipos visuais AAA (zero cone invertido, altura <= 3.6 m).
        /// </summary>
        public void BuildArchetypeSignature(
            SkillVfxArchetype archetype,
            Vector3 casterPos,
            Vector3 targetPos,
            Color primary,
            Color secondary,
            float scale = 1f)
        {
            _resolvedArchetype = archetype;
            _caster = casterPos + Vector3.up * 0.95f;
            _target = targetPos + Vector3.up * 0.95f;
            Vector3 diff = targetPos - casterPos;
            diff.y = 0f;
            _dirFlat = diff.sqrMagnitude > 0.001f ? diff.normalized : Vector3.forward;
            _rightFlat = Vector3.Cross(Vector3.up, _dirFlat).normalized;
            _scale = Mathf.Clamp(scale, 0.65f, 1.55f);

            Vector3 tGround = SnapToGround(targetPos, out _tGroundNormal);
            Vector3 cGround = SnapToGround(casterPos, out _cGroundNormal);
            _tGroundBase = tGround;
            _cGroundBase = cGround;
            Quaternion lookRot = VfxGroundAlign.SwingFrame(_dirFlat);
            Quaternion groundTilt = VfxGroundAlign.Tilt(_tGroundNormal);

            switch (archetype)
            {
                case SkillVfxArchetype.CrescentSlashArc:
                    AddAaaAccent(VfxMeshKind.SlashArc, VfxShaderKind.ErosionSlash, VfxTextureKind.SlashBrush,
                        primary, _target, _target, lookRot * Quaternion.Euler(10f, 0f, -14f), new Vector3(0f, 340f, 0f),
                        Vector3.one * 0.62f, Vector3.one * (1.22f * _scale), Vector3.one * (1.38f * _scale), 0f, 0.34f, 2.5f);
                    AddBurst(_target, secondary, 16, 0.13f, 4.8f, 0.42f);
                    break;

                case SkillVfxArchetype.ToxicSporeCloud:
                    AddAaaAccent(VfxMeshKind.GroundDisc, VfxShaderKind.GroundRuneDecal, VfxTextureKind.SmokeDissolve,
                        new Color(primary.r, primary.g, primary.b, 0.44f), tGround + Vector3.up * 0.04f, tGround + Vector3.up * 0.04f,
                        groundTilt, new Vector3(0f, 65f, 0f),
                        Vector3.one * 0.42f, Vector3.one * (1.65f * _scale), Vector3.one * (1.90f * _scale), 0f, 0.88f, 2.0f);
                    AddAaaAccent(VfxMeshKind.ShockwaveTorus, VfxShaderKind.ShockwaveRing, VfxTextureKind.FluidWisps,
                        new Color(secondary.r, secondary.g, secondary.b, 0.38f), tGround + Vector3.up * 0.22f, tGround + Vector3.up * 0.62f,
                        groundTilt, new Vector3(0f, -95f, 0f),
                        new Vector3(0.4f, 0.20f, 0.4f), new Vector3(1.25f, 0.36f, 1.25f) * _scale, new Vector3(1.50f, 0.42f, 1.50f), 0.06f, 0.80f, 1.9f);
                    AddBurst(tGround + Vector3.up * 0.45f, primary, 22, 0.18f, 1.6f, 0.85f);
                    break;

                case SkillVfxArchetype.EntropyRiftPulse:
                    AddAaaAccent(VfxMeshKind.ChronoRings, VfxShaderKind.EnergyFresnel, VfxTextureKind.VoronoiEnergy,
                        new Color(primary.r, primary.g, primary.b, 0.56f), _target, _target,
                        Quaternion.Euler(22f, 0f, -16f), new Vector3(0f, -380f, 0f),
                        Vector3.one * (1.40f * _scale), Vector3.one * 0.45f, Vector3.one * 0.16f, 0f, 0.64f, 2.5f);
                    for (int i = 0; i < 4; i++)
                    {
                        float a = i * 90f * Mathf.Deg2Rad;
                        Vector3 from = _target + new Vector3(Mathf.Cos(a) * 1.15f * _scale, 0.15f, Mathf.Sin(a) * 1.15f * _scale);
                        AddAaaAccent(VfxMeshKind.ShardSpike, VfxShaderKind.ErosionSlash, VfxTextureKind.PierceStreak,
                            i % 2 == 0 ? primary : secondary, from, _target, Quaternion.LookRotation(_target - from) * Quaternion.Euler(90f, 0f, 0f),
                            new Vector3(0f, 0f, 480f), Vector3.one * 0.22f, Vector3.one * 0.44f, Vector3.zero, i * 0.04f, 0.42f, 2.5f);
                    }
                    break;

                case SkillVfxArchetype.SpectralBladeFlurry:
                    for (int i = 0; i < 4; i++)
                    {
                        float yaw = i * 90f + 20f;
                        float pitch = i % 2 == 0 ? 18f : -18f;
                        Vector3 at = _target + Vector3.up * ((i - 1.5f) * 0.16f);
                        AddAaaAccent(VfxMeshKind.SlashArc, VfxShaderKind.ErosionSlash, VfxTextureKind.SlashBrush,
                            new Color((i % 2 == 0 ? primary : secondary).r, (i % 2 == 0 ? primary : secondary).g, (i % 2 == 0 ? primary : secondary).b, 0.60f),
                            at, at, Quaternion.Euler(pitch, yaw, 25f * (i - 1.5f)), new Vector3(0f, 340f, 0f),
                            Vector3.one * 0.42f, Vector3.one * (1.10f * _scale), Vector3.one * 1.32f, i * 0.05f, 0.40f, 2.6f);
                    }
                    AddBurst(_target, secondary, 18, 0.14f, 4.4f, 0.50f);
                    break;

                case SkillVfxArchetype.AlchemicalCapsuleBurst:
                    AddAaaAccent(VfxMeshKind.AlchemicalVial, VfxShaderKind.EnergyFresnel, VfxTextureKind.CausticsFine,
                        primary, _caster, _target, lookRot, new Vector3(460f, 240f, 320f),
                        Vector3.one * 0.34f, Vector3.one * 0.46f, Vector3.zero, 0f, 0.30f, 2.5f, 1.15f);
                    AddAaaAccent(VfxMeshKind.GroundDisc, VfxShaderKind.GroundRuneDecal, VfxTextureKind.CausticsFine,
                        new Color(primary.r, primary.g, primary.b, 0.54f), tGround + Vector3.up * 0.04f, tGround + Vector3.up * 0.04f,
                        groundTilt, new Vector3(0f, 120f, 0f),
                        Vector3.one * 0.28f, Vector3.one * (1.40f * _scale), Vector3.one * 1.65f, 0.26f, 0.68f, 2.3f);
                    AddAaaAccent(VfxMeshKind.ShockwaveTorus, VfxShaderKind.ShockwaveRing, VfxTextureKind.FluidWisps,
                        secondary, tGround + Vector3.up * 0.16f, tGround + Vector3.up * 0.36f, groundTilt, new Vector3(0f, -180f, 0f),
                        Vector3.one * 0.22f, Vector3.one * (1.10f * _scale), Vector3.one * 1.40f, 0.28f, 0.50f, 2.3f);
                    AddBurst(_target, secondary, 24, 0.15f, 3.1f, 0.64f);
                    break;

                case SkillVfxArchetype.SolarLanceBeam:
                    AddAaaAccent(VfxMeshKind.BeamTube, VfxShaderKind.ErosionSlash, VfxTextureKind.PierceStreak,
                        primary, tGround + Vector3.up * 3.35f, tGround + Vector3.up * 3.35f,
                        Quaternion.LookRotation(Vector3.down, Vector3.forward), new Vector3(0f, 0f, 200f),
                        new Vector3(0.28f, 0.28f, 3.35f), new Vector3(0.46f, 0.46f, 3.35f), new Vector3(0.10f, 0.10f, 3.35f), 0f, 0.48f, 2.8f);
                    AddAaaAccent(VfxMeshKind.ShockwaveTorus, VfxShaderKind.ShockwaveRing, VfxTextureKind.ImpactStar,
                        secondary, tGround + Vector3.up * 0.12f, tGround + Vector3.up * 0.18f, groundTilt, new Vector3(0f, 180f, 0f),
                        Vector3.one * 0.25f, Vector3.one * (1.45f * _scale), Vector3.one * 1.85f, 0.08f, 0.50f, 2.7f);
                    AddBurst(tGround + Vector3.up * 0.35f, secondary, 18, 0.16f, 3.2f, 0.58f);
                    break;

                case SkillVfxArchetype.SeismicGroundFissure:
                    AddAaaAccent(VfxMeshKind.GroundDisc, VfxShaderKind.GroundRuneDecal, VfxTextureKind.GroundCrack,
                        primary, tGround + Vector3.up * 0.04f, tGround + Vector3.up * 0.04f, groundTilt, Vector3.zero,
                        Vector3.one * 0.42f, Vector3.one * (1.95f * _scale), Vector3.one * 2.25f, 0f, 0.85f, 2.5f);
                    for (int i = 0; i < 5; i++)
                    {
                        float a = i * 72f * Mathf.Deg2Rad;
                        Vector3 p = tGround + new Vector3(Mathf.Cos(a) * 0.85f * _scale, 0f, Mathf.Sin(a) * 0.85f * _scale);
                        AddAaaAccent(VfxMeshKind.ShardSpike, VfxShaderKind.EnergyFresnel, VfxTextureKind.GroundCrack,
                            i % 2 == 0 ? primary : secondary, p - Vector3.up * 0.20f, p + Vector3.up * 0.72f,
                            Quaternion.Euler(-20f, i * 72f, 0f), Vector3.zero,
                            Vector3.one * 0.28f, new Vector3(0.42f, 0.95f, 0.42f) * _scale, Vector3.zero, i * 0.04f, 0.64f, 2.5f);
                    }
                    AddBurst(tGround + Vector3.up * 0.35f, secondary, 22, 0.16f, 4.0f, 0.65f);
                    break;

                case SkillVfxArchetype.PlasmaArcLightning:
                    AddBeam(_caster, _target, 12, 0.12f, 0.24f, 0.18f * _scale, 0.04f, false, primary, 0f, 0.38f);
                    AddBeam(_caster + _rightFlat * 0.22f, _target - _rightFlat * 0.18f, 10, -0.10f, 0.28f, 0.12f * _scale, 0.03f, false, secondary, 0.04f, 0.34f);
                    AddAaaAccent(VfxMeshKind.ShockwaveTorus, VfxShaderKind.ShockwaveRing, VfxTextureKind.LightningArc,
                        secondary, _target, _target, lookRot * Quaternion.Euler(90f, 0f, 0f), new Vector3(0f, 0f, 320f),
                        Vector3.one * 0.22f, Vector3.one * (1.20f * _scale), Vector3.one * 1.55f, 0.06f, 0.38f, 2.8f);
                    AddBurst(_target, primary, 20, 0.14f, 5.2f, 0.45f);
                    break;

                case SkillVfxArchetype.ChronoAstrolabeRing:
                    AddAaaAccent(VfxMeshKind.GroundDisc, VfxShaderKind.GroundRuneDecal, VfxTextureKind.QuantumClock,
                        primary, tGround + Vector3.up * 0.05f, tGround + Vector3.up * 0.05f, groundTilt, new Vector3(0f, -140f, 0f),
                        Vector3.one * 0.45f, Vector3.one * (1.65f * _scale), Vector3.one * 1.85f, 0f, 0.85f, 2.4f);
                    AddAaaAccent(VfxMeshKind.ChronoRings, VfxShaderKind.EnergyFresnel, VfxTextureKind.QuantumClock,
                        secondary, tGround + Vector3.up * 0.55f, tGround + Vector3.up * 0.65f, Quaternion.identity, new Vector3(0f, 210f, 0f),
                        Vector3.one * 0.42f, Vector3.one * (1.20f * _scale), Vector3.one * 1.35f, 0.06f, 0.80f, 2.4f);
                    AddBurst(_target, primary, 16, 0.14f, 2.0f, 0.72f);
                    break;

                case SkillVfxArchetype.PsionicMindWave:
                    for (int i = 0; i < 2; i++)
                    {
                        AddAaaAccent(VfxMeshKind.ShockwaveTorus, VfxShaderKind.ShockwaveRing, VfxTextureKind.CausticsFine,
                            new Color((i == 0 ? primary : secondary).r, (i == 0 ? primary : secondary).g, (i == 0 ? primary : secondary).b, 0.48f),
                            tGround + Vector3.up * (0.45f + i * 0.45f), tGround + Vector3.up * (0.55f + i * 0.45f),
                            groundTilt, new Vector3(0f, i == 0 ? 180f : -180f, 0f),
                            Vector3.one * 0.28f, Vector3.one * ((1.45f + i * 0.25f) * _scale), Vector3.one * (1.95f * _scale), i * 0.08f, 0.64f, 2.3f);
                    }
                    AddAaaAccent(VfxMeshKind.GroundDisc, VfxShaderKind.ShockwaveRing, VfxTextureKind.ImpactStar,
                        new Color(secondary.r, secondary.g, secondary.b, 0.46f), _target + Vector3.up * 0.2f, _target + Vector3.up * 0.2f,
                        lookRot * Quaternion.Euler(90f, 0f, 0f), new Vector3(0f, 0f, 160f),
                        Vector3.one * 0.22f, Vector3.one * (0.90f * _scale), Vector3.one * 1.15f, 0.04f, 0.56f, 2.3f);
                    break;

                case SkillVfxArchetype.OrbitalStrikeReticle:
                    AddAaaAccent(VfxMeshKind.GroundDisc, VfxShaderKind.GroundRuneDecal, VfxTextureKind.QuantumClock,
                        primary, tGround + Vector3.up * 0.04f, tGround + Vector3.up * 0.04f, groundTilt, new Vector3(0f, 160f, 0f),
                        Vector3.one * 0.55f, Vector3.one * (1.85f * _scale), Vector3.one * 2.05f, 0f, 0.72f, 2.6f);
                    AddAaaAccent(VfxMeshKind.BeamTube, VfxShaderKind.ErosionSlash, VfxTextureKind.PierceStreak,
                        secondary, tGround + Vector3.up * 3.45f, tGround + Vector3.up * 3.45f,
                        Quaternion.LookRotation(Vector3.down, Vector3.forward), new Vector3(0f, 0f, 380f),
                        new Vector3(0.28f, 0.28f, 3.45f), new Vector3(0.48f, 0.48f, 3.45f), new Vector3(0.10f, 0.10f, 3.45f), 0.10f, 0.44f, 2.8f);
                    AddAaaAccent(VfxMeshKind.ShockwaveTorus, VfxShaderKind.ShockwaveRing, VfxTextureKind.ShockwaveRing,
                        primary, tGround + Vector3.up * 0.14f, tGround + Vector3.up * 0.22f, groundTilt, new Vector3(0f, -220f, 0f),
                        Vector3.one * 0.30f, Vector3.one * (1.90f * _scale), Vector3.one * 2.35f, 0.16f, 0.54f, 2.8f);
                    AddBurst(tGround + Vector3.up * 0.35f, secondary, 22, 0.16f, 4.8f, 0.62f);
                    break;

                case SkillVfxArchetype.AetherSanctuaryBloom:
                    AddAaaAccent(VfxMeshKind.GroundDisc, VfxShaderKind.GroundRuneDecal, VfxTextureKind.AnuCircle,
                        new Color(primary.r, primary.g, primary.b, 0.42f), tGround + Vector3.up * 0.04f, tGround + Vector3.up * 0.04f,
                        groundTilt, new Vector3(0f, 85f, 0f),
                        Vector3.one * 0.40f, Vector3.one * (1.60f * _scale), Vector3.one * 1.85f, 0f, 0.90f, 2.1f);
                    AddTranslucentRibbonCoil(tGround, secondary, 0.85f * _scale, 0.52f, 165f, 0.06f, 0.86f);
                    AddBurst(tGround + Vector3.up * 0.55f, primary, 20, 0.15f, 1.8f, 0.90f);
                    break;
            }

            SanitizeAntiTornadoAndScaleLimits();
        }

        // ==================== SANITIZADOR GLOBAL ANTI-TORNADINHO & TETO DE ESCALA ====================

        /// <summary>
        /// Varre TODOS os meshes em pool, hélices (<c>_helices</c>) e feixes verticais (<c>_beams</c>) desta coreografia
        /// (inclusive os vindos da partial base) garantindo:
        /// 1) ZERO malhas VortexFunnel (cone invertido gigante) chegam à tela — qualquer ocorrência vira fita espiral translúcida baixa com shader <c>SkillEnergyRibbon</c>;
        /// 2) Cálculo exato de extensão vertical/horizontal no espaço do mundo considerando <c>MeshAxis.localRotation</c> e <c>BaseRot</c>
        ///    (sem achatar <c>ChronoRings</c>/<c>ShockwaveTorus</c>/<c>DomeHemi</c>/<c>SlashArc</c> e contendo <c>BeamTube</c> verticais <= 3.6 m);
        /// 3) Nenhuma hélice <c>LineRenderer</c> mantém perfil de funil alargado (<c>RadiusTop &lt;= RadiusBottom * 1.10</c>) ou altura &gt; 3.6 m.
        /// </summary>
        public void SanitizeAntiTornadoAndScaleLimits(string skillId = null)
        {
            _antiTornadoSanitized = true;
            if (!string.IsNullOrEmpty(skillId))
                _resolvedArchetype = SkillVfxArchetypeCatalog.ResolveForSkill(skillId);

            var archetypeSpec = SkillVfxArchetypeCatalog.GetSpec(_resolvedArchetype);
            float maxHeight = Mathf.Min(SkillVfxArchetypeCatalog.StandardImpactMaxHeightMeters,
                Mathf.Max(archetypeSpec.MaxHeightMeters, 2.2f));
            float maxHorizontalDiam = Mathf.Min(SkillVfxArchetypeCatalog.StandardImpactMaxRadiusMeters * 2f, 6.8f);

            Mesh bannedFunnel = VfxObjectPoolAndLibrary.GetMesh(VfxMeshKind.VortexFunnel);
            Mesh replacementRibbon = VfxObjectPoolAndLibrary.GetMesh(VfxMeshKind.RibbonSpiral);

            // 1. Sanitização de todos os meshes em pool
            for (int i = 0; i < _pooledMeshes.Count; i++)
            {
                var pm = _pooledMeshes[i];
                if (pm.Node == null || pm.Node.Mf == null) continue;

                Mesh m = pm.Node.Mf.sharedMesh;
                Transform axis = pm.Node.Tr != null ? pm.Node.Tr.Find("MeshAxis") : null;
                bool isBannedCone = m != null && (m == bannedFunnel || SkillVfxArchetypeCatalog.IsConeOrTornadoMeshBanned(m.name));
                if (isBannedCone)
                {
                    if (replacementRibbon != null)
                    {
                        pm.Node.Mf.sharedMesh = replacementRibbon;
                        if (axis != null) axis.localRotation = VfxMeshBasis.CorrectionRotation(VfxMeshKind.RibbonSpiral);
                        m = replacementRibbon;
                    }
                    TryBindEnergyRibbonMaterial(pm.Node);
                    pm.StartScale = ClampSpiralScale(pm.StartScale);
                    pm.MidScale = ClampSpiralScale(pm.MidScale);
                    pm.EndScale = ClampSpiralScale(pm.EndScale);
                    pm.Color = new Color(pm.Color.r, pm.Color.g, pm.Color.b, Mathf.Min(pm.Color.a, 0.44f));
                    pm.EmissionPower = Mathf.Min(pm.EmissionPower, 2.2f);
                    pm.FresnelPower = Mathf.Max(pm.FresnelPower, 3.2f);
                }

                // Teto rígido de altura e largura reais no espaço do mundo considerando MeshAxis + BaseRot
                if (m != null)
                {
                    Quaternion axisRot = ResolveMeshAxisRotation(axis, m);
                    Vector3 localSize = RotateAbsExtent(axisRot, m.bounds.size);
                    bool isVerticalForward = Mathf.Abs((pm.BaseRot * Vector3.forward).y) > 0.65f;
                    bool isDownwardBeam = isVerticalForward && (pm.BaseRot * Vector3.forward).y < -0.65f;
                    float origVerticalSpan = isDownwardBeam ? Mathf.Abs(pm.MidScale.z) * localSize.z : 0f;

                    pm.StartScale = ClampScaleToWorldBounds(pm.StartScale, localSize, pm.BaseRot, isVerticalForward, maxHorizontalDiam, maxHeight);
                    pm.MidScale = ClampScaleToWorldBounds(pm.MidScale, localSize, pm.BaseRot, isVerticalForward, maxHorizontalDiam, maxHeight);
                    pm.EndScale = ClampScaleToWorldBounds(pm.EndScale, localSize, pm.BaseRot, isVerticalForward, maxHorizontalDiam, maxHeight);

                    // Feixe vertical descendo do céu (ex.: BeamTube com LookRotation(down)): mantém a base no solo em qualquer altitude
                    if (isDownwardBeam && origVerticalSpan > maxHeight + 0.01f)
                    {
                        float newSpan = Mathf.Abs(pm.MidScale.z) * localSize.z;
                        float dropDelta = origVerticalSpan - newSpan;
                        pm.StartPos.y -= dropDelta;
                        pm.EndPos.y -= dropDelta;
                    }
                }

                pm.EmissionPower = Mathf.Min(pm.EmissionPower, SkillVfxArchetypeCatalog.MaxControlledEmissionPower);
                if (pm.Color.a > SkillVfxArchetypeCatalog.MaxSkillMeshAlpha)
                    pm.Color = new Color(pm.Color.r, pm.Color.g, pm.Color.b, SkillVfxArchetypeCatalog.MaxSkillMeshAlpha);
                if (pm.ShaderKind == VfxShaderKind.EnergyFresnel && pm.FresnelPower <= 0f)
                    pm.FresnelPower = 2.8f;

                _pooledMeshes[i] = pm;
            }

            // 2. Sanitização de todas as hélices LineRenderer (_helices): elimina funis invertidos e altura > maxHeight
            float maxHelixR = SkillVfxArchetypeCatalog.StandardImpactMaxRadiusMeters * 0.72f;
            for (int i = 0; i < _helices.Count; i++)
            {
                var h = _helices[i];
                h.Height = Mathf.Min(h.Height, maxHeight);
                h.RadiusBottom = Mathf.Min(h.RadiusBottom, maxHelixR);
                h.RadiusTop = Mathf.Min(h.RadiusTop, Mathf.Min(maxHelixR, Mathf.Max(0.15f, h.RadiusBottom * 1.10f)));
                h.BaseColor = new Color(h.BaseColor.r, h.BaseColor.g, h.BaseColor.b,
                    Mathf.Min(h.BaseColor.a <= 0f ? 0.48f : h.BaseColor.a, 0.48f));
                _helices[i] = h;
            }

            // 3. Sanitização de feixes verticais LineRenderer (_beams) acima do teto vertical
            for (int i = 0; i < _beams.Count; i++)
            {
                var b = _beams[i];
                float dy = Mathf.Abs(b.PointA.y - b.PointB.y);
                if (dy > maxHeight)
                {
                    if (b.PointA.y > b.PointB.y)
                        b.PointA.y = b.PointB.y + maxHeight;
                    else
                        b.PointB.y = b.PointA.y + maxHeight;
                    _beams[i] = b;
                }
            }
        }

        private static Quaternion ResolveMeshAxisRotation(Transform axis, Mesh mesh)
        {
            if (axis != null)
                return axis.localRotation;
            if (mesh != null && !string.IsNullOrEmpty(mesh.name))
            {
                string n = mesh.name.ToLowerInvariant();
                // Native Unity Y-up procedural fallback meshes and all 12 new sculpted AAA meshes
                // MUST resolve BEFORE legacy Z-up substring matches (e.g. "ribbon")!
                if (n.StartsWith("fallback_"))
                    return Quaternion.identity;
                if (n.Contains("rune_cast") || n.Contains("alchemical_vial") || n.Contains("meteor_rock") ||
                    n.Contains("crescent_wave") || n.Contains("hex_barrier") || n.Contains("crystal_pillar") ||
                    n.Contains("void_singularity") || n.Contains("spectral_wing") ||
                    n.Contains("chain_lightning") || n.Contains("chainlightning") ||
                    n.Contains("petal_lotus") || n.Contains("wormhole_portal") || n.Contains("refractive_prism"))
                    return Quaternion.identity;
                if (n.Contains("beam_tube") || n.Contains("slash_arc") || n.Contains("slash_double"))
                    return Quaternion.Euler(90f, 0f, 0f);
                if (n.Contains("ribbon") || n.Contains("vortex") || n.Contains("dome") ||
                    n.Contains("shockwave") || n.Contains("shard") || n.Contains("chrono") || n.Contains("ground_disc"))
                    return Quaternion.Euler(-90f, 0f, 0f);
            }
            return Quaternion.identity;
        }

        /// <summary>Extensão exata de uma caixa AABB <paramref name="size"/> após rotação <paramref name="rot"/>.</summary>
        private static Vector3 RotateAbsExtent(Quaternion rot, Vector3 size)
        {
            Vector3 ax = rot * Vector3.right;
            Vector3 ay = rot * Vector3.up;
            Vector3 az = rot * Vector3.forward;
            return new Vector3(
                Mathf.Abs(ax.x) * size.x + Mathf.Abs(ay.x) * size.y + Mathf.Abs(az.x) * size.z,
                Mathf.Abs(ax.y) * size.x + Mathf.Abs(ay.y) * size.y + Mathf.Abs(az.y) * size.z,
                Mathf.Abs(ax.z) * size.x + Mathf.Abs(ay.z) * size.y + Mathf.Abs(az.z) * size.z);
        }

        private static Vector3 ComputeWorldExtent(Vector3 localSize, Quaternion baseRot, Vector3 scale)
        {
            Vector3 scaled = new Vector3(
                localSize.x * Mathf.Abs(scale.x),
                localSize.y * Mathf.Abs(scale.y),
                localSize.z * Mathf.Abs(scale.z));
            return RotateAbsExtent(baseRot, scaled);
        }

        private static Vector3 ClampScaleToWorldBounds(
            Vector3 scale,
            Vector3 localSize,
            Quaternion baseRot,
            bool isVerticalForward,
            float maxHorizontalDiam,
            float maxHeight)
        {
            Vector3 s = new Vector3(Mathf.Max(0f, scale.x), Mathf.Max(0f, scale.y), Mathf.Max(0f, scale.z));

            if (isVerticalForward)
            {
                // Eixo local +Z é a altura real no mundo (ex.: BeamTube descendo do céu com LookRotation(down))
                if (localSize.z > 0.05f)
                    s.z = Mathf.Min(s.z, maxHeight / localSize.z);
                if (localSize.x > 0.05f)
                    s.x = Mathf.Min(s.x, maxHorizontalDiam / localSize.x);
                if (localSize.y > 0.05f)
                    s.y = Mathf.Min(s.y, maxHorizontalDiam / localSize.y);
            }
            else
            {
                // Eixo local +Y é a altura real (Z-up após -90° X tem altura em localSize.y, nunca confundida com o diâmetro!)
                if (localSize.y > 0.05f)
                    s.y = Mathf.Min(s.y, maxHeight / localSize.y);
                if (localSize.x > 0.05f)
                    s.x = Mathf.Min(s.x, maxHorizontalDiam / localSize.x);
                if (localSize.z > 0.05f)
                    s.z = Mathf.Min(s.z, maxHorizontalDiam / localSize.z);
            }

            // Garantia final para rotações inclinadas arbitrárias: altura real no mundo jamais excede maxHeight
            Vector3 world = ComputeWorldExtent(localSize, baseRot, s);
            if (world.y > maxHeight + 0.001f)
            {
                float ratio = maxHeight / world.y;
                s *= ratio;
            }
            return s;
        }

        /// <summary>Auditoria EditMode: retorna true se qualquer nó em pool usar a malha banida VortexFunnel.</summary>
        public bool ContainsBannedFunnelMeshForTests()
        {
            Mesh banned = VfxObjectPoolAndLibrary.GetMesh(VfxMeshKind.VortexFunnel);
            for (int i = 0; i < _pooledMeshes.Count; i++)
            {
                var node = _pooledMeshes[i].Node;
                if (node == null || node.Mf == null || node.Mf.sharedMesh == null) continue;
                var m = node.Mf.sharedMesh;
                if (m == banned || SkillVfxArchetypeCatalog.IsConeOrTornadoMeshBanned(m.name))
                    return true;
            }
            return false;
        }

        /// <summary>Auditoria EditMode: maior extensão vertical REAL no espaço do mundo (m) entre todos os meshes (considerando MeshAxis + BaseRot).</summary>
        public float GetMaxPooledMeshVerticalExtentForTests()
        {
            float maxH = 0f;
            for (int i = 0; i < _pooledMeshes.Count; i++)
            {
                var pm = _pooledMeshes[i];
                if (pm.Node == null || pm.Node.Mf == null || pm.Node.Mf.sharedMesh == null) continue;
                var m = pm.Node.Mf.sharedMesh;
                Transform axis = pm.Node.Tr != null ? pm.Node.Tr.Find("MeshAxis") : null;
                Quaternion axisRot = ResolveMeshAxisRotation(axis, m);
                Vector3 localSize = RotateAbsExtent(axisRot, m.bounds.size);
                float h0 = ComputeWorldExtent(localSize, pm.BaseRot, pm.StartScale).y;
                float h1 = ComputeWorldExtent(localSize, pm.BaseRot, pm.MidScale).y;
                float h2 = ComputeWorldExtent(localSize, pm.BaseRot, pm.EndScale).y;
                maxH = Mathf.Max(maxH, Mathf.Max(h0, Mathf.Max(h1, h2)));
            }
            return maxH;
        }

        /// <summary>Auditoria EditMode: maior altura entre as hélices LineRenderer (<c>_helices</c>).</summary>
        public float GetMaxHelixHeightForTests()
        {
            float maxH = 0f;
            for (int i = 0; i < _helices.Count; i++)
                maxH = Mathf.Max(maxH, _helices[i].Height);
            return maxH;
        }

        /// <summary>Auditoria EditMode: retorna true se alguma hélice LineRenderer mantiver perfil de cone/funil invertido.</summary>
        public bool ContainsFunnelHelixForTests()
        {
            for (int i = 0; i < _helices.Count; i++)
            {
                var h = _helices[i];
                if (h.RadiusTop > Mathf.Max(0.15f, h.RadiusBottom * 1.15f))
                    return true;
            }
            return false;
        }

        /// <summary>Auditoria EditMode: retorna true se algum mesh em pool está usando o shader <c>PlanetDiscover/VFX/SkillEnergyRibbon</c>.</summary>
        public bool UsesEnergyRibbonShaderForTests()
        {
            for (int i = 0; i < _pooledMeshes.Count; i++)
            {
                var mr = _pooledMeshes[i].Node != null ? _pooledMeshes[i].Node.Mr : null;
                if (mr != null && mr.sharedMaterial != null && mr.sharedMaterial.shader != null &&
                    mr.sharedMaterial.shader.name == SkillWorldVfx.EnergyRibbonShaderName)
                    return true;
            }
            return false;
        }

        /// <summary>Auditoria EditMode: recupera o <c>MidScale</c> do primeiro mesh cujo nome contém <paramref name="meshNameToken"/>.</summary>
        public bool TryGetPooledMeshMidScaleForTests(string meshNameToken, out Vector3 midScale)
        {
            midScale = Vector3.zero;
            if (string.IsNullOrEmpty(meshNameToken)) return false;
            for (int i = 0; i < _pooledMeshes.Count; i++)
            {
                var pm = _pooledMeshes[i];
                var m = pm.Node != null && pm.Node.Mf != null ? pm.Node.Mf.sharedMesh : null;
                if (m != null && !string.IsNullOrEmpty(m.name) &&
                    m.name.IndexOf(meshNameToken, System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    midScale = pm.MidScale;
                    return true;
                }
            }
            return false;
        }

        /// <summary>Auditoria EditMode: maior alfa configurado entre os meshes em pool.</summary>
        public float GetMaxPooledMeshAlphaForTests()
        {
            float maxA = 0f;
            for (int i = 0; i < _pooledMeshes.Count; i++)
                maxA = Mathf.Max(maxA, _pooledMeshes[i].Color.a);
            return maxA;
        }
    }
}
