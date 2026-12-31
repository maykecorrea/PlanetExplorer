using System;
using System.Collections.Generic;
using System.Text;

namespace PlanetDiscover.Core.Story
{
    /// <summary>
    /// Mapa canônico de retratos de personagens (ICONES PERSONAGENS + retrato oficial do Anão de Koor).
    /// Puro C# (Core não referencia Unity). A arte vive em Resources/Textures/UI/Portraits/.
    /// </summary>
    public static class CharacterPortraitCatalog
    {
        public const string ResourceFolder = "Textures/UI/Portraits/Characters/";
        public const string AvatarResourceFolder = "Textures/UI/Avatars/";
        public const string AvatarPortraitPrefix = "portrait_";
        public const string DwarfCanonicalAsset = "portrait_npc_koor_dwarf";
        public const string DwarfLegacyShopPath = "Textures/UI/Portraits/portrait_npc_anao_koor";
        public const string DwarfLegacyForgePath = "Textures/UI/panels/npc_dwarf_blacksmith_portrait";
        public const string CircleMaskResourcePath = "Textures/UI/Portraits/Characters/ui_circle_mask";
        public const string CircleFrameArtName = "frame_portrait_circle";

        /// <summary>Retrato oficial do protagonista (Kael / Príncipe de ANU).</summary>
        public const string DefaultMalePortraitId = "bb900844";
        /// <summary>Retrato oficial da protagonista (Aelira / Princesa de ANU).</summary>
        public const string DefaultFemalePortraitId = "e2557c69";
        public const string ValeriusPortraitId = "18b24b36";

        public const float CircleFrameInnerInset = 0.16f;

        /// <summary>Contexto do herói em jogo, para resolver chaves como "hero" / "hero_male" sem passar a sessão em todo call site.</summary>
        public static string ActivePlayerPortraitId { get; private set; }
        public static bool ActiveHeroIsFemale { get; private set; }

        public static void BindActiveHero(string portraitId, bool isFemale)
        {
            ActiveHeroIsFemale = isFemale;
            ActivePlayerPortraitId = SanitizePortraitId(portraitId, isFemale);
        }

        public static void ResetActiveHeroForTests()
        {
            ActivePlayerPortraitId = null;
            ActiveHeroIsFemale = false;
        }

        /// <summary>Extrai o preset de corpo customizado (M01..M07 / F01..F07) de chaves como "M03", "portrait_M03", "avatar_F05" ou caminhos de pasta.</summary>
        public static bool TryExtractAvatarPresetId(string raw, out string presetId)
        {
            presetId = null;
            if (string.IsNullOrWhiteSpace(raw)) return false;
            string s = raw.Trim();
            int slash = s.LastIndexOf('/');
            if (slash >= 0 && slash + 1 < s.Length)
                s = s.Substring(slash + 1);
            if (s.EndsWith("_cut", StringComparison.OrdinalIgnoreCase))
                s = s.Substring(0, s.Length - 4);
            if (s.StartsWith("portrait_", StringComparison.OrdinalIgnoreCase))
                s = s.Substring("portrait_".Length);
            else if (s.StartsWith("avatar_", StringComparison.OrdinalIgnoreCase))
                s = s.Substring("avatar_".Length);
            if (s.Length == 3)
            {
                char g = char.ToUpperInvariant(s[0]);
                char d1 = s[1];
                char d2 = s[2];
                if ((g == 'M' || g == 'F') && d1 == '0' && d2 >= '1' && d2 <= '7')
                {
                    presetId = string.Concat(g, d1, d2);
                    return true;
                }
            }
            return false;
        }

        public static bool IsAvatarPortraitId(string portraitId) => TryExtractAvatarPresetId(portraitId, out _);

        public static string AvatarPortraitIdForPreset(string bodyPresetId, bool fallbackFemale = false)
        {
            if (TryExtractAvatarPresetId(bodyPresetId, out string preset))
                return AvatarPortraitPrefix + preset;
            return AvatarPortraitPrefix + (fallbackFemale ? "F01" : "M01");
        }

        public static string AssetNameForPortraitId(string portraitId)
        {
            if (TryExtractAvatarPresetId(portraitId, out string avatarPreset))
                return AvatarPortraitPrefix + avatarPreset;
            return "char_portrait_" + SanitizePortraitId(portraitId, false);
        }

        public static string ResourcePathForPortraitId(string portraitId)
        {
            if (TryExtractAvatarPresetId(portraitId, out string avatarPreset))
                return AvatarResourceFolder + AvatarPortraitPrefix + avatarPreset;
            return ResourceFolder + AssetNameForPortraitId(portraitId);
        }

        public static string SanitizePortraitId(string portraitId, bool fallbackFemale)
        {
            if (!string.IsNullOrWhiteSpace(portraitId))
            {
                if (TryExtractAvatarPresetId(portraitId, out string avatarPreset))
                    return AvatarPortraitPrefix + avatarPreset;
                string id = portraitId.Trim().ToLowerInvariant();
                if (id.StartsWith("char_portrait_", StringComparison.Ordinal))
                    id = id.Substring("char_portrait_".Length);
                if (IsKnownPortraitId(id))
                    return id;
            }
            return fallbackFemale ? DefaultFemalePortraitId : DefaultMalePortraitId;
        }

        public static bool IsKnownPortraitId(string portraitId)
        {
            if (string.IsNullOrEmpty(portraitId)) return false;
            for (int i = 0; i < AllPortraitIds.Length; i++)
            {
                if (string.Equals(AllPortraitIds[i], portraitId, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        public static string DefaultPortraitId(bool isFemale)
        {
            return isFemale ? DefaultFemalePortraitId : DefaultMalePortraitId;
        }

        /// <summary>Nome curto para o seletor (hover): Kael, Aelira, Valerius Korr, ou "Retrato" se o id não tem personagem fixo.</summary>
        public static string DisplayNameForPortraitId(string portraitId)
        {
            if (string.IsNullOrWhiteSpace(portraitId)) return "Retrato";
            if (TryExtractAvatarPresetId(portraitId, out string avatarPreset))
                return "Avatar " + avatarPreset;
            string id = portraitId.Trim().ToLowerInvariant();
            if (id.StartsWith("char_portrait_", StringComparison.Ordinal))
                id = id.Substring("char_portrait_".Length);
            if (!IsKnownPortraitId(id)) return "Retrato";
            string asset = "char_portrait_" + id;
            foreach (var kv in _namedCharacters)
            {
                if (string.Equals(kv.Value, asset, StringComparison.OrdinalIgnoreCase))
                    return PrettyNamedCharacter(kv.Key);
            }
            return "Retrato";
        }

        private static string PrettyNamedCharacter(string key)
        {
            switch (key)
            {
                case "player_male_default": return "Kael";
                case "player_female_default": return "Aelira";
                case "rei_anu": return "Rei Anu";
                case "valerius_korr": return "Valerius Korr";
                case "angelica_solis": return "Angelica Solis";
                case "dante_ferros": return "Dante Ferros";
                case "rhea_voss": return "Rhea Voss";
                case "lucien_vey": return "Lucien Vey";
                case "nyra_astria": return "Nyra Astria";
                case "kieran_ashvale": return "Kieran Ashvale";
                case "selene_vaelor": return "Selene Vaelor";
                case "noxian_vaelor": return "Noxian Vaelor";
                case "darian_locke": return "Darian Locke";
                case "arquiteto_malakor": return "Arquiteto Malakor";
                case "aurelia": return "Aurelia";
                case "cibermonge_companion": return "Cibermonge";
                case "aria": return "Aria";
                case "koor_dwarf": return "Anão de Koor";
                case "npc_aurea_chanceler_aurelius": return "Chanceler Aurelius";
                case "npc_aurea_arauto_valerius": return "Arauto Valerius";
                case "npc_aurea_corretor_valen": return "Mestre-Corretor Valen";
                case "npc_aurea_almirante_kora": return "Almirante Kora";
                case "npc_aurea_arquivista_selene": return "Arquivista-Chefe Selene";
                case "npc_aurea_magistrada_lyra": return "Magistrada Lyra";
                case "npc_aurea_magister_orion": return "Magister Orion";
                case "npc_aurea_alquimista_lyria": return "Alquimista Lyria";
                case "npc_aurea_mestre_cuca_thalor": return "Mestre-Cuca Thalor";
                case "npc_aurea_artifice_solon": return "Artífice Solon";
                case "npc_aurea_mercador_emporio": return "Mercador do Grande Empório";
                case "npc_cosmic_imperial_scholar": return "Cronista de Áurea-Nexo";
                case "npc_aurea_erudito_observatorio": return "Erudito do Arquivo Vivo";
                case "npc_citadel_sentinel": return "Sentinela da Trégua Cósmica";
                default: return key.Replace('_', ' ');
            }
        }

        /// <summary>
        /// Resolve qualquer chave de personagem, falante de diálogo, membro da party ou alias antigo
        /// para o nome de arquivo canônico (sem pasta), ex.: "char_portrait_ae48e026", "portrait_F03" ou "portrait_npc_koor_dwarf".
        /// Chaves de classe (cibermonge, vanguarda, …) passam intactas para a arte de classe.
        /// </summary>
        public static string ResolveAssetName(string characterOrKey, string playerPortraitId = null, bool? heroIsFemale = null)
        {
            if (string.IsNullOrWhiteSpace(characterOrKey))
                return AssetNameForPortraitId(SanitizePortraitId(playerPortraitId ?? ActivePlayerPortraitId, heroIsFemale ?? ActiveHeroIsFemale));

            string raw = characterOrKey.Trim();
            if (TryExtractAvatarPresetId(raw, out string avatarPreset))
                return AvatarPortraitPrefix + avatarPreset;

            if (raw.StartsWith("char_portrait_", StringComparison.OrdinalIgnoreCase))
            {
                string id = raw.Substring("char_portrait_".Length);
                return AssetNameForPortraitId(SanitizePortraitId(id, heroIsFemale ?? ActiveHeroIsFemale));
            }
            if (IsKnownPortraitId(raw.ToLowerInvariant()))
                return AssetNameForPortraitId(raw.ToLowerInvariant());

            string key = NormalizeKey(raw);
            if (IsPlayerKey(key))
                return AssetNameForPortraitId(SanitizePortraitId(playerPortraitId ?? ActivePlayerPortraitId, heroIsFemale ?? ActiveHeroIsFemale));

            if (_fixedAssignments.TryGetValue(key, out string asset))
                return asset;
            if (_npcPortraitAliases.TryGetValue(key, out string npcAlias))
                return npcAlias;
            if (_namedCharacters.TryGetValue(key, out string named))
                return named;

            return raw;
        }

        public static string ResolveForPartyMember(bool isLeader, string memberId, string unitId, string displayName, string classId)
        {
            if (isLeader) return ResolveAssetName("hero");
            if (!string.IsNullOrWhiteSpace(memberId))
            {
                string resolved = ResolveAssetName(memberId);
                if (!IsPassthrough(resolved, memberId)) return resolved;
            }
            if (!string.IsNullOrWhiteSpace(unitId))
            {
                string resolved = ResolveAssetName(unitId);
                if (!IsPassthrough(resolved, unitId)) return resolved;
            }
            if (!string.IsNullOrWhiteSpace(displayName))
            {
                string resolved = ResolveAssetName(displayName);
                if (!IsPassthrough(resolved, displayName)) return resolved;
            }
            if (!string.IsNullOrWhiteSpace(classId))
            {
                string resolved = ResolveAssetName(classId);
                if (!IsPassthrough(resolved, classId)) return resolved;
            }
            return AssetNameForPortraitId(DefaultMalePortraitId);
        }

        public static IReadOnlyList<string> AllPickerPortraitIds => AllPortraitIds;

        public static IReadOnlyDictionary<string, string> NamedCharacterAssignments => _namedCharacters;

        public static bool IsDwarfAsset(string assetName)
        {
            if (string.IsNullOrEmpty(assetName)) return false;
            string n = NormalizeKey(assetName);
            return n == "portrait_npc_koor_dwarf"
                || n == "portrait_npc_anao_koor"
                || n == "npc_dwarf_blacksmith_portrait";
        }

        /// <summary>Confirma que nenhum retrato ICONES foi dado a dois personagens nomeados, e que o Anão não usa ICONES.</summary>
        public static void ValidateAssignmentsOrThrow()
        {
            var used = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var kv in _namedCharacters)
            {
                if (kv.Key == "koor_dwarf")
                {
                    if (!IsDwarfAsset(kv.Value))
                        throw new InvalidOperationException("O Anão de Koor deve usar o retrato oficial, não ICONES PERSONAGENS.");
                    continue;
                }
                if (!kv.Value.StartsWith("char_portrait_", StringComparison.Ordinal))
                    throw new InvalidOperationException("Personagem '" + kv.Key + "' deveria usar um retrato ICONES, veio '" + kv.Value + "'.");
                string id = kv.Value.Substring("char_portrait_".Length);
                if (used.TryGetValue(id, out string other))
                    throw new InvalidOperationException("Retrato " + id + " duplicado: " + other + " e " + kv.Key + ".");
                used[id] = kv.Key;
            }
        }

        private static bool IsPassthrough(string resolved, string original)
        {
            if (string.IsNullOrEmpty(resolved) || string.IsNullOrEmpty(original)) return true;
            return string.Equals(resolved, original, StringComparison.OrdinalIgnoreCase)
                || string.Equals(resolved, original.Trim(), StringComparison.OrdinalIgnoreCase);
        }

        public static bool IsHeroDependentKey(string characterOrKey)
        {
            if (string.IsNullOrWhiteSpace(characterOrKey)) return true;
            string key = NormalizeKey(characterOrKey);
            return IsPlayerKey(key);
        }

        private static bool IsPlayerKey(string key)
        {
            return _playerKeys.Contains(key);
        }

        private static string NormalizeKey(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return string.Empty;
            string s = raw.Trim().ToLowerInvariant();
            var sb = new StringBuilder(s.Length);
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                switch (c)
                {
                    case 'á': case 'à': case 'ã': case 'â': case 'ä': c = 'a'; break;
                    case 'é': case 'è': case 'ê': case 'ë': c = 'e'; break;
                    case 'í': case 'ì': case 'î': case 'ï': c = 'i'; break;
                    case 'ó': case 'ò': case 'õ': case 'ô': case 'ö': c = 'o'; break;
                    case 'ú': case 'ù': case 'û': case 'ü': c = 'u'; break;
                    case 'ç': c = 'c'; break;
                    case 'ñ': c = 'n'; break;
                }
                if (c == '[' || c == ']' || c == '(' || c == ')' || c == ':' || c == ',')
                    continue;
                if (c == ' ' || c == '-' || c == '.' || c == '/')
                    sb.Append('_');
                else
                    sb.Append(c);
            }
            string n = sb.ToString();
            while (n.Contains("__")) n = n.Replace("__", "_");
            return n.Trim('_');
        }

        public static readonly string[] AllPortraitIds =
        {
            "1e104ff0", "d2a2143b", "a28c0157", "a9961265",
            "96560f61", "5b9c9047", "7127419f", "8f9d1436",
            "a6c27b70", "ae48e026", "e2557c69", "8622c235",
            "329c3cdc", "7a454c5f", "b706f29c", "eab84204",
            "bb900844", "196cdaef", "4758318f", "fd78da61",
            "49147482", "57d3329a", "f37b024a", "18b24b36",
            "23196c21", "9523c0b2", "a141f97e", "a905beb8",
            "0ee45017", "b0e8765d", "953ddc38", "a26a8dc9",
            "6f29c492", "c51a78ac", "e08f60fa", "746dfa0a",
            "3e73807c", "0977b08b"
        };

        // Personagem nomeado -> asset canônico (sem pasta). Usado no relatório e na validação de unicidade.
        private static readonly Dictionary<string, string> _namedCharacters = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "player_male_default", "char_portrait_bb900844" },
            { "player_female_default", "char_portrait_e2557c69" },
            { "rei_anu", "char_portrait_1e104ff0" },
            { "valerius_korr", "char_portrait_18b24b36" },
            { "angelica_solis", "char_portrait_8f9d1436" },
            { "dante_ferros", "char_portrait_953ddc38" },
            { "rhea_voss", "char_portrait_49147482" },
            { "lucien_vey", "char_portrait_a141f97e" },
            { "nyra_astria", "char_portrait_a26a8dc9" },
            { "kieran_ashvale", "char_portrait_57d3329a" },
            { "selene_vaelor", "char_portrait_0ee45017" },
            { "noxian_vaelor", "char_portrait_9523c0b2" },
            { "darian_locke", "char_portrait_5b9c9047" },
            { "arquiteto_malakor", "char_portrait_7127419f" },
            { "aurelia", "char_portrait_8f9d1436" },
            { "cibermonge_companion", "char_portrait_196cdaef" },
            { "aria", "char_portrait_8622c235" },
            { "koor_dwarf", "portrait_npc_koor_dwarf" },
            { "npc_aurea_chanceler_aurelius", "char_portrait_d2a2143b" },
            { "npc_aurea_arauto_valerius", "char_portrait_a28c0157" },
            { "npc_aurea_corretor_valen", "char_portrait_a9961265" },
            { "npc_aurea_almirante_kora", "char_portrait_96560f61" },
            { "npc_aurea_arquivista_selene", "char_portrait_a6c27b70" },
            { "npc_aurea_magistrada_lyra", "char_portrait_ae48e026" },
            { "npc_aurea_magister_orion", "char_portrait_329c3cdc" },
            { "npc_aurea_alquimista_lyria", "char_portrait_7a454c5f" },
            { "npc_aurea_mestre_cuca_thalor", "char_portrait_b706f29c" },
            { "npc_aurea_artifice_solon", "char_portrait_eab84204" },
            { "npc_aurea_mercador_emporio", "char_portrait_4758318f" },
            { "npc_cosmic_imperial_scholar", "char_portrait_fd78da61" },
            { "npc_aurea_erudito_observatorio", "char_portrait_f37b024a" },
            { "npc_citadel_sentinel", "char_portrait_23196c21" }
        };

        // Aliases de slots de cena e lojas de Áurea-Nexo -> asset canônico (fora de _namedCharacters para não duplicar na validação 1:1).
        private static readonly Dictionary<string, string> _npcPortraitAliases = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "npc_chancellor_conclave", "char_portrait_d2a2143b" },
            { "npc_clan_herald", "char_portrait_a28c0157" },
            { "npc_masterbroker_exchange", "char_portrait_a9961265" },
            { "npc_dockadmiral_starport", "char_portrait_96560f61" },
            { "npc_archivist_lyceum", "char_portrait_a6c27b70" },
            { "npc_magistrate_contracts", "char_portrait_ae48e026" },
            { "npc_bank_magister_ne", "char_portrait_329c3cdc" },
            { "npc_apothecary_alchemist_nw", "char_portrait_7a454c5f" },
            { "aurea_cosmic_apothecary", "char_portrait_7a454c5f" },
            { "npc_tavern_master_sw", "char_portrait_b706f29c" },
            { "npc_forge_artificer_se", "char_portrait_eab84204" },
            { "aurea_aether_forge", "char_portrait_eab84204" },
            { "npc_plaza_merchant_w", "char_portrait_4758318f" },
            { "aurea_grand_emporium", "char_portrait_4758318f" },
            { "npc_plaza_guide_e", "char_portrait_fd78da61" },
            { "npc_lyceum_scholar_01", "char_portrait_f37b024a" },
            { "npc_plaza_sentinel_n", "char_portrait_23196c21" }
        };

        private static readonly HashSet<string> _playerKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "hero", "hero_avatar", "hero_male", "hero_female", "hero_female_serious", "hero_female_smiling",
            "kael", "aelira", "aelira_serious", "aelira_smiling",
            "portrait_01_prince_of_anu", "portrait_02_princess_of_anu",
            "portrait_02_princess_of_anu_serious", "portrait_02_princess_of_anu_smiling",
            "party_leader", "prince", "princess", "principe", "princesa",
            "portador", "portadora", "bearer", "player", "player_hero", "hero_captain", "captain"
        };

        private static readonly Dictionary<string, string> _fixedAssignments;

        static CharacterPortraitCatalog()
        {
            _fixedAssignments = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                { "ally_kael_anu", "char_portrait_bb900844" },
                { "ally_aelira_anu", "char_portrait_e2557c69" },

                { "rei_anu", "char_portrait_1e104ff0" },
                { "portrait_03_first_elder_king_anu", "char_portrait_1e104ff0" },
                { "king_anu", "char_portrait_1e104ff0" },
                { "first_elder_king_anu", "char_portrait_1e104ff0" },
                { "cronicas_de_anu", "char_portrait_1e104ff0" },
                { "cronicas_anu", "char_portrait_1e104ff0" },

                { "valerius_korr", "char_portrait_18b24b36" },
                { "valerius", "char_portrait_18b24b36" },
                { "portrait_05_valerius_korr", "char_portrait_18b24b36" },
                { "leg_valerius_korr", "char_portrait_18b24b36" },
                { "leg_02_valerius_korr", "char_portrait_18b24b36" },
                { "party_valerius", "char_portrait_18b24b36" },
                { "trust_tank", "char_portrait_18b24b36" },

                { "angelica_solis", "char_portrait_8f9d1436" },
                { "angelica", "char_portrait_8f9d1436" },
                { "portrait_04_angelica_solis", "char_portrait_8f9d1436" },
                { "leg_paladina_solar", "char_portrait_8f9d1436" },
                { "leg_01_angelica_solis", "char_portrait_8f9d1436" },
                { "party_angelica", "char_portrait_8f9d1436" },
                { "trust_healer", "char_portrait_8f9d1436" },

                { "dante_ferros", "char_portrait_953ddc38" },
                { "dante", "char_portrait_953ddc38" },
                { "portrait_06_dante_ferros", "char_portrait_953ddc38" },
                { "engenheiro_balistico", "char_portrait_953ddc38" },
                { "leg_dante_ferros", "char_portrait_953ddc38" },
                { "leg_03_dante_ferros", "char_portrait_953ddc38" },
                { "party_dante", "char_portrait_953ddc38" },

                { "rhea_voss", "char_portrait_49147482" },
                { "rhea", "char_portrait_49147482" },
                { "portrait_07_rhea_voss", "char_portrait_49147482" },
                { "leg_rhea_voss", "char_portrait_49147482" },
                { "leg_06_rhea_voss", "char_portrait_49147482" },
                { "party_rhea", "char_portrait_49147482" },
                { "trust_burster", "char_portrait_49147482" },

                { "lucien_vey", "char_portrait_a141f97e" },
                { "lucien", "char_portrait_a141f97e" },
                { "portrait_08_lucien_vey", "char_portrait_a141f97e" },
                { "inquisidor_psionico", "char_portrait_a141f97e" },
                { "leg_lucien_vey", "char_portrait_a141f97e" },
                { "leg_04_lucien_vey", "char_portrait_a141f97e" },
                { "party_lucien", "char_portrait_a141f97e" },

                { "nyra_astria", "char_portrait_a26a8dc9" },
                { "nyra", "char_portrait_a26a8dc9" },
                { "portrait_09_nyra_astria", "char_portrait_a26a8dc9" },
                { "leg_nyra_astria", "char_portrait_a26a8dc9" },
                { "leg_05_nyra_astria", "char_portrait_a26a8dc9" },
                { "party_nyra", "char_portrait_a26a8dc9" },

                { "kieran_ashvale", "char_portrait_57d3329a" },
                { "kieran", "char_portrait_57d3329a" },
                { "portrait_10_kieran_ashvale", "char_portrait_57d3329a" },
                { "leg_kieran_ashvale", "char_portrait_57d3329a" },
                { "leg_07_kieran_ashvale", "char_portrait_57d3329a" },
                { "party_kieran", "char_portrait_57d3329a" },
                { "trust_dd", "char_portrait_57d3329a" },

                { "selene_vaelor", "char_portrait_0ee45017" },
                { "selene", "char_portrait_0ee45017" },
                { "portrait_11_selene_vaelor", "char_portrait_0ee45017" },
                { "leg_selene_vaelor", "char_portrait_0ee45017" },
                { "leg_08a_selene_vaelor", "char_portrait_0ee45017" },
                { "party_selene", "char_portrait_0ee45017" },
                { "gemea_celeste", "char_portrait_0ee45017" },

                { "noxian_vaelor", "char_portrait_9523c0b2" },
                { "noxian", "char_portrait_9523c0b2" },
                { "portrait_12_noxian_vaelor", "char_portrait_9523c0b2" },
                { "leg_noxian_vaelor", "char_portrait_9523c0b2" },
                { "leg_08b_noxian_vaelor", "char_portrait_9523c0b2" },
                { "party_noxian", "char_portrait_9523c0b2" },
                { "gemeo_abissal", "char_portrait_9523c0b2" },

                { "darian_locke", "char_portrait_5b9c9047" },
                { "darian", "char_portrait_5b9c9047" },
                { "portrait_13_darian_locke", "char_portrait_5b9c9047" },
                { "leg_darian_locke", "char_portrait_5b9c9047" },
                { "leg_09_darian_locke", "char_portrait_5b9c9047" },
                { "party_darian", "char_portrait_5b9c9047" },

                { "arquiteto_malakor", "char_portrait_7127419f" },
                { "malakor", "char_portrait_7127419f" },
                { "portrait_14_arquiteto_malakor", "char_portrait_7127419f" },

                { "party_cibermonge", "char_portrait_196cdaef" },
                { "cibermonge_companion", "char_portrait_196cdaef" },

                { "aria", "char_portrait_8622c235" },
                { "hero_aria", "char_portrait_8622c235" },
                { "aria_bio_maga", "char_portrait_8622c235" },

                { "koor_dwarf", "portrait_npc_koor_dwarf" },
                { "koor", "portrait_npc_koor_dwarf" },
                { "anao", "portrait_npc_koor_dwarf" },
                { "o_anao", "portrait_npc_koor_dwarf" },
                { "anao_koor", "portrait_npc_koor_dwarf" },
                { "portrait_npc_anao_koor", "portrait_npc_koor_dwarf" },
                { "portrait_npc_koor_dwarf", "portrait_npc_koor_dwarf" },
                { "npc_dwarf_blacksmith_portrait", "portrait_npc_koor_dwarf" },
                { "dwarf", "portrait_npc_koor_dwarf" },
                { "dwarf_merchant", "portrait_npc_koor_dwarf" },
                { "dwarf_blacksmith", "portrait_npc_koor_dwarf" },
                { "koor_dwarf_merchant", "portrait_npc_koor_dwarf" },
                { "npc_koor", "portrait_npc_koor_dwarf" },
                { "npc_koor_dwarf", "portrait_npc_koor_dwarf" },
                { "npc_koor_dwarf_merchant", "portrait_npc_koor_dwarf" },
                { "gurim_korr", "portrait_npc_koor_dwarf" },

                { "aurelia", "char_portrait_8f9d1436" },
                { "aurelia_solis", "char_portrait_8f9d1436" },
                { "leg_aurelia", "char_portrait_8f9d1436" },
                { "party_aurelia", "char_portrait_8f9d1436" },

                // Monstros / Bosses (ICONES PERSONAGENS - MONSTROS BOSS/MOSTROS)
                { "gigante_arvore", "portrait_boss_gigante_arvore" },
                { "o_gigante_arvore", "portrait_boss_gigante_arvore" },
                { "arvore_ancestral", "portrait_boss_gigante_arvore" },
                { "boss_arvore", "portrait_boss_gigante_arvore" },
                { "boss_arovre", "portrait_boss_gigante_arvore" },
                { "boss_arvore_ancestral", "portrait_boss_gigante_arvore" },
                { "ancestral_tree", "portrait_boss_gigante_arvore" },
                { "giant_tree", "portrait_boss_gigante_arvore" },
                { "portrait_boss_gigante_arvore", "portrait_boss_gigante_arvore" },

                { "guardiao_do_cristal", "portrait_boss_guardiao_cristal" },
                { "o_guardiao_do_cristal", "portrait_boss_guardiao_cristal" },
                { "guardiao_cristal", "portrait_boss_guardiao_cristal" },
                { "boss_gigante", "portrait_boss_guardiao_cristal" },
                { "crystal_guardian", "portrait_boss_guardiao_cristal" },
                { "guardian", "portrait_boss_guardiao_cristal" },
                { "vael", "portrait_boss_guardiao_cristal" },
                { "vael_o_mestre_do_tempo", "portrait_boss_guardiao_cristal" },
                { "vael_master_of_time", "portrait_boss_guardiao_cristal" },
                { "boss_vael", "portrait_boss_guardiao_cristal" },
                { "portrait_boss_guardiao_cristal", "portrait_boss_guardiao_cristal" },

                { "slime_cosmico", "portrait_boss_glob_king" },
                { "o_slime_cosmico", "portrait_boss_glob_king" },
                { "cosmic_slime", "portrait_boss_glob_king" },
                { "glob", "portrait_boss_glob_king" },
                { "o_glob", "portrait_boss_glob_king" },
                { "glob_o_grande_comedor", "portrait_boss_glob_king" },
                { "o_glob_o_grande_comedor", "portrait_boss_glob_king" },
                { "the_glob", "portrait_boss_glob_king" },
                { "glob_the_great_devourer", "portrait_boss_glob_king" },
                { "boss_glob", "portrait_boss_glob_king" },
                { "glob_king", "portrait_boss_glob_king" },
                { "rei_glob", "portrait_boss_glob_king" },
                { "boss_rei_glob", "portrait_boss_glob_king" },
                { "portrait_boss_glob_king", "portrait_boss_glob_king" },

                { "serpente", "portrait_boss_serpente_cosmica" },
                { "serpente_cosmica", "portrait_boss_serpente_cosmica" },
                { "serpente_de_3_cabecas", "portrait_boss_serpente_cosmica" },
                { "a_serpente_de_3_cabecas", "portrait_boss_serpente_cosmica" },
                { "cabeca_do_passado", "portrait_boss_serpente_cosmica" },
                { "cabeca_do_presente", "portrait_boss_serpente_cosmica" },
                { "cabeca_do_futuro", "portrait_boss_serpente_cosmica" },
                { "cabeca_esquerda", "portrait_boss_serpente_cosmica" },
                { "cabeca_central", "portrait_boss_serpente_cosmica" },
                { "cabeca_direita", "portrait_boss_serpente_cosmica" },
                { "three_headed_serpent", "portrait_boss_serpente_cosmica" },
                { "cosmic_serpent", "portrait_boss_serpente_cosmica" },
                { "past_head", "portrait_boss_serpente_cosmica" },
                { "present_head", "portrait_boss_serpente_cosmica" },
                { "future_head", "portrait_boss_serpente_cosmica" },
                { "left_head", "portrait_boss_serpente_cosmica" },
                { "central_head", "portrait_boss_serpente_cosmica" },
                { "right_head", "portrait_boss_serpente_cosmica" },
                { "portrait_boss_serpente_cosmica", "portrait_boss_serpente_cosmica" },

                { "devorador_de_crosta", "portrait_boss_colosso_caranguejo" },
                { "crust_devourer", "portrait_boss_colosso_caranguejo" },
                { "colosso_caranguejo", "portrait_boss_colosso_caranguejo" },
                { "colosso_caranguejo_cosmico", "portrait_boss_colosso_caranguejo" },
                { "colosso_caranguejo_das_espadas", "portrait_boss_colosso_caranguejo" },
                { "crab_boss", "portrait_boss_colosso_caranguejo" },
                { "boss_colosso_caranguejo", "portrait_boss_colosso_caranguejo" },
                { "portrait_boss_colosso_caranguejo", "portrait_boss_colosso_caranguejo" },

                { "colosso_subterraneo", "portrait_boss_colosso_subterraneo" },
                { "boss_colosso_subterraneo", "portrait_boss_colosso_subterraneo" },
                { "portrait_boss_colosso_subterraneo", "portrait_boss_colosso_subterraneo" },

                // Monstros / Soldados (Bestiary dedicado)
                { "khardun_lava_wolf", "Textures/UI/Bestiary/khardun_lava_wolf" },
                { "soldado_lanceiro", "Textures/UI/Bestiary/soldado_lanceiro" },
                { "soldado_mago", "Textures/UI/Bestiary/soldado_mago" }
            };
        }
    }
}
