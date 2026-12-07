using System;
using PlanetDiscover.Core.Monsters;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Prende a arma do catálogo no osso da mão do monstro (Mixamo ou paladino l.hand/r.hand).
    /// Compensa a escala do osso, coloca a empunhadura na palma e expõe a ponta para hits/VFX.
    /// </summary>
    public sealed class MonsterWeaponRig : MonoBehaviour
    {
        public MonsterWeaponDef Weapon { get; private set; }
        public string SpeciesId { get; private set; }
        public int Level { get; private set; }
        public GameObject RightWeapon { get; private set; }
        public GameObject LeftWeapon { get; private set; }
        public Transform RightTip { get; private set; }
        public Transform LeftTip { get; private set; }

        public static WeaponMotionStyle MotionOf(MonsterWeaponMotionKind kind)
        {
            switch (kind)
            {
                case MonsterWeaponMotionKind.DualWield: return WeaponMotionStyle.DualFansOrChakram;
                case MonsterWeaponMotionKind.TwoHandHeavy: return WeaponMotionStyle.TwoHandHeavy;
                default: return WeaponMotionStyle.OneHandBlade;
            }
        }

        /// <summary>
        /// Anexa a arma se o nível for ≥ MinArmedLevel (Nv. 1+) e a espécie for humanoide compatível.
        /// Quando <paramref name="variantIndex"/> ≥ 0, rotaciona entre as 8 armas do catálogo.
        /// Senão remove qualquer arma.
        /// </summary>
        public static MonsterWeaponRig AttachIfArmed(GameObject go, string speciesId, int level, int variantIndex = -1)
        {
            if (go == null) return null;
            var existing = go.GetComponent<MonsterWeaponRig>();
            // Modelo que já traz a arma na mão (martelo do iron_general, vara do rift_reaper): sem segunda arma do catálogo.
            if (MonsterEmbeddedWeaponGrips.TryFindEmbedded(go.transform, out _, out _))
            {
                if (existing != null) existing.Clear();
                return null;
            }
            bool armed = variantIndex >= 0
                ? MonsterWeaponCatalog.TryGetLoadoutForInstance(speciesId, level, variantIndex, out var loadout)
                : MonsterWeaponCatalog.TryGetLoadout(speciesId, level, out loadout);
            if (!armed)
            {
                if (existing != null) existing.Clear();
                return null;
            }
            if (existing == null) existing = go.AddComponent<MonsterWeaponRig>();
            existing.Apply(loadout, speciesId, level);
            return existing;
        }

        public void Apply(MonsterWeaponLoadout loadout, string speciesId, int level)
        {
            Weapon = loadout.Weapon;
            SpeciesId = speciesId;
            Level = level;
            ClearInstances();
            if (Weapon == null) return;

            RightWeapon = InstantiateOnHand(Weapon.ResourcePath, isLeft: false);
            if (Weapon.Hold == MonsterWeaponHold.DualWield && !string.IsNullOrEmpty(Weapon.OffHandResourcePath))
                LeftWeapon = InstantiateOnHand(Weapon.OffHandResourcePath, isLeft: true);

            RightTip = EnsureTip(RightWeapon, "WeaponTip_R");
            LeftTip = LeftWeapon != null ? EnsureTip(LeftWeapon, "WeaponTip_L") : null;

            if (RightWeapon != null)
            {
                var trail = RightWeapon.GetComponent<WeaponSwingTrailController>() ?? RightWeapon.AddComponent<WeaponSwingTrailController>();
                trail.ConfigureForWeapon(RightWeapon.transform, Weapon.ResourcePath);
            }
            if (LeftWeapon != null)
            {
                var trail = LeftWeapon.GetComponent<WeaponSwingTrailController>() ?? LeftWeapon.AddComponent<WeaponSwingTrailController>();
                trail.ConfigureForWeapon(LeftWeapon.transform, Weapon.OffHandResourcePath);
            }

            var anim = GetComponent<HeroAnimationController>() ?? GetComponentInChildren<HeroAnimationController>();
            anim?.ApplyWeaponMotionStyle(MotionOf(Weapon.MotionKind), refreshCurrentClip: true);
        }

        public Vector3 GetStrikeOrigin(bool preferLeft = false)
        {
            var tip = preferLeft && LeftTip != null ? LeftTip : RightTip;
            if (tip != null) return tip.position;
            if (RightWeapon != null) return RightWeapon.transform.position;
            return transform.position + Vector3.up * 1.1f;
        }

        public void BeginSwingTrail(float duration, Color tint, bool both = false)
        {
            var trails = GetComponentsInChildren<WeaponSwingTrailController>(true);
            for (int i = 0; i < trails.Length; i++)
                trails[i].BeginSwing(duration, tint, 1f, 0.12f);
            if (both) { /* both already included */ }
        }

        public void Clear()
        {
            ClearInstances();
            Weapon = null;
        }

        private void ClearInstances()
        {
            if (RightWeapon != null) DestroySafe(RightWeapon);
            if (LeftWeapon != null) DestroySafe(LeftWeapon);
            RightWeapon = null;
            LeftWeapon = null;
            RightTip = null;
            LeftTip = null;
        }

        private GameObject InstantiateOnHand(string resourcePath, bool isLeft)
        {
            var prefab = Resources.Load<GameObject>(resourcePath);
            if (prefab == null) return null;
            Transform bone = FindHandBone(isLeft) ?? transform;
            var inst = Instantiate(prefab, bone, false);
            inst.name = isLeft ? "MonsterWeapon_L" : "MonsterWeapon_R";

            var cols = inst.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < cols.Length; i++) DestroySafe(cols[i]);

            Vector3 parentLossy = bone.lossyScale;
            float invX = Mathf.Abs(parentLossy.x) > 0.0001f ? 1f / parentLossy.x : 1f;
            float invY = Mathf.Abs(parentLossy.y) > 0.0001f ? 1f / parentLossy.y : 1f;
            float invZ = Mathf.Abs(parentLossy.z) > 0.0001f ? 1f / parentLossy.z : 1f;
            float rootScale = Mathf.Max(0.1f, transform.lossyScale.y);
            Vector3 targetScale = new Vector3(invX * rootScale, invY * rootScale, invZ * rootScale);

            // Armas já exportadas em tamanho de mob; 0,92 evita atravessar o tronco em frames largos (colosso/paladino).
            float fit = 0.92f;
            inst.transform.localScale = targetScale * fit;
            if (IsPaladinStyleHand(bone))
            {
                // r.hand / l.hand: +Y do osso segue os dedos. O Euler Mixamo de 52°
                // empurra a lâmina para a coxa no rest pose (braço pendurado).
                inst.transform.localPosition = new Vector3(
                    0f,
                    0.045f * invY * rootScale,
                    0f);
                inst.transform.localRotation = Quaternion.identity;
            }
            else
            {
                inst.transform.localPosition = new Vector3(
                    (isLeft ? 0.010f : -0.010f) * invX * rootScale,
                    0.068f * invY * rootScale,
                    0.020f * invZ * rootScale);
                // Mesma empunhadura Mixamo dos heróis: +Y (Unity) sai pelo polegar, sem rotação extra de 90°.
                inst.transform.localRotation = Quaternion.Euler(0f, 0f, isLeft ? -52f : 52f);
                // Puxa a empunhadura para a palma: o pivô do FBX fica ~12% acima do pomo,
                // então a massa visível (envoltório/lâmina) sobrava além dos dedos.
                float pull = 0.055f * rootScale;
                inst.transform.localPosition += inst.transform.localRotation * new Vector3(0f, -pull, 0f);
            }
            CharacterWeaponAttachmentController.PreserveOrUpgradeWeaponMaterials(inst, resourcePath);
            return inst;
        }

        private Transform EnsureTip(GameObject weapon, string name)
        {
            if (weapon == null) return null;
            var existing = weapon.transform.Find(name);
            if (existing != null) return existing;
            var tip = new GameObject(name).transform;
            tip.SetParent(weapon.transform, false);
            // Ponta = extremo +Y local (após import Unity, lâmina no +Y).
            var rends = weapon.GetComponentsInChildren<Renderer>(true);
            float maxY = 0.2f;
            for (int i = 0; i < rends.Length; i++)
            {
                var b = rends[i].localBounds;
                maxY = Mathf.Max(maxY, b.max.y);
            }
            if (maxY < 0.05f)
            {
                var b = weapon.transform.localPosition;
                maxY = Mathf.Max(0.2f, Weapon != null ? Weapon.WorldLengthMeters * 0.9f : 0.6f);
            }
            tip.localPosition = new Vector3(0f, maxY, 0f);
            tip.localRotation = Quaternion.identity;
            return tip;
        }

        private static bool IsPaladinStyleHand(Transform bone)
        {
            if (bone == null) return false;
            string n = bone.name;
            return n.Equals("r.hand", StringComparison.OrdinalIgnoreCase)
                || n.Equals("l.hand", StringComparison.OrdinalIgnoreCase)
                || n.Equals("R.Hand", StringComparison.OrdinalIgnoreCase)
                || n.Equals("L.Hand", StringComparison.OrdinalIgnoreCase);
        }

        public Transform FindHandBone(bool isLeftHand)
        {
            string[] candidates = isLeftHand
                ? new[] { "mixamorig:LeftHand", "LeftHand", "Hand_L", "Bip01 L Hand", "l.hand", "L.Hand", "hand.L", "Hand.L" }
                : new[] { "mixamorig:RightHand", "RightHand", "Hand_R", "Bip01 R Hand", "r.hand", "R.Hand", "hand.R", "Hand.R" };

            for (int i = 0; i < candidates.Length; i++)
            {
                var t = FindRecursive(transform, candidates[i]);
                if (t != null) return t;
            }

            // rigs "Bone.0xx" (iron_general, rift_reaper): mãos pela tabela de pegas das armas embutidas
            var mapped = MonsterEmbeddedWeaponGrips.FindHand(transform, isLeftHand);
            if (mapped != null) return mapped;

            var anim = GetComponentInChildren<Animator>();
            if (anim != null && anim.isHuman)
            {
                var h = anim.GetBoneTransform(isLeftHand ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
                if (h != null) return h;
            }
            return null;
        }

        private void LateUpdate()
        {
            if (RightWeapon != null || LeftWeapon != null)
                ApplyGripFingerCurl();
        }

        /// <summary>
        /// Fecha os dedos da mão que segura a arma (após o clipe, para a palma abraçar o cabo).
        /// Seguro chamar no LateUpdate e nas capturas em EditMode depois de amostrar o clipe.
        /// </summary>
        public void ApplyGripFingerCurl()
        {
            if (RightWeapon != null) CurlHand(FindHandBone(false), isLeft: false);
            if (LeftWeapon != null) CurlHand(FindHandBone(true), isLeft: true);
        }

        private static void CurlHand(Transform hand, bool isLeft)
        {
            if (hand == null) return;
            for (int i = 0; i < hand.childCount; i++)
                CurlFingerChain(hand.GetChild(i), 0, isLeft);
        }

        private static void CurlFingerChain(Transform bone, int depth, bool isLeft)
        {
            if (bone == null || depth > 4) return;
            if (!IsFingerBone(bone.name, out bool thumb))
            {
                for (int i = 0; i < bone.childCount; i++)
                    CurlFingerChain(bone.GetChild(i), depth, isLeft);
                return;
            }

            // Só aplica se o dedo ainda estiver relativamente esticado (o clipe de golpe
            // pode já fechar a mão — não encavalar rotação).
            float already = FingerCurlDegrees(bone);
            float target = thumb ? (depth == 0 ? 28f : 18f) : (depth == 0 ? 42f : depth == 1 ? 36f : 24f);
            float add = Mathf.Max(0f, target - already);
            if (add > 2f)
            {
                // Mixamo: +Y ao longo do dedo, +Z para a palma — curl em X fecha o punho.
                // Paladino (point/mid/thumb): o mesmo sinal costuma fechar em direção à palma.
                float sign = isLeft ? -1f : 1f;
                if (thumb) sign = -sign;
                bone.localRotation = bone.localRotation * Quaternion.Euler(add * sign, 0f, 0f);
            }

            for (int i = 0; i < bone.childCount; i++)
                CurlFingerChain(bone.GetChild(i), depth + 1, isLeft);
        }

        private static bool IsFingerBone(string name, out bool thumb)
        {
            thumb = false;
            if (string.IsNullOrEmpty(name)) return false;
            string n = name.ToLowerInvariant();
            if (n.Contains("forearm") || n.Contains("hand") && !n.Contains("thumb") && !n.Contains("index")
                && !n.Contains("middle") && !n.Contains("ring") && !n.Contains("pinky")
                && !n.Contains("point") && !n.Contains("mid") && !n.Contains("thumb"))
                return false;
            if (n.Contains("thumb") || n.Contains("polegar")) { thumb = true; return true; }
            if (n.Contains("index") || n.Contains("middle") || n.Contains("ring") || n.Contains("pinky"))
                return true;
            // paladino: l.point1, l.mid1, r.point2...
            if (n.Contains("point") || n.Contains(".mid") || n.EndsWith("mid1") || n.EndsWith("mid2") || n.EndsWith("mid3")
                || n.Contains("mid1") || n.Contains("mid2") || n.Contains("mid3"))
                return true;
            return false;
        }

        private static float FingerCurlDegrees(Transform bone)
        {
            if (bone == null || bone.childCount == 0) return 0f;
            // Ângulo entre o osso e o primeiro filho (0 = esticado).
            Vector3 a = bone.InverseTransformDirection(bone.position - (bone.parent != null ? bone.parent.position : bone.position));
            Vector3 b = bone.InverseTransformDirection(bone.GetChild(0).position - bone.position);
            if (a.sqrMagnitude < 1e-6f || b.sqrMagnitude < 1e-6f) return 0f;
            return Vector3.Angle(a.normalized, b.normalized);
        }

        private static Transform FindRecursive(Transform root, string name)
        {
            if (root == null) return null;
            if (string.Equals(root.name, name, StringComparison.OrdinalIgnoreCase)) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                var f = FindRecursive(root.GetChild(i), name);
                if (f != null) return f;
            }
            return null;
        }

        private static void DestroySafe(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }
    }
}
