using System;

namespace PlanetDiscover.Core.Items
{
    /// <summary>Onde o jogador está mexendo nas gemas.</summary>
    public enum GemWorkbenchVenue
    {
        /// <summary>Menu do herói (botão GEMAS) ou qualquer modal de gemas aberto fora do NPC.</summary>
        MenuAnywhere = 0,
        /// <summary>Oficina do Anão (Sala de Máquinas, Deck 02) ou outro balcão oficial do Anão.</summary>
        DwarfWorkshop = 1,
    }

    /// <summary>Operações que mudam gemas (ver/consultar o Códice nunca é bloqueado).</summary>
    public enum GemWorkbenchOperation
    {
        Socket = 0,
        Unsocket = 1,
        Fuse = 2,
    }

    public readonly struct GemWorkbenchDecision
    {
        public readonly bool Allowed;
        /// <summary>"ok" ou "premium_required" (mesmo código devolvido pela VPS).</summary>
        public readonly string Code;
        public readonly string MessagePt;
        public readonly string MessageEn;

        public GemWorkbenchDecision(bool allowed, string code, string pt, string en)
        {
            Allowed = allowed;
            Code = code;
            MessagePt = pt;
            MessageEn = en;
        }

        public string Message(bool portuguese) => portuguese ? MessagePt : MessageEn;
    }

    /// <summary>
    /// Regra oficial (Dez/2026): engastar, remover e fundir/aprimorar gemas pelo menu, em qualquer lugar,
    /// é exclusivo de contas Premium. Jogadores normais fazem isso apenas no Anão (Oficina do Anão,
    /// Sala de Máquinas, Deck 02). Espelho no servidor: Server/gem_sockets.mjs → evaluateGemWorkbenchAccess.
    /// </summary>
    public static class GemWorkbenchAccess
    {
        public const string CodeOk = "ok";
        public const string CodePremiumRequired = "premium_required";
        public const string VenueIdMenu = "menu";
        public const string VenueIdDwarf = "dwarf_workshop";

        public const string LockedTitlePt = "ENGASTE PELO MENU · EXCLUSIVO PREMIUM";
        public const string LockedTitleEn = "MENU SOCKETING · PREMIUM ONLY";
        public const string DwarfHintPt = "Sem Premium? Visite o Anão na Oficina (Sala de Máquinas, Deck 02) para engastar, remover e fundir gemas.";
        public const string DwarfHintEn = "No Premium? Visit the Dwarf at the Workshop (Engine Room, Deck 02) to socket, unsocket and fuse gems.";

        /// <summary>Último local em que uma gema foi alterada nesta sessão (vai no save para a VPS validar).</summary>
        public static GemWorkbenchVenue LastMutationVenue { get; private set; } = GemWorkbenchVenue.DwarfWorkshop;

        public static string VenueId(GemWorkbenchVenue venue) => venue == GemWorkbenchVenue.DwarfWorkshop ? VenueIdDwarf : VenueIdMenu;

        public static GemWorkbenchDecision Evaluate(bool isPremium, GemWorkbenchVenue venue, GemWorkbenchOperation op)
        {
            if (venue == GemWorkbenchVenue.DwarfWorkshop || isPremium)
                return new GemWorkbenchDecision(true, CodeOk, "", "");

            string actPt = op == GemWorkbenchOperation.Fuse ? "Fundir/aprimorar gemas" : op == GemWorkbenchOperation.Unsocket ? "Remover gemas" : "Engastar gemas";
            string actEn = op == GemWorkbenchOperation.Fuse ? "Fusing/upgrading gems" : op == GemWorkbenchOperation.Unsocket ? "Unsocketing gems" : "Socketing gems";
            return new GemWorkbenchDecision(false, CodePremiumRequired,
                actPt + " pelo menu é exclusivo Premium. " + DwarfHintPt,
                actEn + " from the menu is Premium only. " + DwarfHintEn);
        }

        /// <summary>Atalho com a conta atual (<see cref="PlayerEntitlements"/>).</summary>
        public static GemWorkbenchDecision Check(GemWorkbenchVenue venue, GemWorkbenchOperation op)
            => Evaluate(PlayerEntitlements.IsPremium, venue, op);

        public static bool IsMenuLocked(bool isPremium) => !isPremium;
        public static bool IsMenuLocked() => !PlayerEntitlements.IsPremium;

        /// <summary>Chamar depois de uma operação de gema que deu certo.</summary>
        public static void RecordMutation(GemWorkbenchVenue venue) => LastMutationVenue = venue;

        public static void ResetForTests() => LastMutationVenue = GemWorkbenchVenue.DwarfWorkshop;
    }

    /// <summary>
    /// Direitos da conta logada, vindos da VPS (accounts.is_premium / premium_until). Offline ou conta só
    /// local = sem Premium. A UI lê daqui e escuta <see cref="Changed"/> para atualizar o estado travado.
    /// </summary>
    public static class PlayerEntitlements
    {
        public static bool IsPremium { get; private set; }
        public static string PremiumUntilIso { get; private set; } = "";
        public static string Source { get; private set; } = "default";
        public static event Action Changed;

        /// <summary>premiumUntilIso vazio = Premium sem validade. Datas passadas desligam o Premium.</summary>
        public static void Apply(bool isPremium, string premiumUntilIso, string source, DateTime? nowUtc = null)
        {
            bool active = isPremium;
            if (active && !string.IsNullOrWhiteSpace(premiumUntilIso)
                && DateTime.TryParse(premiumUntilIso, System.Globalization.CultureInfo.InvariantCulture,
                    System.Globalization.DateTimeStyles.AdjustToUniversal | System.Globalization.DateTimeStyles.AssumeUniversal, out var until))
            {
                active = until > (nowUtc ?? DateTime.UtcNow);
            }
            bool changed = active != IsPremium;
            IsPremium = active;
            PremiumUntilIso = premiumUntilIso ?? "";
            Source = string.IsNullOrEmpty(source) ? "unknown" : source;
            if (changed) Changed?.Invoke();
        }

        public static void Clear(string source = "logout") => Apply(false, "", source);
    }
}
