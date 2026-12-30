using System.Security.Claims;
using GamesLane.Server.Auth;
using GamesLane.Server.Games.FinalCard;
using GamesLane.Server.Games.FiveDice;
using GamesLane.Server.Moderation;
using GamesLane.Server.Notifications;
using GamesLane.Server.Sessions;
using GamesLane.Server.Stats;
using GamesLane.Server.Tv;
using GamesLane.Server.Users;
using Microsoft.AspNetCore.SignalR;

namespace GamesLane.Server.Hubs;

/// <summary>
/// Real-time connection point for game sessions.
/// Players and spectators in private sessions, and seated players and their linked TVs in public sessions, receive
/// public <see cref="StateUpdated"/> messages. Private, per-player information is returned only to the calling connection.
/// Players are logged-in users, identified by their user ID, so they keep their seats after a refresh or reconnect.
/// Games created and players joining someone else's game are counted in <see cref="ActivityCounter"/>. After every
/// change, <see cref="ITurnNotifier"/> notifies the iPhone app's users whose turn it has become. TVs (the TV apps)
/// connect here too, and show the games of the user who links them (<see cref="TvService"/>). Premium and Admin users
/// can start, or join as a public game, the premium games (<see cref="IGameCatalog"/>). Users report and block players through
/// <see cref="ModerationService"/>.
/// </summary>
public class GameHub(
    IGameSessionStore store,
    TimeProvider timeProvider,
    IGameOptionsService savedOptions,
    SavedGameService savedGames,
    ActivityCounter activity,
    ITurnNotifier notifier,
    TvService tvs,
    IUserService users,
    IGameCatalog games,
    ModerationService moderation,
    IHubContext<GameHub> hubContext,
    ILogger<GameHub> logger) : Hub, IGameHub
{
    /// <summary>
    /// The message clients receive with the new <see cref="SessionState"/> after every change.
    /// </summary>
    public const string StateUpdated = "StateUpdated";

    /// <summary>
    /// The message a player's connections receive with their private game information (e.g. their cards) after every change.
    /// </summary>
    public const string PrivateStateUpdated = "PrivateStateUpdated";

    /// <summary>
    /// The message everyone in a session receives with each new <see cref="ChatMessage"/>.
    /// </summary>
    public const string ChatMessageReceived = "ChatMessageReceived";

    /// <summary>
    /// The caller's stable identity: their user ID if logged in, otherwise their connection.
    /// </summary>
    public static string GetUserKey(ClaimsPrincipal? user, string connectionId) =>
        AuthSetup.GetUserId(user) is { } userId ? $"user:{userId}" : $"connection:{connectionId}";

    /// <summary>
    /// The calling connection's user key.
    /// </summary>
    private string UserKey => GetUserKey(Context.User, Context.ConnectionId);

    /// <summary>
    /// The caller's display name and icon; throws <paramref name="message"/> to the caller if they are not logged in.
    /// </summary>
    private PlayerProfile RequireProfile(string message) => AuthSetup.GetProfile(Context.User) ?? throw new HubException(message);

    /// <inheritdoc />
    public async Task<SessionEntry> EnterSession(string sessionId)
    {
        var session = await GetSession(sessionId);
        if (session.IsPublic && !session.IsSeated(UserKey))
        {
            var tvId = AuthSetup.GetKind(Context.User) == AuthSetup.TvKind ? AuthSetup.GetUserId(Context.User) : null;
            if (tvId is null || !tvs.IsWatchingSession(tvId, session.Id, Context.ConnectionId))
            {
                throw new HubException($"No game with code {session.Id} was found. It may have ended");
            }
        }

        moderation.CleanSession(session);
        await Groups.AddToGroupAsync(Context.ConnectionId, SessionGroup(session.Id));
        var joinsOthers = !session.IsPublic && session.HasSeatedPlayers && !session.IsSeated(UserKey);
        var playerId = session.Enter(UserKey, AuthSetup.GetProfile(Context.User), Context.ConnectionId);
        if (playerId is not null)
        {
            // Those who blocked this player know it before the state shows them.
            var blockers = session.ConnectionsOf(await moderation.BlockersOfAsync(UserKey));
            if (blockers.Count > 0)
            {
                await Clients.Clients(blockers).SendAsync(ModerationService.PlayersBlocked, new[] { playerId });
            }
        }

        await (playerId is not null ? BroadcastState(session) : SendPublicState(session));
        if (joinsOthers && session.IsSeated(UserKey))
        {
            await activity.CountAsync(ActivityEvent.JoinGame, session.Type, ActivityCounter.Private);
        }

        var blocked = playerId is null ? [] : session.PlayerIdsOf(await moderation.BlockedByAsync(UserKey));
        var chat = await moderation.GetChatAsync(session, UserKey, blocked);
        return new SessionEntry(session.GetPublicState(), playerId, session.GetPrivateState(UserKey), chat, blocked);
    }

    /// <inheritdoc />
    public Task SetPageHidden(bool hidden)
    {
        notifier.SetPageHidden(Context.ConnectionId, hidden);
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task<TvStatus> TvConnect()
    {
        if (AuthSetup.GetKind(Context.User) != AuthSetup.TvKind)
        {
            throw new HubException("Only a TV can do this.");
        }

        var name = Context.User!.FindFirstValue(ClaimTypes.Name) ?? TvEndpoints.DefaultName;
        return tvs.ConnectAsync(AuthSetup.GetUserId(Context.User)!, name, Context.ConnectionId);
    }

    /// <inheritdoc />
    public async Task WatchOnTv(string tvId, string? sessionId, string? language)
    {
        if (AuthSetup.GetSavedUserId(Context.User) is not { } userId)
        {
            throw new HubException("Create an account or sign in to watch your games on a TV");
        }

        var profile = RequireProfile("Create an account or sign in to watch your games on a TV");
        var settings = await users.GetSettingsAsync(userId);
        if (await tvs.WatchAsync(userId, profile, language, tvId, sessionId, Context.ConnectionId, settings) is { } error)
        {
            throw new HubException(error);
        }
    }

    /// <inheritdoc />
    public async Task StopWatchOnTv(string tvId)
    {
        if (AuthSetup.GetSavedUserId(Context.User) is { } userId)
        {
            await tvs.StopAsync(userId, tvId);
        }
    }

    /// <summary>
    /// Marks the connection's user as disconnected in every session where they hold a seat, and updates the observer
    /// count of the sessions they were watching.
    /// Their seats are freed later by <see cref="DisconnectedSeatsMonitor"/> unless they reconnect.
    /// </summary>
    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        notifier.ConnectionClosed(Context.ConnectionId);
        tvs.Disconnected(Context.ConnectionId);
        foreach (var session in store.All)
        {
            if (session.Disconnect(Context.ConnectionId, timeProvider.GetUtcNow()))
            {
                await (session.IsSeated(UserKey) ? BroadcastState(session) : SendPublicState(session));
            }
        }

        await base.OnDisconnectedAsync(exception);
    }

    /// <inheritdoc />
    public async Task<string> CreateSession(GameType gameType, bool isPublic)
    {
        var profile = RequireProfile("Log in to start a game");
        if (AuthSetup.GetSavedUserId(Context.User) is not { } userId)
        {
            throw new HubException("Log in or create an account to start a new game");
        }

        if (!Enum.IsDefined(gameType) || !await CanStart(gameType))
        {
            throw new HubException("Unknown game type");
        }

        IReadOnlyDictionary<string, string>? options = null;
        try
        {
            options = await savedOptions.GetAsync(userId, gameType);
        }
        catch (Exception ex)
        {
            // The game still starts, with the default options.
            logger.LogWarning(ex, "Could not load the saved options for {GameType}.", gameType);
        }

        var session = await store.CreateAsync(gameType, s =>
        {
            s.UseSavedOptions(options);
            if (isPublic)
            {
                s.MakePublic();
            }

            s.TryTakeNextSeat(UserKey, profile, Context.ConnectionId, out _);
        });
        await activity.CountAsync(ActivityEvent.CreateGame, gameType, isPublic ? ActivityCounter.Public : ActivityCounter.Private);
        return session.Id;
    }

    /// <inheritdoc />
    public async Task<string?> JoinPublicGame(GameType gameType)
    {
        var profile = RequireProfile("Log in to join a game");
        if (!Enum.IsDefined(gameType) || !await CanStart(gameType))
        {
            throw new HubException("Unknown game type");
        }

        // Users who blocked one another are not seated together.
        var apart = (await moderation.BlockedByAsync(UserKey)).Union(await moderation.BlockersOfAsync(UserKey)).ToHashSet();
        var candidates = store.All.Where(s => s.Type == gameType && s.IsOpenToJoin && !apart.Any(s.IsSeated)).ToList();
        while (candidates.Count > 0)
        {
            var session = candidates[Random.Shared.Next(candidates.Count)];
            candidates.Remove(session);
            if (session.TryTakeNextSeat(UserKey, profile, Context.ConnectionId, out _))
            {
                await BroadcastState(session);
                await activity.CountAsync(ActivityEvent.JoinGame, gameType, ActivityCounter.Public);
                return session.Id;
            }
        }

        return null;
    }

    private async Task<bool> CanStart(GameType gameType)
    {
        var premium = (await games.GetAsync()).Premium;
        if (!premium.Contains(gameType))
        {
            return true;
        }

        var userId = AuthSetup.GetSavedUserId(Context.User);
        var level = userId is { } id ? await users.GetUserLevelAsync(id) : null;
        return UserLevelRules.CanStart(level, gameType, premium);
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<WaitingGame>> WaitingGames()
    {
        IReadOnlyList<WaitingGame> games = store.All
            .Where(s => s.IsWaitingFor(UserKey))
            .OrderByDescending(store.LastActivity)
            .Select(s => new WaitingGame(s.Id, s.Type, s.IsPublic))
            .ToList();
        return Task.FromResult(games);
    }

    /// <inheritdoc />
    public async Task<SavedGameList> SavedGames() =>
        AuthSetup.GetSavedUserId(Context.User) is { } userId ? await savedGames.GetAsync(userId, await moderation.BlockedByAsync(UserKey), moderation.CleanSession) : new SavedGameList(0, []);

    /// <inheritdoc />
    public async Task SaveGame(string sessionId)
    {
        if (AuthSetup.GetSavedUserId(Context.User) is not { } userId)
        {
            throw new HubException("Create an account or sign in to save games");
        }

        var session = await GetSession(sessionId);
        if (await savedGames.SaveAsync(userId, session) is { } error)
        {
            throw new HubException(error);
        }
    }

    /// <inheritdoc />
    public async Task ReplaceSavedGame(string sessionId, string replacedSessionId)
    {
        if (AuthSetup.GetSavedUserId(Context.User) is not { } userId)
        {
            throw new HubException("Create an account or sign in to save games");
        }

        var session = await GetSession(sessionId);
        if (await savedGames.ReplaceAsync(userId, session, replacedSessionId) is { } error)
        {
            throw new HubException(error);
        }
    }

    /// <inheritdoc />
    public async Task RemoveSavedGame(string sessionId)
    {
        if (AuthSetup.GetSavedUserId(Context.User) is { } userId)
        {
            await savedGames.RemoveAsync(userId, sessionId);
        }
    }

    /// <inheritdoc />
    public Task TakeSeat(string sessionId) =>
        TakePrivateSeat(sessionId, (s, profile) => (s.TryTakeNextSeat(UserKey, profile, Context.ConnectionId, out var error), error));

    /// <inheritdoc />
    public Task ChooseSeat(string sessionId, int seat) =>
        TakePrivateSeat(sessionId, (s, profile) => (s.TryTakeSeat(UserKey, profile, Context.ConnectionId, seat, out var error), error));

    /// <inheritdoc />
    public Task MoveSeat(string sessionId, int from, int to) =>
        Act(sessionId, (IGameSession s, out string? error) => s.TryMoveSeat(UserKey, from, to, out error));

    // Takes a seat of a private game with `take`. A first seat beside others is joining a game one was invited to; the
    // first seat of all is the creator's.
    private async Task TakePrivateSeat(string sessionId, Func<IGameSession, PlayerProfile, (bool, string?)> take)
    {
        var profile = RequireProfile("Log in to take a seat");
        var session = await GetSession(sessionId);
        if (session.IsPublic)
        {
            throw new HubException("Public games are joined from the main lobby");
        }

        var joinsOthers = session.HasSeatedPlayers && !session.IsSeated(UserKey);
        await Act(sessionId, (IGameSession s, out string? error) =>
        {
            (var taken, error) = take(s, profile);
            return taken;
        });
        if (joinsOthers)
        {
            await activity.CountAsync(ActivityEvent.JoinGame, session.Type, ActivityCounter.Private);
        }
    }

    /// <inheritdoc />
    public async Task TakeOfferedSeat(string sessionId, int seat)
    {
        var profile = RequireProfile("Log in to take a seat");
        await Act(sessionId, (IGameSession s, out string? error) => s.TryTakeSeat(UserKey, profile, Context.ConnectionId, seat, out error));
    }

    /// <inheritdoc />
    public async Task DeclineSeatOffer(string sessionId)
    {
        var session = await GetSession(sessionId);
        if (session.DeclineSeatOffer(UserKey))
        {
            await store.SaveAsync(session);
        }
    }

    /// <inheritdoc />
    public Task SkipPlayer(string sessionId, int seat) =>
        Act(sessionId, (IGameSession s, out string? error) => s.TrySkipPlayer(UserKey, seat, out error));

    /// <inheritdoc />
    public Task LeaveSeat(string sessionId, int seat) =>
        Act(sessionId, (IGameSession s, out string? error) => s.TryLeaveSeat(UserKey, seat, out error));

    /// <inheritdoc />
    public async Task LeaveSession(string sessionId)
    {
        var session = await GetSession(sessionId);
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, SessionGroup(session.Id));
        var leftSeats = session.LeaveAllSeats(UserKey);
        var closed = session.Disconnect(Context.ConnectionId, timeProvider.GetUtcNow());
        if (leftSeats)
        {
            await BroadcastState(session);
        }
        else if (closed)
        {
            await SendPublicState(session);
        }
    }

    /// <inheritdoc />
    public Task NewGame(string sessionId, int gameNumber) =>
        Act(sessionId, (IGameSession s, out string? error) => s.TryNewGame(UserKey, gameNumber, out error));

    /// <inheritdoc />
    public async Task SetOptions(string sessionId, Dictionary<string, string>? options)
    {
        if (AuthSetup.GetSavedUserId(Context.User) is not { } userId)
        {
            throw new HubException("Log in or create an account to change the options");
        }

        GameType? ownGame = null;
        await Act(sessionId, (IGameSession s, out string? error) =>
        {
            if (!s.TrySetOptions(UserKey, options, out error))
            {
                return false;
            }

            ownGame = s.IsHost(UserKey) ? s.Type : null;
            return true;
        });

        // In someone else's game, the page asks before the options replace the user's saved ones.
        if (ownGame is { } type)
        {
            try
            {
                if (await savedOptions.SaveAsync(userId, type, options) is { } error)
                {
                    logger.LogWarning("Could not save the options for {GameType}: {Error}", type, error);
                }
            }
            catch (Exception ex)
            {
                // The game still uses the options.
                logger.LogWarning(ex, "Could not save the options for {GameType}.", type);
            }
        }
    }

    /// <inheritdoc />
    public Task EndGame(string sessionId) =>
        Act(sessionId, (IGameSession s, out string? error) => s.TryEndGame(UserKey, out error));

    /// <inheritdoc />
    public Task ReturnToLobby(string sessionId) =>
        Act(sessionId, (IGameSession s, out string? error) => s.TryReturnToLobby(UserKey, out error));

    /// <inheritdoc />
    public async Task SendChatMessage(string sessionId, string text)
    {
        var profile = RequireProfile("Log in to chat");
        var session = await GetSession(sessionId);
        if (!session.TrySendChat(UserKey, profile, text, timeProvider.GetUtcNow(), out var message, out var error))
        {
            throw new HubException(error);
        }

        var blockers = session.ConnectionsOf(await moderation.BlockersOfAsync(UserKey));
        await (blockers.Count > 0 ? Clients.GroupExcept(SessionGroup(session.Id), blockers) : Clients.Group(SessionGroup(session.Id)))
            .SendAsync(ChatMessageReceived, message);
        await store.SaveAsync(session);
    }

    /// <inheritdoc />
    public async Task ReportPlayer(string sessionId, ReportRequest report)
    {
        var profile = RequireProfile("Log in to report a player");
        if (await moderation.ReportAsync(await GetSession(sessionId), UserKey, profile, report) is { } error)
        {
            throw new HubException(error);
        }
    }

    /// <inheritdoc />
    public async Task BlockPlayer(string sessionId, string playerId, int? messageNumber)
    {
        var profile = RequireProfile("Log in to block a player");
        if (await moderation.BlockAsync(await GetSession(sessionId), UserKey, profile, playerId, messageNumber) is { } error)
        {
            throw new HubException(error);
        }
    }

    /// <inheritdoc />
    public Task MakeMove(string sessionId, int seat, int cell) =>
        Act(sessionId, (ITicTacToeSession s, out string? error) => s.TryMove(UserKey, seat, cell, out error));

    /// <inheritdoc />
    public Task NextRound(string sessionId, int round) =>
        Act(sessionId, (IRoundBasedSession s, out string? error) => s.TryNextRound(UserKey, round, out error));

    /// <inheritdoc />
    public Task MoveWolfAndSheep(string sessionId, int seat, int fromRow, int fromColumn, int toRow, int toColumn) =>
        Act(sessionId, (IWolfAndSheepSession s, out string? error) =>
            s.TryMove(UserKey, seat, fromRow, fromColumn, toRow, toColumn, out error));

    /// <inheritdoc />
    public Task SowMancala(string sessionId, int seat, int pit) =>
        Act(sessionId, (IMancalaSession s, out string? error) => s.TrySow(UserKey, seat, pit, out error));

    /// <inheritdoc />
    public Task PlaceNineMensMorris(string sessionId, int seat, int point) =>
        Act(sessionId, (INineMensMorrisSession s, out string? error) => s.TryPlace(UserKey, seat, point, out error));

    /// <inheritdoc />
    public Task MoveNineMensMorris(string sessionId, int seat, int from, int to) =>
        Act(sessionId, (INineMensMorrisSession s, out string? error) => s.TryMove(UserKey, seat, from, to, out error));

    /// <inheritdoc />
    public Task RemoveNineMensMorris(string sessionId, int seat, int point) =>
        Act(sessionId, (INineMensMorrisSession s, out string? error) => s.TryRemove(UserKey, seat, point, out error));

    /// <inheritdoc />
    public Task TakeChip(string sessionId, int seat, int chip) =>
        Act(sessionId, (IPokerHeistSession s, out string? error) => s.TryTakeChip(UserKey, seat, chip, out error));

    /// <inheritdoc />
    public Task ReturnChip(string sessionId, int seat) =>
        Act(sessionId, (IPokerHeistSession s, out string? error) => s.TryReturnChip(UserKey, seat, out error));

    /// <inheritdoc />
    public Task SetReady(string sessionId, int seat, bool ready) =>
        Act(sessionId, (IPokerHeistSession s, out string? error) => s.TrySetReady(UserKey, seat, ready, out error));

    /// <inheritdoc />
    public Task PassCard(string sessionId, int seat, int cardIndex) =>
        Act(sessionId, (IPokerHeistSession s, out string? error) => s.TryPassCard(UserKey, seat, cardIndex, out error));

    /// <inheritdoc />
    public Task ConfirmSeen(string sessionId, int seat) =>
        Act(sessionId, (IPokerHeistSession s, out string? error) => s.TryConfirmSeen(UserKey, seat, out error));

    /// <inheritdoc />
    public Task Propose(string sessionId, int seat, string card, int? targetSeat, string? value) =>
        Act(sessionId, (IPokerHeistSession s, out string? error) => s.TryPropose(UserKey, seat, card, targetSeat, value, out error));

    /// <inheritdoc />
    public Task Agree(string sessionId, int seat, string card, bool agree) =>
        Act(sessionId, (IPokerHeistSession s, out string? error) => s.TryAgree(UserKey, seat, card, agree, out error));

    /// <inheritdoc />
    public Task ShowCard(string sessionId, int seat, int cardIndex, int toSeat) =>
        Act(sessionId, (IPokerHeistSession s, out string? error) => s.TryShowCard(UserKey, seat, cardIndex, toSeat, out error));

    /// <inheritdoc />
    public Task DiscardCard(string sessionId, int seat, int cardIndex) =>
        Act(sessionId, (IPokerHeistSession s, out string? error) => s.TryDiscard(UserKey, seat, cardIndex, out error));

    /// <inheritdoc />
    public Task ChooseJokerCard(string sessionId, int seat, int index) =>
        Act(sessionId, (IPokerHeistSession s, out string? error) => s.TryChooseJokerCard(UserKey, seat, index, out error));

    /// <inheritdoc />
    public Task ConfirmRedraw(string sessionId, int seat) =>
        Act(sessionId, (IPokerHeistSession s, out string? error) => s.TryConfirmRedraw(UserKey, seat, out error));

    /// <inheritdoc />
    public Task Roll(string sessionId, int seat) =>
        Act(sessionId, (IBackgammonSession s, out string? error) => s.TryRoll(UserKey, seat, out error));

    /// <inheritdoc />
    public Task MoveChecker(string sessionId, int seat, int from, int to) =>
        Act(sessionId, (IBackgammonSession s, out string? error) => s.TryMove(UserKey, seat, from, to, out error));

    /// <inheritdoc />
    public Task UndoMove(string sessionId, int seat) =>
        Act(sessionId, (IBackgammonSession s, out string? error) => s.TryUndo(UserKey, seat, out error));

    /// <inheritdoc />
    public Task EndTurn(string sessionId, int seat) =>
        Act(sessionId, (IBackgammonSession s, out string? error) => s.TryEndTurn(UserKey, seat, out error));

    /// <inheritdoc />
    public Task OfferDouble(string sessionId, int seat) =>
        Act(sessionId, (IBackgammonSession s, out string? error) => s.TryDouble(UserKey, seat, out error));

    /// <inheritdoc />
    public Task TakeDouble(string sessionId, int seat) =>
        Act(sessionId, (IBackgammonSession s, out string? error) => s.TryTake(UserKey, seat, out error));

    /// <inheritdoc />
    public Task DropDouble(string sessionId, int seat) =>
        Act(sessionId, (IBackgammonSession s, out string? error) => s.TryDrop(UserKey, seat, out error));

    /// <inheritdoc />
    public Task ThrowCards(string sessionId, int seat, string[]? cards) =>
        Act(sessionId, (IRichManPoorManSession s, out string? error) => s.TryThrow(UserKey, seat, cards, out error));

    /// <inheritdoc />
    public Task Pass(string sessionId, int seat) =>
        Act(sessionId, (IRichManPoorManSession s, out string? error) => s.TryPass(UserKey, seat, out error));

    /// <inheritdoc />
    public Task GiveCards(string sessionId, int seat, string[]? cards) =>
        Act(sessionId, (IRichManPoorManSession s, out string? error) => s.TryGive(UserKey, seat, cards, out error));

    /// <inheritdoc />
    public Task RequestSeat(string sessionId)
    {
        var profile = RequireProfile("Log in to ask to join");
        return Act(sessionId, (IRichManPoorManSession s, out string? error) => s.TryRequestSeat(UserKey, profile, out error));
    }

    /// <inheritdoc />
    public Task CancelSeatRequest(string sessionId) =>
        Act(sessionId, (IRichManPoorManSession s, out string? error) => s.TryCancelSeatRequest(UserKey, out error));

    /// <inheritdoc />
    public Task AcceptSeat(string sessionId, string playerId, int place) =>
        Act(sessionId, (IRichManPoorManSession s, out string? error) => s.TryAcceptSeat(UserKey, playerId, place, out error));

    /// <inheritdoc />
    public Task DeclineSeat(string sessionId, string playerId) =>
        Act(sessionId, (IRichManPoorManSession s, out string? error) => s.TryDeclineSeat(UserKey, playerId, out error));

    /// <inheritdoc />
    public Task RollDice(string sessionId, int seat) =>
        Act(sessionId, (IFiveDiceSession s, out string? error) => s.TryRoll(UserKey, seat, out error));

    /// <inheritdoc />
    public Task HoldDie(string sessionId, int seat, int die, bool held) =>
        Act(sessionId, (IFiveDiceSession s, out string? error) => s.TryHold(UserKey, seat, die, held, out error));

    /// <inheritdoc />
    public Task Score(string sessionId, int seat, FiveDiceCategory category) =>
        Act(sessionId, (IFiveDiceSession s, out string? error) => s.TryScore(UserKey, seat, category, out error));

    /// <inheritdoc />
    public Task PlayCard(string sessionId, int seat, string? card, FinalCardColor? color) =>
        Act(sessionId, (IFinalCardSession s, out string? error) => s.TryPlay(UserKey, seat, card, color, out error));

    /// <inheritdoc />
    public Task DrawCard(string sessionId, int seat) =>
        Act(sessionId, (IFinalCardSession s, out string? error) => s.TryDraw(UserKey, seat, out error));

    /// <inheritdoc />
    public Task CloseStar(string sessionId, int seat) =>
        Act(sessionId, (IFinalCardSession s, out string? error) => s.TryCloseStar(UserKey, seat, out error));

    /// <inheritdoc />
    public Task PassAfterDraw(string sessionId, int seat) =>
        Act(sessionId, (IFinalCardSession s, out string? error) => s.TryPass(UserKey, seat, out error));

    /// <inheritdoc />
    public Task Challenge(string sessionId, int seat) =>
        Act(sessionId, (IFinalCardSession s, out string? error) => s.TryChallenge(UserKey, seat, out error));

    /// <inheritdoc />
    public Task CallFinalCard(string sessionId, int seat) =>
        Act(sessionId, (IFinalCardSession s, out string? error) => s.TryCallFinalCard(UserKey, seat, out error));

    /// <inheritdoc />
    public Task Discard(string sessionId, int seat, string[]? cards, bool takeOpen) =>
        Act(sessionId, (IYanivSession s, out string? error) => s.TryDiscard(UserKey, seat, cards, takeOpen, out error));

    /// <inheritdoc />
    public Task CallYaniv(string sessionId, int seat) =>
        Act(sessionId, (IYanivSession s, out string? error) => s.TryCallYaniv(UserKey, seat, out error));

    /// <inheritdoc />
    public Task PassLastTurn(string sessionId, int seat) =>
        Act(sessionId, (IYanivSession s, out string? error) => s.TryPass(UserKey, seat, out error));

    /// <inheritdoc />
    public Task PlayTrickCard(string sessionId, int seat, string? card) =>
        Act(sessionId, (ITrickTakingSession s, out string? error) => s.TryPlayCard(UserKey, seat, card, out error));

    /// <inheritdoc />
    public Task PassCards(string sessionId, int seat, string[]? cards) =>
        Act(sessionId, (IHeartsSession s, out string? error) => s.TryPass(UserKey, seat, cards, out error));

    /// <inheritdoc />
    public Task ChooseMoonScore(string sessionId, int seat, bool addToOthers) =>
        Act(sessionId, (IHeartsSession s, out string? error) => s.TryChooseMoon(UserKey, seat, addToOthers, out error));

    /// <inheritdoc />

    public Task LookAtCards(string sessionId, int seat) =>
        Act(sessionId, (ISpadesSession s, out string? error) => s.TryLook(UserKey, seat, out error));

    /// <inheritdoc />
    public Task Bid(string sessionId, int seat, int tricks, bool blind) =>
        Act(sessionId, (ISpadesSession s, out string? error) => s.TryBid(UserKey, seat, tricks, blind, out error));

    /// <inheritdoc />
    public Task ExchangeCards(string sessionId, int seat, string[]? cards) =>
        Act(sessionId, (ISpadesSession s, out string? error) => s.TryExchange(UserKey, seat, cards, out error));

    /// <inheritdoc />

    public Task PlayTile(string sessionId, int seat, string? tile, int target) =>
        Act(sessionId, (IDominoesSession s, out string? error) => s.TryPlayTile(UserKey, seat, tile, target, out error));

    /// <inheritdoc />
    public Task DrawTile(string sessionId, int seat) =>
        Act(sessionId, (IDominoesSession s, out string? error) => s.TryDraw(UserKey, seat, out error));

    /// <inheritdoc />
    public Task PassTurn(string sessionId, int seat) =>
        Act(sessionId, (IDominoesSession s, out string? error) => s.TryPass(UserKey, seat, out error));

    /// <inheritdoc />
    public Task MoveRummyCard(string sessionId, int seat, string? card, int target) =>
        Act(sessionId, (IRummySession s, out string? error) => s.TryMoveCard(UserKey, seat, card, target, out error));

    /// <inheritdoc />
    public Task UndoRummyMove(string sessionId, int seat) =>
        Act(sessionId, (IRummySession s, out string? error) => s.TryUndo(UserKey, seat, out error));

    /// <inheritdoc />
    public Task ResetRummyTurn(string sessionId, int seat) =>
        Act(sessionId, (IRummySession s, out string? error) => s.TryReset(UserKey, seat, out error));

    /// <inheritdoc />
    public Task DrawRummyCard(string sessionId, int seat, bool fromDiscard) =>
        Act(sessionId, (IRummySession s, out string? error) => s.TryDraw(UserKey, seat, fromDiscard, out error));

    /// <inheritdoc />
    public Task DiscardRummyCard(string sessionId, int seat, string? card) =>
        Act(sessionId, (IRummySession s, out string? error) => s.TryDiscard(UserKey, seat, card, out error));

    /// <inheritdoc />
    public Task EndRummyTurn(string sessionId, int seat) =>
        Act(sessionId, (IRummySession s, out string? error) => s.TryEndTurn(UserKey, seat, out error));

    /// <inheritdoc />
    public Task DrawCanastaCard(string sessionId, int seat) =>
        Act(sessionId, (ICanastaSession s, out string? error) => s.TryDraw(UserKey, seat, out error));

    /// <inheritdoc />
    public Task TakeCanastaDiscard(string sessionId, int seat) =>
        Act(sessionId, (ICanastaSession s, out string? error) => s.TryTakeDiscard(UserKey, seat, out error));

    /// <inheritdoc />
    public Task UndoCanastaTakingDiscard(string sessionId, int seat) =>
        Act(sessionId, (ICanastaSession s, out string? error) => s.TryUndoTakingDiscard(UserKey, seat, out error));

    /// <inheritdoc />
    public Task MeldCanastaCards(string sessionId, int seat, int rank, string[]? cards) =>
        Act(sessionId, (ICanastaSession s, out string? error) => s.TryMeld(UserKey, seat, rank, cards, out error));

    /// <inheritdoc />
    public Task MeldCanastaMultiple(string sessionId, int seat, string[]? cards, int[]? wildRanks) =>
        Act(sessionId, (ICanastaSession s, out string? error) => s.TryMeldMultiple(UserKey, seat, cards, wildRanks, out error));

    /// <inheritdoc />
    public Task DiscardCanastaCard(string sessionId, int seat, string? card) =>
        Act(sessionId, (ICanastaSession s, out string? error) => s.TryDiscard(UserKey, seat, card, out error));

    /// <inheritdoc />
    public Task PlayCanastaRedThree(string sessionId, int seat, string? card) =>
        Act(sessionId, (ICanastaSession s, out string? error) => s.TryPlayRedThree(UserKey, seat, card, out error));

    /// <inheritdoc />
    public Task PlayCanastaRedThrees(string sessionId, int seat) =>
        Act(sessionId, (ICanastaSession s, out string? error) => s.TryPlayRedThrees(UserKey, seat, out error));

    /// <inheritdoc />
    public Task DeclareCanastaSpecialHand(string sessionId, int seat) =>
        Act(sessionId, (ICanastaSession s, out string? error) => s.TryDeclareSpecialHand(UserKey, seat, out error));

    /// <inheritdoc />
    public Task AskCanastaPartnerToGoOut(string sessionId, int seat) =>
        Act(sessionId, (ICanastaSession s, out string? error) => s.TryAskToGoOut(UserKey, seat, out error));

    /// <inheritdoc />
    public Task AnswerCanastaGoOut(string sessionId, int seat, bool approve) =>
        Act(sessionId, (ICanastaSession s, out string? error) => s.TryAnswerGoOut(UserKey, seat, approve, out error));

    /// <inheritdoc />
    public async Task CallSpit(string sessionId, int seat)
    {
        await Act(sessionId, (ISpitSession s, out string? error) => s.TryCall(UserKey, seat, timeProvider.GetUtcNow(), out error));
        if (await store.GetAsync(sessionId) is ISpitSession { CountdownEndsAt: { } endsAt } session)
        {
            _ = EndCountdownAsync(hubContext.Clients, store, notifier, timeProvider, logger, session, endsAt);
        }
    }

    /// <inheritdoc />
    public Task PlaySpitCard(string sessionId, int seat, string? card, int pile) =>
        Act(sessionId, (ISpitSession s, out string? error) => s.TryPlay(UserKey, seat, card, pile, out error));

    /// <inheritdoc />
    public Task MoveSpitCard(string sessionId, int seat, int from, int to) =>
        Act(sessionId, (ISpitSession s, out string? error) => s.TryMove(UserKey, seat, from, to, out error));

    /// <inheritdoc />
    public Task TurnUpSpitCard(string sessionId, int seat, int pile) =>
        Act(sessionId, (ISpitSession s, out string? error) => s.TryTurnUp(UserKey, seat, pile, out error));

    /// <inheritdoc />
    public async Task TakeSpitPile(string sessionId, int seat, int pile)
    {
        var before = (await store.GetAsync(sessionId) as ISpitSession)?.CountdownEndsAt;
        await Act(sessionId, (ISpitSession s, out string? error) => s.TryTakePile(UserKey, seat, pile, timeProvider.GetUtcNow(), out error));
        if (await store.GetAsync(sessionId) is ISpitSession { CountdownEndsAt: { } endsAt } session && endsAt != before)
        {
            _ = EndCountdownAsync(hubContext.Clients, store, notifier, timeProvider, logger, session, endsAt);
        }
    }

    /// <inheritdoc />
    public async Task CallSpeed(string sessionId, int seat)
    {
        await Act(sessionId, (ISpeedSession s, out string? error) => s.TryCall(UserKey, seat, timeProvider.GetUtcNow(), out error));
        if (await store.GetAsync(sessionId) is ISpeedSession { CountdownEndsAt: { } endsAt } session)
        {
            _ = EndCountdownAsync(hubContext.Clients, store, notifier, timeProvider, logger, session, endsAt);
        }
    }

    /// <inheritdoc />
    public Task PlaySpeedCard(string sessionId, int seat, string? card, int pile) =>
        Act(sessionId, (ISpeedSession s, out string? error) => s.TryPlay(UserKey, seat, card, pile, out error));

    /// <inheritdoc />
    public Task DrawSpeedCard(string sessionId, int seat) =>
        Act(sessionId, (ISpeedSession s, out string? error) => s.TryDraw(UserKey, seat, out error));

    /// <summary>
    /// Turns up the cards when a countdown ends at <paramref name="endsAt"/>, and sends the new state, in the background
    /// (the hub is gone by then, so it uses the hub context). <see cref="DisconnectedSeatsMonitor"/> also ends countdowns,
    /// e.g. after a restart.
    /// </summary>
    private static async Task EndCountdownAsync(IHubClients<IClientProxy> clients, IGameSessionStore store, ITurnNotifier notifier,
        TimeProvider timeProvider, ILogger logger, IGameSession session, DateTimeOffset endsAt)
    {
        try
        {
            if (endsAt - timeProvider.GetUtcNow() is var wait && wait > TimeSpan.Zero)
            {
                await Task.Delay(wait + TimeSpan.FromMilliseconds(20), timeProvider);
            }

            if (session.UpdateTimers(timeProvider.GetUtcNow()))
            {
                await BroadcastState(clients, store, notifier, session);
            }
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Could not end the countdown of session {SessionId}.", session.Id);
        }
    }

    /// <inheritdoc />
    public Task RevealNext(string sessionId, int revealed) =>
        Act(sessionId, (IPokerHeistSession s, out string? error) => s.TryRevealNext(UserKey, revealed, out error));

    /// <inheritdoc />
    public Task NextHeist(string sessionId, int heist) =>
        Act(sessionId, (IPokerHeistSession s, out string? error) => s.TryNextHeist(UserKey, heist, out error));

    /// <summary>
    /// Sends the session's public state to everyone in the session, and each player's private information to their
    /// own connections only, lets <paramref name="notifier"/> notify the users whose turn it has become, then saves the
    /// session. Also used outside the hub, by <see cref="DisconnectedSeatsMonitor"/>.
    /// </summary>
    internal static async Task BroadcastState(IHubClients<IClientProxy> clients, IGameSessionStore store,
        ITurnNotifier notifier, IGameSession session)
    {
        await clients.Group(SessionGroup(session.Id)).SendAsync(StateUpdated, session.GetPublicState());
        foreach (var update in session.GetPrivateUpdates())
        {
            await clients.Client(update.ConnectionId).SendAsync(PrivateStateUpdated, update.State);
        }

        // Sent in the background, so the players do not wait for Apple.
        _ = notifier.SessionChangedAsync(session);
        await store.SaveAsync(session);
    }

    /// <summary>
    /// The SignalR group of everyone who has the session's page open.
    /// </summary>
    internal static string SessionGroup(string sessionId) => $"session:{sessionId.ToUpperInvariant()}";

    /// <summary>
    /// A session action that returns false with an error message when it is refused.
    /// </summary>
    private delegate bool SessionAction<in T>(T session, out string? error);

    /// <summary>
    /// Runs an action on a session; on success, sends the new state to everyone in the session, otherwise returns the error to the caller.
    /// </summary>
    private async Task Act<T>(string sessionId, SessionAction<T> action) where T : class, IGameSession
    {
        var session = await GetSession(sessionId) as T ?? throw new HubException("That action is not available in this game");
        if (!action(session, out var error))
        {
            throw new HubException(error);
        }

        await BroadcastState(session);
    }

    /// <summary>
    /// The session with the given code; throws an error to the caller if there is none.
    /// </summary>
    private async Task<IGameSession> GetSession(string sessionId) =>
        await store.GetAsync(sessionId)
        ?? throw new HubException($"No game with code {sessionId.ToUpperInvariant()} was found. It may have ended");

    /// <summary>
    /// Sends the session's public state to everyone in the session, and saves it.
    /// </summary>
    private Task BroadcastState(IGameSession session) => BroadcastState(Clients, store, notifier, session);

    /// <summary>
    /// Sends the session's public state to everyone in the session, without saving it: for changes that are not saved,
    /// such as the observer count.
    /// </summary>
    private Task SendPublicState(IGameSession session) =>
        Clients.Group(SessionGroup(session.Id)).SendAsync(StateUpdated, session.GetPublicState());
}
