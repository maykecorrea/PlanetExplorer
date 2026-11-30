using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Correção de eixo das malhas VFX exportadas do Blender.
    /// Os FBX declaram UpAxis=Y (preset Unity), mas os vértices ficaram em Z-up.
    /// O importador da Unity, confiando no metadado, não aplica a rotação -90° em X.
    /// GetMesh/AcquireMeshNode usam só o sharedMesh (sem o transform do prefab), então
    /// a hélice e a cúpula nasciam deitadas no eixo Z — a espiral dourada aparecia
    /// 1,5–2 m ao lado do herói em vez de girar em volta dele.
    /// </summary>
    public static class VfxMeshBasis
    {
        /// <summary>
        /// Malhas modeladas em volta do eixo Z do Blender (disco no plano XY, altura em +Z).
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
                default:
                    return false;
            }
        }

        /// <summary>
        /// Malhas cujo eixo "para a frente" ficou em +Y no arquivo (mesmo erro Z-up do Blender):
        /// a meia-lua do slash (vfx_slash_arc / vfx_slash_double_cross) está no plano XY com a barriga em +Y,
        /// e o feixe (vfx_beam_tube) cresce em +Y de 0 a 1. Sem correção a meia-lua nascia EM PÉ, atravessando
        /// o herói na vertical (print t418u), e o feixe virava um poste. +90° em X: barriga/comprimento → +Z
        /// (direção do ataque) e o plano do arco deita no XZ (plano do swing), igual à linha do arco.
        /// </summary>
        public static bool NeedsForwardCorrection(VfxMeshKind kind)
        {
            switch (kind)
            {
                case VfxMeshKind.SlashArc:
                case VfxMeshKind.SlashDoubleCross:
                case VfxMeshKind.BeamTube:
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>
        /// Z-up: -90° em X (o antigo +Z/altura vira +Y). Forward: +90° em X (o antigo +Y vira +Z, plano XY deita no XZ).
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
