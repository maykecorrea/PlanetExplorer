using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Characters;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Story;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Resolve o visual da Espada do Destino (wpn_espada_do_destino) para qualquer portador, incluindo Kael.
    /// Kael agora empunha a lâmina alada canônica Corte Soberano / Espada do Destino (<c>Models/Weapons/wpn_t4_espada_2m</c>
    /// e <c>Textures/UI/Items/wpn_espada_do_destino.png</c>, alinhada a <c>anu_corte_soberano.png</c>), sem override visual.
    /// O arquivo <c>wpn_kael_asa_borboleta.fbx</c> permanece no disco para o teste de catálogo das 84 armas.
    /// </summary>
    public static class KaelButterflySwordVisual
    {
        public const string ButterflyModelPath = "Models/Weapons/wpn_kael_asa_borboleta";
        public const string ButterflyIconPath = "Textures/UI/Items/wpn_kael_asa_borboleta";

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

        /// <summary>Sem override: retorna null para que Kael use o modelo canônico do item (wpn_t4_espada_2m).</summary>
        public static string ResolveModelOverride(string equippedWeaponId, CombatUnitState holder)
        {
            if (!IsSwordOfDestiny(equippedWeaponId) || holder == null) return null;
            return ResolveModelOverride(equippedWeaponId, holder, ProtagonistIsFemale());
        }

        /// <summary>Sem override: retorna null para que Kael use o modelo canônico Corte Soberano / Espada do Destino (wpn_t4_espada_2m).</summary>
        public static string ResolveModelOverride(string equippedWeaponId, CombatUnitState holder, bool protagonistIsFemale)
        {
            return null;
        }

        /// <summary>Sem override: retorna null para usar o ícone canônico da Espada do Destino (wpn_espada_do_destino.png, alinhado a anu_corte_soberano.png).</summary>
        public static Texture2D ResolveIconOverride(string itemId, CombatUnitState holder, bool protagonistIsFemale)
        {
            return null;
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
