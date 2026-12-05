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

namespace XueGod.Cards;

/// <summary>
/// 红笔批改（M2.3）：1 费，造成 8(10) 点伤害，给予目标 1(2) 层易伤。
/// <para>
/// 定位：普通卡池里第一张「攻击 + 易伤」的单体牌。
/// 它既是前期可直接抓的输出，又能顺手喂给「突击测验」（易伤过牌）和「五三砸脸」（易伤叠甲），
/// 把易伤从「需要专门带一张凶恶」变成「打伤害顺带铺场」。
/// </para>
/// </summary>
[Pool(typeof(XueGodCardPool))]
public sealed class XueGodRedPenMark : CustomCardModel
{
    private int _vulnerable = 1;

    public XueGodRedPenMark() : base(1, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy)
    {
    }

    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(8m, ValueProp.Move)];

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(2m);
        _vulnerable = 2;
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await XueGodCombat.Attack(this, choiceContext, cardPlay);

        if (cardPlay.Target is not { } target) return;

        await PowerCmd.Apply<VulnerablePower>(choiceContext, target, _vulnerable, Owner.Creature, this, silent: false);
    }
}

/// <summary>
/// 点名抽背（M2.3）：1 费，造成 7(9) 点伤害，给予目标 1(2) 层虚弱；
/// 若你当前拥有压力，获得 3(4) 点格挡。
/// <para>
/// 定位：攻守兼备的过渡牌。前期需要的是「打得动 + 少挨打」，
/// 这张牌同时给虚弱减伤和（抗压时的）小额格挡，正好补上普通卡池里「攻击 + 虚弱」的空缺。
/// </para>
/// </summary>
[Pool(typeof(XueGodCardPool))]
public sealed class XueGodColdCall : CustomCardModel
{
    private decimal _pressureBlock = 3m;
    private int _weak = 1;

    public XueGodColdCall() : base(1, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy)
    {
    }

    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(7m, ValueProp.Move)];

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(2m);
        _pressureBlock = 4m;
        _weak = 2;
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await XueGodCombat.Attack(this, choiceContext, cardPlay);

        if (cardPlay.Target is { } target)
        {
            await PowerCmd.Apply<WeakPower>(choiceContext, target, _weak, Owner.Creature, this, silent: false);
        }

        if (PressureSystem.Amount(Owner) > 0)
        {
            await CreatureCmd.GainBlock(Owner.Creature, _pressureBlock, ValueProp.Move, cardPlay);
        }
    }
}

/// <summary>
/// 年级通告（M2.3）：1 费，获得 5(8) 点格挡，给予所有敌人 1(2) 层易伤。
/// <para>
/// 定位：补齐学神缺失的「格挡 + 群体易伤」。
/// 多怪战里它几乎等于给全场的「都怪钿哥」「高考终局」提前上了一个乘区，
/// 同时又不耽误当回合的防御节奏。
/// </para>
/// </summary>
[Pool(typeof(XueGodCardPool))]
public sealed class XueGodGradeNotice : CustomCardModel
{
    private int _vulnerable = 1;

    public XueGodGradeNotice() : base(1, CardType.Skill, CardRarity.Common, TargetType.AllEnemies)
    {
    }

    protected override IEnumerable<DynamicVar> CanonicalVars => [new BlockVar(5m, ValueProp.Move)];

    protected override void OnUpgrade()
    {
        DynamicVars.Block.UpgradeValueBy(3m);
        _vulnerable = 2;
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CommonActions.CardBlock(this, cardPlay);

        foreach (var enemy in this.GetTargets())
        {
            await PowerCmd.Apply<VulnerablePower>(choiceContext, enemy, _vulnerable, Owner.Creature, this, silent: true);
        }
    }
}
