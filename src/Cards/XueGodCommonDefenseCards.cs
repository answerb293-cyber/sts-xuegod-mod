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
using XueGod.Powers;

namespace XueGod.Cards;

/// <summary>
/// 课桌挡板（M2.2）：0 费，获得 4(6) 点格挡；若你有压力，额外获得 3(4) 点格挡。
/// <para>
/// 定位：0 费应急护盾。专门解决「压力着你」透支后、下回合被扣能量导致手里缺费的挨打回合——
/// 不叠压力也不清压力，纯粹是一张随时能打的救命牌。
/// </para>
/// </summary>
[Pool(typeof(XueGodCardPool))]
public sealed class XueGodDeskShield : CustomCardModel
{
    private decimal _pressureBonus = 3m;

    public XueGodDeskShield() : base(0, CardType.Skill, CardRarity.Common, TargetType.Self)
    {
    }

    protected override IEnumerable<DynamicVar> CanonicalVars => [new BlockVar(4m, ValueProp.Move)];

    protected override void OnUpgrade()
    {
        DynamicVars.Block.UpgradeValueBy(2m);
        _pressureBonus = 4m;
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        decimal block = DynamicVars.Block.BaseValue;

        if (PressureSystem.Amount(Owner) > 0)
        {
            block += _pressureBonus;
        }

        // 合成一次结算：只触发一次「获得格挡」事件，也保证整段甲都吃敏捷（ValueProp.Move）。
        await CreatureCmd.GainBlock(Owner.Creature, block, ValueProp.Move, cardPlay);
    }
}

/// <summary>
/// 装病请假（M2.2）：1 费，获得 7(10) 点格挡，给予目标 1(2) 层虚弱。
/// <para>
/// 定位：无条件单防 + 虚弱减伤。学神前期缺一张稳定的单体虚弱防牌，
/// 面对一层高伤怪（尤其是多段攻击的精英）时，这张就是保命底线。
/// </para>
/// </summary>
[Pool(typeof(XueGodCardPool))]
public sealed class XueGodFakeSick : CustomCardModel
{
    private int _weak = 1;

    public XueGodFakeSick() : base(1, CardType.Skill, CardRarity.Common, TargetType.AnyEnemy)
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

        if (cardPlay.Target is not { } target) return;

        await PowerCmd.Apply<WeakPower>(choiceContext, target, _weak, Owner.Creature, this, silent: false);
    }
}

/// <summary>
/// 书山掩体（M2.2）：2 费，获得 14(18) 点格挡；
/// 下回合因压力失去的能量减少 1(2) 点（复用「免压」<see cref="XueGodPressureExemptPower"/>）。
/// <para>
/// 定位：2 费厚甲大盾。吃满「压力着你」多出来的能量扛下重击，同时用免压把下回合的费用保住，
/// 是「透支 → 挨打 → 还债」这个循环里最稳的一环。
/// </para>
/// </summary>
[Pool(typeof(XueGodCardPool))]
public sealed class XueGodTextbookFortress : CustomCardModel
{
    private decimal _exempt = 1m;

    public XueGodTextbookFortress() : base(2, CardType.Skill, CardRarity.Common, TargetType.Self)
    {
    }

    protected override IEnumerable<DynamicVar> CanonicalVars => [new BlockVar(14m, ValueProp.Move)];

    protected override void OnUpgrade()
    {
        DynamicVars.Block.UpgradeValueBy(4m);
        _exempt = 2m;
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
