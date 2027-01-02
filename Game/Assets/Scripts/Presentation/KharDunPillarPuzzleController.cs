using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Presentation.UI;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Enigma dos 4 Pilares (Cenário B) no mapa:
    /// F no pilar → modal "Qual você quer ativar?" → o pilar acende com o símbolo (fica aceso, vai no save).
    /// Com os 4: ERRADO → tudo vermelho → guerra (20 monstros Lv.3+ nascendo das trevas); morrer volta ao checkpoint e reseta;
    /// CERTO → verde → roxo+azul e a Ponte de Cristal aparece. No 2º erro o Valerius diz "Deixa que eu resolvo." e resolve.
    /// Regras puras: Core/Story/KharDunPillarPuzzle.cs.
    /// </summary>
    public sealed class KharDunPillarPuzzleController : MonoBehaviour
    {
        private KharDunSceneRuntimeController _scene;
        private readonly PillarActivationGlow[] _glows = new PillarActivationGlow[4];
        private readonly Transform[] _sockets = new Transform[4];
        private PillarSymbolChoiceModal _modal;
        private int _openPillar = -1;
        private float _sequenceTimer;
        private enum Seq { None, WrongFlash, CorrectFlash, PartnerFlash, PartnerTalk, PartnerSolveFlash }
        private Seq _seq;

        public bool IsModalOpen => _modal != null && (_modal.IsOpen || _modal.IsDialogueShowing);
        /// <summary>Segura o input do herói (modal aberto ou a fala do Valerius).</summary>
        public bool IsBlockingInput => IsModalOpen || Time.unscaledTime < _blockUntil; // o clique que fechou não vira "andar"
        private float _blockUntil;
        public PillarSymbolChoiceModal Modal => _modal;
        public PillarActivationGlow GetGlow(int i) => i >= 0 && i < 4 ? _glows[i] : null;

        private GameSession Session => _scene != null ? _scene.Session : null;
        private Chapter01TrilogyProgressState Prog => Session?.Chapter01Trilogy;

        public void Bind(KharDunSceneRuntimeController scene)
        {
            _scene = scene;
            _modal = GetComponent<PillarSymbolChoiceModal>() ?? gameObject.AddComponent<PillarSymbolChoiceModal>();
            _modal.EnsureBuilt();
            FindPillars();
            var wc = _scene != null ? _scene.WorldCombat : null;
            if (wc != null) { wc.PillarWarCleared -= OnWarCleared; wc.PillarWarCleared += OnWarCleared; }
            SyncFromSave(animate: false);
            // Save gravado no meio da guerra: a guerra recomeça ao carregar
            if (Prog != null && Prog.CenarioBPillarWarActive && wc != null && !wc.IsPillarWarActive) StartWar();
        }

        private void FindPillars()
        {
            var root = _scene != null ? _scene.GetSocketsRoot() : null;
            var pillarModels = new List<Transform>();
            foreach (var t in FindObjectsByType<Transform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                if (t.name == "cavern_light_pillar_4sides") pillarModels.Add(t);
            Vector3 center = Vector3.zero; int n = 0;
            for (int i = 0; i < 4; i++)
            {
                string sn = KharDunPillarPuzzleData.PillarSocketNames[i];
                Transform s = root != null ? root.transform.Find(sn) : null;
                if (s == null) { var g = GameObject.Find(sn); if (g != null) s = g.transform; }
                _sockets[i] = s;
                if (s != null) { center += s.position; n++; }
            }
            if (n > 0) center /= n;
            for (int i = 0; i < 4; i++)
            {
                var s = _sockets[i];
                if (s == null) continue;
                Transform best = null; float bd = 3.5f;
                for (int k = 0; k < pillarModels.Count; k++)
                {
                    float d = Vector2.Distance(new Vector2(pillarModels[k].position.x, pillarModels[k].position.z), new Vector2(s.position.x, s.position.z));
                    if (d < bd) { bd = d; best = pillarModels[k]; }
                }
                var lightGo = GameObject.Find("Light_" + KharDunPillarPuzzleData.PillarSocketNames[i]);
                var go = new GameObject("PillarGlow_" + i);
                go.transform.SetParent(transform, false);
                go.transform.position = s.position;
                var glow = go.AddComponent<PillarActivationGlow>();
                glow.Bind(best, lightGo != null ? lightGo.GetComponent<Light>() : null, center);
                _glows[i] = glow;
            }
        }

        public Vector3 PlazaCenter
        {
            get
            {
                Vector3 c = Vector3.zero; int n = 0;
                for (int i = 0; i < 4; i++) if (_sockets[i] != null) { c += _sockets[i].position; n++; }
                return n > 0 ? c / n : (_scene != null && _scene.HeroTransform != null ? _scene.HeroTransform.position : Vector3.zero);
            }
        }

        /// <summary>Aplica o estado do save nos 4 pilares (load, rewind, cena aberta).</summary>
        public void SyncFromSave(bool animate)
        {
            var p = Prog;
            if (p == null) return;
            KharDunPillarPuzzle.Normalize(p);
            for (int i = 0; i < 4; i++)
                _glows[i]?.SetState(KharDunPillarPuzzle.GlowStateOf(p, i), p.CenarioBPillarChosenSymbols[i], animate);
        }

        /// <summary>Sincroniza com o save só fora de uma sequência (vermelho/verde/fala) para não cortar a animação.</summary>
        public void SyncFromSaveIfIdle()
        {
            if (_seq == Seq.None) SyncFromSave(animate: false);
        }

        /// <summary>Abre o modal da Placa no chão ("Ative na ordem para desbloquear o caminho.").</summary>
        public void OpenTabletInscription()
        {
            if (_modal == null || IsModalOpen) return;
            _blockUntil = Time.unscaledTime + 0.2f;
            _modal.OpenTabletInscription(() => _blockUntil = Time.unscaledTime + 0.2f);
        }

        /// <summary>F no pilar.</summary>
        public void Interact(int pillarIndex)
        {
            var p = Prog;
            if (p == null || pillarIndex < 0 || pillarIndex > 3) return;
            KharDunPillarPuzzle.Normalize(p);
            if (p.CenarioBPillarPuzzleSolved) { _scene.Toast("Os 4 Pilares já estão alinhados — a Ponte de Cristal está aberta."); return; }
            if (p.CenarioBPillarWarActive) { _scene.Toast("Os pilares estão vermelhos! Derrote os monstros das trevas primeiro."); return; }
            if (_seq != Seq.None) return;
            _openPillar = pillarIndex;
            _modal.Open(pillarIndex, p.CenarioBPillarChosenSymbols[pillarIndex], p.CenarioBPillarWrongAttempts, OnChosen, () => { _openPillar = -1; _blockUntil = Time.unscaledTime + 0.2f; });
        }

        private void OnChosen(CavernPillarSymbol sym)
        {
            var p = Prog;
            int idx = _openPillar;
            _openPillar = -1;
            _blockUntil = Time.unscaledTime + 0.2f;
            if (p == null || idx < 0) return;
            var outcome = KharDunPillarPuzzle.Choose(p, idx, sym);
            switch (outcome)
            {
                case PillarChoiceOutcome.PillarSet:
                    _glows[idx]?.SetState(PillarGlowState.Activated, (int)sym, animate: true);
                    _scene.Toast($"Pilar aceso: {KharDunPillarPuzzleData.SymbolName(sym)} [{KharDunPillarPuzzleData.SymbolGlyph(sym)}]");
                    break;
                case PillarChoiceOutcome.WrongCombination:
                    _glows[idx]?.SetState(PillarGlowState.Activated, (int)sym, animate: true);
                    BeginSeq(Seq.WrongFlash, 0.9f);
                    break;
                case PillarChoiceOutcome.CorrectCombination:
                    _glows[idx]?.SetState(PillarGlowState.Activated, (int)sym, animate: true);
                    BeginSeq(Seq.CorrectFlash, 0.8f);
                    break;
                case PillarChoiceOutcome.PartnerTakesOver:
                    _glows[idx]?.SetState(PillarGlowState.Activated, (int)sym, animate: true);
                    BeginSeq(Seq.PartnerFlash, 0.9f);
                    break;
            }
            _scene.RefreshObjectiveText();
        }

        private void BeginSeq(Seq s, float wait) { _seq = s; _sequenceTimer = wait; }

        private void Update()
        {
            if (_seq == Seq.None || _seq == Seq.PartnerTalk) return;
            _sequenceTimer -= Time.deltaTime;
            if (_sequenceTimer > 0f) return;
            switch (_seq)
            {
                case Seq.WrongFlash:
                    SetAll(PillarGlowState.Wrong);
                    _scene.Toast("COMBINAÇÃO ERRADA! A caverna sangra em vermelho — os mortos se levantam!");
                    StartWar();
                    _seq = Seq.None;
                    break;
                case Seq.CorrectFlash:
                    SetAll(PillarGlowState.Correct);
                    _scene.Toast("Os 4 Pilares ressoam em verde!");
                    BeginSeq(Seq.PartnerSolveFlash, 1.6f);
                    break;
                case Seq.PartnerFlash:
                    SetAll(PillarGlowState.Wrong);
                    _seq = Seq.PartnerTalk;
                    _modal.ShowPartnerLine(KharDunPillarPuzzleData.PartnerLine, 3.4f, () => { _blockUntil = Time.unscaledTime + 0.2f; OnPartnerLineDone(); });
                    break;
                case Seq.PartnerSolveFlash:
                    FinishSolved();
                    _seq = Seq.None;
                    break;
            }
        }

        private void OnPartnerLineDone()
        {
            var p = Prog;
            if (p == null) { _seq = Seq.None; return; }
            KharDunPillarPuzzle.ApplyPartnerSolve(p);
            for (int i = 0; i < 4; i++) _glows[i]?.SetState(PillarGlowState.Activated, p.CenarioBPillarChosenSymbols[i], animate: true);
            _scene.Toast("Valerius ativa os pilares um a um: [C] → [◇] → [^^] → [C*].");
            BeginSeq(Seq.CorrectFlash, 1.0f);
        }

        private void FinishSolved()
        {
            SetAll(PillarGlowState.Solved);
            _scene.OnPillarPuzzleSolved();
        }

        private void SetAll(PillarGlowState s)
        {
            var p = Prog;
            for (int i = 0; i < 4; i++) _glows[i]?.SetState(s, p != null ? p.CenarioBPillarChosenSymbols[i] : -1, animate: true);
        }

        private void StartWar()
        {
            var wc = _scene != null ? _scene.WorldCombat : null;
            if (wc == null) { OnWarCleared(); return; }
            wc.StartPillarWar(PlazaCenter, KharDunPillarPuzzleData.WarMonsterCount, KharDunPillarPuzzleData.WarMinLevel, KharDunPillarPuzzleData.WarMaxLevel);
            if (!wc.IsPillarWarActive && Prog != null && Prog.CenarioBPillarWarActive)
                OnWarCleared();
        }

        private void OnWarCleared()
        {
            var p = Prog;
            if (p == null) return;
            KharDunPillarPuzzle.OnWarCleared(p);
            SyncFromSave(animate: false);
            _scene.Toast("Os monstros das trevas caíram. Os pilares apagaram — tente outra combinação.");
            _scene.RefreshObjectiveText();
        }

        /// <summary>Morte do herói (depois do rewind): reseta os pilares, mantém os erros.</summary>
        public void OnHeroDeathRewind(int attemptsBeforeRewind)
        {
            var p = Prog;
            if (p == null) return;
            _seq = Seq.None;
            _modal.Close();
            KharDunPillarPuzzle.OnHeroDeathReset(p, attemptsBeforeRewind);
            SyncFromSave(animate: false);
        }

        private void OnDestroy()
        {
            var wc = _scene != null ? _scene.WorldCombat : null;
            if (wc != null) wc.PillarWarCleared -= OnWarCleared;
        }
    }
}
