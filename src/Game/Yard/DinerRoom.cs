using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using ValleyExchange.Core;

namespace ValleyExchange.Courtyard;

/// <summary>Restaurant: guests come and go by the clock, bubbles over the tables with a dish and a rating, on the wall the score and the taste of the week.</summary>
internal sealed class DinerRoom
{
    private readonly Rooms rooms; public DinerRoom(Rooms rooms) => this.rooms = rooms;
    private sealed record Guest(NPC Npc, int Seat, string Dish, int Stars, int Text);
    private List<Guest> guests = new(); private string stamp = "";
    /// <summary>Villagers from the previous save don't carry over into the new hall.</summary>
    public void Forget() { this.guests = new(); this.stamp = ""; }
    private DinerState Diner => this.rooms.Market.Me.Diner;
    private static readonly Dictionary<string, string> Taste = new() { ["soup"] = "199", ["fish"] = "214", ["sweet"] = "221", ["veggie"] = "196", ["homely"] = "210" };

    /// <summary>Sealed or under repair: the hall is empty.</summary>
    private bool Closed => this.rooms.Market.Down.ContainsKey("diner");
    /// <summary>How full the hall is at this hour: lunch, lull, dinner.</summary>
    private static double Crowd => Game1.timeOfDay switch { < 1000 or >= 2400 => 0, < 1130 => .35, < 1430 => .9, < 1700 => .5, < 2200 => 1, _ => .4 };

    /// <summary>Who is sitting now. The lineup changes every two hours; those with a fresh review sit down first.</summary>
    private List<Guest> Guests()
    {
        var m = this.rooms.Market; var d = this.Diner; var plan = this.rooms.Plan("diner"); int block = Game1.timeOfDay / 200; string now = $"{m.State.Day}|{block}|{Crowd}|{plan.Seats.Length}|{d.Menu.Count}|{d.Reviews.Count}|{d.Guests}|{this.Closed}"; if (now == this.stamp) return this.guests;
        this.stamp = now; this.guests = new(); if (d.Menu.Count == 0 || Crowd == 0 || this.Closed) return this.guests;
        var rng = new Random(m.State.Day * 97 + block); double full = d.Guests > 0 ? Math.Clamp(d.Guests / (double)BusinessCatalog.Diners[d.Level].Seats, .2, 1) : .4; int want = (int)Math.Ceiling(plan.Seats.Length * full * Crowd);
        var pool = new List<NPC>(); Utility.ForEachVillager(n => { if (n.CanSocialize && !n.IsInvisible && n.GetData()?.HomeRegion == "Town" && n.Sprite?.Texture != null) pool.Add(n); return true; });
        var orders = d.Orders.Count > 0 ? d.Orders.SelectMany(o => Enumerable.Repeat(o.Key, Math.Min(o.Value, 20))).ToList() : d.Menu.Keys.ToList(); var seats = Enumerable.Range(0, plan.Seats.Length).OrderBy(_ => rng.Next()).ToList();
        foreach (var npc in pool.OrderBy(n => d.Reviews.Any(r => r.Who == n.Name && m.State.Day - r.Day <= 2) ? 0 : 1).ThenBy(_ => rng.Next()).Take(Math.Min(want, seats.Count)))
        {
            var review = d.Reviews.FirstOrDefault(r => r.Who == npc.Name && m.State.Day - r.Day <= 2); double mood = d.Rating > 0 ? d.Rating : 3;
            this.guests.Add(new(npc, seats[this.guests.Count], review?.Dish ?? orders[rng.Next(orders.Count)], review?.Stars ?? (int)Math.Clamp(Math.Round(mood + (rng.NextDouble() - .5) * 1.4), 1, 5), review?.Text ?? rng.Next(3)));
        }
        return this.guests;
    }
    /// <summary>The real villager came in here on their own, so their seat is free.</summary>
    private static bool Away(Guest g) => g.Npc.currentLocation != Game1.currentLocation;

    public void Draw(SpriteBatch b)
    {
        var plan = this.rooms.Plan("diner"); var all = this.Guests(); double t = Rooms.Now;
        for (int i = 0; i < all.Count; i++)
        {
            var g = all[i]; if (!Away(g)) continue; var (at, facing) = plan.Seats[g.Seat]; bool stool = at.Y == 8 && facing == 0; var foot = new Vector2(at.X * 64, (at.Y + 1) * 64); int nod = (t + i * 1.3) % 5 < .35 ? 4 : 0;
            var (feet, shown, depth, plate) = facing switch
            {
                2 => (foot + new Vector2(0, 28 + nod), 24, (foot.Y - 30) / 10000f, new Vector2(at.X * 64 + 20, (at.Y + 1) * 64 + 14)),
                1 => (foot + new Vector2(8, -8 + nod), 25, (foot.Y - 10) / 10000f, new Vector2((at.X + 1) * 64 + 14, at.Y * 64 - 26)),
                3 => (foot + new Vector2(-8, -8 + nod), 25, (foot.Y - 10) / 10000f, new Vector2(at.X * 64 - 46, at.Y * 64 - 26)),
                _ => stool ? (foot + new Vector2(0, -20 + nod), 26, (foot.Y - 10) / 10000f, new Vector2(at.X * 64 + 16, (at.Y - 2) * 64 + 36)) : (foot + new Vector2(0, -16 + nod), 26, (foot.Y - 66) / 10000f, new Vector2(at.X * 64 + 12, (at.Y - 1) * 64 - 20)),
            };
            People.Draw(b, g.Npc, feet, facing, shown, depth); Rooms.Item(b, g.Dish, plate, stool ? (at.Y * 64 - 60) / 10000f : .0002f, 2f);
            double turn = (t + i * 2.9) % Math.Max(9, all.Count * 1.4); if (turn < 4.2) Rooms.Bubble(b, feet + new Vector2(32, -124), turn < 2.4 ? g.Dish : null, g.Stars);
        }
        if (this.rooms.Looks["diner"].Level > 0 && !this.Closed && Game1.timeOfDay is >= 900 and < 2430) { var w = Crew.Round(new[] { -2, 0, 1 }.Select(x => new Vector2((plan.Bar.X + x) * 64, (plan.Bar.Y + 1) * 64 - 8)).ToList(), 5); Crew.Draw(b, "bar", w.Feet, w.Walking ? w.Facing : 2, w.Walking, (w.Feet.Y - 4) / 10000f); }
        this.DrawBoard(b, new Vector2(plan.Board.X * 64, 72));
    }

    private void DrawBoard(SpriteBatch b, Vector2 at)
    {
        float depth = .019f; this.rooms.Prop(b, "chalk", at, depth); double rating = this.Diner.Rating;
        for (int i = 0; i < 5; i++)
        {
            var star = at + new Vector2(28 + i * 28, 24); void Star(int w, Color c, float d) => b.Draw(Game1.mouseCursors, Game1.GlobalToLocal(Game1.viewport, star), new Rectangle(346, 400, w, 8), c, 0f, Vector2.Zero, 3f, SpriteEffects.None, d);
            Star(8, Color.Black * .45f, depth + 1e-5f); int part = (int)Math.Round(Math.Clamp(rating - i, 0, 1) * 8); if (part > 0) Star(part, Color.White, depth + 2e-5f);
        }
        Rooms.Item(b, Taste.GetValueOrDefault(this.Diner.Craving, "210"), at + new Vector2(80, 64), depth + 1e-5f, 2.25f);
    }

    /// <summary>Quiet chatter: the more people, the more often.</summary>
    public void Update()
    {
        var all = this.Guests(); if (all.Count == 0) return; var rng = Game1.random; var g = all[rng.Next(all.Count)]; var at = this.rooms.Plan("diner").Seats[g.Seat].At.ToVector2();
        if (rng.NextDouble() < Math.Min(.7, all.Count * .07)) Rooms.Murmur("dialogueCharacter", at, .22f, 900 + rng.Next(9) * 100); else if (rng.NextDouble() < .03) Rooms.Murmur("sipTea", at, .4f);
    }

    public bool Talk(int seat)
    {
        if (this.Guests().FirstOrDefault(g => g.Seat == seat) is not { } g || !Away(g)) return false;
        People.Say(g.Npc, T.Get($"review.{g.Stars}.{g.Text}", new { dish = T.Good(g.Dish) })); return true;
    }

    public bool ReadBoard()
    {
        var d = this.Diner; Game1.drawObjectDialogue(this.Closed ? T.Get("yard.sealed", new { name = T.Get("yard.diner"), day = T.Date(this.rooms.Market.Down["diner"]) }) : d.Menu.Count == 0 ? T.Get("yard.rating.none") : T.Get("yard.rating", new { n = d.Rating.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture), craving = T.Get("craving." + d.Craving), guests = d.Guests })); return true;
    }
}
