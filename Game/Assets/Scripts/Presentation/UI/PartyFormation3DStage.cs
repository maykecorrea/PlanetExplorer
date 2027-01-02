using System;
using System.Collections.Generic;
using System.IO;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Characters;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Presentation.Characters;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.Video;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Palco 3D Real de Formação do Grupo (até 5 personagens simultâneos em formação tática 3D).
    /// - Renderiza os modelos 3D reais do esquadrão ativo em uma RenderTexture transparente (1440×900)
    ///   sobre o fundo cósmico em vídeo loop contínuo (priorizando Videos/party_formation_bg.mp4, mudo,
    ///   com fallback para Videos/mothership_bridge_space_bg.mp4 e bg_party_formation_sanctuary.jpg).
    /// - Cada espaço possui um pedestal holográfico 3D no chão (ouro celestial p/ selecionado/líder, ciano p/ aliados).
    /// - Suporta clique direto em cima de qualquer personagem 3D (raycast + profundidade frente→trás),
    ///   órbita horizontal suave, zoom com scroll e projeção de âncoras de tela para placas flutuantes de nome/HP/IA.
    /// </summary>
    public sealed class PartyFormation3DStage : MonoBehaviour
    {
        private static readonly Vector3 StageOrigin = new Vector3(1100f, -6000f, 500f);

        public const int StageTextureWidth = 1440;
        public const int StageTextureHeight = 900;
        public const float StageFieldOfView = 27.5f;
        public const float DefaultOrbitYawDeg = 0f;
        public const float DefaultZoomFactor = 1.0f;
        public const float MinZoomFactor = 0.62f;
        public const float MaxZoomFactor = 1.38f;

        /// <summary>Vídeo cósmico principal em loop contínuo para o fundo da aba GRUPO (existente em StreamingAssets/Videos).</summary>
        public const string PrimaryBackdropVideoRelativePath = "Videos/mothership_bridge_space_bg.mp4";
        /// <summary>Vídeo cósmico secundário de fallback em StreamingAssets/Videos/Loading.</summary>
        public const string FallbackBackdropVideoRelativePath = "Videos/Loading/loading_cosmic_map.mp4";
        /// <summary>Overrides opcionais caso um vídeo exclusivo de formação seja adicionado em StreamingAssets/Videos/.</summary>
        public static readonly string[] CustomBackdropVideoRelativePaths =
        {
            "Videos/party_formation_bg.mp4",
            "Videos/party_stage_bg.mp4",
            "Videos/party_bg.mp4"
        };
        public const int BackdropVideoWidth = 1280;
        public const int BackdropVideoHeight = 720;
        public const float BackdropVideoFadeDurationSec = 0.42f;

        /// <summary>FOV vertical máximo da câmera do palco. Acima disso a perspectiva "estica" os personagens das pontas (efeito grande-angular).</summary>
        public const float MaxCameraFov = 36f;
        /// <summary>Inclinação da câmera (graus). Baixa para os personagens ficarem retos, sem convergência vertical.</summary>
        public const float CameraPitchDeg = 9f;

        public const string GoldPedestalResource = "Textures/UI/party/pedestal_party_slot_gold";
        public const string CyanPedestalResource = "Textures/UI/party/pedestal_party_slot_cyan";

        private sealed class SlotRig
        {
            public int SlotIndex;
            public string UnitId = string.Empty;
            public string ProfileId = string.Empty;
            public string ClassId = string.Empty;
            public string IdleClipName = string.Empty;
            public string Signature = string.Empty;
            public Transform Anchor;
            public Transform PadTransform;
            public MeshRenderer PadRenderer;
            public Material PadMaterial;
            public GameObject CharacterGo;
            public CharacterWeaponAttachmentController WeaponCtrl;
            public ModularAvatarEquipmentAssembler ModularAssembler;
            public HeroAnimationController AnimCtrl;
            public float CharacterHeight = 1.78f;
            public Vector3 TargetLocalPos;
            public float TargetYawDeg;
            public bool Occupied;
        }

        private GameObject _stageRoot;
        private Camera _stageCam;
        private RenderTexture _renderTex;
        private Light _keyLight;
        private Light _rimLight;
        private Light _fillLight;
        private readonly List<Light> _suppressedSceneLights = new List<Light>(8);
        private bool _stageLightsActive;
        private bool _savedFogEnabled;
        private Texture2D _goldPadTex;
        private Texture2D _cyanPadTex;

        // Vídeo de fundo AAA em loop contínuo (RenderTexture dedicado atrás do palco 3D transparente)
        private GameObject _backdropVideoGo;
        private VideoPlayer _backdropVideoPlayer;
        private RenderTexture _backdropVideoRt;
        private readonly List<string> _backdropVideoCandidates = new List<string>(8);
        private int _backdropVideoCandidateIndex;
        private bool _backdropVideoPreparing;
        private bool _backdropVideoPrepared;
        private bool _backdropVideoFailed;
        private float _backdropVideoOpacity;

        private readonly SlotRig[] _slots = new SlotRig[PartyFormationLayoutRules.MaxFormationSlots];

        private PartyFormationKind _formation = PartyFormationKind.VanguardWedge;
        private int _selectedSlotIndex;
        private float _orbitYawDeg = DefaultOrbitYawDeg;
        private float _targetOrbitYawDeg = DefaultOrbitYawDeg;
        private float _zoomFactor = DefaultZoomFactor;
        private float _targetZoomFactor = DefaultZoomFactor;
        private float _selectPulseRemaining;
        private bool _stageVisible;
        private int _occupiedCount;
        private float _spreadFactor = 1f;
        private float _distanceFactor = 1f;

        private const float SelectPulseDuration = 0.55f;
        private const float BaseKeyIntensity = 1.95f;
        private const float BaseRimIntensity = 1.42f;
        private const float BaseFillIntensity = 0.92f;
        private static readonly Color BaseRimColor = new Color(0.32f, 0.88f, 1.00f);
        private static readonly Color PulseRimColor = new Color(1.00f, 0.86f, 0.42f);

        public RenderTexture StageTexture => _renderTex;
        public Camera StageCamera => _stageCam;
        public bool IsStageVisible => _stageVisible;
        public PartyFormationKind ActiveFormation => _formation;
        public int SelectedSlotIndex => _selectedSlotIndex;
        public int OccupiedSlotCount => _occupiedCount;

        public RenderTexture BackdropVideoTexture => _backdropVideoRt;
        public VideoPlayer BackdropVideoPlayer => _backdropVideoPlayer;
        public bool IsBackdropVideoPreparing => _backdropVideoPreparing;
        public bool IsBackdropVideoPrepared => _backdropVideoPrepared;
        public bool IsBackdropVideoPlaying => _backdropVideoPlayer != null && _backdropVideoPlayer.isPlaying;
        public bool IsBackdropVideoMuted => _backdropVideoPlayer == null || _backdropVideoPlayer.audioOutputMode == VideoAudioOutputMode.None;
        public bool IsBackdropVideoLooping => _backdropVideoPlayer != null && _backdropVideoPlayer.isLooping;
        public bool IsUsingStaticBackdropFallback => !_backdropVideoPrepared || _backdropVideoFailed || _backdropVideoRt == null;
        public float BackdropVideoOpacity => _backdropVideoOpacity;
        public string ActiveBackdropVideoUrl => _backdropVideoPlayer != null ? _backdropVideoPlayer.url : string.Empty;

        /// <summary>
        /// Retorna o caminho completo do primeiro vídeo existente em StreamingAssets para o fundo da aba GRUPO
        /// (priorizando overrides de party → mothership_bridge_space_bg.mp4 → loading_cosmic_map.mp4).
        /// </summary>
        public static string ResolveExistingBackdropVideoFullPath(string streamingAssetsRoot, string primaryOverrideRelativePath = null)
        {
            if (string.IsNullOrWhiteSpace(streamingAssetsRoot)) return string.Empty;

            string Check(string rel)
            {
                if (string.IsNullOrWhiteSpace(rel)) return string.Empty;
                string full = Path.Combine(streamingAssetsRoot, rel);
                return File.Exists(full) ? full : string.Empty;
            }

            if (!string.IsNullOrWhiteSpace(primaryOverrideRelativePath))
            {
                string custom = Check(primaryOverrideRelativePath);
                if (!string.IsNullOrEmpty(custom)) return custom;
            }

            for (int i = 0; i < CustomBackdropVideoRelativePaths.Length; i++)
            {
                string found = Check(CustomBackdropVideoRelativePaths[i]);
                if (!string.IsNullOrEmpty(found)) return found;
            }

            string primary = Check(PrimaryBackdropVideoRelativePath);
            if (!string.IsNullOrEmpty(primary)) return primary;

            return Check(FallbackBackdropVideoRelativePath);
        }

        /// <summary>
        /// Monta a lista ordenada de URLs candidatas (URI file:// + caminho bruto Windows) para eliminar falhas
        /// silenciosas de VideoPlayer com espaços/acentos no diretório de instalação.
        /// </summary>
        public static List<string> ResolveBackdropVideoCandidates(string streamingAssetsRoot, string primaryOverrideRelativePath = null)
        {
            var list = new List<string>(8);
            if (string.IsNullOrWhiteSpace(streamingAssetsRoot)) return list;

            void TryAdd(string rel)
            {
                if (string.IsNullOrWhiteSpace(rel)) return;
                string full = Path.Combine(streamingAssetsRoot, rel);
                if (!File.Exists(full)) return;
                try
                {
                    string uri = new Uri(full).AbsoluteUri;
                    if (!list.Contains(uri)) list.Add(uri);
                }
                catch (Exception) { /* segue para o caminho bruto */ }
                if (!list.Contains(full)) list.Add(full);
            }

            if (!string.IsNullOrWhiteSpace(primaryOverrideRelativePath))
                TryAdd(primaryOverrideRelativePath);
            for (int i = 0; i < CustomBackdropVideoRelativePaths.Length; i++)
                TryAdd(CustomBackdropVideoRelativePaths[i]);
            TryAdd(PrimaryBackdropVideoRelativePath);
            TryAdd(FallbackBackdropVideoRelativePath);
            return list;
        }

        public void EnsureBuilt()
        {
            EnsureRenderTexture();
            if (_stageRoot != null) return;
            BuildRig();
        }

        /// <summary>
        /// Inicializa o VideoPlayer mudo em loop contínuo e seu RenderTexture dedicado atrás da formação 3D.
        /// Faz fallback automático para a imagem estática caso o arquivo não exista ou ocorra erro de decodificação.
        /// </summary>
        public bool EnsureBackdropVideoInitialized(bool allowInEditMode = false, string streamingAssetsOverride = null)
        {
            if (_backdropVideoFailed) return false;
            if (_backdropVideoPlayer != null && _backdropVideoRt != null) return true;
            if (!Application.isPlaying && !allowInEditMode) return false;

            string rootPath = string.IsNullOrWhiteSpace(streamingAssetsOverride)
                ? Application.streamingAssetsPath
                : streamingAssetsOverride;

            _backdropVideoCandidates.Clear();
            _backdropVideoCandidates.AddRange(ResolveBackdropVideoCandidates(rootPath));
            if (_backdropVideoCandidates.Count == 0)
            {
                _backdropVideoFailed = true;
                _backdropVideoPreparing = false;
                _backdropVideoPrepared = false;
                _backdropVideoOpacity = 0f;
                return false;
            }

            if (_backdropVideoRt == null)
            {
                _backdropVideoRt = new RenderTexture(BackdropVideoWidth, BackdropVideoHeight, 0, RenderTextureFormat.ARGB32)
                {
                    name = "PartyFormationBackdropVideoRT",
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Bilinear
                };
                _backdropVideoRt.Create();
            }

            if (_backdropVideoGo == null)
            {
                _backdropVideoGo = new GameObject("PartyFormationBackdropVideoPlayer");
                if (_stageRoot != null)
                    _backdropVideoGo.transform.SetParent(_stageRoot.transform, false);
                else
                    _backdropVideoGo.transform.SetParent(transform, false);
            }

            if (_backdropVideoPlayer == null)
            {
                _backdropVideoPlayer = _backdropVideoGo.AddComponent<VideoPlayer>();
                _backdropVideoPlayer.playOnAwake = false;
                _backdropVideoPlayer.isLooping = true;
                _backdropVideoPlayer.skipOnDrop = true;
                _backdropVideoPlayer.waitForFirstFrame = false;
                _backdropVideoPlayer.audioOutputMode = VideoAudioOutputMode.None;
                _backdropVideoPlayer.controlledAudioTrackCount = 0;
                _backdropVideoPlayer.timeUpdateMode = VideoTimeUpdateMode.UnscaledGameTime;
                _backdropVideoPlayer.renderMode = VideoRenderMode.RenderTexture;
                _backdropVideoPlayer.targetTexture = _backdropVideoRt;
                _backdropVideoPlayer.aspectRatio = VideoAspectRatio.FitOutside;
                _backdropVideoPlayer.source = VideoSource.Url;

                _backdropVideoPlayer.prepareCompleted += OnBackdropVideoPrepared;
                _backdropVideoPlayer.errorReceived += OnBackdropVideoError;
                _backdropVideoPlayer.loopPointReached += OnBackdropVideoLoopPointReached;
            }

            StartBackdropVideoCandidate(0);
            return true;
        }

        private void StartBackdropVideoCandidate(int index)
        {
            if (_backdropVideoPlayer == null || index < 0 || index >= _backdropVideoCandidates.Count)
            {
                _backdropVideoFailed = true;
                _backdropVideoPreparing = false;
                _backdropVideoPrepared = false;
                _backdropVideoOpacity = 0f;
                return;
            }

            _backdropVideoCandidateIndex = index;
            _backdropVideoPreparing = false;
            _backdropVideoPrepared = false;
            _backdropVideoOpacity = 0f;
            _backdropVideoPlayer.url = _backdropVideoCandidates[index];
            if (Application.isPlaying && SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null)
            {
                _backdropVideoPreparing = true;
                _backdropVideoPlayer.Prepare();
            }
        }

        private void OnBackdropVideoPrepared(VideoPlayer vp)
        {
            _backdropVideoPreparing = false;
            _backdropVideoPrepared = true;
            _backdropVideoFailed = false;
            if (vp != null)
            {
                // Áudio permanece 100% desligado via AudioOutputMode.None (só silencia track direta se modo fosse Direct).
                if (vp.audioOutputMode == VideoAudioOutputMode.Direct && vp.audioTrackCount > 0)
                    vp.SetDirectAudioMute(0, true);
                if (_stageVisible && Application.isPlaying)
                    vp.Play();
            }
        }

        private void OnBackdropVideoLoopPointReached(VideoPlayer vp)
        {
            if (_stageVisible && Application.isPlaying && vp != null && !vp.isPlaying)
                vp.Play();
        }

        private void OnBackdropVideoError(VideoPlayer vp, string message)
        {
            _backdropVideoPreparing = false;
            int next = _backdropVideoCandidateIndex + 1;
            if (next < _backdropVideoCandidates.Count)
            {
                StartBackdropVideoCandidate(next);
                return;
            }

            _backdropVideoFailed = true;
            _backdropVideoPrepared = false;
            _backdropVideoOpacity = 0f;
        }

        /// <summary>Pausa a decodificação do vídeo de fundo quando o jogador sai da aba GRUPO ou fecha a ficha.</summary>
        public void PauseBackdropVideo()
        {
            if (_backdropVideoPlayer != null && _backdropVideoPlayer.isPlaying)
                _backdropVideoPlayer.Pause();
        }

        /// <summary>Prepara ou retoma a reprodução contínua do vídeo de fundo quando a aba GRUPO está ativa.</summary>
        public void ResumeOrPrepareBackdropVideo()
        {
            if (!EnsureBackdropVideoInitialized()) return;
            if (_backdropVideoPlayer == null || _backdropVideoFailed) return;

            if (_backdropVideoPrepared)
            {
                if (Application.isPlaying && !_backdropVideoPlayer.isPlaying)
                    _backdropVideoPlayer.Play();
            }
            else if (!_backdropVideoPreparing
                && Application.isPlaying
                && SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null
                && !_backdropVideoPlayer.isPrepared)
            {
                _backdropVideoPreparing = true;
                _backdropVideoPlayer.Prepare();
            }
        }

        /// <summary>Libera imediatamente VideoPlayer e RenderTexture dedicado sem vazamento de VRAM.</summary>
        public void ReleaseBackdropVideoResources()
        {
            if (_backdropVideoPlayer != null)
            {
                _backdropVideoPlayer.prepareCompleted -= OnBackdropVideoPrepared;
                _backdropVideoPlayer.errorReceived -= OnBackdropVideoError;
                _backdropVideoPlayer.loopPointReached -= OnBackdropVideoLoopPointReached;
                _backdropVideoPlayer.Stop();
                _backdropVideoPlayer.targetTexture = null;
                SafeDestroy(_backdropVideoPlayer);
                _backdropVideoPlayer = null;
            }
            if (_backdropVideoGo != null)
            {
                SafeDestroy(_backdropVideoGo);
                _backdropVideoGo = null;
            }
            if (_backdropVideoRt != null)
            {
                _backdropVideoRt.Release();
                SafeDestroy(_backdropVideoRt);
                _backdropVideoRt = null;
            }
            _backdropVideoCandidates.Clear();
            _backdropVideoCandidateIndex = 0;
            _backdropVideoPreparing = false;
            _backdropVideoPrepared = false;
            _backdropVideoFailed = false;
            _backdropVideoOpacity = 0f;
        }

        /// <summary>Hook determinístico para testes EditMode simulando conclusão de prepareCompleted.</summary>
        public void NotifyBackdropVideoPreparedForTests(float initialOpacity = 0f)
        {
            _backdropVideoPreparing = false;
            _backdropVideoPrepared = true;
            _backdropVideoFailed = false;
            _backdropVideoOpacity = Mathf.Clamp01(initialOpacity);
        }

        /// <summary>Hook determinístico para testes EditMode simulando falha de vídeo e fallback estático.</summary>
        public void SimulateBackdropVideoFailureForTests()
        {
            _backdropVideoCandidateIndex = _backdropVideoCandidates.Count;
            OnBackdropVideoError(_backdropVideoPlayer, "simulated_test_error");
        }

        /// <summary>Avança o fade-in do vídeo de fundo em deltaTime segundos (usado em Update e testes).</summary>
        public float AdvanceBackdropVideoFade(float dt)
        {
            if (!_backdropVideoPrepared || _backdropVideoFailed || _backdropVideoRt == null)
            {
                _backdropVideoOpacity = 0f;
                return _backdropVideoOpacity;
            }
            float step = dt > 0f ? (dt / Mathf.Max(0.05f, BackdropVideoFadeDurationSec)) : 0f;
            _backdropVideoOpacity = Mathf.MoveTowards(_backdropVideoOpacity, 1f, step);
            return _backdropVideoOpacity;
        }

        public void SetStageVisible(bool visible)
        {
            _stageVisible = visible;
            if (_stageCam != null)
                _stageCam.enabled = visible;

            if (visible)
                ResumeOrPrepareBackdropVideo();
            else
                PauseBackdropVideo();

            for (int i = 0; i < _slots.Length; i++)
            {
                var s = _slots[i];
                if (s == null || s.AnimCtrl == null) continue;
                if (visible)
                {
                    s.AnimCtrl.UseUnscaledTime = true;
                    s.AnimCtrl.BypassStanceYawCorrection = true;
                    if (s.AnimCtrl.PlaybackFrozen) s.AnimCtrl.SetPlaybackFrozen(false);
                }
            }
        }

        public void SyncSquad(
            IReadOnlyList<CombatUnitState> activeSquad,
            PartyFormationKind formation,
            string selectedUnitId,
            bool isFemaleMainHero,
            AvatarCustomizationData sessionAvatar = null)
        {
            EnsureBuilt();
            _formation = formation;
            int count = activeSquad != null ? Mathf.Min(PartyFormationLayoutRules.MaxFormationSlots, activeSquad.Count) : 0;
            _occupiedCount = count;

            var usedIdleClips = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            int resolvedSelected = -1;
            for (int i = 0; i < _slots.Length; i++)
            {
                var slot = _slots[i];
                var pose = PartyFormationLayoutRules.GetSlotPose(_formation, i);
                slot.TargetLocalPos = new Vector3(pose.X * _spreadFactor, 0f, pose.Z);
                slot.TargetYawDeg = pose.YawDeg;

                CombatUnitState unit = i < count ? activeSquad[i] : null;
                if (unit == null)
                {
                    slot.Occupied = false;
                    slot.UnitId = string.Empty;
                    slot.ProfileId = string.Empty;
                    slot.ClassId = string.Empty;
                    slot.IdleClipName = string.Empty;
                    slot.Signature = string.Empty;
                    DestroySlotCharacter(slot);
                    if (!Application.isPlaying)
                        slot.Anchor.localPosition = slot.TargetLocalPos;
                    continue;
                }

                slot.Occupied = true;
                slot.UnitId = unit.UnitId ?? string.Empty;
                if (!string.IsNullOrEmpty(selectedUnitId)
                    && string.Equals(slot.UnitId, selectedUnitId, StringComparison.OrdinalIgnoreCase))
                {
                    resolvedSelected = i;
                }

                bool hasDistinctIdentity = CharacterActionProfileCatalog.HasDistinctNonAvatarIdentity(unit);
                bool isMainHero = PartyLeaderSwitchRules.IsProtagonistUnit(unit) || (!hasDistinctIdentity && i == 0);
                CharacterActionProfileCatalog.ResolveStageModelAndProfileForUnit(
                    unit,
                    sessionAvatar,
                    isMainHero: isMainHero,
                    isFemaleHero: isFemaleMainHero,
                    out string modelPath,
                    out string profileId);

                slot.ProfileId = profileId ?? string.Empty;
                slot.ClassId = !string.IsNullOrWhiteSpace(unit.ArcanaClassId) ? unit.ArcanaClassId : slot.ProfileId;

                string idleLookupId = ResolveIdleLookupIdForSlot(modelPath, profileId, unit);
                string distinctIdleClip = CharacterIdlePersonalityCatalog.ResolveDistinctPartySlotIdleClip(
                    idleLookupId, i, usedIdleClips);
                slot.IdleClipName = distinctIdleClip;

                string sig = $"{unit.UnitId}|{unit.ArcanaClassId}|{unit.BodyPresetId}|{profileId}|{modelPath}|{distinctIdleClip}|{unit.EquippedWeaponId}|{unit.EquippedShieldOrOffhandId}|{unit.EquippedHeadpieceId}|{unit.EquippedArmorId}|{unit.EquippedArmId}|{unit.EquippedForearmId}|{unit.EquippedGlovesId}|{unit.EquippedLegShinKneeId}|{unit.EquippedFeetId}";
                bool respawned = !string.Equals(slot.Signature, sig, StringComparison.Ordinal) || slot.CharacterGo == null;
                if (respawned)
                {
                    slot.Signature = sig;
                    SpawnSlotCharacter(slot, modelPath, profileId, unit, distinctIdleClip);
                    slot.Anchor.localPosition = slot.TargetLocalPos;
                    if (slot.CharacterGo != null)
                        slot.CharacterGo.transform.localRotation = Quaternion.Euler(0f, slot.TargetYawDeg, 0f);
                }
                else if (!Application.isPlaying)
                {
                    slot.Anchor.localPosition = slot.TargetLocalPos;
                    if (slot.CharacterGo != null)
                        slot.CharacterGo.transform.localRotation = Quaternion.Euler(0f, slot.TargetYawDeg, 0f);
                }
            }

            if (resolvedSelected < 0 && count > 0)
                resolvedSelected = 0;
            _selectedSlotIndex = Mathf.Max(0, resolvedSelected);

            RefreshPedestalVisuals(immediate: !Application.isPlaying);
            ApplyCameraTransform();
            RenderSingleFrame();
        }

        private static string ResolveIdleLookupIdForSlot(string characterResourcePath, string profileId, CombatUnitState unit)
        {
            // Prioridade 1: postura idle única e icônica da Classe Arcana ativa do membro (22 Arcanas + Arconte do Éter)
            if (unit != null && !string.IsNullOrWhiteSpace(unit.ArcanaClassId))
            {
                string classIdleId = CharacterIdlePersonalityCatalog.ResolveUniqueClassIdleId(unit.ArcanaClassId);
                if (!string.IsNullOrEmpty(classIdleId))
                    return classIdleId;
            }

            string idleProfileId = profileId;
            if (!string.IsNullOrEmpty(characterResourcePath)
                && characterResourcePath.IndexOf("Avatars/Avatar_", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                string presetToken = (unit != null && !string.IsNullOrWhiteSpace(unit.BodyPresetId))
                    ? unit.BodyPresetId
                    : System.IO.Path.GetFileNameWithoutExtension(characterResourcePath);
                string avIdle = CharacterIdlePersonalityCatalog.ResolveId(presetToken);
                if (!string.IsNullOrEmpty(avIdle))
                    idleProfileId = avIdle;
            }
            if (string.IsNullOrWhiteSpace(idleProfileId) && unit != null && !string.IsNullOrWhiteSpace(unit.UnitId))
                idleProfileId = unit.UnitId;
            return !string.IsNullOrWhiteSpace(idleProfileId) ? idleProfileId : characterResourcePath;
        }

        /// <summary>
        /// Sincroniza ao vivo a armadura modular 3D e armas de um membro já montado no palco de formação
        /// imediatamente após equipar/desequipar no menu, sem destruir/reinstanciar o boneco.
        /// </summary>
        public void RefreshSlotEquipment(CombatUnitState unit)
        {
            if (unit == null || _stageRoot == null) return;
            bool updatedAny = false;
            for (int i = 0; i < _slots.Length; i++)
            {
                var slot = _slots[i];
                if (slot == null || !slot.Occupied || slot.CharacterGo == null) continue;
                if (!string.Equals(slot.UnitId, unit.UnitId, StringComparison.OrdinalIgnoreCase)) continue;

                var modular = slot.CharacterGo.GetComponent<ModularAvatarEquipmentAssembler>()
                              ?? slot.CharacterGo.AddComponent<ModularAvatarEquipmentAssembler>();
                string activeProfile = slot.WeaponCtrl != null && !string.IsNullOrEmpty(slot.WeaponCtrl.ActiveProfileId)
                    ? slot.WeaponCtrl.ActiveProfileId
                    : (unit.ArcanaClassId ?? string.Empty);
                modular.ApplyLoadout(unit, ResolveGenderForSlot(unit, activeProfile));

                if (slot.WeaponCtrl != null)
                {
                    if (Hero3DInspectionStage.ShowWeaponsOnStage)
                        slot.WeaponCtrl.ApplyLoadoutForUnit(unit, activeProfile);
                    else
                        slot.WeaponCtrl.ClearWeapons();
                }

                // Mantém assinatura coerente para não forçar respawn desnecessário na próxima troca de aba
                slot.Signature = string.Empty;
                updatedAny = true;
            }
            if (updatedAny)
            {
                Ui3DStageIsolation.SetLayerRecursive(_stageRoot);
                if (!Application.isPlaying || !_stageVisible)
                    RenderSingleFrame();
            }
        }

        public void SetFormation(PartyFormationKind formation)
        {
            if (_formation == formation) return;
            _formation = formation;
            for (int i = 0; i < _slots.Length; i++)
            {
                if (_slots[i] == null) continue;
                var pose = PartyFormationLayoutRules.GetSlotPose(_formation, i);
                _slots[i].TargetLocalPos = new Vector3(pose.X * _spreadFactor, 0f, pose.Z);
                _slots[i].TargetYawDeg = pose.YawDeg;
                if (!Application.isPlaying)
                {
                    _slots[i].Anchor.localPosition = _slots[i].TargetLocalPos;
                    if (_slots[i].CharacterGo != null)
                        _slots[i].CharacterGo.transform.localRotation = Quaternion.Euler(0f, _slots[i].TargetYawDeg, 0f);
                }
            }
            if (!Application.isPlaying || !_stageVisible)
                RenderSingleFrame();
        }

        public void SetSelectedSlot(int slotIndex, bool triggerReaction = true)
        {
            int clamped = Mathf.Clamp(slotIndex, 0, _slots.Length - 1);
            bool changed = _selectedSlotIndex != clamped;
            _selectedSlotIndex = clamped;
            RefreshPedestalVisuals(immediate: !Application.isPlaying);

            if (triggerReaction && (changed || _selectPulseRemaining <= 0.05f))
            {
                _selectPulseRemaining = SelectPulseDuration;
                var slot = _slots[_selectedSlotIndex];
                if (slot != null && slot.AnimCtrl != null && Application.isPlaying)
                {
                    string reactionKey = !string.IsNullOrEmpty(slot.ProfileId) ? slot.ProfileId : slot.UnitId;
                    string clipName = CharacterIdlePersonalityCatalog.ResolveShowcaseClickReactionClip(
                        reactionKey, slot.ClassId, slot.SlotIndex, out float dur);
                    slot.AnimCtrl.UseUnscaledTime = true;
                    slot.AnimCtrl.BypassStanceYawCorrection = true;
                    slot.AnimCtrl.PlayShowcaseReactionClip(clipName, dur);
                }
            }

            if (!Application.isPlaying || !_stageVisible)
                RenderSingleFrame();
        }

        /// <summary>
        /// Dispara uma postura de guerreiro coerente com a Atitude de IA escolhida (Agressivo, Defensivo, Passivo, Seguir)
        /// no aliado selecionado — 1 variação distinta por personagem, sem ajoelhar/rezar.
        /// </summary>
        public void PlayAttitudeReaction(int slotIndex, PartnerAiMode mode)
        {
            int clamped = Mathf.Clamp(slotIndex, 0, _slots.Length - 1);
            var slot = _slots[clamped];
            if (slot == null || !slot.Occupied || slot.AnimCtrl == null) return;

            _selectPulseRemaining = SelectPulseDuration;
            if (Application.isPlaying)
            {
                string charKey = !string.IsNullOrEmpty(slot.ProfileId) ? slot.ProfileId : slot.UnitId;
                string clipName = CharacterIdlePersonalityCatalog.ResolveAttitudeReactionClip(
                    mode.ToString(), charKey, slot.SlotIndex, out float dur);
                slot.AnimCtrl.UseUnscaledTime = true;
                slot.AnimCtrl.BypassStanceYawCorrection = true;
                slot.AnimCtrl.PlayShowcaseReactionClip(clipName, dur);
            }
            if (!Application.isPlaying || !_stageVisible)
                RenderSingleFrame();
        }

        /// <summary>
        /// Dispara posturas de guerreiro individuais e distintas em TODOS os aliados do palco
        /// ao acionar uma Ordem Rápida de grupo (Agressivo, Defensivo, Passivo ou Seguir).
        /// </summary>
        public void PlayPartyWideAttitudeReaction(PartnerAiMode mode)
        {
            _selectPulseRemaining = SelectPulseDuration;
            for (int i = 0; i < _slots.Length; i++)
            {
                var slot = _slots[i];
                if (slot == null || !slot.Occupied || slot.AnimCtrl == null) continue;
                if (Application.isPlaying)
                {
                    string charKey = !string.IsNullOrEmpty(slot.ProfileId) ? slot.ProfileId : slot.UnitId;
                    string clipName = CharacterIdlePersonalityCatalog.ResolveAttitudeReactionClip(
                        mode.ToString(), charKey, slot.SlotIndex, out float dur);
                    slot.AnimCtrl.UseUnscaledTime = true;
                    slot.AnimCtrl.BypassStanceYawCorrection = true;
                    slot.AnimCtrl.PlayShowcaseReactionClip(clipName, dur);
                }
            }
            if (!Application.isPlaying || !_stageVisible)
                RenderSingleFrame();
        }

        public void OrbitHorizontal(float deltaYawDegrees)
        {
            _targetOrbitYawDeg = Mathf.Clamp(_targetOrbitYawDeg + deltaYawDegrees, -58f, 58f);
            if (!Application.isPlaying)
            {
                _orbitYawDeg = _targetOrbitYawDeg;
                ApplyCameraTransform();
                RenderSingleFrame();
            }
        }

        public void ZoomCamera(float wheelDeltaY)
        {
            if (float.IsNaN(wheelDeltaY) || float.IsInfinity(wheelDeltaY) || Mathf.Abs(wheelDeltaY) < 0.0001f)
                return;
            float steps = Mathf.Sign(wheelDeltaY) * Mathf.Clamp(Mathf.Abs(wheelDeltaY) / 3f, 0.35f, 2.5f);
            _targetZoomFactor = Mathf.Clamp(_targetZoomFactor * Mathf.Pow(1.12f, steps), MinZoomFactor, MaxZoomFactor);
            if (!Application.isPlaying)
            {
                _zoomFactor = _targetZoomFactor;
                ApplyCameraTransform();
                RenderSingleFrame();
            }
        }

        public void ResetCamera()
        {
            _targetOrbitYawDeg = DefaultOrbitYawDeg;
            _targetZoomFactor = DefaultZoomFactor;
            if (!Application.isPlaying)
            {
                _orbitYawDeg = _targetOrbitYawDeg;
                _zoomFactor = _targetZoomFactor;
                ApplyCameraTransform();
                RenderSingleFrame();
            }
        }

        /// <summary>
        /// Faz picking 3D direto no palco usando coordenadas normalizadas top-left (u: 0..1 esq→dir, v: 0..1 topo→base).
        /// Retorna o índice do espaço (0..4) atingido — priorizando o personagem 3D mais próximo da câmera.
        /// </summary>
        public int PickSlotAtNormalizedViewport(float u, float v, out string unitId)
        {
            unitId = string.Empty;
            if (_stageCam == null || _stageRoot == null) return -1;

            float vx = Mathf.Clamp01(u);
            float vy = Mathf.Clamp01(1f - v);
            Ray ray = _stageCam.ViewportPointToRay(new Vector3(vx, vy, 0f));

            int bestSlot = -1;
            float bestDist = float.MaxValue;

            // 1) Testa primeiro os personagens 3D ativos (caixa de colisão ajustada à silhueta real)
            for (int i = 0; i < _slots.Length; i++)
            {
                var slot = _slots[i];
                if (slot == null || !slot.Occupied || slot.Anchor == null) continue;

                Vector3 center = slot.Anchor.position + Vector3.up * (slot.CharacterHeight * 0.52f);
                Vector3 size = new Vector3(0.92f, Mathf.Max(1.65f, slot.CharacterHeight * 1.06f), 0.92f);
                Bounds box = new Bounds(center, size);
                if (box.IntersectRay(ray, out float hitDist) && hitDist < bestDist)
                {
                    bestDist = hitDist;
                    bestSlot = i;
                    unitId = slot.UnitId;
                }
            }

            if (bestSlot >= 0) return bestSlot;

            // 2) Fallback: clique no disco/pedestal holográfico do personagem (ou vaga vazia)
            for (int i = 0; i < _slots.Length; i++)
            {
                var slot = _slots[i];
                if (slot == null || slot.Anchor == null) continue;

                Bounds padBounds = new Bounds(slot.Anchor.position + Vector3.up * 0.14f, new Vector3(1.18f, 0.34f, 1.18f));
                if (padBounds.IntersectRay(ray, out float hitDist) && hitDist < bestDist)
                {
                    bestDist = hitDist;
                    bestSlot = i;
                    unitId = slot.Occupied ? slot.UnitId : string.Empty;
                }
            }

            return bestSlot;
        }

        /// <summary>
        /// Projeta a cabeça e os pés de um espaço da formação para coordenadas normalizadas top-left (0..1)
        /// dentro da imagem do palco, permitindo ancorar placas flutuantes diretamente sobre cada personagem 3D.
        /// </summary>
        public bool TryGetSlotScreenAnchors(int slotIndex, out Vector2 headTopLeftUv, out Vector2 feetTopLeftUv)
        {
            headTopLeftUv = new Vector2(0.5f, 0.25f);
            feetTopLeftUv = new Vector2(0.5f, 0.72f);
            if (_stageCam == null || slotIndex < 0 || slotIndex >= _slots.Length) return false;
            var slot = _slots[slotIndex];
            if (slot == null || slot.Anchor == null) return false;

            Vector3 feetWorld = slot.Anchor.position;
            float headY = slot.Occupied ? Mathf.Max(1.65f, slot.CharacterHeight + 0.14f) : 0.48f;
            Vector3 headWorld = feetWorld + Vector3.up * headY;

            Vector3 hp = _stageCam.WorldToViewportPoint(headWorld);
            Vector3 fp = _stageCam.WorldToViewportPoint(feetWorld);
            if (hp.z <= 0.05f || fp.z <= 0.05f) return false;

            headTopLeftUv = new Vector2(hp.x, 1f - hp.y);
            feetTopLeftUv = new Vector2(fp.x, 1f - fp.y);
            return true;
        }

        public string GetUnitIdAtSlot(int slotIndex)
        {
            if (slotIndex < 0 || slotIndex >= _slots.Length || _slots[slotIndex] == null || !_slots[slotIndex].Occupied)
                return string.Empty;
            return _slots[slotIndex].UnitId;
        }

        public bool IsSlotOccupied(int slotIndex)
        {
            return slotIndex >= 0 && slotIndex < _slots.Length && _slots[slotIndex] != null && _slots[slotIndex].Occupied;
        }

        private void Update()
        {
            if (!_stageVisible || _stageRoot == null) return;

            float dt = Mathf.Clamp(Time.unscaledDeltaTime, 0.001f, 0.05f);
            AdvanceBackdropVideoFade(dt);
            float k = 1f - Mathf.Exp(-10f * dt);

            bool camDirty = false;
            if (Mathf.Abs(_orbitYawDeg - _targetOrbitYawDeg) > 0.01f)
            {
                _orbitYawDeg = Mathf.Lerp(_orbitYawDeg, _targetOrbitYawDeg, k);
                camDirty = true;
            }
            if (Mathf.Abs(_zoomFactor - _targetZoomFactor) > 0.0005f)
            {
                _zoomFactor = Mathf.Lerp(_zoomFactor, _targetZoomFactor, k);
                camDirty = true;
            }
            if (camDirty) ApplyCameraTransform();

            for (int i = 0; i < _slots.Length; i++)
            {
                var slot = _slots[i];
                if (slot == null || slot.Anchor == null) continue;

                // Deslocamento suave ao alternar entre as 4 formações táticas
                if ((slot.Anchor.localPosition - slot.TargetLocalPos).sqrMagnitude > 0.0001f)
                    slot.Anchor.localPosition = Vector3.Lerp(slot.Anchor.localPosition, slot.TargetLocalPos, k);

                if (slot.CharacterGo != null)
                {
                    Quaternion wantRot = Quaternion.Euler(0f, slot.TargetYawDeg, 0f);
                    slot.CharacterGo.transform.localRotation = Quaternion.Slerp(slot.CharacterGo.transform.localRotation, wantRot, k);
                }

                // Rotação sutil do disco holográfico sob os pés (mais rápida no personagem selecionado)
                if (slot.PadTransform != null)
                {
                    float spin = i == _selectedSlotIndex ? 22f : (slot.Occupied ? 8f : 4f);
                    slot.PadTransform.Rotate(0f, spin * dt, 0f, Space.Self);
                }
            }

            if (_selectPulseRemaining > 0f)
            {
                _selectPulseRemaining = Mathf.Max(0f, _selectPulseRemaining - dt);
                float env = Mathf.Sin((_selectPulseRemaining / SelectPulseDuration) * Mathf.PI);
                if (_rimLight != null)
                {
                    _rimLight.intensity = BaseRimIntensity + env * 1.25f;
                    _rimLight.color = Color.Lerp(BaseRimColor, PulseRimColor, env * 0.85f);
                }
                if (_selectPulseRemaining <= 0f && _rimLight != null)
                {
                    _rimLight.intensity = BaseRimIntensity;
                    _rimLight.color = BaseRimColor;
                }
            }
        }

        private bool IsOwnStageLight(Light l) => l == _keyLight || l == _rimLight || l == _fillLight;

        private bool BeginStageLights()
        {
            if (_stageLightsActive) return false;
            _stageLightsActive = true;
            _savedFogEnabled = RenderSettings.fog;
            RenderSettings.fog = false;
            _suppressedSceneLights.Clear();

            var sceneLights = FindObjectsByType<Light>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < sceneLights.Length; i++)
            {
                var l = sceneLights[i];
                if (l == null || !l.enabled || l.type != LightType.Directional || IsOwnStageLight(l))
                    continue;
                l.enabled = false;
                _suppressedSceneLights.Add(l);
            }

            if (_keyLight != null) _keyLight.enabled = true;
            if (_rimLight != null) _rimLight.enabled = true;
            if (_fillLight != null) _fillLight.enabled = true;
            Ui3DStageIsolation.SetLayerRecursive(_stageRoot);
            return true;
        }

        private void EndStageLights()
        {
            if (!_stageLightsActive) return;
            _stageLightsActive = false;
            RenderSettings.fog = _savedFogEnabled;

            if (_keyLight != null) _keyLight.enabled = false;
            if (_rimLight != null) _rimLight.enabled = false;
            if (_fillLight != null) _fillLight.enabled = false;

            for (int i = 0; i < _suppressedSceneLights.Count; i++)
            {
                var l = _suppressedSceneLights[i];
                if (l != null) l.enabled = true;
            }
            _suppressedSceneLights.Clear();
        }

        public void RenderSingleFrame()
        {
            if (_stageCam == null || _renderTex == null || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
                return;

            bool ownedLights = BeginStageLights();

            for (int i = 0; i < _slots.Length; i++)
            {
                var go = _slots[i]?.CharacterGo;
                if (go == null) continue;
                var driver = go.GetComponent<CharacterIdlePersonalityDriver>();
                if (driver != null && driver.enabled) driver.ApplyNow(0f);
            }

            try { _stageCam.Render(); }
            finally
            {
                if (ownedLights) EndStageLights();
            }
        }

        private void EnsureRenderTexture()
        {
            if (_renderTex != null) return;
            _renderTex = CreateStageRenderTexture(StageTextureWidth, StageTextureHeight);
        }

        private static RenderTexture CreateStageRenderTexture(int width, int height)
        {
            int msaa = 1;
            var d4 = new RenderTextureDescriptor(width, height, RenderTextureFormat.ARGB32, 24) { msaaSamples = 4 };
            if (SystemInfo.GetRenderTextureSupportedMSAASampleCount(d4) == 4) msaa = 4;
            else
            {
                var d2 = new RenderTextureDescriptor(width, height, RenderTextureFormat.ARGB32, 24) { msaaSamples = 2 };
                if (SystemInfo.GetRenderTextureSupportedMSAASampleCount(d2) == 2) msaa = 2;
            }

            var rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32)
            {
                name = "PartyFormation3DStageRT",
                antiAliasing = msaa,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                anisoLevel = 4
            };
            rt.Create();
            return rt;
        }

        /// <summary>Aspecto de referência do palco (1440×900). Abaixo disso o FOV vertical cresce para manter a largura horizontal.</summary>
        public const float ReferenceStageAspect = (float)StageTextureWidth / StageTextureHeight;
        public const int MinDynamicTextureHeight = 600;
        public const int MaxDynamicTextureHeight = 1200;
        public const int MaxDynamicTextureWidth = 2048;

        /// <summary>
        /// FOV vertical que preserva a abertura HORIZONTAL do enquadramento de referência (27.5° @ 1.6):
        /// viewport mais alto (aspecto menor) ganha céu/chão em vez de cortar as vagas laterais.
        /// Viewport mais largo mantém 27.5° (só ganha laterais).
        /// </summary>
        public static float ComputeVerticalFovForAspect(float aspect)
        {
            if (float.IsNaN(aspect) || aspect <= 0.01f) aspect = ReferenceStageAspect;
            if (aspect >= ReferenceStageAspect) return StageFieldOfView;
            float halfV = StageFieldOfView * 0.5f * Mathf.Deg2Rad;
            float tanHalfH = Mathf.Tan(halfV) * ReferenceStageAspect;
            float fov = 2f * Mathf.Atan(tanHalfH / aspect) * Mathf.Rad2Deg;
            return Mathf.Clamp(fov, StageFieldOfView, 62f);
        }

        /// <summary>
        /// FOV efetivamente usado pela câmera: o de <see cref="ComputeVerticalFovForAspect"/> limitado a <see cref="MaxCameraFov"/>.
        /// O que faltar de abertura horizontal é compensado afastando a câmera (<see cref="ComputeDistanceFactorForAspect"/>),
        /// em vez de um grande-angular que deforma o corpo.
        /// </summary>
        public static float ComputeCameraFovForAspect(float aspect)
        {
            return Mathf.Min(ComputeVerticalFovForAspect(aspect), MaxCameraFov);
        }

        /// <summary>Multiplicador de distância da câmera (>= 1) que mantém a largura horizontal de referência com o FOV limitado.</summary>
        public static float ComputeDistanceFactorForAspect(float aspect)
        {
            if (float.IsNaN(aspect) || aspect <= 0.01f) return 1f;
            float fov = ComputeCameraFovForAspect(aspect);
            float tanHalfH = Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad) * aspect;
            float tanRefHalfH = Mathf.Tan(StageFieldOfView * 0.5f * Mathf.Deg2Rad) * ReferenceStageAspect;
            return Mathf.Max(1f, tanRefHalfH / Mathf.Max(0.0001f, tanHalfH));
        }

        /// <summary>Fator (0.8..1) que aproxima as vagas lateralmente quando o viewport é estreito, só no palco (a lógica de combate não muda).</summary>
        public static float ComputeSpreadFactorForAspect(float aspect)
        {
            float dist = ComputeDistanceFactorForAspect(aspect);
            return Mathf.Clamp(1f / Mathf.Sqrt(dist), 0.8f, 1f);
        }

        /// <summary>Aplica FOV, afastamento e abertura das vagas para o aspecto do viewport. Retorna true se algo mudou.</summary>
        private bool ApplyAspectFraming(float aspect)
        {
            float fov = ComputeCameraFovForAspect(aspect);
            float spread = ComputeSpreadFactorForAspect(aspect);
            float dist = Mathf.Max(1f, ComputeDistanceFactorForAspect(aspect) * spread);

            bool changed = !Mathf.Approximately(_spreadFactor, spread)
                           || !Mathf.Approximately(_distanceFactor, dist)
                           || (_stageCam != null && !Mathf.Approximately(_stageCam.fieldOfView, fov));

            _spreadFactor = spread;
            _distanceFactor = dist;
            if (_stageCam != null)
                _stageCam.fieldOfView = fov;

            if (changed)
            {
                for (int i = 0; i < _slots.Length; i++)
                {
                    var slot = _slots[i];
                    if (slot == null || slot.Anchor == null) continue;
                    var pose = PartyFormationLayoutRules.GetSlotPose(_formation, i);
                    slot.TargetLocalPos = new Vector3(pose.X * _spreadFactor, 0f, pose.Z);
                    slot.Anchor.localPosition = slot.TargetLocalPos;
                }
                ApplyCameraTransform();
            }
            return changed;
        }

        /// <summary>
        /// Calcula o tamanho do RenderTexture com o MESMO aspecto do viewport UI (evita esticar o personagem
        /// com ScaleMode.StretchToFill). Retorna false quando o viewport é pequeno demais para decidir.
        /// </summary>
        public static bool TryComputeTextureSizeForViewport(float widthPx, float heightPx, out int texWidth, out int texHeight)
        {
            texWidth = StageTextureWidth;
            texHeight = StageTextureHeight;
            if (float.IsNaN(widthPx) || float.IsNaN(heightPx) || widthPx < 32f || heightPx < 32f)
                return false;

            float aspect = Mathf.Clamp(widthPx / heightPx, 0.35f, 4.0f);
            int h = Mathf.Clamp(Mathf.RoundToInt(heightPx * 1.25f), MinDynamicTextureHeight, MaxDynamicTextureHeight);
            int w = Mathf.RoundToInt(h * aspect);
            if (w > MaxDynamicTextureWidth)
            {
                w = MaxDynamicTextureWidth;
                h = Mathf.Max(64, Mathf.RoundToInt(w / aspect));
            }
            texWidth = Mathf.Max(64, w);
            texHeight = Mathf.Max(64, h);
            return true;
        }

        /// <summary>
        /// Recria o RenderTexture para casar com o aspecto do viewport e compensa o FOV.
        /// Retorna true quando a textura foi trocada (o chamador deve reatribuir <see cref="StageTexture"/>).
        /// </summary>
        public bool ResizeToViewport(float widthPx, float heightPx)
        {
            if (!TryComputeTextureSizeForViewport(widthPx, heightPx, out int w, out int h))
                return false;

            float aspect = (float)w / h;
            bool framingChanged = ApplyAspectFraming(aspect);

            if (_renderTex != null && _renderTex.width == w && _renderTex.height == h)
            {
                if (framingChanged && (!Application.isPlaying || !_stageVisible))
                    RenderSingleFrame();
                return false;
            }

            var old = _renderTex;
            _renderTex = CreateStageRenderTexture(w, h);
            if (_stageCam != null)
            {
                _stageCam.targetTexture = _renderTex;
                _stageCam.allowMSAA = _renderTex.antiAliasing > 1;
                _stageCam.ResetAspect();
            }
            if (old != null)
            {
                old.Release();
                SafeDestroy(old);
            }

            ApplyCameraTransform();
            RenderSingleFrame();
            return true;
        }

        private void BuildRig()
        {
            _stageRoot = new GameObject("PartyFormation3DStageRoot");
            _stageRoot.transform.position = StageOrigin;

            _goldPadTex = Resources.Load<Texture2D>(GoldPedestalResource);
            _cyanPadTex = Resources.Load<Texture2D>(CyanPedestalResource);

            var camGo = new GameObject("PartyFormationCamera");
            camGo.transform.SetParent(_stageRoot.transform, false);
            _stageCam = camGo.AddComponent<Camera>();
            _stageCam.clearFlags = CameraClearFlags.SolidColor;
            _stageCam.backgroundColor = new Color(0f, 0f, 0f, 0f);
            _stageCam.fieldOfView = _renderTex != null && _renderTex.height > 0
                ? ComputeCameraFovForAspect((float)_renderTex.width / _renderTex.height)
                : StageFieldOfView;
            _stageCam.nearClipPlane = 0.1f;
            _stageCam.farClipPlane = 28f;
            _stageCam.allowHDR = false;
            _stageCam.allowMSAA = _renderTex != null && _renderTex.antiAliasing > 1;
            _stageCam.targetTexture = _renderTex;
            var camData = camGo.GetComponent<UniversalAdditionalCameraData>() ?? camGo.AddComponent<UniversalAdditionalCameraData>();
            camData.renderShadows = false;
            camData.renderPostProcessing = false;
            camData.antialiasing = AntialiasingMode.None;
            camData.requiresColorTexture = false;
            camData.requiresDepthTexture = false;
            _stageCam.enabled = _stageVisible;
            Ui3DStageIsolation.IsolateCamera(_stageCam);

            RenderPipelineManager.beginCameraRendering -= OnBeginCameraRendering;
            RenderPipelineManager.endCameraRendering -= OnEndCameraRendering;
            RenderPipelineManager.beginCameraRendering += OnBeginCameraRendering;
            RenderPipelineManager.endCameraRendering += OnEndCameraRendering;

            // Iluminação de estúdio 3 pontos isolada exclusivamente para a câmera da formação
            var keyGo = new GameObject("PartyStageKeyLight");
            keyGo.transform.SetParent(_stageRoot.transform, false);
            keyGo.transform.localRotation = Quaternion.Euler(36f, -152f, 0f);
            _keyLight = keyGo.AddComponent<Light>();
            _keyLight.type = LightType.Directional;
            _keyLight.intensity = BaseKeyIntensity;
            _keyLight.color = new Color(1.00f, 0.96f, 0.90f);
            _keyLight.shadows = LightShadows.None;
            _keyLight.enabled = false;
            Ui3DStageIsolation.IsolateLight(_keyLight);

            var rimGo = new GameObject("PartyStageRimLight");
            rimGo.transform.SetParent(_stageRoot.transform, false);
            rimGo.transform.localRotation = Quaternion.Euler(18f, 34f, 0f);
            _rimLight = rimGo.AddComponent<Light>();
            _rimLight.type = LightType.Directional;
            _rimLight.intensity = BaseRimIntensity;
            _rimLight.color = BaseRimColor;
            _rimLight.shadows = LightShadows.None;
            _rimLight.enabled = false;
            Ui3DStageIsolation.IsolateLight(_rimLight);

            var fillGo = new GameObject("PartyStageFillLight");
            fillGo.transform.SetParent(_stageRoot.transform, false);
            fillGo.transform.localRotation = Quaternion.Euler(-14f, 134f, 0f);
            _fillLight = fillGo.AddComponent<Light>();
            _fillLight.type = LightType.Directional;
            _fillLight.intensity = BaseFillIntensity;
            _fillLight.color = new Color(0.76f, 0.68f, 0.98f);
            _fillLight.shadows = LightShadows.None;
            _fillLight.enabled = false;
            Ui3DStageIsolation.IsolateLight(_fillLight);

            // Cria os 5 espaços da formação com discos holográficos 3D no chão
            Mesh discMesh = CreateHorizontalQuadMesh();
            for (int i = 0; i < _slots.Length; i++)
            {
                var pose = PartyFormationLayoutRules.GetSlotPose(_formation, i);
                var anchorGo = new GameObject($"FormationSlot_{i}");
                anchorGo.transform.SetParent(_stageRoot.transform, false);
                anchorGo.transform.localPosition = new Vector3(pose.X * _spreadFactor, 0f, pose.Z);

                var padGo = new GameObject($"FormationPad_{i}");
                padGo.transform.SetParent(anchorGo.transform, false);
                padGo.transform.localPosition = new Vector3(0f, 0.015f, 0f);
                padGo.transform.localScale = new Vector3(1.28f, 1f, 1.28f);

                var mf = padGo.AddComponent<MeshFilter>();
                mf.sharedMesh = discMesh;
                var mr = padGo.AddComponent<MeshRenderer>();
                var mat = CreatePedestalMaterial(i == 0 ? _goldPadTex : _cyanPadTex);
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;

                _slots[i] = new SlotRig
                {
                    SlotIndex = i,
                    Anchor = anchorGo.transform,
                    PadTransform = padGo.transform,
                    PadRenderer = mr,
                    PadMaterial = mat,
                    TargetLocalPos = new Vector3(pose.X * _spreadFactor, 0f, pose.Z),
                    TargetYawDeg = pose.YawDeg
                };
            }

            ApplyCameraTransform();
            Ui3DStageIsolation.SetLayerRecursive(_stageRoot);
        }

        private void ApplyCameraTransform()
        {
            if (_stageCam == null) return;
            // Corpo inteiro de pé: pivô no meio do personagem, pouca inclinação (sem convergência vertical) e FOV moderado.
            Vector3 pivot = new Vector3(0f, 1.0f, 0.12f);
            float dist = 6.55f * _distanceFactor * Mathf.Clamp(_zoomFactor, MinZoomFactor, MaxZoomFactor);
            float pitchDeg = CameraPitchDeg;
            Quaternion rot = Quaternion.Euler(pitchDeg, 180f + _orbitYawDeg, 0f);
            _stageCam.transform.localPosition = pivot - (rot * Vector3.forward) * dist;
            _stageCam.transform.localRotation = rot;
        }

        private static AvatarGenderArchetype ResolveGenderForSlot(CombatUnitState unit, string profileId)
        {
            if (unit != null && !string.IsNullOrEmpty(unit.BodyPresetId))
                return unit.BodyPresetId.StartsWith("F", StringComparison.OrdinalIgnoreCase)
                    ? AvatarGenderArchetype.Female
                    : AvatarGenderArchetype.Male;
            if (!string.IsNullOrEmpty(profileId))
            {
                string low = profileId.ToLowerInvariant();
                if (low.Contains("female") || low.Contains("princess") || low.Contains("aelira") || low.StartsWith("f0"))
                    return AvatarGenderArchetype.Female;
            }
            return AvatarGenderArchetype.Male;
        }

        private void SpawnSlotCharacter(SlotRig slot, string characterResourcePath, string profileId, CombatUnitState unit, string distinctIdleClip = null)
        {
            DestroySlotCharacter(slot);

            var prefab = Resources.Load<GameObject>(characterResourcePath)
                         ?? Resources.Load<GameObject>("Models/" + characterResourcePath)
                         ?? Resources.Load<GameObject>("Models/Characters/Hero_Male_Base");

            GameObject go;
            if (prefab != null)
            {
                go = Instantiate(prefab, slot.Anchor);
                go.name = $"FormationHero3D_{slot.SlotIndex}";
                go.transform.localPosition = Vector3.zero;
                go.transform.localRotation = Quaternion.Euler(0f, slot.TargetYawDeg, 0f);
                AAAVisualMaterialUpgrader.UpgradeInstantiatedModel(go, characterResourcePath);
                HeroRuntimeSpawnAndLocomotion.PrepareCharacterRenderersAndAnimator(go);
            }
            else
            {
                go = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                go.name = $"FormationHeroFallback_{slot.SlotIndex}";
                go.transform.SetParent(slot.Anchor, false);
                go.transform.localPosition = new Vector3(0f, 0.9f, 0f);
            }

            // Remove colliders e rigidbodies físicos que possam interferir no mundo
            foreach (var col in go.GetComponentsInChildren<Collider>(true))
                SafeDestroy(col);
            foreach (var rb in go.GetComponentsInChildren<Rigidbody>(true))
                SafeDestroy(rb);

            var modular = go.GetComponent<ModularAvatarEquipmentAssembler>()
                          ?? go.AddComponent<ModularAvatarEquipmentAssembler>();
            modular.SourceModelResourcePath = characterResourcePath;
            modular.IndexSkeletonIfNeeded(force: true);
            if (unit != null)
                modular.ApplyLoadout(unit, ResolveGenderForSlot(unit, profileId));

            var wpn = go.GetComponent<CharacterWeaponAttachmentController>()
                      ?? go.AddComponent<CharacterWeaponAttachmentController>();
            if (Hero3DInspectionStage.ShowWeaponsOnStage)
                wpn.ApplyLoadoutForUnit(unit, profileId);
            else
                wpn.ClearWeapons();

            string idleProfileId = ResolveIdleLookupIdForSlot(characterResourcePath, profileId, unit);
            // Herói/membro com corpo de Avatar Customizado: sempre o idle relaxado do gênero (braços retos para baixo),
            // nunca a postura autorada da classe (ex.: Idle_Authored_sucateiro) nem clip distinto de slot.
            bool customAvatarSlot = !string.IsNullOrEmpty(characterResourcePath)
                && characterResourcePath.IndexOf("Avatars/Avatar_", StringComparison.OrdinalIgnoreCase) >= 0;
            if (customAvatarSlot)
            {
                distinctIdleClip = characterResourcePath.IndexOf("Avatar_F", StringComparison.OrdinalIgnoreCase) >= 0
                    ? CharacterIdlePersonalityCatalog.IdleParadoFeminino
                    : CharacterIdlePersonalityCatalog.UnarmedIdle;
            }
            string resolvedClip = !string.IsNullOrWhiteSpace(distinctIdleClip)
                ? distinctIdleClip
                : (CharacterIdlePersonalityCatalog.GetIdleClip(idleProfileId)
                   ?? CharacterIdlePersonalityCatalog.GetGenderIdleClipForId(idleProfileId));

            var anim = go.GetComponent<HeroAnimationController>();
            if (anim == null && go.GetComponentInChildren<Animator>() != null)
                anim = go.AddComponent<HeroAnimationController>();
            if (anim != null)
            {
                anim.AutoSyncArcanaClassFromSession = false;
                anim.UseUnscaledTime = true;
                anim.BypassStanceYawCorrection = true;
                anim.SetFootPlantingEnabled(false);
                anim.ApplyProfile(profileId, combatStance: false, preferredIdleClipOverride: resolvedClip);
                anim.ApplyWeaponMotionStyle(WeaponMotionStyle.UnarmedOrFist, refreshCurrentClip: false);
                float phaseOffset = 0.25f + slot.SlotIndex * 0.42f;
                float startNorm = ((slot.SlotIndex * 0.19f) % 0.95f);
                var catalogPers = CharacterIdlePersonalityCatalog.Get(idleProfileId);
                if (catalogPers != null && string.Equals(catalogPers.ClipName, resolvedClip, StringComparison.OrdinalIgnoreCase))
                {
                    if (!anim.PlayPersonalityIdle(idleProfileId, phaseOffset, fullLayer: true))
                        anim.PlayMenuShowcaseIdle(resolvedClip, phaseOffset, 1f, startNorm);
                }
                else
                {
                    // Slot alternado por anti-duplicata ou clip específico do perfil: toca direto o clip distinto com retorno garantido
                    anim.SetPreferredIdleClip(resolvedClip, refreshNow: false);
                    anim.PlayMenuShowcaseIdle(resolvedClip, phaseOffset, 1f, startNorm);
                }

                anim.EvaluateImmediateForShowcase(0.02f);
                var driver = go.GetComponent<CharacterIdlePersonalityDriver>();
                if (driver != null && driver.enabled) driver.ApplyNow(0f);
            }

            // Assenta os pés exatamente no disco holográfico (y = 0) usando o esqueleto real (seguro com isReadable:0 e armadura modular)
            slot.CharacterHeight = 1.78f;
            if (Hero3DInspectionStage.TryGetHumanoidSkeletonVerticalBounds(go, slot.Anchor, out float skelMinY, out float skelMaxY, out _, out _))
            {
                float targetFloorY = modular != null ? modular.ActiveSoleThickness : 0f;
                float deltaY = Mathf.Clamp(targetFloorY - skelMinY, -1.0f, 1.0f);
                go.transform.localPosition = new Vector3(0f, go.transform.localPosition.y + deltaY, 0f);
                slot.CharacterHeight = Mathf.Clamp(skelMaxY - skelMinY, 1.35f, 2.35f);
            }
            else if (HeroRuntimeSpawnAndLocomotion.TryComputeCharacterBounds(go.transform, out Bounds b))
            {
                float footOffset = Mathf.Clamp(go.transform.position.y - b.min.y, -1.0f, 1.0f);
                go.transform.localPosition = new Vector3(0f, footOffset, 0f);
                slot.CharacterHeight = Mathf.Clamp(b.size.y, 1.35f, 2.35f);
            }

            slot.CharacterGo = go;
            slot.WeaponCtrl = wpn;
            slot.ModularAssembler = modular;
            slot.AnimCtrl = anim;
            Ui3DStageIsolation.SetLayerRecursive(_stageRoot);
        }

        private void RefreshPedestalVisuals(bool immediate)
        {
            for (int i = 0; i < _slots.Length; i++)
            {
                var slot = _slots[i];
                if (slot == null || slot.PadMaterial == null) continue;
                bool selected = i == _selectedSlotIndex && slot.Occupied;
                bool isLeader = i == 0 && slot.Occupied;
                Texture2D wantTex = (selected || isLeader) ? (_goldPadTex ?? _cyanPadTex) : _cyanPadTex;
                if (wantTex != null)
                {
                    if (slot.PadMaterial.HasProperty("_BaseMap")) slot.PadMaterial.SetTexture("_BaseMap", wantTex);
                    if (slot.PadMaterial.HasProperty("_MainTex")) slot.PadMaterial.SetTexture("_MainTex", wantTex);
                }

                Color tint = selected
                    ? new Color(1.00f, 0.96f, 0.80f, 1.00f)
                    : (slot.Occupied ? new Color(0.84f, 0.95f, 1.00f, 0.86f) : new Color(0.42f, 0.72f, 0.90f, 0.26f));
                if (slot.PadMaterial.HasProperty("_BaseColor")) slot.PadMaterial.SetColor("_BaseColor", tint);
                if (slot.PadMaterial.HasProperty("_Color")) slot.PadMaterial.SetColor("_Color", tint);

                float padScale = selected ? 1.46f : (slot.Occupied ? 1.24f : 1.00f);
                if (slot.PadTransform != null)
                    slot.PadTransform.localScale = new Vector3(padScale, 1f, padScale);
            }
        }

        private static Material CreatePedestalMaterial(Texture2D tex)
        {
            Shader shader = Shader.Find("Sprites/Default")
                            ?? Shader.Find("Universal Render Pipeline/Unlit")
                            ?? Shader.Find("Unlit/Transparent");
            var mat = new Material(shader);
            mat.name = "PartyFormationPedestalMat";
            if (tex != null)
            {
                if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            }
            if (mat.HasProperty("_Surface"))
            {
                mat.SetFloat("_Surface", 1f);
                mat.SetFloat("_Blend", 0f);
                mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                mat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                mat.SetInt("_ZWrite", 0);
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.renderQueue = 3000;
            }
            return mat;
        }

        private static Mesh CreateHorizontalQuadMesh()
        {
            var m = new Mesh { name = "PartyFormationPadQuad" };
            m.vertices = new[]
            {
                new Vector3(-0.5f, 0f, -0.5f),
                new Vector3( 0.5f, 0f, -0.5f),
                new Vector3( 0.5f, 0f,  0.5f),
                new Vector3(-0.5f, 0f,  0.5f)
            };
            m.uv = new[]
            {
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(1f, 1f),
                new Vector2(0f, 1f)
            };
            m.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        private void OnBeginCameraRendering(ScriptableRenderContext ctx, Camera cam)
        {
            if (cam == _stageCam)
                BeginStageLights();
            else
                Ui3DStageIsolation.ExcludeStageLayerFromWorldCamera(cam, _stageCam);
        }

        private void OnEndCameraRendering(ScriptableRenderContext ctx, Camera cam)
        {
            if (cam == _stageCam)
                EndStageLights();
        }

        private static void DestroySlotCharacter(SlotRig slot)
        {
            if (slot == null) return;
            if (slot.CharacterGo != null)
            {
                slot.CharacterGo.SetActive(false);
                slot.CharacterGo.transform.SetParent(null, false);
                SafeDestroy(slot.CharacterGo);
                slot.CharacterGo = null;
            }
            slot.WeaponCtrl = null;
            slot.ModularAssembler = null;
            slot.AnimCtrl = null;
        }

        private void OnDisable()
        {
            PauseBackdropVideo();
            EndStageLights();
            if (_stageCam != null)
                _stageCam.enabled = false;
        }

        private void OnDestroy()
        {
            EndStageLights();
            RenderPipelineManager.beginCameraRendering -= OnBeginCameraRendering;
            RenderPipelineManager.endCameraRendering -= OnEndCameraRendering;
            ReleaseBackdropVideoResources();
            for (int i = 0; i < _slots.Length; i++)
            {
                DestroySlotCharacter(_slots[i]);
                if (_slots[i]?.PadMaterial != null) SafeDestroy(_slots[i].PadMaterial);
            }
            if (_stageRoot != null) SafeDestroy(_stageRoot);
            if (_renderTex != null)
            {
                _renderTex.Release();
                SafeDestroy(_renderTex);
            }
        }

        private static void SafeDestroy(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }
    }
}
