using System.Net;
using System.Text.Json;
using GamesLane.Server.ApiDocs;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;

namespace GamesLane.Server.Tests;

public class ApiDocsTests
{
    private const string SwaggerPage = "/swagger/index.html";

    [Theory]
    [InlineData("Development")]
    [InlineData("Staging")]
    public async Task Development_and_Staging_have_the_Swagger_page_and_its_document_with_the_login_token(string environment)
    {
        await using var app = await StartAsync(environment);
        using var client = new HttpClient { BaseAddress = new Uri(app.Urls.First()) };

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(SwaggerPage)).StatusCode);

        using var document = JsonDocument.Parse(await client.GetStringAsync(ApiDocsSetup.DocumentPath));
        Assert.True(document.RootElement.GetProperty("paths").TryGetProperty("/health", out _));
        Assert.Equal("bearer", document.RootElement.GetProperty("components").GetProperty("securitySchemes")
            .GetProperty("Bearer").GetProperty("scheme").GetString());
        Assert.True(document.RootElement.GetProperty("security")[0].TryGetProperty("Bearer", out _));
    }

    [Fact]
    public async Task Production_has_neither()
    {
        await using var app = await StartAsync("Production");
        using var client = new HttpClient { BaseAddress = new Uri(app.Urls.First()) };

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/health")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(SwaggerPage)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(ApiDocsSetup.DocumentPath)).StatusCode);
    }

    private static async Task<WebApplication> StartAsync(string environment)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = environment });
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.AddGamesLaneApiDocs();
        var app = builder.Build();
        app.MapGet("/health", () => Results.Ok("Healthy"));
        app.MapGamesLaneApiDocs();
        await app.StartAsync();
        return app;
    }
}
