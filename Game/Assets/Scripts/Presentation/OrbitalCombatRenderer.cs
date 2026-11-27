using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Cosmos;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetDiscover.Presentation
{
    internal class OrbitalProjectileVfx
    {
        public GameObject Go;
        public Vector3 StartPos;
        public Vector3 EndPos;
        public float Elapsed;
        public float Duration;
    }

    internal class OrbitalExplosionVfx
    {
        public GameObject Go;
        public float Elapsed;
        public float Duration;
    }

    /// <summary>
    /// Renderizador 3D da Batalha Orbital Autônoma de Naves:
    /// Carrega os modelos 3D do Blender (Models/Ships/ship_interceptor_t1, _upg, ship_bomber_t1, _upg, ship_artillery_t1, _upg),
    /// anima movimentação 3D, barras de HP, disparos de lasers/bombas/mísseis e explosões.
    /// </summary>
    public class OrbitalCombatRenderer : MonoBehaviour
    {
        private PixelArtGenerator _art;
        private Material _litTemplate;
        private Material _transparentTemplate;
        private Transform _root;

        private readonly Dictionary<string, GameObject> _shipObjects = new Dictionary<string, GameObject>();
        private readonly Dictionary<string, Transform> _hpBarFills = new Dictionary<string, Transform>();
        private readonly Dictionary<string, ShipThrusterVfxRig> _shipThrusters = new Dictionary<string, ShipThrusterVfxRig>();
        private readonly List<OrbitalProjectileVfx> _projectiles = new List<OrbitalProjectileVfx>();
        private readonly List<OrbitalExplosionVfx> _explosions = new List<OrbitalExplosionVfx>();
        private GameObject _targetPlanetSphere;
        private string _builtPlanetId;

        public void Initialize(PixelArtGenerator art)
        {
            _art = art;
            _litTemplate = Resources.Load<Material>("HD2D_LitTemplate");
            _transparentTemplate = Resources.Load<Material>("HD2D_TransparentTemplate");
            if (_litTemplate == null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                _litTemplate = new Material(shader);
            }
            if (_transparentTemplate == null) _transparentTemplate = _litTemplate;

            _root = new GameObject("OrbitalCombatRoot").transform;
            _root.SetParent(transform, false);
            _root.gameObject.SetActive(false);
        }

        public void SetVisible(bool visible)
        {
            if (_root != null) _root.gameObject.SetActive(visible);
        }

        public void BuildOrSync(OrbitalBattleSimulation battle, PlanetNode targetPlanet)
        {
            if (_root == null || battle == null) return;

            if (_builtPlanetId != battle.TargetPlanetId)
            {
                ClearArena();
                _builtPlanetId = battle.TargetPlanetId;
                BuildBackdrop(targetPlanet);
            }

            var activeIds = new HashSet<string>();
            foreach (var actor in battle.Actors)
            {
                if (!actor.IsAlive)
                {
                    if (_shipObjects.TryGetValue(actor.ActorId, out var deadGo) && deadGo.activeSelf)
                    {
                        SpawnExplosion(deadGo.transform.position, actor.IsPlayerFleet ? new Color(0.3f, 0.85f, 1f) : new Color(1f, 0.45f, 0.15f));
                        deadGo.SetActive(false);
                    }
                    continue;
                }

                activeIds.Add(actor.ActorId);
                if (!_shipObjects.TryGetValue(actor.ActorId, out var shipGo))
                {
                    shipGo = CreateShipVisual(actor);
                    _shipObjects[actor.ActorId] = shipGo;
                }

                shipGo.SetActive(true);
                Vector3 targetPos = new Vector3(actor.PosX, actor.PosY + 1.2f, actor.PosZ);
                shipGo.transform.position = Vector3.Lerp(shipGo.transform.position, targetPos, 0.35f);

                float hpPct = Mathf.Clamp01((float)actor.CurrentHp / Math.Max(1, actor.MaxHp));
                if (_hpBarFills.TryGetValue(actor.ActorId, out var fillTr) && fillTr != null)
                {
                    float w = Mathf.Max(0.02f, 1.35f * hpPct);
                    fillTr.localScale = new Vector3(w, 0.08f, 1f);
                    fillTr.localPosition = new Vector3(-(1.35f - w) * 0.5f, 0f, -0.01f);
                }
            }

            // Dispara projéteis visuais 3D para cada evento recente de combate autônomo
            foreach (var shot in battle.RecentShotEvents)
            {
                if (_shipObjects.TryGetValue(shot.AttackerActorId, out var atkGo) &&
                    _shipObjects.TryGetValue(shot.TargetActorId, out var tgtGo))
                {
                    SpawnShotVfx(atkGo.transform.position, tgtGo.transform.position, shot.VfxKind);
                    if (shot.TargetDestroyed)
                        SpawnExplosion(tgtGo.transform.position, new Color(1f, 0.55f, 0.12f));
                }
            }
        }

        private void BuildBackdrop(PlanetNode planet)
        {
            if (planet != null && _art != null)
            {
                _targetPlanetSphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                _targetPlanetSphere.name = "OrbitalTargetPlanet";
                Destroy(_targetPlanetSphere.GetComponent<Collider>());
                _targetPlanetSphere.transform.SetParent(_root, false);
                _targetPlanetSphere.transform.position = new Vector3(0f, -3.5f, 19f);
                _targetPlanetSphere.transform.localScale = Vector3.one * 11.5f;
                var pMat = new Material(_litTemplate);
                pMat.SetTexture("_BaseMap", _art.GetPlanetSphereTexture(planet.Biome, planet.SurfaceSeed));
                pMat.SetColor("_BaseColor", Color.white);
                _targetPlanetSphere.GetComponent<MeshRenderer>().sharedMaterial = pMat;
            }

            var rng = new System.Random(4242);
            var starMat = new Material(_litTemplate);
            starMat.SetColor("_BaseColor", Color.white);
            starMat.EnableKeyword("_EMISSION");
            starMat.SetColor("_EmissionColor", new Color(1.4f, 1.6f, 2.2f));
            for (int i = 0; i < 40; i++)
            {
                var dot = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(dot.GetComponent<Collider>());
                dot.transform.SetParent(_root, false);
                dot.transform.position = new Vector3((float)(rng.NextDouble() * 44 - 22), (float)(rng.NextDouble() * 18 - 6), (float)(rng.NextDouble() * 24 + 6));
                dot.transform.localScale = Vector3.one * 0.16f;
                dot.GetComponent<MeshRenderer>().sharedMaterial = starMat;
            }
        }

        private GameObject CreateShipVisual(OrbitalCombatShipActor actor)
        {
            var container = new GameObject($"OrbitalShip_{actor.ActorId}");
            container.transform.SetParent(_root, false);
            container.transform.position = new Vector3(actor.PosX, actor.PosY + 1.2f, actor.PosZ);

            // Tenta carregar o FBX 3D gerado no Blender (Models/Ships/<VisualModelId>)
            var prefab = Resources.Load<GameObject>($"Models/Ships/{actor.VisualModelId}");
            GameObject model;
            if (prefab != null)
            {
                model = Instantiate(prefab, container.transform);
                model.transform.localPosition = Vector3.zero;
                // Modelos no Blender apontam para +Y; rotacionamos para encarar o inimigo (+X para aliado, -X para inimigo)
                float yaw = actor.IsPlayerFleet ? 90f : -90f;
                model.transform.localRotation = Quaternion.Euler(-90f, yaw, 0f);
                model.transform.localScale = Vector3.one * (actor.Role == CombatShipRole.TankBomber ? 0.65f : 0.55f);
            }
            else
            {
                model = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(model.GetComponent<Collider>());
                model.transform.SetParent(container.transform, false);
                model.transform.localScale = actor.Role == CombatShipRole.TankBomber
                    ? new Vector3(1.5f, 0.55f, 1.2f)
                    : actor.Role == CombatShipRole.LongRangeArtillery
                        ? new Vector3(1.9f, 0.35f, 0.7f)
                        : new Vector3(1.2f, 0.30f, 0.9f);
                var mMat = new Material(_litTemplate);
                mMat.SetColor("_BaseColor", actor.IsPlayerFleet ? new Color(0.25f, 0.72f, 1f) : new Color(0.95f, 0.32f, 0.25f));
                model.GetComponent<MeshRenderer>().sharedMaterial = mMat;
            }

            // Barra de HP acima da nave
            var bg = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(bg.GetComponent<Collider>());
            bg.transform.SetParent(container.transform, false);
            bg.transform.localPosition = new Vector3(0f, 1.25f, 0f);
            bg.transform.localScale = new Vector3(1.4f, 0.11f, 1f);
            var bgMat = new Material(_transparentTemplate);
            bgMat.SetColor("_BaseColor", new Color(0.05f, 0.05f, 0.08f, 0.85f));
            bg.GetComponent<MeshRenderer>().sharedMaterial = bgMat;

            var fg = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(fg.GetComponent<Collider>());
            fg.transform.SetParent(bg.transform, false);
            fg.transform.localPosition = new Vector3(0f, 0f, -0.01f);
            fg.transform.localScale = new Vector3(1.35f, 0.08f, 1f);
            var fgMat = new Material(_transparentTemplate);
            fgMat.SetColor("_BaseColor", actor.IsPlayerFleet ? new Color(0.2f, 0.95f, 0.4f) : new Color(0.98f, 0.28f, 0.25f));
            fgMat.EnableKeyword("_EMISSION");
            fgMat.SetColor("_EmissionColor", actor.IsPlayerFleet ? new Color(0.2f, 0.95f, 0.4f) : new Color(0.98f, 0.28f, 0.25f));
            fg.GetComponent<MeshRenderer>().sharedMaterial = fgMat;

            // Anexa o VFX AAA de turbina na cauda da nave em combate orbital (apontando para trás do voo)
            Vector3 rearDir = actor.IsPlayerFleet ? Vector3.left : Vector3.right;
            float rearDist = actor.Role == CombatShipRole.TankBomber ? 0.95f : 0.85f;
            var thruster = ShipThrusterVfxRig.AttachTo(
                container.transform,
                actor.Role,
                localNozzleOffset: rearDir * rearDist,
                localExhaustDirection: rearDir,
                scale: actor.Role == CombatShipRole.TankBomber ? 1.10f : 0.88f,
                enableGroundWash: false);
            _shipThrusters[actor.ActorId] = thruster;

            _hpBarFills[actor.ActorId] = fg.transform;
            return container;
        }

        private void SpawnShotVfx(Vector3 start, Vector3 end, OrbitalVfxKind kind)
        {
            var go = GameObject.CreatePrimitive(kind == OrbitalVfxKind.HeavyBomb ? PrimitiveType.Sphere : PrimitiveType.Cube);
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(_root, false);
            go.transform.position = start;
            go.transform.LookAt(end);
            go.transform.localScale = kind == OrbitalVfxKind.HeavyBomb
                ? new Vector3(0.28f, 0.28f, 0.28f)
                : kind == OrbitalVfxKind.RailMissile
                    ? new Vector3(0.10f, 0.10f, 0.75f)
                    : new Vector3(0.07f, 0.07f, 0.55f);

            Color col = kind == OrbitalVfxKind.HeavyBomb ? new Color(1f, 0.55f, 0.10f) :
                        kind == OrbitalVfxKind.RailMissile ? new Color(0.85f, 0.35f, 1.0f) :
                        new Color(0.20f, 0.95f, 1.0f);

            var mat = new Material(_litTemplate);
            mat.SetColor("_BaseColor", col);
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", col * 1.55f);
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;

            _projectiles.Add(new OrbitalProjectileVfx
            {
                Go = go,
                StartPos = start,
                EndPos = end,
                Elapsed = 0f,
                Duration = kind == OrbitalVfxKind.HeavyBomb ? 0.45f : 0.25f
            });
        }

        private void SpawnExplosion(Vector3 pos, Color col)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(_root, false);
            go.transform.position = pos;
            go.transform.localScale = Vector3.one * 0.35f;

            var mat = new Material(_transparentTemplate);
            mat.SetColor("_BaseColor", col);
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", col * 1.65f);
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;

            _explosions.Add(new OrbitalExplosionVfx { Go = go, Elapsed = 0f, Duration = 0.55f });
        }

        private void Update()
        {
            if (_root == null || !_root.gameObject.activeSelf) return;

            if (_targetPlanetSphere != null)
                _targetPlanetSphere.transform.Rotate(Vector3.up, 8f * Time.deltaTime, Space.Self);

            float now = Time.time;
            foreach (var kv in _shipThrusters)
            {
                if (kv.Value != null && kv.Value.gameObject.activeInHierarchy)
                    kv.Value.ApplyState(0.95f, 0f, kv.Value.transform.position, now);
            }

            for (int i = _projectiles.Count - 1; i >= 0; i--)
            {
                var p = _projectiles[i];
                p.Elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(p.Elapsed / p.Duration);
                if (p.Go != null) p.Go.transform.position = Vector3.Lerp(p.StartPos, p.EndPos, t);
                if (t >= 1f)
                {
                    if (p.Go != null) Destroy(p.Go);
                    _projectiles.RemoveAt(i);
                }
            }

            for (int i = _explosions.Count - 1; i >= 0; i--)
            {
                var e = _explosions[i];
                e.Elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(e.Elapsed / e.Duration);
                if (e.Go != null) e.Go.transform.localScale = Vector3.one * (0.35f + t * 1.9f);
                if (t >= 1f)
                {
                    if (e.Go != null) Destroy(e.Go);
                    _explosions.RemoveAt(i);
                }
            }
        }

        private void ClearArena()
        {
            if (_root == null) return;
            foreach (Transform ch in _root) Destroy(ch.gameObject);
            _shipObjects.Clear();
            _hpBarFills.Clear();
            _shipThrusters.Clear();
            _projectiles.Clear();
            _explosions.Clear();
            _targetPlanetSphere = null;
        }
    }
}
