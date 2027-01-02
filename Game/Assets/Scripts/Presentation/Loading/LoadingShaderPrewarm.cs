using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetDiscover.Presentation.Loading
{
    /// <summary>
    /// Pré-aquecimento de shaders sob a tela de loading (t563u). Monta em runtime um
    /// <see cref="ShaderVariantCollection"/> com as variantes-base dos shaders que a cena de destino usa logo no 1º
    /// frame (sonho: os 6 shaders PD_Dream*; sempre: URP Lit/Unlit/partículas e o toon dos personagens) e chama
    /// <see cref="ShaderVariantCollection.WarmUpProgressively"/> poucas variantes por frame, enquanto o vídeo roda.
    /// Os shaders chegam por Resources.LoadAsync/Shader.Find; nenhum frame passa do orçamento.
    /// Observação: em SRP o WarmUp compila os programas; PSOs completos dependem do GPU real — um
    /// GraphicsStateCollection gravado na máquina-alvo pode substituir/ampliar isto depois (sem mudar a chamada).
    /// </summary>
    public static class LoadingShaderPrewarm
    {
        public static readonly string[] DreamShaderResources =
        {
            "Shaders/Dream/PD_DreamIridescent", "Shaders/Dream/PD_DreamVeil", "Shaders/Dream/PD_DreamMote",
            "Shaders/Dream/PD_DreamSky", "Shaders/Dream/PD_DreamFogLayer", "Shaders/Dream/PD_DreamLightShaft",
        };
        public static readonly string[] CommonShaderNames =
        {
            "Universal Render Pipeline/Lit", "Universal Render Pipeline/Unlit", "Universal Render Pipeline/Simple Lit",
            "Universal Render Pipeline/Particles/Unlit", "Universal Render Pipeline/Particles/Lit", "UI/Default",
        };

        public static bool Done { get; private set; }
        public static bool IncludeUrpInEditor = false;
        public static string LastReport { get; private set; } = "";
        private static readonly HashSet<string> Warmed = new HashSet<string>();

        public static IEnumerator Run(bool dreamTarget, double budgetMs = 3.0)
        {
            Done = false;
            var total = Stopwatch.StartNew(); var work = new Stopwatch(); var frame = Stopwatch.StartNew();
            double worst = 0; int frames = 1, variants = 0, shaders = 0;
            var list = new List<Shader>();
            work.Start();
            // No editor o WarmUp de um shader URP grande vira compilação de variante (Shader.EditorCompileVariant: 100–500 ms
            // por chamada, medido) — lá só os shaders do projeto; no player (variantes já compiladas) entram os URP também.
            foreach (var n in (Application.isEditor && !IncludeUrpInEditor) ? new string[0] : CommonShaderNames)
            {
                var sh = Shader.Find(n);
                if (sh != null) list.Add(sh);
            }
            work.Stop();
            if (dreamTarget)
                foreach (var res in DreamShaderResources)
                {
                    var rq = Resources.LoadAsync<Shader>(res); // pode esperar a cena parqueada; não segura a ativação
                    while (!rq.isDone) { yield return null; frame.Restart(); frames++; }
                    if (rq.asset is Shader sh) list.Add(sh);
                }
            work.Start();
            var svc = new ShaderVariantCollection { name = "PD_LoadingPrewarm" };
            var passes = new[] { PassType.ScriptableRenderPipeline, PassType.ScriptableRenderPipelineDefaultUnlit, PassType.Normal };
            foreach (var sh in list)
            {
                if (sh == null || !Warmed.Add(sh.name)) continue;
                shaders++;
                foreach (var pt in passes)
                {
                    try { if (svc.Add(new ShaderVariantCollection.ShaderVariant(sh, pt))) variants++; }
                    catch (System.ArgumentException) { /* a variante não existe para esse tipo de passe */ }
                }
            }
            if (svc.variantCount > 0)
            {
                while (!svc.WarmUpProgressively(1))
                {
                    double ms = frame.Elapsed.TotalMilliseconds;
                    if (ms >= budgetMs)
                    {
                        worst = System.Math.Max(worst, ms);
                        work.Stop(); yield return null; work.Start(); frame.Restart(); frames++;
                    }
                }
            }
            worst = System.Math.Max(worst, frame.Elapsed.TotalMilliseconds);
            work.Stop();
            Object.Destroy(svc);
            Done = true;
            LastReport = (LastReport.Length > 0 ? LastReport + " | " : "") + $"[ShaderWarm] shaders={shaders} variantes={variants} trabalho={work.Elapsed.TotalMilliseconds:0.0}ms maior_frame={worst:0.0}ms frames={frames} parede={total.Elapsed.TotalMilliseconds:0}ms";
            UnityEngine.Debug.Log(LastReport);
        }
    }
}
