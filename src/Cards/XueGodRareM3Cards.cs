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

// ───────────────────────────── A. 稀有攻击牌 ─────────────────────────────

/// <summary>
/// 标准答案（M3-2）：2 费。造成 22(28) 点伤害；
/// 若你处于破防或拥有至少 4 层压力，额外造成 18(24) 点伤害（并入同一次攻击），并移除所有压力。
/// <para>定位：高压/破防绝地翻盘终结技。清压走主动通道，会触发甩锅大师与时间管理大师。</para>
/// </summary>
[Pool(typeof(XueGodCardPool))]
public sealed class XueGodModelAnswer : CustomCardModel
{
    /// <summary>触发额外伤害所需的压力层数。</summary>
    public const int HighPressureThreshold = 4;

    private decimal _bonusDamage = 18m;

    public XueGodModelAnswer() : base(2, CardType.Attack, CardRarity.Rare, TargetType.AnyEnemy)
    {
    }

    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(22m, ValueProp.Move)];

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(6m);
        _bonusDamage = 24m;
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        bool empowered = PressureSystem.IsMeltdown(Owner)
                         || PressureSystem.Amount(Owner) >= HighPressureThreshold;

        decimal damage = DynamicVars.Damage.BaseValue + (empowered ? _bonusDamage : 0m);
        await XueGodCombat.Attack(this, choiceContext, cardPlay, damage);

        if (!empowered) return;

        // 主动清压：fromDebtSettlement 保持 false，甩锅联动照常结算。
        await PressureSystem.Clear(choiceContext, Owner, this);
    }
}

// ───────────────────────────── B. 稀有技能牌 ─────────────────────────────

/// <summary>
/// 狂抄板书（M3-2）：1(0) 费 · 消耗。透支——抽 5 张牌，获得 2 层压力。破防时跳过。
/// </summary>
[Pool(typeof(XueGodCardPool))]
public sealed class XueGodScrawlNotes : CustomCardModel
{
    private const int PressureStacks = 2;

    public XueGodScrawlNotes() : base(1, CardType.Skill, CardRarity.Rare, TargetType.Self)
    {
    }

    protected override IEnumerable<DynamicVar> CanonicalVars => [new CardsVar(5)];

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override void OnUpgrade() => EnergyCost.UpgradeBy(-1);

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (PressureSystem.IsMeltdown(Owner)) return;

        await CardPileCmd.Draw(choiceContext, DynamicVars.Cards.BaseValue, Owner);
        await PressureSystem.Gain(choiceContext, Owner, PressureStacks, this);
    }
}

/// <summary>
/// 奖状护体（M3-2）：2 费。手牌每有 1 张牌获得 3(4) 点格挡（单次结算）；
/// 若你有压力，获得 1(2) 层免压。
/// </summary>
[Pool(typeof(XueGodCardPool))]
public sealed class XueGodHonorWall : CustomCardModel
{
    private decimal _exempt = 1m;

    public XueGodHonorWall() : base(2, CardType.Skill, CardRarity.Rare, TargetType.Self)
    {
    }

    protected override IEnumerable<DynamicVar> CanonicalVars => [new BlockVar(3m, ValueProp.Move)];

    protected override void OnUpgrade()
    {
        DynamicVars.Block.UpgradeValueBy(1m);
        _exempt = 2m;
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        // 打出时手牌数（本牌已离手），全部折成一次格挡结算。
        int handCount = PileType.Hand.GetPile(Owner).Cards.Count;
        decimal block = DynamicVars.Block.BaseValue * handCount;

        if (block > 0)
        {
            await CreatureCmd.GainBlock(Owner.Creature, block, ValueProp.Move, cardPlay);
        }

        if (PressureSystem.Amount(Owner) <= 0) return;

        await PowerCmd.Apply<XueGodPressureExemptPower>(
            choiceContext,
            Owner.Creature,
            _exempt,
            Owner.Creature,
            this,
            silent: true);
    }
}

/// <summary>
/// 终考铃声（M3-2）：2(1) 费 · 消耗。透支——获得 3 点能量，本回合下 1 张攻击牌伤害翻倍，
/// 获得 3 层压力。破防时跳过。
/// <para>复用「爆肝蓄力」（<see cref="XueGodAllNighterPower"/>），与`熬夜冲刺`同一条结算通道。</para>
/// </summary>
[Pool(typeof(XueGodCardPool))]
public sealed class XueGodLastBell : CustomCardModel
{
    private const decimal EnergyGain = 3m;
    private const int PressureStacks = 3;

    public XueGodLastBell() : base(2, CardType.Skill, CardRarity.Rare, TargetType.Self)
    {
    }

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override void OnUpgrade() => EnergyCost.UpgradeBy(-1);

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (PressureSystem.IsMeltdown(Owner)) return;

        await PlayerCmd.GainEnergy(EnergyGain, Owner);
        await PowerCmd.Apply<XueGodAllNighterPower>(choiceContext, Owner.Creature, 1, Owner.Creature, this, silent: true);
        await PressureSystem.Gain(choiceContext, Owner, PressureStacks, this);
    }
}

/// <summary>
/// 新学期新气象（M3-2）：1(0) 费 · 消耗。甩锅——移除所有压力并解除破防；
/// 每移除 1 层压力，回复 3(4) 点生命并获得 4(5) 点格挡。
/// </summary>
[Pool(typeof(XueGodCardPool))]
public sealed class XueGodFreshSemester : CustomCardModel
{
    private decimal _healPerStack = 3m;
    private decimal _blockPerStack = 4m;

    public XueGodFreshSemester() : base(1, CardType.Skill, CardRarity.Rare, TargetType.Self)
    {
    }

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override void OnUpgrade()
    {
        EnergyCost.UpgradeBy(-1);
        _healPerStack = 4m;
        _blockPerStack = 5m;
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        // 先解除破防，再清债——「新学期」的语义是清零重来。
        if (Owner.Creature.GetPower<XueGodMeltdownPower>() is { } meltdown)
        {
            await PowerCmd.Remove(meltdown);
        }

        int removed = await PressureSystem.Clear(choiceContext, Owner, this);
        if (removed <= 0) return;

        await CreatureCmd.Heal(Owner.Creature, _healPerStack * removed);
        await CreatureCmd.GainBlock(Owner.Creature, _blockPerStack * removed, ValueProp.Move, cardPlay);
    }
}

/// <summary>
/// 考前泄题（M3-2）：1 费 · 消耗 · 全体。透支——给予所有敌人 2(3) 层易伤和 2(3) 层虚弱，
/// 你获得 1 层压力。破防时跳过。
/// </summary>
[Pool(typeof(XueGodCardPool))]
public sealed class XueGodExamLeak : CustomCardModel
{
    private int _stacks = 2;

    public XueGodExamLeak() : base(1, CardType.Skill, CardRarity.Rare, TargetType.AllEnemies)
    {
    }

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override void OnUpgrade() => _stacks = 3;

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (PressureSystem.IsMeltdown(Owner)) return;

        foreach (var enemy in this.GetTargets())
        {
            await PowerCmd.Apply<VulnerablePower>(choiceContext, enemy, _stacks, Owner.Creature, this, silent: true);
            await PowerCmd.Apply<WeakPower>(choiceContext, enemy, _stacks, Owner.Creature, this, silent: true);
        }

        await PressureSystem.Gain(choiceContext, Owner, 1, this);
    }
}

/// <summary>
/// 全班抄我（M3-2）：1 费 · 仅限多人 · 消耗。透支——使一名队友获得 2(3) 点能量、
/// 12(16) 点格挡并抽 2 张牌；你获得 2 层压力。破防时跳过。
/// </summary>
[Pool(typeof(XueGodCardPool))]
public sealed class XueGodTopStudentAura : CustomCardModel
{
    private const decimal AllyDraw = 2m;
    private const int PressureStacks = 2;

    public XueGodTopStudentAura() : base(1, CardType.Skill, CardRarity.Rare, TargetType.AnyAlly)
    {
    }

    public override CardMultiplayerConstraint MultiplayerConstraint => CardMultiplayerConstraint.MultiplayerOnly;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new EnergyVar(2),
        new BlockVar(12m, ValueProp.Move),
    ];

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override void OnUpgrade()
    {
        DynamicVars.Energy.UpgradeValueBy(1m);
        DynamicVars.Block.UpgradeValueBy(4m);
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (PressureSystem.IsMeltdown(Owner)) return;
        if (cardPlay.Target?.Player is not { } ally) return;

        await PlayerCmd.GainEnergy(DynamicVars.Energy.BaseValue, ally);
        await CreatureCmd.GainBlock(ally.Creature, DynamicVars.Block.BaseValue, ValueProp.Move, null);
        await CardPileCmd.Draw(choiceContext, AllyDraw, ally);

        await PressureSystem.Gain(choiceContext, Owner, PressureStacks, this);
    }
}

/// <summary>
/// 考场定心丸（M3-2）：1 费 · 保留。获得 12(16) 点格挡；获得 3(4) 层免压。
/// </summary>
[Pool(typeof(XueGodCardPool))]
public sealed class XueGodSteadyMind : CustomCardModel
{
    private decimal _exempt = 3m;

    public XueGodSteadyMind() : base(1, CardType.Skill, CardRarity.Rare, TargetType.Self)
    {
    }

    protected override IEnumerable<DynamicVar> CanonicalVars => [new BlockVar(12m, ValueProp.Move)];

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Retain];

    protected override void OnUpgrade()
    {
        DynamicVars.Block.UpgradeValueBy(4m);
        _exempt = 4m;
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CommonActions.CardBlock(this, cardPlay);

        await PowerCmd.Apply<XueGodPressureExemptPower>(
            choiceContext,
            Owner.Creature,
            _exempt,
            Owner.Creature,
            this,
            silent: true);
    }
}

// ───────────────────────────── C. 稀有能力牌 ─────────────────────────────

/// <summary>
/// 年级第一（M3-2）：2 费能力。每回合开始时，若你有压力，获得 2(3) 点力量。
/// </summary>
[Pool(typeof(XueGodCardPool))]
public sealed class XueGodRankOne : CustomCardModel
{
    private decimal _strength = 2m;

    public XueGodRankOne() : base(2, CardType.Power, CardRarity.Rare, TargetType.Self)
    {
    }

    protected override void OnUpgrade() => _strength = 3m;

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<XueGodRankOnePower>(choiceContext, Owner.Creature, _strength, Owner.Creature, this, silent: false);
    }
}

/// <summary>
/// 时间管理大师（M3-2）：2(1) 费能力。压力上限 +2；每回合首次主动移除压力时，抽 2 张牌并获得 1 点能量。
/// </summary>
[Pool(typeof(XueGodCardPool))]
public sealed class XueGodTimeManagement : CustomCardModel
{
    private const decimal CapBonus = 2m;

    public XueGodTimeManagement() : base(2, CardType.Power, CardRarity.Rare, TargetType.Self)
    {
    }

    protected override void OnUpgrade() => EnergyCost.UpgradeBy(-1);

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<XueGodTimeManagementPower>(choiceContext, Owner.Creature, CapBonus, Owner.Creature, this, silent: false);
    }
}
