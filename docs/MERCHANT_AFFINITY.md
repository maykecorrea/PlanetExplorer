# Afinidade do Mercador — números oficiais (t521u / t523u)

Código: `Core/Story/MerchantAffinityRules.cs` (números), `Core/Story/KoorDwarfMerchantSystem.cs` (`NpcMerchantShop`),
`Core/Items/UniversalShopLogic.cs` (VENDER SUCATA). Testes: `Tests/EditMode/MerchantShopAaaTests.cs`.

**Regra de ouro:** COMPRAR é a fonte principal. VENDER dá só uma pitada, por tier, com retorno decrescente e tetos.

## XP é fracionário
`NpcMerchantShop.AffinityXp` agora é `float` (antes `int`). Saves antigos (`"AffinityXp":600`) carregam normalmente (JsonUtility lê inteiro em float).
A UI mostra `12,4 / 100 XP` (PT-BR) ou `12.4 / 100 XP` (EN). O XP é arredondado a 3 casas ao gravar.
Campos novos persistidos: `SellXpDayKey` (dia UTC) e `SellXpToday` (XP de venda já ganho no dia).

## Compras (fonte principal)
`0,05 XP` por Soberano gasto. Ex.: poção de 53 Sob. = 2,65 XP. Comprar de volta (Buy Back) não dá XP.

## Níveis (XP total acumulado)
| Nível | XP total | Em compras (≈ Sob. gastos) | Desconto |
|---|---|---|---|
| 1 | 0 | — | 0% |
| 2 | 100 | 2.000 | 5% |
| 3 | 400 | 8.000 | 10% |
| 4 | 1.200 | 24.000 | 15% |
| 5 (máx.) | 3.000 | 60.000 | 20% |

Antes: 500 / 2.000 / 6.000 / 15.000 em Soberanos de volume (compra **e** venda, 1 XP por Soberano).

## Vendas (só uma pitada)
XP por **unidade** vendida, por tier de raridade do item (`EquipmentRarityTier`; Normal = Comum; não existe tier "Incomum" no jogo):

| Tier | XP por unidade |
|---|---|
| Normal (Comum) | 0,03 |
| Raro | 0,15 |
| Épico | 0,30 |
| Lendário | 0,60 |
| Ultra Lendário | 1,00 |
| Único | 0 (não é vendável) |

Anti-farm:
1. **Retorno decrescente por transação:** cada unidade extra na mesma venda vale 85% da anterior (maiores tiers contam primeiro). 99 comuns rendem ≈ 0,2 XP, não 2,97.
2. **Teto por transação:** no máximo **1,0 XP** por venda.
3. **VENDER SUCATA** soma todas as peças como UMA transação (mesmos limites), não uma por item.
4. **Teto diário:** no máximo **4,0 XP** de venda por dia (UTC) por mercador; passou disso, vender rende 0 até o dia seguinte.

Resultado: só vendendo, o Nv. 2 leva no mínimo 25 dias de teto diário máximo (100 ÷ 4) — na prática, compras decidem.

## Servidor / VPS
O servidor (`Server/`) não calcula nem lê afinidade: o save do mercador (`SaveRepository` → `KoorDwarfMerchant`) é só um JSON opaco do cliente.
Não há mudança de servidor e **nenhum deploy na VPS** é necessário; o fallback legado do cliente é o mesmo código.
