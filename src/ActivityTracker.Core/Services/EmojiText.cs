using System.Globalization;

namespace ActivityTracker.Core.Services;

/// <summary>An icon typed from the phone keyboard (any emoji): one symbol, the last one typed.</summary>
public static class EmojiText
{
    /// <summary>
    /// The last symbol (grapheme, so a flag or a family emoji counts as one) of <paramref name="text"/>, or "" when it
    /// is empty: typing a new emoji into an icon slot replaces the old one.
    /// </summary>
    public static string LastSymbol(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return "";
        }

        var trimmed = text.Trim();
        var last = "";
        var symbols = StringInfo.GetTextElementEnumerator(trimmed);
        while (symbols.MoveNext())
        {
            if (!string.IsNullOrWhiteSpace(symbols.GetTextElement()))
            {
                last = symbols.GetTextElement();
            }
        }

        return last;
    }
}
