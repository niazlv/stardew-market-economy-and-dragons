using System.Collections.Generic;
using System.Linq;

namespace ValleyExchange.Core;

/// <param name="Season">The boss's season; −1 is the final one, comes after four seals in any season.</param>
/// <param name="Lair">Name of the game location where he can be found.</param>
/// <param name="Appetite">Goods he's willing to take as tribute.</param>
public sealed record BossDef(string Id, int Season, Threat Threat, string Lair, Sector? Market, double Supply, Sector[] Appetite);
/// <param name="Power">Strength per level against each calamity; negative means it hurts.</param>
public sealed record DefenseDef(string Id, int[] Costs, int[] Upkeep, double Crops, double Fire, double Theft, double Frost)
{
    public double Against(Threat t) => t switch { Threat.Crops => this.Crops, Threat.Fire => this.Fire, Threat.Theft => this.Theft, _ => this.Frost };
}
/// <param name="Rate">Premium per day, share of the insured amount.</param>
/// <param name="Pays">What share of the loss it pays back.</param>
public sealed record InsuranceDef(string Id, double Rate, double Pays);
/// <summary>A small calamity outside a chapter.</summary>
public sealed record CalamityDef(string Id, int Season, Threat Threat, double Strength, double Scale);

public static class SagaCatalog
{
    public static readonly BossDef[] Bosses =
    {
        new("kvashnya", 0, Threat.Crops, "Forest", Sector.Vegetables, .78, new[] { Sector.Vegetables, Sector.Fruit, Sector.Cooking }),
        new("gorislav", 1, Threat.Fire, "Railroad", Sector.Artisan, .76, new[] { Sector.Minerals, Sector.Materials }),
        new("mytar", 2, Threat.Theft, "Backwoods", null, .90, new[] { Sector.Artisan, Sector.Minerals }),
        new("stuzha", 3, Threat.Frost, "Beach", Sector.Animal, .74, new[] { Sector.Artisan, Sector.Cooking, Sector.Animal }),
        new("zlatozub", -1, Threat.Fire, "Mountain", null, .86, new[] { Sector.Minerals, Sector.Materials, Sector.Artisan }),
    };
    public const string Last = "zlatozub";

    /// <summary>Defense. Strength adds up; wooden things burn, water freezes, so what's not needed in a season gets mothballed.</summary>
    public static readonly DefenseDef[] Defenses =
    {
        new("guards", new[] { 2_000, 10_000, 45_000 }, new[] { 60, 200, 600 }, 6, 3, 9, 3),
        new("walls", new[] { 2_500, 12_000, 50_000 }, new[] { 20, 60, 180 }, 4, -2, 10, 3),
        new("tower", new[] { 3_000, 14_000, 60_000 }, new[] { 30, 90, 270 }, 2, 15, 0, -3),
        new("stoves", new[] { 3_000, 14_000, 60_000 }, new[] { 40, 120, 350 }, 0, -3, 0, 15),
        new("scarecrows", new[] { 2_000, 10_000, 45_000 }, new[] { 20, 60, 180 }, 15, 0, 2, 0),
        new("scouts", new[] { 1_500, 8_000, 35_000 }, new[] { 30, 90, 270 }, 3, 3, 3, 3),
        new("vault", new[] { 4_000, 20_000, 90_000 }, new[] { 10, 40, 120 }, 0, 0, 0, 0),
    };
    /// <summary>What share of depot loss one level of the hidden cache saves.</summary>
    public const double VaultShare = .2;

    public static readonly InsuranceDef[] Insurances = { new("joja", .0004, .40), new("mutual", .0008, .75) };

    /// <summary>Preparing for the fight in the lair: base price.</summary>
    public static readonly Dictionary<string, int> Edges = new() { ["intel"] = 3_000, ["marlon"] = 6_000, ["elixirs"] = 2_000 };

    public static readonly CalamityDef[] Calamities =
    {
        new("crows", 0, Threat.Crops, .7, .5), new("flood", 0, Threat.Frost, .6, .5),
        new("dryfire", 1, Threat.Fire, .7, .5), new("locusts", 1, Threat.Crops, .7, .5),
        new("rats", 2, Threat.Theft, .7, .5), new("pickpockets", 2, Threat.Theft, .6, .4),
        new("pipes", 3, Threat.Frost, .7, .6), new("chimney", 3, Threat.Fire, .6, .4),
    };

    public static BossDef Boss(string id) => Bosses.First(b => b.Id == id);
    public static DefenseDef Defense(string id) => Defenses.First(d => d.Id == id);
}
