using System;
using System.Collections.Generic;
using HarmonyLib;
using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Mods;

namespace ValleyExchange.Saga.Raids;

/// <summary>Raid patches: watering can and pickaxe on our cells, weapon swing, water in a barrel, solid crates, drawing inside the world. With no raid running, each is a single null check.</summary>
internal static class RaidHooks
{
    private static bool installed; private static IMonitor log = null!;
    /// <summary>The raid going on before the player's eyes.</summary>
    public static Raid? Live;

    public static void Install(ModEntry mod)
    {
        if (installed) return; installed = true; log = mod.Monitor; var harmony = new Harmony(mod.ModManifest.UniqueID + ".raids");
        void Patch(string method, Type[] args, string? prefix, string? postfix)
        {
            try { harmony.Patch(AccessTools.Method(typeof(GameLocation), method, args) ?? throw new MissingMethodException(nameof(GameLocation), method), prefix is null ? null : new HarmonyMethod(typeof(RaidHooks), prefix), postfix is null ? null : new HarmonyMethod(typeof(RaidHooks), postfix)); }
            catch (Exception e) { mod.Monitor.Log($"Patch GameLocation.{method} failed to apply, evening raids will be incomplete: {e.Message}", LogLevel.Error); }
        }
        Patch(nameof(GameLocation.performToolAction), new[] { typeof(Tool), typeof(int), typeof(int) }, null, nameof(AfterTool));
        Patch(nameof(GameLocation.CanRefillWateringCanOnTile), new[] { typeof(int), typeof(int) }, null, nameof(AfterRefill));
        Patch(nameof(GameLocation.damageMonster), new[] { typeof(Rectangle), typeof(int), typeof(int), typeof(bool), typeof(float), typeof(int), typeof(float), typeof(float), typeof(bool), typeof(Farmer), typeof(bool) }, nameof(BeforeSwing), nameof(AfterSwing));
        Patch(nameof(GameLocation.isCollidingPosition), new[] { typeof(Rectangle), typeof(xTile.Dimensions.Rectangle), typeof(bool), typeof(int), typeof(bool), typeof(Character), typeof(bool), typeof(bool), typeof(bool), typeof(bool) }, null, nameof(AfterCollide));
        // It has to be drawn in the world's common batch, or fire and sacks end up on top of the player.
        mod.Helper.Events.Display.RenderedStep += (_, e) => { if (e.Step == RenderSteps.World_Sorted && Live is { } raid && Context.IsWorldReady && !Game1.eventUp && ReferenceEquals(Game1.currentLocation, raid.Place)) Guard("drawing", () => raid.PaintWorld(e.SpriteBatch)); };
    }

    private static void Guard(string where, Action action) { try { action(); } catch (Exception e) { log.LogOnce($"Raid failure in {where}: {e}", LogLevel.Error); } }
    private static bool Here(GameLocation place) => Live != null && ReferenceEquals(Live.Place, place);

    private static void AfterTool(GameLocation __instance, Tool t, int tileX, int tileY, ref bool __result) { if (!Here(__instance) || t is null) return; bool ours = false; Guard("tool hit", () => ours = Live!.OnTool(t, new Point(tileX, tileY))); __result |= ours; }
    private static void AfterRefill(GameLocation __instance, int tileX, int tileY, ref bool __result) { if (!__result && Here(__instance)) __result = Live!.IsWater(new Point(tileX, tileY)); }
    private static void BeforeSwing(GameLocation __instance, Rectangle areaOfEffect, int minDamage, int maxDamage, bool isBomb, Farmer who, ref Dictionary<int, int>? __state) { if (!Here(__instance)) return; __state = Live!.Vitals(); if (who is null || who.IsLocalPlayer) Guard("swing", () => Live!.OnSwing(areaOfEffect, minDamage, maxDamage, isBomb)); }
    private static void AfterSwing(GameLocation __instance, Farmer who, Dictionary<int, int>? __state) { if (__state != null && Here(__instance)) Guard("hit counting", () => Live!.Tally(__state, who)); }
    private static void AfterCollide(GameLocation __instance, Rectangle position, bool isFarmer, ref bool __result) { if (!__result && isFarmer && Here(__instance)) __result = Live!.Blocks(position); }
}
