namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Menus não pausam o mundo (t536u): o combate segue rodando com loja/inventário abertos.
    /// Arquivo separado para não conflitar com o combate no arquivo principal.
    /// </summary>
    public sealed partial class KharDunWorldCombatController
    {
        /// <summary>Herói caído (contagem até o respawn): a cena fecha os menus de gameplay.</summary>
        public bool IsHeroDown => _heroDeathTimer > 0f;
    }
}
