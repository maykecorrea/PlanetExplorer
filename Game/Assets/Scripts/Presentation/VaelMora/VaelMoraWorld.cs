using System.Collections.Generic;
using PlanetDiscover.Core.VaelMora;
using UnityEngine;

namespace PlanetDiscover.Presentation.VaelMora
{
    public enum VmInteractKind
    {
        Scanner, Rest, CyanCrystal, Inscription, PrismRotate, Chest, TreeTalk, AcidPocket, SerpentAltar, DivePoint,
        KeySocket, GateEnter, TempleChain, TemplePrism, TempleLock3, AbyssAnchor, AbyssChest, SlimeCrystal, AureliaEncounter,
        BoardLandingShip, ArenaVictoryReturn, Checkpoint
    }

    public sealed class VaelMoraInteractable : MonoBehaviour, IWorldInteractable
    {
        public string Id;
        public VmInteractKind Kind;
        public int Index;
        public float Radius = 3f;
        public bool Consumed;

        public float VisualSearchRadiusMeters =>
            Kind == VmInteractKind.GateEnter
            || Kind == VmInteractKind.DivePoint
            || Kind == VmInteractKind.ArenaVictoryReturn
            || Kind == VmInteractKind.BoardLandingShip
                ? InteractableVisualGuard.PassageSearchRadiusMeters
                : Mathf.Clamp(Radius, InteractableVisualGuard.DefaultSearchRadiusMeters, InteractableVisualGuard.PassageSearchRadiusMeters);
    }

    public enum VmMobSpawnKind { Surface, Abyss, SerpentCavern }

    public sealed class VaelMoraMobSpawn : MonoBehaviour
    {
        public VaelMoraMobKind Kind;
        public VmMobSpawnKind Where;
        public string Id;
        /// <summary>Bônus de nível por profundidade no mapa (+0..+3) — quanto mais fundo no mapa/caverna, maior o nível.</summary>
        public int DepthLevelBonus;
        /// <summary>Ronda em coordenadas do mundo (y é reprojetado no chão em runtime). Vazio = parado até ver o herói.</summary>
        public Vector3[] Patrol = new Vector3[0];
    }

    /// <summary>Referências do mundo gerado (preenchidas pelo VaelMoraWorldBuilder).</summary>
    public sealed class VaelMoraWorld : MonoBehaviour
    {
        public Transform Root, SurfaceRoot, TempleRoot, LayerPassado, LayerPresente, LabyrinthRoot, BossChamberRoot, GuardianArenaRoot;
        public Transform SerpentRoot, GateRoot, GiantTree, CosmicSlime, EastBridge, TempleDome, PendulumCore, TempleChain, TempleBarrier;
        public Transform StatueStanding, StatueFallen;
        public readonly List<LineRenderer> GoldenLinesTree = new List<LineRenderer>();
        public readonly List<LineRenderer> GoldenLinesSerpent = new List<LineRenderer>();
        public readonly List<LineRenderer> GoldenLinesSlime = new List<LineRenderer>();
        public readonly List<Renderer> KeySocketGlows = new List<Renderer>();
        public readonly List<GameObject> HiddenRouteVisuals = new List<GameObject>();
        public readonly List<Renderer> AcidPocketRenderers = new List<Renderer>();
        public readonly List<Transform> SlimeChamberCrystals = new List<Transform>();
        public readonly List<Transform> RuinsPrisms = new List<Transform>();
        public readonly List<GameObject> AbyssWallPieces = new List<GameObject>();
        public GameObject AbyssSecretFog;
        /// <summary>Silhueta/núcleo cristalino do Rei Glob Titã 12x ao fundo da câmara 2.5D (ativo apenas na Forma 2).</summary>
        public GameObject GlobTitanBackdrop;
        /// <summary>AABBs de colisão por camada do templo (para o anti-travamento do TimeShift; inativos não têm bounds).</summary>
        public readonly List<Bounds> PastSolids = new List<Bounds>();
        public readonly List<Bounds> PresentSolids = new List<Bounds>();
        public readonly List<Bounds> PastFloors = new List<Bounds>();
        public readonly List<Bounds> PresentFloors = new List<Bounds>();
        public Light TempleSunbeam;
        public Vector3 LabyrinthOrigin;
        public Vector3 BossChamberCenter;
        public Vector3 GuardianArenaCenter;
        public readonly List<Transform> ArenaPillars = new List<Transform>();
        public readonly List<Transform> ArenaRootCovers = new List<Transform>();
        public Transform CrystalGuardian, CrystalGuardianShield;
        /// <summary>Barreira da entrada da arena (ativa = selada) e checkpoint do vestíbulo (fora da câmara).</summary>
        public Transform ArenaBarrier, ArenaCheckpoint;
        /// <summary>Checkpoint 3D (Monólito Cósmico) instalado dentro da casa hexagonal nas Ruínas Afundadas (307, 250).</summary>
        public Transform RuinsHouseCheckpoint;
        public CheckpointMonolithVisual RuinsHouseCheckpointVisual;
        /// <summary>Portal dourado de extração + pedestal do Cristal da Chama Solar (ativo após derrotar Vael).</summary>
        public Transform ArenaVictoryReturnPortal;
        /// <summary>Ganchos da arena final para o boss (anéis da mandala, nichos, paleta do chão, céu).</summary>
        public VaelArenaRig ArenaRig;
        public readonly List<string> PlaceholderLog = new List<string>();
    }
}
