using Moq;
using Seyal.Domain.Common;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Domain.Common;

public class FiscalPeriodTests
{
    [Theory, InlineData(3, 31, 2039), InlineData(4, 1, 2040)]
    public void CurrentIndianFiscalYear_UsesSuppliedClockAtAprilBoundary(int month, int day, int startYear)
    {
        var clock = new Mock<TimeProvider>();
        clock.Setup(c => c.GetUtcNow()).Returns(new DateTimeOffset(2040, month, day, 0, 0, 0, TimeSpan.Zero));

        var period = FiscalPeriod.CurrentIndianFiscalYear(clock.Object);

        period.StartDate.ShouldBe(new(startYear, 4, 1));
        period.EndDate.ShouldBe(new(startYear + 1, 3, 31));
    }
}