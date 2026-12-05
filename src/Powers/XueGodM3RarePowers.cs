using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models.Powers;
using XueGod.Core;

namespace XueGod.Powers;

/// <summary>
/// 年级第一：每回合开始时，若你有压力，获得 <see cref="PowerModel.Amount"/> 点力量。
/// 抗压内卷流的「高压 → 高攻」出口。
/// </summary>
public class XueGodRankOnePower : CustomPowerModel
{
    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task BeforeHandDrawLate(
        Player player,
        PlayerChoiceContext choiceContext,
        ICombatState combatState)
    {
        // 联机安全：只结算挂在当前玩家身上的那一份。
        if (player != Owner.Player) return;
        if (PressureSystem.Amount(player) <= 0) return;
        if (Amount <= 0) return;

        await PowerCmd.Apply<StrengthPower>(choiceContext, player.Creature, Amount, player.Creature, null, silent: true);
        Flash();
    }
}

/// <summary>
/// 时间管理大师：压力上限 +<see cref="PowerModel.Amount"/>；
/// 每回合**首次**主动移除压力时，抽 2 张牌并获得 1 点能量（每回合至多 1 次）。
/// <para>
/// 「主动」的判定与「甩锅大师」一致：<c>fromDebtSettlement == false</c>，
/// 下回合自动扣能还债不会触发。次数上限在回合开始重置，彻底封死无限。
/// </para>
/// </summary>
public class XueGodTimeManagementPower : CustomPowerModel
{
    private bool _usedThisTurn;

    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Counter;

    public override Task AfterEnergyReset(Player player)
    {
        if (player == Owner.Player)
        {
            _usedThisTurn = false; // 每回合重置一次触发额度
        }

        return Task.CompletedTask;
    }

    /// <summary>被 <see cref="PressureSystem"/> 在主动清压后调用；每回合只会真正生效一次。</summary>
    public async Task OnFirstPressureRemoved(PlayerChoiceContext choiceContext, Player player)
    {
        if (player != Owner.Player) return;
        if (_usedThisTurn) return;

        _usedThisTurn = true;

        await CardPileCmd.Draw(choiceContext, 2m, player);
        await PlayerCmd.GainEnergy(1m, player);

        Flash();
    }
}
