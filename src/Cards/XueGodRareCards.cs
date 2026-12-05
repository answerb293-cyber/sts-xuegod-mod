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
/// 高考终局：2 费，甩锅——移除所有压力，对所有敌人造成 14(18) 点伤害；
/// 每移除 1 层额外造成 7(9) 点伤害并返还 1 点能量（至多 3 点）。
/// </summary>
[Pool(typeof(XueGodCardPool))]
public sealed class XueGodGaokaoFinisher : CustomCardModel
{
    private const int MaxEnergyRefund = 3;
    private decimal _perStack = 7m;

    public XueGodGaokaoFinisher() : base(2, CardType.Attack, CardRarity.Rare, TargetType.AllEnemies)
    {
    }

    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(14m, ValueProp.Move)];

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(4m);
        _perStack = 9m;
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        int removed = await PressureSystem.Clear(choiceContext, Owner, this);
        decimal damage = DynamicVars.Damage.BaseValue + _perStack * removed;

        await XueGodCombat.Attack(this, choiceContext, cardPlay, damage);

        if (removed > 0)
        {
            await PlayerCmd.GainEnergy(Math.Min(removed, MaxEnergyRefund), Owner);
        }
    }
}

/// <summary>
/// 小鸟，宝贝：1 费，给予所有敌人 2(3) 层虚弱；
/// 下回合你因压力失去的能量减少 2(3) 点（免压）。
/// </summary>
[Pool(typeof(XueGodCardPool))]
public sealed class XueGodBirdBaby : CustomCardModel
{
    private int _weak = 2;

    public XueGodBirdBaby() : base(1, CardType.Skill, CardRarity.Rare, TargetType.AllEnemies)
    {
    }

    protected override void OnUpgrade() => _weak = 3;

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        foreach (var enemy in this.GetTargets())
        {
            await PowerCmd.Apply<WeakPower>(choiceContext, enemy, _weak, Owner.Creature, this, silent: false);
        }

        await PowerCmd.Apply<XueGodPressureExemptPower>(choiceContext, Owner.Creature, _weak, Owner.Creature, this, silent: true);
    }
}

/// <summary>
/// 学神形态：3(2) 费能力，每回合开始累积 2 层压力，且压力不再扣除能量。
/// 三个流派的共同终点——但满 6 层照样破防，所以还要控压。
/// </summary>
[Pool(typeof(XueGodCardPool))]
public sealed class XueGodForm : CustomCardModel
{
    public XueGodForm() : base(3, CardType.Power, CardRarity.Rare, TargetType.Self)
    {
    }

    protected override void OnUpgrade() => EnergyCost.UpgradeBy(-1);

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<XueGodFormPower>(choiceContext, Owner.Creature, 1, Owner.Creature, this, silent: false);
    }
}

/// <summary>
/// 抗压之王：1 费能力，压力上限提高 2(3) 层；回合结束时每有 1 层压力获得 2(3) 点格挡。
/// 两段效果共用同一个 <c>Amount</c>，所以升级一次两边一起涨。
/// </summary>
[Pool(typeof(XueGodCardPool))]
public sealed class XueGodPressureMaster : CustomCardModel
{
    private decimal _amount = 2m;

    public XueGodPressureMaster() : base(1, CardType.Power, CardRarity.Rare, TargetType.Self)
    {
    }

    protected override void OnUpgrade() => _amount = 3m;

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<XueGodPressureMasterPower>(choiceContext, Owner.Creature, _amount, Owner.Creature, this, silent: false);
    }
}
