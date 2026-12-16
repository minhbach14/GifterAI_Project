using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Gifter.Mvc.Helpers;

public static class BlogSlugHelper
{
    public static string Generate(string text)
    {
        var normalized = text.ToLowerInvariant().Replace('đ', 'd')
            .Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder();
        foreach (var ch in normalized)
            if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark)
                builder.Append(ch);
        return Regex.Replace(builder.ToString(), "[^a-z0-9]+", "-").Trim('-');
    }
}
