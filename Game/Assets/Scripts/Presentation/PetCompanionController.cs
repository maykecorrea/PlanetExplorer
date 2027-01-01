using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.TimeEvents;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetDiscover.Presentation
{
    public enum PetMotionKind
    {
        QuadrupedAnimated = 0, // Pastor Alemão e Pug (esqueleto + clipes Idle/Walk/Run/Sniff/Eat)
        WheeledRover = 1,      // Round Rover (rodas giram, suspensão balança, antena)
        HoverShip = 2,         // Nave-Abelha (paira, inclina nas curvas, mergulha ao acelerar)
        PbrGround = 3,         // Novos pets terrestres PBR (trote suave, respiração e inclinação em curva)
        PbrHover = 4,          // Novos pets flutuantes PBR (paira com ondulação orgânica e brilho noturno)
        PbrWinged = 5,         // Novos pets alados PBR (voo planado com batimento rítmico e banking)
        PbrShip = 6            // Novos drones/naves PBR (paira alto, inclina nas curvas e acende propulsor à noite)
    }

    public enum PetLocomotionState
    {
        Idle = 0,
        Walk = 1,
        Run = 2,
        IdleVariation = 3
    }

    public sealed class PetDefinition
    {
        public string Id;
        public string DisplayName;
        public string ModelResourcePath;
        public string AtlasResourcePath;
        public PetMotionKind Kind;
        public float TargetHeight;      // altura visual final em metros
        public float TrailDistance;     // distância atrás do herói ao longo do rastro
        public float LateralOffset;     // desvio lateral (+ = direita do herói)
        public float MaxSpeed;          // m/s mundo
        public float WalkAnimRefSpeed;  // velocidade em que o clipe Walk roda a 1x
        public float RunAnimRefSpeed;   // velocidade em que o clipe Run roda a 1x
        public float RunThreshold;      // acima disso troca Walk -> Run
        public float HoverAltitude;     // só para naves
        public float Smoothness;
        public float Metallic;
    }

    /// <summary>
    /// Os 4 Pets do herói: seguem o personagem 24h pelo Mapa Mundo (modo Fazenda/Exploração),
    /// andando pelo RASTRO que o herói deixou (desviam naturalmente de obstáculos), em formação,
    /// com animações de Idle/Walk/Run (cães), rodas e suspensão (rover) e voo pairado (nave).
    /// À noite o Rover acende o farol e a Nave-Abelha liga a luz do motor.
    /// </summary>
    public class PetCompanionController : MonoBehaviour
    {
        public const float TrailSampleSpacing = 0.20f;
        public const int MaxTrailPoints = 260;
        public const float TeleportDistance = 16.0f;
        public const float EquipRunInExtraDistance = 4.8f;
        public const float IdleSpeedThreshold = 0.18f;
        public const float SeparationRadius = 0.75f;

        public static readonly PetDefinition[] Roster =
        {
            new PetDefinition
            {
                Id = "partoralemao", DisplayName = "Pastor Alemão",
                ModelResourcePath = "Models/Pets/pet_partoralemao", AtlasResourcePath = "Textures/Pets/partoralemao_atlas",
                Kind = PetMotionKind.QuadrupedAnimated, TargetHeight = 0.88f,
                TrailDistance = 1.9f, LateralOffset = 0.75f, MaxSpeed = 9.5f,
                WalkAnimRefSpeed = 1.6f, RunAnimRefSpeed = 6.0f, RunThreshold = 3.0f,
                Smoothness = 0.22f, Metallic = 0.0f
            },
            new PetDefinition
            {
                Id = "pug", DisplayName = "Pug",
                ModelResourcePath = "Models/Pets/pet_pug", AtlasResourcePath = "Textures/Pets/pug_atlas",
                Kind = PetMotionKind.QuadrupedAnimated, TargetHeight = 0.50f,
                TrailDistance = 1.6f, LateralOffset = -0.70f, MaxSpeed = 9.5f,
                WalkAnimRefSpeed = 1.1f, RunAnimRefSpeed = 4.2f, RunThreshold = 2.4f,
                Smoothness = 0.22f, Metallic = 0.0f
            },
            new PetDefinition
            {
                Id = "roundrover", DisplayName = "Round Rover",
                ModelResourcePath = "Models/Pets/pet_roundrover", AtlasResourcePath = "Textures/Pets/roundrover_atlas",
                Kind = PetMotionKind.WheeledRover, TargetHeight = 0.78f,
                TrailDistance = 3.2f, LateralOffset = 0.0f, MaxSpeed = 9.0f,
                WalkAnimRefSpeed = 1.0f, RunAnimRefSpeed = 1.0f, RunThreshold = 99f,
                Smoothness = 0.58f, Metallic = 0.45f
            },
            new PetDefinition
            {
                Id = "spacesgip", DisplayName = "Nave-Abelha",
                ModelResourcePath = "Models/Pets/pet_spacesgip", AtlasResourcePath = "Textures/Pets/spacesgip_atlas",
                Kind = PetMotionKind.HoverShip, TargetHeight = 0.70f,
                TrailDistance = 2.4f, LateralOffset = -0.35f, MaxSpeed = 10.5f,
                WalkAnimRefSpeed = 1.0f, RunAnimRefSpeed = 1.0f, RunThreshold = 99f,
                HoverAltitude = 2.05f, Smoothness = 0.62f, Metallic = 0.40f
            },
        };

        private sealed class PetInstance
        {
            public PetDefinition Def;
            public GameObject Root;
            public Transform Visual;
            public Animation Anim;
            public bool HasAnimatedClips;
            public readonly List<Transform> Wheels = new List<Transform>();
            public readonly List<Vector3> WheelLocalCenters = new List<Vector3>();
            public float WheelRadius = 0.12f;
            public float BlendRunWeight;  // peso do Run no blend 1D andar↔correr (diagnóstico)
            public Light NightLight;

            public Vector3 Position;
            public Vector3 Velocity;
            public float Yaw;
            public float PrevYaw;
            public float YawVel;          // velocidade angular suavizada (SmoothDampAngle)
            public float SteerBias;       // +1/-1: lado preferido ao contornar obstáculos (histerese)
            public float LateralSign = 1f; // lado de formação atual (+1 = definição, -1 = espelhado quando a parede bloqueia)
            public float LateralCooldown;
            public float SmoothedGroundY;
            public float VerticalVelocity;
            public bool HasGroundY;
            public float Bank;
            public float Pitch;
            public float DistanceTravelled;
            public float IdleTimer;
            public float NextIdleVariationAt;
            public float VariationTimeLeft;
            public PetLocomotionState State = PetLocomotionState.Idle;
            public string CurrentClip;
            public float Phase;
        }

        private Transform _root;
        private readonly List<PetInstance> _pets = new List<PetInstance>();
        private readonly List<Vector3> _heroTrail = new List<Vector3>(); // [0] = mais recente
        private string _activeEquippedItemId;
        private bool _hasSyncedEquippedOnce;
        private bool _wasVisible;
        private Vector3 _lastHeroPos;
        private bool _hasLastHeroPos;
        private float _clock;
        private System.Random _rng = new System.Random(4242);
        private static Material _litTemplate;

        /// <summary>
        /// Restrição de caminhada opcional (x,z em coordenadas de mundo; y ignorado). Em cenas fechadas (Nave-Mãe) o
        /// pet NUNCA pode sair da área caminhável nem atravessar paredes/obstáculos — antes ele seguia o rastro do herói
        /// com um desvio lateral fixo e transladava livremente, então encostado na parede o desvio o jogava para dentro
        /// dela. <c>null</c> = mundo aberto (comportamento antigo).
        /// </summary>
        public Func<Vector3, bool> WalkableConstraint { get; set; }

        /// <summary>
        /// Ponto caminhável mais próximo de <paramref name="desired"/> ao longo do segmento
        /// <paramref name="walkableAnchor"/> → <paramref name="desired"/> (busca binária). Se o âncora também não for
        /// caminhável, procura em anéis ao redor dele. Pura e testável.
        /// </summary>
        public static Vector3 ResolveWalkablePoint(Func<Vector3, bool> walkable, Vector3 walkableAnchor, Vector3 desired)
        {
            if (walkable == null) return desired;
            Vector3 a = new Vector3(walkableAnchor.x, 0f, walkableAnchor.z);
            Vector3 d = new Vector3(desired.x, 0f, desired.z);
            if (walkable(d)) return d;
            if (!walkable(a))
            {
                // Âncora fora da área: procura o ponto caminhável mais próximo dele em anéis crescentes.
                for (int ring = 1; ring <= 24; ring++)
                {
                    float r = ring * 0.15f;
                    for (int k = 0; k < 16; k++)
                    {
                        float ang = k * (Mathf.PI * 2f / 16f);
                        var c = new Vector3(a.x + Mathf.Cos(ang) * r, 0f, a.z + Mathf.Sin(ang) * r);
                        if (walkable(c)) { a = c; ring = 99; break; }
                    }
                }
                if (!walkable(a)) return a;
            }
            float lo = 0f, hi = 1f;
            for (int i = 0; i < 14; i++)
            {
                float mid = 0.5f * (lo + hi);
                Vector3 m = Vector3.Lerp(a, d, mid);
                if (walkable(m)) lo = mid; else hi = mid;
            }
            return Vector3.Lerp(a, d, lo);
        }

        /// <summary>
        /// Um passo do pet respeitando a restrição: passo completo; senão desliza num eixo (X ou Z); senão fica parado.
        /// </summary>
        public static Vector3 ConstrainPetStep(Func<Vector3, bool> walkable, Vector3 from, Vector3 step, out Vector3 adjustedVelocityMask)
        {
            adjustedVelocityMask = Vector3.one;
            Vector3 full = from + step;
            if (walkable == null || walkable(full)) return full;
            Vector3 sx = from + new Vector3(step.x, 0f, 0f);
            Vector3 sz = from + new Vector3(0f, 0f, step.z);
            bool okX = Mathf.Abs(step.x) > 1e-6f && walkable(sx);
            bool okZ = Mathf.Abs(step.z) > 1e-6f && walkable(sz);
            if (okX && (!okZ || Mathf.Abs(step.x) >= Mathf.Abs(step.z)))
            {
                adjustedVelocityMask = new Vector3(1f, 1f, 0f);
                return sx;
            }
            if (okZ)
            {
                adjustedVelocityMask = new Vector3(0f, 1f, 1f);
                return sz;
            }
            adjustedVelocityMask = new Vector3(0f, 1f, 0f);
            return from;
        }

        // ------------------------------------------------------------------------------------------------------
        // Pegada física do pet (corpo comprido) — a máscara de caminhada já é erodida pelo raio do HERÓI (0,35 m), então o
        // centro do pet nunca encosta, mas focinho/rabo de um cão de 1,3 m atravessavam a parede/porta de cabine.
        // ------------------------------------------------------------------------------------------------------
        public const float FootprintTrim = 0.30f;

        /// <summary>Meio comprimento do corpo (m) usado para testar focinho e rabo.</summary>
        public static float FootprintHalfLength(PetDefinition d)
        {
            if (d == null) return 0f;
            switch (d.Kind)
            {
                case PetMotionKind.QuadrupedAnimated: return d.TargetHeight * 0.78f + 0.06f;
                case PetMotionKind.PbrGround: return d.TargetHeight * 0.62f + 0.04f;
                case PetMotionKind.WheeledRover: return 0.42f;
                default: return 0f; // nave-abelha e pets aéreos pairam alto
            }
        }

        /// <summary>Centro + pontos de focinho/rabo (deslocados por meioComprimento − 0,30 m, pois a máscara já tem 0,35 m de folga).</summary>
        public static bool FootprintWalkable(Func<Vector3, bool> walkable, Vector3 p, float yawDeg, float halfLen)
        {
            if (walkable == null) return true;
            if (!walkable(p)) return false;
            float off = halfLen - FootprintTrim;
            if (off <= 0.02f) return true;
            float r = yawDeg * Mathf.Deg2Rad;
            Vector3 f = new Vector3(Mathf.Sin(r), 0f, Mathf.Cos(r)) * off;
            return walkable(p + f) && walkable(p - f);
        }

        private static readonly float[] SteerOffsetsDeg = { 0f, 25f, 50f, 80f, 110f, 140f };

        /// <summary>
        /// Escolhe a direção de marcha: a desejada se o caminho à frente (lookAhead) está livre para o corpo todo; senão
        /// o menor desvio livre (±25°…±140°) com histerese de lado — o pet contorna o obstáculo em vez de empurrá-lo e
        /// deslizar. Devolve Zero (parar) se nada está livre. <paramref name="offsetDeg"/> = desvio escolhido.
        /// </summary>
        public static Vector3 PickSteerDirection(Func<Vector3, float, bool> bodyWalkable, Vector3 pos, Vector3 desiredDir,
                                                 float lookAhead, ref float sideBias, out float offsetDeg)
        {
            offsetDeg = 0f;
            desiredDir.y = 0f;
            if (desiredDir.sqrMagnitude < 1e-8f) return Vector3.zero;
            desiredDir.Normalize();
            if (bodyWalkable == null) return desiredDir;
            float baseYaw = Mathf.Atan2(desiredDir.x, desiredDir.z) * Mathf.Rad2Deg;
            for (int i = 0; i < SteerOffsetsDeg.Length; i++)
            {
                float mag = SteerOffsetsDeg[i];
                for (int sgn = 0; sgn < (mag < 0.5f ? 1 : 2); sgn++)
                {
                    float sign = mag < 0.5f ? 0f : (sgn == 0 ? (sideBias >= 0f ? 1f : -1f) : (sideBias >= 0f ? -1f : 1f));
                    float yaw = baseYaw + sign * mag;
                    float r = yaw * Mathf.Deg2Rad;
                    Vector3 d = new Vector3(Mathf.Sin(r), 0f, Mathf.Cos(r));
                    bool clear = true;
                    for (int k = 1; k <= 4 && clear; k++)
                        clear = bodyWalkable(pos + d * (lookAhead * k * 0.25f), yaw);
                    if (!clear) continue;
                    if (sign != 0f) sideBias = sign;
                    offsetDeg = sign * mag;
                    return d;
                }
            }
            return Vector3.zero;
        }

        public int PetCount => _pets.Count;
        public string ActivePetId => _pets.Count > 0 ? _pets[0].Def.Id : null;
        public GameObject ActivePetObject => _pets.Count > 0 ? _pets[0].Root : null;
        public IReadOnlyList<Vector3> HeroTrail => _heroTrail;

        public static PetDefinition ResolvePetDefinition(string equippedPetItemId)
        {
            if (string.IsNullOrEmpty(equippedPetItemId)) return null;
            string lookup = equippedPetItemId;
            var itemDef = ItemCatalog.Get(equippedPetItemId);
            if (itemDef != null && itemDef.EquipSlot == EquipmentSlot.Pet)
                lookup = itemDef.GetVisualAssetId();
            if (lookup.StartsWith("pet_", StringComparison.OrdinalIgnoreCase))
                lookup = lookup.Substring(4);

            for (int i = 0; i < Roster.Length; i++)
            {
                if (string.Equals(Roster[i].Id, lookup, StringComparison.OrdinalIgnoreCase))
                    return Roster[i];
            }
            if (PetCompanionExpandedRoster.TryGet(equippedPetItemId, out var expandedDef)
                || PetCompanionExpandedRoster.TryGet(lookup, out expandedDef))
            {
                return expandedDef;
            }
            return null;
        }

        public GameObject GetPetObject(string id)
        {
            foreach (var p in _pets) if (p.Def.Id == id) return p.Root;
            return null;
        }

        public PetLocomotionState GetPetState(string id)
        {
            foreach (var p in _pets) if (p.Def.Id == id) return p.State;
            return PetLocomotionState.Idle;
        }

        public void EnsureRoot(Transform parent)
        {
            if (_root != null) return;
            _root = new GameObject("PetCompanionsRoot").transform;
            _root.SetParent(parent, false);
        }

        public void SetVisible(bool visible)
        {
            if (_root != null) _root.gameObject.SetActive(visible);
            if (!visible) _wasVisible = false;
        }

        /// <summary>Força reposicionamento imediato atrás do herói na próxima atualização (ex.: troca de andar na Nave-Mãe ou teleporte).</summary>
        public void NotifyHeroTeleported()
        {
            _heroTrail.Clear();
            _hasLastHeroPos = false;
            _wasVisible = false;
        }

        /// <summary>Raízes visuais dos pets ativos (para o teletransporte estilo Star Trek desmaterializá-los junto do herói).</summary>
        public void CollectVisualRoots(List<Transform> into)
        {
            if (into == null) return;
            for (int i = 0; i < _pets.Count; i++)
            {
                var p = _pets[i];
                if (p == null || p.Root == null || !p.Root.activeInHierarchy) continue;
                var t = p.Root.transform;
                if (!into.Contains(t)) into.Add(t);
            }
        }

        // ------------------------------------------------------------------
        // Matemática pura (testável em EditMode)
        // ------------------------------------------------------------------

        /// <summary>
        /// Amostra um ponto a `distanceBehind` metros atrás do herói ao longo do rastro ([0] = mais recente).
        /// Se o rastro for curto, extrapola para trás na direção `fallbackBack`.
        /// `tangent` aponta no sentido do movimento do herói (de trás para frente).
        /// </summary>
        public static Vector3 SampleTrail(IReadOnlyList<Vector3> trail, Vector3 heroPos, float distanceBehind, Vector3 fallbackBack, out Vector3 tangent)
        {
            Vector3 back = fallbackBack;
            back.y = 0f;
            if (back.sqrMagnitude < 1e-6f) back = Vector3.back;
            back.Normalize();

            Vector3 prev = heroPos;
            float remaining = distanceBehind;
            if (trail != null)
            {
                for (int i = 0; i < trail.Count; i++)
                {
                    Vector3 p = trail[i];
                    Vector3 seg = p - prev;
                    seg.y = 0f;
                    float len = seg.magnitude;
                    if (len < 1e-5f) continue;
                    if (len >= remaining)
                    {
                        Vector3 result = prev + seg * (remaining / len);
                        tangent = -seg / len;
                        return result;
                    }
                    remaining -= len;
                    prev = p;
                    back = seg / len;
                }
            }
            tangent = -back;
            return prev + back * remaining;
        }

        /// <summary>Escolhe o estado de locomoção a partir da velocidade horizontal.</summary>
        public static PetLocomotionState EvaluateLocomotion(float speed, float runThreshold)
        {
            if (speed < IdleSpeedThreshold) return PetLocomotionState.Idle;
            return speed >= runThreshold ? PetLocomotionState.Run : PetLocomotionState.Walk;
        }

        /// <summary>Velocidade desejada (m/s) para fechar a distância até o alvo sem tremer.</summary>
        public static float DesiredFollowSpeed(float distanceToTarget, float maxSpeed)
        {
            if (distanceToTarget < 0.10f) return 0f;
            return Mathf.Clamp((distanceToTarget - 0.06f) * 3.4f, 0f, maxSpeed);
        }

        // ------------------------------------------------------------------
        // Loop ao vivo
        // ------------------------------------------------------------------

        public void UpdateLive(GameSession session, PlanetSurfaceRenderer surface, float dt)
        {
            if (session == null || surface == null || _root == null) return;
            bool explore = session.CurrentMode == GameModeState.FarmAndExplore;
            var hero = surface.LiveHeroObject;
            bool isNight = GalacticClock.GetPhaseForNormalizedTime(session.Clock.NormalizedTimeOfDay) == PlanetaryDayPhase.Night;
            UpdateLiveForActor(
                session,
                hero != null ? hero.transform : null,
                pos => SampleGroundY(session, surface, pos),
                dt,
                visible: explore,
                isNight: isNight);
        }

        /// <summary>
        /// Atualiza o Pet Companheiro atrás de qualquer ator/herói 3D (Khar-Dûn A/B/C, Nave-Mãe,
        /// Base Terra Nova ou futuros capítulos). Ao equipar/trocar o pet em jogo, ele já surge
        /// alguns metros atrás e vem correndo até a posição de acompanhamento!
        /// </summary>
        public void UpdateLiveForActor(
            GameSession session,
            Transform heroTransform,
            Func<Vector3, float> sampleGroundY,
            float dt,
            bool visible = true,
            bool isNight = false)
        {
            if (session == null || _root == null) return;
            SetVisible(visible);
            if (!visible || heroTransform == null) return;

            Func<Vector3, float> groundSampler = sampleGroundY ?? (pos => heroTransform.position.y);
            Vector3 heroPos = heroTransform.position;
            Vector3 heroFwd = heroTransform.forward;
            heroFwd.y = 0f;
            if (heroFwd.sqrMagnitude < 1e-4f) heroFwd = Vector3.forward;
            heroFwd.Normalize();

            // Apenas 1 Pet ativo por vez — sincronizado com o item equipado no slot Pet do herói principal!
            string equippedItemId = (session.PlayerSquad != null && session.PlayerSquad.Count > 0)
                ? session.PlayerSquad[0].EquippedPetId
                : null;
            bool justEquippedRunningIn = false;
            if (!_hasSyncedEquippedOnce || !string.Equals(_activeEquippedItemId, equippedItemId, StringComparison.Ordinal))
            {
                bool spawnRunningIn = _hasSyncedEquippedOnce && !string.IsNullOrEmpty(equippedItemId);
                _hasSyncedEquippedOnce = true;
                SyncEquippedPet(equippedItemId, heroPos, heroFwd, groundSampler, spawnRunningIn);
                justEquippedRunningIn = spawnRunningIn && _pets.Count > 0;
            }

            if (_pets.Count == 0)
            {
                _wasVisible = true;
                RecordTrail(heroPos);
                return;
            }

            // Ao (re)entrar na cena, ou se o herói "teleportou", reposiciona o pet atrás dele
            bool heroJumped = _hasLastHeroPos && (heroPos - _lastHeroPos).sqrMagnitude > TeleportDistance * TeleportDistance;
            if (!justEquippedRunningIn && (!_wasVisible || heroJumped))
            {
                _heroTrail.Clear();
                _hasLastHeroPos = false;
                foreach (var pet in _pets) PlaceBehindHero(pet, heroPos, heroFwd, groundSampler);
                _wasVisible = true;
            }
            else if (justEquippedRunningIn)
            {
                _wasVisible = true;
            }

            RecordTrail(heroPos);
            _clock += Mathf.Max(0f, dt);

            for (int i = 0; i < _pets.Count; i++)
                StepPet(_pets[i], i, heroPos, heroFwd, groundSampler, isNight, dt);
        }

        private void SyncEquippedPet(
            string equippedItemId,
            Vector3 heroPos,
            Vector3 heroFwd,
            Func<Vector3, float> sampleGroundY,
            bool spawnRunningIn)
        {
            _activeEquippedItemId = equippedItemId;
            for (int i = 0; i < _pets.Count; i++)
            {
                if (_pets[i].Root != null) SafeDestroy(_pets[i].Root);
            }
            _pets.Clear();

            var def = ResolvePetDefinition(equippedItemId);
            if (def == null) return;

            var inst = CreatePet(def, 0);
            _pets.Add(inst);
            if (spawnRunningIn)
                PlaceRunningInBehindHero(inst, heroPos, heroFwd, sampleGroundY);
            else
                PlaceBehindHero(inst, heroPos, heroFwd, sampleGroundY);
        }

        private void RecordTrail(Vector3 heroPos)
        {
            if (!_hasLastHeroPos)
            {
                _lastHeroPos = heroPos;
                _hasLastHeroPos = true;
                return;
            }
            Vector3 d = heroPos - (_heroTrail.Count > 0 ? _heroTrail[0] : _lastHeroPos);
            d.y = 0f;
            if (d.magnitude >= TrailSampleSpacing)
            {
                _heroTrail.Insert(0, heroPos);
                if (_heroTrail.Count > MaxTrailPoints) _heroTrail.RemoveAt(_heroTrail.Count - 1);
            }
            _lastHeroPos = heroPos;
        }

        /// <summary>ResolveWalkablePoint com a pegada do corpo (focinho/rabo) na direção <paramref name="yawDeg"/>.</summary>
        private Vector3 ResolveBodyPoint(PetInstance pet, Vector3 heroPos, Vector3 desired, float yawDeg)
        {
            var w = WalkableConstraint;
            if (w == null) return desired;
            float half = FootprintHalfLength(pet.Def);
            Func<Vector3, bool> body = q => FootprintWalkable(w, q, yawDeg, half);
            return ResolveWalkablePoint(body, new Vector3(heroPos.x, 0f, heroPos.z), desired);
        }

        private void PlaceBehindHero(PetInstance pet, Vector3 heroPos, Vector3 heroFwd, Func<Vector3, float> sampleGroundY)
        {
            Vector3 right = Vector3.Cross(Vector3.up, heroFwd).normalized;
            Vector3 p = heroPos - heroFwd * pet.Def.TrailDistance + right * pet.Def.LateralOffset;
            if (WalkableConstraint != null) p = ResolveBodyPoint(pet, heroPos, p, Mathf.Atan2(heroFwd.x, heroFwd.z) * Mathf.Rad2Deg);
            pet.Position = new Vector3(p.x, 0f, p.z);
            pet.Velocity = Vector3.zero;
            pet.Yaw = pet.PrevYaw = Mathf.Atan2(heroFwd.x, heroFwd.z) * Mathf.Rad2Deg;
            pet.SmoothedGroundY = sampleGroundY(pet.Position);
            pet.VerticalVelocity = 0f;
            pet.HasGroundY = true;
            ApplyTransform(pet, 0f);
        }

        /// <summary>
        /// Ao equipar/trocar o pet em jogo, ele surge alguns metros atrás e já vem correndo
        /// em direção ao herói para assumir sua posição de acompanhamento.
        /// </summary>
        private void PlaceRunningInBehindHero(PetInstance pet, Vector3 heroPos, Vector3 heroFwd, Func<Vector3, float> sampleGroundY)
        {
            Vector3 right = Vector3.Cross(Vector3.up, heroFwd).normalized;
            float spawnDist = pet.Def.TrailDistance + EquipRunInExtraDistance;
            Vector3 p = heroPos - heroFwd * spawnDist + right * pet.Def.LateralOffset;
            if (WalkableConstraint != null) p = ResolveBodyPoint(pet, heroPos, p, Mathf.Atan2(heroFwd.x, heroFwd.z) * Mathf.Rad2Deg);
            pet.Position = new Vector3(p.x, 0f, p.z);
            float runSpeed = Mathf.Min(pet.Def.MaxSpeed, Mathf.Max(pet.Def.RunThreshold + 2.0f, 5.5f));
            pet.Velocity = heroFwd * runSpeed;
            pet.Yaw = pet.PrevYaw = Mathf.Atan2(heroFwd.x, heroFwd.z) * Mathf.Rad2Deg;
            pet.SmoothedGroundY = sampleGroundY(pet.Position);
            pet.VerticalVelocity = 0f;
            pet.HasGroundY = true;
            pet.IdleTimer = 0f;
            pet.State = PetLocomotionState.Run;
            if (pet.Def.Kind == PetMotionKind.QuadrupedAnimated)
                PlayClip(pet, "Run", Mathf.Clamp(runSpeed / Mathf.Max(0.5f, RefSpeed(pet, "Run", pet.Def.RunAnimRefSpeed)), 0.9f, 1.5f), 0f);
            else if (IsPbrMotionKind(pet.Def.Kind) && pet.Anim != null && pet.HasAnimatedClips)
                PlayClip(pet, "Run", Mathf.Clamp(runSpeed / Mathf.Max(0.5f, pet.Def.RunAnimRefSpeed), 0.85f, 1.9f), 0f);
            ApplyTransform(pet, 0f);
        }

        private static float SampleGroundY(GameSession session, PlanetSurfaceRenderer surface, Vector3 worldPos)
        {
            int tx = Mathf.RoundToInt(worldPos.x / PlanetSurfaceRenderer.TileScale);
            int tz = Mathf.RoundToInt(worldPos.z / PlanetSurfaceRenderer.TileScale);
            return surface.GetWorldSurfaceY(session.ActiveGrid, tx, tz);
        }

        private void StepPet(PetInstance pet, int index,
                             Vector3 heroPos, Vector3 heroFwd, Func<Vector3, float> sampleGroundY, bool isNight, float dt)
        {
            if (pet.Root == null) return;
            var def = pet.Def;

            // 1. Alvo = ponto no rastro do herói + desvio lateral de formação
            Vector3 trailPoint = SampleTrail(_heroTrail, heroPos, def.TrailDistance, -heroFwd, out Vector3 tangent);
            Vector3 lateral = Vector3.Cross(Vector3.up, tangent).normalized;
            float sway = PetCompanionExpandedRoster.IsAirborne(def.Kind) ? Mathf.Sin(_clock * 0.7f + index) * 0.45f : 0f;
            Vector3 target = trailPoint + lateral * (def.LateralOffset + sway);
            target.y = 0f;
            var walkable = WalkableConstraint;
            float halfLen = FootprintHalfLength(def);
            Vector3 heroFlat = new Vector3(heroPos.x, 0f, heroPos.z);
            if (walkable != null)
            {
                float tYaw = Mathf.Atan2(tangent.x, tangent.z) * Mathf.Rad2Deg;
                Func<Vector3, bool> bodyT = q => FootprintWalkable(walkable, q, tYaw, halfLen);
                // Lado de formação: se a parede bloqueia o lado preferido, espelha (com histerese) em vez de colar na parede.
                pet.LateralCooldown = Mathf.Max(0f, pet.LateralCooldown - dt);
                Vector3 baseTarget = trailPoint + lateral * (def.LateralOffset * pet.LateralSign + sway);
                baseTarget.y = 0f;
                if (!bodyT(baseTarget) && pet.LateralCooldown <= 0f && Mathf.Abs(def.LateralOffset) > 0.05f)
                {
                    Vector3 mirrored = trailPoint + lateral * (-def.LateralOffset * pet.LateralSign + sway);
                    mirrored.y = 0f;
                    if (bodyT(mirrored)) { pet.LateralSign = -pet.LateralSign; pet.LateralCooldown = 1.2f; baseTarget = mirrored; }
                }
                target = ResolveWalkablePoint(bodyT, heroFlat, baseTarget);
                // Se o pet já foi parar fora da área (troca de andar, spawn), traz de volta antes de andar.
                if (!walkable(pet.Position))
                    pet.Position = ResolveWalkablePoint(walkable, heroFlat, pet.Position);
            }

            if (dt <= 0f)
            {
                ApplyTransform(pet, 0f);
                return;
            }

            Vector3 toTarget = target - pet.Position;
            toTarget.y = 0f;
            float dist = toTarget.magnitude;

            if (dist > TeleportDistance)
            {
                PlaceBehindHero(pet, heroPos, heroFwd, sampleGroundY);
                return;
            }

            // 2. Velocidade suave (acelera/freia) + separação dos outros pets e do herói
            float desired = DesiredFollowSpeed(dist, def.MaxSpeed);
            Vector3 desiredVel = dist > 1e-4f ? toTarget / dist * desired : Vector3.zero;

            if (!PetCompanionExpandedRoster.IsAirborne(def.Kind))
            {
                Vector3 push = Vector3.zero;
                // Nunca sobrepõe o herói: folga = raio do herói + metade do corpo do pet (empurra suave, não teleporta).
                float heroClear = 0.55f + halfLen * 0.7f;
                Vector3 fromHero = pet.Position - heroFlat;
                float dh = fromHero.magnitude;
                if (dh < heroClear && dh > 1e-4f) push += fromHero / dh * (heroClear - dh) * 4.0f;
                for (int j = 0; j < _pets.Count; j++)
                {
                    if (j == index || PetCompanionExpandedRoster.IsAirborne(_pets[j].Def.Kind)) continue;
                    Vector3 away = pet.Position - _pets[j].Position;
                    away.y = 0f;
                    float d = away.magnitude;
                    if (d < SeparationRadius && d > 1e-4f) push += away / d * (SeparationRadius - d) * 3.0f;
                }
                desiredVel += push;
            }

            // 2b. Contorna obstáculos (paredes, portas, móveis): escolhe um rumo livre para o corpo inteiro à frente,
            // em vez de empurrar a parede e deslizar. Sem restrição (mundo aberto) = comportamento antigo.
            if (walkable != null && desiredVel.sqrMagnitude > 1e-6f)
            {
                float curSpeed = new Vector2(pet.Velocity.x, pet.Velocity.z).magnitude;
                float look = Mathf.Clamp(0.55f + curSpeed * 0.30f, 0.55f, 2.0f);
                float wantMag = desiredVel.magnitude;
                Func<Vector3, float, bool> bodyAt = (q, yaw) => FootprintWalkable(walkable, q, yaw, halfLen);
                float bias = pet.SteerBias;
                Vector3 dir = PickSteerDirection(bodyAt, pet.Position, desiredVel, look, ref bias, out float offDeg);
                bool relaxed = false;
                if (dir == Vector3.zero)
                {
                    // Corpo inteiro não cabe em nenhum rumo (corredor estreito, quina): nunca fica travado — segue devagar
                    // com a restrição só do centro (a máscara já tem 0,35 m de folga) até o corpo voltar a caber.
                    dir = PickSteerDirection((q, yaw) => walkable(q), pet.Position, desiredVel, look, ref bias, out offDeg);
                    relaxed = dir != Vector3.zero;
                }
                pet.SteerBias = bias;
                if (relaxed) wantMag *= 0.55f;
                // Curva fechada = anda mais devagar (freia antes de contornar, acelera ao sair).
                desiredVel = dir * (wantMag * Mathf.Lerp(1f, 0.5f, Mathf.Clamp01(Mathf.Abs(offDeg) / 140f)));
            }

            float accel = desiredVel.magnitude < pet.Velocity.magnitude ? 12f : 18f;
            pet.Velocity = Vector3.MoveTowards(pet.Velocity, desiredVel, accel * dt);
            float speed = new Vector2(pet.Velocity.x, pet.Velocity.z).magnitude;

            // 3. Rotação ANTES do passo (a pegada é testada na orientação real): vira suave para onde anda; parado, olha o herói.
            pet.PrevYaw = pet.Yaw;
            float newYaw = pet.Yaw;
            if (speed > 0.25f)
            {
                float targetYaw = Mathf.Atan2(pet.Velocity.x, pet.Velocity.z) * Mathf.Rad2Deg;
                newYaw = Mathf.SmoothDampAngle(pet.Yaw, targetYaw, ref pet.YawVel, 0.10f, 520f, dt);
            }
            else
            {
                Vector3 look = heroPos - pet.Position;
                look.y = 0f;
                float lookYaw = look.sqrMagnitude > 0.25f ? Mathf.Atan2(look.x, look.z) * Mathf.Rad2Deg : pet.Yaw;
                newYaw = Mathf.SmoothDampAngle(pet.Yaw, lookYaw, ref pet.YawVel, 0.30f, 140f, dt);
            }
            // Girar no lugar encostado na parede não pode enfiar focinho/rabo nela: se a nova orientação não cabe, segura/atenua.
            if (walkable != null && !FootprintWalkable(walkable, pet.Position, newYaw, halfLen))
            {
                float mid = Mathf.LerpAngle(pet.Yaw, newYaw, 0.5f);
                if (FootprintWalkable(walkable, pet.Position, mid, halfLen)) newYaw = mid;
                else { newYaw = pet.Yaw; pet.YawVel = 0f; }
            }
            pet.Yaw = newYaw;

            if (walkable != null)
            {
                float stepYaw = pet.Yaw;
                Func<Vector3, bool> bodyStep = q => FootprintWalkable(walkable, q, stepYaw, halfLen);
                pet.Position = ConstrainPetStep(bodyStep, pet.Position, pet.Velocity * dt, out Vector3 velMask);
                pet.Velocity = Vector3.Scale(pet.Velocity, velMask);
            }
            else
            {
                pet.Position += pet.Velocity * dt;
            }

            // Separação física rígida de pets terrestres contra o Herói e outros pets (nunca entra nas pernas do herói)
            if (!PetCompanionExpandedRoster.IsAirborne(def.Kind))
            {
                float minHeroDist = PlanetDiscover.Core.Navigation.CharacterBodyConflictRules.HeroBodyRadius
                                    + PlanetDiscover.Core.Navigation.CharacterBodyConflictRules.GroundPetBodyRadius;
                Vector3 fromHero = pet.Position - heroFlat;
                fromHero.y = 0f;
                float dh = fromHero.magnitude;
                if (dh < minHeroDist)
                {
                    Vector3 pushDir = dh > 1e-4f ? fromHero / dh : new Vector3(-heroFwd.z, 0f, heroFwd.x);
                    if (pushDir.sqrMagnitude < 1e-4f) pushDir = Vector3.right;
                    float pen = (minHeroDist - dh) + PlanetDiscover.Core.Navigation.CharacterBodyConflictRules.SeparationEpsilon;
                    if (PlanetDiscover.Core.Navigation.CharacterBodyConflictRules.TryPickClearDisplacement(
                            pet.Position.x, pet.Position.z, pushDir.x * pen, pushDir.z * pen,
                            (cx, cz) => walkable == null || walkable(new Vector3(cx, 0f, cz)),
                            out float rx, out float rz))
                    {
                        pet.Position = new Vector3(rx, 0f, rz);
                    }
                }
                float minPetDist = PlanetDiscover.Core.Navigation.CharacterBodyConflictRules.GroundPetBodyRadius * 2f;
                for (int j = 0; j < _pets.Count; j++)
                {
                    if (j == index || PetCompanionExpandedRoster.IsAirborne(_pets[j].Def.Kind)) continue;
                    Vector3 away = pet.Position - _pets[j].Position;
                    away.y = 0f;
                    float dp = away.magnitude;
                    if (dp < minPetDist)
                    {
                        Vector3 pDir = dp > 1e-4f ? away / dp : Vector3.forward;
                        float pen = (minPetDist - dp) * 0.55f + 0.004f;
                        if (PlanetDiscover.Core.Navigation.CharacterBodyConflictRules.TryPickClearDisplacement(
                                pet.Position.x, pet.Position.z, pDir.x * pen, pDir.z * pen,
                                (cx, cz) => walkable == null || walkable(new Vector3(cx, 0f, cz)),
                                out float rx, out float rz))
                        {
                            pet.Position = new Vector3(rx, 0f, rz);
                        }
                    }
                }
            }

            speed = new Vector2(pet.Velocity.x, pet.Velocity.z).magnitude;
            pet.DistanceTravelled += speed * dt;
            float yawRate = Mathf.DeltaAngle(pet.PrevYaw, pet.Yaw) / dt;

            // 4. Altura do chão com gravidade real (pets terrestres caem com aceleração física e sobem degraus suaves)
            float groundY = sampleGroundY(pet.Position);
            if (!pet.HasGroundY || Mathf.Abs(groundY - pet.SmoothedGroundY) > 6.0f)
            {
                pet.SmoothedGroundY = groundY;
                pet.VerticalVelocity = 0f;
            }
            else if (PetCompanionExpandedRoster.IsAirborne(def.Kind))
            {
                pet.SmoothedGroundY = Mathf.MoveTowards(pet.SmoothedGroundY, groundY, 5.5f * dt);
                pet.VerticalVelocity = 0f;
            }
            else if (groundY < pet.SmoothedGroundY - 0.08f)
            {
                pet.VerticalVelocity = Mathf.Max(pet.VerticalVelocity - 24f * dt, -36f);
                pet.SmoothedGroundY += pet.VerticalVelocity * dt;
                if (pet.SmoothedGroundY <= groundY)
                {
                    pet.SmoothedGroundY = groundY;
                    pet.VerticalVelocity = 0f;
                }
            }
            else
            {
                pet.SmoothedGroundY = Mathf.MoveTowards(pet.SmoothedGroundY, groundY, 8.5f * dt);
                pet.VerticalVelocity = 0f;
            }
            pet.HasGroundY = true;

            // 5. Animação / movimento procedural por tipo
            switch (def.Kind)
            {
                case PetMotionKind.QuadrupedAnimated:
                    UpdateQuadruped(pet, speed, dt);
                    break;
                case PetMotionKind.WheeledRover:
                    UpdateRover(pet, speed, dt);
                    break;
                case PetMotionKind.HoverShip:
                    UpdateHoverShip(pet, speed, yawRate, dt);
                    break;
                case PetMotionKind.PbrHover:
                case PetMotionKind.PbrWinged:
                case PetMotionKind.PbrShip:
                    bool animPbrAir = pet.Anim != null && pet.HasAnimatedClips;
                    UpdateHoverShip(pet, speed, yawRate, dt, updateState: !animPbrAir);
                    if (animPbrAir)
                        UpdateAnimatedPbrPet(pet, speed, dt);
                    break;
                case PetMotionKind.PbrGround:
                    bool animPbrGround = pet.Anim != null && pet.HasAnimatedClips;
                    UpdatePbrGround(pet, speed, yawRate, dt, updateState: !animPbrGround);
                    if (animPbrGround)
                        UpdateAnimatedPbrPet(pet, speed, dt);
                    break;
            }

            if (pet.NightLight != null)
            {
                pet.NightLight.enabled = isNight;
                if (isNight && PetCompanionExpandedRoster.IsAirborne(def.Kind))
                    pet.NightLight.intensity = 1.6f + Mathf.Sin(_clock * 6f + pet.Phase) * 0.25f;
            }

            ApplyTransform(pet, dt);
        }

        private void UpdateQuadruped(PetInstance pet, float speed, float dt)
        {
            var def = pet.Def;
            float walkRef = RefSpeed(pet, "Walk", def.WalkAnimRefSpeed), runRef = RefSpeed(pet, "Run", def.RunAnimRefSpeed);
            // troca de marcha medida: só corre quando o Run consegue casar a passada (≥ piso de playback);
            // entre o teto do Walk e o piso do Run entra o blend 1D sincronizado (sem faixa morta patinando)
            float runFrom = walkRef != def.WalkAnimRefSpeed || runRef != def.RunAnimRefSpeed
                ? runRef * PlanetDiscover.Core.Monsters.LocomotionGaitRules.GaitMinPlayback
                : def.RunThreshold;
            var loco = EvaluateLocomotion(speed, runFrom);

            if (loco == PetLocomotionState.Idle)
            {
                pet.IdleTimer += dt;
                if (pet.State == PetLocomotionState.IdleVariation)
                {
                    pet.VariationTimeLeft -= dt;
                    if (pet.VariationTimeLeft <= 0f)
                    {
                        pet.State = PetLocomotionState.Idle;
                        pet.NextIdleVariationAt = pet.IdleTimer + 5f + (float)_rng.NextDouble() * 7f;
                        PlayClip(pet, "Idle", 1f, 0.35f);
                    }
                    return;
                }

                if (pet.State != PetLocomotionState.Idle)
                {
                    pet.State = PetLocomotionState.Idle;
                    pet.IdleTimer = 0f;
                    pet.NextIdleVariationAt = 4f + (float)_rng.NextDouble() * 6f;
                    PlayClip(pet, "Idle", 1f, 0.25f);
                }
                else if (pet.CurrentClip == null)
                {
                    PlayClip(pet, "Idle", 1f, 0f);
                }

                // Variações naturais quando o herói fica parado: farejar o chão, outro idle, comer
                if (pet.IdleTimer >= pet.NextIdleVariationAt)
                {
                    string[] variations = { "Sniff", "Idle2", "Eat" };
                    string pick = variations[_rng.Next(variations.Length)];
                    float len = PlayClip(pet, pick, 1f, 0.3f);
                    if (len > 0f)
                    {
                        pet.State = PetLocomotionState.IdleVariation;
                        pet.VariationTimeLeft = pick == "Eat" ? Mathf.Max(len, 2.5f) : Mathf.Clamp(len * 2f, 2.5f, 6f);
                    }
                    else
                    {
                        pet.NextIdleVariationAt = pet.IdleTimer + 6f;
                    }
                }
                return;
            }

            pet.IdleTimer = 0f;
            pet.State = loco;
            if (loco == PetLocomotionState.Walk && TryPlayWalkRunBlend(pet, speed, walkRef, runRef))
                return;
            if (loco == PetLocomotionState.Walk)
                // passada casada (piso 0,30x): o piso antigo 0,6x/0,75x fazia o cão patinar devagar/no início da corrida
                PlayClip(pet, "Walk", PlanetDiscover.Core.Monsters.LocomotionGaitRules.StrideMatchedPlayback(speed, walkRef), 0.2f);
            else
                PlayClip(pet, "Run", PlanetDiscover.Core.Monsters.LocomotionGaitRules.StrideMatchedPlayback(speed, runRef), 0.2f);
        }

        private void UpdateRover(PetInstance pet, float speed, float dt)
        {
            pet.State = EvaluateLocomotion(speed, pet.Def.RunThreshold);
            // Rodas giram de acordo com a distância percorrida (sem patinar)
            float degrees = (speed * dt / Mathf.Max(0.02f, pet.WheelRadius)) * Mathf.Rad2Deg;
            if (pet.Visual != null && degrees > 0f)
            {
                Vector3 axis = pet.Root.transform.right;
                for (int w = 0; w < pet.Wheels.Count; w++)
                {
                    var wheel = pet.Wheels[w];
                    if (wheel == null || wheel.parent == null) continue;
                    Vector3 center = wheel.parent.TransformPoint(pet.WheelLocalCenters[w]);
                    wheel.RotateAround(center, axis, degrees);
                }
            }
            // Suspensão: inclina para trás ao acelerar
            float accelTilt = Mathf.Clamp(speed * 0.9f, 0f, 6f);
            pet.Pitch = Mathf.Lerp(pet.Pitch, -accelTilt * 0.5f, Mathf.Clamp01(dt * 6f));
        }

        private static bool IsPbrMotionKind(PetMotionKind kind)
        {
            return kind == PetMotionKind.PbrGround
                || kind == PetMotionKind.PbrHover
                || kind == PetMotionKind.PbrWinged
                || kind == PetMotionKind.PbrShip;
        }

        private void UpdateAnimatedPbrPet(PetInstance pet, float speed, float dt)
        {
            if (pet == null || pet.Anim == null) return;
            var def = pet.Def;
            float runThreshold = def.RunThreshold < 20f
                ? def.RunThreshold
                : Mathf.Max(2.8f, def.RunAnimRefSpeed * 0.60f);
            PetLocomotionState loco = speed <= IdleSpeedThreshold
                ? PetLocomotionState.Idle
                : (speed >= runThreshold ? PetLocomotionState.Run : PetLocomotionState.Walk);

            if (loco == PetLocomotionState.Idle)
            {
                pet.IdleTimer += dt;
                if (pet.State == PetLocomotionState.IdleVariation)
                {
                    pet.VariationTimeLeft -= dt;
                    AnimationState activeAction = FindState(pet.Anim, "Action");
                    bool done = pet.VariationTimeLeft <= 0f
                        || activeAction == null
                        || (Application.isPlaying && !pet.Anim.IsPlaying(activeAction.name));
                    if (done)
                    {
                        pet.State = PetLocomotionState.Idle;
                        pet.IdleTimer = 0f;
                        pet.VariationTimeLeft = 0f;
                        pet.NextIdleVariationAt = 6f + (float)_rng.NextDouble() * 6f;
                        PlayClip(pet, "Idle", 1f, 0.25f);
                    }
                    return;
                }

                if (pet.State != PetLocomotionState.Idle)
                {
                    pet.State = PetLocomotionState.Idle;
                    pet.IdleTimer = 0f;
                    pet.VariationTimeLeft = 0f;
                    pet.NextIdleVariationAt = 6f + (float)_rng.NextDouble() * 6f;
                    PlayClip(pet, "Idle", 1f, 0.25f);
                }
                else
                {
                    if (pet.NextIdleVariationAt <= 0f)
                        pet.NextIdleVariationAt = 6f + (float)_rng.NextDouble() * 6f;
                    if (pet.CurrentClip == null)
                        PlayClip(pet, "Idle", 1f, 0f);
                }

                if (pet.IdleTimer >= pet.NextIdleVariationAt)
                {
                    AnimationState actionState = FindState(pet.Anim, "Action");
                    if (actionState != null)
                    {
                        actionState.wrapMode = WrapMode.Once;
                        actionState.time = 0f;
                        actionState.speed = 1f;
                        pet.Anim.CrossFade(actionState.name, 0.2f);
                        pet.CurrentClip = actionState.name;
                        pet.State = PetLocomotionState.IdleVariation;
                        pet.VariationTimeLeft = Mathf.Max(0.25f, actionState.length);
                    }
                    else
                    {
                        pet.IdleTimer = 0f;
                        pet.NextIdleVariationAt = 6f + (float)_rng.NextDouble() * 6f;
                    }
                }
                return;
            }

            pet.IdleTimer = 0f;
            pet.VariationTimeLeft = 0f;
            pet.State = loco;
            if (loco == PetLocomotionState.Walk)
            {
                float walkRef = Mathf.Max(0.5f, def.WalkAnimRefSpeed);
                float wingBoost = def.Kind == PetMotionKind.PbrWinged ? 1.18f : 1.0f;
                float walkRate = Mathf.Clamp((speed / walkRef) * wingBoost, 0.7f, 1.8f);
                PlayClip(pet, "Walk", walkRate, 0.2f);
            }
            else
            {
                float runRef = Mathf.Max(0.5f, def.RunAnimRefSpeed);
                float wingBoost = def.Kind == PetMotionKind.PbrWinged ? 1.12f : 1.0f;
                float runRate = Mathf.Clamp((speed / runRef) * wingBoost, 0.85f, 1.9f);
                PlayClip(pet, "Run", runRate, 0.18f);
            }
        }

        private void UpdateHoverShip(PetInstance pet, float speed, float yawRate, float dt, bool updateState = true)
        {
            if (updateState) pet.State = EvaluateLocomotion(speed, pet.Def.RunThreshold);
            float targetBank = Mathf.Clamp(-yawRate * 0.10f, -28f, 28f);
            float targetPitch = Mathf.Clamp(speed * 1.6f, 0f, 16f);
            pet.Bank = Mathf.Lerp(pet.Bank, targetBank, Mathf.Clamp01(dt * 4f));
            pet.Pitch = Mathf.Lerp(pet.Pitch, targetPitch, Mathf.Clamp01(dt * 4f));
        }

        private void UpdatePbrGround(PetInstance pet, float speed, float yawRate, float dt, bool updateState = true)
        {
            if (updateState) pet.State = EvaluateLocomotion(speed, pet.Def.RunThreshold);
            float targetBank = Mathf.Clamp(-yawRate * 0.06f, -12f, 12f);
            float targetPitch = Mathf.Clamp(speed * 0.8f, 0f, 6f);
            pet.Bank = Mathf.Lerp(pet.Bank, targetBank, Mathf.Clamp01(dt * 6f));
            pet.Pitch = Mathf.Lerp(pet.Pitch, targetPitch, Mathf.Clamp01(dt * 6f));
        }

        private void ApplyTransform(PetInstance pet, float dt)
        {
            if (pet.Root == null) return;
            float y = pet.SmoothedGroundY;
            var t = pet.Root.transform;

            if (pet.Def.Kind == PetMotionKind.HoverShip || pet.Def.Kind == PetMotionKind.PbrShip)
            {
                y += pet.Def.HoverAltitude + Mathf.Sin(_clock * 2.1f + pet.Phase) * 0.12f;
                t.position = new Vector3(pet.Position.x, y, pet.Position.z);
                float wobble = Mathf.Sin(_clock * 3.3f + pet.Phase) * 2.0f;
                t.rotation = Quaternion.Euler(pet.Pitch, pet.Yaw, pet.Bank + wobble);
            }
            else if (pet.Def.Kind == PetMotionKind.PbrHover)
            {
                y += pet.Def.HoverAltitude + Mathf.Sin(_clock * 1.85f + pet.Phase) * 0.18f;
                t.position = new Vector3(pet.Position.x, y, pet.Position.z);
                float sway = Mathf.Sin(_clock * 2.4f + pet.Phase) * 3.2f;
                t.rotation = Quaternion.Euler(pet.Pitch * 0.65f, pet.Yaw, pet.Bank + sway);
            }
            else if (pet.Def.Kind == PetMotionKind.PbrWinged)
            {
                float speed = new Vector2(pet.Velocity.x, pet.Velocity.z).magnitude;
                float flapFreq = speed > 0.4f ? 6.2f : 4.2f;
                y += pet.Def.HoverAltitude + Mathf.Sin(_clock * flapFreq + pet.Phase) * 0.11f;
                t.position = new Vector3(pet.Position.x, y, pet.Position.z);
                float flapWobbleScale = pet.HasAnimatedClips ? 0.35f : 1.0f;
                float bankFlap = Mathf.Sin(_clock * (flapFreq * 0.5f) + pet.Phase) * (4.5f * flapWobbleScale);
                t.rotation = Quaternion.Euler(pet.Pitch * 0.85f, pet.Yaw, pet.Bank + bankFlap);
            }
            else if (pet.Def.Kind == PetMotionKind.PbrGround)
            {
                float speed = new Vector2(pet.Velocity.x, pet.Velocity.z).magnitude;
                float procScale = pet.HasAnimatedClips ? 0.25f : 1.0f;
                float hop = speed > 0.2f
                    ? Mathf.Abs(Mathf.Sin(pet.DistanceTravelled * 5.2f + pet.Phase)) * (pet.Def.TargetHeight * 0.08f * procScale)
                    : 0f;
                float breathe = (!pet.HasAnimatedClips && speed <= 0.2f)
                    ? 1f + Mathf.Sin(_clock * 2.2f + pet.Phase) * 0.015f
                    : 1f;
                t.position = new Vector3(pet.Position.x, y + hop, pet.Position.z);
                float gaitRoll = speed > 0.2f
                    ? Mathf.Sin(pet.DistanceTravelled * 5.2f + pet.Phase) * (3.0f * procScale)
                    : 0f;
                t.rotation = Quaternion.Euler(pet.Pitch * 0.5f, pet.Yaw, pet.Bank + gaitRoll);
                if (pet.Visual != null)
                {
                    Vector3 baseS = pet.Visual.localScale;
                    if (Mathf.Abs(baseS.y) > 1e-4f)
                        t.localScale = pet.HasAnimatedClips ? Vector3.one : new Vector3(1f, breathe, 1f);
                }
            }
            else if (pet.Def.Kind == PetMotionKind.WheeledRover)
            {
                float speed = new Vector2(pet.Velocity.x, pet.Velocity.z).magnitude;
                float bump = speed > 0.2f ? Mathf.Sin(pet.DistanceTravelled * 9f) * 0.012f : 0f;
                t.position = new Vector3(pet.Position.x, y + bump, pet.Position.z);
                t.rotation = Quaternion.Euler(pet.Pitch, pet.Yaw, Mathf.Sin(pet.DistanceTravelled * 5.3f) * (speed > 0.2f ? 1.2f : 0f));
            }
            else
            {
                t.position = new Vector3(pet.Position.x, y, pet.Position.z);
                t.rotation = Quaternion.Euler(0f, pet.Yaw, 0f);
            }
        }

        /// <summary>Faz crossfade para o clipe pelo nome curto; retorna a duração (0 se não existir).</summary>
        private static float PlayClip(PetInstance pet, string shortName, float speed, float fade)
        {
            if (pet.Anim == null) return 0f;
            AnimationState state = FindState(pet.Anim, shortName);
            if (state == null) return 0f;
            state.speed = speed;
            if (pet.CurrentClip != state.name)
            {
                if (fade <= 0f) pet.Anim.Play(state.name);
                else pet.Anim.CrossFade(state.name, fade);
                pet.CurrentClip = state.name;
            }
            return state.length / Mathf.Max(0.05f, speed);
        }

        private const string BlendClipTag = "__walk_run_blend";

        /// <summary>Faixa entre Walk no teto e Run no piso: os dois clips tocando juntos com a MESMA fase.</summary>
        private static bool TryPlayWalkRunBlend(PetInstance pet, float speed, float walkRef, float runRef)
        {
            if (pet.Anim == null) return false;
            var walk = FindState(pet.Anim, "Walk"); var run = FindState(pet.Anim, "Run");
            if (walk == null || run == null) return false;
            if (!PlanetDiscover.Core.Monsters.LocomotionGaitRules.PhaseSyncedWalkRunBlend(speed, walkRef, walk.length, runRef, run.length,
                    out float w, out float pbW, out float pbR))
                return false;
            bool entering = pet.CurrentClip != BlendClipTag;
            float phase = entering && pet.CurrentClip == run.name ? run.normalizedTime : walk.normalizedTime;
            if (entering)
            {
                // continua a fase de quem estava tocando; demais estados somem em 0,2 s
                foreach (AnimationState s in pet.Anim) if (s != walk && s != run) pet.Anim.Blend(s.name, 0f, 0.2f);
                walk.enabled = true; run.enabled = true;
                walk.wrapMode = WrapMode.Loop; run.wrapMode = WrapMode.Loop;
                pet.CurrentClip = BlendClipTag;
            }
            phase -= Mathf.Floor(phase);
            walk.normalizedTime = phase; run.normalizedTime = phase;
            walk.speed = pbW; run.speed = pbR;
            pet.Anim.Blend(walk.name, 1f - w, entering ? 0.2f : 0.05f);
            pet.Anim.Blend(run.name, w, entering ? 0.2f : 0.05f);
            pet.BlendRunWeight = w;
            return true;
        }

        /// <summary>Velocidade do clip a 1,0x: medida (MonsterStrideTable × altura do pet) ou o valor do roster.</summary>
        private static float RefSpeed(PetInstance pet, string shortName, float fallback)
        {
            if (pet.Anim == null) return fallback;
            var st = FindState(pet.Anim, shortName);
            if (st != null && MonsterStrideTable.TryGetNativeSpeed(st.clip, pet.Visual, pet.Def.TargetHeight, out float v)) return v;
            return fallback;
        }

        private static AnimationState FindState(Animation anim, string shortName)
        {
            foreach (AnimationState s in anim)
            {
                if (s == null) continue;
                string n = s.name;
                int bar = n.LastIndexOf('|');
                if (bar >= 0) n = n.Substring(bar + 1);
                if (string.Equals(n, shortName, StringComparison.OrdinalIgnoreCase)) return s;
            }
            return null;
        }

        // ------------------------------------------------------------------
        // Spawn / montagem visual
        // ------------------------------------------------------------------

        private void SpawnAllPets()
        {
            for (int i = 0; i < Roster.Length; i++)
                _pets.Add(CreatePet(Roster[i], i));
        }

        private PetInstance CreatePet(PetDefinition def, int index)
        {
            var pet = new PetInstance { Def = def, Phase = index * 1.37f };
            pet.Root = new GameObject("Pet_" + def.Id);
            pet.Root.transform.SetParent(_root, false);

            GameObject visual;
            var prefab = Resources.Load<GameObject>(def.ModelResourcePath);
            if (prefab != null)
            {
                visual = Instantiate(prefab, pet.Root.transform);
                visual.name = "Visual_" + def.Id;
            }
            else
            {
                visual = GameObject.CreatePrimitive(PetCompanionExpandedRoster.IsAirborne(def.Kind) ? PrimitiveType.Sphere : PrimitiveType.Capsule);
                visual.name = "Visual_" + def.Id + "_Fallback";
                SafeDestroy(visual.GetComponent<Collider>());
                visual.transform.SetParent(pet.Root.transform, false);
            }
            pet.Visual = visual.transform;
            pet.Visual.localPosition = Vector3.zero;
            pet.Visual.localRotation = Quaternion.identity;

            // Pet nunca pode ter colisor físico bloqueando o passo do herói nem interceptando cliques no mundo
            foreach (var col in visual.GetComponentsInChildren<Collider>(true))
                if (col != null) col.enabled = false;

            ApplyAtlasMaterial(visual, def);
            NormalizeVisual(pet);

            pet.Anim = visual.GetComponentInChildren<Animation>(true);
            if (pet.Anim != null)
            {
                pet.Anim.cullingType = AnimationCullingType.AlwaysAnimate;
                pet.Anim.playAutomatically = false;
                foreach (AnimationState s in pet.Anim)
                {
                    string n = s.name;
                    int bar = n.LastIndexOf('|');
                    if (bar >= 0) n = n.Substring(bar + 1);
                    bool loop = n == "Idle" || n == "Walk" || n == "Run" || n == "Sniff" || n == "Idle2";
                    bool isAction = string.Equals(n, "Action", StringComparison.OrdinalIgnoreCase);
                    s.wrapMode = loop ? WrapMode.Loop : (isAction ? WrapMode.Once : WrapMode.ClampForever);
                }
                pet.HasAnimatedClips = pet.Anim.GetClipCount() > 0;
                PlayClip(pet, "Idle", 1f, 0f);
            }

            if (def.Kind == PetMotionKind.WheeledRover)
            {
                SetupRoverWheels(pet);
                pet.NightLight = CreateNightLight(pet, LightType.Spot, new Color(1.0f, 0.95f, 0.82f), 3.2f, 9f,
                                                  new Vector3(0f, def.TargetHeight * 0.55f, 0.35f), Quaternion.Euler(18f, 0f, 0f));
            }
            else if (PetCompanionExpandedRoster.IsAirborne(def.Kind))
            {
                Color lightCol = def.Kind == PetMotionKind.PbrHover || def.Kind == PetMotionKind.PbrWinged
                    ? new Color(0.62f, 0.88f, 1.0f)
                    : new Color(1.0f, 0.78f, 0.25f);
                pet.NightLight = CreateNightLight(pet, LightType.Point, lightCol, 1.6f, 4.5f,
                                                  new Vector3(0f, def.TargetHeight * 0.35f, 0f), Quaternion.identity);
            }

            return pet;
        }

        private static Material GetLitTemplate()
        {
            if (_litTemplate != null) return _litTemplate;
            _litTemplate = Resources.Load<Material>("HD2D_LitTemplate");
            if (_litTemplate == null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                _litTemplate = new Material(shader);
            }
            return _litTemplate;
        }

        /// <summary>Garante o atlas legado (4 iniciais) ou o pacote PBR completo (60 novos T1..T6) em todas as malhas.</summary>
        private static void ApplyAtlasMaterial(GameObject visual, PetDefinition def)
        {
            Material mat = null;
            if (!string.IsNullOrEmpty(def.AtlasResourcePath))
            {
                var atlas = Resources.Load<Texture2D>(def.AtlasResourcePath);
                if (atlas == null) return;
                mat = new Material(GetLitTemplate()) { name = "PetAtlas_" + def.Id };
                mat.SetTexture("_BaseMap", atlas);
                mat.mainTexture = atlas;
                mat.SetColor("_BaseColor", Color.white);
                mat.SetFloat("_Smoothness", def.Smoothness);
                mat.SetFloat("_Metallic", def.Metallic);
            }
            else
            {
                string key = def.Id.StartsWith("pet_", StringComparison.OrdinalIgnoreCase) ? def.Id : "pet_" + def.Id;
                var albedo = Resources.Load<Texture2D>($"Textures/Pets/PBR/{key}_albedo");
                if (albedo == null) return;
                var normal = Resources.Load<Texture2D>($"Textures/Pets/PBR/{key}_normal");
                var metallic = Resources.Load<Texture2D>($"Textures/Pets/PBR/{key}_metallic");
                var emissive = Resources.Load<Texture2D>($"Textures/Pets/PBR/{key}_emissive");

                mat = new Material(GetLitTemplate()) { name = "PetPBR_" + def.Id };
                mat.SetTexture("_BaseMap", albedo);
                mat.mainTexture = albedo;
                mat.SetColor("_BaseColor", Color.white);
                if (normal != null && mat.HasProperty("_BumpMap"))
                {
                    mat.SetTexture("_BumpMap", normal);
                    if (mat.HasProperty("_BumpScale")) mat.SetFloat("_BumpScale", 1.1f);
                    mat.EnableKeyword("_NORMALMAP");
                }
                if (metallic != null && mat.HasProperty("_MetallicGlossMap"))
                {
                    mat.SetTexture("_MetallicGlossMap", metallic);
                    mat.EnableKeyword("_METALLICSPECGLOSSMAP");
                    if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 1.0f);
                    if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 1.0f);
                }
                else
                {
                    mat.SetFloat("_Smoothness", def.Smoothness);
                    mat.SetFloat("_Metallic", def.Metallic);
                }
                if (emissive != null && mat.HasProperty("_EmissionMap"))
                {
                    mat.EnableKeyword("_EMISSION");
                    mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                    mat.SetTexture("_EmissionMap", emissive);
                    if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", new Color(1.35f, 1.35f, 1.35f, 1f));
                }
            }

            foreach (var r in visual.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++) mats[i] = mat;
                r.sharedMaterials = mats;
                r.shadowCastingMode = ShadowCastingMode.On;
                r.receiveShadows = true;
                if (r is SkinnedMeshRenderer smr) smr.updateWhenOffscreen = true;
            }
        }

        /// <summary>Escala para a altura alvo e centraliza (pés no chão, centro XZ na origem do pet).</summary>
        private static void NormalizeVisual(PetInstance pet)
        {
            var renderers = pet.Visual.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0) return;

            var rootT = pet.Root.transform;
            rootT.position = Vector3.zero;
            rootT.rotation = Quaternion.identity;
            rootT.localScale = Vector3.one;

            Bounds b = ComputeBounds(renderers);
            float h = Mathf.Max(0.01f, b.size.y);
            float scale = pet.Def.TargetHeight / h;
            pet.Visual.localScale = pet.Visual.localScale * scale;

            b = ComputeBounds(renderers);
            Vector3 offset = new Vector3(-b.center.x, -b.min.y, -b.center.z);
            pet.Visual.localPosition += offset;
        }

        private static Bounds ComputeBounds(Renderer[] renderers)
        {
            Bounds b = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
            return b;
        }

        private static void SetupRoverWheels(PetInstance pet)
        {
            float radiusSum = 0f;
            foreach (var r in pet.Visual.GetComponentsInChildren<Renderer>(true))
            {
                if (r.gameObject.name.IndexOf("Wheel", StringComparison.OrdinalIgnoreCase) < 0) continue;
                var wt = r.transform;
                if (wt.parent == null) continue;
                pet.Wheels.Add(wt);
                pet.WheelLocalCenters.Add(wt.parent.InverseTransformPoint(r.bounds.center));
                radiusSum += r.bounds.extents.y;
            }
            if (pet.Wheels.Count > 0) pet.WheelRadius = radiusSum / pet.Wheels.Count;
        }

        private static Light CreateNightLight(PetInstance pet, LightType type, Color color, float intensity, float range,
                                              Vector3 localPos, Quaternion localRot)
        {
            var go = new GameObject("PetNightLight");
            go.transform.SetParent(pet.Root.transform, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            var l = go.AddComponent<Light>();
            l.type = type;
            l.color = color;
            l.intensity = intensity;
            l.range = range;
            if (type == LightType.Spot) l.spotAngle = 55f;
            l.shadows = LightShadows.None;
            l.enabled = false;
            return l;
        }

        private static void SafeDestroy(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }
    }
}
