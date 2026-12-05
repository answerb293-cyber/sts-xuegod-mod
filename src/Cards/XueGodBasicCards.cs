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

/// <summary>鸟喷：1 费，造成 6(9) 点伤害。初始牌组 ×4。</summary>
[Pool(typeof(XueGodCardPool))]
public sealed class XueGodStrike : CustomCardModel
{
    public XueGodStrike() : base(1, CardType.Attack, CardRarity.Basic, TargetType.AnyEnemy)
    {
    }

    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(6m, ValueProp.Move)];

    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(3m);

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await XueGodCombat.Attack(this, choiceContext, cardPlay);
    }
}

/// <summary>格挡：1 费，获得 5(8) 点格挡。初始牌组 ×4。</summary>
[Pool(typeof(XueGodCardPool))]
public sealed class XueGodDefend : CustomCardModel
{
    public XueGodDefend() : base(1, CardType.Skill, CardRarity.Basic, TargetType.Self)
    {
    }

    protected override IEnumerable<DynamicVar> CanonicalVars => [new BlockVar(5m, ValueProp.Move)];

    protected override void OnUpgrade() => DynamicVars.Block.UpgradeValueBy(3m);

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CommonActions.CardBlock(this, cardPlay);
    }
}

/// <summary>凶恶：1(0) 费，给予目标 2 层易伤。升级只降费，不叠层。</summary>
[Pool(typeof(XueGodCardPool))]
public sealed class XueGodFierce : CustomCardModel
{
    private const int VulnerableStacks = 2;

    public XueGodFierce() : base(1, CardType.Skill, CardRarity.Basic, TargetType.AnyEnemy)
    {
    }

    protected override void OnUpgrade() => EnergyCost.UpgradeBy(-1);

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Target is not { } target) return;

        await PowerCmd.Apply<VulnerablePower>(
            choiceContext,
            target,
            VulnerableStacks,
            Owner.Creature,
            this,
            silent: false);
    }
}

/// <summary>
/// 压力着你：1 费，透支——获得 2(3) 点能量并累积 2 层压力。
/// 破防期间不再吃透支收益（拿不到那笔能量）。
/// </summary>
[Pool(typeof(XueGodCardPool))]
public sealed class XueGodPressure : CustomCardModel
{
    public const int PressureStacks = 2;

    public XueGodPressure() : base(1, CardType.Skill, CardRarity.Basic, TargetType.Self)
    {
    }

    protected override IEnumerable<DynamicVar> CanonicalVars => [new EnergyVar(2)];

    protected override void OnUpgrade() => DynamicVars.Energy.UpgradeValueBy(1m);

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (PressureSystem.IsMeltdown(Owner)) return;

        await PlayerCmd.GainEnergy(DynamicVars.Energy.BaseValue, Owner);
        await PressureSystem.Gain(choiceContext, Owner, PressureStacks, this);
    }
}
