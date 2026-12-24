using System;
using System.Collections.Generic;
using System.Linq;
using StardewValley;
using ValleyExchange.Core;

namespace ValleyExchange;

/// <summary>The restaurant kitchen: turns the recipes the player knows into market dishes.</summary>
internal static class Kitchen
{
    /// <summary>Home menu: the cook can make these without the owner's recipes, so a newcomer has something to open with.</summary>
    private static readonly string[] Home = { "Bean Hotpot", "Cookies", "Spaghetti" };

    /// <summary>An "any from category" ingredient: industry and price of the most common one.</summary>
    private static readonly Dictionary<string, (Sector Sector, int Price)> Kinds = new()
    {
        ["-4"] = (Sector.Fish, 60), ["-5"] = (Sector.Animal, 50), ["-6"] = (Sector.Animal, 125), ["-75"] = (Sector.Vegetables, 60), ["-79"] = (Sector.Fruit, 80), ["-80"] = (Sector.Flowers, 60), ["-81"] = (Sector.Forage, 50),
    };
    private static readonly string[] Pots = { "soup", "stew", "broth", "chowder", "bisque", "hotpot", "curry" };

    public static List<Dish> Dishes(Market market)
    {
        // With shared money the cook knows everyone's recipes, with separate money only their owner's.
        var cooks = market.Rivals ? new[] { market.Firm == 0 ? Game1.MasterPlayer : Game1.GetPlayer(market.Firm) ?? Game1.player } : Game1.getAllFarmers().Prepend(Game1.player); var dishes = new Dictionary<string, Dish>();
        foreach (string recipe in Home.Concat(cooks.SelectMany(c => c.cookingRecipes.Keys)))
            if (CraftingRecipe.cookingRecipes.TryGetValue(recipe, out var raw) && Read(recipe, raw, market) is { } dish) dishes.TryAdd(dish.Id, dish);
        return dishes.Values.ToList();
    }

    /// <summary>Parses a Data/CookingRecipes line. Null: another mod's recipe that can't be calculated here.</summary>
    private static Dish? Read(string recipe, string raw, Market market)
    {
        string[] fields = raw.Split('/'), list = ArgUtility.SplitBySpace(fields[0]); string id = Plain(ArgUtility.SplitBySpace(ArgUtility.Get(fields, 2, "")).FirstOrDefault() ?? "");
        if (!Game1.objectData.TryGetValue(id, out var data) || data.Price <= 0) return null;
        var parts = new List<(string? Good, Sector? Any, int Price, int Count)>();
        for (int i = 0; i < list.Length; i += 2)
        {
            string item = Plain(list[i]); int count = Math.Max(1, ArgUtility.GetInt(list, i + 1, 1));
            if (market.Goods.ContainsKey(item)) parts.Add((item, null, 0, count));
            else if (Kinds.TryGetValue(item, out var kind)) parts.Add((null, kind.Sector, kind.Price, count));
            // Flour, sugar, oil, rice: the store charges twice the item's price.
            else if (Game1.objectData.TryGetValue(item, out var other)) parts.Add((null, null, Math.Max(10, other.Price * 2), count));
            else return null;
        }
        return parts.Count == 0 ? null : new Dish(id, data.Price, Tags(recipe, data.ContextTags, list, parts, market), parts.ToArray());
    }

    /// <summary>What guests like about a dish: the game's tags, then ingredients and name. Everyone has at least one tag.</summary>
    private static string[] Tags(string recipe, List<string>? marks, string[] items, List<(string? Good, Sector? Any, int Price, int Count)> parts, Market market)
    {
        bool Marked(params string[] names) => marks != null && names.Any(n => marks.Contains("food_" + n)); bool Has(params Sector[] sectors) => parts.Any(p => sectors.Contains(p.Any ?? (p.Good != null ? market.Goods[p.Good].Sector : Sector.Monster)));
        var tags = new List<string>(); bool fish = Marked("seafood", "sushi") || Has(Sector.Fish), sweet = Marked("sweet", "cake") || items.Contains("245"), home = !sweet && Marked("breakfast", "bakery", "pasta", "party");
        if (Marked("soup") || Pots.Any(p => recipe.Contains(p, StringComparison.OrdinalIgnoreCase))) tags.Add("soup");
        if (fish) tags.Add("fish"); if (sweet) tags.Add("sweet"); if (home) tags.Add("homely");
        if (!fish && !sweet && !home && Has(Sector.Vegetables, Sector.Fruit, Sector.Forage)) tags.Add("veggie");
        return tags.Count > 0 ? tags.ToArray() : new[] { "homely" };
    }

    private static string Plain(string id) => id.StartsWith("(O)", StringComparison.Ordinal) ? id[3..] : id;
}
