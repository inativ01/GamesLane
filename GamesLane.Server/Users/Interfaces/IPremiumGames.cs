using GamesLane.Server.Sessions;

namespace GamesLane.Server.Users;

/// <summary>
/// The games only Premium and Admin users can find and start, from the <c>PremiumGames</c> table.
/// </summary>
public interface IPremiumGames
{
    /// <summary>
    /// The premium games, read again from the database at most once every <see cref="PremiumGames.RefreshInterval"/>.
    /// </summary>
    Task<IReadOnlySet<GameType>> GetAsync();
}
