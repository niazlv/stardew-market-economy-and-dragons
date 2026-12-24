using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Monsters;
using StardewValley.Projectiles;
using ValleyExchange;
using ValleyExchange.Core;
using ValleyExchange.Saga;
using ValleyExchange.Saga.Raids;

namespace ExchangeHarness;

/// <summary>Bugs found by reading the code: each must stay fixed.</summary>
public sealed partial class ModEntry
{
    IEnumerable<int> Review()
    {
        foreach (int w in this.Start()) yield return w; this.Hero("(W)32", 5, 500); var m = this.Ex.Market; var p = Game1.player; foreach (int w in this.ToLair("kvashnya", Season.Spring, 1000)) yield return w; var boss = this.Lair.Boss!; var place = Game1.currentLocation;
        Check("the fight is on", this.Lair.Active && m.Saga.Arc is not null);

        // Mid-fight you can't buy your way out through the exchange: the boss would keep fighting after peace.
        var page = this.Show(Tab.Saga, "threat"); foreach (int w in this.Drawn()) yield return w; if (!page.Spots.ContainsKey("pay")) { page.Sub = "demand"; foreach (int w in this.Drawn()) yield return w; }
        this.shot = "review-demand"; yield return 4; this.Off(page, "pay"); this.Off(page, "haggle"); Game1.exitActiveMenu(); yield return 10; Check("the fight was not interrupted", this.Lair.Active && m.Saga.Arc is not null);

        // Finishing off with a slingshot while helpers, someone else's monster and more shots are in the air.
        var alien = new RockCrab(boss.Position + new Vector2(0, 700)) { Speed = 0 }; place.characters.Add(alien); for (int i = 0; i < 4; i++) Minions.Add(place, new GreenSlime(boss.Position + new Vector2(300 + i * 60, 260), Color.Yellow), 50, 1);
        void Shoot(Vector2 from, Vector2 speed) => place.projectiles.Add(new BasicProjectile(40, 390, 0, 0, 0, speed.X, speed.Y, from, "hammer", null, null, false, true, place, p));
        int shots = 0; for (int i = 0; i < 1500 && !boss.Dead; i++)
        {
            p.health = p.maxHealth; if (!boss.isInvincible()) boss.Health = 1; if (i % 6 == 0) { var box = boss.GetBoundingBox(); for (int k = 0; k < 3; k++) { Shoot(new Vector2(box.Center.X - 32 + k * 20, box.Center.Y - 32), new Vector2(k - 1, 0)); shots++; } } yield return 1;
        }
        Check("finished off with the slingshot", boss.Dead, $"shots {shots}"); yield return 3; Check("the helpers vanished", !place.characters.Any(Minions.IsOurs)); Check("an unrelated monster is unharmed", place.characters.Contains(alien)); Check("the victory counts", m.Saga.Arc is null && m.Saga.Seals.Contains("kvashnya"));
        for (int i = 0; i < 900 && this.Lair.Active; i++) yield return 1; Check("the lair closed", !this.Lair.Active && Clean(out string left), left = ""); place.characters.Remove(alien);

        // Fights turned off in settings mid-battle: the boss leaves at once, remembers its wounds.
        m.Saga.Arc = null; foreach (int w in this.ToLair("gorislav", Season.Summer, 1000)) yield return w; boss = this.Lair.Boss!; boss.Health = boss.MaxHealth * 6 / 10; Check("the second fight is on", this.Lair.Active); this.market.Config.BossFights = false; yield return 5;
        Check("fights are off, so no boss", !this.Lair.Active && Clean(out left), left); Check("the wounds are recorded", m.Saga.Arc is { } arc && Math.Abs(arc.Health - .6) < .02, $"{m.Saga.Arc?.Health:P0}"); this.market.Config.BossFights = true;

        // Fireworks: left midway, the pyrotechnics wait; didn't come back, they'll repeat tomorrow.
        m.State.Player.LastUsed["fireworks-booked"] = m.State.Day; m.Saga.Arc = null; Game1.isRaining = false; p.eventsSeen.Add("1590166"); p.eventsSeen.Add("897405"); Game1.timeOfDay = 2030; var whims = this.Ex.Host!.Whims; var salvos = (Queue<float>)Peek(whims, "salvos")!;
        foreach (int w in this.Go("Farm", 64, 18)) yield return w; for (int i = 0; i < 900 && salvos.Count is 0 or > 17; i++) yield return 1; int rest = salvos.Count; Check("the fireworks started", rest is > 10 and <= 17, $"left {rest}");
        Game1.warpFarmer("FarmHouse", 9, 9, 2); for (int i = 0; i < 300 && Game1.currentLocation is StardewValley.Farm; i++) yield return 1; yield return 200; Check("nobody fires without the host", salvos.Count >= rest - 1, $"{rest} > {salvos.Count}"); foreach (int w in this.Sleep()) yield return w; Check("fireworks not seen to the end will be repeated", whims.WhyNot("fireworks") == "whim.fireworks.booked");
    }
    /// Same for evening raids.
    IEnumerable<int> Review2()
    {
        foreach (int w in this.Start()) yield return w; this.Rich(1); var m = this.Ex.Market; var p = Game1.player; p.Money = 500_000; p.eventsSeen.Add("1590166"); p.eventsSeen.Add("897405"); string yard = ValleyExchange.Saga.Yard.Name; Sow(56, 22, 14, 9);
        IEnumerable<int> Wait() { for (int i = 0; i < 60 && !this.Evening.Active; i++) yield return 1; }

        // You can't negotiate during a raid; left and paid off, the raid is called off, nothing to report.
        foreach (int w in this.RaidGo("BusStop", 20, 12)) yield return w; var plan = this.Tonight("kvashnya", Threat.Crops, 25, false); foreach (int w in this.RaidGo("Farm", 63, 32)) yield return w; foreach (int w in Wait()) yield return w; Check("a raid is on", this.Evening.Active);
        var page = this.Show(Tab.Saga, "threat"); foreach (int w in this.Drawn()) yield return w; this.Off(page, "decoy"); this.Off(page, "redirect"); Game1.exitActiveMenu(); yield return 5;
        foreach (int w in this.RaidGo("BusStop", 20, 12)) yield return w; Check("walked away, the raid waits", !this.Evening.Active && this.Evening.Now != null && Ours() == 0); m.Saga.Arc!.Demand = 100; Check("bought off", m.PayTribute(p.Money) != null && m.Saga.Arc is null); foreach (int w in this.RaidGo("Farm", 63, 32)) yield return w; yield return 60;
        Check("nobody came after the buyout", this.Evening.Now is null && Ours() == 0 && plan.Fought is null);

        // Left and turned fights off: the scene doesn't wait for a return.
        plan = this.Tonight("kvashnya", Threat.Crops, 25, false); foreach (int w in Wait()) yield return w; foreach (int w in this.RaidGo("BusStop", 20, 12)) yield return w; this.market.Config.BossFights = false; yield return 5; Check("fights are off, the raid is closed", this.Evening.Now is null && plan.Fought != null, $"share {plan.Fought}"); this.market.Config.BossFights = true;

        // Late to the ice hearts: they've had time to grow. The slingshot takes them.
        plan = this.Tonight("stuzha", Threat.Frost, 25, false); Game1.timeOfDay = 2030; foreach (int w in this.RaidGo(yard, 24, 18)) yield return w; foreach (int w in Wait()) yield return w; yield return 10; var raid = this.Evening.Now!; var hearts = ((System.Collections.IEnumerable)Peek(raid, "hearts")!).Cast<object>().ToList(); float Of(object h, string what) => (float)Peek(h, what)!;
        Check("too late, the hearts have grown", hearts.Count > 3 && Of(hearts[0], "Age") > 40 && Of(hearts[0], "Full") > Of(hearts[^1], "Full"), $"hearts {hearts.Count}, first one {Of(hearts[0], "Age"):0} s"); Bag(ItemRegistry.Create("(W)32"));
        var foot = (Vector2)Peek(hearts[0], "Foot")!; float left = Of(hearts[0], "Left"); int saved = raid.Saved; for (int i = 0; i < 700 && raid.Saved == saved; i++) { p.health = p.maxHealth; if (i % 20 == 0) Game1.currentLocation.projectiles.Add(new BasicProjectile(5, 390, 0, 0, 0, 6, 0, foot + new Vector2(-180, -70), null, null, null, false, true, Game1.currentLocation, p)); yield return 1; }
        Check("the slingshot hits hearts", raid.Saved > saved, $"held for {left:0.0}");

        // A big field is damaged without a hitch.
        foreach (int w in this.RaidGo("BusStop", 20, 12)) yield return w; this.Evening.Clear(); m.Saga.Arc = null; Sow(8, 12, 66, 44); int beds = CropDamage.Beds(Game1.getFarm()).Count; var watch = System.Diagnostics.Stopwatch.StartNew(); int gone = CropDamage.Apply(.5, 3); Check("a big field goes fast", beds > 1500 && gone == beds / 2 && watch.ElapsedMilliseconds < 400, $"{gone} of {beds} for {watch.ElapsedMilliseconds} ms");

        // Quit to the menu mid-raid: we keep nothing from the old world.
        this.Rich(1); this.Tonight("mytar", Threat.Theft, 25, false); foreach (int w in this.RaidGo(yard, 24, 18)) yield return w; foreach (int w in Wait()) yield return w; Check("the thieves came", this.Evening.Active && RaidHooks.Live != null); Game1.ExitToTitle(); while (Game1.activeClickableMenu is not StardewValley.Menus.TitleMenu || Context.IsWorldReady) yield return 5; yield return 30;
        Check("the menu has no raid", RaidHooks.Live is null, Game1.getMusicTrackName(StardewValley.GameData.MusicContext.Event));
    }
}
