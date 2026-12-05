using HarmonyLib;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Modding;

namespace XueGod;

/// <summary>
/// Mod 入口。标了 <see cref="ModInitializerAttribute"/> 之后，游戏加载本程序集会调用 <see cref="Init"/>。
/// BaseLib 会在 <c>ModelDb.Init</c> 时扫描所有实现了 <c>ICustomModel</c> 的类型，
/// 这里额外注册自定义卡面加载补丁（ADR-0003）。
/// </summary>
[ModInitializer(nameof(Init))]
public static class XueGodModEntry
{
    public static void Init()
    {
        new Harmony("XueGod.CustomPortraits").PatchAll(typeof(XueGodModEntry).Assembly);
        Log.Info("[XueGod] 学神 Mod 已加载：压力透支机制 + 85 张牌（84 可收集 + 走神）+ 18 个能力 + 8 件遗物 + 3 瓶药水（已启用 custom_portraits 覆写）。");
    }
}
