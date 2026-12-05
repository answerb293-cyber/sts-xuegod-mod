using BaseLib.Abstracts;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;
using XueGod.Core;
using XueGod.Pools;
using XueGod.Powers;

namespace XueGod.Cards;

/// <summary>
/// 狂宴：1 费，造成 10(14) 点伤害，斩杀则回复 5(8) 点生命，消耗。
/// <para>M2 优化：旧版是「斩杀 +2 最大生命」，配合消耗回收可以无限刷最大生命；
/// 改成回血后强度仍然在线，但不会被拿来刷数值。</para>
/// </summary>
[Pool(typeof(XueGodCardPool))]
public sealed class XueGodFeast : CustomCardModel
{
    public XueGodFeast() : base(1, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy)
    {
    }

    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(10m, ValueProp.Move)];

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(4m);

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Target is not { } target) return;

        // 先判断斩杀（伤害修正交给 AttackCommand，这里只看基础值，避免预判过强）
        bool lethal = target.CurrentHp <= DynamicVars.Damage.BaseValue;

        await XueGodCombat.Attack(this, choiceContext, cardPlay);

        if (!lethal) return;

        await CreatureCmd.Heal(Owner.Creature, IsUpgraded ? 8m : 5m);
    }
}

/// <summary>
/// 高压反击：2 费，造成 9(12) 点伤害，你每有 1 层压力额外造成 3(4) 点伤害。
/// <para>M2 优化：从 10+4/层 下调到 9+3/层——和「抗压之王」同开时 5 层压力的期望伤害超过了稀有牌。</para>
/// </summary>
[Pool(typeof(XueGodCardPool))]
public sealed class XueGodHighPressureStrike : CustomCardModel
{
    private decimal _perStack = 3m;

    public XueGodHighPressureStrike() : base(2, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy)
    {
    }

    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(9m, ValueProp.Move)];

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(3m);
        _perStack = 4m;
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        int stacks = PressureSystem.Amount(Owner);
        decimal damage = DynamicVars.Damage.BaseValue + _perStack * stacks;

        await XueGodCombat.Attack(this, choiceContext, cardPlay, damage);
    }
}

/// <summary>
/// 甩锅大会：1(0) 费，移除所有压力；每移除 1 层，抽 1 张牌并对随机敌人造成 4(6) 点伤害。
/// 甩锅摆烂流的核心清压过牌发动机。
/// </summary>
[Pool(typeof(XueGodCardPool))]
public sealed class XueGodBlameStorm : CustomCardModel
{
    private decimal _perStackDamage = 4m;

    public XueGodBlameStorm() : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override void OnUpgrade()
    {
        EnergyCost.UpgradeBy(-1);
        _perStackDamage = 6m;
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        int removed = await PressureSystem.Clear(choiceContext, Owner, this);
        if (removed <= 0) return;

        var combatState = CombatState;

        for (int i = 0; i < removed; i++)
        {
            await CardPileCmd.Draw(choiceContext, 1m, Owner);

            if (combatState == null) continue;

            await DamageCmd.Attack(_perStackDamage)
                .FromCard(this, cardPlay)
                .TargetingRandomOpponents(combatState)
                .Execute(choiceContext);
        }
    }
}

/// <summary>
/// 熬夜冲刺：0 费，消耗——本回合你打出的下 1(2) 张攻击牌伤害翻倍，累积 2 层压力。
/// 翻倍在 <see cref="XueGodCombat.Attack"/> 里统一结算。
/// </summary>
[Pool(typeof(XueGodCardPool))]
public sealed class XueGodAllNighter : CustomCardModel
{
    private int _charges = 1;

    public XueGodAllNighter() : base(0, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
    {
    }

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override void OnUpgrade() => _charges = 2;

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<XueGodAllNighterPower>(choiceContext, Owner.Creature, _charges, Owner.Creature, this, silent: false);
        await PressureSystem.Gain(choiceContext, Owner, 2, this);
    }
}

/// <summary>
/// 卷狗：2(1) 费能力，每回合开始时随机抽 1 张牌或获得 1 点能量。
/// 随机数走战斗内确定性 RNG（<see cref="XueGodGrindPower"/>）。
/// </summary>
[Pool(typeof(XueGodCardPool))]
public sealed class XueGodGrind : CustomCardModel
{
    public XueGodGrind() : base(2, CardType.Power, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override void OnUpgrade() => EnergyCost.UpgradeBy(-1);

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<XueGodGrindPower>(choiceContext, Owner.Creature, 1, Owner.Creature, this, silent: false);
    }
}

/// <summary>稳如老狗：1 费能力，每当你获得或失去压力，获得 3(4) 点格挡。</summary>
[Pool(typeof(XueGodCardPool))]
public sealed class XueGodSteadyNerves : CustomCardModel
{
    private decimal _block = 3m;

    public XueGodSteadyNerves() : base(1, CardType.Power, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override void OnUpgrade() => _block = 4m;

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<XueGodSteadyNervesPower>(choiceContext, Owner.Creature, _block, Owner.Creature, this, silent: false);
    }
}
