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

/// <summary>
/// 突击测验（M2）：1 费，造成 5(7) 点伤害 2 次；若目标有易伤，抽 1 张牌。
/// 和「凶恶」「那咋啦」形成「先挂易伤再连击」的小节奏。
/// </summary>
[Pool(typeof(XueGodCardPool))]
public sealed class XueGodPopQuiz : CustomCardModel
{
    private const int Hits = 2;

    public XueGodPopQuiz() : base(1, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy)
    {
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(5m, ValueProp.Move),
        new CardsVar(1),
    ];

    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(2m);

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        bool vulnerable = cardPlay.Target?.HasPower<VulnerablePower>() ?? false;

        await XueGodCombat.Attack(this, choiceContext, cardPlay, hits: Hits);

        if (vulnerable)
        {
            await CardPileCmd.Draw(choiceContext, DynamicVars.Cards.BaseValue, Owner);
        }
    }
}

/// <summary>
/// 学习小组（M2）：1 费，获得 6(9) 点格挡，累积 1 层压力，抽 1 张牌。
/// 小透支换节奏，是「通宵爆肝」的早期润滑牌。
/// </summary>
[Pool(typeof(XueGodCardPool))]
public sealed class XueGodStudyGroup : CustomCardModel
{
    public XueGodStudyGroup() : base(1, CardType.Skill, CardRarity.Common, TargetType.Self)
    {
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(6m, ValueProp.Move),
        new CardsVar(1),
    ];

    protected override void OnUpgrade() => DynamicVars.Block.UpgradeValueBy(3m);

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CommonActions.CardBlock(this, cardPlay);
        await PressureSystem.Gain(choiceContext, Owner, 1, this);
        await CardPileCmd.Draw(choiceContext, DynamicVars.Cards.BaseValue, Owner);
    }
}

/// <summary>
/// 班级群（M2）：1 费，甩锅——移除至多 2(3) 层压力，每移除 1 层给予所有敌人 1 层虚弱。
/// 和「都怪钿哥」的区别：不打伤害，纯控场，适合防御回合清账。
/// </summary>
[Pool(typeof(XueGodCardPool))]
public sealed class XueGodGroupChat : CustomCardModel
{
    private int _maxRemove = 2;

    public XueGodGroupChat() : base(1, CardType.Skill, CardRarity.Common, TargetType.AllEnemies)
    {
    }

    protected override void OnUpgrade() => _maxRemove = 3;

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        int removed = await PressureSystem.Lose(choiceContext, Owner, _maxRemove, this);
        if (removed <= 0) return;

        foreach (var enemy in this.GetTargets())
        {
            await PowerCmd.Apply<WeakPower>(choiceContext, enemy, removed, Owner.Creature, this, silent: true);
        }
    }
}

/// <summary>
/// 模拟考（M2）：2 费，造成 9(12) 点伤害，你每有 1 层压力额外造成 3(4) 点伤害。
/// 抗压内卷流的中期主力，和「高压反击」一起把压力变成伤害。
/// </summary>
[Pool(typeof(XueGodCardPool))]
public sealed class XueGodMockExam : CustomCardModel
{
    private decimal _perStack = 3m;

    public XueGodMockExam() : base(2, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy)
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
        decimal damage = DynamicVars.Damage.BaseValue + _perStack * PressureSystem.Amount(Owner);
        await XueGodCombat.Attack(this, choiceContext, cardPlay, damage);
    }
}

/// <summary>
/// 通宵自习（M2）：1 费能力，每当你获得压力，抽 1 张牌（每回合至多 2 × 层数 次）。
/// 让「透支」变成过牌，是通宵爆肝流的发动机；额度上限保证不会无限抽。
/// </summary>
[Pool(typeof(XueGodCardPool))]
public sealed class XueGodCramSession : CustomCardModel
{
    public XueGodCramSession() : base(1, CardType.Power, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override void OnUpgrade() => EnergyCost.UpgradeBy(-1);

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<XueGodCramSessionPower>(choiceContext, Owner.Creature, 1, Owner.Creature, this, silent: false);
    }
}

/// <summary>
/// 夜跑（M2）：2 费，造成 6(8) 点伤害 3 次，累积 2 层压力，消耗。
/// 爆肝流的终结手段：配合「爆肝蓄力」翻倍，单回合爆发很吓人，但代价是两张牌的压力。
/// </summary>
[Pool(typeof(XueGodCardPool))]
public sealed class XueGodNightRun : CustomCardModel
{
    private const int Hits = 3;

    public XueGodNightRun() : base(2, CardType.Attack, CardRarity.Rare, TargetType.AnyEnemy)
    {
    }

    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(6m, ValueProp.Move)];

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(2m);

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await XueGodCombat.Attack(this, choiceContext, cardPlay, hits: Hits);
        await PressureSystem.Gain(choiceContext, Owner, 2, this);
    }
}

/// <summary>
/// 奖学金（M2）：2(1) 费能力，每当你移除压力，获得 1 点能量（每回合至多 2 × 层数 次）。
/// 甩锅摆烂流的收尾件：清账同时回费，但仍受每回合次数上限约束。
/// </summary>
[Pool(typeof(XueGodCardPool))]
public sealed class XueGodScholarship : CustomCardModel
{
    public XueGodScholarship() : base(2, CardType.Power, CardRarity.Rare, TargetType.Self)
    {
    }

    protected override void OnUpgrade() => EnergyCost.UpgradeBy(-1);

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<XueGodScholarshipPower>(choiceContext, Owner.Creature, 1, Owner.Creature, this, silent: false);
    }
}
