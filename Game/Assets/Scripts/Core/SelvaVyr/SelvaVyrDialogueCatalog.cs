namespace PlanetDiscover.Core.SelvaVyr
{
    /// <summary>
    /// Catálogo puro (zero UnityEngine) de diálogos canônicos, dilema moral da Cria Albina,
    /// pistas de A Respiração da Copa-Mãe e falas de batalha da <b>6ª Fase — Selva Venenosa de Vyr (Cap. VI)</b>.
    /// </summary>
    public static class SelvaVyrDialogueCatalog
    {
        public static string GetNyraIntroTitle(bool en) =>
            en ? "NYRA ASTRIA · DRACONIC HYBRID" : "NYRA ASTRIA · HÍBRIDA DRACÔNICA";

        public static string GetNyraIntroBody(bool en) => en
            ? "\"Sky-folk think evolving means becoming invincible. That's a lie told by people terrified of dying. Down here, the crystal isn't a sword battery — it's a lung.\"\n\n" +
              "The Order's Corrupted Alchemist deployed an Incendiary Chemical Dredge at the roots of the Mother-Canopy to tear out the 6th Fragment — the Crystal of Life — raining fire canisters directly over the Draconic Nursery.\n\n" +
              "• South & West (06a / 06b): Pollinate all 3 Mother-Flowers (Alpha · Beta · Gamma) to restore The Breath of the Mother-Canopy.\n" +
              "• East (06c): Protect the Albino Hatchling in the Draconic Nursery and face the Bioluminescent Sovereign.\n" +
              "• North (06d): Open the Alchemical Spore Barrier and destroy the Corrupted Alchemist!"
            : "«O povo do céu acha que evoluir é ficar invencível. Mentira de quem tem medo de morrer. Aqui o cristal não é bateria de espada — é pulmão.»\n\n" +
              "O Alquimista Corrompido da Ordem ancorou uma Draga Incendiária sob a Copa-Mãe para arrancar o 6º Fragmento — o Cristal da Vida — despejando cilindros químicos sobre o Berçário Dracônico.\n\n" +
              "• Sul e Oeste (06a / 06b): Polinize as 3 Flores-Mãe (Alfa · Beta · Gama) para completar A Respiração da Copa-Mãe.\n" +
              "• Leste (06c): Socorra a Cria Albina no Berçário Dracônico e enfrente a Soberana Bioluminescente.\n" +
              "• Norte (06d): Rompa a Barreira de Esporos / Comporta Alquímica e derrote o Alquimista Corrompido!";

        public static string GetCriaAlbinaTitle(bool en) =>
            en ? "ALBINO HATCHLING · DRACONIC NURSERY (06c)" : "CRIA ALBINA DA COPA-MÃE · BERÇÁRIO DRACÔNICO (06c)";

        public static string GetCriaAlbinaBody(SelvaVyrProgress progress, bool en)
        {
            bool solved = progress != null && progress.CanopyBreathSolved;
            int cnt = progress != null ? progress.MotherFlowersPollinatedCount : 0;
            if (en)
            {
                string status = solved
                    ? "✦ BREATH OF THE MOTHER-CANOPY RESTORED (3/3)! Containment Spores (Third Way) are READY — we can shield the Albino Hatchling AND unlock the Alchemical Barrier!"
                    : $"Mother-Canopy Breath status: {cnt}/3 Mother-Flowers pollinated (Zones 06a/06b). Pollinate all 3 first to unlock the Third Way — Containment Spores!";
                return "The fragile crystalline-white dragon hatchling shivers beneath shattered stained-glass branches as the Corrupted Alchemist's dredge drops incendiary cylinders over the nursery!\n\n" +
                       status + "\n\nChoose how to confront the Alchemical Dredge:";
            }

            string statusPt = solved
                ? "✦ RESPIRAÇÃO DA COPA-MÃE RESTAURADA (3/3)! Os Esporos de Contenção (Terceira Via) estão PRONTOS — podemos proteger a Cria Albina E destravar a Comporta Alquímica!"
                : $"Respiração da Copa-Mãe: {cnt}/3 Flores-Mãe polinizadas (Zonas 06a/06b). Polinize as 3 primeiro para liberar a Terceira Via — Esporos de Contenção!";
            return "O filhote dracônico albino de asas translúcidas treme sob os galhos de vitral enquanto a draga do Alquimista Corrompido despeja cilindros incendiários diretamente sobre o berçário!\n\n" +
                   statusPt + "\n\nEscolha como romper o bloqueio do Santuário da Draga:";
        }

        public static string GetMotherFlowerSuccessToast(SelvaVyrInteractKind kind, int totalPollinated, bool en)
        {
            switch (kind)
            {
                case SelvaVyrInteractKind.MotherFlowerAlpha:
                    return en
                        ? $"✦ Mother-Flower Alpha pollinated by Biological Winds! ({totalPollinated}/3)"
                        : $"✦ Flor-Mãe Alfa polinizada pelos Ventos Biológicos! ({totalPollinated}/3)";
                case SelvaVyrInteractKind.MotherFlowerBeta:
                    return en
                        ? $"✦ Mother-Flower Beta awakened via Natural Canopy Ducts! ({totalPollinated}/3)"
                        : $"✦ Flor-Mãe Beta desperta pelos Dutos Naturais da Copa-Mãe! ({totalPollinated}/3)";
                default:
                    return en
                        ? $"✦ Mother-Flower Gamma bloomed — Toxic Clouds neutralized! ({totalPollinated}/3)"
                        : $"✦ Flor-Mãe Gama floresceu — Nuvens Tóxicas congeladas! ({totalPollinated}/3)";
            }
        }

        public static string GetAlchemistBattleCry(int phase, bool en)
        {
            switch (phase)
            {
                case 1:
                    return en
                        ? "CORRUPTED ALCHEMIST: \"Burn the roots, distill the sap! Incendiary Chemical Bombs — IGNITE!\""
                        : "ALQUIMISTA CORROMPIDO: «Queimem as raízes, destilem a seiva! Bombas Incendiárias Químicas — IGNITAR!»";
                case 2:
                    return en
                        ? "CORRUPTED ALCHEMIST: \"CORROSIVE CLOUD DEPLOYED! Your fragile lungs cannot survive my Order's formula!\""
                        : "ALQUIMISTA CORROMPIDO: «NUVEM CORROSIVA LIBERADA! Seus pulmões frágeis não resistem à fórmula da Ordem!»";
                default:
                    return en
                        ? "CORRUPTED ALCHEMIST: \"DREDGE SPORE HARVEST AT MAXIMUM! The Crystal of Life belongs to Malakor's Order!\""
                        : "ALQUIMISTA CORROMPIDO: «COLHEITA DE ESPOROS NO MÁXIMO! O Cristal da Vida pertence à Ordem de Malakor!»";
            }
        }

        public static string GetChapterVictoryTitle(bool en) =>
            en ? "FRAGMENT 6/7 CLAIMED · CRYSTAL OF LIFE" : "FRAGMENTO 6/7 CONQUISTADO · CRISTAL DA VIDA";

        public static string GetChapterVictoryBody(SelvaVyrProgress progress, bool en)
        {
            bool saved = progress != null && progress.IsCriaAlbinaSaved;
            if (en)
            {
                string epilogue = saved
                    ? "The Albino Hatchling survived — she will grow to soar over the living garden built around ANU's Free Harbor."
                    : "The Nursery memorial whispers softly: wings that never touched the sky because calculation came before care.";
                return "✦ Sword of Destiny Fragment 6/7 — CRYSTAL OF LIFE (+10% Healing & Combat Regeneration) awakened in your chronicle!\n\n" +
                       epilogue + "\n\n" +
                       "The Mother-Canopy exhales golden pollen across Vyr as Nyra Astria feels the twin pulse of the final fragment echoing from CHAPTER VII — THE DEBRIS RIFT!\n\n" +
                       "Life Lesson (Butterfly Codex): \"The Greatest Strength Lives in What Is Fragile — the rigid tree snaps in the hurricane; soft grass bends and wakes whole at dawn.\"";
            }

            string epiloguePt = saved
                ? "A Cria Albina foi salva — ela crescerá para sobrevoar o jardim vivo construído ao redor do Porto Livre de ANU."
                : "O memorial do Berçário ecoa em silêncio: «Cria Albina de Vyr — asas que nunca chegaram a tocar o céu porque o cálculo veio antes do cuidado.»";
            return "✦ Fragmento 6/7 da Espada do Destino — CRISTAL DA VIDA (Pulso vital da Copa-Mãe: +10% Cura e Regeneração em Combate) conquistado!\n\n" +
                   epiloguePt + "\n\n" +
                   "A Copa-Mãe exala pólen dourado sobre toda Vyr enquanto Nyra Astria sente o pulso duplo do último fragmento ecoando no CAPÍTULO VII — FENDA DOS DESTROÇOS!\n\n" +
                   "Lição do Códice da Borboleta: «A Maior Força Mora No Que É Frágil — a árvore rígida parte ao meio no primeiro furacão; o capim macio deita no chão e acorda inteiro de manhã.»";
        }
    }
}
