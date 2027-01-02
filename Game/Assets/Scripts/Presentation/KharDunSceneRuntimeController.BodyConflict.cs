using System.Collections.Generic;
using PlanetDiscover.Core.Navigation;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Conflito físico sólido entre personagens em Khar-Dûn (Cenários A, B e C):
    /// garante que Herói, Valerius Korr, 3º membro da party, NPCs (Anão Koor, mineradores, sucateiros, Valerius meditando)
    /// e inimigos vivos NUNCA entrem no corpo uns dos outros — com deslize suave pelo ombro, desvio angular em pilares/escadas
    /// e passe duro pós-movimento em LateUpdate.
    /// </summary>
    public sealed partial class KharDunSceneRuntimeController
    {
        private const float SolidBodyYBandMeters = 2.2f;
        private const float ArmoredActorBodyHeight = 2.00f;
        private const float MaxActorBodyHeight = 4.50f;
        private const float DescentBaseClampSlackMeters = 0.08f;

        private readonly List<Transform> _worldNpcActors = new List<Transform>(16);
        private readonly List<SolidBodyCircle> _bodyConflictScratch = new List<SolidBodyCircle>(32);
        private readonly List<WorldBodyHandle> _bodyHandleScratch = new List<WorldBodyHandle>(32);

        private static bool IsFiniteFloat(float v) => !float.IsNaN(v) && !float.IsInfinity(v);

        private static bool IsWithinSolidBodyYBand(float bodyY, float refY, bool hasRefY)
        {
            if (!hasRefY) return true;
            if (!IsFiniteFloat(bodyY)) return false;
            return Mathf.Abs(bodyY - refY) <= SolidBodyYBandMeters;
        }

        private float ResolveActorFootAndJumpOffset(Transform actor)
        {
            if (actor == null) return 0f;
            if (actor == _heroActor) return _heroFootOffsetY + _heroJumpOffsetY;
            if (actor == _extraAllyActor) return _extraAllyFootOffsetY;
            if (actor == _partnerActor) return _partnerFootOffsetY;
            return 0f;
        }

        private static float ResolveActorBodyHeight(Transform actor, float radius)
        {
            if (actor == null) return CharacterCollisionSweep.DefaultHeight;
            if (radius > CharacterBodyConflictRules.ArmoredCompanionBodyRadius + 0.05f)
                return Mathf.Clamp(radius * 3.2f, ArmoredActorBodyHeight, MaxActorBodyHeight);
            if (radius >= CharacterBodyConflictRules.ArmoredCompanionBodyRadius - 0.005f)
                return Mathf.Max(CharacterCollisionSweep.DefaultHeight, ArmoredActorBodyHeight);
            return CharacterCollisionSweep.DefaultHeight;
        }

        /// <summary>
        /// Resolve o Y base da cápsula para varreduras de conflito/passo usando <see cref="HeroRuntimeSpawnAndLocomotion.SampleGroundY"/>
        /// (que rejeita topos de props sólidos): acompanha descidas reais mesmo maiores que 0,65 m e impede a cápsula
        /// de permanecer artificialmente elevada sobre obstáculos baixos.
        /// </summary>
        private float ResolveBodyConflictSweepGroundY(
            Vector3 toPos,
            float toGridY,
            float currentFeetY,
            Transform movingActor,
            out float toGroundY)
        {
            bool hasCurrent = IsFiniteFloat(currentFeetY);
            bool hasToGrid = IsFiniteFloat(toGridY);
            float fallbackGridY = hasToGrid ? toGridY : (hasCurrent ? currentFeetY : 0f);

            Transform ignoreOther = movingActor == _heroActor ? _partnerActor : _heroActor;
            float sampledToY = HeroRuntimeSpawnAndLocomotion.SampleGroundY(
                new Vector3(toPos.x, fallbackGridY, toPos.z),
                fallbackGridY,
                movingActor,
                ignoreOther,
                ExplorationMaxStepUpMeters,
                hasCurrent ? currentFeetY : fallbackGridY);
            toGroundY = IsFiniteFloat(sampledToY) ? sampledToY : fallbackGridY;

            if (!hasCurrent)
                return toGroundY;

            return Mathf.Min(currentFeetY, toGroundY);
        }

        private void RegisterWorldNpcActor(Transform actor)
        {
            if (actor == null) return;
            for (int i = 0; i < _worldNpcActors.Count; i++)
            {
                if (_worldNpcActors[i] == actor) return;
            }
            _worldNpcActors.Add(actor);
        }

        private float ResolveActorBodyRadius(Transform actor)
        {
            if (actor == null) return CharacterBodyConflictRules.HeroBodyRadius;
            if (actor == _heroActor) return CharacterBodyConflictRules.HeroBodyRadius;
            if (actor == _partnerActor || actor == _extraAllyActor)
                return WorldCharacterBodyConflictResolver.ResolveCompanionRadius(actor);
            return CharacterBodyConflictRules.NpcBodyRadius;
        }

        private bool IsActorAliveForBodyConflict(Transform actor)
        {
            if (actor == null || !actor.gameObject.activeInHierarchy) return false;
            if (actor == _heroActor)
                return _heroAnim == null || !_heroAnim.IsDead;
            if (actor == _partnerActor)
            {
                if (_partnerAnim != null && _partnerAnim.IsDead) return false;
                var pu = GetActiveUnitForActor(_partnerActor)
                    ?? (Session?.PlayerSquad != null && Session.PlayerSquad.Count > 1 ? Session.PlayerSquad[1] : null);
                return pu == null || (!pu.IsDowned && pu.CurrentHp > 0);
            }
            if (actor == _extraAllyActor)
            {
                if (_extraAllyAnim != null && _extraAllyAnim.IsDead) return false;
                var eu = ExtraAllyUnit;
                return eu == null || (!eu.IsDowned && eu.CurrentHp > 0);
            }
            return true;
        }

        /// <summary>Coleta todos os corpos sólidos de personagens ativos em volta de <paramref name="movingActor"/> (zero-GC).</summary>
        private void CollectSolidBodiesFor(Transform movingActor, Vector3 nearPos, List<SolidBodyCircle> dst, bool includeEnemies)
        {
            dst.Clear();

            bool hasRefY = IsFiniteFloat(nearPos.y);
            float refY = nearPos.y;
            if (!hasRefY && movingActor != null && IsFiniteFloat(movingActor.position.y))
            {
                refY = movingActor.position.y;
                hasRefY = true;
            }

            if (_heroActor != null && _heroActor != movingActor && IsActorAliveForBodyConflict(_heroActor))
            {
                Vector3 hp = _heroActor.position;
                if (IsWithinSolidBodyYBand(hp.y, refY, hasRefY))
                    dst.Add(new SolidBodyCircle(hp.x, hp.z, CharacterBodyConflictRules.HeroBodyRadius, movable: true, weight: 1.35f));
            }
            if (_partnerActor != null && _partnerActor != movingActor && IsActorAliveForBodyConflict(_partnerActor))
            {
                Vector3 pp = _partnerActor.position;
                if (IsWithinSolidBodyYBand(pp.y, refY, hasRefY))
                    dst.Add(new SolidBodyCircle(pp.x, pp.z, WorldCharacterBodyConflictResolver.ResolveCompanionRadius(_partnerActor), movable: true, weight: 1.0f));
            }
            if (_extraAllyActor != null && _extraAllyActor != movingActor && IsActorAliveForBodyConflict(_extraAllyActor))
            {
                Vector3 ep = _extraAllyActor.position;
                if (IsWithinSolidBodyYBand(ep.y, refY, hasRefY))
                    dst.Add(new SolidBodyCircle(ep.x, ep.z, WorldCharacterBodyConflictResolver.ResolveCompanionRadius(_extraAllyActor), movable: true, weight: 1.0f));
            }

            AppendWorldNpcSolidBodies(movingActor, dst, refY, hasRefY);

            if (includeEnemies && _worldCombat != null)
            {
                Vector3 enemyNearPos = hasRefY ? new Vector3(nearPos.x, refY, nearPos.z) : nearPos;
                _worldCombat.AppendLivingEnemyBodies(dst, enemyNearPos, maxDistMeters: 12f);
            }
        }

        private void AppendWorldNpcSolidBodies(Transform excludeActor, List<SolidBodyCircle> dst)
        {
            AppendWorldNpcSolidBodies(excludeActor, dst, float.NaN, hasRefY: false);
        }

        private void AppendWorldNpcSolidBodies(Transform excludeActor, List<SolidBodyCircle> dst, float refY, bool hasRefY)
        {
            Transform medMentor = _meditationHill != null ? _meditationHill.Mentor : null;
            if (IsDistinctActiveNpc(medMentor, excludeActor))
            {
                Vector3 mp = medMentor.position;
                if (IsWithinSolidBodyYBand(mp.y, refY, hasRefY))
                    dst.Add(new SolidBodyCircle(mp.x, mp.z, CharacterBodyConflictRules.ArmoredCompanionBodyRadius, movable: false, weight: 0f));
            }
            if (IsDistinctActiveNpc(_cenarioAReturnDwarfActor, excludeActor) && _cenarioAReturnDwarfActor != medMentor)
            {
                Vector3 dp = _cenarioAReturnDwarfActor.position;
                if (IsWithinSolidBodyYBand(dp.y, refY, hasRefY))
                    dst.Add(new SolidBodyCircle(dp.x, dp.z, CharacterBodyConflictRules.NpcBodyRadius, movable: false, weight: 0f));
            }
            for (int i = 0; i < _worldNpcActors.Count; i++)
            {
                var npc = _worldNpcActors[i];
                if (!IsDistinctActiveNpc(npc, excludeActor) || npc == medMentor || npc == _cenarioAReturnDwarfActor) continue;
                Vector3 np = npc.position;
                if (IsWithinSolidBodyYBand(np.y, refY, hasRefY))
                    dst.Add(new SolidBodyCircle(np.x, np.z, CharacterBodyConflictRules.NpcBodyRadius, movable: false, weight: 0f));
            }
        }

        private bool IsDistinctActiveNpc(Transform t, Transform excludeActor)
        {
            if (t == null || !t.gameObject.activeInHierarchy) return false;
            if (t == excludeActor || t == _heroActor || t == _partnerActor || t == _extraAllyActor) return false;
            return true;
        }

        /// <summary>True se mover o herói de <paramref name="from"/> para <paramref name="to"/> penetra um companheiro ou NPC.</summary>
        public bool IsHeroMoveBlockedByFriendlyOrNpcBody(Vector3 from, Vector3 to)
        {
            CollectSolidBodiesFor(_heroActor, from, _bodyConflictScratch, includeEnemies: false);
            return WorldCharacterBodyConflictResolver.IsStepBlockedByBodies(
                from, to, CharacterBodyConflictRules.HeroBodyRadius, _bodyConflictScratch);
        }

        /// <summary>Desliza o vetor de movimento do herói suavemente pela tangente de companheiros, NPCs e monstros.</summary>
        private Vector3 SlideHeroDeltaAroundSolidBodies(Vector3 from, Vector3 delta)
        {
            if (delta.sqrMagnitude < 1e-8f) return delta;
            CollectSolidBodiesFor(_heroActor, from, _bodyConflictScratch, includeEnemies: true);
            if (_bodyConflictScratch.Count == 0) return delta;
            Vector3 desired = from + delta;
            Vector3 slid = WorldCharacterBodyConflictResolver.SlideStepAroundBodies(
                from, desired, CharacterBodyConflictRules.HeroBodyRadius, _bodyConflictScratch, out bool contacted);
            return contacted ? new Vector3(slid.x - from.x, delta.y, slid.z - from.z) : delta;
        }

        /// <summary>Desliza um passo de companheiro (Valerius / 3º membro) ao redor de todos os demais corpos sólidos.</summary>
        public Vector3 SlideActorAroundSolidBodies(Transform movingActor, Vector3 from, Vector3 desired)
        {
            if (movingActor == null) return desired;
            CollectSolidBodiesFor(movingActor, from, _bodyConflictScratch, includeEnemies: true);
            if (_bodyConflictScratch.Count == 0) return desired;
            return WorldCharacterBodyConflictResolver.SlideStepAroundBodies(
                from, desired, ResolveActorBodyRadius(movingActor), _bodyConflictScratch, out _);
        }

        /// <summary>
        /// Valida se <paramref name="movingActor"/> (parceiro ou 3º membro) pode dar um passo de <paramref name="from"/> até <paramref name="to"/>:
        /// terreno caminhável, desnível ≤ 1 degrau, sem prop sólido e sem invadir o corpo de nenhum outro personagem ou inimigo.
        /// </summary>
        public bool CanActorStep(Transform movingActor, Vector3 from, Vector3 to, out float groundY)
        {
            if (!CanPartnerStepCore(movingActor, from, to, out groundY)) return false;
            CollectSolidBodiesFor(movingActor, from, _bodyConflictScratch, includeEnemies: true);
            if (WorldCharacterBodyConflictResolver.IsStepBlockedByBodies(from, to, ResolveActorBodyRadius(movingActor), _bodyConflictScratch))
                return false;
            return true;
        }

        private bool CanPartnerStepCore(Transform movingActor, Vector3 from, Vector3 to, out float groundY)
        {
            if (!IsWorldPointWalkable(to, out groundY)) return false;
            if (!CanMoveOnCenarioAOrNav(from, to, groundY, terrainOnly: true)) return false;

            float fromFeetY = from.y - ResolveActorFootAndJumpOffset(movingActor);
            float baseY = ResolveBodyConflictSweepGroundY(to, groundY, fromFeetY, movingActor, out float toGroundY);
            float refFloorY = IsFiniteFloat(toGroundY) ? toGroundY : groundY;
            if (IsFiniteFloat(refFloorY))
                baseY = Mathf.Min(baseY, refFloorY + DescentBaseClampSlackMeters);

            float radius = ResolveActorBodyRadius(movingActor);
            float height = ResolveActorBodyHeight(movingActor, radius);

            if (CharacterCollisionSweep.IsMoveBlockedBySolid(
                    from, to, baseY,
                    radius, height,
                    ExplorationMaxStepUpMeters, _heroActor, _partnerActor, _extraAllyActor))
                return false;

            float destBaseY = IsFiniteFloat(toGroundY) ? toGroundY : baseY;
            if (CharacterCollisionSweep.IsBlockedAt(
                    to, destBaseY,
                    radius, height,
                    ExplorationMaxStepUpMeters, _heroActor, _partnerActor, _extraAllyActor))
            {
                bool escapingFromOverlap = CharacterCollisionSweep.IsBlockedAt(
                        from, baseY,
                        radius, height,
                        ExplorationMaxStepUpMeters, _heroActor, _partnerActor, _extraAllyActor)
                    && !CharacterCollisionSweep.IsMoveBlockedBySolid(
                        from, to, destBaseY,
                        radius, height,
                        ExplorationMaxStepUpMeters, _heroActor, _partnerActor, _extraAllyActor);
                if (!escapingFromOverlap)
                    return false;
            }

            return true;
        }

        /// <summary>Ajusta um destino de blink/teleporte curto do herói para não cair dentro de Valerius, aliado, NPC ou monstro.</summary>
        private Vector3 ResolveHeroBlinkAroundSolidBodies(Vector3 from, Vector3 dest)
        {
            CollectSolidBodiesFor(_heroActor, dest, _bodyConflictScratch, includeEnemies: true);
            if (_bodyConflictScratch.Count == 0) return dest;
            return WorldCharacterBodyConflictResolver.SlideStepAroundBodies(
                from, dest, CharacterBodyConflictRules.HeroBodyRadius, _bodyConflictScratch, out _);
        }

        private void LateUpdate()
        {
            if (!Application.isPlaying || !_runtimeReady) return;
            // Se o PartyCompanionDirector não estiver dirigindo o LateUpdate (ex.: antes de recrutar Valerius),
            // ainda garantimos separação física entre Herói, 3º membro, NPCs e monstros.
            EnforceCharacterBodySeparation();
        }

        /// <summary>
        /// Passe duro pós-movimento: impede qualquer sobreposição residual entre Herói, Valerius Korr, 3º membro,
        /// NPCs fixos e inimigos vivos — inclusive quando um ator está encostado num pilar/escada ou congelado em diálogo.
        /// </summary>
        public void EnforceCharacterBodySeparation()
        {
            if (_heroActor == null) return;
            bool inCutscene = (CutsceneVideoOverlay != null && CutsceneVideoOverlay.IsPlaying)
                              || (SlowMoDilemmaOverlay != null && SlowMoDilemmaOverlay.IsActive);
            if (inCutscene) return;

            _bodyHandleScratch.Clear();

            int heroIdx = -1;
            int partnerIdx = -1;
            int extraIdx = -1;

            if (IsActorAliveForBodyConflict(_heroActor))
            {
                bool heroMovable = _worldCombat == null || !_worldCombat.IsHeroRooted;
                heroIdx = _bodyHandleScratch.Count;
                _bodyHandleScratch.Add(new WorldBodyHandle(
                    _heroActor, CharacterBodyConflictRules.HeroBodyRadius, movable: heroMovable, weight: 1.35f));
            }

            if (_partnerActor != null && _partnerActor != _heroActor && IsActorAliveForBodyConflict(_partnerActor))
            {
                bool partnerHeld = _worldCombat != null && _worldCombat.IsPartnerHeldInPlace;
                partnerIdx = _bodyHandleScratch.Count;
                _bodyHandleScratch.Add(new WorldBodyHandle(
                    _partnerActor, WorldCharacterBodyConflictResolver.ResolveCompanionRadius(_partnerActor),
                    movable: !partnerHeld, weight: 1.0f));
            }

            if (_extraAllyActor != null && _extraAllyActor != _heroActor && _extraAllyActor != _partnerActor
                && IsActorAliveForBodyConflict(_extraAllyActor))
            {
                bool extraHeld = _worldCombat != null && _worldCombat.IsExtraAllyRooted;
                extraIdx = _bodyHandleScratch.Count;
                _bodyHandleScratch.Add(new WorldBodyHandle(
                    _extraAllyActor, WorldCharacterBodyConflictResolver.ResolveCompanionRadius(_extraAllyActor),
                    movable: !extraHeld, weight: 1.0f));
            }

            // NPCs fixos como âncoras sólidas
            Transform medMentor = _meditationHill != null ? _meditationHill.Mentor : null;
            if (IsDistinctActiveNpc(medMentor, null))
                _bodyHandleScratch.Add(new WorldBodyHandle(medMentor, CharacterBodyConflictRules.ArmoredCompanionBodyRadius, movable: false, weight: 0f));
            if (IsDistinctActiveNpc(_cenarioAReturnDwarfActor, null) && _cenarioAReturnDwarfActor != medMentor)
                _bodyHandleScratch.Add(new WorldBodyHandle(_cenarioAReturnDwarfActor, CharacterBodyConflictRules.NpcBodyRadius, movable: false, weight: 0f));
            for (int i = 0; i < _worldNpcActors.Count; i++)
            {
                var npc = _worldNpcActors[i];
                if (!IsDistinctActiveNpc(npc, null) || npc == medMentor || npc == _cenarioAReturnDwarfActor) continue;
                _bodyHandleScratch.Add(new WorldBodyHandle(npc, CharacterBodyConflictRules.NpcBodyRadius, movable: false, weight: 0f));
            }

            // Inimigos vivos próximos como âncoras sólidas
            if (_worldCombat != null)
                _worldCombat.AppendLivingEnemyHandles(_bodyHandleScratch, _heroActor.position, maxDistMeters: 8f);

            if (_bodyHandleScratch.Count < 2) return;

            WorldCharacterBodyConflictResolver.ResolveWorldOverlaps(
                _bodyHandleScratch,
                canStep: (idx, from, to) => CanActorOccupySeparationSpot(idx, heroIdx, partnerIdx, extraIdx, from, to),
                applyNewPos: (idx, newPos) => ApplySeparatedActorPosition(idx, heroIdx, partnerIdx, extraIdx, newPos),
                maxPushPerFrame: 0.85f,
                iterations: 4);
        }

        private bool CanActorOccupySeparationSpot(int idx, int heroIdx, int partnerIdx, int extraIdx, Vector3 from, Vector3 to)
        {
            if (idx < 0 || idx >= _bodyHandleScratch.Count) return false;
            var tr = _bodyHandleScratch[idx].Transform;
            if (tr == null) return false;

            if (!IsWorldPointWalkable(to, out float gy)) return false;
            if (!CanMoveOnCenarioAOrNav(from, to, gy, terrainOnly: true))
                return false;

            float footOff = idx == heroIdx ? (_heroFootOffsetY + _heroJumpOffsetY)
                : (idx == extraIdx ? _extraAllyFootOffsetY
                    : (idx == partnerIdx ? _partnerFootOffsetY : 0f));
            float fromFeetY = from.y - footOff;
            float baseY = ResolveBodyConflictSweepGroundY(to, gy, fromFeetY, tr, out float toGroundY);

            float radius = Mathf.Max(ResolveActorBodyRadius(tr), _bodyHandleScratch[idx].Radius);
            float height = ResolveActorBodyHeight(tr, radius);

            if (CharacterCollisionSweep.IsMoveBlockedBySolid(
                    from, to, baseY,
                    radius, height,
                    ExplorationMaxStepUpMeters, _heroActor, _partnerActor, _extraAllyActor))
                return false;

            Vector3 fromFeet = new Vector3(from.x, baseY, from.z);
            Vector3 toFeet = new Vector3(to.x, toGroundY, to.z);
            return CombatLineOfSightAndDetour.HasClearBodyStep(fromFeet, toFeet, tr, bodyRadius: radius);
        }

        private void ApplySeparatedActorPosition(int idx, int heroIdx, int partnerIdx, int extraIdx, Vector3 newPos)
        {
            var tr = _bodyHandleScratch[idx].Transform;
            if (tr == null) return;
            float gridY = IsWorldPointWalkable(newPos, out float gy) ? gy : (idx == heroIdx ? _currentHeroGroundY : newPos.y);

            if (idx == heroIdx)
            {
                float realGroundY = HeroRuntimeSpawnAndLocomotion.SampleGroundY(
                    newPos, gridY, _heroActor, _partnerActor, ExplorationMaxStepUpMeters, _currentHeroGroundY);
                _currentHeroGroundY = realGroundY;
                CameraFocusPoint = new Vector3(newPos.x, realGroundY, newPos.z);
                _heroActor.position = new Vector3(newPos.x, realGroundY + _heroJumpOffsetY + _heroFootOffsetY, newPos.z);
            }
            else if (idx == partnerIdx)
            {
                float curFeetY = _partnerActor.position.y - _partnerFootOffsetY;
                float realGroundY = HeroRuntimeSpawnAndLocomotion.SampleGroundY(
                    newPos, gridY, _partnerActor, _heroActor, ExplorationMaxStepUpMeters, curFeetY);
                _partnerActor.position = new Vector3(newPos.x, realGroundY + _partnerFootOffsetY, newPos.z);
            }
            else if (idx == extraIdx)
            {
                float curFeetY = _extraAllyActor.position.y - _extraAllyFootOffsetY;
                float realGroundY = HeroRuntimeSpawnAndLocomotion.SampleGroundY(
                    newPos, gridY, _extraAllyActor, _heroActor, ExplorationMaxStepUpMeters, curFeetY);
                _extraAllyActor.position = new Vector3(newPos.x, realGroundY + _extraAllyFootOffsetY, newPos.z);
            }
        }
    }
}
