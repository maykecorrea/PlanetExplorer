using System;
using System.IO;
using System.Text;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    public enum HeroMotionState
    {
        IdleOrStop, Walk, Run, Sprint, Jump, Fall,
        BasicAttack1, BasicAttack2, BasicAttack3, HeavyAttack,
        MagicCast1, MagicCast2, Blessing, EquipWeapon, Block, Dodge, HitStagger, Death,
        AfkDanceMale, AfkDanceFemale, SwimIdle, SwimMove, Interact, Victory
    }

    public sealed class HeroAnimationController : MonoBehaviour
    {
        public static string HeroAnimDir = "";
        public bool UseUnscaledTime;
        public bool BypassStanceYawCorrection;
        public bool IsDead;
        public bool IsTimedActionActive;
        public float ActionOverrideRemaining;
        public bool IsInCombatStance;
        public HeroMotionState CurrentState = HeroMotionState.IdleOrStop;
        public string ActiveClipResourceName = "";
        public Animator UnityAnimator => GetComponentInChildren<Animator>(true);
        public CharacterIdlePersonalityDriver IdlePersonalityDriver => GetComponent<CharacterIdlePersonalityDriver>();

        public static AnimationClip LoadClipByResourceName(string name)
        {
            if (string.IsNullOrEmpty(name) || string.IsNullOrEmpty(HeroAnimDir)) return null;
            string nfc = name.Normalize(NormalizationForm.FormC);
            string exact = Path.Combine(HeroAnimDir, nfc + ".fbx");
            if (File.Exists(exact))
                return new AnimationClip { name = nfc, humanMotion = true, isLooping = true, length = 6.767f };
            // Also match Unicode FormD / case-insensitive filenames on disk
            if (Directory.Exists(HeroAnimDir))
            {
                foreach (var f in Directory.GetFiles(HeroAnimDir, "*.fbx"))
                {
                    string stem = Path.GetFileNameWithoutExtension(f).Normalize(NormalizationForm.FormC);
                    if (string.Equals(stem, nfc, StringComparison.OrdinalIgnoreCase))
                        return new AnimationClip { name = nfc, humanMotion = true, isLooping = true, length = 6.767f };
                }
            }
            return null;
        }

        public void LoadAllClipsFromResources() { }
        public bool PlaybackFrozen { get; private set; }
        public void SetPlaybackFrozen(bool frozen) => PlaybackFrozen = frozen;
        public void ApplyProfile(string profileId, bool combatStance = false) { IsInCombatStance = combatStance; }
        public void ApplyWeaponMotionStyle(WeaponMotionStyle style, bool refreshCurrentClip = false) { }
        public bool PlayPersonalityIdle(string profileId, float fade = 0.25f, bool fullLayer = true)
        {
            var p = CharacterIdlePersonalityCatalog.Get(profileId);
            if (p == null) return false;
            ActiveClipResourceName = p.ClipName;
            var d = GetComponent<CharacterIdlePersonalityDriver>() ?? AddComponent<CharacterIdlePersonalityDriver>();
            d.Configure(p, fullLayer);
            return true;
        }
        public void PlayMenuShowcaseIdle(string clipName, float initialPoseSeconds = 0f) { ActiveClipResourceName = clipName; }
        public int TriggerWeaponComboAttack() => 1;
        public bool PlayClipByResourceName(string clip, float fade = 0.2f, bool loop = true) { ActiveClipResourceName = clip; return true; }
        public void TriggerActionAnimation(HeroMotionState st, float dur) { CurrentState = st; IsTimedActionActive = true; ActionOverrideRemaining = dur; }
        public void EvaluateGraphStepForBatch(float dt) { IdlePersonalityDriver?.ApplyNow(dt); }
    }

    public sealed class WeaponSwingTrailController : MonoBehaviour
    {
        public static bool SharedReady => true;
        public static void PrewarmShared() { }
        public void AttachToWeapon(Transform weaponRoot, Color color) { }
        public void ConfigureForWeapon(Transform weaponRoot, string resourcePath) { }
        public void ConfigureForLimb(Transform limb, float length) { }
        public void BeginSwing(float duration, Color? tint = null, float intensity = 1f, float persistence = 1f) { }
        public void Clear() { }
    }

    public sealed class WeaponBladeAuraController : MonoBehaviour
    {
        public int DestinyResonanceCount { get; private set; }
        public static WeaponBladeAuraController AttachOrUpdate(GameObject weaponGo, int enchantLevel, Color accent) => null;
        public void ConfigureForWeapon(Transform weaponRoot, string resourcePath, int enhanceLevel = 0) { }
        public void SetEnhanceLevel(int level) { }
        public void SetEnchantLevel(int level) { }
        public void TriggerCombatAuraFlare(float duration, Color? tint = null) { }
        public void ApplyDestinyResonance(Color tint, int crystalCount) { DestinyResonanceCount = crystalCount; }
        public void Configure(int enchantLevel, Color accent) { }
    }

    public sealed class LavaBladeLook : MonoBehaviour
    {
        public static void Apply(GameObject go) { }
        public static void ApplyIfLavaBlade(GameObject go, string resourcePath) { }
        public static bool IsLavaBladePath(string resourcePath) => false;
    }

    public static class AAAVisualMaterialUpgrader
    {
        public static void UpgradeInstantiatedModel(GameObject root, string resourcePath = "") { }
        public static void UpgradeHierarchy(GameObject root, bool isCharacter = false) { }
        public static void UpgradeMaterials(GameObject root) { }
        public static void UpgradeAllMaterials(GameObject root, bool isCharacter = false) { }
    }

    public sealed class HeroRuntimeSpawnAndLocomotion : MonoBehaviour
    {
        public const float StandardHeroHeightMeters = 1.85f;
        public static void PrepareCharacterRenderersAndAnimator(GameObject go) { }
    }

    public sealed class VfxGroundAnchor : MonoBehaviour
    {
        public float AreaRadius;
    }

    public static class CheckpointMonolithMeshes
    {
        public const float RuneCircleDiameter = 2.4f;
    }

    public sealed class CheckpointMonolithVisual : MonoBehaviour
    {
        public const string PrefabResourcePath = "Prefabs/World/PD_CheckpointMonolith";
        public Renderer CrystalRenderer;
        public Renderer RuneRenderer;
        public Renderer RuneCircleRenderer;
        public Light GlowLight;
        public ParticleSystem Motes;
        public Transform CrystalPivot;
        public bool IsActivated { get; private set; }
        public float Level01 { get; private set; }
        public static CheckpointMonolithVisual FindOn(Transform t) => null;
        public static float CrystalEmission(float a, float b) => a > 0.5f ? 2f : 0.2f;
        public static float LightIntensity(float a, float b) => a > 0.5f ? 3f : 0.3f;
        public static float RuneIntensity(float a, float b) => a + b * 0.5f;
        public void SetActivated(bool on, bool instant) { IsActivated = on; Level01 = on ? 1f : 0f; }
        public void StepForCapture(float dt) { }
    }

    namespace UI
    {
        public static class MapTransitionLoadingController
        {
            public static bool OverlayVisible;
        }

        public static class SplitCharacterModalPanel
        {
            public static Texture2D ResolveItemIconTexture(string itemId) => new Texture2D { name = itemId };
        }
    }
}
