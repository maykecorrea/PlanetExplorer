using System;
using System.Collections.Generic;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Core.World;
using PlanetDiscover.Presentation.Party;
using PlanetDiscover.Presentation.UI;
using UnityEngine;

namespace PlanetDiscover.Presentation.AureaNexo
{
    public sealed partial class AureaNexoRuntimeController
    {
        private sealed class AureaNexoNpcDialogueEntry
        {
            public readonly string PortraitId;
            public readonly string GreetingPt;
            public readonly string GreetingEn;
            public readonly string HeroReplyPt;
            public readonly string HeroReplyEn;
            public readonly string ClosingPt;
            public readonly string ClosingEn;

            public AureaNexoNpcDialogueEntry(
                string portraitId,
                string greetingPt,
                string greetingEn,
                string heroReplyPt,
                string heroReplyEn,
                string closingPt,
                string closingEn)
            {
                PortraitId = portraitId;
                GreetingPt = greetingPt;
                GreetingEn = greetingEn;
                HeroReplyPt = heroReplyPt;
                HeroReplyEn = heroReplyEn;
                ClosingPt = closingPt;
                ClosingEn = closingEn;
            }
        }

        private static readonly string[] CanonicalNpcSlotIds =
        {
            "Npc_Chancellor_Conclave",
            "Npc_Clan_Herald",
            "Npc_MasterBroker_Exchange",
            "Npc_DockAdmiral_Starport",
            "Npc_Archivist_Lyceum",
            "Npc_Magistrate_Contracts",
            "Npc_Bank_Magister_NE",
            "Npc_Apothecary_Alchemist_NW",
            "Npc_Tavern_Master_SW",
            "Npc_Forge_Artificer_SE",
            "Npc_Plaza_Merchant_W",
            "Npc_Plaza_Guide_E",
            "Npc_Lyceum_Scholar_01",
            "Npc_Plaza_Sentinel_N"
        };

        private static readonly Dictionary<string, AureaNexoNpcDialogueEntry> NpcDialogueCatalog =
            new Dictionary<string, AureaNexoNpcDialogueEntry>(StringComparer.OrdinalIgnoreCase)
            {
                {
                    "Npc_Chancellor_Conclave",
                    new AureaNexoNpcDialogueEntry(
                        "d2a2143b",
                        "Saudações, Portador da Espada do Destino. Das galerias do Alto Conclave irradiam as oito avenidas estelares que sustentam a trégua de Áurea-Nexo.",
                        "Greetings, Bearer of the Sword of Destiny. From the High Conclave galleries radiate the eight star avenues that uphold Áurea-Nexo's truce.",
                        "Como o Alto Conclave coordena os setores aliados e as rotas galácticas a partir daqui?",
                        "How does the High Conclave coordinate allied sectors and galactic routes from here?",
                        "Nosso painel diplomático acompanha o status das facções e os destinos da federação. Vou abrir os arquivos do Conclave para você.",
                        "Our diplomatic console tracks faction standing and federation destinations. Let me open the Conclave archives for you.")
                },
                {
                    "Npc_Clan_Herald",
                    new AureaNexoNpcDialogueEntry(
                        "a28c0157",
                        "Os estandartes das grandes alianças tremulam sob a cúpula da Chancelaria de Clãs. Cada selo gravado aqui representa uma frota juramentada.",
                        "The banners of the great alliances fly beneath the Clan Chancellery dome. Every seal etched here represents a sworn fleet.",
                        "Posso organizar meu próprio clã e consultar os setores disputados na galáxia?",
                        "Can I organize my own clan and review the contested sectors across the galaxy?",
                        "Sem dúvida! Funde um estandarte, recrute aliados e monitore o ranking galáctico diretamente no salão oficial dos Clãs.",
                        "Without question! Raise a banner, recruit allies, and monitor the galactic leaderboard directly in the official Clan Hall.")
                },
                {
                    "Npc_MasterBroker_Exchange",
                    new AureaNexoNpcDialogueEntry(
                        "a9961265",
                        "Os cristais de Aetherion abriram em alta nas docas de leste! Na Bolsa Prismática, cada carga interestelar define o pulso da capital.",
                        "Aetherion crystals opened strong along the eastern docks! At the Prismatic Exchange, every interstellar cargo sets the capital's pulse.",
                        "Quais mercadorias têm maior liquidez para quem acaba de regressar de expedição?",
                        "Which commodities carry the strongest liquidity for someone returning from an expedition?",
                        "Relíquias puras e minerais estelares rendem excelentes Soberanos. Veja as cotações ao vivo da Bolsa Prismática agora mesmo.",
                        "Pure relics and stellar minerals fetch prime Sovereigns. Inspect the live Prismatic Exchange quotes right now.")
                },
                {
                    "Npc_DockAdmiral_Starport",
                    new AureaNexoNpcDialogueEntry(
                        "96560f61",
                        "Anéis gravitacionais sincronizados e corredores de decolagem liberados, comandante. As Docas Imperiais mantêm sua nave pronta para o salto.",
                        "Gravitational rings synchronized and launch corridors cleared, commander. The Imperial Docks keep your vessel primed for jump.",
                        "Qual é o procedimento mais seguro para decolar ao Espaço 3D ou ajustar o casco antes da partida?",
                        "What is the safest procedure to launch into 3D Space or refit the hull before departure?",
                        "Abra o console de comando das Docas comigo: você escolhe entre decolar, calibrar módulos no Estaleiro ou embarcar na Nave-Mãe.",
                        "Open the Dock Command Console with me: you can choose to launch, calibrate Shipyard modules, or board the MotherShip.")
                },
                {
                    "Npc_Archivist_Lyceum",
                    new AureaNexoNpcDialogueEntry(
                        "a6c27b70",
                        "Silêncio reverente sob o vitral cósmico, viajante. A Esfera Celeste do Liceu Astral grava cada constelação e cada criatura catalogada de ANU.",
                        "Reverent silence beneath the cosmic stained glass, traveler. The Astral Lyceum's Celestial Sphere records every constellation and cataloged creature of ANU.",
                        "Os registros do Arquivo Vivo ajudam a decifrar os mundos que ainda vamos explorar?",
                        "Do the Living Archive records help decipher the worlds we have yet to explore?",
                        "Cada planeta mapeado e cada fera do Bestiário ilumina o próximo capítulo das Crônicas. Permita-me abrir o Arquivo do Liceu.",
                        "Every mapped planet and Bestiary entry illuminates the next chapter of the Chronicles. Allow me to open the Lyceum Archive.")
                },
                {
                    "Npc_Magistrate_Contracts",
                    new AureaNexoNpcDialogueEntry(
                        "ae48e026",
                        "Ordens imperiais lacradas em ouro e pagas em Soberanos vivos! A Câmara dos Contratos confia missões críticas apenas a capitães provados.",
                        "Imperial charters sealed in gold and paid in pure Sovereigns! The Chamber of Contracts entrusts critical bounties only to proven captains.",
                        "Se eu concluir os contratos do mural, o registro fica salvo na minha jornada?",
                        "If I complete charters from the board, is my record permanently bound to my journey?",
                        "Cada selo entregue é averbado no registro oficial da sua expedição e gera SOB e experiência. Confira as ordens disponíveis agora!",
                        "Every delivered seal is inscribed into your expedition's official ledger and grants SOB and experience. Review the open charters now!")
                },
                {
                    "Npc_Bank_Magister_NE",
                    new AureaNexoNpcDialogueEntry(
                        "329c3cdc",
                        "Bem-vindo às câmaras blindadas do Banco Quântico. Nosso cofre de nordeste converte recursos brutos em Soberanos com lastro absoluto do Conclave.",
                        "Welcome to the armored vaults of the Quantum Bank. Our northeast treasury converts raw resources into Sovereigns backed in full by the Conclave.",
                        "Posso liquidar metais, minerais ou Pó de Estrela acumulados durante as batalhas?",
                        "Can I liquidate metals, minerals, or Star Dust gathered during battle?",
                        "Certamente — compramos e vendemos lotes instantâneos com taxa transparente. Vou abrir o balcão de câmbio quântico para você.",
                        "Certainly — we buy and sell instant bundles at transparent rates. Let me open the quantum exchange counter for you.")
                },
                {
                    "Npc_Apothecary_Alchemist_NW",
                    new AureaNexoNpcDialogueEntry(
                        "7a454c5f",
                        "Sinta o aroma de néctar ciano recém-destilado! Na Botica Cósmica destilamos elixires capazes de sustentar um esquadrão nas fendas mais hostis.",
                        "Catch the scent of freshly distilled cyan nectar! At the Cosmic Apothecary we brew elixirs strong enough to sustain a squad inside the fiercest rifts.",
                        "Quais tônicos você recomenda para expedições longas e confrontos contra chefes?",
                        "Which tonics do you recommend for long expeditions and boss encounters?",
                        "Panacéia Estelar, frascos vitais e infusões de foco fazem toda a diferença. Examine nosso catálogo alquímico agora mesmo.",
                        "Stellar Panacea, vital flasks, and focus infusions make all the difference. Browse our alchemical catalog right now.")
                },
                {
                    "Npc_Tavern_Master_SW",
                    new AureaNexoNpcDialogueEntry(
                        "b706f29c",
                        "Fogo alto, caldeirões estelares e águas termais fumegantes! A Galé Imperial de sudoeste existe para devolver o vigor a qualquer tripulação.",
                        "Roaring hearths, stellar cauldrons, and steaming thermal baths! The southwest Imperial Galley exists to restore any crew's vigor.",
                        "Além de cozinhar provisões de viagem, minha equipe pode descansar nas termas?",
                        "Besides cooking travel rations, can my squad rest in the thermal baths?",
                        "Com certeza! Prepare banquetes na Cozinha Cósmica ou repouse nas Termas Imperiais para recuperar 100% de HP e MP.",
                        "Absolutely! Cook banquets in the Cosmic Kitchen or rest in the Imperial Baths to recover 100% HP and MP.")
                },
                {
                    "Npc_Forge_Artificer_SE",
                    new AureaNexoNpcDialogueEntry(
                        "eab84204",
                        "Ouça as turbinas hidráulicas de Aether rugindo sob o piso! Na Forja Imperial de sudeste temperamos lâminas para resistir ao próprio vazio.",
                        "Hear the hydraulic Aether turbines roaring beneath the floor! At the southeast Imperial Forge we temper blades to withstand the void itself.",
                        "Consigo aprimorar minhas armas, lapidar gemas e desmontar equipamentos antigos aqui?",
                        "Can I enhance my weapons, fuse gems, and dismantle older equipment here?",
                        "Tudo no mesmo bigorna cósmica! Acenda o cadinho e vamos reforjar o arsenal da sua equipe.",
                        "Everything on the same cosmic anvil! Fire the crucible and let us reforge your squad's arsenal.")
                },
                {
                    "Npc_Plaza_Merchant_W",
                    new AureaNexoNpcDialogueEntry(
                        "4758318f",
                        "Boas-vindas, viajante! Reuni os melhores suprimentos e equipamentos de Áurea-Nexo aqui dentro do Grande Empório.",
                        "Welcome, traveler! I have gathered Áurea-Nexo's finest supplies and gear right here inside the Grand Emporium.",
                        "Você tem equipamentos e itens essenciais disponíveis sem precisar cruzar toda a cidade?",
                        "Do you carry essential gear and supplies without needing to cross the entire city?",
                        "Sempre em estoque e com entrega imediata! Abra o catálogo do Grande Empório e escolha o que precisar.",
                        "Always in stock with immediate delivery! Open the Grand Emporium catalog and pick whatever you need.")
                },
                {
                    "Npc_Plaza_Guide_E",
                    new AureaNexoNpcDialogueEntry(
                        "fd78da61",
                        "Áurea-Nexo foi traçada como uma estrela de oito pontas ao redor do Astrolábio Soberano: cada avenida radial conduz a um distrito único.",
                        "Áurea-Nexo was laid out as an eight-pointed star around the Sovereign Astrolabe: every radial avenue leads to a distinct district.",
                        "Qual é o jeito mais rápido de contemplar toda a cidade ou saltar entre os distritos?",
                        "What is the fastest way to take in the whole city or travel between districts?",
                        "Pressione [V] para erguer a Vista Cósmica Orbital sobre os 9 distritos, ou use [M] e o Astrolábio para viagem rápida instantânea!",
                        "Press [V] to raise the Orbital Cosmic Overview above all 9 districts, or use [M] and the Astrolabe for instant fast travel!")
                },
                {
                    "Npc_Lyceum_Scholar_01",
                    new AureaNexoNpcDialogueEntry(
                        "f37b024a",
                        "Observe o voo das Corujas-de-Prisma acima do domo! Dizem os manuscritos que elas acompanham o alinhamento dos oito obeliscos desde a fundação.",
                        "Watch the Prism Owls gliding above the dome! The manuscripts say they have followed the alignment of the eight obelisks since the founding.",
                        "Os oito obeliscos de cristal servem apenas como monumentos ou sustentam a atmosfera?",
                        "Are the eight crystal obelisks merely monuments, or do they sustain the atmosphere?",
                        "São estabilizadores harmônicos antigos de ANU — mantêm o escudo orbital calmo para que sábios e navegadores estudem em paz.",
                        "They are ancient harmonic stabilizers of ANU — keeping the orbital shield calm so scholars and navigators may study in peace.")
                },
                {
                    "Npc_Plaza_Sentinel_N",
                    new AureaNexoNpcDialogueEntry(
                        "23196c21",
                        "Armas embainhadas na Praça da Estrela, comandante. Sob o Pacto da Trégua Cósmica, nenhuma hostilidade é tolerada dentro dos anéis de Áurea-Nexo.",
                        "Weapons sheathed on Star Plaza, commander. Under the Cosmic Truce Pact, no hostility is tolerated within Áurea-Nexo's rings.",
                        "As patrulhas orbitais conseguem manter a capital segura mesmo com o avanço do Vazio?",
                        "Can the orbital patrols keep the capital safe even as the Void advances?",
                        "As fragatas mercantes e sentinelas vigiam o horizonte ininterruptamente. Explore os 9 distritos e o Cofre de Checkpoint em completa segurança.",
                        "Merchant frigates and sentinels watch the horizon without rest. Explore all 9 districts and the Checkpoint Vault in complete safety.")
                }
            };

        private PartyDialogueBoxPanel _npcDialoguePanel;
        private List<Chapter01DialogueLine> _activeNpcDialogueLines;
        private int _activeNpcDialogueIndex;
        private RuntimeStation _activeNpcDialogueStation;
        private int _npcDialogueClosedFrame = -1;
        private AureaNexoStaticNpcLivingDriver _activeDialogueNpcDriver;

        public PartyDialogueBoxPanel NpcDialoguePanel => _npcDialoguePanel;
        public bool IsNpcDialogueOpen => _npcDialoguePanel != null && _npcDialoguePanel.IsOpen;
        public static IReadOnlyList<string> AllNpcSlotIds => CanonicalNpcSlotIds;

        public static string ResolveNpcPortraitId(string slotId)
        {
            if (!string.IsNullOrWhiteSpace(slotId) && NpcDialogueCatalog.TryGetValue(slotId.Trim(), out var entry))
                return entry.PortraitId;
            return "";
        }

        public static List<Chapter01DialogueLine> BuildNpcDialogueLines(
            AureaNexoAssetSlotSpec spec,
            string heroName,
            GameLanguage lang)
        {
            string safeHero = string.IsNullOrWhiteSpace(heroName) ? "Kael" : heroName.Trim();
            bool pt = LocalizationCatalog.IsPortuguese(lang);
            string npcSpeaker = spec != null
                ? (pt
                    ? (string.IsNullOrWhiteSpace(spec.DisplayNamePt) ? spec.SlotId : spec.DisplayNamePt)
                    : (string.IsNullOrWhiteSpace(spec.DisplayNameEn) ? spec.DisplayNamePt : spec.DisplayNameEn))
                : LocalizationCatalog.T("Cidadão de Áurea-Nexo", "Citizen of Áurea-Nexo", lang);

            if (spec != null && !string.IsNullOrWhiteSpace(spec.SlotId) &&
                NpcDialogueCatalog.TryGetValue(spec.SlotId.Trim(), out var entry))
            {
                string npcPortraitKey = entry.PortraitId ?? "";
                return new List<Chapter01DialogueLine>(3)
                {
                    new Chapter01DialogueLine
                    {
                        Speaker = npcSpeaker,
                        PortraitKey = npcPortraitKey,
                        Text = LocalizationCatalog.T(entry.GreetingPt, entry.GreetingEn, lang),
                        VideoCueId = null
                    },
                    new Chapter01DialogueLine
                    {
                        Speaker = safeHero,
                        PortraitKey = "hero",
                        Text = LocalizationCatalog.T(entry.HeroReplyPt, entry.HeroReplyEn, lang),
                        VideoCueId = null
                    },
                    new Chapter01DialogueLine
                    {
                        Speaker = npcSpeaker,
                        PortraitKey = npcPortraitKey,
                        Text = LocalizationCatalog.T(entry.ClosingPt, entry.ClosingEn, lang),
                        VideoCueId = null
                    }
                };
            }

            string fallbackPortraitKey = ResolveNpcPortraitId(spec != null ? spec.SlotId : null);
            string fallbackPt = spec != null && !string.IsNullOrWhiteSpace(spec.NpcDialoguePt)
                ? spec.NpcDialoguePt
                : "Bem-vindo aos 9 distritos estelares de Áurea-Nexo.";
            string fallbackEn = spec != null && !string.IsNullOrWhiteSpace(spec.NpcDialogueEn)
                ? spec.NpcDialogueEn
                : "Welcome to the 9 star districts of Áurea-Nexo.";

            return new List<Chapter01DialogueLine>(3)
            {
                new Chapter01DialogueLine
                {
                    Speaker = npcSpeaker,
                    PortraitKey = fallbackPortraitKey,
                    Text = LocalizationCatalog.T(fallbackPt, fallbackEn, lang),
                    VideoCueId = null
                },
                new Chapter01DialogueLine
                {
                    Speaker = safeHero,
                    PortraitKey = "hero",
                    Text = LocalizationCatalog.T("Obrigado pela orientação. Seguirei explorando Áurea-Nexo.", "Thank you for the guidance. I will keep exploring Áurea-Nexo.", lang),
                    VideoCueId = null
                },
                new Chapter01DialogueLine
                {
                    Speaker = npcSpeaker,
                    PortraitKey = fallbackPortraitKey,
                    Text = LocalizationCatalog.T("Que a luz dos oito obeliscos guie sua jornada.", "May the light of the eight obelisks guide your journey.", lang),
                    VideoCueId = null
                }
            };
        }

        private GameLanguage ResolveCityLanguage()
        {
            return _session != null ? _session.ActiveLanguage : LocalizationCatalog.ActiveLanguage;
        }

        private string ResolveLocalizedStationName(AureaNexoAssetSlotSpec spec)
        {
            if (spec == null) return "";
            GameLanguage lang = ResolveCityLanguage();
            if (LocalizationCatalog.IsPortuguese(lang))
                return string.IsNullOrWhiteSpace(spec.DisplayNamePt) ? spec.SlotId : spec.DisplayNamePt;
            return string.IsNullOrWhiteSpace(spec.DisplayNameEn) ? spec.DisplayNamePt : spec.DisplayNameEn;
        }

        private string ResolveHeroDisplayNameForDialogue()
        {
            if (_session?.Avatar != null && _session.Avatar.IsConfigured && !string.IsNullOrWhiteSpace(_session.Avatar.DisplayName))
                return _session.Avatar.DisplayName.Trim();
            if (_session?.Journey != null && !string.IsNullOrWhiteSpace(_session.Journey.HeroName))
                return _session.Journey.HeroName.Trim();
            if (_session?.PlayerSquad != null && _session.PlayerSquad.Count > 0 && _session.PlayerSquad[0] != null &&
                !string.IsNullOrWhiteSpace(_session.PlayerSquad[0].Name))
                return _session.PlayerSquad[0].Name.Trim();
            bool isFemale = ResolveHeroIsFemaleForDialogue();
            return isFemale ? "Aelira" : "Kael";
        }

        private bool ResolveHeroIsFemaleForDialogue()
        {
            if (_session?.Avatar != null && _session.Avatar.IsConfigured)
                return _session.Avatar.IsFemale;
            if (_session?.Journey != null)
                return _session.Journey.HeroIsFemale;
            return GameSettingsManager.HeroGender == HeroProtagonistGender.Female;
        }

        private Texture2D LoadHeroPortrait2DForDialogue()
        {
            bool isFemale = ResolveHeroIsFemaleForDialogue();
            string pid = _session != null ? _session.HeroPortraitId : CharacterPortraitCatalog.ActivePlayerPortraitId;
            CharacterPortraitCatalog.BindActiveHero(pid, isFemale);
            return CharacterPortraitView.LoadPreferred(pid)
                ?? CharacterPortraitView.LoadPreferredPlayer(pid, isFemale);
        }

        private PartyDialogueBoxPanel EnsureNpcDialoguePanel()
        {
            if (_npcDialoguePanel == null)
            {
                UguiEventSystemBootstrap.Ensure();
                _npcDialoguePanel = gameObject.GetComponent<PartyDialogueBoxPanel>()
                                 ?? gameObject.AddComponent<PartyDialogueBoxPanel>();
                _npcDialoguePanel.Build(transform);
                _npcDialoguePanel.AdvanceRequested -= OnNpcDialogueAdvanceRequested;
                _npcDialoguePanel.AdvanceRequested += OnNpcDialogueAdvanceRequested;
                _npcDialoguePanel.SkipRequested -= OnNpcDialogueSkipRequested;
                _npcDialoguePanel.SkipRequested += OnNpcDialogueSkipRequested;
            }
            return _npcDialoguePanel;
        }

        public bool OpenNpcDialogueBySlotId(string slotId)
        {
            if (string.IsNullOrWhiteSpace(slotId)) return false;
            string trimmed = slotId.Trim();

            if (TryFindActiveInteriorNpcWorldPos(trimmed, out Vector3 interiorNpcPos))
            {
                var interiorNpcSpec = AureaNexoWorldData.FindNpcSpecBySlotId(trimmed)
                    ?? FindExteriorSpecBySlotId(trimmed);
                if (interiorNpcSpec != null)
                {
                    OpenNpcDialogue(new RuntimeStation { Spec = interiorNpcSpec, WorldPos = interiorNpcPos });
                    return IsNpcDialogueOpen;
                }
            }

            for (int i = 0; i < _stations.Count; i++)
            {
                var st = _stations[i];
                if (st?.Spec != null && string.Equals(st.Spec.SlotId, trimmed, StringComparison.OrdinalIgnoreCase))
                {
                    OpenNpcDialogue(st);
                    return IsNpcDialogueOpen;
                }
            }

            var npcSpec = AureaNexoWorldData.FindNpcSpecBySlotId(trimmed);
            if (npcSpec != null)
            {
                Vector3 worldPos = new Vector3(npcSpec.PosX, npcSpec.PosY, npcSpec.PosZ);
                OpenNpcDialogue(new RuntimeStation { Spec = npcSpec, WorldPos = worldPos });
                return IsNpcDialogueOpen;
            }
            return false;
        }

        private AureaNexoStaticNpcLivingDriver ResolveDialogueNpcDriver(RuntimeStation st)
        {
            if (st == null || st.Spec == null)
                return null;

            if (st.StationComponent != null)
            {
                var direct = st.StationComponent.GetComponent<AureaNexoStaticNpcLivingDriver>()
                          ?? st.StationComponent.GetComponentInChildren<AureaNexoStaticNpcLivingDriver>();
                if (direct != null)
                    return direct;
            }

            string trimmed = string.IsNullOrWhiteSpace(st.Spec.SlotId) ? string.Empty : st.Spec.SlotId.Trim();

            if (IsInsideInterior && _activeInteriorRoom != null)
            {
                if (!string.IsNullOrEmpty(trimmed))
                {
                    for (int i = 0; i < _activeInteriorRoom.Stations.Count; i++)
                    {
                        var comp = _activeInteriorRoom.Stations[i]?.StationComponent;
                        if (comp == null) continue;
                        if (_interiorStationBindings.TryGetValue(comp, out var binding) &&
                            binding != null &&
                            binding.ActionKind == InteriorStationActionKind.HostNpc &&
                            string.Equals(binding.NpcSlotId, trimmed, StringComparison.OrdinalIgnoreCase))
                        {
                            var interiorDriver = comp.GetComponent<AureaNexoStaticNpcLivingDriver>()
                                              ?? comp.GetComponentInChildren<AureaNexoStaticNpcLivingDriver>();
                            if (interiorDriver != null)
                                return interiorDriver;
                        }
                    }
                }

                var roomDriver = FindNearestNpcLivingDriver(_activeInteriorRoom.NpcBodyTransforms, trimmed, st.WorldPos, maxDistSq: 1.0f);
                if (roomDriver != null)
                    return roomDriver;
            }

            return FindNearestNpcLivingDriver(_npcBodyTransforms, trimmed, st.WorldPos, maxDistSq: 1.0f);
        }

        private static AureaNexoStaticNpcLivingDriver FindNearestNpcLivingDriver(
            List<Transform> bodyTransforms,
            string slotId,
            Vector3 worldPos,
            float maxDistSq)
        {
            if (bodyTransforms == null || bodyTransforms.Count == 0)
                return null;

            AureaNexoStaticNpcLivingDriver closest = null;
            float bestDistSq = maxDistSq;
            string expectedSlotName = string.IsNullOrEmpty(slotId) ? string.Empty : $"Slot_{slotId}";

            for (int i = 0; i < bodyTransforms.Count; i++)
            {
                Transform tr = bodyTransforms[i];
                if (tr == null) continue;

                var driver = tr.GetComponent<AureaNexoStaticNpcLivingDriver>()
                          ?? tr.GetComponentInChildren<AureaNexoStaticNpcLivingDriver>();
                if (driver == null) continue;

                if (!string.IsNullOrEmpty(expectedSlotName) &&
                    string.Equals(tr.name, expectedSlotName, StringComparison.OrdinalIgnoreCase))
                {
                    return driver;
                }

                if (!string.IsNullOrEmpty(slotId))
                {
                    var comp = tr.GetComponent<AureaNexoInteractableStation>();
                    if (comp != null && string.Equals(comp.SlotId, slotId, StringComparison.OrdinalIgnoreCase))
                        return driver;
                }

                float distSq = (tr.position - worldPos).sqrMagnitude;
                if (distSq <= bestDistSq)
                {
                    bestDistSq = distSq;
                    closest = driver;
                }
            }

            return closest;
        }

        private void OpenNpcDialogue(RuntimeStation st)
        {
            if (st == null || st.Spec == null) return;
            CloseServiceModal();
            if (_activeDialogueNpcDriver != null)
            {
                _activeDialogueNpcDriver.SetTalking(false);
                _activeDialogueNpcDriver = null;
            }
            var panel = EnsureNpcDialoguePanel();
            if (panel == null) return;

            if (_heroActor != null)
            {
                Vector3 toNpc = st.WorldPos - _heroActor.position;
                toNpc.y = 0f;
                if (toNpc.sqrMagnitude > 0.01f)
                    _heroActor.rotation = Quaternion.LookRotation(toNpc.normalized, Vector3.up);
            }

            string portraitId = ResolveNpcPortraitId(st.Spec.SlotId);
            Texture2D npcTex = string.IsNullOrEmpty(portraitId) ? null : CharacterPortraitView.LoadPreferred(portraitId);
            Texture2D heroTex = LoadHeroPortrait2DForDialogue();
            string heroName = ResolveHeroDisplayNameForDialogue();
            GameLanguage lang = ResolveCityLanguage();

            panel.SetLanguage(lang);
            panel.SetPortraits(npcTex, heroTex, heroName, portraitId);
            _activeNpcDialogueStation = st;
            _activeNpcDialogueLines = BuildNpcDialogueLines(st.Spec, heroName, lang);
            _activeNpcDialogueIndex = 0;

            _activeDialogueNpcDriver = ResolveDialogueNpcDriver(st);
            if (_activeDialogueNpcDriver != null)
            {
                _activeDialogueNpcDriver.SetHeroTarget(_heroActor != null ? _heroActor.transform : null);
                _activeDialogueNpcDriver.SetTalking(true);
                _activeDialogueNpcDriver.TriggerGreetingPulse();
            }

            if (_activeNpcDialogueLines != null && _activeNpcDialogueLines.Count > 0)
                ShowActiveNpcDialogueLine();
        }

        private static readonly Dictionary<AureaNexoStationKind, Sprite> QuickServiceIconCache =
            new Dictionary<AureaNexoStationKind, Sprite>();

        public static string ResolveQuickServiceIconPath(AureaNexoStationKind kind)
        {
            switch (kind)
            {
                case AureaNexoStationKind.CosmicApothecary:
                    return "Textures/UI/AureaNexo/icon_aurea_apothecary";
                case AureaNexoStationKind.GrandEmporiumShop:
                    return "Textures/UI/AureaNexo/Shops/icon_aurea_shop_sell";
                case AureaNexoStationKind.PrismaticExchangeMarket:
                    return "Textures/UI/AureaNexo/icon_aurea_exchange";
                case AureaNexoStationKind.QuantumBankExchange:
                    return "Textures/UI/AureaNexo/icon_aurea_bank";
                case AureaNexoStationKind.ImperialForgeWorkshop:
                    return "Textures/UI/panels/icon_anvil_hammer_forge";
                case AureaNexoStationKind.ImperialTavernKitchen:
                    return "Textures/UI/AureaNexo/icon_aurea_tavern";
                case AureaNexoStationKind.ContractsBoard:
                    return "Textures/UI/AureaNexo/icon_aurea_contracts";
                case AureaNexoStationKind.ImperialDocksLaunchSpace:
                    return "Textures/UI/AureaNexo/icon_aurea_docks";
                case AureaNexoStationKind.AstralLyceumCodex:
                    return "Textures/UI/AureaNexo/icon_aurea_lyceum";
                case AureaNexoStationKind.ConclaveDiplomacy:
                    return "Textures/UI/AureaNexo/icon_aurea_conclave";
                case AureaNexoStationKind.ClanCitadelHall:
                    return "Textures/UI/AureaNexo/icon_aurea_truce";
                default:
                    return string.Empty;
            }
        }

        private static Sprite LoadQuickServiceIconSprite(AureaNexoStationKind kind)
        {
            if (QuickServiceIconCache.TryGetValue(kind, out var cached) && cached != null)
                return cached;

            string path = ResolveQuickServiceIconPath(kind);
            if (string.IsNullOrEmpty(path)) return null;

            Sprite sprite = Resources.Load<Sprite>(path);
            if (sprite == null)
            {
                Texture2D tex = Resources.Load<Texture2D>(path);
                if (tex != null)
                {
                    sprite = Sprite.Create(
                        tex,
                        new Rect(0f, 0f, tex.width, tex.height),
                        new Vector2(0.5f, 0.5f),
                        100f);
                    sprite.name = tex.name + "_QuickServiceSprite";
                }
            }

            if (sprite != null)
                QuickServiceIconCache[kind] = sprite;
            return sprite;
        }

        private AureaNexoStationKind ResolveQuickActionStationKindForDialogue(AureaNexoAssetSlotSpec spec)
        {
            if (spec == null) return AureaNexoStationKind.None;
            if (AureaNexoShopCatalog.IsQuickServiceStation(spec.StationKind))
                return spec.StationKind;
            if (IsInsideInterior && _activeInteriorSpec != null &&
                string.Equals(_activeInteriorSpec.HostNpcSlotId, spec.SlotId, StringComparison.OrdinalIgnoreCase) &&
                AureaNexoShopCatalog.IsQuickServiceStation(_activeInteriorSpec.PrimaryStationKind))
            {
                return _activeInteriorSpec.PrimaryStationKind;
            }
            return AureaNexoStationKind.None;
        }

        private void ShowActiveNpcDialogueLine()
        {
            if (_npcDialoguePanel == null || _activeNpcDialogueLines == null ||
                _activeNpcDialogueIndex < 0 || _activeNpcDialogueIndex >= _activeNpcDialogueLines.Count)
                return;

            GameLanguage lang = ResolveCityLanguage();
            _npcDialoguePanel.SetLanguage(lang);
            var line = _activeNpcDialogueLines[_activeNpcDialogueIndex];
            _npcDialoguePanel.ShowLine(line, _activeNpcDialogueIndex, _activeNpcDialogueLines.Count);

            AureaNexoStationKind quickKind = _activeNpcDialogueStation != null
                ? ResolveQuickActionStationKindForDialogue(_activeNpcDialogueStation.Spec)
                : AureaNexoStationKind.None;
            if (quickKind != AureaNexoStationKind.None &&
                _session != null &&
                _session.HasCompletedNpcFirstConversation(
                    AureaNexoShopCatalog.GetNpcFirstConversationKey(_activeNpcDialogueStation.Spec.SlotId)))
            {
                string label = AureaNexoLocalizationCatalog.GetDialogueGoToServiceLabel(quickKind, lang);
                Sprite icon = LoadQuickServiceIconSprite(quickKind);
                _npcDialoguePanel.SetQuickAction(label, icon, JumpFromDialogueToStationService);
            }
            else
            {
                _npcDialoguePanel.ClearQuickAction();
            }
        }

        public bool TryJumpNpcDialogueToService()
        {
            if (_npcDialoguePanel == null || !_npcDialoguePanel.IsOpen) return false;
            if (_activeNpcDialogueStation == null || _activeNpcDialogueStation.Spec == null) return false;

            var spec = _activeNpcDialogueStation.Spec;
            if (ResolveQuickActionStationKindForDialogue(spec) == AureaNexoStationKind.None) return false;

            string key = AureaNexoShopCatalog.GetNpcFirstConversationKey(spec.SlotId);
            if (_session == null || !_session.HasCompletedNpcFirstConversation(key)) return false;

            CloseNpcDialogue(triggerFollowup: true);
            return true;
        }

        private void JumpFromDialogueToStationService()
        {
            TryJumpNpcDialogueToService();
        }

        public void AdvanceNpcDialogue()
        {
            OnNpcDialogueAdvanceRequested();
        }

        public void SkipNpcDialogue()
        {
            OnNpcDialogueSkipRequested();
            if (_activeDialogueNpcDriver != null)
            {
                _activeDialogueNpcDriver.SetTalking(false);
                _activeDialogueNpcDriver = null;
            }
        }

        private void OnNpcDialogueAdvanceRequested()
        {
            if (_npcDialoguePanel == null || !_npcDialoguePanel.IsOpen) return;
            if (_npcDialoguePanel.CompleteTyping()) return;

            _activeNpcDialogueIndex++;
            if (_activeNpcDialogueLines != null && _activeNpcDialogueIndex < _activeNpcDialogueLines.Count)
            {
                ShowActiveNpcDialogueLine();
                var nextLine = _activeNpcDialogueLines[_activeNpcDialogueIndex];
                if (nextLine != null && !string.Equals(nextLine.PortraitKey, "hero", StringComparison.OrdinalIgnoreCase))
                    _activeDialogueNpcDriver?.TriggerGreetingPulse();
                return;
            }
            CloseNpcDialogue(triggerFollowup: true);
        }

        private void OnNpcDialogueSkipRequested()
        {
            if (_npcDialoguePanel == null || !_npcDialoguePanel.IsOpen) return;
            CloseNpcDialogue(triggerFollowup: false);
        }

        public void CloseNpcDialogue(bool triggerFollowup)
        {
            RuntimeStation finishedStation = _activeNpcDialogueStation;
            _activeNpcDialogueStation = null;
            _activeNpcDialogueLines = null;
            _activeNpcDialogueIndex = 0;
            _activeDialogueNpcDriver?.SetTalking(false);
            _activeDialogueNpcDriver = null;
            _npcDialogueClosedFrame = Time.frameCount;

            if (_npcDialoguePanel != null && _npcDialoguePanel.IsOpen)
                _npcDialoguePanel.Close();
            PartyUiInputGate.Set("dialogue", false);

            if (triggerFollowup && finishedStation?.Spec != null)
            {
                if (_session != null)
                {
                    string key = AureaNexoShopCatalog.GetNpcFirstConversationKey(finishedStation.Spec.SlotId);
                    if (!string.IsNullOrEmpty(key) && _session.MarkNpcFirstConversationCompleted(key))
                        _session.TryAutoPersistActiveCampaignSlot();
                }

                var kind = finishedStation.Spec.StationKind;
                if (kind == AureaNexoStationKind.NpcDialogue)
                {
                    kind = ResolveQuickActionStationKindForDialogue(finishedStation.Spec);
                    if (kind == AureaNexoStationKind.None) return;
                }

                // Almirante Kora abre um Console de Comando das Docas seguro (evita descarregar a cena por acidente após o diálogo).
                if (kind == AureaNexoStationKind.ImperialDocksLaunchSpace)
                {
                    OpenImperialDocksCommandModal();
                    return;
                }

                DispatchStationService(kind, null);
            }
        }

        private void OpenImperialDocksCommandModal()
        {
            GameLanguage lang = ResolveCityLanguage();
            string title = AureaNexoLocalizationCatalog.GetDistrictName(AureaNexoDistrict.DocasImperiaisBolsa, lang).ToUpperInvariant();
            string body = AureaNexoLocalizationCatalog.GetDistrictSubtitle(AureaNexoDistrict.DocasImperiaisBolsa, lang);
            var buttons = new List<(string, Action, string)>
            {
                (AureaNexoLocalizationCatalog.GetFastTravelLaunchSpaceButton(lang), LaunchToCosmicSpaceFlight, IconAureaDocks),
                (AureaNexoLocalizationCatalog.GetShortStationTag(AureaNexoStationKind.ShipyardEquipment, lang), OpenShipyardEquipmentModal, IconAureaTravel),
                (AureaNexoLocalizationCatalog.GetFastTravelReturnMotherShipButton(lang), ReturnToMotherShip, IconAureaPlanetHub)
            };
            OpenServiceModal(title, body, buttons, IconAureaDocks);
        }

        private void CleanupNpcDialogue()
        {
            if (_npcDialoguePanel != null)
            {
                _npcDialoguePanel.AdvanceRequested -= OnNpcDialogueAdvanceRequested;
                _npcDialoguePanel.SkipRequested -= OnNpcDialogueSkipRequested;
            }
            CloseNpcDialogue(triggerFollowup: false);
        }
    }
}
