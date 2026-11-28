namespace PlanetDiscover.Presentation.UI
{
    public enum PanelPhase
    {
        Hidden = 0,
        Open = 1,
        /// <summary>Animação de fechamento rodando: logicamente FECHADO (sem input), mas ainda desenhado.</summary>
        Closing = 2
    }

    /// <summary>
    /// Máquina de estados pura (testável em EditMode, sem UnityEngine) da visibilidade de um painel.
    /// - <see cref="LogicalOpen"/> é a fonte de verdade do "está aberto?" (substitui ler style.display == Flex):
    ///   vira true em <see cref="BeginOpen"/> e false no instante em que o fechamento COMEÇA, não quando a animação termina.
    /// - Cada fechamento animado recebe um token; reabrir no meio invalida o token, então o fim agendado do fechamento
    ///   antigo nunca esconde um painel que foi reaberto.
    /// </summary>
    public sealed class PanelVisibilityState
    {
        private int _generation;

        public PanelPhase Phase { get; private set; } = PanelPhase.Hidden;
        public int Generation => _generation;

        public bool LogicalOpen => Phase == PanelPhase.Open;
        /// <summary>O painel ainda está na tela (aberto ou fechando).</summary>
        public bool Displayed => Phase != PanelPhase.Hidden;
        /// <summary>Input só chega ao painel quando aberto; durante o fechamento fica bloqueado.</summary>
        public bool InputAllowed => Phase == PanelPhase.Open;

        /// <summary>Abre. Devolve a fase anterior (Hidden = entrada do zero; Closing = reverter a saída; Open = nada a fazer).</summary>
        public PanelPhase BeginOpen()
        {
            var prev = Phase;
            if (prev != PanelPhase.Open)
            {
                _generation++; // invalida qualquer fim de fechamento pendente
                Phase = PanelPhase.Open;
            }
            return prev;
        }

        /// <summary>
        /// Começa a fechar. Sem animação (ou já escondido) o painel vai direto a Hidden e devolve -1.
        /// Animado: vira Closing e devolve o token a passar para <see cref="CompleteClose"/>.
        /// Já em Closing: devolve o token atual (não reinicia a animação) ou, se !animate, termina na hora (-1).
        /// </summary>
        public int BeginClose(bool animate)
        {
            if (Phase == PanelPhase.Hidden) return -1;
            if (Phase == PanelPhase.Closing)
            {
                if (animate) return _generation;
                _generation++;
                Phase = PanelPhase.Hidden;
                return -1;
            }
            _generation++;
            if (!animate)
            {
                Phase = PanelPhase.Hidden;
                return -1;
            }
            Phase = PanelPhase.Closing;
            return _generation;
        }

        /// <summary>Fim da animação de fechamento. True só se o token ainda vale (não reabriu nem foi forçado).</summary>
        public bool CompleteClose(int token)
        {
            if (Phase != PanelPhase.Closing || token != _generation) return false;
            Phase = PanelPhase.Hidden;
            return true;
        }

        /// <summary>Esconde sem animar (RegisterPanel, troca direta de painel, reset).</summary>
        public void ForceHidden()
        {
            if (Phase != PanelPhase.Hidden) _generation++;
            Phase = PanelPhase.Hidden;
        }
    }
}
