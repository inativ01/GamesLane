namespace GamesLane.Server.Hosting;

/// <summary>
/// Render's pull request previews: the deployments Render makes for each pull request. They run in the Staging environment,
/// which uses the preview database and has the Swagger page. Render sets <c>IS_PULL_REQUEST</c> to "true" in them and to
/// "false" in the deployment from <c>main</c>.
/// </summary>
public static class PullRequestPreview
{
    /// <summary>
    /// The environment variable Render sets in every deployment.
    /// </summary>
    public const string Variable = "IS_PULL_REQUEST";

    /// <summary>
    /// The environment to run in: Staging in a pull request preview, otherwise null, which keeps the usual environment.
    /// </summary>
    public static string? EnvironmentName(string? isPullRequest) =>
        isPullRequest == "true" ? Environments.Staging : null;
}
