using System.Collections.Generic;
using System.Linq;

namespace ValleyExchange.Core;

/// <param name="Buys">The cheaper this industry, the lower the costs.</param>
/// <param name="Sells">The pricier this industry, the higher the revenue.</param>
/// <param name="Seasons">Demand by season: spring, summer, fall, winter.</param>
public sealed record ShopDef(string Id, Sector? Buys, Sector? Sells, double[] Seasons);

/// <param name="Nerve">Nerve: expands early, goes out to stand guard in a raid.</param>
/// <param name="Sense">Sense: makes fewer mistakes.</param>
/// <param name="Pride">Pride: doesn't listen to advice.</param>
public sealed record Temper(double Nerve, double Sense, double Pride, string Shop);

public static class FamilyCatalog
{
    public static readonly ShopDef[] Shops =
    {
        new("florist", null, Sector.Flowers, new[] { 1.15, 1.1, .95, .8 }), new("gallery", Sector.Materials, null, new[] { 1, 1.05, 1.1, .85 }),
        new("books", Sector.Materials, null, new[] { .95, .85, 1.05, 1.15 }), new("tailor", Sector.Animal, null, new[] { 1, .9, 1.1, 1.0 }),
        new("clinic", Sector.Forage, null, new[] { 1, .9, 1, 1.1 }), new("gadgets", Sector.Minerals, null, new[] { 1, 1, 1, 1.0 }),
        new("school", null, null, new[] { 1.05, .8, 1.15, 1.0 }), new("band", null, null, new[] { 1, 1.3, .95, .75 }),
        new("studio", Sector.Minerals, null, new[] { .95, .85, 1, 1.2 }), new("poultry", null, Sector.Animal, new[] { 1.05, 1, 1, .95 }),
        new("gym", Sector.Vegetables, null, new[] { 1.15, 1.1, .95, .8 }), new("caves", null, Sector.Minerals, new[] { 1, .95, 1, 1.05 }),
        new("shadow", null, Sector.Monster, new[] { .95, .95, 1.1, 1.0 }), new("bees", null, Sector.Artisan, new[] { 1.1, 1.15, 1, .75 }),
        new("fishstand", null, Sector.Fish, new[] { 1, 1.05, 1, .95 }), new("tearoom", Sector.Cooking, null, new[] { .95, .85, 1.1, 1.1 }),
        new("antiques", Sector.Minerals, null, new[] { 1, 1, 1, 1.0 }),
    };
    public static ShopDef Shop(string id) => Shops.First(s => s.Id == id);

    /// <summary>Personalities of the game's villagers. For unknown ones (from other mods) it is derived from the name.</summary>
    public static readonly Dictionary<string, Temper> Tempers = new()
    {
        ["Abigail"] = new(.9, .45, .5, "caves"), ["Alex"] = new(.75, .4, .6, "gym"), ["Elliott"] = new(.5, .4, .4, "books"), ["Emily"] = new(.6, .55, .1, "tailor"),
        ["Haley"] = new(.45, .65, .7, "florist"), ["Harvey"] = new(.1, .7, .15, "clinic"), ["Leah"] = new(.55, .55, .5, "gallery"), ["Maru"] = new(.6, .85, .3, "gadgets"),
        ["Penny"] = new(.2, .65, .1, "school"), ["Sam"] = new(.85, .3, .2, "band"), ["Sebastian"] = new(.4, .7, .8, "studio"), ["Shane"] = new(.3, .5, .6, "poultry"), ["Krobus"] = new(.35, .75, .2, "shadow"),
    };

    /// <summary>Daily turnover and fixed costs by level.</summary>
    public static readonly double[] Turnover = { 0, 320, 900, 2_300 };
    public const double FixedShare = .5, GoodsShare = .4;
    /// <summary>Opening money from the owner and the share the player can put in.</summary>
    public const int Savings = 1_700, Stake = 2_500;
    public const int HelpPause = 7, Prepare = 7;
    public const double SpouseShare = .35, StakeBonus = .15, FriendShare = .2;
    /// <summary>How the player can help someone else's business; advice gets the stake added.</summary>
    public static readonly string[] Helps = { "money", "goods", "word", "advice.price", "advice.quality", "advice.thrift" };
    /// <summary>Household chores the game carries out itself: the core only decides what and how well.</summary>
    public static readonly string[] Chores = { "water", "feed", "forage", "cook", "clear" };
}
