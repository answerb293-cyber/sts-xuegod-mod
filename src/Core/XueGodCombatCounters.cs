using System.Runtime.CompilerServices;
using MegaCrit.Sts2.Core.Entities.Players;

namespace XueGod.Core;

/// <summary>
/// 战斗级的「本场计数」。全部按 <see cref="PlayerCombatState"/> 索引：
/// 每场战斗都会新建一个 PlayerCombatState，所以旧战斗的计数自然失效（跨战自动清零），
/// 联机时不同玩家各持一份，不会互相串数。
/// </summary>
public static class XueGodCombatCounters
{
    private static readonly ConditionalWeakTable<PlayerCombatState, StrongBox<int>> QuestionChain = new();

    /// <summary>「连环压轴」本场累计伤害加成（所有实例共享）。</summary>
    public static int GetQuestionChainBonus(Player player)
    {
        var pcs = player.PlayerCombatState;
        return pcs == null ? 0 : GetOrCreate(QuestionChain, pcs).Value;
    }

    /// <summary>「连环压轴」打出后累加本场加成。</summary>
    public static void AddQuestionChainBonus(Player player, int amount)
    {
        if (amount == 0) return;
        var pcs = player.PlayerCombatState;
        if (pcs == null) return;
        GetOrCreate(QuestionChain, pcs).Value += amount;
    }

    private static StrongBox<int> GetOrCreate(ConditionalWeakTable<PlayerCombatState, StrongBox<int>> table, PlayerCombatState pcs)
        => table.GetOrCreateValue(pcs);
}
