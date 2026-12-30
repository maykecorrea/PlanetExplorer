using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Characters;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Items;
using UnityEngine;

namespace PlanetDiscover.Presentation.Characters
{
    /// <summary>
    /// Montador Modular 3D do Avatar Customizável (100% compatível com <c>isReadable: 0</c> —
    /// NUNCA lê <c>mesh.vertices</c>; usa apenas <c>SkinnedMeshRenderer.bones</c>, <c>SetBlendShapeWeight</c>,
    /// <c>MaterialPropertyBlock</c> e <c>Mesh.bounds</c>).
    ///
    /// Garantias técnicas:
    /// - Mantém 1 único <see cref="Animator"/> + <c>MasterSkeleton</c> no root (destrói qualquer Animator/ossos duplicados das peças);
    /// - Cache <c>Dictionary&lt;string, Transform&gt;</c> normalizando prefixos (<c>"mixamorig:"</c>, <c>"Armature|"</c>);
    /// - Remapeia <c>smr.bones</c> + <c>rootBone = Hips</c> + <c>localBounds = (3,3,3)</c> anti-culling ou acopla props rígidos por socket;
    /// - Atualiza os 5 BlendShapes (<c>Shrink_Torso/Arms/Hands/Legs/Feet</c>), o <see cref="MaterialPropertyBlock"/> do shader
    ///   <c>PD_ModularBodyPBR</c>, compensa <c>soleThickness</c> no Y do visual root e repassa <c>gloveOuterRadiusOffset</c>
    ///   ao <see cref="CharacterWeaponAttachmentController"/>.
    /// </summary>
    public sealed class ModularAvatarEquipmentAssembler : MonoBehaviour
    {
        public const string EquippedMeshesRootName = "EquippedMeshesRoot";
        public const float FemaleRigidSocketScale = 0.92f;

        private static readonly int PropCoveredZones = Shader.PropertyToID("_CoveredZones");
        private static readonly int PropDiscardMask = Shader.PropertyToID("_DiscardMask");
        private static readonly int PropHeadClipY = Shader.PropertyToID("_HeadClipY");

        private static readonly string[] ShrinkShapeKeyNames =
        {
            "Shrink_Torso",
            "Shrink_Arms",
            "Shrink_Hands",
            "Shrink_Legs",
            "Shrink_Feet",
            "Shrink_Shoulders", "Shrink_ShouldersLite"
        };

        private static readonly Dictionary<string, GameObject> PrefabCache =
            new Dictionary<string, GameObject>(StringComparer.OrdinalIgnoreCase);

        private readonly Dictionary<string, Transform> _bonesByCleanName =
            new Dictionary<string, Transform>(StringComparer.OrdinalIgnoreCase);
        private readonly List<Transform> _aliasCandidates = new List<Transform>(96);
        private readonly Dictionary<EquipmentSlot, List<GameObject>> _spawnedBySlot =
            new Dictionary<EquipmentSlot, List<GameObject>>();
        private readonly Dictionary<string, int> _bodyBlendShapeIndices =
            new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        private Transform _visualRoot;
        private Transform _equippedRoot;
        private Transform _hipsBone;
        private SkinnedMeshRenderer _baseBodySmr;
        private MaterialPropertyBlock _bodyMpb;
        private CharacterWeaponAttachmentController _weaponController;

        public const string ConformalProxyPrefix = "__ConformalProxy_";

        private readonly Dictionary<EquipmentSlot, ArmorConformalFitResult> _activeConformalFits =
            new Dictionary<EquipmentSlot, ArmorConformalFitResult>();
        private readonly Dictionary<EquipmentSlot, List<GameObject>> _conformalProxiesBySlot =
            new Dictionary<EquipmentSlot, List<GameObject>>();
        private readonly List<GameObject> _allConformalProxies = new List<GameObject>();
        private readonly Dictionary<Transform, Matrix4x4> _boneRestRootToLocalByBone =
            new Dictionary<Transform, Matrix4x4>();
        private readonly Dictionary<Transform, Matrix4x4> _boneInitialRootToLocalByBone =
            new Dictionary<Transform, Matrix4x4>();

        // Peso pulso/mao vs antebraco ao unificar o deslocamento da luva (elimina cisalhamento de 10.9-14.1mm no punho).
        private const float GloveUnifiedHandOffsetWeight = 0.60f;
        private const float GloveFullPairHalfWidthThresholdMeters = 0.35f;

        private float _baseVisualLocalY;
        private bool _baseVisualYCaptured;
        private bool _skeletonIndexed;
        private BodyCoverageMask _logicalCoverageMask = BodyCoverageMask.None;
        private BodyCoverageMask _activeCoverageMask = BodyCoverageMask.None;
        private float _activeSoleThickness;
        private float _activeGloveOuterOffset;
        private float _activeHipArmorOffset;
        private float _activeChestBackArmorOffset;
        private string _lastAppliedSignature = "";
        private string _activeBodyPresetId = "";
        private string _activeArmorModelPath = "";
        private string _activePantsModelPath = "";
        private ModularShaderMask4 _lastAppliedShaderCoveredZones;

        /// <summary>
        /// Resolver opcional de prefabs (usado em testes EditMode para injetar malhas skinned/rígidas sintéticas
        /// sem depender de arquivos externos em Resources). Em produção usa <see cref="LoadCachedPrefab"/>.
        /// </summary>
        public Func<string, GameObject> PrefabLoaderOverride { get; set; }

        /// <summary>
        /// Quando verdadeiro (padrão AAA), usa <see cref="ArmorShaderCoveragePolicy.ComputeSafeShaderCoveredZones"/>
        /// para eliminar o vazamento de triângulos pretos serrilhados da segunda pele por vértice no pescoço/clavícula/ombros.
        /// </summary>
        public bool SuppressVertexColorBlackBleed { get; set; } = true;

        public BodyCoverageMask LogicalCoverageMask => _logicalCoverageMask;
        public BodyCoverageMask ActiveCoverageMask => _activeCoverageMask;
        public ModularShaderMask4 LastAppliedShaderCoveredZones => _lastAppliedShaderCoveredZones;
        public string ActiveBodyPresetId => _activeBodyPresetId;
        public float ActiveSoleThickness => _activeSoleThickness;
        public float ActiveGloveOuterRadiusOffset => _activeGloveOuterOffset;
        public float ActiveHipArmorThicknessOffset => _activeHipArmorOffset;
        public float ActiveChestBackArmorThicknessOffset => _activeChestBackArmorOffset;
        public int CachedBoneCount => _bonesByCleanName.Count;
        public int MountedSlotCount => _spawnedBySlot.Count;
        public int ActiveConformalProxyCount => _allConformalProxies.Count;
        public Transform EquippedRoot => _equippedRoot;
        public SkinnedMeshRenderer BaseBodyRenderer => _baseBodySmr;
        public bool HasSeparateVisualRootOffset => _visualRoot != null && _visualRoot != transform && _baseVisualYCaptured;

        public bool TryGetActiveConformalFit(EquipmentSlot slot, out ArmorConformalFitResult fit)
        {
            return _activeConformalFits.TryGetValue(slot, out fit);
        }

        public bool HasActiveConformalProxyForSlot(EquipmentSlot slot)
        {
            return _conformalProxiesBySlot.TryGetValue(slot, out var list) && list != null && list.Count > 0;
        }

        public IReadOnlyList<GameObject> GetConformalProxiesForSlot(EquipmentSlot slot)
        {
            if (_conformalProxiesBySlot.TryGetValue(slot, out var list) && list != null)
                return list;
            return Array.Empty<GameObject>();
        }

        public bool IsEquippedRenderer(Renderer r)
        {
            if (r == null) return false;
            Transform tr = r.transform;
            if (_equippedRoot != null && (tr == _equippedRoot || tr.IsChildOf(_equippedRoot)))
                return true;
            if (IsSpawnedModularObject(tr))
                return true;
            for (Transform cur = tr; cur != null && cur != transform; cur = cur.parent)
            {
                string n = cur.name;
                if (string.Equals(n, EquippedMeshesRootName, StringComparison.Ordinal)
                    || n.StartsWith("ModularSocket_", StringComparison.Ordinal))
                    return true;
            }
            return false;
        }

        public int MountedRendererCount
        {
            get
            {
                int count = 0;
                foreach (var kv in _spawnedBySlot)
                {
                    var list = kv.Value;
                    if (list == null) continue;
                    for (int i = 0; i < list.Count; i++)
                    {
                        if (list[i] == null) continue;
                        count += list[i].GetComponentsInChildren<Renderer>(true).Length;
                    }
                }
                return count;
            }
        }

        public IReadOnlyList<GameObject> GetSpawnedObjectsForSlot(EquipmentSlot slot)
        {
            return _spawnedBySlot.TryGetValue(slot, out var list) ? list : (IReadOnlyList<GameObject>)Array.Empty<GameObject>();
        }

        private void Awake()
        {
            IndexSkeletonIfNeeded();
        }

        private void OnDestroy()
        {
            ClearEquippedPieces();
        }

        public void SetVisualRoot(Transform visualRoot)
        {
            Transform target = visualRoot != null ? visualRoot : transform;
            if (_visualRoot == target && _baseVisualYCaptured)
                return;

            if (_visualRoot != null && _visualRoot != transform && _baseVisualYCaptured)
            {
                var prevLp = _visualRoot.localPosition;
                prevLp.y = _baseVisualLocalY;
                _visualRoot.localPosition = prevLp;
            }

            _visualRoot = target;
            _baseVisualLocalY = _visualRoot.localPosition.y;
            _baseVisualYCaptured = true;
        }

        public void IndexSkeletonIfNeeded(bool force = false)
        {
            if (_skeletonIndexed && !force && _bonesByCleanName.Count > 0) return;

            _bonesByCleanName.Clear();
            _aliasCandidates.Clear();
            _bodyBlendShapeIndices.Clear();
            _hipsBone = null;

            if (_visualRoot == null)
            {
                _visualRoot = transform;
                if (!_baseVisualYCaptured)
                {
                    _baseVisualLocalY = _visualRoot.localPosition.y;
                    _baseVisualYCaptured = true;
                }
            }

            // Garante pasta filha EquippedMeshesRoot para peças Skinned
            var existingEq = transform.Find(EquippedMeshesRootName);
            if (existingEq == null)
            {
                var eqGo = new GameObject(EquippedMeshesRootName);
                eqGo.transform.SetParent(transform, false);
                _equippedRoot = eqGo.transform;
            }
            else
            {
                _equippedRoot = existingEq;
            }

            // Encontra o SkinnedMeshRenderer principal do corpo base (fora de EquippedMeshesRoot)
            _baseBodySmr = FindBaseBodyRenderer();
            if (_baseBodySmr != null)
            {
                if (_baseBodySmr.sharedMesh != null)
                {
                    var mesh = _baseBodySmr.sharedMesh;
                    int count = mesh.blendShapeCount;
                    for (int i = 0; i < count; i++)
                    {
                        string bn = mesh.GetBlendShapeName(i);
                        if (!string.IsNullOrEmpty(bn))
                            _bodyBlendShapeIndices[bn] = i;
                    }
                }

                // Indexa os ossos do próprio SkinnedMeshRenderer + hierarquia completa
                if (_baseBodySmr.bones != null)
                {
                    for (int i = 0; i < _baseBodySmr.bones.Length; i++)
                        RegisterBone(_baseBodySmr.bones[i]);
                }
                if (_baseBodySmr.rootBone != null)
                    RegisterBone(_baseBodySmr.rootBone);
            }

            var allTransforms = GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < allTransforms.Length; i++)
            {
                var t = allTransforms[i];
                if (t == null || t == transform || t == _equippedRoot) continue;
                if (_equippedRoot != null && t.IsChildOf(_equippedRoot)) continue;
                if (IsSpawnedModularObject(t)) continue;
                RegisterBone(t);
            }

            RegisterCanonicalAliases();
            _bonesByCleanName.TryGetValue("Hips", out _hipsBone);
            if (_hipsBone == null && _baseBodySmr != null)
                _hipsBone = _baseBodySmr.rootBone;

            CacheRestRootToBoneLocalMatrices();

            _weaponController = GetComponent<CharacterWeaponAttachmentController>();
            _bodyMpb ??= new MaterialPropertyBlock();
            _skeletonIndexed = true;
        }

        private void CacheRestRootToBoneLocalMatrices()
        {
            _boneRestRootToLocalByBone.Clear();
            if (_baseBodySmr == null || _baseBodySmr.sharedMesh == null) return;

            Transform[] bones = _baseBodySmr.bones;
            Matrix4x4[] bindposes = _baseBodySmr.sharedMesh.bindposes;
            if (bones == null || bindposes == null) return;

            Matrix4x4 rootToMesh = _baseBodySmr.transform.worldToLocalMatrix * transform.localToWorldMatrix;
            int count = Mathf.Min(bones.Length, bindposes.Length);
            for (int i = 0; i < count; i++)
            {
                Transform b = bones[i];
                if (b == null || _boneRestRootToLocalByBone.ContainsKey(b)) continue;
                Matrix4x4 restRootToBone = bindposes[i] * rootToMesh;
                if (IsValidLinearTransformMatrix(restRootToBone))
                    _boneRestRootToLocalByBone[b] = restRootToBone;
            }
        }

        private Vector3 TransformRootOffsetToBoneRestLocal(
            Transform targetBone,
            Vector3 rootOffset,
            bool hasPieceRestRootToBone,
            Matrix4x4 pieceRestRootToBone)
        {
            if (targetBone == null) return Vector3.zero;

            Matrix4x4 mat;
            if (_boneRestRootToLocalByBone.TryGetValue(targetBone, out var bodyRest))
            {
                mat = bodyRest;
            }
            else if (hasPieceRestRootToBone && IsValidLinearTransformMatrix(pieceRestRootToBone))
            {
                mat = pieceRestRootToBone;
            }
            else if (_boneInitialRootToLocalByBone.TryGetValue(targetBone, out var initialFallback))
            {
                mat = initialFallback;
            }
            else
            {
                mat = targetBone.worldToLocalMatrix * transform.localToWorldMatrix;
            }

            Vector3 result = mat.MultiplyVector(rootOffset);
            if (!IsFinite(result.x) || !IsFinite(result.y) || !IsFinite(result.z))
                return Vector3.zero;
            return result;
        }

        private static bool IsValidLinearTransformMatrix(Matrix4x4 m)
        {
            Vector3 c0 = new Vector3(m.m00, m.m10, m.m20);
            Vector3 c1 = new Vector3(m.m01, m.m11, m.m21);
            Vector3 c2 = new Vector3(m.m02, m.m12, m.m22);
            float l0 = c0.sqrMagnitude;
            float l1 = c1.sqrMagnitude;
            float l2 = c2.sqrMagnitude;
            return IsFinite(l0) && IsFinite(l1) && IsFinite(l2)
                && l0 > 1e-6f && l0 < 1e12f
                && l1 > 1e-6f && l1 < 1e12f
                && l2 > 1e-6f && l2 < 1e12f;
        }

        private static bool IsFinite(float v) => !float.IsNaN(v) && !float.IsInfinity(v);

        private bool IsSpawnedModularObject(Transform t)
        {
            if (t == null) return false;
            foreach (var kv in _spawnedBySlot)
            {
                var list = kv.Value;
                if (list == null) continue;
                for (int i = 0; i < list.Count; i++)
                {
                    if (list[i] != null && t.IsChildOf(list[i].transform))
                        return true;
                }
            }
            return false;
        }

        private void RegisterBone(Transform t)
        {
            if (t == null) return;
            if (!string.IsNullOrEmpty(t.name) && t.name.StartsWith(ConformalProxyPrefix, StringComparison.Ordinal))
                return;
            if (!_boneInitialRootToLocalByBone.ContainsKey(t))
            {
                Matrix4x4 initRootToBone = t.worldToLocalMatrix * transform.localToWorldMatrix;
                if (IsValidLinearTransformMatrix(initRootToBone))
                    _boneInitialRootToLocalByBone[t] = initRootToBone;
            }
            string clean = AvatarCoverageRules.NormalizeBoneName(t.name);
            if (!string.IsNullOrEmpty(clean) && !_bonesByCleanName.ContainsKey(clean))
                _bonesByCleanName[clean] = t;
            _aliasCandidates.Add(t);
        }

        /// <summary>
        /// 2ª passada: indexa o nome canônico (Mixamo curto) de cada osso p/ peças/rigs com outra convenção
        /// (Unreal, Biped, Rigify, Humanoid) — só depois dos nomes exatos, para um alias nunca sombrear um osso real.
        /// </summary>
        private void RegisterCanonicalAliases()
        {
            for (int i = 0; i < _aliasCandidates.Count; i++)
            {
                var t = _aliasCandidates[i];
                if (t == null) continue;
                string canon = EquipmentFitRules.CanonicalBoneName(t.name);
                if (!string.IsNullOrEmpty(canon) && !_bonesByCleanName.ContainsKey(canon))
                    _bonesByCleanName[canon] = t;
            }
            _aliasCandidates.Clear();
        }

        private SkinnedMeshRenderer FindBaseBodyRenderer()
        {
            var smrs = GetComponentsInChildren<SkinnedMeshRenderer>(true);
            SkinnedMeshRenderer best = null;
            int bestBlendCount = -1;
            for (int i = 0; i < smrs.Length; i++)
            {
                var s = smrs[i];
                if (s == null) continue;
                if (_equippedRoot != null && s.transform.IsChildOf(_equippedRoot)) continue;
                if (IsSpawnedModularObject(s.transform)) continue;
                int bc = s.sharedMesh != null ? s.sharedMesh.blendShapeCount : 0;
                if (best == null || bc > bestBlendCount)
                {
                    best = s;
                    bestBlendCount = bc;
                }
            }
            return best;
        }

        public Transform ResolveBone(string rawOrCleanName)
        {
            IndexSkeletonIfNeeded();
            string clean = AvatarCoverageRules.NormalizeBoneName(rawOrCleanName);
            if (string.IsNullOrEmpty(clean)) return null;
            if (_bonesByCleanName.TryGetValue(clean, out var tr)) return tr;
            string canon = EquipmentFitRules.CanonicalBoneName(clean);
            return !string.IsNullOrEmpty(canon) && _bonesByCleanName.TryGetValue(canon, out tr) ? tr : null;
        }

        /// <summary>Primeiro osso existente da cadeia de fallback do slot (ex.: Spine2 -> Spine1 -> Spine -> Hips).</summary>
        public Transform ResolveSocketForSlot(EquipmentSlot slot, string preferredBone, bool mirrored)
        {
            var preferred = ResolveBone(preferredBone);
            if (preferred != null) return preferred;
            var chain = EquipmentFitRules.GetSocketFallbackChain(slot, mirrored);
            for (int i = 0; i < chain.Length; i++)
            {
                var b = ResolveBone(chain[i]);
                if (b != null) return b;
            }
            return null;
        }

        private Transform ResolveBoneWithParentChain(Transform srcBone)
        {
            Transform cur = srcBone;
            while (cur != null)
            {
                var resolved = ResolveBone(cur.name);
                if (resolved != null) return resolved;
                cur = cur.parent;
            }
            return _hipsBone != null ? _hipsBone : transform;
        }

        /// <summary>
        /// Caminho Resources do modelo 3D instanciado neste ator (ex.: "Models/Characters/Hero_Male_Base",
        /// "Models/Characters/Legendaries/Legendary_01_...", "Models/Characters/Avatars/Avatar_M01").
        /// Garante detecção infalível de corpos esculpidos fixos mesmo quando o palco renomeia o GameObject (ex.: "StageHero3D").
        /// </summary>
        public string SourceModelResourcePath { get; set; }

        /// <summary>
        /// Verifica se a unidade + hierarquia 3D suportam montagem de armaduras/roupas modulares 3D.
        /// Protagonista canônico (Kael/Aelira: Hero_Male_Base/Hero_Female_Base) e TODOS os Heróis Únicos/Lendários
        /// (Legendary_01..09) e modelos fixos de Classe (Class_*) nunca montam malhas de armadura por cima do corpo esculpido —
        /// somente suas armas e escudos 3D mudam visualmente.
        /// </summary>
        public static bool AllowsArmorVisualOverlays(CombatUnitState unit, GameObject targetRoot = null)
        {
            if (!AvatarCoverageRules.AllowsVisualArmorOverlays(unit))
                return false;
            if (targetRoot != null)
            {
                var asm = targetRoot.GetComponent<ModularAvatarEquipmentAssembler>();
                if (asm != null && MatchesFixedSculptedModelName(asm.SourceModelResourcePath))
                    return false;
                if (IsFixedSculptedBodyHierarchy(targetRoot))
                    return false;
            }
            return true;
        }

        private static bool IsFixedSculptedBodyHierarchy(GameObject root)
        {
            if (root == null) return false;
            var transforms = root.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < transforms.Length; i++)
            {
                var t = transforms[i];
                if (t == null) continue;
                string n = t.name;
                if (string.Equals(n, EquippedMeshesRootName, StringComparison.Ordinal)
                    || n.StartsWith("ModularSocket_", StringComparison.Ordinal))
                    continue;
                if (MatchesFixedSculptedModelName(n))
                    return true;
            }
            var smrs = root.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            for (int i = 0; i < smrs.Length; i++)
            {
                var smr = smrs[i];
                if (smr == null || smr.sharedMesh == null) continue;
                if (MatchesFixedSculptedModelName(smr.sharedMesh.name))
                    return true;
            }
            return false;
        }

        private static bool MatchesFixedSculptedModelName(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            return name.IndexOf("Hero_Male_Base", StringComparison.OrdinalIgnoreCase) >= 0
                   || name.IndexOf("Hero_Female_Base", StringComparison.OrdinalIgnoreCase) >= 0
                   || name.IndexOf("Legendary_", StringComparison.OrdinalIgnoreCase) >= 0
                   || name.IndexOf("Class_", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        /// <summary>
        /// Aplica todos os equipamentos modulares equipados na unidade (11 slots), atualiza os 5 BlendShapes,
        /// aplica o MaterialPropertyBlock da Segunda Pele Escura / clip(), compensa soleThickness e repassa
        /// gloveOuterRadiusOffset ao controlador de escudo — aplicando máscaras e recortes SOMENTE para peças
        /// cujo modelo 3D foi efetivamente montado (nunca decapita/amputa nem escurece pele exposta!).
        /// </summary>
        public void ApplyLoadout(CombatUnitState unit, AvatarGenderArchetype gender, bool force = false)
        {
            IndexSkeletonIfNeeded();
            if (unit == null || !AllowsArmorVisualOverlays(unit, gameObject))
            {
                ClearEquippedPieces();
                _logicalCoverageMask = BodyCoverageMask.None;
                _activeBodyPresetId = "";
                _activeArmorModelPath = "";
                _activePantsModelPath = "";
                ApplyBodyMaskAndOffsets(BodyCoverageMask.None, 0f, 0f, gender);
                _lastAppliedSignature = unit == null ? "" : "__locked_sculpted_outfit__|" + (unit.UnitId ?? "");
                return;
            }

            string resolvedPreset = ResolveTargetBodyPresetId(unit, gender);
            string sig = BuildSignature(unit, gender, resolvedPreset);
            if (!force && string.Equals(_lastAppliedSignature, sig, StringComparison.Ordinal))
                return;
            _lastAppliedSignature = sig;
            _activeBodyPresetId = resolvedPreset;

            ClearEquippedPieces();

            var slotItems = new (EquipmentSlot slot, string itemId)[]
            {
                (EquipmentSlot.Headpiece, unit.EquippedHeadpieceId),
                (EquipmentSlot.Armor, unit.EquippedArmorId),
                (EquipmentSlot.Arm, unit.EquippedArmId),
                (EquipmentSlot.Forearm, unit.EquippedForearmId),
                (EquipmentSlot.Gloves, unit.EquippedGlovesId),
                (EquipmentSlot.LegShinKnee, unit.EquippedLegShinKneeId),
                (EquipmentSlot.Feet, unit.EquippedFeetId)
            };

            _logicalCoverageMask = AvatarCoverageRules.ComputeCoverageMask(unit);
            BodyCoverageMask mountedMask = BodyCoverageMask.None;
            float maxSole = 0f;
            float maxGloveOffset = 0f;
            string mountedArmorPath = "";
            string mountedPantsPath = "";

            for (int i = 0; i < slotItems.Length; i++)
            {
                var entry = slotItems[i];
                if (string.IsNullOrWhiteSpace(entry.itemId)) continue;
                var spec = AvatarCoverageRules.ResolveVisualSpec(entry.slot, entry.itemId);
                if (spec == null) continue;

                float pieceGloveOffset = spec.GloveOuterRadiusOffsetMeters;
                if (!TryMountEquipmentPiece(spec, gender, resolvedPreset, ref pieceGloveOffset))
                    continue;

                mountedMask |= spec.CoverageMask;
                if (spec.Slot == EquipmentSlot.Armor)
                    mountedArmorPath = spec.ResourceBasePath ?? entry.itemId;
                else if (spec.Slot == EquipmentSlot.LegShinKnee)
                    mountedPantsPath = spec.ResourceBasePath ?? entry.itemId;
                if (spec.SoleThicknessMeters > maxSole)
                    maxSole = spec.SoleThicknessMeters;
                if (pieceGloveOffset > maxGloveOffset)
                    maxGloveOffset = pieceGloveOffset;
            }

            var armorDef = string.IsNullOrWhiteSpace(unit.EquippedArmorId) ? null : ItemCatalog.Get(unit.EquippedArmorId);
            _activeArmorModelPath = !string.IsNullOrEmpty(mountedArmorPath)
                ? mountedArmorPath
                : (armorDef?.ResourceModelPath ?? unit.EquippedArmorId ?? "");
            _activePantsModelPath = mountedPantsPath;
            mountedMask = AvatarCoverageRules.ApplyGenderCoverage(mountedMask, gender, _activeArmorModelPath);
            ApplyBodyMaskAndOffsets(mountedMask, maxSole, maxGloveOffset, gender);
        }

        /// <summary>
        /// Mede as dimensões reais do esqueleto/bounds do avatar alvo (100% compatível com <c>isReadable = 0</c>)
        /// e calcula o ajuste conformal via <see cref="ArmorBodyConformalFitter"/>.
        /// </summary>
        public ArmorConformalFitResult ComputeLiveConformalFit(
            EquipmentSlot slot,
            string modelPathOrKey,
            AvatarGenderArchetype gender,
            string bodyPresetId = null)
        {
            IndexSkeletonIfNeeded();
            string preset = !string.IsNullOrWhiteSpace(bodyPresetId)
                ? bodyPresetId
                : ResolveTargetBodyPresetId(null, gender);

            float rootScale = Mathf.Max(0.1f, Mathf.Abs(transform.lossyScale.y));
            float liveShoulderSpan = 0f;
            var lArm = ResolveBone("LeftArm");
            var rArm = ResolveBone("RightArm");
            if (lArm != null && rArm != null)
                liveShoulderSpan = Vector3.Distance(lArm.position, rArm.position) / rootScale;

            float liveTorsoHeight = 0f;
            var hips = _hipsBone ?? ResolveBone("Hips");
            var neck = ResolveBone("Neck");
            if (hips != null && neck != null)
                liveTorsoHeight = Mathf.Abs(neck.position.y - hips.position.y) / rootScale;

            float liveBoundsW = 0f;
            float liveBoundsD = 0f;
            if (_baseBodySmr != null && _baseBodySmr.sharedMesh != null)
            {
                Vector3 sz = _baseBodySmr.bounds.size / rootScale;
                liveBoundsW = sz.x;
                liveBoundsD = sz.z;
            }

            return ArmorBodyConformalFitter.ComputeFromLiveMeasurements(
                preset,
                gender,
                slot,
                modelPathOrKey,
                liveShoulderSpan,
                liveTorsoHeight,
                liveBoundsW,
                liveBoundsD);
        }

        private string ResolveTargetBodyPresetId(CombatUnitState unit, AvatarGenderArchetype gender)
        {
            if (unit != null && !string.IsNullOrWhiteSpace(unit.BodyPresetId))
                return AvatarCustomizationData.NormalizePresetId(unit.BodyPresetId, gender == AvatarGenderArchetype.Female);

            string fromPath = AvatarBodyProportionTable.TryExtractPresetId(SourceModelResourcePath);
            if (!string.IsNullOrEmpty(fromPath)) return fromPath;

            string fromName = AvatarBodyProportionTable.TryExtractPresetId(gameObject != null ? gameObject.name : null);
            if (!string.IsNullOrEmpty(fromName)) return fromName;

            if (_baseBodySmr != null && _baseBodySmr.sharedMesh != null)
            {
                string fromMesh = AvatarBodyProportionTable.TryExtractPresetId(_baseBodySmr.sharedMesh.name);
                if (!string.IsNullOrEmpty(fromMesh)) return fromMesh;
            }

            return gender == AvatarGenderArchetype.Female
                ? AvatarCustomizationData.DefaultBodyPresetFemale
                : AvatarCustomizationData.DefaultBodyPresetMale;
        }

        /// <summary>
        /// Simula ao vivo os 3 estados visuais da Tela de Criação: Base (#1A1D24), Armadura G1 ou Preview G5.
        /// </summary>
        public void ApplyPreviewAttire(string starterClassId, AvatarGenderArchetype gender, AvatarPreviewAttireMode mode)
        {
            IndexSkeletonIfNeeded();
            if (mode == AvatarPreviewAttireMode.BaseUndersuit)
            {
                ClearEquippedPieces();
                _logicalCoverageMask = BodyCoverageMask.None;
                _activeArmorModelPath = "";
                _activePantsModelPath = "";
                ApplyBodyMaskAndOffsets(BodyCoverageMask.None, 0f, 0f, gender);
                _lastAppliedSignature = "preview_base_" + gender;
                return;
            }

            var spec = AvatarPresetCatalog.GetStarterClass(starterClassId);
            var previewUnit = new CombatUnitState { UnitId = "preview_avatar", ArcanaClassId = spec.ClassId };
            if (mode == AvatarPreviewAttireMode.StarterG1Armor)
            {
                previewUnit.EquippedArmorId = spec.PreviewG1ArmorId;
                previewUnit.EquippedLegShinKneeId = spec.PreviewG1LegsId;
                previewUnit.EquippedGlovesId = spec.PreviewG1GlovesId;
                previewUnit.EquippedFeetId = spec.PreviewG1BootsId;
            }
            else
            {
                previewUnit.EquippedHeadpieceId = spec.PreviewG5HeadId;
                previewUnit.EquippedArmorId = spec.PreviewG5ArmorId;
                previewUnit.EquippedLegShinKneeId = spec.PreviewG5LegsId;
                previewUnit.EquippedGlovesId = spec.PreviewG5GlovesId;
                previewUnit.EquippedFeetId = spec.PreviewG5BootsId;
            }

            ApplyLoadout(previewUnit, gender, force: true);
        }

        public void ClearEquippedPieces()
        {
            foreach (var kv in _spawnedBySlot)
            {
                var list = kv.Value;
                if (list == null) continue;
                for (int i = 0; i < list.Count; i++)
                {
                    var go = list[i];
                    if (go == null) continue;
                    // Desativa e desvincula imediatamente antes de Destroy (PlayMode só destrói no fim do frame)
                    go.SetActive(false);
                    go.transform.SetParent(null, false);
                    SafeDestroy(go);
                }
                list.Clear();
            }
            _spawnedBySlot.Clear();
            _activeConformalFits.Clear();
            ClearConformalBoneProxies();
        }

        private void ClearConformalBoneProxies()
        {
            for (int i = 0; i < _allConformalProxies.Count; i++)
            {
                var proxyGo = _allConformalProxies[i];
                if (proxyGo == null) continue;
                proxyGo.SetActive(false);
                proxyGo.transform.SetParent(null, false);
                SafeDestroy(proxyGo);
            }
            _allConformalProxies.Clear();
            _conformalProxiesBySlot.Clear();
        }

        private static bool IsConformalZoneBoneForSlot(EquipmentSlot slot, string canonicalBoneName, out bool applyOffset)
        {
            applyOffset = false;
            if (string.IsNullOrEmpty(canonicalBoneName)) return false;

            switch (slot)
            {
                case EquipmentSlot.Armor:
                    // Os 4 ossos verticais do tronco/pelve (Hips, Spine, Spine1, Spine2) compartilham o mesmo frame
                    // anatômico local (X=largura, Y=altura, Z=profundidade). Incluir Hips evita cisalhamento na lombar;
                    // LeftShoulder/RightShoulder têm eixos locais rotacionados 90° no Mixamo e não devem receber (ScaleX,Y,Z) bruto.
                    if (string.Equals(canonicalBoneName, "Spine1", StringComparison.OrdinalIgnoreCase)
                        || string.Equals(canonicalBoneName, "Spine2", StringComparison.OrdinalIgnoreCase))
                    {
                        applyOffset = true;
                        return true;
                    }
                    return string.Equals(canonicalBoneName, "Hips", StringComparison.OrdinalIgnoreCase)
                           || string.Equals(canonicalBoneName, "Spine", StringComparison.OrdinalIgnoreCase);

                case EquipmentSlot.LegShinKnee:
                    return string.Equals(canonicalBoneName, "Hips", StringComparison.OrdinalIgnoreCase)
                           || string.Equals(canonicalBoneName, "LeftUpLeg", StringComparison.OrdinalIgnoreCase)
                           || string.Equals(canonicalBoneName, "RightUpLeg", StringComparison.OrdinalIgnoreCase);

                case EquipmentSlot.Headpiece:
                    if (string.Equals(canonicalBoneName, "Head", StringComparison.OrdinalIgnoreCase))
                    {
                        applyOffset = true;
                        return true;
                    }
                    return false;

                case EquipmentSlot.Gloves:
                case EquipmentSlot.Arm:
                case EquipmentSlot.Forearm:
                    return string.Equals(canonicalBoneName, "LeftHand", StringComparison.OrdinalIgnoreCase)
                           || string.Equals(canonicalBoneName, "RightHand", StringComparison.OrdinalIgnoreCase)
                           || string.Equals(canonicalBoneName, "LeftForeArm", StringComparison.OrdinalIgnoreCase)
                           || string.Equals(canonicalBoneName, "RightForeArm", StringComparison.OrdinalIgnoreCase);

                case EquipmentSlot.Feet:
                    return string.Equals(canonicalBoneName, "LeftFoot", StringComparison.OrdinalIgnoreCase)
                           || string.Equals(canonicalBoneName, "RightFoot", StringComparison.OrdinalIgnoreCase);

                default:
                    return false;
            }
        }

        /// <summary>
        /// Cria (ou reutiliza por slot+osso) um proxy leve de ajuste conformal filho direto do osso real no MasterSkeleton
        /// (NUNCA sob EquippedMeshesRoot), aplicando <see cref="ArmorConformalFitResult"/> em runtime sem ler mesh.vertices
        /// (<c>isReadable = 0</c> safe) e mantendo 100% das invariantes de <c>EquipmentFitRulesTests</c>.
        /// </summary>
        private Transform GetOrCreateConformalBoneProxy(
            EquipmentSlot slot,
            Transform targetBone,
            string canonicalBoneName,
            ArmorConformalFitResult fit,
            bool applyOffset,
            Dictionary<Transform, Transform> slotProxyMap,
            bool hasRootOffsetOverride = false,
            Vector3 rootOffsetOverride = default,
            bool hasPieceRestRootToBone = false,
            Matrix4x4 pieceRestRootToBone = default)
        {
            if (targetBone == null || (fit.IsIdentity && !hasRootOffsetOverride)) return targetBone;

            Transform proxyTr;
            if (slotProxyMap.TryGetValue(targetBone, out var existing) && existing != null)
            {
                proxyTr = existing;
            }
            else
            {
                var proxyGo = new GameObject($"{ConformalProxyPrefix}{slot}_{canonicalBoneName}");
                proxyTr = proxyGo.transform;
                proxyTr.SetParent(targetBone, false);
                slotProxyMap[targetBone] = proxyTr;
                _allConformalProxies.Add(proxyGo);
                if (!_conformalProxiesBySlot.TryGetValue(slot, out var list))
                {
                    list = new List<GameObject>(4);
                    _conformalProxiesBySlot[slot] = list;
                }
                list.Add(proxyGo);
            }

            proxyTr.localRotation = Quaternion.identity;
            // Luvas escalam apenas radialmente (X/Z); eixo axial Y do osso Mixamo fica em 1.0f
            // para nao encurtar antebraco/mao nem puxar o punho da luva para frente.
            float scaleY = slot == EquipmentSlot.Gloves ? 1f : fit.ScaleY;
            proxyTr.localScale = new Vector3(fit.ScaleX, scaleY, fit.ScaleZ);
            proxyTr.localPosition = Vector3.zero;

            if (hasRootOffsetOverride)
            {
                // Converte o offset medido em T-pose usando a matriz bindpose/rest-pose do osso
                // (nunca a rotacao animada atual, evitando torcao de ate 38mm entre frames/poses).
                proxyTr.localPosition = TransformRootOffsetToBoneRestLocal(
                    targetBone,
                    rootOffsetOverride,
                    hasPieceRestRootToBone,
                    pieceRestRootToBone);
            }
            else if (applyOffset && (Mathf.Abs(fit.OffsetY) > 1e-5f || Mathf.Abs(fit.OffsetZ) > 1e-5f))
            {
                float boneScale = Mathf.Max(0.0001f, Mathf.Abs(targetBone.lossyScale.y));
                float rootScale = Mathf.Max(0.1f, Mathf.Abs(transform.lossyScale.y));
                float conv = rootScale / boneScale;
                proxyTr.localPosition = new Vector3(0f, fit.OffsetY * conv, fit.OffsetZ * conv);
            }

            return proxyTr;
        }

        private static bool TryComputeCohesiveGloveSideOffset(
            string bodyPresetId,
            AvatarGenderArchetype gender,
            bool isLeftSide,
            out Vector3 cohesiveRootOffset)
        {
            bool hasHand = ArmorBodyConformalFitter.TryGetGloveOffsetRootSpace(
                bodyPresetId, gender, isLeftSide, out float hx, out float hy, out float hz);
            bool hasForearm = ArmorBodyConformalFitter.TryGetGloveForearmOffsetRootSpace(
                bodyPresetId, gender, isLeftSide, out float fx, out float fy, out float fz);

            if (!hasHand && !hasForearm)
            {
                cohesiveRootOffset = Vector3.zero;
                return false;
            }

            Vector3 handOffset = hasHand ? new Vector3(hx, hy, hz) : Vector3.zero;
            Vector3 forearmOffset = hasForearm ? new Vector3(fx, fy, fz) : Vector3.zero;

            if (hasHand && hasForearm)
                cohesiveRootOffset = Vector3.Lerp(forearmOffset, handOffset, GloveUnifiedHandOffsetWeight);
            else if (hasHand)
                cohesiveRootOffset = handOffset;
            else
                cohesiveRootOffset = forearmOffset;

            if (Mathf.Abs(cohesiveRootOffset.x) + Mathf.Abs(cohesiveRootOffset.y) + Mathf.Abs(cohesiveRootOffset.z) <= 0.0005f)
            {
                cohesiveRootOffset = Vector3.zero;
                return false;
            }

            return true;
        }

        private static float ComputeGloveShieldThicknessOffset(
            Mesh mesh,
            ArmorConformalFitResult conformalFit,
            bool isSingleSide,
            bool isLeftSide)
        {
            if (mesh == null) return 0f;
            // O escudo acopla no antebraco esquerdo; malha apenas da mao direita nao deve afastar o escudo.
            if (isSingleSide && !isLeftSide) return 0f;

            Bounds b = mesh.bounds;
            float radialScale = Mathf.Clamp(Mathf.Max(conformalFit.ScaleX, conformalFit.ScaleZ), 0.91f, 1.11f);
            float clearanceFallback = Mathf.Clamp(conformalFit.TargetClearanceMeters * radialScale, 0.008f, 0.045f);

            if (isSingleSide)
            {
                // Malha de um unico lado: mede a espessura radial direto dos bounds dessa mao ativa.
                float singleHalfThickness = Mathf.Min(Mathf.Abs(b.extents.y), Mathf.Abs(b.extents.z));
                if (singleHalfThickness <= 1e-4f || !IsFinite(singleHalfThickness))
                    return clearanceFallback;
                return Mathf.Clamp(singleHalfThickness * radialScale * 0.18f, 0.008f, 0.045f);
            }

            // Malha combinada de par completo (isReadable=0: nunca le mesh.vertices):
            // usa a folga conformal por lado escalada radialmente, sem inflacao pela assimetria L/R do par.
            return clearanceFallback;
        }

        private bool TryMountEquipmentPiece(ModularEquipmentVisualSpec spec, AvatarGenderArchetype gender, string bodyPresetId, ref float pieceGloveOffset)
        {
            string genderedPath = AvatarCoverageRules.ResolveGenderedModelPath(spec.ResourceBasePath, gender);
            GameObject prefab = ResolvePrefab(genderedPath) ?? ResolvePrefab(spec.ResourceBasePath);
            if (prefab == null) return false;

            var conformalFit = ComputeLiveConformalFit(spec.Slot, spec.ResourceBasePath, gender, bodyPresetId);
            _activeConformalFits[spec.Slot] = conformalFit;

            // Se o prefab possui SkinnedMeshRenderer (ex.: armaduras, calças, botas, luvas, elmos e coroas riggadas
            // diretamente no MasterSkeleton Avatar_M01/F01), usa sempre o caminho Skinned com bindpose exato!
            bool prefabHasSkinned = prefab.GetComponentInChildren<SkinnedMeshRenderer>(true) != null;
            if (spec.AttachmentKind == ModularArmorAttachmentKind.RigidSocket && !prefabHasSkinned)
                return MountRigidSocketPiece(prefab, spec, gender, conformalFit, ref pieceGloveOffset);

            // Peça Skinned Modular: instancia temporariamente, extrai SkinnedMeshRenderers para EquippedMeshesRoot,
            // descarta ossos duplicados e qualquer Animator do prefab, e remapeia smr.bones no MasterSkeleton!
            var tempRoot = Instantiate(prefab);
            StripAnimatorsAndPhysics(tempRoot);

            var smrs = tempRoot.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            if (smrs == null || smrs.Length == 0)
            {
                // Fallback AAA: prefab existe mas é malha rígida
                tempRoot.SetActive(false);
                SafeDestroy(tempRoot);
                return MountRigidSocketPiece(prefab, spec, gender, conformalFit, ref pieceGloveOffset);
            }

            int mountedCount = 0;
            Transform targetRootBone = _hipsBone != null ? _hipsBone : transform;
            Bounds compensatedBounds = ComputeAntiCullingLocalBounds(targetRootBone);
            bool hasGloveSideOffsetL = false;
            bool hasGloveSideOffsetR = false;
            Vector3 gloveSideOffsetRootL = Vector3.zero;
            Vector3 gloveSideOffsetRootR = Vector3.zero;
            if (spec.Slot == EquipmentSlot.Gloves)
            {
                // Unifica antebraco e pulso por lado para eliminar cisalhamento de 10.9-14.1mm na faixa de 4.2cm do punho.
                hasGloveSideOffsetL = TryComputeCohesiveGloveSideOffset(bodyPresetId, gender, true, out gloveSideOffsetRootL);
                hasGloveSideOffsetR = TryComputeCohesiveGloveSideOffset(bodyPresetId, gender, false, out gloveSideOffsetRootR);
            }
            bool needsConformalProxies = !conformalFit.IsIdentity
                || hasGloveSideOffsetL || hasGloveSideOffsetR;
            Dictionary<Transform, Transform> slotProxyMap = needsConformalProxies
                ? new Dictionary<Transform, Transform>(6)
                : null;

            for (int i = 0; i < smrs.Length; i++)
            {
                var smr = smrs[i];
                if (smr == null || smr.sharedMesh == null) continue;

                Transform[] srcBones = smr.bones;
                Matrix4x4[] srcBindposes = smr.sharedMesh.bindposes;
                Matrix4x4 pieceRootToMesh = smr.transform.worldToLocalMatrix * tempRoot.transform.localToWorldMatrix;
                Transform[] remapped = new Transform[srcBones != null ? srcBones.Length : 0];
                for (int b = 0; b < remapped.Length; b++)
                {
                    Transform resolved = ResolveBoneWithParentChain(srcBones[b]);
                    if (slotProxyMap != null && resolved != null)
                    {
                        string canon = EquipmentFitRules.CanonicalBoneName(resolved.name);
                        if (IsConformalZoneBoneForSlot(spec.Slot, canon, out bool applyOffset))
                        {
                            bool hasGloveOffset = false;
                            Vector3 gloveRootDelta = Vector3.zero;
                            bool hasPieceRestMatrix = false;
                            Matrix4x4 pieceRestMatrix = default;
                            if (spec.Slot == EquipmentSlot.Gloves)
                            {
                                bool isLeftSide = canon.IndexOf("Left", StringComparison.OrdinalIgnoreCase) >= 0;
                                hasGloveOffset = isLeftSide ? hasGloveSideOffsetL : hasGloveSideOffsetR;
                                gloveRootDelta = isLeftSide ? gloveSideOffsetRootL : gloveSideOffsetRootR;
                                if (hasGloveOffset && srcBones[b] != null && srcBindposes != null && b < srcBindposes.Length
                                    && string.Equals(EquipmentFitRules.CanonicalBoneName(srcBones[b].name), canon, StringComparison.OrdinalIgnoreCase))
                                {
                                    Matrix4x4 candidate = srcBindposes[b] * pieceRootToMesh;
                                    if (IsValidLinearTransformMatrix(candidate))
                                    {
                                        hasPieceRestMatrix = true;
                                        pieceRestMatrix = candidate;
                                    }
                                }
                            }
                            resolved = GetOrCreateConformalBoneProxy(
                                spec.Slot,
                                resolved,
                                canon,
                                conformalFit,
                                applyOffset,
                                slotProxyMap,
                                hasGloveOffset,
                                gloveRootDelta,
                                hasPieceRestMatrix,
                                pieceRestMatrix);
                        }
                    }
                    remapped[b] = resolved;
                }

                // Move somente o objeto do SkinnedMeshRenderer para EquippedMeshesRoot
                smr.transform.SetParent(_equippedRoot, false);
                smr.transform.localPosition = Vector3.zero;
                smr.transform.localRotation = Quaternion.identity;
                smr.transform.localScale = Vector3.one;
                smr.bones = remapped;
                smr.rootBone = targetRootBone;
                // Trava anti-culling compensando lossyScale do rootBone (3.0m reais em mundo mesmo com Armature 0.0094!)
                smr.localBounds = compensatedBounds;
                smr.updateWhenOffscreen = false;

                ConfigureMountedRendererLighting(smr, spec.ResourceBasePath, spec.Slot);

                // Se for Luva/Manopla, calcula offset do escudo pela mao esquerda ativa (isReadable=0 safe)
                if (spec.Slot == EquipmentSlot.Gloves && smr.sharedMesh != null)
                {
                    bool hasLeftGloveBone = false;
                    bool hasRightGloveBone = false;
                    if (srcBones != null)
                    {
                        for (int b = 0; b < srcBones.Length; b++)
                        {
                            if (srcBones[b] == null) continue;
                            string c = EquipmentFitRules.CanonicalBoneName(srcBones[b].name);
                            if (c.IndexOf("LeftHand", StringComparison.OrdinalIgnoreCase) >= 0
                                || c.IndexOf("LeftForeArm", StringComparison.OrdinalIgnoreCase) >= 0)
                                hasLeftGloveBone = true;
                            else if (c.IndexOf("RightHand", StringComparison.OrdinalIgnoreCase) >= 0
                                     || c.IndexOf("RightForeArm", StringComparison.OrdinalIgnoreCase) >= 0)
                                hasRightGloveBone = true;
                        }
                    }
                    bool isFullPair = (hasLeftGloveBone && hasRightGloveBone)
                        || smr.sharedMesh.bounds.extents.x > GloveFullPairHalfWidthThresholdMeters;
                    bool isLeftSide = hasLeftGloveBone || !hasRightGloveBone;
                    float extentsThickness = ComputeGloveShieldThicknessOffset(smr.sharedMesh, conformalFit, !isFullPair, isLeftSide);
                    if (extentsThickness > pieceGloveOffset)
                        pieceGloveOffset = extentsThickness;
                }

                TrackSpawned(spec.Slot, smr.gameObject);
                mountedCount++;
            }

            // Preserva eventuais sub-peças rígidas (ex.: visor/fivela/cristal em MeshRenderer) acoplando no osso pai correspondente!
            var rigidChildren = tempRoot.GetComponentsInChildren<MeshRenderer>(true);
            for (int r = 0; r < rigidChildren.Length; r++)
            {
                var mr = rigidChildren[r];
                if (mr == null) continue;
                var mf = mr.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;

                Transform targetSocket = ResolveBoneWithParentChain(mr.transform.parent);
                if (targetSocket == targetRootBone && !string.IsNullOrEmpty(spec.SocketBoneName))
                    targetSocket = ResolveBone(spec.SocketBoneName) ?? targetSocket;

                mr.transform.SetParent(targetSocket, false);
                mr.transform.localPosition = new Vector3(0f, conformalFit.OffsetY, conformalFit.OffsetZ);
                mr.transform.localRotation = Quaternion.identity;
                float sc = gender == AvatarGenderArchetype.Female ? FemaleRigidSocketScale : 1.0f;
                Vector3 baseComp = ComputeBoneCompensatedScale(targetSocket, sc);
                mr.transform.localScale = new Vector3(
                    baseComp.x * conformalFit.ScaleX,
                    baseComp.y * conformalFit.ScaleY,
                    baseComp.z * conformalFit.ScaleZ);
                ConfigureMountedRendererLighting(mr, spec.ResourceBasePath, spec.Slot);
                TrackSpawned(spec.Slot, mr.gameObject);
                mountedCount++;
            }

            // Descarta a árvore de ossos vazia do prefab instanciado (zero ossos duplicados na cena!)
            tempRoot.SetActive(false);
            SafeDestroy(tempRoot);
            return mountedCount > 0;
        }

        private bool MountRigidSocketPiece(GameObject prefab, ModularEquipmentVisualSpec spec, AvatarGenderArchetype gender, ArmorConformalFitResult conformalFit, ref float pieceGloveOffset)
        {
            if (prefab == null || spec == null) return false;

            float baseScale = gender == AvatarGenderArchetype.Female ? FemaleRigidSocketScale : 1.0f;
            bool isGauntletProp = spec.Slot == EquipmentSlot.Gloves
                || (!string.IsNullOrEmpty(spec.ResourceBasePath) && spec.ResourceBasePath.IndexOf("luva", StringComparison.OrdinalIgnoreCase) >= 0);

            int mountedCount = 0;

            Transform primarySocket = ResolveSocketForSlot(spec.Slot, spec.SocketBoneName, mirrored: false) ?? _hipsBone ?? transform;
            if (MountSingleRigidInstance(prefab, primarySocket, spec, baseScale, conformalFit, isMirroredLeft: false, isGauntletProp, ref pieceGloveOffset))
                mountedCount++;

            if (spec.AttachToBothSides && !string.IsNullOrEmpty(spec.MirrorSocketBoneName))
            {
                Transform mirrorSocket = ResolveSocketForSlot(spec.Slot, spec.MirrorSocketBoneName, mirrored: true);
                if (mirrorSocket != null && mirrorSocket != primarySocket)
                {
                    if (MountSingleRigidInstance(prefab, mirrorSocket, spec, baseScale, conformalFit, isMirroredLeft: true, isGauntletProp, ref pieceGloveOffset))
                        mountedCount++;
                }
            }

            return mountedCount > 0;
        }

        private bool MountSingleRigidInstance(
            GameObject prefab,
            Transform socket,
            ModularEquipmentVisualSpec spec,
            float uniformScale,
            ArmorConformalFitResult conformalFit,
            bool isMirroredLeft,
            bool isGauntletProp,
            ref float pieceGloveOffset)
        {
            if (prefab == null || socket == null) return false;

            var inst = Instantiate(prefab, socket, false);
            inst.name = isMirroredLeft
                ? $"ModularSocket_{spec.Slot}_{spec.ItemId}_L"
                : $"ModularSocket_{spec.Slot}_{spec.ItemId}";
            StripAnimatorsAndPhysics(inst);

            var renderers = inst.GetComponentsInChildren<Renderer>(true);
            if (renderers == null || renderers.Length == 0)
            {
                inst.SetActive(false);
                inst.transform.SetParent(null, false);
                SafeDestroy(inst);
                return false;
            }

            Vector3 compScale = ComputeBoneCompensatedScale(socket, uniformScale);
            float rigidScaleY = isGauntletProp ? 1f : conformalFit.ScaleY;
            compScale = new Vector3(
                Mathf.Abs(compScale.x * conformalFit.ScaleX),
                Mathf.Abs(compScale.y * rigidScaleY),
                Mathf.Abs(compScale.z * conformalFit.ScaleZ));
            // Mantem escala estritamente positiva no lado esquerdo (nunca -X) para evitar inversao de winding/normais
            // e faces internas pretas em malhas isReadable=0.
            // Nos ossos Mixamo LeftHand/RightHand, +Y aponta distalmente e +Z para baixo em ambos os lados,
            // entao Quaternion.identity preserva palma para baixo e placa dorsal para cima sem giro de 180 deg.
            inst.transform.localScale = compScale;
            if (isGauntletProp)
            {
                float invY = Mathf.Abs(socket.lossyScale.y) > 0.0001f ? 1f / Mathf.Abs(socket.lossyScale.y) : 1f;
                float rootScale = Mathf.Max(0.1f, Mathf.Abs(transform.lossyScale.y));
                inst.transform.localPosition = new Vector3(0f, (0.04f + conformalFit.OffsetY) * invY * rootScale, conformalFit.OffsetZ * invY * rootScale);
                inst.transform.localRotation = Quaternion.identity;
            }
            else
            {
                inst.transform.localPosition = new Vector3(0f, conformalFit.OffsetY, conformalFit.OffsetZ);
                inst.transform.localRotation = Quaternion.identity;
                bool isWeaponProp = !string.IsNullOrEmpty(spec.ResourceBasePath)
                    && spec.ResourceBasePath.IndexOf("Models/Weapons/", StringComparison.OrdinalIgnoreCase) >= 0;
                if (!isWeaponProp)
                    FitRigidPieceToBone(inst, socket, spec.Slot, renderers);
            }

            if (!string.IsNullOrEmpty(spec.ResourceBasePath)
                && spec.ResourceBasePath.IndexOf("Models/Weapons/", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                CharacterWeaponAttachmentController.PreserveOrUpgradeWeaponMaterials(inst, spec.ResourceBasePath);
            }

            for (int i = 0; i < renderers.Length; i++)
                ConfigureMountedRendererLighting(renderers[i], spec.ResourceBasePath, spec.Slot);

            if (spec.Slot == EquipmentSlot.Gloves)
            {
                string socketCanon = EquipmentFitRules.CanonicalBoneName(socket.name);
                bool isLeftSocket = isMirroredLeft
                    || socketCanon.IndexOf("Left", StringComparison.OrdinalIgnoreCase) >= 0;
                var mfs = inst.GetComponentsInChildren<MeshFilter>(true);
                for (int i = 0; i < mfs.Length; i++)
                {
                    var sharedMesh = mfs[i] != null ? mfs[i].sharedMesh : null;
                    if (sharedMesh == null) continue;
                    bool isSingleSide = sharedMesh.bounds.extents.x <= GloveFullPairHalfWidthThresholdMeters;
                    float extentsThickness = ComputeGloveShieldThicknessOffset(sharedMesh, conformalFit, isSingleSide, isLeftSocket);
                    if (extentsThickness > pieceGloveOffset)
                        pieceGloveOffset = extentsThickness;
                }
            }

            TrackSpawned(spec.Slot, inst);
            return true;
        }

        /// <summary>
        /// Encaixe rígido AAA: mede o comprimento real do osso (até a junta filha) e o tamanho da malha (bounds em mundo)
        /// e aplica <see cref="EquipmentFitRules.ComputeRigidPlacement"/> — braçadeiras no meio do osso e coroa sobre o crânio —
        /// em vez de colar o pivô da malha na cabeça do osso.
        /// </summary>
        private void FitRigidPieceToBone(GameObject inst, Transform socket, EquipmentSlot slot, Renderer[] renderers)
        {
            if (inst == null || socket == null || renderers == null || renderers.Length == 0) return;

            string canon = EquipmentFitRules.CanonicalBoneName(socket.name);
            Transform child = ResolveBone(EquipmentFitRules.GetChildBoneName(canon));
            float boneLen = child != null ? Vector3.Distance(socket.position, child.position) : 0f;
            if (boneLen < 0.01f)
                boneLen = 0.12f * Mathf.Max(0.1f, Mathf.Abs(transform.lossyScale.y));

            Bounds wb = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
                if (renderers[i] != null) wb.Encapsulate(renderers[i].bounds);
            if (wb.size.sqrMagnitude < 1e-8f) return;

            var placement = EquipmentFitRules.ComputeRigidPlacement(slot, boneLen, wb.size.x, wb.size.y, wb.size.z);
            inst.transform.localScale *= placement.UniformScale;

            Vector3 jointA = socket.position;
            Vector3 jointB = child != null ? child.position : socket.position;
            Vector3 anchor = Vector3.LerpUnclamped(jointA, jointB, placement.AlongBone);
            Vector3 lateral = anchor - (_hipsBone != null ? _hipsBone.position : transform.position);
            lateral.y = 0f;
            lateral = lateral.sqrMagnitude > 1e-6f ? lateral.normalized : Vector3.zero;
            Vector3 target = anchor + Vector3.up * placement.UpOffset + lateral * placement.OutwardOffset;

            // Centraliza o centro dos bounds (não o pivô do FBX) no alvo — corrige pivôs fora do centro da peça.
            Vector3 centerAfterScale = inst.transform.position
                + (wb.center - inst.transform.position) * placement.UniformScale;
            inst.transform.position += target - centerAfterScale;
        }

        private Vector3 ComputeBoneCompensatedScale(Transform socket, float desiredUniformScale)
        {
            Vector3 parentLossy = socket != null ? socket.lossyScale : Vector3.one;
            float invX = Mathf.Abs(parentLossy.x) > 0.0001f ? 1f / parentLossy.x : 1f;
            float invY = Mathf.Abs(parentLossy.y) > 0.0001f ? 1f / parentLossy.y : 1f;
            float invZ = Mathf.Abs(parentLossy.z) > 0.0001f ? 1f / parentLossy.z : 1f;
            float rootScale = Mathf.Max(0.1f, Mathf.Abs(transform.lossyScale.y));
            float factor = rootScale * Mathf.Max(0.1f, desiredUniformScale);
            return new Vector3(invX * factor, invY * factor, invZ * factor);
        }

        private Bounds ComputeAntiCullingLocalBounds(Transform rootBone)
        {
            float maxAxis = 1f;
            if (rootBone != null)
            {
                Vector3 ls = rootBone.lossyScale;
                maxAxis = Mathf.Max(0.001f, Mathf.Max(Mathf.Abs(ls.x), Mathf.Max(Mathf.Abs(ls.y), Mathf.Abs(ls.z))));
            }
            float worldScale = Mathf.Max(0.1f, Mathf.Abs(transform.lossyScale.y));
            float localExtent = (3.0f * worldScale) / maxAxis;
            return new Bounds(Vector3.zero, new Vector3(localExtent, localExtent, localExtent));
        }

        private void ConfigureMountedRendererLighting(Renderer ren, string resourcePath, EquipmentSlot slot)
        {
            if (ren == null) return;
            if (_baseBodySmr != null)
            {
                ren.shadowCastingMode = _baseBodySmr.shadowCastingMode;
                ren.receiveShadows = _baseBodySmr.receiveShadows;
                ren.reflectionProbeUsage = _baseBodySmr.reflectionProbeUsage;
                if (_baseBodySmr.probeAnchor != null)
                    ren.probeAnchor = _baseBodySmr.probeAnchor;
            }
            else
            {
                ren.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                ren.receiveShadows = true;
                ren.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.BlendProbes;
            }

            // Vincula automaticamente as texturas PBR 1K (Albedo + Normal + Emissive) de Textures/Equipment/<key>_*
            // com perfis multi-slot forjados (_ArmorPlate / _UnderSuit / _ArmorTrim) ou preserva materiais CAD nativos!
            bool isGloves = slot == EquipmentSlot.Gloves;
            bool boundPbr = EquipmentPbrMaterialBinder.ApplyExternalPbrOrPreserveNative(
                ren.gameObject,
                resourcePath ?? ren.name,
                disableShadows: false,
                emissionIntensity: 1.00f,
                doubleSided: isGloves,
                forceUpdateWhenOffscreen: !isGloves);

            if (!boundPbr)
                AAAVisualMaterialUpgrader.UpgradeInstantiatedModel(ren.gameObject, resourcePath ?? ren.name);
        }

        private void ApplyBodyMaskAndOffsets(BodyCoverageMask mask, float soleThickness, float gloveOuterOffset, AvatarGenderArchetype gender)
        {
            _activeCoverageMask = mask;
            _activeSoleThickness = Mathf.Clamp(soleThickness, 0f, 0.08f);
            _activeGloveOuterOffset = Mathf.Clamp(gloveOuterOffset, 0f, 0.06f);

            bool hasMountedArmor = _spawnedBySlot.TryGetValue(EquipmentSlot.Armor, out var armorList) && armorList != null && armorList.Count > 0;
            bool hasMountedPants = _spawnedBySlot.TryGetValue(EquipmentSlot.LegShinKnee, out var legsList) && legsList != null && legsList.Count > 0;

            // 1. Atualiza os BlendShapes (Shrink_Torso/Arms/Hands/Legs/Feet/ShouldersLite -> 0 ou 100) sem ler mesh.vertices
            //    Suprime o encolhimento agressivo de 50mm no deltoide (Shrink_Shoulders) que criava picos triangulares no ombro!
            if (_baseBodySmr != null)
            {
                for (int i = 0; i < ShrinkShapeKeyNames.Length; i++)
                {
                    string key = ShrinkShapeKeyNames[i];
                    if (_bodyBlendShapeIndices.TryGetValue(key, out int idx) && idx >= 0)
                    {
                        float w = SuppressVertexColorBlackBleed
                            ? ArmorShaderCoveragePolicy.ComputeSafeBlendShapeWeight(mask, key, hasConformalClosedArmor: hasMountedArmor)
                            : AvatarCoverageRules.GetBlendShapeWeight(mask, key);
                        _baseBodySmr.SetBlendShapeWeight(idx, w);
                    }
                }

                // 2. Atualiza MaterialPropertyBlock no corpo (SRP Batcher safe — zero duplicação de Material!)
                //    Usa ArmorShaderCoveragePolicy para eliminar o artefato de bordas pretas serrilhadas/rasgadas no peito/ombros!
                var covered = SuppressVertexColorBlackBleed
                    ? ArmorShaderCoveragePolicy.ComputeSafeShaderCoveredZones(mask, _activeArmorModelPath, gender, hasMountedArmor, hasMountedPants)
                    : AvatarCoverageRules.GetShaderCoveredZones(mask);
                var discard = AvatarCoverageRules.GetShaderDiscardMask(mask);
                _lastAppliedShaderCoveredZones = covered;

                _bodyMpb ??= new MaterialPropertyBlock();
                _baseBodySmr.GetPropertyBlock(_bodyMpb);
                _bodyMpb.SetVector(PropCoveredZones, new Vector4(covered.X, covered.Y, covered.Z, covered.W));
                _bodyMpb.SetVector(PropDiscardMask, new Vector4(discard.X, discard.Y, discard.Z, discard.W));
                _bodyMpb.SetFloat(PropHeadClipY, AvatarCoverageRules.GetHeadClipY(gender));
                _baseBodySmr.SetPropertyBlock(_bodyMpb);
            }

            // 3. Compensa altura da sola da bota (soleThickness) no Y visual sem mover o CharacterController físico
            if (_visualRoot != null && _visualRoot != transform && _baseVisualYCaptured)
            {
                var lp = _visualRoot.localPosition;
                lp.y = _baseVisualLocalY + _activeSoleThickness;
                _visualRoot.localPosition = lp;
            }

            // 4. Repassa espessura externa da manopla e offsets reais de armadura (quadril/costas) ao controlador de armas
            ComputeArmorHolsterOffsets(hasMountedArmor, hasMountedPants, out _activeHipArmorOffset, out _activeChestBackArmorOffset);
            if (_weaponController == null)
                _weaponController = GetComponent<CharacterWeaponAttachmentController>();
            _weaponController?.SetGloveOuterRadiusOffset(_activeGloveOuterOffset);
            _weaponController?.SetArmorHolsterOffsets(_activeHipArmorOffset, _activeChestBackArmorOffset);
        }

        private void ComputeArmorHolsterOffsets(bool hasMountedArmor, bool hasMountedPants, out float hipExtra, out float chestBackExtra)
        {
            hipExtra = 0f;
            chestBackExtra = 0f;

            if (hasMountedArmor)
            {
                string low = (_activeArmorModelPath ?? string.Empty).ToLowerInvariant();
                if (low.Contains("_hv_") || low.Contains("heavy") || low.Contains("colosso") || low.Contains("vanguarda"))
                {
                    chestBackExtra = 0.036f;
                    hipExtra = Mathf.Max(hipExtra, 0.022f);
                }
                else if (low.Contains("_md_") || low.Contains("medium") || low.Contains("arconte") || low.Contains("equilibrio"))
                {
                    chestBackExtra = 0.022f;
                    hipExtra = Mathf.Max(hipExtra, 0.015f);
                }
                else
                {
                    chestBackExtra = 0.012f;
                    hipExtra = Mathf.Max(hipExtra, 0.010f);
                }
                if (_activeConformalFits.TryGetValue(EquipmentSlot.Armor, out var aFit) && !aFit.IsIdentity)
                    chestBackExtra = Mathf.Clamp(chestBackExtra + Mathf.Max(0f, aFit.OffsetZ), 0.008f, 0.055f);
            }

            if (hasMountedPants)
            {
                string low = (_activePantsModelPath ?? string.Empty).ToLowerInvariant();
                float pantsHip;
                if (low.Contains("_hv_") || low.Contains("heavy") || low.Contains("colosso") || low.Contains("vanguarda"))
                    pantsHip = 0.028f;
                else if (low.Contains("_md_") || low.Contains("medium") || low.Contains("arconte") || low.Contains("equilibrio"))
                    pantsHip = 0.018f;
                else
                    pantsHip = 0.010f;
                hipExtra = Mathf.Clamp(Mathf.Max(hipExtra, pantsHip), 0f, 0.050f);
            }
        }

        private GameObject ResolvePrefab(string resourcePath)
        {
            if (string.IsNullOrWhiteSpace(resourcePath)) return null;
            if (PrefabLoaderOverride != null)
                return PrefabLoaderOverride(resourcePath);
            return LoadCachedPrefab(resourcePath);
        }

        private void TrackSpawned(EquipmentSlot slot, GameObject go)
        {
            if (!_spawnedBySlot.TryGetValue(slot, out var list))
            {
                list = new List<GameObject>(2);
                _spawnedBySlot[slot] = list;
            }
            list.Add(go);
        }

        private static void StripAnimatorsAndPhysics(GameObject root)
        {
            if (root == null) return;
            foreach (var anim in root.GetComponentsInChildren<Animator>(true))
            {
                if (anim == null) continue;
                anim.enabled = false;
                SafeDestroy(anim);
            }
            foreach (var joint in root.GetComponentsInChildren<Joint>(true))
                SafeDestroy(joint);
            foreach (var rb in root.GetComponentsInChildren<Rigidbody>(true))
            {
                if (rb == null) continue;
                rb.isKinematic = true;
                rb.detectCollisions = false;
                SafeDestroy(rb);
            }
            foreach (var col in root.GetComponentsInChildren<Collider>(true))
            {
                if (col == null) continue;
                col.enabled = false;
                SafeDestroy(col);
            }
            foreach (var cloth in root.GetComponentsInChildren<Cloth>(true))
            {
                if (cloth == null) continue;
                cloth.enabled = false;
                SafeDestroy(cloth);
            }
        }

        private static void SafeDestroy(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }

        private static GameObject LoadCachedPrefab(string resourcePath)
        {
            if (string.IsNullOrWhiteSpace(resourcePath)) return null;
            if (PrefabCache.TryGetValue(resourcePath, out var cached) && cached != null) return cached;
            var loaded = Resources.Load<GameObject>(resourcePath);
            if (loaded != null)
                PrefabCache[resourcePath] = loaded;
            return loaded;
        }

        private static string BuildSignature(CombatUnitState u, AvatarGenderArchetype g, string bodyPresetId)
        {
            return $"{(int)g}|{bodyPresetId}|{u.EquippedHeadpieceId}|{u.EquippedArmorId}|{u.EquippedArmId}|{u.EquippedForearmId}|{u.EquippedGlovesId}|{u.EquippedLegShinKneeId}|{u.EquippedFeetId}";
        }
    }
}
