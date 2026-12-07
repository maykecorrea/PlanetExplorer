using System;
using System.Text;

namespace PlanetDiscover.Core.Items
{
    /// <summary>Estado da ação principal (COMPRAR / VENDER / RECOMPRAR) de um card de loja.</summary>
    public enum ShopActionState
    {
        Ready = 0,
        SoldOut = 1,
        CannotAfford = 2,
        Empty = 3
    }

    /// <summary>
    /// Matemática pura (zero Unity) do layout e das regras de exibição da Loja NPC:
    /// altura dos cards (~4 itens visíveis preenchendo a lista), tamanho da arte, total do pedido,
    /// estado de "não pode pagar" e formatação de valores por idioma. Testável em EditMode.
    /// </summary>
    public static class ShopLayoutMath
    {
        public const int TargetVisibleCards = 4;
        public const float CardGap = 10f;
        public const float MinCardHeight = 132f;
        public const float MaxCardHeight = 188f;
        public const float DefaultCardHeight = 156f;
        public const float CardPadding = 10f;

        /// <summary>
        /// Altura do card para que <paramref name="visibleCards"/> cards (com <paramref name="gap"/> entre eles)
        /// preencham exatamente a viewport da lista, limitada a [Min, Max].
        /// </summary>
        public static float ComputeCardHeight(float viewportHeight, int visibleCards = TargetVisibleCards, float gap = CardGap)
        {
            if (viewportHeight <= 1f || visibleCards <= 0) return DefaultCardHeight;
            float h = (viewportHeight - gap * (visibleCards - 1)) / visibleCards;
            if (h < MinCardHeight) return MinCardHeight;
            if (h > MaxCardHeight) return MaxCardHeight;
            return (float)Math.Floor(h);
        }

        /// <summary>Lado do quadrado da arte do item: ocupa toda a altura útil do card (sem disco/medalhão).</summary>
        public static float ComputeIconSize(float cardHeight, float padding = CardPadding)
        {
            float s = cardHeight - padding * 2f;
            return s < 48f ? 48f : s;
        }

        /// <summary>Total do pedido (preço unitário × quantidade) sem estourar int.</summary>
        public static int ComputeTotalPrice(int unitPrice, int quantity)
        {
            if (unitPrice < 0) unitPrice = 0;
            if (quantity < 0) quantity = 0;
            long t = (long)unitPrice * quantity;
            return t > int.MaxValue ? int.MaxValue : (int)t;
        }

        public static int ClampQuantity(int quantity, int cap)
        {
            int max = cap < 1 ? 1 : cap;
            if (quantity < 1) return 1;
            return quantity > max ? max : quantity;
        }

        /// <summary>Compra/recompra exigem saldo ≥ total; venda nunca depende de saldo.</summary>
        public static bool CanAfford(ShopModeTab mode, int gold, int unitPrice, int quantity)
        {
            if (mode == ShopModeTab.Sell) return true;
            return gold >= ComputeTotalPrice(unitPrice, quantity);
        }

        public static ShopActionState ResolveActionState(
            ShopModeTab mode, int gold, int unitPrice, int quantity, int availableQuantity, int maxStock)
        {
            bool soldOut = mode == ShopModeTab.Buy && maxStock > 0 && availableQuantity <= 0;
            if (soldOut) return ShopActionState.SoldOut;
            if (availableQuantity <= 0) return ShopActionState.Empty;
            if (!CanAfford(mode, gold, unitPrice, quantity)) return ShopActionState.CannotAfford;
            return ShopActionState.Ready;
        }

        public static bool IsActionEnabled(ShopActionState state) => state == ShopActionState.Ready;

        /// <summary>Inteiro com separador de milhar: PT/BR "1.234", EN "1,234". Independe de cultura do SO.</summary>
        public static string FormatAmount(int value, bool portuguese)
        {
            char sep = portuguese ? '.' : ',';
            bool neg = value < 0;
            string digits = (neg ? -(long)value : (long)value).ToString();
            var sb = new StringBuilder(digits.Length + 4);
            if (neg) sb.Append('-');
            for (int i = 0; i < digits.Length; i++)
            {
                if (i > 0 && (digits.Length - i) % 3 == 0) sb.Append(sep);
                sb.Append(digits[i]);
            }
            return sb.ToString();
        }

        /// <summary>Quantidade com 2 dígitos ("01", "12").</summary>
        public static string FormatQuantity(int quantity) => quantity.ToString("00");

        /// <summary>Largura de preenchimento (0..1) de uma barra de uso, protegida contra divisão por zero.</summary>
        public static float Ratio01(int used, int total)
        {
            if (total <= 0) return 0f;
            float r = (float)used / total;
            return r < 0f ? 0f : (r > 1f ? 1f : r);
        }
    }
}
