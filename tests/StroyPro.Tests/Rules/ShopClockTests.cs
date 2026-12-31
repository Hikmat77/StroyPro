using StroyPro.Domain.Rules;

namespace StroyPro.Tests.Rules;

public class ShopClockTests
{
    private static readonly DateTime Now = new(2027, 1, 4, 10, 0, 0, DateTimeKind.Utc);

    [Theory]
    [InlineData("2027-01-03T18:30:00Z", "2027-01-03")] // 23:30 по Душанбе
    [InlineData("2027-01-03T18:59:59Z", "2027-01-03")]
    [InlineData("2027-01-03T19:00:00Z", "2027-01-04")] // ровно полночь
    [InlineData("2027-01-03T19:30:00Z", "2027-01-04")] // 00:30 по Душанбе
    public void Shop_date_changes_at_local_midnight(string utc, string expected) =>
        Assert.Equal(DateOnly.Parse(expected), ShopClock.ShopDate(DateTimeOffset.Parse(utc).UtcDateTime));

    [Fact]
    public void Day_start_is_the_first_moment_of_the_day()
    {
        var day = new DateOnly(2027, 1, 4);
        var start = ShopClock.DayStartUtc(day);
        Assert.Equal(DateTimeKind.Utc, start.Kind);
        Assert.Equal(day, ShopClock.ShopDate(start));
        Assert.Equal(day.AddDays(-1), ShopClock.ShopDate(start.AddTicks(-1)));
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(4, true)]        // часы телефона спешат на 4 минуты
    [InlineData(6, false)]
    [InlineData(-60 * 24 * 6, true)]
    [InlineData(-60 * 24 * 8, false)]
    public void Device_time_is_accepted_only_when_plausible(int minutes, bool accepted)
    {
        var device = Now.AddMinutes(minutes);
        Assert.Equal(accepted ? device : Now, ShopClock.ResolveCreatedAt(new DateTimeOffset(device), Now));
    }

    [Fact]
    public void Device_time_with_local_offset_is_converted_to_utc()
    {
        var device = new DateTimeOffset(2027, 1, 4, 0, 30, 0, TimeSpan.FromHours(5));
        var utc = ShopClock.ResolveCreatedAt(device, Now);
        Assert.Equal(new DateTime(2027, 1, 3, 19, 30, 0, DateTimeKind.Utc), utc);
        Assert.Equal(new DateOnly(2027, 1, 4), ShopClock.ShopDate(utc));
    }

    [Fact]
    public void Missing_device_time_means_server_time() => Assert.Equal(Now, ShopClock.ResolveCreatedAt(null, Now));
}
