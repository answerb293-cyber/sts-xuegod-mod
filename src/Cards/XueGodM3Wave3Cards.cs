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
using XueGod.Powers;

namespace XueGod.Cards;

// ───────────────────────────── A. 罕见攻击牌 ─────────────────────────────

/// <summary>
/// 卡点交卷（M3-3）：0 费。造成 5(7) 点伤害；
/// 若打出时剩余能量为 0，改为造成 13(17) 点伤害（并入同一次攻击）。
/// <para>定位：把「能量刚好花完」变成收益，专门收尾回合的最后一张牌。</para>
/// </summary>
[Pool(typeof(XueGodCardPool))]
public sealed class XueGodDeadlineDash : CustomCardModel
{
    private decimal _emptyHandBonus = 13m;

    public XueGodDeadlineDash() : base(0, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy)
    {
    }

    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(5m, ValueProp.Move)];

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(2m);
        _emptyHandBonus = 17m;
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        bool outOfEnergy = XueGodCombat.GetCurrentEnergy(Owner) <= 0;
        decimal damage = outOfEnergy ? _emptyHandBonus : DynamicVars.Damage.BaseValue;

        await XueGodCombat.Attack(this, choiceContext, cardPlay, damage);
    }
}

/// <summary>
/// 罚抄十遍（M3-3）：1 费。透支——造成 4(5) 点伤害 3 次，获得 1 层压力。
/// 破防时只打 2 次、不加压（与「通宵补作业」同风格：只砍透支部分）。
/// </summary>
[Pool(typeof(XueGodCardPool))]
public sealed class XueGodPenaltyCopy : CustomCardModel
{
    private const int NormalHits = 3;
    private const int MeltdownHits = 2;

    public XueGodPenaltyCopy() : base(1, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy)
    {
    }

    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(4m, ValueProp.Move)];

    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(1m);

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        bool melted = PressureSystem.IsMeltdown(Owner);
        await XueGodCombat.Attack(this, choiceContext, cardPlay, hits: melted ? MeltdownHits : NormalHits);

        if (!melted)
        {
            await PressureSystem.Gain(choiceContext, Owner, 1, this);
        }
    }
}

/// <summary>
/// 拍案而起（M3-3）：2 费。造成 15(20) 点伤害，给予目标 2(3) 层易伤，获得 5(7) 点格挡。
/// </summary>
[Pool(typeof(XueGodCardPool))]
public sealed class XueGodDeskSlam : CustomCardModel
{
    private int _vulnerable = 2;

    public XueGodDeskSlam() : base(2, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy)
    {
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(15m, ValueProp.Move),
        new BlockVar(5m, ValueProp.Move),
    ];

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(5m);
        DynamicVars.Block.UpgradeValueBy(2m);
        _vulnerable = 3;
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await XueGodCombat.Attack(this, choiceContext, cardPlay);

        if (cardPlay.Target is { } target)
        {
            await PowerCmd.Apply<VulnerablePower>(choiceContext, target, _vulnerable, Owner.Creature, this, silent: false);
        }

        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block.BaseValue, ValueProp.Move, cardPlay);
    }
}

// ───────────────────────────── B. 罕见技能牌 ─────────────────────────────

/// <summary>
/// 冰红茶（M3-3）：1 费 · 消耗。回复 6(9) 点生命，获得 1 点能量，抽 1 张牌。
/// <para>小卖部限定，学神续命三件套之一。</para>
/// </summary>
[Pool(typeof(XueGodCardPool))]
public sealed class XueGodRedTea : CustomCardModel
{
    private const decimal EnergyGain = 1m;
    private const decimal DrawCount = 1m;

    private decimal _heal = 6m;

    public XueGodRedTea() : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
    {
    }

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override void OnUpgrade() => _heal = 9m;

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.Heal(Owner.Creature, _heal);
        await PlayerCmd.GainEnergy(EnergyGain, Owner);
        await CardPileCmd.Draw(choiceContext, DrawCount, Owner);
    }
}

/// <summary>
/// 班长镇场（M3-3）：1 费 · 全体。获得 7(10) 点格挡，给予所有敌人 1(2) 层虚弱。
/// </summary>
[Pool(typeof(XueGodCardPool))]
public sealed class XueGodClassMonitor : CustomCardModel
{
    private int _weak = 1;

    public XueGodClassMonitor() : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.AllEnemies)
    {
    }

    protected override IEnumerable<DynamicVar> CanonicalVars => [new BlockVar(7m, ValueProp.Move)];

    protected override void OnUpgrade()
    {
        DynamicVars.Block.UpgradeValueBy(3m);
        _weak = 2;
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CommonActions.CardBlock(this, cardPlay);

        foreach (var enemy in this.GetTargets())
        {
            await PowerCmd.Apply<WeakPower>(choiceContext, enemy, _weak, Owner.Creature, this, silent: true);
        }
    }
}

/// <summary>
/// 紧急请假条（M3-3）：0 费 · 保留 · 消耗。甩锅——移除所有压力，获得 6(9) 点格挡。
/// </summary>
[Pool(typeof(XueGodCardPool))]
public sealed class XueGodEmergencyLeave : CustomCardModel
{
    public XueGodEmergencyLeave() : base(0, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override IEnumerable<DynamicVar> CanonicalVars => [new BlockVar(6m, ValueProp.Move)];

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Retain, CardKeyword.Exhaust];

    protected override void OnUpgrade() => DynamicVars.Block.UpgradeValueBy(3m);

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PressureSystem.Clear(choiceContext, Owner, this);
        await CommonActions.CardBlock(this, cardPlay);
    }
}

/// <summary>
/// 附加题（M3-3）：1 费 · 消耗。透支——获得 2(3) 点能量，抽 1 张牌，获得 2 层压力。破防时跳过。
/// </summary>
[Pool(typeof(XueGodCardPool))]
public sealed class XueGodExtraCredit : CustomCardModel
{
    private const decimal DrawCount = 1m;
    private const int PressureStacks = 2;

    public XueGodExtraCredit() : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override IEnumerable<DynamicVar> CanonicalVars => [new EnergyVar(2)];

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override void OnUpgrade() => DynamicVars.Energy.UpgradeValueBy(1m);

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (PressureSystem.IsMeltdown(Owner)) return;

        await PlayerCmd.GainEnergy(DynamicVars.Energy.BaseValue, Owner);
        await CardPileCmd.Draw(choiceContext, DrawCount, Owner);
        await PressureSystem.Gain(choiceContext, Owner, PressureStacks, this);
    }
}

/// <summary>
/// 换同桌（M3-3）：1 费 · 仅限多人。你与所选队友各获得 6(9) 点格挡并各抽 1 张牌；你获得 1 层免压。
/// </summary>
[Pool(typeof(XueGodCardPool))]
public sealed class XueGodSeatSwap : CustomCardModel
{
    private const decimal DrawEach = 1m;
    private decimal _exempt = 1m;

    public XueGodSeatSwap() : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.AnyAlly)
    {
    }

    public override CardMultiplayerConstraint MultiplayerConstraint => CardMultiplayerConstraint.MultiplayerOnly;

    protected override IEnumerable<DynamicVar> CanonicalVars => [new BlockVar(6m, ValueProp.Move)];

    protected override void OnUpgrade()
    {
        DynamicVars.Block.UpgradeValueBy(3m);
        _exempt = 2m;
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Target?.Player is not { } ally) return;

        decimal block = DynamicVars.Block.BaseValue;

        await CreatureCmd.GainBlock(Owner.Creature, block, ValueProp.Move, cardPlay);
        await CardPileCmd.Draw(choiceContext, DrawEach, Owner);

        await CreatureCmd.GainBlock(ally.Creature, block, ValueProp.Move, null);
        await CardPileCmd.Draw(choiceContext, DrawEach, ally);

        await PowerCmd.Apply<XueGodPressureExemptPower>(
            choiceContext,
            Owner.Creature,
            _exempt,
            Owner.Creature,
            this,
            silent: true);
    }
}

// ───────────────────────────── C. 罕见能力牌 ─────────────────────────────

/// <summary>
/// 抗压体质（M3-3）：1 费能力。每回合开始时获得 3(5) 点格挡；若你有压力，改为双倍。
/// </summary>
[Pool(typeof(XueGodCardPool))]
public sealed class XueGodIronWill : CustomCardModel
{
    private decimal _block = 3m;

    public XueGodIronWill() : base(1, CardType.Power, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override void OnUpgrade() => _block = 5m;

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<XueGodIronWillPower>(choiceContext, Owner.Creature, _block, Owner.Creature, this, silent: false);
    }
}

/// <summary>
/// 松弛感（M3-3）：1(0) 费能力。回合结束时若你没有压力，
/// 下回合开始时获得 1 点能量并抽 1 张牌（按层数叠加）。
/// </summary>
[Pool(typeof(XueGodCardPool))]
public sealed class XueGodRelaxedRhythm : CustomCardModel
{
    public XueGodRelaxedRhythm() : base(1, CardType.Power, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override void OnUpgrade() => EnergyCost.UpgradeBy(-1);

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<XueGodRelaxedRhythmPower>(choiceContext, Owner.Creature, 1, Owner.Creature, this, silent: false);
    }
}

// ───────────────────────────── D. 稀有技能牌 ─────────────────────────────

/// <summary>
/// 背水一战（M3-3）：X 费 · 消耗。消耗所有剩余能量；
/// 获得 8(11) 点格挡 X 次（合并为单次 8×X）、抽 X 张牌、获得 X 层免压。
/// <para>X 的取法与「题海战术」一致：<c>HasEnergyCostX</c> + <c>(int)cardPlay.Resources.EnergySpent</c>。</para>
/// </summary>
[Pool(typeof(XueGodCardPool))]
public sealed class XueGodAllInExam : CustomCardModel
{
    public XueGodAllInExam() : base(0, CardType.Skill, CardRarity.Rare, TargetType.Self)
    {
    }

    protected override bool HasEnergyCostX => true;

    protected override IEnumerable<DynamicVar> CanonicalVars => [new BlockVar(8m, ValueProp.Move)];

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override void OnUpgrade() => DynamicVars.Block.UpgradeValueBy(3m);

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        int x = (int)cardPlay.Resources.EnergySpent;
        if (x <= 0) return;

        // 单次结算 8×X 点格挡，避免 X 次「获得格挡」事件。
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block.BaseValue * x, ValueProp.Move, cardPlay);

        await CardPileCmd.Draw(choiceContext, x, Owner);
        await PowerCmd.Apply<XueGodPressureExemptPower>(choiceContext, Owner.Creature, x, Owner.Creature, this, silent: true);
    }
}
