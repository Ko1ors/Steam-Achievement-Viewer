using System.Xml;
using Sav.Common.Services;
using Sav.Infrastructure.Entities;
using Xunit;

namespace Sav.Tests;

public class GlobalRatesTests
{
    [Theory]
    [InlineData("")]
    [InlineData("<error/>")]
    [InlineData("<achievements/>")]
    [InlineData("<achievements><achievement><name>A</name><percent>bad</percent></achievement></achievements>")]
    public void MissingRatesPreserveSavedValuesAndLeaveNewRatesUnknown(string xml)
    {
        var response = new XmlDocument();
        if (xml.Length > 0)
            response.LoadXml(xml);
        var known = new AchievementEntity { Apiname = "A" };
        var added = new AchievementEntity { Apiname = "B" };

        AchievementsWorkerService.ApplyGlobalRates(response, new[] { known, added },
            new[] { new AchievementEntity { Apiname = "A", Percent = 42 } });

        Assert.Equal(42f, known.Percent);
        Assert.Equal(-1f, added.Percent);
    }

    [Fact]
    public void PartialResponseAcceptsZeroAndMatchesNamesIgnoringCase()
    {
        var response = new XmlDocument();
        response.LoadXml("<response><achievements><achievement><name>a</name><percent>0</percent></achievement></achievements></response>");
        var first = new AchievementEntity { Apiname = "A", Percent = 10 };
        var second = new AchievementEntity { Apiname = "B" };

        AchievementsWorkerService.ApplyGlobalRates(response, new[] { first, second },
            new[] { new AchievementEntity { Apiname = "B", Percent = 12.5f } });

        Assert.Equal(0f, first.Percent);
        Assert.Equal(12.5f, second.Percent);
    }
}
