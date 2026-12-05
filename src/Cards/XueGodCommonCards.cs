using BaseLib.Abstracts;
using BaseLib.Extensions;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using XueGod.Core;
using XueGod.Pools;

namespace XueGod.Cards;

/// <summary>
/// 内卷：0 费，造成 6(9) 点伤害。回合结束时若它还在手里，获得 1 层压力。
/// <para>M2 优化：删掉旧版的「打一张复制一张」，那个 0 费自复制和甩锅大会组合可以无限刷。</para>
/// </summary>
[Pool(typeof(XueGodCardPool))]
public sealed class XueGodInnerRoll : CustomCardModel
{
    public XueGodInnerRoll() : base(0, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy)
    {
    }

    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(6m, ValueProp.Move)];

    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(3m);

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await XueGodCombat.Attack(this, choiceContext, cardPlay);
    }

    protected override async Task OnTurnEndInHand(PlayerChoiceContext choiceContext)
    {
        if (Pile?.Type != PileType.Hand) return;
        if (Owner == null) return;

        await PressureSystem.Gain(choiceContext, Owner, 1, this, silent: true);
    }
}

/// <summary>
/// 都怪钿哥：1 费，对所有敌人造成 7(10) 点伤害。
/// 甩锅：移除至多 1(2) 层压力，每移除 1 层给所有敌人 1 层虚弱。
/// </summary>
[Pool(typeof(XueGodCardPool))]
public sealed class XueGodBlame : CustomCardModel
{
    private int _maxRemove = 1;

    public XueGodBlame() : base(1, CardType.Attack, CardRarity.Common, TargetType.AllEnemies)
    {
    }

    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(7m, ValueProp.Move)];

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(3m);
        _maxRemove = 2;
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await XueGodCombat.Attack(this, choiceContext, cardPlay);

        int removed = await PressureSystem.Lose(choiceContext, Owner, _maxRemove, this);
        if (removed <= 0) return;

        foreach (var enemy in this.GetTargets())
        {
            await PowerCmd.Apply<WeakPower>(choiceContext, enemy, removed, Owner.Creature, this, silent: true);
        }
    }
}

/// <summary>刷题：1 费，造成 7(10) 点伤害。若你当前有压力，抽 1 张牌。</summary>
[Pool(typeof(XueGodCardPool))]
public sealed class XueGodDrill : CustomCardModel
{
    public XueGodDrill() : base(1, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy)
    {
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(7m, ValueProp.Move),
        new CardsVar(1),
    ];

    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(3m);

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await XueGodCombat.Attack(this, choiceContext, cardPlay);

        if (PressureSystem.Amount(Owner) > 0)
        {
            await CardPileCmd.Draw(choiceContext, DynamicVars.Cards.BaseValue, Owner);
        }
    }
}

/// <summary>
/// 通宵补作业：1 费，透支——造成 11(15) 点伤害并累积 1 层压力。
/// 破防时透支失效，只剩 6(8) 点伤害。
/// </summary>
[Pool(typeof(XueGodCardPool))]
public sealed class XueGodCramHomework : CustomCardModel
{
    public XueGodCramHomework() : base(1, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy)
    {
    }

    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(11m, ValueProp.Move)];

    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(4m);

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        bool melted = PressureSystem.IsMeltdown(Owner);
        decimal damage = melted ? Math.Ceiling(DynamicVars.Damage.BaseValue / 2m) : DynamicVars.Damage.BaseValue;

        await XueGodCombat.Attack(this, choiceContext, cardPlay, damage);

        if (!melted)
        {
            await PressureSystem.Gain(choiceContext, Owner, 1, this);
        }
    }
}

/// <summary>
/// 那咋啦：1 费，获得 6 点格挡，给予目标 1(2) 层易伤。
/// 甩锅：若你有压力，移除 1 层并额外获得 3 点格挡（吃敏捷，用的是 ValueProp.Move）。
/// </summary>
[Pool(typeof(XueGodCardPool))]
public sealed class XueGodWhatever : CustomCardModel
{
    private const decimal BaseBlock = 6m;
    private const decimal BonusBlock = 3m;
    private int _vulnerable = 1;

    public XueGodWhatever() : base(1, CardType.Skill, CardRarity.Common, TargetType.AnyEnemy)
    {
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(BaseBlock, ValueProp.Move),
    ];

    protected override void OnUpgrade()
    {
        _vulnerable = 2;
        DynamicVars.Block.UpgradeValueBy(3m);
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CommonActions.CardBlock(this, cardPlay);

        if (PressureSystem.Amount(Owner) > 0)
        {
            await PressureSystem.Lose(choiceContext, Owner, 1, this);
            await CreatureCmd.GainBlock(Owner.Creature, BonusBlock, ValueProp.Move, cardPlay);
        }

        if (cardPlay.Target is not { } target) return;

        await PowerCmd.Apply<VulnerablePower>(choiceContext, target, _vulnerable, Owner.Creature, this, silent: false);
    }
}

/// <summary>无人在意：1 费，获得 7(10) 点格挡，抽 1 张牌。</summary>
[Pool(typeof(XueGodCardPool))]
public sealed class XueGodUnnoticed : CustomCardModel
{
    public XueGodUnnoticed() : base(1, CardType.Skill, CardRarity.Common, TargetType.Self)
    {
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(7m, ValueProp.Move),
        new CardsVar(1),
    ];

    protected override void OnUpgrade() => DynamicVars.Block.UpgradeValueBy(3m);

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CommonActions.CardBlock(this, cardPlay);
        await CardPileCmd.Draw(choiceContext, DynamicVars.Cards.BaseValue, Owner);
    }
}

/// <summary>
/// 摸鱼：1 费，甩锅——移除至多 2(3) 层压力，每移除 1 层获得 4 点格挡；
/// 一层都没移除时改为获得 5(7) 点格挡。
/// </summary>
[Pool(typeof(XueGodCardPool))]
public sealed class XueGodSlackOff : CustomCardModel
{
    private const decimal BlockPerStack = 4m;
    private int _maxRemove = 2;

    public XueGodSlackOff() : base(1, CardType.Skill, CardRarity.Common, TargetType.Self)
    {
    }

    protected override void OnUpgrade() => _maxRemove = 3;

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        int removed = await PressureSystem.Lose(choiceContext, Owner, _maxRemove, this);

        decimal block = removed > 0 ? removed * BlockPerStack : (IsUpgraded ? 7m : 5m);
        await CreatureCmd.GainBlock(Owner.Creature, block, ValueProp.Move, cardPlay);
    }
}

/// <summary>
/// 咖啡续命：0 费，抽 1(2) 张牌并累积 1 层压力，消耗。
/// <para>M2 优化：升级后不再累积压力，让「升级」真的是质变而不是多抽一张。</para>
/// </summary>
[Pool(typeof(XueGodCardPool))]
public sealed class XueGodCoffeeBoost : CustomCardModel
{
    public XueGodCoffeeBoost() : base(0, CardType.Skill, CardRarity.Common, TargetType.Self)
    {
    }

    protected override IEnumerable<DynamicVar> CanonicalVars => [new CardsVar(1)];

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override void OnUpgrade() => DynamicVars.Cards.UpgradeValueBy(1m);

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CardPileCmd.Draw(choiceContext, DynamicVars.Cards.BaseValue, Owner);

        if (!IsUpgraded)
        {
            await PressureSystem.Gain(choiceContext, Owner, 1, this);
        }
    }
}
