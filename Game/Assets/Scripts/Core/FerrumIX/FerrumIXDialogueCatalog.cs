namespace PlanetDiscover.Core.FerrumIX
{
    /// <summary>
    /// Catálogo puro (zero UnityEngine) de diálogos canônicos, dilema moral da Cúpula Sul,
    /// pistas da Malha de Pressão e falas de batalha da <b>3ª Fase — Ferrum-IX (Cap. III)</b>.
    /// </summary>
    public static class FerrumIXDialogueCatalog
    {
        public static string GetDanteIntroTitle(bool en) =>
            en ? "DANTE FERROS · BALLISTIC ENGINEER" : "DANTE FERROS · ENGENHEIRO BALÍSTICO";

        public static string GetDanteIntroBody(bool en) => en
            ? "\"Know what karma is, royalty? Karma is just barrel recoil. Someone up top fired crooked — and the people living down below get their shoulders dislocated.\"\n\n" +
              "The Order's Armored General Kargos sealed the Refinery Core to rip out the 3rd Fragment — the Kinetic Crystal — while letting acid ducts rupture over the South Civic Dome.\n\n" +
              "• Northeast (03c): Equalize all 3 Pressure Grid Manometers (Alpha · Beta · Gamma) to unlock the Kinetic Bypass.\n" +
              "• Southwest (03b): Speak with Dr. Neda at the South Dome.\n" +
              "• Southeast (03d): Breach the Refinery Core and defeat General Kargos!"
            : "«Sabe o que é karma, realeza? Karma é só recuo de cano. Alguém lá em cima atirou torto, e quem desloca o ombro é quem mora embaixo.»\n\n" +
              "O General Blindado Kargos selou o Núcleo da Refinaria para arrancar o 3º Fragmento — o Cristal Cinético — deixando os dutos de ácido romperem sobre a Cúpula Sul.\n\n" +
              "• Nordeste (03c): Equalize os 3 Manômetros da Malha de Pressão (Alfa · Beta · Gama) para liberar o Bypass Cinético.\n" +
              "• Sudoeste (03b): Fale com a Doutora Neda na Cúpula Sul (400 Operários).\n" +
              "• Sudeste (03d): Rompa o Portão da Refinaria e derrote o General Kargos!";

        public static string GetDoctorNedaTitle(bool en) =>
            en ? "DR. NEDA · SOUTH CIVIC DOME (400 WORKERS)" : "DOUTORA NEDA · CÚPULA SUL (400 OPERÁRIOS)";

        public static string GetDoctorNedaBody(FerrumIXProgress progress, bool en)
        {
            bool solved = progress != null && progress.PressureGridSolved;
            int cnt = progress != null ? progress.ManometersEqualizedCount : 0;
            if (en)
            {
                string status = solved
                    ? "✦ PRESSURE GRID EQUALIZED (3/3)! The Kinetic Bypass (Third Way) is READY — we can save all 400 workers AND unlock the Refinery Gate!"
                    : $"Pressure Grid status: {cnt}/3 manometers equalized (Northeast, Zone 03c). Equalize all 3 first to unlock the Third Way — Kinetic Bypass!";
                return "\"The acid pipelines are cracking right above our medical dome while the Siege Walker tears at the Kinetic Crystal!\"\n\n" +
                       status + "\n\nChoose how to breach the Refinery Core:";
            }
            string statusPt = solved
                ? "✦ MALHA DE PRESSÃO EQUALIZADA (3/3)! O Bypass Cinético (Terceira Via) está PRONTO — podemos salvar os 400 operários E destravar o Portão da Refinaria!"
                : $"Malha de Pressão: {cnt}/3 manômetros equalizados (Nordeste, Zona 03c). Equalize os 3 primeiro para liberar a Terceira Via — Bypass Cinético!";
            return "«Os dutos de ácido estão se rompendo sobre a Cúpula Sul enquanto o Andarilho de Cerco tenta arrancar o Cristal Cinético!»\n\n" +
                   statusPt + "\n\nEscolha como romper o bloqueio do Núcleo da Refinaria:";
        }

        public static string GetManometerSuccessToast(FerrumIXInteractKind kind, int totalEqualized, bool en)
        {
            switch (kind)
            {
                case FerrumIXInteractKind.ManometerAlpha:
                    return en
                        ? $"✦ Manometer Alpha equalized with Dante's Conductor Pins! ({totalEqualized}/3)"
                        : $"✦ Manômetro Alfa equalizado com os Pinos Condutores de Dante! ({totalEqualized}/3)";
                case FerrumIXInteractKind.ManometerBeta:
                    return en
                        ? $"✦ Manometer Beta locked with Korr's Hydraulic Clamp! ({totalEqualized}/3)"
                        : $"✦ Manômetro Beta travado pela Força Hidráulica de Korr! ({totalEqualized}/3)";
                default:
                    return en
                        ? $"✦ Manometer Gamma stabilized with the Ring Cryo-Seal! ({totalEqualized}/3)"
                        : $"✦ Manômetro Gama estabilizado com o Selo Criogênico do Anel! ({totalEqualized}/3)";
            }
        }

        public static string GetKargosBattleCry(int phase, bool en)
        {
            switch (phase)
            {
                case 1:
                    return en
                        ? "GENERAL KARGOS: \"Step into my furnace, little stars — your bones will temper my anvil!\""
                        : "GENERAL KARGOS: «Entrem na minha fornalha, estrelinhas — seus ossos vão temperar a minha bigorna!»";
                case 2:
                    return en
                        ? "GENERAL KARGOS: \"STEEL PLATE ENGAGED! Raise the slag pressure — burn them to ash!\""
                        : "GENERAL KARGOS: «BLINDAGEM DE AÇO ATIVADA! Elevem a pressão das caldeiras — reduzam-nos a escória!»";
                default:
                    return en
                        ? "GENERAL KARGOS: \"FURNACE QUAKE! The Kinetic Crystal belongs to the Iron Order!\""
                        : "GENERAL KARGOS: «TERREMOTO DA FORNALHA! O Cristal Cinético pertence à Ordem de Ferro!»";
            }
        }

        public static string GetChapterVictoryTitle(bool en) =>
            en ? "FRAGMENT 3/7 CLAIMED · KINETIC CRYSTAL" : "FRAGMENTO 3/7 CONQUISTADO · CRISTAL CINÉTICO";

        public static string GetChapterVictoryBody(FerrumIXProgress progress, bool en)
        {
            bool saved = progress != null && progress.IsSouthDomeSaved;
            if (en)
            {
                string epilogue = saved
                    ? "Dr. Neda and all 400 workers survived — she pledges to open the Free Harbor antidote lab for ANU."
                    : "The South Dome memorial echoes Dante's lesson: physics never forgives cutting corners on someone else's filter.";
                return "✦ Sword of Destiny Fragment 3/7 — KINETIC CRYSTAL (+12% Attack Speed & Critical Knockback) socketed into your chronicle!\n\n" +
                       epilogue + "\n\n" +
                       "Dante Ferros extracts the Siege Walker's black-box telemetry: the next signal points straight to CHAPTER IV — NODE-ZERO!\n\n" +
                       "Life Lesson (Butterfly Codex): \"Karma Is Moral Physics — whatever haste and waste we push downward always dislocates someone's shoulder below.\"";
            }
            string epiloguePt = saved
                ? "Doutora Neda e os 400 operários foram salvos — ela fundará o hospital comunitário e o laboratório de antídotos no Porto Livre de ANU."
                : "O memorial da Cúpula Sul ecoa a lição de Dante: a física nunca perdoa quem economiza no filtro dos outros.";
            return "✦ Fragmento 3/7 da Espada do Destino — CRISTAL CINÉTICO (+12% Velocidade de Ataque e Recuo no Crítico) conquistado!\n\n" +
                   epiloguePt + "\n\n" +
                   "Dante Ferros reforma os estabilizadores e extrai do Andarilho de Cerco o sinal de telemetria apontando para o CAPÍTULO IV — NÓ-ZERO!\n\n" +
                   "Lição do Códice da Borboleta: «Karma É Física Moral — toda pressa, lixo e indiferença que empurramos para baixo sempre desloca o ombro de alguém lá embaixo.»";
        }
    }
}
