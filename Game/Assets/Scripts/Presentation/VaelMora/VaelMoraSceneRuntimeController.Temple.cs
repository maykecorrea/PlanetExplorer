using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.VaelMora;
using PlanetDiscover.Presentation.Input;
using UnityEngine;

namespace PlanetDiscover.Presentation.VaelMora
{
    public sealed partial class VaelMoraSceneRuntimeController
    {
        // ================================================================ diálogo (bloqueante) + banter / legendas de boss (não bloqueantes)
        private readonly Queue<VaelMoraLine> _dlgQueue = new Queue<VaelMoraLine>();
        private Action _dlgDone;
        private VaelMoraLine _dlgLine;
        private float _dlgT, _dlgGuard;
        private VmMode _modeBeforeDialogue = VmMode.Surface;
        private string _bossSubSpeaker, _bossSubText;
        private float _bossSubTimer;
        public bool InDialogue => Mode == VmMode.Dialogue;

        public void ShowBossCombatSubtitle(VaelMoraLine line, float seconds = 4.5f)
        {
            if (line == null) return;
            ShowBossCombatSubtitle(line.SpeakerName(HeroName, Lang), line.Text(Lang), line.AudioId, seconds);
        }

        public void ShowBossCombatSubtitle(string speaker, string text, string audioId = null, float seconds = 4.5f)
        {
            if (string.IsNullOrWhiteSpace(text)) return;
            _bossSubSpeaker = speaker ?? string.Empty;
            _bossSubText = text;
            _bossSubTimer = Mathf.Max(2.5f, seconds);
            _hud?.ShowSubtitle(_bossSubSpeaker, _bossSubText);
            if (Application.isPlaying)
            {
                bool heroIsFemale = Session != null && Session.Journey != null && Session.Journey.HeroIsFemale;
                string charId = VoiceLineService.ResolveCharacterId(_bossSubSpeaker, null, heroIsFemale);
                VoiceLineService.EnsureGlobal()?.PlayLine(charId, _bossSubText, audioId);
            }
        }

        public void PlayScene(VaelMoraScene s, bool outro, Action done)
        {
            Progress.SeenDialogueIds.Add(s.Id + (outro ? ".outro" : ""));
            string stage = outro ? s.OutroStage(Lang, HeroName) : s.Stage(Lang, HeroName);
            PlayLines(outro ? s.OutroLines : s.Lines, done, stage);
        }

        public void PlayLines(List<VaelMoraLine> lines, Action done, string stage = null)
        {
            if (Mode != VmMode.Dialogue) _modeBeforeDialogue = Mode;
            _dlgQueue.Clear();
            if (!string.IsNullOrEmpty(stage))
                _dlgQueue.Enqueue(new VaelMoraLine { Key = "stage", Speaker = "", DirectionPt = stage, DirectionEn = stage, AlreadyLocalizedDirection = true, TextPt = "", TextEn = "", Seconds = 4f });
            foreach (var l in lines) _dlgQueue.Enqueue(l);
            _dlgDone = done;
            Mode = VmMode.Dialogue;
            Banter.Suspended = true;
            _bossSubTimer = 0f;
            _hud?.ShowSubtitle(null, null);
            NextDialogueLine();
        }

        private void NextDialogueLine()
        {
            if (_dlgQueue.Count == 0)
            {
                _hud.HideDialogue();
                if (Application.isPlaying) VoiceLineService.Instance?.Stop();
                Mode = _modeBeforeDialogue;
                Banter.Suspended = false;
                var d = _dlgDone; _dlgDone = null;
                d?.Invoke();
                return;
            }
            _dlgLine = _dlgQueue.Dequeue();
            _dlgT = (_dlgLine.Seconds > 0f ? _dlgLine.Seconds : 4.5f) + 3.5f;
            _dlgGuard = 0.25f;
            string speaker = _dlgLine.SpeakerName(HeroName, Lang);
            string spoken = _dlgLine.Text(Lang);
            _hud.ShowDialogue(speaker, _dlgLine.Direction(Lang, HeroName), spoken, null, -1f);
            if (Application.isPlaying && !string.IsNullOrWhiteSpace(spoken))
            {
                bool heroIsFemale = Session != null && Session.Journey != null && Session.Journey.HeroIsFemale;
                string charId = VoiceLineService.ResolveCharacterId(speaker, null, heroIsFemale);
                VoiceLineService.EnsureGlobal()?.PlayLine(charId, spoken, string.IsNullOrWhiteSpace(_dlgLine.AudioId) ? null : _dlgLine.AudioId);
            }
        }

        private void TickDialogue(float dt)
        {
            if (_hero != null && _camPivot != null && Mode == VmMode.Dialogue)
            {
                float safeDt = Mathf.Max(dt, 0.016f);
                _camPivot.position = Vector3.Lerp(_camPivot.position, _hero.position, 1f - Mathf.Exp(-14f * safeDt));
                _camPivot.rotation = Quaternion.Euler(0f, _camYaw, 0f);
                if (_modeBeforeDialogue != VmMode.Abyss)
                    SyncSurfaceCameraOffsetSafe(safeDt);
                var feet = _hero.position - Vector3.up * _heroFoot;
                HeroRuntimeSpawnAndLocomotion.DriveExplorationAnimation(_heroAnim, Vector3.zero, feet.y, dt, false, SprintSpeed);
            }
            _dlgT -= dt; _dlgGuard -= dt;
            var mouse = UnityEngine.InputSystem.Mouse.current;
            bool leftClickAdvance = mouse != null && mouse.leftButton.wasPressedThisFrame
                && !UIInputBlocker.IsModalOpen
                && !UIInputBlocker.IsSoftMenuOpen
                && !PlanetDiscover.Presentation.UI.HudShortcutsMenu.IsAnyBlockingInput;
            bool keyAdvance = !UIInputBlocker.IsModalOpen && !UIInputBlocker.IsSoftMenuOpen
                && (GameInputBindings.WasPressed(GameInputAction.Interact)
                    || GameInputBindings.WasPressed(GameInputAction.Confirm)
                    || GameInputBindings.WasPressed(GameInputAction.Attack));
            bool advance = _dlgGuard <= 0f && (keyAdvance || leftClickAdvance);
            if (advance || _dlgT <= 0f) NextDialogueLine();
        }

        private void TickBanter(float dt)
        {
            if (Mode != VmMode.Surface && Mode != VmMode.Abyss) return;
            if (_bossSubTimer > 0f)
            {
                _bossSubTimer -= dt;
                if (_bossSubTimer > 0f)
                {
                    _hud.ShowSubtitle(_bossSubSpeaker, _bossSubText);
                    return;
                }
                _bossSubSpeaker = null;
                _bossSubText = null;
            }
            Banter.Tick(dt, Mode == VmMode.Abyss ? VaelMoraZone.AbismoSubmerso : _bannerZone, _heroMovingForBanter, _acidImmuneContact, Temple.Time.IsRapidShifting);
            var l = Banter.Current;
            _hud.ShowSubtitle(l != null ? l.SpeakerName(HeroName, Lang) : null, l != null ? l.Text(Lang) : null);
        }

        // ================================================================ Templo do Pêndulo / Sala dos Dois Tempos
        private bool _pendingChain, _barrierToastShown;
        private GameObject _hazardFx, _beamFx;
        private float _bridgeSlideT = -1f;

        private bool HeroInsideTemple(Vector3 feet) =>
            VmVec2.Distance(new VmVec2(feet.x, feet.z), VaelMoraLayout.TempleHallCenter) < VaelMoraLayout.TempleHallRadius + 2f;

        private void TickTemple(float dt, Vector3 feet)
        {
            if (!Temple.Time.Awakened && VmVec2.Distance(new VmVec2(feet.x, feet.z), VaelMoraLayout.TemplePortico) < 7f)
            {
                Temple.EnterPortico();
            }
            bool partyHigh = FeetY(_hero, _heroFoot) > VaelMoraWorldBuilder.TemplePitFloorY + 1f
                && (!IsAureliaInParty || FeetY(_aurelia, _aurFoot) > VaelMoraWorldBuilder.TemplePitFloorY + 1f)
                && FeetY(_valerius, _valFoot) > VaelMoraWorldBuilder.TemplePitFloorY + 1f;
            Temple.Tick(dt, partyHigh);

            // Trava 1: Valerius anda até a Corrente e golpeia (só no Passado)
            if (_pendingChain && World.TempleChain != null)
            {
                _valeriusOverride = World.TempleChain.position + Vector3.right * 1.6f;
                if (Vector3.Distance(Flat(_valerius.position), Flat(World.TempleChain.position)) < 3f)
                {
                    _pendingChain = false; _valeriusOverride = null;
                    _valAnim?.TriggerWeaponComboAttack(World.TempleChain.position);
                    if (Temple.TryValeriusHeavyStrikeOnChain(true)) World.TempleChain.gameObject.SetActive(false);
                }
                if (!Temple.IsPast) { _pendingChain = false; _valeriusOverride = null; }
            }
            // Trava 2: Aurelia no pedestal do prisma enquanto canaliza
            if (Temple.AureliaChanneling)
            {
                var ped = PrismPedestalPos();
                _aureliaOverride = ped;
                _hud.SetProgress(Temple.Lock2Progress / TemplePendulumPuzzle.Lock2ChannelSeconds, Ui("vaelmora.ui.prism_channel"));
                EnsureBeam(ped);
            }
            else
            {
                if (_aureliaOverride.HasValue && !_aureliaWalkingToPrism) _aureliaOverride = null;
                if (_beamFx != null) _beamFx.SetActive(false);
                if (!Temple.DefenseActive) _hud.SetProgress(-1f, null);
            }
            if (_aureliaWalkingToPrism)
            {
                var ped = PrismPedestalPos();
                _aureliaOverride = ped;
                if (Vector3.Distance(Flat(_aurelia.position), Flat(ped)) < 2.2f)
                {
                    _aureliaWalkingToPrism = false;
                    if (!Temple.BeginAureliaChannel(true)) _aureliaOverride = null;
                }
                if (Temple.IsPast) { _aureliaWalkingToPrism = false; _aureliaOverride = null; }
            }
            // barreira (feedback; o bloqueio físico é o colisor da Layer_Passado)
            if (Temple.IsPast && !Temple.Solved && Mathf.Abs(feet.z - VaelMoraWorldBuilder.TempleBarrierZ) < 1.6f && Mathf.Abs(feet.x - VaelMoraLayout.TempleHallCenter.X) < 2.5f)
            {
                if (!Temple.CanPassBarrier("ponte_saida") && !_barrierToastShown) { _barrierToastShown = true; _hud.Toast(Ui("vaelmora.ui.barrier"), 3f); }
            }
            TickTempleHazardFx();
            if (Temple.Lock3ExposedRemaining > 0f && GameInputBindings.WasPressed(GameInputAction.Attack) && World.TempleRoot != null)
            {
                var seal = World.TempleRoot.Find("Lock3_Seal");
                if (seal != null && Vector3.Distance(Flat(feet), Flat(seal.position)) < 3.2f) TempleLock3Strike();
            }
            ProcessTempleEvents();
            if (_bridgeSlideT >= 0f && World.EastBridge != null)
            {
                _bridgeSlideT += dt;
                float k = Mathf.Clamp01(_bridgeSlideT / 3f);
                World.EastBridge.localScale = new Vector3(World.EastBridge.localScale.x, World.EastBridge.localScale.y, Mathf.Lerp(0.05f, 1f, k) * _eastBridgeLen);
                if (k >= 1f) _bridgeSlideT = -1f;
            }
            if (World.PendulumCore != null) World.PendulumCore.Rotate(0f, (Temple.Solved ? 8f : 70f) * dt, 0f, Space.World);
        }

        private bool _aureliaWalkingToPrism;
        private float _eastBridgeLen = 1f;

        private static float FeetY(Transform t, float foot) => t != null ? t.position.y - foot : 0f;

        private Vector3 PrismPedestalPos()
        {
            var c = VaelMoraLayout.TempleHallCenter;
            return new Vector3(c.X + VaelMoraWorldBuilder.TempleIslandRadius - 1.5f, 0f, c.Z);
        }

        private void EnsureBeam(Vector3 ped)
        {
            if (_beamFx == null)
            {
                _beamFx = new GameObject("FX_SolarBeam_Lock2");
                _beamFx.transform.SetParent(World.TempleRoot, false);
                var lr = _beamFx.AddComponent<LineRenderer>();
                lr.positionCount = 3; lr.widthMultiplier = 0.35f; lr.sharedMaterial = VaelMoraVisuals.Gold(true);
            }
            _beamFx.SetActive(true);
            var c = VaelMoraLayout.TempleHallCenter;
            var l = _beamFx.GetComponent<LineRenderer>();
            l.SetPosition(0, ped + Vector3.up * 24f); l.SetPosition(1, ped + Vector3.up * 1.6f); l.SetPosition(2, new Vector3(c.X, 2.5f, c.Z));
        }

        private void TempleChainStrike()
        {
            if (!Temple.ChainPhysicallyPresent) return;
            _pendingChain = true;
            _hud.Toast(Ui("vaelmora.ui.chain_go"), 2f);
        }

        private void TemplePrismChannel()
        {
            if (Temple.IsPast || Temple.Lock2Broken) return;
            if (!IsAureliaInParty)
            {
                _hud.Toast(Ui("vaelmora.ui.need_aurelia_prism"), 3.5f);
                _audio?.Play(_audio.Deny);
                return;
            }
            _aureliaWalkingToPrism = true;
            _hud.Toast(Ui("vaelmora.ui.prism_go"), 2f);
        }

        private void TempleLock3Strike()
        {
            _heroAnim?.TriggerWeaponComboAttack();
            Temple.TryPortadorStrikeLock3();
        }

        private void ProcessTempleEvents()
        {
            foreach (var e in Temple.Events)
            {
                switch (e.Kind)
                {
                    case TempleEventKind.RingAwakened:
                        Progress.RingAwakened = true;
                        if (!Progress.GrantedItemIds.Contains(VaelMoraIds.AnelDimensionalItemId)) Progress.Grant(VaelMoraIds.AnelDimensionalItemId);
                        SaveVaelMoraProgressToSession();
                        _hud.Toast(Ui("vaelmora.ui.ring_awake"), 5f); _hud.RadialFlash(new Color(0.6f, 0.8f, 1f), 0.4f);
                        break;
                    case TempleEventKind.FirstShift:
                        Progress.FirstTimeShiftSeen = true;
                        SaveVaelMoraProgressToSession();
                        PlayScene(VaelMoraDialogueCatalog.Cena2PrimeiraTroca, false, null);
                        break;
                    case TempleEventKind.Lock1ChainBroken: _hud.Toast(Ui("vaelmora.ui.lock1_done"), 3f); _audio.Play(_audio.DeepImpact); break;
                    case TempleEventKind.SentinelAttracted: AlertSentinels(); break;
                    case TempleEventKind.Lock2SolarOverloaded: _hud.Toast(Ui("vaelmora.ui.lock2_done"), 3f); _audio.Play(_audio.Chime); _aureliaOverride = null; break;
                    case TempleEventKind.Lock2Interrupted: _hud.Toast(Ui("vaelmora.ui.lock2_interrupted"), 2f); _aureliaOverride = null; break;
                    case TempleEventKind.DefenseTelegraph:
                    case TempleEventKind.DefenseRetarget:
                        _hud.Toast(e.Hazard == TempleHazardKind.OndaDeAcido ? Ui("vaelmora.ui.wave_incoming") : Ui("vaelmora.ui.ring_incoming"), 1.4f);
                        break;
                    case TempleEventKind.DodgeSuccess: _hud.Toast(Ui("vaelmora.ui.dodge_ok"), 1.5f); break;
                    case TempleEventKind.PlayerHitByDefense: DamageHero(Hazard(e.Hazard == TempleHazardKind.OndaDeAcido ? 420f : 320f), VaelMoraVisuals.W(VaelMoraLayout.TempleHallCenter)); break;
                    case TempleEventKind.Lock3Exposed: _hud.Toast(Ui("vaelmora.ui.lock3_exposed"), 2f); break;
                    case TempleEventKind.Lock3Broken:
                        Progress.ApplyTempleSolved();
                        SaveVaelMoraProgressToSession();
                        if (World.TempleBarrier != null) World.TempleBarrier.gameObject.SetActive(false);
                        KillTempleSentinels();
                        break;
                    case TempleEventKind.DomeDissolved: if (World.TempleDome != null) World.TempleDome.gameObject.SetActive(false); break;
                    case TempleEventKind.MemoryAbsorbed: _hud.Banner(Ui("vaelmora.ui.memory_absorbed"), 3.5f); _hud.RadialFlash(new Color(1f, 0.9f, 0.6f), 0.6f); break;
                    case TempleEventKind.EastBridgeOpened:
                        if (World.EastBridge != null) { World.EastBridge.gameObject.SetActive(true); _eastBridgeLen = World.EastBridge.localScale.z; _bridgeSlideT = 0f; }
                        _hud.Toast(Ui("vaelmora.ui.east_bridge"), 4f);
                        break;
                    case TempleEventKind.GoldenPathsLit: RefreshWorldFromProgress(); break;
                }
            }
            Temple.ClearEvents();
        }

        private void TickTempleHazardFx()
        {
            bool show = Temple.DefenseActive && Temple.PendingHazard != TempleHazardKind.Nenhum;
            if (!show) { if (_hazardFx != null) _hazardFx.SetActive(false); return; }
            if (_hazardFx == null)
            {
                _hazardFx = VaelMoraVisuals.Prim(PrimitiveType.Cylinder, "FX_TempleDefense_Hazard", World.TempleRoot, Vector3.zero, Vector3.one, null, false);
            }
            _hazardFx.SetActive(true);
            var c = VaelMoraLayout.TempleHallCenter;
            float k = Temple.TelegraphElapsed / TemplePendulumPuzzle.DefenseTelegraphSeconds;
            bool inDodgeWindow = Temple.TelegraphElapsed >= TemplePendulumPuzzle.DefenseTelegraphSeconds - TemplePendulumPuzzle.DodgeWindowSeconds;
            var r = _hazardFx.GetComponent<Renderer>();
            if (Temple.PendingHazard == TempleHazardKind.OndaDeAcido)
            {
                // Presente: onda de ácido subindo pelas bordas da plataforma
                r.sharedMaterial = VaelMoraVisuals.Acid();
                _hazardFx.transform.position = new Vector3(c.X, -1.5f + k * 2.2f, c.Z);
                _hazardFx.transform.localScale = new Vector3(VaelMoraWorldBuilder.TemplePitOuterRadius * 2f, 0.08f + k * 0.6f, VaelMoraWorldBuilder.TemplePitOuterRadius * 2f);
            }
            else
            {
                // Passado: anel de choque concêntrico
                r.sharedMaterial = VaelMoraVisuals.Fresnel(inDodgeWindow ? "shock_hot" : "shock", inDodgeWindow ? new Color(1f, 0.4f, 0.3f) : new Color(1f, 0.85f, 0.4f), 0.7f);
                float rad = Mathf.Lerp(2f, VaelMoraWorldBuilder.TemplePitOuterRadius * 2f, k);
                _hazardFx.transform.position = new Vector3(c.X, 0.4f, c.Z);
                _hazardFx.transform.localScale = new Vector3(rad, 0.05f, rad);
            }
        }

        // ---------------------------------------------------------------- Alternância Temporal (Anel Dimensional)
        public void RequestTimeShift()
        {
            var feet = _hero.position - Vector3.up * _heroFoot;
            if (!Temple.Time.Awakened) { _hud.Toast(Ui("vaelmora.ui.ring_dormant"), 2f); _audio.Play(_audio.Deny); return; }
            if (!HeroInsideTemple(feet)) { _hud.Toast(Ui("vaelmora.ui.ring_outside"), 2f); _audio.Play(_audio.Deny); return; }
            bool aurHere = IsAureliaActiveInParty && _aurelia != null && _aurelia.gameObject.activeInHierarchy;
            bool valHere = IsValeriusActiveInParty && _valerius != null && _valerius.gameObject.activeInHierarchy;
            var partyList = new List<VmVec3>(3) { ToV3(feet) };
            int aurIdx = -1, valIdx = -1;
            if (aurHere) { aurIdx = partyList.Count; partyList.Add(ToV3(_aurelia.position - Vector3.up * _aurFoot)); }
            if (valHere) { valIdx = partyList.Count; partyList.Add(ToV3(_valerius.position - Vector3.up * _valFoot)); }
            var res = Temple.TryShift(partyList.ToArray(), IsFreeAndSupported);
            if (!res.Succeeded)
            {
                if (res.Verdict == TimeShiftVerdict.Negado)
                {
                    _hud.Toast(Ui("vaelmora.ui.shift_denied"), 2f); _hud.RadialFlash(new Color(1f, 0.3f, 0.3f), 0.12f); _audio.Play(_audio.Deny);
                }
                return;
            }
            ApplyLayerVisuals();
            var fp = res.FinalPositions;
            if (fp != null && fp.Length > 0)
            {
                _hero.position = FromV3(fp[0]) + Vector3.up * _heroFoot;
                if (aurIdx >= 0 && aurIdx < fp.Length && _aurelia != null) _aurelia.position = FromV3(fp[aurIdx]) + Vector3.up * _aurFoot;
                if (valIdx >= 0 && valIdx < fp.Length && _valerius != null) _valerius.position = FromV3(fp[valIdx]) + Vector3.up * _valFoot;
                _vy = 0f; _valVy = 0f; _aurVy = 0f;
            }
            _hud.RadialFlash(Temple.IsPast ? new Color(1f, 0.85f, 0.5f) : new Color(0.6f, 1f, 0.6f), 0.18f);
            _audio.Play(_audio.VacuumThump, 0.9f);
            _audio.SetTempleLayerPast(Temple.IsPast);
            if (res.Verdict == TimeShiftVerdict.PermitidoComEmpurrao) _hud.Toast(Ui("vaelmora.ui.shift_nudged"), 1.5f);
        }

        public void ApplyLayerVisuals()
        {
            bool past = Temple.IsPast;
            if (World.LayerPassado != null) World.LayerPassado.gameObject.SetActive(past);
            if (World.LayerPresente != null) World.LayerPresente.gameObject.SetActive(!past);
            if (World.TempleBarrier != null && Temple.Solved) World.TempleBarrier.gameObject.SetActive(false);
            if (World.TempleChain != null && Temple.Lock1Broken) World.TempleChain.gameObject.SetActive(false);
            Physics.SyncTransforms();
        }

        private static VmVec3 ToV3(Vector3 v) => new VmVec3(v.x, v.y, v.z);
        private static Vector3 FromV3(VmVec3 v) => new Vector3(v.X, v.Y, v.Z);

        /// <summary>
        /// Anti-travamento: na camada de destino o corpo não pode cruzar geometria e precisa de apoio embaixo.
        /// Geometria compartilhada vem da física; a das camadas (inativas) vem dos AABBs guardados no build.
        /// </summary>
        public bool IsFreeAndSupported(TimeLayer layer, VmVec3 p)
        {
            var feet = FromV3(p);
            var solids = layer == TimeLayer.Passado ? World.PastSolids : World.PresentSolids;
            var floors = layer == TimeLayer.Passado ? World.PastFloors : World.PresentFloors;
            var body = new Bounds(feet + Vector3.up * 1f, new Vector3(HeroRadius * 2f, 1.7f, HeroRadius * 2f));
            foreach (var b in solids) if (b.Intersects(body)) return false;
            var cols = Physics.OverlapCapsule(feet + Vector3.up * (0.4f + HeroRadius), feet + Vector3.up * 1.75f, HeroRadius, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            foreach (var c in cols) if (!IsLayerSpecific(c.transform)) return false;
            // apoio: chão compartilhado (física, ignorando colisores da camada atual) ou piso da camada de destino
            int n = Physics.RaycastNonAlloc(feet + Vector3.up * 0.6f, Vector3.down, _hits, 2.2f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++) if (!IsLayerSpecific(_hits[i].collider.transform) && _hits[i].normal.y > 0.45f) return true;
            foreach (var f in floors)
                if (feet.x >= f.min.x - 0.1f && feet.x <= f.max.x + 0.1f && feet.z >= f.min.z - 0.1f && feet.z <= f.max.z + 0.1f && f.max.y <= feet.y + 0.6f && f.max.y >= feet.y - 1.6f)
                    return true;
            return false;
        }

        private bool IsLayerSpecific(Transform t) =>
            (World.LayerPassado != null && t.IsChildOf(World.LayerPassado)) || (World.LayerPresente != null && t.IsChildOf(World.LayerPresente));
    }
}
