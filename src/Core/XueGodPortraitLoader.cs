using System;
using System.Collections.Concurrent;
using System.IO;
using System.Text;
using BaseLib.Abstracts;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Cards;

namespace XueGod.Core;

/// <summary>
/// 运行期自定义立绘/图标覆写加载器（ADR-0003）。
/// <para>
/// 支持三类资源的热覆写（无需重编译、无需重新打包 .pck）：
/// <list type="bullet">
/// <item>卡牌：<c>&lt;ModDir&gt;/custom_portraits/cards/&lt;CardTypeName&gt;.{png,jpg,jpeg,webp}</c>（自动居中裁切至 500×380，优先于 XueGod.pck 内置卡面）；</item>
/// <item>遗物：<c>&lt;ModDir&gt;/custom_portraits/relics/&lt;RelicTypeName&gt;.{png,jpg,jpeg,webp}</c>（自动居中裁切至 128×128 / 256×256）；</item>
/// <item>药水：<c>&lt;ModDir&gt;/custom_portraits/potions/&lt;PotionTypeName&gt;.{png,jpg,jpeg,webp}</c>（自动居中裁切至 128×128 / 256×256）。</item>
/// </list>
/// </para>
/// </summary>
public static class XueGodPortraitLoader
{
    private const int CardTargetWidth = 500;
    private const int CardTargetHeight = 380;
    private const int IconSmallSize = 128;
    private const int IconBigSize = 256;

    private static readonly string[] Extensions = [".png", ".jpg", ".jpeg", ".webp"];

    private static readonly string ModDir =
        Path.GetDirectoryName(typeof(XueGodPortraitLoader).Assembly.Location) ?? AppContext.BaseDirectory;

    private static readonly ConcurrentDictionary<string, Texture2D?> CustomCardCache = new(StringComparer.Ordinal);
    private static readonly ConcurrentDictionary<string, Texture2D?> PckCardCache = new(StringComparer.Ordinal);
    private static readonly ConcurrentDictionary<string, Texture2D?> CustomRelicCache = new(StringComparer.Ordinal);
    private static readonly ConcurrentDictionary<string, Texture2D?> CustomPotionCache = new(StringComparer.Ordinal);

    private static Texture2D? _transparentOutline;

    private static Texture2D GetTransparentOutline()
    {
        if (_transparentOutline != null)
        {
            return _transparentOutline;
        }

        var img = Image.CreateEmpty(IconSmallSize, IconSmallSize, false, Image.Format.Rgba8);
        img.Fill(new Color(0, 0, 0, 0));
        _transparentOutline = ImageTexture.CreateFromImage(img);
        return _transparentOutline;
    }

    private static bool IsXueGodModel(object model)
    {
        var ns = model.GetType().Namespace;
        return ns != null && ns.StartsWith("XueGod", StringComparison.Ordinal);
    }

    public static bool HasCardPortrait(CardModel card)
    {
        return ResolveCardPortrait(card, big: false) != null;
    }

    public static Texture2D? ResolveCardPortrait(CardModel card, bool big)
    {
        if (!IsXueGodModel(card))
        {
            return null;
        }

        string typeName = card.GetType().Name;

        // 1. 外部 custom_portraits/cards/<CardTypeName>.{png,jpg,jpeg,webp}
        var custom = CustomCardCache.GetOrAdd(
            typeName,
            key => LoadCustomTexture("cards", key, CardTargetWidth, CardTargetHeight));
        if (custom != null)
        {
            return custom;
        }

        // 2. 回退到 XueGod.pck 内置卡面
        string pckKey = (big ? "big:" : "small:") + typeName;
        return PckCardCache.GetOrAdd(pckKey, _ => LoadPckCardTexture(typeName, big));
    }

    public static Texture2D? ResolveRelicIcon(RelicModel relic, bool big)
    {
        if (!IsXueGodModel(relic))
        {
            return null;
        }

        string typeName = relic.GetType().Name;
        int size = big ? IconBigSize : IconSmallSize;
        string cacheKey = (big ? "big:" : "small:") + typeName;
        return CustomRelicCache.GetOrAdd(cacheKey, _ => LoadCustomTexture("relics", typeName, size, size));
    }

    public static Texture2D? ResolveRelicOutline(RelicModel relic)
    {
        return ResolveRelicIcon(relic, big: false) != null ? GetTransparentOutline() : null;
    }

    public static Texture2D? ResolvePotionImage(PotionModel potion, bool large)
    {
        if (!IsXueGodModel(potion))
        {
            return null;
        }

        string typeName = potion.GetType().Name;
        int size = large ? IconBigSize : IconSmallSize;
        string cacheKey = (large ? "large:" : "small:") + typeName;
        return CustomPotionCache.GetOrAdd(cacheKey, _ => LoadCustomTexture("potions", typeName, size, size));
    }

    public static Texture2D? ResolvePotionOutline(PotionModel potion)
    {
        return ResolvePotionImage(potion, large: false) != null ? GetTransparentOutline() : null;
    }

    private static Texture2D? LoadCustomTexture(string subFolder, string typeName, int targetW, int targetH)
    {
        string dir = Path.Combine(ModDir, "custom_portraits", subFolder);
        if (!Directory.Exists(dir))
        {
            return null;
        }

        foreach (string ext in Extensions)
        {
            string filePath = Path.Combine(dir, typeName + ext);
            if (!File.Exists(filePath))
            {
                continue;
            }

            try
            {
                var img = Image.LoadFromFile(filePath);
                if (img == null || img.IsEmpty())
                {
                    Log.Warn($"[XueGod] 自定义贴图加载为空: {filePath}");
                    return null;
                }

                var processed = CenterCropAndResize(img, targetW, targetH);
                var tex = ImageTexture.CreateFromImage(processed);
                Log.Info($"[XueGod] 已加载自定义贴图: {subFolder}/{typeName}{ext} ({targetW}x{targetH})");
                return tex;
            }
            catch (Exception ex)
            {
                Log.Warn($"[XueGod] 加载自定义贴图失败 ({filePath}): {ex.Message}");
                return null;
            }
        }

        return null;
    }

    private static Image CenterCropAndResize(Image source, int targetW, int targetH)
    {
        int w = source.GetWidth();
        int h = source.GetHeight();
        if (w <= 0 || h <= 0)
        {
            return source;
        }

        double targetRatio = (double)targetW / targetH;
        double srcRatio = (double)w / h;

        int cropW = w;
        int cropH = h;
        int offsetX = 0;
        int offsetY = 0;

        if (srcRatio > targetRatio)
        {
            cropW = Math.Max(1, (int)Math.Round(h * targetRatio));
            offsetX = (w - cropW) / 2;
        }
        else if (srcRatio < targetRatio)
        {
            cropH = Math.Max(1, (int)Math.Round(w / targetRatio));
            offsetY = (h - cropH) / 2;
        }

        Image result = (cropW != w || cropH != h)
            ? source.GetRegion(new Rect2I(offsetX, offsetY, cropW, cropH))
            : source;

        if (result.GetWidth() != targetW || result.GetHeight() != targetH)
        {
            result.Resize(targetW, targetH, Image.Interpolation.Lanczos);
        }

        return result;
    }

    private static Texture2D? LoadPckCardTexture(string typeName, bool big)
    {
        string snake = ToSnakeCase(typeName);
        string subDir = big ? "card_portraits/big" : "card_portraits";
        string resPath = $"res://XueGod/images/{subDir}/{snake}.png";

        if (!ResourceLoader.Exists(resPath))
        {
            return null;
        }

        return ResourceLoader.Load<Texture2D>(resPath);
    }

    private static string ToSnakeCase(string pascal)
    {
        var sb = new StringBuilder(pascal.Length + 8);
        for (int i = 0; i < pascal.Length; i++)
        {
            char c = pascal[i];
            if (char.IsUpper(c) && i > 0)
            {
                sb.Append('_');
            }
            sb.Append(char.ToLowerInvariant(c));
        }
        return sb.ToString();
    }
}

[HarmonyPatch(typeof(NCard), "UpdatePortrait")]
internal static class XueGodNCardUpdatePortraitPatch
{
    [HarmonyPriority(Priority.First)]
    private static bool Prefix(NCard __instance, TextureRect? ____portrait)
    {
        var model = __instance.Model;
        if (model == null)
        {
            return true;
        }

        var custom = XueGodPortraitLoader.ResolveCardPortrait(model, big: false);
        if (custom == null)
        {
            return true;
        }

        if (____portrait != null)
        {
            ____portrait.Texture = custom;
            ____portrait.Visible = true;
        }

        return false;
    }

    [HarmonyPriority(Priority.Last)]
    private static void Postfix(NCard __instance, TextureRect? ____portrait)
    {
        var model = __instance.Model;
        if (model == null || ____portrait == null)
        {
            return;
        }

        var custom = XueGodPortraitLoader.ResolveCardPortrait(model, big: false);
        if (custom != null)
        {
            ____portrait.Texture = custom;
            ____portrait.Visible = true;
        }
    }
}

[HarmonyPatch(typeof(CustomCardModel), nameof(CustomCardModel.CustomPortrait), MethodType.Getter)]
internal static class XueGodCustomCardPortraitPatch
{
    private static bool Prefix(CustomCardModel __instance, ref Texture2D? __result)
    {
        var custom = XueGodPortraitLoader.ResolveCardPortrait(__instance, big: false);
        if (custom != null)
        {
            __result = custom;
            return false;
        }
        return true;
    }
}

[HarmonyPatch(typeof(CardModel), nameof(CardModel.HasPortrait), MethodType.Getter)]
internal static class XueGodCardHasPortraitPatch
{
    private static bool Prefix(CardModel __instance, ref bool __result)
    {
        if (XueGodPortraitLoader.HasCardPortrait(__instance))
        {
            __result = true;
            return false;
        }
        return true;
    }
}

[HarmonyPatch(typeof(CardModel), nameof(CardModel.Portrait), MethodType.Getter)]
internal static class XueGodCardPortraitPatch
{
    private static bool Prefix(CardModel __instance, ref Texture2D? __result)
    {
        var custom = XueGodPortraitLoader.ResolveCardPortrait(__instance, big: false);
        if (custom != null)
        {
            __result = custom;
            return false;
        }
        return true;
    }
}

[HarmonyPatch(typeof(CardModel), nameof(CardModel.BigPortrait), MethodType.Getter)]
internal static class XueGodCardBigPortraitPatch
{
    private static bool Prefix(CardModel __instance, ref Texture2D? __result)
    {
        var custom = XueGodPortraitLoader.ResolveCardPortrait(__instance, big: true);
        if (custom != null)
        {
            __result = custom;
            return false;
        }
        return true;
    }
}

[HarmonyPatch(typeof(RelicModel), nameof(RelicModel.Icon), MethodType.Getter)]
internal static class XueGodRelicIconPatch
{
    private static bool Prefix(RelicModel __instance, ref Texture2D? __result)
    {
        var custom = XueGodPortraitLoader.ResolveRelicIcon(__instance, big: false);
        if (custom != null)
        {
            __result = custom;
            return false;
        }
        return true;
    }
}

[HarmonyPatch(typeof(RelicModel), nameof(RelicModel.BigIcon), MethodType.Getter)]
internal static class XueGodRelicBigIconPatch
{
    private static bool Prefix(RelicModel __instance, ref Texture2D? __result)
    {
        var custom = XueGodPortraitLoader.ResolveRelicIcon(__instance, big: true);
        if (custom != null)
        {
            __result = custom;
            return false;
        }
        return true;
    }
}

[HarmonyPatch(typeof(RelicModel), nameof(RelicModel.IconOutline), MethodType.Getter)]
internal static class XueGodRelicIconOutlinePatch
{
    private static bool Prefix(RelicModel __instance, ref Texture2D? __result)
    {
        var custom = XueGodPortraitLoader.ResolveRelicOutline(__instance);
        if (custom != null)
        {
            __result = custom;
            return false;
        }
        return true;
    }
}

[HarmonyPatch(typeof(PotionModel), nameof(PotionModel.Image), MethodType.Getter)]
internal static class XueGodPotionImagePatch
{
    private static bool Prefix(PotionModel __instance, ref Texture2D? __result)
    {
        var custom = XueGodPortraitLoader.ResolvePotionImage(__instance, large: false);
        if (custom != null)
        {
            __result = custom;
            return false;
        }
        return true;
    }
}

[HarmonyPatch(typeof(PotionModel), nameof(PotionModel.LargeImage), MethodType.Getter)]
internal static class XueGodPotionLargeImagePatch
{
    private static bool Prefix(PotionModel __instance, ref Texture2D? __result)
    {
        var custom = XueGodPortraitLoader.ResolvePotionImage(__instance, large: true);
        if (custom != null)
        {
            __result = custom;
            return false;
        }
        return true;
    }
}

[HarmonyPatch(typeof(PotionModel), nameof(PotionModel.Outline), MethodType.Getter)]
internal static class XueGodPotionOutlinePatch
{
    private static bool Prefix(PotionModel __instance, ref Texture2D? __result)
    {
        var custom = XueGodPortraitLoader.ResolvePotionOutline(__instance);
        if (custom != null)
        {
            __result = custom;
            return false;
        }
        return true;
    }
}
