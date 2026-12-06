namespace PlanetDiscover.Presentation
{
    public sealed partial class KharDunWorldCombatController
    {
        /// <summary>
        /// Combate em andamento (algum inimigo vivo engajado ou boss ativo) — o pré-carregamento de cena/vídeo
        /// espera passar (t548u: o pré-load nunca pode competir com o combate).
        /// </summary>
        public bool IsCombatActiveForPreload
        {
            get
            {
                if (_bossEngaged) return true;
                for (int i = 0; i < _enemies.Count; i++)
                {
                    var e = _enemies[i];
                    if (e != null && e.Hp > 0 && e.WasEngaged) return true;
                }
                return false;
            }
        }
    }
}
