using GamesLane.Server.Data;
using GamesLane.Server.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;

namespace GamesLane.Server.Tests;

public class PullRequestPreviewTests
{
    private const string Main = "Host=main.example;Database=gameslane;Username=u;Password=p";
    private const string Preview = "Host=preview.example;Database=gameslane;Username=u;Password=p";

    [Fact]
    public void A_pull_request_preview_runs_in_Staging()
    {
        Assert.Equal(Environments.Staging, PullRequestPreview.EnvironmentName("true"));
    }

    [Theory]
    [InlineData("false")]
    [InlineData("")]
    [InlineData(null)]
    [InlineData("True")]
    public void Any_other_deployment_keeps_its_environment(string? isPullRequest)
    {
        Assert.Null(PullRequestPreview.EnvironmentName(isPullRequest));
    }

    [Theory]
    [InlineData("Production")]
    [InlineData("Development")]
    public void Other_environments_use_the_main_database(string environment)
    {
        Assert.Equal(Main, DatabaseSetup.GetConnectionString(Settings(Main, Preview), new Environment(environment)));
    }

    [Fact]
    public void Staging_uses_the_preview_database()
    {
        Assert.Equal(Preview, DatabaseSetup.GetConnectionString(Settings(Main, Preview), new Environment("Staging")));
    }

    [Theory]
    [InlineData(null)]
    [InlineData(" ")]
    public void Staging_does_not_start_without_the_preview_database(string? preview)
    {
        var error = Assert.Throws<InvalidOperationException>(() =>
            DatabaseSetup.GetConnectionString(Settings(Main, preview), new Environment("Staging")));
        Assert.Contains("ConnectionStrings:GamesLanePreview", error.Message);
        Assert.DoesNotContain("Password", error.Message);
    }

    [Fact]
    public void Staging_does_not_start_when_the_preview_database_is_the_main_one()
    {
        var error = Assert.Throws<InvalidOperationException>(() =>
            DatabaseSetup.GetConnectionString(Settings(Main, " " + Main), new Environment("Staging")));
        Assert.Contains("same as", error.Message);
        Assert.DoesNotContain("Password", error.Message);
    }

    [Fact]
    public void Production_does_not_start_without_the_main_database()
    {
        Assert.Throws<InvalidOperationException>(() =>
            DatabaseSetup.GetConnectionString(Settings(null, Preview), new Environment("Production")));
    }

    private static IConfiguration Settings(string? main, string? preview) =>
        new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:GamesLane"] = main,
            ["ConnectionStrings:GamesLanePreview"] = preview,
        }).Build();

    private sealed class Environment(string name) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = name;
        public string ApplicationName { get; set; } = "GamesLane.Server";
        public string ContentRootPath { get; set; } = "";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
