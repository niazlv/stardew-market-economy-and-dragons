using System;
using System.Linq;
using HarmonyLib;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Menus;
using StardewValley.Objects;
using SObject = StardewValley.Object;

namespace ValleyExchange;

/// <summary>Patches into the game. Each is applied separately: if a game update breaks one, the rest keep working.</summary>
internal static class Patches
{
    public const string TvChannel = "ValleyExchange";
    private static ModEntry mod = null!;

    public static void Install(ModEntry entry)
    {
        mod = entry; var harmony = new Harmony(entry.ModManifest.UniqueID);
        void Patch(Type type, string method, Type[]? args, string? prefix = null, string? postfix = null)
        {
            try
            {
                var target = AccessTools.Method(type, method, args) ?? throw new MissingMethodException(type.Name, method);
                harmony.Patch(target, prefix is null ? null : new HarmonyMethod(typeof(Patches), prefix), postfix is null ? null : new HarmonyMethod(typeof(Patches), postfix));
            }
            catch (Exception e) { entry.Monitor.Log($"Patch {type.Name}.{method} failed to apply, this part of the mod doesn't work: {e.Message}", LogLevel.Error); }
        }

        Patch(typeof(SObject), nameof(SObject.sellToStorePrice), new[] { typeof(long) }, postfix: nameof(SellPrice));
        Patch(typeof(SObject), nameof(SObject.getDescription), Type.EmptyTypes, postfix: nameof(Description));
        Patch(typeof(ShopMenu), nameof(ShopMenu.AddBuybackItem), new[] { typeof(ISalable), typeof(int), typeof(int) }, prefix: nameof(ShopSale));
        Patch(typeof(ShopMenu), nameof(ShopMenu.BuyBuybackItem), new[] { typeof(ISalable), typeof(int), typeof(int) }, prefix: nameof(ShopBuyback));
        Patch(typeof(TV), nameof(TV.checkForAction), new[] { typeof(Farmer), typeof(bool) }, postfix: nameof(TvMenu));
        Patch(typeof(TV), nameof(TV.selectChannel), new[] { typeof(Farmer), typeof(string) }, prefix: nameof(TvSelect));
        Patch(typeof(NPC), nameof(NPC.checkAction), new[] { typeof(Farmer), typeof(GameLocation) }, prefix: nameof(Talk));
    }

    private static void Guard(string where, Action action)
    {
        try { action(); } catch (Exception e) { mod.Monitor.LogOnce($"Error in {where}: {e}", LogLevel.Error); }
    }

    private static void SellPrice(SObject __instance, long specificPlayerID, ref int __result)
    {
        if (mod.Exchange is not { } exchange) return;
        int price = __result; Guard(nameof(SellPrice), () => price = exchange.Apply(__instance, price, specificPlayerID)); __result = price;
    }

    private static void Description(SObject __instance, ref string __result)
    {
        if (mod.Exchange is null || !mod.Config.Tooltips) return;
        string text = __result; Guard(nameof(Description), () => text += mod.TooltipLine(__instance)); __result = text;
    }

    private static void ShopSale(ShopMenu __instance, ISalable sold_item, int sell_unit_price, int stack)
    {
        if (__instance.currency == 0) Guard(nameof(ShopSale), () => mod.Exchange?.OnShopSale(sold_item, sell_unit_price, stack));
    }

    private static void ShopBuyback(ShopMenu __instance, ISalable bought_item, int price, int stack)
    {
        if (__instance.currency == 0) Guard(nameof(ShopBuyback), () => mod.Exchange?.OnBuyback(bought_item, price / Math.Max(1, stack), stack));
    }

    private static void Talk(NPC __instance, Farmer who) => Guard(nameof(Talk), () => mod.Household?.BeforeTalk(__instance, who));

    /// <summary>Adds a channel before "Leave": rebuilds the already open list, its answer handler stays the same.</summary>
    private static void TvMenu(bool justCheckingForActivity)
    {
        if (mod.Exchange is null || justCheckingForActivity || Game1.activeClickableMenu is not DialogueBox { isQuestion: true } box || box.responses.Any(r => r.responseKey == TvChannel)) return;
        Guard(nameof(TvMenu), () =>
        {
            var list = box.responses.ToList(); list.Insert(Math.Max(0, list.Count - 1), new Response(TvChannel, T.Get("tv.channel")));
            Game1.drawObjectQuestionDialogue(Game1.content.LoadString("Strings\\StringsFromCSFiles:TV.cs.13120"), list.ToArray());
        });
    }

    private static bool TvSelect(string answer)
    {
        if (answer != TvChannel) return true;
        mod.OpenLater(Tab.News); return false;
    }
}
