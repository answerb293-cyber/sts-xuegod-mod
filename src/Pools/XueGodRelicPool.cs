using BaseLib.Abstracts;

namespace XueGod.Pools;

/// <summary>
/// 学神遗物池。初始遗物「学霸笔记」走 <c>StartingRelics</c> 不标 <c>[Pool]</c>，
/// 其余 7 件（Common ×2 / Uncommon ×2 / Rare / Shop / Boss）都在 <c>src/Relics/XueGodRelics.cs</c> 里
/// 用 <c>[Pool(typeof(XueGodRelicPool))]</c> 自动注册。
/// </summary>
public class XueGodRelicPool : CustomRelicPoolModel
{
    public override string EnergyColorName => "xuegod";
}
