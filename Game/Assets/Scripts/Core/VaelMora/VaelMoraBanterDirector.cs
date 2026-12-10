using System;
using System.Collections.Generic;

namespace PlanetDiscover.Core.VaelMora
{
    /// <summary>
    /// Banter de exploração NÃO bloqueante (§4): escolhe e enfileira falas curtas por gatilho, sem nunca travar o controle.
    /// Cada grupo toca uma vez (o idle pode repetir após um intervalo longo). Cooldown global evita falas em cima de falas.
    /// </summary>
    public sealed class VaelMoraBanterDirector
    {
        public const float GlobalCooldown = 20f;
        public const float IdleSeconds = 45f;
        public const float IdleRepeatSeconds = 240f;

        private readonly HashSet<string> _played = new HashSet<string>();
        private readonly Queue<VaelMoraLine> _queue = new Queue<VaelMoraLine>();
        private float _cooldown;
        private float _idle;
        private float _lineTimer;
        private float _sinceIdleBanter = 999f;
        private VaelMoraZone _lastZone = VaelMoraZone.None;
        private bool _wasInAcid;
        public VaelMoraLine Current { get; private set; }
        public bool Suspended { get; set; }   // durante cutscenes
        public bool AureliaInParty { get; set; } = true; // falso até recrutar Aurelia em Vael-Mora
        public event Action<VaelMoraLine> LineStarted;

        public bool HasPlayed(string banterId) => _played.Contains(banterId);

        public bool Fire(BanterTrigger t)
        {
            if (Suspended || _cooldown > 0f || Current != null) return false;
            foreach (var b in VaelMoraDialogueCatalog.Banters)
            {
                if (b.Trigger != t) continue;
                if (!AureliaInParty && ContainsSpeaker(b, VaelMoraDialogueCatalog.Aurelia)) continue;
                bool repeatableIdle = t == BanterTrigger.ParadoTempoDemais && _sinceIdleBanter >= IdleRepeatSeconds;
                if (_played.Contains(b.Id) && !repeatableIdle) continue;
                _played.Add(b.Id);
                foreach (var l in b.Lines) _queue.Enqueue(l);
                if (t == BanterTrigger.ParadoTempoDemais) _sinceIdleBanter = 0f;
                NextLine();
                return true;
            }
            return false;
        }

        /// <summary>Chamado todo frame com o estado do herói.</summary>
        public void Tick(float dt, VaelMoraZone zone, bool heroMoving, bool inAcidWithImmunity, bool rapidTimeShifting)
        {
            if (dt <= 0f) return;
            _cooldown = Math.Max(0f, _cooldown - dt);
            _sinceIdleBanter += dt;
            if (Current != null)
            {
                _lineTimer -= dt;
                if (_lineTimer <= 0f) { if (_queue.Count > 0) NextLine(); else { Current = null; _cooldown = GlobalCooldown; } }
            }
            _idle = heroMoving ? 0f : _idle + dt;

            if (rapidTimeShifting) Fire(BanterTrigger.TrocasDeTempoSeguidas);
            if (inAcidWithImmunity && !_wasInAcid) Fire(BanterTrigger.EntrouNoAcidoImune);
            _wasInAcid = inAcidWithImmunity;

            if (zone != _lastZone)
            {
                _lastZone = zone;
                if (zone == VaelMoraZone.BosqueDeVidro) Fire(BanterTrigger.BosqueDeVidro);
                else if (zone == VaelMoraZone.PontesSobreORio) Fire(BanterTrigger.PontesSobreORio);
                else if (zone == VaelMoraZone.RuinasAfundadas) Fire(BanterTrigger.RuinasAfundadas);
            }
            if (_idle >= IdleSeconds) { if (Fire(BanterTrigger.ParadoTempoDemais)) _idle = 0f; }
        }

        private static bool ContainsSpeaker(VaelMoraBanter banter, string speaker)
        {
            if (banter?.Lines == null) return false;
            for (int i = 0; i < banter.Lines.Count; i++)
                if (string.Equals(banter.Lines[i].Speaker, speaker, StringComparison.OrdinalIgnoreCase))
                    return true;
            return false;
        }

        private void NextLine()
        {
            Current = _queue.Dequeue();
            _lineTimer = Math.Max(2.5f, Current.Seconds);
            LineStarted?.Invoke(Current);
        }
    }

    /// <summary>Pedestal de Prisma Secundário (Ruínas): alinhar 3 prismas em passos de 45° para levar a luz até a relíquia.</summary>
    public sealed class RuinsPrismPuzzle
    {
        public static readonly int[] Solution = { 3, 6, 1 };  // passos de 45°
        public readonly int[] Steps = { 0, 0, 0 };
        public bool Solved { get; private set; }

        public bool Rotate(int prism)
        {
            if (Solved || prism < 0 || prism >= Steps.Length) return false;
            Steps[prism] = (Steps[prism] + 1) % 8;
            Solved = Steps[0] == Solution[0] && Steps[1] == Solution[1] && Steps[2] == Solution[2];
            return Solved;
        }

        /// <summary>Quantos prismas consecutivos (a partir da fonte) já passam a luz adiante (feedback visual do feixe).</summary>
        public int LitSegments()
        {
            int n = 0;
            for (int i = 0; i < Steps.Length; i++) { if (Steps[i] != Solution[i]) break; n++; }
            return n;
        }

        /// <summary>Restaura os 3 prismas para a posição alinhada ao carregar um save já resolvido.</summary>
        public void RestoreSolved()
        {
            for (int i = 0; i < Steps.Length && i < Solution.Length; i++) Steps[i] = Solution[i];
            Solved = true;
        }
    }
}
