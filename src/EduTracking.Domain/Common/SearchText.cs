using System.Text;

namespace EduTracking.Domain.Common;

/// <summary>
/// Folds text into the form used for name search, so the common ways of writing the same Arabic
/// name match: hamza forms of alef become ا, ى becomes ي, ة becomes ه, ؤ becomes و, ئ becomes ي,
/// diacritics and tatweel are dropped, Arabic-Indic digits become 0-9, Latin letters are lower-cased
/// and runs of spaces become one. "أحمد" and "احمد", or "فاطمة" and "فاطمه", fold to the same text.
/// </summary>
public static class SearchText
{
    public static string Normalize(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return "";
        }

        var result = new StringBuilder(text.Length);
        var pendingSpace = false;

        foreach (var c in text)
        {
            if (char.IsWhiteSpace(c))
            {
                pendingSpace = result.Length > 0;
                continue;
            }

            // Harakat, shadda, sukun, superscript alef and tatweel carry no letter.
            if (c is >= 'ً' and <= 'ٟ' or 'ٰ' or 'ـ')
            {
                continue;
            }

            if (pendingSpace)
            {
                result.Append(' ');
                pendingSpace = false;
            }

            result.Append(c switch
            {
                'أ' or 'إ' or 'آ' or 'ٱ' => 'ا',
                'ى' or 'ئ' => 'ي',
                'ة' => 'ه',
                'ؤ' => 'و',
                >= '٠' and <= '٩' => (char)('0' + (c - '٠')),
                >= '۰' and <= '۹' => (char)('0' + (c - '۰')),
                _ => char.ToLowerInvariant(c)
            });
        }

        return result.ToString();
    }
}
