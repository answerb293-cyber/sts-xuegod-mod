using System.Linq;
using BaseLib.Abstracts;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Saves.Runs;
using MegaCrit.Sts2.Core.ValueProps;
using XueGod.Core;
using XueGod.Pools;
using XueGod.Powers;

namespace XueGod.Cards;

// ───────────────────────── 一、战斗内成长终端 ─────────────────────────

/// <summary>
/// 错题滚雪球：1 费 · 罕见 · 攻击。基础 8 (10)。
/// 本场战斗中每抽到这张牌一次，这张牌本场伤害永久 +6 (10)。
/// 成长记在战斗克隆体自己的 DynamicVars 上——战斗结束克隆体销毁，所以不会漏到下一场。
/// </summary>
[Pool(typeof(XueGodCardPool))]
public sealed class XueGodWrongBookStrike : CustomCardModel
{
    private const decimal BaseDamage = 8m;
    private const decimal Growth = 6m;
    private const decimal GrowthUpgraded = 10m;

    public XueGodWrongBookStrike() : base(1, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy)
    {
    }

    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(BaseDamage, ValueProp.Move)];

    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(2m);

    /// <summary>抽到手就长——只认这一张实例，且必须挂在本人身上（联机安全）。</summary>
    public override async Task AfterCardDrawn(PlayerChoiceContext choiceContext, CardModel card, bool fromHandDraw)
    {
        if (!ReferenceEquals(card, this)) return;
        if (Owner == null || card.Owner != Owner) return;

        DynamicVars.Damage.BaseValue += IsUpgraded ? GrowthUpgraded : Growth;
        await Task.CompletedTask;
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await XueGodCombat.Attack(this, choiceContext, cardPlay);
    }
}

/// <summary>
/// 连环压轴：0 费 · 罕见 · 攻击。基础 4 (6)。
/// 打出后，本场战斗中你所有「连环压轴」的伤害提高 2 (3)；打出时若身上有压力，额外 +1。
/// 加成按 PlayerCombatState 记账，跨战自动清零、联机互不干扰。
/// </summary>
[Pool(typeof(XueGodCardPool))]
public sealed class XueGodQuestionChain : CustomCardModel
{
    private const decimal BaseDamage = 4m;
    private const decimal BaseDamageUpgraded = 6m;

    public XueGodQuestionChain() : base(0, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy)
    {
    }

    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(BaseDamage, ValueProp.Move)];

    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(2m);

    private decimal DamageWithoutBonus => IsUpgraded ? BaseDamageUpgraded : BaseDamage;

    /// <summary>抽到手时把本场累计加成补到牌面上，免得打出去才发现数字没跟上。</summary>
    public override async Task AfterCardDrawn(PlayerChoiceContext choiceContext, CardModel card, bool fromHandDraw)
    {
        if (card is not XueGodQuestionChain chain) return;
        if (Owner == null || chain.Owner != Owner) return;

        chain.DynamicVars.Damage.BaseValue =
            chain.DamageWithoutBonus + XueGodCombatCounters.GetQuestionChainBonus(Owner);
        await Task.CompletedTask;
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        int bonus = XueGodCombatCounters.GetQuestionChainBonus(Owner);
        decimal damage = DamageWithoutBonus + bonus;

        await XueGodCombat.Attack(this, choiceContext, cardPlay, damage);

        // 打出时身上有压力，这一脚踹得更重：加成额外 +1。
        int increase = IsUpgraded ? 3 : 2;
        if (PressureSystem.Amount(Owner) > 0) increase += 1;

        XueGodCombatCounters.AddQuestionChainBonus(Owner, increase);
        SyncHandPrice(Owner, XueGodCombatCounters.GetQuestionChainBonus(Owner));
    }

    /// <summary>把本场累计加成同步到手牌里所有「连环压轴」上。</summary>
    private static void SyncHandPrice(Player player, int bonus)
    {
        var hand = player.PlayerCombatState?.Hand;
        if (hand == null) return;

        foreach (var c in hand.Cards)
        {
            if (c is XueGodQuestionChain chain && chain.Owner == player)
            {
                chain.DynamicVars.Damage.BaseValue = chain.DamageWithoutBonus + bonus;
            }
        }
    }
}

/// <summary>
/// 考场开悟：2 费 · 稀有 · 攻击。基础 12 (16)。
/// 本场战斗中你每累计流转 1 层压力（获得，或主动甩掉；还债自动扣的不算），本牌额外造成 2 (3) 点伤害。
/// 牌面显示的伤害就是「当前总伤」：压力一变，<see cref="PressureSystem"/> 会回调 <see cref="RefreshDamage"/> 刷新手牌。
/// </summary>
[Pool(typeof(XueGodCardPool))]
public sealed class XueGodMentalStorm : CustomCardModel
{
    private const decimal BaseDamage = 12m;
    private const decimal PerFlow = 2m;
    private const decimal PerFlowUpgraded = 3m;

    public XueGodMentalStorm() : base(2, CardType.Attack, CardRarity.Rare, TargetType.AnyEnemy)
    {
    }

    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(BaseDamage, ValueProp.Move)];

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(4m);
        UpdateDamage();
    }

    private decimal DamageWithoutBonus => IsUpgraded ? 16m : BaseDamage;

    private decimal PerFlowValue => IsUpgraded ? PerFlowUpgraded : PerFlow;

    private void UpdateDamage()
    {
        if (Owner == null) return;
        DynamicVars.Damage.BaseValue = DamageWithoutBonus + PerFlowValue * PressureSystem.FlowTotal(Owner);
    }

    /// <summary>压力流转后刷新手牌里的「考场开悟」，让牌面数字跟上。</summary>
    public static void RefreshDamage(Player player)
    {
        var hand = player.PlayerCombatState?.Hand;
        if (hand == null) return;

        foreach (var c in hand.Cards)
        {
            if (c is XueGodMentalStorm storm && storm.Owner == player)
            {
                storm.UpdateDamage();
            }
        }
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        UpdateDamage();
        await XueGodCombat.Attack(this, choiceContext, cardPlay);
    }
}

// ─────────────────────── 二、战斗外永久成长终端 ───────────────────────

/// <summary>
/// 真题汇编：1 费 · 稀有 · 攻击 · 消耗。基础 14 (16)。
/// 若斩杀非爪牙敌人，本局游戏中这张牌（含主牌组本体）基础伤害永久 +4 (6)。
/// 成长写在 [SavedProperty] 字段上——战斗克隆体与其 DeckVersion 同步加，存档也跟着走。
/// </summary>
[Pool(typeof(XueGodCardPool))]
public sealed class XueGodPastPaperArchive : CustomCardModel
{
    private const decimal BaseDamage = 14m;

    /// <summary>本局游戏累计的永久伤害加成（随存档持久化；[SavedProperty] 只认属性，不能打在字段上）。</summary>
    [SavedProperty] public int PermanentDamage { get; set; }

    public XueGodPastPaperArchive() : base(1, CardType.Attack, CardRarity.Rare, TargetType.AnyEnemy)
    {
    }

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    private int TotalBonus => Math.Max(PermanentDamage, DeckVersion is XueGodPastPaperArchive deck ? deck.PermanentDamage : 0);


    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(BaseDamage + TotalBonus, ValueProp.Move)];

    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(2m);

    /// <summary>
    /// [SavedProperty] 是在构造之后才填的，所以读档时 CanonicalVars 看到的加成是 0；
    /// 抽到手时补一次差额，牌面才不会显示成白板。
    /// </summary>
    public override async Task AfterCardDrawn(PlayerChoiceContext choiceContext, CardModel card, bool fromHandDraw)
    {
        if (!ReferenceEquals(card, this)) return;
        if (Owner == null || card.Owner != Owner) return;
        SyncBonus();
        await Task.CompletedTask;
    }

    /// <summary>按「基础 + 升级 + 永久加成」重算绝对值，重复调用无副作用。</summary>
    private void SyncBonus()
    {
        DynamicVars.Damage.BaseValue = (IsUpgraded ? BaseDamage + 2m : BaseDamage) + TotalBonus;
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        SyncBonus();
        var target = cardPlay.Target;
        bool wasAlive = target is { CurrentHp: > 0 };

        await XueGodCombat.Attack(this, choiceContext, cardPlay);

        if (!wasAlive || target == null) return;
        if (target.CurrentHp > 0) return;          // 没斩杀
        if (target.HasPower<MinionPower>()) return; // 爪牙不算真题

        Grow(IsUpgraded ? 6 : 4);
    }

    private void Grow(int amount)
    {
        PermanentDamage += amount;
        DynamicVars.Damage.BaseValue += amount;

        if (DeckVersion is XueGodPastPaperArchive deck && !ReferenceEquals(deck, this))
        {
            deck.PermanentDamage += amount;
            deck.DynamicVars.Damage.BaseValue += amount;
        }
    }
}

/// <summary>
/// 传家笔记：1 费 · 稀有 · 技能 · 自选 · 消耗。基础格挡 4 (5)。
/// 每次打出，本局游戏中这张牌（含主牌组本体）基础格挡永久 +3 (4)；打出时若拥有压力，改为 +4 (5)。
/// </summary>
[Pool(typeof(XueGodCardPool))]
public sealed class XueGodNotesArchive : CustomCardModel
{
    private const decimal BaseBlock = 4m;

    /// <summary>本局游戏累计的永久格挡加成（随存档持久化；[SavedProperty] 只认属性）。</summary>
    [SavedProperty] public int PermanentBlock { get; set; }


    public XueGodNotesArchive() : base(1, CardType.Skill, CardRarity.Rare, TargetType.Self)
    {
    }

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    private int TotalBonus => Math.Max(PermanentBlock, DeckVersion is XueGodNotesArchive deck ? deck.PermanentBlock : 0);

    protected override IEnumerable<DynamicVar> CanonicalVars => [new BlockVar(BaseBlock + TotalBonus, ValueProp.Move)];

    protected override void OnUpgrade() => DynamicVars.Block.UpgradeValueBy(1m);

    /// <summary>[SavedProperty] 在构造之后才填，抽到手时补一次差额（同「真题汇编」）。</summary>
    public override async Task AfterCardDrawn(PlayerChoiceContext choiceContext, CardModel card, bool fromHandDraw)
    {
        if (!ReferenceEquals(card, this)) return;
        if (Owner == null || card.Owner != Owner) return;
        SyncBonus();
        await Task.CompletedTask;
    }

    /// <summary>按「基础 + 升级 + 永久加成」重算绝对值，重复调用无副作用。</summary>
    private void SyncBonus()
    {
        DynamicVars.Block.BaseValue = (IsUpgraded ? BaseBlock + 1m : BaseBlock) + TotalBonus;
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        SyncBonus();
        await CommonActions.CardBlock(this, cardPlay);

        int growth = PressureSystem.Amount(Owner) > 0
            ? (IsUpgraded ? 5 : 4)
            : (IsUpgraded ? 4 : 3);

        Grow(growth);
    }

    private void Grow(int amount)
    {
        PermanentBlock += amount;
        DynamicVars.Block.BaseValue += amount;

        if (DeckVersion is XueGodNotesArchive deck && !ReferenceEquals(deck, this))
        {
            deck.PermanentBlock += amount;
            deck.DynamicVars.Block.BaseValue += amount;
        }
    }
}

/// <summary>
/// 无限刷题：2 费 · 罕见 · 攻击。基础 14，可不限次升级。
/// 第 n 次升级 +（3 + n）点：14 → 18 → 23 → 29 → ……（每级增幅 4、5、6……）。
/// </summary>
[Pool(typeof(XueGodCardPool))]
public sealed class XueGodExtraPractice : CustomCardModel
{
    /// <summary>无限升级的上限。取 999 级足够一局打出，同时避免预览/显示溢出。</summary>
    public const int UpgradeCap = 999;

    public XueGodExtraPractice() : base(2, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy)
    {
    }

    public override int MaxUpgradeLevel => UpgradeCap;

    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(DamageAt(CurrentUpgradeLevel), ValueProp.Move)];

    protected override void OnUpgrade() => DynamicVars.Damage.BaseValue = DamageAt(CurrentUpgradeLevel);

    /// <summary>14 + Σ(3 + k)（k = 1..n）= 14 + 3n + n(n+1)/2。</summary>
    private static decimal DamageAt(int level)
    {
        if (level <= 0) return 14m;
        return 14m + 3m * level + level * (level + 1) / 2m;
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await XueGodCombat.Attack(this, choiceContext, cardPlay);
    }
}

// ─────────────────────── 三、无限流拼图（3 张 + 1 能力） ───────────────────────

/// <summary>
/// 心流状态：1 (0) 费 · 罕见 · 能力。
/// 每当压力从 0 变成 &gt;0，抽 2 张（每层能力再抽 2 张）。
/// </summary>
[Pool(typeof(XueGodCardPool))]
public sealed class XueGodFlowState : CustomCardModel
{
    public XueGodFlowState() : base(1, CardType.Power, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override void OnUpgrade() => EnergyCost.UpgradeBy(-1);

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<XueGodFlowStatePower>(
            choiceContext,
            Owner.Creature,
            1,
            Owner.Creature,
            this,
            silent: false);
    }
}

/// <summary>
/// 速览考点：1 费 · 罕见 · 攻击。造成 6 (9) 点伤害。
/// 若目标当前拥有[gold]易伤[/gold]，获得 1 点能量并抽 1 张牌。
/// </summary>
[Pool(typeof(XueGodCardPool))]
public sealed class XueGodQuickReview : CustomCardModel
{
    private const decimal BaseDamage = 6m;

    public XueGodQuickReview() : base(1, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy)
    {
    }

    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(BaseDamage, ValueProp.Move)];

    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(3m);

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var target = cardPlay.Target;

        await XueGodCombat.Attack(this, choiceContext, cardPlay);

        if (target == null || target.CurrentHp <= 0) return;
        if (!target.HasPower<VulnerablePower>()) return;

        await PlayerCmd.GainEnergy(1m, Owner);
        await CardPileCmd.Draw(choiceContext, 1m, Owner);
    }
}

/// <summary>
/// 撕卷子：1 (0) 费 · 罕见 · 技能 · 自选。
/// 选择并消耗手牌中 1 张牌（升级后至多 2 张），每成功消耗 1 张，获得 5 点[gold]格挡[/gold]并抽 1 张牌。
/// </summary>
[Pool(typeof(XueGodCardPool))]
public sealed class XueGodTearPaper : CustomCardModel
{
    private const decimal BlockPerCard = 5m;
    private const int BasePicks = 1;
    private const int UpgradedPicks = 2;

    public XueGodTearPaper() : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override IEnumerable<DynamicVar> CanonicalVars => [new BlockVar(BlockPerCard, ValueProp.Move)];

    protected override void OnUpgrade() => EnergyCost.UpgradeBy(-1);

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        int picks = IsUpgraded ? UpgradedPicks : BasePicks;

        var prefs = new CardSelectorPrefs(CardSelectorPrefs.ExhaustSelectionPrompt, 1, picks)
        {
            Cancelable = true,
        };

        var chosen = await CardSelectCmd.FromHand(choiceContext, Owner, prefs, _ => true, this);
        var picked = chosen?.ToList() ?? [];
        if (picked.Count == 0) return;

        foreach (var card in picked)
        {
            if (card == null) continue;
            var result = await CardCmd.Exhaust(choiceContext, card, false, false);
            if (result == null) continue; // 没进消耗堆，说明这张没被消耗

            await CreatureCmd.GainBlock(Owner.Creature, BlockPerCard, ValueProp.Move, cardPlay);
            await CardPileCmd.Draw(choiceContext, 1m, Owner);
        }
    }
}
