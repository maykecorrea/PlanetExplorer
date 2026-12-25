namespace PlanetDiscover.Presentation.Party
{
    /// <summary>
    /// Regras puras da troca de corpo controlado na party (TAB, card da IA do Grupo, morte do líder).
    /// Há no máximo 3 corpos de mundo (herói, parceiro, acompanhante extra) para até 5 unidades: quando a rotação
    /// completa dos 3 corpos não é possível, a troca simples precisa trazer o corpo que É do novo líder; e o
    /// equipamento só é reaplicado se o corpo controlado pertence mesmo ao novo líder (senão a armadura/arma de uma
    /// unidade ia parar no corpo de outra: pernas sem armadura, arma errada — regressão v107).
    /// </summary>
    public static class PartyBodySwapRules
    {
        public enum BodyToControl { PartnerBody = 0, ExtraBody = 1 }

        public static BodyToControl ChooseBodyForNewLeader(bool hasBodyMap, bool partnerBodyIsNewLeader, bool extraBodyIsNewLeader)
        {
            if (!hasBodyMap) return BodyToControl.PartnerBody;           // 2 corpos: troca simples (v106)
            if (extraBodyIsNewLeader && !partnerBodyIsNewLeader) return BodyToControl.ExtraBody;
            return BodyToControl.PartnerBody;
        }

        /// <summary>Reaplica arma/armadura do novo líder no corpo controlado? Só se o corpo for dele (ou sem mapa, 2 corpos).</summary>
        public static bool ShouldReapplyLeaderEquipment(bool hasBodyMap, bool controlledBodyIsNewLeader) => !hasBodyMap || controlledBodyIsNewLeader;

        /// <summary>Corpo assumido ainda marcado como morto (caiu e a unidade levantou por poção/reraise): levanta antes de controlar.</summary>
        public static bool ShouldReviveControlledBody(bool bodyIsDead, bool unitAlive) => bodyIsDead && unitAlive;

        /// <summary>
        /// Na troca simples de 2 corpos, só troca _heroActor ↔ _partnerActor quando não há mapa ainda ou quando
        /// o corpo do parceiro pertence realmente ao novo líder (em grupos 4–5 o novo líder pode não ter corpo 3D ainda).
        /// </summary>
        public static bool ShouldSwapSimpleTwoBodyPair(bool hasBodyMap, bool partnerBodyIsNewLeader, bool controlledBodyIsNewLeader)
            => !hasBodyMap || (partnerBodyIsNewLeader && !controlledBodyIsNewLeader);

        /// <summary>Só troca o enmity entre herói e parceiro quando ambos realmente trocaram de posição e o novo parceiro está vivo.</summary>
        public static bool ShouldSwapHeroAndPartnerEnmity(bool prevLeaderBecamePartner, bool prevPartnerBecameLeader, bool newPartnerAlive)
            => prevLeaderBecamePartner && prevPartnerBecameLeader && newPartnerAlive;

        /// <summary>
        /// Evita troca silenciosa onde a HUD muda para o novo líder enquanto o corpo controlado permanece no personagem antigo
        /// (ex.: "Kael" em cima do corpo do Orion). Com mapa de corpos ativo, pelo menos um dos corpos em cena precisa ser o novo líder.
        /// </summary>
        public static bool CanCompleteControlledSwap(
            bool bodiesAlreadyRotated,
            bool hasBodyMap,
            bool heroBodyIsNewLeader,
            bool partnerBodyIsNewLeader,
            bool extraBodyIsNewLeader)
        {
            if (bodiesAlreadyRotated || !hasBodyMap) return true;
            return heroBodyIsNewLeader || partnerBodyIsNewLeader || extraBodyIsNewLeader;
        }
    }
}
