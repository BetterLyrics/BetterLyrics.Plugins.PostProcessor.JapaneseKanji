using System.Text;

namespace BetterLyrics.Plugins.PostProcessor.JapaneseKanji.Core;

internal static class JapaneseScript
{
    public static bool ContainsKana(string? text)
    {
        if (string.IsNullOrEmpty(text)) return false;

        foreach (var rune in text.EnumerateRunes())
        {
            if (rune.Value is 0x30FB or 0x30FC) continue;
            if (IsKana(rune.Value)) return true;
        }

        return false;
    }

    public static bool IsCjkIdeograph(char value)
    {
        return value is >= '\u3400' and <= '\u4DBF'
            or >= '\u4E00' and <= '\u9FFF'
            or >= '\uF900' and <= '\uFAFF';
    }

    public static bool IsJapaneseTag(string? tag)
    {
        return !string.IsNullOrEmpty(tag)
               && tag.StartsWith("ja", StringComparison.OrdinalIgnoreCase)
               && (tag.Length == 2 || tag[2] == '-');
    }

    public static bool IsChineseTag(string? tag)
    {
        if (string.IsNullOrEmpty(tag)) return false;

        var separator = tag.IndexOf('-');
        var language = separator < 0 ? tag : tag[..separator];
        return language.ToLowerInvariant() is "zh" or "cmn" or "yue" or "wuu" or "nan" or "hak" or "lzh";
    }

    private static bool IsKana(int value)
    {
        return value is >= 0x3040 and <= 0x309F
            or >= 0x30A0 and <= 0x30FF
            or >= 0x31F0 and <= 0x31FF
            or >= 0xFF66 and <= 0xFF9D
            or >= 0x1B000 and <= 0x1B16F;
    }
}
