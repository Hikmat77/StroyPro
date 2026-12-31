using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using StroyPro.Application.Common;
using StroyPro.Application.DTOs;
using StroyPro.WebApi;

namespace StroyPro.Tests.Support;

/// <summary>Настоящий API на случайном порту со своей базой: проверяем весь путь HTTP → PostgreSQL.</summary>
public class ApiFixture : IAsyncLifetime
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    private string _database = "";
    public WebApplication App { get; private set; } = null!;
    /// <summary>Клиент без входа.</summary>
    public HttpClient Client { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        _database = await TestDatabase.CreateAsync();
        App = ApiApp.Build([], builder =>
        {
            builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = TestDatabase.ConnectionFor(_database),
                ["Jwt:Key"] = new string('k', 40),
                ["Jobs:Enabled"] = "false"
            });
            builder.WebHost.UseUrls("http://127.0.0.1:0");
            builder.Logging.ClearProviders();
            builder.Services.AddControllers().AddApplicationPart(typeof(ApiFixture).Assembly);
        });
        await App.StartAsync();
        Client = NewClient();
    }

    public HttpClient NewClient(string? token = null)
    {
        var client = new HttpClient { BaseAddress = new Uri(App.Urls.First()) };
        if (token is not null)
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    public async Task<HttpClient> LoginAsync(string phone, string password = TestUsers.Password)
    {
        var response = await Client.PostAsJsonAsync("/api/v1/auth/login", new { phone, password });
        response.EnsureSuccessStatusCode();
        return NewClient((await ReadAsync<LoginResultDto>(response)).Data!.Token);
    }

    public static async Task<GenericResponse<T>> ReadAsync<T>(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<GenericResponse<T>>(Json))!;

    public async Task DisposeAsync()
    {
        Client.Dispose();
        await App.DisposeAsync();
        await TestDatabase.DropAsync(_database);
    }
}
