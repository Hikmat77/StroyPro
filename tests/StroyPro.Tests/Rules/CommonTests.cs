using Npgsql;
using StroyPro.Application.Common;
using StroyPro.Infrastructure.Data;

namespace StroyPro.Tests.Rules;

public class CommonTests
{
    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 1)]
    [InlineData(20, 1)]
    [InlineData(21, 2)]
    public void Total_pages_are_rounded_up(int records, int pages) =>
        Assert.Equal(pages, PagedResponse<int>.Ok([], records, new PagedQuery()).TotalPages);

    [Fact]
    public void Railway_url_becomes_connection_string()
    {
        var parsed = new NpgsqlConnectionStringBuilder(
            ConnectionStrings.FromUrl("postgresql://shop:p%40ss%3Aword@db.internal:6000/stroy"));
        Assert.Equal(("db.internal", 6000, "stroy", "shop", "p@ss:word"),
            (parsed.Host, parsed.Port, parsed.Database, parsed.Username, parsed.Password));
    }
}
