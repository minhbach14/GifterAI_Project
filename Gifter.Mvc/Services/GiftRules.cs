using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Gifter.Mvc.Models;

namespace Gifter.Mvc.Services;

internal static partial class GiftRules
{
    public static readonly IReadOnlyDictionary<string, string> Recipients = new Dictionary<string, string>
    {
        ["mom"] = "mẹ", ["dad"] = "bố", ["partner"] = "người thương",
        ["friend"] = "người bạn", ["colleague"] = "đồng nghiệp", ["sibling"] = "anh / chị / em",
        ["other"] = "người đặc biệt"
    };

    public static readonly IReadOnlyDictionary<string, string> Occasions = new Dictionary<string, string>
    {
        ["just-because"] = "Chỉ vì muốn tặng", ["birthday"] = "Sinh nhật",
        ["anniversary"] = "Kỷ niệm", ["thanks"] = "Lời cảm ơn", ["graduation"] = "Tốt nghiệp",
        ["holiday"] = "Lễ / Tết"
    };

    public static readonly IReadOnlyDictionary<string, string> Interests = new Dictionary<string, string>
    {
        ["relaxation"] = "Thư giãn", ["cooking"] = "Trà & bếp", ["gardening"] = "Làm vườn",
        ["reading"] = "Đọc & viết", ["travel"] = "Di chuyển", ["music"] = "Âm nhạc",
        ["creative"] = "Sáng tạo", ["home"] = "Chăm chút nhà"
    };

    public static readonly IReadOnlyDictionary<string, Budget> Budgets = new Dictionary<string, Budget>
    {
        ["any"] = new(0, null), ["under300"] = new(0, 299999), ["300-500"] = new(300000, 500000),
        ["500-1000"] = new(500000, 1000000), ["over1000"] = new(1000001, null)
    };

    public static readonly IReadOnlyDictionary<string, string> Ages = new Dictionary<string, string>
    {
        ["under18"] = "Dưới 18 tuổi", ["18-25"] = "18–25 tuổi", ["26-35"] = "26–35 tuổi",
        ["36-50"] = "36–50 tuổi", ["51+"] = "Trên 50 tuổi"
    };

    private static readonly IReadOnlyDictionary<string, string> RecipientWords = new Dictionary<string, string>
    {
        ["mom"] = "me|mom|mother|mum", ["dad"] = "bo|ba|dad|father|cha",
        ["partner"] = "nguoi yeu|vo|chong|ban doi|girlfriend|boyfriend|wife|husband",
        ["colleague"] = "dong nghiep|colleague|coworker",
        ["sibling"] = "chi gai|anh trai|em gai|em trai", ["friend"] = "ban than|ban be|friend|cho ban|tang ban"
    };

    private static readonly IReadOnlyDictionary<string, string> OccasionWords = new Dictionary<string, string>
    {
        ["birthday"] = "sinh nhat|birthday", ["anniversary"] = "ky niem|anniversary",
        ["graduation"] = "tot nghiep|graduation", ["thanks"] = "cam on|thank",
        ["holiday"] = "tet|christmas|giang sinh", ["just-because"] = "khong co dip|chi vi muon tang"
    };

    private static readonly IReadOnlyDictionary<string, string> InterestWords = new Dictionary<string, string>
    {
        ["relaxation"] = "thu gian|relax|relaxing|chill|yen tinh|nen thom",
        ["cooking"] = "nau an|cooking|bep|tra|tea|ca phe|coffee",
        ["gardening"] = "lam vuon|garden|gardening|cay canh|trong cay|cay xanh",
        ["reading"] = "doc sach|reading|cuon sach|viet nhat ky|viet lach|nhat ky|book|books",
        ["travel"] = "du lich|travel|the thao|gym|di lam|van dong",
        ["music"] = "am nhac|nhac|music|tai nghe",
        ["creative"] = "sang tao|creative|ve|hoi hoa|thu cong|handmade",
        ["home"] = "o nha|home|trang tri|decor"
    };

    public static GiftProfile Baseline(UserInput input, GiftProfile? previous)
    {
        var guide = input.Mode == "guide" ? input.Guide : null;
        var text = SearchText(input);
        var explicitRecipient = guide?.Recipient ?? Find(RecipientWords, text);
        var context = guide is null && (explicitRecipient is null || explicitRecipient == previous?.Recipient)
            ? previous : null;
        var recipient = explicitRecipient ?? context?.Recipient ?? "other";
        var age = AgePattern().Match(text);
        var interests = InterestWords.Where(entry => Has(text, entry.Value)).Select(entry => entry.Key);
        var detectedInterests = interests.Concat(context?.Interests ?? []).Distinct().ToArray();

        return new GiftProfile(
            recipient,
            context?.RecipientLabel ?? Recipients[recipient],
            !string.IsNullOrEmpty(guide?.Age) ? Ages[guide.Age] : age.Success ? age.Groups[1].Value + " tuổi" : context?.Age,
            guide?.Occasion ?? Find(OccasionWords, text) ?? context?.Occasion ?? "just-because",
            ExplicitBudget(input) ?? context?.Budget ?? Budgets["any"],
            detectedInterests);
    }

    public static Budget? ExplicitBudget(UserInput input)
    {
        if (input.Mode == "guide" && input.Guide?.Budget is { } selected && selected != "any")
            return Budgets[selected];

        var text = SearchText(input);
        var range = MoneyRange().Match(text);
        if (range.Success &&
            Amount(range.Groups["start"].Value, Or(range.Groups["unit1"].Value, range.Groups["unit2"].Value)) is { } min &&
            Amount(range.Groups["end"].Value, range.Groups["unit2"].Value) is { } max && min <= max)
        {
            return new(min, max);
        }

        var match = MoneyAmount().Match(text);
        if (match.Success && Amount(match.Groups["amount"].Value, match.Groups["unit"].Value) is { } amount)
        {
            return match.Groups["limit"].Value switch
            {
                "tren" or "hon" => new(amount + 1, null),
                "tu" or "toi thieu" or "it nhat" => new(amount, null),
                "duoi" => new(0, Math.Max(0, amount - 1)),
                _ => new(0, amount)
            };
        }

        return Has(text, "ngan sach linh hoat|khong gioi han ngan sach|khong gioi han gia") ? Budgets["any"] : null;
    }

    private static string SearchText(UserInput input) =>
        Normalize(input.Mode == "guide" ? input.Guide?.Details : input.Prompt);

    private static string Or(string value, string fallback) => value.Length == 0 ? fallback : value;

    private static int? Amount(string value, string unit)
    {
        var multiplier = unit switch
        {
            "trieu" or "tr" or "million" => 1000000,
            "nghin" or "ngan" or "k" => 1000,
            _ => 1
        };
        var number = multiplier == 1 ? value.Replace(".", "").Replace(",", "") : value.Replace(',', '.');
        if (!decimal.TryParse(number, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var parsed)
            || parsed <= 0 || parsed * multiplier > 1000000000)
            return null;

        return (int)Math.Round(parsed * multiplier);
    }

    private static string? Find(IReadOnlyDictionary<string, string> words, string text) =>
        words.FirstOrDefault(entry => Has(text, entry.Value)).Key;

    private static bool Has(string text, string words) =>
        Regex.IsMatch(text, $@"(?<![a-z0-9])(?:{words})(?![a-z0-9])", RegexOptions.CultureInvariant);

    internal static string Normalize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return "";

        var decomposed = value.ToLowerInvariant().Replace('đ', 'd').Normalize(NormalizationForm.FormD);
        return new string(decomposed.Where(ch => CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark).ToArray());
    }

    private const string Number = @"\d+(?:[.,]\d+)*";
    private const string Unit = "trieu|million|nghin|ngan|dong|vnd|tr|k|d";

    [GeneratedRegex(@$"(?<![a-z0-9])(?<start>{Number})\s*(?<unit1>{Unit})?\s*(?:[-–—]|den|toi)\s*(?<end>{Number})\s*(?<unit2>{Unit})(?![a-z0-9])")]
    private static partial Regex MoneyRange();

    [GeneratedRegex(@$"(?<![a-z0-9])(?:(?<limit>toi da|toi thieu|it nhat|duoi|tren|hon|tu)\s+)?(?<amount>{Number})\s*(?<unit>{Unit})(?![a-z0-9])")]
    private static partial Regex MoneyAmount();

    [GeneratedRegex(@"\b(\d{1,3})\s*(?:tuoi|years? old)\b")]
    private static partial Regex AgePattern();
}
