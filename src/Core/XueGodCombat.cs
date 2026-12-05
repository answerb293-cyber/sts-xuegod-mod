using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using XueGod.Powers;

namespace XueGod.Core;

/// <summary>
/// 卡牌公用动作。集中在这里的目的：
/// <list type="bullet">
/// <item>「爆肝蓄力」的伤害翻倍只在一个地方结算，避免 30 张卡各写一遍；</item>
/// <item>读取玩家当前能量只在这里做一次（能量字段如果有变动，只改一行）。</item>
/// </list>
/// </summary>
public static class XueGodCombat
{
    /// <summary>当前能量（压力结算时用来算 <c>min(能量, 压力)</c>，卡点交卷也用它判断是否已花光）。</summary>
    public static int GetCurrentEnergy(Player player) => player.PlayerCombatState?.Energy ?? 0;

    /// <summary>
    /// 打出一段（或多段）攻击。<paramref name="damage"/> 传卡面的基础伤害，
    /// 力量/虚弱/易伤等修正交给 AttackCommand 自己算。
    /// 「爆肝蓄力」生效时伤害翻倍并消耗 1 层。
    /// </summary>
    public static async Task Attack(
        CardModel card,
        PlayerChoiceContext ctx,
        CardPlay play,
        decimal damage,
        int hits = 1,
        Creature? target = null)
    {
        if (card.Owner != null) XueGodTurnState.NoteAttackPlayed(card.Owner);

        var boost = card.Owner?.Creature.GetPower<XueGodAllNighterPower>();
        if (boost is { Amount: > 0 })
        {
            damage *= 2m;
            boost.SetAmount(boost.Amount - 1, silent: false);
            if (boost.Amount <= 0)
            {
                await PowerCmd.Remove(boost);
            }
        }

        var cmd = DamageCmd.Attack(damage)
            .WithHitCount(hits)
            .FromCard(card, play);

        switch (card.TargetType)
        {
            case TargetType.AllEnemies:
                if (card.CombatState == null) return;
                cmd.TargetingAllOpponents(card.CombatState);
                break;

            case TargetType.RandomEnemy:
                if (card.CombatState == null) return;
                cmd.TargetingRandomOpponents(card.CombatState);
                break;

            default:
                target ??= play.Target;
                if (target == null) return;
                cmd.Targeting(target);
                break;
        }

        await cmd.Execute(ctx);
    }

    /// <summary>按卡面 Damage 变量攻击（最常用）。</summary>
    public static Task Attack(CardModel card, PlayerChoiceContext ctx, CardPlay play, int hits = 1)
        => Attack(card, ctx, play, card.DynamicVars.Damage.BaseValue, hits);
}
