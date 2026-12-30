using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace GamesLane.Server.Moderation;

/// <summary>
/// Refuses chat messages, display names and usernames with offensive words, in the site's languages. Words are compared
/// without accents and case, with digits and signs that stand for letters read as those letters (<c>sh1t</c>), with
/// repeated letters shortened (<c>shiiit</c>), and with letters written apart joined (<c>s h i t</c>). Whole words are
/// compared, so words that only contain one (<c>Scunthorpe</c>) pass; Chinese has no spaces between words, so its words are
/// found anywhere, except beside a character that makes them parts of other words. Words that are also ordinary words or names in one of the languages (French "retard", Hebrew "כוס") are
/// left out.
/// </summary>
public static class ContentFilter
{
    /// <summary>
    /// The error for a refused display name or username.
    /// </summary>
    public const string NameError = "Choose another name. This one has words that are not allowed";

    // The words, without accents. A * at the end also refuses the longer words that start with it.
    private const string Words = """
        anal anus arsehole* asshole* ass asses bastard* bitch* blowjob* bollocks boner* boob boobs bullshit* buttplug* clit*
        cock cocks cocksuck* cum cumming cumshot* cunt* dick dicks dickhead* dildo* fag fags faggot* fuck* fuk
        fukin* gangbang* gook* handjob* heilhitler hitler horny jackass* jerkoff jizz* kikes kys masturbat* milf* mofo*
        motherf* nazi nazis nazism nigga* nigger* paki pakis pedo pedofil* pedophil* paedophil* penis* phuck* porn* prick pricks pussy
        pussies rape raped rapes rapist* raping retarded sexy sexting shit* siegheil slut* spic spics tits titties tranny*
        trannies twat* vagina* wank* wetback* whore* stfu

        cabron* cabrona* chinga* chingar* cojones culero* culo culos follar gilipoll* hijodeputa hijueputa*
        joder* joto malparid* marica maricas maricon* mierda* pendej* polla pollas puta putas putita* puto putos verga
        vergas

        batard* branle* connard* connass* couille* encul* fdp merde* nique niquer niques
        ntm petasse* pute putes putain* salaud* salope* tapette* pouffiasse*

        arrombad* babaca* boceta* buceta* bosta* cacete caralho* cuzao* desgracad* foda* foder*
        filhadaputa filhodaputa fudid* merda* piroca* porra* punheta* putaria* vadia* viado* viadinho* xoxota* vsf

        זונה זונות הזונה שרמוטה שרמוטות השרמוטה כוסית כוסיות כוסאמק כוסעמק כוסאמא כוסאומו מזדיין מזדיינת להזדיין
        תזדיין תזדייני לזיין זיון זיונים מניאק מניאקים בןזונה חרא שרלילה קוקסינל קוקסינלים מתרומם נאצי נאצים היטלר
        אונס לאנוס פורנו
        """;

    // Ordinary words that start as one of the words above.
    private static readonly HashSet<string> Ordinary = ["shiitake", "shiitakes", "shitake", "shitakes"];

    // Chinese words, simplified and traditional, as regular expressions: some are left alone before or after a character with
    // which they are parts of ordinary words (路口交通, a junction's traffic; 黑鬼牌, the black joker).
    private const string Anywhere = """
        (?<![体體情])操你 草你妈 肏 他妈的 他媽的 你妈的 你媽的 妈的逼 傻逼 傻屄 煞笔 傻B 装逼 屄 婊子 贱人 賤人 贱货 賤貨 妓女 鸡巴 雞巴 鸡八
        幹你 干你娘 幹你娘 操逼 强奸 強姦 轮奸 輪姦 色情(?![节節况況景感绪緒调調]) 做[爱愛](?![好心国國]) 性交(?![友往流谈談换換际際]) 王八蛋 狗娘养 狗娘養 杂种 雜種 婊 纳粹 納粹 希特勒 阴茎 陰莖
        阴道 陰道 (?<![路港])口交(?![通流接换換易叉界谈談汇匯警错錯给給]) 肛交 黑鬼(?!牌) 支那(?![么麼个個些种種样樣])
        """;

    // Words refused also inside a name or a message's word, since no ordinary word contains them.
    private static readonly string[] Inside = ["fuck", "faggot", "asshole", "motherf", "cocksuck", "shithead", "dickhead"];

    private static readonly HashSet<string> Whole;
    private static readonly string[] Starts;
    private static readonly Regex Chinese = new(string.Join('|', Anywhere.ToLowerInvariant().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)),
        RegexOptions.CultureInvariant);

    static ContentFilter()
    {
        var words = Words.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Select(Plain).ToArray();
        Whole = [.. words.Where(word => !word.EndsWith('*'))];
        Starts = [.. words.Where(word => word.EndsWith('*')).Select(word => word[..^1])];
    }

    /// <summary>
    /// Whether a chat message has an offensive word.
    /// </summary>
    public static bool IsOffensive(string? text)
    {
        var plain = Plain(text ?? "");
        return Chinese.IsMatch(plain) || Candidates(plain).Any(IsOffensiveWord);
    }

    /// <summary>
    /// Whether a display name or username has an offensive word, also written with signs between its letters or parts. What
    /// only its parts together make (<c>Ana L</c>) counts for the clearest words alone.
    /// </summary>
    public static bool IsOffensiveName(string? name)
    {
        var plain = Plain(name ?? "");
        return IsOffensive(plain) || plain.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Any(part => HasForm(Joined(part), StartsOffensive))
            || HasForm(Joined(plain), HasInside);
    }

    /// <summary>
    /// The text in lower case, without accents (or Hebrew vowel points) and invisible characters.
    /// </summary>
    private static string Plain(string text)
    {
        var plain = new StringBuilder(text.Length);
        foreach (var c in text.Normalize(NormalizationForm.FormKD))
        {
            if (char.GetUnicodeCategory(c) is not (UnicodeCategory.NonSpacingMark or UnicodeCategory.Format))
            {
                plain.Append(char.ToLowerInvariant(c));
            }
        }

        return plain.ToString();
    }

    /// <summary>
    /// The words of a text, and the words made by letters written apart.
    /// </summary>
    private static IEnumerable<string> Candidates(string text)
    {
        var words = new List<string>();
        var word = new StringBuilder();
        for (var i = 0; i <= text.Length; i++)
        {
            if (i < text.Length && (char.IsLetterOrDigit(text[i]) || (text[i] is '@' or '$' or '!' && InsideWord(text, i))))
            {
                word.Append(text[i]);
            }
            else if (word.Length > 0)
            {
                words.Add(word.ToString());
                word.Clear();
            }
        }

        var apart = new StringBuilder();
        foreach (var next in words.Append(""))
        {
            if (next.Length == 1)
            {
                apart.Append(next);
            }
            else
            {
                if (apart.Length > 2)
                {
                    yield return apart.ToString();
                }

                apart.Clear();
            }

            if (next.Length > 1)
            {
                yield return next;
            }
        }
    }

    // A sign can stand for a letter at the start of a word or inside it; at its end, it is only punctuation.
    private static bool InsideWord(string text, int i) => i + 1 < text.Length && char.IsLetterOrDigit(text[i + 1]);

    private static bool IsOffensiveWord(string word) =>
        !Ordinary.Contains(word) && HasForm(word, form => Whole.Contains(form) || StartsOffensive(form) || HasInside(form));

    private static bool StartsOffensive(string form) => !Ordinary.Contains(form) && Starts.Any(start => form.StartsWith(start, StringComparison.Ordinal));

    private static bool HasInside(string form) => Inside.Any(inside => form.Contains(inside, StringComparison.Ordinal));

    private static string Joined(string text) => string.Concat(text.Where(char.IsLetterOrDigit));

    /// <summary>
    /// Whether the word, as it is read with its signs as letters and its repeated letters shortened, passes a test.
    /// </summary>
    private static bool HasForm(string word, Func<string, bool> test)
    {
        // A number is not a word, though its digits could be read as letters.
        if (!word.Any(char.IsLetter))
        {
            return false;
        }

        var letters = string.Concat(word.Select(Letter));
        return new[] { letters, Shorten(letters, 2), Shorten(letters, 1) }.Distinct().Any(test);
    }

    private static char Letter(char c) => c switch
    {
        '0' => 'o',
        '1' or '!' => 'i',
        '3' => 'e',
        '4' or '@' => 'a',
        '5' or '$' => 's',
        '7' => 't',
        _ => c,
    };

    /// <summary>
    /// The word with each letter repeated at most <paramref name="most"/> times in a row.
    /// </summary>
    private static string Shorten(string word, int most)
    {
        var shorter = new StringBuilder(word.Length);
        var run = 0;
        for (var i = 0; i < word.Length; i++)
        {
            run = i > 0 && word[i] == word[i - 1] ? run + 1 : 1;
            if (run <= most)
            {
                shorter.Append(word[i]);
            }
        }

        return shorter.ToString();
    }
}
