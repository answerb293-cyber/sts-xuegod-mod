using BaseLib.Abstracts;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;
using XueGod.Core;
using XueGod.Pools;

namespace XueGod.Cards;

/// <summary>
/// 红牛灌顶（M2.4）：0 费，透支——获得 1(2) 点能量并累积 1 层压力，消耗。
/// <para>
/// 定位：0 费一次性爆发加费。自带「消耗」，所以不可能被回收成无限；
/// 破防期间按 <see cref="PressureSystem"/> 的规则不给收益（也就不会白嫖）。
/// </para>
/// </summary>
[Pool(typeof(XueGodCardPool))]
public sealed class XueGodEnergyDrink : CustomCardModel
{
    public XueGodEnergyDrink() : base(0, CardType.Skill, CardRarity.Common, TargetType.Self)
    {
    }

    protected override IEnumerable<DynamicVar> CanonicalVars => [new EnergyVar(1)];

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override void OnUpgrade() => DynamicVars.Energy.UpgradeValueBy(1m);

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (PressureSystem.IsMeltdown(Owner)) return;

        await PlayerCmd.GainEnergy(DynamicVars.Energy.BaseValue, Owner);
        await PressureSystem.Gain(choiceContext, Owner, 1, this);
    }
}

/// <summary>
/// 翻错题本（M2.4）：1 费，抽 2(3) 张牌；若你有压力，额外抽 1 张牌。
/// <para>
/// 定位：普通卡池的核心过牌润滑剂。不加压也不清压，
/// 纯粹保证「每回合都有牌可打」，是三条流派都要的通用件。
/// </para>
/// </summary>
[Pool(typeof(XueGodCardPool))]
public sealed class XueGodErrorNotebook : CustomCardModel
{
    private const decimal PressureBonusDraw = 1m;

    public XueGodErrorNotebook() : base(1, CardType.Skill, CardRarity.Common, TargetType.Self)
    {
    }

    protected override IEnumerable<DynamicVar> CanonicalVars => [new CardsVar(2)];

    protected override void OnUpgrade() => DynamicVars.Cards.UpgradeValueBy(1m);

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CardPileCmd.Draw(choiceContext, DynamicVars.Cards.BaseValue, Owner);

        if (PressureSystem.Amount(Owner) > 0)
        {
            await CardPileCmd.Draw(choiceContext, PressureBonusDraw, Owner);
        }
    }
}

/// <summary>
/// 传纸条（M2.4）：1 费 · 仅限多人。透支——使一名队友获得 1(2) 点能量并抽 1 张牌；你获得 1 层压力。
/// <para>
/// 定位：联机助攻牌。风险与收益都在明面上：队友多一段爆发，你多背一层债。
/// 自己也付 1 费 + 1 压，所以双学神之间无法靠互传纸条刷出无限能量。
/// </para>
/// </summary>
[Pool(typeof(XueGodCardPool))]
public sealed class XueGodPassNote : CustomCardModel
{
    private const decimal AllyDraw = 1m;

    public XueGodPassNote() : base(1, CardType.Skill, CardRarity.Common, TargetType.AnyAlly)
    {
    }

    public override CardMultiplayerConstraint MultiplayerConstraint => CardMultiplayerConstraint.MultiplayerOnly;

    protected override IEnumerable<DynamicVar> CanonicalVars => [new EnergyVar(1)];

    protected override void OnUpgrade() => DynamicVars.Energy.UpgradeValueBy(1m);

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        // 破防期间不透支：既不给队友收益，也不再累积压力。
        if (PressureSystem.IsMeltdown(Owner)) return;

        if (cardPlay.Target?.Player is not { } ally) return;

        await PlayerCmd.GainEnergy(DynamicVars.Energy.BaseValue, ally);
        await CardPileCmd.Draw(choiceContext, AllyDraw, ally);
        await PressureSystem.Gain(choiceContext, Owner, 1, this);
    }
}

/// <summary>
/// 借作业抄（M2.4）：1 费 · 仅限多人。甩锅——使一名队友获得 8(11) 点格挡并抽 1(2) 张牌；
/// 若你有压力，移除 1 层。
/// <para>
/// 定位：联机防守支援。帮队友叠甲的同时触发自己的甩锅联动
/// （稳如老狗给甲、奖学金回费），把「帮人」变成自己的节奏。
/// </para>
/// </summary>
[Pool(typeof(XueGodCardPool))]
public sealed class XueGodLendHomework : CustomCardModel
{
    public XueGodLendHomework() : base(1, CardType.Skill, CardRarity.Common, TargetType.AnyAlly)
    {
    }

    public override CardMultiplayerConstraint MultiplayerConstraint => CardMultiplayerConstraint.MultiplayerOnly;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(8m, ValueProp.Move),
        new CardsVar(1),
    ];

    protected override void OnUpgrade()
    {
        DynamicVars.Block.UpgradeValueBy(3m);
        DynamicVars.Cards.UpgradeValueBy(1m);
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Target?.Player is not { } ally) return;

        await CreatureCmd.GainBlock(ally.Creature, DynamicVars.Block.BaseValue, ValueProp.Move, null);
        await CardPileCmd.Draw(choiceContext, DynamicVars.Cards.BaseValue, ally);

        if (PressureSystem.Amount(Owner) > 0)
        {
            await PressureSystem.Lose(choiceContext, Owner, 1, this);
        }
    }
}
