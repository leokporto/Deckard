using Deckard.Core.Alerts;
using Shouldly;

namespace Deckard.UnitTests.Alerts;

public class RenewalBandTests
{
    [Theory]
    [InlineData(61, null)]
    [InlineData(60, 60)]
    [InlineData(31, 60)]
    [InlineData(30, 30)]
    [InlineData(8, 30)]
    [InlineData(7, 7)]
    [InlineData(0, 7)]
    [InlineData(-3, 7)]
    public void Band_from_days_left(int daysLeft, int? band) => RenewalBand.For(daysLeft).ShouldBe(band);

    [Theory]
    [InlineData(60, AlertSeverity.Info)]
    [InlineData(30, AlertSeverity.Warning)]
    [InlineData(7, AlertSeverity.Critical)]
    public void Severity_grows_as_the_band_shrinks(int band, AlertSeverity severity) =>
        RenewalBand.Severity(band).ShouldBe(severity);
}
