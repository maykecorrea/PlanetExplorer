using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.SquadBattle;
using PlanetDiscover.Presentation.Combat;
using UnityEngine;

namespace PlanetDiscover.Presentation.SquadBattle
{
    /// <summary>
    /// Visual 3D de uma entidade da simulação: modelo (FBX existente ou placeholder), anel de seleção, brilho de facção,
    /// animação humanoide via <see cref="HeroAnimationController"/> ou balanço procedural para robôs/criaturas.
    /// </summary>
    public sealed class SquadEntityView : MonoBehaviour
    {
        public int EntityId;
        public SquadEntityKind Kind;
        public SquadFaction Faction;
        public float PickRadius = 0.8f;
        public float VisualHeight = 1.8f;
        public bool IsDying;

        private Transform _model;
        private GameObject _ring;
        private GameObject _teamGlow;
        private GameObject _buildVisual;
        private HeroAnimationController _anim;
        private UniversalMonsterIdleAndCombatAnimator _monsterAnim;
        private Renderer[] _renderers;
        private bool _visible = true;
        private bool _selected;
        private float _bobPhase;
        private float _dyingTimer;
        private Vector3 _lastPos;
        private float _attackKick;
        private float _rangedAttackRange;
        private bool _wasUnderConstruction;
        private float _memoryTint = 1f;
        private MaterialPropertyBlock _mpb;
        private List<Material> _ownedMaterials;

        public float FlightAltitude;
        public HeroAnimationController Anim => _anim;
        public Vector3 TopPosition => transform.position + Vector3.up * (FlightAltitude + VisualHeight + 0.35f);

        private void OnDestroy()
        {
            if (_ownedMaterials == null) return;
            for (int i = 0; i < _ownedMaterials.Count; i++)
            {
                if (_ownedMaterials[i] != null)
                    SquadVisualKit.SafeDestroy(_ownedMaterials[i]);
            }
            _ownedMaterials.Clear();
        }

        private static PlayableShipDefinition FindCatalogShipByModelPath(string modelPath)
        {
            if (string.IsNullOrWhiteSpace(modelPath)) return null;
            var all = PlayableShipCatalog.GetAll();
            for (int i = 0; i < all.Count; i++)
            {
                if (string.Equals(all[i].ModelResourcePath, modelPath, StringComparison.OrdinalIgnoreCase))
                    return all[i];
            }
            return null;
        }

        public static SquadEntityView Create(SquadEntity e, Transform parent)
        {
            var go = new GameObject(e.Kind + "_" + e.DefId + "_" + e.Id);
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(e.Pos.X, 0f, e.Pos.Z);
            go.transform.rotation = Quaternion.Euler(0f, e.FacingDeg, 0f);
            var v = go.AddComponent<SquadEntityView>();
            v.EntityId = e.Id; v.Kind = e.Kind; v.Faction = e.Faction;
            v.FlightAltitude = e.IsFlying && e.Unit != null ? Mathf.Max(4.5f, e.Unit.FlightAltitude) : 0f;
            v._bobPhase = (e.Id * 0.37f) % 6.28f;
            v.Build(e);
            v._lastPos = go.transform.position;
            return v;
        }

        private void Build(SquadEntity e)
        {
            var team = SquadVisualKit.FactionColor(e.Faction);
            if (e.IsResource)
            {
                bool metal = e.DefId == SquadCatalog.ResMetal;
                bool organic = e.DefId == SquadCatalog.ResOrganic;
                Color organicColor = new Color(0.24f, 0.92f, 0.48f, 1f);
                Color resColor = metal ? SquadVisualKit.MetalColor : organic ? organicColor : SquadVisualKit.CrystalColor;
                var prefab = metal
                    ? (Resources.Load<GameObject>("Models/Props/resource_source_metals") ?? Resources.Load<GameObject>("Models/Props/ore_pile_unit"))
                    : organic
                        ? (Resources.Load<GameObject>("Models/Props/resource_source_organics") ?? Resources.Load<GameObject>("Models/SelvaVyr/Props/prop_vyr_crystal_root_node") ?? Resources.Load<GameObject>("Models/Props/CrystalCluster"))
                        : (Resources.Load<GameObject>("Models/TerraNova/tn_ore_crystal_node") ?? Resources.Load<GameObject>("Models/Props/CrystalCluster"));
                GameObject m;
                if (prefab != null)
                {
                    m = Instantiate(prefab, transform);
                    foreach (var col in m.GetComponentsInChildren<Collider>(true)) SquadVisualKit.SafeDestroy(col);
                }
                else
                {
                    m = SquadVisualKit.CreateFallbackMeshObject(organic ? "OrganicNode" : "Crystal", transform, Vector3.zero, new Vector3(0.8f, 1.6f, 0.8f), SquadVisualKit.Lit(resColor, 0f, 0.9f, resColor * 1.5f));
                }
                _model = m.transform;
                SquadVisualKit.FitToHeight(_model, metal ? 1.1f : organic ? 1.7f : 2.2f);
                _model.localRotation = Quaternion.Euler(0f, e.Id * 47f, 0f);
                if (!metal) TintEmissive(_model, resColor, 1.25f);
                VisualHeight = metal ? 1.1f : organic ? 1.7f : 2.2f;
                PickRadius = 1.2f;
                _teamGlow = SquadVisualKit.GroundQuad("ResGlow", transform, 3.2f, SquadVisualKit.Transparent(new Color(resColor.r, resColor.g, resColor.b, 0.35f), SquadVisualKit.GlowTexture, true));
            }
            else if (e.IsBuilding)
            {
                _buildVisual = SquadVisualKit.BuildBuildingVisual(e.Building, transform);
                _model = _buildVisual.transform;
                VisualHeight = e.Building.ModelHeight;
                float size = e.Footprint * SquadGrid.TileSize;
                PickRadius = size * 0.55f;
                _ring = SquadVisualKit.GroundQuad("SelectRing", transform, size * 1.25f, SquadVisualKit.Transparent(team, SquadVisualKit.RingTexture, true, 2));
                _teamGlow = SquadVisualKit.GroundQuad("TeamGlow", transform, size * 1.4f, SquadVisualKit.Transparent(new Color(team.r, team.g, team.b, 0.25f), SquadVisualKit.GlowTexture, true, 1), 0.03f);
                _wasUnderConstruction = e.UnderConstruction;
            }
            else
            {
                var def = e.Unit;
                VisualHeight = def.ModelHeight;
                var catalogShip = def.IsFlying ? FindCatalogShipByModelPath(def.ModelPath) : null;
                GameObject m;
                if (catalogShip != null)
                {
                    _ownedMaterials = new List<Material>();
                    m = PlayableShipVisualHelper.InstantiateFittedShip(
                        catalogShip,
                        transform,
                        targetRadius: Mathf.Max(0.95f, def.ModelHeight * 0.58f),
                        lockedHologram: false,
                        disableShadows: false,
                        createdMaterialsOut: _ownedMaterials);
                }
                else
                {
                    var prefab = !string.IsNullOrEmpty(def.ModelPath) ? Resources.Load<GameObject>(def.ModelPath) : null;
                    string usedModelPath = def.ModelPath;
                    var dedicated = Resources.Load<GameObject>("Models/SquadBattle/Units/" + def.Id);
                    if (dedicated != null)
                    {
                        prefab = dedicated;
                        usedModelPath = "Models/SquadBattle/Units/" + def.Id;
                    }
                    if (prefab == null && e.IsHero && e.Hero != null)
                    {
                        var genDef = SquadConquestCatalog.GetArchonGeneral(e.Hero.HeroId);
                        if (genDef != null && !string.IsNullOrEmpty(genDef.FallbackModelPath))
                        {
                            prefab = Resources.Load<GameObject>(genDef.FallbackModelPath);
                            usedModelPath = genDef.FallbackModelPath;
                        }
                    }
                    if (prefab != null)
                    {
                        m = Instantiate(prefab, transform);
                        m.transform.localPosition = Vector3.zero;
                        m.transform.localRotation = Quaternion.identity;
                        var animator = m.GetComponentInChildren<Animator>(true);
                        bool humanoid = !def.IsFlying && animator != null && animator.avatar != null && animator.avatar.isHuman;
                        if (humanoid)
                        {
                            HeroRuntimeSpawnAndLocomotion.ScaleUprightToTargetHeight(m.transform, def.ModelHeight);
                            string profile = e.IsHero && e.Hero != null ? e.Hero.ClassId : null;
                            _anim = HeroRuntimeSpawnAndLocomotion.AttachAmbientHumanoidAnimation(m, HeroMotionState.IdleOrStop, _bobPhase, false, profile);
                            if (_anim != null) { _anim.UseUnscaledTime = true; _anim.SetFootPlantingEnabled(false); }
                        }
                        else
                        {
                            SquadVisualKit.FitToHeight(m.transform, def.ModelHeight);
                            if (!def.IsFlying && catalogShip == null)
                                _monsterAnim = UniversalMonsterIdleAndCombatAnimator.Attach(m, usedModelPath, def.ModelHeight);
                        }
                    }
                    else
                    {
                        var chassisPrefab = Resources.Load<GameObject>("Models/TerraNova/tn_rts_unit_chassis");
                        if (chassisPrefab != null)
                        {
                            m = Instantiate(chassisPrefab, transform);
                            foreach (var col in m.GetComponentsInChildren<Collider>(true)) SquadVisualKit.SafeDestroy(col);
                            SquadVisualKit.FitToHeight(m.transform, def.ModelHeight);
                            TintEmissive(m.transform, team, 1.15f);
                        }
                        else
                        {
                            var bodyMat = SquadVisualKit.Lit(Color.Lerp(team, Color.gray, 0.5f), 0.4f, 0.5f, team * 0.45f);
                            m = SquadVisualKit.CreateFallbackMeshObject("UnitChassisFallback", transform, Vector3.zero,
                                new Vector3(def.Radius * 1.5f, Mathf.Max(0.8f, def.ModelHeight), def.Radius * 1.5f), bodyMat);
                        }
                    }
                }
                _model = m.transform;
                if (FlightAltitude > 0.1f)
                    _model.localPosition = new Vector3(0f, FlightAltitude, 0f);
                PickRadius = Mathf.Max(0.7f, def.Radius * (def.IsFlying ? 2.1f : 1.6f));
                _rangedAttackRange = def.AttackRange;
                float ringSize = e.IsHero ? 2.6f : Mathf.Max(1.4f, def.Radius * 3.2f);
                _ring = SquadVisualKit.GroundQuad("SelectRing", transform, ringSize, SquadVisualKit.Transparent(e.IsHero ? SquadVisualKit.FactionAccent(e.Faction) : team, SquadVisualKit.RingTexture, true, 2));
                _teamGlow = SquadVisualKit.GroundQuad("TeamGlow", transform, ringSize * (e.IsHero ? 1.4f : 1.1f), SquadVisualKit.Transparent(new Color(team.r, team.g, team.b, e.IsHero ? 0.45f : 0.22f), SquadVisualKit.GlowTexture, true, 1), 0.025f);
            }
            if (_ring != null) _ring.SetActive(false);
            _renderers = GetComponentsInChildren<Renderer>(true);
        }

        private static void TintEmissive(Transform t, Color c, float k)
        {
            if (t == null) return;
            var mpb = new MaterialPropertyBlock();
            foreach (var r in t.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null) continue;
                r.GetPropertyBlock(mpb);
                mpb.SetColor("_EmissionColor", c * k);
                r.SetPropertyBlock(mpb);
            }
        }

        public void SetSelected(bool on)
        {
            if (_selected == on) return;
            _selected = on;
            if (_ring != null) _ring.SetActive(on && _visible);
        }

        public void SetVisible(bool on)
        {
            if (_visible == on) return;
            _visible = on;
            if (_renderers != null) foreach (var r in _renderers) if (r != null && (r.gameObject != _ring || _selected)) r.enabled = on;
            if (_ring != null) _ring.SetActive(on && _selected);
        }

        /// <summary>Construções lembradas na névoa ficam escurecidas (memória do mapa, como no SC2).</summary>
        public void SetMemoryTint(bool remembered)
        {
            float target = remembered ? 0.45f : 1f;
            if (Mathf.Approximately(target, _memoryTint) || _renderers == null) return;
            _memoryTint = target;
            if (_mpb == null) _mpb = new MaterialPropertyBlock();
            foreach (var r in _renderers)
            {
                if (r == null || r.gameObject == _ring || r.gameObject == _teamGlow) continue;
                r.GetPropertyBlock(_mpb);
                _mpb.SetColor("_BaseColor", Color.white * target);
                if (remembered) r.SetPropertyBlock(_mpb); else r.SetPropertyBlock(null);
            }
        }

        public void TriggerAttack(SquadEntity e)
        {
            _attackKick = 1f;
            if (_monsterAnim != null) _monsterAnim.PlayAttack();
            if (_anim == null) return;
            HeroMotionState st;
            if (e.Unit != null && e.Unit.Role == SquadUnitRole.Caster) st = HeroMotionState.MagicCast1;
            else if (_rangedAttackRange > 3f) st = HeroMotionState.ArcherShootArrow;
            else st = e.IsHero ? HeroMotionState.CriticalStepBackAttack : HeroMotionState.MeleeDownwardAttack;
            _anim.TriggerActionAnimation(st, Mathf.Clamp(e.Unit != null ? e.Unit.AttackCooldown * 0.75f : 0.8f, 0.55f, 1.2f));
        }

        public void TriggerCast(string skillId, Vector3 at)
        {
            _attackKick = 1f;
            if (_monsterAnim != null) _monsterAnim.PlaySkill(false);
            if (_anim == null) return;
            if (skillId == "heal") { _anim.TriggerActionAnimation(HeroMotionState.MagicHeal, 0.9f); return; }
            _anim.PlaySkillChoreography(skillId, at, 1.1f);
        }

        public void BeginDeath()
        {
            IsDying = true;
            _dyingTimer = 0f;
            SetSelected(false);
            if (_teamGlow != null) _teamGlow.SetActive(false);
            if (_anim != null) _anim.TriggerDeath();
            if (_monsterAnim != null) _monsterAnim.PlayDeath();
        }

        /// <summary>Retorna false quando o cadáver terminou de afundar e pode ser destruído.</summary>
        public bool TickDeath(float dt)
        {
            _dyingTimer += dt;
            if (Kind == SquadEntityKind.Building)
            {
                transform.localScale = Vector3.one * Mathf.Max(0.05f, 1f - _dyingTimer * 0.6f);
                transform.position += Vector3.down * dt * 2f;
                return _dyingTimer < 1.6f;
            }
            if (_anim == null && (_monsterAnim == null || !_monsterAnim.HasActiveAnimator))
            {
                if (_model != null) _model.localRotation = Quaternion.Slerp(_model.localRotation, Quaternion.Euler(80f, 0f, 0f), dt * 4f);
            }
            if (_dyingTimer > 2.2f) transform.position += Vector3.down * dt * 0.8f;
            return _dyingTimer < 4f;
        }

        public void Sync(SquadEntity e, float dt, bool heroDead)
        {
            var target = new Vector3(e.Pos.X, 0f, e.Pos.Z);
            var pos = transform.position;
            float follow = 1f - Mathf.Exp(-dt * 18f);
            pos = Vector3.Lerp(pos, target, follow);
            if ((pos - target).sqrMagnitude > 25f) pos = target; // teleporte (renascer)
            transform.position = pos;
            if (e.IsUnitLike)
            {
                var rot = Quaternion.Euler(0f, e.FacingDeg, 0f);
                transform.rotation = Quaternion.Slerp(transform.rotation, rot, 1f - Mathf.Exp(-dt * 12f));
                float speed = (pos - _lastPos).magnitude / Mathf.Max(0.0001f, dt);
                _lastPos = pos;
                float max = e.Unit != null ? e.Unit.MoveSpeed : 4f;
                if (_anim != null)
                {
                    if (e.AttackAnimTimer <= 0f || speed > 0.5f)
                        _anim.SetExplorationLocomotion(Mathf.Clamp01(speed / Mathf.Max(0.1f, max)), false, 0f, dt, speed);
                }
                else if (_monsterAnim != null && _monsterAnim.HasActiveAnimator)
                {
                    _monsterAnim.SetMoving(speed > 0.25f, speed);
                    _monsterAnim.SetCombatAlert(e.AttackAnimTimer > 0f);
                }
                else if (_model != null)
                {
                    if (_monsterAnim != null)
                    {
                        _monsterAnim.SetMoving(speed > 0.25f, speed);
                        _monsterAnim.SetCombatAlert(e.AttackAnimTimer > 0f);
                    }
                    else if (FlightAltitude > 0.1f)
                    {
                        // Naves Aéreas: voo orbital elevado com bobbing suave e banking ao manobrar!
                        _bobPhase += dt * 2.4f;
                        float hoverY = FlightAltitude + Mathf.Sin(_bobPhase) * 0.42f;
                        _attackKick = Mathf.Max(0f, _attackKick - dt * 4f);
                        _model.localPosition = new Vector3(0f, hoverY, _attackKick * 0.45f);
                        _model.localRotation = Quaternion.Euler(speed > 0.5f ? 8f : 0f, 0f, Mathf.Sin(_bobPhase * 0.7f) * (speed > 0.5f ? 11f : 3.5f));
                    }
                    else
                    {
                        _bobPhase += dt * (speed > 0.3f ? 10f : 2.2f);
                        float bob = speed > 0.3f ? Mathf.Abs(Mathf.Sin(_bobPhase)) * 0.08f : Mathf.Sin(_bobPhase) * 0.03f;
                        if (e.IsWorker) bob += 0.05f;
                        _attackKick = Mathf.Max(0f, _attackKick - dt * 4f);
                        _model.localPosition = new Vector3(0f, bob, _attackKick * 0.35f);
                        _model.localRotation = Quaternion.Euler(speed > 0.3f ? 6f : 0f, 0f, Mathf.Sin(_bobPhase * 0.5f) * (speed > 0.3f ? 3f : 0.6f));
                    }
                }
            }
            else if (e.IsBuilding && _buildVisual != null)
            {
                float upgradeScale = 1f + Mathf.Max(0, e.StructureLevel - 1) * 0.045f;
                float k = e.UnderConstruction ? Mathf.Lerp(0.15f, 1f, e.BuildProgress) : 1f;
                _buildVisual.transform.localScale = new Vector3(upgradeScale, k * upgradeScale, upgradeScale);
                if (_wasUnderConstruction && !e.UnderConstruction) _buildVisual.transform.localScale = Vector3.one * upgradeScale;
                _wasUnderConstruction = e.UnderConstruction;
            }
            else if (e.IsResource && _model != null && e.ResourceMax > 0)
            {
                float k = Mathf.Lerp(0.55f, 1f, e.ResourceAmount / (float)e.ResourceMax);
                transform.localScale = new Vector3(k, k, k);
            }
        }
    }
}
