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
            float moved = StepMob(m, mp, to.normalized * speed * dt, target) ? speed : 0f;
            m.Rig?.SetMove(moved);
        }

        private static int _navAStarFrame = -1;

        /// <summary>Prepara a navegação do mob (raio do corpo + predicados sem alocação por quadro).</summary>
        private void InitMobNav(SurfaceMob m)
        {
            m.Body = VaelMoraMobPlacement.BodyRadius(m.Kind);
            float body = m.Body;
            m.CoreBlocked = p => VaelMoraMobObstacles.Blocked(p, body);
            m.CellBlocked = p => MobCellBlocked(m, p);
        }

        /// <summary>Célula proibida para este mob agora: regras do mapa + degrau/queda + colisores reais (troncos, destroços, greybox).</summary>
        private bool MobCellBlocked(SurfaceMob m, VmVec2 p)
        {
            if (m.CoreBlocked(p)) return true;
            var w = new Vector3(p.X, m.NavY, p.Z);
            float gy = ProbeGround(w, out bool f);
            if (!f || gy - m.NavY > 1f || m.NavY - gy > 3f) return true;
            float r = Mathf.Min(m.Body, 0.8f);
            return Physics.CheckCapsule(new Vector3(p.X, gy + 0.6f + r, p.Z), new Vector3(p.X, gy + 1.8f, p.Z), r, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        }

        /// <summary>
        /// Anda no chão; com <paramref name="goal"/> (perseguição/ronda) e linha reta bloqueada, segue um caminho A* (refeito a cada 0,75 s
        /// ou se o alvo andou 3 m) — contorna a Trilha Elevada de Raízes e destroços. Sempre passa pelo desvio local (leque) antes de pisar.
        /// <paramref name="steer"/> = false (investida): só reto. Devolve false se não andou.
        /// </summary>
        private bool StepMob(SurfaceMob m, Vector3 mp, Vector3 step, Vector3? goal = null, bool steer = true)
        {
            if (m.CellBlocked == null) InitMobNav(m);
            var fs = Flat(step); float len = fs.magnitude;
            if (len < 1e-5f) return false;
            m.NavY = mp.y;
            var pos = new VmVec2(mp.x, mp.z);
            var desired = new VmVec2(fs.x, fs.z);
            m.Detouring = false;
            if (goal.HasValue && steer)
            {
                var g = new VmVec2(goal.Value.x, goal.Value.z);
                // reta livre? (cache de 0,25 s); alvo em terreno proibido (ponte/Covil/ácido) → só desvio local, sem A*
                if (Time.time - m.LineT > 0.25f) { m.LineT = Time.time; m.LineOk = VaelMoraMobSteering.LineClear(pos, g, m.CoreBlocked); }
                if (!m.LineOk && !m.CoreBlocked(g))
                {
                    float retry = m.PathReached ? 0.75f : 2.5f;
                    bool stale = m.Path == null || Time.time - m.PathTime > retry || VmVec2.Distance(m.PathGoal, g) > 3f;
                    if (stale && _navAStarFrame != Time.frameCount)
                    {   // no máximo 1 A* por quadro no mapa todo
                        _navAStarFrame = Time.frameCount;
                        m.Path = VaelMoraMobSteering.FindPath(pos, g, m.CoreBlocked); m.PathIdx = 0; m.PathTime = Time.time; m.PathGoal = g;
                        m.PathReached = VaelMoraMobSteering.LastReached;
                    }
                    if (m.Path != null && m.Path.Count > 0)
                    {
                        while (m.PathIdx < m.Path.Count - 1 && VmVec2.Distance(pos, m.Path[m.PathIdx]) < 1.0f) m.PathIdx++;
                        var wp = m.Path[m.PathIdx] - pos;
                        if (wp.Length > 0.05f) { desired = wp * (len / wp.Length); m.Detouring = true; }
                    }
                }
                else if (m.LineOk) m.Path = null;
            }
            VmVec2 next;
            if (m.CoreBlocked(pos) && !VaelMoraLayout.IsAcidWater(pos))
            {   // começou encostado num obstáculo (empurrão/hit): só aceita passo que aumente a folga
                next = pos + desired;
                if (VaelMoraMobObstacles.Clearance(next) < VaelMoraMobObstacles.Clearance(pos)) next = pos + VaelMoraMobSteering.Rotate(desired, 180f);
                if (VaelMoraLayout.IsAcidWater(next) || VaelMoraLayout.IsChasm(next) || VaelMoraMobPlacement.IsForbidden(next)) return false;
            }
            else if (steer)
            {
                int side = m.SteerSide;
                bool ok = VaelMoraMobSteering.Choose(pos, desired, len, Mathf.Max(len, 1.4f), ref side, m.CellBlocked, out next);
                m.SteerSide = side;
                if (!ok) return false;
            }
            else
            {
                next = pos + desired;
                if (m.CellBlocked(next)) return false;
            }
            float gy = ProbeGround(new Vector3(next.X, mp.y, next.Z), out bool f);
            if (!f) return false;
            var np = new Vector3(next.X, gy, next.Z);
            m.MoveDir = Flat(np - mp);
            if ((next - (pos + desired)).Length > 0.01f) m.Detouring = true;
            m.T.position = np;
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
                        StepMob(m, mp, m.DashDir * RapidoDashSpeed * dt, null, false);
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
                    m.Rig?.SetMove(StepMob(m, mp, want.normalized * m.Def.MoveSpeed * 0.8f * dt, d > 6f ? feet : (Vector3?)null) ? m.Def.MoveSpeed * 0.8f : 0f);
                    return;

                case VaelMoraMobKind.SlimeAtirador:
                    if (m.Telegraph)
                    {
                        m.Timer -= dt; m.Rig?.SetMove(0f);
                        if (m.Timer <= 0f) { m.Telegraph = false; m.AtkCd = AtiradorCooldown; FireMobShot(m, feet); }
                        return;
                    }
                    if (d < AtiradorMinRange) { m.Rig?.SetMove(StepMob(m, mp, -dir * m.Def.MoveSpeed * dt) ? m.Def.MoveSpeed : 0f); }
                    else if (d > AtiradorMaxRange) { m.Rig?.SetMove(StepMob(m, mp, dir * m.Def.MoveSpeed * dt, feet) ? m.Def.MoveSpeed : 0f); }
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
                    if (d > 2.6f) m.Rig?.SetMove(StepMob(m, mp, dir * m.Def.MoveSpeed * dt, feet) ? m.Def.MoveSpeed : 0f);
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
                    if (d > 2.4f) m.Rig?.SetMove(StepMob(m, mp, dir * m.Def.MoveSpeed * dt, feet) ? m.Def.MoveSpeed : 0f);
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


        /// <summary>Luz local da Criatura da Fossa: verde-água, do lado da câmera do labirinto (−Z), sem sombra — recorta a silhueta contra as rochas.</summary>
        public static Light AddFossaLight(Transform root)
        {
            var lgo = new GameObject("FossaBioluz");
            lgo.transform.SetParent(root, false);
            lgo.transform.localPosition = new Vector3(0f, 0.6f, -2.2f);
            var l = lgo.AddComponent<Light>();
            l.type = LightType.Point; l.color = new Color(0.30f, 1f, 0.85f); l.range = 8f; l.intensity = 5f;
            l.shadows = LightShadows.None; l.renderMode = LightRenderMode.ForcePixel;
            return l;
        }
    }
}
