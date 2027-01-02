using System;
using System.Collections.Generic;

namespace PlanetDiscover.Core.Story
{
    public enum Chapter01MapId
    {
        None = 0,
        Map1_KharDunSurface = 1,
        Map2_KharDunCavern = 2,
        Map3_KharDunCenarioC = 3
    }

    public enum Chapter01StoryBeat
    {
        NotStarted = 0,
        IntroCrashDialogue = 1,
        Map1_ExploreToBattle1 = 2,
        Map1_Battle1_WeakScouts = 3,
        Map1_ExploreToBattle2 = 4,
        Map1_Battle2_StrongScouts = 5,
        Map1_ApproachCaveGate = 6,
        Map1_ValeriusKorrEncounter = 7,
        Map2_CavernExploreAndPuzzle = 8,
        Map2_StoneAmbushBattle = 9,
        Map2_BridgeMaterialized = 10,
        Map2_Fragment1Collected = 11
    }

    /// <summary>
    /// Os 4 símbolos gravados nas 4 faces de cada Pilar de Luz e inscritos no chão da clareira.
    /// Ordem correta lida DA DIREITA PARA A ESQUERDA (Pilar 1 -> Pilar 4):
    /// 1) ArcC ("C") -> 2) DiamondPrism ("◇") -> 3) DestinyArrow ("^^") -> 4) JaggedC ("C mastigado / C*")
    /// </summary>
    public enum CavernPillarSymbol
    {
        ArcC = 0,
        DiamondPrism = 1,
        DestinyArrow = 2,
        JaggedC = 3
    }

    [Serializable]
    public sealed class Chapter01DialogueLine
    {
        public string Speaker;
        public string PortraitKey;
        public string Text;
        public string VideoCueId;
    }

    public enum Chapter01TriggerKind
    {
        None = 0,
        StartBattle1WeakScouts = 1,
        StartBattle2StrongScouts = 2,
        TriggerValeriusKorrEncounter = 3,
        EnterCavernMap2 = 4,
        CollectFragment1Crystal = 5
    }

    [Serializable]
    public sealed class Chapter01KharDunState
    {
        // =====================================================================
        // COORDENADAS OFICIAIS EM METROS UNITY (SINCRONIZADAS AO BLENDER FBX)
        // =====================================================================
        public const float BaseFloorY = 0.45f;

        // Mapa 1 — Superfície de Khar-Dûn
        public const float Map1HeroSpawnX = 0.0f;
        public const float Map1HeroSpawnZ = -18.5f;
        public const float Map1Battle1X = -1.5f;
        public const float Map1Battle1Z = -6.5f;
        public const float Map1Battle1TriggerRadius = 5.4f;
        public const float Map1Battle2X = 2.0f;
        public const float Map1Battle2Z = 9.5f;
        public const float Map1Battle2TriggerRadius = 5.8f;
        public const float Map1ValeriusX = 0.0f;
        public const float Map1ValeriusZ = 22.8f;
        public const float Map1ValeriusTriggerRadius = 5.2f;
        public const float Map1CavePortalX = 0.0f;
        public const float Map1CavePortalZ = 25.8f;
        public const float Map1CavePortalRadius = 3.2f;

        // Mapa 2 — Caverna Subterrânea de Khar-Dûn
        public const float Map2HeroSpawnX = 0.0f;
        public const float Map2HeroSpawnZ = -21.5f;
        public const float Map2FloorClueX = 0.0f;
        public const float Map2FloorClueZ = -3.5f;
        public const float Map2ConfirmPedestalX = 0.0f;
        public const float Map2ConfirmPedestalZ = 1.2f;
        public const float Map2ChasmSouthEdgeZ = 8.9f;
        public const float Map2ChasmNorthEdgeZ = 17.8f;
        public const float Map2BridgeHalfWidth = 2.4f;
        public const float Map2FragmentAltarX = 0.0f;
        public const float Map2FragmentAltarZ = 23.0f;
        public const float Map2FragmentCollectRadius = 3.2f;

        // 4 Pilares de Luz (índice 0 = Extrema Direita ... índice 3 = Extrema Esquerda)
        public static readonly float[] PillarWorldX = { 6.2f, 2.1f, -2.1f, -6.2f };
        public static readonly float[] PillarWorldZ = { 3.2f, 4.8f, 4.8f, 3.2f };

        // Sequência correta lida DA DIREITA PARA A ESQUERDA:
        // Pilar 1 (Direita) = C | Pilar 2 = ◇ | Pilar 3 = ^^ | Pilar 4 (Esquerda) = C Mastigado (C*)
        public static readonly CavernPillarSymbol[] SolutionRightToLeft =
        {
            CavernPillarSymbol.ArcC,
            CavernPillarSymbol.DiamondPrism,
            CavernPillarSymbol.DestinyArrow,
            CavernPillarSymbol.JaggedC
        };

        // Quantidade canônica dos batedores (3 fracos + 4 fortes = 7 batedores citados por Valerius Korr!)
        public const int Battle1WeakScoutCount = 3;
        public const int Battle2StrongScoutCount = 4;
        public const int StoneAmbushMonsterCount = 3;

        public bool IsActive;
        public Chapter01MapId CurrentMap = Chapter01MapId.None;
        public Chapter01StoryBeat Beat = Chapter01StoryBeat.NotStarted;

        public bool IntroDialogueFinished;
        public bool Battle1Won;
        public bool Battle2Won;
        public int TotalHordeScoutsDefeated;

        public bool ValeriusVideoPlayed;
        public bool ValeriusDialogueFinished;
        public bool ValeriusRecruited;
        public bool CaveEntranceUnlocked;

        // Estado do Puzzle dos 4 Pilares (Direita -> Esquerda)
        public int[] PillarFaces = { 2, 0, 3, 1 };
        public bool FloorClueInspected;
        public bool PillarPuzzleSolved;
        public bool LightBridgeMaterialized;
        public int WrongPuzzleAttempts;
        public int StoneAmbushesCleared;
        public bool Fragment1Collected;

        // Diálogo ativo em tela
        public List<Chapter01DialogueLine> ActiveDialogueQueue = new List<Chapter01DialogueLine>();
        public int ActiveDialogueIndex;
        public bool HasActiveDialogue => ActiveDialogueQueue != null && ActiveDialogueIndex < ActiveDialogueQueue.Count;

        public Chapter01DialogueLine CurrentDialogueLine =>
            HasActiveDialogue ? ActiveDialogueQueue[ActiveDialogueIndex] : null;

        public void StartChapter01(string heroName = "Kael")
        {
            IsActive = true;
            CurrentMap = Chapter01MapId.Map1_KharDunSurface;
            Beat = Chapter01StoryBeat.IntroCrashDialogue;

            IntroDialogueFinished = false;
            Battle1Won = false;
            Battle2Won = false;
            TotalHordeScoutsDefeated = 0;

            ValeriusVideoPlayed = false;
            ValeriusDialogueFinished = false;
            ValeriusRecruited = false;
            CaveEntranceUnlocked = false;

            PillarFaces = new[] { 2, 0, 3, 1 };
            FloorClueInspected = false;
            PillarPuzzleSolved = false;
            LightBridgeMaterialized = false;
            WrongPuzzleAttempts = 0;
            StoneAmbushesCleared = 0;
            Fragment1Collected = false;

            string safeHero = string.IsNullOrWhiteSpace(heroName) ? "Kael" : heroName;
            ActiveDialogueQueue = new List<Chapter01DialogueLine>
            {
                new Chapter01DialogueLine
                {
                    Speaker = safeHero,
                    PortraitKey = "hero",
                    VideoCueId = "video_intro_crash_khardun",
                    Text = "Foi difícil sobreviver, mas graças ao Senhor do Destino eu consegui. Sou grato pela oportunidade de recuperar o legado de toda uma eternidade."
                }
            };
            ActiveDialogueIndex = 0;
        }

        public bool AdvanceDialogue(out string completedSequenceId)
        {
            completedSequenceId = string.Empty;
            if (!HasActiveDialogue)
                return false;

            ActiveDialogueIndex++;
            if (ActiveDialogueIndex < ActiveDialogueQueue.Count)
                return true;

            ActiveDialogueQueue.Clear();
            ActiveDialogueIndex = 0;

            if (Beat == Chapter01StoryBeat.IntroCrashDialogue)
            {
                IntroDialogueFinished = true;
                Beat = Chapter01StoryBeat.Map1_ExploreToBattle1;
                completedSequenceId = "intro_crash_finished";
            }
            else if (Beat == Chapter01StoryBeat.Map1_ValeriusKorrEncounter)
            {
                ValeriusDialogueFinished = true;
                ValeriusRecruited = true;
                CaveEntranceUnlocked = true;
                completedSequenceId = "valerius_alliance_finished";
            }
            return true;
        }

        public Chapter01TriggerKind EvaluateProximityTrigger(float worldX, float worldZ)
        {
            if (!IsActive || HasActiveDialogue)
                return Chapter01TriggerKind.None;

            if (CurrentMap == Chapter01MapId.Map1_KharDunSurface)
            {
                if (Beat == Chapter01StoryBeat.Map1_ExploreToBattle1 && !Battle1Won)
                {
                    if (Dist2D(worldX, worldZ, Map1Battle1X, Map1Battle1Z) <= Map1Battle1TriggerRadius)
                        return Chapter01TriggerKind.StartBattle1WeakScouts;
                }
                else if (Beat == Chapter01StoryBeat.Map1_ExploreToBattle2 && !Battle2Won)
                {
                    if (Dist2D(worldX, worldZ, Map1Battle2X, Map1Battle2Z) <= Map1Battle2TriggerRadius)
                        return Chapter01TriggerKind.StartBattle2StrongScouts;
                }
                else if (Beat == Chapter01StoryBeat.Map1_ApproachCaveGate && !ValeriusDialogueFinished)
                {
                    if (Dist2D(worldX, worldZ, Map1ValeriusX, Map1ValeriusZ) <= Map1ValeriusTriggerRadius)
                        return Chapter01TriggerKind.TriggerValeriusKorrEncounter;
                }
                else if (CaveEntranceUnlocked)
                {
                    if (Dist2D(worldX, worldZ, Map1CavePortalX, Map1CavePortalZ) <= Map1CavePortalRadius)
                        return Chapter01TriggerKind.EnterCavernMap2;
                }
            }
            else if (CurrentMap == Chapter01MapId.Map2_KharDunCavern)
            {
                if (!FloorClueInspected && Dist2D(worldX, worldZ, Map2FloorClueX, Map2FloorClueZ) <= 3.6f)
                {
                    FloorClueInspected = true;
                }

                if (LightBridgeMaterialized && !Fragment1Collected)
                {
                    if (Dist2D(worldX, worldZ, Map2FragmentAltarX, Map2FragmentAltarZ) <= Map2FragmentCollectRadius)
                        return Chapter01TriggerKind.CollectFragment1Crystal;
                }
            }

            return Chapter01TriggerKind.None;
        }

        public void BeginBattle1WeakScouts()
        {
            Beat = Chapter01StoryBeat.Map1_Battle1_WeakScouts;
        }

        public void CompleteBattle1WeakScouts()
        {
            Battle1Won = true;
            TotalHordeScoutsDefeated = Math.Max(TotalHordeScoutsDefeated, Battle1WeakScoutCount);
            Beat = Chapter01StoryBeat.Map1_ExploreToBattle2;
        }

        public void BeginBattle2StrongScouts()
        {
            Beat = Chapter01StoryBeat.Map1_Battle2_StrongScouts;
        }

        public void CompleteBattle2StrongScouts()
        {
            Battle2Won = true;
            TotalHordeScoutsDefeated = Battle1WeakScoutCount + Battle2StrongScoutCount; // 7 batedores!
            Beat = Chapter01StoryBeat.Map1_ApproachCaveGate;
        }

        /// <summary>Cue do vídeo de meditação que abre o encontro (VideoCueId da 1ª fala).</summary>
        public const string ValeriusEncounterVideoCueId = "video_valerius_korr_meditation";

        public void TriggerValeriusKorrEncounter(string heroName = "Kael")
        {
            ValeriusVideoPlayed = true;
            Beat = Chapter01StoryBeat.Map1_ValeriusKorrEncounter;
            ActiveDialogueQueue = BuildValeriusEncounterDialogue(heroName);
            ActiveDialogueIndex = 0;
        }

        /// <summary>
        /// Falas oficiais do encontro Herói × Valerius Korr na Entrada da Caverna (fonte única: Arena antiga
        /// e o diálogo em tela do mapa 3D de Khar-Dûn usam esta lista).
        /// </summary>
        public static List<Chapter01DialogueLine> BuildValeriusEncounterDialogue(string heroName = "Kael")
        {
            string safeHero = string.IsNullOrWhiteSpace(heroName) ? "Kael" : heroName;
            return new List<Chapter01DialogueLine>
            {
                new Chapter01DialogueLine
                {
                    Speaker = "Valerius Korr",
                    PortraitKey = "valerius_korr",
                    VideoCueId = "video_valerius_korr_meditation",
                    Text = LocalizationCatalog.T(
                        "Você matou sete batedores da minha horda. Três mereciam porque atacavam sem pensar. Quatro me deram trabalho para treinar. Responda antes que eu abra seu peito: o que um sobrevivente luminoso de ANU está fazendo no meu quintal?",
                        "You killed seven scouts from my horde. Three deserved it for charging blindly. Four took real effort to train. Answer before I split your chest open: what is a luminous survivor of ANU doing in my backyard?")
                },
                new Chapter01DialogueLine
                {
                    Speaker = safeHero,
                    PortraitKey = "hero",
                    Text = LocalizationCatalog.T(
                        "Minha nave caiu com o núcleo partido. Preciso entrar na caverna e alcançar o subterrâneo para conseguir energia e sair daqui.",
                        "My ship crashed with a shattered core. I need to enter the cavern and reach the depths to gather energy and get off this world.")
                },
                new Chapter01DialogueLine
                {
                    Speaker = "Valerius Korr",
                    PortraitKey = "valerius_korr",
                    Text = LocalizationCatalog.T(
                        "*Riso curto pelo nariz* 'Sair daqui'... Vocês luminosos sempre têm pressa. Lá nas profundezas existe um grande fragmento de cristal — e eu quero devolver a visita a quem atacou meu clã no céu. Você tem a nave. Eu tenho o caminho.",
                        "*Short scoff* 'Get off this world'... You luminous ones are always in a hurry. Deep underground lies a massive crystal shard — and I want to return the favor to whoever attacked my clan from the sky. You have the ship. I know the way.")
                },
                new Chapter01DialogueLine
                {
                    Speaker = safeHero,
                    PortraitKey = "hero",
                    Text = LocalizationCatalog.T(
                        "Eu não confio em você. Acabamos de nos conhecer.",
                        "I don't trust you. We just met.")
                },
                new Chapter01DialogueLine
                {
                    Speaker = "Valerius Korr",
                    PortraitKey = "valerius_korr",
                    Text = LocalizationCatalog.T(
                        "Excelente! Se confiasse em quem acabou de conhecer, eu me recusaria a viajar com um idiota.",
                        "Excellent! If you trusted someone you just met, I'd refuse to travel with an idiot.")
                },
                new Chapter01DialogueLine
                {
                    Speaker = LocalizationCatalog.T("Crônicas de ANU", "Chronicles of ANU"),
                    PortraitKey = "cronicas_de_anu",
                    VideoCueId = "cutscene_enter_cavern_alliance",
                    Text = LocalizationCatalog.T(
                        "A aliança nasceu fria como ferro na chuva — mas mudou três quilômetros abaixo da terra. A entrada da Caverna Subterrânea está aberta!",
                        "The alliance was born cold as iron in the rain — yet changed three kilometers beneath the earth. The Subterranean Cave Entrance is open!")
                }
            };
        }

        public bool EnterCavernMap2()
        {
            if (!CaveEntranceUnlocked)
                return false;

            ActiveDialogueQueue?.Clear();
            ActiveDialogueIndex = 0;
            CurrentMap = Chapter01MapId.Map2_KharDunCavern;
            Beat = Chapter01StoryBeat.Map2_CavernExploreAndPuzzle;
            return true;
        }

        /// <summary>
        /// Gira um dos 4 Pilares de Luz (índice 0 = Extrema Direita até 3 = Extrema Esquerda).
        /// Cada pilar possui 4 lados com 1 símbolo rúnico em cada face.
        /// </summary>
        public CavernPillarSymbol RotatePillar(int rightToLeftIndex)
        {
            if (rightToLeftIndex < 0 || rightToLeftIndex >= 4)
                return CavernPillarSymbol.ArcC;

            if (PillarFaces == null || PillarFaces.Length != 4)
                PillarFaces = new[] { 2, 0, 3, 1 };

            if (PillarPuzzleSolved)
                return (CavernPillarSymbol)PillarFaces[rightToLeftIndex];

            PillarFaces[rightToLeftIndex] = (PillarFaces[rightToLeftIndex] + 1) % 4;
            return (CavernPillarSymbol)PillarFaces[rightToLeftIndex];
        }

        public int FindNearestPillarIndex(float worldX, float worldZ, float maxDistance = 3.2f)
        {
            int best = -1;
            float bestDist = maxDistance;
            for (int i = 0; i < 4; i++)
            {
                float d = Dist2D(worldX, worldZ, PillarWorldX[i], PillarWorldZ[i]);
                if (d <= bestDist)
                {
                    bestDist = d;
                    best = i;
                }
            }
            return best;
        }

        public bool IsNearPuzzleConfirmPedestal(float worldX, float worldZ, float maxDistance = 3.0f)
        {
            return Dist2D(worldX, worldZ, Map2ConfirmPedestalX, Map2ConfirmPedestalZ) <= maxDistance;
        }

        public bool IsPillarCombinationCorrect()
        {
            if (PillarFaces == null || PillarFaces.Length != 4)
                return false;

            for (int i = 0; i < 4; i++)
            {
                if ((CavernPillarSymbol)PillarFaces[i] != SolutionRightToLeft[i])
                    return false;
            }
            return true;
        }

        /// <summary>
        /// Valida a ordem exata dos 4 pilares iniciando DA DIREITA PARA A ESQUERDA.
        /// - Se acertar: materializa a ponte sobre o abismo.
        /// - Se errar: dispara emboscada de Monstros de Pedra caindo do teto da caverna!
        /// </summary>
        public bool TryActivatePillarSeal(out bool triggeredStoneAmbush)
        {
            triggeredStoneAmbush = false;
            if (CurrentMap != Chapter01MapId.Map2_KharDunCavern)
                return false;

            if (PillarPuzzleSolved)
                return true;

            if (IsPillarCombinationCorrect())
            {
                PillarPuzzleSolved = true;
                LightBridgeMaterialized = true;
                Beat = Chapter01StoryBeat.Map2_BridgeMaterialized;
                return true;
            }

            WrongPuzzleAttempts++;
            triggeredStoneAmbush = true;
            Beat = Chapter01StoryBeat.Map2_StoneAmbushBattle;
            return false;
        }

        public void CompleteStoneAmbushBattle()
        {
            StoneAmbushesCleared++;
            if (!PillarPuzzleSolved)
                Beat = Chapter01StoryBeat.Map2_CavernExploreAndPuzzle;
        }

        public bool CollectFragment1Crystal()
        {
            if (CurrentMap != Chapter01MapId.Map2_KharDunCavern || !LightBridgeMaterialized || Fragment1Collected)
                return false;

            Fragment1Collected = true;
            Beat = Chapter01StoryBeat.Map2_Fragment1Collected;
            return true;
        }

        /// <summary>
        /// Clampa a posição do jogador respeitando paredes do cânion (Mapa 1) e o abismo sem ponte (Mapa 2).
        /// </summary>
        public void ClampPositionForActiveMap(ref float worldX, ref float worldZ)
        {
            if (CurrentMap == Chapter01MapId.Map1_KharDunSurface)
            {
                worldX = Math.Max(-9.5f, Math.Min(9.5f, worldX));
                worldZ = Math.Max(-26.5f, Math.Min(26.2f, worldZ));
            }
            else if (CurrentMap == Chapter01MapId.Map2_KharDunCavern)
            {
                worldZ = Math.Max(-22.5f, Math.Min(27.2f, worldZ));

                // Escadaria estreita
                if (worldZ < -10.5f)
                {
                    worldX = Math.Max(-2.9f, Math.Min(2.9f, worldX));
                    return;
                }

                // Abismo entre a clareira e o altar do cristal
                if (!LightBridgeMaterialized && worldZ > Map2ChasmSouthEdgeZ)
                {
                    worldZ = Map2ChasmSouthEdgeZ;
                }
                else if (LightBridgeMaterialized && worldZ > Map2ChasmSouthEdgeZ && worldZ < Map2ChasmNorthEdgeZ)
                {
                    // Sobre a ponte de luz
                    worldX = Math.Max(-Map2BridgeHalfWidth, Math.Min(Map2BridgeHalfWidth, worldX));
                    return;
                }

                // Ilha do Altar do Cristal
                if (worldZ >= Map2ChasmNorthEdgeZ)
                {
                    worldX = Math.Max(-4.8f, Math.Min(4.8f, worldX));
                }
                else
                {
                    // Clareira redonda (raio caminhável 9.4m)
                    float r = (float)Math.Sqrt(worldX * worldX + worldZ * worldZ);
                    if (r > 9.4f)
                    {
                        float s = 9.4f / r;
                        worldX *= s;
                        worldZ *= s;
                    }
                }
            }
        }

        /// <summary>
        /// Altura exata do piso (incluindo a escadaria descendente do Mapa 2).
        /// </summary>
        public float SampleFloorY(float worldX, float worldZ)
        {
            if (CurrentMap == Chapter01MapId.Map2_KharDunCavern && worldZ < -10.5f)
            {
                float t = Math.Max(0f, Math.Min(1f, (-10.5f - worldZ) / 12.0f));
                return BaseFloorY + t * 2.35f;
            }
            return BaseFloorY;
        }

        public string GetCurrentObjectiveBanner() => GetCurrentObjectiveBanner(english: false);

        public string GetCurrentObjectiveBanner(bool english)
        {
            switch (Beat)
            {
                case Chapter01StoryBeat.IntroCrashDialogue:
                    return english
                        ? "CH. I (MAP 1) · Exit the crashed ship (Press Space/Enter to advance dialogue)"
                        : "CAP. I (MAPA 1) · Saia da nave acidentada (Aperte Espaço/Enter para avançar o diálogo)";
                case Chapter01StoryBeat.Map1_ExploreToBattle1:
                    return english
                        ? "CH. I (MAP 1) · Follow the wreckage trail North to the scout group (Tutorial — Level 2)"
                        : "CAP. I (MAPA 1) · Siga pela trilha de destroços ao Norte até o grupo de batedores (Tutorial — Nível 2)";
                case Chapter01StoryBeat.Map1_Battle1_WeakScouts:
                    return english
                        ? "CH. I · 1ST BATTLE (TUTORIAL): Defeat the 3 Weak Scouts to reach Level 2!"
                        : "CAP. I · 1ª BATALHA (TUTORIAL): Derrote os 3 Batedores Fracos para subir ao Nível 2!";
                case Chapter01StoryBeat.Map1_ExploreToBattle2:
                    return english
                        ? "CH. I (MAP 1) · Push further North — 4 stronger scouts block the pass!"
                        : "CAP. I (MAPA 1) · Avance mais ao Norte na trilha — 4 batedores muito mais fortes bloqueiam a passagem!";
                case Chapter01StoryBeat.Map1_Battle2_StrongScouts:
                    return english
                        ? "CH. I · 2ND BATTLE: Defeat the 4 Strong Scouts of the horde to reach Level 3!"
                        : "CAP. I · 2ª BATALHA: Derrote os 4 Batedores Fortes da horda para subir ao Nível 3!";
                case Chapter01StoryBeat.Map1_ApproachCaveGate:
                    return english
                        ? "CH. I (MAP 1) · Proceed to the Cave Entrance North where Valerius Korr awaits"
                        : "CAP. I (MAPA 1) · Siga até a Entrada da Caverna ao Norte onde Valerius Korr aguarda";
                case Chapter01StoryBeat.Map1_ValeriusKorrEncounter:
                    return CaveEntranceUnlocked
                        ? (english
                            ? "CH. I (MAP 1) · Valerius Korr joined the party! Cross the Cave Portal to MAP 2"
                            : "CAP. I (MAPA 1) · Valerius Korr entrou no grupo! Atravesse o Portal da Caverna para o MAPA 2")
                        : (english
                            ? "CH. I · Encounter with Valerius Korr (Press Space/Enter to advance dialogue)"
                            : "CAP. I · Encontro com Valerius Korr (Aperte Espaço/Enter para avançar o diálogo)");
                case Chapter01StoryBeat.Map2_CavernExploreAndPuzzle:
                    if (WrongPuzzleAttempts >= 2)
                        return english
                            ? "CH. I (MAP 2 — CAVERN) · Hint unlocked (2 errors): align the 4 Pillars in order [C · ◇ · ^^ · C*]!"
                            : "CAP. I (MAPA 2 — CAVERNA) · Pista revelada (2 erros): ative os 4 Pilares na ordem [C · ◇ · ^^ · C*] para desbloquear o caminho!";
                    return english
                        ? "CH. I (MAP 2 — CAVERN) · Read the floor inscription tablet and align the 4 Pillars according to the ancient symbols."
                        : "CAP. I (MAPA 2 — CAVERNA) · Leia a Placa no chão e alinhe os 4 Pilares conforme os símbolos antigos gravados na clareira.";
                case Chapter01StoryBeat.Map2_StoneAmbushBattle:
                    return english
                        ? "CH. I (MAP 2) · WRONG ORDER! Defeat the Stone Monsters that dropped from the ceiling!"
                        : "CAP. I (MAPA 2) · ORDEM ERRADA! Derrote os Monstros de Pedra que caíram do teto!";
                case Chapter01StoryBeat.Map2_BridgeMaterialized:
                    return english
                        ? "CH. I (MAP 2) · THE LIGHT BRIDGE OPENED! Cross the chasm and claim Fragment 1 (Crystal of Matter)!"
                        : "CAP. I (MAPA 2) · A PONTE DE LUZ SE ABRIU! Atravesse o abismo e pegue o Fragmento 1 (Cristal da Matéria)!";
                case Chapter01StoryBeat.Map2_Fragment1Collected:
                    return english
                        ? "CH. I COMPLETE! Fragment 1 (Crystal of Matter) claimed and Valerius Korr joined your crew!"
                        : "CAP. I CONCLUÍDO! Fragmento 1 (Cristal da Matéria) coletado e Valerius Korr unido à tripulação!";
                default:
                    return english
                        ? "Chapter I — Khar-Dûn ready to begin."
                        : "Capítulo I — Khar-Dûn pronto para iniciar.";
            }
        }

        public static string GetSymbolGlyph(CavernPillarSymbol sym)
        {
            switch (sym)
            {
                case CavernPillarSymbol.ArcC: return "C";
                case CavernPillarSymbol.DiamondPrism: return "◇";
                case CavernPillarSymbol.DestinyArrow: return "^^";
                case CavernPillarSymbol.JaggedC: return "C*";
                default: return "?";
            }
        }

        public static string GetSymbolLabel(CavernPillarSymbol sym)
        {
            switch (sym)
            {
                case CavernPillarSymbol.ArcC: return "C (Lua Crescente)";
                case CavernPillarSymbol.DiamondPrism: return "◇ (Prisma)";
                case CavernPillarSymbol.DestinyArrow: return "^^ (Dupla Seta)";
                case CavernPillarSymbol.JaggedC: return "C* (C Espinhoso)";
                default: return "?";
            }
        }

        private static float Dist2D(float ax, float az, float bx, float bz)
        {
            float dx = ax - bx;
            float dz = az - bz;
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }
    }
}
