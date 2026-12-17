using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Items;

namespace PlanetDiscover.Core.Characters
{
    public enum AvatarGenderArchetype
    {
        Male = 0,
        Female = 1
    }

    public enum AvatarPreviewAttireMode
    {
        BaseUndersuit = 0,
        StarterG1Armor = 1,
        MasterG5Preview = 2
    }

    [Flags]
    public enum BodyCoverageMask
    {
        None = 0,
        Torso = 1 << 0,
        Arms = 1 << 1,
        Hands = 1 << 2,
        Legs = 1 << 3,
        Feet = 1 << 4,
        HideHair = 1 << 5,
        HideHead = 1 << 6,
        /// <summary>Peça cobre o deltoide (ombreira real medida): só então o ombro vira segunda pele + Shrink_Shoulders.</summary>
        Shoulders = 1 << 7
    }

    public enum ModularArmorAttachmentKind
    {
        None = 0,
        SkinnedModular = 1,
        SkinnedFullOutfit = 2,
        RigidSocket = 3
    }

    /// <summary>
    /// Vetor 4D puro C# (zero UnityEngine) usado para repassar máscaras do corpo modular ao shader URP.
    /// </summary>
    public readonly struct ModularShaderMask4
    {
        public readonly float X;
        public readonly float Y;
        public readonly float Z;
        public readonly float W;

        public ModularShaderMask4(float x, float y, float z, float w)
        {
            X = x;
            Y = y;
            Z = z;
            W = w;
        }
    }

    public sealed class AvatarBodyPresetSpec
    {
        public string PresetId;
        public AvatarGenderArchetype Gender;
        public float TargetHeightMeters;
        public string DisplayLabelPt;
        public string LineageTagPt;
        public string FallbackPortraitId;
        public string SkinAccentHex;

        public string ModelResourcePath => "Models/Characters/Avatars/Avatar_" + PresetId;
        public string PortraitResourcePath => "Textures/UI/Avatars/portrait_" + PresetId;
    }

    public sealed class StarterArcanaClassPreviewSpec
    {
        public string ClassId;
        public string TitlePt;
        public string RoleTagPt;
        public string WeaponSummaryPt;
        public string StarterSkillSummaryPt;
        public float BarVitality;      // 0..1
        public float BarPhysicalPower; // 0..1
        public float BarAetherSynergy; // 0..1
        public float BarMobility;      // 0..1
        public string PreviewG1ArmorId;
        public string PreviewG1LegsId;
        public string PreviewG1GlovesId;
        public string PreviewG1BootsId;
        public string PreviewG5HeadId;
        public string PreviewG5ArmorId;
        public string PreviewG5LegsId;
        public string PreviewG5GlovesId;
        public string PreviewG5BootsId;
        public string PreviewG5ClassModelId;
    }

    public sealed class ModularEquipmentVisualSpec
    {
        public string ItemId;
        public EquipmentSlot Slot;
        public ModularArmorAttachmentKind AttachmentKind;
        public BodyCoverageMask CoverageMask;
        public string ResourceBasePath; // Ex: Models/Equipment/Sets/<set>/<piece> (recebe sufixo _M / _F)
        public string SocketBoneName;   // Head, LeftShoulder, RightHand, Spine2 (quando RigidSocket ou fallback rígido)
        public string MirrorSocketBoneName; // Osso espelhado quando AttachToBothSides == true (ex.: RightShoulder, LeftHand)
        public bool AttachToBothSides;
        public float SoleThicknessMeters;
        public float GloveOuterRadiusOffsetMeters;
    }

    /// <summary>
    /// Dados canônicos de customização do Avatar do Jogador (Slot PT 1), persistidos nos 4 slots locais
    /// e no payload de sync da VPS. 100% C# puro (PlanetDiscover.Core, zero UnityEngine).
    /// </summary>
    [Serializable]
    public sealed class AvatarCustomizationData
    {
        public const int MinDisplayNameLength = 3;
        public const int MaxDisplayNameLength = 16;
        public const string DefaultBodyPresetMale = "M01";
        public const string DefaultBodyPresetFemale = "F01";
        public const string StarterClassSucateiro = "sucateiro";
        public const string StarterClassBioAlquimista = "bio_alquimista";
        public const string CanonicalAllyKael = "Kael";
        public const string CanonicalAllyAelira = "Aelira";
        public const string CanonicalAllyUnitIdKael = "ally_kael_anu";
        public const string CanonicalAllyUnitIdAelira = "ally_aelira_anu";
        public const string AvatarLeaderUnitId = "hero_avatar";

        public bool IsConfigured;
        public string BodyPresetId = DefaultBodyPresetMale;
        public AvatarGenderArchetype GenderArchetype = AvatarGenderArchetype.Male;
        public string DisplayName = "Viajante";
        public string ArcanaClassId = StarterClassSucateiro;
        public string ClonePathId = ClonePathCatalog.PathSolId;
        public string CanonicalAllyId = CanonicalAllyKael;
        public int PreferredSaveSlot = 1;

        public bool IsFemale => GenderArchetype == AvatarGenderArchetype.Female;
        public float TargetHeightMeters => IsFemale ? 1.72f : 1.82f;
        public bool CanonicalAllyIsFemale => string.Equals(CanonicalAllyId, CanonicalAllyAelira, StringComparison.OrdinalIgnoreCase);
        public string CanonicalAllyUnitId => CanonicalAllyIsFemale ? CanonicalAllyUnitIdAelira : CanonicalAllyUnitIdKael;
        public string BodyModelResourcePath => "Models/Characters/Avatars/Avatar_" + NormalizePresetId(BodyPresetId, IsFemale);

        public AvatarCustomizationData Clone()
        {
            return new AvatarCustomizationData
            {
                IsConfigured = IsConfigured,
                BodyPresetId = BodyPresetId,
                GenderArchetype = GenderArchetype,
                DisplayName = DisplayName,
                ArcanaClassId = ArcanaClassId,
                ClonePathId = ClonePathCatalog.NormalizePathId(ClonePathId),
                CanonicalAllyId = CanonicalAllyId,
                PreferredSaveSlot = PreferredSaveSlot
            };
        }

        public void Sanitize()
        {
            BodyPresetId = NormalizePresetId(BodyPresetId, GenderArchetype == AvatarGenderArchetype.Female);
            GenderArchetype = BodyPresetId.StartsWith("F", StringComparison.OrdinalIgnoreCase)
                ? AvatarGenderArchetype.Female
                : AvatarGenderArchetype.Male;

            if (!ValidateDisplayName(DisplayName, out string cleanName, out _))
                cleanName = IsFemale ? "Lyra" : "Orion";
            DisplayName = cleanName;

            if (string.IsNullOrWhiteSpace(ArcanaClassId))
                ArcanaClassId = StarterClassSucateiro;
            else
                ArcanaClassId = ArcanaClassId.Trim().ToLowerInvariant();

            ClonePathId = ClonePathCatalog.NormalizePathId(ClonePathId);
            CanonicalAllyId = NormalizeCanonicalAllyId(CanonicalAllyId);
            if (PreferredSaveSlot < 1 || PreferredSaveSlot > 4)
                PreferredSaveSlot = 1;
        }

        public static string NormalizePresetId(string rawPresetId, bool fallbackFemale = false)
        {
            if (!string.IsNullOrWhiteSpace(rawPresetId))
            {
                string upper = rawPresetId.Trim().ToUpperInvariant();
                if (AvatarPresetCatalog.Exists(upper))
                    return upper;
            }
            return fallbackFemale ? DefaultBodyPresetFemale : DefaultBodyPresetMale;
        }

        public static string NormalizeStarterClassId(string rawClassId)
        {
            if (!string.IsNullOrWhiteSpace(rawClassId))
            {
                string clean = rawClassId.Trim().ToLowerInvariant();
                if (string.Equals(clean, StarterClassBioAlquimista, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(clean, "bioalquimista", StringComparison.OrdinalIgnoreCase))
                    return StarterClassBioAlquimista;
                if (string.Equals(clean, StarterClassSucateiro, StringComparison.OrdinalIgnoreCase))
                    return StarterClassSucateiro;
            }
            return StarterClassSucateiro;
        }

        public static string NormalizeCanonicalAllyId(string rawAllyId)
        {
            if (!string.IsNullOrWhiteSpace(rawAllyId))
            {
                string clean = rawAllyId.Trim();
                if (string.Equals(clean, CanonicalAllyAelira, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(clean, "princess", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(clean, "female", StringComparison.OrdinalIgnoreCase))
                    return CanonicalAllyAelira;
            }
            return CanonicalAllyKael;
        }

        /// <summary>
        /// Valida o nome do Avatar (3–16 caracteres Unicode: compatível com acentos PT/FR/DE, Chinês e Árabe RTL,
        /// bloqueando caracteres de controle, markup HTML/RichText e barras).
        /// </summary>
        public static bool ValidateDisplayName(string raw, out string cleaned, out string errorKey)
        {
            cleaned = "";
            errorKey = "";
            if (string.IsNullOrWhiteSpace(raw))
            {
                errorKey = "avatar_name_empty";
                return false;
            }

            var sb = new StringBuilder(raw.Length);
            bool prevSpace = false;
            for (int i = 0; i < raw.Length; i++)
            {
                char ch = raw[i];
                if (char.IsControl(ch))
                {
                    errorKey = "avatar_name_invalid_chars";
                    return false;
                }
                if (ch == '<' || ch == '>' || ch == '{' || ch == '}' || ch == '/' || ch == '\\' || ch == '|' || ch == '"' || ch == '`')
                {
                    errorKey = "avatar_name_invalid_chars";
                    return false;
                }
                if (char.IsWhiteSpace(ch))
                {
                    if (sb.Length == 0 || prevSpace) continue;
                    sb.Append(' ');
                    prevSpace = true;
                    continue;
                }

                var cat = CharUnicodeInfo.GetUnicodeCategory(ch);
                bool allowed =
                    char.IsLetterOrDigit(ch)
                    || cat == UnicodeCategory.NonSpacingMark
                    || cat == UnicodeCategory.SpacingCombiningMark
                    || ch == '-'
                    || ch == '\''
                    || ch == '\u2019'
                    || ch == '_';
                if (!allowed)
                {
                    errorKey = "avatar_name_invalid_chars";
                    return false;
                }
                sb.Append(ch);
                prevSpace = false;
            }

            cleaned = sb.ToString().Trim();
            int textLen = new StringInfo(cleaned).LengthInTextElements;
            if (textLen < MinDisplayNameLength)
            {
                errorKey = "avatar_name_too_short";
                return false;
            }
            if (textLen > MaxDisplayNameLength)
            {
                errorKey = "avatar_name_too_long";
                return false;
            }
            return true;
        }

        /// <summary>
        /// Migra automaticamente um save antigo (sem AvatarCustomizationData explícito) preservando
        /// nome, gênero e classe do jogador sem quebrar a campanha nem a party existente.
        /// </summary>
        public static AvatarCustomizationData CreateLegacyMigrated(string heroName, bool heroIsFemale, string arcanaClassId = null)
        {
            var data = new AvatarCustomizationData
            {
                IsConfigured = false, // marca que veio de save legado (não força reescrita destrutiva da PT antiga)
                BodyPresetId = heroIsFemale ? DefaultBodyPresetFemale : DefaultBodyPresetMale,
                GenderArchetype = heroIsFemale ? AvatarGenderArchetype.Female : AvatarGenderArchetype.Male,
                DisplayName = string.IsNullOrWhiteSpace(heroName) ? (heroIsFemale ? "Aelira" : "Kael") : heroName.Trim(),
                ArcanaClassId = string.IsNullOrWhiteSpace(arcanaClassId) ? StarterClassSucateiro : arcanaClassId.Trim().ToLowerInvariant(),
                ClonePathId = ClonePathCatalog.PathSolId,
                CanonicalAllyId = heroIsFemale ? CanonicalAllyAelira : CanonicalAllyKael,
                PreferredSaveSlot = 1
            };
            if (!ValidateDisplayName(data.DisplayName, out string clean, out _))
                clean = heroIsFemale ? "Aelira" : "Kael";
            data.DisplayName = clean;
            return data;
        }
    }

    /// <summary>
    /// Catálogo oficial dos 14 Corpos Base (7 Masculinos 1,82m + 7 Femininos 1,72m),
    /// 2 Classes Iniciais Grau G1 (Sucateiro e Bio-Alquimista) e gerador de nomes cósmicos.
    /// </summary>
    public static class AvatarPresetCatalog
    {
        public static readonly AvatarBodyPresetSpec[] AllPresets =
        {
            new AvatarBodyPresetSpec { PresetId = "M01", Gender = AvatarGenderArchetype.Male,   TargetHeightMeters = 1.82f, DisplayLabelPt = "M01 · Solariano",   LineageTagPt = "Cidadela Alta",     FallbackPortraitId = "portrait_M01", SkinAccentHex = "#C99A78" },
            new AvatarBodyPresetSpec { PresetId = "M02", Gender = AvatarGenderArchetype.Male,   TargetHeightMeters = 1.82f, DisplayLabelPt = "M02 · Boreal",      LineageTagPt = "Estrela Nórdica",   FallbackPortraitId = "portrait_M02", SkinAccentHex = "#E5C1A8" },
            new AvatarBodyPresetSpec { PresetId = "M03", Gender = AvatarGenderArchetype.Male,   TargetHeightMeters = 1.82f, DisplayLabelPt = "M03 · Maori",       LineageTagPt = "Mar de Obsidiana",  FallbackPortraitId = "portrait_M03", SkinAccentHex = "#B47B56" },
            new AvatarBodyPresetSpec { PresetId = "M04", Gender = AvatarGenderArchetype.Male,   TargetHeightMeters = 1.82f, DisplayLabelPt = "M04 · Oriente",     LineageTagPt = "Nebulosa Jade",     FallbackPortraitId = "portrait_M04", SkinAccentHex = "#DFB895" },
            new AvatarBodyPresetSpec { PresetId = "M05", Gender = AvatarGenderArchetype.Male,   TargetHeightMeters = 1.82f, DisplayLabelPt = "M05 · Dunas",       LineageTagPt = "Deserto de Éter",   FallbackPortraitId = "portrait_M05", SkinAccentHex = "#9B6946" },
            new AvatarBodyPresetSpec { PresetId = "M06", Gender = AvatarGenderArchetype.Male,   TargetHeightMeters = 1.82f, DisplayLabelPt = "M06 · Andino",      LineageTagPt = "Cume Astral",       FallbackPortraitId = "portrait_M06", SkinAccentHex = "#BA845C" },
            new AvatarBodyPresetSpec { PresetId = "M07", Gender = AvatarGenderArchetype.Male,   TargetHeightMeters = 1.82f, DisplayLabelPt = "M07 · Ébano",       LineageTagPt = "Guarda do Abismo",  FallbackPortraitId = "portrait_M07", SkinAccentHex = "#5A3826" },

            new AvatarBodyPresetSpec { PresetId = "F01", Gender = AvatarGenderArchetype.Female, TargetHeightMeters = 1.72f, DisplayLabelPt = "F01 · Solariana",   LineageTagPt = "Cidadela Alta",     FallbackPortraitId = "portrait_F01", SkinAccentHex = "#C6906B" },
            new AvatarBodyPresetSpec { PresetId = "F02", Gender = AvatarGenderArchetype.Female, TargetHeightMeters = 1.72f, DisplayLabelPt = "F02 · Boreal",      LineageTagPt = "Estrela Nórdica",   FallbackPortraitId = "portrait_F02", SkinAccentHex = "#ECC9B2" },
            new AvatarBodyPresetSpec { PresetId = "F03", Gender = AvatarGenderArchetype.Female, TargetHeightMeters = 1.72f, DisplayLabelPt = "F03 · Ruiva",       LineageTagPt = "Chama Solar",       FallbackPortraitId = "portrait_F03", SkinAccentHex = "#E8C2AC" },
            new AvatarBodyPresetSpec { PresetId = "F04", Gender = AvatarGenderArchetype.Female, TargetHeightMeters = 1.72f, DisplayLabelPt = "F04 · Oriente",     LineageTagPt = "Nebulosa Jade",     FallbackPortraitId = "portrait_F04", SkinAccentHex = "#E4BE9B" },
            new AvatarBodyPresetSpec { PresetId = "F05", Gender = AvatarGenderArchetype.Female, TargetHeightMeters = 1.72f, DisplayLabelPt = "F05 · Dunas",       LineageTagPt = "Deserto de Éter",   FallbackPortraitId = "portrait_F05", SkinAccentHex = "#CA9C7C" },
            new AvatarBodyPresetSpec { PresetId = "F06", Gender = AvatarGenderArchetype.Female, TargetHeightMeters = 1.72f, DisplayLabelPt = "F06 · Andina",      LineageTagPt = "Cume Astral",       FallbackPortraitId = "portrait_F06", SkinAccentHex = "#C6926C" },
            new AvatarBodyPresetSpec { PresetId = "F07", Gender = AvatarGenderArchetype.Female, TargetHeightMeters = 1.72f, DisplayLabelPt = "F07 · Ébano",       LineageTagPt = "Guarda do Abismo",  FallbackPortraitId = "portrait_F07", SkinAccentHex = "#513120" },
        };

        public static readonly StarterArcanaClassPreviewSpec[] StarterClasses =
        {
            new StarterArcanaClassPreviewSpec
            {
                ClassId = AvatarCustomizationData.StarterClassSucateiro,
                TitlePt = "SUCATEIRO",
                RoleTagPt = "Grau G1 · Linha de Frente & Sucata Tática",
                WeaponSummaryPt = "Arma Principal: Lâminas Cinéticas & Escudos Modulares",
                StarterSkillSummaryPt = "Habilidade Inicial: Golpe de Sucata + Rompimento de Crosta",
                BarVitality = 0.78f,
                BarPhysicalPower = 0.82f,
                BarAetherSynergy = 0.48f,
                BarMobility = 0.74f,
                PreviewG1ArmorId = "arm_t1_traje_orbital",
                PreviewG1LegsId = "cal_t1_calcas_colono",
                PreviewG1GlovesId = "luv_t1_luvas_taticas",
                PreviewG1BootsId = "bot_t1_grevas_campo",
                PreviewG5HeadId = "elm_t5_mascara_singularidade",
                PreviewG5ArmorId = "arm_t5_veste_horizonte",
                PreviewG5LegsId = "cal_t5_calcas_constelacao",
                PreviewG5GlovesId = "luv_t5_luvas_arquiteto",
                PreviewG5BootsId = "bot_t5_botas_taquion",
                PreviewG5ClassModelId = "vanguarda"
            },
            new StarterArcanaClassPreviewSpec
            {
                ClassId = AvatarCustomizationData.StarterClassBioAlquimista,
                TitlePt = "BIO-ALQUIMISTA",
                RoleTagPt = "Grau G1 · Catalisador de Éter & Suporte",
                WeaponSummaryPt = "Arma Principal: Cajados, Orbes & Frascos de Plasma",
                StarterSkillSummaryPt = "Habilidade Inicial: Pulso Bio-Etérico + Síntese Vital",
                BarVitality = 0.64f,
                BarPhysicalPower = 0.46f,
                BarAetherSynergy = 0.88f,
                BarMobility = 0.68f,
                PreviewG1ArmorId = "arm_t1_traje_orbital",
                PreviewG1LegsId = "cal_t1_calcas_colono",
                PreviewG1GlovesId = "luv_t1_luvas_taticas",
                PreviewG1BootsId = "bot_t1_grevas_campo",
                PreviewG5HeadId = "elm_t5_mascara_singularidade",
                PreviewG5ArmorId = "arm_t5_veste_horizonte",
                PreviewG5LegsId = "cal_t5_calcas_constelacao",
                PreviewG5GlovesId = "luv_t5_luvas_arquiteto",
                PreviewG5BootsId = "bot_t5_botas_taquion",
                PreviewG5ClassModelId = "nucleo_primordial"
            }
        };

        private static readonly string[] MaleCosmicNames =
        {
            "Orion", "Zarek", "Caelum", "Tarek", "Vaelor", "Kairo", "Draven", "Solon", "Altair", "Ronan", "Eryx", "Lucian"
        };

        private static readonly string[] FemaleCosmicNames =
        {
            "Lyra", "Seraphina", "Nyxara", "Zaira", "Vespera", "Selene", "Kira", "Aurelia", "Talia", "Nova", "Elowen", "Sora"
        };

        public static bool Exists(string presetId) => Get(presetId) != null;

        public static AvatarBodyPresetSpec Get(string presetId)
        {
            if (string.IsNullOrWhiteSpace(presetId)) return null;
            for (int i = 0; i < AllPresets.Length; i++)
            {
                if (string.Equals(AllPresets[i].PresetId, presetId.Trim(), StringComparison.OrdinalIgnoreCase))
                    return AllPresets[i];
            }
            return null;
        }

        public static StarterArcanaClassPreviewSpec GetStarterClass(string classId)
        {
            string norm = AvatarCustomizationData.NormalizeStarterClassId(classId);
            for (int i = 0; i < StarterClasses.Length; i++)
            {
                if (string.Equals(StarterClasses[i].ClassId, norm, StringComparison.OrdinalIgnoreCase))
                    return StarterClasses[i];
            }
            return StarterClasses[0];
        }

        public static string GenerateCosmicName(bool isFemale, int seed)
        {
            string[] pool = isFemale ? FemaleCosmicNames : MaleCosmicNames;
            int idx = Math.Abs(seed) % pool.Length;
            return pool[idx];
        }
    }

    /// <summary>
    /// Regras puras C# de agregação de cobertura corporal (<see cref="BodyCoverageMask"/>),
    /// pesos de BlendShapes (`Shrink_*`), máscaras do shader URP (`_CoveredZones`, `_DiscardMask`)
    /// e resolução de caminhos `_M` / `_F` dos equipamentos 3D modulares.
    /// </summary>
    public static class AvatarCoverageRules
    {
        /// <summary>
        /// Somente Avatares Modulares customizáveis (Avatar_M01..F07 / ClonePath / Clones) montam malhas 3D de roupas e armaduras.
        /// O Protagonista canônico (Kael / Aelira — Tier Base Herdeiro) e TODOS os Heróis Únicos/Lendários
        /// (Valerius Korr, Aurelia Solis, Dante, Lucien, Nyra, Rhea, Kieran, Selene, Noxian, Darian) mantêm seu traje esculpido
        /// exclusivo e trocam visualmente APENAS as armas e escudos 3D (atributos e bônus de conjunto das armaduras seguem 100% ativos).
        /// </summary>
        public static bool AllowsVisualArmorOverlays(CombatUnitState unit)
        {
            if (unit == null) return false;
            if (unit.IsCanonicalAlly || PlanetDiscover.Core.Story.PartyLeaderSwitchRules.IsCanonicalAllyUnit(unit, out _))
                return false;

            if (SkillTreeSystem.IsPlayerCreatedAvatarUnit(unit))
                return true;

            bool isFemale = !string.IsNullOrEmpty(unit.BodyPresetId)
                            && unit.BodyPresetId.StartsWith("F", StringComparison.OrdinalIgnoreCase);
            SkillTreeSystem.ResolveCharacterBaseTier(unit, isFemale, out var tierKind, out _, out _, out _);

            if (tierKind == CharacterBaseTierKind.Heir || tierKind == CharacterBaseTierKind.UniqueHero)
                return false;

            return true;
        }

        public static BodyCoverageMask GetCoverageForSlotAndItem(EquipmentSlot slot, ItemDefinition def)
        {
            if (def == null || slot == EquipmentSlot.None) return BodyCoverageMask.None;
            string id = (def.Id ?? "").ToLowerInvariant();
            string name = (def.Name ?? "").ToLowerInvariant();

            switch (slot)
            {
                case EquipmentSlot.Armor:
                    // Peitorais/coletes sem manga longa cobrem apenas Torso (nunca encolhem nem pintam braços nus!).
                    // Apenas mantos/túnicas longas com mangas longas explícitas ativam Arms; mantos longos cobrem pernas.
                    bool hasLongSleeves = id.Contains("longsleeve") || id.Contains("manga_longa") || id.Contains("fullsuit");
                    if (id.Contains("robe") || id.Contains("tunic") || id.Contains("manto") || name.Contains("manto") || name.Contains("túnica"))
                        return hasLongSleeves
                            ? (BodyCoverageMask.Torso | BodyCoverageMask.Arms | BodyCoverageMask.Legs)
                            : (BodyCoverageMask.Torso | BodyCoverageMask.Legs);
                    BodyCoverageMask armor = hasLongSleeves
                        ? (BodyCoverageMask.Torso | BodyCoverageMask.Arms)
                        : BodyCoverageMask.Torso;
                    if (ArmorModelCoversShoulders(def.ResourceModelPath, AvatarGenderArchetype.Male) || ArmorModelCoversShoulders(def.Id, AvatarGenderArchetype.Male))
                        armor |= BodyCoverageMask.Shoulders;
                    return armor;

                case EquipmentSlot.Shoulder:
                    return BodyCoverageMask.Arms | BodyCoverageMask.Shoulders;

                case EquipmentSlot.Arm:
                case EquipmentSlot.Forearm:
                    return BodyCoverageMask.Arms;

                case EquipmentSlot.Gloves:
                    // Luvas/manoplas cobrem apenas Mãos/Punhos — NUNCA ativam BodyCoverageMask.Arms
                    // (evita encolher e escurecer braços/ombros expostos quando o personagem está sem manga!).
                    return BodyCoverageMask.Hands;

                case EquipmentSlot.LegShinKnee:
                    return BodyCoverageMask.Legs;

                case EquipmentSlot.Feet:
                    return BodyCoverageMask.Feet;

                case EquipmentSlot.Headpiece:
                    // Elmos fechados/máscaras/capuzes ocultam cabelo + cabeça; visores ocultam cabelo; coroas/diademas/cocares preservam o cabelo!
                    if (id.Contains("mascara") || id.Contains("elmo") || id.Contains("helm")
                        || name.Contains("elmo") || name.Contains("capacete")
                        || name.Contains("máscara") || name.Contains("mascara") || name.Contains("capuz"))
                        return BodyCoverageMask.HideHair | BodyCoverageMask.HideHead;
                    if (id.Contains("visor"))
                        return BodyCoverageMask.HideHair;
                    if (id.Contains("cocar") || id.Contains("coroa") || id.Contains("diadema"))
                        return BodyCoverageMask.None;
                    return BodyCoverageMask.HideHair;

                default:
                    return BodyCoverageMask.None;
            }
        }

        // Peitorais cuja ombreira cobre de fato o deltoide (Blender: >=60% do deltoide atingido por raio normal em 8cm,
        // BlenderSource/Scripts/refit_equipment_to_body.py 'SHOULDER'). As versões femininas medidas não cobrem (<30%).
        private static readonly HashSet<string> MaleShoulderArmorModels = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "eq_t3_md_arconte",
            "eq_t4_md_equilibrio"
        };
        private static readonly HashSet<string> FemaleShoulderArmorModels = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        /// <summary>True quando o modelo do peitoral (caminho ou id, com ou sem _M/_F) cobre o deltoide naquele gênero.</summary>
        public static bool ArmorModelCoversShoulders(string modelPathOrId, AvatarGenderArchetype gender)
        {
            if (string.IsNullOrWhiteSpace(modelPathOrId)) return false;
            string s = modelPathOrId.Replace('\\', '/');
            int slash = s.LastIndexOf('/');
            if (slash >= 0) s = s.Substring(slash + 1);
            if (s.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase)) s = s.Substring(0, s.Length - 4);
            if (s.EndsWith("_M", StringComparison.OrdinalIgnoreCase) || s.EndsWith("_F", StringComparison.OrdinalIgnoreCase)) s = s.Substring(0, s.Length - 2);
            return (gender == AvatarGenderArchetype.Female ? FemaleShoulderArmorModels : MaleShoulderArmorModels).Contains(s);
        }

        /// <summary>Remove o flag Shoulders vindo do peitoral quando a versão do gênero não cobre o ombro.</summary>
        public static BodyCoverageMask ApplyGenderCoverage(BodyCoverageMask mask, AvatarGenderArchetype gender, string armorModelPathOrId)
        {
            if ((mask & BodyCoverageMask.Shoulders) == 0) return mask;
            if (string.IsNullOrWhiteSpace(armorModelPathOrId)) return mask;
            if (ArmorModelCoversShoulders(armorModelPathOrId, AvatarGenderArchetype.Male) && !ArmorModelCoversShoulders(armorModelPathOrId, gender))
                mask &= ~BodyCoverageMask.Shoulders;
            return mask;
        }

        public static BodyCoverageMask ComputeCoverageMask(CombatUnitState unit)
        {
            if (unit == null) return BodyCoverageMask.None;
            BodyCoverageMask mask = BodyCoverageMask.None;
            mask |= ResolveSlotMask(EquipmentSlot.Headpiece, unit.EquippedHeadpieceId);
            mask |= ResolveSlotMask(EquipmentSlot.Armor, unit.EquippedArmorId);
            mask |= ResolveSlotMask(EquipmentSlot.Shoulder, unit.EquippedShoulderId);
            mask |= ResolveSlotMask(EquipmentSlot.Arm, unit.EquippedArmId);
            mask |= ResolveSlotMask(EquipmentSlot.Forearm, unit.EquippedForearmId);
            mask |= ResolveSlotMask(EquipmentSlot.Gloves, unit.EquippedGlovesId);
            mask |= ResolveSlotMask(EquipmentSlot.LegShinKnee, unit.EquippedLegShinKneeId);
            mask |= ResolveSlotMask(EquipmentSlot.Feet, unit.EquippedFeetId);
            return mask;
        }

        public static BodyCoverageMask ComputeCoverageMask(IEnumerable<string> equippedItemIds)
        {
            if (equippedItemIds == null) return BodyCoverageMask.None;
            BodyCoverageMask mask = BodyCoverageMask.None;
            foreach (string id in equippedItemIds)
            {
                if (string.IsNullOrWhiteSpace(id)) continue;
                var def = ItemCatalog.Get(id);
                if (def != null)
                    mask |= GetCoverageForSlotAndItem(def.EquipSlot, def);
            }
            return mask;
        }

        private static BodyCoverageMask ResolveSlotMask(EquipmentSlot slot, string itemId)
        {
            if (string.IsNullOrWhiteSpace(itemId)) return BodyCoverageMask.None;
            var def = ItemCatalog.Get(itemId);
            return def != null ? GetCoverageForSlotAndItem(slot, def) : BodyCoverageMask.None;
        }

        public static float GetBlendShapeWeight(BodyCoverageMask mask, string shapeKeyName)
        {
            if (string.IsNullOrEmpty(shapeKeyName)) return 0f;
            if (string.Equals(shapeKeyName, "Shrink_Torso", StringComparison.OrdinalIgnoreCase))
                return (mask & BodyCoverageMask.Torso) != 0 ? 100f : 0f;
            if (string.Equals(shapeKeyName, "Shrink_Arms", StringComparison.OrdinalIgnoreCase))
                return (mask & BodyCoverageMask.Arms) != 0 ? 100f : 0f;
            if (string.Equals(shapeKeyName, "Shrink_Hands", StringComparison.OrdinalIgnoreCase))
                return (mask & BodyCoverageMask.Hands) != 0 ? 100f : 0f;
            if (string.Equals(shapeKeyName, "Shrink_Legs", StringComparison.OrdinalIgnoreCase))
                return (mask & BodyCoverageMask.Legs) != 0 ? 100f : 0f;
            if (string.Equals(shapeKeyName, "Shrink_Feet", StringComparison.OrdinalIgnoreCase))
                return (mask & BodyCoverageMask.Feet) != 0 ? 100f : 0f;
            // Deltoide: recuo total + segunda pele (_CoveredZones.a) só quando a peça cobre o ombro de fato (Shoulders);
            // sob qualquer outro peitoral, recuo leve (Lite, <=12mm) para golas/abas parciais não serem atravessadas, pele normal.
            if (string.Equals(shapeKeyName, "Shrink_Shoulders", StringComparison.OrdinalIgnoreCase))
                return (mask & BodyCoverageMask.Shoulders) != 0 ? 100f : 0f;
            if (string.Equals(shapeKeyName, "Shrink_ShouldersLite", StringComparison.OrdinalIgnoreCase))
                return (mask & BodyCoverageMask.Torso) != 0 && (mask & BodyCoverageMask.Shoulders) == 0 ? 100f : 0f;
            return 0f;
        }

        /// <summary>Vetor _CoveredZones (R=Torso, G=Arms, B=Legs, A=Shoulders) para MaterialPropertyBlock do PD_ModularBodyPBR.
        /// A=1 faz o shader decodificar o deltoide do canal R (tronco = sat(2R)); A=0 mantém o ombro como pele (tronco = sat(2R-1)).</summary>
        public static ModularShaderMask4 GetShaderCoveredZones(BodyCoverageMask mask)
        {
            return new ModularShaderMask4(
                (mask & BodyCoverageMask.Torso) != 0 ? 1f : 0f,
                (mask & BodyCoverageMask.Arms) != 0 ? 1f : 0f,
                (mask & BodyCoverageMask.Legs) != 0 ? 1f : 0f,
                (mask & BodyCoverageMask.Shoulders) != 0 ? 1f : 0f);
        }

        /// <summary>Vetor _DiscardMask (X=HideHair[0.35], Y=Hands[0.70], Z=Feet[1.00], W=HideHead) para PD_ModularBodyPBR.</summary>
        public static ModularShaderMask4 GetShaderDiscardMask(BodyCoverageMask mask)
        {
            return new ModularShaderMask4(
                (mask & BodyCoverageMask.HideHair) != 0 ? 1f : 0f,
                (mask & BodyCoverageMask.Hands) != 0 ? 1f : 0f,
                (mask & BodyCoverageMask.Feet) != 0 ? 1f : 0f,
                (mask & BodyCoverageMask.HideHead) != 0 ? 1f : 0f);
        }

        public static string NormalizeBoneName(string rawName)
        {
            if (string.IsNullOrWhiteSpace(rawName)) return "";
            string s = rawName.Trim();
            int colon = s.LastIndexOf(':');
            if (colon >= 0 && colon + 1 < s.Length)
                s = s.Substring(colon + 1);
            int pipe = s.LastIndexOf('|');
            if (pipe >= 0 && pipe + 1 < s.Length)
                s = s.Substring(pipe + 1);
            int slash = s.LastIndexOf('/');
            if (slash >= 0 && slash + 1 < s.Length)
                s = s.Substring(slash + 1);
            return s.Trim();
        }

        public static ModularEquipmentVisualSpec ResolveVisualSpec(EquipmentSlot slot, string itemId)
        {
            if (string.IsNullOrWhiteSpace(itemId)) return null;
            var def = ItemCatalog.Get(itemId);
            if (def == null) return null;

            string cleanId = StripAsciiId(def.Id);
            var coverage = GetCoverageForSlotAndItem(slot, def);
            var kind = ModularArmorAttachmentKind.SkinnedModular;
            string socketBone = "";
            string mirrorSocketBone = "";
            bool bothSides = def.AttachToBothSides;
            float sole = 0f;
            float gloveOffset = 0f;

            switch (slot)
            {
                case EquipmentSlot.Headpiece:
                    bool rigidHead = cleanId.Contains("cocar") || cleanId.Contains("coroa") || cleanId.Contains("diadema") || cleanId.Contains("visor");
                    kind = rigidHead ? ModularArmorAttachmentKind.RigidSocket : ModularArmorAttachmentKind.SkinnedModular;
                    socketBone = "Head";
                    break;
                case EquipmentSlot.Shoulder:
                    kind = ModularArmorAttachmentKind.RigidSocket;
                    socketBone = "LeftShoulder";
                    mirrorSocketBone = "RightShoulder";
                    break;
                case EquipmentSlot.Armor:
                    kind = (coverage & BodyCoverageMask.Legs) != 0
                        ? ModularArmorAttachmentKind.SkinnedFullOutfit
                        : ModularArmorAttachmentKind.SkinnedModular;
                    socketBone = "Spine2";
                    break;
                case EquipmentSlot.Arm:
                    socketBone = "LeftArm";
                    mirrorSocketBone = "RightArm";
                    break;
                case EquipmentSlot.Forearm:
                    socketBone = "LeftForeArm";
                    mirrorSocketBone = "RightForeArm";
                    break;
                case EquipmentSlot.Gloves:
                    gloveOffset = def.RarityTier >= EquipmentRarityTier.Epic ? 0.024f : 0.014f;
                    socketBone = "RightHand";
                    mirrorSocketBone = "LeftHand";
                    bothSides = true;
                    break;
                case EquipmentSlot.LegShinKnee:
                    socketBone = "LeftLeg";
                    mirrorSocketBone = "RightLeg";
                    break;
                case EquipmentSlot.Feet:
                    sole = def.RarityTier >= EquipmentRarityTier.Epic ? 0.015f : 0.012f;
                    socketBone = "LeftFoot";
                    mirrorSocketBone = "RightFoot";
                    break;
                default:
                    if (slot == EquipmentSlot.Necklace || slot == EquipmentSlot.Ring || slot == EquipmentSlot.Ring2)
                        return null;
                    break;
            }

            string basePath = !string.IsNullOrWhiteSpace(def.ResourceModelPath)
                ? def.ResourceModelPath.Trim()
                : "Models/Equipment/" + cleanId;

            return new ModularEquipmentVisualSpec
            {
                ItemId = def.Id,
                Slot = slot,
                AttachmentKind = kind,
                CoverageMask = coverage,
                ResourceBasePath = basePath,
                SocketBoneName = socketBone,
                MirrorSocketBoneName = mirrorSocketBone,
                AttachToBothSides = bothSides,
                SoleThicknessMeters = sole,
                GloveOuterRadiusOffsetMeters = gloveOffset
            };
        }

        /// <summary>
        /// Altura (espaço do objeto, m) acima da qual o PD_ModularBodyPBR descarta a cabeça sob elmo fechado (HideHead).
        /// Fica ACIMA da borda traseira dos elmos/máscaras (M 1.531–1.56 / F 1.412–1.426): o pescoço preenche a borda e
        /// não aparece mais o "toco" cortado nem o vazio dentro do elmo (antes 1.490 / 1.385 cortavam abaixo da borda da nuca).
        /// </summary>
        public const float MaleHeadClipY = 1.575f;
        public const float FemaleHeadClipY = 1.455f;

        public static float GetHeadClipY(AvatarGenderArchetype gender)
        {
            return gender == AvatarGenderArchetype.Female ? FemaleHeadClipY : MaleHeadClipY;
        }

        public static string ResolveGenderedModelPath(string resourceBasePath, AvatarGenderArchetype gender)
        {
            if (string.IsNullOrWhiteSpace(resourceBasePath)) return "";
            string suffix = gender == AvatarGenderArchetype.Female ? "_F" : "_M";
            if (resourceBasePath.EndsWith("_M", StringComparison.OrdinalIgnoreCase)
                || resourceBasePath.EndsWith("_F", StringComparison.OrdinalIgnoreCase))
            {
                return resourceBasePath.Substring(0, resourceBasePath.Length - 2) + suffix;
            }
            return resourceBasePath + suffix;
        }

        private static string StripAsciiId(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            string norm = text.Normalize(NormalizationForm.FormD);
            var sb = new StringBuilder(norm.Length);
            for (int i = 0; i < norm.Length; i++)
            {
                if (CharUnicodeInfo.GetUnicodeCategory(norm[i]) != UnicodeCategory.NonSpacingMark)
                    sb.Append(norm[i]);
            }
            return sb.ToString().Normalize(NormalizationForm.FormC).Trim();
        }
    }
}
