using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Quartz;
using StroyPro.Infrastructure.Data;
using StroyPro.Infrastructure.Jobs;
using StroyPro.Tests.Support;
using StroyPro.WebApi;

namespace StroyPro.Tests.Api;

/// <summary>Задачи запускает настоящий Quartz внутри настоящего приложения.</summary>
public class JobsTests
{
    [Fact]
    public async Task Quartz_runs_the_nightly_job_with_real_services()
    {
        var database = await TestDatabase.CreateAsync();
        await using (var app = ApiApp.Build([], builder =>
                     {
                         builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
                         {
                             ["ConnectionStrings:DefaultConnection"] = TestDatabase.ConnectionFor(database),
                             ["Jwt:Key"] = new string('k', 40)
                         });
                         builder.WebHost.UseUrls("http://127.0.0.1:0");
                         builder.Logging.ClearProviders();
                     }))
        {
            await app.StartAsync();
            var scheduler = await app.Services.GetRequiredService<ISchedulerFactory>().GetScheduler();
            foreach (var job in new[] { nameof(NightlyReportJob), nameof(LowStockJob), nameof(DebtDueJob) })
                Assert.True(await scheduler.Exists(new JobKey(job)), job);
            await scheduler.TriggerJob(new JobKey(nameof(NightlyReportJob)));

            var days = 0;
            for (var i = 0; i < 100 && days < 60; i++)
            {
                await Task.Delay(100);
                await using var scope = app.Services.CreateAsyncScope();
                days = await scope.ServiceProvider.GetRequiredService<AppDbContext>().DailySummaries.CountAsync();
            }
            Assert.Equal(60, days);
        }
        await TestDatabase.DropAsync(database);
    }
}
