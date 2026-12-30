using System.Collections.Generic;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Dream;
using UnityEngine;

namespace PlanetDiscover.Presentation.Dream
{
    /// <summary>
    /// Pesadelo (7 cristais): Ecos de Malakor — silhuetas de manto vivo da Noite Eterna com meia-máscara dourada de ANU
    /// e olhos carmesins — caçam o Portador. Golpe telegrafado (os olhos acendem), ondas mantidas perto do herói.
    /// </summary>
    public sealed class DreamNightmare
    {
        public const int MaxAlive = 5;
        public const float EchoHp = 175f * PlanetDiscover.Core.Combat.ProgressionBalanceCurve.MonsterHpScaleMultiplier, EchoSpeed = 4.3f, EchoAttackRange = 2.65f, EchoDamage = 14f, EchoWindup = 0.55f / PlanetDiscover.Core.Combat.CombatTuning.BaseAttackSpeedMultiplier, EchoCooldown = 1.5f / PlanetDiscover.Core.Combat.CombatTuning.BaseAttackSpeedMultiplier; // t679u +50%; EchoHp +200% (3x = 525)
        public const float HeroAttackRange = 2.9f, HeroAttackDamage = 26f, HeroAttackCooldown = (2.0f / CombatTuning.BaseAttackSpeedMultiplier) / CombatTuning.PlayerAttackSpeedMultiplier; // t679u +50% base, -25% jogador (1,33 -> 1,78 s)
        public const float WaveInterval = 22f;

        public const string NightmareBossResourcePath = "DreamAssets/dream_nightmare_boss";
        private static GameObject _bossPrefab;
        private static bool _bossPrefabLoaded;

        private sealed class Echo
        {
            public Transform T; public Renderer[] EyeRenderers; public Vector3[] EyeBaseScales; public Material EyeMat;
            public float Hp = EchoHp, AttackCd, Windup = -1f, HitFlash, DeathT = -1f, GroundY;
            public Vector3 Knock;
        }

        private readonly List<Echo> _echoes = new List<Echo>();
        private readonly DreamWorld _world;
        private readonly Transform _parent;
        private Material _cloak, _mask, _eye, _ash;
        private float _waveTimer = 3f, _heroCd;
        private int _spawnCursor;

        public int Alive { get { int n = 0; foreach (var e in _echoes) if (e.DeathT < 0f) n++; return n; } }

        public DreamNightmare(DreamWorld world, Transform parent)
        {
            _world = world; _parent = parent;
            _cloak = DreamMaterials.Surface("EchoCloak", new Color(0.04f, 0.015f, 0.02f), new Color(0.14f, 0.03f, 0.04f), new Color(0.9f, 2.2f, 0.3f), 0.5f, 0.2f, 0.25f, 0.6f);
            _mask = DreamMaterials.Surface("EchoMask", new Color(0.55f, 0.38f, 0.16f), new Color(0.75f, 0.55f, 0.25f), new Color(2.2f, 1.1f, 0.2f), 0.1f, 0.4f, 0.85f);
            _eye = DreamMaterials.Veil("EchoEye", new Color(1.4f, 2.8f, 0.35f, 1f), new Color(2.2f, 3.6f, 0.6f, 1f), 0.9f);
            _ash = DreamMaterials.Mote("EchoAsh", new Color(1.8f, 0.8f, 0.2f, 1f));
        }

        private static GameObject LoadBossPrefab()
        {
            if (_bossPrefabLoaded && _bossPrefab != null) return _bossPrefab;
            _bossPrefabLoaded = true;
            _bossPrefab = Resources.Load<GameObject>(NightmareBossResourcePath);
            return _bossPrefab;
        }

        private Echo Spawn(Vector3 pos)
        {
            var root = new GameObject(DreamLines.EchoName.En.Replace(' ', '_')).transform; root.SetParent(_parent, false); root.position = pos;
            var eyes = new List<Renderer>();
            var eyeBaseScales = new List<Vector3>();

            var prefab = LoadBossPrefab();
            if (prefab != null)
            {
                var inst = Object.Instantiate(prefab, root, false);
                inst.name = "NightmareBoss_Visual";
                inst.transform.localPosition = Vector3.zero;
                inst.transform.localRotation = Quaternion.identity;
                inst.transform.localScale = Vector3.one;

                foreach (var col in inst.GetComponentsInChildren<Collider>(true))
                    DreamWorldBuilder.Kill(col);

                var renderers = inst.GetComponentsInChildren<Renderer>(true);
                for (int ri = 0; ri < renderers.Length; ri++)
                {
                    var r = renderers[ri];
                    if (r == null) continue;
                    string rname = r.name ?? "";
                    bool isEye = rname.IndexOf("Eye", System.StringComparison.OrdinalIgnoreCase) >= 0;
                    if (isEye)
                    {
                        r.sharedMaterial = _eye;
                        eyes.Add(r);
                        eyeBaseScales.Add(r.transform.localScale);
                    }
                    else
                    {
                        var mats = r.sharedMaterials;
                        bool changed = false;
                        if (mats == null || mats.Length == 0)
                        {
                            r.sharedMaterial = rname.IndexOf("Mask", System.StringComparison.OrdinalIgnoreCase) >= 0 ? _mask : _cloak;
                        }
                        else
                        {
                            for (int mi = 0; mi < mats.Length; mi++)
                            {
                                var m = mats[mi];
                                if (m == null || InteractableVisualGuard.IsErrorShader(m.shader))
                                {
                                    mats[mi] = rname.IndexOf("Mask", System.StringComparison.OrdinalIgnoreCase) >= 0 ? _mask : _cloak;
                                    changed = true;
                                }
                                else if (m.name != null && m.name.IndexOf("EyeCore", System.StringComparison.OrdinalIgnoreCase) >= 0)
                                {
                                    mats[mi] = _eye;
                                    changed = true;
                                }
                            }
                            if (changed) r.sharedMaterials = mats;
                        }
                    }
                }
            }
            else
            {
                // Fallback procedural zero-primitivo caso Resources esteja isolado em testes unitários.
                var body = new GameObject("Cloak"); body.transform.SetParent(root, false);
                body.AddComponent<MeshFilter>().sharedMesh = DreamMeshes.Lathe(new List<Vector2>
                {
                    new Vector2(0.9f, 0f), new Vector2(1.1f, 0.3f), new Vector2(0.75f, 1.2f), new Vector2(0.55f, 2.0f), new Vector2(0.62f, 2.35f),
                    new Vector2(0.38f, 2.75f), new Vector2(0.05f, 3.05f)
                }, 18, "EchoCloak", new Color(0.4f, 0.4f, 0.4f), Color.white, 0.25f, Random.Range(0, 99));
                body.AddComponent<MeshRenderer>().sharedMaterial = _cloak;

                var mask = new GameObject("HalfMask"); mask.transform.SetParent(root, false);
                mask.transform.localPosition = new Vector3(0.12f, 2.55f, 0.32f);
                mask.transform.localScale = new Vector3(0.34f, 0.46f, 0.14f);
                mask.AddComponent<MeshFilter>().sharedMesh = DreamMeshes.Crystal(0.9f, 0.55f, 6, 11, "EchoMaskMesh", Color.white);
                mask.AddComponent<MeshRenderer>().sharedMaterial = _mask;

                for (int i = 0; i < 2; i++)
                {
                    var eye = new GameObject(i == 0 ? "NightmareBoss_EyeL" : "NightmareBoss_EyeR");
                    eye.transform.SetParent(root, false);
                    eye.transform.localPosition = new Vector3(i == 0 ? -0.13f : 0.13f, 2.58f, 0.35f);
                    eye.transform.localScale = Vector3.one * 0.11f;
                    eye.AddComponent<MeshFilter>().sharedMesh = DreamMeshes.Crystal(1.0f, 0.7f, 6, 21 + i, "EchoEyeMesh", Color.white);
                    var r = eye.AddComponent<MeshRenderer>(); r.sharedMaterial = _eye;
                    eyes.Add(r);
                    eyeBaseScales.Add(eye.transform.localScale);
                }
            }

            var ps = new GameObject("Ash").AddComponent<ParticleSystem>(); ps.transform.SetParent(root, false); ps.transform.localPosition = new Vector3(0, 0.6f, 0);
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main; main.startLifetime = 1.6f; main.startSpeed = 0.4f; main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.22f); main.maxParticles = 60;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = ps.emission; em.rateOverTime = 22f;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = 0.8f;
            var vel = ps.velocityOverLifetime; vel.enabled = true; vel.y = new ParticleSystem.MinMaxCurve(1.2f);
            ps.GetComponent<ParticleSystemRenderer>().sharedMaterial = _ash;
            ps.Play();
            var e = new Echo { T = root, EyeRenderers = eyes.ToArray(), EyeBaseScales = eyeBaseScales.ToArray(), EyeMat = _eye, GroundY = pos.y };
            _echoes.Add(e);
            return e;
        }

        /// <summary>Atualiza os ecos. Retorna o dano recebido pelo herói neste frame.</summary>
        public float Tick(float dt, Vector3 heroPos, bool heroAlive, System.Func<Vector3, float?> groundAt, out bool heroAttackedNow, bool attackPressed, Vector3 heroForward)
        {
            heroAttackedNow = false;
            float damageToHero = 0f;
            // ondas mantidas perto do herói (nunca mais de MaxAlive)
            _waveTimer -= dt;
            if (_waveTimer <= 0f && heroAlive)
            {
                _waveTimer = WaveInterval;
                int want = Mathf.Min(MaxAlive, Alive + 3) - Alive;
                for (int i = 0; i < want; i++)
                {
                    float a = (_spawnCursor++ * 2.39996f);
                    var p = heroPos + new Vector3(Mathf.Cos(a) * 16f, 4f, Mathf.Sin(a) * 16f);
                    float? g = groundAt(p);
                    if (!g.HasValue && _world.EchoSpawns.Count > 0)
                    {
                        // sem chão perto: nasce no ponto de eco mais próximo
                        Vector3 best = _world.EchoSpawns[0]; float bd = float.MaxValue;
                        foreach (var s in _world.EchoSpawns) { float d = (s - heroPos).sqrMagnitude; if (d < bd) { bd = d; best = s; } }
                        p = best + new Vector3(Mathf.Cos(a) * 3f, 3f, Mathf.Sin(a) * 3f); g = groundAt(p);
                    }
                    if (g.HasValue) Spawn(new Vector3(p.x, g.Value, p.z));
                }
            }

            _heroCd -= dt;
            if (attackPressed && heroAlive && _heroCd <= 0f)
            {
                _heroCd = HeroAttackCooldown; heroAttackedNow = true;
                var dreamJackpot = FindActiveJackpot();
                if (dreamJackpot != null && dreamJackpot.IsTargetable)
                {
                    Vector3 toJ = dreamJackpot.WorldPosition - heroPos;
                    toJ.y = 0f;
                    Vector3 fwdJ = heroForward;
                    fwdJ.y = 0f;
                    if (fwdJ.sqrMagnitude < 0.001f) fwdJ = Vector3.forward;
                    if (toJ.magnitude <= HeroAttackRange + 1.2f
                        && (toJ.sqrMagnitude <= 0.01f || Vector3.Angle(fwdJ.normalized, toJ.normalized) <= 65f)
                        && AutoAttackToggleRules.HasVerticalDeltaOk(heroPos.y, dreamJackpot.WorldPosition.y)
                        && CombatLineOfSightAndDetour.HasCombatLineOfSight(heroPos, dreamJackpot.WorldPosition, null, dreamJackpot.transform))
                    {
                        int dealt = dreamJackpot.ApplyDamage(Mathf.RoundToInt(HeroAttackDamage), false);
                        if (dealt > 0)
                            FloatingDamageNumberSystem.Spawn(dreamJackpot.WorldPosition + Vector3.up * 1.45f, dealt, DamagePopupKind.Physical);
                    }
                }
                foreach (var e in _echoes)
                {
                    if (e.DeathT >= 0f) continue;
                    var to = e.T.position - heroPos; to.y = 0f;
                    if (to.magnitude > HeroAttackRange) continue;
                    if (to.sqrMagnitude > 0.01f && Vector3.Angle(heroForward, to) > 65f) continue;
                    if (!AutoAttackToggleRules.HasVerticalDeltaOk(heroPos.y, e.T.position.y)) continue;
                    if (!CombatLineOfSightAndDetour.HasCombatLineOfSight(heroPos, e.T.position, null, e.T)) continue;
                    e.Hp -= HeroAttackDamage; e.HitFlash = 0.18f; e.Knock = to.normalized * 6f; e.Windup = -1f;
                    if (e.Hp <= 0f) e.DeathT = 0f;
                }
            }

            for (int i = _echoes.Count - 1; i >= 0; i--)
            {
                var e = _echoes[i];
                if (e.T == null) { _echoes.RemoveAt(i); continue; }
                if (e.DeathT >= 0f)
                {
                    e.DeathT += dt;
                    float k = Mathf.Clamp01(e.DeathT / 0.8f);
                    e.T.localScale = new Vector3(1f + k * 0.6f, 1f - k, 1f + k * 0.6f);
                    if (k >= 1f) { DreamWorldBuilder.Kill(e.T.gameObject); _echoes.RemoveAt(i); }
                    continue;
                }
                var to = heroPos - e.T.position; float y = to.y; to.y = 0f; float d = to.magnitude;
                Vector3 dir = d > 0.01f ? to / d : e.T.forward;
                if (e.Knock.sqrMagnitude > 0.01f)
                {
                    Vector3 knockNext = e.T.position + e.Knock * dt;
                    float? kg = groundAt != null ? groundAt(knockNext + Vector3.up * 2f) : null;
                    if (kg.HasValue && Mathf.Abs(kg.Value - e.GroundY) < 1.6f)
                    {
                        knockNext.y = kg.Value;
                        e.GroundY = kg.Value;
                        e.T.position = knockNext;
                    }
                    else
                    {
                        e.Knock = Vector3.zero;
                    }
                    e.Knock = Vector3.MoveTowards(e.Knock, Vector3.zero, 24f * dt);
                }
                e.AttackCd -= dt;
                if (e.Windup >= 0f)
                {
                    e.Windup += dt;
                    if (e.Windup >= EchoWindup)
                    {
                        e.Windup = -1f; e.AttackCd = EchoCooldown;
                        if (heroAlive && d <= EchoAttackRange + 0.6f && Mathf.Abs(y) < 2.5f) damageToHero += EchoDamage;
                    }
                }
                else if (heroAlive && d <= EchoAttackRange && e.AttackCd <= 0f) e.Windup = 0f;
                else if (heroAlive && d > EchoAttackRange * 0.85f && d < 60f)
                {
                    var next = e.T.position + dir * EchoSpeed * dt;
                    float? g = groundAt(next + Vector3.up * 2f);
                    if (g.HasValue && Mathf.Abs(g.Value - e.GroundY) < 1.6f) { next.y = g.Value; e.GroundY = g.Value; e.T.position = next; }
                }
                else if (heroAlive && d < EchoAttackRange * 0.68f)
                {
                    var next = e.T.position - dir * (EchoSpeed * 0.45f * dt);
                    float? g = groundAt(next + Vector3.up * 2f);
                    if (g.HasValue && Mathf.Abs(g.Value - e.GroundY) < 1.6f) { next.y = g.Value; e.GroundY = g.Value; e.T.position = next; }
                }
                // flutua levemente e encara o herói
                if (dir.sqrMagnitude > 0.01f) e.T.rotation = Quaternion.Slerp(e.T.rotation, Quaternion.LookRotation(dir), 8f * dt);
                var bodyPos = e.T.position; bodyPos.y = e.GroundY + 0.15f + Mathf.Sin(Time.time * 2.2f + i) * 0.12f; e.T.position = bodyPos;
                float eyeMul = e.Windup >= 0f ? 1.0f + 1.15f * (e.Windup / EchoWindup) : 1.0f;
                if (e.EyeRenderers != null)
                {
                    for (int ei = 0; ei < e.EyeRenderers.Length; ei++)
                    {
                        var er = e.EyeRenderers[ei];
                        if (er == null) continue;
                        Vector3 baseScale = (e.EyeBaseScales != null && ei < e.EyeBaseScales.Length) ? e.EyeBaseScales[ei] : Vector3.one;
                        er.transform.localScale = baseScale * eyeMul;
                    }
                }
                if (e.HitFlash > 0f) { e.HitFlash -= dt; e.T.localScale = Vector3.one * (1f + e.HitFlash); } else e.T.localScale = Vector3.one;
            }
            return damageToHero;
        }

        /// <summary>Coleta posições dos ecos vivos (usado pelo minimapa oficial do Mundo dos Sonhos).</summary>
        public void CollectAlivePositions(List<Vector3> into)
        {
            if (into == null) return;
            for (int i = 0; i < _echoes.Count; i++)
            {
                var e = _echoes[i];
                if (e != null && e.T != null && e.DeathT < 0f)
                    into.Add(e.T.position);
            }
        }

        /// <summary>Coleta (Transform, Position) dos ecos vivos diretamente sem re-busca por proximidade.</summary>
        public void CollectAliveEchoes(List<(Transform Transform, Vector3 Position)> into)
        {
            if (into == null) return;
            for (int i = 0; i < _echoes.Count; i++)
            {
                var e = _echoes[i];
                if (e != null && e.T != null && e.DeathT < 0f)
                    into.Add((e.T, e.T.position));
            }
        }

        /// <summary>Consome o cooldown de ataque básico para disparos à distância no Mundo dos Sonhos.</summary>
        public bool TryConsumeHeroAttackCooldown(bool heroAlive)
        {
            if (!heroAlive || _heroCd > 0f) return false;
            _heroCd = HeroAttackCooldown;
            return true;
        }

        /// <summary>Aplica dano contínuo (DoT) sobre um Eco sem empurrão nem interrupção de golpe.</summary>
        public bool ApplyDotDamage(Transform targetEcho, float damage)
        {
            return ApplyRangedHeroHit(targetEcho, targetEcho != null ? targetEcho.position : Vector3.zero, damage, applyKnockbackAndInterrupt: false);
        }

        /// <summary>Aplica impacto de projétil de arma à distância (Flecha, Plasma, Bola Arcana) sobre um Eco específico.</summary>
        public bool ApplyRangedHeroHit(Transform targetEcho, Vector3 fromPos, float damage = HeroAttackDamage, bool applyKnockbackAndInterrupt = true)
        {
            if (targetEcho == null) return false;
            for (int i = 0; i < _echoes.Count; i++)
            {
                var e = _echoes[i];
                if (e == null || e.T != targetEcho || e.DeathT >= 0f) continue;
                e.Hp -= Mathf.Max(1f, damage);
                e.HitFlash = 0.20f;
                if (applyKnockbackAndInterrupt)
                {
                    Vector3 to = e.T.position - fromPos;
                    to.y = 0f;
                    e.Knock = (to.sqrMagnitude > 0.01f ? to.normalized : Vector3.forward) * 5.5f;
                    e.Windup = -1f;
                }
                if (e.Hp <= 0f) e.DeathT = 0f;
                return true;
            }
            return false;
        }

        /// <summary>
        /// Coletor Dourado (Jackpot) no Mundo dos Sonhos: dispara à distância acertam-no se ele estiver no alcance da arma
        /// e no cone frontal da mira (mesmo dano do disparo). Retorna true se causou dano.
        /// </summary>
        public bool TryHitJackpotRanged(Vector3 fromPos, Vector3 forward, float reachMeters, float damage, float maxAngleDeg = 65f)
        {
            var jackpot = FindActiveJackpot();
            if (jackpot == null || !jackpot.IsTargetable) return false;
            Vector3 to = jackpot.WorldPosition - fromPos;
            to.y = 0f;
            float d = to.magnitude;
            if (d > reachMeters + PlanetDiscover.Core.Monsters.JackpotGoblinRules.CollisionRadiusMeters) return false;
            if (!AutoAttackToggleRules.HasVerticalDeltaOk(fromPos.y, jackpot.WorldPosition.y)) return false;
            Vector3 fwd = forward; fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.001f) fwd = Vector3.forward;
            if (d > 0.05f && Vector3.Angle(fwd.normalized, to / d) > maxAngleDeg) return false;
            if (!CombatLineOfSightAndDetour.HasCombatLineOfSight(fromPos, jackpot.WorldPosition, null, jackpot.transform)) return false;
            return jackpot.ApplyDamage(Mathf.Max(1, Mathf.RoundToInt(damage)), false) > 0;
        }

        /// <summary>Localiza o Eco vivo mais próximo dentro do cone frontal até o alcance real da arma de longo alcance.</summary>
        public Transform FindBestAliveEchoInCone(Vector3 fromPos, Vector3 forward, float maxRange, float maxAngleDeg = 55f)
        {
            Transform best = null;
            float bestDist = maxRange;
            Vector3 fwd = forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.001f) fwd = Vector3.forward;
            fwd.Normalize();

            for (int i = 0; i < _echoes.Count; i++)
            {
                var e = _echoes[i];
                if (e == null || e.T == null || e.DeathT >= 0f) continue;
                if (!AutoAttackToggleRules.HasVerticalDeltaOk(fromPos.y, e.T.position.y)) continue;
                Vector3 to = e.T.position - fromPos;
                to.y = 0f;
                float d = to.magnitude;
                if (d > bestDist) continue;
                if (d > 0.05f && Vector3.Angle(fwd, to / d) > maxAngleDeg) continue;
                if (!CombatLineOfSightAndDetour.HasCombatLineOfSight(fromPos, e.T.position, null, e.T)) continue;
                bestDist = d;
                best = e.T;
            }
            return best;
        }

        /// <summary>Aplica dano de habilidades da barra 1-8 aos ecos de Pesadelo dentro do alcance.</summary>
        public int ApplySkillStrike(Vector3 heroPos, Vector3 heroForward, float range, float damage, float maxAngleDeg = 120f)
        {
            int hits = 0;
            for (int i = 0; i < _echoes.Count; i++)
            {
                var e = _echoes[i];
                if (e == null || e.T == null || e.DeathT >= 0f) continue;
                var to = e.T.position - heroPos;
                to.y = 0f;
                if (to.magnitude > range) continue;
                if (maxAngleDeg < 179f && to.sqrMagnitude > 0.01f && Vector3.Angle(heroForward, to) > maxAngleDeg) continue;
                if (!AutoAttackToggleRules.HasVerticalDeltaOk(heroPos.y, e.T.position.y)) continue;
                if (!CombatLineOfSightAndDetour.HasCombatLineOfSight(heroPos, e.T.position, null, e.T)) continue;
                e.Hp -= damage;
                e.HitFlash = 0.22f;
                e.Knock = (to.sqrMagnitude > 0.01f ? to.normalized : heroForward) * 7.5f;
                e.Windup = -1f;
                if (e.Hp <= 0f) e.DeathT = 0f;
                hits++;
            }
            // Coletor Dourado (Jackpot): habilidades da barra 1-8 também o atingem dentro do mesmo alcance/cone, com LoS/vertical e mesmo dano.
            var skillJackpot = FindActiveJackpot();
            if (skillJackpot != null && skillJackpot.IsTargetable)
            {
                var toJ = skillJackpot.WorldPosition - heroPos;
                toJ.y = 0f;
                bool inRange = toJ.magnitude <= range + PlanetDiscover.Core.Monsters.JackpotGoblinRules.CollisionRadiusMeters;
                bool inCone = !(maxAngleDeg < 179f && toJ.sqrMagnitude > 0.01f && Vector3.Angle(heroForward, toJ) > maxAngleDeg);
                if (inRange && inCone
                    && AutoAttackToggleRules.HasVerticalDeltaOk(heroPos.y, skillJackpot.WorldPosition.y)
                    && CombatLineOfSightAndDetour.HasCombatLineOfSight(heroPos, skillJackpot.WorldPosition, null, skillJackpot.transform)
                    && skillJackpot.ApplyDamage(Mathf.Max(1, Mathf.RoundToInt(damage)), false) > 0)
                    hits++;
            }
            return hits;
        }

        /// <summary>Encontra o eco vivo mais próximo dentro do raio informado e do desnível vertical permitido (para skills 1-8 e buscas curtas).</summary>
        public Transform FindNearestAliveEcho(Vector3 fromPos, float maxDist)
        {
            Transform best = null;
            float bestSq = maxDist * maxDist;
            for (int i = 0; i < _echoes.Count; i++)
            {
                var e = _echoes[i];
                if (e == null || e.T == null || !e.T.gameObject.activeInHierarchy || e.DeathT >= 0f) continue;
                if (!AutoAttackToggleRules.HasVerticalDeltaOk(fromPos.y, e.T.position.y)) continue;
                Vector3 d = e.T.position - fromPos;
                d.y = 0f;
                float sq = d.sqrMagnitude;
                if (sq < bestSq) { bestSq = sq; best = e.T; }
            }
            return best;
        }

        /// <summary>
        /// Seleciona o eco vivo mais próximo elegível para Ataque Automático dentro de <paramref name="maxDist"/>,
        /// exigindo desnível vertical válido, predicado opcional e linha de visão livre contra paredes/pilares.
        /// Candidato bloqueado cai naturalmente para o próximo mais próximo válido.
        /// </summary>
        public Transform FindBestAutoAttackEcho(Vector3 fromPos, float maxDist, Transform heroTransform, System.Func<Transform, bool> isValid = null)
        {
            Transform best = null;
            float bestSq = maxDist * maxDist;
            for (int i = 0; i < _echoes.Count; i++)
            {
                var e = _echoes[i];
                if (e == null || e.T == null || !e.T.gameObject.activeInHierarchy || e.DeathT >= 0f) continue;
                if (!AutoAttackToggleRules.HasVerticalDeltaOk(fromPos.y, e.T.position.y)) continue;
                if (isValid != null && !isValid(e.T)) continue;
                Vector3 d = e.T.position - fromPos;
                d.y = 0f;
                float sq = d.sqrMagnitude;
                if (sq >= bestSq) continue;
                if (!CombatLineOfSightAndDetour.HasCombatLineOfSight(fromPos, e.T.position, heroTransform, e.T)) continue;
                bestSq = sq;
                best = e.T;
            }
            return best;
        }

        private PlanetDiscover.Presentation.Monsters.JackpotGoblinRuntimeActor FindActiveJackpot()
        {
            if (_parent != null && _parent.gameObject.scene.IsValid())
                return PlanetDiscover.Presentation.Monsters.JackpotGoblinRuntimeActor.ActiveInScene(_parent.gameObject.scene);
            return PlanetDiscover.Presentation.Monsters.JackpotGoblinRuntimeActor.ActiveAny();
        }

        /// <summary>Retorna o eco vivo sob o raio do cursor (clique esquerdo ou direito sobre o monstro).</summary>
        public Transform FindEchoNearRay(Ray ray, float hitRadius = 1.45f)
        {
            Transform best = null;
            float bestDistAlong = float.MaxValue;
            for (int i = 0; i < _echoes.Count; i++)
            {
                var e = _echoes[i];
                if (e == null || e.T == null || e.DeathT >= 0f) continue;
                Vector3 center = e.T.position + Vector3.up * 1.4f;
                Vector3 toCenter = center - ray.origin;
                float along = Vector3.Dot(toCenter, ray.direction);
                if (along < 0f || along > 80f) continue;
                Vector3 closest = ray.origin + ray.direction * along;
                if ((closest - center).sqrMagnitude <= hitRadius * hitRadius && along < bestDistAlong)
                {
                    bestDistAlong = along;
                    best = e.T;
                }
            }
            return best;
        }

        /// <summary>Verifica se um Transform pertence a um eco vivo do Pesadelo.</summary>
        public bool IsEchoAlive(Transform t)
        {
            if (t == null) return false;
            for (int i = 0; i < _echoes.Count; i++)
            {
                var e = _echoes[i];
                if (e != null && e.T == t && e.DeathT < 0f) return true;
            }
            return false;
        }

        /// <summary>Retorna a fração de vida (0..1) de um eco vivo do Pesadelo para o marcador AAA de alvo selecionado.</summary>
        public bool TryGetEchoHp01(Transform t, out float hp01)
        {
            hp01 = 0f;
            if (t == null) return false;
            for (int i = 0; i < _echoes.Count; i++)
            {
                var e = _echoes[i];
                if (e != null && e.T == t && e.DeathT < 0f)
                {
                    hp01 = Mathf.Clamp01(e.Hp / Mathf.Max(1f, EchoHp));
                    return true;
                }
            }
            return false;
        }

        /// <summary>Para capturas/testes: posiciona ecos imediatamente.</summary>
        public void SpawnAt(Vector3 p) => Spawn(p);

        public void Clear()
        {
            foreach (var e in _echoes) if (e.T != null) DreamWorldBuilder.Kill(e.T.gameObject);
            _echoes.Clear();
        }
    }
}
