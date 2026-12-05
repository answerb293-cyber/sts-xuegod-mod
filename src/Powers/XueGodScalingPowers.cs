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
/// 稳如老狗：每当你获得或失去压力，获得 <see cref="PowerModel.Amount"/> 点格挡。
/// 对标观者的「心灵堡垒」，是抗压/甩锅两条线的核心防线。
/// </summary>
public class XueGodSteadyNervesPower : CustomPowerModel
{
    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Counter;
}

/// <summary>
/// 卷狗：每回合开始时循环 <see cref="PowerModel.Amount"/> 次，
/// 每次用战斗内确定性 RNG 抽 1 张牌或获得 1 点能量。
/// </summary>
public class XueGodGrindPower : CustomPowerModel
{
    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task BeforeHandDrawLate(
        Player player,
        PlayerChoiceContext choiceContext,
        ICombatState combatState)
    {
        if (player != Owner.Player) return;

        // 确定性 RNG：用 run state 上的战斗牌堆随机流，联机各端结果一致。
        var rng = player.RunState.Rng.CombatCardGeneration;

        for (int i = 0; i < Amount; i++)
        {
            if (rng.NextInt(2) == 0)
            {
                await CardPileCmd.Draw(choiceContext, 1m, player);
            }
            else
            {
                await PlayerCmd.GainEnergy(1m, player);
            }
        }

        Flash();
    }
}

/// <summary>
/// 学神形态：每回合开始获得 <c>2 × 层数</c> 层压力，且压力不再扣除能量。
/// 三个流派的共同终点，但满 6 层照样破防，所以仍需控压。
/// </summary>
public class XueGodFormPower : CustomPowerModel
{
    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task BeforeHandDrawLate(
        Player player,
        PlayerChoiceContext choiceContext,
        ICombatState combatState)
    {
        if (player != Owner.Player) return;
        if (Amount <= 0) return;

        await PressureSystem.Gain(choiceContext, player, 2 * Amount, null, silent: true);
        Flash();
    }
}

/// <summary>
/// 抗压之王：把压力上限抬高 <see cref="PowerModel.Amount"/> 层，
/// 并在回合结束时按当前压力层数自动叠甲（每层 <see cref="PowerModel.Amount"/> 点）。
/// </summary>
public class XueGodPressureMasterPower : CustomPowerModel
{
    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task BeforeSideTurnEndEarly(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IEnumerable<Creature> participants)
    {
        if (Owner.Player == null) return;
        if (Owner.Player.Creature.Side != side) return;

        int stacks = PressureSystem.Amount(Owner.Player);
        if (stacks <= 0) return;

        await CreatureCmd.GainBlock(Owner, stacks * Amount, ValueProp.Unpowered, null);
        Flash();
    }
}

/// <summary>
/// 爆肝蓄力：本回合接下来 <see cref="PowerModel.Amount"/> 张攻击牌伤害翻倍。
/// 结算点在 <see cref="XueGodCombat.Attack"/>，所以学神的所有攻击牌都会吃到。
/// </summary>
public class XueGodAllNighterPower : CustomPowerModel
{
    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Counter;
}

/// <summary>
/// 通宵自习：每当你获得压力，抽 1 张牌。每回合至多触发 <c>2 × 层数</c> 次，防止无限过牌。
/// </summary>
public class XueGodCramSessionPower : CustomPowerModel
{
    private int _charges;

    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Counter;

    public override Task AfterEnergyReset(Player player)
    {
        if (player == Owner.Player)
        {
            _charges = 2 * Amount; // 每回合刷新额度
        }

        return Task.CompletedTask;
    }

    public bool TryConsumeCharge()
    {
        if (_charges <= 0) return false;
        _charges--;
        return true;
    }
}

/// <summary>
/// 奖学金：每当你移除压力，获得 1 点能量。每回合至多 <c>2 × 层数</c> 次。
/// </summary>
public class XueGodScholarshipPower : CustomPowerModel
{
    private int _charges;

    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Counter;

    public override Task AfterEnergyReset(Player player)
    {
        if (player == Owner.Player)
        {
            _charges = 2 * Amount;
        }

        return Task.CompletedTask;
    }

    public bool TryConsumeCharge()
    {
        if (_charges <= 0) return false;
        _charges--;
        return true;
    }
}
