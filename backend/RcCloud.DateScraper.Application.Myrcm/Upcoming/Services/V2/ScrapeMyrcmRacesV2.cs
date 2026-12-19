using AngleSharp;
using Microsoft.Extensions.Logging;
using RcCloud.DateScraper.Application.Myrcm.Common.Domain;
using RcCloud.DateScraper.Application.Myrcm.Upcoming.Domain;
using RcCloud.DateScraper.Domain.Races;
using RcCloud.DateScraper.Domain.Regions;
using RcCloud.DateScraper.Domain.Series;

namespace RcCloud.DateScraper.Application.Myrcm.Upcoming.Services.V2;

public class ScrapeMyrcmRacesV2(
    IDownloadMyrcmPages downloadPages,
    IGuessClub guessClub,
    IGuessSeriesFromTitle guessSeriesFromTitle,
    IGuessIfItIsTraining guessIfItIsTraining,
    ILogger<ScrapeMyrcmRacesV2> logger) : IScrapeMyrcmRaces
{
    // Safety net in case the paging info stops advancing; the live site has ~20 pages of 25 events.
    private const int MaxPages = 200;

    public async Task<List<RaceMeeting>> Scrape(MyrcmCountryCode[] countries)
    {
        var filter = new DownloadFilter(countries);
        var meetings = new List<RaceMeeting>();

        for (var pageIndex = 0; pageIndex < MaxPages; pageIndex++)
        {
            var page = MyrcmUpcomingPage.Parse(await downloadPages.Download(filter, pageIndex));
            var cards = await ParseCards(page.Html);
            meetings.AddRange(ToMeetings(cards, countries));

            if (page.IsLastPage || cards.Count == 0)
            {
                break;
            }
        }

        if (meetings.Count == 0)
        {
            logger.LogWarning("Myrcm V2 scraping found no upcoming races for the requested countries.");
        }

        return meetings;
    }

    /// <summary>
    /// Scrapes a single JSON page as returned by <see cref="DownloadMyrcmPagesV2"/>.
    /// </summary>
    public async Task<IEnumerable<RaceMeeting>> Scrape(string json, MyrcmCountryCode[] countries)
    {
        var page = MyrcmUpcomingPage.Parse(json);
        return ToMeetings(await ParseCards(page.Html), countries);
    }

    internal static async Task<List<MyrcmRace>> ParseCards(string html)
    {
        var document = await BrowsingContext.New(Configuration.Default).OpenAsync(request => request.Content(html));
        var races = new List<MyrcmRace>();

        foreach (var element in document.QuerySelectorAll("article.event-card"))
        {
            switch (MyrcmEventCard.Parse(element))
            {
                case MyrcmEventCard card:
                    races.Add(card.ToRace());
                    break;
                case MyrcmEventCardError:
                    break;
            }
        }

        return races;
    }

    private List<RaceMeeting> ToMeetings(IEnumerable<MyrcmRace> races, MyrcmCountryCode[] countries)
    {
        var meetings = new List<RaceMeeting>();

        foreach (var race in races)
        {
            if (race.Country is null || !countries.Any(candidate => candidate.Code == race.Country.Code))
            {
                continue;
            }

            if (string.IsNullOrWhiteSpace(race.Title) || string.IsNullOrWhiteSpace(race.Club) || guessIfItIsTraining.IsTraining(race.Title))
            {
                continue;
            }

            var countryCode = GetCountryCode(race.Country);
            var club = guessClub.Guess(race.Club, race.ClubNumber ?? 0, countryCode);
            var regions = new List<RegionReference>();
            if (club.Region is not null)
            {
                regions.Add(club.Region);
            }

            regions.Add(new RegionReference(countryCode));

            meetings.Add(new RaceMeeting(
                guessSeriesFromTitle.Guess(race.Title),
                SeasonReference.Current,
                race.DateEnd,
                club.Name,
                countryCode,
                race.Title,
                regions.ToArray(),
                club,
                "Myrcm"));
        }

        return meetings;
    }

    private static string GetCountryCode(MyrcmCountryCode country)
    {
        return country.Code switch
        {
            3 => "de",
            5 => "lux",
            8 => "be",
            9 => "nl",
            _ => string.Empty,
        };
    }
}
