using System;
using System.Collections.Generic;

namespace PlanetDiscover.Core.Cosmos
{
    /// <summary>Seção do Atlas Estelar (lista de destinos + mapa): história, exploração ou secreto.</summary>
    public enum StarMapSection
    {
        Story = 0,
        Exploration = 1,
        Secret = 2
    }

    /// <summary>Como um corpo aparece no Atlas Estelar: nome de exibição, subtítulo, selo de capítulo e seção.</summary>
    public struct StarMapPlanetEntry
    {
        public string BodyId;
        public string DisplayName;
        public string Subtitle;
        public string ChapterLabel;
        public int ChapterOrder;
        public StarMapSection Section;
        public string GuardiansPt;
        public string GuardiansEn;
    }

    /// <summary>Entrada do layout esquemático (posição real XZ + seção/ordem).</summary>
    public struct StarMapLayoutInput
    {
        public string BodyId;
        public StarMapSection Section;
        public int ChapterOrder;
        public float RealX;
        public float RealZ;
        public float RealOrbitRadius;
    }

    /// <summary>
    /// Waypoint orbital de campanha exibido no Atlas Estelar ancorado a um planeta existente
    /// sem adicionar corpos a <see cref="StarGalaxySystem.Planets"/> (preserva invariante Count == 11).
    /// </summary>
    public struct OrbitalCampaignWaypoint
    {
        public string WaypointId;
        public string AnchorBodyId;
        public string RequiredActId;
        public int ChapterOrder;
        public string ChapterLabelPt;
        public string ChapterLabelEn;
        public string DisplayNamePt;
        public string DisplayNameEn;
        public string SubtitlePt;
        public string SubtitleEn;
        public string GuardiansPt;
        public string GuardiansEn;
        public float OffsetSchematicX;
        public float OffsetSchematicY;
        public bool IsEpilogue;
        public bool RequiresChapter10OrEpilogue;
    }

    /// <summary>
    /// Regras puras do Atlas Estelar AAA (Voo Espacial 3D):
    /// - catálogo de seções (PLANETAS DA HISTÓRIA em ordem de capítulo, EXPLORAÇÃO, SECRETOS);
    /// - Vael-Mora (planet_oceania) exibido como CAP. II (o nome real do nó continua "Oceania Prime");
    /// - layout esquemático legível: Sol no centro, anel da história, 2 anéis de exploração intercalados,
    ///   anel dos secretos e as 4 anomalias (buracos negros) nas diagonais da borda — nada se sobrepõe;
    /// - projeção contínua posição real -> esquema (IDW) para a Nave-Mãe, rota e corsários.
    /// </summary>
    public static class StarMapAtlasRules
    {
        public const string VaelMoraBodyId = "planet_oceania";

        public const float HubRing = 0.55f;
        public const float StoryRing = 1.15f;
        public const float ExplorationInnerRing = 1.85f;
        public const float ExplorationOuterRing = 2.50f;
        public const float SecretRing = 3.12f;
        public const float AnomalyRing = 3.62f;
        public const float LayoutExtent = 3.85f;

        /// <summary>Planetas secretos: existem no cosmos, mas o Atlas só revela nome/posição depois de descobertos.</summary>
        public static readonly string[] SecretPlanetIds =
        {
            "cosmos_planet_14", // Orbe de Obsidiana
            "cosmos_planet_17", // Nébula Draconis
            "cosmos_planet_19", // Forja de Éter
            "cosmos_planet_25"  // Trono das Estrelas
        };

        /// <summary>Waypoints orbitais de campanha (Cap. IX e Epílogo) ancorados sem alterar os 11 planetas do setor.</summary>
        public static readonly OrbitalCampaignWaypoint[] OrbitalCampaignWaypoints =
        {
            new OrbitalCampaignWaypoint
            {
                WaypointId = "planet_mar_nevoa",
                AnchorBodyId = "planet_eclipse",
                RequiredActId = CosmicStoryCampaignCatalog.Act9Id,
                ChapterOrder = 9,
                ChapterLabelPt = "CAP. IX",
                ChapterLabelEn = "CH. IX",
                DisplayNamePt = "Mar de Névoa Ômega",
                DisplayNameEn = "Omega Mist Sea",
                SubtitlePt = "Rota dos 3 Cargueiros · Darian Locke",
                SubtitleEn = "Three-Freighter Lane · Darian Locke",
                GuardiansPt = "Tempestade Iônica · Encouraçado Imperial",
                GuardiansEn = "Ionic Storm · Imperial Dreadnought",
                OffsetSchematicX = 0.24f,
                OffsetSchematicY = 0.16f,
                IsEpilogue = false
            },
            new OrbitalCampaignWaypoint
            {
                WaypointId = "planet_porto_livre",
                AnchorBodyId = "planet_anu_core",
                RequiredActId = CosmicStoryCampaignCatalog.Act10Id,
                ChapterOrder = 11,
                ChapterLabelPt = "EPÍLOGO",
                ChapterLabelEn = "EPILOGUE",
                DisplayNamePt = "Porto Livre de ANU",
                DisplayNameEn = "Free Port of ANU",
                SubtitlePt = "Memorial de Pedra · Pós-Jogo",
                SubtitleEn = "Stone Memorial · Post-Game",
                GuardiansPt = "Porto Aberto · 22 Divindades",
                GuardiansEn = "Open Harbor · 22 Divinities",
                OffsetSchematicX = 0.26f,
                OffsetSchematicY = -0.14f,
                IsEpilogue = true,
                RequiresChapter10OrEpilogue = true
            }
        };

        private struct StoryDef
        {
            public int Order;
            public string LabelPt, LabelEn, Display, SubPt, SubEn, GuardPt, GuardEn;
        }

        private static readonly Dictionary<string, StoryDef> Story = new Dictionary<string, StoryDef>(StringComparer.OrdinalIgnoreCase)
        {
            ["planet_terra_verde"] = new StoryDef { Order = 0, LabelPt = "INÍCIO", LabelEn = "START", SubPt = "Planeta natal", SubEn = "Home world" },
            ["planet_khardun"] = new StoryDef { Order = 1, LabelPt = "CAP. I", LabelEn = "CH. I" },
            [VaelMoraBodyId] = new StoryDef
            {
                Order = 2, LabelPt = "CAP. II", LabelEn = "CH. II", Display = "Vael-Mora", SubPt = "Oceania Prime", SubEn = "Oceania Prime",
                GuardPt = "Árvore Ancestral · Serpente · Glob", GuardEn = "Ancestral Tree · Serpent · Glob"
            },
            ["planet_ferrum"] = new StoryDef
            {
                Order = 3, LabelPt = "CAP. III", LabelEn = "CH. III", Display = "Ferrum-IX",
                SubPt = "Fornalha Industrial · Dante Ferros", SubEn = "Industrial Furnace · Dante Ferros",
                GuardPt = "Andarilho de Cerco · General Kargos", GuardEn = "Siege Walker · General Kargos"
            },
            ["planet_cristal"] = new StoryDef
            {
                Order = 4, LabelPt = "CAP. IV", LabelEn = "CH. IV", Display = "Nó-Zero",
                SubPt = "Aetherion · Rhea Voss", SubEn = "Aetherion · Rhea Voss",
                GuardPt = "Paladino Abissal · Sentinela do Ontem", GuardEn = "Abyssal Paladin · Sentinel of Yesterday"
            },
            ["planet_duna"] = new StoryDef
            {
                Order = 5, LabelPt = "CAP. V", LabelEn = "CH. V", Display = "Miragem de Vidro",
                SubPt = "Kharak Duna · Lucien Vey", SubEn = "Kharak Duna · Lucien Vey",
                GuardPt = "Esfinge de Vidro · Parasita Psíquico", GuardEn = "Glass Sphinx · Psychic Parasite"
            },
            ["planet_vyr"] = new StoryDef
            {
                Order = 6, LabelPt = "CAP. VI", LabelEn = "CH. VI", Display = "Selva de Vyr",
                SubPt = "Copa-Mãe · Nyra Astria", SubEn = "Mother-Canopy · Nyra Astria",
                GuardPt = "Soberana Bioluminescente · Alquimista Corrompido", GuardEn = "Bioluminescent Sovereign · Corrupted Alchemist"
            },
            ["planet_fenda"] = new StoryDef
            {
                Order = 7, LabelPt = "CAP. VII", LabelEn = "CH. VII", Display = "Fenda dos Destroços",
                SubPt = "Cemitério Dimensional · Kieran Ashvale", SubEn = "Dimensional Graveyard · Kieran Ashvale",
                GuardPt = "Caçadores de Fenda · Cruzador Sombrio de Malakor", GuardEn = "Rift Hunters · Malakor's Dark Cruiser"
            },
            ["planet_eclipse"] = new StoryDef
            {
                Order = 8, LabelPt = "CAP. VIII", LabelEn = "CH. VIII", Display = "Santuário do Eclipse",
                SubPt = "Faixa do Crepúsculo · Selene & Noxian Vaelor", SubEn = "Twilight Band · Selene & Noxian Vaelor",
                GuardPt = "Ala Solar & Abissal · Leviatã do Eclipse", GuardEn = "Solar & Abyssal Wings · Eclipse Leviathan"
            },
            ["planet_anu_core"] = new StoryDef
            {
                Order = 10, LabelPt = "CAP. X", LabelEn = "CH. X", Display = "Coração de ANU",
                SubPt = "Trono da Convergência · Os 10 Heróis", SubEn = "Throne of Convergence · The 10 Heroes",
                GuardPt = "Cidadela de Estase · Arquiteto Malakor", GuardEn = "Stasis Citadel · Architect Malakor"
            }
        };

        public static IReadOnlyList<OrbitalCampaignWaypoint> GetCampaignWaypoints() => OrbitalCampaignWaypoints;

        public static bool IsCampaignWaypoint(string bodyId)
        {
            return TryGetCampaignWaypoint(bodyId, out _);
        }

        public static bool TryGetCampaignWaypoint(string bodyId, out OrbitalCampaignWaypoint waypoint)
        {
            if (!string.IsNullOrEmpty(bodyId))
            {
                for (int i = 0; i < OrbitalCampaignWaypoints.Length; i++)
                {
                    if (string.Equals(OrbitalCampaignWaypoints[i].WaypointId, bodyId, StringComparison.OrdinalIgnoreCase))
                    {
                        waypoint = OrbitalCampaignWaypoints[i];
                        return true;
                    }
                }
            }
            waypoint = default;
            return false;
        }

        public static bool IsCampaignWaypointUnlocked(string waypointId, CosmicStoryCampaignProgressState storyProgress)
        {
            if (!TryGetCampaignWaypoint(waypointId, out var wp)) return false;
            if (string.IsNullOrEmpty(wp.RequiredActId)) return true;
            return storyProgress != null && storyProgress.IsActCompleted(wp.RequiredActId);
        }

        /// <summary>
        /// Verifica desbloqueio de waypoint alinhado com <see cref="PlanetDiscover.Core.Story.PlayerJourneyProgressState.IsStoryPlanetUnlockedByCosmicAct"/>:
        /// para o Epílogo (<c>planet_porto_livre</c>), exige <c>Chapter10Completed || EpilogueCompleted</c>.
        /// </summary>
        public static bool IsCampaignWaypointUnlocked(
            string waypointId,
            CosmicStoryCampaignProgressState storyProgress,
            PlanetDiscover.Core.Story.PlayerJourneyProgressState journey)
        {
            if (!TryGetCampaignWaypoint(waypointId, out var wp)) return false;
            if (wp.RequiresChapter10OrEpilogue)
                return journey != null && (journey.Chapter10Completed || journey.EpilogueCompleted);
            if (string.IsNullOrEmpty(wp.RequiredActId)) return true;
            return storyProgress != null && storyProgress.IsActCompleted(wp.RequiredActId);
        }

        public static StarMapPoint GetCampaignWaypointSchematicPosition(OrbitalCampaignWaypoint waypoint, StarMapPoint anchorSchematicPos)
        {
            float x = anchorSchematicPos.X + waypoint.OffsetSchematicX;
            float y = anchorSchematicPos.Y + waypoint.OffsetSchematicY;
            float r = (float)Math.Sqrt(x * x + y * y);
            float max = LayoutExtent * 0.96f;
            if (r > max) { x *= max / r; y *= max / r; }
            return new StarMapPoint(x, y);
        }

        public static bool IsSecretPlanet(string bodyId)
        {
            if (string.IsNullOrEmpty(bodyId)) return false;
            if (string.Equals(bodyId, SecretPlanetBiomeRegistry.SecretPlanetId, StringComparison.OrdinalIgnoreCase))
                return true;
            for (int i = 0; i < SecretPlanetIds.Length; i++)
                if (string.Equals(SecretPlanetIds[i], bodyId, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        public static bool IsConfederatedCapitalPlanet(string bodyId)
        {
            return !string.IsNullOrEmpty(bodyId)
                && string.Equals(bodyId, PlanetDiscover.Core.World.AureaNexoWorldData.HubBodyId, StringComparison.OrdinalIgnoreCase);
        }

        public static bool IsStoryPlanet(string bodyId) => !string.IsNullOrEmpty(bodyId) && Story.ContainsKey(bodyId);

        public static StarMapSection SectionOf(string bodyId)
        {
            if (IsStoryPlanet(bodyId)) return StarMapSection.Story;
            return IsSecretPlanet(bodyId) ? StarMapSection.Secret : StarMapSection.Exploration;
        }

        /// <summary>Descreve um corpo do voo (id + nome bruto do nó) para lista/mapa.</summary>
        public static StarMapPlanetEntry Describe(string bodyId, string rawName, bool english)
        {
            if (IsConfederatedCapitalPlanet(bodyId))
            {
                return new StarMapPlanetEntry
                {
                    BodyId = bodyId ?? PlanetDiscover.Core.World.AureaNexoWorldData.HubBodyId,
                    DisplayName = english
                        ? PlanetDiscover.Core.World.AureaNexoWorldData.ConfederatedPlanetNameEn
                        : PlanetDiscover.Core.World.AureaNexoWorldData.ConfederatedPlanetNamePt,
                    Subtitle = english
                        ? PlanetDiscover.Core.World.AureaNexoWorldData.ConfederatedPlanetSubtitleEn
                        : PlanetDiscover.Core.World.AureaNexoWorldData.ConfederatedPlanetSubtitlePt,
                    ChapterLabel = "CAPITAL",
                    ChapterOrder = -1,
                    Section = StarMapSection.Exploration,
                    GuardiansPt = "Frota Confederada de Áurea-Nexo (Porto Seguro)",
                    GuardiansEn = "Aurea-Nexo Confederated Fleet (Safe Harbor)"
                };
            }

            if (!string.IsNullOrEmpty(bodyId)
                && string.Equals(bodyId, SecretPlanetBiomeRegistry.SecretPlanetId, StringComparison.OrdinalIgnoreCase))
            {
                return new StarMapPlanetEntry
                {
                    BodyId = SecretPlanetBiomeRegistry.SecretPlanetId,
                    DisplayName = english ? "Aether Sanctuary" : "Santuário do Éter",
                    Subtitle = english ? "Secret Planet · Aether Archon" : "Planeta Secreto · Arconte do Éter",
                    ChapterLabel = english ? "SECRET" : "SECRETO",
                    ChapterOrder = 999,
                    Section = StarMapSection.Secret,
                    GuardiansPt = "Guardião do Éter · Altar do Arconte",
                    GuardiansEn = "Aether Guardian · Archon Altar"
                };
            }

            if (TryGetCampaignWaypoint(bodyId, out var wp))
            {
                return new StarMapPlanetEntry
                {
                    BodyId = wp.WaypointId,
                    DisplayName = english ? wp.DisplayNameEn : wp.DisplayNamePt,
                    Subtitle = english ? wp.SubtitleEn : wp.SubtitlePt,
                    ChapterLabel = english ? wp.ChapterLabelEn : wp.ChapterLabelPt,
                    ChapterOrder = wp.ChapterOrder,
                    Section = StarMapSection.Story,
                    GuardiansPt = wp.GuardiansPt,
                    GuardiansEn = wp.GuardiansEn
                };
            }

            string baseName = UniverseStarMapRules.SplitChapterLabel(rawName ?? "", out string rawChapter);
            int endgameIdx = baseName.IndexOf("(Endgame)", StringComparison.OrdinalIgnoreCase);
            if (endgameIdx > 0) baseName = baseName.Substring(0, endgameIdx).Trim();
            var e = new StarMapPlanetEntry
            {
                BodyId = bodyId ?? "",
                DisplayName = string.IsNullOrEmpty(baseName) ? (bodyId ?? "?") : baseName,
                Subtitle = "",
                ChapterLabel = "",
                ChapterOrder = 1000,
                Section = SectionOf(bodyId),
                GuardiansPt = "",
                GuardiansEn = ""
            };
            if (!string.IsNullOrEmpty(bodyId) && Story.TryGetValue(bodyId, out var def))
            {
                e.ChapterOrder = def.Order;
                e.ChapterLabel = english ? def.LabelEn : def.LabelPt;
                if (!string.IsNullOrEmpty(def.Display)) e.DisplayName = def.Display;
                e.Subtitle = (english ? def.SubEn : def.SubPt) ?? "";
                e.GuardiansPt = def.GuardPt ?? "";
                e.GuardiansEn = def.GuardEn ?? "";
            }
            else if (!string.IsNullOrEmpty(rawChapter))
            {
                e.ChapterLabel = rawChapter;
            }
            return e;
        }

        public static string SectionTitle(StarMapSection s, bool english)
        {
            switch (s)
            {
                case StarMapSection.Story: return english ? "STORY PLANETS" : "PLANETAS DA HISTÓRIA";
                case StarMapSection.Secret: return english ? "SECRET PLANETS" : "PLANETAS SECRETOS";
                default: return english ? "EXPLORATION PLANETS" : "PLANETAS DE EXPLORAÇÃO";
            }
        }

        public static string SecretPlaceholderName(bool english) => english ? "??? — Secret Planet" : "??? — Planeta Secreto";

        public static string SecretHint(bool english) =>
            english ? "Faint signal beyond the known orbits. Explore to reveal it." : "Sinal fraco além das órbitas conhecidas. Explore para revelar.";

        /// <summary>Ordem da lista: seção, capítulo (história) e depois nome.</summary>
        public static int CompareForList(StarMapPlanetEntry a, StarMapPlanetEntry b)
        {
            int c = ((int)a.Section).CompareTo((int)b.Section);
            if (c != 0) return c;
            c = a.ChapterOrder.CompareTo(b.ChapterOrder);
            if (c != 0) return c;
            return string.Compare(a.DisplayName, b.DisplayName, StringComparison.CurrentCultureIgnoreCase);
        }

        /// <summary>Busca sem acento/caixa: "vael" acha "Vael-Mora", "khar dun" acha "Khar-Dûn".</summary>
        public static bool MatchesSearch(string query, string displayName, string subtitle, string chapter)
        {
            string q = Fold(query);
            if (q.Length == 0) return true;
            return Fold(displayName).Contains(q) || Fold(subtitle).Contains(q) || Fold(chapter).Contains(q);
        }

        public static string Fold(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            var sb = new System.Text.StringBuilder(s.Length);
            string d = s.Normalize(System.Text.NormalizationForm.FormD);
            for (int i = 0; i < d.Length; i++)
            {
                char ch = d[i];
                if (System.Globalization.CharUnicodeInfo.GetUnicodeCategory(ch) == System.Globalization.UnicodeCategory.NonSpacingMark) continue;
                if (char.IsLetterOrDigit(ch)) sb.Append(char.ToLowerInvariant(ch));
                else if (sb.Length > 0 && sb[sb.Length - 1] != ' ') sb.Append(' ');
            }
            return sb.ToString().Trim();
        }

        public static string ThreatText(int dangerLevel, int enemies, bool english)
        {
            int lvl = dangerLevel;
            if (lvl <= 0) lvl = enemies >= 6 ? 4 : enemies >= 4 ? 3 : enemies >= 1 ? 2 : 1;
            string[] pt = { "Baixa", "Média", "Alta", "Extrema" };
            string[] en = { "Low", "Medium", "High", "Extreme" };
            int i = Math.Max(1, Math.Min(4, lvl)) - 1;
            return english ? en[i] : pt[i];
        }

        /// <summary>
        /// Layout esquemático (unidades do Atlas, Y = +Z para cima). Retorna posições na mesma ordem das entradas.
        /// História: anel interno em ordem de capítulo (sentido horário a partir do topo).
        /// Exploração: metade mais próxima do Sol no anel interno, a outra no externo, ordenadas pelo ângulo real e intercaladas.
        /// Secretos: anel externo tracejado.
        /// </summary>
        public static StarMapPoint[] ComputeSchematicLayout(IReadOnlyList<StarMapLayoutInput> bodies)
        {
            int n = bodies != null ? bodies.Count : 0;
            var result = new StarMapPoint[n];
            if (n == 0) return result;

            var story = new List<int>();
            var explore = new List<int>();
            var secret = new List<int>();
            for (int i = 0; i < n; i++)
            {
                switch (bodies[i].Section)
                {
                    case StarMapSection.Story: story.Add(i); break;
                    case StarMapSection.Secret: secret.Add(i); break;
                    default: explore.Add(i); break;
                }
            }

            story.Sort((a, b) =>
            {
                int c = bodies[a].ChapterOrder.CompareTo(bodies[b].ChapterOrder);
                return c != 0 ? c : string.CompareOrdinal(bodies[a].BodyId, bodies[b].BodyId);
            });
            PlaceOnRing(story, StoryRing, Math.PI * 0.5, result);

            explore.Sort((a, b) =>
            {
                int c = bodies[a].RealOrbitRadius.CompareTo(bodies[b].RealOrbitRadius);
                return c != 0 ? c : string.CompareOrdinal(bodies[a].BodyId, bodies[b].BodyId);
            });
            int half = (explore.Count + 1) / 2;
            var inner = explore.GetRange(0, half);
            var outer = explore.GetRange(half, explore.Count - half);
            Comparison<int> byAngle = (a, b) => RealAngle(bodies[a]).CompareTo(RealAngle(bodies[b]));
            inner.Sort(byAngle);
            outer.Sort(byAngle);
            double innerStart = BestStartAngle(inner, bodies);
            PlaceOnRingCcw(inner, ExplorationInnerRing, innerStart, result);
            // anel externo intercalado meio passo em relação ao interno (nunca alinha planetas no mesmo raio)
            double outerStart = outer.Count > 0 ? BestStartAngle(outer, bodies) : 0.0;
            if (inner.Count > 0 && outer.Count > 0)
            {
                double stepIn = Math.PI * 2.0 / inner.Count;
                double stepOut = Math.PI * 2.0 / outer.Count;
                double rel = outerStart - innerStart - stepIn * 0.5;
                outerStart = innerStart + stepIn * 0.5 + Math.Round(rel / stepOut) * stepOut;
            }
            PlaceOnRingCcw(outer, ExplorationOuterRing, outerStart, result);

            secret.Sort(byAngle);
            double secretStart = BestStartAngle(secret, bodies);
            PlaceOnRingCcw(secret, SecretRing, secretStart, result);
            return result;
        }

        private static double RealAngle(StarMapLayoutInput b)
        {
            double a = Math.Atan2(b.RealZ, b.RealX);
            return a < 0 ? a + Math.PI * 2.0 : a;
        }

        /// <summary>Ângulo inicial que melhor preserva os ângulos reais (média circular de real_k - k*passo).</summary>
        private static double BestStartAngle(List<int> idx, IReadOnlyList<StarMapLayoutInput> bodies)
        {
            int n = idx.Count;
            if (n == 0) return 0.0;
            double step = Math.PI * 2.0 / n, sx = 0, sy = 0;
            for (int k = 0; k < n; k++)
            {
                double a = RealAngle(bodies[idx[k]]) - k * step;
                sx += Math.Cos(a);
                sy += Math.Sin(a);
            }
            return (Math.Abs(sx) < 1e-9 && Math.Abs(sy) < 1e-9) ? 0.0 : Math.Atan2(sy, sx);
        }

        private static void PlaceOnRingCcw(List<int> idx, float radius, double startAngle, StarMapPoint[] result)
        {
            int n = idx.Count;
            for (int k = 0; k < n; k++)
            {
                double a = startAngle + k * (Math.PI * 2.0 / n);
                result[idx[k]] = new StarMapPoint((float)(radius * Math.Cos(a)), (float)(radius * Math.Sin(a)));
            }
        }

        private static void PlaceOnRing(List<int> idx, float radius, double startAngle, StarMapPoint[] result)
        {
            int n = idx.Count;
            for (int k = 0; k < n; k++)
            {
                double a = startAngle - k * (Math.PI * 2.0 / n);
                result[idx[k]] = new StarMapPoint((float)(radius * Math.Cos(a)), (float)(radius * Math.Sin(a)));
            }
        }

        /// <summary>Hub orbital (Áurea-Nexo) no anel interno, no ângulo real.</summary>
        public static StarMapPoint SchematicHub(float realX, float realZ)
        {
            double a = Math.Atan2(realZ, realX);
            return new StarMapPoint((float)(HubRing * Math.Cos(a)), (float)(HubRing * Math.Sin(a)));
        }

        /// <summary>Anomalias (buracos negros) nas 4 diagonais da borda, na diagonal mais próxima do ângulo real (sem colisão).</summary>
        public static StarMapPoint[] SchematicAnomalies(IReadOnlyList<CosmicVec3> realPositions)
        {
            int n = realPositions != null ? realPositions.Count : 0;
            var res = new StarMapPoint[n];
            if (n == 0) return res;
            int slots = Math.Max(4, n);
            var used = new bool[slots];
            for (int i = 0; i < n; i++)
            {
                double a = Math.Atan2(realPositions[i].Z, realPositions[i].X);
                if (a < 0) a += Math.PI * 2.0;
                int best = -1;
                double bestD = double.MaxValue;
                for (int s = 0; s < slots; s++)
                {
                    if (used[s]) continue;
                    double sa = Math.PI * 0.25 + s * (Math.PI * 2.0 / slots);
                    double d = Math.Abs(Math.IEEERemainder(a - sa, Math.PI * 2.0));
                    if (d < bestD) { bestD = d; best = s; }
                }
                if (best < 0) best = i % slots;
                used[best] = true;
                double ang = Math.PI * 0.25 + best * (Math.PI * 2.0 / slots);
                res[i] = new StarMapPoint((float)(AnomalyRing * Math.Cos(ang)), (float)(AnomalyRing * Math.Sin(ang)));
            }
            return res;
        }

        /// <summary>
        /// Projeta uma posição real XZ no esquema por interpolação ponderada (IDW, p=3) das âncoras (Sol + planetas + hub):
        /// perto de um planeta a nave fica colada no planeta do esquema (+ deslocamento local), no meio do caminho interpola suave.
        /// </summary>
        public static StarMapPoint RealToSchematic(float x, float z, IReadOnlyList<StarMapPoint> anchorsReal, IReadOnlyList<StarMapPoint> anchorsSchematic,
            float metersPerUnit)
        {
            int n = Math.Min(anchorsReal?.Count ?? 0, anchorsSchematic?.Count ?? 0);
            if (n == 0) return new StarMapPoint(0f, 0f);
            float mpu = Math.Max(1f, metersPerUnit);
            double sw = 0, sx = 0, sy = 0;
            for (int i = 0; i < n; i++)
            {
                double dx = x - anchorsReal[i].X;
                double dz = z - anchorsReal[i].Y;
                double d = Math.Sqrt(dx * dx + dz * dz);
                if (d < 1e-3)
                    return anchorsSchematic[i];
                double w = 1.0 / (d * d * d);
                sw += w;
                sx += w * (anchorsSchematic[i].X + dx / mpu);
                sy += w * (anchorsSchematic[i].Y + dz / mpu);
            }
            float rx = (float)(sx / sw), ry = (float)(sy / sw);
            float r = (float)Math.Sqrt(rx * rx + ry * ry);
            float max = LayoutExtent * 0.98f;
            if (r > max) { rx *= max / r; ry *= max / r; }
            return new StarMapPoint(rx, ry);
        }

        /// <summary>Raio (m) ao redor de um planeta secreto que o revela no Atlas ao passar perto.</summary>
        public static bool ShouldRevealSecret(float distanceToCenter, float surfaceRadius)
        {
            return distanceToCenter <= Math.Max(0f, surfaceRadius) + 1400f;
        }

        /// <summary>Retângulos de rótulo (x0,y0,x1,y1) se sobrepõem?</summary>
        public static bool RectsOverlap(float ax0, float ay0, float ax1, float ay1, float bx0, float by0, float bx1, float by1)
        {
            return !(ax1 < bx0 || bx1 < ax0 || ay1 < by0 || by1 < ay0);
        }
    }
}
