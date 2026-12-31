using StroyPro.Infrastructure.Data;
using StroyPro.WebApi;

var app = ApiApp.Build(args);

// Миграции и начальные данные до первого запроса
await DbInitializer.InitializeAsync(app.Services);

await app.RunAsync();
