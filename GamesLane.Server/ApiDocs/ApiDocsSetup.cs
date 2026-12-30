using Microsoft.OpenApi;

namespace GamesLane.Server.ApiDocs;

/// <summary>
/// The Swagger page of the HTTP endpoints (<c>/swagger</c>) and the OpenAPI document it shows
/// (<c>/openapi/v1.json</c>). Both exist only in the Development environment and in Staging (Render's pull request
/// previews). The game hub's methods are not in them.
/// </summary>
public static class ApiDocsSetup
{
    /// <summary>
    /// Where the OpenAPI document is served.
    /// </summary>
    public const string DocumentPath = "/openapi/v1.json";

    private const string TokenScheme = "Bearer";

    /// <summary>
    /// Registers the OpenAPI document, in Development and Staging only.
    /// </summary>
    public static void AddGamesLaneApiDocs(this WebApplicationBuilder builder)
    {
        if (!IsShown(builder.Environment))
        {
            return;
        }

        builder.Services.AddOpenApi(options => options.AddDocumentTransformer((document, _, _) =>
        {
            AddLoginToken(document);
            return Task.CompletedTask;
        }));
    }

    /// <summary>
    /// Maps the OpenAPI document and the Swagger page, in Development and Staging only.
    /// </summary>
    public static void MapGamesLaneApiDocs(this WebApplication app)
    {
        if (!IsShown(app.Environment))
        {
            return;
        }

        app.MapOpenApi();
        app.UseSwaggerUI(options => options.SwaggerEndpoint(DocumentPath, "GamesLane"));
    }

    private static bool IsShown(IHostEnvironment environment) => environment.IsDevelopment() || environment.IsStaging();

    // Gives the Swagger page its Authorize button, whose login token is then sent with every request.
    private static void AddLoginToken(OpenApiDocument document)
    {
        document.Components ??= new OpenApiComponents();
        document.Components.SecuritySchemes = new Dictionary<string, IOpenApiSecurityScheme>
        {
            [TokenScheme] = new OpenApiSecurityScheme
            {
                Type = SecuritySchemeType.Http,
                Scheme = "bearer",
                Description = "The accessToken from POST /auth/guest or POST /auth/login",
            },
        };
        document.Security =
        [
            new OpenApiSecurityRequirement { [new OpenApiSecuritySchemeReference(TokenScheme, document)] = [] },
        ];
    }
}
