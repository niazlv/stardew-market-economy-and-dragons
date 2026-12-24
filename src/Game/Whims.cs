using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewValley;
using ValleyExchange.Core;
using ValleyExchange.Saga;
using SObject = StardewValley.Object;

namespace ValleyExchange;

/// <summary>Carries out club whims in the game world and hands out purchases. The core counts the money, here it's rain, feasts, fireworks and crates.</summary>
internal sealed class Whims
{
    /// <summary>Fireworks paid for but not shown: the mark travels in the save with the character who ordered them.</summary>
    private const string BookedKey = "ValleyExchange.Fireworks";
    /// <summary>In old saves the order sits in the market. We can't edit the market from here, so we remember which of the old ones has already been shown.</summary>
    private const string OldBooked = "fireworks-booked", OldShownKey = "ValleyExchange.FireworksShown";
    private const int FeastFriendship = 60;

    private readonly SagaHost host;
    private Market Market => this.host.Market;
    private Dictionary<string, int> Used => this.Market.Me.LastUsed;
    private string? OldOrder => this.Used.TryGetValue(OldBooked, out int day) && day.ToString() is var mark && !(Game1.player.modData.TryGetValue(OldShownKey, out string shown) && shown == mark) ? mark : null;
    private bool Booked => Game1.player.modData.ContainsKey(BookedKey) || this.OldOrder != null;
    /// <summary>Didn't fit in the bag and lies on the ground: what isn't picked up by evening goes to the lost and found.</summary>
    private readonly List<(GameLocation Place, Debris Drop)> dropped = new();
    private readonly Queue<float> salvos = new(); private float clock; private int reminded = -1;

    public Whims(SagaHost host) { this.host = host; }

    // ───── Order ─────

    /// <summary>Why the whim makes no sense today: a text key or null. Checked before payment.</summary>
    public string? WhyNot(string id) => id switch
    {
        "rain" => this.Ordered(id) ? "whim.rain.ordered" : Game1.weatherForTomorrow is "Rain" or "Storm" or "GreenRain" ? "whim.rain.already" : this.CanRain() ? null : "whim.rain.holiday",
        "feast" => this.Guests().Any() ? null : "whim.feast.nobody",
        "fireworks" => this.Booked ? "whim.fireworks.booked" : null,
        _ => null,
    };

    /// <summary>Paid for and still ahead: tomorrow's rain or the evening fireworks.</summary>
    public bool Ordered(string id) => id == "rain" ? this.Used.GetValueOrDefault("rain", -99) == this.Market.State.Day : id == "fireworks" && this.Booked;

    /// <summary>Asks the market to take the money and carries it out. False in the answer means nothing was taken.</summary>
    public void Order(string id, Action<bool> then)
    {
        if (this.WhyNot(id) != null) { then(false); return; } var boxes = this.BoxesFor(this.Market.DealCost("boxes"));
        this.host.Exchange.Do<int?>(nameof(Core.Market.Whim), cost => { if (cost != null) this.Perform(id, boxes); then(cost != null); }, id);
    }

    private void Perform(string id, List<(string Item, int Count)> boxes)
    {
        switch (id)
        {
            case "rain": Game1.netWorldState.Value.WeatherForTomorrow = Game1.weatherForTomorrow = "Rain"; Game1.playSound("thunder"); break; // Like a rain totem.
            case "feast": foreach (var npc in this.Guests().ToList()) Game1.player.changeFriendship(FeastFriendship, npc); Game1.playSound("reward"); break;
            case "fireworks": Game1.player.modData[BookedKey] = this.Market.State.Day.ToString(); Game1.playSound("purchase"); break;
            case "boxes": foreach (var (item, count) in boxes) this.Give(item, count); Game1.playSound("openChest"); break;
        }
    }

    /// <summary>The game still sets the weather itself on festivals, first days of the month and storm days; it doesn't rain at a wedding either.</summary>
    private bool CanRain()
    {
        var tomorrow = new WorldDate(Game1.Date); tomorrow.TotalDays++; if (Game1.player.friendshipData.Values.Any(f => f.WeddingDate?.TotalDays == tomorrow.TotalDays)) return false;
        return Game1.getWeatherModificationsForDate(tomorrow, "Rain") == "Rain";
    }

    /// <summary>Everyone the player knows who still lives in the valley.</summary>
    private IEnumerable<NPC> Guests() => Game1.player.friendshipData.Pairs.Where(f => !f.Value.IsDivorced()).Select(f => Game1.getCharacterFromName(f.Key)).Where(n => n != null && n.IsVillager)!;

    /// <summary>How many crates this money buys: a big company gets sent gold ones.</summary>
    public List<(string Item, int Count)> BoxesFor(int cost)
    {
        int golden = this.Market.Me.Level >= 2 ? cost / 4_000 : 0, plain = (cost - golden * 4_000) / 1_100; var list = new List<(string, int)>();
        if (golden > 0) list.Add(("(O)GoldenMysteryBox", golden)); if (plain > 0) list.Add(("(O)MysteryBox", plain)); return list;
    }

    // ───── Handout ─────

    /// <summary>Puts into the bag, the excess on the ground nearby. True if everything fit.</summary>
    public bool Give(string item, int count)
    {
        bool all = true; for (int left = count; left > 0;)
        {
            var stack = ItemRegistry.Create(item, left); stack.Stack = Math.Min(left, stack.maximumStackSize()); left -= stack.Stack; if (Game1.player.addItemToInventory(stack) is not { } rest) continue;
            all = false; this.dropped.Add((Game1.currentLocation, Game1.createItemDebris(rest, Game1.player.getStandingPosition(), Game1.player.FacingDirection, Game1.currentLocation)));
        }
        return all;
    }

    /// <summary>The game doesn't save things lying on the ground, so we take what wasn't picked up to the lost and found by the mayor's house.</summary>
    public void EndDay()
    {
        this.salvos.Clear(); foreach (var (place, drop) in this.dropped)
        {
            if (drop.item is not { } item || !place.debris.Contains(drop)) continue; drop.item = null; place.debris.Remove(drop);
            Game1.player.team.returnedDonations.Add(item); Game1.player.team.newLostAndFoundItems.Value = true;
        }
        this.dropped.Clear();
    }

    // ───── Fireworks ─────

    public void Update(GameTime time)
    {
        if (this.salvos.Count == 0 && !this.Booked) return; if (!Game1.shouldTimePass() || Game1.eventUp || Game1.activeClickableMenu != null) return;
        var farm = Game1.getFarm(); bool home = Game1.currentLocation == farm;
        if (this.salvos.Count > 0) 
        {
            // Left: the pyrotechnicians wait; left for good before seeing half of it: they'll repeat it tomorrow.
            if (!home || this.host.SceneActive || (this.clock += (float)time.ElapsedGameTime.TotalSeconds) < this.salvos.Peek()) return;
            this.salvos.Dequeue(); this.Launch(farm); if (this.salvos.Count == 10) this.Shown(); return;
        }
        if (!Game1.isDarkOut(farm)) return;
        if (!home) { if (this.reminded != this.Market.State.Day && Game1.timeOfDay < 2500) { this.reminded = this.Market.State.Day; Game1.addHUDMessage(new HUDMessage(T.Get("whim.fireworks.waiting"), HUDMessage.newQuest_type)); } return; }
        if (this.host.SceneActive) return; // A raid comes first: the pyrotechnicians can wait.
        // Sparser at the start, thick at the end.
        this.clock = 0; float at = .5f; for (int i = 0; i < 20; i++) { this.salvos.Enqueue(at); at += i < 6 ? 1.1f : i < 13 ? .7f : .3f; } Game1.addHUDMessage(new HUDMessage(T.Get("whim.fireworks.start"), HUDMessage.achievement_type));
    }

    private void Shown() { if (this.OldOrder is { } mark) Game1.player.modData[OldShownKey] = mark; Game1.player.modData.Remove(BookedKey); }

    /// <summary>The game itself launches the rocket, as if the player had placed it: the sound, fuse, flash and light are all its own.</summary>
    private void Launch(Farm farm)
    {
        var tile = Game1.player.Tile + new Vector2(Game1.random.Next(-9, 10), Game1.random.Next(0, 5)); var rocket = ItemRegistry.Create<SObject>("(O)" + Game1.random.Next(893, 896));
        rocket.placementAction(farm, (int)tile.X * 64, (int)tile.Y * 64, Game1.player);
    }
}
