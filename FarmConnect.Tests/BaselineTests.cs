using FarmConnect.Models;
using FarmConnect.Services;
using Xunit;

namespace FarmConnect.Tests;

public class BaselineTests
{
    private static readonly DateTime Today = new(2026, 11, 30);

    private static readonly Produce Tomato = new()
    {
        ProduceId = 1,
        Name = "Tomato",
        Emoji = "🍅"
    };

    private static IEnumerable<PriceHistoryView> Days(
        string market,
        int count,
        Func<int, decimal> price,
        string unit = "kg")
    {
        return Enumerable.Range(0, count).Select(ago => new PriceHistoryView
        {
            ProduceId = 1,
            ProduceName = "Tomato",
            MarketName = market,
            PriceDate = Today.AddDays(-ago),
            ModalPrice = price(ago),
            MinPrice = price(ago) - 1,
            MaxPrice = price(ago) + 1,
            Unit = unit,
            Source = "Test"
        });
    }

    private static LogisticsPartner Partner(string to, decimal rate)
    {
        return new LogisticsPartner
        {
            PartnerName = "P-" + to,
            PickupAreas = "Coimbatore",
            DeliveryAreas = to,
            CapacityKg = 1000,
            RatePerKg = rate,
            IsAvailable = true,
            Status = "Active"
        };
    }

    // TEST 1
    [Fact]
    public void Averages_use_the_last_7_and_30_days()
    {
        var result = MarketAnalyzer.Analyze(
            Tomato,
            Days("Erode", 30, ago => ago < 7 ? 30 : 20),
            Today);

        var market = Assert.Single(result.Markets);

        Assert.Equal(30m, market.Average7Days);
        Assert.Equal(22.33m, market.Average30Days);
        Assert.Equal("Increasing", market.Trend);
        Assert.Equal(50.0m, market.ChangePercent);
    }

    // TESTS 2–5
    [Theory]
    [InlineData(3.1, "Increasing")]
    [InlineData(3.0, "Stable")]
    [InlineData(-3.0, "Stable")]
    [InlineData(-3.1, "Decreasing")]
    public void Trend_threshold_is_three_percent(
        double change,
        string expected)
    {
        Assert.Equal(
            expected,
            MarketAnalyzer.TrendOf((decimal)change));
    }

    // TEST 6
    [Fact]
    public void Quintal_prices_are_converted_to_kg()
    {
        var result = MarketAnalyzer.Analyze(
            Tomato,
            Days("Salem", 7, _ => 2500, "quintal"),
            Today);

        Assert.Equal(25m, result.Markets[0].Average7Days);
    }

    // TEST 7
    [Fact]
    public void Invalid_rows_are_skipped_and_empty_data_gives_no_recommendation()
    {
        var invalidRows = Days("Erode", 3, _ => 0)
            .Concat(Days("Erode", 2, _ => 10, "bag"));

        var analysis = MarketAnalyzer.Analyze(
            Tomato,
            invalidRows,
            Today);

        Assert.Equal(5, analysis.SkippedRecords);

        Assert.Null(
            MarketAnalyzer.Recommend(
                analysis,
                100,
                "Coimbatore",
                new List<LogisticsPartner>()));
    }

    // TEST 8
    [Fact]
    public void Ranking_uses_money_left_after_transport_not_only_price()
    {
        var rows = Days("Erode", 30, _ => 28)
            .Concat(Days("Coimbatore", 30, _ => 26));

        var analysis = MarketAnalyzer.Analyze(Tomato, rows, Today);

        var recommendation = MarketAnalyzer.Recommend(
            analysis,
            100,
            "Coimbatore",
            new[]
            {
                Partner("Erode", 5),
                Partner("Coimbatore", 1)
            });

        Assert.Equal("Coimbatore", recommendation.Market);
        Assert.Equal(2600m, recommendation.GrossRevenue);
        Assert.Equal(2500m, recommendation.NetRevenue);
    }

    // TEST 9
    [Fact]
    public void Unknown_transport_is_not_treated_as_free()
    {
        var rows = Days("Erode", 30, _ => 40)
            .Concat(Days("Coimbatore", 30, _ => 26));

        var analysis = MarketAnalyzer.Analyze(Tomato, rows, Today);

        var recommendation = MarketAnalyzer.Recommend(
            analysis,
            100,
            "Coimbatore",
            new[]
            {
                Partner("Coimbatore", 1)
            });

        Assert.Equal("Coimbatore", recommendation.Market);

        Assert.Null(
            recommendation.Options.Single(
                option => option.Market == "Erode").NetRevenue);

        Assert.Contains(
            recommendation.Warnings,
            warning => warning.Contains("Erode"));
    }

    // TEST 10
    [Fact]
    public void Old_data_gives_low_confidence()
    {
        var analysis = MarketAnalyzer.Analyze(
            Tomato,
            Days("Erode", 30, _ => 20),
            Today.AddDays(20));

        var recommendation = MarketAnalyzer.Recommend(
            analysis,
            100,
            "Erode",
            new List<LogisticsPartner>());

        Assert.Equal("Low", recommendation.Confidence);
        Assert.Equal(
            "Check today's price first",
            recommendation.SellingWindow);
    }
}
