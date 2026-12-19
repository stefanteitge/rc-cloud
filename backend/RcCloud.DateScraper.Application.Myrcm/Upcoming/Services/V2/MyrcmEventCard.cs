using System.Text.RegularExpressions;
using AngleSharp.Dom;
using RcCloud.DateScraper.Application.Myrcm.Common.Domain;
using RcCloud.DateScraper.Application.Myrcm.Upcoming.Domain;

namespace RcCloud.DateScraper.Application.Myrcm.Upcoming.Services.V2;

/// <summary>
/// Either a successfully parsed <see cref="MyrcmEventCard"/> or the reason why the card could not be parsed.
/// </summary>
public union MyrcmEventCardResult(MyrcmEventCard, MyrcmEventCardError);

/// <summary>
/// Why an <c>article.event-card</c> of the MyRCM upcoming list could not be parsed.
/// </summary>
public sealed record MyrcmEventCardError(string Reason);

/// <summary>
/// One <c>article.event-card</c> of the MyRCM upcoming list with typed access to its properties.
/// Create it with <see cref="Parse"/>.
/// </summary>
public sealed class MyrcmEventCard
{
    private static readonly Regex OrganizerId = new(@"/organizers/(\d+)", RegexOptions.Compiled);

    private static readonly Dictionary<string, int> Months = new(StringComparer.OrdinalIgnoreCase)
    {
        ["jan"] = 1, ["feb"] = 2, ["mär"] = 3, ["mrz"] = 3, ["mar"] = 3, ["apr"] = 4,
        ["mai"] = 5, ["may"] = 5, ["jun"] = 6, ["jul"] = 7, ["aug"] = 8, ["sep"] = 9,
        ["okt"] = 10, ["oct"] = 10, ["nov"] = 11, ["dez"] = 12, ["dec"] = 12,
    };

    private static readonly Dictionary<string, MyrcmCountryCode> Countries = new(StringComparer.OrdinalIgnoreCase)
    {
        ["DEU"] = MyrcmCountryCode.Germany,
        ["NLD"] = MyrcmCountryCode.Netherlands,
        ["BEL"] = MyrcmCountryCode.Belgium,
        ["LUX"] = MyrcmCountryCode.Luxembourg,
    };

    private MyrcmEventCard(
        DateOnly dateStart,
        DateOnly dateEnd,
        string title,
        string clubName,
        int clubNumber,
        string countryCode)
    {
        DateStart = dateStart;
        DateEnd = dateEnd;
        Title = title;
        ClubName = clubName;
        ClubNumber = clubNumber;
        CountryCode = countryCode;
    }

    public DateOnly DateStart { get; }

    /// <summary>Equals <see cref="DateStart"/> for single-day events.</summary>
    public DateOnly DateEnd { get; }

    /// <summary>Empty if the card has no title.</summary>
    public string Title { get; }

    /// <summary>Empty if the card links no organizer.</summary>
    public string ClubName { get; }

    /// <summary>MyRCM organizer id, 0 if unknown.</summary>
    public int ClubNumber { get; }

    /// <summary>Three-letter code of the country badge, e.g. <c>DEU</c>. Empty if missing.</summary>
    public string CountryCode { get; }

    /// <summary>The country, or <c>null</c> if it is none of the supported ones.</summary>
    public MyrcmCountryCode? Country => Countries.GetValueOrDefault(CountryCode);

    public static MyrcmEventCardResult Parse(IElement card)
    {
        var dateStart = ParseDateBox(card.QuerySelector(".date-box.from"));
        if (dateStart is null)
        {
            return new MyrcmEventCardError("Event card has no valid start date.");
        }

        var dateEnd = ParseDateBox(card.QuerySelector(".date-box.to")) ?? dateStart.Value;
        var organizer = card.QuerySelector(".event-meta a[href*='/organizers/']");

        return new MyrcmEventCard(
            dateStart.Value,
            dateEnd,
            card.QuerySelector(".event-title")?.TextContent.Trim() ?? string.Empty,
            organizer?.TextContent.Trim() ?? string.Empty,
            GetClubNumber(organizer),
            card.QuerySelector(".badge.country")?.TextContent.Trim() ?? string.Empty);
    }

    public MyrcmRace ToRace() => new(DateStart, DateEnd, Country, Title, ClubName, ClubNumber);

    private static DateOnly? ParseDateBox(IElement? dateBox)
    {
        if (dateBox is null)
        {
            return null;
        }

        var dayText = dateBox.QuerySelector(".date-day")?.TextContent.Trim();
        var monthText = dateBox.QuerySelector(".date-month")?.TextContent.Trim();
        var yearText = dateBox.QuerySelector(".date-year")?.TextContent.Trim();

        if (!int.TryParse(dayText, out var day)
            || !int.TryParse(yearText, out var year)
            || monthText is null
            || monthText.Length < 3
            || !Months.TryGetValue(monthText[..3], out var month))
        {
            return null;
        }

        try
        {
            return new DateOnly(year, month, day);
        }
        catch (ArgumentOutOfRangeException)
        {
            return null;
        }
    }

    private static int GetClubNumber(IElement? organizer)
    {
        var href = organizer?.GetAttribute("href");
        if (string.IsNullOrWhiteSpace(href))
        {
            return 0;
        }

        var match = OrganizerId.Match(href);
        return match.Success && int.TryParse(match.Groups[1].Value, out var number) ? number : 0;
    }
}
