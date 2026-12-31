using Microsoft.Extensions.DependencyInjection;
using Quartz;
using StroyPro.Domain.Rules;

namespace StroyPro.Infrastructure.Jobs;

public static class JobsRegistration
{
    public static IServiceCollection AddBackgroundJobs(this IServiceCollection services)
    {
        services.AddQuartz(q =>
        {
            Schedule<NightlyReportJob>(q, NightlyReportJob.Cron);
            Schedule<LowStockJob>(q, LowStockJob.Cron);
            Schedule<DebtDueJob>(q, DebtDueJob.Cron);
        });
        services.AddQuartzHostedService(o => o.WaitForJobsToComplete = true);
        services.AddHostedService<CacheWarmupService>();
        return services;
    }

    private static void Schedule<TJob>(IQuartzBuilder quartz, string cron) where TJob : class, IJob
    {
        var key = new JobKey(typeof(TJob).Name);
        quartz.AddJob<TJob>(o => o.WithIdentity(key));
        quartz.AddTrigger(t => t.ForJob(key).WithIdentity($"{key.Name}-trigger")
            .WithCronSchedule(cron, c => c.InTimeZone(ShopClock.TimeZone)));
    }
}
