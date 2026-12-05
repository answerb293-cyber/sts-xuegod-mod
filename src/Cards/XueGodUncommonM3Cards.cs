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
/// 押题冲刺（M3-1）：1 费 · 保留。造成 9(12) 点伤害；
/// 若你有至少 3 层压力，改为攻击 2 次。
/// <para>定位：抗压内卷流的「留牌等爆发」——攒到 3 层再打，伤害直接翻倍。</para>
/// </summary>
[Pool(typeof(XueGodCardPool))]
public sealed class XueGodSprintPaper : CustomCardModel
{
    /// <summary>触发二段攻击所需的压力层数。</summary>
    public const int DoubleHitThreshold = 3;

    public XueGodSprintPaper() : base(1, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy)
    {
    }

    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(9m, ValueProp.Move)];

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Retain];

    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(3m);

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        int hits = PressureSystem.Amount(Owner) >= DoubleHitThreshold ? 2 : 1;
        await XueGodCombat.Attack(this, choiceContext, cardPlay, hits: hits);
    }
}

/// <summary>
/// 后排突袭（M3-1）：1 费。造成 10(13) 点伤害；
/// 甩锅——移除至多 2 层压力，每移除 1 层获得 1 点能量。
/// <para>定位：甩锅流的「清债换费」，配合「甩锅大师」还能顺带打全体伤害。</para>
/// </summary>
[Pool(typeof(XueGodCardPool))]
public sealed class XueGodBackRowAmbush : CustomCardModel
{
    private const int MaxRemovePressure = 2;

    public XueGodBackRowAmbush() : base(1, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy)
    {
    }

    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(10m, ValueProp.Move)];

    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(3m);

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await XueGodCombat.Attack(this, choiceContext, cardPlay);

        int removed = await PressureSystem.Lose(choiceContext, Owner, MaxRemovePressure, this);
        if (removed > 0)
        {
            await PlayerCmd.GainEnergy(removed, Owner);
        }
    }
}

/// <summary>
/// 满分横扫（M3-1）：2 费 · 全体。透支——对所有敌人造成 14(18) 点伤害并给予 1(2) 层虚弱，
/// 获得 1 层压力。破防时透支失效，只造成 10(13) 点基础伤害（不挂虚弱、不加压）。
/// <para>与「通宵补作业」的破防处理保持同一风格：破防只砍掉透支部分，不整张牌作废。</para>
/// </summary>
[Pool(typeof(XueGodCardPool))]
public sealed class XueGodFullMarkSweep : CustomCardModel
{
    private int _weak = 1;

    public XueGodFullMarkSweep() : base(2, CardType.Attack, CardRarity.Uncommon, TargetType.AllEnemies)
    {
    }

    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(14m, ValueProp.Move)];

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(4m);
        _weak = 2;
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        bool melted = PressureSystem.IsMeltdown(Owner);
        decimal damage = melted
            ? (IsUpgraded ? 13m : 10m)
            : DynamicVars.Damage.BaseValue;

        await XueGodCombat.Attack(this, choiceContext, cardPlay, damage);

        if (melted) return;

        foreach (var enemy in this.GetTargets())
        {
            await PowerCmd.Apply<WeakPower>(choiceContext, enemy, _weak, Owner.Creature, this, silent: true);
        }

        await PressureSystem.Gain(choiceContext, Owner, 1, this);
    }
}

// ───────────────────────────── B. 罕见技能牌 ─────────────────────────────

/// <summary>
/// 深呼吸（M3-1）：1 费 · 保留。甩锅——获得 8(11) 点格挡，移除至多 2(3) 层压力。
/// <para>定位：留得住的防守牌，攒到高压回合再打，一次把甲和债一起处理掉。</para>
/// </summary>
[Pool(typeof(XueGodCardPool))]
public sealed class XueGodDeepBreath : CustomCardModel
{
    private int _maxRemove = 2;

    public XueGodDeepBreath() : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override IEnumerable<DynamicVar> CanonicalVars => [new BlockVar(8m, ValueProp.Move)];

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Retain];

    protected override void OnUpgrade()
    {
        DynamicVars.Block.UpgradeValueBy(3m);
        _maxRemove = 3;
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CommonActions.CardBlock(this, cardPlay);
        await PressureSystem.Lose(choiceContext, Owner, _maxRemove, this);
    }
}

/// <summary>
/// 小抄（M3-1）：0 费 · 消耗。透支——抽 2(3) 张牌、获得 1 点能量、获得 2 层压力。
/// 破防时直接跳过（不抽牌、不加费、不加压），避免「已破防还白嫖」。
/// </summary>
[Pool(typeof(XueGodCardPool))]
public sealed class XueGodCheatSheet : CustomCardModel
{
    private const int PressureStacks = 2;
    private const decimal EnergyGain = 1m;

    public XueGodCheatSheet() : base(0, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override IEnumerable<DynamicVar> CanonicalVars => [new CardsVar(2)];

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override void OnUpgrade() => DynamicVars.Cards.UpgradeValueBy(1m);

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (PressureSystem.IsMeltdown(Owner)) return;

        await CardPileCmd.Draw(choiceContext, DynamicVars.Cards.BaseValue, Owner);
        await PlayerCmd.GainEnergy(EnergyGain, Owner);
        await PressureSystem.Gain(choiceContext, Owner, PressureStacks, this);
    }
}

/// <summary>
/// 体活课自习（M3-1）：1 费。获得 4(5) 点格挡，你每有 1 层压力额外获得 4(5) 点格挡；
/// 获得 1(2) 层免压。
/// <para>定位：抗压流的厚甲，同时也是「下回合别被扣费」的保险。</para>
/// </summary>
[Pool(typeof(XueGodCardPool))]
public sealed class XueGodSkipPE : CustomCardModel
{
    private decimal _perStack = 4m;
    private decimal _exempt = 1m;

    public XueGodSkipPE() : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override IEnumerable<DynamicVar> CanonicalVars => [new BlockVar(4m, ValueProp.Move)];

    protected override void OnUpgrade()
    {
        DynamicVars.Block.UpgradeValueBy(1m);
        _perStack = 5m;
        _exempt = 2m;
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        decimal block = DynamicVars.Block.BaseValue + _perStack * PressureSystem.Amount(Owner);
        await CreatureCmd.GainBlock(Owner.Creature, block, ValueProp.Move, cardPlay);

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
/// 联考互助（M3-1）：1 费 · 仅限多人。甩锅——使一名队友获得 10(14) 点格挡和 1(2) 点能量，
/// 移除你至多 2 层压力。
/// <para>定位：联机里的双人组合牌——队友吃甲吃费，你顺势清债（可触发稳如老狗/奖学金/甩锅大师）。</para>
/// </summary>
[Pool(typeof(XueGodCardPool))]
public sealed class XueGodGroupStudy : CustomCardModel
{
    private const int MaxRemovePressure = 2;

    public XueGodGroupStudy() : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.AnyAlly)
    {
    }

    public override CardMultiplayerConstraint MultiplayerConstraint => CardMultiplayerConstraint.MultiplayerOnly;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(10m, ValueProp.Move),
        new EnergyVar(1),
    ];

    protected override void OnUpgrade()
    {
        DynamicVars.Block.UpgradeValueBy(4m);
        DynamicVars.Energy.UpgradeValueBy(1m);
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Target?.Player is not { } ally) return;

        await CreatureCmd.GainBlock(ally.Creature, DynamicVars.Block.BaseValue, ValueProp.Move, null);
        await PlayerCmd.GainEnergy(DynamicVars.Energy.BaseValue, ally);
        await PressureSystem.Lose(choiceContext, Owner, MaxRemovePressure, this);
    }
}

// ───────────────────────────── C. 罕见能力牌 ─────────────────────────────

/// <summary>
/// 台灯微光（M3-1）：1 费能力。回合结束时，若你有压力，对所有敌人造成 4(6) 点伤害；
/// 压力 ≥ 3 层时伤害翻倍。
/// </summary>
[Pool(typeof(XueGodCardPool))]
public sealed class XueGodLateNightLamp : CustomCardModel
{
    private decimal _damage = 4m;

    public XueGodLateNightLamp() : base(1, CardType.Power, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override void OnUpgrade() => _damage = 6m;

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<XueGodLateNightLampPower>(choiceContext, Owner.Creature, _damage, Owner.Creature, this, silent: false);
    }
}

/// <summary>
/// 复习计划（M3-1）：1 费能力。每回合开始时获得 1 层免压。升级后获得「固有」。
/// </summary>
[Pool(typeof(XueGodCardPool))]
public sealed class XueGodReviewPlan : CustomCardModel
{
    public XueGodReviewPlan() : base(1, CardType.Power, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override void OnUpgrade() => AddKeyword(CardKeyword.Innate);

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<XueGodReviewPlanPower>(choiceContext, Owner.Creature, 1, Owner.Creature, this, silent: false);
    }
}

/// <summary>
/// 甩锅大师（M3-1）：1 费能力。每当你主动移除压力，每移除 1 层对所有敌人造成 3(5) 点伤害。
/// <para>触发点在 <see cref="PressureSystem.Lose"/>，下回合自动扣能还债不会触发。</para>
/// </summary>
[Pool(typeof(XueGodCardPool))]
public sealed class XueGodBlameArt : CustomCardModel
{
    private decimal _damage = 3m;

    public XueGodBlameArt() : base(1, CardType.Power, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override void OnUpgrade() => _damage = 5m;

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<XueGodBlameArtPower>(choiceContext, Owner.Creature, _damage, Owner.Creature, this, silent: false);
    }
}
