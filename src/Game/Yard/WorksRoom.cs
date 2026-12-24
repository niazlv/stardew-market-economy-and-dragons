using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using ValleyExchange.Core;
using ValleyExchange.UI;
using xTile;
using xTile.Tiles;

namespace ValleyExchange.Courtyard;

/// <summary>Common hall: a plot per workshop. Running means the machines move and smoke, stopped means dark, broken means soot and a sign.</summary>
internal sealed class WorksRoom
{
    private const int BayWidth = 8;
    private readonly Rooms rooms; public WorksRoom(Rooms rooms) => this.rooms = rooms;
    private static readonly string[] Order = { "bakery", "dairy", "cannery", "brewery", "smelter", "atelier" };
    /// <summary>A plot's machines: "idle, working" pairs from the game's big craftables sheet. Next is the sound of work.</summary>
    private static readonly Dictionary<string, ((int Off, int On)[] Machines, string Sound, bool Smoke)> Kit = new()
    {
        ["bakery"] = (new[] { (114, 115) }, "woodyStep", true), ["dairy"] = (new[] { (16, 16), (24, 24) }, "bubbles", false), ["cannery"] = (new[] { (15, 15) }, "clank", false),
        ["brewery"] = (new[] { (12, 12), (163, 163) }, "bubbles", false), ["smelter"] = (new[] { (13, 14) }, "hammer", true), ["atelier"] = (new[] { (17, 18), (247, 247) }, "scissors", false),
    };
    private PlantState? Plant(string id) => this.rooms.Market.Me.Plants.FirstOrDefault(p => p.Id == id);
    /// <summary>Sealed by the tax office: intact, but not running.</summary>
    private bool Sealed(string id) => YardHost.Sealed(this.rooms.Market, id);
    private bool Broken(string id) => this.rooms.Market.Down.ContainsKey(id) && !this.Sealed(id);
    private static int Machines(PlantState p) => Math.Clamp(p.Level + 1, 2, 6);
    private bool Runs(PlantState? p) => p is { Paused: false } && !this.rooms.Market.Down.ContainsKey(p.Id);
    private static bool Shift => Game1.timeOfDay is >= 600 and < 2000;
    public int Busy => this.rooms.Market.Me.Plants.Count(this.Runs);
    private Point Bay(string id) => this.rooms.Plan("works").Bays[Array.IndexOf(Order, id)];

    // ───── Map ─────

    /// <summary>What the obstacles and light on the map depend on.</summary>
    public string State() => this.rooms.Looks["works"].Level == 0 ? "" : string.Join(",", this.rooms.Market.Me.Plants.Select(p => $"{p.Id}{Machines(p)}{this.Runs(p)}"));

    /// <summary>Places invisible obstacles on the map under the machines: they draw themselves, but you can't walk through them.</summary>
    public void Furnish(Map map)
    {
        if (this.rooms.Looks.GetValueOrDefault("works") is not { Level: > 0 }) return; var layer = map.GetLayer("Buildings"); var sheet = map.TileSheets.First(s => s.ImageSource.Contains("townInterior") && !s.ImageSource.Contains("townInterior_2")); var light = new List<string> { map.Properties["Light"].ToString() };
        foreach (string id in Order)
        {
            var bay = this.Bay(id); var plant = this.Plant(id);
            foreach (int x in plant is null ? new[] { 3, 4 } : Enumerable.Range(0, Machines(plant) + 1).Append(BayWidth - 1)) { int y = bay.Y + (plant is null ? 1 : 0); layer.Tiles[bay.X + x, y] = new StaticTile(layer, sheet, BlendMode.Alpha, 48); layer.Tiles[bay.X + x, y].Properties["Action"] = "ValleyExchange.Plant " + id; }
            if (this.Runs(plant) && Kit[id].Smoke) for (int i = 0; i < Machines(plant!); i += 2) light.Add($"{bay.X + 1 + i} {bay.Y} 4");
        }
        map.Properties["Light"] = string.Join(" ", light);
    }

    // ───── Drawing ─────

    public void Draw(SpriteBatch b)
    {
        int n = 0; foreach (string id in Order)
        {
            var bay = this.Bay(id); var plant = this.Plant(id); var corner = bay.ToVector2() * 64f; float back = (bay.Y * 64 - 20) / 10000f, row = (bay.Y * 64 + 58) / 10000f; n++;
            if (plant is null) { b.Draw(Game1.bigCraftableSpriteSheet, Game1.GlobalToLocal(Game1.viewport, corner + new Vector2(3 * 64 + 32, 0)), StardewValley.Object.getSourceRectForBigCraftable(37), Color.White, 0f, Vector2.Zero, 4f, SpriteEffects.None, row + .0064f); Rooms.Shade(b, new(bay.X, bay.Y, BayWidth, 4), Color.Black * .35f, .0001f); continue; }

            var line = BusinessCatalog.Plant(id).Lines[plant.Line]; bool runs = this.Runs(plant), broken = this.Broken(id); int count = Machines(plant); var tone = broken ? new Color(120, 110, 110) : Color.White;
            this.rooms.Prop(b, "small", corner + new Vector2(BayWidth * 32 - 40, -148), back); Rooms.Item(b, YardHost.PlantIcons[id].ToString(), corner + new Vector2(BayWidth * 32 - 32, -140), back + 1e-5f);
            void Crate(float x, string item) { b.Draw(Game1.bigCraftableSpriteSheet, Game1.GlobalToLocal(Game1.viewport, corner + new Vector2(x, -72)), StardewValley.Object.getSourceRectForBigCraftable(119), tone, 0f, Vector2.Zero, 4f, SpriteEffects.None, row); Rooms.Item(b, item, corner + new Vector2(x + 8, -44), row + 1e-5f, 3f, tone); }
            Crate(0, line.Inputs[0].Id); Crate((BayWidth - 1) * 64, line.Output);
            for (int i = 0; i < count; i++)
            {
                var kit = Kit[id].Machines[i % Kit[id].Machines.Length]; float swing = runs ? .035f * (float)Math.Sin(Rooms.Now * 7 + i * 1.7) : 0; var foot = corner + new Vector2((i + 1) * 64 + 32, 60);
                b.Draw(Game1.bigCraftableSpriteSheet, Game1.GlobalToLocal(Game1.viewport, foot), StardewValley.Object.getSourceRectForBigCraftable(runs ? kit.On : kit.Off), tone, 0f, new Vector2(8, 32), new Vector2(4 + swing * 4, 4 - swing * 4), SpriteEffects.None, row);
            }
            // Now and then a finished item pops up over one of the machines.
            if (runs) { double t = (Rooms.Now + n * 1.9) % 9; if (t < 2.6) Rooms.Bubble(b, corner + new Vector2(((int)((Rooms.Now + n * 1.9) / 9) % count + 1) * 64 + 32, -64), line.Output, 0); }
            if (this.Worker(id) is { } w) Crew.Draw(b, id, w.Feet, w.Facing, w.Walking, (w.Feet.Y - 4) / 10000f);
            if (broken)
            {
                bool fire = this.rooms.Looks["works"].Harm != Harm.Frost; this.rooms.Prop(b, fire ? "soot" : "frost", corner - new Vector2(0, 192), .9f, Color.White * .85f, new Rectangle(n * 11 % 30, 40, BayWidth * 16, 112)); if (!fire) this.rooms.Prop(b, n % 2 == 0 ? "ice1" : "ice2", corner - new Vector2(-48, 192), .901f);
                this.rooms.Prop(b, "repair", corner + new Vector2(BayWidth * 32 - 40, 40), .902f);
            }
            else if (!runs) Rooms.Shade(b, new(bay.X, bay.Y - 3, BayWidth, 7), new Color(10, 8, 30) * .5f, .9f);
            if (this.Sealed(id)) this.rooms.Inspector.Tape(b, corner + new Vector2(0, 8), BayWidth / 2, .902f);
        }
    }

    /// <summary>A shift worker: goes around the machines and crates on their plot.</summary>
    private (Vector2 Feet, int Facing, bool Walking)? Worker(string id)
    {
        if (!Shift || this.Plant(id) is not { } plant || !this.Runs(plant)) return null; var bay = this.Bay(id);
        var stops = Enumerable.Range(0, Machines(plant) + 1).Append(BayWidth - 1).Select(i => new Vector2((bay.X + i) * 64, (bay.Y + 2) * 64 - 8)).ToList(); return Crew.Round(stops, Array.IndexOf(Order, id) + 7);
    }
    public string? WorkerAt(Vector2 tile) => Order.FirstOrDefault(id => this.Worker(id) is { } w && new Rectangle((int)w.Feet.X, (int)w.Feet.Y - 128, 64, 128).Contains((tile * 64f + new Vector2(32)).ToPoint()));

    public void Update()
    {
        var rng = Game1.random; foreach (var plant in this.rooms.Market.Me.Plants)
        {
            if (!this.Runs(plant)) { if (this.Broken(plant.Id) && this.rooms.Looks["works"].Harm == Harm.Fire && rng.NextDouble() < .12) YardHost.Smoke(this.Spot(plant, rng), new Color(70, 65, 65), 2.4f); continue; }
            var kit = Kit[plant.Id]; if (kit.Smoke && rng.NextDouble() < .2) YardHost.Smoke(this.Spot(plant, rng), Color.Gray * .8f, 1.6f);
            if (Shift && rng.NextDouble() < .05) Rooms.Murmur(kit.Sound, this.Bay(plant.Id).ToVector2() + new Vector2(4, 1), .35f);
        }
    }
    private Vector2 Spot(PlantState p, Random rng) => this.Bay(p.Id).ToVector2() * 64f + new Vector2((rng.Next(Machines(p)) + 1) * 64 + 12, -84);

    public bool Talk(string id)
    {
        var m = this.rooms.Market; var plant = this.Plant(id); string name = T.Get($"plant.{id}.name");
        if (plant is null) Game1.drawObjectDialogue(T.Get("yard.bay.free", new { name, gold = T.Gold(BusinessCatalog.Plant(id).Cost) }));
        else if (this.Sealed(id)) Game1.drawObjectDialogue(T.Get("yard.sealed", new { name, day = T.Date(m.Down[id]) }));
        else if (m.Down.TryGetValue(id, out int until)) Game1.drawObjectDialogue(T.Get("yard.shut", new { day = T.Date(until) }));
        else if (plant.Paused) Game1.drawObjectDialogue(T.Get("yard.bay.idle", new { name }));
        else if (!Shift) Game1.drawObjectDialogue(T.Get("yard.bay.night", new { name }));
        else Game1.drawObjectDialogue(T.Get($"worker.{id}.{Game1.random.Next(3)}"));
        return true;
    }
}
