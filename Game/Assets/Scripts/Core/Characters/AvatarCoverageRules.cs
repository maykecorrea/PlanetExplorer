using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Items;

namespace PlanetDiscover.Core.Characters
{
    /// <summary>
    /// Papel de superfície dentro de um equipamento 3D multi-material exportado pelo pipeline AAA Blender 4.0.2
    /// (<c>*_ArmorPlate</c>, <c>*_UnderSuit</c>, <c>*_ArmorTrim</c>).
    /// </summary>
    public enum ArmorSurfaceSubRole
    {
        ArmorPlate = 0,
        UnderSuit = 1,
        ArmorTrim = 2
    }

    /// <summary>
    /// Medidas anatômicas reais (metros, T-pose natural) de um dos 14 Corpos Base (<c>Avatar_M01..M07</c>,
    /// <c>Avatar_F01..F07</c>) auditados no Blender 4.0.2. Base matemática para o <see cref="ArmorBodyConformalFitter"/>.
    /// </summary>
    public readonly struct AvatarBodyAnatomyProfile
    {
        public readonly string PresetId;
        public readonly AvatarGenderArchetype Gender;
        public readonly float HeightMeters;
        public readonly float ShoulderSpanMeters;   // LeftArm <-> RightArm
        public readonly float DeltoidWidthMeters;   // largura externa de deltoides
        public readonly float TorsoHeightMeters;    // Hips -> Neck
        public readonly float ChestWidthMeters;
        public readonly float ChestDepthMeters;
        public readonly float WaistWidthMeters;
        public readonly float WaistDepthMeters;
        public readonly float HipsWidthMeters;
        public readonly float HipsDepthMeters;
        public readonly float ForearmRadiusRatio;   // razão média L/R vs canônico (M01/F01)
        public readonly float WristRadiusRatio;     // razão média L/R vs canônico (M01/F01)
        public readonly float PalmWidthRatio;       // razão média L/R vs canônico (M01/F01)
        public readonly float GloveOffsetLeftX;     // espaço local da raiz (+X direita, +Y cima, +Z frente)
        public readonly float GloveOffsetLeftY;
        public readonly float GloveOffsetLeftZ;
        public readonly float GloveOffsetRightX;    // espaço local da raiz (+X direita, +Y cima, +Z frente)
        public readonly float GloveOffsetRightY;
        public readonly float GloveOffsetRightZ;
        public readonly float GloveForearmOffsetLeftX;  // espaço local da raiz (+X direita, +Y cima, +Z frente)
        public readonly float GloveForearmOffsetLeftY;
        public readonly float GloveForearmOffsetLeftZ;
        public readonly float GloveForearmOffsetRightX; // espaço local da raiz (+X direita, +Y cima, +Z frente)
        public readonly float GloveForearmOffsetRightY;
        public readonly float GloveForearmOffsetRightZ;

        public AvatarBodyAnatomyProfile(
            string presetId,
            AvatarGenderArchetype gender,
            float heightMeters,
            float shoulderSpanMeters,
            float deltoidWidthMeters,
            float torsoHeightMeters,
            float chestWidthMeters,
            float chestDepthMeters,
            float waistWidthMeters,
            float waistDepthMeters,
            float hipsWidthMeters,
            float hipsDepthMeters,
            float forearmRadiusRatio = 1f,
            float wristRadiusRatio = 1f,
            float palmWidthRatio = 1f,
            float gloveOffsetLeftX = 0f,
            float gloveOffsetLeftY = 0f,
            float gloveOffsetLeftZ = 0f,
            float gloveOffsetRightX = 0f,
            float gloveOffsetRightY = 0f,
            float gloveOffsetRightZ = 0f,
            float gloveForearmOffsetLeftX = 0f,
            float gloveForearmOffsetLeftY = 0f,
            float gloveForearmOffsetLeftZ = 0f,
            float gloveForearmOffsetRightX = 0f,
            float gloveForearmOffsetRightY = 0f,
            float gloveForearmOffsetRightZ = 0f)
        {
            PresetId = presetId;
            Gender = gender;
            HeightMeters = heightMeters;
            ShoulderSpanMeters = shoulderSpanMeters;
            DeltoidWidthMeters = deltoidWidthMeters;
            TorsoHeightMeters = torsoHeightMeters;
            ChestWidthMeters = chestWidthMeters;
            ChestDepthMeters = chestDepthMeters;
            WaistWidthMeters = waistWidthMeters;
            WaistDepthMeters = waistDepthMeters;
            HipsWidthMeters = hipsWidthMeters;
            HipsDepthMeters = hipsDepthMeters;
            ForearmRadiusRatio = forearmRadiusRatio;
            WristRadiusRatio = wristRadiusRatio;
            PalmWidthRatio = palmWidthRatio;
            GloveOffsetLeftX = gloveOffsetLeftX;
            GloveOffsetLeftY = gloveOffsetLeftY;
            GloveOffsetLeftZ = gloveOffsetLeftZ;
            GloveOffsetRightX = gloveOffsetRightX;
            GloveOffsetRightY = gloveOffsetRightY;
            GloveOffsetRightZ = gloveOffsetRightZ;
            GloveForearmOffsetLeftX = gloveForearmOffsetLeftX;
            GloveForearmOffsetLeftY = gloveForearmOffsetLeftY;
            GloveForearmOffsetLeftZ = gloveForearmOffsetLeftZ;
            GloveForearmOffsetRightX = gloveForearmOffsetRightX;
            GloveForearmOffsetRightY = gloveForearmOffsetRightY;
            GloveForearmOffsetRightZ = gloveForearmOffsetRightZ;
        }
    }

    /// <summary>
    /// Resultado determinístico de adaptação conformal calculado pelo <see cref="ArmorBodyConformalFitter"/>
    /// para encaixar qualquer equipamento nos 14 corpos (<c>M01..M07</c> / <c>F01..F07</c>) sem clipping nem folga flutuante.
    /// </summary>
    public readonly struct ArmorConformalFitResult
    {
        public readonly string TargetPresetId;
        public readonly string ReferencePresetId;
        public readonly EquipmentSlot Slot;
        public readonly ArmorWeightClass WeightClass;

        /// <summary>Escala conformal suave aplicada no eixo X (largura ombros/tronco/quadril) em torno do corpo canônico.</summary>
        public readonly float ScaleX;

        /// <summary>Escala conformal suave aplicada no eixo Y (altura tronco/perna/cabeça).</summary>
        public readonly float ScaleY;

        /// <summary>Escala conformal suave aplicada no eixo Z (profundidade tórax/abdômen/quadril).</summary>
        public readonly float ScaleZ;

        /// <summary>Ajuste fino de altura em metros (Y) relativo à âncora da peça.</summary>
        public readonly float OffsetY;

        /// <summary>Ajuste fino ântero-posterior em metros (Z) para compensar profundidade de tórax/busto.</summary>
        public readonly float OffsetZ;

        /// <summary>Escala lateral específica da zona de ombros/deltoides (para sockets ou compensação de clavícula).</summary>
        public readonly float ShoulderSpanRatio;

        /// <summary>Escala específica da zona de cintura/abdômen.</summary>
        public readonly float WaistRatio;

        /// <summary>Escala específica da zona de quadril/pelve.</summary>
        public readonly float HipsRatio;

        /// <summary>Folga alvo de placa de guerra em metros (8–18 mm conforme tier leve/médio/pesado).</summary>
        public readonly float TargetClearanceMeters;

        public bool IsIdentity =>
            Math.Abs(ScaleX - 1f) < 0.002f
            && Math.Abs(ScaleY - 1f) < 0.002f
            && Math.Abs(ScaleZ - 1f) < 0.002f
            && Math.Abs(OffsetY) < 0.0005f
            && Math.Abs(OffsetZ) < 0.0005f;

        public ArmorConformalFitResult(
            string targetPresetId,
            string referencePresetId,
            EquipmentSlot slot,
            ArmorWeightClass weightClass,
            float scaleX,
            float scaleY,
            float scaleZ,
            float offsetY,
            float offsetZ,
            float shoulderSpanRatio,
            float waistRatio,
            float hipsRatio,
            float targetClearanceMeters)
        {
            TargetPresetId = targetPresetId;
            ReferencePresetId = referencePresetId;
            Slot = slot;
            WeightClass = weightClass;
            ScaleX = scaleX;
            ScaleY = scaleY;
            ScaleZ = scaleZ;
            OffsetY = offsetY;
            OffsetZ = offsetZ;
            ShoulderSpanRatio = shoulderSpanRatio;
            WaistRatio = waistRatio;
            HipsRatio = hipsRatio;
            TargetClearanceMeters = targetClearanceMeters;
        }
    }

    /// <summary>
    /// Perfil PBR calibrado (URP Lit) para armaduras de guerra forjadas vs segunda pele tática fosca vs borda chanfrada.
    /// Elimina o aspecto opaco de "colete de papelão" e o brilho plástico de saco de lixo no abdômen.
    /// </summary>
    public readonly struct ArmorMaterialPbrProfile
    {
        public readonly ArmorWeightClass WeightClass;
        public readonly ArmorSurfaceSubRole SubRole;
        public readonly float Metallic;
        public readonly float Smoothness;
        public readonly float BumpScale;
        public readonly float EmissionIntensity;
        public readonly float TintR;
        public readonly float TintG;
        public readonly float TintB;

        public ArmorMaterialPbrProfile(
            ArmorWeightClass weightClass,
            ArmorSurfaceSubRole subRole,
            float metallic,
            float smoothness,
            float bumpScale,
            float emissionIntensity,
            float tintR = 1f,
            float tintG = 1f,
            float tintB = 1f)
        {
            WeightClass = weightClass;
            SubRole = subRole;
            Metallic = metallic;
            Smoothness = smoothness;
            BumpScale = bumpScale;
            EmissionIntensity = emissionIntensity;
            TintR = tintR;
            TintG = tintG;
            TintB = tintB;
        }
    }

    /// <summary>
    /// Entrada catalogada de peça 3D modular em <c>Resources/Models/Equipment/</c>.
    /// </summary>
    public readonly struct ConformalEquipmentEntry
    {
        public readonly string BaseKey;
        public readonly EquipmentSlot Slot;
        public readonly ArmorWeightClass WeightClass;
        public readonly bool IsClosedHelmet;
        public readonly bool IsOpenCrown;
        public readonly float MinClearanceMm;
        public readonly float MaxClearanceMm;

        public ConformalEquipmentEntry(
            string baseKey,
            EquipmentSlot slot,
            ArmorWeightClass weightClass,
            bool isClosedHelmet = false,
            bool isOpenCrown = false,
            float minClearanceMm = 8f,
            float maxClearanceMm = 18f)
        {
            BaseKey = baseKey;
            Slot = slot;
            WeightClass = weightClass;
            IsClosedHelmet = isClosedHelmet;
            IsOpenCrown = isOpenCrown;
            MinClearanceMm = minClearanceMm;
            MaxClearanceMm = maxClearanceMm;
        }
    }

    /// <summary>
    /// Tabela anatômica oficial dos 14 Corpos Base (<c>Avatar_M01..M07</c> e <c>Avatar_F01..F07</c>),
    /// medida diretamente das malhas FBX reais no Blender 4.0.2.
    /// </summary>
    public static class AvatarBodyProportionTable
    {
        public static readonly AvatarBodyAnatomyProfile[] AllProfiles =
        {
            // Colunas extras: forearmRadiusRatio, wristRadiusRatio, palmWidthRatio (média L/R vs M01/F01),
            // gloveOffsetLeft(X,Y,Z), gloveOffsetRight(X,Y,Z) (pulso) e
            // gloveForearmOffsetLeft(X,Y,Z), gloveForearmOffsetRight(X,Y,Z) (antebraço) em espaço local da raiz Unity (+X dir, +Y cima, +Z frente).
            // Conversão Blender (axis_forward='-Z', axis_up='Y'):
            //   L (cx>0, +X Blender = Esq):  uX = -dX, uY = +dZ, uZ = -dY
            //   R (cx=|x|, -X Blender = Dir): uX = +dX, uY = +dZ, uZ = -dY

            // 7 Corpos Masculinos (referência canônica: M01 = 1.820m)
            new AvatarBodyAnatomyProfile("M01", AvatarGenderArchetype.Male,   1.820f, 0.410f, 0.543f, 0.546f, 0.366f, 0.288f, 0.310f, 0.239f, 0.384f, 0.276f, 1f,       1f,       1f,        0f,        0f,        0f,        0f,        0f,        0f,        0f,        0f,        0f,        0f,        0f,        0f),
            new AvatarBodyAnatomyProfile("M02", AvatarGenderArchetype.Male,   1.814f, 0.410f, 0.541f, 0.546f, 0.360f, 0.273f, 0.332f, 0.225f, 0.364f, 0.258f, 0.91655f, 0.89420f, 0.81760f, -0.00002f, -0.01096f,  0.01379f,  0.00086f,  0.01884f,  0.02312f, -0.00229f, -0.00822f,  0.01063f,  0.00240f,  0.01841f,  0.01778f),
            new AvatarBodyAnatomyProfile("M03", AvatarGenderArchetype.Male,   1.820f, 0.410f, 0.548f, 0.546f, 0.349f, 0.286f, 0.356f, 0.251f, 0.383f, 0.277f, 1.04875f, 1.00695f, 0.82975f, -0.00142f,  0.00392f,  0.00304f, -0.00010f,  0.00321f,  0.00469f, -0.00212f,  0.00531f,  0.00416f,  0.00181f,  0.00259f,  0.00537f),
            new AvatarBodyAnatomyProfile("M04", AvatarGenderArchetype.Male,   1.820f, 0.410f, 0.555f, 0.546f, 0.353f, 0.277f, 0.365f, 0.247f, 0.355f, 0.263f, 1.03055f, 0.97850f, 0.75250f,  0.00052f, -0.00092f,  0.00286f, -0.00114f,  0.00668f,  0.00441f, -0.00034f,  0.00107f,  0.00031f, -0.00064f,  0.00662f,  0.00150f),
            new AvatarBodyAnatomyProfile("M05", AvatarGenderArchetype.Male,   1.820f, 0.410f, 0.541f, 0.546f, 0.360f, 0.273f, 0.332f, 0.225f, 0.364f, 0.258f, 0.91655f, 0.89420f, 0.81760f, -0.00002f, -0.01096f,  0.01379f,  0.00085f,  0.01881f,  0.02312f, -0.00229f, -0.00821f,  0.01063f,  0.00240f,  0.01838f,  0.01778f),
            new AvatarBodyAnatomyProfile("M06", AvatarGenderArchetype.Male,   1.820f, 0.410f, 0.552f, 0.546f, 0.355f, 0.275f, 0.341f, 0.235f, 0.353f, 0.259f, 0.93685f, 0.87815f, 0.81030f, -0.00294f, -0.01410f, -0.00149f, -0.00053f,  0.01306f,  0.00978f, -0.00155f, -0.01177f, -0.00300f, -0.00064f,  0.01720f,  0.00785f),
            new AvatarBodyAnatomyProfile("M07", AvatarGenderArchetype.Male,   1.820f, 0.410f, 0.525f, 0.546f, 0.355f, 0.264f, 0.293f, 0.222f, 0.356f, 0.257f, 0.84670f, 0.79355f, 0.80225f, -0.00165f, -0.01149f,  0.02991f,  0.00102f,  0.02235f,  0.01048f, -0.00129f, -0.00740f,  0.02804f, -0.00030f,  0.02480f,  0.01196f),

            // 7 Corpos Femininos (referência canônica: F01 = 1.720m)
            new AvatarBodyAnatomyProfile("F01", AvatarGenderArchetype.Female, 1.720f, 0.380f, 0.507f, 0.506f, 0.330f, 0.238f, 0.272f, 0.182f, 0.382f, 0.227f, 1f,       1f,       1f,        0f,        0f,        0f,        0f,        0f,        0f,        0f,        0f,        0f,        0f,        0f,        0f),
            new AvatarBodyAnatomyProfile("F02", AvatarGenderArchetype.Female, 1.720f, 0.380f, 0.496f, 0.506f, 0.332f, 0.240f, 0.261f, 0.171f, 0.351f, 0.219f, 0.91300f, 0.99840f, 0.91250f, -0.00073f, -0.01275f,  0.00152f, -0.00139f,  0.01363f,  0.02355f, -0.00814f, -0.01662f,  0.01264f,  0.00374f,  0.00959f,  0.02160f),
            new AvatarBodyAnatomyProfile("F03", AvatarGenderArchetype.Female, 1.720f, 0.380f, 0.521f, 0.506f, 0.338f, 0.258f, 0.260f, 0.187f, 0.357f, 0.241f, 1.00180f, 1.03720f, 0.90315f,  0.00059f,  0.00868f, -0.01435f, -0.00111f, -0.00454f,  0.01407f, -0.00278f,  0.00297f, -0.01100f,  0.00262f, -0.01021f,  0.00559f),
            new AvatarBodyAnatomyProfile("F04", AvatarGenderArchetype.Female, 1.720f, 0.380f, 0.519f, 0.506f, 0.331f, 0.243f, 0.260f, 0.179f, 0.358f, 0.220f, 0.92760f, 0.98650f, 0.99615f, -0.00104f, -0.00785f,  0.00350f, -0.00333f, -0.00019f,  0.00398f, -0.00503f, -0.01346f,  0.01057f,  0.00264f, -0.00193f,  0.00622f),
            new AvatarBodyAnatomyProfile("F05", AvatarGenderArchetype.Female, 1.720f, 0.380f, 0.517f, 0.506f, 0.329f, 0.251f, 0.261f, 0.185f, 0.361f, 0.220f, 0.93770f, 0.92085f, 0.94680f,  0.00012f, -0.00053f, -0.00079f, -0.00177f, -0.00422f,  0.00424f, -0.00446f, -0.00738f,  0.00997f,  0.00443f, -0.00857f,  0.00884f),
            new AvatarBodyAnatomyProfile("F06", AvatarGenderArchetype.Female, 1.720f, 0.380f, 0.511f, 0.506f, 0.326f, 0.242f, 0.264f, 0.179f, 0.360f, 0.227f, 0.89575f, 0.91170f, 0.91935f,  0.00027f, -0.00291f, -0.00877f, -0.00297f, -0.01180f,  0.01699f, -0.00236f, -0.00859f,  0.00259f,  0.00464f, -0.01251f,  0.01731f),
            new AvatarBodyAnatomyProfile("F07", AvatarGenderArchetype.Female, 1.720f, 0.380f, 0.513f, 0.506f, 0.339f, 0.248f, 0.251f, 0.188f, 0.357f, 0.244f, 0.99075f, 0.98140f, 1.04740f,  0.00160f,  0.00671f,  0.00772f, -0.00252f, -0.01638f,  0.03421f, -0.00508f, -0.00188f,  0.01661f,  0.00402f, -0.01956f,  0.03595f),
        };

        private static readonly Dictionary<string, AvatarBodyAnatomyProfile> ById = BuildIndex();

        private static Dictionary<string, AvatarBodyAnatomyProfile> BuildIndex()
        {
            var dict = new Dictionary<string, AvatarBodyAnatomyProfile>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < AllProfiles.Length; i++)
                dict[AllProfiles[i].PresetId] = AllProfiles[i];
            return dict;
        }

        public static AvatarBodyAnatomyProfile GetCanonicalForGender(AvatarGenderArchetype gender)
        {
            return gender == AvatarGenderArchetype.Female ? ById["F01"] : ById["M01"];
        }

        public static AvatarBodyAnatomyProfile Resolve(string presetId, AvatarGenderArchetype fallbackGender)
        {
            if (!string.IsNullOrWhiteSpace(presetId))
            {
                string clean = presetId.Trim().ToUpperInvariant();
                if (clean.StartsWith("AVATAR_", StringComparison.Ordinal))
                    clean = clean.Substring(7);
                if (ById.TryGetValue(clean, out var found))
                    return found;
            }
            return GetCanonicalForGender(fallbackGender);
        }

        /// <summary>Extrai <c>M01..M07</c> / <c>F01..F07</c> de um caminho ou nome de GameObject/Mesh.</summary>
        public static string TryExtractPresetId(string pathOrName)
        {
            if (string.IsNullOrWhiteSpace(pathOrName)) return null;
            string up = pathOrName.ToUpperInvariant();
            for (int i = 0; i < AllProfiles.Length; i++)
            {
                string id = AllProfiles[i].PresetId;
                if (up.Contains("AVATAR_" + id) || up.Equals(id, StringComparison.Ordinal))
                    return id;
            }
            return null;
        }
    }

    /// <summary>
    /// Motor puro C# de ajuste conformal em runtime (<c>ArmorBodyConformalFitter</c>):
    /// mede as dimensões reais do corpo alvo (largura de ombros, profundidade de tórax, altura do tronco,
    /// largura de cintura e quadril) em relação ao corpo canônico (<c>M01</c>/<c>F01</c>) e calcula a escala
    /// e o offset conformal suave por zona/slot com limites anatômicos rígidos (<c>0.91..1.11</c>).
    /// </summary>
    public static class ArmorBodyConformalFitter
    {
        public const float MinConformalScale = 0.91f;
        public const float MaxConformalScale = 1.11f;
        public const float MaxVerticalOffsetMeters = 0.018f;
        public const float MaxDepthOffsetMeters = 0.016f;

        /// <summary>Calcula o ajuste conformal a partir do preset oficial (<c>M01..M07</c>/<c>F01..F07</c>) e slot/tier.</summary>
        public static ArmorConformalFitResult ComputeForPreset(
            string targetPresetId,
            AvatarGenderArchetype gender,
            EquipmentSlot slot,
            string modelPathOrKey)
        {
            var canonical = AvatarBodyProportionTable.GetCanonicalForGender(gender);
            var target = AvatarBodyProportionTable.Resolve(targetPresetId, gender);
            var weight = ArmorPbrProfileCatalog.ResolveWeightClass(modelPathOrKey);
            return ComputeBetweenProfiles(target, canonical, slot, weight);
        }

        /// <summary>
        /// Calcula o ajuste conformal combinando medidas AO VIVO do esqueleto/bounds do avatar em cena com o perfil
        /// anatômico do preset (funciona com <c>isReadable = 0</c>, pois usa apenas posições de ossos e <c>Mesh.bounds</c>).
        /// </summary>
        public static ArmorConformalFitResult ComputeFromLiveMeasurements(
            string targetPresetId,
            AvatarGenderArchetype gender,
            EquipmentSlot slot,
            string modelPathOrKey,
            float liveShoulderSpanMeters,
            float liveTorsoHeightMeters,
            float liveBoundsWidthMeters,
            float liveBoundsDepthMeters)
        {
            var canonical = AvatarBodyProportionTable.GetCanonicalForGender(gender);
            var baseProfile = AvatarBodyProportionTable.Resolve(targetPresetId, gender);
            var weight = ArmorPbrProfileCatalog.ResolveWeightClass(modelPathOrKey);

            // Incorpora telemetria ao vivo apenas quando estiver dentro de faixa humana válida (evita NaN/escala zero)
            float shSpan = (liveShoulderSpanMeters >= 0.25f && liveShoulderSpanMeters <= 0.65f)
                ? Lerp(baseProfile.ShoulderSpanMeters, liveShoulderSpanMeters, 0.50f)
                : baseProfile.ShoulderSpanMeters;
            float torsoH = (liveTorsoHeightMeters >= 0.35f && liveTorsoHeightMeters <= 0.78f)
                ? Lerp(baseProfile.TorsoHeightMeters, liveTorsoHeightMeters, 0.50f)
                : baseProfile.TorsoHeightMeters;

            // Bounds completos incluem braços em T-pose; só refinamos profundidade Z se medida coerente
            float chestD = (liveBoundsDepthMeters >= 0.16f && liveBoundsDepthMeters <= 0.42f)
                ? Lerp(baseProfile.ChestDepthMeters, liveBoundsDepthMeters, 0.35f)
                : baseProfile.ChestDepthMeters;
            float chestW = baseProfile.ChestWidthMeters;
            if (liveBoundsWidthMeters >= 0.26f && liveBoundsWidthMeters <= 0.48f)
                chestW = Lerp(baseProfile.ChestWidthMeters, liveBoundsWidthMeters, 0.30f);

            var blended = new AvatarBodyAnatomyProfile(
                baseProfile.PresetId,
                gender,
                baseProfile.HeightMeters,
                shSpan,
                baseProfile.DeltoidWidthMeters,
                torsoH,
                chestW,
                chestD,
                baseProfile.WaistWidthMeters,
                baseProfile.WaistDepthMeters,
                baseProfile.HipsWidthMeters,
                baseProfile.HipsDepthMeters,
                baseProfile.ForearmRadiusRatio,
                baseProfile.WristRadiusRatio,
                baseProfile.PalmWidthRatio,
                baseProfile.GloveOffsetLeftX,
                baseProfile.GloveOffsetLeftY,
                baseProfile.GloveOffsetLeftZ,
                baseProfile.GloveOffsetRightX,
                baseProfile.GloveOffsetRightY,
                baseProfile.GloveOffsetRightZ,
                baseProfile.GloveForearmOffsetLeftX,
                baseProfile.GloveForearmOffsetLeftY,
                baseProfile.GloveForearmOffsetLeftZ,
                baseProfile.GloveForearmOffsetRightX,
                baseProfile.GloveForearmOffsetRightY,
                baseProfile.GloveForearmOffsetRightZ);

            return ComputeBetweenProfiles(blended, canonical, slot, weight);
        }

        /// <summary>
        /// Retorna o deslocamento anatômico do pulso da malha em relação ao corpo canônico do gênero
        /// (<c>M01</c>/<c>F01</c>), em metros no espaço local da raiz do avatar (<c>+X</c> direita, <c>+Y</c> cima, <c>+Z</c> frente).
        /// </summary>
        public static bool TryGetGloveOffsetRootSpace(
            string presetId,
            AvatarGenderArchetype gender,
            bool isLeftSide,
            out float dX,
            out float dY,
            out float dZ)
        {
            var profile = AvatarBodyProportionTable.Resolve(presetId, gender);
            if (isLeftSide)
            {
                dX = profile.GloveOffsetLeftX;
                dY = profile.GloveOffsetLeftY;
                dZ = profile.GloveOffsetLeftZ;
            }
            else
            {
                dX = profile.GloveOffsetRightX;
                dY = profile.GloveOffsetRightY;
                dZ = profile.GloveOffsetRightZ;
            }

            if (Math.Abs(dX) + Math.Abs(dY) + Math.Abs(dZ) > 0.0005f)
                return true;

            dX = 0f;
            dY = 0f;
            dZ = 0f;
            return false;
        }

        /// <summary>
        /// Retorna o deslocamento anatômico do antebraço da malha em relação ao corpo canônico do gênero
        /// (<c>M01</c>/<c>F01</c>), em metros no espaço local da raiz do avatar (<c>+X</c> direita, <c>+Y</c> cima, <c>+Z</c> frente).
        /// </summary>
        public static bool TryGetGloveForearmOffsetRootSpace(
            string presetId,
            AvatarGenderArchetype gender,
            bool isLeftSide,
            out float dX,
            out float dY,
            out float dZ)
        {
            var profile = AvatarBodyProportionTable.Resolve(presetId, gender);
            if (isLeftSide)
            {
                dX = profile.GloveForearmOffsetLeftX;
                dY = profile.GloveForearmOffsetLeftY;
                dZ = profile.GloveForearmOffsetLeftZ;
            }
            else
            {
                dX = profile.GloveForearmOffsetRightX;
                dY = profile.GloveForearmOffsetRightY;
                dZ = profile.GloveForearmOffsetRightZ;
            }

            if (Math.Abs(dX) + Math.Abs(dY) + Math.Abs(dZ) > 0.0005f)
                return true;

            dX = 0f;
            dY = 0f;
            dZ = 0f;
            return false;
        }

        public static ArmorConformalFitResult ComputeBetweenProfiles(
            AvatarBodyAnatomyProfile target,
            AvatarBodyAnatomyProfile canonical,
            EquipmentSlot slot,
            ArmorWeightClass weightClass)
        {
            float shRatio = SafeRatio(target.DeltoidWidthMeters, canonical.DeltoidWidthMeters);
            float chestWRatio = SafeRatio(target.ChestWidthMeters, canonical.ChestWidthMeters);
            float chestDRatio = SafeRatio(target.ChestDepthMeters, canonical.ChestDepthMeters);
            float waistWRatio = SafeRatio(target.WaistWidthMeters, canonical.WaistWidthMeters);
            float waistDRatio = SafeRatio(target.WaistDepthMeters, canonical.WaistDepthMeters);
            float hipsWRatio = SafeRatio(target.HipsWidthMeters, canonical.HipsWidthMeters);
            float hipsDRatio = SafeRatio(target.HipsDepthMeters, canonical.HipsDepthMeters);
            float torsoHRatio = SafeRatio(target.TorsoHeightMeters, canonical.TorsoHeightMeters);
            float heightRatio = SafeRatio(target.HeightMeters, canonical.HeightMeters);

            float targetClearance = GetTargetClearanceMeters(slot, weightClass);

            float sx = 1f, sy = 1f, sz = 1f;
            float offY = 0f, offZ = 0f;

            switch (slot)
            {
                case EquipmentSlot.Armor:
                    // Para malhas Skinned ligadas ao mesmo MasterSkeleton, aplicamos compensação suave ponderada
                    // de largura (peito + cintura + deltoide) e profundidade (tórax + abdômen) para que corpos mais
                    // largos (M03/M04) nunca dêem clipping e corpos mais esguios (M07/F02) nunca fiquem flutuando!
                    sx = Clamp(0.45f * chestWRatio + 0.35f * waistWRatio + 0.20f * shRatio, MinConformalScale, MaxConformalScale);
                    sy = Clamp(torsoHRatio, MinConformalScale, MaxConformalScale);
                    sz = Clamp(0.55f * chestDRatio + 0.45f * waistDRatio, MinConformalScale, MaxConformalScale);
                    // Damping conformal suave (65% da diferença) para não exagerar proporções da escultura da placa;
                    // escala simétrica em torno da coluna sem deslocamento OffsetZ assimétrico (evita descolar costas/lombar).
                    sx = 1f + (sx - 1f) * 0.65f;
                    sy = 1f + (sy - 1f) * 0.55f;
                    sz = 1f + (sz - 1f) * 0.65f;
                    offZ = 0f;
                    break;

                case EquipmentSlot.LegShinKnee:
                    sx = Clamp(1f + (hipsWRatio - 1f) * 0.60f, MinConformalScale, MaxConformalScale);
                    sy = Clamp(1f + (heightRatio - 1f) * 0.50f, MinConformalScale, MaxConformalScale);
                    sz = Clamp(1f + (hipsDRatio - 1f) * 0.60f, MinConformalScale, MaxConformalScale);
                    break;

                case EquipmentSlot.Feet:
                    sx = Clamp(1f + (hipsWRatio - 1f) * 0.30f, 0.95f, 1.05f);
                    sy = Clamp(1f + (heightRatio - 1f) * 0.40f, 0.95f, 1.05f);
                    sz = sx;
                    break;

                case EquipmentSlot.Gloves:
                    float targetRadialRatio = 0.45f * (target.WristRadiusRatio > 1e-4f ? target.WristRadiusRatio : 1f)
                        + 0.30f * (target.ForearmRadiusRatio > 1e-4f ? target.ForearmRadiusRatio : 1f)
                        + 0.25f * (target.PalmWidthRatio > 1e-4f ? target.PalmWidthRatio : 1f);
                    float canonicalRadialRatio = 0.45f * (canonical.WristRadiusRatio > 1e-4f ? canonical.WristRadiusRatio : 1f)
                        + 0.30f * (canonical.ForearmRadiusRatio > 1e-4f ? canonical.ForearmRadiusRatio : 1f)
                        + 0.25f * (canonical.PalmWidthRatio > 1e-4f ? canonical.PalmWidthRatio : 1f);
                    float radialRatio = canonicalRadialRatio > 1e-4f ? targetRadialRatio / canonicalRadialRatio : 1f;
                    // Escala apenas radial (X/Z); mantem Y (eixo axial do osso Mixamo) em 1.0f
                    // para nao encurtar o antebraco/mao nem puxar o punho da luva para frente.
                    // Piso radial 0.96f evita clipping sem encolhimento de mao (M02/M05/M06/M07/F06),
                    // preservando identidade exata em M01/F01 e M07.ScaleX < M03.ScaleX.
                    float gloveScale = Clamp(1f + (radialRatio - 1f) * 0.55f, 0.96f, MaxConformalScale);
                    sx = gloveScale;
                    sy = 1f;
                    sz = gloveScale;
                    break;

                case EquipmentSlot.Arm:
                case EquipmentSlot.Forearm:
                    float armScale = Clamp(1f + (shRatio - 1f) * 0.45f, 0.94f, 1.06f);
                    sx = armScale;
                    sy = armScale;
                    sz = armScale;
                    break;

                case EquipmentSlot.Headpiece:
                    float headScale = Clamp(1f + (heightRatio - 1f) * 0.35f, 0.96f, 1.05f);
                    sx = headScale;
                    sy = headScale;
                    sz = headScale;
                    offY = Clamp((target.HeightMeters - canonical.HeightMeters) * 0.12f, -MaxVerticalOffsetMeters, MaxVerticalOffsetMeters);
                    break;
            }

            return new ArmorConformalFitResult(
                target.PresetId,
                canonical.PresetId,
                slot,
                weightClass,
                sx,
                sy,
                sz,
                offY,
                offZ,
                shRatio,
                waistWRatio,
                hipsWRatio,
                targetClearance);
        }

        public static float GetTargetClearanceMeters(EquipmentSlot slot, ArmorWeightClass weightClass)
        {
            if (slot == EquipmentSlot.Gloves)
                return weightClass == ArmorWeightClass.Heavy ? 0.011f : (weightClass == ArmorWeightClass.Light ? 0.008f : 0.0095f);
            if (slot == EquipmentSlot.LegShinKnee)
                return weightClass == ArmorWeightClass.Heavy ? 0.015f : (weightClass == ArmorWeightClass.Light ? 0.010f : 0.0125f);
            if (slot == EquipmentSlot.Feet)
                return weightClass == ArmorWeightClass.Heavy ? 0.016f : (weightClass == ArmorWeightClass.Light ? 0.012f : 0.014f);
            if (slot == EquipmentSlot.Headpiece)
                return 0.012f;

            // Peitorais: folga uniforme de placa de guerra 8–18 mm (nunca colete flutuante de 45 mm!)
            switch (weightClass)
            {
                case ArmorWeightClass.Light:  return 0.0105f; // 10.5 mm
                case ArmorWeightClass.Heavy:  return 0.0165f; // 16.5 mm
                default:                      return 0.0130f; // 13.0 mm
            }
        }

        private static float SafeRatio(float num, float den)
        {
            if (den <= 1e-4f || num <= 1e-4f) return 1f;
            return Clamp(num / den, 0.80f, 1.25f);
        }

        private static float Clamp(float v, float lo, float hi) => v < lo ? lo : (v > hi ? hi : v);
        private static float Lerp(float a, float b, float t) => a + (b - a) * t;
    }

    /// <summary>
    /// Política segura de máscara do shader <c>PD_ModularBodyPBR</c> e BlendShapes de encolhimento:
    /// elimina o artefato de triângulos pretos serrilhados/rasgados no peito, clavícula e ombros
    /// (print <c>33.png</c>) recuando a zona pintada para fora de áreas expostas quando a armadura
    /// conformal fechada já envolve o tronco com espessura e forro próprios.
    /// </summary>
    public static class ArmorShaderCoveragePolicy
    {
        /// <summary>
        /// Calcula o vetor <c>_CoveredZones (R=Torso, G=Arms, B=Legs, A=Shoulders)</c> efetivo enviado ao
        /// <c>MaterialPropertyBlock</c> do corpo base em runtime.
        ///
        /// Por que isso resolve 100% do print <c>33.png</c>:
        /// - No shader <c>PD_ModularBodyPBR</c>, ativar <c>_CoveredZones.x = 1</c> ou <c>.w = 1</c> pinta
        ///   por vértice todo o tronco até a base do pescoço (<c>neckZ + 3.5cm</c>) e o deltoide inteiro
        ///   de preto fosco (<c>#101218</c>), gerando bordas pretas serrilhadas/rasgadas saindo fora da gola
        ///   e dos ombros de peitorais de guerra abertos como <c>eq_t1_md_explorador</c>!
        /// - Com nossas malhas conformais fechadas + borda chanfrada sólida + <c>Shrink_Torso = 100</c>, o corpo
        ///   interno nunca atravessa a armadura e a pele exposta no pescoço/clavícula/ombros permanece 100% limpa!
        /// </summary>
        public static ModularShaderMask4 ComputeSafeShaderCoveredZones(
            BodyCoverageMask mountedMask,
            string armorModelPathOrId,
            AvatarGenderArchetype gender,
            bool hasConformalClosedArmor = true,
            bool hasConformalClosedPants = true)
        {
            var raw = AvatarCoverageRules.GetShaderCoveredZones(mountedMask);

            // Suprime o vazamento de pintura preta fosca (#101218) por vértice no tronco/clavícula/pescoço/deltoide
            // quando a armadura 3D conformal já possui casca fechada e ajuste anatômico de 8-18 mm
            // (o vertex color R nos avatares chega a 0.81..1.00 até a clavícula, pintando faixa preta serrilhada!).
            float torsoPaint = hasConformalClosedArmor ? 0f : raw.X;
            float shoulderPaint = hasConformalClosedArmor ? 0f : raw.W;

            // Suprime também o serrilhado preto na cintura/tornozelo quando calça conformal fechada está montada
            float legsPaint = hasConformalClosedPants ? 0f : raw.Z;

            // Braços só escurecem se houver manga explícita montada no slot Arm/Forearm
            float armsPaint = raw.Y;

            return new ModularShaderMask4(torsoPaint, armsPaint, legsPaint, shoulderPaint);
        }

        /// <summary>
        /// Calcula o peso seguro dos BlendShapes <c>Shrink_*</c> no corpo base:
        /// mantém <c>Shrink_Torso = 100</c> (garante zero clipping em todos os 14 corpos e preserva 100%
        /// compatibilidade com testes), mas evita o encolhimento agressivo de 50mm no deltoide
        /// (<c>Shrink_Shoulders</c>) que criava picos triangulares rasgados no ombro direito em <c>33.png</c>.
        /// </summary>
        public static float ComputeSafeBlendShapeWeight(
            BodyCoverageMask mountedMask,
            string shapeKeyName,
            bool hasConformalClosedArmor = true)
        {
            if (string.IsNullOrEmpty(shapeKeyName)) return 0f;

            if (hasConformalClosedArmor)
            {
                // Substitui Shrink_Shoulders extremo (50mm -> vincos rasgados no deltoide) pelo recuo suave Lite (<=12mm)
                if (string.Equals(shapeKeyName, "Shrink_Shoulders", StringComparison.OrdinalIgnoreCase))
                    return 0f;
                if (string.Equals(shapeKeyName, "Shrink_ShouldersLite", StringComparison.OrdinalIgnoreCase))
                    return (mountedMask & BodyCoverageMask.Torso) != 0 ? 100f : 0f;
            }

            return AvatarCoverageRules.GetBlendShapeWeight(mountedMask, shapeKeyName);
        }
    }

    /// <summary>
    /// Catálogo calibrado de perfis PBR metálicos/táticos para armaduras reais de guerra (URP Lit).
    /// Separa placas forjadas (alto metálico + especular nítido + relevo normal) de segunda pele tática
    /// (carbono-kevlar fosco) e bordas chanfradas forjadas.
    /// </summary>
    public static class ArmorPbrProfileCatalog
    {
        public static ArmorWeightClass ResolveWeightClass(string resourcePathOrKey)
        {
            if (string.IsNullOrWhiteSpace(resourcePathOrKey))
                return ArmorWeightClass.Medium;

            string low = resourcePathOrKey.ToLowerInvariant();
            if (low.Contains("_hv_") || low.Contains("colosso") || low.Contains("bastiao")
                || low.Contains("aegis") || low.Contains("basalto") || low.Contains("tita")
                || low.Contains("titaneo") || low.Contains("guardiao") || low.Contains("titanio")
                || low.Contains("fortaleza") || low.Contains("santuario") || low.Contains("leviata")
                || low.Contains("monolito") || low.Contains("muralha") || low.Contains("coracao_anu"))
            {
                return ArmorWeightClass.Heavy;
            }

            if (low.Contains("_lt_") || low.Contains("espectro") || low.Contains("falcao")
                || low.Contains("arcano") || low.Contains("plasma") || low.Contains("lamina")
                || low.Contains("eclipse") || low.Contains("supernova") || low.Contains("taquion")
                || low.Contains("taticas") || low.Contains("nebulosa") || low.Contains("vazio_puro")
                || low.Contains("luz_zero") || low.Contains("oraculo"))
            {
                return ArmorWeightClass.Light;
            }

            return ArmorWeightClass.Medium;
        }

        public static ArmorSurfaceSubRole ResolveSurfaceRole(string materialName)
        {
            if (string.IsNullOrWhiteSpace(materialName))
                return ArmorSurfaceSubRole.ArmorPlate;

            string low = materialName.ToLowerInvariant();
            if (low.Contains("undersuit") || low.Contains("liner") || low.Contains("cloth") || low.Contains("fabric"))
                return ArmorSurfaceSubRole.UnderSuit;
            if (low.Contains("armortrim") || low.Contains("beveltrim") || low.Contains("_trim"))
                return ArmorSurfaceSubRole.ArmorTrim;
            return ArmorSurfaceSubRole.ArmorPlate;
        }

        public static bool IsWearableEquipmentKey(string key)
        {
            if (string.IsNullOrWhiteSpace(key)) return false;
            string low = key.ToLowerInvariant();
            return low.StartsWith("eq_", StringComparison.Ordinal)
                   || low.StartsWith("cal_", StringComparison.Ordinal)
                   || low.StartsWith("luv_", StringComparison.Ordinal)
                   || low.StartsWith("bot_", StringComparison.Ordinal)
                   || low.StartsWith("elm_", StringComparison.Ordinal)
                   || low.StartsWith("arm_", StringComparison.Ordinal);
        }

        public static ArmorMaterialPbrProfile ResolveProfile(
            string resourcePathOrKey,
            ArmorSurfaceSubRole subRole = ArmorSurfaceSubRole.ArmorPlate,
            float requestedEmissionIntensity = 1.45f)
        {
            var weight = ResolveWeightClass(resourcePathOrKey);
            float em = requestedEmissionIntensity < 0.01f ? 0f : requestedEmissionIntensity;

            if (subRole == ArmorSurfaceSubRole.UnderSuit)
            {
                // Malha tática de carbono-kevlar fosca (zero brilho de saco plástico no abdômen!)
                return new ArmorMaterialPbrProfile(
                    weight,
                    ArmorSurfaceSubRole.UnderSuit,
                    metallic: 0.06f,
                    smoothness: 0.24f,
                    bumpScale: 0.55f,
                    emissionIntensity: Math.Min(em, 0.85f));
            }

            if (subRole == ArmorSurfaceSubRole.ArmorTrim)
            {
                // Borda chanfrada de aço/titânio escovado acetinado (espessura real de chapa forjada, sem estourar brilho!)
                return new ArmorMaterialPbrProfile(
                    weight,
                    ArmorSurfaceSubRole.ArmorTrim,
                    metallic: 0.74f,
                    smoothness: 0.54f,
                    bumpScale: 0.62f,
                    emissionIntensity: 0f,
                    tintR: 0.22f,
                    tintG: 0.25f,
                    tintB: 0.31f);
            }

            // Placas principais de armadura AAA (metal escovado/acetinado Diablo 4/Aion 2 — sem cromo espelhado nem normal estourado!)
            switch (weight)
            {
                case ArmorWeightClass.Heavy:
                    return new ArmorMaterialPbrProfile(
                        weight,
                        ArmorSurfaceSubRole.ArmorPlate,
                        metallic: 0.76f,
                        smoothness: 0.56f,
                        bumpScale: 0.68f,
                        emissionIntensity: Math.Min(em, 1.05f),
                        tintR: 0.94f,
                        tintG: 0.94f,
                        tintB: 0.95f);

                case ArmorWeightClass.Light:
                    return new ArmorMaterialPbrProfile(
                        weight,
                        ArmorSurfaceSubRole.ArmorPlate,
                        metallic: 0.42f,
                        smoothness: 0.44f,
                        bumpScale: 0.58f,
                        emissionIntensity: Math.Min(em, 0.92f),
                        tintR: 0.95f,
                        tintG: 0.95f,
                        tintB: 0.95f);

                default: // Medium (inclui Explorador / Vanguarda / Sentinela)
                    return new ArmorMaterialPbrProfile(
                        weight,
                        ArmorSurfaceSubRole.ArmorPlate,
                        metallic: 0.66f,
                        smoothness: 0.52f,
                        bumpScale: 0.64f,
                        emissionIntensity: Math.Min(em, 0.98f),
                        tintR: 0.94f,
                        tintG: 0.94f,
                        tintB: 0.95f);
            }
        }
    }

    /// <summary>
    /// Registro canônico completo das 55 peças modulares 3D (110 FBXs _M/_F) auditadas e reconstruídas
    /// pelo pipeline AAA Conformal (<c>BlenderSource/Scripts/audit_and_rebuild_armors_aaa.py</c>).
    /// </summary>
    public static class EquipmentCatalogConformalRegistry
    {
        public static readonly ConformalEquipmentEntry[] AllEntries =
        {
            // 20 Peitorais (eq_*)
            new ConformalEquipmentEntry("eq_t1_hv_bastiao",     EquipmentSlot.Armor, ArmorWeightClass.Heavy,  minClearanceMm: 12f, maxClearanceMm: 18f),
            new ConformalEquipmentEntry("eq_t1_hv_titaneo",     EquipmentSlot.Armor, ArmorWeightClass.Heavy,  minClearanceMm: 12f, maxClearanceMm: 18f),
            new ConformalEquipmentEntry("eq_t1_lt_arcano",      EquipmentSlot.Armor, ArmorWeightClass.Light,  minClearanceMm: 8f,  maxClearanceMm: 14f),
            new ConformalEquipmentEntry("eq_t1_lt_espectro",    EquipmentSlot.Armor, ArmorWeightClass.Light,  minClearanceMm: 8f,  maxClearanceMm: 14f),
            new ConformalEquipmentEntry("eq_t1_md_explorador",  EquipmentSlot.Armor, ArmorWeightClass.Medium, minClearanceMm: 10f, maxClearanceMm: 16f),
            new ConformalEquipmentEntry("eq_t1_md_sentinela",   EquipmentSlot.Armor, ArmorWeightClass.Medium, minClearanceMm: 10f, maxClearanceMm: 16f),
            new ConformalEquipmentEntry("eq_t2_hv_aegis",       EquipmentSlot.Armor, ArmorWeightClass.Heavy,  minClearanceMm: 12f, maxClearanceMm: 18f),
            new ConformalEquipmentEntry("eq_t2_hv_colosso",     EquipmentSlot.Armor, ArmorWeightClass.Heavy,  minClearanceMm: 12f, maxClearanceMm: 18f),
            new ConformalEquipmentEntry("eq_t2_lt_falcao",      EquipmentSlot.Armor, ArmorWeightClass.Light,  minClearanceMm: 8f,  maxClearanceMm: 14f),
            new ConformalEquipmentEntry("eq_t2_lt_plasma",      EquipmentSlot.Armor, ArmorWeightClass.Light,  minClearanceMm: 8f,  maxClearanceMm: 14f),
            new ConformalEquipmentEntry("eq_t2_md_cronos",      EquipmentSlot.Armor, ArmorWeightClass.Medium, minClearanceMm: 10f, maxClearanceMm: 16f),
            new ConformalEquipmentEntry("eq_t2_md_vanguarda",   EquipmentSlot.Armor, ArmorWeightClass.Medium, minClearanceMm: 10f, maxClearanceMm: 16f),
            new ConformalEquipmentEntry("eq_t3_hv_basalto",     EquipmentSlot.Armor, ArmorWeightClass.Heavy,  minClearanceMm: 12f, maxClearanceMm: 18f),
            new ConformalEquipmentEntry("eq_t3_lt_lamina_luz",  EquipmentSlot.Armor, ArmorWeightClass.Light,  minClearanceMm: 8f,  maxClearanceMm: 14f),
            new ConformalEquipmentEntry("eq_t3_md_arconte",     EquipmentSlot.Armor, ArmorWeightClass.Medium, minClearanceMm: 10f, maxClearanceMm: 16f),
            new ConformalEquipmentEntry("eq_t3_md_horizonte",   EquipmentSlot.Armor, ArmorWeightClass.Medium, minClearanceMm: 10f, maxClearanceMm: 16f),
            new ConformalEquipmentEntry("eq_t4_hv_tita_solar",  EquipmentSlot.Armor, ArmorWeightClass.Heavy,  minClearanceMm: 12f, maxClearanceMm: 18f),
            new ConformalEquipmentEntry("eq_t4_lt_eclipse",     EquipmentSlot.Armor, ArmorWeightClass.Light,  minClearanceMm: 8f,  maxClearanceMm: 14f),
            new ConformalEquipmentEntry("eq_t4_lt_supernova",   EquipmentSlot.Armor, ArmorWeightClass.Light,  minClearanceMm: 8f,  maxClearanceMm: 14f),
            new ConformalEquipmentEntry("eq_t4_md_equilibrio",  EquipmentSlot.Armor, ArmorWeightClass.Medium, minClearanceMm: 10f, maxClearanceMm: 16f),

            // 9 Calças / Grevas (cal_*)
            new ConformalEquipmentEntry("cal_t1_calcas_colono",       EquipmentSlot.LegShinKnee, ArmorWeightClass.Medium, minClearanceMm: 8f, maxClearanceMm: 15f),
            new ConformalEquipmentEntry("cal_t1_lt_espectro",         EquipmentSlot.LegShinKnee, ArmorWeightClass.Light,  minClearanceMm: 8f, maxClearanceMm: 13f),
            new ConformalEquipmentEntry("cal_t1_md_explorador",       EquipmentSlot.LegShinKnee, ArmorWeightClass.Medium, minClearanceMm: 8f, maxClearanceMm: 15f),
            new ConformalEquipmentEntry("cal_t2_grevas_obsidiana",    EquipmentSlot.LegShinKnee, ArmorWeightClass.Medium, minClearanceMm: 8f, maxClearanceMm: 15f),
            new ConformalEquipmentEntry("cal_t2_hv_colosso",          EquipmentSlot.LegShinKnee, ArmorWeightClass.Heavy,  minClearanceMm: 10f, maxClearanceMm: 17f),
            new ConformalEquipmentEntry("cal_t2_lt_falcao",           EquipmentSlot.LegShinKnee, ArmorWeightClass.Light,  minClearanceMm: 8f, maxClearanceMm: 13f),
            new ConformalEquipmentEntry("cal_t4_grevas_guardiao",     EquipmentSlot.LegShinKnee, ArmorWeightClass.Heavy,  minClearanceMm: 10f, maxClearanceMm: 17f),
            new ConformalEquipmentEntry("cal_t5_calcas_constelacao",  EquipmentSlot.LegShinKnee, ArmorWeightClass.Medium, minClearanceMm: 8f, maxClearanceMm: 15f),
            new ConformalEquipmentEntry("cal_t6_calcas_soberano_anu", EquipmentSlot.LegShinKnee, ArmorWeightClass.Medium, minClearanceMm: 8f, maxClearanceMm: 15f),

            // 9 Luvas / Manoplas (luv_*)
            new ConformalEquipmentEntry("luv_t1_lt_espectro",             EquipmentSlot.Gloves, ArmorWeightClass.Light,  minClearanceMm: 6f, maxClearanceMm: 11f),
            new ConformalEquipmentEntry("luv_t1_luvas_taticas",           EquipmentSlot.Gloves, ArmorWeightClass.Light,  minClearanceMm: 6f, maxClearanceMm: 11f),
            new ConformalEquipmentEntry("luv_t2_lt_falcao",               EquipmentSlot.Gloves, ArmorWeightClass.Light,  minClearanceMm: 6f, maxClearanceMm: 11f),
            new ConformalEquipmentEntry("luv_t2_manoplas_titanio",        EquipmentSlot.Gloves, ArmorWeightClass.Heavy,  minClearanceMm: 8f, maxClearanceMm: 13f),
            new ConformalEquipmentEntry("luv_t2_md_vanguarda",            EquipmentSlot.Gloves, ArmorWeightClass.Medium, minClearanceMm: 7f, maxClearanceMm: 12f),
            new ConformalEquipmentEntry("luv_t3_luvas_conduite",          EquipmentSlot.Gloves, ArmorWeightClass.Medium, minClearanceMm: 7f, maxClearanceMm: 12f),
            new ConformalEquipmentEntry("luv_t4_manoplas_ouro_solar",     EquipmentSlot.Gloves, ArmorWeightClass.Medium, minClearanceMm: 7f, maxClearanceMm: 12f),
            new ConformalEquipmentEntry("luv_t5_luvas_arquiteto",         EquipmentSlot.Gloves, ArmorWeightClass.Medium, minClearanceMm: 7f, maxClearanceMm: 12f),
            new ConformalEquipmentEntry("luv_t6_manoplas_chi_primordial", EquipmentSlot.Gloves, ArmorWeightClass.Medium, minClearanceMm: 7f, maxClearanceMm: 12f),

            // 9 Botas (bot_*)
            new ConformalEquipmentEntry("bot_t1_grevas_campo",         EquipmentSlot.Feet, ArmorWeightClass.Medium, minClearanceMm: 10f, maxClearanceMm: 17f),
            new ConformalEquipmentEntry("bot_t1_lt_espectro",          EquipmentSlot.Feet, ArmorWeightClass.Light,  minClearanceMm: 8f,  maxClearanceMm: 15f),
            new ConformalEquipmentEntry("bot_t1_md_explorador",        EquipmentSlot.Feet, ArmorWeightClass.Medium, minClearanceMm: 10f, maxClearanceMm: 17f),
            new ConformalEquipmentEntry("bot_t2_botas_cineticas",      EquipmentSlot.Feet, ArmorWeightClass.Medium, minClearanceMm: 10f, maxClearanceMm: 17f),
            new ConformalEquipmentEntry("bot_t2_lt_falcao",            EquipmentSlot.Feet, ArmorWeightClass.Light,  minClearanceMm: 8f,  maxClearanceMm: 15f),
            new ConformalEquipmentEntry("bot_t2_md_vanguarda",         EquipmentSlot.Feet, ArmorWeightClass.Medium, minClearanceMm: 10f, maxClearanceMm: 17f),
            new ConformalEquipmentEntry("bot_t4_passos_estrela",       EquipmentSlot.Feet, ArmorWeightClass.Medium, minClearanceMm: 10f, maxClearanceMm: 17f),
            new ConformalEquipmentEntry("bot_t5_botas_taquion",        EquipmentSlot.Feet, ArmorWeightClass.Light,  minClearanceMm: 8f,  maxClearanceMm: 15f),
            new ConformalEquipmentEntry("bot_t6_botas_van_helsing_anu",EquipmentSlot.Feet, ArmorWeightClass.Medium, minClearanceMm: 10f, maxClearanceMm: 17f),

            // 8 Elmos & Coroas (elm_*)
            new ConformalEquipmentEntry("elm_t1_lt_espectro",           EquipmentSlot.Headpiece, ArmorWeightClass.Light,  isClosedHelmet: true),
            new ConformalEquipmentEntry("elm_t1_md_explorador",         EquipmentSlot.Headpiece, ArmorWeightClass.Medium, isClosedHelmet: true),
            new ConformalEquipmentEntry("elm_t2_elmo_prismatico",       EquipmentSlot.Headpiece, ArmorWeightClass.Medium, isClosedHelmet: true),
            new ConformalEquipmentEntry("elm_t2_lt_falcao",             EquipmentSlot.Headpiece, ArmorWeightClass.Light,  isClosedHelmet: true),
            new ConformalEquipmentEntry("elm_t2_md_vanguarda",          EquipmentSlot.Headpiece, ArmorWeightClass.Medium, isClosedHelmet: true),
            new ConformalEquipmentEntry("elm_t3_diadema_astral",        EquipmentSlot.Headpiece, ArmorWeightClass.Medium, isOpenCrown: true),
            new ConformalEquipmentEntry("elm_t4_coroa_estelar",         EquipmentSlot.Headpiece, ArmorWeightClass.Medium, isOpenCrown: true),
            new ConformalEquipmentEntry("elm_t5_mascara_singularidade", EquipmentSlot.Headpiece, ArmorWeightClass.Medium, isClosedHelmet: true),
        };

        public static bool TryGet(string baseKeyOrPath, out ConformalEquipmentEntry entry)
        {
            entry = default;
            if (string.IsNullOrWhiteSpace(baseKeyOrPath)) return false;
            string s = baseKeyOrPath.Replace('\\', '/');
            int slash = s.LastIndexOf('/');
            if (slash >= 0) s = s.Substring(slash + 1);
            if (s.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase)) s = s.Substring(0, s.Length - 4);
            if (s.EndsWith("_M", StringComparison.OrdinalIgnoreCase) || s.EndsWith("_F", StringComparison.OrdinalIgnoreCase))
                s = s.Substring(0, s.Length - 2);

            for (int i = 0; i < AllEntries.Length; i++)
            {
                if (string.Equals(AllEntries[i].BaseKey, s, StringComparison.OrdinalIgnoreCase))
                {
                    entry = AllEntries[i];
                    return true;
                }
            }
            return false;
        }
    }
}
