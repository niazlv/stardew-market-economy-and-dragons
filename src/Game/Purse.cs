using System;
using System.Collections.Generic;
using System.Linq;
using StardewValley;
using ValleyExchange.Core;
using SObject = StardewValley.Object;

namespace ValleyExchange;

/// <summary>The player's wallet and bag for the investment screens.</summary>
internal static class Purse
{
    /// <summary>How much money the player has: their own or shared, however the farm is set up.</summary>
    public static int Of(long player) => player == Game1.player.UniqueMultiplayerID ? Game1.player.Money : Game1.GetPlayer(player) is { } who ? Game1.player.team.GetIndividualMoney(who) : 0;

    /// <summary>A returned investment isn't earnings. It bypasses Money: otherwise stats and achievements would count it as income.</summary>
    public static void Receive(int paid, int profit)
    {
        int earned = Math.Clamp(profit, 0, paid); Game1.player._money += paid - earned; Game1.player.Money += earned;
    }

    /// <summary>How many more items fit in the bag.</summary>
    public static int Room(string id)
    {
        var item = ItemRegistry.Create("(O)" + id); int max = item.maximumStackSize(); var p = Game1.player;
        return Enumerable.Range(0, Math.Min(p.maxItems.Value, p.Items.Count)).Sum(i => p.Items[i] is not { } held ? max : held.canStackWith(item) ? Math.Max(0, max - held.Stack) : 0);
    }

    public static void Give(string id, int count)
    {
        while (count > 0) { var item = ItemRegistry.Create("(O)" + id); int n = Math.Min(count, item.maximumStackSize()); item.Stack = n; Game1.player.addItemToInventory(item); count -= n; }
    }

    /// <summary>Takes from the bag, worst quality first. Returns the items themselves: what isn't accepted comes back as it was.</summary>
    /// <param name="fits">What qualifies, besides matching the good.</param>
    public static List<Item> Pull(Market market, string id, int count, Func<Item, bool>? fits = null)
    {
        var held = new List<Item>(); var bag = Game1.player.Items;
        foreach (var item in bag.Where(i => i is SObject && GoodCatalog.KeyOf(i, market) == id && fits?.Invoke(i) != false).OrderBy(i => i.Quality).ThenBy(i => i.Name).ToList())
        {
            int n = Math.Min(count, item.Stack); if (n <= 0) break; count -= n;
            if (item.Stack == n) { bag[bag.IndexOf(item)] = null; held.Add(item); } else { item.Stack -= n; var part = item.getOne(); part.Stack = n; held.Add(part); }
        }
        return held;
    }

    /// <summary>Returns count of the taken items to the bag, best first. What doesn't fit drops at your feet.</summary>
    public static void Back(List<Item> held, int count)
    {
        foreach (var item in held.OrderByDescending(i => i.Quality)) { int n = Math.Min(count, item.Stack); if (n <= 0) return; count -= n; var part = item.getOne(); part.Stack = n; if (Game1.player.addItemToInventory(part) is { } rest) Game1.createItemDebris(rest, Game1.player.getStandingPosition(), 2); }
    }

    /// <summary>Whether there's a starred item among the worst count items: the depot doesn't track quality.</summary>
    public static bool Starred(Market market, string id, int count) => Game1.player.Items.Where(i => i is SObject && i.Quality == 0 && GoodCatalog.KeyOf(i, market) == id).Sum(i => i.Stack) < count;
}
