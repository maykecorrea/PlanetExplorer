using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Especificação imutável de orientação e escala nominal para cada malha <see cref="VfxMeshKind"/>.
    /// </summary>
    public readonly struct VfxMeshBasisSpec
    {
        public readonly Quaternion Correction;
        public readonly Vector3 NominalScale;
        public readonly bool IsNativeUnityYUp;
        public readonly bool GroundAnchored;

        public VfxMeshBasisSpec(Quaternion correction, Vector3 nominalScale, bool isNativeUnityYUp, bool groundAnchored)
        {
            Correction = correction;
            NominalScale = nominalScale;
            IsNativeUnityYUp = isNativeUnityYUp;
            GroundAnchored = groundAnchored;
        }
    }

    /// <summary>
    /// Correção de eixo das malhas VFX exportadas do Blender.
    /// - As 10 malhas legadas (0..9) foram exportadas sem bake_space_transform e mantêm vértices em Z-up,
    ///   exigindo correção em MeshAxis (-90° X para Z-up, +90° X para Forward).
    /// - As 12 novas malhas esculpidas AAA (10..21, M3c1) foram exportadas com bake_space_transform=True
    ///   em espaço nativo da Unity (+Y Up, +Z Forward, Lcl Rotation = 0), usando Quaternion.identity.
    /// </summary>
    public static class VfxMeshBasis
    {
        /// <summary>
        /// Retorna true para as 12 novas malhas VFX esculpidas AAA (10..21) já exportadas em Unity Y-up nativo.
        /// Retorna false para as 10 malhas legadas (0..9).
        /// </summary>
        public static bool IsNativeUnityYUp(VfxMeshKind kind)
        {
            switch (kind)
            {
                case VfxMeshKind.RuneCastCircle3D:
                case VfxMeshKind.AlchemicalVial:
                case VfxMeshKind.MeteorRockFaceted:
                case VfxMeshKind.CrescentWave3D:
                case VfxMeshKind.HexBarrierPanel:
                case VfxMeshKind.CrystalPillarCluster:
                case VfxMeshKind.VoidSingularityOrb:
                case VfxMeshKind.SpectralWingPair:
                case VfxMeshKind.ChainLightningRibbon:
                case VfxMeshKind.PetalLotusBloom:
                case VfxMeshKind.WormholePortalRing:
                case VfxMeshKind.RefractivePrismMonolith:
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>
        /// Malhas legadas modeladas em volta do eixo Z do Blender (disco no plano XY, altura em +Z).
        /// As 12 novas malhas nativas Y-up (10..21) retornam explicitamente false (CorrectionRotation == identity).
        /// </summary>
        public static bool NeedsZUpCorrection(VfxMeshKind kind)
        {
            switch (kind)
            {
                case VfxMeshKind.RibbonSpiral:
                case VfxMeshKind.VortexFunnel:
                case VfxMeshKind.DomeHemi:
                case VfxMeshKind.ShockwaveTorus:
                case VfxMeshKind.ShardSpike:
                case VfxMeshKind.ChronoRings:
                case VfxMeshKind.GroundDisc:
                    return true;
                case VfxMeshKind.RuneCastCircle3D:
                case VfxMeshKind.AlchemicalVial:
                case VfxMeshKind.MeteorRockFaceted:
                case VfxMeshKind.CrescentWave3D:
                case VfxMeshKind.HexBarrierPanel:
                case VfxMeshKind.CrystalPillarCluster:
                case VfxMeshKind.VoidSingularityOrb:
                case VfxMeshKind.SpectralWingPair:
                case VfxMeshKind.ChainLightningRibbon:
                case VfxMeshKind.PetalLotusBloom:
                case VfxMeshKind.WormholePortalRing:
                case VfxMeshKind.RefractivePrismMonolith:
                default:
                    return false;
            }
        }

        /// <summary>
        /// Malhas legadas cujo eixo "para a frente" ficou em +Y no arquivo (mesmo erro Z-up do Blender):
        /// a meia-lua do slash (vfx_slash_arc / vfx_slash_double_cross) está no plano XY com a barriga em +Y,
        /// e o feixe (vfx_beam_tube) cresce em +Y de 0 a 1.
        /// As 12 novas malhas nativas Y-up (10..21) retornam explicitamente false (CorrectionRotation == identity).
        /// </summary>
        public static bool NeedsForwardCorrection(VfxMeshKind kind)
        {
            switch (kind)
            {
                case VfxMeshKind.SlashArc:
                case VfxMeshKind.SlashDoubleCross:
                case VfxMeshKind.BeamTube:
                    return true;
                case VfxMeshKind.RuneCastCircle3D:
                case VfxMeshKind.AlchemicalVial:
                case VfxMeshKind.MeteorRockFaceted:
                case VfxMeshKind.CrescentWave3D:
                case VfxMeshKind.HexBarrierPanel:
                case VfxMeshKind.CrystalPillarCluster:
                case VfxMeshKind.VoidSingularityOrb:
                case VfxMeshKind.SpectralWingPair:
                case VfxMeshKind.ChainLightningRibbon:
                case VfxMeshKind.PetalLotusBloom:
                case VfxMeshKind.WormholePortalRing:
                case VfxMeshKind.RefractivePrismMonolith:
                default:
                    return false;
            }
        }

        /// <summary>
        /// Retorna a especificação completa de base (rotação de correção, escala nominal, nativo Y-up e âncora de solo)
        /// para todas as 22 malhas registradas em <see cref="VfxMeshKind"/>.
        /// </summary>
        public static VfxMeshBasisSpec GetBasis(VfxMeshKind kind)
        {
            switch (kind)
            {
                // Legacy 0..9
                case VfxMeshKind.SlashArc:
                    return new VfxMeshBasisSpec(Quaternion.Euler(90f, 0f, 0f), Vector3.one, false, false);
                case VfxMeshKind.SlashDoubleCross:
                    return new VfxMeshBasisSpec(Quaternion.Euler(90f, 0f, 0f), Vector3.one, false, false);
                case VfxMeshKind.RibbonSpiral:
                    return new VfxMeshBasisSpec(Quaternion.Euler(-90f, 0f, 0f), new Vector3(1f, 0.72f, 1f), false, true);
                case VfxMeshKind.BeamTube:
                    return new VfxMeshBasisSpec(Quaternion.Euler(90f, 0f, 0f), Vector3.one, false, false);
                case VfxMeshKind.VortexFunnel:
                    return new VfxMeshBasisSpec(Quaternion.Euler(-90f, 0f, 0f), new Vector3(1f, 0.72f, 1f), false, true);
                case VfxMeshKind.DomeHemi:
                    return new VfxMeshBasisSpec(Quaternion.Euler(-90f, 0f, 0f), Vector3.one, false, true);
                case VfxMeshKind.ShockwaveTorus:
                    return new VfxMeshBasisSpec(Quaternion.Euler(-90f, 0f, 0f), Vector3.one, false, true);
                case VfxMeshKind.ShardSpike:
                    return new VfxMeshBasisSpec(Quaternion.Euler(-90f, 0f, 0f), Vector3.one, false, true);
                case VfxMeshKind.ChronoRings:
                    return new VfxMeshBasisSpec(Quaternion.Euler(-90f, 0f, 0f), Vector3.one, false, false);
                case VfxMeshKind.GroundDisc:
                    return new VfxMeshBasisSpec(Quaternion.Euler(-90f, 0f, 0f), Vector3.one, false, true);

                // New 12 sculpted native Unity Y-up meshes (10..21)
                case VfxMeshKind.RuneCastCircle3D:
                    return new VfxMeshBasisSpec(Quaternion.identity, Vector3.one, true, true);
                case VfxMeshKind.AlchemicalVial:
                    return new VfxMeshBasisSpec(Quaternion.identity, Vector3.one, true, false);
                case VfxMeshKind.MeteorRockFaceted:
                    return new VfxMeshBasisSpec(Quaternion.identity, Vector3.one, true, false);
                case VfxMeshKind.CrescentWave3D:
                    return new VfxMeshBasisSpec(Quaternion.identity, Vector3.one, true, false);
                case VfxMeshKind.HexBarrierPanel:
                    return new VfxMeshBasisSpec(Quaternion.identity, Vector3.one, true, false);
                case VfxMeshKind.CrystalPillarCluster:
                    return new VfxMeshBasisSpec(Quaternion.identity, Vector3.one, true, true);
                case VfxMeshKind.VoidSingularityOrb:
                    return new VfxMeshBasisSpec(Quaternion.identity, new Vector3(0.75f, 0.75f, 0.75f), true, false);
                case VfxMeshKind.SpectralWingPair:
                    return new VfxMeshBasisSpec(Quaternion.identity, Vector3.one, true, false);
                case VfxMeshKind.ChainLightningRibbon:
                    return new VfxMeshBasisSpec(Quaternion.identity, Vector3.one, true, false);
                case VfxMeshKind.PetalLotusBloom:
                    return new VfxMeshBasisSpec(Quaternion.identity, Vector3.one, true, true);
                case VfxMeshKind.WormholePortalRing:
                    return new VfxMeshBasisSpec(Quaternion.identity, Vector3.one, true, false);
                case VfxMeshKind.RefractivePrismMonolith:
                    return new VfxMeshBasisSpec(Quaternion.identity, Vector3.one, true, false);

                default:
                    return new VfxMeshBasisSpec(Quaternion.identity, Vector3.one, false, false);
            }
        }

        public static Vector3 NominalScale(VfxMeshKind kind)
        {
            return GetBasis(kind).NominalScale;
        }

        /// <summary>
        /// Z-up legado: -90° em X. Forward legado: +90° em X. Novas malhas nativas Y-up (10..21): Quaternion.identity.
        /// </summary>
        public static Quaternion CorrectionRotation(VfxMeshKind kind)
        {
            if (NeedsZUpCorrection(kind)) return Quaternion.Euler(-90f, 0f, 0f);
            if (NeedsForwardCorrection(kind)) return Quaternion.Euler(90f, 0f, 0f);
            return Quaternion.identity;
        }

        /// <summary>Rotação de mundo: primeiro endireita a malha, depois a rotação da coreografia (spin em Y fica vertical).</summary>
        public static Quaternion ComposeWorldRotation(VfxMeshKind kind, Quaternion baseRot, Quaternion spin)
            => baseRot * spin * CorrectionRotation(kind);

        public static void ApplyCorrection(Transform t, VfxMeshKind kind)
        {
            if (t == null) return;
            t.localRotation = t.localRotation * CorrectionRotation(kind);
        }

        /// <summary>Centro da AABB da malha já transformada (posição + rotação + escala).</summary>
        public static Vector3 WorldBoundsCenter(Mesh mesh, Vector3 position, Quaternion rotation, Vector3 scale)
        {
            if (mesh == null) return position;
            Bounds b = mesh.bounds;
            Vector3 local = Vector3.Scale(b.center, scale);
            return position + rotation * local;
        }

        public static float XzDistance(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x;
            float dz = a.z - b.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        /// <summary>Buffs/auras que devem nascer e ficar no conjurador (não no ponto de clique ou no alvo inimigo).</summary>
        public static bool IsCasterAnchoredPattern(MagicArtEffectPattern pattern)
        {
            switch (pattern)
            {
                case MagicArtEffectPattern.SteamOverdriveAura:
                case MagicArtEffectPattern.CompressedAuraSphere:
                case MagicArtEffectPattern.ChakraLotusRise:
                case MagicArtEffectPattern.PureWhiteDetoxWave:
                case MagicArtEffectPattern.PanaceaCleanseHalo:
                case MagicArtEffectPattern.LuminarPrismEsuna:
                case MagicArtEffectPattern.JadePollenCross:
                case MagicArtEffectPattern.ConcentricAegisDome:
                case MagicArtEffectPattern.LuminousAegisBlessing:
                case MagicArtEffectPattern.AstrolabeTimeShift:
                case MagicArtEffectPattern.ClockworkAccelerateRings:
                case MagicArtEffectPattern.TurquoisePetalSanctuary:
                case MagicArtEffectPattern.SolarGoldPhysicalAegis:
                case MagicArtEffectPattern.SolarEclipseRestorePillar:
                case MagicArtEffectPattern.SilverVioletArcaneShell:
                case MagicArtEffectPattern.PureLightPurifyWave:
                case MagicArtEffectPattern.JobAegisGuardDome:
                case MagicArtEffectPattern.MedicMistBurst:
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>Proxy da fita espiral (círculos em z=0 e z=height, raio no plano XY) para testes sem Resources.</summary>
        public static Mesh CreateZUpHelixProxy(float radius = 1f, float height = 2.6f, int segments = 16)
        {
            int seg = Mathf.Max(8, segments);
            var verts = new Vector3[seg * 2];
            for (int i = 0; i < seg; i++)
            {
                float a = (i / (float)seg) * Mathf.PI * 2f;
                float x = Mathf.Cos(a) * radius;
                float y = Mathf.Sin(a) * radius;
                verts[i] = new Vector3(x, y, 0f);
                verts[i + seg] = new Vector3(x, y, height);
            }
            var mesh = new Mesh { name = "ZUpHelixProxy" };
            mesh.vertices = verts;
            var idx = new int[seg * 6];
            int t = 0;
            for (int i = 0; i < seg; i++)
            {
                int n = (i + 1) % seg;
                idx[t++] = i; idx[t++] = i + seg; idx[t++] = n;
                idx[t++] = n; idx[t++] = i + seg; idx[t++] = n + seg;
            }
            mesh.triangles = idx;
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
