using System;
using System.Collections.Generic;
using System.Linq;
using StardewValley;
using StardewValley.GameData.Objects;
using ValleyExchange.Core;
using SObject = StardewValley.Object;

namespace ValleyExchange;

/// <summary>Turns items from the game (and any mods) into market goods.</summary>
internal static class GoodCatalog
{
    private static readonly Dictionary<int, Sector> Sectors = new()
    {
        [SObject.VegetableCategory] = Sector.Vegetables, [SObject.FruitsCategory] = Sector.Fruit, [SObject.flowersCategory] = Sector.Flowers,
        [SObject.GreensCategory] = Sector.Forage, [SObject.EggCategory] = Sector.Animal, [SObject.MilkCategory] = Sector.Animal, [-14] = Sector.Animal, [-17] = Sector.Animal, [-18] = Sector.Animal,
        [SObject.artisanGoodsCategory] = Sector.Artisan, [SObject.syrupCategory] = Sector.Artisan, [SObject.FishCategory] = Sector.Fish, [-23] = Sector.Forage,
        [SObject.GemCategory] = Sector.Minerals, [SObject.mineralsCategory] = Sector.Minerals, [SObject.metalResources] = Sector.Materials, [SObject.buildingResources] = Sector.Materials,
        [SObject.CookingCategory] = Sector.Cooking, [-25] = Sector.Cooking, [SObject.monsterLootCategory] = Sector.Monster,
    };

    /// <summary>What a good is made from: the price of raw materials squeezes the rivals' output.</summary>
    private static readonly Dictionary<string, string> InputGoods = new()
    {
        ["346"] = "262", ["303"] = "304", ["459"] = "340", ["424"] = "184", ["426"] = "436", ["306"] = "176", ["307"] = "442", ["428"] = "440", ["432"] = "430", ["614"] = "815", ["447"] = "812",
    };
    private static readonly Dictionary<string, Sector> InputSectors = new()
    {
        ["348"] = Sector.Fruit, ["344"] = Sector.Fruit, ["DriedFruit"] = Sector.Fruit, ["Raisins"] = Sector.Fruit, ["350"] = Sector.Vegetables, ["342"] = Sector.Vegetables,
        ["DriedMushrooms"] = Sector.Forage, ["445"] = Sector.Fish, ["812"] = Sector.Fish, ["SmokedFish"] = Sector.Fish,
    };

    /// <summary>Processed goods whose price depends on the ingredient: the game data has a dummy like 25 g for them, here it's a typical price.</summary>
    private static readonly Dictionary<string, int> TypicalPrices = new()
    {
        ["DriedFruit"] = 500, ["DriedMushrooms"] = 400, ["SmokedFish"] = 200, ["447"] = 200, ["812"] = 90, ["342"] = 200, ["344"] = 200, ["350"] = 200,
    };

    public static Dictionary<string, string> SeedToCrop { get; private set; } = new();

    public static List<GoodDef> Build()
    {
        var goods = new Dictionary<string, GoodDef>();
        foreach (var (id, data) in Game1.objectData)
        {
            if (data.Price <= 0 || !Sectors.TryGetValue(data.Category, out var sector)) continue;
            var good = new GoodDef { Id = id, BasePrice = data.Price, Sector = sector };
            if (InputGoods.TryGetValue(id, out var raw)) good.InputGood = raw;
            else if (InputSectors.TryGetValue(id, out var from)) good.InputSector = from;
            else if (sector == Sector.Cooking) { good.InputSector = Sector.Vegetables; good.Lag = 3; }
            if (TypicalPrices.TryGetValue(id, out int typical)) { good.BasePrice = typical; good.Flavored = true; }
            goods[id] = good;
        }

        SeedToCrop = new();
        foreach (var (seed, crop) in Game1.cropData)
        {
            if (crop.HarvestItemId is not { } raw) continue;
            string id = Plain(raw); if (!goods.TryGetValue(id, out var good)) continue;
            SeedToCrop[seed] = id; good.Lag = Math.Clamp(crop.DaysInPhase.Sum(), 4, 28);
            foreach (var s in crop.Seasons) good.Seasons |= 1 << (int)s;
        }
        foreach (var (sapling, tree) in Game1.fruitTreeData)
            foreach (var fruit in tree.Fruit ?? new())
            {
                if (fruit.ItemId is not { } raw || !goods.TryGetValue(Plain(raw), out var good)) continue;
                SeedToCrop[sapling] = good.Id; good.Lag = 14;
                foreach (var s in tree.Seasons ?? new()) good.Seasons |= 1 << (int)s;
            }
        return goods.Values.ToList();
    }

    private static string Plain(string id) => id.StartsWith("(O)", StringComparison.Ordinal) ? id[3..] : id;

    /// <summary>The good's key on the market, or null if the item is outside the market (tools, seeds, tackle, artifacts).</summary>
    public static string? KeyOf(ISalable? item, Market market) =>
        item is SObject { bigCraftable.Value: false, IsRecipe: false } o && o is not Fence && o.TypeDefinitionId == "(O)" && market.Goods.ContainsKey(o.ItemId) ? o.ItemId : null;
}
