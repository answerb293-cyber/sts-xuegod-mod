using System.Runtime.CompilerServices;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using XueGod.Cards;
using XueGod.Powers;
using XueGod.Relics;

namespace XueGod.Core;

/// <summary>
/// 压力系统的唯一入口（文件按机制命名；卡牌 <c>XueGodPressure</c> 是「压力着你」）。
/// 所有增减压都走这里，保证：
/// <list type="bullet">
/// <item>层数永远不超过上限（默认 6），到顶立刻破防；</item>
/// <item>每次增减都会通知「学霸笔记 / 老师红笔 / 枸杞保温杯 / 修正带 / 稳如老狗 / 通宵自习 / 奖学金」；</item>
/// <item>全部效果只作用于传入的 <c>player</c>，联机时不会串到队友身上。</item>
/// </list>
/// </summary>
public static class PressureSystem
{
    /// <summary>压力上限基准值（GLOSSARY: 压力上限 / Pressure Cap）。</summary>
    public const int BaseCap = 6;

    /// <summary>破防时附加的易伤层数。</summary>
    public const int MeltdownVulnerable = 1;

    /// <summary>一张「走神」在手中过夜损失的生命。</summary>
    public const int DaydreamHpLoss = 3;

    /// <summary>本场压力流转计数（M4）。按 PlayerCombatState 记账：换战斗自动清零，联机各记各的。</summary>
    private static readonly ConditionalWeakTable<PlayerCombatState, StrongBox<int>> FlowByCombat = new();

    /// <summary>
    /// 本场战斗中累计「流转」过的压力层数：获得 + 主动清除（甩锅）。
    /// 下回合自动扣能还债（<c>fromDebtSettlement</c>）不算，它不是玩家干的。
    /// </summary>
    public static int FlowTotal(Player player)
    {
        var pcs = player.PlayerCombatState;
        return pcs == null ? 0 : FlowByCombat.GetOrCreateValue(pcs).Value;
    }

    /// <summary>记账并顺手刷新牌面上的「考场开悟」总伤。</summary>
    private static void AddFlow(Player player, int amount)
    {
        if (amount <= 0) return;
        var pcs = player.PlayerCombatState;
        if (pcs == null) return;

        FlowByCombat.GetOrCreateValue(pcs).Value += amount;
        XueGodMentalStorm.RefreshDamage(player);
    }

    public static int Cap(Player player)
    {
        // 抗压之王、时间管理大师、修正带都抬高上限，三者累加。
        var master = player.Creature.GetPower<XueGodPressureMasterPower>();
        var timeManagement = player.Creature.GetPower<XueGodTimeManagementPower>();
        int relicBonus = player.GetRelic<XueGodCorrectionTape>() != null ? XueGodCorrectionTape.CapIncrease : 0;
        return BaseCap + (master?.Amount ?? 0) + (timeManagement?.Amount ?? 0) + relicBonus;
    }

    public static int Amount(Player player) => player.Creature.GetPower<XueGodPressurePower>()?.Amount ?? 0;

    public static bool IsMeltdown(Player player) => player.Creature.HasPower<XueGodMeltdownPower>();

    /// <summary>学神形态：压力不再扣能量。</summary>
    public static bool HasForm(Player player) => player.Creature.HasPower<XueGodFormPower>();

    /// <summary>获得压力（透支的欠条）。破防期间不再累积，达到上限时触发破防。</summary>
    public static async Task<int> Gain(PlayerChoiceContext? ctx, Player player, int amount, CardModel? source, bool silent = false)
    {
        if (amount <= 0) return 0;
        if (IsMeltdown(player)) return 0;

        int room = Math.Max(0, Cap(player) - Amount(player));
        if (room <= 0)
        {
            await TriggerMeltdown(ctx, player, source);
            return 0;
        }

        int before = Amount(player);
        int gained = Math.Min(amount, room);
        await PowerCmd.Apply<XueGodPressurePower>(ctx, player.Creature, gained, player.Creature, source, silent);
        await AfterChanged(ctx, player, gained);
        AddFlow(player, gained);

        // 心流状态：只在「0 -> >0」这一个瞬间触发，有压力时继续加压不抽牌。
        if (before == 0
            && Amount(player) > 0
            && player.Creature.GetPower<XueGodFlowStatePower>() is { } flowState)
        {
            await flowState.OnPressureEntered(ctx, player);
        }

        if (Amount(player) >= Cap(player))
        {
            await TriggerMeltdown(ctx, player, source);
        }

        return gained;
    }

    /// <summary>
    /// 移除至多 <paramref name="amount"/> 层压力（甩锅），返回实际移除层数。
    /// <paramref name="fromDebtSettlement"/> 为 <c>true</c> 表示这是「下回合自动扣能还债」，
    /// 不算主动甩锅，不会触发「甩锅大师」。
    /// </summary>
    public static async Task<int> Lose(PlayerChoiceContext? ctx, Player player, int amount, CardModel? source, bool fromDebtSettlement = false)
    {
        if (amount <= 0) return 0;

        var power = player.Creature.GetPower<XueGodPressurePower>();
        if (power == null || power.Amount <= 0) return 0;

        int removed = Math.Min(power.Amount, amount);
        await SetStacks(power, power.Amount - removed);
        await AfterChanged(ctx, player, -removed, fromDebtSettlement);
        if (!fromDebtSettlement) AddFlow(player, removed);
        return removed;
    }

    /// <summary>移除全部压力，返回移除层数。</summary>
    public static Task<int> Clear(PlayerChoiceContext? ctx, Player player, CardModel? source, bool fromDebtSettlement = false)
        => Lose(ctx, player, Amount(player), source, fromDebtSettlement);

    /// <summary>破防：1 层易伤 + 塞一张「走神」进手牌，本回合禁透支。</summary>
    public static async Task TriggerMeltdown(PlayerChoiceContext? ctx, Player player, CardModel? source)
    {
        if (IsMeltdown(player)) return;

        await PowerCmd.Apply<XueGodMeltdownPower>(ctx, player.Creature, 1, player.Creature, source, silent: false);
        await PowerCmd.Apply<VulnerablePower>(ctx, player.Creature, MeltdownVulnerable, player.Creature, source);

        if (player.Creature.CombatState is { } combat)
        {
            var daydream = combat.CreateCard<Daydream>(player);
            await CardPileCmd.AddGeneratedCardToCombat(daydream, PileType.Hand, player, CardPilePosition.Top);
        }

        // 三好学生奖状：每场战斗首次破防的奖励，破防本身照常结算。
        if (player.GetRelic<XueGodClassBadge>() is { } badge)
        {
            await badge.TryTriggerFirstMeltdown(ctx, player);
        }
    }

    /// <summary>层数变化后的连锁反应（学霸笔记 / 稳如老狗 / 通宵自习 / 奖学金 / 甩锅大师）。</summary>
    private static async Task AfterChanged(PlayerChoiceContext? ctx, Player player, int delta, bool fromDebtSettlement = false)
    {
        if (delta > 0 && player.GetRelic<TopStudentNotes>() is { } notes)
        {
            await notes.TryTriggerFirstPressure(ctx, player);
        }

        if (player.Creature.GetPower<XueGodSteadyNervesPower>() is { Amount: > 0 } nerves)
        {
            await CreatureCmd.GainBlock(player.Creature, nerves.Amount, ValueProp.Unpowered, null);
        }

        if (delta > 0
            && ctx != null
            && player.Creature.GetPower<XueGodCramSessionPower>() is { } cram
            && cram.TryConsumeCharge())
        {
            await CardPileCmd.Draw(ctx, 1m, player);
        }

        if (delta < 0
            && player.Creature.GetPower<XueGodScholarshipPower>() is { } scholarship
            && scholarship.TryConsumeCharge())
        {
            await PlayerCmd.GainEnergy(1m, player);
        }

        // 甩锅大师：只有主动清压才算「甩锅」，下回合自动扣能还债不算。
        if (delta < 0
            && !fromDebtSettlement
            && ctx != null
            && player.Creature.GetPower<XueGodBlameArtPower>() is { } blameArt)
        {
            await blameArt.OnPressureLost(ctx, player, -delta);
        }

        // 时间管理大师：每回合首次主动清压，抽 2 + 回 1 费（内部自带每回合 1 次的上限）。
        if (delta < 0
            && !fromDebtSettlement
            && ctx != null
            && player.Creature.GetPower<XueGodTimeManagementPower>() is { } timeManagement)
        {
            await timeManagement.OnFirstPressureRemoved(ctx, player);
        }

        // 遗物段：与能力一样只认「主动」清压，自动还债不算。
        if (delta > 0 && player.GetRelic<XueGodRedPen>() is { } redPen)
        {
            await redPen.TryTriggerFirstPressure(ctx, player);
        }

        if (delta < 0 && !fromDebtSettlement)
        {
            if (player.GetRelic<XueGodThermos>() is { } thermos)
            {
                await thermos.TryTriggerFirstRemoval(player);
            }

            if (player.GetRelic<XueGodCorrectionTape>() is { } correctionTape)
            {
                await correctionTape.TryTriggerFirstRemovalThisTurn(ctx, player);
            }
        }
    }

    private static async Task SetStacks(XueGodPressurePower power, int stacks)
    {
        if (stacks <= 0)
        {
            await PowerCmd.Remove(power);
            return;
        }

        power.SetAmount(stacks, silent: false);
    }
}
