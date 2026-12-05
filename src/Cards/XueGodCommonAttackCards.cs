using BaseLib.Abstracts;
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
/// 粉笔头精准打击（M2.1）：1 费，造成 9(12) 点伤害；
/// 若本回合这是你打出的第一张攻击牌，额外造成 3(4) 点伤害。
/// <para>
/// 定位：一层（前期）的稳定直伤兜底——不叠压力、不吃前置条件，
/// 先手打就是 12(16) 的期望，后手打也不会亏成废牌。
/// </para>
/// </summary>
[Pool(typeof(XueGodCardPool))]
public sealed class XueGodChalkSnipe : CustomCardModel
{
    private decimal _firstAttackBonus = 3m;

    public XueGodChalkSnipe() : base(1, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy)
    {
    }

    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(9m, ValueProp.Move)];

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(3m);
        _firstAttackBonus = 4m;
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        decimal damage = DynamicVars.Damage.BaseValue;

        if (XueGodTurnState.IsFirstAttackThisTurn(Owner, this))
        {
            damage += _firstAttackBonus;
        }

        await XueGodCombat.Attack(this, choiceContext, cardPlay, damage);
    }
}

/// <summary>
/// 五三砸脸（M2.1）：2 费，造成 16(21) 点伤害；
/// 若你有压力，或目标有易伤，获得 5(7) 点格挡。
/// <para>
/// 定位：前期重锤。「压力着你」给的多余能量 + 压力本身就能开条件，
/// 「凶恶」挂上易伤后同样能开——两条起手都能兑现那 5 点甲。
/// </para>
/// </summary>
[Pool(typeof(XueGodCardPool))]
public sealed class XueGodFiveThreeSmash : CustomCardModel
{
    public XueGodFiveThreeSmash() : base(2, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy)
    {
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(16m, ValueProp.Move),
        new BlockVar(5m, ValueProp.Move),
    ];

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(5m);
        DynamicVars.Block.UpgradeValueBy(2m);
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await XueGodCombat.Attack(this, choiceContext, cardPlay);

        bool hasPressure = PressureSystem.Amount(Owner) > 0;
        bool targetVulnerable = cardPlay.Target?.HasPower<VulnerablePower>() ?? false;

        if (!hasPressure && !targetVulnerable) return;

        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block.BaseValue, ValueProp.Move, cardPlay);
    }
}

/// <summary>
/// 抄答案（M2.1）：1 费，甩锅——造成 9(12) 点伤害；
/// 若你有压力，移除 1 层并额外造成 4(5) 点伤害。
/// <para>
/// 定位：前期高伤的同时把「压力着你」的债先还掉一层，
/// 让下回合少扣 1 点能量，专门润滑 1~2 层的过渡手感。
/// </para>
/// </summary>
[Pool(typeof(XueGodCardPool))]
public sealed class XueGodCopyAnswer : CustomCardModel
{
    private decimal _pressureBonus = 4m;

    public XueGodCopyAnswer() : base(1, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy)
    {
    }

    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(9m, ValueProp.Move)];

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(3m);
        _pressureBonus = 5m;
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        decimal damage = DynamicVars.Damage.BaseValue;

        if (PressureSystem.Amount(Owner) > 0)
        {
            await PressureSystem.Lose(choiceContext, Owner, 1, this);
            damage += _pressureBonus;
        }

        await XueGodCombat.Attack(this, choiceContext, cardPlay, damage);
    }
}
