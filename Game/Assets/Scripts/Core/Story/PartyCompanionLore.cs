using PlanetDiscover.Core.Combat;

namespace PlanetDiscover.Core.Story
{
    /// <summary>
    /// Textos do modal de entrada na party lidos dos catálogos de história existentes (nada de lore novo):
    /// título = AetherChroniclesCatalog (arquétipo lendário), linha de lore = origem cósmica do arquétipo
    /// (CosmicOrigin); senão o resumo do vídeo do capítulo em que ele aparece (MainStoryChroniclesCatalog);
    /// senão uma linha neutra (e <see cref="FromStoryData"/> = false para o relatório).
    /// </summary>
    public static class PartyCompanionLore
    {
        public const string NeutralLoreLine = "Um novo aliado agora luta ao seu lado.";

        public static string Title(string legendaryId)
        {
            var def = AetherChroniclesCatalog.GetLegendary(legendaryId);
            return def != null && !string.IsNullOrWhiteSpace(def.Name) ? def.Name : "Parceiro";
        }

        public static string LoreLine(string legendaryId, out bool fromStoryData)
        {
            fromStoryData = true;
            var def = AetherChroniclesCatalog.GetLegendary(legendaryId);
            if (def != null && !string.IsNullOrWhiteSpace(def.CosmicOrigin)) return def.CosmicOrigin.Trim();
            var chapters = MainStoryChroniclesCatalog.Chapters;
            if (chapters != null)
                for (int i = 0; i < chapters.Count; i++)
                {
                    var ch = chapters[i];
                    if (ch != null && ch.FeaturedLegendaryId == legendaryId && !string.IsNullOrWhiteSpace(ch.IntroVideoSummary))
                        return ch.IntroVideoSummary.Trim();
                }
            fromStoryData = false;
            return NeutralLoreLine;
        }

        /// <summary>"1º Parceiro", "2º Parceiro"… pela posição na lista de membros (sem contar o herói).</summary>
        public static string SlotLabel(Chapter01TrilogyProgressState progress, string memberId)
        {
            int idx = progress?.PartyMemberIds != null ? progress.PartyMemberIds.IndexOf(memberId) : -1;
            return $"{(idx < 0 ? 1 : idx + 1)}º Parceiro";
        }
    }
}
