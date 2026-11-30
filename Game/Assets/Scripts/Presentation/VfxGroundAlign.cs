using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Regras únicas de alinhamento de VFX (DS t418u "tá tudo torto").
    ///
    /// 1. Efeito de chão (anel, decal, runa, marca, telegraph): plano na normal do terreno, centrado no pé/pivô,
    ///    nunca herdando inclinação de bone, de câmera ou do corpo do personagem.
    /// 2. Arco de golpe (slash): no plano do swing, centrado no peito/arma, com o +Z apontando na direção
    ///    do ataque (forward do personagem ou direção do mouse), nunca a rotação local de um bone.
    ///
    /// Todo VFX novo (herói, skill, monstro, baú, checkpoint, loot, cursor no mundo) deve passar por aqui
    /// ou pelo componente <see cref="VfxGroundAnchor"/>.
    /// </summary>
    public static class VfxGroundAlign
    {
        /// <summary>Inclinação máxima que um efeito de chão copia do terreno (rampa forte não vira parede).</summary>
        public const float MaxGroundTiltDeg = 35f;
        /// <summary>Folga padrão acima do chão contra z-fighting.</summary>
        public const float DefaultLift = 0.04f;
        /// <summary>Altura do peito usada como centro do arco de golpe quando só se conhece o pé.</summary>
        public const float ChestHeight = 0.95f;
        /// <summary>Distância (XZ) até a qual um arco de golpe é tratado como corpo a corpo e centrado no atacante.</summary>
        public const float MeleeSwingMaxReach = 2.6f;
        /// <summary>Superfície com normal.y abaixo disto é parede/penhasco, não chão.</summary>
        public const float WalkableMinNormalY = 0.45f;

        private static readonly RaycastHit[] _hits = new RaycastHit[16];

        // ===================== Amostragem do chão =====================

        /// <summary>
        /// Chão mais próximo da altura de referência (o pé), ignorando triggers, paredes e os corpos passados.
        /// Escolher o mais próximo do pé (e não o mais alto) evita pousar o anel em cima da carapaça de um bicho.
        /// </summary>
        public static bool TrySampleGround(Vector3 near, out Vector3 point, out Vector3 normal,
            Transform ignoreA = null, Transform ignoreB = null, float maxUp = 1.2f, float maxDown = 2.5f)
        {
            point = near;
            normal = Vector3.up;
            Vector3 origin = near + Vector3.up * (maxUp + 0.5f);
            int n = Physics.RaycastNonAlloc(origin, Vector3.down, _hits, maxUp + maxDown + 0.5f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            bool found = false;
            float best = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                var h = _hits[i];
                var col = h.collider;
                if (col == null || col.isTrigger) continue;
                if (h.normal.y < WalkableMinNormalY) continue;
                Transform tr = col.transform;
                if (ignoreA != null && (tr == ignoreA || tr.IsChildOf(ignoreA))) continue;
                if (ignoreB != null && (tr == ignoreB || tr.IsChildOf(ignoreB))) continue;
                if (col is CharacterController) continue;
                float d = Mathf.Abs(h.point.y - near.y);
                if (d < best)
                {
                    best = d;
                    point = h.point;
                    normal = h.normal;
                    found = true;
                }
            }
            if (found) normal = ClampNormal(normal);
            return found;
        }

        /// <summary>
        /// Normal média do chão sob uma área (4 amostras na borda + centro): anel grande numa rampa
        /// segue o plano da rampa em vez da normal de um único triângulo.
        /// </summary>
        public static Vector3 SampleAreaNormal(Vector3 center, float radius, Transform ignoreA = null, Transform ignoreB = null)
        {
            if (!TrySampleGround(center, out var c, out var nc, ignoreA, ignoreB)) return Vector3.up;
            float r = Mathf.Clamp(radius * 0.7f, 0.25f, 3f);
            bool okX0 = TrySampleGround(center + new Vector3(-r, 0f, 0f), out var x0, out _, ignoreA, ignoreB);
            bool okX1 = TrySampleGround(center + new Vector3(r, 0f, 0f), out var x1, out _, ignoreA, ignoreB);
            bool okZ0 = TrySampleGround(center + new Vector3(0f, 0f, -r), out var z0, out _, ignoreA, ignoreB);
            bool okZ1 = TrySampleGround(center + new Vector3(0f, 0f, r), out var z1, out _, ignoreA, ignoreB);
            if (!(okX0 && okX1 && okZ0 && okZ1)) return nc;
            Vector3 n = Vector3.Cross(z1 - z0, x1 - x0);
            if (n.y < 0f) n = -n;
            return n.sqrMagnitude > 1e-6f ? ClampNormal(n.normalized) : nc;
        }

        /// <summary>Normaliza e limita a inclinação a <see cref="MaxGroundTiltDeg"/>.</summary>
        public static Vector3 ClampNormal(Vector3 n)
        {
            if (n.sqrMagnitude < 1e-8f) return Vector3.up;
            n.Normalize();
            if (n.y < 0f) n = -n;
            float ang = Vector3.Angle(Vector3.up, n);
            if (ang <= MaxGroundTiltDeg) return n;
            return Vector3.Slerp(Vector3.up, n, MaxGroundTiltDeg / ang).normalized;
        }

        // ===================== Rotações =====================

        /// <summary>Direção no plano XZ (sem inclinação); fallback quando a direção é vertical ou nula.</summary>
        public static Vector3 FlatForward(Vector3 dir, Vector3 fallback)
        {
            dir.y = 0f;
            if (dir.sqrMagnitude > 1e-6f) return dir.normalized;
            fallback.y = 0f;
            return fallback.sqrMagnitude > 1e-6f ? fallback.normalized : Vector3.forward;
        }

        public static Vector3 FlatForward(Vector3 dir) => FlatForward(dir, Vector3.forward);

        /// <summary>Inclinação pura do terreno: leva o +Y local para a normal (sem giro em Y).</summary>
        public static Quaternion Tilt(Vector3 normal) => Quaternion.FromToRotation(Vector3.up, ClampNormal(normal));

        /// <summary>
        /// Rotação de efeito de chão: +Y = normal do terreno, +Z = forward projetado no plano do chão.
        /// Use com o forward do personagem (só yaw) — nunca com a rotação de um bone.
        /// </summary>
        public static Quaternion GroundRotation(Vector3 normal, Vector3 forward)
        {
            Vector3 n = ClampNormal(normal);
            Vector3 f = Vector3.ProjectOnPlane(FlatForward(forward), n);
            if (f.sqrMagnitude < 1e-6f) f = Vector3.ProjectOnPlane(Vector3.forward, n);
            return Quaternion.LookRotation(f.normalized, n);
        }

        public static Quaternion GroundRotation(Vector3 normal) => GroundRotation(normal, Vector3.forward);

        /// <summary>Só o yaw de um transform (descarta pitch/roll herdados de bone/animação).</summary>
        public static Quaternion YawOnly(Quaternion q) => Quaternion.LookRotation(FlatForward(q * Vector3.forward, q * Vector3.up), Vector3.up);

        /// <summary>
        /// Referencial do plano do golpe: XZ local = plano do swing (horizontal), +Z = direção do ataque.
        /// <paramref name="rollDeg"/> inclina o plano em volta do eixo do ataque (corte diagonal leve).
        /// </summary>
        public static Quaternion SwingFrame(Vector3 attackDir, float rollDeg = 0f)
            => Quaternion.LookRotation(FlatForward(attackDir), Vector3.up) * Quaternion.Euler(0f, 0f, rollDeg);

        /// <summary>Ângulo (no referencial do arco: θ → (cosθ, 0, sinθ)) que aponta para a direção do ataque.</summary>
        public static float ArcAngleOf(Quaternion arcFrame, Vector3 worldDir)
        {
            Vector3 l = Quaternion.Inverse(arcFrame) * worldDir;
            return Mathf.Atan2(l.z, l.x) * Mathf.Rad2Deg;
        }

        /// <summary>Plano do arco contém (aprox.) a horizontal? Só então o arco pode girar em volta do atacante sem cortar o corpo.</summary>
        public static bool IsNearHorizontalPlane(Quaternion arcFrame, float maxTiltDeg = 45f)
            => Vector3.Angle(arcFrame * Vector3.up, Vector3.up) <= maxTiltDeg;

        /// <summary>
        /// Malha de arco (+Z = barriga da meia-lua, após a correção de eixo) apontada para o ângulo θ do
        /// referencial do arco. A linha do arco usa θ → (cosθ, 0, sinθ); a malha gira em Y com yaw = 90° − θ.
        /// </summary>
        public static Quaternion ArcMeshRotation(Quaternion arcFrame, float thetaDeg)
            => arcFrame * Quaternion.Euler(0f, 90f - thetaDeg, 0f);

        /// <summary>Velocidade de giro (graus/s em Y local) que leva a malha de θ0 a θ1 em <paramref name="seconds"/>.</summary>
        public static float ArcMeshSpinDegPerSec(float theta0, float theta1, float seconds)
            => -(theta1 - theta0) / Mathf.Max(0.05f, seconds);

        /// <summary>Centro do arco de golpe: peito do atacante (pé + <see cref="ChestHeight"/>).</summary>
        public static Vector3 ChestAnchor(Vector3 feet, float chestHeight = ChestHeight) => feet + Vector3.up * chestHeight;

        // ===================== Aplicação =====================

        /// <summary>Pousa um transform no chão sob <paramref name="near"/>, plano na normal e com yaw do forward.</summary>
        public static Vector3 PlaceOnGround(Transform t, Vector3 near, Vector3 forward, float lift = DefaultLift,
            Transform ignoreA = null, Transform ignoreB = null, float areaRadius = 0f)
        {
            if (t == null) return near;
            Vector3 p = near, n = Vector3.up;
            if (TrySampleGround(near, out var hit, out var hn, ignoreA, ignoreB))
            {
                p = hit;
                n = areaRadius > 0.5f ? SampleAreaNormal(near, areaRadius, ignoreA, ignoreB) : hn;
            }
            t.SetPositionAndRotation(p + n * lift, GroundRotation(n, forward));
            return n;
        }

        /// <summary>
        /// Anel de LineRenderer colado no chão: pontos no plano da normal e fita deitada (TransformZ = normal),
        /// sem a fita "em pé" virada para a câmera.
        /// </summary>
        public static void ConformLineRing(LineRenderer lr, Vector3 center, float radius, Vector3 normal, float lift = 0.08f)
        {
            if (lr == null) return;
            Vector3 n = ClampNormal(normal);
            Quaternion tilt = Tilt(n);
            lr.alignment = LineAlignment.TransformZ;
            Vector3 side = Vector3.ProjectOnPlane(Vector3.forward, n);
            if (side.sqrMagnitude < 1e-6f) side = Vector3.right;
            lr.transform.rotation = Quaternion.LookRotation(n, side.normalized);
            int count = lr.positionCount;
            Vector3 c = center + n * lift;
            for (int i = 0; i < count; i++)
            {
                float a = i / (float)count * Mathf.PI * 2f;
                lr.SetPosition(i, c + tilt * new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius));
            }
        }

        /// <summary>Deita a fita de um LineRenderer no plano da normal (contorno de cone/linha no chão).</summary>
        public static void LayLineFlat(LineRenderer lr, Vector3 normal)
        {
            if (lr == null) return;
            Vector3 n = ClampNormal(normal);
            Vector3 side = Vector3.ProjectOnPlane(Vector3.forward, n);
            if (side.sqrMagnitude < 1e-6f) side = Vector3.right;
            lr.alignment = LineAlignment.TransformZ;
            lr.transform.rotation = Quaternion.LookRotation(n, side.normalized);
        }

        /// <summary>
        /// Partícula de chão (decal em flipbook, marca, runa): quad deitado na normal do terreno.
        /// HorizontalBillboard só sabe o +Y do mundo; aqui o quad segue a rampa (alinhamento Local).
        /// Em chão plano o resultado é idêntico ao HorizontalBillboard.
        /// </summary>
        public static void AlignGroundParticles(ParticleSystem ps, Vector3 normal, Vector3 forward)
        {
            if (ps == null) return;
            Vector3 n = ClampNormal(normal);
            var r = ps.GetComponent<ParticleSystemRenderer>();
            if (Vector3.Angle(Vector3.up, n) < 1f)
            {
                if (r != null) { r.renderMode = ParticleSystemRenderMode.HorizontalBillboard; r.alignment = ParticleSystemRenderSpace.View; }
                return;
            }
            if (r != null)
            {
                r.renderMode = ParticleSystemRenderMode.Billboard;
                r.alignment = ParticleSystemRenderSpace.Local;
            }
            // Billboard Local: o quad fica no XY local, de frente para −Z → −Z local = normal (vista de cima).
            Vector3 f = Vector3.ProjectOnPlane(FlatForward(forward), n);
            if (f.sqrMagnitude < 1e-6f) f = Vector3.ProjectOnPlane(Vector3.forward, n);
            ps.transform.rotation = Quaternion.LookRotation(-n, f.normalized);
        }

        /// <summary>O +Y do transform está na normal (efeito de chão deitado)? Para testes e auditoria.</summary>
        public static bool IsFlatOnGround(Transform t, Vector3 normal, float tolDeg = 1.5f)
            => t != null && Vector3.Angle(t.up, ClampNormal(normal)) <= tolDeg;
    }
}
