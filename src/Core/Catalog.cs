using System.Collections.Generic;
using System.Linq;

namespace ValleyExchange.Core;

/// <summary>News template: what it affects, how strongly and when it can happen.</summary>
public sealed record EventDef(string Kind, double Weight, double Demand, double Supply, int MinDays, int MaxDays,
    Sector[] Sectors, bool OneGood = false, int Seasons = 15, bool Everything = false);

/// <summary>All the economy constants: companies, events, sales markets, ads.</summary>
public static class Catalog
{
    private static Dictionary<Sector, double> W(params (Sector, double)[] w) => w.ToDictionary(p => p.Item1, p => p.Item2);

    public static readonly FirmDef[] Firms =
    {
        new() { Id = "joja", InitialCap = 2_400_000, Reaction = 1.0, Weights = W((Sector.Vegetables, .35), (Sector.Fruit, .30), (Sector.Flowers, .20), (Sector.Forage, .10), (Sector.Animal, .30), (Sector.Artisan, .25), (Sector.Fish, .20), (Sector.Minerals, .10), (Sector.Materials, .35), (Sector.Cooking, .45), (Sector.Monster, .20)) },
        new() { Id = "grampleton", InitialCap = 900_000, Reaction = .7, Weights = W((Sector.Vegetables, .50), (Sector.Fruit, .20), (Sector.Flowers, .30), (Sector.Forage, .30), (Sector.Animal, .15), (Sector.Cooking, .10)) },
        new() { Id = "winery", InitialCap = 1_200_000, Reaction = .7, Weights = W((Sector.Fruit, .45), (Sector.Artisan, .50), (Sector.Flowers, .45), (Sector.Vegetables, .10)) },
        new() { Id = "dairy", InitialCap = 700_000, Reaction = .8, Weights = W((Sector.Animal, .55), (Sector.Artisan, .25), (Sector.Cooking, .15), (Sector.Forage, .10)) },
        new() { Id = "fleet", InitialCap = 600_000, Reaction = .9, Weights = W((Sector.Fish, .80), (Sector.Cooking, .30), (Sector.Forage, .35)) },
        new() { Id = "calico", InitialCap = 1_000_000, Reaction = .8, Weights = W((Sector.Minerals, .90), (Sector.Materials, .65), (Sector.Monster, .80), (Sector.Forage, .15)) },
    };

    /// <summary>How much gold a day the market eats of a good priced at 100 at level one.</summary>
    public static readonly Dictionary<Sector, double> SectorDepth = W(
        (Sector.Vegetables, 1), (Sector.Fruit, 1.2), (Sector.Flowers, .7), (Sector.Forage, .7), (Sector.Animal, 1.4), (Sector.Artisan, 1.7),
        (Sector.Fish, .9), (Sector.Minerals, 1), (Sector.Materials, 1), (Sector.Cooking, 1), (Sector.Monster, .6));

    /// <summary>Sales markets: depth multiplier, entry price, required reputation.</summary>
    public static readonly (string Id, double Depth, int Cost, int Brand)[] Levels =
    {
        ("valley", 1, 0, 0), ("grampleton", 2, 20_000, 10), ("zuzu", 4, 120_000, 25), ("republic", 7, 500_000, 40), ("export", 12, 2_000_000, 55),
    };

    /// <summary>A week of ads: demand bonus, price, reputation bonus.</summary>
    public static readonly (double Demand, int Cost, double Brand)[] Ads = { (1.12, 1_500, 1), (1.22, 8_000, 2), (1.35, 40_000, 4) };

    private static readonly Sector[] Crops = { Sector.Vegetables, Sector.Fruit };

    public static readonly EventDef[] Events =
    {
        new("drought", 1.0, 1, .70, 8, 14, new[] { Sector.Vegetables }, Seasons: 2),
        new("frost", 1.0, 1, .65, 6, 12, new[] { Sector.Fruit }, Seasons: 5),
        new("bumper", 1.6, 1, 1.60, 7, 12, Crops, OneGood: true, Seasons: 7),
        new("pests", 1.4, 1, .50, 7, 12, Crops, OneGood: true, Seasons: 7),
        new("diet", 1.6, 1.70, 1, 6, 12, Crops, OneGood: true),
        new("scare", 1.2, .55, 1, 6, 10, new[] { Sector.Vegetables, Sector.Fruit, Sector.Fish }, OneGood: true),
        new("weddings", 1.0, 1.45, 1, 7, 12, new[] { Sector.Flowers }, Seasons: 3),
        new("wineaward", 0.8, 1.45, 1, 7, 12, new[] { Sector.Artisan }, OneGood: true),
        new("gala", 0.9, 1.30, 1, 5, 9, new[] { Sector.Artisan }),
        new("importban", 0.7, 1, .70, 8, 14, new[] { Sector.Artisan }),
        new("birdflu", 0.9, 1, .60, 8, 14, new[] { Sector.Animal }, Seasons: 12),
        new("woolfashion", 0.7, 1.35, 1, 7, 12, new[] { Sector.Animal }, Seasons: 12),
        new("storm", 1.1, 1, .60, 4, 8, new[] { Sector.Fish }),
        new("redtide", 0.7, .70, 1, 6, 10, new[] { Sector.Fish }, Seasons: 6),
        new("tourists", 1.0, 1.30, 1, 7, 14, new[] { Sector.Cooking }, Seasons: 6),
        new("collapse", 0.9, 1, .60, 7, 12, new[] { Sector.Minerals }),
        new("vein", 0.8, 1, 1.50, 7, 12, new[] { Sector.Minerals }),
        new("jewelry", 0.9, 1.40, 1, 7, 12, new[] { Sector.Minerals }),
        new("construction", 1.0, 1.50, 1, 8, 16, new[] { Sector.Materials }),
        new("herbalists", 0.8, 1.40, 1, 6, 12, new[] { Sector.Forage }),
        new("alchemists", 0.7, 1.45, 1, 6, 12, new[] { Sector.Monster }),
        new("railstrike", 0.5, 1, .75, 4, 7, System.Array.Empty<Sector>(), Everything: true),
        new("recession", 0.35, .84, 1, 12, 20, System.Array.Empty<Sector>(), Everything: true),
        new("boom", 0.35, 1.16, 1, 12, 20, System.Array.Empty<Sector>(), Everything: true),
    };

    public static readonly string[] Buyers = { "gus", "zuzuhotel", "joja", "embassy", "luau", "caravan", "school", "sanatorium" };
}
