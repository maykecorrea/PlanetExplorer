using System.Collections.Generic;
using PlanetDiscover.Core.Monsters;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Telegraph e VFX cósmico das skills de arma de monstro.
    /// Chão e anéis passam por VfxGroundAlign / VfxGroundAnchor; arcos usam SwingFrame/ArcMeshRotation
    /// com a malha 3D meia-lua (vfx_slash_arc) + shader ErosionSlash do pool, sem quads opacos nem vazamento de Material.
    /// Hits saem da ponta da arma (MonsterWeaponRig.GetStrikeOrigin).
    /// </summary>
    public static class MonsterWeaponSkillVfx
    {
        public static void PlayTelegraph(MonsterWeaponRig rig, MonsterWeaponSkillDef skill, Vector3 target, Transform ignoreBody)
        {
            if (rig == null || skill == null || !SkillWorldVfx.CanSpawn) return;
            Vector3 feet = rig.transform.position;
            Vector3 forward = VfxGroundAlign.FlatForward(target - feet, rig.transform.forward);
            Color primary = MonsterWeaponCombat.ParseHex(skill.VfxTintHex, new Color(0.5f, 0.9f, 1f));
            Color secondary = Color.Lerp(primary, Color.white, 0.35f);
            float radius = Mathf.Max(0.6f, skill.TelegraphRadius);
            float seconds = Mathf.Max(0.2f, skill.TelegraphSeconds);

            VfxGroundAlign.TrySampleGround(feet, out var ground, out var normal, ignoreBody, null);

            switch (skill.TelegraphKind)
            {
                case "line":
                {
                    Vector3 a = ground + normal * (VfxGroundAlign.DefaultLift + 0.02f);
                    Vector3 b = a + forward * skill.RangeMeters;
                    VfxGroundAlign.TrySampleGround(b, out var bg, out _, ignoreBody, null);
                    b = bg + Vector3.up * (VfxGroundAlign.DefaultLift + 0.02f);
                    SkillWorldVfx.ChainArc(a, b, primary, seconds);
                    SkillWorldVfx.GroundTelegraph(a, 0.45f, primary, secondary, seconds);
                    break;
                }
                case "cone":
                {
                    PlaceGroundMark(ground, normal, radius, forward, primary, secondary, seconds, ignoreBody);
                    // duas linhas laterais do cone, ainda no chão
                    float half = 28f;
                    Vector3 left = Quaternion.Euler(0f, -half, 0f) * forward;
                    Vector3 right = Quaternion.Euler(0f, half, 0f) * forward;
                    Vector3 origin = ground + normal * (VfxGroundAlign.DefaultLift + 0.03f);
                    SkillWorldVfx.ChainArc(origin, origin + left * radius, primary, seconds);
                    SkillWorldVfx.ChainArc(origin, origin + right * radius, primary, seconds);
                    break;
                }
                case "cross":
                {
                    PlaceGroundMark(ground, normal, radius * 0.7f, forward, primary, secondary, seconds, ignoreBody);
                    Vector3 chest = VfxGroundAlign.ChestAnchor(ground) + forward * 0.14f;
                    float arcRadius = Mathf.Clamp(radius * 0.56f, 0.95f, 1.85f);
                    float arcDur = Mathf.Clamp(seconds * 0.75f, 0.24f, 0.42f);
                    SpawnSlashArc(chest, VfxGroundAlign.SwingFrame(forward, 28f), primary, sweepLeftToRight: true, arcRadius, arcDur, emissionPower: 1.85f);
                    SpawnSlashArc(chest, VfxGroundAlign.SwingFrame(forward, -28f), secondary, sweepLeftToRight: false, arcRadius * 0.94f, arcDur, emissionPower: 1.85f);
                    break;
                }
                default: // circle / ring
                    PlaceGroundMark(ground, normal, radius, forward, primary, secondary, seconds, ignoreBody);
                    if (skill.TelegraphKind == "ring")
                        SkillWorldVfx.GroundShockwave(ground + normal * VfxGroundAlign.DefaultLift, radius, primary, secondary, seconds);
                    break;
            }
        }

        public static void PlayImpact(MonsterWeaponRig rig, MonsterArmedAction action, Vector3 target, Transform ignoreBody)
        {
            if (rig == null || !SkillWorldVfx.CanSpawn) return;
            bool left = action.UseLeftHand;
            Vector3 origin = rig.GetStrikeOrigin(left);
            Vector3 dir = VfxGroundAlign.FlatForward(target - rig.transform.position, rig.transform.forward);
            Color tint = action.VfxTint;
            Color sec = Color.Lerp(tint, Color.white, 0.3f);

            VfxGroundAlign.TrySampleGround(rig.transform.position, out var ground, out var normal, ignoreBody, null);
            Vector3 chest = VfxGroundAlign.ChestAnchor(ground) + dir * 0.16f;

            if (action.Kind == MonsterArmedActionKind.Skill && action.Skill != null)
            {
                var sk = action.Skill;
                SkillWorldVfx.Impact(origin, ground.y, tint, sec, 1.15f, sk.TelegraphRadius * 0.55f, 1.2f);
                switch (sk.TelegraphKind)
                {
                    case "line":
                        SkillWorldVfx.ChainArc(origin, origin + dir * sk.RangeMeters, tint, 0.22f);
                        break;
                    case "ring":
                    case "circle":
                        SkillWorldVfx.GroundShockwave(ground + normal * VfxGroundAlign.DefaultLift, sk.TelegraphRadius, tint, sec, 0.55f);
                        break;
                    case "cross":
                    case "cone":
                    {
                        float slashRadius = Mathf.Clamp(sk.TelegraphRadius * 0.62f, 1.05f, 2.25f);
                        SpawnSlashArc(chest, VfxGroundAlign.SwingFrame(dir, 22f), tint, sweepLeftToRight: true, slashRadius, 0.24f, emissionPower: 2.5f);
                        if (action.DualStrike)
                            SpawnSlashArc(chest, VfxGroundAlign.SwingFrame(dir, -26f), sec, sweepLeftToRight: false, slashRadius * 0.94f, 0.24f, emissionPower: 2.5f);
                        break;
                    }
                }
                rig.BeginSwingTrail(0.28f, tint, action.DualStrike);
                return;
            }

            // Golpe de combo: meia-lua 3D ErosionSlash no plano do swing, sem 90° extra.
            float comboRadius = Mathf.Clamp((rig.Weapon != null ? rig.Weapon.AttackRangeMeters : 2.2f) * 0.56f, 0.95f, 1.85f);
            float roll = action.ComboStep == 1 ? 18f : (action.ComboStep == 2 ? -18f : 6f);
            bool leftToRight = (action.ComboStep & 1) == 0;
            SpawnSlashArc(chest, VfxGroundAlign.SwingFrame(dir, roll), tint, leftToRight, comboRadius, 0.22f, emissionPower: 2.35f);
            if (action.DualStrike)
                SpawnSlashArc(chest, VfxGroundAlign.SwingFrame(dir, -22f), sec, !leftToRight, comboRadius * 0.92f, 0.22f, emissionPower: 2.35f);
            SkillWorldVfx.CastFlash(origin, tint, 0.45f);
            rig.BeginSwingTrail(0.22f, tint, action.DualStrike);
        }

        private static void PlaceGroundMark(Vector3 ground, Vector3 normal, float radius, Vector3 forward,
            Color primary, Color secondary, float seconds, Transform ignoreBody)
        {
            Vector3 pos = ground + normal * VfxGroundAlign.DefaultLift;
            SkillWorldVfx.GroundTelegraph(pos, radius, primary, secondary, seconds);
        }

        private static void SpawnSlashArc(
            Vector3 center,
            Quaternion arcFrame,
            Color tint,
            bool sweepLeftToRight,
            float radius,
            float duration,
            float emissionPower)
        {
            MonsterWeaponSlashArcRunner.Play(center, arcFrame, tint, sweepLeftToRight, radius, duration, emissionPower);
        }
    }

    /// <summary>
    /// Runner pooled para os arcos de golpe de monstros armados usando <see cref="VfxObjectPoolAndLibrary"/>
    /// (<see cref="VfxMeshKind.SlashArc"/> + <see cref="VfxShaderKind.ErosionSlash"/> + <see cref="MaterialPropertyBlock"/>).
    /// Elimina quads opacos sem textura e vazamento de materiais por golpe.
    /// </summary>
    internal sealed class MonsterWeaponSlashArcRunner : MonoBehaviour
    {
        private struct ActiveSlash
        {
            public VfxObjectPoolAndLibrary.PooledVfxNode Node;
            public Quaternion BaseRot;
            public float SpinDegPerSec;
            public Vector3 StartScale;
            public Vector3 MidScale;
            public Vector3 EndScale;
            public Color PrimaryColor;
            public Color CoreColor;
            public float EmissionPower;
            public Texture2D MainTex;
            public Texture2D NoiseTex;
            public float Elapsed;
            public float Duration;
        }

        private static MonsterWeaponSlashArcRunner _instance;
        private readonly List<ActiveSlash> _active = new List<ActiveSlash>(16);

        private static readonly int PropMainTex = Shader.PropertyToID("_MainTex");
        private static readonly int PropNoiseTex = Shader.PropertyToID("_NoiseTex");
        private static readonly int PropColor = Shader.PropertyToID("_Color");
        private static readonly int PropCoreColor = Shader.PropertyToID("_CoreColor");
        private static readonly int PropEmissionPower = Shader.PropertyToID("_EmissionPower");
        private static readonly int PropDissolve = Shader.PropertyToID("_Dissolve");
        private static readonly int PropAlpha = Shader.PropertyToID("_Alpha");

        public static void Play(
            Vector3 center,
            Quaternion arcFrame,
            Color tint,
            bool sweepLeftToRight,
            float radius,
            float duration,
            float emissionPower)
        {
            var node = VfxObjectPoolAndLibrary.AcquireMeshNode(VfxMeshKind.SlashArc, VfxShaderKind.ErosionSlash);
            if (node == null || node.Go == null || node.Mf == null || node.Mf.sharedMesh == null || node.Mr == null || node.Mr.sharedMaterial == null)
            {
                if (node != null) VfxObjectPoolAndLibrary.ReleaseMeshNode(node);
                return;
            }

            float dur = Mathf.Max(0.14f, duration);
            float theta0 = sweepLeftToRight ? 42f : 138f;
            float theta1 = sweepLeftToRight ? 138f : 42f;
            Quaternion baseRot = VfxGroundAlign.ArcMeshRotation(arcFrame, theta0);
            float spinDegPerSec = VfxGroundAlign.ArcMeshSpinDegPerSec(theta0, theta1, dur);
            float k = Mathf.Clamp(radius / MagicArtEffectRunner.SlashArcMeshRadius, 0.55f, 1.85f);

            var slash = new ActiveSlash
            {
                Node = node,
                BaseRot = baseRot,
                SpinDegPerSec = spinDegPerSec,
                StartScale = Vector3.one * (k * 0.84f),
                MidScale = Vector3.one * k,
                EndScale = Vector3.one * (k * 1.08f),
                PrimaryColor = new Color(tint.r, tint.g, tint.b, 0.92f),
                CoreColor = new Color(2.6f, 2.6f, 2.9f, 1f),
                EmissionPower = EnchantedLookRules.MagicEmissionPower(tint, Mathf.Clamp(emissionPower, 1.2f, 3.2f)),
                MainTex = VfxObjectPoolAndLibrary.GetTexture(VfxTextureKind.SlashBrush),
                NoiseTex = VfxObjectPoolAndLibrary.GetTexture(VfxTextureKind.SmokeDissolve),
                Elapsed = 0f,
                Duration = dur
            };

            node.Tr.position = center;
            ApplyVisual(ref slash, 0f);

            if (!Application.isPlaying)
            {
                VfxObjectPoolAndLibrary.ReleaseMeshNode(node);
                return;
            }

            EnsureInstance()._active.Add(slash);
        }

        private static MonsterWeaponSlashArcRunner EnsureInstance()
        {
            if (_instance != null) return _instance;
            var go = new GameObject("_PlanetDiscover_MonsterWeaponSlashVfx");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<MonsterWeaponSlashArcRunner>();
            return _instance;
        }

        private void Update()
        {
            float dt = Mathf.Clamp(Time.deltaTime, 0f, 0.05f);
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                var s = _active[i];
                if (s.Node == null || s.Node.Go == null)
                {
                    _active.RemoveAt(i);
                    continue;
                }

                s.Elapsed += dt;
                if (s.Elapsed >= s.Duration)
                {
                    VfxObjectPoolAndLibrary.ReleaseMeshNode(s.Node);
                    _active.RemoveAt(i);
                    continue;
                }

                ApplyVisual(ref s, s.Elapsed);
                _active[i] = s;
            }
        }

        private static void ApplyVisual(ref ActiveSlash s, float elapsed)
        {
            float u = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, s.Duration));
            s.Node.Tr.rotation = s.BaseRot * Quaternion.Euler(0f, s.SpinDegPerSec * elapsed, 0f);
            s.Node.Tr.localScale = u < 0.45f
                ? Vector3.Lerp(s.StartScale, s.MidScale, u / 0.45f)
                : Vector3.Lerp(s.MidScale, s.EndScale, (u - 0.45f) / 0.55f);

            float alpha = u < 0.12f
                ? Mathf.Clamp01(u / 0.12f)
                : (u > 0.52f ? Mathf.Clamp01(1f - (u - 0.52f) / 0.48f) : 1f);
            float dissolve = Mathf.SmoothStep(0f, 0.96f, Mathf.Max(0f, (u - 0.28f) / 0.72f));

            var mpb = s.Node.Mpb;
            mpb.Clear();
            if (s.MainTex != null) mpb.SetTexture(PropMainTex, s.MainTex);
            if (s.NoiseTex != null) mpb.SetTexture(PropNoiseTex, s.NoiseTex);
            mpb.SetColor(PropColor, s.PrimaryColor);
            mpb.SetColor(PropCoreColor, s.CoreColor);
            mpb.SetFloat(PropEmissionPower, s.EmissionPower);
            mpb.SetFloat(PropDissolve, dissolve);
            mpb.SetFloat(PropAlpha, alpha);
            s.Node.Mr.SetPropertyBlock(mpb);
        }

        private void OnDestroy()
        {
            for (int i = 0; i < _active.Count; i++)
            {
                if (_active[i].Node != null)
                    VfxObjectPoolAndLibrary.ReleaseMeshNode(_active[i].Node);
            }
            _active.Clear();
            if (_instance == this) _instance = null;
        }
    }
}
