using PlanetDiscover.Core.Characters;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Story;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Fonte ÚNICA do retrato 2D de qualquer membro do grupo (HUD, painel de Formação, Reserva, chat/diálogos).
    /// O líder/avatar usa exatamente o mesmo critério do palco 3D (<see cref="CharacterActionProfileCatalog.IsCustomAvatarUnit"/>
    /// + preset da unidade ou do avatar da sessão), então a miniatura nunca diverge do corpo 3D escolhido na criação.
    /// Companheiros seguem o caminho normal de <see cref="PartyLeaderSwitchRules.ResolvePortraitKeyForUnit"/>.
    /// </summary>
    public static class PartyPortraitResolver
    {
        /// <summary>True se a unidade é o avatar customizado do jogador (mesma regra do palco 3D de formação).</summary>
        public static bool IsAvatarLeader(CombatUnitState unit, AvatarCustomizationData avatar, int squadSlot)
        {
            if (unit == null) return false;
            if (PartyLeaderSwitchRules.IsCanonicalAllyUnit(unit, out _)) return false;
            bool distinct = CharacterActionProfileCatalog.HasDistinctNonAvatarIdentity(unit);
            bool isMainHero = PartyLeaderSwitchRules.IsProtagonistUnit(unit) || (!distinct && squadSlot == 0);
            return CharacterActionProfileCatalog.IsCustomAvatarUnit(unit, avatar, isMainHero);
        }

        /// <summary>Preset M01..F07 do corpo exibido no palco 3D para esta unidade.</summary>
        public static string ResolveAvatarPresetId(CombatUnitState unit, AvatarCustomizationData avatar, bool heroFemale)
        {
            string raw = unit != null && !string.IsNullOrWhiteSpace(unit.BodyPresetId)
                ? unit.BodyPresetId
                : (avatar != null ? avatar.BodyPresetId : null);
            return AvatarCustomizationData.NormalizePresetId(raw, avatar != null ? avatar.IsFemale : heroFemale);
        }

        /// <summary>Chave de retrato (ex.: "portrait_M03" ou "char_portrait_xxxx") para <see cref="CharacterPortraitView.LoadPreferred"/>.</summary>
        public static string ResolveKey(CombatUnitState unit, string heroPortraitId, bool heroFemale, AvatarCustomizationData avatar, int squadSlot)
        {
            if (IsAvatarLeader(unit, avatar, squadSlot))
                return CharacterPortraitCatalog.AvatarPortraitPrefix + ResolveAvatarPresetId(unit, avatar, heroFemale);
            return PartyLeaderSwitchRules.ResolvePortraitKeyForUnit(unit, heroPortraitId, heroFemale);
        }
    }
}
