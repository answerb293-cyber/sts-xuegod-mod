using BaseLib.Abstracts;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Potions;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.ValueProps;
using XueGod.Core;
using XueGod.Pools;
using XueGod.Powers;

namespace XueGod.Potions;

// 学神专属药水（Common / Uncommon / Rare 各 1 瓶）。
//
// API 说明（v0.114.0 + BaseLib 3.4.9，已对照 sts2.xml 与 BaseLib/WatcherMod 源码核对）：
//   - 基类是 BaseLib.Abstracts.CustomPotionModel（继承 MegaCrit.Sts2.Core.Models.PotionModel）；
//   - 稀有度 / 使用时机 / 目标类型分别是 PotionRarity / PotionUsage / TargetType 三个 override；
//   - 效果写在 protected override Task OnUse(PlayerChoiceContext, Creature?) 里；
//   - 三瓶都是 CombatOnly + Self，所以 OnUse 的 target 就是自己（TargetType.Self 会传目标进来）。
//
// 本地化键名：XUEGOD-<类型名 SCREAMING_SNAKE>.title / .description。

/// <summary>
/// 冰镇冰红茶（Common）：甩锅——解除破防并移除所有压力，获得 8 点格挡（<see cref="ValueProp.Unpowered"/>）。
/// <para>
/// 清压走 <see cref="PressureSystem.Clear"/>，因此和卡牌上的「甩锅」完全同一条链路：
/// 会触发甩锅大师 / 时间管理大师 / 奖学金这些「主动清压」的联动，但不会触发还债类判定。
/// </para>
/// </summary>
[Pool(typeof(XueGodPotionPool))]
public sealed class XueGodIceBlackTeaPotion : CustomPotionModel
{
    /// <summary>饮用后获得的格挡。</summary>
    public const int BlockAmount = 8;

    public override PotionRarity Rarity => PotionRarity.Common;

    public override PotionUsage Usage => PotionUsage.CombatOnly;

    public override TargetType TargetType => TargetType.Self;

    public override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<XueGodMeltdownPower>(),
        HoverTipFactory.FromPower<XueGodPressurePower>()
    ];

    protected override async Task OnUse(PlayerChoiceContext choiceContext, Creature? target)
    {
        // Self 药水也会把「自己」当目标传进来，拿不到就退回 Owner（药水持有者）。
        var player = target?.Player ?? Owner;
        if (player == null) return;

        // 先解破防，再清债：「清零重来」的语义，和「新学期新气象」保持一致。
        if (player.Creature.GetPower<XueGodMeltdownPower>() is { } meltdown)
        {
            await PowerCmd.Remove(meltdown);
        }

        await PressureSystem.Clear(choiceContext, player, null);

        // 药水给的是固定数值，不吃敏捷，所以用 Unpowered。
        await CreatureCmd.GainBlock(player.Creature, BlockAmount, ValueProp.Unpowered, null);
    }
}

/// <summary>
/// 浓缩黑咖啡（Uncommon）：透支——获得 3 点能量并抽 2 张牌，获得 2 层压力。
/// <para>
/// <b>破防时的语义</b>：能量与抽牌照常结算，压力部分按「透支」规则处理——
/// <see cref="PressureSystem.Gain"/> 在破防期间直接返回 0，所以这 2 层压力会被吞掉，
/// 不会额外触发第二次破防，也不会把层数补到上限以上。
/// 换句话说：破防时喝这瓶 = 3 费 + 抽 2，没有负债；这是刻意保留的「急救」用法。
/// </para>
/// </summary>
[Pool(typeof(XueGodPotionPool))]
public sealed class XueGodEspressoPotion : CustomPotionModel
{
    /// <summary>饮用后获得的能量。</summary>
    public const int EnergyGain = 3;

    /// <summary>饮用后抽的牌数。</summary>
    public const int CardsDrawn = 2;

    /// <summary>饮用后获得的压力层数（破防时会被透支规则吞掉）。</summary>
    public const int PressureGain = 2;

    public override PotionRarity Rarity => PotionRarity.Uncommon;

    public override PotionUsage Usage => PotionUsage.CombatOnly;

    public override TargetType TargetType => TargetType.Self;

    public override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<XueGodPressurePower>()
    ];

    protected override async Task OnUse(PlayerChoiceContext choiceContext, Creature? target)
    {
        var player = target?.Player ?? Owner;
        if (player == null) return;

        // 能量与过牌先给：即使随后的加压被破防吞掉，药水本身也仍然有效。
        await PlayerCmd.GainEnergy(EnergyGain, player);
        await CardPileCmd.Draw(choiceContext, CardsDrawn, player);

        // 加压走统一入口：破防期间返回 0（见上面的语义说明），到顶则照常触发破防。
        await PressureSystem.Gain(choiceContext, player, PressureGain, null);
    }
}

/// <summary>
/// 考神附体液（Rare）：获得 1 层学神形态，并获得 2 层压力。
/// <para>
/// 形态先挂上再加压：形态本身不阻止加压，但能让后续回合的压力不再扣能量；
/// 如果此刻正在破防，2 层压力同样会被透支规则吞掉，形态照常生效。
/// </para>
/// </summary>
[Pool(typeof(XueGodPotionPool))]
public sealed class XueGodExamAuraPotion : CustomPotionModel
{
    /// <summary>获得的学神形态层数。</summary>
    public const int FormStacks = 1;

    /// <summary>获得学神形态时附带承受的压力层数。</summary>
    public const int PressureGain = 2;

    public override PotionRarity Rarity => PotionRarity.Rare;

    public override PotionUsage Usage => PotionUsage.CombatOnly;

    public override TargetType TargetType => TargetType.Self;

    public override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<XueGodFormPower>(),
        HoverTipFactory.FromPower<XueGodPressurePower>()
    ];

    protected override async Task OnUse(PlayerChoiceContext choiceContext, Creature? target)
    {
        var player = target?.Player ?? Owner;
        if (player == null) return;

        await PowerCmd.Apply<XueGodFormPower>(
            choiceContext,
            player.Creature,
            FormStacks,
            player.Creature,
            null,
            silent: false);

        await PressureSystem.Gain(choiceContext, player, PressureGain, null);
    }
}
