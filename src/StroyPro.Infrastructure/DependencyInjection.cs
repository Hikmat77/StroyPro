using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using StroyPro.Application.Interfaces;
using StroyPro.Domain.Entities;
using StroyPro.Infrastructure.Auth;
using StroyPro.Infrastructure.Data;
using StroyPro.Infrastructure.Reports;
using StroyPro.Infrastructure.Services;

namespace StroyPro.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        // Источник создаёт сам контейнер, поэтому он же закроет соединения при остановке
        services.AddSingleton(_ => NpgsqlDataSource.Create(ConnectionStrings.Resolve(configuration)));
        services.AddDbContext<AppDbContext>((provider, options) =>
            // Один запрос = один снимок: шапка, товары и оплаты продажи всегда согласованы
            options.UseNpgsql(provider.GetRequiredService<NpgsqlDataSource>(),
                npgsql => npgsql.UseQuerySplittingBehavior(QuerySplittingBehavior.SingleQuery)));
        services.AddSingleton(TimeProvider.System);
        services.AddMemoryCache();
        services.AddHealthChecks().AddCheck<DatabaseHealthCheck>("database");

        services.AddIdentityCore<AppUser>(o =>
            {
                o.Password.RequiredLength = 8;
                o.Password.RequireDigit = true;
                o.Password.RequireLowercase = false;
                o.Password.RequireUppercase = false;
                o.Password.RequireNonAlphanumeric = false;
                o.Lockout.MaxFailedAccessAttempts = 5;
                o.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(5);
            })
            .AddRoles<IdentityRole<int>>()
            .AddEntityFrameworkStores<AppDbContext>();

        services.Configure<JwtOptions>(configuration.GetSection(JwtOptions.Section));
        services.Configure<AdminSeedOptions>(configuration.GetSection(AdminSeedOptions.Section));

        services.AddScoped<TokenService>();
        services.AddScoped<PinService>();
        services.AddScoped<IPinService>(p => p.GetRequiredService<PinService>());
        services.AddScoped<IUserSessionValidator, UserSessionValidator>();
        services.AddScoped<AuditWriter>();
        services.AddSingleton<VersionedCache>();
        services.AddScoped<TransactionRunner>();
        services.AddScoped<MoneyGuard>();
        services.AddScoped<StockLedger>();
        services.AddScoped<ProductFactory>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IUserService, UserService>();
        services.AddScoped<ICategoryService, CategoryService>();
        services.AddScoped<IPaymentAccountService, PaymentAccountService>();
        services.AddScoped<IProductService, ProductService>();
        services.AddScoped<ISupplierService, SupplierService>();
        services.AddScoped<IPurchaseService, PurchaseService>();
        services.AddScoped<IStockService, StockService>();
        services.AddScoped<ISaleService, SaleService>();
        services.AddScoped<IExpenseService, ExpenseService>();
        services.AddScoped<ICashMovementService, CashMovementService>();
        services.AddScoped<CashCalculator>();
        services.AddScoped<IDayCloseService, DayCloseService>();
        services.AddScoped<ReportQueries>();
        services.AddScoped<DailySummaryReader>();
        services.AddScoped<IReportService, ReportService>();
        services.AddScoped<IMaintenanceService, MaintenanceService>();
        services.AddScoped<INotificationService, NotificationService>();
        services.AddScoped<IAuditService, AuditService>();
        services.AddScoped<IProductRequestService, ProductRequestService>();
        services.AddScoped<IShoppingTripService, ShoppingTripService>();
        services.AddScoped<ICustomerService, CustomerService>();
        services.AddScoped<ISupplierLedgerService, SupplierLedgerService>();

        services.AddAutoMapper(cfg =>
        {
            // С версии 15 AutoMapper просит лицензионный ключ (есть бесплатный Community). Необязательно.
            cfg.LicenseKey = configuration["AutoMapper:LicenseKey"];
            cfg.AddMaps(typeof(DependencyInjection).Assembly);
        });
        return services;
    }
}
