using StroyPro.Infrastructure.Data;
using StroyPro.Infrastructure.Seed;
using StroyPro.WebApi;

var app = ApiApp.Build(args);

// Миграции и начальные данные до первого запроса
await DbInitializer.InitializeAsync(app.Services);

// Демо-данные: только на компьютере разработчика и только по флагу
if (app.Environment.IsDevelopment() && app.Configuration.GetValue<bool>("Seed:Demo"))
    await DemoSeeder.SeedAsync(app.Configuration, DateTime.UtcNow, app.Logger);

await app.RunAsync();
