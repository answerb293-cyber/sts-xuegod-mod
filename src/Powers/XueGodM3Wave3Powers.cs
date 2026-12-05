using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.ValueProps;
using XueGod.Core;

namespace XueGod.Powers;

/// <summary>
/// 抗压体质：每回合开始时获得 <see cref="PowerModel.Amount"/> 点格挡；
/// 若你有压力，改为双倍（与「抗压之王」同样用 <see cref="ValueProp.Unpowered"/> 结算，不吃敏捷）。
/// </summary>
public class XueGodIronWillPower : CustomPowerModel
{
    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task AfterEnergyReset(Player player)
    {
        // 联机安全：只结算挂在当前玩家身上的那一份。
        if (player != Owner.Player) return;
        if (Amount <= 0) return;

        int multiplier = PressureSystem.Amount(player) > 0 ? 2 : 1;
        await CreatureCmd.GainBlock(Owner, Amount * multiplier, ValueProp.Unpowered, null);
        Flash();
    }
}

/// <summary>
/// 松弛感：回合结束时若你**没有压力**，记一次账；
/// 下回合开始（能量重置后、抽牌前）获得 1 点能量并抽 1 张牌，按层数叠加。
/// <para>奖励「每回合把压力清干净」的甩锅流闭环。</para>
/// </summary>
public class XueGodRelaxedRhythmPower : CustomPowerModel
{
    private int _pending;

    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Counter;

    public override Task BeforeSideTurnEndEarly(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IEnumerable<Creature> participants)
    {
        if (Owner.Player == null) return Task.CompletedTask;
        if (Owner.Player.Creature.Side != side) return Task.CompletedTask;
        if (Amount <= 0) return Task.CompletedTask;

        if (PressureSystem.Amount(Owner.Player) == 0)
        {
            _pending += Amount;
        }

        return Task.CompletedTask;
    }

    public override async Task BeforeHandDrawLate(
        Player player,
        PlayerChoiceContext choiceContext,
        ICombatState combatState)
    {
        if (player != Owner.Player) return;
        if (_pending <= 0) return;

        int reward = _pending;
        _pending = 0;

        await PlayerCmd.GainEnergy(reward, player);
        await CardPileCmd.Draw(choiceContext, reward, player);
        Flash();
    }
}
