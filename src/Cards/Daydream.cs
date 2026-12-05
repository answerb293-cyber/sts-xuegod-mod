using BaseLib.Abstracts;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.ValueProps;
using XueGod.Core;
using XueGod.Pools;

namespace XueGod.Cards;

/// <summary>
/// 走神（Daydream）：1 费 · 保留 · 消耗的状态牌，由「破防」塞进手牌。
/// 回合结束还留在手里就失去 3 点生命——所以破防的当回合必须想办法把它打掉。
/// </summary>
[Pool(typeof(XueGodCardPool))]
public sealed class Daydream : CustomCardModel
{
    public Daydream() : base(1, CardType.Status, CardRarity.Status, TargetType.Self)
    {
    }

    public override IEnumerable<CardKeyword> CanonicalKeywords =>
    [
        CardKeyword.Retain,
        CardKeyword.Exhaust,
    ];

    protected override async Task OnTurnEndInHand(PlayerChoiceContext choiceContext)
    {
        if (Pile?.Type != PileType.Hand) return;
        if (Owner == null) return;

        // sts2 没有 CreatureCmd.LoseHp；「失去生命」用 Unblockable 的伤害走，
        // 既不穿格挡也不吃力量/易伤，语义上等于掉血。
        await CreatureCmd.Damage(
            choiceContext,
            Owner.Creature,
            PressureSystem.DaydreamHpLoss,
            ValueProp.Unblockable,
            Owner.Creature);
    }
}
