using GamesLane.Server.Games;
using GamesLane.Server.Games.Canasta;
using GamesLane.Server.Games.Hearts;
using GamesLane.Server.Games.PokerHeist;
using GamesLane.Server.Games.Spades;
using GamesLane.Server.Games.Yaniv;
using GamesLane.Server.Sessions;

namespace GamesLane.Server.Tests;

public class GameOptionsTests
{
    private const string Alice = "user:alice";
    private const string Bob = "user:bob";
    private const string Carol = "user:carol";

    private static Dictionary<string, string> Advanced => new() { [PokerHeistOptions.Mode] = "Advanced" };

    [Fact]
    public void Poker_heist_defaults_to_basic_with_all_cards_and_other_games_have_no_options()
    {
        var defaults = GameOptions.Defaults(GameType.PokerHeist);

        Assert.Equal("Basic", defaults[PokerHeistOptions.Mode]);
        Assert.Equal("1", defaults[PokerHeistOptions.FirstChallenges]);
        Assert.Equal("", defaults[PokerHeistOptions.Challenges]);
        Assert.Equal("", defaults[PokerHeistOptions.Specialists]);
        Assert.Equal("No", defaults[PokerHeistOptions.ShowHandRanking]);
        Assert.DoesNotContain("showCardTexts", defaults.Keys);
        Assert.Empty(GameOptions.For(GameType.TicTacToe));
        Assert.Empty(GameOptions.Defaults(GameType.FiveDice));
    }

    [Fact]
    public void Canasta_defaults_to_classic_four_players_and_5000_points()
    {
        var defaults = GameOptions.Defaults(GameType.Canasta);

        Assert.Equal("Classic", defaults[CanastaOptions.Variant]);
        Assert.Equal("4", defaults[CanastaOptions.Players]);
        Assert.Equal(2, CanastaOptions.All.Count);
        Assert.Equal(["Classic", "ModernAmerican"], CanastaOptions.All[0].Choices.Select(choice => choice.Value));
        Assert.Equal(["4", "2"], CanastaOptions.All[1].Choices.Select(choice => choice.Value));
        Assert.Equal(new CanastaRules(5000), CanastaOptions.RulesFrom(defaults));
        Assert.Equal(new CanastaRules(5000), CanastaOptions.RulesFrom(new Dictionary<string, string> { ["target"] = "3000" }));
    }

    [Fact]
    public void Modern_American_Canasta_is_for_four_players_and_8500_points()
    {
        var options = new Dictionary<string, string>
        {
            [CanastaOptions.Variant] = "ModernAmerican", [CanastaOptions.Players] = "2",
        };

        Assert.Equal(4, CanastaOptions.PlayerCount(options));
        Assert.Equal(new CanastaRules(8500, CanastaVariant.ModernAmerican), CanastaOptions.RulesFrom(options));
    }

    [Fact]
    public void Yaniv_defaults_follow_the_standard_rules_and_each_option_sets_its_rule()
    {
        var defaults = GameOptions.Defaults(GameType.Yaniv);

        Assert.Equal(new YanivRules(), YanivOptions.RulesFrom(defaults));
        Assert.Equal(
            new YanivRules(YanivEndMode.Score, 200, 5, ExtraTurns: false, CallerWinsTies: false, JokersInSets: false,
                YanivBonusAt.Hundreds, YanivBonusBy.Half),
            YanivOptions.RulesFrom(defaults));
        Assert.Equal(
            new YanivRules(YanivEndMode.OneRound, 150, 7, true, true, true, YanivBonusAt.Fifties, YanivBonusBy.Fifty),
            YanivOptions.RulesFrom(new Dictionary<string, string>
            {
                [YanivOptions.End] = "OneRound", [YanivOptions.Target] = "150", [YanivOptions.CallLimit] = "7",
                [YanivOptions.ExtraTurns] = "Yes", [YanivOptions.Tie] = "CallerWins", [YanivOptions.Jokers] = "StraightOrSet",
                [YanivOptions.BonusAt] = "Fifties", [YanivOptions.BonusBy] = "Fifty",
            }));
        Assert.Equal(["end", "target", "callLimit", "extraTurns", "tie", "jokers", "bonusAt", "bonusBy"],
            YanivOptions.All.Select(option => option.Key));
        Assert.Equal(["100", "150", "200", "300"], YanivOptions.All.Single(o => o.Key == YanivOptions.Target).Choices.Select(c => c.Value).Order());
        foreach (var option in YanivOptions.All.Where(o => o.Key is "target" or "bonusAt" or "bonusBy"))
        {
            Assert.Equal("end", option.ShownWhen!.Key);
            Assert.Equal(["Score"], option.ShownWhen.Values);
        }
    }

    [Fact]
    public void Hearts_defaults_to_any_card_on_the_first_trick_and_the_shooter_choosing()
    {
        Assert.Equal(new HeartsRules(), HeartsOptions.RulesFrom(GameOptions.Defaults(GameType.Hearts)));
        Assert.Equal(new HeartsRules(NoPointsOnFirstTrick: false, ShooterChooses: true), new HeartsRules());
        Assert.Equal(new HeartsRules(true, false), HeartsOptions.RulesFrom(new Dictionary<string, string>
        {
            [HeartsOptions.FirstTrick] = "NoPoints", [HeartsOptions.Moon] = "ToOthers",
        }));
    }

    [Fact]
    public void Spades_defaults_to_nil_without_blind_nil_and_without_a_losing_score()
    {
        var defaults = GameOptions.Defaults(GameType.Spades);
        Assert.Equal(new SpadesRules(), SpadesOptions.RulesFrom(defaults));
        Assert.Equal(new SpadesRules(Nil: true, BlindNil: false, BlindNilOnlyBehind: false, BlindNilExchange: true, LosingScore: null), new SpadesRules());
        Assert.Equal(["No", "Yes", "Behind"], SpadesOptions.All[1].Choices.Select(choice => choice.Value));
        Assert.Equal(["None", "-500", "-200"], SpadesOptions.All[3].Choices.Select(choice => choice.Value));

        Assert.Equal(new SpadesRules(true, true, true, false, -200), SpadesOptions.RulesFrom(new Dictionary<string, string>
        {
            [SpadesOptions.Nil] = "Yes", [SpadesOptions.BlindNil] = "Behind", [SpadesOptions.BlindNilExchange] = "None",
            [SpadesOptions.LosingScore] = "-200",
        }));
        Assert.Equal(new SpadesRules(false), SpadesOptions.RulesFrom(new Dictionary<string, string>
        {
            [SpadesOptions.Nil] = "No", [SpadesOptions.BlindNil] = "Yes",
        }));
    }

    [Fact]
    public void The_blind_nil_card_exchange_is_shown_only_when_blind_nil_is_allowed()
    {
        var exchange = SpadesOptions.All.Single(option => option.Key == SpadesOptions.BlindNilExchange);
        Assert.Equal(new GameOptionCondition(SpadesOptions.BlindNil, "Yes", "Behind").Key, exchange.ShownWhen!.Key);
        Assert.Equal(["Yes", "Behind"], exchange.ShownWhen.Values);
        Assert.Equal(SpadesOptions.Nil, SpadesOptions.All.Single(option => option.Key == SpadesOptions.BlindNil).ShownWhen!.Key);
    }

    [Theory]
    [InlineData(PokerHeistOptions.Challenges)]
    [InlineData(PokerHeistOptions.Specialists)]
    public void Every_card_choice_has_the_cards_picture(string key)
    {
        var option = GameOptions.For(GameType.PokerHeist).Single(o => o.Key == key);

        Assert.All(option.Choices, c => Assert.Equal($"/images/poker-heist/{c.Value}.svg", c.Image));
        Assert.All(GameOptions.For(GameType.PokerHeist).Where(o => o.Kind == GameOptionKind.Choice).SelectMany(o => o.Choices),
            c => Assert.Null(c.Image));
    }

    // Pages show an option only when the option it depends on, shown before it, has one of the condition's values.
    [Fact]
    public void Every_condition_names_an_earlier_option_and_some_of_its_choices()
    {
        foreach (var type in Enum.GetValues<GameType>())
        {
            var options = GameOptions.For(type);
            foreach (var (option, index) in options.Select((o, i) => (o, i)).Where(x => x.o.ShownWhen is not null))
            {
                var condition = option.ShownWhen!;
                var source = options.Take(index).SingleOrDefault(o => o.Key == condition.Key);
                Assert.True(source is not null, $"{type}: {option.Key} depends on {condition.Key}, which is not shown before it.");
                Assert.NotEmpty(condition.Values);
                Assert.All(condition.Values, value => Assert.Contains(value, source.Choices.Select(c => c.Value)));
            }
        }
    }

    [Theory]
    [InlineData("blackout,noise-sensors", true)]
    [InlineData("", true)]
    [InlineData("investor", false)]
    [InlineData("blackout,blackout", false)]
    [InlineData("no-such-card", false)]
    public void Card_sets_list_only_their_own_cards_once(string turnedOff, bool valid)
    {
        var values = new Dictionary<string, string> { [PokerHeistOptions.Challenges] = turnedOff };

        Assert.Equal(valid, GameOptions.TryValidate(GameType.PokerHeist, values, out _, out _));
    }

    [Fact]
    public void Saved_card_sets_keep_known_cards_in_order_and_drop_removed_ones()
    {
        var saved = new Dictionary<string, string> { [PokerHeistOptions.Challenges] = "blackout,removed-card,quick-access" };

        Assert.Equal("quick-access,blackout", GameOptions.Normalize(GameType.PokerHeist, saved)[PokerHeistOptions.Challenges]);
    }

    [Fact]
    public void Validation_refuses_unknown_options_and_values()
    {
        Assert.False(GameOptions.TryValidate(GameType.PokerHeist, new Dictionary<string, string> { ["speed"] = "Fast" }, out _, out var error));
        Assert.Equal("This game has no option 'speed'.", error);
        Assert.False(GameOptions.TryValidate(GameType.PokerHeist, new Dictionary<string, string> { [PokerHeistOptions.Mode] = "Expert" }, out _, out error));
        Assert.Equal("'Expert' is not a choice for Mode.", error);
    }

    [Fact]
    public void Validation_fills_in_defaults_for_options_left_out()
    {
        Assert.True(GameOptions.TryValidate(GameType.PokerHeist, new Dictionary<string, string>(), out var normalized, out _));
        Assert.Equal("Basic", normalized[PokerHeistOptions.Mode]);
    }

    [Fact]
    public void Saved_options_keep_valid_values_and_drop_the_rest()
    {
        var saved = new Dictionary<string, string> { [PokerHeistOptions.Mode] = "Advanced", ["removed"] = "x" };
        var normalized = GameOptions.Normalize(GameType.PokerHeist, saved);
        Assert.Equal("Advanced", normalized[PokerHeistOptions.Mode]);
        Assert.DoesNotContain("removed", normalized.Keys);

        var outdated = new Dictionary<string, string> { [PokerHeistOptions.Mode] = "Expert" };
        Assert.Equal("Basic", GameOptions.Normalize(GameType.PokerHeist, outdated)[PokerHeistOptions.Mode]);
    }

    [Fact]
    public void Anyone_in_the_session_changes_options_in_the_lobby_and_everyone_sees_them()
    {
        var session = Seated(new PokerHeistSession("ABC123"));

        Assert.True(session.TrySetOptions(Carol, Advanced, out var error), error);

        var state = session.GetPublicState();
        Assert.Equal("Advanced", state.Options[PokerHeistOptions.Mode]);
        Assert.Equal(PokerHeistOptions.Mode, state.OptionList[0].Key);
    }

    [Fact]
    public void Options_cannot_change_during_a_game_and_the_game_uses_the_chosen_mode()
    {
        var session = Seated(new PokerHeistSession("ABC123"));
        session.TrySetOptions(Alice, Advanced, out _);
        session.TryNewGame(Alice, 0, out _);

        Assert.Equal(PokerHeistMode.Advanced, Assert.IsType<PokerHeistState>(session.GetPublicState().Game).Mode);
        Assert.False(session.TrySetOptions(Alice, new Dictionary<string, string>(), out var error));
        Assert.Equal("Options can only be changed in the lobby", error);
    }

    [Fact]
    public void Saved_preferences_become_the_sessions_options()
    {
        var session = new PokerHeistSession("ABC123");
        session.UseSavedOptions(Advanced);
        Assert.Equal("Advanced", session.GetPublicState().Options[PokerHeistOptions.Mode]);

        session.UseSavedOptions(null);
        Assert.Equal("Basic", session.GetPublicState().Options[PokerHeistOptions.Mode]);
    }

    [Fact]
    public void Games_without_options_accept_only_no_options()
    {
        var session = new TicTacToeSession("ABC123");
        session.TryTakeSeat(Alice, new PlayerProfile("Alice", "🦊"), "conn-a", 0, out _);

        Assert.True(session.TrySetOptions(Alice, null, out _));
        Assert.False(session.TrySetOptions(Alice, Advanced, out _));
        Assert.Empty(session.GetPublicState().Options);
    }

    private static PokerHeistSession Seated(PokerHeistSession session)
    {
        session.TryTakeSeat(Alice, new PlayerProfile("Alice", "🦊"), "conn-a", 0, out _);
        session.TryTakeSeat(Bob, new PlayerProfile("Bob", "🐼"), "conn-b", 1, out _);
        session.TryTakeSeat(Bob, new PlayerProfile("Bob", "🐼"), "conn-b", 2, out _);
        return session;
    }
}
