using BaseLib.Abstracts;

namespace XueGod.Pools;

/// <summary>
/// 学神药水池。3 瓶专属药水（Common / Uncommon / Rare 各 1 瓶）在
/// <c>src/Potions/XueGodPotions.cs</c> 里用 <c>[Pool(typeof(XueGodPotionPool))]</c> 自动注册。
/// </summary>
public class XueGodPotionPool : CustomPotionPoolModel
{
}
