using System.Text.RegularExpressions;
using AngleSharp.Dom;
using RcCloud.DateScraper.Application.Myrcm.Common.Domain;

namespace RcCloud.DateScraper.Application.Myrcm.Upcoming.Services.V2;

/// <summary>
/// The organizer link of an <c>article.event-card</c>, e.g. <c>&lt;a href="/de/organizers/38659"&gt;MCC Fellbach e.V.&lt;/a&gt;</c>.
/// Create it with <see cref="Parse"/>.
/// </summary>
public sealed class MyrcmEventCardOrganizer
{
    private static readonly Regex OrganizerId = new(@"/organizers/(\d+)", RegexOptions.Compiled);

    private MyrcmEventCardOrganizer(string name, MyrcmOrganizerNumber? number)
    {
        Name = name;
        Number = number;
    }

    public string Name { get; }

    /// <summary><c>null</c> if the link carries no numeric organizer id.</summary>
    public MyrcmOrganizerNumber? Number { get; }

    /// <summary>
    /// Reads the organizer link of the given card, or returns <c>null</c> if the card has none.
    /// </summary>
    public static MyrcmEventCardOrganizer? Parse(IElement card)
    {
        var link = card.QuerySelector(".event-meta a[href*='/organizers/']");
        if (link is null)
        {
            return null;
        }

        return new MyrcmEventCardOrganizer(link.TextContent.Trim(), ParseNumber(link.GetAttribute("href")));
    }

    private static MyrcmOrganizerNumber? ParseNumber(string? href)
    {
        if (string.IsNullOrWhiteSpace(href))
        {
            return null;
        }

        var match = OrganizerId.Match(href);
        return match.Success && int.TryParse(match.Groups[1].Value, out var number)
            ? new MyrcmOrganizerNumber(number)
            : null;
    }
}
