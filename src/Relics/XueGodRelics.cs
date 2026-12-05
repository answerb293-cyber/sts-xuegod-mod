using BaseLib.Abstracts;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using XueGod.Core;
using XueGod.Pools;
using XueGod.Powers;

namespace XueGod.Relics;

// 学神专属遗物第二至第八件（初始遗物「学霸笔记」见 TopStudentNotes.cs）。
//
// 约定（与 TopStudentNotes 一致）：
//   1. 所有触发器都由 Core/XueGodPressure.cs 派发，遗物自己不订阅战斗钩子（回合类效果除外），
//      保证「获得/移除压力」只有一条结算链路；
//   2. 每个触发器首行都校验 player == Owner，联机时绝不会结算到队友身上；
//   3. 「每场战斗首次」用 PlayerCombatState 的引用记账（换一场战斗自然是新对象），
//      「每回合首次」额外比对 TurnNumber，避免跨战斗残留。
//
// 本地化键名见 docs/m2-card-expansion.md §5：XUEGOD-<类型名 SCREAMING_SNAKE>。

/// <summary>
/// 老师红笔（Common）：每场战斗**首次**获得压力时，给予所有敌人 1 层易伤。
/// <para>触发点在 <see cref="PressureSystem"/> 的「获得压力」分支。</para>
/// </summary>
[Pool(typeof(XueGodRelicPool))]
public sealed class XueGodRedPen : CustomRelicModel
{
    /// <summary>首次获得压力时给全体敌人的易伤层数。</summary>
    public const int VulnerableStacks = 1;

    private PlayerCombatState? _usedFor;

    public override RelicRarity Rarity => RelicRarity.Common;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<VulnerablePower>()
    ];

    /// <summary>由 <see cref="PressureSystem"/> 在「获得压力」后调用；每场战斗只成功一次。</summary>
    internal async Task TryTriggerFirstPressure(PlayerChoiceContext? ctx, Player player)
    {
        if (player != Owner) return;
        if (ctx == null) return;
        if (player.PlayerCombatState is not { } combatStateRef) return;
        if (ReferenceEquals(_usedFor, combatStateRef)) return;
        if (player.Creature.CombatState is not { } combatState) return;

        _usedFor = combatStateRef;

        await PowerCmd.Apply<VulnerablePower>(
            ctx,
            combatState.HittableEnemies,
            VulnerableStacks,
            player.Creature,
            null,
            silent: false);

        Flash();
    }
}

/// <summary>
/// 枸杞保温杯（Common）：每场战斗**首次主动**移除压力时，
/// 获得 8 点格挡（<see cref="ValueProp.Unpowered"/>）并回复 3 点生命。
/// <para>
/// 「主动」的判定与甩锅大师一致：<c>fromDebtSettlement == false</c>，
/// 下回合扣能还债不会触发（否则还债反而回血，等于白送）。
/// </para>
/// </summary>
[Pool(typeof(XueGodRelicPool))]
public sealed class XueGodThermos : CustomRelicModel
{
    /// <summary>首次主动清压获得的格挡。</summary>
    public const int BlockAmount = 8;

    /// <summary>首次主动清压回复的生命。</summary>
    public const int HealAmount = 3;

    private PlayerCombatState? _usedFor;

    public override RelicRarity Rarity => RelicRarity.Common;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<XueGodPressurePower>()
    ];

    /// <summary>由 <see cref="PressureSystem"/> 在主动清压后调用；每场战斗只成功一次。</summary>
    internal async Task TryTriggerFirstRemoval(Player player)
    {
        if (player != Owner) return;
        if (player.PlayerCombatState is not { } combatStateRef) return;
        if (ReferenceEquals(_usedFor, combatStateRef)) return;

        _usedFor = combatStateRef;

        // 遗物给的是固定数值，不吃敏捷，所以用 Unpowered。
        await CreatureCmd.GainBlock(player.Creature, BlockAmount, ValueProp.Unpowered, null);
        await CreatureCmd.Heal(player.Creature, HealAmount);

        Flash();
    }
}

/// <summary>
/// 修正带（Uncommon）：压力上限 +1（接入 <see cref="PressureSystem.Cap"/> 的累加），
/// 每回合**首次主动**移除压力时，对所有敌人造成 4 点伤害。
/// <para>
/// 上限没有做成 Power：遗物是常驻的，直接读持有者身上的遗物即可，
/// 省掉一个「进场/离场要记得加减层数」的状态同步点。
/// </para>
/// </summary>
[Pool(typeof(XueGodRelicPool))]
public sealed class XueGodCorrectionTape : CustomRelicModel
{
    /// <summary>压力上限的加成层数。</summary>
    public const int CapIncrease = 1;

    /// <summary>每回合首次主动清压时对全体的伤害。</summary>
    public const int DamageToAll = 4;

    private PlayerCombatState? _combatFor;
    private int _lastTurnTriggered = -1;

    public override RelicRarity Rarity => RelicRarity.Uncommon;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<XueGodPressurePower>()
    ];

    /// <summary>由 <see cref="PressureSystem"/> 在主动清压后调用；每回合只成功一次。</summary>
    internal async Task TryTriggerFirstRemovalThisTurn(PlayerChoiceContext? ctx, Player player)
    {
        if (player != Owner) return;
        if (ctx == null) return;
        if (player.PlayerCombatState is not { } combatStateRef) return;
        if (player.Creature.CombatState is not { } combatState) return;

        // 换一场战斗时 TurnNumber 会从 1 重新数，必须跟着战斗状态重置记录。
        if (!ReferenceEquals(_combatFor, combatStateRef))
        {
            _combatFor = combatStateRef;
            _lastTurnTriggered = -1;
        }

        if (combatStateRef.TurnNumber == _lastTurnTriggered) return;
        _lastTurnTriggered = combatStateRef.TurnNumber;

        await DamageCmd
            .Attack(DamageToAll)
            .TargetingAllOpponents(combatState)
            .Execute(ctx);

        Flash();
    }
}

/// <summary>
/// 高考倒计时牌（Uncommon）：每场战斗的第 1 回合开始时，获得 1 点能量与 1 层压力。
/// <para>
/// 用 <c>BeforeHandDraw</c> + <c>TurnNumber == 1</c> 判定「第 1 回合开始」：
/// 这个钩子排在能量重置之后，加的能量不会被清掉，压力也不会在当回合立刻被扣能。
/// </para>
/// </summary>
[Pool(typeof(XueGodRelicPool))]
public sealed class XueGodCountdownCalendar : CustomRelicModel
{
    /// <summary>第 1 回合获得的能量。</summary>
    public const int EnergyOnFirstTurn = 1;

    /// <summary>第 1 回合获得的压力。</summary>
    public const int PressureOnFirstTurn = 1;

    public override RelicRarity Rarity => RelicRarity.Uncommon;

    public override async Task BeforeHandDraw(
        Player player,
        PlayerChoiceContext choiceContext,
        ICombatState combatState)
    {
        // 联机安全：只结算持有者本人。
        if (player != Owner) return;
        if (player.PlayerCombatState is not { TurnNumber: 1 }) return;

        await PlayerCmd.GainEnergy(EnergyOnFirstTurn, player);
        await PressureSystem.Gain(choiceContext, player, PressureOnFirstTurn, null, silent: false);

        Flash();
    }
}

/// <summary>
/// 三好学生奖状（Rare）：每场战斗**首次**触发破防时，获得 2 点力量与 10 点格挡。
/// <para>触发点在 <see cref="PressureSystem.TriggerMeltdown"/>，破防本身仍然照常结算。</para>
/// </summary>
[Pool(typeof(XueGodRelicPool))]
public sealed class XueGodClassBadge : CustomRelicModel
{
    /// <summary>首次破防获得的力量。</summary>
    public const int StrengthAmount = 2;

    /// <summary>首次破防获得的格挡。</summary>
    public const int BlockAmount = 10;

    private PlayerCombatState? _usedFor;

    public override RelicRarity Rarity => RelicRarity.Rare;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<StrengthPower>()
    ];

    /// <summary>由 <see cref="PressureSystem"/> 在破防结算后调用；每场战斗只成功一次。</summary>
    internal async Task TryTriggerFirstMeltdown(PlayerChoiceContext? ctx, Player player)
    {
        if (player != Owner) return;
        if (player.PlayerCombatState is not { } combatStateRef) return;
        if (ReferenceEquals(_usedFor, combatStateRef)) return;

        _usedFor = combatStateRef;

        await CreatureCmd.GainBlock(player.Creature, BlockAmount, ValueProp.Unpowered, null);

        // 力量必须走 PowerCmd（要吃「力量加成」的显示与结算）；没有 choiceContext 的极端情况下只给甲。
        if (ctx != null)
        {
            await PowerCmd.Apply<StrengthPower>(ctx, player.Creature, StrengthAmount, player.Creature, null, silent: false);
        }

        Flash();
    }
}

/// <summary>
/// 校园一卡通（Shop）：每回合开始时获得 1 层免压。
/// <para>免压只抵消「压力结算扣能」，不会清层数，也不会触发任何「移除压力」的联动。</para>
/// </summary>
[Pool(typeof(XueGodRelicPool))]
public sealed class XueGodCanteenCard : CustomRelicModel
{
    /// <summary>每回合获得的免压层数。</summary>
    public const int ExemptPerTurn = 1;

    public override RelicRarity Rarity => RelicRarity.Shop;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<XueGodPressureExemptPower>()
    ];

    public override async Task BeforeHandDraw(
        Player player,
        PlayerChoiceContext choiceContext,
        ICombatState combatState)
    {
        if (player != Owner) return;

        await PowerCmd.Apply<XueGodPressureExemptPower>(
            choiceContext,
            player.Creature,
            ExemptPerTurn,
            player.Creature,
            null,
            silent: true);

        Flash();
    }
}

/// <summary>
/// 清北保送书（Boss）：每回合开始时获得 1 点能量；每场战斗开始时获得 2 层压力。
/// <para>
/// 开战压力放在玩家第 1 回合的 <c>BeforeHandDraw</c> 发放（而不是 <c>BeforeCombatStart</c>）：
/// 压力是在「能量重置后」结算扣能的，如果真在开战瞬间加压，
/// 第 1 回合的能量重置就会立刻扣掉 2 点，等于开局倒欠——这不是设计意图。
/// 现在的写法保证压力从第 1 回合开始挂着，从第 2 回合起才开始还。
/// </para>
/// </summary>
[Pool(typeof(XueGodRelicPool))]
public sealed class XueGodGoldenScroll : CustomRelicModel
{
    /// <summary>每回合获得的能量。</summary>
    public const int EnergyPerTurn = 1;

    /// <summary>开战（第 1 回合）获得的压力。</summary>
    public const int PressureAtCombatStart = 2;

    public override RelicRarity Rarity => RelicRarity.Ancient;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<XueGodPressurePower>()
    ];

    public override async Task BeforeHandDraw(
        Player player,
        PlayerChoiceContext choiceContext,
        ICombatState combatState)
    {
        if (player != Owner) return;

        await PlayerCmd.GainEnergy(EnergyPerTurn, player);

        if (player.PlayerCombatState is { TurnNumber: 1 })
        {
            await PressureSystem.Gain(choiceContext, player, PressureAtCombatStart, null, silent: false);
        }

        Flash();
    }
}
