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
            "Shrink_Feet"
        };

        private static readonly Dictionary<string, GameObject> PrefabCache =
            new Dictionary<string, GameObject>(StringComparer.OrdinalIgnoreCase);

        private readonly Dictionary<string, Transform> _bonesByCleanName =
            new Dictionary<string, Transform>(StringComparer.OrdinalIgnoreCase);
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

        private float _baseVisualLocalY;
        private bool _baseVisualYCaptured;
        private bool _skeletonIndexed;
        private BodyCoverageMask _activeCoverageMask = BodyCoverageMask.None;
        private float _activeSoleThickness;
        private float _activeGloveOuterOffset;
        private string _lastAppliedSignature = "";

        public BodyCoverageMask ActiveCoverageMask => _activeCoverageMask;
        public float ActiveSoleThickness => _activeSoleThickness;
        public float ActiveGloveOuterRadiusOffset => _activeGloveOuterOffset;
        public int CachedBoneCount => _bonesByCleanName.Count;
        public Transform EquippedRoot => _equippedRoot;
        public SkinnedMeshRenderer BaseBodyRenderer => _baseBodySmr;

        private void Awake()
        {
            IndexSkeletonIfNeeded();
        }

        public void SetVisualRoot(Transform visualRoot)
        {
            _visualRoot = visualRoot != null ? visualRoot : transform;
            _baseVisualLocalY = _visualRoot.localPosition.y;
            _baseVisualYCaptured = true;
        }

        public void IndexSkeletonIfNeeded(bool force = false)
        {
            if (_skeletonIndexed && !force && _bonesByCleanName.Count > 0) return;

            _bonesByCleanName.Clear();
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
                RegisterBone(t);
            }

            _bonesByCleanName.TryGetValue("Hips", out _hipsBone);
            if (_hipsBone == null && _baseBodySmr != null)
                _hipsBone = _baseBodySmr.rootBone;

            _weaponController = GetComponent<CharacterWeaponAttachmentController>();
            _bodyMpb ??= new MaterialPropertyBlock();
            _skeletonIndexed = true;
        }

        private void RegisterBone(Transform t)
        {
            if (t == null) return;
            string clean = AvatarCoverageRules.NormalizeBoneName(t.name);
            if (!string.IsNullOrEmpty(clean) && !_bonesByCleanName.ContainsKey(clean))
                _bonesByCleanName[clean] = t;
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
            return !string.IsNullOrEmpty(clean) && _bonesByCleanName.TryGetValue(clean, out var tr) ? tr : null;
        }

        /// <summary>
        /// Aplica todos os equipamentos modulares equipados na unidade (11 slots), atualiza os 5 BlendShapes,
        /// aplica o MaterialPropertyBlock da Segunda Pele Escura / clip(), compensa soleThickness e repassa
        /// gloveOuterRadiusOffset ao controlador de escudo.
        /// </summary>
        public void ApplyLoadout(CombatUnitState unit, AvatarGenderArchetype gender, bool force = false)
        {
            IndexSkeletonIfNeeded();
            if (unit == null)
            {
                ClearEquippedPieces();
                ApplyBodyMaskAndOffsets(BodyCoverageMask.None, 0f, 0f, gender);
                _lastAppliedSignature = "";
                return;
            }

            string sig = BuildSignature(unit, gender);
            if (!force && string.Equals(_lastAppliedSignature, sig, StringComparison.Ordinal))
                return;
            _lastAppliedSignature = sig;

            ClearEquippedPieces();

            var slotItems = new (EquipmentSlot slot, string itemId)[]
            {
                (EquipmentSlot.Headpiece, unit.EquippedHeadpieceId),
                (EquipmentSlot.Armor, unit.EquippedArmorId),
                (EquipmentSlot.Shoulder, unit.EquippedShoulderId),
                (EquipmentSlot.Arm, unit.EquippedArmId),
                (EquipmentSlot.Forearm, unit.EquippedForearmId),
                (EquipmentSlot.Gloves, unit.EquippedGlovesId),
                (EquipmentSlot.LegShinKnee, unit.EquippedLegShinKneeId),
                (EquipmentSlot.Feet, unit.EquippedFeetId)
            };

            BodyCoverageMask totalMask = AvatarCoverageRules.ComputeCoverageMask(unit);
            float maxSole = 0f;
            float maxGloveOffset = 0f;

            for (int i = 0; i < slotItems.Length; i++)
            {
                var entry = slotItems[i];
                if (string.IsNullOrWhiteSpace(entry.itemId)) continue;
                var spec = AvatarCoverageRules.ResolveVisualSpec(entry.slot, entry.itemId);
                if (spec == null) continue;

                totalMask |= spec.CoverageMask;
                if (spec.SoleThicknessMeters > maxSole)
                    maxSole = spec.SoleThicknessMeters;
                if (spec.GloveOuterRadiusOffsetMeters > maxGloveOffset)
                    maxGloveOffset = spec.GloveOuterRadiusOffsetMeters;

                TryMountEquipmentPiece(spec, gender, ref maxGloveOffset);
            }

            ApplyBodyMaskAndOffsets(totalMask, maxSole, maxGloveOffset, gender);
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
                    if (list[i] == null) continue;
                    if (Application.isPlaying) Destroy(list[i]);
                    else DestroyImmediate(list[i]);
                }
                list.Clear();
            }
            _spawnedBySlot.Clear();
        }

        private void TryMountEquipmentPiece(ModularEquipmentVisualSpec spec, AvatarGenderArchetype gender, ref float maxGloveOffset)
        {
            string genderedPath = AvatarCoverageRules.ResolveGenderedModelPath(spec.ResourceBasePath, gender);
            GameObject prefab = LoadCachedPrefab(genderedPath) ?? LoadCachedPrefab(spec.ResourceBasePath);
            if (prefab == null) return;

            if (spec.AttachmentKind == ModularArmorAttachmentKind.RigidSocket)
            {
                Transform socket = ResolveBone(spec.SocketBoneName) ?? _hipsBone ?? transform;
                var inst = Instantiate(prefab, socket);
                inst.name = $"ModularSocket_{spec.Slot}_{spec.ItemId}";
                StripAnimatorsAndPhysics(inst);
                float sc = gender == AvatarGenderArchetype.Female ? FemaleRigidSocketScale : 1.0f;
                inst.transform.localPosition = Vector3.zero;
                inst.transform.localRotation = Quaternion.identity;
                inst.transform.localScale = Vector3.one * sc;
                TrackSpawned(spec.Slot, inst);
                return;
            }

            // Peça Skinned Modular: instancia temporariamente, extrai APENAS SkinnedMeshRenderers para EquippedMeshesRoot,
            // descarta ossos duplicados e qualquer Animator do prefab, e remapeia smr.bones no MasterSkeleton!
            var tempRoot = Instantiate(prefab);
            StripAnimatorsAndPhysics(tempRoot);

            var smrs = tempRoot.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            for (int i = 0; i < smrs.Length; i++)
            {
                var smr = smrs[i];
                if (smr == null || smr.sharedMesh == null) continue;

                Transform[] srcBones = smr.bones;
                Transform[] remapped = new Transform[srcBones != null ? srcBones.Length : 0];
                for (int b = 0; b < remapped.Length; b++)
                {
                    string bn = srcBones[b] != null ? srcBones[b].name : "";
                    remapped[b] = ResolveBone(bn) ?? _hipsBone ?? transform;
                }

                // Move somente o objeto do SkinnedMeshRenderer para EquippedMeshesRoot
                smr.transform.SetParent(_equippedRoot, false);
                smr.transform.localPosition = Vector3.zero;
                smr.transform.localRotation = Quaternion.identity;
                smr.transform.localScale = Vector3.one;
                smr.bones = remapped;
                smr.rootBone = _hipsBone != null ? _hipsBone : transform;
                // Trava anti-culling (3x3x3m) — 100% seguro com isReadable: 0
                smr.localBounds = new Bounds(Vector3.zero, new Vector3(3f, 3f, 3f));
                smr.updateWhenOffscreen = false;

                // Se for Luva/Manopla, usa Mesh.bounds.extents (legível mesmo com isReadable=0) para refinar offset do escudo
                if (spec.Slot == EquipmentSlot.Gloves && smr.sharedMesh != null)
                {
                    float extentsThickness = Mathf.Clamp(smr.sharedMesh.bounds.extents.z * 0.18f, 0.008f, 0.045f);
                    if (extentsThickness > maxGloveOffset)
                        maxGloveOffset = extentsThickness;
                }

                TrackSpawned(spec.Slot, smr.gameObject);
            }

            // Descarta a árvore de ossos vazia do prefab instanciado (zero ossos duplicados na cena!)
            if (Application.isPlaying) Destroy(tempRoot);
            else DestroyImmediate(tempRoot);
        }

        private void ApplyBodyMaskAndOffsets(BodyCoverageMask mask, float soleThickness, float gloveOuterOffset, AvatarGenderArchetype gender)
        {
            _activeCoverageMask = mask;
            _activeSoleThickness = Mathf.Clamp(soleThickness, 0f, 0.08f);
            _activeGloveOuterOffset = Mathf.Clamp(gloveOuterOffset, 0f, 0.06f);

            // 1. Atualiza os 5 BlendShapes (Shrink_Torso/Arms/Hands/Legs/Feet -> 0 ou 100) sem ler mesh.vertices
            if (_baseBodySmr != null)
            {
                for (int i = 0; i < ShrinkShapeKeyNames.Length; i++)
                {
                    string key = ShrinkShapeKeyNames[i];
                    if (_bodyBlendShapeIndices.TryGetValue(key, out int idx) && idx >= 0)
                        _baseBodySmr.SetBlendShapeWeight(idx, AvatarCoverageRules.GetBlendShapeWeight(mask, key));
                }

                // 2. Atualiza MaterialPropertyBlock no corpo (SRP Batcher safe — zero duplicação de Material!)
                var covered = AvatarCoverageRules.GetShaderCoveredZones(mask);
                var discard = AvatarCoverageRules.GetShaderDiscardMask(mask);
                _bodyMpb ??= new MaterialPropertyBlock();
                _baseBodySmr.GetPropertyBlock(_bodyMpb);
                _bodyMpb.SetVector(PropCoveredZones, new Vector4(covered.X, covered.Y, covered.Z, covered.W));
                _bodyMpb.SetVector(PropDiscardMask, new Vector4(discard.X, discard.Y, discard.Z, discard.W));
                _bodyMpb.SetFloat(PropHeadClipY, gender == AvatarGenderArchetype.Female ? 1.41f : 1.49f);
                _baseBodySmr.SetPropertyBlock(_bodyMpb);
            }

            // 3. Compensa altura da sola da bota (soleThickness) no Y visual sem mover o CharacterController físico
            if (_visualRoot != null && _visualRoot != transform && _baseVisualYCaptured)
            {
                var lp = _visualRoot.localPosition;
                lp.y = _baseVisualLocalY + _activeSoleThickness;
                _visualRoot.localPosition = lp;
            }

            // 4. Repassa espessura externa da manopla ao controlador de armas/escudo
            if (_weaponController == null)
                _weaponController = GetComponent<CharacterWeaponAttachmentController>();
            _weaponController?.SetGloveOuterRadiusOffset(_activeGloveOuterOffset);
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
                if (Application.isPlaying) Destroy(anim);
                else DestroyImmediate(anim);
            }
            foreach (var col in root.GetComponentsInChildren<Collider>(true))
            {
                if (Application.isPlaying) Destroy(col);
                else DestroyImmediate(col);
            }
            foreach (var rb in root.GetComponentsInChildren<Rigidbody>(true))
            {
                if (Application.isPlaying) Destroy(rb);
                else DestroyImmediate(rb);
            }
        }

        private static GameObject LoadCachedPrefab(string resourcePath)
        {
            if (string.IsNullOrWhiteSpace(resourcePath)) return null;
            if (PrefabCache.TryGetValue(resourcePath, out var cached)) return cached;
            var loaded = Resources.Load<GameObject>(resourcePath);
            PrefabCache[resourcePath] = loaded;
            return loaded;
        }

        private static string BuildSignature(CombatUnitState u, AvatarGenderArchetype g)
        {
            return $"{(int)g}|{u.EquippedHeadpieceId}|{u.EquippedArmorId}|{u.EquippedShoulderId}|{u.EquippedArmId}|{u.EquippedForearmId}|{u.EquippedGlovesId}|{u.EquippedLegShinKneeId}|{u.EquippedFeetId}";
        }
    }
}
