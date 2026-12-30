using System.Collections.Generic;
using PlanetDiscover.Core.Cosmos;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Míssil 3D Real (<c>space_cosmic_missile.fbx</c>) com Cauda de Cometa GPU de 4 Camadas AAA
    /// + Minas Cósmicas Flutuantes (<c>space_proximity_mine_a/b.fbx</c>) com detonação por
    /// aproximação ou detonação remota [H] e explosão orgânica cromática
    /// (Vermelho -> Verde -> Roxo -> Roxo Escuro -> Preto Pequeno -> Sumiço).
    /// </summary>
    public sealed partial class SpaceFlightWorld3DController
    {
        public const string CosmicMissileModelResource = "Models/SpaceCombat/space_cosmic_missile";
        public const string CosmicMineAModelResource = "Models/SpaceCombat/space_proximity_mine_a";
        public const string CosmicMineBModelResource = "Models/SpaceCombat/space_proximity_mine_b";
        public const string MissilePlumeShaderResource = "Shaders/VFX/VFX_MissileCometPlume";
        public const string MissileFlameTexResource = "Textures/VFX/vfx_missile_comet_flame";
        public const string MineExplosionShaderResource = "Shaders/VFX/VFX_CosmicMineExplosion";
        public const string MineSkillIconResource = "Textures/UI/SpaceCombat/skill_space_cosmic_mine";
        public const string MineOverlayUssResource = "UI/SpaceMineExplosionOverlay";
        private const string MineDeploySfxResource = "Audio/SFX/mystic_general/gen_space_skill_cast";
        private const string MineAlertSfxResource = "Audio/SFX/mystic_general/gen_ui_error_soft";
        private const string MineExplodeCosmicSfxResource = "Audio/SFX/skills/sfx_skills_area_cosmic_01";
        private const string MineExplodeBoomSfxResource = "Audio/SFX/boss/sfx_boss_crab_orb_explode_01";
        private const float MineAlertSfxCooldownSeconds = 0.55f;
        private const float MineExplodeSfxCooldownSeconds = 0.14f;
        private const int MineExplodeMaxVoices = 2;
        private const float MineSfxMaxAudibleDistance = 1400f;
        private const float MineMagneticPullMaxSpeed = 22f;

        public const int MaxActiveCosmicMines = SpaceWeaponChargeBank.MineMaxConsecutiveShots; // 7 minas = 100% carga
        public const int MaxTotalActiveCosmicMines = 14;
        public const float CosmicMineArmDelay = SpaceCosmicMineRules.ArmDelay;
        public const float CosmicMineWarningRadius = SpaceCosmicMineRules.WarningRadius;
        public const float CosmicMineTriggerRadius = SpaceCosmicMineRules.TriggerRadius;
        public const float CosmicMineBlastRadius = SpaceCosmicMineRules.BlastRadius;
        public const float CosmicMineLifetime = SpaceCosmicMineRules.Lifetime;

        /// <summary>
        /// Distância mínima de segurança entre a Mina Cósmica e a Nave-Mãe para a detonação automática por proximidade.
        /// Antes desta trava, a mina (ejetada a ~5 m da popa) detonava assim que uma guardiã entrava no raio de 22 m
        /// (elas orbitam a ~25 m do jogador) e a bola de fogo cromática de 49 m de diâmetro engolia a própria nave,
        /// parecendo que a nave do jogador explodia mesmo com Casco cheio.
        /// </summary>
        public const float CosmicMinePlayerSafeRadius = SpaceCosmicMineRules.PlayerSafeRadius;
        /// <summary>Velocidade de ejeção para trás: a mina ultrapassa o raio de segurança de 16 m em ~0,55 s (amortecimento 1,25/s).</summary>
        public const float CosmicMineEjectSpeed = SpaceCosmicMineRules.EjectSpeed;
        /// <summary>Folga visual mínima (m) entre a casca externa da explosão e o casco da nave do jogador.</summary>
        public const float CosmicMineVisualPlayerClearance = SpaceCosmicMineRules.VisualPlayerClearance;
        public const float CosmicMineVisualMinRadius = SpaceCosmicMineRules.VisualMinRadius;
        public const float CosmicMineVisualMaxRadius = SpaceCosmicMineRules.VisualMaxRadius;
        /// <summary>A casca externa da explosão cresce até 1,24× o núcleo (ver TickCosmicMinesAndExplosions).</summary>
        public const float CosmicMineVisualOuterShellFactor = SpaceCosmicMineRules.VisualOuterShellFactor;

        /// <summary>
        /// Regra pura: a mina só detona sozinha por proximidade se estiver armada, com inimigo dentro do raio de gatilho
        /// e com a Nave-Mãe fora do raio de segurança. Minas e skills do jogador nunca causam dano à própria nave.
        /// </summary>
        public static bool ShouldMineProximityDetonate(bool isArmed, float nearestEnemyDistance, float playerDistance) =>
            SpaceCosmicMineRules.ShouldMineProximityDetonate(isArmed, nearestEnemyDistance, playerDistance);

        /// <summary>
        /// Raio visual da bola de fogo cromática limitado para a casca externa nunca envolver a nave do jogador
        /// (evita o falso "a nave explodiu" quando a mina detona perto da popa). O dano em área nos inimigos não muda.
        /// </summary>
        public static float ComputeMineBlastVisualRadius(float playerDistance) =>
            SpaceCosmicMineRules.ComputeMineBlastVisualRadius(playerDistance);

        private sealed class ActiveCosmicMine
        {
            public GameObject Go;
            public Transform VisualRoot;
            public LineRenderer RadarRing;
            public Light BeaconLight;
            public Vector3 Velocity;
            public float Age;
            public float LifeRemaining;
            public float ArmDelay;
            public float BlastRadius;
            public float Damage;
            public float SpinSeed;
            public bool CountsTowardPlayerCap;
            public bool IsArmed;
            public bool InProximityAlert;
            public bool PendingRemoteDetonate;
            public float RemoteDetonateDelay;
        }

        private sealed class ActiveMineExplosion
        {
            public GameObject Root;
            public Transform CoreSphere;
            public Transform OuterShell;
            public Renderer CoreRenderer;
            public Renderer OuterRenderer;
            public Renderer ParticleRenderer;
            public Material CoreMat;
            public Material OuterMat;
            public float CoreBaseAlpha;
            public float OuterBaseAlpha;
            public Light BlastLight;
            public Vector3 WorldPos;
            public float Age;
            public float Duration;
            public float MaxRadius;
            public bool SpawnedGreenWave;
            public bool SpawnedPurpleWave;
        }

        private readonly List<ActiveCosmicMine> _activeCosmicMines = new List<ActiveCosmicMine>(4);
        private readonly List<ActiveMineExplosion> _activeMineExplosions = new List<ActiveMineExplosion>(6);
        private int _cosmicMineVariantCounter;

        private GameObject _cachedMissilePrefab;
        private GameObject _cachedMineAPrefab;
        private GameObject _cachedMineBPrefab;
        private bool _loadedSpaceOrdnancePrefabs;
        private Mesh _missileCrossedPlumeMesh;
        private Material _missileCrossedPlumeMat;
        private Mesh _missileAfterburnerRingMesh;
        private Material _missileAfterburnerRingMat;
        private Material _cometDarkSmokeMat;
        private Material _mineBlastParticleMat;
        private Texture2D _mineBlastSoftTex;
        private Mesh _mineExplosionSphereMesh;
        private AudioSource _mineAudioSrc;
        private readonly AudioSource[] _mineExplodeVoices = new AudioSource[MineExplodeMaxVoices];
        private int _mineExplodeVoiceCursor;
        private float _lastMineExplodeSfxTime = -99f;
        private bool _mineClipsLoaded;
        private AudioClip _mineDeployClip;
        private AudioClip _mineAlertClip;
        private AudioClip _mineExplodeCosmicClip;
        private AudioClip _mineExplodeBoomClip;
        private float _mineAlertSfxCooldown;

        public int ActiveCosmicMineCount => _activeCosmicMines.Count;
        public int PlayerCapMineCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < _activeCosmicMines.Count; i++)
                {
                    if (_activeCosmicMines[i].CountsTowardPlayerCap) count++;
                }
                return count;
            }
        }
        public bool AnyCosmicMineInProximityAlert { get; private set; }
        public bool HasActiveMineExplosion => _activeMineExplosions.Count > 0;
        public float LatestMineExplosionProgress01 { get; private set; }
        public Vector3 LatestMineExplosionWorldPos { get; private set; }
        public string LastMineExplosionBannerText { get; private set; } = "";
        public float LastMineExplosionBannerTimer { get; private set; }

        private readonly Dictionary<string, Material> _cosmicOrdnanceMatCache = new Dictionary<string, Material>(12);

        public bool TryGetAnyAliveEnemyWorldPosition(out Vector3 worldPos)
        {
            if (_lockedEnemy != null && _lockedEnemy.IsAlive && _lockedEnemy.Root != null)
            {
                worldPos = _lockedEnemy.Root.position;
                return true;
            }
            Transform smLock = TryGetSpaceMonsterLockTransform();
            if (smLock != null)
            {
                worldPos = smLock.position;
                return true;
            }
            for (int i = 0; i < _enemyGuards.Count; i++)
            {
                var g = _enemyGuards[i];
                if (g != null && g.IsAlive && g.Root != null)
                {
                    worldPos = g.Root.position;
                    return true;
                }
            }
            for (int i = 0; i < _spaceMonsters.Count; i++)
            {
                var m = _spaceMonsters[i];
                if (m != null && m.IsAlive && m.Root != null)
                {
                    worldPos = m.Root.position;
                    return true;
                }
            }
            if (_shipRoot != null && TryFindNearestHostileFleetWorldPos(_shipRoot.transform.position, 2500f, out worldPos))
                return true;
            worldPos = Vector3.zero;
            return false;
        }

        private void EnsureSpaceOrdnanceAssets()
        {
            if (!_loadedSpaceOrdnancePrefabs)
            {
                _loadedSpaceOrdnancePrefabs = true;
                _cachedMissilePrefab = Resources.Load<GameObject>(CosmicMissileModelResource);
                _cachedMineAPrefab = Resources.Load<GameObject>(CosmicMineAModelResource);
                _cachedMineBPrefab = Resources.Load<GameObject>(CosmicMineBModelResource);
            }

            if (_missileCrossedPlumeMesh == null)
                _missileCrossedPlumeMesh = BuildCrossedPlumePlanesMesh("MissileCrossedPlumeMesh", length: 6.4f, width: 1.48f);

            if (_missileAfterburnerRingMesh == null)
                _missileAfterburnerRingMesh = BuildCenteredQuadMesh("MissileAfterburnerRingMesh");

            if (_missileCrossedPlumeMat == null)
            {
                var plumeSh = Resources.Load<Shader>(MissilePlumeShaderResource)
                           ?? Shader.Find("PlanetDiscover/VFX/MissileCometPlume")
                           ?? Resources.Load<Shader>("Shaders/VFX/VFX_SpaceCosmicParticle")
                           ?? Shader.Find("Sprites/Default");
                var flameTex = Resources.Load<Texture2D>(MissileFlameTexResource) ?? CreateSoftSpaceDustTexture();
                var noiseTex = Resources.Load<Texture2D>("Textures/VFX/vfx_03b_fluid_wisps") ?? flameTex;
                _missileCrossedPlumeMat = new Material(plumeSh) { name = "Mat_MissileCometCrossedPlume" };
                if (_missileCrossedPlumeMat.HasProperty("_MainTex")) _missileCrossedPlumeMat.SetTexture("_MainTex", flameTex);
                if (_missileCrossedPlumeMat.HasProperty("_BaseMap")) _missileCrossedPlumeMat.SetTexture("_BaseMap", flameTex);
                if (_missileCrossedPlumeMat.HasProperty("_NoiseTex")) _missileCrossedPlumeMat.SetTexture("_NoiseTex", noiseTex);
                if (_missileCrossedPlumeMat.HasProperty("_CoreTint")) _missileCrossedPlumeMat.SetColor("_CoreTint", new Color(0.42f, 2.38f, 3.45f, 1f));
                if (_missileCrossedPlumeMat.HasProperty("_FireTint")) _missileCrossedPlumeMat.SetColor("_FireTint", new Color(2.90f, 1.72f, 0.52f, 1f));
                if (_missileCrossedPlumeMat.HasProperty("_TailTint")) _missileCrossedPlumeMat.SetColor("_TailTint", new Color(0.36f, 0.86f, 2.65f, 1f));
                if (_missileCrossedPlumeMat.HasProperty("_Intensity")) _missileCrossedPlumeMat.SetFloat("_Intensity", 1.95f);
                if (_missileCrossedPlumeMat.HasProperty("_IgnitionBoost")) _missileCrossedPlumeMat.SetFloat("_IgnitionBoost", 0.15f);
                if (_missileCrossedPlumeMat.HasProperty("_ScrollSpeed")) _missileCrossedPlumeMat.SetFloat("_ScrollSpeed", 5.4f);
                if (_missileCrossedPlumeMat.HasProperty("_FlickerAmp")) _missileCrossedPlumeMat.SetFloat("_FlickerAmp", 0.16f);
            }

            if (_missileAfterburnerRingMat == null)
            {
                var cosmicSh = Resources.Load<Shader>("Shaders/VFX/VFX_SpaceCosmicParticle")
                            ?? Shader.Find("PlanetDiscover/VFX/SpaceCosmicParticle");
                if (cosmicSh != null)
                {
                    _missileAfterburnerRingMat = new Material(cosmicSh) { name = "Mat_MissileAfterburnerMachRing" };
                    _missileAfterburnerRingMat.SetFloat("_Mode", 3f); // BokehRing
                    _missileAfterburnerRingMat.SetFloat("_UseTex", 0f);
                    _missileAfterburnerRingMat.SetFloat("_CoreBoost", 1.85f);
                    _missileAfterburnerRingMat.SetColor("_TintColor", new Color(0.38f, 0.96f, 1.00f, 0.88f));
                    _missileAfterburnerRingMat.renderQueue = (int)RenderQueue.Transparent + 26;
                }
            }

            if (_cometDarkSmokeMat == null)
            {
                // Elimina o antigo cone marrom opaco: usa VFX_SpaceCosmicParticle Mode 2 (PlasmaRibbon)
                // como esteira ionizada safira-violeta translúcida (zero bordas retangulares ou poligonais!)
                var cosmicSh = Resources.Load<Shader>("Shaders/VFX/VFX_SpaceCosmicParticle")
                            ?? Shader.Find("PlanetDiscover/VFX/SpaceCosmicParticle");
                if (cosmicSh != null)
                {
                    _cometDarkSmokeMat = new Material(cosmicSh) { name = "Mat_MissileIonWakeRibbon" };
                    _cometDarkSmokeMat.SetFloat("_Mode", 2f); // Flowing Dual-Core Plasma Ribbon
                    _cometDarkSmokeMat.SetFloat("_UseTex", 0f);
                    _cometDarkSmokeMat.SetFloat("_CoreBoost", 1.18f);
                    _cometDarkSmokeMat.SetFloat("_FlowSpeed", 4.8f);
                    _cometDarkSmokeMat.SetFloat("_Softness", 2.4f);
                    _cometDarkSmokeMat.SetColor("_TintColor", new Color(0.32f, 0.62f, 1.00f, 0.36f));
                    _cometDarkSmokeMat.renderQueue = (int)RenderQueue.Transparent + 18;
                }
                else
                {
                    var sh = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                          ?? Shader.Find("Sprites/Default");
                    _cometDarkSmokeMat = new Material(sh) { name = "Mat_MissileIonWakeRibbonFallback" };
                    var softTex = CreateSoftSpaceDustTexture();
                    _cometDarkSmokeMat.mainTexture = softTex;
                    if (_cometDarkSmokeMat.HasProperty("_BaseMap")) _cometDarkSmokeMat.SetTexture("_BaseMap", softTex);
                    if (_cometDarkSmokeMat.HasProperty("_BaseColor")) _cometDarkSmokeMat.SetColor("_BaseColor", new Color(0.30f, 0.58f, 1.00f, 0.25f));
                    if (_cometDarkSmokeMat.HasProperty("_Surface")) _cometDarkSmokeMat.SetFloat("_Surface", 1f);
                    if (_cometDarkSmokeMat.HasProperty("_Blend")) _cometDarkSmokeMat.SetFloat("_Blend", 2f);
                    _cometDarkSmokeMat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                    _cometDarkSmokeMat.SetInt("_DstBlend", (int)BlendMode.One);
                    _cometDarkSmokeMat.SetInt("_ZWrite", 0);
                    _cometDarkSmokeMat.SetOverrideTag("RenderType", "Transparent");
                    _cometDarkSmokeMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                    _cometDarkSmokeMat.EnableKeyword("_BLENDMODE_ADD");
                    _cometDarkSmokeMat.DisableKeyword("_ALPHATEST_ON");
                    _cometDarkSmokeMat.renderQueue = (int)RenderQueue.Transparent + 18;
                }
            }

            if (_mineExplosionSphereMesh == null)
                _mineExplosionSphereMesh = BuildSmoothStarSphereMesh("CosmicMineExplosionSphereMesh", lonSegs: 40, latSegs: 28);

            EnsureMineBlastParticleMaterial();
        }

        private void EnsureMineBlastParticleMaterial()
        {
            if (_mineBlastSoftTex == null)
            {
                const int size = 64;
                var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
                {
                    name = "MineBlastSoftSmokeTex",
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Bilinear
                };
                float half = (size - 1) * 0.5f;
                for (int y = 0; y < size; y++)
                {
                    for (int x = 0; x < size; x++)
                    {
                        float dx = (x - half) / half;
                        float dy = (y - half) / half;
                        float r = Mathf.Sqrt(dx * dx + dy * dy);
                        if (r >= 1f)
                        {
                            tex.SetPixel(x, y, Color.clear);
                            continue;
                        }
                        float falloff = 1f - r;
                        float alpha = falloff * falloff * (0.72f + 0.28f * falloff);
                        tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(alpha)));
                    }
                }
                tex.Apply(false, false);
                _mineBlastSoftTex = tex;
            }

            if (_mineBlastParticleMat == null)
            {
                var sh = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                      ?? Shader.Find("Sprites/Default");
                if (sh == null) return;
                var mat = new Material(sh) { name = "Mat_MineExplosionAlphaParticles" };
                mat.mainTexture = _mineBlastSoftTex;
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", _mineBlastSoftTex);
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
                if (mat.HasProperty("_Color")) mat.SetColor("_Color", Color.white);
                if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
                if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);
                if (mat.HasProperty("_BlendOp")) mat.SetFloat("_BlendOp", 0f);
                if (mat.HasProperty("_SrcBlend")) mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                if (mat.HasProperty("_DstBlend")) mat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                if (mat.HasProperty("_SrcBlendAlpha")) mat.SetInt("_SrcBlendAlpha", (int)BlendMode.One);
                if (mat.HasProperty("_DstBlendAlpha")) mat.SetInt("_DstBlendAlpha", (int)BlendMode.OneMinusSrcAlpha);
                if (mat.HasProperty("_ZWrite")) mat.SetInt("_ZWrite", 0);
                mat.SetOverrideTag("RenderType", "Transparent");
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.DisableKeyword("_BLENDMODE_ADD");
                mat.DisableKeyword("_BLENDMODE_PREMULTIPLY");
                mat.DisableKeyword("_BLENDMODE_MULTIPLY");
                mat.DisableKeyword("_ALPHATEST_ON");
                mat.renderQueue = (int)RenderQueue.Transparent + 38;
                _mineBlastParticleMat = mat;
            }
        }

        private void EnsureMineAudioAssets()
        {
            if (!_mineClipsLoaded)
            {
                _mineClipsLoaded = true;
                _mineDeployClip = Resources.Load<AudioClip>(MineDeploySfxResource);
                _mineAlertClip = Resources.Load<AudioClip>(MineAlertSfxResource);
                _mineExplodeCosmicClip = Resources.Load<AudioClip>(MineExplodeCosmicSfxResource);
                _mineExplodeBoomClip = Resources.Load<AudioClip>(MineExplodeBoomSfxResource);
            }

            if (_mineAudioSrc == null && _worldRoot != null)
            {
                var go = new GameObject("CosmicMineAudioSource");
                go.transform.SetParent(_worldRoot, false);
                _mineAudioSrc = go.AddComponent<AudioSource>();
                _mineAudioSrc.playOnAwake = false;
                _mineAudioSrc.loop = false;
                _mineAudioSrc.spatialBlend = 0f;
                _mineAudioSrc.dopplerLevel = 0f;
                _mineAudioSrc.pitch = 1f;
            }

            if (_worldRoot != null)
            {
                for (int v = 0; v < _mineExplodeVoices.Length; v++)
                {
                    if (_mineExplodeVoices[v] != null) continue;
                    var vGo = new GameObject($"CosmicMineExplodeVoice_{v}");
                    vGo.transform.SetParent(_worldRoot, false);
                    var vSrc = vGo.AddComponent<AudioSource>();
                    vSrc.playOnAwake = false;
                    vSrc.loop = false;
                    vSrc.spatialBlend = 0.55f;
                    vSrc.rolloffMode = AudioRolloffMode.Linear;
                    vSrc.minDistance = 85f;
                    vSrc.maxDistance = MineSfxMaxAudibleDistance;
                    vSrc.dopplerLevel = 0f;
                    vSrc.pitch = 1f;
                    _mineExplodeVoices[v] = vSrc;
                }
            }
        }

        private void PlayMineSfx(AudioClip clip, float volumeScale, float pitch = 1f)
        {
            if (clip == null) return;
            float vol = Mathf.Clamp01(GameSettingsManager.SfxVolume * volumeScale);
            if (vol <= 0.001f) return;
            EnsureMineAudioAssets();
            if (_mineAudioSrc == null || !_mineAudioSrc.isActiveAndEnabled) return;
            _mineAudioSrc.pitch = Mathf.Clamp(pitch, 0.5f, 2.0f);
            _mineAudioSrc.PlayOneShot(clip, vol);
        }

        private void PlayMineExplosionSfx(Vector3 blastPos, float playerDist)
        {
            if (!Application.isPlaying) return;
            if (playerDist >= MineSfxMaxAudibleDistance) return;
            float now = Time.unscaledTime;
            if (now - _lastMineExplodeSfxTime < MineExplodeSfxCooldownSeconds) return;

            float distNorm = Mathf.Clamp01(1f - (playerDist / MineSfxMaxAudibleDistance));
            float distAtten = distNorm * distNorm;
            float sfxBase = Mathf.Clamp01(GameSettingsManager.SfxVolume) * distAtten;
            if (sfxBase <= 0.004f) return;

            EnsureMineAudioAssets();
            AudioSource voice = null;
            int activePlaying = 0;
            for (int v = 0; v < _mineExplodeVoices.Length; v++)
            {
                var s = _mineExplodeVoices[v];
                if (s == null || !s.isActiveAndEnabled) continue;
                if (s.isPlaying) activePlaying++;
                else if (voice == null) voice = s;
            }
            if (voice == null && activePlaying >= MineExplodeMaxVoices)
                return;
            if (voice == null)
                voice = _mineExplodeVoices[_mineExplodeVoiceCursor % _mineExplodeVoices.Length];
            if (voice == null || !voice.isActiveAndEnabled) return;

            _mineExplodeVoiceCursor = (_mineExplodeVoiceCursor + 1) % _mineExplodeVoices.Length;
            _lastMineExplodeSfxTime = now;
            voice.transform.position = blastPos;
            voice.pitch = UnityEngine.Random.Range(0.93f, 1.06f);
            if (_mineExplodeCosmicClip != null)
                voice.PlayOneShot(_mineExplodeCosmicClip, Mathf.Clamp01(sfxBase * 0.58f));
            if (_mineExplodeBoomClip != null)
                voice.PlayOneShot(_mineExplodeBoomClip, Mathf.Clamp01(sfxBase * 0.66f));
        }

        private static Mesh BuildCenteredQuadMesh(string name)
        {
            var m = new Mesh
            {
                name = name,
                vertices = new[]
                {
                    new Vector3(-0.5f, -0.5f, 0f),
                    new Vector3(-0.5f,  0.5f, 0f),
                    new Vector3( 0.5f,  0.5f, 0f),
                    new Vector3( 0.5f, -0.5f, 0f)
                },
                uv = new[]
                {
                    new Vector2(0f, 0f),
                    new Vector2(0f, 1f),
                    new Vector2(1f, 1f),
                    new Vector2(1f, 0f)
                },
                colors = new[] { Color.white, Color.white, Color.white, Color.white },
                triangles = new[] { 0, 1, 2, 0, 2, 3 }
            };
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        /// <summary>
        /// Constrói 2 planos cruzados em '+' ao longo do eixo -Z (u=0 no bocal, u=1 na ponta da cauda)
        /// para o jato rígido do bocal visível em 360°.
        /// </summary>
        private static Mesh BuildCrossedPlumePlanesMesh(string name, float length, float width)
        {
            float hh = width * 0.5f;
            var verts = new[]
            {
                // Plano vertical (Y-Z)
                new Vector3(0f, -hh, 0f),
                new Vector3(0f,  hh, 0f),
                new Vector3(0f,  hh, -length),
                new Vector3(0f, -hh, -length),
                // Plano horizontal (X-Z)
                new Vector3(-hh, 0f, 0f),
                new Vector3( hh, 0f, 0f),
                new Vector3( hh, 0f, -length),
                new Vector3(-hh, 0f, -length)
            };
            var uvs = new[]
            {
                new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f),
                new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f)
            };
            var colors = new[]
            {
                Color.white, Color.white, Color.white, Color.white,
                Color.white, Color.white, Color.white, Color.white
            };
            var tris = new[]
            {
                0, 1, 2, 0, 2, 3,
                4, 5, 6, 4, 6, 7
            };
            var m = new Mesh { name = name, vertices = verts, uv = uvs, colors = colors, triangles = tris };
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        private void EnhanceCosmicOrdnanceMaterials(GameObject root, bool isMine)
        {
            if (root == null) return;
            var litSh = _litTemplate?.shader ?? Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var renderers = root.GetComponentsInChildren<Renderer>(true);
            for (int r = 0; r < renderers.Length; r++)
            {
                var ren = renderers[r];
                if (ren == null) continue;
                var srcMats = ren.sharedMaterials;
                if (srcMats == null || srcMats.Length == 0) continue;
                var upgraded = new Material[srcMats.Length];
                for (int i = 0; i < srcMats.Length; i++)
                {
                    string mName = srcMats[i] != null ? srcMats[i].name : "";
                    string bucket = mName.IndexOf("Glacial", System.StringComparison.OrdinalIgnoreCase) >= 0 ? "Glacial"
                                  : mName.IndexOf("Amethyst", System.StringComparison.OrdinalIgnoreCase) >= 0 ? "Amethyst"
                                  : mName.IndexOf("bronze", System.StringComparison.OrdinalIgnoreCase) >= 0 ? "Bronze"
                                  : "Hull";
                    string cacheKey = (isMine ? "Mine_" : "Missile_") + bucket;
                    if (!_cosmicOrdnanceMatCache.TryGetValue(cacheKey, out var m) || m == null)
                    {
                        m = litSh != null ? new Material(litSh) : (srcMats[i] != null ? new Material(srcMats[i]) : null);
                        if (m == null) continue;
                        m.name = "PD_Ordnance_" + cacheKey;

                        if (bucket == "Glacial")
                        {
                            m.SetColor("_BaseColor", new Color(0.18f, 0.88f, 1.00f, 1f));
                            m.SetFloat("_Metallic", 0.15f);
                            m.SetFloat("_Smoothness", 0.78f);
                            m.EnableKeyword("_EMISSION");
                            m.SetColor("_EmissionColor", new Color(0.24f, 1.95f, 2.45f) * (isMine ? 1.35f : 1.15f));
                        }
                        else if (bucket == "Amethyst")
                        {
                            m.SetColor("_BaseColor", new Color(0.56f, 0.24f, 0.96f, 1f));
                            m.SetFloat("_Metallic", 0.20f);
                            m.SetFloat("_Smoothness", 0.75f);
                            m.EnableKeyword("_EMISSION");
                            m.SetColor("_EmissionColor", new Color(1.35f, 0.34f, 2.25f) * (isMine ? 1.25f : 1.05f));
                        }
                        else if (bucket == "Bronze")
                        {
                            m.SetColor("_BaseColor", new Color(0.46f, 0.31f, 0.18f, 1f));
                            m.SetFloat("_Metallic", 0.86f);
                            m.SetFloat("_Smoothness", 0.66f);
                        }
                        else
                        {
                            m.SetColor("_BaseColor", new Color(0.14f, 0.17f, 0.22f, 1f));
                            m.SetFloat("_Metallic", 0.90f);
                            m.SetFloat("_Smoothness", 0.68f);
                        }
                        _cosmicOrdnanceMatCache[cacheKey] = m;
                    }
                    upgraded[i] = m;
                }
                ren.sharedMaterials = upgraded;
                ren.shadowCastingMode = ShadowCastingMode.Off;
                ren.receiveShadows = false;
            }
        }

        /// <summary>
        /// Monta o Míssil 3D real (<c>space_cosmic_missile.fbx</c>) com o sistema híbrido AAA de 4 camadas na GPU:
        /// 1. Jato rígido no bocal em planos cruzados '+' (<c>VFX_MissileCometPlume.shader</c> + <c>vfx_missile_comet_flame.png</c>)
        /// 2. Cauda de cometa curva (<c>TrailRenderer</c> branco-ciano -> âmbar -> laranja escuro -> transparente)
        /// 3. Partículas GPU de faíscas + trilha sutil de fumaça escura/azulada de contraste (alpha 0.14)
        /// 4. PointLight oscilante (intensidade 1.8..2.6) refletindo nos cascos próximos.
        /// </summary>
        private bool TryBuildReal3DMissileWith4LayerCometTail(
            Transform boltRoot,
            out Transform spinVisualRoot,
            out Transform cometTailRoot,
            out Light nozzleLight)
        {
            EnsureSculptedMissileAssets();
            EnsureSpaceOrdnanceAssets();

            spinVisualRoot = null;
            cometTailRoot = null;
            nozzleLight = null;
            if (_cachedMissilePrefab == null) return false;

            var visualGo = new GameObject("CosmicMissile3DVisual");
            visualGo.transform.SetParent(boltRoot, false);
            spinVisualRoot = visualGo.transform;

            var inst = Instantiate(_cachedMissilePrefab, visualGo.transform);
            inst.name = "space_cosmic_missile_mesh";
            NormalizeImportedShipOrientation(inst);
            inst.transform.localScale = Vector3.one * 3.45f; // Comprimento total ~3.45m (bocal em Z = -1.72, ponta em +1.72)
            foreach (var c in inst.GetComponentsInChildren<Collider>(true)) SafeDestroy(c);
            EnhanceCosmicOrdnanceMaterials(inst, isMine: false);

            // CAMADA 1: Jato rígido no bocal (Planos Cruzados '+' dark-field Blend One One + Mach diamonds)
            var jetGo = new GameObject("MissileCrossedPlumeJet");
            jetGo.transform.SetParent(boltRoot, false);
            jetGo.transform.localPosition = new Vector3(0f, 0f, -1.66f);
            jetGo.transform.localRotation = Quaternion.identity;
            jetGo.AddComponent<MeshFilter>().sharedMesh = _missileCrossedPlumeMesh;
            var jetMr = jetGo.AddComponent<MeshRenderer>();
            jetMr.sharedMaterial = _missileCrossedPlumeMat;
            jetMr.shadowCastingMode = ShadowCastingMode.Off;
            jetMr.receiveShadows = false;

            // Anel Mach ciano axial na garganta do propulsor (zero arestas retangulares)
            if (_missileAfterburnerRingMesh != null && _missileAfterburnerRingMat != null)
            {
                var ringGo = new GameObject("MissileAfterburnerAuraRing");
                ringGo.transform.SetParent(boltRoot, false);
                ringGo.transform.localPosition = new Vector3(0f, 0f, -1.78f);
                ringGo.transform.localRotation = Quaternion.identity;
                ringGo.transform.localScale = new Vector3(1.18f, 1.18f, 1f);
                ringGo.AddComponent<MeshFilter>().sharedMesh = _missileAfterburnerRingMesh;
                var ringMr = ringGo.AddComponent<MeshRenderer>();
                ringMr.sharedMaterial = _missileAfterburnerRingMat;
                ringMr.shadowCastingMode = ShadowCastingMode.Off;
                ringMr.receiveShadows = false;
            }

            // CAMADA 4: PointLight oscilante (1.8..2.6) atrás do propulsor para reflexo metálico em tempo real
            var lightGo = new GameObject("MissileOscillatingNozzleLight");
            lightGo.transform.SetParent(boltRoot, false);
            lightGo.transform.localPosition = new Vector3(0f, 0f, -2.05f);
            nozzleLight = lightGo.AddComponent<Light>();
            nozzleLight.type = LightType.Point;
            nozzleLight.color = new Color(0.42f, 0.90f, 1.00f);
            nozzleLight.range = 14.5f;
            nozzleLight.intensity = 2.2f;
            nozzleLight.shadows = LightShadows.None;

            // Raiz destacável da cauda de cometa (continua flutuando e evaporando suavemente após impacto!)
            var tailGo = new GameObject("MissileCometTailRoot");
            tailGo.transform.SetParent(boltRoot, false);
            tailGo.transform.localPosition = new Vector3(0f, 0f, -1.72f);
            cometTailRoot = tailGo.transform;

            // CAMADA 2: Cauda de Plasma HDR (VFX_SpaceCosmicParticle Mode 2: Branco-Ciano -> Ciano -> Ouro -> Cobalto-Violeta -> Transparente)
            var coreTrail = tailGo.AddComponent<TrailRenderer>();
            coreTrail.time = 1.40f;
            coreTrail.minVertexDistance = 0.12f;
            coreTrail.numCornerVertices = 6;
            coreTrail.numCapVertices = 4;
            coreTrail.material = _cometTrailCoreMat ?? _cometDarkSmokeMat ?? _additiveTrailMat ?? _lineMat;
            coreTrail.shadowCastingMode = ShadowCastingMode.Off;
            coreTrail.receiveShadows = false;
            coreTrail.widthCurve = new AnimationCurve(
                new Keyframe(0.00f, 0.44f),
                new Keyframe(0.20f, 0.30f),
                new Keyframe(0.58f, 0.11f),
                new Keyframe(1.00f, 0.00f));
            var coreGrad = new Gradient();
            coreGrad.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(0.86f, 1.00f, 1.00f), 0.00f),
                    new GradientColorKey(new Color(0.28f, 0.90f, 1.00f), 0.18f),
                    new GradientColorKey(new Color(1.00f, 0.78f, 0.28f), 0.46f),
                    new GradientColorKey(new Color(0.32f, 0.44f, 0.96f), 0.76f),
                    new GradientColorKey(new Color(0.18f, 0.10f, 0.48f), 1.00f)
                },
                new[]
                {
                    new GradientAlphaKey(0.95f, 0.00f),
                    new GradientAlphaKey(0.78f, 0.24f),
                    new GradientAlphaKey(0.34f, 0.64f),
                    new GradientAlphaKey(0.00f, 1.00f)
                });
            coreTrail.colorGradient = coreGrad;

            // CAMADA 3A: Esteira Ionizada Safira-Violeta Translúcida (mantém o nome exigido pelo contrato de testes; ZERO cone marrom!)
            var smokeGo = new GameObject("CometContrastSmokeRibbon");
            smokeGo.transform.SetParent(tailGo.transform, false);
            smokeGo.transform.localPosition = new Vector3(0f, 0f, -0.25f);
            var smokeTrail = smokeGo.AddComponent<TrailRenderer>();
            smokeTrail.time = 1.85f;
            smokeTrail.minVertexDistance = 0.16f;
            smokeTrail.numCornerVertices = 5;
            smokeTrail.numCapVertices = 3;
            smokeTrail.material = _cometDarkSmokeMat;
            smokeTrail.shadowCastingMode = ShadowCastingMode.Off;
            smokeTrail.receiveShadows = false;
            smokeTrail.widthCurve = new AnimationCurve(
                new Keyframe(0.00f, 0.34f),
                new Keyframe(0.32f, 0.54f),
                new Keyframe(0.74f, 0.24f),
                new Keyframe(1.00f, 0.00f));
            var smokeGrad = new Gradient();
            smokeGrad.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(0.24f, 0.72f, 1.00f), 0.00f),
                    new GradientColorKey(new Color(0.26f, 0.36f, 0.92f), 0.45f),
                    new GradientColorKey(new Color(0.18f, 0.08f, 0.44f), 1.00f)
                },
                new[]
                {
                    new GradientAlphaKey(0.28f, 0.00f),
                    new GradientAlphaKey(0.16f, 0.48f),
                    new GradientAlphaKey(0.00f, 1.00f)
                });
            smokeTrail.colorGradient = smokeGrad;

            // CAMADA 3B: Partículas GPU de Agulhas Ionizadas (VFX_SpaceCosmicParticle Mode 1 — ZERO quadrados/confete!)
            var sparksGo = new GameObject("CometFireEmbers");
            sparksGo.transform.SetParent(tailGo.transform, false);
            sparksGo.transform.localPosition = Vector3.zero;
            var ps = sparksGo.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 1.05f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.8f, 6.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.09f, 0.24f);
            main.maxParticles = 140;
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.56f, 0.98f, 1.00f, 0.95f),
                new Color(1.00f, 0.78f, 0.28f, 0.92f));

            var em = ps.emission;
            em.rateOverTime = 56f;

            var sh = ps.shape;
            sh.enabled = true;
            sh.shapeType = ParticleSystemShapeType.Cone;
            sh.angle = 16f;
            sh.radius = 0.20f;

            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 1.45f;
            noise.frequency = 2.0f;
            noise.scrollSpeed = 1.6f;
            noise.quality = ParticleSystemNoiseQuality.Medium;

            var colOver = ps.colorOverLifetime;
            colOver.enabled = true;
            var spGrad = new Gradient();
            spGrad.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(0.84f, 1.00f, 1.00f), 0.00f),
                    new GradientColorKey(new Color(1.00f, 0.78f, 0.28f), 0.34f),
                    new GradientColorKey(new Color(0.32f, 0.62f, 1.00f), 0.74f),
                    new GradientColorKey(new Color(0.18f, 0.14f, 0.56f), 1.00f)
                },
                new[]
                {
                    new GradientAlphaKey(0.92f, 0.00f),
                    new GradientAlphaKey(0.68f, 0.42f),
                    new GradientAlphaKey(0.00f, 1.00f)
                });
            colOver.color = spGrad;

            var sizeOver = ps.sizeOverLifetime;
            sizeOver.enabled = true;
            sizeOver.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 1.0f), new Keyframe(0.50f, 0.58f), new Keyframe(1f, 0.02f)));

            var pr = sparksGo.GetComponent<ParticleSystemRenderer>();
            if (pr != null)
            {
                pr.sharedMaterial = _cometSparkMat ?? _cometTrailCoreMat ?? _cometDarkSmokeMat;
                pr.renderMode = ParticleSystemRenderMode.Stretch;
                pr.velocityScale = 0.045f;
                pr.lengthScale = 2.6f;
                pr.shadowCastingMode = ShadowCastingMode.Off;
                pr.receiveShadows = false;
            }

            return true;
        }

        // =====================================================================
        // MINAS CÓSMICAS FLUTUANTES (PROXIMIDADE + DETONAÇÃO REMOTA [H])
        // =====================================================================
        private bool DeployCosmicMine()
        {
            if (_shipRoot == null || _worldRoot == null) return false;
            if (IsCosmicAct1IntroPaused || IsAct1CutscenePlaying) return false;
            EnsureSpaceOrdnanceAssets();

            Transform st = _shipRoot.transform;
            int idx = _cosmicMineVariantCounter;

            // Ejeção suave atrás/lateral da nave (alterna bombordo/boreste/popa) com compensação da velocidade da nave
            float sideSign = (idx % 3 == 0) ? 0f : (idx % 3 == 1 ? -1f : 1f);
            Vector3 spawnPos = st.position - st.forward * 5.2f + st.right * (sideSign * 2.4f) - st.up * 0.4f;
            Vector3 shipVel = Vector3.zero;
            if (PhysicsWorld?.Ship != null)
            {
                Vector3 localVel = ToV3(PhysicsWorld.Ship.Velocity);
                shipVel = _worldRoot.TransformVector(localVel);
                if (float.IsNaN(shipVel.x) || float.IsNaN(shipVel.y) || float.IsNaN(shipVel.z) ||
                    float.IsInfinity(shipVel.x) || float.IsInfinity(shipVel.y) || float.IsInfinity(shipVel.z))
                {
                    shipVel = Vector3.zero;
                }
                else if (shipVel.sqrMagnitude > 260f * 260f)
                {
                    shipVel = shipVel.normalized * 260f;
                }
            }
            Vector3 ejectVel = shipVel + (-st.forward * CosmicMineEjectSpeed + st.right * (sideSign * 5.5f));
            float mineDmg = Mathf.Max(65f, CurrentStats.Attack * 2.85f);

            SpawnCosmicMineInternal(
                spawnPos,
                ejectVel,
                st.rotation,
                mineDmg,
                CosmicMineBlastRadius,
                CosmicMineArmDelay,
                countsTowardPlayerCap: true,
                updateSkillPhase: true);
            return true;
        }

        internal void DeployUniqueProximityMine(Vector3 worldPos, Vector3 initialVelocity, float damage, float blastRadius, float armDelay = 0.35f)
        {
            if (_worldRoot == null) return;
            if (IsCosmicAct1IntroPaused || IsAct1CutscenePlaying) return;
            if (float.IsNaN(worldPos.x) || float.IsNaN(worldPos.y) || float.IsNaN(worldPos.z) ||
                float.IsInfinity(worldPos.x) || float.IsInfinity(worldPos.y) || float.IsInfinity(worldPos.z))
                return;

            Vector3 safeVel = initialVelocity;
            if (float.IsNaN(safeVel.x) || float.IsNaN(safeVel.y) || float.IsNaN(safeVel.z) ||
                float.IsInfinity(safeVel.x) || float.IsInfinity(safeVel.y) || float.IsInfinity(safeVel.z))
                safeVel = Vector3.zero;

            EnsureSpaceOrdnanceAssets();
            Quaternion refRot = _shipRoot != null ? _shipRoot.transform.rotation : Quaternion.identity;
            SpawnCosmicMineInternal(
                worldPos,
                safeVel,
                refRot,
                Mathf.Max(1f, damage),
                Mathf.Max(1f, blastRadius),
                Mathf.Clamp(armDelay, 0.05f, 3f),
                countsTowardPlayerCap: false,
                updateSkillPhase: false);
        }

        private void SpawnCosmicMineInternal(
            Vector3 spawnPos,
            Vector3 ejectVel,
            Quaternion ringRefRotation,
            float damage,
            float blastRadius,
            float armDelay,
            bool countsTowardPlayerCap,
            bool updateSkillPhase)
        {
            // Mantém limite rígido de minas ativas totais (inclui únicas countsTowardPlayerCap=false) reciclando a mais antiga.
            while (_activeCosmicMines.Count >= MaxTotalActiveCosmicMines)
            {
                int recycleIdx = -1;
                for (int r = 0; r < _activeCosmicMines.Count; r++)
                {
                    if (!_activeCosmicMines[r].CountsTowardPlayerCap)
                    {
                        recycleIdx = r;
                        break;
                    }
                }
                if (recycleIdx < 0) recycleIdx = 0;
                var oldest = _activeCosmicMines[recycleIdx];
                if (oldest?.Go != null) SafeDestroy(oldest.Go);
                _activeCosmicMines.RemoveAt(recycleIdx);
            }

            int idx = _cosmicMineVariantCounter++;
            bool useVariantB = (idx % 2) == 1;
            GameObject prefab = useVariantB
                ? (_cachedMineBPrefab ?? _cachedMineAPrefab)
                : (_cachedMineAPrefab ?? _cachedMineBPrefab);

            var mineGo = new GameObject($"CosmicProximityMine_{idx + 1}");
            mineGo.transform.SetParent(_worldRoot, false);
            mineGo.transform.position = spawnPos;

            var visualPivot = new GameObject("MineVisual3D");
            visualPivot.transform.SetParent(mineGo.transform, false);
            if (prefab != null)
            {
                var inst = Instantiate(prefab, visualPivot.transform);
                NormalizeImportedShipOrientation(inst);
                inst.transform.localScale = Vector3.one * 2.85f;
                foreach (var c in inst.GetComponentsInChildren<Collider>(true)) SafeDestroy(c);
                EnhanceCosmicOrdnanceMaterials(inst, isMine: true);
            }
            else
            {
                InstantiateSpacePropOrSmoothFallback(
                    "Models/SpaceProps/space_skill_mine_pod",
                    "MineFallbackMesh",
                    visualPivot.transform,
                    fitTargetRadius: 0.95f,
                    secondaryResourcePath: "Models/SpaceProps/space_orbital_bomb");
            }

            // Anel holo-radar de proximidade alinhado ao alcance real de gatilho ao vivo (LiveTriggerRadius = 36 m)
            var ringGo = BuildRingLine(mineGo.transform, "MineProximityRadarRing", SpaceCosmicMineRules.LiveTriggerRadius,
                new Color(0.18f, 0.90f, 1.00f, 0.38f), 0.14f);
            var ringLr = ringGo.GetComponent<LineRenderer>();

            // Farol pulsante no núcleo da mina
            var lightGo = new GameObject("MineCoreBeaconLight");
            lightGo.transform.SetParent(mineGo.transform, false);
            var beacon = lightGo.AddComponent<Light>();
            beacon.type = LightType.Point;
            beacon.color = new Color(0.20f, 0.92f, 1.00f);
            beacon.intensity = 2.6f;
            beacon.range = 14f;
            beacon.shadows = LightShadows.None;

            // Flash e anel de ejeção
            SpawnStarFlash(spawnPos, new Color(0.32f, 0.94f, 1.00f), 2.8f, 0.22f, lightIntensity: 3.5f);
            SpawnSpaceShockwaveRing(spawnPos, ringRefRotation, new Color(0.68f, 0.34f, 1.00f), 0.6f, 5.2f, 0.32f);

            EnsureMineAudioAssets();
            float deployDist = _shipRoot != null ? Vector3.Distance(_shipRoot.transform.position, spawnPos) : 0f;
            if (deployDist < MineSfxMaxAudibleDistance)
            {
                float atten = Mathf.Clamp01(1f - deployDist / MineSfxMaxAudibleDistance);
                PlayMineSfx(_mineDeployClip, 0.52f * atten);
            }

            _activeCosmicMines.Add(new ActiveCosmicMine
            {
                Go = mineGo,
                VisualRoot = visualPivot.transform,
                RadarRing = ringLr,
                BeaconLight = beacon,
                Velocity = ejectVel,
                Age = 0f,
                LifeRemaining = CosmicMineLifetime,
                ArmDelay = armDelay,
                BlastRadius = blastRadius > 0.01f ? blastRadius : CosmicMineBlastRadius,
                Damage = damage,
                SpinSeed = idx * 1.7f,
                CountsTowardPlayerCap = countsTowardPlayerCap,
                IsArmed = false,
                InProximityAlert = false
            });

            if (updateSkillPhase)
            {
                CombatState.SetSkillPhase(MothershipSkillId.CosmicMine, 0, 4.2f);
                SchedulePhaseFx(0.25f, () => CombatState.SetSkillPhase(MothershipSkillId.CosmicMine, 1, 3.6f));
                SchedulePhaseFx(armDelay, () => CombatState.SetSkillPhase(MothershipSkillId.CosmicMine, 2, 3.2f));
            }
        }

        /// <summary>
        /// Detona remotamente todas as minas flutuantes ativas em cascata cinematográfica ([H] ou botão DETONAR).
        /// </summary>
        public bool DetonateAllActiveMinesRemotely()
        {
            if (IsCosmicAct1IntroPaused || IsAct1CutscenePlaying)
                return false;
            if (!IsActive || _activeCosmicMines.Count == 0)
            {
                if (IsActive)
                {
                    OnToastMessage?.Invoke(TLocal(
                        "Nenhuma Mina Cósmica ativa no espaço. Pressione [7] para soltar uma mina!",
                        "No active Cosmic Mines deployed. Press [7] to drop a mine!"));
                }
                return false;
            }

            bool hasImminentPending = false;
            for (int i = 0; i < _activeCosmicMines.Count; i++)
            {
                var m = _activeCosmicMines[i];
                if (m.PendingRemoteDetonate && m.RemoteDetonateDelay <= 0.12f)
                {
                    hasImminentPending = true;
                    break;
                }
            }

            int queued = 0;
            float baseOffset = hasImminentPending ? 0.10f : 0f;
            for (int i = 0; i < _activeCosmicMines.Count; i++)
            {
                var m = _activeCosmicMines[i];
                if (m.PendingRemoteDetonate) continue;
                m.PendingRemoteDetonate = true;
                m.RemoteDetonateDelay = baseOffset + queued * 0.10f; // 1ª detona imediatamente (ou após cascata iminente)!
                queued++;
            }

            // Detona a primeira imediatamente para resposta instantânea (inclusive em testes)
            for (int i = _activeCosmicMines.Count - 1; i >= 0; i--)
            {
                if (i >= _activeCosmicMines.Count) continue;
                if (_activeCosmicMines[i].PendingRemoteDetonate && _activeCosmicMines[i].RemoteDetonateDelay <= 0.001f)
                {
                    DetonateCosmicMineAtIndex(i, triggeredByRemote: true);
                    if (i >= _activeCosmicMines.Count) continue;
                }
            }
            return queued > 0;
        }

        private void DetonateCosmicMineAtIndex(int index, bool triggeredByRemote)
        {
            if (index < 0 || index >= _activeCosmicMines.Count) return;
            var mine = _activeCosmicMines[index];
            _activeCosmicMines.RemoveAt(index);

            Vector3 blastPos = mine.Go != null ? mine.Go.transform.position : (_shipRoot != null ? _shipRoot.transform.position : Vector3.zero);
            if (mine.Go != null) SafeDestroy(mine.Go);

            float blastRadius = mine.BlastRadius > 0.01f ? mine.BlastRadius : CosmicMineBlastRadius;
            bool allowDamage = !IsCosmicAct1IntroPaused && !IsAct1CutscenePlaying;

            // Aplica dano em área (AoE) em todos os conjuntos hostis dentro do raio da singularidade cromática
            int enemiesHit = 0;
            int enemiesKilled = 0;
            if (allowDamage)
            {
                for (int e = _enemyGuards.Count - 1; e >= 0; e--)
                {
                    var g = _enemyGuards[e];
                    if (g == null || !g.IsAlive || g.Root == null) continue;
                    float edgeDist = SpaceCosmicMineRules.ComputeEdgeDistance(
                        Vector3.Distance(blastPos, g.Root.position),
                        GetEnemyGuardHitRadius(g));
                    if (edgeDist > blastRadius) continue;

                    float falloff = SpaceCosmicMineRules.EvaluateMineDamageFalloff(edgeDist, blastRadius, out bool crit);
                    float dmg = mine.Damage * falloff;
                    ApplyMineAreaDamageToEnemyGuard(g, dmg, crit, blastPos, out bool killed);
                    enemiesHit++;
                    if (killed) enemiesKilled++;
                }
                enemiesHit += ApplyAreaDamageToSpaceMonstersWithFalloff(blastPos, blastRadius, mine.Damage, out int smKilled);
                enemiesKilled += smKilled;

                enemiesHit += ApplyAreaDamageToHostileFleetAgentsWithCounts(blastPos, blastRadius, mine.Damage, out int fleetKilled);
                enemiesKilled += fleetKilled;

                enemiesHit += ApplyPlayerAreaDamageToCosmicMechanicsWithCounts(blastPos, blastRadius, mine.Damage, out int mechKilled);
                enemiesKilled += mechKilled;
            }

            // Explosão 3D Orgânica: Vermelho -> Verde -> Roxo -> Roxo Escuro -> Preto Pequeno -> Some!
            // Raio visual dramático em combate ao vivo (mantém folga da Nave-Mãe sem parecer detonação falhada).
            float playerDistToBlast = _shipRoot != null ? Vector3.Distance(_shipRoot.transform.position, blastPos) : float.MaxValue;
            SpawnCosmicMineChromaticExplosion(blastPos, maxRadius: SpaceCosmicMineRules.ComputeMineBlastVisualRadiusLive(playerDistToBlast));

            PlayMineExplosionSfx(blastPos, playerDistToBlast);

            // Atualiza fases 4..7 da barra de skill [7] e banner tático
            if (mine.CountsTowardPlayerCap)
            {
                CombatState.SetSkillPhase(MothershipSkillId.CosmicMine, 3, 3.4f);
                SchedulePhaseFx(0.35f, () => CombatState.SetSkillPhase(MothershipSkillId.CosmicMine, 4, 3.0f));
                SchedulePhaseFx(0.85f, () => CombatState.SetSkillPhase(MothershipSkillId.CosmicMine, 5, 2.5f));
                SchedulePhaseFx(1.50f, () => CombatState.SetSkillPhase(MothershipSkillId.CosmicMine, 6, 2.0f));
            }

            string modeTag = triggeredByRemote
                ? TLocal("DETONAÇÃO REMOTA", "REMOTE DETONATION")
                : TLocal("DETONAÇÃO POR PROXIMIDADE", "PROXIMITY DETONATION");
            LastMineExplosionBannerText = enemiesHit > 0
                ? TLocal($"{modeTag} · {enemiesHit} ALVO(S) ATINGIDO(S) ({enemiesKilled} ABATES)",
                         $"{modeTag} · {enemiesHit} TARGET(S) HIT ({enemiesKilled} KILLS)")
                : TLocal($"{modeTag} · SINGULARIDADE CROMÁTICA", $"{modeTag} · CHROMATIC SINGULARITY");
            LastMineExplosionBannerTimer = 2.35f;

            _cameraShakeTimer = Mathf.Max(_cameraShakeTimer, 0.44f);
            _cameraShakePower = Mathf.Max(_cameraShakePower, 0.42f);
            OnToastMessage?.Invoke(LastMineExplosionBannerText);
        }

        /// <summary>
        /// Cria a explosão 3D AAA não-robótica pedida:
        /// começa VERMELHA -> transmuta organicamente para VERDE -> evolui para ROXO -> ROXO ESCURO
        /// -> contrai em um núcleo PRETO PEQUENO -> desaparece suavemente!
        /// </summary>
        public void SpawnCosmicMineChromaticExplosion(Vector3 worldPos, float maxRadius = 24.5f)
        {
            if (_worldRoot == null) return;
            EnsureSpaceOrdnanceAssets();

            float visualRadius = Mathf.Clamp(maxRadius, 1.5f, 7.0f);
            float camFade = ComputeVfxCameraFade(FlightCamera, worldPos);
            bool showRenderers = camFade > 0.02f;
            const float coreBaseAlpha = 0.36f;
            const float outerBaseAlpha = 0.26f;

            var rootGo = new GameObject("CosmicMineChromaticExplosion3D");
            rootGo.transform.SetParent(_worldRoot, false);
            rootGo.transform.position = worldPos;

            var expShader = Resources.Load<Shader>(MineExplosionShaderResource)
                         ?? Shader.Find("PlanetDiscover/VFX/CosmicMineExplosion")
                         ?? Shader.Find("Universal Render Pipeline/Particles/Unlit")
                         ?? Shader.Find("Sprites/Default");
            var noiseTex = Resources.Load<Texture2D>("Textures/VFX/vfx_03b_fluid_wisps")
                        ?? Resources.Load<Texture2D>("Textures/VFX/vfx_02_voronoi_energy")
                        ?? CreateSoftSpaceDustTexture();

            // 1. Bola de Fogo Orgânica Principal (compacta <= 14m e translúcida para não cegar a jogabilidade)
            var coreGo = new GameObject("ExplosionOrganicFireballCore");
            coreGo.transform.SetParent(rootGo.transform, false);
            coreGo.AddComponent<MeshFilter>().sharedMesh = _mineExplosionSphereMesh;
            var coreMr = coreGo.AddComponent<MeshRenderer>();
            coreMr.shadowCastingMode = ShadowCastingMode.Off;
            coreMr.receiveShadows = false;
            coreMr.enabled = showRenderers;
            var coreMat = new Material(expShader) { name = "Mat_MineExplosionCore" };
            if (coreMat.HasProperty("_NoiseTex")) coreMat.SetTexture("_NoiseTex", noiseTex);
            if (coreMat.HasProperty("_Progress")) coreMat.SetFloat("_Progress", 0f);
            if (coreMat.HasProperty("_Displacement")) coreMat.SetFloat("_Displacement", 0.14f);
            if (coreMat.HasProperty("_SwirlSpeed")) coreMat.SetFloat("_SwirlSpeed", 2.8f);
            if (coreMat.HasProperty("_Intensity")) coreMat.SetFloat("_Intensity", 1.20f);
            if (coreMat.HasProperty("_Alpha")) coreMat.SetFloat("_Alpha", coreBaseAlpha * camFade);
            coreMr.sharedMaterial = coreMat;

            // 2. Casca Turbulenta Externa contra-rotativa (compacta <= 18m)
            var outerGo = new GameObject("ExplosionOrganicOuterBillow");
            outerGo.transform.SetParent(rootGo.transform, false);
            outerGo.transform.localRotation = Quaternion.Euler(37f, 61f, 22f);
            outerGo.AddComponent<MeshFilter>().sharedMesh = _mineExplosionSphereMesh;
            var outerMr = outerGo.AddComponent<MeshRenderer>();
            outerMr.shadowCastingMode = ShadowCastingMode.Off;
            outerMr.receiveShadows = false;
            outerMr.enabled = showRenderers;
            var outerMat = new Material(expShader) { name = "Mat_MineExplosionOuter" };
            if (outerMat.HasProperty("_NoiseTex")) outerMat.SetTexture("_NoiseTex", noiseTex);
            if (outerMat.HasProperty("_Progress")) outerMat.SetFloat("_Progress", 0f);
            if (outerMat.HasProperty("_Displacement")) outerMat.SetFloat("_Displacement", 0.18f);
            if (outerMat.HasProperty("_SwirlSpeed")) outerMat.SetFloat("_SwirlSpeed", -2.2f);
            if (outerMat.HasProperty("_Intensity")) outerMat.SetFloat("_Intensity", 1.05f);
            if (outerMat.HasProperty("_Alpha")) outerMat.SetFloat("_Alpha", outerBaseAlpha * camFade);
            outerMr.sharedMaterial = outerMat;

            // 3. Luz Dinâmica da Explosão suave (<= 4.5f)
            var lightGo = new GameObject("ExplosionChromaticLight");
            lightGo.transform.SetParent(rootGo.transform, false);
            var bLight = lightGo.AddComponent<Light>();
            bLight.type = LightType.Point;
            bLight.color = new Color(1.00f, 0.16f, 0.10f);
            bLight.intensity = 4.2f * camFade;
            bLight.range = Mathf.Min(visualRadius * 3.0f, 22f);
            bLight.shadows = LightShadows.None;

            // 4. Onda de Choque Vermelha Inicial + Clarão Carmesim compactos e translúcidos
            SpawnStarFlash(worldPos, new Color(1.00f, 0.22f, 0.14f), Mathf.Min(visualRadius * 0.45f, 3.0f), 0.22f, lightIntensity: 0f, maxAlpha: 0.28f);
            SpawnSpaceShockwaveRing(worldPos, Quaternion.Euler(90f, 0f, 0f), new Color(1.00f, 0.16f, 0.12f), 1.0f, Mathf.Min(visualRadius * 1.45f, 12.0f), 0.44f, maxAlpha: 0.26f);
            SpawnSpaceShockwaveRing(worldPos, Quaternion.Euler(22f, 45f, 0f), new Color(1.00f, 0.34f, 0.18f), 0.8f, Mathf.Min(visualRadius * 1.20f, 10.0f), 0.40f, maxAlpha: 0.24f);

            // 5. Partículas Orgânicas Multi-Fase (suaves e com culling por câmera)
            var particleRenderer = SpawnChromaticMineParticleBurst(rootGo.transform, visualRadius);
            if (particleRenderer != null)
                particleRenderer.enabled = showRenderers;

            _activeMineExplosions.Add(new ActiveMineExplosion
            {
                Root = rootGo,
                CoreSphere = coreGo.transform,
                OuterShell = outerGo.transform,
                CoreRenderer = coreMr,
                OuterRenderer = outerMr,
                ParticleRenderer = particleRenderer,
                CoreMat = coreMat,
                OuterMat = outerMat,
                CoreBaseAlpha = coreBaseAlpha,
                OuterBaseAlpha = outerBaseAlpha,
                BlastLight = bLight,
                WorldPos = worldPos,
                Age = 0f,
                Duration = 2.15f,
                MaxRadius = visualRadius
            });

            LatestMineExplosionWorldPos = worldPos;
            LatestMineExplosionProgress01 = 0.01f;
        }

        private Renderer SpawnChromaticMineParticleBurst(Transform parent, float maxRadius)
        {
            var psGo = new GameObject("ChromaticBlastParticles");
            psGo.transform.SetParent(parent, false);
            var ps = psGo.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = false;
            main.playOnAwake = true;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.15f, 1.75f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(maxRadius * 0.32f, maxRadius * 0.82f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.45f, 1.1f);
            main.maxParticles = 72;
            main.startColor = Color.white;

            var em = ps.emission;
            em.rateOverTime = 0f;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, 56) });

            var sh = ps.shape;
            sh.enabled = true;
            sh.shapeType = ParticleSystemShapeType.Sphere;
            sh.radius = 0.8f;

            var velLimit = ps.limitVelocityOverLifetime;
            velLimit.enabled = true;
            velLimit.dampen = 0.16f;
            velLimit.limit = maxRadius * 0.42f;

            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 2.4f;
            noise.frequency = 0.45f;
            noise.scrollSpeed = 0.85f;
            noise.quality = ParticleSystemNoiseQuality.Medium;

            // Progressão exata das partículas: Vermelho -> Verde -> Roxo -> Roxo Escuro -> Preto -> Transparência
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(1.00f, 0.18f, 0.12f), 0.00f),
                    new GradientColorKey(new Color(0.22f, 0.96f, 0.42f), 0.28f),
                    new GradientColorKey(new Color(0.72f, 0.18f, 1.00f), 0.56f),
                    new GradientColorKey(new Color(0.22f, 0.04f, 0.36f), 0.78f),
                    new GradientColorKey(new Color(0.03f, 0.01f, 0.05f), 0.94f)
                },
                new[]
                {
                    new GradientAlphaKey(0.38f, 0.00f),
                    new GradientAlphaKey(0.32f, 0.35f),
                    new GradientAlphaKey(0.22f, 0.68f),
                    new GradientAlphaKey(0.10f, 0.88f),
                    new GradientAlphaKey(0.00f, 1.00f)
                });
            col.color = grad;

            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0.00f, 0.45f),
                new Keyframe(0.25f, 1.10f),
                new Keyframe(0.70f, 0.72f),
                new Keyframe(1.00f, 0.08f)));

            var pr = psGo.GetComponent<ParticleSystemRenderer>();
            if (pr != null)
            {
                // Material dedicado em alpha blend (reutilizado sem vazar por rajada): mostra vermelho -> verde -> roxo -> preto!
                EnsureMineBlastParticleMaterial();
                if (_mineBlastParticleMat != null)
                    pr.sharedMaterial = _mineBlastParticleMat;
                pr.shadowCastingMode = ShadowCastingMode.Off;
                pr.receiveShadows = false;
            }
            return pr;
        }

        private void TickCosmicMinesAndExplosions(float dt)
        {
            if (LastMineExplosionBannerTimer > 0f)
                LastMineExplosionBannerTimer = Mathf.Max(0f, LastMineExplosionBannerTimer - dt);
            if (_mineAlertSfxCooldown > 0f)
                _mineAlertSfxCooldown = Mathf.Max(0f, _mineAlertSfxCooldown - dt);

            bool anyAlert = false;
            Vector3 shipPosForMines = _shipRoot != null ? _shipRoot.transform.position : Vector3.zero;
            bool hasShipForMines = _shipRoot != null;
            float velDamp = 1f - Mathf.Exp(-1.25f * dt);

            for (int i = _activeCosmicMines.Count - 1; i >= 0; i--)
            {
                if (i >= _activeCosmicMines.Count) continue;
                var m = _activeCosmicMines[i];
                if (m.Go == null)
                {
                    _activeCosmicMines.RemoveAt(i);
                    continue;
                }

                m.Age += dt;
                m.LifeRemaining -= dt;
                float armDelay = m.ArmDelay > 0f ? m.ArmDelay : CosmicMineArmDelay;
                if (m.Age >= armDelay) m.IsArmed = true;

                // Detonação remota em cascata
                if (m.PendingRemoteDetonate)
                {
                    m.RemoteDetonateDelay -= dt;
                    if (m.RemoteDetonateDelay <= 0f)
                    {
                        DetonateCosmicMineAtIndex(i, triggeredByRemote: true);
                        continue;
                    }
                }

                // Expiração natural após 48s
                if (m.LifeRemaining <= 0f)
                {
                    SafeDestroy(m.Go);
                    _activeCosmicMines.RemoveAt(i);
                    continue;
                }

                // Flutuação orgânica em gravidade zero + amortecimento independente de framerate
                m.Velocity = Vector3.Lerp(m.Velocity, Vector3.zero, velDamp);
                Vector3 pos = m.Go.transform.position + m.Velocity * dt;
                pos.y += Mathf.Sin(Time.time * 2.1f + m.SpinSeed) * 0.28f * dt;

                // Verifica proximidade pela borda real em todos os 5 conjuntos hostis
                float nearestEdgeDist = float.PositiveInfinity;
                Vector3 nearestTargetPos = Vector3.zero;
                bool hasNearestTarget = false;
                for (int e = 0; e < _enemyGuards.Count; e++)
                {
                    var g = _enemyGuards[e];
                    if (g == null || !g.IsAlive || g.Root == null) continue;
                    float edge = SpaceCosmicMineRules.ComputeEdgeDistance(
                        Vector3.Distance(pos, g.Root.position),
                        GetEnemyGuardHitRadius(g));
                    if (edge < nearestEdgeDist)
                    {
                        nearestEdgeDist = edge;
                        nearestTargetPos = g.Root.position;
                        hasNearestTarget = true;
                    }
                }
                if (TryGetNearestSpaceMonsterEdgeDistance(pos, out float smEdge, out Vector3 smPos) && smEdge < nearestEdgeDist)
                {
                    nearestEdgeDist = smEdge;
                    nearestTargetPos = smPos;
                    hasNearestTarget = true;
                }
                if (TryGetNearestHostileFleetEdgeDistance(pos, out float fleetEdge, out Vector3 fleetPos) && fleetEdge < nearestEdgeDist)
                {
                    nearestEdgeDist = fleetEdge;
                    nearestTargetPos = fleetPos;
                    hasNearestTarget = true;
                }
                if (TryGetNearestCosmicMechanicEdgeDistance(pos, out float mechEdge, out Vector3 mechPos) && mechEdge < nearestEdgeDist)
                {
                    nearestEdgeDist = mechEdge;
                    nearestTargetPos = mechPos;
                    hasNearestTarget = true;
                }

                float playerDist = hasShipForMines ? Vector3.Distance(shipPosForMines, pos) : float.MaxValue;

                // Repulsão suave para fora do casco quando armada dentro da zona segura + margem
                // Mutuamente exclusiva com atração magnética no mesmo frame para evitar deadlock / vibração.
                bool repelling = false;
                if (m.IsArmed && hasShipForMines && playerDist < CosmicMinePlayerSafeRadius + 2f)
                {
                    float repelSpeed = SpaceCosmicMineRules.ComputeSafeRepulsionSpeed(playerDist);
                    if (repelSpeed > 0.01f)
                    {
                        repelling = true;
                        Vector3 away = pos - shipPosForMines;
                        if (away.sqrMagnitude < 0.0001f)
                            away = -_shipRoot.transform.forward;
                        else
                            away.Normalize();
                        pos += away * (repelSpeed * dt);
                        m.Velocity = Vector3.Lerp(m.Velocity, away * repelSpeed, 1f - Mathf.Exp(-6.0f * dt));
                        playerDist = Vector3.Distance(shipPosForMines, pos);
                    }
                }

                bool magneticLatch = !repelling && hasNearestTarget &&
                    SpaceCosmicMineRules.ShouldMineMagneticLatch(m.IsArmed, nearestEdgeDist, playerDist);
                m.InProximityAlert = m.IsArmed && (nearestEdgeDist <= Mathf.Max(CosmicMineWarningRadius, SpaceCosmicMineRules.LiveTriggerRadius) || magneticLatch);
                if (m.InProximityAlert) anyAlert = true;

                // Atração magnética contra inimigos em MagneticTriggerRadius respeitando a folga unificada de SpaceCosmicMineRules (9,5 m).
                if (magneticLatch)
                {
                    Vector3 toTarget = nearestTargetPos - pos;
                    float distToTarget = toTarget.magnitude;
                    if (distToTarget > 0.1f)
                    {
                        Vector3 pullDir = toTarget / distToTarget;
                        float pullStep = Mathf.Min(MineMagneticPullMaxSpeed * dt, distToTarget);
                        Vector3 candidatePos = pos + pullDir * pullStep;
                        float candidatePlayerDist = hasShipForMines ? Vector3.Distance(shipPosForMines, candidatePos) : float.MaxValue;
                        if (!hasShipForMines ||
                            (SpaceCosmicMineRules.ShouldMineMagneticLatch(m.IsArmed, nearestEdgeDist, candidatePlayerDist)
                             && SpaceCosmicMineRules.ShouldMineProximityDetonateLive(m.IsArmed, 0f, candidatePlayerDist)))
                        {
                            pos = candidatePos;
                            nearestEdgeDist = Mathf.Max(0f, nearestEdgeDist - pullStep);
                            m.Velocity = Vector3.Lerp(m.Velocity, pullDir * MineMagneticPullMaxSpeed, 1f - Mathf.Exp(-4.0f * dt));
                            playerDist = candidatePlayerDist;
                        }
                    }
                }

                m.Go.transform.position = pos;

                // Detonação automática por aproximação em combate real (folga unificada com atração magnética e bloqueada durante intro/cutscene).
                if (!IsCosmicAct1IntroPaused && !IsAct1CutscenePlaying &&
                    SpaceCosmicMineRules.ShouldMineProximityDetonateLive(m.IsArmed, nearestEdgeDist, playerDist))
                {
                    DetonateCosmicMineAtIndex(i, triggeredByRemote: false);
                    continue;
                }

                float spinMult = m.InProximityAlert ? 4.2f : 1.0f;
                if (m.VisualRoot != null)
                    m.VisualRoot.Rotate(new Vector3(16f, 38f, 22f) * (spinMult * dt), Space.Self);

                float blink = 0.5f + 0.5f * Mathf.Sin(Time.time * (m.InProximityAlert ? 22f : 5.5f) + m.SpinSeed);
                if (m.BeaconLight != null)
                {
                    m.BeaconLight.color = m.InProximityAlert
                        ? Color.Lerp(new Color(1.00f, 0.18f, 0.14f), new Color(1.00f, 0.72f, 0.18f), blink)
                        : Color.Lerp(new Color(0.16f, 0.88f, 1.00f), new Color(0.68f, 0.34f, 1.00f), blink);
                    m.BeaconLight.intensity = m.InProximityAlert ? (3.2f + blink * 3.8f) : (1.8f + blink * 1.4f);
                }
                if (m.RadarRing != null)
                {
                    Color ringCol = m.InProximityAlert
                        ? new Color(1.00f, 0.22f, 0.18f, Mathf.Lerp(0.55f, 0.85f, blink))
                        : new Color(0.20f, 0.90f, 1.00f, Mathf.Lerp(0.20f, 0.38f, blink));
                    m.RadarRing.startColor = ringCol;
                    m.RadarRing.endColor = ringCol;
                    m.RadarRing.transform.Rotate(Vector3.up, (m.InProximityAlert ? 110f : 24f) * dt, Space.Self);
                }
            }
            AnyCosmicMineInProximityAlert = anyAlert;
            if (anyAlert && _mineAlertSfxCooldown <= 0f && !IsRwrPreemptingMineAlert && TryConsumeSharedWarningBeep(MineAlertSfxCooldownSeconds))
            {
                _mineAlertSfxCooldown = MineAlertSfxCooldownSeconds;
                EnsureMineAudioAssets();
                PlayMineSfx(_mineAlertClip, 0.24f, pitch: 1.18f);
            }

            // Atualiza explosões orgânicas cromáticas (Vermelho -> Verde -> Roxo -> Roxo Escuro -> Preto Pequeno -> Some)
            float newestAge = float.MaxValue;
            float latestP = 0f;
            Vector3 latestPos = LatestMineExplosionWorldPos;
            bool hasSurvivingExplosion = false;
            Camera mineExpCam = FlightCamera;
            for (int i = _activeMineExplosions.Count - 1; i >= 0; i--)
            {
                var ex = _activeMineExplosions[i];
                ex.Age += dt;
                float p = Mathf.Clamp01(ex.Age / Mathf.Max(0.1f, ex.Duration));
                if (ex.Root == null || p >= 1f)
                {
                    if (ex.Root != null) SafeDestroy(ex.Root);
                    if (ex.CoreMat != null) SafeDestroy(ex.CoreMat);
                    if (ex.OuterMat != null) SafeDestroy(ex.OuterMat);
                    _activeMineExplosions.RemoveAt(i);
                    continue;
                }

                float camFade = ComputeVfxCameraFade(mineExpCam, ex.WorldPos);
                bool showRenderers = camFade > 0.02f;
                if (ex.CoreRenderer != null) ex.CoreRenderer.enabled = showRenderers;
                if (ex.OuterRenderer != null) ex.OuterRenderer.enabled = showRenderers;
                if (ex.ParticleRenderer != null) ex.ParticleRenderer.enabled = showRenderers;

                // Ondas de choque secundárias orgânicas: Verde (t=0.22) e Roxo Escuro implosivo (t=0.54)
                if (!ex.SpawnedGreenWave && p >= 0.22f)
                {
                    ex.SpawnedGreenWave = true;
                    SpawnSpaceShockwaveRing(ex.WorldPos, Quaternion.Euler(90f, 18f, 0f),
                        new Color(0.20f, 0.96f, 0.44f), ex.MaxRadius * 0.30f, Mathf.Min(ex.MaxRadius * 1.55f, 12.5f), 0.48f, maxAlpha: 0.26f);
                }
                if (!ex.SpawnedPurpleWave && p >= 0.54f)
                {
                    ex.SpawnedPurpleWave = true;
                    SpawnSpaceShockwaveRing(ex.WorldPos, Quaternion.Euler(78f, -30f, 15f),
                        new Color(0.58f, 0.16f, 0.96f), Mathf.Min(ex.MaxRadius * 1.15f, 10.0f), ex.MaxRadius * 0.14f, 0.50f, maxAlpha: 0.24f);
                }

                // Curva orgânica de escala: explode rápido -> ferve compacto -> contrai no roxo escuro -> vira bolinha preta pequena e some!
                float scaleNorm;
                if (p < 0.22f)
                {
                    float u = p / 0.22f;
                    scaleNorm = Mathf.Lerp(0.10f, 0.84f, 1f - (1f - u) * (1f - u) * (1f - u));
                }
                else if (p < 0.52f)
                {
                    float u = (p - 0.22f) / 0.30f;
                    scaleNorm = Mathf.Lerp(0.84f, 1.00f, Mathf.Sin(u * Mathf.PI * 0.5f));
                }
                else if (p < 0.84f)
                {
                    float u = (p - 0.52f) / 0.32f;
                    scaleNorm = Mathf.Lerp(1.00f, 0.24f, u * u);
                }
                else
                {
                    // Colapso final: preto pequeno encolhendo até desaparecer!
                    float u = (p - 0.84f) / 0.16f;
                    scaleNorm = Mathf.Lerp(0.24f, 0.04f, u);
                }

                float coreDiam = Mathf.Min(ex.MaxRadius * 2f, 14.0f) * scaleNorm;
                if (ex.CoreSphere != null)
                {
                    ex.CoreSphere.localScale = Vector3.one * coreDiam;
                    ex.CoreSphere.Rotate(new Vector3(14f, 32f, -18f) * dt, Space.Self);
                }
                if (ex.OuterShell != null)
                {
                    float outerScale = Mathf.Min(coreDiam * Mathf.Lerp(1.22f, 1.04f, p), 18.0f);
                    ex.OuterShell.localScale = Vector3.one * outerScale;
                    ex.OuterShell.Rotate(new Vector3(-22f, -28f, 25f) * dt, Space.Self);
                }

                if (ex.CoreMat != null)
                {
                    if (ex.CoreMat.HasProperty("_Progress")) ex.CoreMat.SetFloat("_Progress", p);
                    if (ex.CoreMat.HasProperty("_Alpha")) ex.CoreMat.SetFloat("_Alpha", ex.CoreBaseAlpha * camFade);
                }
                if (ex.OuterMat != null)
                {
                    if (ex.OuterMat.HasProperty("_Progress")) ex.OuterMat.SetFloat("_Progress", Mathf.Clamp01(p * 1.08f));
                    if (ex.OuterMat.HasProperty("_Alpha")) ex.OuterMat.SetFloat("_Alpha", ex.OuterBaseAlpha * camFade);
                }

                // Iluminação dinâmica suave (<= 4.2f) acompanhando progressão e distância da câmera
                if (ex.BlastLight != null)
                {
                    ex.BlastLight.color = EvaluateMineExplosionChromaticColor(p);
                    float lightEnv = p < 0.72f ? Mathf.Lerp(4.2f, 1.8f, p / 0.72f) : Mathf.Lerp(1.8f, 0f, (p - 0.72f) / 0.28f);
                    ex.BlastLight.intensity = lightEnv * camFade;
                }

                if (ex.Age < newestAge)
                {
                    newestAge = ex.Age;
                    latestP = p;
                    latestPos = ex.WorldPos;
                    hasSurvivingExplosion = true;
                }
            }
            if (hasSurvivingExplosion)
            {
                LatestMineExplosionProgress01 = latestP;
                LatestMineExplosionWorldPos = latestPos;
            }
            else
            {
                LatestMineExplosionProgress01 = 0f;
            }
        }

        /// <summary>
        /// Cor contínua da explosão orgânica (usada na luz 3D e na camada CSS/USS do HUD):
        /// Vermelho (0..0.24) -> Verde (0.24..0.50) -> Roxo (0.50..0.74) -> Roxo Escuro (0.74..0.88) -> Preto (0.88..1.0).
        /// </summary>
        public static Color EvaluateMineExplosionChromaticColor(float p)
        {
            p = Mathf.Clamp01(p);
            Color cRed = new Color(1.00f, 0.16f, 0.10f, 1f);
            Color cGreen = new Color(0.18f, 0.96f, 0.42f, 1f);
            Color cPurple = new Color(0.68f, 0.18f, 1.00f, 1f);
            Color cDarkPurple = new Color(0.18f, 0.03f, 0.30f, 1f);
            Color cBlack = new Color(0.02f, 0.01f, 0.03f, 1f);

            if (p < 0.26f) return Color.Lerp(cRed, cGreen, Mathf.SmoothStep(0f, 1f, p / 0.26f));
            if (p < 0.54f) return Color.Lerp(cGreen, cPurple, Mathf.SmoothStep(0f, 1f, (p - 0.26f) / 0.28f));
            if (p < 0.80f) return Color.Lerp(cPurple, cDarkPurple, Mathf.SmoothStep(0f, 1f, (p - 0.54f) / 0.26f));
            return Color.Lerp(cDarkPurple, cBlack, Mathf.SmoothStep(0f, 1f, (p - 0.80f) / 0.20f));
        }

        private void ClearCosmicMinesAndExplosions()
        {
            for (int i = 0; i < _activeCosmicMines.Count; i++)
                if (_activeCosmicMines[i].Go != null) SafeDestroy(_activeCosmicMines[i].Go);
            _activeCosmicMines.Clear();

            for (int i = 0; i < _activeMineExplosions.Count; i++)
            {
                if (_activeMineExplosions[i].Root != null) SafeDestroy(_activeMineExplosions[i].Root);
                if (_activeMineExplosions[i].CoreMat != null) SafeDestroy(_activeMineExplosions[i].CoreMat);
                if (_activeMineExplosions[i].OuterMat != null) SafeDestroy(_activeMineExplosions[i].OuterMat);
            }
            _activeMineExplosions.Clear();

            if (_mineAudioSrc != null)
            {
                SafeDestroy(_mineAudioSrc.gameObject);
                _mineAudioSrc = null;
            }
            for (int v = 0; v < _mineExplodeVoices.Length; v++)
            {
                if (_mineExplodeVoices[v] != null)
                {
                    SafeDestroy(_mineExplodeVoices[v].gameObject);
                    _mineExplodeVoices[v] = null;
                }
            }
            _mineExplodeVoiceCursor = 0;
            _lastMineExplodeSfxTime = -99f;
            if (_mineBlastParticleMat != null)
            {
                SafeDestroy(_mineBlastParticleMat);
                _mineBlastParticleMat = null;
            }
            if (_mineBlastSoftTex != null)
            {
                SafeDestroy(_mineBlastSoftTex);
                _mineBlastSoftTex = null;
            }

            AnyCosmicMineInProximityAlert = false;
            LatestMineExplosionProgress01 = 0f;
            LatestMineExplosionWorldPos = Vector3.zero;
            LastMineExplosionBannerText = "";
            LastMineExplosionBannerTimer = 0f;
            _mineAlertSfxCooldown = 0f;
        }
    }
}
