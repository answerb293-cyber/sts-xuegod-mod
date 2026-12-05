using System.Runtime.CompilerServices;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;

namespace XueGod.Core;

/// <summary>
/// 回合内的「已经打过什么」查询。
/// <para>
/// 目前只有「粉笔头精准打击」需要判断“本回合首张攻击牌”，
/// 所以单独收一个小类，方便以后换成别的判定源时只改这一处。
/// </para>
/// <para>
/// sts2 v0.114.0 的 <c>ICombatState</c> 不暴露战斗历史（<c>CombatState</c> 上也没有 <c>History</c>），
/// 所以这里自己记：以 <see cref="PlayerCombatState"/> 为键挂在
/// <see cref="ConditionalWeakTable{TKey,TValue}"/> 上，
/// 换战斗就是新实例，天然清零；联机时每个玩家各一份，互不影响。
/// </para>
/// <para>
/// 记账入口在 <see cref="XueGodCombat.Attack"/>——本角色所有攻击牌都从这里出，
/// 所以「打过攻击牌」这件事不会漏记。原生（非本 mod）攻击牌不经过这里，
/// 这是已知限制，已写进 docs/build-and-pack.md §6。
/// </para>
/// </summary>
public static class XueGodTurnState
{
    private static readonly ConditionalWeakTable<PlayerCombatState, TurnRecord> Records = new();

    private sealed class TurnRecord
    {
        public int TurnNumber = -1;
        public bool AttackPlayed;
    }

    private static TurnRecord? RecordFor(Player player)
    {
        var pcs = player.PlayerCombatState;
        if (pcs == null) return null;

        var record = Records.GetOrCreateValue(pcs);
        if (record.TurnNumber != pcs.TurnNumber)
        {
            record.TurnNumber = pcs.TurnNumber;
            record.AttackPlayed = false;
        }

        return record;
    }

    /// <summary>
    /// 本回合到目前为止，除了 <paramref name="card"/> 自己之外，有没有打出过攻击牌。
    /// 判定失败（拿不到战斗状态）时返回 <c>false</c>——宁可少给额外伤害，也不白送。
    /// </summary>
    public static bool IsFirstAttackThisTurn(Player player, CardModel card)
    {
        var record = RecordFor(player);
        if (record == null) return false;
        return !record.AttackPlayed;
    }

    /// <summary>
    /// 记一笔「本回合打过攻击牌」。由 <see cref="XueGodCombat.Attack"/> 在出伤前调用。
    /// </summary>
    public static void NoteAttackPlayed(Player player)
    {
        var record = RecordFor(player);
        if (record != null) record.AttackPlayed = true;
    }
}
