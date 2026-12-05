using System;
using System.Collections.Concurrent;
using System.IO;
using System.Text;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Models;

namespace XueGod.Core;

/// <summary>
/// 运行期自定义卡面覆写加载器（ADR-0003）。
/// <para>
/// 查找优先级：
/// 1. <c>&lt;ModDir&gt;/custom_portraits/cards/&lt;CardTypeName&gt;.{png,jpg,jpeg,webp}</c>（自动居中裁切至 500×380 并单次缓存）；
/// 2. <c>XueGod.pck</c> 中已打包的 M1 占位卡面（<c>res://XueGod/images/card_portraits/[big/]&lt;snake_name&gt;.png</c>）；
/// 3. 均不存在时保持原版默认结果，不报错。
/// </para>
/// </summary>
public static class XueGodPortraitLoader
{
    private const int TargetWidth = 500;
    private const int TargetHeight = 380;
    private static readonly string[] Extensions = [".png", ".jpg", ".jpeg", ".webp"];

    private static readonly string ModDir =
        Path.GetDirectoryName(typeof(XueGodPortraitLoader).Assembly.Location) ?? AppContext.BaseDirectory;

    private static readonly ConcurrentDictionary<string, Texture2D?> CustomCache = new(StringComparer.Ordinal);
    private static readonly ConcurrentDictionary<string, Texture2D?> PckCache = new(StringComparer.Ordinal);

    public static Texture2D? ResolveCardPortrait(CardModel card, bool big)
    {
        var type = card.GetType();
        if (type.Namespace == null || !type.Namespace.StartsWith("XueGod", StringComparison.Ordinal))
        {
            return null;
        }

        string typeName = type.Name;

        // 1. 外部 custom_portraits/cards/<CardTypeName>.{png,jpg,jpeg,webp}
        var custom = CustomCache.GetOrAdd(typeName, LoadCustomCardTexture);
        if (custom != null)
        {
            return custom;
        }

        // 2. 回退到 XueGod.pck 内置卡面
        string pckKey = (big ? "big:" : "small:") + typeName;
        return PckCache.GetOrAdd(pckKey, _ => LoadPckCardTexture(typeName, big));
    }

    private static Texture2D? LoadCustomCardTexture(string typeName)
    {
        string cardsDir = Path.Combine(ModDir, "custom_portraits", "cards");
        if (!Directory.Exists(cardsDir))
        {
            return null;
        }

        foreach (string ext in Extensions)
        {
            string filePath = Path.Combine(cardsDir, typeName + ext);
            if (!File.Exists(filePath))
            {
                continue;
            }

            try
            {
                var img = Image.LoadFromFile(filePath);
                if (img == null || img.IsEmpty())
                {
                    Log.Warn($"[XueGod] 自定义卡面加载为空: {filePath}");
                    return null;
                }

                var processed = CenterCropAndResize(img, TargetWidth, TargetHeight);
                var tex = ImageTexture.CreateFromImage(processed);
                Log.Info($"[XueGod] 已加载自定义卡面: {typeName}{ext}");
                return tex;
            }
            catch (Exception ex)
            {
                Log.Warn($"[XueGod] 加载自定义卡面失败 ({filePath}): {ex.Message}");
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

[HarmonyPatch(typeof(CardModel), nameof(CardModel.Portrait), MethodType.Getter)]
internal static class XueGodCardPortraitPatch
{
    private static void Postfix(CardModel __instance, ref Texture2D? __result)
    {
        var custom = XueGodPortraitLoader.ResolveCardPortrait(__instance, big: false);
        if (custom != null)
        {
            __result = custom;
        }
    }
}

[HarmonyPatch(typeof(CardModel), nameof(CardModel.BigPortrait), MethodType.Getter)]
internal static class XueGodCardBigPortraitPatch
{
    private static void Postfix(CardModel __instance, ref Texture2D? __result)
    {
        var custom = XueGodPortraitLoader.ResolveCardPortrait(__instance, big: true);
        if (custom != null)
        {
            __result = custom;
        }
    }
}
