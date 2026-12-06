namespace PlanetDiscover.Presentation.Loading
{
    /// <summary>
    /// Rótulos do que está rodando neste frame (etapa da transição, passo do init da cena) — só para medição:
    /// a sonda do caminho real grava isso junto de cada frame lento, para separar custo do jogo de custo do editor.
    /// </summary>
    public static class FrameTag
    {
        public static string Stage = "";
        public static string Init = "";
    }
}
