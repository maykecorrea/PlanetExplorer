using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Base;
using PlanetDiscover.Core.SquadBattle;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;

namespace PlanetDiscover.Presentation.SquadBattle
{
    /// <summary>
    /// Orquestrador da partida RTS: monta o campo (terreno texturizado, luz, pós, decoração), mantém as views
    /// sincronizadas com a simulação, traduz eventos em efeitos/alertas e alimenta o HUD. O input fica no parcial .Input.
    /// </summary>
    public sealed partial class SquadBattleController : MonoBehaviour
    {
        public const int WorldLayer = 29;

        public static SquadBattleController Active { get; private set; }
        public SquadBattleSession Session { get; private set; }
        private SquadBattleSim Sim => Session.Sim;
        private SquadFaction Human => Session.Human;

        private SquadRtsCamera _cam;
        private SquadHud _hud;
        private SquadFogAndMinimap _fog;
        private Transform _world, _unitsRoot, _fxRoot, _decorRoot;
        private Texture2D _groundTex;
        private readonly Dictionary<int, SquadEntityView> _views = new Dictionary<int, SquadEntityView>();
        private readonly List<SquadEntityView> _dying = new List<SquadEntityView>();
        private readonly List<(GameObject go, int tx, int tz)> _decor = new List<(GameObject, int, int)>();
        private readonly List<FxItem> _fx = new List<FxItem>();
        private float _panelTimer, _fogTimer, _miniTimer, _decorTimer;
        private bool _ended;
        private int _lastSelectionVersion = -1;
        private Vector3? _lastAlertPos;
        private GameObject _rallyMarker;

        private sealed class FxItem
        {
            public GameObject Go;
            public float T, Life;
            public Action<FxItem, float> Tick;
            public Vector3 A, B;
            public Color Color;
        }

        public void Init(IList<string> partyIds, string protagonistName, SquadAiDifficulty difficulty)
        {
            Active = this;
            Session = new SquadBattleSession(partyIds, protagonistName, difficulty);
            BuildWorld();
            foreach (var e in Sim.Entities) EnsureView(e);
            var start = Session.Map.ExpeditionStart;
            _cam = SquadRtsCamera.Create(transform, new Vector3(start.X + 6f, 0f, start.Z + 6f), Session.Map.WorldSize);
            _cam.Cam.cullingMask = 1 << WorldLayer;
            SquadRtsCamera.CreatePostVolume(transform);
            EnsureEventSystem();
            _hud = SquadHud.Create(transform);
            _hud.MinimapImage.texture = _fog.MinimapTexture;
            _hud.OnHeroCardClicked = OnHeroCard;
            _hud.OnSelectionCardClicked = id => { Session.Selection.SetSingle(id); };
            _hud.OnQueueSlotClicked = OnQueueSlot;
            _hud.OnIdleWorkerClicked = SelectIdleWorker;
            _hud.OnMenuClicked = OpenPauseMenu;
            _hud.PushAlert("Fenda de Aurora — destrua todas as construções da Legião do Vazio!");
            _hud.PushAlert("Seus campeões chegaram: arraste para selecionar, botão direito para mover/atacar.", new Color(0.7f, 1f, 0.8f));
            if (Session.HeroIds.Count > 0) Session.Selection.SetSingle(Session.HeroIds[0]);
            SetLayerRecursive(gameObject, WorldLayer, includeUi: false);
        }

        private void OnDestroy() { if (Active == this) Active = null; }

        private static void EnsureEventSystem()
        {
            if (EventSystem.current != null && EventSystem.current.isActiveAndEnabled) return;
            var go = new GameObject("SquadEventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            go.transform.SetParent(Active != null ? Active.transform : null, false);
        }

        public static void SetLayerRecursive(GameObject go, int layer, bool includeUi = true)
        {
            if (go == null) return;
            if (!includeUi && go.GetComponent<RectTransform>() != null) return;
            go.layer = layer;
            foreach (Transform c in go.transform) SetLayerRecursive(c.gameObject, layer, includeUi);
        }

        // ── Mundo ────────────────────────────────────────────────────

        private void BuildWorld()
        {
            _world = new GameObject("World").transform; _world.SetParent(transform, false);
            _unitsRoot = new GameObject("Entities").transform; _unitsRoot.SetParent(_world, false);
            _fxRoot = new GameObject("Fx").transform; _fxRoot.SetParent(_world, false);
            _decorRoot = new GameObject("Decor").transform; _decorRoot.SetParent(_world, false);
            float size = Session.Map.WorldSize;

            // Terreno: textura dedicada se existir (Resources/Textures/SquadBattle/Ground_FendaDeAurora), senão procedural.
            var custom = Resources.Load<Texture2D>("Textures/SquadBattle/Ground_FendaDeAurora");
            _groundTex = BuildGroundTextureSafe(custom);
            var ground = GameObject.CreatePrimitive(PrimitiveType.Quad);
            ground.name = "Ground";
            Destroy(ground.GetComponent<Collider>());
            ground.transform.SetParent(_world, false);
            ground.transform.position = new Vector3(size * 0.5f, 0f, size * 0.5f);
            ground.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            ground.transform.localScale = new Vector3(size, size, 1f);
            var gm = new Material(SquadVisualKit.LitShader) { name = "SquadGround" };
            gm.SetTexture("_BaseMap", custom != null ? custom : _groundTex); gm.mainTexture = custom != null ? custom : _groundTex;
            gm.SetColor("_BaseColor", Color.white);
            if (gm.HasProperty("_Smoothness")) gm.SetFloat("_Smoothness", 0.12f);
            ground.GetComponent<MeshRenderer>().sharedMaterial = gm;
            // Saia escura além do mapa
            var skirt = GameObject.CreatePrimitive(PrimitiveType.Quad);
            skirt.name = "Skirt"; Destroy(skirt.GetComponent<Collider>());
            skirt.transform.SetParent(_world, false);
            skirt.transform.position = new Vector3(size * 0.5f, -0.05f, size * 0.5f);
            skirt.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            skirt.transform.localScale = new Vector3(size * 4f, size * 4f, 1f);
            skirt.GetComponent<MeshRenderer>().sharedMaterial = SquadVisualKit.Lit(new Color(0.05f, 0.07f, 0.08f), 0f, 0.05f);

            // Luz e atmosfera
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.transform.SetParent(_world, false);
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.93f, 0.82f);
            sun.intensity = 1.35f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.75f;
            sun.cullingMask = 1 << WorldLayer;
            sun.transform.rotation = Quaternion.Euler(52f, 28f, 0f);
            var rim = new GameObject("Rim").AddComponent<Light>();
            rim.transform.SetParent(_world, false);
            rim.type = LightType.Directional;
            rim.color = new Color(0.45f, 0.6f, 1f);
            rim.intensity = 0.35f;
            rim.shadows = LightShadows.None;
            rim.cullingMask = 1 << WorldLayer;
            rim.transform.rotation = Quaternion.Euler(30f, 220f, 0f);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.42f, 0.5f, 0.62f);
            RenderSettings.ambientEquatorColor = new Color(0.32f, 0.36f, 0.38f);
            RenderSettings.ambientGroundColor = new Color(0.14f, 0.13f, 0.14f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.05f, 0.07f, 0.11f);
            RenderSettings.fogStartDistance = 90f;
            RenderSettings.fogEndDistance = 220f;
            RenderSettings.skybox = null;

            // Decoração (árvores, rochas, cordilheiras de cristal)
            var tree = Resources.Load<GameObject>("Models/Props/tree");
            var crystal = Resources.Load<GameObject>("Models/Props/CrystalCluster");
            var rockMat = SquadVisualKit.Lit(new Color(0.24f, 0.23f, 0.27f), 0.05f, 0.18f);
            var rockMat2 = SquadVisualKit.Lit(new Color(0.32f, 0.29f, 0.30f), 0.05f, 0.22f);
            int k = 0;
            foreach (var d in Session.Map.Decor)
            {
                GameObject go;
                if (d.Kind == "tree" && tree != null)
                {
                    go = Instantiate(tree, _decorRoot);
                    go.transform.position = new Vector3(d.Pos.X, 0f, d.Pos.Z);
                    go.transform.rotation = Quaternion.Euler(0f, d.YawDeg, 0f);
                    SquadVisualKit.FitToHeight(go.transform, 5.5f * d.Scale);
                }
                else
                {
                    go = new GameObject(d.Kind);
                    go.transform.SetParent(_decorRoot, false);
                    go.transform.position = new Vector3(d.Pos.X, 0f, d.Pos.Z);
                    float s = d.Scale;
                    var m = (k++ % 2 == 0) ? rockMat : rockMat2;
                    SquadVisualKit.Prim(PrimitiveType.Sphere, "R0", go.transform, new Vector3(0f, s * 0.35f, 0f), new Vector3(s * 2.2f, s * 1.3f, s * 1.9f), m, new Vector3(8f, d.YawDeg, 4f));
                    SquadVisualKit.Prim(PrimitiveType.Sphere, "R1", go.transform, new Vector3(s * 0.6f, s * 0.25f, s * 0.3f), new Vector3(s * 1.3f, s * 0.9f, s * 1.2f), m, new Vector3(-6f, d.YawDeg + 40f, 10f));
                    if (d.Kind == "cliff")
                    {
                        SquadVisualKit.Prim(PrimitiveType.Cube, "Spire", go.transform, new Vector3(-s * 0.3f, s * 0.9f, 0f), new Vector3(s * 0.7f, s * 1.9f, s * 0.8f), m, new Vector3(6f, d.YawDeg, -8f));
                        if (crystal != null && (k % 3 == 0))
                        {
                            var c = Instantiate(crystal, go.transform);
                            c.transform.localPosition = new Vector3(s * 0.5f, s * 0.6f, -s * 0.4f);
                            SquadVisualKit.FitToHeight(c.transform, 1.6f);
                        }
                    }
                }
                _decor.Add((go, Sim.Grid.TileX(d.Pos.X), Sim.Grid.TileZ(d.Pos.Z)));
            }

            _fog = new SquadFogAndMinimap(Sim, Human, custom != null && custom.isReadable ? custom : _groundTex, _world);
            _rallyMarker = new GameObject("RallyMarker");
            _rallyMarker.transform.SetParent(_world, false);
            SquadVisualKit.Prim(PrimitiveType.Cylinder, "Pole", _rallyMarker.transform, new Vector3(0f, 1f, 0f), new Vector3(0.08f, 1f, 0.08f), SquadVisualKit.Lit(Color.white, 0.6f, 0.6f));
            SquadVisualKit.Prim(PrimitiveType.Cube, "Flag", _rallyMarker.transform, new Vector3(0.35f, 1.75f, 0f), new Vector3(0.7f, 0.45f, 0.04f), SquadVisualKit.Lit(SquadVisualKit.ExpeditionColor, 0f, 0.6f, SquadVisualKit.ExpeditionColor));
            _rallyMarker.SetActive(false);
        }

        private Texture2D BuildGroundTextureSafe(Texture2D custom)
        {
            if (custom != null && custom.isReadable) return custom;
            return SquadVisualKit.BuildGroundTexture(Sim, Session.Map, 1024);
        }

        private SquadEntityView EnsureView(SquadEntity e)
        {
            if (e == null || _views.ContainsKey(e.Id)) return null;
            var v = SquadEntityView.Create(e, _unitsRoot);
            if (v.Anim != null) v.Anim.UseUnscaledTime = true;
            SetLayerRecursive(v.gameObject, WorldLayer);
            _views[e.Id] = v;
            return v;
        }

        // ── Loop ─────────────────────────────────────────────────────

        private void Update()
        {
            if (Session == null) return;
            float dt = Mathf.Min(0.1f, Time.unscaledDeltaTime);
            Session.Paused = _hud.ModalOpen || _ended;
            Session.Advance(dt);
            foreach (var ev in Session.FrameEvents) HandleEvent(ev);
            SyncViews(dt);
            TickFx(dt);
            if (!_ended) TickInput(dt);
            _cam.Tick(dt, _hud.IsPointerOverHud(MousePos()), !_hud.ModalOpen);
            RefreshHud(dt);
        }

        private void SyncViews(float dt)
        {
            foreach (var e in Sim.Entities)
            {
                if (!_views.TryGetValue(e.Id, out var v))
                {
                    if (e.IsHero && e.HeroDead) continue;
                    v = EnsureView(e);
                    if (v == null) continue;
                }
                if (e.IsHero && e.HeroDead) continue;
                bool visible = Sim.IsVisibleTo(Human, e);
                v.SetVisible(visible);
                if (e.IsBuilding || e.IsResource)
                {
                    bool live = e.Faction == Human || Sim.IsTileVisible(Human, Sim.Grid.TileX(e.Pos.X), Sim.Grid.TileZ(e.Pos.Z));
                    v.SetMemoryTint(visible && !live);
                }
                v.SetSelected(Session.Selection.Selected.Contains(e.Id));
                v.Sync(e, dt, false);
            }
            for (int i = _dying.Count - 1; i >= 0; i--)
            {
                if (_dying[i] == null || !_dying[i].TickDeath(dt)) { if (_dying[i] != null) Destroy(_dying[i].gameObject); _dying.RemoveAt(i); }
            }
            _decorTimer -= dt;
            if (_decorTimer <= 0f)
            {
                _decorTimer = 0.3f;
                foreach (var d in _decor) if (d.go != null) { bool on = !Sim.FogEnabled || Sim.Fog.IsExplored(Human, d.tx, d.tz); if (d.go.activeSelf != on) d.go.SetActive(on); }
            }
        }

        private void RemoveView(int id, bool animateDeath)
        {
            if (!_views.TryGetValue(id, out var v)) return;
            _views.Remove(id);
            if (v == null) return;
            if (animateDeath) { v.BeginDeath(); _dying.Add(v); }
            else Destroy(v.gameObject);
        }

        // ── Eventos → efeitos ────────────────────────────────────────

        private void HandleEvent(SquadEvent ev)
        {
            switch (ev.Type)
            {
                case SquadEventType.Spawned:
                    EnsureView(Sim.Get(ev.SourceId));
                    break;
                case SquadEventType.Died:
                {
                    var e = Sim.Get(ev.SourceId);
                    bool wasResource = e == null && ev.Faction == SquadFaction.Neutral && _views.TryGetValue(ev.SourceId, out var rv) && rv.Kind == SquadEntityKind.Resource;
                    if (_views.TryGetValue(ev.SourceId, out var dv) && dv.Kind == SquadEntityKind.Building) SpawnBurst(ToWorld(ev.Point) + Vector3.up * 2f, new Color(1f, 0.55f, 0.2f), 6f, 0.9f);
                    RemoveView(ev.SourceId, !wasResource);
                    if (e != null && e.IsHero && e.Faction == Human) _hud.PushAlert(e.NamePt + " caiu! Renasce no Bastião em " + Mathf.CeilToInt(e.ReviveTimer) + " s.", new Color(1f, 0.5f, 0.45f));
                    break;
                }
                case SquadEventType.Attack:
                {
                    var src = Sim.Get(ev.SourceId);
                    if (src == null) break;
                    if (_views.TryGetValue(src.Id, out var sv) && src.IsUnitLike) sv.TriggerAttack(src);
                    bool seen = Sim.IsVisibleTo(Human, src) || Sim.IsTileVisible(Human, Sim.Grid.TileX(ev.Point.X), Sim.Grid.TileZ(ev.Point.Z));
                    if (!seen) break;
                    var from = sv != null ? sv.transform.position + Vector3.up * (src.IsBuilding ? src.Building.ModelHeight * 0.9f : 1.2f) : ToWorld(src.Pos) + Vector3.up;
                    var to = ToWorld(ev.Point) + Vector3.up * 1f;
                    var col = SquadVisualKit.FactionColor(src.Faction);
                    if (ev.Amount == 1) SpawnProjectile(from, to, col, src.Unit != null && src.Unit.SplashRadius > 0f);
                    else SpawnBurst(to, col, 0.9f, 0.18f);
                    break;
                }
                case SquadEventType.Cast:
                {
                    var src = Sim.Get(ev.SourceId);
                    if (src == null) break;
                    var at = ToWorld(ev.Point);
                    if (_views.TryGetValue(src.Id, out var cv)) cv.TriggerCast(ev.Text, at);
                    if (!Sim.IsVisibleTo(Human, src)) break;
                    if (ev.Amount < 0) { SpawnBurst(at + Vector3.up, new Color(0.5f, 1f, 0.6f), 1.2f, 0.45f); break; }
                    var a = src.Hero != null && ev.Amount < src.Hero.Abilities.Count ? src.Hero.Abilities[ev.Amount] : null;
                    if (a == null) break;
                    switch (a.Kind)
                    {
                        case SquadAbilityKind.AreaDamage: SpawnRing(at, new Color(1f, 0.55f, 0.25f), a.Radius * 2f, 0.6f); SpawnBurst(at + Vector3.up, new Color(1f, 0.7f, 0.3f), a.Radius, 0.5f); break;
                        case SquadAbilityKind.Heal: SpawnRing(ToWorld(src.Pos), new Color(0.4f, 1f, 0.55f), a.Radius * 2f, 0.8f); break;
                        case SquadAbilityKind.Rally: SpawnRing(ToWorld(src.Pos), SquadVisualKit.ExpeditionAccent, (a.Radius + 2f) * 2f, 0.8f); break;
                        case SquadAbilityKind.Stun: SpawnBurst(at + Vector3.up * 1.5f, new Color(0.7f, 0.8f, 1f), 1.8f, 0.5f); break;
                        default: SpawnProjectile(ToWorld(src.Pos) + Vector3.up * 1.4f, at + Vector3.up, SquadVisualKit.FactionAccent(src.Faction) * 1.5f, true); break;
                    }
                    if (src.Faction == Human) _hud.PushAlert(src.NamePt + ": " + a.NamePt, new Color(0.85f, 0.9f, 1f));
                    break;
                }
                case SquadEventType.LevelUp:
                {
                    var h = Sim.Get(ev.SourceId);
                    if (h == null) break;
                    SpawnPillar(ToWorld(h.Pos), new Color(1f, 0.85f, 0.35f));
                    if (h.Faction == Human)
                    {
                        string unlock = "";
                        if (h.Hero != null) foreach (var ab in h.Hero.Abilities) if (ab.RequiredHeroLevel == ev.Amount) unlock = "  Nova habilidade: " + ab.NamePt + "!";
                        _hud.PushAlert(h.NamePt + " alcançou o nível " + ev.Amount + "!" + unlock, new Color(1f, 0.85f, 0.35f));
                    }
                    break;
                }
                case SquadEventType.BuildingComplete:
                    if (ev.Faction == Human) _hud.PushAlert("Construção concluída: " + ev.Text, new Color(0.6f, 1f, 0.75f));
                    break;
                case SquadEventType.ResearchComplete:
                    if (ev.Faction == Human) _hud.PushAlert("Pesquisa concluída: " + ev.Text + " (nível " + ev.Amount + ")", new Color(0.6f, 0.9f, 1f));
                    break;
                case SquadEventType.Alert:
                    if (ev.Faction == Human) _hud.PushAlert(ev.Text, new Color(1f, 0.75f, 0.45f));
                    break;
                case SquadEventType.UnderAttack:
                    if (ev.Faction == Human) { _hud.PushAlert(ev.Text + "  (Espaço para ir até lá)", new Color(1f, 0.4f, 0.4f)); _fog.Ping(new Vector2(ev.Point.X, ev.Point.Z)); _lastAlertPos = ToWorld(ev.Point); }
                    break;
                case SquadEventType.HeroRevived:
                    RemoveView(ev.SourceId, false);
                    EnsureView(Sim.Get(ev.SourceId));
                    if (ev.Faction == Human) _hud.PushAlert(ev.Text + " voltou ao campo de batalha!", new Color(1f, 0.85f, 0.35f));
                    break;
                case SquadEventType.Victory:
                case SquadEventType.Defeat:
                    ShowEndScreen(ev.Type == SquadEventType.Victory);
                    break;
            }
        }

        private static Vector3 ToWorld(Vec2 p) => new Vector3(p.X, 0f, p.Z);

        // Efeitos leves (tempo não escalado, sem partículas pesadas)
        private FxItem AddFx(GameObject go, float life, Action<FxItem, float> tick)
        {
            SetLayerRecursive(go, WorldLayer);
            go.transform.SetParent(_fxRoot, true);
            var f = new FxItem { Go = go, Life = life, Tick = tick };
            _fx.Add(f);
            return f;
        }

        private void TickFx(float dt)
        {
            for (int i = _fx.Count - 1; i >= 0; i--)
            {
                var f = _fx[i];
                f.T += dt;
                if (f.Go == null || f.T >= f.Life) { if (f.Go != null) Destroy(f.Go); _fx.RemoveAt(i); continue; }
                f.Tick?.Invoke(f, f.T / f.Life);
            }
        }

        private void SpawnProjectile(Vector3 from, Vector3 to, Color c, bool heavy)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(go.GetComponent<Collider>());
            go.transform.position = from;
            float s = heavy ? 0.55f : 0.22f;
            go.transform.localScale = new Vector3(s, s, s * 3.2f);
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = SquadVisualKit.Lit(c, 0f, 0.9f, c * 4f);
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            float life = Mathf.Clamp(Vector3.Distance(from, to) / (heavy ? 18f : 40f), 0.08f, 0.6f);
            var f = AddFx(go, life, (fx, t) =>
            {
                var p = Vector3.Lerp(fx.A, fx.B, t) + Vector3.up * Mathf.Sin(t * Mathf.PI) * (fx.Color.a > 0.9f ? 2.5f : 0.3f);
                fx.Go.transform.LookAt(p + (fx.B - fx.A));
                fx.Go.transform.position = p;
            });
            f.A = from; f.B = to; f.Color = new Color(c.r, c.g, c.b, heavy ? 1f : 0.5f);
            if (heavy) StartCoroutineFree(life, () => { SpawnBurst(to, c, 2.5f, 0.45f); });
        }

        private void StartCoroutineFree(float delay, Action a)
        {
            var go = new GameObject("Delay");
            AddFx(go, delay, null).Tick = (fx, t) => { if (t >= 0.97f && fx.Life > 0f) { fx.Life = -1f; a(); } };
        }

        private void SpawnBurst(Vector3 at, Color c, float size, float life)
        {
            var go = new GameObject("Burst");
            go.transform.position = at;
            var q = SquadVisualKit.GroundQuad("Flash", go.transform, 1f, SquadVisualKit.Transparent(new Color(c.r, c.g, c.b, 0.9f), SquadVisualKit.GlowTexture, true, 20), 0f);
            q.transform.localRotation = Quaternion.identity;
            AddFx(go, life, (fx, t) =>
            {
                if (_cam != null) fx.Go.transform.rotation = _cam.transform.rotation;
                float k = size * (0.4f + t * 0.9f);
                fx.Go.transform.localScale = new Vector3(k, k, k);
                var mr = fx.Go.GetComponentInChildren<MeshRenderer>();
                if (mr != null) { var m = mr.material; var cc = m.color; cc.a = 0.9f * (1f - t); m.color = cc; if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", cc); }
            });
        }

        private void SpawnRing(Vector3 at, Color c, float size, float life)
        {
            var go = new GameObject("Ring");
            go.transform.position = at + Vector3.up * 0.06f;
            SquadVisualKit.GroundQuad("R", go.transform, 1f, SquadVisualKit.Transparent(new Color(c.r, c.g, c.b, 1f), SquadVisualKit.RingTexture, true, 20), 0f);
            AddFx(go, life, (fx, t) =>
            {
                float k = size * Mathf.Lerp(0.3f, 1f, Mathf.Sqrt(t));
                fx.Go.transform.localScale = new Vector3(k, 1f, k);
                var mr = fx.Go.GetComponentInChildren<MeshRenderer>();
                if (mr != null) { var m = mr.material; var cc = m.color; cc.a = 1f - t; m.color = cc; if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", cc); }
            });
        }

        private void SpawnPillar(Vector3 at, Color c)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(go.GetComponent<Collider>());
            go.transform.position = at + Vector3.up * 3f;
            go.GetComponent<MeshRenderer>().sharedMaterial = SquadVisualKit.Transparent(new Color(c.r, c.g, c.b, 0.55f), SquadVisualKit.GlowTexture, true, 15);
            AddFx(go, 1.4f, (fx, t) =>
            {
                float w = Mathf.Lerp(1.6f, 0.2f, t);
                fx.Go.transform.localScale = new Vector3(w, 3f + t * 2f, w);
            });
            SpawnRing(at, c, 5f, 1f);
        }

        public void SpawnOrderMarker(Vector3 at, Color c) => SpawnRing(at, c, 1.8f, 0.45f);

        // ── HUD ─────────────────────────────────────────────────────

        private void RefreshHud(float dt)
        {
            var p = Sim.Player(Human);
            int idle = 0;
            foreach (var e in Sim.Entities) if (e.Faction == Human && e.IsWorker && e.Order.Type == SquadOrderType.None) idle++;
            _hud.SetResources(p.Minerals, p.Metals, p.SupplyUsed, p.SupplyCap, Sim.Time, idle);

            // Barras de vida flutuantes
            _hud.BeginBars();
            bool showAll = UnityEngine.InputSystem.Keyboard.current != null && UnityEngine.InputSystem.Keyboard.current.altKey.isPressed;
            foreach (var e in Sim.Entities)
            {
                if (e.IsResource || !e.Alive) continue;
                bool sel = Session.Selection.Selected.Contains(e.Id);
                if (!showAll && !sel && e.Hp >= e.MaxHp - 0.5f && !e.IsHero && !(e.IsBuilding && e.UnderConstruction)) continue;
                if (!Sim.IsVisibleTo(Human, e) || !_views.TryGetValue(e.Id, out var v)) continue;
                var sp = _cam.Cam.WorldToScreenPoint(v.TopPosition);
                if (sp.z < 0f || sp.x < -50 || sp.x > Screen.width + 50 || sp.y < -50 || sp.y > Screen.height + 50) continue;
                var col = e.Faction == Human ? Color.Lerp(new Color(1f, 0.3f, 0.2f), new Color(0.3f, 0.95f, 0.4f), e.Hp01) : e.Faction == SquadFaction.Neutral ? new Color(1f, 0.8f, 0.25f) : new Color(1f, 0.25f, 0.35f);
                if (e.IsBuilding && e.UnderConstruction) col = new Color(0.5f, 0.75f, 1f);
                float w = e.IsBuilding ? 40f + e.Footprint * 18f : e.IsHero ? 70f : 44f;
                _hud.DrawBar(new Vector2(sp.x, sp.y), w, e.IsBuilding && e.UnderConstruction ? e.BuildProgress : e.Hp01, col);
            }
            _hud.EndBars();

            _panelTimer -= dt;
            if (_panelTimer <= 0f || _lastSelectionVersion != Session.Selection.Version)
            {
                _panelTimer = 0.12f;
                _lastSelectionVersion = Session.Selection.Version;
                RefreshSelectionPanel();
                _hud.SetCommands(BuildCommands());
                RefreshHeroCards();
                RefreshRallyMarker();
            }
            _fogTimer -= dt;
            if (_fogTimer <= 0f) { _fogTimer = 0.08f; _fog.UpdateFog(0.08f); }
            _miniTimer -= dt;
            if (_miniTimer <= 0f) { _miniTimer = 0.2f; _fog.UpdateMinimap(_cam, Session.Selection.Selected); }
        }

        private void RefreshRallyMarker()
        {
            var prim = Session.Selection.Primary(Sim, _subgroup);
            bool show = prim != null && prim.IsBuilding && prim.Faction == Human && prim.HasRally && prim.Building.Trains.Length > 0;
            _rallyMarker.SetActive(show);
            if (show) _rallyMarker.transform.position = ToWorld(prim.RallyPoint);
        }

        private void RefreshHeroCards()
        {
            var cards = new List<SquadHeroCardData>();
            foreach (var id in Session.HeroIds)
            {
                var h = Sim.Get(id);
                if (h == null) continue;
                int lvl = h.Level;
                int cur = SquadCombatRules.HeroXpThresholds[Mathf.Clamp(lvl - 1, 0, 9)];
                int next = lvl >= SquadCombatRules.MaxHeroLevel ? cur : SquadCombatRules.HeroXpThresholds[lvl];
                cards.Add(new SquadHeroCardData
                {
                    EntityId = id, Name = h.NamePt, Level = lvl, Hp01 = h.Hp01, Mp01 = h.MaxMana > 0 ? h.Mana / h.MaxMana : 0f,
                    Xp01 = next > cur ? (h.Xp - cur) / (float)(next - cur) : 1f, Dead = h.HeroDead, ReviveSeconds = h.ReviveTimer,
                    Selected = Session.Selection.Selected.Contains(id),
                });
            }
            _hud.SetHeroCards(cards);
        }

        private static string AttackTypePt(SquadAttackType t)
        {
            switch (t) { case SquadAttackType.Pierce: return "Perfurante"; case SquadAttackType.Siege: return "Cerco"; case SquadAttackType.Magic: return "Mágico"; case SquadAttackType.Chaos: return "Caos"; case SquadAttackType.Hero: return "Herói"; default: return "Normal"; }
        }

        private static string ArmorTypePt(SquadArmorType t)
        {
            switch (t) { case SquadArmorType.Light: return "Leve"; case SquadArmorType.Heavy: return "Pesada"; case SquadArmorType.Fortified: return "Fortificada"; case SquadArmorType.Hero: return "Herói"; case SquadArmorType.Unarmored: return "Sem armadura"; default: return "Média"; }
        }

        private static string Initials(string name)
        {
            if (string.IsNullOrEmpty(name)) return "?";
            var parts = name.Split(' ');
            return parts.Length > 1 && parts[1].Length > 0 ? (parts[0].Substring(0, 1) + parts[parts.Length - 1].Substring(0, 1)).ToUpperInvariant() : name.Substring(0, Math.Min(2, name.Length)).ToUpperInvariant();
        }

        private void RefreshSelectionPanel()
        {
            var sel = Session.Selection;
            var ids = new List<int>();
            foreach (var id in sel.Selected) if (Sim.GetAlive(id) != null) ids.Add(id);
            if (ids.Count == 0) { _hud.ShowNothing(); return; }
            if (ids.Count > 1)
            {
                var items = new List<(int, string, float, bool)>();
                var prim = sel.Primary(Sim, _subgroup);
                var ents = new List<SquadEntity>();
                foreach (var id in ids) ents.Add(Sim.Get(id));
                ents.Sort((a, b) => SquadSelection.SortKey(a).CompareTo(SquadSelection.SortKey(b)));
                foreach (var e in ents) items.Add((e.Id, e.IsHero ? e.NamePt + "\nNv " + e.Level : e.NamePt, e.Hp01, prim != null && e.RoleKey == prim.RoleKey));
                _hud.ShowMulti(items);
                return;
            }
            var en = Sim.Get(ids[0]);
            Texture portrait = Resources.Load<Texture2D>("UI/SquadBattle/Portraits/" + (en.IsHero ? "hero_" + en.Hero?.HeroId : en.DefId));
            string hpText = en.IsResource ? "Restante: " + en.ResourceAmount + " / " + en.ResourceMax : "Vida " + Mathf.CeilToInt(en.Hp) + " / " + Mathf.CeilToInt(en.MaxHp) + (en.MaxMana > 0 ? "   Mana " + Mathf.FloorToInt(en.Mana) + " / " + Mathf.FloorToInt(en.MaxMana) : "");
            string stats;
            var queue = new List<(string, float)>();
            float xp01 = -1f;
            if (en.IsResource) stats = en.ResourceType == PlanetResourceType.Metals ? "Veio de metal: coletores extraem 4 por viagem." : "Campo de cristal: coletores extraem 8 por viagem.";
            else if (en.IsBuilding)
            {
                stats = en.Building.DescriptionPt + "\nArmadura " + en.Building.Armor + " (Fortificada)" + (en.Building.AttackDamage > 0 ? "   Dano " + en.Building.AttackDamage + "   Alcance " + en.Building.AttackRange : "") + (en.Building.SupplyProvided > 0 ? "   +" + en.Building.SupplyProvided + " suprimento" : "");
                if (en.UnderConstruction) stats = "Em construção: " + Mathf.RoundToInt(en.BuildProgress * 100f) + "%\n" + stats;
                foreach (var item in en.Production)
                {
                    string nm = item.IsUpgrade ? (SquadCatalog.Upgrade(item.Id)?.NamePt ?? item.Id) : (SquadCatalog.Unit(item.Id)?.NamePt ?? item.Id);
                    queue.Add((nm, item.Progress01));
                }
            }
            else
            {
                var u = en.Unit;
                stats = "Dano " + Sim.EffectiveDamage(en) + " (" + AttackTypePt(u.AttackType) + ")   Armadura " + Sim.EffectiveArmor(en).ToString("0.#") + " (" + ArmorTypePt(u.ArmorType) + ")\nAlcance " + u.AttackRange.ToString("0.#") + "   Velocidade " + u.MoveSpeed.ToString("0.#") + (en.IsWorker && en.Carry > 0 ? "   Carregando " + en.Carry : "");
                if (en.IsHero)
                {
                    int lvl = en.Level;
                    int cur = SquadCombatRules.HeroXpThresholds[Mathf.Clamp(lvl - 1, 0, 9)];
                    int next = lvl >= SquadCombatRules.MaxHeroLevel ? cur : SquadCombatRules.HeroXpThresholds[lvl];
                    xp01 = next > cur ? (en.Xp - cur) / (float)(next - cur) : 1f;
                    stats = "Campeão nível " + lvl + "   XP " + en.Xp + (next > cur ? " / " + next : " (máx.)") + "\n" + stats;
                }
                else stats += "\n" + u.DescriptionPt;
                if (en.Faction == SquadFaction.Neutral) stats += "\nCriatura nível " + u.Level + " — XP para campeões e cristais de recompensa.";
            }
            string title = en.IsHero ? en.NamePt + "  —  " + (en.Faction == Human ? "Campeão da Party" : "Campeão inimigo") : en.NamePt;
            if (!en.IsResource && en.Faction != Human) title += en.Faction == SquadFaction.Neutral ? "  (neutro)" : "  (inimigo)";
            _hud.ShowSingle(title, Initials(en.NamePt), portrait, en.IsResource ? (en.ResourceMax > 0 ? en.ResourceAmount / (float)en.ResourceMax : 0f) : en.Hp01, hpText,
                en.MaxMana > 0 ? en.Mana / en.MaxMana : -1f, xp01, stats, en.Faction == Human ? queue : null);
        }

        // ── Fim de jogo ─────────────────────────────────────────────

        private void ShowEndScreen(bool victory)
        {
            if (_ended) return;
            _ended = true;
            Sim.ComputeRewards(Human, out int metals, out int minerals, out int organic);
            var p = Sim.Player(Human);
            int maxLvl = 1; foreach (var id in Session.HeroIds) { var h = Sim.Get(id); if (h != null) maxLvl = Mathf.Max(maxLvl, h.Level); }
            int camps = 0; foreach (var c in Sim.Camps) if (c.Cleared) camps++;
            int s = Mathf.FloorToInt(Sim.Time);
            string body = (victory ? "A Legião do Vazio foi expulsa da Fenda de Aurora!" : "O Bastião ANU caiu. A Legião tomou a Fenda de Aurora.") +
                "\n\nDuração: " + (s / 60) + " min " + (s % 60) + " s" +
                "\nInimigos derrotados: " + p.Kills + "   Perdas: " + p.Losses +
                "\nCristais coletados: " + p.MineralsGathered + "   Metal coletado: " + p.MetalsGathered +
                "\nAcampamentos limpos: " + camps + "   Maior nível de campeão: " + maxLvl +
                "\n\n<color=#ffd77a>Recompensa para a sua base:</color>  +" + metals + " Metais   +" + minerals + " Minerais   +" + organic + " Matéria Orgânica";
            _hud.ShowModal(victory ? "VITÓRIA" : "DERROTA", body,
                ("Voltar ao menu", () => SquadBattleLauncher.Exit(true, metals, minerals, organic)));
        }

        private void OpenPauseMenu()
        {
            if (_ended) return;
            if (_hud.ModalOpen) { _hud.HideModal(); return; }
            _hud.ShowModal("PAUSA", "Batalha de Esquadrão — Fenda de Aurora\n\nDestrua todas as construções da Legião do Vazio. Seus campeões ganham níveis lutando contra criaturas e inimigos.",
                ("Continuar", () => _hud.HideModal()),
                ("Controles", ShowHelp),
                ("Desistir", () => SquadBattleLauncher.Exit(false, 0, 0, 0)));
        }

        private void ShowHelp()
        {
            _hud.ShowModal("CONTROLES",
                "Arrastar: caixa de seleção (prioriza unidades)   •   Shift: somar à seleção\n" +
                "Duplo clique / Ctrl+clique: todos do mesmo tipo na tela\n" +
                "Botão direito: mover, atacar, coletar, entregar, ponto de encontro (Shift enfileira)\n" +
                "A: atacar-mover   S: parar   H: segurar posição   P: patrulhar   M: mover\n" +
                "Trabalhador: B construir, G coletar, C devolver carga\n" +
                "Campeões: F1 / F2 / F3 (duas vezes centraliza)   Q W E R: habilidades\n" +
                "Ctrl+1..9 grava grupo, 1..9 chama (duas vezes centraliza), Shift+N soma\n" +
                "Tab: próximo subgrupo   Espaço: último alerta   . : trabalhador ocioso\n" +
                "Setas / bordas da tela / botão do meio: câmera   Roda: zoom   Alt+roda: girar\n" +
                "Alt: mostrar todas as barras de vida   Esc: cancelar / pausa   F11: esta ajuda",
                ("Voltar", OpenPauseMenuFromHelp));
        }

        private void OpenPauseMenuFromHelp() { _hud.HideModal(); OpenPauseMenu(); }
    }
}
