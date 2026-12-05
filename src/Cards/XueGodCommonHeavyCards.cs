using BaseLib.Abstracts;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;
using XueGod.Core;
using XueGod.Pools;

namespace XueGod.Cards;

/// <summary>
/// 压轴大题（M2.5）：3 费，造成 26(34) 点伤害；甩锅——移除至多 2 层压力。
/// <para>
/// 定位：3 费重型核弹。用「压力着你」透支凑出来的费用砸下去，
/// 做完压轴题自然「如释重负」地清掉 2 层债，正常触发稳如老狗 / 奖学金等清压联动。
/// </para>
/// </summary>
[Pool(typeof(XueGodCardPool))]
public sealed class XueGodFinalQuestion : CustomCardModel
{
    private const int MaxRemovePressure = 2;

    public XueGodFinalQuestion() : base(3, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy)
    {
    }

    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(26m, ValueProp.Move)];

    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(8m);

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await XueGodCombat.Attack(this, choiceContext, cardPlay);

        // 甩锅：清压走统一入口，稳如老狗 / 奖学金的联动由 PressureSystem 负责派发。
        await PressureSystem.Lose(choiceContext, Owner, MaxRemovePressure, this);
    }
}

/// <summary>
/// 题海战术（M2.5）：X 费，消耗所有剩余能量，对所有敌人造成 5(8) 点伤害 X 次。
/// <para>
/// 定位：学神专属 X 费 AOE 清场。吃满「压力着你」「红牛灌顶」堆出来的高能量，
/// 配合「年级通告」的群体易伤可以一次性清场。
/// </para>
/// <para>
/// X 的取值：<c>cardPlay.Resources.EnergySpent</c>（出牌时实际支付的费用）。
/// 多段伤害统一走 <see cref="XueGodCombat.Attack"/>，所以「爆肝蓄力」的翻倍行为与
/// 夜跑 / 突击测验完全一致：整段一起翻倍、只消耗 1 层蓄力。
/// </para>
/// </summary>
[Pool(typeof(XueGodCardPool))]
public sealed class XueGodSeaOfQuestions : CustomCardModel
{
    public XueGodSeaOfQuestions() : base(0, CardType.Attack, CardRarity.Common, TargetType.AllEnemies)
    {
    }

    /// <summary>X 费：费用由出牌时消耗的全部能量决定。</summary>
    protected override bool HasEnergyCostX => true;

    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(5m, ValueProp.Move)];

    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(3m);

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        // X = 出牌时实际支付的能量；显式转 int 以兼容 int / decimal 两种签名。
        int hits = (int)cardPlay.Resources.EnergySpent;
        if (hits <= 0) return;

        await XueGodCombat.Attack(this, choiceContext, cardPlay, hits: hits);
    }
}
