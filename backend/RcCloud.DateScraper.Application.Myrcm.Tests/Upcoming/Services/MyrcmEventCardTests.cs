using AngleSharp;
using AngleSharp.Dom;
using RcCloud.DateScraper.Application.Myrcm.Common.Domain;
using RcCloud.DateScraper.Application.Myrcm.Upcoming.Services.V2;

namespace RcCloud.DateScraper.Application.Myrcm.Tests.Upcoming.Services;

public class MyrcmEventCardTests
{
    private const string ValidCard = """
        <article class="event-card">
          <div class="date-box from"><span class="date-day">30</span><span class="date-month">Okt</span><span class="date-year">2026</span></div>
          <div class="date-box to"><span class="date-day">1</span><span class="date-month">Nov</span><span class="date-year">2026</span></div>
          <h3 class="event-title"> Fear Farm 9.0 </h3>
          <div class="event-meta"><a href="/de/organizers/38659">MCC Fellbach e.V.</a></div>
          <span class="badge country">DEU</span>
        </article>
        """;

    [Fact]
    public async Task Parse_WithValidCard_ReturnsCardWithAllProperties()
    {
        var result = MyrcmEventCard.Parse(await LoadCard(ValidCard));

        var card = Assert.IsType<MyrcmEventCard>(result.Value);
        Assert.Equal(new DateOnly(2026, 10, 30), card.DateStart);
        Assert.Equal(new DateOnly(2026, 11, 1), card.DateEnd);
        Assert.Equal("Fear Farm 9.0", card.Title);
        Assert.Equal("MCC Fellbach e.V.", card.ClubName);
        Assert.Equal(38659, card.ClubNumber);
        Assert.Equal("DEU", card.CountryCode);
        Assert.Equal(MyrcmCountryCode.Germany, card.Country);
    }

    [Fact]
    public async Task Parse_WithoutEndDate_UsesStartDate()
    {
        var html = ValidCard.Replace("""<div class="date-box to"><span class="date-day">1</span><span class="date-month">Nov</span><span class="date-year">2026</span></div>""", string.Empty);

        var result = MyrcmEventCard.Parse(await LoadCard(html));

        var card = Assert.IsType<MyrcmEventCard>(result.Value);
        Assert.Equal(card.DateStart, card.DateEnd);
    }

    [Theory]
    [InlineData("""<article class="event-card"><h3 class="event-title">No date</h3></article>""")]
    [InlineData("""<article class="event-card"><div class="date-box from"><span class="date-day">31</span><span class="date-month">Feb</span><span class="date-year">2026</span></div></article>""")]
    [InlineData("""<article class="event-card"><div class="date-box from"><span class="date-day">1</span><span class="date-month">Xyz</span><span class="date-year">2026</span></div></article>""")]
    public async Task Parse_WithoutValidStartDate_ReturnsError(string html)
    {
        var result = MyrcmEventCard.Parse(await LoadCard(html));

        var error = Assert.IsType<MyrcmEventCardError>(result.Value);
        Assert.Contains("start date", error.Reason);
    }

    [Fact]
    public async Task Parse_WithUnknownCountry_HasNoCountry()
    {
        var result = MyrcmEventCard.Parse(await LoadCard(ValidCard.Replace(">DEU<", ">BGR<")));

        var card = Assert.IsType<MyrcmEventCard>(result.Value);
        Assert.Equal("BGR", card.CountryCode);
        Assert.Null(card.Country);
    }

    private static async Task<IElement> LoadCard(string html)
    {
        var document = await BrowsingContext.New(Configuration.Default).OpenAsync(request => request.Content(html));
        return document.QuerySelector("article.event-card")!;
    }
}
