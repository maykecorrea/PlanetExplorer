using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Items;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Controlador 3D de Equipamentos Visuais para Personagens de RPG:
    /// - Suporta Modelos .fbx / Prefabs reais colocados em Resources/Models/Equipment/<VisualAssetId>
    /// - Faz Rebinding automático de ossos (SkinnedMeshRenderer) para armaduras com Rig Mixamo/Blender
    /// - Faz Encaixe direto em Bone Sockets (mãos, cabeça, ombros, costas, antebraço, perna, pés, pescoço) para itens rígidos
    /// - Enquanto um .fbx ainda não foi enviado, gera automaticamente modelos 3D estilizados distintos por item/tier!
    /// </summary>
    public class CharacterVisualEquipmentController : MonoBehaviour
    {
        private readonly Dictionary<CharacterBoneAnchor, Transform> _anchorTransforms =
            new Dictionary<CharacterBoneAnchor, Transform>();
        private readonly Dictionary<string, Transform> _skeletonBoneLookup =
            new Dictionary<string, Transform>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, GameObject> _spawnedAttachments =
            new Dictionary<string, GameObject>();

        private Transform _proceduralSocketRoot;
        private Shader _cachedLitShader;
        private bool _socketsInitialized;

        public string LastAppliedSignature { get; private set; } = "__uninitialized__";
        public int ActiveAttachmentCount => _spawnedAttachments.Count;
        public bool AllowProceduralFallbackProps { get; set; } = false;

        public GameObject GetAttachmentObject(string bindingKey)
        {
            return !string.IsNullOrEmpty(bindingKey) && _spawnedAttachments.TryGetValue(bindingKey, out var go)
                ? go
                : null;
        }

        public Transform GetAnchorTransform(CharacterBoneAnchor anchor)
        {
            EnsureSocketsInitialized();
            return _anchorTransforms.TryGetValue(anchor, out var t) ? t : transform;
        }

        public void EnsureSocketsInitialized(bool forceRebuild = false)
        {
            if (_socketsInitialized && !forceRebuild) return;
            _socketsInitialized = true;
            _anchorTransforms.Clear();
            _skeletonBoneLookup.Clear();

            foreach (var t in GetComponentsInChildren<Transform>(true))
            {
                string clean = NormalizeBoneName(t.name);
                if (!string.IsNullOrEmpty(clean) && !_skeletonBoneLookup.ContainsKey(clean))
                    _skeletonBoneLookup[clean] = t;
            }

            var animator = GetComponentInChildren<Animator>();
            bool hasHumanoidAvatar = animator != null && animator.isHuman;

            foreach (CharacterBoneAnchor anchor in Enum.GetValues(typeof(CharacterBoneAnchor)))
            {
                Transform resolved = hasHumanoidAvatar ? ResolveFromHumanoid(animator, anchor) : null;
                if (resolved == null)
                    resolved = ResolveFromSkeletonNames(anchor);
                if (resolved == null)
                    resolved = GetOrCreateProceduralSocket(anchor);

                _anchorTransforms[anchor] = resolved;
            }
        }

        public void ApplyVisualLoadout(CombatUnitState unit, MedicalBackpackState backpack = null, bool forceRefresh = false)
        {
            EnsureSocketsInitialized();

            bool allowArmorVisuals = PlanetDiscover.Presentation.Characters.ModularAvatarEquipmentAssembler.AllowsArmorVisualOverlays(unit, gameObject);
            string signature = (allowArmorVisuals ? "A1|" : "A0|") + EquipmentVisualResolver.ComputeVisualSignature(unit, backpack);
            if (!forceRefresh && signature == LastAppliedSignature)
                return;

            ClearAllSpawnedAttachments();
            LastAppliedSignature = signature;

            var bindings = EquipmentVisualResolver.ResolveBindings(unit, backpack);
            foreach (var binding in bindings)
            {
                if (!allowArmorVisuals
                    && binding.Slot != EquipmentSlot.Weapon
                    && binding.Slot != EquipmentSlot.Shield)
                    continue;
                SpawnAttachmentForBinding(binding);
            }
        }

        public void ClearAllSpawnedAttachments()
        {
            foreach (var kv in _spawnedAttachments)
            {
                if (kv.Value == null) continue;
                if (Application.isPlaying) Destroy(kv.Value);
                else DestroyImmediate(kv.Value);
            }
            _spawnedAttachments.Clear();
        }

        private void OnDestroy()
        {
            ClearAllSpawnedAttachments();
        }

        private void SpawnAttachmentForBinding(EquipmentVisualBinding binding)
        {
            Transform anchor = GetAnchorTransform(binding.Anchor);

            GameObject prefab = Resources.Load<GameObject>("Models/Equipment/" + binding.VisualAssetId);
            if (prefab == null && binding.ItemId != binding.VisualAssetId)
                prefab = Resources.Load<GameObject>("Models/Equipment/" + binding.ItemId);

            GameObject instance;
            if (prefab != null)
            {
                instance = Instantiate(prefab, transform);
                instance.name = $"Eq3D_{binding.BindingKey}";

                foreach (var dupAnim in instance.GetComponentsInChildren<Animator>(true))
                {
                    if (dupAnim == null) continue;
                    dupAnim.enabled = false;
                    if (Application.isPlaying) Destroy(dupAnim);
                    else DestroyImmediate(dupAnim);
                }

                bool reboundSkinned = TryRebindSkinnedMeshesToCharacter(instance);
                if (!reboundSkinned)
                {
                    instance.transform.SetParent(anchor, false);
                    ApplyAnchorLocalPose(instance.transform, binding);
                }

                PlanetDiscover.Presentation.Characters.EquipmentPbrMaterialBinder.ApplyExternalPbrOrPreserveNative(
                    instance,
                    binding.VisualAssetId ?? binding.ItemId,
                    disableShadows: false,
                    emissionIntensity: 1.45f);
            }
            else
            {
                if (!AllowProceduralFallbackProps)
                    return;
                instance = CreateStyledFallbackProp(binding, anchor);
            }

            _spawnedAttachments[binding.BindingKey] = instance;
        }

        /// <summary>
        /// Técnica AAA de RPG Modular: se o FBX de armadura vier com SkinnedMeshRenderer e ossos
        /// compatíveis (Mixamo/Blender), reconecta os ossos diretamente na Armature animada do herói!
        /// </summary>
        private bool TryRebindSkinnedMeshesToCharacter(GameObject equipmentRoot)
        {
            var smrs = equipmentRoot.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            if (smrs == null || smrs.Length == 0 || _skeletonBoneLookup.Count <= 2)
                return false;

            int totalRebound = 0;
            foreach (var smr in smrs)
            {
                if (smr.bones == null || smr.bones.Length == 0) continue;
                var newBones = new Transform[smr.bones.Length];
                int matched = 0;
                for (int i = 0; i < smr.bones.Length; i++)
                {
                    var srcBone = smr.bones[i];
                    if (srcBone != null && _skeletonBoneLookup.TryGetValue(NormalizeBoneName(srcBone.name), out var targetBone))
                    {
                        newBones[i] = targetBone;
                        matched++;
                    }
                    else
                    {
                        newBones[i] = transform;
                    }
                }

                if (matched > 0)
                {
                    smr.bones = newBones;
                    if (smr.rootBone != null && _skeletonBoneLookup.TryGetValue(NormalizeBoneName(smr.rootBone.name), out var rootTarget))
                        smr.rootBone = rootTarget;
                    else if (_anchorTransforms.TryGetValue(CharacterBoneAnchor.Hips, out var hips))
                        smr.rootBone = hips;

                    float maxAxis = 1f;
                    if (smr.rootBone != null)
                    {
                        Vector3 ls = smr.rootBone.lossyScale;
                        maxAxis = Mathf.Max(0.001f, Mathf.Max(Mathf.Abs(ls.x), Mathf.Max(Mathf.Abs(ls.y), Mathf.Abs(ls.z))));
                    }
                    float localExtent = 3.0f / maxAxis;
                    smr.localBounds = new Bounds(Vector3.zero, new Vector3(localExtent, localExtent, localExtent));
                    smr.updateWhenOffscreen = false;

                    totalRebound++;
                }
            }

            if (totalRebound > 0)
            {
                equipmentRoot.transform.localPosition = Vector3.zero;
                equipmentRoot.transform.localRotation = Quaternion.identity;
                equipmentRoot.transform.localScale = Vector3.one;
                return true;
            }
            return false;
        }

        private static void ApplyAnchorLocalPose(Transform tr, EquipmentVisualBinding binding)
        {
            tr.localRotation = Quaternion.identity;
            tr.localScale = Vector3.one;
            if (binding.Anchor == CharacterBoneAnchor.SpineBackpack)
            {
                tr.localPosition = new Vector3(0f, 0f, -0.18f);
                return;
            }
            tr.localPosition = Vector3.zero;
        }

        private Transform ResolveFromHumanoid(Animator animator, CharacterBoneAnchor anchor)
        {
            HumanBodyBones bone;
            switch (anchor)
            {
                case CharacterBoneAnchor.Hips: bone = HumanBodyBones.Hips; break;
                case CharacterBoneAnchor.SpineChest:
                case CharacterBoneAnchor.SpineBackpack: bone = HumanBodyBones.UpperChest; break;
                case CharacterBoneAnchor.Neck: bone = HumanBodyBones.Neck; break;
                case CharacterBoneAnchor.Head: bone = HumanBodyBones.Head; break;
                case CharacterBoneAnchor.LeftUpperArm: bone = HumanBodyBones.LeftUpperArm; break;
                case CharacterBoneAnchor.RightUpperArm: bone = HumanBodyBones.RightUpperArm; break;
                case CharacterBoneAnchor.LeftForearm: bone = HumanBodyBones.LeftLowerArm; break;
                case CharacterBoneAnchor.RightForearm: bone = HumanBodyBones.RightLowerArm; break;
                case CharacterBoneAnchor.LeftHand: bone = HumanBodyBones.LeftHand; break;
                case CharacterBoneAnchor.RightHand: bone = HumanBodyBones.RightHand; break;
                case CharacterBoneAnchor.LeftLowerLeg: bone = HumanBodyBones.LeftLowerLeg; break;
                case CharacterBoneAnchor.RightLowerLeg: bone = HumanBodyBones.RightLowerLeg; break;
                case CharacterBoneAnchor.LeftFoot: bone = HumanBodyBones.LeftFoot; break;
                case CharacterBoneAnchor.RightFoot: bone = HumanBodyBones.RightFoot; break;
                default: return null;
            }

            var t = animator.GetBoneTransform(bone);
            if (t == null && (anchor == CharacterBoneAnchor.SpineChest || anchor == CharacterBoneAnchor.SpineBackpack))
                t = animator.GetBoneTransform(HumanBodyBones.Chest) ?? animator.GetBoneTransform(HumanBodyBones.Spine);
            return t;
        }

        private Transform ResolveFromSkeletonNames(CharacterBoneAnchor anchor)
        {
            string[] candidates;
            switch (anchor)
            {
                case CharacterBoneAnchor.Root: return transform;
                case CharacterBoneAnchor.Hips: candidates = new[] { "Hips", "Pelvis", "Root" }; break;
                case CharacterBoneAnchor.SpineChest:
                case CharacterBoneAnchor.SpineBackpack:
                    candidates = new[] { "Spine2", "UpperChest", "Chest", "Spine1", "Spine" };
                    break;
                case CharacterBoneAnchor.Neck: candidates = new[] { "Neck", "Neck1" }; break;
                case CharacterBoneAnchor.Head: candidates = new[] { "Head", "HeadTop_End" }; break;
                case CharacterBoneAnchor.LeftUpperArm: candidates = new[] { "LeftArm", "LeftUpperArm", "upper_arm.L", "Arm_L" }; break;
                case CharacterBoneAnchor.RightUpperArm: candidates = new[] { "RightArm", "RightUpperArm", "upper_arm.R", "Arm_R" }; break;
                case CharacterBoneAnchor.LeftForearm: candidates = new[] { "LeftForeArm", "LeftLowerArm", "forearm.L", "ForeArm_L" }; break;
                case CharacterBoneAnchor.RightForearm: candidates = new[] { "RightForeArm", "RightLowerArm", "forearm.R", "ForeArm_R" }; break;
                case CharacterBoneAnchor.LeftHand: candidates = new[] { "LeftHand", "Hand_L", "hand.L" }; break;
                case CharacterBoneAnchor.RightHand: candidates = new[] { "RightHand", "Hand_R", "hand.R" }; break;
                case CharacterBoneAnchor.LeftLowerLeg: candidates = new[] { "LeftLeg", "LeftLowerLeg", "shin.L", "Leg_L" }; break;
                case CharacterBoneAnchor.RightLowerLeg: candidates = new[] { "RightLeg", "RightLowerLeg", "shin.R", "Leg_R" }; break;
                case CharacterBoneAnchor.LeftFoot: candidates = new[] { "LeftFoot", "Foot_L", "foot.L" }; break;
                case CharacterBoneAnchor.RightFoot: candidates = new[] { "RightFoot", "Foot_R", "foot.R" }; break;
                default: return null;
            }

            foreach (var c in candidates)
            {
                if (_skeletonBoneLookup.TryGetValue(NormalizeBoneName(c), out var found))
                {
                    if (anchor == CharacterBoneAnchor.SpineBackpack)
                        return EnsureOffsetChildSocket(found, "Socket_Backpack", new Vector3(0f, 0f, -0.17f));
                    return found;
                }
            }
            return null;
        }

        private static Transform EnsureOffsetChildSocket(Transform parentBone, string socketName, Vector3 localOffset)
        {
            var existing = parentBone.Find(socketName);
            if (existing != null) return existing;
            var go = new GameObject(socketName);
            go.transform.SetParent(parentBone, false);
            go.transform.localPosition = localOffset;
            return go.transform;
        }

        private Transform GetOrCreateProceduralSocket(CharacterBoneAnchor anchor)
        {
            if (_proceduralSocketRoot == null)
            {
                var found = transform.Find("ProceduralEquipSockets");
                if (found != null) _proceduralSocketRoot = found;
                else
                {
                    var go = new GameObject("ProceduralEquipSockets");
                    go.transform.SetParent(transform, false);
                    _proceduralSocketRoot = go.transform;
                }
            }

            string sockName = "Socket_" + anchor;
            var existing = _proceduralSocketRoot.Find(sockName);
            if (existing != null) return existing;

            var sock = new GameObject(sockName);
            sock.transform.SetParent(_proceduralSocketRoot, false);
            sock.transform.localPosition = GetDefaultLocalOffset(anchor);
            return sock.transform;
        }

        private static Vector3 GetDefaultLocalOffset(CharacterBoneAnchor anchor)
        {
            switch (anchor)
            {
                case CharacterBoneAnchor.Hips: return new Vector3(0f, 0.45f, 0f);
                case CharacterBoneAnchor.SpineChest: return new Vector3(0f, 0.72f, 0.04f);
                case CharacterBoneAnchor.SpineBackpack: return new Vector3(0f, 0.72f, -0.22f);
                case CharacterBoneAnchor.Neck: return new Vector3(0f, 0.92f, 0.04f);
                case CharacterBoneAnchor.Head: return new Vector3(0f, 1.05f, 0f);
                case CharacterBoneAnchor.LeftUpperArm: return new Vector3(-0.27f, 0.74f, 0f);
                case CharacterBoneAnchor.RightUpperArm: return new Vector3(0.27f, 0.74f, 0f);
                case CharacterBoneAnchor.LeftForearm: return new Vector3(-0.32f, 0.56f, 0.04f);
                case CharacterBoneAnchor.RightForearm: return new Vector3(0.32f, 0.56f, 0.04f);
                case CharacterBoneAnchor.LeftHand: return new Vector3(-0.35f, 0.40f, 0.10f);
                case CharacterBoneAnchor.RightHand: return new Vector3(0.35f, 0.40f, 0.10f);
                case CharacterBoneAnchor.LeftLowerLeg: return new Vector3(-0.12f, -0.15f, 0.05f);
                case CharacterBoneAnchor.RightLowerLeg: return new Vector3(0.12f, -0.15f, 0.05f);
                case CharacterBoneAnchor.LeftFoot: return new Vector3(-0.12f, -0.45f, 0.05f);
                case CharacterBoneAnchor.RightFoot: return new Vector3(0.12f, -0.45f, 0.05f);
                default: return Vector3.zero;
            }
        }

        private static string NormalizeBoneName(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return "";
            int colonIdx = raw.LastIndexOf(':');
            if (colonIdx >= 0 && colonIdx + 1 < raw.Length)
                raw = raw.Substring(colonIdx + 1);
            return raw.Replace("_", "").Replace(".", "").Replace("-", "").Trim();
        }

        private GameObject CreateStyledFallbackProp(EquipmentVisualBinding binding, Transform parentAnchor)
        {
            var root = new GameObject($"Eq3D_{binding.BindingKey}");
            root.transform.SetParent(parentAnchor, false);

            switch (binding.Slot)
            {
                case EquipmentSlot.Weapon:
                    BuildWeaponProp(root.transform, binding);
                    break;
                case EquipmentSlot.Shield:
                    CreatePart(root.transform, PrimitiveType.Cube, "ShieldPlate", Vector3.zero, new Vector3(0.06f, 0.42f, 0.34f), new Color(0.22f, 0.48f, 0.85f), metallic: 0.75f);
                    CreatePart(root.transform, PrimitiveType.Sphere, "ShieldCore", new Vector3(0.03f, 0f, 0f), new Vector3(0.08f, 0.14f, 0.14f), new Color(0.2f, 0.92f, 1f), emission: true);
                    break;
                case EquipmentSlot.Armor:
                    CreatePart(root.transform, PrimitiveType.Cube, "ChestPlate", new Vector3(0f, 0f, 0.03f), new Vector3(0.34f, 0.32f, 0.22f), new Color(0.24f, 0.28f, 0.36f), metallic: 0.7f);
                    CreatePart(root.transform, PrimitiveType.Sphere, "ChestReactor", new Vector3(0f, 0.04f, 0.14f), new Vector3(0.08f, 0.08f, 0.04f), new Color(0.15f, 0.9f, 1f), emission: true);
                    break;
                case EquipmentSlot.Arm:
                    CreatePart(root.transform, PrimitiveType.Cylinder, "ArmGuard", Vector3.zero, new Vector3(0.12f, 0.10f, 0.12f), new Color(0.35f, 0.42f, 0.52f), metallic: 0.7f);
                    break;
                case EquipmentSlot.Forearm:
                    CreatePart(root.transform, PrimitiveType.Cylinder, "ForearmBracer", Vector3.zero, new Vector3(0.10f, 0.11f, 0.10f), new Color(0.22f, 0.30f, 0.42f), metallic: 0.8f);
                    CreatePart(root.transform, PrimitiveType.Cube, "WristHolo", new Vector3(0f, 0f, 0.06f), new Vector3(0.06f, 0.05f, 0.02f), new Color(0.18f, 0.95f, 1f), emission: true);
                    break;
                case EquipmentSlot.LegShinKnee:
                    CreatePart(root.transform, PrimitiveType.Cube, "KneeGreave", new Vector3(0f, 0.05f, 0.05f), new Vector3(0.11f, 0.18f, 0.12f), new Color(0.32f, 0.34f, 0.40f), metallic: 0.7f);
                    break;
                case EquipmentSlot.Feet:
                    CreatePart(root.transform, PrimitiveType.Cube, "Boot", new Vector3(0f, -0.02f, 0.04f), new Vector3(0.12f, 0.09f, 0.22f), new Color(0.26f, 0.22f, 0.18f), metallic: 0.35f);
                    break;
                case EquipmentSlot.Headpiece:
                    // Adereço estilo Cocar Cósmico Tupã (tiara dourada + arco de penas brancas/ciano)
                    CreatePart(root.transform, PrimitiveType.Cylinder, "HeadBand", new Vector3(0f, 0.06f, 0f), new Vector3(0.24f, 0.03f, 0.24f), new Color(0.92f, 0.72f, 0.24f), metallic: 0.85f);
                    for (int i = -3; i <= 3; i++)
                    {
                        float ang = i * 20f * Mathf.Deg2Rad;
                        var fPos = new Vector3(Mathf.Sin(ang) * 0.16f, 0.18f + Mathf.Cos(ang) * 0.08f, -0.04f);
                        var feather = CreatePart(root.transform, PrimitiveType.Cube, $"Feather_{i}", fPos, new Vector3(0.04f, i == 0 ? 0.26f : 0.19f, 0.015f),
                            i == 0 ? new Color(0.96f, 0.78f, 0.25f) : new Color(0.95f, 0.95f, 0.92f), emission: i == 0);
                        feather.transform.localRotation = Quaternion.Euler(-15f, 0f, -i * 18f);
                    }
                    break;
                case EquipmentSlot.Necklace:
                    CreatePart(root.transform, PrimitiveType.Cylinder, "Collar", Vector3.zero, new Vector3(0.16f, 0.02f, 0.16f), new Color(0.88f, 0.68f, 0.20f), metallic: 0.9f);
                    CreatePart(root.transform, PrimitiveType.Sphere, "CrystalPendant", new Vector3(0f, -0.04f, 0.10f), new Vector3(0.05f, 0.06f, 0.04f), new Color(0.15f, 0.95f, 1f), emission: true);
                    break;
                case EquipmentSlot.Ring:
                case EquipmentSlot.Accessory:
                    CreatePart(root.transform, PrimitiveType.Sphere, "AetherRing", new Vector3(0.02f, 0.01f, 0.03f), new Vector3(0.045f, 0.045f, 0.045f), new Color(1.0f, 0.78f, 0.22f), emission: true);
                    break;
                case EquipmentSlot.HiddenWeapon:
                    CreatePart(root.transform, PrimitiveType.Cube, "HiddenBlade", new Vector3(0f, -0.05f, -0.06f), new Vector3(0.03f, 0.22f, 0.03f), new Color(0.85f, 0.15f, 0.35f), metallic: 0.9f, emission: true);
                    break;
                case EquipmentSlot.Backpack:
                    float scaleMult = binding.BackpackTier == 3 ? 1.45f : binding.BackpackTier == 2 ? 1.22f : 1.0f;
                    Color packCol = binding.BackpackTier == 3 ? new Color(0.18f, 0.45f, 0.72f) : binding.BackpackTier == 2 ? new Color(0.24f, 0.50f, 0.34f) : new Color(0.42f, 0.32f, 0.22f);
                    CreatePart(root.transform, PrimitiveType.Cube, "PackBody", Vector3.zero, new Vector3(0.26f, 0.30f, 0.14f) * scaleMult, packCol, metallic: 0.35f);
                    CreatePart(root.transform, PrimitiveType.Sphere, "MedCore", new Vector3(0f, 0.05f * scaleMult, -0.08f * scaleMult), new Vector3(0.08f, 0.08f, 0.06f) * scaleMult,
                        binding.BackpackTier >= 2 ? new Color(0.2f, 0.95f, 0.65f) : new Color(0.95f, 0.35f, 0.35f), emission: true);
                    break;
            }

            return root;
        }

        private void BuildWeaponProp(Transform root, EquipmentVisualBinding binding)
        {
            switch (binding.WeaponKind)
            {
                case WeaponKind.Axe:
                    CreatePart(root, PrimitiveType.Cylinder, "AxeHandle", new Vector3(0f, 0.24f, 0f), new Vector3(0.04f, 0.34f, 0.04f), new Color(0.35f, 0.22f, 0.14f));
                    CreatePart(root, PrimitiveType.Cube, "AxeBlade", new Vector3(0.08f, 0.48f, 0f), new Vector3(0.22f, 0.18f, 0.04f), new Color(0.88f, 0.38f, 0.18f), metallic: 0.85f, emission: true);
                    break;
                case WeaponKind.Staff:
                    CreatePart(root, PrimitiveType.Cylinder, "StaffShaft", new Vector3(0f, 0.32f, 0f), new Vector3(0.04f, 0.56f, 0.04f), new Color(0.38f, 0.28f, 0.18f));
                    CreatePart(root, PrimitiveType.Sphere, "StaffOrb", new Vector3(0f, 0.90f, 0f), new Vector3(0.14f, 0.16f, 0.14f), new Color(0.18f, 0.90f, 1.0f), emission: true);
                    break;
                case WeaponKind.Bow:
                    var limb = CreatePart(root, PrimitiveType.Cylinder, "BowArc", new Vector3(0f, 0.10f, 0.12f), new Vector3(0.04f, 0.46f, 0.06f), new Color(0.20f, 0.72f, 0.85f), metallic: 0.6f);
                    limb.transform.localRotation = Quaternion.Euler(22f, 0f, 0f);
                    CreatePart(root, PrimitiveType.Cube, "EnergyArrow", new Vector3(0f, 0.10f, 0.16f), new Vector3(0.02f, 0.02f, 0.52f), new Color(0.98f, 0.85f, 0.25f), emission: true);
                    break;
                case WeaponKind.Rifle:
                    CreatePart(root, PrimitiveType.Cube, "RifleBody", new Vector3(0f, 0.06f, 0.22f), new Vector3(0.07f, 0.11f, 0.68f), new Color(0.18f, 0.22f, 0.28f), metallic: 0.85f);
                    CreatePart(root, PrimitiveType.Cylinder, "RifleBarrel", new Vector3(0f, 0.08f, 0.55f), new Vector3(0.03f, 0.22f, 0.03f), new Color(0.15f, 0.92f, 1f), emission: true).transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                    break;
                case WeaponKind.DualPistols:
                    CreatePart(root, PrimitiveType.Cube, "PistolGrip", Vector3.zero, new Vector3(0.045f, 0.12f, 0.06f), new Color(0.16f, 0.18f, 0.22f), metallic: 0.8f);
                    CreatePart(root, PrimitiveType.Cube, "PistolSlide", new Vector3(0f, 0.06f, 0.11f), new Vector3(0.05f, 0.06f, 0.26f), new Color(0.15f, 0.88f, 1.0f), emission: true);
                    break;
                case WeaponKind.Spellbook:
                    var book = CreatePart(root, PrimitiveType.Cube, "TomeCover", new Vector3(0f, 0.05f, 0.12f), new Vector3(0.20f, 0.06f, 0.26f), new Color(0.42f, 0.14f, 0.68f), metallic: 0.4f);
                    book.transform.localRotation = Quaternion.Euler(15f, 0f, -15f);
                    CreatePart(root, PrimitiveType.Sphere, "RuneSeal", new Vector3(0f, 0.09f, 0.12f), new Vector3(0.07f, 0.02f, 0.07f), new Color(0.95f, 0.55f, 1f), emission: true);
                    break;
                case WeaponKind.AntimatterOrb:
                    CreatePart(root, PrimitiveType.Sphere, "AntimatterCore", new Vector3(0f, 0.16f, 0.16f), new Vector3(0.18f, 0.18f, 0.18f), new Color(0.68f, 0.15f, 1.0f), emission: true);
                    break;
                case WeaponKind.Sword:
                default:
                    CreatePart(root, PrimitiveType.Cube, "SwordHilt", Vector3.zero, new Vector3(0.12f, 0.04f, 0.04f), new Color(0.85f, 0.68f, 0.22f), metallic: 0.9f);
                    CreatePart(root, PrimitiveType.Cube, "SwordBlade", new Vector3(0f, 0.30f, 0f), new Vector3(0.045f, 0.56f, 0.02f),
                        binding.ItemId == "eq_plasmablade" ? new Color(0.18f, 0.92f, 1.0f) : new Color(0.82f, 0.86f, 0.92f),
                        metallic: 0.85f, emission: binding.ItemId == "eq_plasmablade");
                    break;
            }
        }

        private GameObject CreatePart(Transform parent, PrimitiveType type, string name, Vector3 localPos, Vector3 localScale, Color color, float metallic = 0.2f, bool emission = false)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            var col = go.GetComponent<Collider>();
            if (col != null)
            {
                if (Application.isPlaying) Destroy(col);
                else DestroyImmediate(col);
            }
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;

            if (_cachedLitShader == null)
                _cachedLitShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

            if (_cachedLitShader != null)
            {
                var mat = new Material(_cachedLitShader);
                mat.color = color;
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
                if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
                if (emission)
                {
                    mat.EnableKeyword("_EMISSION");
                    if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", color * 1.15f);
                }
                go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            }
            return go;
        }
    }
}
