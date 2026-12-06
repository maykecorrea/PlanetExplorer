using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;

namespace PlanetDiscover.Presentation.Dream
{
    /// <summary>
    /// Orçamento por frame para montar o Mundo dos Sonhos sem congelar o vídeo de loading (~4 ms/frame).
    /// As rotinas de montagem são iteradores que fazem <c>if (DreamBudget.Over) yield return null;</c> entre peças e
    /// <c>yield return Sub();</c> para sub-rotinas (achatadas aqui, sem custo de frame). Em EditMode/capturas/testes
    /// <see cref="RunSync"/> roda tudo de uma vez (Over é sempre falso e <see cref="Synchronous"/> é verdadeiro).
    /// </summary>
    public static class DreamBudget
    {
        private static readonly Stopwatch Slice = new Stopwatch();
        private static double _limitMs = double.MaxValue;
        public static bool Synchronous { get; private set; } = true;
        private static double _lastCheck;
        private static double _worstUnit; private static string _worstUnitStep = "";
        /// <summary>Verdadeiro quando a fatia do frame estourou. Também mede a maior "unidade" indivisível entre checagens.</summary>
        public static bool Over
        {
            get
            {
                if (Synchronous) return false;
                double now = Slice.Elapsed.TotalMilliseconds;
                double unit = now - _lastCheck; _lastCheck = now;
                if (unit > _worstUnit) { _worstUnit = unit; _worstUnitStep = CurrentStep; }
                return now >= _limitMs;
            }
        }

        public struct Stats
        {
            public int Frames; public double WorstSliceMs, TotalWorkMs, WallSeconds, WorstUnitMs; public string WorstStep, WorstUnitStep;
            public string SlowSlices; // fatias > 8 ms: "início→fim=ms"
            public override string ToString() => $"frames={Frames} trabalho={TotalWorkMs:0.0}ms pior_fatia={WorstSliceMs:0.00}ms ({WorstStep}) maior_unidade={WorstUnitMs:0.00}ms ({WorstUnitStep}) parede={WallSeconds:0.00}s" + (string.IsNullOrEmpty(SlowSlices) ? "" : " lentas[" + SlowSlices + "]");
        }
        public static Stats Last;
        public static string CurrentStep = "";

        /// <summary>Executa tudo no mesmo frame (EditMode, capturas, testes).</summary>
        public static void RunSync(IEnumerator root)
        {
            bool prev = Synchronous; Synchronous = true;
            var sw = Stopwatch.StartNew();
            try
            {
                var stack = new Stack<IEnumerator>(); stack.Push(root);
                while (stack.Count > 0)
                {
                    var e = stack.Peek();
                    if (!e.MoveNext()) { stack.Pop(); continue; }
                    if (e.Current is IEnumerator sub) stack.Push(sub);
                }
            }
            finally { Synchronous = prev; }
            Last = new Stats { Frames = 1, WorstSliceMs = sw.Elapsed.TotalMilliseconds, TotalWorkMs = sw.Elapsed.TotalMilliseconds, WallSeconds = (float)sw.Elapsed.TotalSeconds, WorstStep = "sync" };
        }

        /// <summary>Coroutine do Unity: espalha o trabalho em fatias de <paramref name="msPerFrame"/>.</summary>
        public static IEnumerator Run(IEnumerator root, double msPerFrame)
        {
            Synchronous = false; _limitMs = msPerFrame;
            var stats = new Stats(); var wall = Stopwatch.StartNew();
            var stack = new Stack<IEnumerator>(); stack.Push(root);
            _worstUnit = 0; _worstUnitStep = ""; _lastCheck = 0;
            Slice.Restart(); string startStep = CurrentStep; var slow = new System.Text.StringBuilder();
            while (stack.Count > 0)
            {
                var e = stack.Peek();
                bool more;
                try { more = e.MoveNext(); }
                catch { Synchronous = true; throw; }
                if (!more) { stack.Pop(); continue; }
                if (e.Current is IEnumerator sub) { stack.Push(sub); continue; }
                // fim da fatia: registra e devolve o frame (o vídeo/nebulosa seguem rodando)
                double ms = Slice.Elapsed.TotalMilliseconds;
                stats.TotalWorkMs += ms; stats.Frames++;
                if (ms > stats.WorstSliceMs) { stats.WorstSliceMs = ms; stats.WorstStep = startStep + "→" + CurrentStep; }
                if (ms > 8.0) slow.Append(startStep).Append('→').Append(CurrentStep).Append('=').Append(ms.ToString("0")).Append(' ');
                yield return e.Current; // null ou YieldInstruction (ex.: ResourceRequest)
                Slice.Restart(); _lastCheck = 0; startStep = CurrentStep;
            }
            double last = Slice.Elapsed.TotalMilliseconds;
            stats.TotalWorkMs += last; stats.Frames++;
            if (last > stats.WorstSliceMs) { stats.WorstSliceMs = last; stats.WorstStep = CurrentStep; }
            stats.WallSeconds = (float)wall.Elapsed.TotalSeconds;
            stats.WorstUnitMs = _worstUnit; stats.WorstUnitStep = _worstUnitStep; stats.SlowSlices = slow.ToString().Trim();
            Last = stats;
            Synchronous = true; _limitMs = double.MaxValue;
        }
    }
}
