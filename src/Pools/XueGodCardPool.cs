using BaseLib.Abstracts;
using Godot;

namespace XueGod.Pools;

/// <summary>
/// 学神卡池。加卡只需要在 <c>Cards/</c> 下新建类并标 <c>[Pool(typeof(XueGodCardPool))]</c>，
/// 这里不用动（BaseLib 会自己把同池的卡收进来）。
/// </summary>
public class XueGodCardPool : CustomCardPoolModel
{
    public override string Title => "学神";

    public override string EnergyColorName => "ironclad";

    public override string BigEnergyIconPath => "res://XueGod/images/charui/big_energy.png";

    public override string TextEnergyIconPath => "res://XueGod/images/charui/text_energy.png";

    public override bool IsColorless => false;

    // 卡组界面/奖励里本池卡框的底色：偏金黄，像奖状
    public override Color DeckEntryCardColor => new(0.93f, 0.76f, 0.45f);

    // 卡框着色（H/S/V），和 DeckEntryCardColor 保持一致
    public override float H => 0.11f;

    public override float S => 0.55f;

    public override float V => 0.92f;
}
