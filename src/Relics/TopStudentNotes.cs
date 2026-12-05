using BaseLib.Abstracts;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.ValueProps;
using XueGod.Core;
using XueGod.Pools;

namespace XueGod.Relics;

/// <summary>
/// 初始遗物「学霸笔记」（TopStudentNotes）：
/// 每场战斗**首次**获得压力时，获得 5 点格挡并抽 1 张牌。
/// <para>
/// 触发器写在 <see cref="XueGodPressure"/> 里（压力只有那一个入口），
/// 这里保存「本场战斗用过了没」——用 <see cref="PlayerCombatState"/> 的引用判断，
/// 换一场战斗自然是新对象，不需要额外的开战钩子。
/// </para>
/// </summary>
[Pool(typeof(XueGodRelicPool))]
public class TopStudentNotes : CustomRelicModel
{
    /// <summary>首次获得压力时的格挡数。</summary>
    public const int BlockOnFirstPressure = 5;

    private PlayerCombatState? _usedFor;

    public override RelicRarity Rarity => RelicRarity.Starter;

    public override bool IsAllowedInShops => false;

    /// <summary>
    /// 尝试消费本场战斗的一次性效果；已经用过就返回 false。
    /// 只在 <c>PressureSystem.Gain</c> 里调用，且只对持有者本人生效。
    /// </summary>
    public async Task<bool> TryTriggerFirstPressure(PlayerChoiceContext? ctx, Player player)
    {
        if (player != Owner) return false;
        if (player.PlayerCombatState == null) return false;
        if (ReferenceEquals(_usedFor, player.PlayerCombatState)) return false;

        _usedFor = player.PlayerCombatState;

        await CreatureCmd.GainBlock(player.Creature, BlockOnFirstPressure, ValueProp.Unpowered, null);

        if (ctx != null)
        {
            await CardPileCmd.Draw(ctx, 1m, player);
        }

        return true;
    }
}
