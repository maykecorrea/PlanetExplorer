using System;
using System.Collections.Generic;
using PlanetDiscover.Core.World;
using UnityEngine;

namespace PlanetDiscover.Presentation.ShipAlive
{
    /// <summary>Posto de um tripulante na Nave-Mãe (pura; usado pelo diretor e pelos testes).</summary>
    public sealed class CrewStation
    {
        public string MemberId;          // PartyRosterCatalog.MemberId (ou "koor_*" para a família anã)
        public string ProfileId;         // CharacterActionProfileCatalog (= ArcanaClassId)
        public string DisplayName;
        public string ModelResourcePath;
        public MotherShipDeckLevel Deck;
        public Vector2 DesiredXZ;        // posição desejada (mundo)
        public Vector2 LookAtXZ;         // para onde olha (mundo)
        public string IdleClip;          // tabela de idles — trocar quando o branch anim/idles-unicos entrar
        public string StationName;
        public string Rationale;         // por que este lugar combina com a filosofia/lore do personagem
        public string TalkLine;          // fala curta no [F]
        public bool IsDwarfFamily;
    }

    /// <summary>
    /// Onde cada personagem fica "estacionado" na Nave-Mãe, de acordo com a classe/lore
    /// (guerreiro na forja/arsenal, místico/psíquico no reator de cristais, estrategista no mapa holográfico,
    /// engenheiro nas turbinas, curandeira na cozinha/alojamentos...). Posições conferidas contra a máscara caminhável
    /// em runtime (CrewStationResolver) e afastadas de portas/interações.
    /// </summary>
    public static class MotherShipCrewStationCatalog
    {
        // Tabela oficial de idle parado por gênero (Masculino -> Idle_Parado_Masculino | Feminino -> Idle_Parado_Feminino).
        public static readonly Dictionary<string, string> IdleClipByMember = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "party_valerius",   CharacterIdlePersonalityCatalog.IdleParadoMasculino },
            { "party_angelica",   CharacterIdlePersonalityCatalog.IdleParadoFeminino },
            { "party_kieran",     CharacterIdlePersonalityCatalog.IdleParadoMasculino },
            { "party_rhea",       CharacterIdlePersonalityCatalog.IdleParadoFeminino },
            { "party_cibermonge", CharacterIdlePersonalityCatalog.IdleParadoMasculino },
            { "party_dante",      CharacterIdlePersonalityCatalog.IdleParadoMasculino },
            { "party_lucien",     CharacterIdlePersonalityCatalog.IdleParadoMasculino },
            { "party_nyra",       CharacterIdlePersonalityCatalog.IdleParadoFeminino },
            { "party_selene",     CharacterIdlePersonalityCatalog.IdleParadoFeminino },
            { "party_noxian",     CharacterIdlePersonalityCatalog.IdleParadoMasculino },
            { "party_darian",     CharacterIdlePersonalityCatalog.IdleParadoMasculino },
            { "koor_scavenger",   CharacterIdlePersonalityCatalog.IdleParadoFeminino },
        };

        public static string IdleFor(string memberId)
        {
            if (memberId != null && IdleClipByMember.TryGetValue(memberId, out var c))
                return c;
            return CharacterIdlePersonalityCatalog.GetGenderIdleClipForId(memberId);
        }

        private static CrewStation S(string id, string profile, string name, string model, MotherShipDeckLevel deck,
            float x, float z, float lx, float lz, string station, string why, string line, bool dwarf = false)
        {
            return new CrewStation
            {
                MemberId = id, ProfileId = profile, DisplayName = name, ModelResourcePath = model, Deck = deck,
                DesiredXZ = new Vector2(x, z), LookAtXZ = new Vector2(lx, lz), IdleClip = IdleFor(id),
                StationName = station, Rationale = why, TalkLine = line, IsDwarfFamily = dwarf
            };
        }

        public static List<CrewStation> All()
        {
            const MotherShipDeckLevel D1 = MotherShipDeckLevel.Level1_Cockpit;
            const MotherShipDeckLevel D2 = MotherShipDeckLevel.Level2_EngineRoom;
            const MotherShipDeckLevel D3 = MotherShipDeckLevel.Level3_CrewQuarters;
            return new List<CrewStation>
            {
                // ---------- Deck 2 — Oficina / Reator de cristais ----------
                S("party_valerius", "grao_arquiteto_lamina", "Valerius Korr", "Models/Characters/Legendaries/Legendary_02_ValeriusKorr", D2,
                    -2.95f, 5.75f, -4.58f, 6.15f, "Forja do Anão (arsenal)",
                    "Grão-Arquiteto da Lâmina: o cavaleiro cuida do fio da espada junto à bigorna.",
                    "A lâmina só é leal a quem a mantém afiada. Korr cuida da forja; eu cuido de quem a empunha."),
                S("party_dante", "engenheiro_balistico", "Dante Ferros", "Models/Characters/Legendaries/Legendary_03_DanteFerros", D2,
                    3.05f, 5.25f, 3.05f, 3.6f, "Turbina de bombordo",
                    "Engenheiro Balístico: calibra as turbinas e os canhões da nave.",
                    "Essa turbina ronca dois hertz fora do tom. Me dá dez minutos e ela canta."),
                S("party_lucien", "inquisidor_psionico", "Lucien Vey", "Models/Characters/Legendaries/Legendary_04_LucienVey", D2,
                    -1.15f, 3.95f, 0.22f, 1.37f, "Reator de cristais",
                    "Inquisidor Psiônico: sintoniza a mente no zumbido dos cristais.",
                    "Os cristais sussurram rotas que nenhum mapa mostra. Fique em silêncio... dá pra ouvir."),
                S("party_cibermonge", "cibermonge", "Cibermonge", "Models/Characters/Classes/Class_08_Cibermonge", D2,
                    2.15f, 2.20f, 0.22f, 1.37f, "Reator de cristais",
                    "Cibermonge: medita no ritmo do pulso do reator.",
                    "Respire no tempo do reator. Inspira com a luz subindo, solta quando ela desce."),

                // ---------- Deck 1 — Ponte de Comando / Mapa holográfico ----------
                S("party_darian", "corsario_estelar", "Darian Locke", "Models/Characters/Legendaries/Legendary_09_DarianLocke", D1,
                    -35.40f, -0.40f, -32.82f, 1.08f, "Mesa do mapa holográfico",
                    "Corsário Estelar: o estrategista traça rotas sobre o holomapa.",
                    "Três rotas de saque, duas de fuga e uma que ninguém foi louco de tentar. Adivinha qual eu prefiro?"),
                S("party_selene", "gemea_celeste", "Selene Vaelor", "Models/Characters/Legendaries/Legendary_08A_SeleneVaelor", D1,
                    -35.45f, 3.20f, -32.82f, 1.08f, "Mesa do mapa holográfico",
                    "Gêmea Celeste: lê as estrelas no holograma.",
                    "Cada luz desse mapa já foi um nome rezado por alguém. Não esqueça disso quando conquistar."),
                S("party_rhea", "quebradora_sistemas", "Rhea Voss", "Models/Characters/Legendaries/Legendary_06_RheaVoss", D1,
                    -36.55f, -1.05f, -39.0f, -1.6f, "Console de sistemas",
                    "Quebradora de Sistemas: vive dentro dos consoles da nave.",
                    "Reescrevi o firewall da nave três vezes hoje. Ela gosta de mim agora."),
                S("party_nyra", "hibrida_draconica", "Nyra Astria", "Models/Characters/Legendaries/Legendary_05_NyraAstria", D1,
                    -27.65f, 2.35f, -24.0f, 2.0f, "Janela de estibordo",
                    "Híbrida Dracônica: observa o vazio como se fosse céu aberto.",
                    "Meu sangue de dragão quer voar lá fora. O vidro é a única coisa que me segura."),

                // ---------- Deck 3 — Cozinha & Alojamentos / corredor das cabines ----------
                S("party_angelica", "paladina_solar", "Angelica Solis", "Models/Characters/Legendaries/Legendary_01_AngelicaSolis", D3,
                    33.15f, 1.75f, 34.0f, 3.5f, "Cozinha da tripulação",
                    "Paladina Solar (curandeira): cuida da tripulação na cozinha e nos alojamentos.",
                    "Comeu? Dormiu? Então ainda não está pronto para outra batalha. Senta."),
                S("party_noxian", "gemeo_abissal", "Noxian Vaelor", "Models/Characters/Legendaries/Legendary_08B_NoxianVaelor", D3,
                    28.75f, -4.35f, 27.4f, -4.35f, "Corredor das cabines (sombra)",
                    "Gêmeo Abissal: prefere a penumbra do corredor das cabines.",
                    "A luz da cozinha é da minha irmã. A sombra deste corredor é minha."),
                S("party_kieran", "mercenario_dimensional", "Kieran Ashvale", "Models/Characters/Legendaries/Legendary_07_KieranAshvale", D3,
                    35.35f, -4.6f, 34.1f, -6.8f, "Sala de descanso",
                    "Mercenário Dimensional: descansa perto do sofá, sempre de olho na saída.",
                    "Pago, alimentado e com um sofá? Esse é o melhor contrato que já assinei."),
                S("koor_scavenger", null, "Catadora de Koor", "Models/KharDun/npc_koor_scavenger_b", D3,
                    36.85f, 3.85f, 35.2f, 6.2f, "Cozinha da tripulação",
                    "Família anã de Koor: cozinha para a tripulação.",
                    "Cogumelo de caverna com tempero de nebulosa. Receita da minha avó, versão espacial.", true),
            };
        }

        public const string ShopDwarfModelResourcePath = "Models/KharDun/npc_koor_dwarf_merchant";

        /// <summary>
        /// Quem aparece: só membros recrutados (party/legendários/Valerius) e nunca o personagem controlado; a família
        /// anã só quando o Anão está na nave. Nunca duplica o Anão do balcão/shopping nem nenhum modelo de personagem.
        /// </summary>
        public static List<CrewStation> SelectVisible(IEnumerable<CrewStation> all, Func<CrewStation, bool> isRecruited,
            string controlledProfileId, string controlledModelPath, bool dwarfPresent)
        {
            var list = new List<CrewStation>();
            var usedModels = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var usedMembers = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var s in all)
            {
                if (s == null) continue;
                // Nunca duplicar o Anão do Shopping (ele já fica atrás do balcão da oficina)
                if (!string.IsNullOrEmpty(s.ModelResourcePath) &&
                    string.Equals(s.ModelResourcePath, ShopDwarfModelResourcePath, StringComparison.OrdinalIgnoreCase))
                    continue;
                if (s.IsDwarfFamily)
                {
                    if (!dwarfPresent) continue;
                }
                else
                {
                    if (isRecruited == null || !isRecruited(s)) continue;
                    if (!string.IsNullOrEmpty(controlledProfileId) && string.Equals(controlledProfileId, s.ProfileId, StringComparison.OrdinalIgnoreCase)) continue;
                    if (!string.IsNullOrEmpty(controlledModelPath) && string.Equals(controlledModelPath, s.ModelResourcePath, StringComparison.OrdinalIgnoreCase)) continue;
                }
                if (!string.IsNullOrEmpty(s.MemberId) && !usedMembers.Add(s.MemberId)) continue;
                if (!string.IsNullOrEmpty(s.ModelResourcePath) && !usedModels.Add(s.ModelResourcePath)) continue;
                list.Add(s);
            }
            return list;
        }

        public static float YawToward(Vector2 from, Vector2 to)
        {
            Vector2 d = to - from;
            if (d.sqrMagnitude < 1e-6f) return 0f;
            return Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg;
        }
    }

    /// <summary>
    /// Ajusta o posto à máscara caminhável e às áreas livres: centro caminhável (com raio do agente), longe das
    /// interações/portas/spawns e dos outros tripulantes. Busca em espiral até 1.6 m se o desejado não servir.
    /// </summary>
    public static class CrewStationResolver
    {
        public const float AgentRadius = 0.30f;
        public const float MinClearanceFromInteractables = 1.15f;
        public const float MinClearanceBetweenCrew = 0.85f;
        /// <summary>Meia-aresta da caixa de bloqueio do tripulante (cápsula ~0.2 m; o herói mantém +raio do agente).</summary>
        public const float CrewBlockerHalfSize = 0.20f;
        public const float CheckpointBlockerHalfSize = 0.34f;

        /// <summary>
        /// Valida que bloquear os pontos (tripulantes + base do checkpoint) NÃO isola nenhuma área: faz flood-fill (passo 0.2 m, raio do
        /// agente real do herói) a partir das sementes (spawn/portas/elevador/interações) antes e depois dos bloqueios.
        /// Retorna quantas células antes alcançáveis ficaram presas (0 = caminhos e portas intactos) e quantas sementes perderam acesso.
        /// </summary>
        public static void ValidatePathsStayOpen(MotherShipDeckNavBounds nav, IList<Vector3> seedsWorld, IList<Vector3> blockersWorld, float blockerHalf,
            out int sealedCells, out int seedsLost, float cell = 0.2f, List<Vector3> sealedSamples = null)
        {
            sealedCells = 0; seedsLost = 0;
            if (nav == null || seedsWorld == null || seedsWorld.Count == 0) return;
            float r = MotherShipNavigationRules.DefaultAgentRadius;
            float x0 = nav.OffsetX + nav.MinLocalX, z0 = nav.MinLocalZ;
            int nx = Mathf.CeilToInt((nav.MaxLocalX - nav.MinLocalX) / cell) + 1, nz = Mathf.CeilToInt((nav.MaxLocalZ - nav.MinLocalZ) / cell) + 1;
            bool Free(int ix, int iz, bool withBlockers)
            {
                float wx = x0 + ix * cell, wz = z0 + iz * cell;
                if (!nav.IsWorldPointWalkable(wx, wz, out _, r)) return false;
                if (withBlockers && blockersWorld != null)
                    for (int i = 0; i < blockersWorld.Count; i++)
                        if (Mathf.Abs(wx - blockersWorld[i].x) <= blockerHalf + r && Mathf.Abs(wz - blockersWorld[i].z) <= blockerHalf + r) return false;
                return true;
            }
            bool[] Flood(bool withBlockers)
            {
                var seen = new bool[nx * nz];
                var q = new Queue<int>();
                foreach (var sd in seedsWorld)
                {
                    int sx = Mathf.RoundToInt((sd.x - x0) / cell), sz = Mathf.RoundToInt((sd.z - z0) / cell);
                    // semente = célula livre mais próxima (até 1.2 m)
                    int best = -1; float bd = 1e9f;
                    for (int dx = -6; dx <= 6; dx++) for (int dz = -6; dz <= 6; dz++)
                    {
                        int ix = sx + dx, iz = sz + dz;
                        if (ix < 0 || iz < 0 || ix >= nx || iz >= nz || !Free(ix, iz, withBlockers)) continue;
                        float d = dx * dx + dz * dz; if (d < bd) { bd = d; best = ix * nz + iz; }
                    }
                    if (best >= 0 && !seen[best]) { seen[best] = true; q.Enqueue(best); }
                }
                while (q.Count > 0)
                {
                    int cur = q.Dequeue(); int cx = cur / nz, cz = cur % nz;
                    for (int k = 0; k < 4; k++)
                    {
                        int ix = cx + (k == 0 ? 1 : k == 1 ? -1 : 0), iz = cz + (k == 2 ? 1 : k == 3 ? -1 : 0);
                        if (ix < 0 || iz < 0 || ix >= nx || iz >= nz) continue;
                        int id = ix * nz + iz; if (seen[id] || !Free(ix, iz, withBlockers)) continue;
                        seen[id] = true; q.Enqueue(id);
                    }
                }
                return seen;
            }
            var before = Flood(false); var after = Flood(true);
            for (int ix = 0; ix < nx; ix++) for (int iz = 0; iz < nz; iz++)
                if (before[ix * nz + iz] && !after[ix * nz + iz] && Free(ix, iz, true)) { sealedCells++; if (sealedSamples != null && sealedSamples.Count < 8) sealedSamples.Add(new Vector3(x0 + ix * cell, 0f, z0 + iz * cell)); }
            foreach (var sd in seedsWorld)
            {
                bool insideBlockedZone = false;
                if (blockersWorld != null)
                    for (int i = 0; i < blockersWorld.Count; i++)
                        if (Mathf.Abs(sd.x - blockersWorld[i].x) <= blockerHalf + r + 0.5f && Mathf.Abs(sd.z - blockersWorld[i].z) <= blockerHalf + r + 0.5f) insideBlockedZone = true;
                if (insideBlockedZone) continue; // a própria interação (ex.: checkpoint) é alcançada por fora da base
                int sx = Mathf.RoundToInt((sd.x - x0) / cell), sz = Mathf.RoundToInt((sd.z - z0) / cell);
                bool bAny = false, aAny = false;
                for (int dx = -2; dx <= 2; dx++) for (int dz = -2; dz <= 2; dz++)
                {
                    int ix = sx + dx, iz = sz + dz; if (ix < 0 || iz < 0 || ix >= nx || iz >= nz) continue;
                    bAny |= before[ix * nz + iz]; aAny |= after[ix * nz + iz];
                }
                if (bAny && !aAny) seedsLost++;
            }
        }

        public static bool IsSpotValid(MotherShipDeckNavBounds nav, Vector2 xz, IList<Vector2> keepClear, IList<Vector2> others)
        {
            if (nav == null || !nav.IsWorldPointWalkable(xz.x, xz.y, out _, AgentRadius)) return false;
            if (nav.Deck == MotherShipDeckLevel.Level1_Cockpit)
            {
                var table = new Vector2(StarMapHologramFx.TableCenter.x, StarMapHologramFx.TableCenter.z);
                if ((xz - table).magnitude < StarMapHologramFx.CrewExclusionRadius) return false;
            }
            if (keepClear != null)
                for (int i = 0; i < keepClear.Count; i++)
                    if ((keepClear[i] - xz).sqrMagnitude < MinClearanceFromInteractables * MinClearanceFromInteractables) return false;
            if (others != null)
                for (int i = 0; i < others.Count; i++)
                    if ((others[i] - xz).sqrMagnitude < MinClearanceBetweenCrew * MinClearanceBetweenCrew) return false;
            return true;
        }

        public static bool TryResolve(MotherShipDeckNavBounds nav, Vector2 desired, IList<Vector2> keepClear, IList<Vector2> others, out Vector2 resolved)
        {
            resolved = desired;
            if (IsSpotValid(nav, desired, keepClear, others)) return true;
            for (float r = 0.15f; r <= 1.6f; r += 0.15f)
            {
                int steps = Mathf.Max(8, Mathf.RoundToInt(r * 24f));
                for (int k = 0; k < steps; k++)
                {
                    float a = k / (float)steps * Mathf.PI * 2f;
                    var p = desired + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
                    if (IsSpotValid(nav, p, keepClear, others)) { resolved = p; return true; }
                }
            }
            return false;
        }
    }
}
