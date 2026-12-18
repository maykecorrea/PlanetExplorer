using System.Collections.Generic;
using UnityEngine;

namespace PlanetDiscover.Presentation.Dream
{
    /// <summary>Volume de gravidade estranha (coluna que levanta, campo de queda lenta).</summary>
    public struct DreamGravityZone
    {
        public Vector3 Center;      // base da coluna / centro do campo
        public float Radius;
        public float Height;
        public bool Lift;           // true: sobe até Center.y + Height; false: queda lenta
    }

    /// <summary>Interativo genérico do sonho (baú, casulo…).</summary>
    public sealed class DreamInteractable
    {
        public Transform T;
        public float Radius = 2.6f;
        public string PromptPt, PromptEn;
        public System.Action OnUse;
        public bool Consumed;
    }

    public enum DreamInteractableKind
    {
        Chest = 0,
        AbyssChest = 1,
        Cocoon = 2,
        TalkingVase = 3,
        LooseDoor = 4,
        EndlessArch = 5,
        RandomPortal = 6,
        FakeWall = 7
    }

    /// <summary>Marcador oficial <see cref="IWorldInteractable"/> dos interagíveis/portais do Mundo dos Sonhos.</summary>
    public sealed class DreamInteractableStation : MonoBehaviour, IWorldInteractable
    {
        public string StationId = "";
        public DreamInteractableKind Kind;
        public float SearchRadiusMeters = 2.4f;
        public float VisualSearchRadiusMeters => Mathf.Max(0.8f, SearchRadiusMeters);
    }

    /// <summary>Portal "aleatório": instável (salta entre âncoras) até o Anel Lúcido estabilizá-lo.</summary>
    public sealed class DreamRandomPortal
    {
        public SurrealTeleporter Teleporter;
        public Transform Visual;
        public List<Vector3> Anchors = new List<Vector3>();
        public List<Transform> Destinations = new List<Transform>();
        public int AnchorIndex;
        public float HopTimer;
        public bool Stabilized;
        public TextMesh Label;
    }

    /// <summary>Tudo o que o construtor gerou e o controlador precisa enxergar.</summary>
    public sealed class DreamWorld
    {
        public Transform Root, StaticRoot, DynamicRoot;
        public Vector3 HeroSpawn, PartnerSpawn;
        public float HeroSpawnYaw;
        public readonly List<Transform> RegionAnchors = new List<Transform>();   // 6 regiões (destinos de teleporte)
        public readonly List<SurrealTeleporter> Teleporters = new List<SurrealTeleporter>();
        public readonly List<DreamInteractable> Interactables = new List<DreamInteractable>();
        public readonly List<DreamRandomPortal> RandomPortals = new List<DreamRandomPortal>();
        public readonly List<DreamGravityZone> GravityZones = new List<DreamGravityZone>();
        public readonly List<GameObject> HiddenBridges = new List<GameObject>();    // reveladas pelo Anel (Lúcido) / visíveis no Pesadelo
        public readonly List<GameObject> FissureObjects = new List<GameObject>();   // 6º cristal + Pesadelo
        public readonly List<GameObject> BrightHallFloors = new List<GameObject>(); // viram abismo no Pesadelo
        public readonly List<GameObject> AbyssOnly = new List<GameObject>();        // pilares + baús raros só no Pesadelo
        public readonly List<GameObject> CalmOnly = new List<GameObject>();         // somem no Pesadelo (vaso, flores…)
        public readonly List<Vector3> EchoSpawns = new List<Vector3>();
        public readonly List<Light> Lights = new List<Light>();
        public readonly List<Transform> Spinners = new List<Transform>();          // giram devagar (decoração viva)
        public readonly List<Vector3> SpinnerAxes = new List<Vector3>();
        public readonly List<float> SpinnerSpeeds = new List<float>();
        public readonly List<Transform> Bobbers = new List<Transform>();           // flutuam (seno)
        public readonly List<Vector3> BobberBase = new List<Vector3>();
        public readonly List<Renderer> FogLayers = new List<Renderer>();
        public readonly List<GameObject> GodRays = new List<GameObject>();
        public ParticleSystem Dust, Dust2;
        public Transform Whale;
        public Light Moon;
        public Material Sky;
        public Material WaterMaterial;
        public Vector3 MirrorLakeCenter;
        public float MirrorLakeRadius;
        public float KillY = -70f;
        public readonly List<string> Log = new List<string>();
    }
}
