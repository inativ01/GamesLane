using GamesLane.Server.Data;

namespace GamesLane.Server.Users;

/// <summary>
/// The result of creating or changing a user: the user, or an error message to show.
/// </summary>
public record UserResult(User? User, string? Error)
{
    /// <summary>
    /// A successful result.
    /// </summary>
    public static UserResult Ok(User user) => new(user, null);

    /// <summary>
    /// A refused change, with the reason.
    /// </summary>
    public static UserResult Fail(string error) => new(null, error);
}

/// <summary>
/// The result of signing in with an external account. <see cref="IsNew"/> is true the first time.
/// </summary>
public record ExternalSignInResult(User User, bool IsNew);

/// <summary>
/// A provider's refresh token for an external account, already encrypted, and the client it was issued to (see
/// <see cref="ExternalLogin.RefreshToken"/>).
/// </summary>
public record ExternalLoginToken(string ClientId, string RefreshToken);

/// <summary>
/// Saved users: registration, logging in, external accounts, profiles, icons and the order of their games.
/// </summary>
public interface IUserService
{
    /// <summary>
    /// Creates a registered user with a unique username and a password.
    /// </summary>
    Task<UserResult> RegisterAsync(string? username, string? password, string? displayName, string? icon);

    /// <summary>
    /// The registered user with this username and password, or null if they do not match.
    /// </summary>
    Task<User?> LogInAsync(string? username, string? password);

    /// <summary>
    /// The user linked to an external account, created on first sign-in with the account's name and picture as defaults.
    /// A <paramref name="token"/>, if given, replaces the one kept with the account.
    /// </summary>
    Task<ExternalSignInResult> SignInExternalAsync(string provider, string providerKey, string? name, string? pictureUrl,
        ExternalLoginToken? token = null);

    /// <summary>
    /// The user's external accounts.
    /// </summary>
    Task<IReadOnlyList<ExternalLogin>> GetExternalLoginsAsync(Guid userId);

    /// <summary>
    /// The user with this ID, or null if they no longer exist. Records the user as active.
    /// </summary>
    Task<User?> GetActiveUserAsync(Guid userId);

    /// <summary>
    /// The access level of the user with this ID, or null if they no longer exist.
    /// </summary>
    Task<UserLevel?> GetUserLevelAsync(Guid userId);

    /// <summary>
    /// Changes the display name and icon. The icon is a built-in icon or the user's uploaded icon.
    /// </summary>
    Task<UserResult> UpdateProfileAsync(Guid userId, string? displayName, string? icon);

    /// <summary>
    /// Replaces the user's uploaded icon (PNG, JPEG or WebP) and makes it their icon.
    /// </summary>
    Task<UserResult> SetUploadedIconAsync(Guid userId, byte[] data);

    /// <summary>
    /// The address of the user's uploaded icon, or null if they have none.
    /// </summary>
    Task<string?> GetUploadedIconPathAsync(Guid userId);

    /// <summary>
    /// An uploaded icon, or null if there is none with this ID.
    /// </summary>
    Task<UserIcon?> GetIconAsync(Guid iconId);

    /// <summary>
    /// The games the user likes (game names such as <c>PokerHeist</c>); empty if none.
    /// </summary>
    Task<IReadOnlyList<string>> GetLikedGamesAsync(Guid userId);

    /// <summary>
    /// Saves the games the user likes (game names such as <c>PokerHeist</c>). Returns an error message, or null on
    /// success.
    /// </summary>
    Task<string?> SetLikedGamesAsync(Guid userId, IReadOnlyList<string>? games);

    /// <summary>
    /// The user's chat, sound and card settings, or null if the user does not exist.
    /// </summary>
    Task<UserSettings?> GetSettingsAsync(Guid userId);

    /// <summary>
    /// Saves the user's chat, sound and card settings (an unknown card style or color scheme is refused). Of the cards
    /// chosen in single games, only the given games' change (see <see cref="CardPreferences.Merge"/>). Returns an error
    /// message, or null on success.
    /// </summary>
    Task<string?> SetSettingsAsync(Guid userId, UserSettings settings);

    /// <summary>
    /// Deletes users (with their external accounts and icons) last active before <paramref name="cutoff"/>, except Admin
    /// users. Returns how many.
    /// </summary>
    Task<int> DeleteInactiveUsersAsync(DateTimeOffset cutoff);

    /// <summary>
    /// Deletes the user with their external accounts, icons, saved game options and saved games, at their request.
    /// Returns false if they no longer exist.
    /// </summary>
    Task<bool> DeleteUserAsync(Guid userId);
}
