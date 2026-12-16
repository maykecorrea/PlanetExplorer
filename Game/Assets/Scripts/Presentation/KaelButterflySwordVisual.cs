using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Characters;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Story;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// A lâmina-borboleta (ESPADA PRINCIPAL) é exclusiva do Kael. A Espada do Destino (wpn_espada_do_destino) é compartilhada
    /// pelo protagonista e pelo aliado canônico do Slot PT 2 (Kael ou Aelira): só quando quem a empunha é o Kael ela aparece
    /// com o modelo/ícone da borboleta. Em qualquer outro portador (Aelira, herói criado) e na mochila/loja, usa o visual
    /// anterior (wpn_t4_espada_2m). Stats e encaixes do item não mudam.
    /// </summary>
    public static class KaelButterflySwordVisual
    {
        public const string ButterflyModelPath = "Models/Weapons/wpn_kael_asa_borboleta";
        public const string ButterflyIconPath = "Textures/UI/Items/wpn_kael_asa_borboleta";

        private static Texture2D _icon;

        public static bool IsSwordOfDestiny(string itemId) => DestinyCrystalGems.IsSwordOfDestiny(itemId);

        /// <summary>True se a unidade é o Kael (líder protagonista masculino legado ou aliado canônico Kael). Herói criado nunca é Kael.</summary>
        public static bool IsKael(CombatUnitState unit, bool protagonistIsFemale)
        {
            if (unit == null) return false;
            string uid = (unit.UnitId ?? string.Empty).Trim().ToLowerInvariant();
            if (uid == AvatarCustomizationData.CanonicalAllyUnitIdAelira || uid == "aelira") return false;
            if (uid == AvatarCustomizationData.CanonicalAllyUnitIdKael || uid == "kael") return true;
            if (uid == AvatarCustomizationData.AvatarLeaderUnitId) return false;
            if (PartyLeaderSwitchRules.IsCanonicalAllyUnit(unit, out bool allyFemale)) return !allyFemale;
            if (!PartyLeaderSwitchRules.IsProtagonistUnit(unit)) return false;
            if (!string.IsNullOrWhiteSpace(unit.BodyPresetId)) return false; // avatar customizado
            string nm = (unit.Name ?? string.Empty).Trim();
            if (nm.IndexOf("aelira", System.StringComparison.OrdinalIgnoreCase) >= 0) return false;
            if (nm.IndexOf("kael", System.StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return !protagonistIsFemale;
        }

        /// <summary>Modelo da Espada do Destino para este portador; null se não houver override (usa o modelo padrão do item).</summary>
        /// <summary>Como acima, consultando o gênero do protagonista só quando a arma é a Espada do Destino (evita Find* por chamada).</summary>
        public static string ResolveModelOverride(string equippedWeaponId, CombatUnitState holder)
        {
            if (!IsSwordOfDestiny(equippedWeaponId) || holder == null) return null;
            return ResolveModelOverride(equippedWeaponId, holder, ProtagonistIsFemale());
        }

        public static string ResolveModelOverride(string equippedWeaponId, CombatUnitState holder, bool protagonistIsFemale)
        {
            return IsSwordOfDestiny(equippedWeaponId) && IsKael(holder, protagonistIsFemale) ? ButterflyModelPath : null;
        }

        /// <summary>Ícone da lâmina-borboleta quando a Espada do Destino é exibida como equipamento do Kael; null = ícone padrão.</summary>
        public static Texture2D ResolveIconOverride(string itemId, CombatUnitState holder, bool protagonistIsFemale)
        {
            if (!IsSwordOfDestiny(itemId) || !IsKael(holder, protagonistIsFemale)) return null;
            if (_icon == null) _icon = Resources.Load<Texture2D>(ButterflyIconPath);
            return _icon;
        }

        /// <summary>Gênero do protagonista da sessão ativa (false = Kael quando não há sessão).</summary>
        public static bool ProtagonistIsFemale()
        {
            var s = UI.LowHpBloodOverlay.ResolveSession();
            if (s == null) return false;
            if (s.Avatar != null && s.Avatar.IsConfigured) return s.Avatar.IsFemale;
            return s.Journey != null && s.Journey.HeroIsFemale;
        }
    }
}
