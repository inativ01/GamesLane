using GamesLane.Server.Users;

namespace GamesLane.Server.Data;

/// <summary>
/// The user's access level. Guests have no database record and are treated as Basic.
/// </summary>
public enum UserLevel
{
    Basic,
    Premium,
    Admin,
}

/// <summary>
/// A saved user: a registered user (username and password) or a user who signs in with an external account.
/// Guests are not saved. Users who are inactive for 30 days are deleted.
/// </summary>
public class User
{
    /// <summary>
    /// The <see cref="SavedGameLimit"/> of every user, existing and new.
    /// </summary>
    public const int DefaultSavedGameLimit = 2;

    /// <summary>
    /// The user's ID.
    /// </summary>
    public Guid Id { get; set; }

    /// <summary>
    /// The username a registered user logs in with, as they typed it. Null for external accounts.
    /// </summary>
    public string? Username { get; set; }

    /// <summary>
    /// <see cref="Username"/> in upper case, so usernames are unique regardless of case.
    /// </summary>
    public string? NormalizedUsername { get; set; }

    /// <summary>
    /// A salted hash of a registered user's password. Null for external accounts.
    /// </summary>
    public string? PasswordHash { get; set; }

    /// <summary>
    /// The name shown to other players (1 to 30 characters).
    /// </summary>
    public required string DisplayName { get; set; }

    /// <summary>
    /// A built-in icon (an emoji), or the address of the user's uploaded icon (<c>/api/icons/{id}</c>).
    /// </summary>
    public required string Icon { get; set; }

    /// <summary>
    /// When the user was created.
    /// </summary>
    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>
    /// When the user last logged in or opened the site, updated at most once a day.
    /// </summary>
    public DateTimeOffset LastActiveAt { get; set; }

    /// <summary>
    /// What the user can access: Basic, Premium, or Admin.
    /// </summary>
    public UserLevel UserLevel { get; set; } = UserLevel.Basic;

    /// <summary>
    /// The games the user likes, listed first on their main screen: game names separated by commas, e.g.
    /// <c>Backgammon,PokerHeist</c>, or null for none.
    /// </summary>
    public string? LikedGames { get; set; }

    /// <summary>
    /// Whether the user has the chat in game sessions (see <see cref="UserSettings"/>).
    /// </summary>
    public bool ChatOn { get; set; } = true;

    /// <summary>
    /// Whether the site plays sounds for the user (see <see cref="UserSettings"/>).
    /// </summary>
    public bool SoundOn { get; set; } = true;

    /// <summary>
    /// The cards the user prefers: one of <see cref="UserSettings.CardStyles"/>.
    /// </summary>
    public string CardStyle { get; set; } = UserSettings.DefaultCards;

    /// <summary>The user's preferred suit colors.</summary>
    public string CardColors { get; set; } = UserSettings.FourColors;

    /// <summary>
    /// The cards the user chose in single games, such as <c>TileRummy=New,Yaniv=Tiles</c> (see
    /// <see cref="Users.CardPreferences"/>), or null when every game follows <see cref="CardStyle"/>.
    /// </summary>
    public string? GameCards { get; set; }

    /// <summary>
    /// Whether a tap on a checker moves it at once in Backgammon (see <see cref="UserSettings"/>).
    /// </summary>
    public bool FastPlay { get; set; }

    /// <summary>
    /// How many saved games that can be opened the user may keep (see <see cref="SavedGame"/>). Changed only in the
    /// database for now.
    /// </summary>
    public int SavedGameLimit { get; set; } = DefaultSavedGameLimit;

    /// <summary>
    /// The external accounts (e.g. Google) the user signs in with.
    /// </summary>
    public List<ExternalLogin> ExternalLogins { get; set; } = [];
}

/// <summary>
/// A user's settings from their profile: <see cref="Chat"/> shows the chat in game sessions, <see cref="Sound"/> lets
/// the site play sounds, <see cref="Cards"/> is the cards they prefer, <see cref="CardColors"/> chooses the suit colors,
/// and <see cref="GameCards"/> holds the cards they chose in single games, by game type, which go before
/// <see cref="Cards"/>. <see cref="FastPlay"/> moves a tapped checker at once in Backgammon. New users have chat and sound
/// on, each game's default cards, four colors, and fast play off.
/// </summary>
public record UserSettings(bool Chat, bool Sound, string Cards = UserSettings.DefaultCards, string CardColors = UserSettings.FourColors,
    IReadOnlyDictionary<string, string>? GameCards = null, bool FastPlay = false)
{
    /// <summary>The settings after <paramref name="change"/>.</summary>
    public UserSettings With(UserSettingsChange change) => new(change.Chat ?? Chat, change.Sound ?? Sound, change.Cards ?? Cards,
        change.CardColors ?? CardColors,
        CardPreferences.Merge(GameCards ?? new Dictionary<string, string>(), change.GameCards ?? new Dictionary<string, string>()),
        change.FastPlay ?? FastPlay);

    /// <summary>Each game's default cards (see <see cref="Users.CardPreferences"/>).</summary>
    public const string DefaultCards = "Default";

    /// <summary>GamesLane cards: a large faint suit with the rank as a road in the middle.</summary>
    public const string NewCards = "New";

    /// <summary>Byron Knoll's classic cards, with pips and court figures.</summary>
    public const string ClassicCards = "Classic";

    /// <summary>Tiles with a big number or letter over the suit.</summary>
    public const string TileCards = "Tiles";

    /// <summary>Four distinct suit colors.</summary>
    public const string FourColors = "Four";

    /// <summary>Black clubs and spades, red hearts and diamonds.</summary>
    public const string BlackRed = "BlackRed";

    /// <summary>The cards a user can prefer in their profile.</summary>
    public static IReadOnlyList<string> CardStyles { get; } = [DefaultCards, NewCards, ClassicCards, TileCards];

    /// <summary>The suit color schemes a user can choose.</summary>
    public static IReadOnlyList<string> ColorSchemes { get; } = [FourColors, BlackRed];
}

/// <summary>
/// A change to a user's settings (<see cref="UserSettings"/>): those left out (null) stay as they are, and
/// <see cref="GameCards"/> holds only the games whose cards change (see <see cref="Users.CardPreferences.Merge"/>).
/// </summary>
public record UserSettingsChange(bool? Chat = null, bool? Sound = null, string? Cards = null, string? CardColors = null,
    IReadOnlyDictionary<string, string>? GameCards = null, bool? FastPlay = null);

/// <summary>
/// Links an external account (a provider such as Google, and the account's ID there) to a user.
/// </summary>
public class ExternalLogin
{
    /// <summary>
    /// The provider, e.g. <c>Google</c>.
    /// </summary>
    public required string Provider { get; set; }

    /// <summary>
    /// The account's ID at the provider.
    /// </summary>
    public required string ProviderKey { get; set; }

    /// <summary>
    /// The user the account belongs to.
    /// </summary>
    public Guid UserId { get; set; }

    /// <summary>
    /// The client the provider issued <see cref="RefreshToken"/> to (for Apple, the app's bundle ID or the website's
    /// Services ID), or null.
    /// </summary>
    public string? TokenClientId { get; set; }

    /// <summary>
    /// The provider's refresh token, encrypted, kept only so it can be revoked when the user deletes their account
    /// (Sign in with Apple requires it), or null.
    /// </summary>
    public string? RefreshToken { get; set; }
}

/// <summary>
/// A saved user's preferred options for one game, applied when they create a session of it.
/// </summary>
public class UserGameOptions
{
    /// <summary>
    /// The user the preferences belong to.
    /// </summary>
    public Guid UserId { get; set; }

    /// <summary>
    /// The game, e.g. <c>PokerHeist</c>.
    /// </summary>
    public required string GameType { get; set; }

    /// <summary>
    /// The chosen options as JSON, e.g. <c>{"mode":"Advanced"}</c>.
    /// </summary>
    public required string Options { get; set; }

    /// <summary>
    /// When the preferences were last saved.
    /// </summary>
    public DateTimeOffset UpdatedAt { get; set; }
}

/// <summary>
/// An icon uploaded by a user (or copied from their Google picture). A new upload replaces it with a new ID,
/// so its address never changes content and browsers can keep it.
/// </summary>
public class UserIcon
{
    /// <summary>
    /// The icon's ID, used in its address <c>/api/icons/{id}</c>.
    /// </summary>
    public Guid Id { get; set; }

    /// <summary>
    /// The user the icon belongs to.
    /// </summary>
    public Guid UserId { get; set; }

    /// <summary>
    /// <c>image/png</c>, <c>image/jpeg</c> or <c>image/webp</c>.
    /// </summary>
    public required string ContentType { get; set; }

    /// <summary>
    /// The image file.
    /// </summary>
    public required byte[] Data { get; set; }

    /// <summary>
    /// When the icon was uploaded.
    /// </summary>
    public DateTimeOffset CreatedAt { get; set; }
}
