using System;
using System.Collections.Generic;

namespace PlanetDiscover.Core.Navigation
{
    /// <summary>
    /// Perfil geométrico de falésia ou entrada de caverna com balanço pronunciado (overhang),
    /// usado para substituir o <c>SolidBox</c> de altura e base cheias por sub-caixas justas à faixa de solo.
    /// </summary>
    public enum OverhangingCliffProfile
    {
        None = 0,
        CanyonCliff01 = 1,
        CanyonCliff02 = 2,
        CaveMountainEntrance = 3,
        CliffMountainside = 4
    }

    /// <summary>
    /// Faixa retangular normalizada no plano XZ (<c>[0, 1]</c>) relativa aos limites locais completos da malha.
    /// </summary>
    public readonly struct NormalizedBoxStrip
    {
        public readonly float CenterFracX;
        public readonly float CenterFracZ;
        public readonly float SizeFracX;
        public readonly float SizeFracZ;

        public NormalizedBoxStrip(float centerFracX, float centerFracZ, float sizeFracX, float sizeFracZ)
        {
            CenterFracX = centerFracX;
            CenterFracZ = centerFracZ;
            SizeFracX = sizeFracX;
            SizeFracZ = sizeFracZ;
        }
    }

    /// <summary>
    /// Especificação pura de uma sub-caixa de colisão em coordenadas locais da raiz visual.
    /// </summary>
    public readonly struct LocalColliderBoxSpec
    {
        public readonly float CenterX;
        public readonly float CenterY;
        public readonly float CenterZ;
        public readonly float SizeX;
        public readonly float SizeY;
        public readonly float SizeZ;

        public LocalColliderBoxSpec(
            float centerX, float centerY, float centerZ,
            float sizeX, float sizeY, float sizeZ)
        {
            CenterX = centerX;
            CenterY = centerY;
            CenterZ = centerZ;
            SizeX = sizeX;
            SizeY = sizeY;
            SizeZ = sizeZ;
        }
    }

    /// <summary>
    /// Regras puras (sem dependência de UnityEngine) para decompor colisores <c>SolidBox</c> de falésias
    /// com overhang em faixas contínuas justas à base (<c>yNorm</c> em <c>[0,00, 0,35]</c>) ou batentes laterais
    /// com vão aberto para a entrada de caverna, preservando a altura total para impedir escalada vertical.
    /// Valores calibrados a partir das medições de geometria FBX + Blender 4.0.2 em coordenadas locais da Unity.
    /// </summary>
    public static class OverhangingCliffFootprintRules
    {
        private static readonly IReadOnlyList<NormalizedBoxStrip> EmptyStrips = Array.Empty<NormalizedBoxStrip>();

        // cliff_namaqualand_01 / kd_canyon_cliff_01: 4 faixas contínuas em X (-67,9% de área vs caixa cheia).
        private static readonly IReadOnlyList<NormalizedBoxStrip> CanyonCliff01Strips = Array.AsReadOnly(new[]
        {
            new NormalizedBoxStrip(0.1329f, 0.8888f, 0.2341f, 0.2223f),
            new NormalizedBoxStrip(0.3750f, 0.7559f, 0.2500f, 0.4188f),
            new NormalizedBoxStrip(0.6250f, 0.6869f, 0.2500f, 0.3510f),
            new NormalizedBoxStrip(0.8750f, 0.8368f, 0.2500f, 0.3060f)
        });

        // cliff_namaqualand_02 / kd_canyon_cliff_02: 4 faixas contínuas em X na base real (yNorm <= 0,22; -81,9% de área vs caixa cheia).
        private static readonly IReadOnlyList<NormalizedBoxStrip> CanyonCliff02Strips = Array.AsReadOnly(new[]
        {
            new NormalizedBoxStrip(0.2266f, 0.8006f, 0.0467f, 0.0870f),
            new NormalizedBoxStrip(0.3750f, 0.8263f, 0.2500f, 0.2423f),
            new NormalizedBoxStrip(0.6250f, 0.8418f, 0.2500f, 0.3165f),
            new NormalizedBoxStrip(0.8191f, 0.7601f, 0.1382f, 0.2693f)
        });

        // kd_mountain_cave_entrance: mantém o vão xNorm [0,54, 0,69], zNorm [0,32, 1,00] 100% aberto.
        private static readonly IReadOnlyList<NormalizedBoxStrip> CaveMountainEntranceStrips = Array.AsReadOnly(new[]
        {
            new NormalizedBoxStrip(0.2960f, 0.4250f, 0.4880f, 0.6500f), // Batente esquerdo
            new NormalizedBoxStrip(0.8255f, 0.4250f, 0.2710f, 0.6500f), // Batente direito
            new NormalizedBoxStrip(0.6150f, 0.2050f, 0.1500f, 0.2300f)  // Parede traseira da cavidade cega
        });

        // kd_cliff_mountainside: 4 faixas contínuas em X (-64,4% de área vs caixa cheia).
        private static readonly IReadOnlyList<NormalizedBoxStrip> CliffMountainsideStrips = Array.AsReadOnly(new[]
        {
            new NormalizedBoxStrip(0.1265f, 0.6050f, 0.2470f, 0.5200f),
            new NormalizedBoxStrip(0.3753f, 0.7992f, 0.2487f, 0.2328f),
            new NormalizedBoxStrip(0.6249f, 0.7380f, 0.2494f, 0.3981f),
            new NormalizedBoxStrip(0.8750f, 0.6128f, 0.2499f, 0.2813f)
        });

        // Frações verticais mínimas reais (minYFrac) por faixa, medidas no Blender 4.0.2.
        private static readonly float[] CanyonCliff01StripMinFracY = { 0.048f, 0.041f, 0.009f, 0.000f };
        private static readonly float[] CanyonCliff02StripMinFracY = { 0.107f, 0.020f, 0.000f, 0.040f };
        private static readonly float[] CliffMountainsideStripMinFracY = { 0.015f, 0.000f, 0.002f, 0.000f };

        /// <summary>
        /// Identifica o perfil de falésia ou caverna inspecionando primeiro os nomes dos nós filhos
        /// e, caso nenhum corresponda, o nome da raiz visual (comparação sem distinção de maiúsculas).
        /// Ignora nomes genéricos isolados como <c>Plane</c>, <c>Boulder</c>, <c>Moun</c> ou <c>drone_rock</c>.
        /// </summary>
        public static OverhangingCliffProfile ResolveProfile(string visualRootName, IEnumerable<string> childNodeNames)
        {
            if (childNodeNames != null)
            {
                foreach (string childName in childNodeNames)
                {
                    OverhangingCliffProfile matched = MatchModelName(childName);
                    if (matched != OverhangingCliffProfile.None)
                        return matched;
                }
            }

            return MatchModelName(visualRootName);
        }

        /// <summary>
        /// Retorna a lista imutável de faixas normalizadas no plano XZ para o perfil informado.
        /// Retorna lista vazia para <see cref="OverhangingCliffProfile.None"/>.
        /// </summary>
        public static IReadOnlyList<NormalizedBoxStrip> GetNormalizedStrips(OverhangingCliffProfile profile)
        {
            switch (profile)
            {
                case OverhangingCliffProfile.CanyonCliff01:
                    return CanyonCliff01Strips;
                case OverhangingCliffProfile.CanyonCliff02:
                    return CanyonCliff02Strips;
                case OverhangingCliffProfile.CaveMountainEntrance:
                    return CaveMountainEntranceStrips;
                case OverhangingCliffProfile.CliffMountainside:
                    return CliffMountainsideStrips;
                default:
                    return EmptyStrips;
            }
        }

        /// <summary>
        /// Converte as faixas normalizadas do perfil em sub-caixas locais preservando a altura total
        /// (<c>centerY = minY + sizeY * 0,5</c>) para manter a falésia verticalmente intransponível.
        /// Retorna array vazio para perfil <see cref="OverhangingCliffProfile.None"/>, dimensões não positivas
        /// ou entradas não finitas (<c>NaN</c>/<c>Infinity</c>).
        /// </summary>
        public static LocalColliderBoxSpec[] ComputeLocalSubBoxes(
            OverhangingCliffProfile profile,
            float minX, float minY, float minZ,
            float sizeX, float sizeY, float sizeZ,
            float maxExtentMeters = 60f,
            float minThicknessMeters = 0.25f)
        {
            IReadOnlyList<NormalizedBoxStrip> strips = GetNormalizedStrips(profile);
            if (strips.Count == 0)
                return Array.Empty<LocalColliderBoxSpec>();

            if (!IsFinite(minX) || !IsFinite(minY) || !IsFinite(minZ)
                || !IsFinite(sizeX) || !IsFinite(sizeY) || !IsFinite(sizeZ)
                || !IsFinite(maxExtentMeters) || !IsFinite(minThicknessMeters))
            {
                return Array.Empty<LocalColliderBoxSpec>();
            }

            if (sizeX <= 0f || sizeY <= 0f || sizeZ <= 0f || maxExtentMeters <= 0f)
                return Array.Empty<LocalColliderBoxSpec>();

            float minThick = minThicknessMeters < 0f
                ? 0f
                : (minThicknessMeters > maxExtentMeters ? maxExtentMeters : minThicknessMeters);

            float centerY = minY + sizeY * 0.5f;
            float clampedSizeY = Clamp(sizeY, minThick, maxExtentMeters);

            var result = new LocalColliderBoxSpec[strips.Count];
            for (int i = 0; i < strips.Count; i++)
            {
                NormalizedBoxStrip strip = strips[i];
                float cx = minX + strip.CenterFracX * sizeX;
                float cz = minZ + strip.CenterFracZ * sizeZ;
                float sx = Clamp(strip.SizeFracX * sizeX, minThick, maxExtentMeters);
                float sz = Clamp(strip.SizeFracZ * sizeZ, minThick, maxExtentMeters);
                result[i] = new LocalColliderBoxSpec(cx, centerY, cz, sx, clampedSizeY, sz);
            }

            return result;
        }

        /// <summary>
        /// Retorna a fração vertical mínima (<c>minYFrac</c>) real da faixa informada para o perfil.
        /// Retorna <c>0</c> para índices negativos, fora do intervalo, <see cref="OverhangingCliffProfile.CaveMountainEntrance"/>
        /// ou perfis sem calibração de base elevada.
        /// </summary>
        public static float GetStripMinFracY(OverhangingCliffProfile profile, int stripIndex)
        {
            if (stripIndex < 0)
                return 0f;

            float[] values;
            switch (profile)
            {
                case OverhangingCliffProfile.CanyonCliff01:
                    values = CanyonCliff01StripMinFracY;
                    break;
                case OverhangingCliffProfile.CanyonCliff02:
                    values = CanyonCliff02StripMinFracY;
                    break;
                case OverhangingCliffProfile.CliffMountainside:
                    values = CliffMountainsideStripMinFracY;
                    break;
                default:
                    return 0f;
            }

            return stripIndex < values.Length ? values[stripIndex] : 0f;
        }

        /// <summary>
        /// Eleva a base inferior de uma sub-caixa local de acordo com <paramref name="minFracY"/>,
        /// preservando sempre o topo (<c>topY</c>) para impedir escalada vertical.
        /// </summary>
        public static LocalColliderBoxSpec ApplyStripBaseElevation(
            LocalColliderBoxSpec spec,
            float minFracY,
            float minThicknessMeters = 0.25f)
        {
            if (!IsFinite(minFracY) || minFracY <= 0f || !IsFinite(spec.SizeY) || spec.SizeY <= 0f)
                return spec;

            float frac = Clamp(minFracY, 0f, 0.90f);
            float topY = spec.CenterY + spec.SizeY * 0.5f;
            float oldBottomY = spec.CenterY - spec.SizeY * 0.5f;
            float newBottomY = oldBottomY + frac * spec.SizeY;
            float newSizeY = topY - newBottomY;

            float minThick = !IsFinite(minThicknessMeters) || minThicknessMeters < 0f
                ? 0f
                : minThicknessMeters;
            if (minThick > spec.SizeY)
                minThick = spec.SizeY;

            if (newSizeY < minThick)
            {
                newSizeY = minThick;
                newBottomY = topY - minThick;
            }

            return new LocalColliderBoxSpec(
                spec.CenterX,
                newBottomY + newSizeY * 0.5f,
                spec.CenterZ,
                spec.SizeX,
                newSizeY,
                spec.SizeZ);
        }

        private static OverhangingCliffProfile MatchModelName(string name)
        {
            if (string.IsNullOrWhiteSpace(name))
                return OverhangingCliffProfile.None;

            if (ContainsIgnoreCase(name, "namaqualand_cliff_01")
                || ContainsIgnoreCase(name, "kd_canyon_cliff_01")
                || ContainsIgnoreCase(name, "cliff_namaqualand_01"))
            {
                return OverhangingCliffProfile.CanyonCliff01;
            }

            if (ContainsIgnoreCase(name, "namaqualand_cliff_02")
                || ContainsIgnoreCase(name, "kd_canyon_cliff_02")
                || ContainsIgnoreCase(name, "cliff_namaqualand_02"))
            {
                return OverhangingCliffProfile.CanyonCliff02;
            }

            if (ContainsIgnoreCase(name, "kd_mountain_cave_entrance")
                || ContainsIgnoreCase(name, "drive_cave_mountainframe"))
            {
                return OverhangingCliffProfile.CaveMountainEntrance;
            }

            if (ContainsIgnoreCase(name, "kd_cliff_mountainside"))
                return OverhangingCliffProfile.CliffMountainside;

            return OverhangingCliffProfile.None;
        }

        private static bool ContainsIgnoreCase(string value, string token)
        {
            return value.IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }

        private static float Clamp(float value, float min, float max)
        {
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }
    }
}
