using Microsoft.Extensions.Logging;
using Quartz;
using StroyPro.Application.Interfaces;

namespace StroyPro.Infrastructure.Jobs;

/// <summary>Каждый день в 22:00: готовые итоги дней для быстрого дашборда.</summary>
[DisallowConcurrentExecution]
public class NightlyReportJob(IMaintenanceService maintenance, ILogger<NightlyReportJob> logger) : IJob
{
    public const string Cron = "0 0 22 * * ?";

    public async ValueTask Execute(IJobExecutionContext context, CancellationToken cancellationToken = default) =>
        logger.LogInformation("NightlyReportJob: {Days} days computed", await maintenance.BuildDailySummariesAsync(cancellationToken));
}

/// <summary>Каждое утро в 07:00: какие товары кончаются.</summary>
[DisallowConcurrentExecution]
public class LowStockJob(IMaintenanceService maintenance, ILogger<LowStockJob> logger) : IJob
{
    public const string Cron = "0 0 7 * * ?";

    public async ValueTask Execute(IJobExecutionContext context, CancellationToken cancellationToken = default) =>
        logger.LogInformation("LowStockJob: {Count} notifications", await maintenance.NotifyLowStockAsync(cancellationToken));
}

/// <summary>Каждое утро в 07:05: просроченные долги клиентов и наши долги поставщикам.</summary>
[DisallowConcurrentExecution]
public class DebtDueJob(IMaintenanceService maintenance, ILogger<DebtDueJob> logger) : IJob
{
    public const string Cron = "0 5 7 * * ?";

    public async ValueTask Execute(IJobExecutionContext context, CancellationToken cancellationToken = default) =>
        logger.LogInformation("DebtDueJob: {Count} notifications", await maintenance.NotifyDueDebtsAsync(cancellationToken));
}
