namespace GamesLane.Server.Sessions;

/// <summary>
/// Game pages shared by several game types. Tile Rummy and Classic Rummy share one page, <c>rummy.html</c>, each at its
/// own address (see <see cref="GameSessionStore.PageFor"/>), as the page tells the game by its address. The shared page's
/// own address, from before the split, leads to Tile Rummy, whose page sends a Classic Rummy game on to its own.
/// </summary>
public static class SharedPages
{
    private const string RummyFile = "/rummy.html";

    /// <summary>
    /// The file served at a game's page address (see <see cref="GameSessionStore.PageFor"/>): the shared file for a page
    /// address of Tile Rummy or Classic Rummy, otherwise the page itself.
    /// </summary>
    public static string FileFor(string page) =>
        page == GameSessionStore.PageFor(GameType.TileRummy) || page == GameSessionStore.PageFor(GameType.ClassicRummy) ? RummyFile : page;

    /// <summary>
    /// Serves a shared page's file at the address of each of its games, and redirects its own address. Returns whether
    /// the request has been answered (redirected).
    /// </summary>
    public static bool Route(HttpContext context)
    {
        var path = context.Request.Path;
        if (path == RummyFile)
        {
            context.Response.Redirect($"{GameSessionStore.PageFor(GameType.TileRummy)}{context.Request.QueryString}");
            return true;
        }
        if (path.Value is { } page)
        {
            context.Request.Path = FileFor(page);
        }
        return false;
    }
}
