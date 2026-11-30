using PlanetDiscover.Core.Monsters;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Telegraph e VFX cósmico das skills de arma de monstro.
    /// Chão e anéis passam por VfxGroundAlign / VfxGroundAnchor; arcos usam SwingFrame/ArcMeshRotation,
    /// sem rotação própria de 90°. Hits saem da ponta da arma (MonsterWeaponRig.GetStrikeOrigin).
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
                    Vector3 chest = VfxGroundAlign.ChestAnchor(ground);
                    var frame = VfxGroundAlign.SwingFrame(forward, 0f);
                    SpawnSlashArc(chest, frame, primary, 0f);
                    SpawnSlashArc(chest, VfxGroundAlign.SwingFrame(forward, 75f), secondary, 0f);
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
            Vector3 dir = VfxGroundAlign.FlatForward(target - origin, rig.transform.forward);
            Color tint = action.VfxTint;
            Color sec = Color.Lerp(tint, Color.white, 0.3f);

            if (action.Kind == MonsterArmedActionKind.Skill && action.Skill != null)
            {
                var sk = action.Skill;
                VfxGroundAlign.TrySampleGround(rig.transform.position, out var ground, out var normal, ignoreBody, null);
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
                        var frame = VfxGroundAlign.SwingFrame(dir, 0f);
                        SpawnSlashArc(origin, frame, tint, 35f);
                        if (action.DualStrike)
                            SpawnSlashArc(rig.GetStrikeOrigin(true), VfxGroundAlign.SwingFrame(dir, -35f), sec, -35f);
                        break;
                    }
                }
                rig.BeginSwingTrail(0.28f, tint, action.DualStrike);
                return;
            }

            // Golpe de combo: arco na arma, sem 90° extra.
            var swing = VfxGroundAlign.SwingFrame(dir, action.ComboStep == 1 ? 18f : (action.ComboStep == 2 ? -12f : 0f));
            SpawnSlashArc(origin, swing, tint, action.ComboStep == 2 ? 50f : 28f);
            if (action.DualStrike)
                SpawnSlashArc(rig.GetStrikeOrigin(true), VfxGroundAlign.SwingFrame(dir, -20f), sec, -28f);
            SkillWorldVfx.CastFlash(origin, tint, 0.45f);
            rig.BeginSwingTrail(0.22f, tint, action.DualStrike);
        }

        private static void PlaceGroundMark(Vector3 ground, Vector3 normal, float radius, Vector3 forward,
            Color primary, Color secondary, float seconds, Transform ignoreBody)
        {
            Vector3 pos = ground + normal * VfxGroundAlign.DefaultLift;
            SkillWorldVfx.GroundTelegraph(pos, radius, primary, secondary, seconds);
        }

        private static void SpawnSlashArc(Vector3 origin, Quaternion arcFrame, Color tint, float thetaDeg)
        {
            // Quad fino no plano do swing; rotação só via ArcMeshRotation (proibido somar 90°).
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = "MonsterWeaponSlashArc";
            var col = go.GetComponent<Collider>();
            if (col != null)
            {
                if (Application.isPlaying) Object.Destroy(col);
                else Object.DestroyImmediate(col);
            }
            go.transform.position = origin;
            go.transform.rotation = VfxGroundAlign.ArcMeshRotation(arcFrame, thetaDeg);
            go.transform.localScale = new Vector3(1.8f, 0.35f, 1f);
            var rend = go.GetComponent<Renderer>();
            if (rend != null)
            {
                var sh = SkillWorldVfx.AdditiveParticleShader();
                if (sh != null)
                {
                    var mat = new Material(sh);
                    mat.color = SkillWorldVfx.Hdr(new Color(tint.r, tint.g, tint.b, 0.85f), 1.8f);
                    rend.sharedMaterial = mat;
                    rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
            }
            if (Application.isPlaying) Object.Destroy(go, 0.28f);
            else Object.DestroyImmediate(go);
        }
    }
}
