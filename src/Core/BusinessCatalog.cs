using System.Collections.Generic;
using System.Linq;

namespace ValleyExchange.Core;

/// <summary>Workshop recipe: what it takes and what it gives per batch.</summary>
public sealed record PlantLine(string Output, params (string Id, int Count)[] Inputs);
/// <param name="Gold">Daily output at level one, at base prices.</param>
public sealed record PlantDef(string Id, int Cost, int Gold, PlantLine[] Lines);
/// <summary>A villager's startup. Odds of failure and success, the rest is "meh".</summary>
public sealed record VentureDef(string Id, string Npc, int Cost, int Days, double Fail, double Win, double WinPays);
/// <summary>A dish the player can cook. An ingredient is a market good or an item with a fixed price.</summary>
public sealed record Dish(string Id, int BasePrice, string[] Tags, (string? Good, Sector? Any, int Price, int Count)[] Parts);
public sealed record AuctionItem(string Item, int Count, int Value);

public static class BusinessCatalog
{
    /// <summary>Depot by the station: capacity and a one-time price to rent it forever.</summary>
    public static readonly (int Size, int Cost)[] Depots = { (0, 0), (150, 4_000), (500, 20_000), (1_500, 80_000), (5_000, 300_000) };

    /// <summary>Workshop level multipliers match the sales markets: output grows with the market.</summary>
    public static readonly int[] PlantScale = { 0, 1, 2, 4, 7, 12 };

    public static readonly PlantDef[] Plants =
    {
        new("bakery", 6_000, 500, new PlantLine[] { new("216", ("262", 1)), new("223", ("262", 1), ("176", 1)) }),
        new("dairy", 13_000, 1_200, new PlantLine[] { new("424", ("184", 1)), new("426", ("436", 1)), new("306", ("176", 2)), new("307", ("442", 2)) }),
        new("cannery", 11_000, 1_000, new PlantLine[] { new("342", ("256", 2)), new("344", ("258", 2)) }),
        new("brewery", 16_000, 1_500, new PlantLine[] { new("346", ("262", 4)), new("303", ("304", 6)), new("348", ("398", 3)) }),
        new("smelter", 9_000, 900, new PlantLine[] { new("334", ("378", 5), ("382", 1)), new("335", ("380", 5), ("382", 1)), new("336", ("384", 5), ("382", 1)) }),
        new("atelier", 20_000, 1_800, new PlantLine[] { new("428", ("440", 1)), new("432", ("430", 1)) }),
    };

    /// <summary>Restaurant: seats, dishes on the menu, level price, daily costs.</summary>
    public static readonly (int Seats, int Slots, int Cost, int Upkeep)[] Diners = { (0, 0, 0, 0), (8, 3, 30_000, 250), (20, 5, 80_000, 700), (45, 7, 220_000, 1_700), (90, 9, 600_000, 3_600) };
    public static readonly string[] Cravings = { "soup", "fish", "sweet", "veggie", "homely" };
    public static readonly string[] Critics = { "Gus", "Lewis", "Pam", "Linus", "Haley", "Shane", "Evelyn", "George", "Elliott", "Abigail", "Sebastian", "Emily", "Willy", "Clint", "Caroline", "Demetrius" };

    public static readonly VentureDef[] Ventures =
    {
        new("game", "Sebastian", 5_000, 14, .35, .30, 3.4), new("camping", "Linus", 3_000, 10, .20, .30, 2.2), new("dragon", "Clint", 8_000, 12, .40, .25, 3.8), new("bustour", "Pam", 6_000, 9, .35, .35, 2.6),
        new("fashion", "Emily", 7_000, 10, .25, .30, 2.4), new("tomato", "Demetrius", 9_000, 13, .40, .30, 3.4), new("treasure", "Willy", 10_000, 8, .50, .25, 4.2), new("novel", "Elliott", 4_000, 14, .30, .30, 2.9),
    };

    public static readonly string[] Bidders = { "morris", "qi", "governor", "lady", "marquis" };

    public static readonly AuctionItem[] Lots =
    {
        new("(O)797", 1, 9_000), new("(O)279", 1, 14_000), new("(O)373", 1, 7_000), new("(O)166", 1, 12_000), new("(O)645", 2, 10_000), new("(O)621", 6, 6_000), new("(O)872", 5, 7_500), new("(O)928", 1, 5_500),
        new("(O)347", 5, 6_000), new("(O)253", 15, 14_000), new("(O)749", 25, 6_500), new("(O)288", 15, 6_000), new("(O)787", 6, 8_000), new("(O)MysteryBox", 8, 9_000), new("(O)GoldenMysteryBox", 3, 12_000), new("(O)275", 10, 5_500),
        new("(O)417", 3, 20_000), new("(O)337", 5, 12_000), new("(O)913", 2, 9_000), new("(O)917", 3, 6_000), new("(O)437", 1, 11_000), new("(O)439", 1, 14_000), new("(O)60", 12, 8_000), new("(O)925", 1, 4_500),
    };

    /// <summary>Shady deeds and whims: base price, chance of getting caught, days until it can be done again.</summary>
    public static readonly Dictionary<string, (int Cost, double Risk, int Pause)> Deals = new()
    {
        ["tip"] = (800, 0, 1), ["smear"] = (4_000, .25, 7), ["sabotage"] = (10_000, .35, 14), ["denounce"] = (3_000, .2, 14), ["rain"] = (2_500, 0, 1), ["feast"] = (12_000, 0, 28), ["fireworks"] = (3_000, 0, 1), ["boxes"] = (5_000, 0, 3),
    };

    public static PlantDef Plant(string id) => Plants.First(p => p.Id == id);
    public static VentureDef Venture(string id) => Ventures.First(v => v.Id == id);
}
