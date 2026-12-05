using BaseLib.Abstracts;
using Godot;
using MegaCrit.Sts2.Core.Entities.Characters;
using MegaCrit.Sts2.Core.Models;
using XueGod.Cards;
using XueGod.Pools;
using XueGod.Relics;

namespace XueGod.Character;

/// <summary>
/// 学神本体。数值（72 HP / 99 金币 / 3 能量）见 docs/m1-card-design.md §1。
/// 10 张初始牌组：打击 ×4、格挡 ×4、凶恶 ×1、压力着你 ×1。
/// </summary>
public class XueGodCharacter : PlaceholderCharacterModel
{
    public override int StartingHp => 72;

    public override int StartingGold => 99;

    public override CharacterGender Gender => CharacterGender.Neutral;

    // 名牌颜色：奖状金
    public override Color NameColor => new(0.93f, 0.76f, 0.45f);

    public override float AttackAnimDelay => 0.25f;

    public override float CastAnimDelay => 0.25f;

    public override CardPoolModel CardPool => ModelDb.CardPool<XueGodCardPool>();

    public override RelicPoolModel RelicPool => ModelDb.RelicPool<XueGodRelicPool>();

    public override PotionPoolModel PotionPool => ModelDb.PotionPool<XueGodPotionPool>();

    public override string CustomCharacterSelectBg => "res://XueGod/scenes/char_select_bg_xuegod.tscn";

    public override string CustomVisualPath => "res://XueGod/scenes/xuegod_visuals.tscn";

    public override string CustomMerchantAnimPath => "res://XueGod/scenes/xuegod_merchant.tscn";

    public override string CustomRestSiteAnimPath => "res://XueGod/scenes/xuegod_rest_site.tscn";

    public override string CustomCharacterSelectIconPath => "res://XueGod/images/charui/char_select_xuegod.png";

    public override string CustomCharacterSelectLockedIconPath => "res://XueGod/images/charui/char_select_xuegod_locked.png";

    public override string CustomIconTexturePath => "res://XueGod/images/charui/character_icon_xuegod.png";

    public override string CustomIconOutlineTexturePath => "res://XueGod/images/charui/character_icon_xuegod_outline.png";

    public override string CustomMapMarkerPath => "res://XueGod/images/charui/map_marker_xuegod.png";

    public override string CustomArmPointingTexturePath => "res://XueGod/images/character/hands/multiplayer_hand_xuegod_point.png";

    public override string CustomArmRockTexturePath => "res://XueGod/images/character/hands/multiplayer_hand_xuegod_rock.png";

    public override string CustomArmPaperTexturePath => "res://XueGod/images/character/hands/multiplayer_hand_xuegod_paper.png";

    public override string CustomArmScissorsTexturePath => "res://XueGod/images/character/hands/multiplayer_hand_xuegod_scissors.png";

    public override IEnumerable<CardModel> StartingDeck =>
    [
        ModelDb.Card<XueGodStrike>(),
        ModelDb.Card<XueGodStrike>(),
        ModelDb.Card<XueGodStrike>(),
        ModelDb.Card<XueGodStrike>(),
        ModelDb.Card<XueGodDefend>(),
        ModelDb.Card<XueGodDefend>(),
        ModelDb.Card<XueGodDefend>(),
        ModelDb.Card<XueGodDefend>(),
        ModelDb.Card<XueGodFierce>(),
        ModelDb.Card<XueGodPressure>(),
    ];

    public override IReadOnlyList<RelicModel> StartingRelics =>
    [
        ModelDb.Relic<TopStudentNotes>(),
    ];

    /// <summary>
    /// 攻击特效池。学神没有自己的 VFX 素材，这里复用本体自带的几支中性打击特效
    /// （铅笔戳 / 卷子砸 / 红笔划），避免缺素材直接空放。
    /// </summary>
    public override List<string> GetArchitectAttackVfx() =>
    [
        "vfx/vfx_attack_blunt",
        "vfx/vfx_heavy_blunt",
        "vfx/vfx_attack_slash",
    ];
}
