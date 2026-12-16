using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetDiscover.Presentation
{
    public sealed partial class KharDunWorldCombatController
    {
        // ===== Barra épica de Boss (t806u): moldura ornamentada hud_boss_hp_frame, nome + título, rastro de dano,
        // marcadores de fase, brilho/pulso em vida baixa, entrada animada e saída suave. =====
        private const string EpicBossFrameResource = "Textures/UI/hud_header/hud_boss_hp_frame";
        // hud_boss_hp_frame.png 1293×314; cavidade transparente x=[219..1072], y=[135..268] (origem topo-esquerda)
        private const float EpicFrameW = 1293f, EpicFrameH = 314f;
        private const float EpicCavX0 = 219f, EpicCavX1 = 1072f, EpicCavTop = 135f, EpicCavBottom = 268f;
        private const float EpicBossRootW = 1080f;
        private const float EpicBossRootH = EpicBossRootW * EpicFrameH / EpicFrameW;

        private bool _epicBossBuilt;
        private CanvasGroup _epicBossGroup;
        private RectTransform _epicBossRootRt;
        private DelayedVitalBarModel _epicBossTrail;
        private RectTransform _epicBossGhostRt;
        private Image _epicBossGhost;
        private Image _epicBossGlow;
        private Image _epicBossFlash;
        private MobHealthBarShimmerGraphic _epicBossFlow;
        private Text _epicBossTitle;
        private Text _epicBossHpText;
        private readonly Image[] _epicBossMarks = new Image[2];
        private static readonly float[] EpicBossPhaseMarks = { CrabGenesisTuning.Phase2HpFraction, CrabGenesisTuning.Phase3HpFraction };
        private float _epicIntroT = 99f;
        private float _epicOutroT = -1f;
        private bool _epicWasOn;
        private int _epicLastHp = -1;
        private float _epicHitFlash;
        private WorldEnemy _epicLastBoss;

        private static Sprite _epicGlowSprite;
        private static Sprite EpicGlowSprite()
        {
            if (_epicGlowSprite != null) return _epicGlowSprite;
            const int w = 128, h = 64;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { name = "epic_boss_glow", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float nx = (x + 0.5f) / w * 2f - 1f, ny = (y + 0.5f) / h * 2f - 1f;
                float d = Mathf.Sqrt(nx * nx * 0.9f + ny * ny);
                float a = Mathf.Clamp01(1f - d);
                a = a * a * (3f - 2f * a);
                px[y * w + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
            }
            tex.SetPixels32(px); tex.Apply(false, true);
            _epicGlowSprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
            return _epicGlowSprite;
        }

        private static Sprite _epicDiamondSprite;
        private static Sprite EpicDiamondSprite()
        {
            if (_epicDiamondSprite != null) return _epicDiamondSprite;
            const int s = 32;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false) { name = "epic_boss_phase_diamond", filterMode = FilterMode.Bilinear };
            var px = new Color32[s * s];
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float dx = Mathf.Abs(x + 0.5f - s * 0.5f) / (s * 0.5f), dy = Mathf.Abs(y + 0.5f - s * 0.5f) / (s * 0.5f);
                float m = dx + dy;
                float outer = Mathf.Clamp01((1f - m) * 8f);
                float inner = Mathf.Clamp01((0.55f - m) * 8f);
                // losango vazado com miolo claro
                float a = Mathf.Max(outer - inner * 0.0f, 0f);
                byte lum = inner > 0.5f ? (byte)255 : (byte)235;
                px[y * s + x] = new Color32(lum, lum, lum, (byte)Mathf.RoundToInt(a * 255f));
            }
            tex.SetPixels32(px); tex.Apply(false, true);
            _epicDiamondSprite = Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f);
            return _epicDiamondSprite;
        }

        private static RectTransform StretchChild(string name, Transform parent, float x0, float y0, float x1, float y1)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = new Vector2(x0, y0); rt.anchorMax = new Vector2(x1, y1);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            return rt;
        }

        /// <summary>Transforma a barra do Boss existente na barra épica (roda uma vez, depois de EnsureUi).</summary>
        private void EnsureEpicBossBar()
        {
            if (_epicBossBuilt || _bossBarRoot == null || _bossBarFill == null) return;
            _epicBossBuilt = true;

            _epicBossRootRt = (RectTransform)_bossBarRoot.transform;
            _epicBossRootRt.sizeDelta = new Vector2(EpicBossRootW, EpicBossRootH);
            _epicBossRootRt.anchoredPosition = new Vector2(0f, -6f);
            _epicBossGroup = _bossBarRoot.GetComponent<CanvasGroup>() ?? _bossBarRoot.AddComponent<CanvasGroup>();
            _epicBossGroup.blocksRaycasts = false;
            _epicBossGroup.interactable = false;

            float cx0 = EpicCavX0 / EpicFrameW, cx1 = EpicCavX1 / EpicFrameW;
            float cy0 = (EpicFrameH - EpicCavBottom) / EpicFrameH, cy1 = (EpicFrameH - EpicCavTop) / EpicFrameH;

            // Brilho de fundo (aura) atrás da moldura
            var glowRt = StretchChild("EpicGlow", _bossBarRoot.transform, 0.04f, -0.25f, 0.96f, 1.05f);
            glowRt.SetAsFirstSibling();
            _epicBossGlow = glowRt.gameObject.AddComponent<Image>();
            _epicBossGlow.sprite = EpicGlowSprite();
            _epicBossGlow.raycastTarget = false;
            _epicBossGlow.color = new Color(0.75f, 0.18f, 0.55f, 0.0f);

            // Cavidade existente: realinha ao vão da moldura de boss
            var cavity = _bossBarFill.transform.parent as RectTransform;
            if (cavity != null)
            {
                cavity.anchorMin = new Vector2(cx0, cy0); cavity.anchorMax = new Vector2(cx1, cy1);
                cavity.offsetMin = cavity.offsetMax = Vector2.zero;
                var back = cavity.Find("Back")?.GetComponent<Image>();
                if (back != null) back.color = new Color(0.05f, 0.02f, 0.06f, 0.94f);
            }

            // Rastro de dano (fantasma atrasado) atrás do preenchimento
            var ghostRt = StretchChild("DamageTrail", _bossBarFill.transform.parent, 0f, 0f, 1f, 1f);
            ghostRt.SetSiblingIndex(_bossBarFill.transform.GetSiblingIndex());
            _epicBossGhostRt = ghostRt;
            _epicBossGhost = ghostRt.gameObject.AddComponent<Image>();
            _epicBossGhost.color = new Color(1f, 0.86f, 0.55f, 0.92f);
            _epicBossGhost.raycastTarget = false;
            if (_whiteSprite == null)
                _whiteSprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, Texture2D.whiteTexture.width, Texture2D.whiteTexture.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
            _epicBossGhost.sprite = _whiteSprite;

            // Preenchimento: gradiente carmesim animado (mesmo gráfico das barras de monstro, com fluxo próprio)
            _bossBarFill.color = new Color(0.80f, 0.08f, 0.16f, 1f);
            var flowGo = new GameObject("EpicFillFlow", typeof(RectTransform));
            flowGo.transform.SetParent(_bossBarFill.transform, false);
            var frt = (RectTransform)flowGo.transform;
            frt.anchorMin = Vector2.zero; frt.anchorMax = Vector2.one; frt.offsetMin = frt.offsetMax = Vector2.zero;
            _epicBossFlow = flowGo.AddComponent<MobHealthBarShimmerGraphic>();
            _epicBossFlow.raycastTarget = false;
            _bossBarFill.enabled = false;

            // Clarão de impacto quando o Boss leva dano
            var flashRt = StretchChild("HitFlash", _bossBarFill.transform.parent, 0f, 0f, 1f, 1f);
            _epicBossFlash = flashRt.gameObject.AddComponent<Image>();
            _epicBossFlash.sprite = _whiteSprite;
            _epicBossFlash.color = new Color(1f, 1f, 1f, 0f);
            _epicBossFlash.raycastTarget = false;

            // Moldura ornamentada de Boss (substitui a moldura moderna de alvo)
            var oldFrame = _bossBarRoot.transform.Find("OrnateFrame");
            if (oldFrame != null) oldFrame.gameObject.SetActive(false);
            var frameTex = Resources.Load<Texture2D>(EpicBossFrameResource);
            if (frameTex != null)
            {
                var frameRt = StretchChild("EpicBossFrame", _bossBarRoot.transform, 0f, 0f, 1f, 1f);
                var fimg = frameRt.gameObject.AddComponent<Image>();
                fimg.sprite = Sprite.Create(frameTex, new Rect(0, 0, frameTex.width, frameTex.height), new Vector2(0.5f, 0.5f), 100f);
                fimg.preserveAspect = false;
                fimg.raycastTarget = false;
            }
            else if (oldFrame != null) oldFrame.gameObject.SetActive(true);

            // Marcadores de fase (50% e 25%) dentro da cavidade
            for (int i = 0; i < _epicBossMarks.Length; i++)
            {
                var m = new GameObject("PhaseMark" + i, typeof(RectTransform));
                m.transform.SetParent(cavity != null ? cavity : _bossBarRoot.transform, false);
                var mrt = (RectTransform)m.transform;
                float mx = EpicBossPhaseMarks[i];
                mrt.anchorMin = mrt.anchorMax = new Vector2(mx, 0.5f);
                mrt.sizeDelta = new Vector2(16f, 16f);
                var img = m.AddComponent<Image>();
                img.sprite = EpicDiamondSprite();
                img.raycastTarget = false;
                img.color = new Color(1f, 0.86f, 0.45f, 0.95f);
                _epicBossMarks[i] = img;
            }

            // Nome (dentro da cavidade, sobre o preenchimento) + título acima da moldura
            var label = _bossBarText;
            if (label != null)
            {
                label.transform.SetParent(cavity != null ? cavity : _bossBarRoot.transform, false);
                var lrt = (RectTransform)label.transform;
                lrt.anchorMin = new Vector2(0f, 0f); lrt.anchorMax = new Vector2(1f, 1f);
                lrt.pivot = new Vector2(0.5f, 0.5f);
                lrt.offsetMin = new Vector2(14f, 0f); lrt.offsetMax = new Vector2(-110f, 0f);
                label.alignment = TextAnchor.MiddleLeft;
                label.fontSize = 24;
                label.fontStyle = FontStyle.Bold;
                label.color = new Color(1f, 0.95f, 0.84f);
                label.horizontalOverflow = HorizontalWrapMode.Overflow;
                var sh = label.GetComponent<Shadow>() ?? label.gameObject.AddComponent<Shadow>();
                sh.effectColor = new Color(0f, 0f, 0f, 0.85f);
                sh.effectDistance = new Vector2(2f, -2f);

                _epicBossHpText = MakeText("EpicHpNumbers", label.transform.parent, 20, new Vector2(200f, 30f));
                var hrt = (RectTransform)_epicBossHpText.transform;
                hrt.anchorMin = new Vector2(1f, 0f); hrt.anchorMax = new Vector2(1f, 1f);
                hrt.pivot = new Vector2(1f, 0.5f);
                hrt.sizeDelta = new Vector2(200f, 0f);
                hrt.anchoredPosition = new Vector2(-14f, 0f);
                _epicBossHpText.alignment = TextAnchor.MiddleRight;
                _epicBossHpText.fontStyle = FontStyle.Bold;
                _epicBossHpText.color = new Color(1f, 0.93f, 0.78f);
                var ho = _epicBossHpText.gameObject.AddComponent<Outline>();
                ho.effectColor = new Color(0.02f, 0.01f, 0.04f, 0.95f);
                ho.effectDistance = new Vector2(1.3f, -1.3f);

                _epicBossTitle = MakeText("EpicBossTitle", _bossBarRoot.transform, 15, new Vector2(700f, 22f));
                var trt = (RectTransform)_epicBossTitle.transform;
                // faixa superior da moldura (acima da cavidade)
                // trilho superior da moldura (y≈96..132 de 314)
                trt.anchorMin = trt.anchorMax = new Vector2(0.5f, (EpicFrameH - 114f) / EpicFrameH);
                trt.pivot = new Vector2(0.5f, 0.5f);
                trt.anchoredPosition = Vector2.zero;
                _epicBossTitle.fontStyle = FontStyle.Bold;
                _epicBossTitle.color = new Color(0.98f, 0.80f, 0.42f);
                var to = _epicBossTitle.gameObject.AddComponent<Outline>();
                to.effectColor = new Color(0.02f, 0.01f, 0.04f, 0.95f);
                to.effectDistance = new Vector2(1.2f, -1.2f);
            }


            _epicBossTrail = new DelayedVitalBarModel(1f) { HoldSeconds = 0.35f, DrainPerSecond = 0.28f };
        }

        private GameObject _epicLaidPosture, _epicLaidDebuffs;

        /// <summary>Postura + fase logo abaixo da moldura; debuffs abaixo da postura (a postura nasce depois, em EnsureGenesisHud).</summary>
        private void LayoutEpicBossAttachments()
        {
            float belowFrame = -(EpicBossRootH * (EpicFrameH - 284f) / EpicFrameH) - 6f; // base visível da moldura (y=284/314)
            if (_postureRoot != null && _epicLaidPosture != _postureRoot)
            {
                _epicLaidPosture = _postureRoot;
                ((RectTransform)_postureRoot.transform).anchoredPosition = new Vector2(0f, belowFrame);
            }
            if (_bossDebuffRow != null && _epicLaidDebuffs != _bossDebuffRow)
            {
                _epicLaidDebuffs = _bossDebuffRow;
                ((RectTransform)_bossDebuffRow.transform).anchoredPosition = new Vector2(0f, belowFrame - 46f);
                if (_bossDebuffSummary != null)
                    ((RectTransform)_bossDebuffSummary.transform).anchoredPosition = new Vector2(0f, belowFrame - 78f);
            }
        }

        /// <summary>Chamado todo frame depois que o combate decide se a barra do Boss está ligada.</summary>
        private void UpdateEpicBossBar(bool bossOn, float dt)
        {
            if (_bossBarRoot == null) return;
            EnsureEpicBossBar();
            if (!_epicBossBuilt || _epicBossGroup == null) return;

            if (bossOn && (!_epicWasOn || _epicLastBoss != _boss))
            {
                _epicIntroT = 0f;
                _epicOutroT = -1f;
                _epicLastBoss = _boss;
                float hp0 = _boss != null && _boss.MaxHp > 0 ? Mathf.Clamp01((float)_boss.Hp / _boss.MaxHp) : 1f;
                _epicBossTrail.Snap(hp0);
                _epicLastHp = _boss != null ? _boss.Hp : -1;
            }
            if (!bossOn && _epicWasOn) _epicOutroT = 0f;
            _epicWasOn = bossOn;

            LayoutEpicBossAttachments();

            if (bossOn)
            {
                _epicIntroT += dt;
                _bossBarRoot.SetActive(true);
            }
            else if (_epicOutroT >= 0f)
            {
                _epicOutroT += dt;
                if (_epicOutroT >= CombatBarVisualRules.BossOutroSeconds) { _epicOutroT = -1f; _bossBarRoot.SetActive(false); return; }
                _bossBarRoot.SetActive(true);
            }
            else return;

            float hp01 = _boss != null && _boss.MaxHp > 0 ? Mathf.Clamp01((float)_boss.Hp / _boss.MaxHp) : 0f;
            if (!bossOn && _boss != null && _boss.Hp <= 0) hp01 = 0f;

            // Entrada / saída
            float alpha, scaleX, reveal;
            if (bossOn)
            {
                alpha = CombatBarVisualRules.BossIntroAlpha(_epicIntroT);
                scaleX = CombatBarVisualRules.BossIntroScaleX(_epicIntroT);
                reveal = CombatBarVisualRules.BossIntroFillReveal(_epicIntroT);
            }
            else
            {
                alpha = CombatBarVisualRules.BossOutroAlpha(_epicOutroT);
                scaleX = 1f + 0.04f * (1f - alpha);
                reveal = 1f;
            }
            _epicBossGroup.alpha = alpha;
            _epicBossRootRt.localScale = new Vector3(scaleX, 1f, 1f);

            // Rastro de dano
            if (_boss != null && _boss.Hp < _epicLastHp && _epicLastHp >= 0) _epicHitFlash = 1f;
            if (_boss != null) _epicLastHp = _boss.Hp;
            _epicBossTrail.SetTarget(hp01);
            _epicBossTrail.Step(dt);
            float front = Mathf.Min(_epicBossTrail.Front, hp01) * reveal;
            float ghost = Mathf.Max(_epicBossTrail.Ghost, front) * reveal;
            _bossBarFill.fillAmount = front;
            if (_epicBossGhostRt != null)
            {
                _epicBossGhostRt.anchorMax = new Vector2(Mathf.Clamp01(ghost), 1f);
                _epicBossGhost.color = _epicBossTrail.HealPreviewActive
                    ? new Color(0.45f, 1f, 0.55f, 0.75f)
                    : new Color(1f, 0.84f, 0.52f, 0.92f);
            }

            // Fluxo de cor no preenchimento
            float t = Time.unscaledTime;
            float lowPulse = CombatBarVisualRules.BossLowHpPulse(hp01, t);
            if (_epicBossFlow != null)
            {
                _epicBossFlow.Fill = front;
                _epicBossFlow.Time = t * 1.3f;
                _epicBossFlow.Phase = 0.2f;
                var baseC = Color.Lerp(new Color(0.78f, 0.07f, 0.15f, 1f), new Color(1f, 0.30f, 0.10f, 1f), lowPulse);
                _epicBossFlow.BaseColor = baseC;
                _epicBossFlow.SetVerticesDirty();
            }

            // Clarão de impacto
            _epicHitFlash = Mathf.Max(0f, _epicHitFlash - dt * 4.5f);
            if (_epicBossFlash != null)
            {
                var frt = _epicBossFlash.rectTransform;
                frt.anchorMax = new Vector2(Mathf.Clamp01(Mathf.Max(ghost, front)), 1f);
                _epicBossFlash.color = new Color(1f, 0.95f, 0.85f, 0.45f * _epicHitFlash * _epicHitFlash);
            }

            // Aura + pulso de vida baixa; clarão dourado na entrada
            if (_epicBossGlow != null)
            {
                float introGlow = bossOn ? Mathf.Clamp01(1f - _epicIntroT / CombatBarVisualRules.BossIntroSeconds) : 0f;
                float breathe = 0.5f + 0.5f * Mathf.Sin(t * 1.6f);
                float a = 0.16f + 0.08f * breathe + 0.55f * introGlow + 0.45f * lowPulse;
                var c = Color.Lerp(new Color(0.62f, 0.22f, 0.85f), new Color(1f, 0.25f, 0.12f), Mathf.Max(lowPulse, introGlow * 0.5f));
                c.a = a * alpha;
                _epicBossGlow.color = c;
            }

            // Marcadores de fase
            for (int i = 0; i < _epicBossMarks.Length; i++)
            {
                if (_epicBossMarks[i] == null) continue;
                bool passed = CombatBarVisualRules.PhaseMarkPassed(hp01, EpicBossPhaseMarks[i]);
                _epicBossMarks[i].color = passed ? new Color(0.45f, 0.38f, 0.30f, 0.55f) : new Color(1f, 0.86f, 0.45f, 0.95f);
            }

            // Textos: nome na barra, números à direita, título/nível acima
            bool en = Session != null && Session.ActiveLanguage == GameLanguage.EN;
            if (_bossBarText != null && _boss != null)
            {
                _bossBarText.text = _boss.Name;
                _bossBarText.alignment = TextAnchor.MiddleLeft;
            }
            if (_epicBossHpText != null && _boss != null)
                _epicBossHpText.text = $"{Mathf.Max(0, _boss.Hp)} / {_boss.MaxHp}  <size=16>{Mathf.RoundToInt(hp01 * 100f)}%</size>";
            if (_epicBossHpText != null) _epicBossHpText.supportRichText = true;
            if (_epicBossTitle != null && _boss != null)
            {
                string title = en ? "BOSS" : "CHEFE";
                string phase = "";
                var brain = BossBrain;
                if (brain != null && brain.Genesis != null)
                {
                    var g = brain.Genesis;
                    phase = "  ·  " + (g.Phase == CrabGenesisPhase.Phase1 ? (en ? "Phase I" : "Fase I")
                        : g.Phase == CrabGenesisPhase.Phase2SporeBloom ? (en ? "Phase II" : "Fase II")
                        : (en ? "Phase III" : "Fase III"));
                }
                _epicBossTitle.text = $"✦  {title}  ·  {(en ? "Lv." : "Nv.")} {_boss.Level}{phase}  ✦";
            }
        }
    }
}
