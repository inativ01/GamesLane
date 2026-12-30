using System.Buffers.Binary;
using System.Text.Json;
using System.Text.RegularExpressions;
using GamesLane.Server.Games.RichManPoorMan;
using GamesLane.Server.Moderation;
using GamesLane.Server.Notifications;
using GamesLane.Server.Sessions;

namespace GamesLane.Server.Tests;

// Checks the translation files in wwwroot/lang against each other, the languages in i18n.js, the pages, the
// translated help, the app manifest, the main screen's pictures and tabs, the sounds, dark mode, and the iPhone app's
// notifications.
public partial class TranslationsTests
{
    private static readonly string Wwwroot = FindWwwroot();

    // The languages in i18n.js other than English, whose texts are the keys.
    private static readonly string[] Translated = LanguageCodes().Where(code => code != "en").ToArray();

    public static TheoryData<string> TranslatedLanguages => new(Translated.Where(code => code != "he"));

    [GeneratedRegex(@"""((?:[^""\\]|\\.)*)""\s*:\s*""((?:[^""\\]|\\.)*)""")]
    private static partial Regex Entry();

    [GeneratedRegex(@"(?<![\w.$])t\(""((?:[^""\\]|\\.)*)""")]
    private static partial Regex TranslatedText();

    [GeneratedRegex(@"\{(\w+)\}")]
    private static partial Regex Placeholder();

    [GeneratedRegex(@"const (SPOKEN_SINGLES|SPOKEN_GROUPS|SPOKEN_VALUES) = \{(.*?)\};", RegexOptions.Singleline)]
    private static partial Regex SpokenTable();

    [GeneratedRegex(@"""([^""]+)""")]
    private static partial Regex Quoted();

    [GeneratedRegex(@"code: ""([\w-]+)""")]
    private static partial Regex LanguageCode();

    [GeneratedRegex(@"flag: ""([^""]+)""")]
    private static partial Regex LanguageFlag();

    [GeneratedRegex(@"<details class=""help-section"" id=""help-([a-z-]+)""")]
    private static partial Regex HelpSection();

    [GeneratedRegex(@"^    ""?([\w-]+)""?: \{ title:", RegexOptions.Multiline)]
    private static partial Regex OfflineTexts();

    [GeneratedRegex(@"(?:src|srcset)=""(images/[^"" ]+)")]
    private static partial Regex ImageSource();

    [Theory]
    [MemberData(nameof(TranslatedLanguages))]
    public void Each_language_translates_the_same_texts_as_hebrew(string code)
    {
        var hebrew = Translations("he").Keys.ToHashSet();
        var other = Translations(code).Keys.ToHashSet();

        Assert.Empty(hebrew.Except(other));
        Assert.Empty(other.Except(hebrew));
    }

    // Every text the pages give to t() as it is, e.g. t("Log in").
    [Fact]
    public void Every_text_of_the_page_scripts_is_translated()
    {
        var texts = Directory.GetFiles(Wwwroot, "*.js")
            .SelectMany(file => TranslatedText().Matches(File.ReadAllText(file)).Select(match => match.Groups[1].Value))
            .Distinct()
            .ToArray();
        Assert.True(texts.Length > 100, $"Only {texts.Length} texts were found.");
        foreach (var code in Translated)
        {
            var translations = Translations(code);
            Assert.All(texts, text => Assert.True(translations.ContainsKey(text), $"{code}: \"{text}\" is not translated."));
        }
    }

    [Fact]
    public void Board_game_errors_and_empty_point_are_translated()
    {
        string[] texts =
        [
            "Empty", "That pit is outside the board", "That pit is empty",
            "That square is outside the board", "That is not your piece",
            "You must remove an opponent's piece first", "You cannot place a piece now",
            "That point is not empty", "You must place all your pieces first",
            "You can only move to an adjacent point", "You have not formed a mill",
            "That is not an opponent's piece",
            "You cannot remove a piece in a mill while another piece is outside a mill",
        ];
        foreach (var code in Translated)
        {
            var translations = Translations(code);
            foreach (var text in texts)
            {
                Assert.True(translations.ContainsKey(text), $"{code}: \"{text}\" is not translated.");
            }
        }
    }

    [Fact]
    public void Spit_and_Speed_options_messages_and_scores_are_translated()
    {
        var options = new[] { GameType.Speed, GameType.Spit }.SelectMany(Games.GameOptions.For)
            .SelectMany(option => new[] { option.Label }.Concat(option.Choices.SelectMany(c => new[] { c.Label, c.Hint })))
            .Where(text => text is not null && !text.StartsWith("First to ", StringComparison.Ordinal))
            .Select(text => text!);
        string[] texts =
        [
            .. options,
            "First to {n} points", "Game after game, until a player has scored that many points",
            "A card can still be drawn", "Cards are drawn for you", "Your hand is full", "Your draw pile is empty",
            "That pile is taken", "You have taken a pile", "Move a card to an empty place",
            "Tap your draw pile to draw a card", "Tap a centre pile", "Taking the piles…", "The first to tap a pile takes it",
            "You win and score 1 point", "{name} wins and scores 1 point", "You win and score {n} points",
            "{name} wins and scores {n} points", "Points: {n}",
        ];
        foreach (var code in Translated)
        {
            var translations = Translations(code);
            foreach (var text in texts.Distinct())
            {
                Assert.True(translations.ContainsKey(text), $"{code}: \"{text}\" is not translated.");
                Assert.False(translations[text].TrimEnd().EndsWith('.'), $"{code}: \"{text}\" ends with a full stop.");
            }
        }
    }

    [Fact]
    public void Rummy_options_are_translated()
    {
        var texts = Games.GameOptions.For(GameType.TileRummy).Concat(Games.GameOptions.For(GameType.ClassicRummy))
            .Where(option => option.Key == Games.Rummy.RummyOptions.Values)
            .SelectMany(option => new[] { option.Label }.Concat(option.Choices.SelectMany(c => new[] { c.Label, c.Hint! })));
        foreach (var code in Translated)
        {
            var translations = Translations(code);
            foreach (var text in texts)
            {
                Assert.True(translations.ContainsKey(text), $"{code}: \"{text}\" is not translated.");
                Assert.False(translations[text].TrimEnd().EndsWith('.'), $"{code}: \"{text}\" ends with a full stop.");
            }
        }
    }

    [Fact]
    public void Every_round_banner_and_match_text_is_translated()
    {
        var texts = Directory.GetFiles(Path.Combine(Wwwroot, "..", "Sessions"), "*.cs")
            .SelectMany(file => CelebrationCalls(File.ReadAllText(file)))
            .SelectMany(call => PlainText().Matches(InterpolatedText().Replace(call, "")).Select(text => text.Groups[1].Value))
            .Where(text => text.Contains(' '))
            .Concat(["Game end", "One game", "First to {n} wins", "Endless", "One game, then play again",
                "Game after game, until a player has won that many", "Game after game, until the players leave",
                "This round is not finished yet", "The game is over", "The crew wins!", "The alarm went off", "Well played"])
            .Distinct()
            .ToArray();
        Assert.True(texts.Length > 40, $"Only {texts.Length} texts were found.");
        foreach (var code in Translated)
        {
            var translations = Translations(code);
            foreach (var text in texts)
            {
                Assert.True(translations.ContainsKey(text), $"{code}: \"{text}\" is not translated.");
            }
        }
    }

    // The calls to the Celebrations helpers that make round banners, each up to its closing parenthesis.
    private static IEnumerable<string> CelebrationCalls(string source)
    {
        foreach (Match start in CelebrationCall().Matches(source))
        {
            var depth = 0;
            var inText = false;
            for (var i = start.Index + start.Length - 1; i < source.Length; i++)
            {
                var c = source[i];
                if (c == '"' && source[i - 1] != '\\')
                {
                    inText = !inText;
                }
                else if (!inText && c == '(')
                {
                    depth++;
                }
                else if (!inText && c == ')' && --depth == 0)
                {
                    yield return source[start.Index..(i + 1)];
                    break;
                }
            }
        }
    }

    [GeneratedRegex(@"Celebrations\.(?:Won|WonBy|Cheer|Setback|Quiet|Shared)\(")]
    private static partial Regex CelebrationCall();

    [GeneratedRegex(@"""((?:[^""\\]|\\.)*)""")]
    private static partial Regex PlainText();

    [GeneratedRegex(@"\$""(?:[^""\\]|\\.)*""")]
    private static partial Regex InterpolatedText();

    [Fact]
    public void Translations_use_only_the_varying_parts_of_their_text()
    {
        foreach (var code in Translated)
        {
            var table = Translations(code);
            foreach (var (key, value) in table)
            {
                Assert.True(Names(value).IsSubsetOf(Names(key)), $"{code}: \"{value}\" has a varying part that \"{key}\" does not have.");
            }
        }
    }

    [Fact]
    public void Rich_man_poor_man_reads_every_throw_size_and_card_value_aloud_in_every_language()
    {
        var tables = SpokenTable().Matches(File.ReadAllText(Path.Combine(Wwwroot, "rich-man-poor-man.js")))
            .ToDictionary(match => match.Groups[1].Value, match => Quoted().Matches(match.Groups[2].Value).Select(m => m.Groups[1].Value).ToList());
        var singles = tables["SPOKEN_SINGLES"];
        var groups = tables["SPOKEN_GROUPS"];
        var values = tables["SPOKEN_VALUES"];

        Assert.Equal(RichManPoorManRules.CardsPerPlayer, singles.Count);
        Assert.All(singles, single => Assert.Empty(Names(single)));
        Assert.Equal(RichManPoorManRules.MaxPlayers - 1, groups.Count);
        Assert.All(groups, group => Assert.Equal(["card"], Names(group)));
        Assert.Equal(RichManPoorManRules.CardsPerPlayer, values.Count);
        foreach (var code in Translated)
        {
            var table = Translations(code);
            Assert.All(singles.Concat(groups).Concat(values), key => Assert.True(table.ContainsKey(key), $"{code}: \"{key}\" is not translated."));
            Assert.All(groups, group => Assert.Contains("{card}", table[group]));
        }
    }

    [Fact]
    public void Every_language_has_its_flag_and_every_translated_page_loads_all_languages()
    {
        var i18n = File.ReadAllText(Path.Combine(Wwwroot, "i18n.js"));
        Assert.All(LanguageFlag().Matches(i18n), match => Assert.True(File.Exists(Path.Combine(Wwwroot, match.Groups[1].Value))));

        var pages = Directory.GetFiles(Wwwroot, "*.html").Where(page => File.ReadAllText(page).Contains("lang/")).ToList();
        Assert.NotEmpty(pages);
        foreach (var page in pages)
        {
            var html = File.ReadAllText(page);
            Assert.All(Translated, code => Assert.Contains($"<script src=\"lang/{code}.js\"></script>", html));
        }
    }

    [Fact]
    public void The_privacy_policy_is_only_in_English_and_the_main_screen_links_to_it()
    {
        Assert.True(File.Exists(Path.Combine(Wwwroot, "privacy.html")));
        Assert.Empty(Directory.GetFiles(Wwwroot, "privacy.*.html"));
        Assert.Contains("<a id=\"privacy-link\" href=\"/privacy.html\"", File.ReadAllText(Path.Combine(Wwwroot, "index.html")));
        Assert.DoesNotContain("privacy-link", File.ReadAllText(Path.Combine(Wwwroot, "home.js")));
    }

    [Fact]
    public void The_terms_of_use_are_only_in_English_and_the_main_screen_links_to_them()
    {
        Assert.Contains("There is no tolerance for objectionable content or abusive users", File.ReadAllText(Path.Combine(Wwwroot, "terms.html")));
        Assert.Empty(Directory.GetFiles(Wwwroot, "terms.*.html"));
        Assert.Contains("<a id=\"terms-link\" href=\"/terms.html\"", File.ReadAllText(Path.Combine(Wwwroot, "index.html")));
    }

    [Fact]
    public void Every_report_reason_and_moderation_error_is_translated()
    {
        string[] texts =
        [
            "Offensive language", "Harassment or threats", "Offensive name or picture", "Something else",
            "Your message has words that are not allowed", ContentFilter.NameError, ModerationService.BannedError,
            "Choose a reason", "You cannot report or block yourself", "This player is no longer in the game",
            "You have sent several reports. Try again in an hour",
        ];
        foreach (var code in Translated)
        {
            Assert.Empty(texts.Except(Translations(code).Keys));
        }
    }

    [Fact]
    public void Every_language_has_the_help_with_the_same_sections()
    {
        var english = File.ReadAllText(Path.Combine(Wwwroot, "help.html"));
        foreach (var code in Translated)
        {
            var path = Path.Combine(Wwwroot, $"help.{code}.html");
            Assert.True(File.Exists(path), $"help.{code}.html is missing.");
            var help = File.ReadAllText(path);
            Assert.Contains($"<html lang=\"{code}\"", help);
            Assert.Equal(HelpSections(english), HelpSections(help));
            foreach (var tag in new[] { "<details", "<h4>", "<li>" })
            {
                Assert.True(Count(english, tag) == Count(help, tag), $"help.{code}.html has a different number of {tag} than help.html.");
            }
        }
    }

    // The help panel opens the section named after the page (e.g. help-yaniv on /yaniv.html), and help-lobby in the lobby.
    [Fact]
    public void The_help_has_a_section_for_the_main_screen_the_lobby_and_every_game()
    {
        var games = Enum.GetValues<GameType>().Select(type => GameSessionStore.PageFor(type).Trim('/').Replace(".html", ""));
        var expected = new[] { "main-screen", "lobby" }.Concat(games).Order();

        Assert.Equal(expected, HelpSections(File.ReadAllText(Path.Combine(Wwwroot, "help.html"))).Order());
    }

    // The site is installable as an app: every page links the manifest, whose icons exist at the sizes it states, and
    // the service worker's offline page has a text for every language.
    [Fact]
    public void Every_page_links_the_app_manifest_whose_icons_and_offline_texts_are_complete()
    {
        foreach (var page in Directory.GetFiles(Wwwroot, "*.html"))
        {
            Assert.Contains("<link rel=\"manifest\" href=\"/manifest.webmanifest\">", File.ReadAllText(page));
        }

        using var manifest = JsonDocument.Parse(File.ReadAllText(Path.Combine(Wwwroot, "manifest.webmanifest")));
        var icons = manifest.RootElement.GetProperty("icons").EnumerateArray().ToList();
        Assert.Contains(icons, icon => icon.GetProperty("sizes").GetString() == "192x192");
        Assert.Contains(icons, icon => icon.GetProperty("sizes").GetString() == "512x512" && icon.GetProperty("purpose").GetString() == "maskable");
        foreach (var icon in icons)
        {
            var png = File.ReadAllBytes(Path.Combine(Wwwroot, icon.GetProperty("src").GetString()!.TrimStart('/')));
            var size = BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(16));
            Assert.Equal(icon.GetProperty("sizes").GetString(), $"{size}x{BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(20))}");
        }

        var offline = OfflineTexts().Matches(File.ReadAllText(Path.Combine(Wwwroot, "sw.js"))).Select(match => match.Groups[1].Value);
        Assert.Equal(LanguageCodes().Order(), offline.Order());
    }

    // Every page draws to the screen's edges on a phone (under the status bar in the iPhone app, the home indicator and
    // the notch), so backgrounds fill the screen; styles.css keeps the pages' content clear of them. The
    // black-translucent status bar is not used: iOS draws a blur over it in an installed web app.
    [Fact]
    public void Every_page_draws_to_the_screen_edges()
    {
        foreach (var page in Directory.GetFiles(Wwwroot, "*.html"))
        {
            var html = File.ReadAllText(page);
            Assert.Contains("<meta name=\"viewport\" content=\"width=device-width, initial-scale=1, viewport-fit=cover\">", html);
            Assert.DoesNotContain("apple-mobile-web-app-status-bar-style", html);
        }

        var styles = File.ReadAllText(Path.Combine(Wwwroot, "styles.css"));
        foreach (var side in new[] { "top", "right", "bottom", "left" })
        {
            Assert.Contains($"env(safe-area-inset-{side})", styles);
        }
    }

    // The main screen's pictures (the GamesLane name and the games, and its background pictures in styles.css) are all
    // in wwwroot/images.
    [Fact]
    public void Every_picture_on_the_main_screen_exists()
    {
        var sources = ImageSource().Matches(File.ReadAllText(Path.Combine(Wwwroot, "index.html"))).Select(match => match.Groups[1].Value).ToList();
        var styles = File.ReadAllText(Path.Combine(Wwwroot, "styles.css"));
        Assert.Contains("url(\"images/menu-landscape.jpg\")", styles);
        Assert.Contains("url(\"images/menu-portrait.jpg\")", styles);
        sources.AddRange(["images/menu-landscape.jpg", "images/menu-portrait.jpg"]);
        Assert.All(sources, source => Assert.True(File.Exists(Path.Combine(Wwwroot, source)), $"{source} is missing."));
    }

    // There is no splash screen, and the way back to the main screen in the top bar is always 🏠 Main Lobby, never the GamesLane name.
    [Fact]
    public void There_is_no_splash_screen_and_the_house_goes_to_the_main_screen()
    {
        Assert.DoesNotContain("splash", File.ReadAllText(Path.Combine(Wwwroot, "index.html")));
        Assert.DoesNotContain("splash", File.ReadAllText(Path.Combine(Wwwroot, "styles.css")));
        Assert.DoesNotContain("splash", File.ReadAllText(Path.Combine(Wwwroot, "common.js")));
        foreach (var page in Directory.GetFiles(Wwwroot, "*.html"))
        {
            var html = File.ReadAllText(page);
            Assert.All(Regex.Matches(html, @"<a [^>]*class=""home-link""[^>]*>").Select(match => match.Value),
                link => Assert.Contains(@"href=""/""", link));
            Assert.DoesNotMatch(@"<a [^>]*>\s*<img[^>]*images/name\.png", html);
        }
    }

    // The main menu has a private games tab, shown at first, and a public games tab; the tab last chosen is kept.
    [Fact]
    public void The_main_menu_has_a_private_and_a_public_tab()
    {
        var html = File.ReadAllText(Path.Combine(Wwwroot, "index.html"));
        Assert.Contains("data-tab=\"private\"", html);
        Assert.Contains("data-tab=\"public\"", html);
        Assert.Matches(@"id=""menu-public""[^>]*hidden", html);
        Assert.DoesNotMatch(@"id=""menu-private""[^>]*hidden", html);
        var home = File.ReadAllText(Path.Combine(Wwwroot, "home.js"));
        Assert.Contains("localStorage.setItem(MENU_TAB_KEY", home);
        Assert.Contains(": \"private\");", home);
        Assert.DoesNotContain("/api/game-order", home);
        Assert.DoesNotContain("/api/games/popular", home);
    }

    // Run as a TV opens the web TV app from the main screen, only on screens wider than a phone held upright.
    [Fact]
    public void The_main_screen_offers_to_run_as_a_tv_on_wide_screens()
    {
        var html = File.ReadAllText(Path.Combine(Wwwroot, "index.html"));
        var home = File.ReadAllText(Path.Combine(Wwwroot, "home.js"));

        Assert.Matches(@"<div id=""run-as-tv""[^>]* hidden>", html);
        Assert.Contains(@"<a id=""run-as-tv-link"" class=""button"" href=""/tv.html""", html);
        Assert.True(html.IndexOf("id=\"menu\"", StringComparison.Ordinal) < html.IndexOf("id=\"run-as-tv\"", StringComparison.Ordinal));
        Assert.Contains("matchMedia(\"(min-width: 601px)\")", home);
        Assert.Contains(@"$(""run-as-tv-link"").addEventListener(""click"", async (event) =>", home);
        Assert.Contains(@"location.href = `/tv.html?name=${encodeURIComponent(name)}`;", home);
        Assert.Contains("TV_GAME_PAGES", File.ReadAllText(Path.Combine(Wwwroot, "tv.js")));
        Assert.True(File.Exists(Path.Combine(Wwwroot, "tv.html")));
    }

    // A game page that gets no answer in time when the user leaves for the main screen passes the game's code as ?leave,
    // and the main screen gives up the seats itself; on the main screen, 🏠 Main Lobby closes the list of games.
    [Fact]
    public void Leaving_for_the_main_screen_always_gets_there()
    {
        var common = File.ReadAllText(Path.Combine(Wwwroot, "common.js"));
        var home = File.ReadAllText(Path.Combine(Wwwroot, "home.js"));
        Assert.Matches(@"const LEAVE_WAIT_MS = \d+;", common);
        Assert.Contains("url.searchParams.set(\"leave\", sessionId);", common);
        Assert.Contains("params.get(\"leave\")", home);
        Assert.Contains("connection.invoke(\"LeaveSession\", leftSessionId)", home);
        Assert.Contains("$(\"home-link\").addEventListener(\"click\"", home);
    }

    [Fact]
    public void Game_options_dialog_initially_focuses_its_heading()
    {
        var common = File.ReadAllText(Path.Combine(Wwwroot, "common.js"));
        var dialog = Regex.Match(common, @"function openOptionsDialog\(\) \{.*?const form = dialog\.querySelector", RegexOptions.Singleline).Value;

        Assert.NotEmpty(dialog);
        Assert.Contains("<h2 tabindex=\"-1\" autofocus>${t(\"Game options\")}</h2>", dialog);
    }

    // The web TV app opens each game's page (the server's PageFor) in its frame, as a TV (?display=tv): the page then
    // logs in with the TV's token, is in the user's language, and never becomes a guest.
    [Fact]
    public void The_web_tv_app_shows_every_game_on_its_page_as_a_tv()
    {
        var tv = File.ReadAllText(Path.Combine(Wwwroot, "tv.js"));
        var pages = Regex.Match(tv, @"const TV_GAME_PAGES = \{(.*?)\};", RegexOptions.Singleline).Groups[1].Value;
        var listed = Regex.Matches(pages, @"(\w+): ""([^""]+)""").ToDictionary(match => match.Groups[1].Value, match => match.Groups[2].Value);
        Assert.Equal(Enum.GetValues<GameType>().ToDictionary(type => type.ToString(), GameSessionStore.PageFor), listed);
        Assert.Contains("display: \"tv\", lang: languageCode", tv);

        var common = File.ReadAllText(Path.Combine(Wwwroot, "common.js"));
        Assert.Contains("const tvDisplay = params.get(\"display\") === \"tv\";", common);
        Assert.Contains("if (tvDisplay) return localStorage.getItem(TV_TOKEN_KEY)", common);
        Assert.Contains("!account.signedIn && !tvDisplay", common);
        Assert.Contains("const TV_TOKEN_KEY = \"tvToken\";", tv);
        Assert.Contains("query.get(\"display\") === \"tv\" ? query.get(\"lang\")", File.ReadAllText(Path.Combine(Wwwroot, "i18n.js")));
    }

    // The web TV app shows the TV background (without text) with the GamesLane name above the pairing panel.
    [Fact]
    public void The_web_tv_app_shows_the_tv_background_and_the_gameslane_name()
    {
        var html = File.ReadAllText(Path.Combine(Wwwroot, "tv.html"));
        var styles = File.ReadAllText(Path.Combine(Wwwroot, "styles.css"));
        Assert.Contains("<img class=\"tv-name\" src=\"images/name.png\"", html);
        Assert.True(html.IndexOf("class=\"tv-name\"", StringComparison.Ordinal) < html.IndexOf("id=\"tv-panel\"", StringComparison.Ordinal));
        Assert.Contains("url(\"images/tv-background.png\")", styles);
        Assert.True(File.Exists(Path.Combine(Wwwroot, "images", "tv-background.png")));
        Assert.True(File.Exists(Path.Combine(Wwwroot, "images", "name.png")));
    }

    // The profile saves each change at once, with no Save or Cancel at the bottom: it closes with ✕, has Log out in the
    // account card, and folds the preferences (closed when it opens) and the TVs, whose texts are translated in every
    // language.
    [Fact]
    public void The_profile_saves_each_change_and_folds_the_preferences_and_tvs()
    {
        var common = File.ReadAllText(Path.Combine(Wwwroot, "common.js"));
        var profile = Regex.Match(common, @"function openProfileDialog\([^)]*\) \{.*?\n\}", RegexOptions.Singleline).Value;
        Assert.NotEmpty(profile);
        Assert.DoesNotContain("profile-actions", profile);
        Assert.Contains("class=\"profile-close\" data-close", profile);
        Assert.Contains("preferences.forEach((input) => input.addEventListener(\"change\", savePreference));", profile);
        Assert.True(profile.IndexOf("data-logout", StringComparison.Ordinal) < profile.IndexOf("data-icons", StringComparison.Ordinal));
        Assert.Contains("<details class=\"profile-fold\" data-preferences>", profile);
        Assert.Contains("<details class=\"profile-fold profile-tvs\" data-tvs>", profile);
        Assert.Contains("section.open = pairing || Boolean(sessionStorage.getItem(WATCH_TV_KEY));", common);

        string[] texts = ["Pair a TV with the code it shows, then turn on Watch on TV: the games you open in this tab also show on it",
            "Pair a TV", "Watching on {name}", "{n} paired", "Close", "Save", "Cancel"];
        foreach (var code in Translated)
        {
            var table = Translations(code);
            Assert.All(texts, text => Assert.True(table.ContainsKey(text), $"{code}: \"{text}\" is not translated."));
        }
    }

    // On every game page, the game code is a button that opens the invite dialog (the QR code of the invite link, the
    // code, and Share… or Copy link); the lobby shows the invite itself, made by common.js; the ☰ menu has none.
    [Fact]
    public void The_game_code_button_opens_the_invite_dialog()
    {
        foreach (var page in GamePages())
        {
            var html = File.ReadAllText(Path.Combine(Wwwroot, page));
            Assert.Contains("<button type=\"button\" class=\"code\"", html);
            Assert.DoesNotContain("id=\"invite\"", html);
            Assert.DoesNotContain("id=\"copy-link\"", html);
            Assert.DoesNotContain("id=\"share-link\"", html);
        }

        var common = File.ReadAllText(Path.Combine(Wwwroot, "common.js"));
        Assert.Contains("code.addEventListener(\"click\", () => openInviteDialog(sessionId, joinUrl));", common);
        Assert.Contains("src=\"/api/tv/qr?text=${encodeURIComponent(joinUrl)}\"", common);
        Assert.Contains("typeof appPlugin?.share === \"function\" ? (data) => appPlugin.share(data)", common);
        Assert.Contains(": navigator.share ? (data) => navigator.share(data) : null;", common);
        Assert.Contains("copyButton(joinUrl, t(\"Copy link\")", common);
        Assert.DoesNotContain("inviteRow", common);
        Assert.DoesNotContain("$(\"invite\")", common);
    }

    // The game pages, from the server's PageFor.
    private static IEnumerable<string> GamePages() =>
        Enum.GetValues<GameType>().Select(type => SharedPages.FileFor(GameSessionStore.PageFor(type)).TrimStart('/')).Distinct();

    // On iPhones, the sounds play as background sounds: they do not stop music or a podcast that is playing.
    [Fact]
    public void Sounds_do_not_stop_other_audio()
    {
        Assert.Contains("navigator.audioSession.type = \"ambient\";", File.ReadAllText(Path.Combine(Wwwroot, "common.js")));
        foreach (var script in Directory.GetFiles(Wwwroot, "*.js"))
        {
            Assert.DoesNotContain("\"playback\"", File.ReadAllText(script));
        }
    }

    // Every sound a page plays by name is one of the shared GAME_SOUNDS, and the board games' squares and points make no
    // button tap, so a move is heard only by its own sound; their turn chime is the soft one.
    [Fact]
    public void Pages_play_only_shared_sounds_and_board_moves_make_no_tap()
    {
        var common = File.ReadAllText(Path.Combine(Wwwroot, "common.js"));
        var sounds = common[common.IndexOf("const GAME_SOUNDS = {", StringComparison.Ordinal)..];
        sounds = sounds[..sounds.IndexOf("\n};", StringComparison.Ordinal)];
        var defined = Regex.Matches(sounds, @"^    (\w+): ", RegexOptions.Multiline).Select(match => match.Groups[1].Value).ToHashSet();
        Assert.Superset(new HashSet<string> { "fanfare", "ohoh", "victory", "defeat", "checker", "seed", "turn", "softTurn" }, defined);
        foreach (var script in Directory.GetFiles(Wwwroot, "*.js"))
        {
            foreach (Match played in Regex.Matches(File.ReadAllText(script), @"playGameSound\(""(\w+)""\)"))
            {
                Assert.True(defined.Contains(played.Groups[1].Value), $"{Path.GetFileName(script)} plays \"{played.Groups[1].Value}\", which is not in GAME_SOUNDS.");
            }
        }

        foreach (var page in new[] { "tictactoe.js", "wolf-and-sheep.js", "mancala.js", "nine-mens-morris.js" })
        {
            var script = File.ReadAllText(Path.Combine(Wwwroot, page));
            Assert.Contains(".dataset.noTap = \"\";", script);
            Assert.Contains(".turnSound = \"soft\";", script);
        }
    }

    // Dark mode follows the device. The game pieces, boards and scorecards that keep the light colors are listed with
    // :root in the palette's rule, and each of them is styled elsewhere in styles.css (so a renamed class is noticed).
    [Fact]
    public void Dark_mode_keeps_the_light_colors_only_for_existing_game_pieces()
    {
        var styles = File.ReadAllText(Path.Combine(Wwwroot, "styles.css"));
        Assert.Contains("@media (prefers-color-scheme: dark) {", styles);

        var palette = Regex.Match(styles, @"\n:root,\r?\n(.*?)\s*\{\r?\n\s*--bg:", RegexOptions.Singleline);
        Assert.True(palette.Success, "The light palette's rule is missing.");
        var selectors = palette.Groups[1].Value.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        Assert.NotEmpty(selectors);
        var rest = styles.Remove(palette.Index, palette.Length);
        Assert.All(selectors, selector => Assert.Contains(selector, rest));
    }

    // The iPhone app's turn notifications take the game's name and "Your turn" from the site's translations.
    [Fact]
    public void Turn_notifications_have_every_game_name_and_your_turn_in_every_language()
    {
        var texts = NotificationTexts.Load(Wwwroot);
        Assert.Equal(Enum.GetValues<GameType>().Order(), NotificationTexts.GameNames.Keys.Order());
        foreach (var code in Translated)
        {
            var translations = Translations(code);
            Assert.Equal(code, texts.Language(code));
            foreach (var (game, name) in NotificationTexts.GameNames)
            {
                Assert.True(translations.ContainsKey(name), $"{code}: \"{name}\" is not translated.");
                Assert.Equal((translations[name], translations[NotificationTexts.YourTurn]), texts.Turn(game, code));
            }
        }

        Assert.Equal(NotificationTexts.English, texts.Language("xx"));
        Assert.Equal(("Rich Man, Poor Man", "Your turn"), texts.Turn(GameType.RichManPoorMan, NotificationTexts.English));
    }

    private static List<string> HelpSections(string html) => HelpSection().Matches(html).Select(match => match.Groups[1].Value).ToList();

    private static int Count(string text, string tag) => text.Split(tag).Length - 1;

    private static HashSet<string> Names(string text) => Placeholder().Matches(text).Select(match => match.Groups[1].Value).ToHashSet();

    private static Dictionary<string, string> Translations(string code)
    {
        var table = new Dictionary<string, string>();
        foreach (Match match in Entry().Matches(File.ReadAllText(Path.Combine(Wwwroot, "lang", $"{code}.js"))))
        {
            Assert.True(table.TryAdd(match.Groups[1].Value, match.Groups[2].Value), $"{code}: \"{match.Groups[1].Value}\" is translated twice.");
        }
        return table;
    }

    private static string[] LanguageCodes() =>
        LanguageCode().Matches(File.ReadAllText(Path.Combine(Wwwroot, "i18n.js"))).Select(match => match.Groups[1].Value).ToArray();

    private static string FindWwwroot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            var wwwroot = Path.Combine(dir.FullName, "GamesLane.Server", "wwwroot");
            if (Directory.Exists(wwwroot))
            {
                return wwwroot;
            }
        }
        throw new DirectoryNotFoundException("GamesLane.Server/wwwroot was not found.");
    }
}
