using System.Collections.Generic;
using PlanetDiscover.Core.VaelMora;
using UnityEngine;

namespace PlanetDiscover.Presentation.VaelMora
{
    /// <summary>
    /// Mobs comuns da fase 3 com os modelos do Mayke (rig por script <see cref="VaelMoraMobRig"/>):
    /// visual pelo slot (arte final → procedural), ronda por waypoints, comportamentos do Slime Bruto / Atirador / Rápido
    /// e do Guardião de Cristal, morte animada antes de sumir. Dano/vida pela curva real (VaelMoraCombatRules).
    /// </summary>
    public sealed partial class VaelMoraSceneRuntimeController
    {
        public const float MobRigCullDistance = 90f;
        public const float BrutoSlamTelegraph = 0.8f, BrutoSlamRadius = 4f, BrutoSlamCooldown = 2.4f;
        public const float AtiradorTelegraph = 0.7f, AtiradorMinRange = 6.5f, AtiradorMaxRange = 13f, AtiradorCooldown = 2.6f, AtiradorShotSpeed = 15f;
        public const float RapidoTelegraph = 0.35f, RapidoDashSpeed = 12f, RapidoDashTime = 0.4f, RapidoDashCooldown = 2.2f;
        public const float GuardiaoTelegraph = 0.55f, GuardiaoReach = 3.4f;

        private sealed class MobShot { public Transform T; public Vector3 Vel; public float Life; public VaelMoraMobDef Def; }
        private readonly List<MobShot> _mobShots = new List<MobShot>();

        public static bool IsPhase3SurfaceMob(VaelMoraMobKind k) =>
            k == VaelMoraMobKind.SlimeBruto || k == VaelMoraMobKind.SlimeAtirador || k == VaelMoraMobKind.SlimeRapido || k == VaelMoraMobKind.GuardiaoCristalBosque;

        /// <summary>Visual do mob: prefab do slot (arte do Mayke com rig) ou procedural. Ajusta a altura e devolve o rig, se houver.</summary>
        public static GameObject CreateMobVisual(VaelMoraMobKind k, Transform parent, out VaelMoraMobRig rig)
        {
            rig = null;
            var def = VaelMoraMobCatalog.Get(k);
            var go = def != null ? VaelMoraVisuals.InstantiateSlot(def.AssetSlotId, parent, out _) : null;
            if (go == null) return ProceduralMob(k, parent);
            go.transform.localPosition = Vector3.zero; go.transform.localRotation = Quaternion.identity;
            rig = go.GetComponent<VaelMoraMobRig>();
            if (rig != null)
            {
                // prefab já vem em metros com o pé na origem; os limites do skin são folgados de propósito, então escala pela altura declarada
                go.transform.localScale = Vector3.one * (MobHeight(k) / Mathf.Max(0.1f, rig.Height));
                rig.Bind();
            }
            else
            {
                VaelMoraVisuals.FitHeight(go, MobHeight(k));
                go.transform.localPosition = new Vector3(0f, go.transform.localPosition.y, 0f);
            }
            return go;
        }

        // ---------------------------------------------------------------- ronda / volta pra casa
        private void TickMobIdle(SurfaceMob m, Vector3 mp, float dt)
        {
            Vector3 target; float speed;
            if (m.Patrol != null && m.Patrol.Length > 1)
            {
                if (m.PatrolWait > 0f) { m.PatrolWait -= dt; m.Rig?.SetMove(0f); return; }
                target = m.Patrol[m.PatrolIdx % m.Patrol.Length];
                if (Vector3.Distance(Flat(target), Flat(mp)) < 1.2f) { m.PatrolIdx++; m.PatrolWait = 1.2f + (m.PatrolIdx % 3) * 0.6f; m.Rig?.SetMove(0f); return; }
                speed = m.Def.MoveSpeed * (m.Kind == VaelMoraMobKind.SlimeRapido ? 0.35f : 0.5f);
            }
            else
            {
                target = m.Home;
                if (Vector3.Distance(Flat(target), Flat(mp)) < 1.5f) { m.Rig?.SetMove(0f); return; }
                speed = m.Def.MoveSpeed * 0.6f;
            }
            var to = Flat(target - mp);
            if (to.sqrMagnitude > 0.01f) m.T.rotation = Quaternion.Slerp(m.T.rotation, Quaternion.LookRotation(to.normalized), 1f - Mathf.Exp(-4f * dt));
            float moved = StepMob(m, mp, to.normalized * speed * dt) ? speed : 0f;
            m.Rig?.SetMove(moved);
        }

        /// <summary>Anda no chão (degrau até 1 m); devolve false se bloqueado.</summary>
        private bool StepMob(SurfaceMob m, Vector3 mp, Vector3 step)
        {
            var np = mp + step;
            var flat = new VmVec2(np.x, np.z);
            if (VaelMoraLayout.IsAcidWater(flat) || VaelMoraLayout.IsChasm(flat) || VaelMoraMobPlacement.IsForbidden(flat)) return false;
            if (IsPhase3SurfaceMob(m.Kind) && VaelMoraMobPlacement.TreeClearance(flat) < VaelMoraMobPlacement.BodyRadius(m.Kind) && VaelMoraMobPlacement.TreeClearance(flat) < VaelMoraMobPlacement.TreeClearance(new VmVec2(mp.x, mp.z))) return false;
            float gy = ProbeGround(np, out bool f);
            if (!f || gy - mp.y > 1f || mp.y - gy > 3f) return false;
            np.y = gy; m.T.position = np;
            return true;
        }

        // ---------------------------------------------------------------- comportamento em combate (fase 3)
        private void TickPhase3Mob(SurfaceMob m, float d, Vector3 to, Vector3 mp, Vector3 feet, float dt)
        {
            m.AtkCd -= dt;
            var dir = to.sqrMagnitude > 0.01f ? to.normalized : m.T.forward;
            switch (m.Kind)
            {
                case VaelMoraMobKind.SlimeRapido:
                    if (m.DashT > 0f)
                    {
                        m.DashT -= dt;
                        StepMob(m, mp, m.DashDir * RapidoDashSpeed * dt);
                        m.Rig?.SetMove(RapidoDashSpeed);
                        if (!m.DashHit && Vector3.Distance(m.T.position, feet) < 1.7f) { m.DashHit = true; DamageHero(MobHitOnHero(m.Def, 1.5f), m.T.position); }
                        return;
                    }
                    if (m.Telegraph)
                    {
                        m.Timer -= dt; m.Rig?.SetMove(0f);
                        if (m.Timer <= 0f) { m.Telegraph = false; m.DashT = RapidoDashTime; m.DashDir = dir; m.DashHit = false; m.AtkCd = RapidoDashCooldown; }
                        return;
                    }
                    if (m.AtkCd <= 0f && d > 2.5f && d < 8f) { BeginTelegraph(m, RapidoTelegraph); return; }
                    if (m.AtkCd <= 0f && d <= 2.5f) { BeginTelegraph(m, RapidoTelegraph * 0.8f); return; }
                    // circula o herói enquanto espera o bote
                    var side = Vector3.Cross(Vector3.up, dir) * (Mathf.Sin(Time.time * 0.7f + m.Home.x) > 0f ? 1f : -1f);
                    var want = d > 6f ? dir : (d < 4f ? -dir * 0.6f + side : side);
                    m.Rig?.SetMove(StepMob(m, mp, want.normalized * m.Def.MoveSpeed * 0.8f * dt) ? m.Def.MoveSpeed * 0.8f : 0f);
                    return;

                case VaelMoraMobKind.SlimeAtirador:
                    if (m.Telegraph)
                    {
                        m.Timer -= dt; m.Rig?.SetMove(0f);
                        if (m.Timer <= 0f) { m.Telegraph = false; m.AtkCd = AtiradorCooldown; FireMobShot(m, feet); }
                        return;
                    }
                    if (d < AtiradorMinRange) { m.Rig?.SetMove(StepMob(m, mp, -dir * m.Def.MoveSpeed * dt) ? m.Def.MoveSpeed : 0f); }
                    else if (d > AtiradorMaxRange) { m.Rig?.SetMove(StepMob(m, mp, dir * m.Def.MoveSpeed * dt) ? m.Def.MoveSpeed : 0f); }
                    else m.Rig?.SetMove(0f);
                    if (m.AtkCd <= 0f && d <= AtiradorMaxRange + 2f) BeginTelegraph(m, AtiradorTelegraph);
                    return;

                case VaelMoraMobKind.SlimeBruto:
                    if (m.Telegraph)
                    {
                        m.Timer -= dt; m.Rig?.SetMove(0f);
                        if (m.Timer <= 0f)
                        {
                            m.Telegraph = false; m.AtkCd = BrutoSlamCooldown;
                            var c = m.T.position + m.T.forward * 1.2f;
                            SlamFx(c, BrutoSlamRadius);
                            if (Vector3.Distance(Flat(c), Flat(feet)) < BrutoSlamRadius) DamageHero(MobHitOnHero(m.Def, 1.6f), c);
                        }
                        return;
                    }
                    if (d > 2.6f) m.Rig?.SetMove(StepMob(m, mp, dir * m.Def.MoveSpeed * dt) ? m.Def.MoveSpeed : 0f);
                    else m.Rig?.SetMove(0f);
                    if (m.AtkCd <= 0f && d < 3.4f) BeginTelegraph(m, BrutoSlamTelegraph);
                    return;

                default: // Guardião de Cristal: garras em arco à frente
                    if (m.Telegraph)
                    {
                        m.Timer -= dt; m.Rig?.SetMove(0f);
                        if (m.Timer <= 0f)
                        {
                            m.Telegraph = false; m.AtkCd = 1.9f;
                            if (d < GuardiaoReach && Vector3.Angle(m.T.forward, dir) < 70f) DamageHero(MobHitOnHero(m.Def, 1.25f), mp);
                        }
                        return;
                    }
                    if (d > 2.4f) m.Rig?.SetMove(StepMob(m, mp, dir * m.Def.MoveSpeed * dt) ? m.Def.MoveSpeed : 0f);
                    else m.Rig?.SetMove(0f);
                    if (m.AtkCd <= 0f && d < GuardiaoReach - 0.3f) BeginTelegraph(m, GuardiaoTelegraph);
                    return;
            }
        }

        private void BeginTelegraph(SurfaceMob m, float seconds)
        {
            m.Telegraph = true; m.Timer = seconds;
            m.Rig?.PlayAttack(seconds);
        }

        private void FireMobShot(SurfaceMob m, Vector3 feet)
        {
            float h = MobHeight(m.Kind);
            var from = m.T.position + Vector3.up * h * 0.72f + m.T.forward * h * 0.4f;
            var aim = (feet + Vector3.up * 1.1f - from).normalized;
            var go = VaelMoraVisuals.Prim(PrimitiveType.Sphere, "FX_AcidGlob", World.SurfaceRoot, from, Vector3.one * 0.55f, VaelMoraVisuals.Fresnel("mob_acid_glob", new Color(0.4f, 1f, 0.35f), 0.85f), false);
            _mobShots.Add(new MobShot { T = go.transform, Vel = aim * AtiradorShotSpeed, Life = 1.6f, Def = m.Def });
            _audio?.Play(_audio.AcidHiss, 0.5f, 1.3f);
        }

        private void TickMobShots(float dt, Vector3 feet)
        {
            for (int i = _mobShots.Count - 1; i >= 0; i--)
            {
                var s = _mobShots[i];
                s.Life -= dt; s.T.position += s.Vel * dt;
                bool hit = Vector3.Distance(s.T.position, feet + Vector3.up * 1f) < 1.0f;
                if (hit) DamageHero(MobHitOnHero(s.Def, 1.2f), s.T.position);
                if (hit || s.Life <= 0f) { Destroy(s.T.gameObject); _mobShots.RemoveAt(i); }
            }
        }

        private void SlamFx(Vector3 c, float r)
        {
            float gy = ProbeGround(c, out bool f);
            var fx = VaelMoraVisuals.Prim(PrimitiveType.Cylinder, "FX_BrutoSlam", World.SurfaceRoot, new Vector3(c.x, (f ? gy : c.y) + 0.05f, c.z), new Vector3(r * 2f, 0.04f, r * 2f), VaelMoraVisuals.Transparent("bruto_slam", new Color(0.5f, 1f, 0.4f, 0.35f), new Color(0.3f, 0.9f, 0.3f)), false);
            Destroy(fx, 0.35f);
            _audio?.Play(_audio.Impact, 0.8f, 0.6f);
        }

        /// <summary>Mortos com rig tocam a morte e só então somem.</summary>
        private void TickMobDeaths(float dt)
        {
            foreach (var m in SurfaceMobs)
            {
                if (m.Alive || m.DeathT <= 0f) continue;
                m.DeathT -= dt;
                if (m.DeathT <= 0f) m.T.gameObject.SetActive(false);
            }
        }

    }
}
