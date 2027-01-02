using System;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Presentation.Party;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// 1º encontro com Valerius Korr (pedido do Mayke, 29/11): ao chegar nele, fade para o preto → vídeo em tela cheia
    /// (StreamingAssets/Cutscenes/valerius_korr_intro.mp4) → no fim, ainda no preto, ele já está EM PÉ ao lado do herói
    /// com a espada de lava na mão (idle armado), os dois virados um para o outro e a câmera de diálogo enquadrando os dois
    /// → fade de volta → entram as falas canônicas do Cap. I. Depois das falas segue o fluxo que já existe
    /// (modal "entrou no grupo" → parceiro). Antes do encontro ele fica ajoelhado no topo do monte de pedras
    /// (<see cref="KneelingBladePoseDriver"/>). Estado salvo: flags do progresso (ver <see cref="KnightIntroSequence"/>).
    /// </summary>
    public sealed class ValeriusKnightIntroDirector : MonoBehaviour
    {
        public const string ArmedWeaponPath = KneelingBladePoseDriver.BladeResourcePath;
        public const float FadeToVideoSeconds = 0.45f;
        public const float HoldBlackSeconds = 0.2f;
        public const float FadeFromBlackSeconds = 0.9f;
        public const float SideBySideMeters = 1.9f;

        public KharDunSceneRuntimeController Scene { get; private set; }
        public readonly KnightIntroSequence Sequence = new KnightIntroSequence();

        private Canvas _faderCanvas;
        private Image _fader;
        private float _alpha, _alphaFrom, _alphaTo, _fadeT, _fadeDur, _hold;
        private Action _afterFade;
        private bool _twoShot;
        private Vector3 _camPos, _camLook;
        private float _camFov = 36f, _savedFov = -1f;
        private bool _dialogueSeenOpen;
        private float _dialogueWait;

        public bool IsFading => _afterFade != null;
        /// <summary>Fade/encenação em andamento: herói, atalhos e prompts ficam travados.</summary>
        public bool IsBlockingInput => IsFading || _revealing;
        private bool _revealing;
        public bool TwoShotActive => _twoShot;
        public Vector3 TwoShotCameraPosition => _camPos;
        public Vector3 TwoShotLookPoint => _camLook;
        public float FaderAlpha => _alpha;

        public static ValeriusKnightIntroDirector Ensure(KharDunSceneRuntimeController scene)
        {
            if (scene == null) return null;
            var d = scene.GetComponent<ValeriusKnightIntroDirector>() ?? scene.gameObject.AddComponent<ValeriusKnightIntroDirector>();
            d.Scene = scene;
            return d;
        }

        private Chapter01TrilogyProgressState Progress => Scene != null ? Scene.Session?.Chapter01Trilogy : null;
        private Transform Mentor => Scene != null ? Scene.MeditationHill?.Mentor : null;

        // ================================================================== estado salvo → pose
        /// <summary>
        /// Chamado logo depois de montar o morro: ajoelhado só antes do vídeo; num save com o vídeo já visto (ou já
        /// no grupo) ele levanta e fica com a espada de lava na mão.
        /// </summary>
        public void ApplyProgressPose(Chapter01TrilogyProgressState progress)
        {
            Sequence.SyncFromProgress(progress);
            var mentor = Mentor;
            if (mentor == null) return;
            if (KnightIntroSequence.MentorShouldKneel(progress)) return; // o morro já o deixou ajoelhado
            StandUpArmed(mentor, attachAmbient: false);
        }

        /// <summary>
        /// Equipa de forma idempotente a espada de lava de Valerius Korr (`party_valerius`: `void_greatsword` + `LavaBladeLook`,
        /// escala 1,15× aplicada dentro do mount para mão e costas) — usado tanto no 1º encontro no Cenário A quanto no parceiro em B/C.
        /// </summary>
        public static CharacterWeaponAttachmentController EquipValeriusLavaBlade(Transform actor)
        {
            if (actor == null) return null;
            var weapons = actor.GetComponent<CharacterWeaponAttachmentController>()
                ?? actor.gameObject.AddComponent<CharacterWeaponAttachmentController>();
            bool alreadyLavaBlade = weapons.RightHandWeapon != null
                && weapons.RightHandWeapon.GetComponent<LavaBladeLook>() != null;
            if (alreadyLavaBlade && CharacterWeaponAttachmentController.IsValeriusProfile(weapons.ActiveProfileId))
                return weapons;

            weapons.ApplyLoadoutForProfile("party_valerius");
            return weapons;
        }

        /// <summary>Levanta: solta a pose de joelhos e põe a espada de lava na mão direita (acoplamento de armas do jogo).</summary>
        public static void StandUpArmed(Transform mentor, bool attachAmbient)
        {
            if (mentor == null) return;
            var kneel = mentor.GetComponent<KneelingBladePoseDriver>();
            if (kneel != null && kneel.IsReady) kneel.Release(destroyBlade: true);
            var stray = mentor.Find(KneelingBladePoseDriver.BladeObjectName);
            if (stray != null) { if (Application.isPlaying) Destroy(stray.gameObject); else DestroyImmediate(stray.gameObject); }
            var anim = mentor.GetComponentInChildren<Animator>(true);
            if (anim != null) anim.enabled = true;

            HeroAnimationController ctrl = null;
            if (attachAmbient)
                ctrl = HeroRuntimeSpawnAndLocomotion.AttachAmbientHumanoidAnimation(mentor.gameObject, HeroMotionState.IdleOrStop, 0.3f,
                    combatStance: false, optionalProfileId: "grao_arquiteto_lamina");
            var weapons = EquipValeriusLavaBlade(mentor);
            if (weapons != null)
            {
                weapons.AllowAutoHolster = false;
                weapons.SetWeaponsHolstered(false);
            }
            if (ctrl != null)
            {
                ctrl.SetPreferredIdleClip(CharacterIdlePersonalityCatalog.IdleParadoMasculino, refreshNow: false);
                ctrl.SetCombatStance(false, playTransitionAnim: false);
                ctrl.TriggerAmbientIdleState(HeroMotionState.IdleOrStop, 0.3f);
            }
        }

        // ================================================================== invulnerabilidade
        private string _invulnerableOwnerId;
        private string InvulnerableOwnerId => _invulnerableOwnerId ??= $"valerius-intro-{Unity67IdCompat.LegacyInstanceId(this)}";

        private void AcquireInvulnerability()
        {
            InvulnerabilityGuard.SetActive(InvulnerableOwnerId, true, InvulnerabilityReason.VideoCutscene, persistAcrossScenes: false);
        }

        private void ReleaseInvulnerability()
        {
            if (_invulnerableOwnerId != null)
                InvulnerabilityGuard.Release(_invulnerableOwnerId);
        }

        // ================================================================== gatilho → vídeo
        /// <summary>Fade para o preto e então o vídeo em tela cheia. Em edit mode/batch chama na hora.</summary>
        public void FadeToBlackThen(Action next, bool clearAfter = true)
        {
            AcquireInvulnerability();
            if (!Application.isPlaying)
            {
                try
                {
                    next?.Invoke();
                }
                finally
                {
                    if (!_revealing && _afterFade == null)
                        ReleaseInvulnerability();
                }
                return;
            }
            try
            {
                EnsureFader();
                StartFade(_alpha, 1f, FadeToVideoSeconds, 0f, () =>
                {
                    bool wasPlayingBefore = CutsceneVideoOverlayController.AnyPlaying;
                    var stageBefore = Sequence.Stage;
                    try
                    {
                        next?.Invoke();
                    }
                    finally
                    {
                        bool earlyReturned = wasPlayingBefore && Sequence.Stage == stageBefore;
                        if (clearAfter && !earlyReturned && !_revealing) SetAlpha(0f);
                        if (!_revealing && _afterFade == null)
                            ReleaseInvulnerability();
                    }
                });
            }
            catch
            {
                _afterFade = null;
                if (!_revealing)
                    ReleaseInvulnerability();
                throw;
            }
        }

        public void NotifyVideoStarted() => Sequence.TryBeginVideo(Progress, true, false, false);

        // ================================================================== fim do vídeo → em pé → falas
        /// <summary>
        /// Vídeo acabou (no mesmo frame, antes de qualquer quadro do mundo aparecer): tela preta, encena "em pé ao lado
        /// do herói", fade de volta e só então <paramref name="startDialogue"/>.
        /// </summary>
        public void RevealStandingThen(Action startDialogue)
        {
            if (Sequence.Stage != KnightIntroStage.StandingReveal) Sequence.BeginRevealWithoutVideo(Progress);
            _revealing = true;
            AcquireInvulnerability();
            Action go = () =>
            {
                _revealing = false;
                Sequence.NotifyRevealFinished();
                _dialogueSeenOpen = false;
                _dialogueWait = 0f;
                try
                {
                    startDialogue?.Invoke();
                }
                finally
                {
                    if (!_revealing && _afterFade == null)
                        ReleaseInvulnerability();
                }
            };
            try
            {
                StageStandingBesideHero();
                if (!Application.isPlaying) { go(); return; }
                EnsureFader();
                SetAlpha(1f);
                StartFade(1f, 0f, FadeFromBlackSeconds, HoldBlackSeconds, go);
            }
            catch
            {
                _revealing = false;
                _afterFade = null;
                ReleaseInvulnerability();
                throw;
            }
        }

        /// <summary>Põe Valerius em pé ao lado do herói, espada na mão, os dois frente a frente, e liga a câmera de diálogo.</summary>
        public void StageStandingBesideHero()
        {
            var mentor = Mentor;
            var hero = Scene != null ? Scene.HeroTransform : null;
            if (mentor == null || hero == null) return;
            StandUpArmed(mentor, attachAmbient: true);

            Vector3 h = hero.position;
            Vector3 spot = FindSpotBesideHero(hero);
            float groundY = HeroRuntimeSpawnAndLocomotion.SampleGroundY(new Vector3(spot.x, Scene.CurrentHeroGroundY, spot.z), Scene.CurrentHeroGroundY, mentor, hero);
            float foot = HeroRuntimeSpawnAndLocomotion.ComputeFootOffsetY(mentor);
            mentor.position = new Vector3(spot.x, groundY + foot, spot.z);
            Vector3 toHero = h - mentor.position; toHero.y = 0f;
            if (toHero.sqrMagnitude > 1e-4f) mentor.rotation = Quaternion.LookRotation(toHero.normalized, Vector3.up);
            Scene.FaceHeroTowards(mentor.position);
            var ac = mentor.GetComponent<HeroAnimationController>();
            if (ac != null && !Application.isPlaying) ac.EvaluateGraphStepForBatch(0.3f);
            SnapSolesToGround(mentor, groundY);
            ComputeTwoShot(hero.position, mentor.position, Mathf.Min(groundY, Scene.CurrentHeroGroundY));
            _twoShot = true;
            ApplyTwoShot();
        }

        /// <summary>Planta as solas no chão pela pose atual (ossos), sem depender do bounds do skin (desatualizado no 1º frame).</summary>
        private static void SnapSolesToGround(Transform mentor, float groundY)
        {
            var anim = mentor.GetComponentInChildren<Animator>();
            if (anim == null || !anim.isHuman) return;
            float lowest = float.PositiveInfinity;
            void Take(HumanBodyBones b, float sole)
            {
                var t = anim.GetBoneTransform(b);
                if (t != null) lowest = Mathf.Min(lowest, t.position.y - sole);
            }
            Take(HumanBodyBones.LeftFoot, 0.09f); Take(HumanBodyBones.RightFoot, 0.09f);
            Take(HumanBodyBones.LeftToes, 0.03f); Take(HumanBodyBones.RightToes, 0.03f);
            if (float.IsInfinity(lowest)) return;
            float delta = groundY - lowest;
            if (Mathf.Abs(delta) < 0.6f) mentor.position += Vector3.up * delta;
        }

        private Vector3 FindSpotBesideHero(Transform hero)
        {
            Vector3 h = hero.position;
            Vector3 r = hero.right; r.y = 0f; r.Normalize();
            Vector3 f = hero.forward; f.y = 0f; f.Normalize();
            // lado do herói; prefere o lado que fica de frente para a câmera tática (os dois aparecem de perfil 3/4)
            Vector3 camBack = -(Quaternion.Euler(0f, -35f, 0f) * Vector3.forward);
            float pref = Vector3.Dot(r, camBack) >= 0f ? 1f : -1f;
            var tries = new[]
            {
                r * pref * SideBySideMeters + f * 0.35f, -r * pref * SideBySideMeters + f * 0.35f,
                f * SideBySideMeters, r * pref * 1.5f + f * 0.9f, -r * pref * 1.5f + f * 0.9f,
                r * pref * 1.4f, -r * pref * 1.4f, -f * SideBySideMeters
            };
            foreach (var t in tries)
            {
                Vector3 p = h + t;
                if (Scene.CanHeroStandAt(p)) return p;
            }
            return h + r * pref * 1.4f;
        }

        // ================================================================== câmera de diálogo
        private void ComputeTwoShot(Vector3 hero, Vector3 knight, float groundY)
        {
            Vector3 mid = (hero + knight) * 0.5f;
            Vector3 axis = knight - hero; axis.y = 0f;
            float sep = Mathf.Max(1.2f, axis.magnitude);
            axis.Normalize();
            Vector3 n = Vector3.Cross(Vector3.up, axis);
            Vector3 camBack = -(Quaternion.Euler(0f, -35f, 0f) * Vector3.forward);
            if (Vector3.Dot(n, camBack) < 0f) n = -n;
            _camLook = new Vector3(mid.x, groundY + 1.32f, mid.z) - axis * 0.12f;
            // 3/4 mais aberto para o lado do herói: Valerius (quem fala primeiro) fica mais de frente para a câmera
            Vector3 baseDir = (n * 0.92f - axis * 0.38f).normalized;
            float dist = 3.6f + sep * 0.75f;
            Vector3 headH = new Vector3(hero.x, groundY + 1.55f, hero.z), headK = new Vector3(knight.x, groundY + 1.65f, knight.z);
            // procura o 1º ângulo limpo (nem rocha nem chão entre a lente e os dois rostos); senão o menos ruim encostado
            float[] yaws = { 0f, 22f, -22f, 45f, -45f, 70f, -70f, 180f, 158f, -158f };
            float[] lifts = { 0.75f, 1.6f };
            Vector3 best = _camLook + baseDir * dist + Vector3.up * 0.75f;
            bool found = false;
            foreach (float lift in lifts)
            {
                foreach (float yaw in yaws)
                {
                    Vector3 dir = Quaternion.Euler(0f, yaw, 0f) * baseDir;
                    Vector3 cam = _camLook + dir * dist + Vector3.up * lift;
                    if (ShotIsClear(cam, headH, headK, groundY)) { best = cam; found = true; break; }
                }
                if (found) break;
            }
            if (!found)
            {
                // encosta antes da rocha (do lado de fora, nunca dentro)
                if (Blocked(_camLook, best, out float hd)) best = _camLook + (best - _camLook).normalized * Mathf.Max(1.6f, hd - 0.4f);
            }
            _camPos = best;
            _camFov = 38f;
        }

        private bool ShotIsClear(Vector3 cam, Vector3 headH, Vector3 headK, float groundY)
        {
            // chão sob a lente: a câmera nunca fica enterrada
            if (Physics.Raycast(new Vector3(cam.x, cam.y + 30f, cam.z), Vector3.down, out var g, 60f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                && !IsActor(g.transform) && g.point.y > cam.y - 0.5f) return false;
            if (Physics.CheckSphere(cam, 0.3f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return false;
            return !Blocked(cam, headH, out _) && !Blocked(cam, headK, out _) && !Blocked(headH, cam, out _) && !Blocked(headK, cam, out _)
                   && !Blocked(cam, _camLook, out _);
        }

        private bool Blocked(Vector3 from, Vector3 to, out float dist)
        {
            dist = 0f;
            Vector3 d = to - from;
            float len = d.magnitude;
            if (len < 1e-3f) return false;
            foreach (var h in Physics.RaycastAll(from, d / len, len, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                if (IsActor(h.transform)) continue;
                dist = h.distance;
                return true;
            }
            return false;
        }

        private bool IsActor(Transform t) =>
            (Mentor != null && t.IsChildOf(Mentor)) || (Scene != null && Scene.HeroTransform != null && t.IsChildOf(Scene.HeroTransform))
            || (Scene != null && Scene.PartnerTransform != null && t.IsChildOf(Scene.PartnerTransform));

        private void ApplyTwoShot()
        {
            var cam = Scene != null ? Scene.TacticalCamera : null;
            if (cam == null) return;
            if (_savedFov < 0f) _savedFov = cam.fieldOfView;
            cam.fieldOfView = _camFov;
            cam.transform.position = _camPos;
            cam.transform.LookAt(_camLook);
        }

        private void ReleaseTwoShot()
        {
            if (!_twoShot) return;
            _twoShot = false;
            var cam = Scene != null ? Scene.TacticalCamera : null;
            if (cam != null && _savedFov > 0f) cam.fieldOfView = _savedFov;
            _savedFov = -1f;
            Scene?.SnapTacticalCamera();
        }

        private bool IsEncounterDialogueOpen =>
            PartyUiInputGate.Has("dialogue") || PartyUiInputGate.Has("join-modal") ||
            (Scene != null && Scene.BalloonDialogue != null && Scene.BalloonDialogue.IsActive);

        // ================================================================== loop
        private void LateUpdate()
        {
            float dt = Time.unscaledDeltaTime;
            TickFade(dt);
            if (Sequence.Stage == KnightIntroStage.Dialogue)
            {
                bool open = IsEncounterDialogueOpen;
                if (open) _dialogueSeenOpen = true;
                else
                {
                    _dialogueWait += dt;
                    if (_dialogueSeenOpen || _dialogueWait > 2.5f)
                    {
                        Sequence.NotifyDialogueFinished(Progress);
                        ReleaseTwoShot();
                    }
                }
            }
            else if (Sequence.Stage == KnightIntroStage.Done && _twoShot && !IsEncounterDialogueOpen)
            {
                ReleaseTwoShot();
            }
            if (_twoShot) ApplyTwoShot();
        }

        // ================================================================== véu preto
        private void StartFade(float from, float to, float dur, float hold, Action after)
        {
            _alphaFrom = from; _alphaTo = to; _fadeDur = Mathf.Max(0.01f, dur); _fadeT = 0f; _hold = hold;
            _afterFade = after;
            SetAlpha(from);
        }

        private void TickFade(float dt)
        {
            if (_afterFade == null) return;
            if (_hold > 0f) { _hold -= dt; return; }
            _fadeT += dt;
            float k = Mathf.Clamp01(_fadeT / _fadeDur);
            k = k * k * (3f - 2f * k);
            SetAlpha(Mathf.Lerp(_alphaFrom, _alphaTo, k));
            if (_fadeT >= _fadeDur)
            {
                var a = _afterFade;
                _afterFade = null;
                try
                {
                    a?.Invoke();
                }
                finally
                {
                    if (!_revealing && _afterFade == null)
                        ReleaseInvulnerability();
                }
            }
        }

        private void OnDisable()
        {
            _afterFade = null;
            _revealing = false;
            if (_faderCanvas != null) SetAlpha(0f);
            ReleaseInvulnerability();
        }

        private void OnDestroy()
        {
            _afterFade = null;
            _revealing = false;
            ReleaseInvulnerability();
        }

        private void SetAlpha(float a)
        {
            _alpha = Mathf.Clamp01(a);
            if (_fader == null) return;
            _fader.color = new Color(0f, 0f, 0f, _alpha);
            bool on = _alpha > 0.001f;
            if (_faderCanvas.gameObject.activeSelf != on) _faderCanvas.gameObject.SetActive(on);
        }

        private void EnsureFader()
        {
            if (_fader != null) return;
            var go = new GameObject("KnightIntroFader");
            go.transform.SetParent(transform, false);
            _faderCanvas = go.AddComponent<Canvas>();
            _faderCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _faderCanvas.sortingOrder = 9995; // acima do HUD e do vídeo (o véu é zerado enquanto o vídeo toca)
            var img = new GameObject("Black");
            img.transform.SetParent(go.transform, false);
            _fader = img.AddComponent<Image>();
            _fader.raycastTarget = true; // engole cliques durante o fade
            var rt = img.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
            SetAlpha(_alpha);
        }
    }
}
