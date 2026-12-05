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
/// 台灯微光：回合结束时，若你有压力，对所有敌人造成伤害；
/// 压力 ≥ 3 层时伤害翻倍。伤害 = <see cref="PowerModel.Amount"/>（叠层即叠伤害）。
/// </summary>
public class XueGodLateNightLampPower : CustomPowerModel
{
    /// <summary>压力达到这个层数以后，台灯伤害翻倍。</summary>
    public const int DoubleDamageThreshold = 3;

    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task BeforeSideTurnEndEarly(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IEnumerable<Creature> participants)
    {
        // 联机安全：只结算挂在当前玩家身上的那一份。
        if (Owner.Player == null) return;
        if (Owner.Player.Creature.Side != side) return;

        int pressure = PressureSystem.Amount(Owner.Player);
        if (pressure <= 0) return;

        var combatState = CombatState;
        if (combatState == null) return;

        decimal damage = Amount * (pressure >= DoubleDamageThreshold ? 2 : 1);

        await DamageCmd
            .Attack(damage)
            .TargetingAllOpponents(combatState)
            .Execute(choiceContext);

        Flash();
    }
}

/// <summary>
/// 复习计划：每回合开始时获得 <see cref="PowerModel.Amount"/> 层「免压」。
/// 护住的正是下回合结算压力时被扣掉的那部分能量。
/// </summary>
public class XueGodReviewPlanPower : CustomPowerModel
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

        await PowerCmd.Apply<XueGodPressureExemptPower>(
            choiceContext,
            player.Creature,
            Amount,
            player.Creature,
            null,
            silent: true);

        Flash();
    }
}

/// <summary>
/// 甩锅大师：每当你**主动**移除压力，每移除 1 层对所有敌人造成
/// <see cref="PowerModel.Amount"/> 点伤害。
/// <para>
/// 触发点由 <see cref="PressureSystem.Lose"/> 统一派发，并且会区分
/// 「主动清压」与「下回合自动扣能还债」（<c>fromDebtSettlement</c>），
/// 后者不会触发，避免把还债也变成输出。
/// </para>
/// </summary>
public class XueGodBlameArtPower : CustomPowerModel
{
    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Counter;

    /// <summary>被 <see cref="PressureSystem"/> 在主动清压后调用。</summary>
    public async Task OnPressureLost(PlayerChoiceContext choiceContext, Player player, int stacks)
    {
        if (player != Owner.Player) return;
        if (stacks <= 0 || Amount <= 0) return;

        var combatState = CombatState;
        if (combatState == null) return;

        await DamageCmd
            .Attack(Amount * stacks)
            .TargetingAllOpponents(combatState)
            .Execute(choiceContext);

        Flash();
    }
}
