using System.Globalization;
using StardewModdingAPI;
using StardewValley;
using ValleyExchange.Core;

namespace ValleyExchange;

/// <summary>Texts and numbers in the game's language.</summary>
internal static class T
{
    private static ITranslationHelper texts = null!;
    private static readonly NumberFormatInfo Digits = new() { NumberGroupSeparator = " ", NumberGroupSizes = new[] { 3 } };

    public static void Init(ITranslationHelper helper) => texts = helper;
    public static string Get(string key, object? tokens = null) => tokens is null ? texts.Get(key) : texts.Get(key, tokens);

    public static string Num(double n) => System.Math.Round(n).ToString("#,0", Digits);
    public static string Gold(double n) => Get("gold", new { n = Num(n) });
    /// <summary>Large sums in short form: 1.4M, 320k.</summary>
    public static string Short(double n) => System.Math.Abs(n) switch
    {
        >= 1_000_000 => Get("million", new { n = (n / 1_000_000).ToString("0.0#", CultureInfo.InvariantCulture) }),
        >= 10_000 => Get("thousand", new { n = (n / 1000).ToString("0", CultureInfo.InvariantCulture) }),
        _ => Num(n),
    };
    public static string Pct(double ratio) { int p = (int)System.Math.Round((ratio - 1) * 100); return p > 0 ? $"+{p}%" : $"{p}%"; }

    public static string Good(string id) => ItemRegistry.GetDataOrErrorItem("(O)" + id).DisplayName;
    public static string Name(Sector s) => Get("sector." + s.ToString().ToLowerInvariant());
    public static string Firm(string id) => id is "player" ? Get("you") : id is "neighbors" ? Get(id) : Get($"firm.{id}.name");
    /// <summary>A shorter name: for captions under the share bar.</summary>
    public static string Brief(string id) => id is "player" or "neighbors" ? Firm(id) : Get($"firm.{id}.short");
    /// <summary>Player name by number; 0 is the farm host. Someone gone for good or still nameless stays just a neighbor.</summary>
    public static string Player(long id) => Farmer(id)?.Name is { Length: > 0 } name ? name : Get("player.unknown");
    public static Farmer? Farmer(long id) => id == 0 ? Game1.MasterPlayer : Game1.GetPlayer(id);
    public static string Target(ActiveEvent e) => e.Good != null ? Good(e.Good) : e.Firm != null ? Firm(e.Firm) : e.Sector is { } s ? Name(s) : Get("sector.everything");
    public static string Title(ActiveEvent e) => Get($"event.{e.Kind}.title", new { target = Target(e) });
    public static string Body(ActiveEvent e) => Get($"event.{e.Kind}.body", new { target = Target(e) });
    public static bool Has(string key) => texts.Get(key).HasValue();
    public static string Boss(string id) => Get($"boss.{id}.name");
    public static string Lair(string id) => Get($"boss.{id}.lair");
    /// <summary>Who attacked: a boss or a minor calamity.</summary>
    public static string Source(string id) => Has($"boss.{id}.name") ? Boss(id) : Get($"calamity.{id}.title");
    public static string Chron(Chronicle c) => Get("chron." + c.Key, new { boss = c.Boss == "" ? "" : Boss(c.Boss), place = c.Boss == "" ? "" : Lair(c.Boss), firm = c.Firm == "" ? "" : Firm(c.Firm), gold = Gold(c.Gold), pct = $"{c.Share * 100:0}%", days = Days(c.Days) });
    public static string Date(int day) => Get("date." + Market.SeasonOf(day), new { n = ((day % 28) + 28) % 28 + 1 });
    public static string Days(int n) => Get("days", new { n });
}
