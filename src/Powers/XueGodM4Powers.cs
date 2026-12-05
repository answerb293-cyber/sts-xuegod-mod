using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models.Powers;

namespace XueGod.Powers;

/// <summary>
/// 心流状态（M4）：每当你从「0 层压力」变成「&gt;0 层压力」，抽 2 张牌（每层能力再抽 2 张）。
/// 只在 0 → &gt;0 时触发，所以「有压力时继续加压」不会自套娃式刷牌。
/// </summary>
public sealed class XueGodFlowStatePower : CustomPowerModel
{
    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Counter;

    /// <summary>
    /// 由 <see cref="Core.PressureSystem"/> 在压力「0 -&gt; &gt;0」那一刻调用。
    /// <paramref name="player"/> 必须是本能力的持有者本人（联机安全）。
    /// </summary>
    public async Task OnPressureEntered(PlayerChoiceContext? choiceContext, Player player)
    {
        if (choiceContext == null) return;
        if (player != Owner.Player) return;

        int draw = 2 * (int)Amount;
        if (draw <= 0) return;

        Flash();
        await CardPileCmd.Draw(choiceContext, draw, player);
    }
}
