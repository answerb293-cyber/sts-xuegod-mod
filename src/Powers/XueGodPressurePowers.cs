using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using XueGod.Core;

namespace XueGod.Powers;

/// <summary>
/// 压力（Pressure）：透支留下的欠条。
/// 每回合能量重置后扣 <c>min(当前能量, 层数)</c> 点能量并消掉对应层数，付不起的部分结转到下回合。
/// 学神形态在场时不扣能量也不再消层。
/// </summary>
public class XueGodPressurePower : CustomPowerModel
{
    public override PowerType Type => PowerType.Debuff;

    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task AfterEnergyReset(Player player)
    {
        // 联机安全：只结算挂在当前玩家身上的那一份。
        if (player != Owner.Player) return;
        if (PressureSystem.HasForm(player)) return;

        int energy = XueGodCombat.GetCurrentEnergy(player);
        int payStacks = Math.Min(energy, Amount);

        // 免压：抵消至多 Amount 点能量扣除，触发后清除。
        if (player.Creature.GetPower<XueGodPressureExemptPower>() is { } exempt && payStacks > 0)
        {
            payStacks -= Math.Min(exempt.Amount, payStacks);
            await PowerCmd.Remove(exempt);
        }

        if (payStacks <= 0) return; // 能量不够就先挂着，余债结转

        await PlayerCmd.LoseEnergy(payStacks, player);
        await PressureSystem.Lose(null, player, payStacks, null, fromDebtSettlement: true);
        Flash();
    }
}

/// <summary>
/// 破防（Meltdown）：压力到顶时的当回合惩罚。
/// 期间不能再获得压力（也就不能再吃透支收益），持续到本回合结束。
/// </summary>
public class XueGodMeltdownPower : CustomPowerModel
{
    public override PowerType Type => PowerType.Debuff;

    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task BeforeSideTurnEndEarly(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IEnumerable<Creature> participants)
    {
        if (Owner.Player?.Creature.Side != side) return;

        await PowerCmd.Remove(this);
    }
}

/// <summary>
/// 免压（Pressure Exempt）：下回合结算压力时抵消至多 <see cref="PowerModel.Amount"/> 点能量扣除。
/// 由「小鸟，宝贝」施加，结算一次后清除。
/// </summary>
public class XueGodPressureExemptPower : CustomPowerModel
{
    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Counter;
}
