using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;
using ValleyExchange.Core;
using ValleyExchange.Saga;
using ValleyExchange.UI;

namespace ValleyExchange.Courtyard;

/// <summary>Spots in a room, marked up along with the map (tools/yard/rooms.py): door, shelves, plots, chairs.</summary>
internal sealed record RoomPlan(Point Door, Point[] Racks, Point[] Bays, (Point At, int Facing)[] Seats, Point Board, Point Bar);

/// <summary>Depot, workshops and restaurant from the inside. The maps give walls and furniture, everything alive and changeable is drawn here.</summary>
internal sealed class Rooms
{
    private readonly ModEntry mod; private readonly Dictionary<string, RoomPlan> plans; private readonly Dictionary<string, Rectangle> props; private Texture2D? own;
    private string inside = ""; private ICue? hum;
    public WorksRoom Works { get; } public DepotRoom Depot { get; } public DinerRoom Diner { get; } public Inspector Inspector { get; }
    public Dictionary<string, Look> Looks { get; set; } = new();
    internal Market Market => this.mod.Exchange!.Market;

    public Rooms(ModEntry mod)
    {
        this.mod = mod; string Read(string file) => File.ReadAllText(Path.Combine(mod.Helper.DirectoryPath, "assets", "yard", file));
        using (var doc = JsonDocument.Parse(Read("rooms.json"))) this.plans = doc.RootElement.EnumerateObject().ToDictionary(p => p.Name, p => Parse(p.Value));
        using (var doc = JsonDocument.Parse(Read("facades.json"))) this.props = doc.RootElement.GetProperty("props").EnumerateObject().ToDictionary(p => p.Name, p => { var r = Ints(p.Value); return new Rectangle(r[0], r[1], r[2], r[3]); });
        this.Works = new WorksRoom(this); this.Depot = new DepotRoom(this); this.Diner = new DinerRoom(this); this.Inspector = new Inspector(mod);
        void Action(string key, Func<string, bool> run) => GameLocation.RegisterTileAction("ValleyExchange." + key, (_, args, who, _) => who.IsLocalPlayer && mod.Exchange != null && run(args.Length > 1 ? args[1] : ""));
        Action("Desk", id => { mod.Open(id == "depot" ? Tab.Market : Tab.Works); return true; });
        Action("Rack", i => this.Depot.Read(int.Parse(i))); Action("Plant", this.Works.Talk); Action("Guest", i => this.Diner.Talk(int.Parse(i))); Action("Rating", _ => this.Diner.ReadBoard());
        mod.Helper.Events.Input.ButtonPressed += this.OnButton;
    }

    private static int[] Ints(JsonElement e) => e.EnumerateArray().Select(v => v.GetInt32()).ToArray();
    private static RoomPlan Parse(JsonElement e)
    {
        List<int[]> List(string key) => e.TryGetProperty(key, out var v) ? v.EnumerateArray().Select(Ints).ToList() : new(); Point At(string key) => e.TryGetProperty(key, out var v) ? P(Ints(v)) : Point.Zero; static Point P(int[] v) => new(v[0], v[1]);
        return new(At("door"), List("racks").Select(P).ToArray(), List("bays").Select(P).ToArray(), List("seats").Select(v => (P(v), v[2])).ToArray(), At("board"), At("bar"));
    }

    /// <summary>Map name: workshops have one, the depot and restaurant grow.</summary>
    public static string PlanName(string id, int level) => id == "works" ? id : id + Math.Clamp(level, 1, 4);
    public RoomPlan Plan(string id) => this.plans[PlanName(id, this.Looks[id].Level)];

    // ───── Common drawing ─────

    /// <summary>Time for animations in seconds.</summary>
    public static double Now => Game1.currentGameTime.TotalGameTime.TotalSeconds;
    public void Prop(SpriteBatch b, string name, Vector2 at, float depth, Color? color = null, Rectangle? part = null, float scale = 4f)
    {
        if (this.own is null || this.own.IsDisposed) this.own = this.mod.Helper.ModContent.Load<Texture2D>("assets/yard/props.png");
        var r = this.props[name]; if (part is { } p) r = new(r.X + p.X, r.Y + p.Y, Math.Min(p.Width, r.Width - p.X), Math.Min(p.Height, r.Height - p.Y));
        b.Draw(this.own, Game1.GlobalToLocal(Game1.viewport, at), r, color ?? Color.White, 0f, Vector2.Zero, scale, SpriteEffects.None, depth);
    }
    public static void Item(SpriteBatch b, string id, Vector2 at, float depth, float scale = 4f, Color? color = null)
    {
        var data = ItemRegistry.GetDataOrErrorItem("(O)" + id); b.Draw(data.GetTexture(), Game1.GlobalToLocal(Game1.viewport, at), data.GetSourceRect(), color ?? Color.White, 0f, Vector2.Zero, scale, SpriteEffects.None, depth);
    }
    public static void Shade(SpriteBatch b, Rectangle tiles, Color color, float depth) => b.Draw(Game1.staminaRect, Game1.GlobalToLocal(Game1.viewport, new Rectangle(tiles.X * 64, tiles.Y * 64, tiles.Width * 64, tiles.Height * 64)), null, color, 0f, Vector2.Zero, SpriteEffects.None, depth);
    /// <summary>A bubble, like over a finished machine. At is the point the tail looks at.</summary>
    public static void Bubble(SpriteBatch b, Vector2 at, string? item, int stars, float alpha = 1f)
    {
        float bob = 4f * (float)Math.Round(Math.Sin(Now * 2.5), 2); var top = at + new Vector2(-40, -100 + bob); float depth = .97f + at.X / 1e7f;
        b.Draw(Game1.mouseCursors, Game1.GlobalToLocal(Game1.viewport, top), new Rectangle(141, 465, 20, 24), Color.White * .85f * alpha, 0f, Vector2.Zero, 4f, SpriteEffects.None, depth);
        if (item != null) { Item(b, item, top + new Vector2(8, 6), depth + 1e-5f, 4f, Color.White * alpha); return; }
        b.Draw(Game1.mouseCursors, Game1.GlobalToLocal(Game1.viewport, top + new Vector2(10, 24)), new Rectangle(346, 400, 8, 8), Color.White * alpha, 0f, Vector2.Zero, 4f, SpriteEffects.None, depth + 1e-5f);
        Utility.drawTinyDigits(stars, b, Game1.GlobalToLocal(Game1.viewport, top + new Vector2(48, 28)), 4f, depth + 2e-5f, Color.White * alpha);
    }

    public void Draw(SpriteBatch b, string place)
    {
        if (place == Yard.DepotRoom) this.Depot.Draw(b); else if (place == Yard.WorksRoom) this.Works.Draw(b); else if (place == Yard.DinerRoom) this.Diner.Draw(b);
    }

    // ───── Sound and small events ─────

    public void Update(string place, uint ticks)
    {
        if (place != this.inside) { this.Leave(); this.inside = place; }
        // A workshop could have been stopped or started through the exchange without leaving it.
        bool runs = place == Yard.WorksRoom && this.Works.Busy > 0; if (!runs) this.Quiet(); else if (this.hum is null && Game1.soundBank.Exists("heavyEngine")) Game1.playSound("heavyEngine", out this.hum);
        if (this.hum != null) this.hum.Volume = Math.Min(.18f, .06f + .02f * this.Works.Busy);
        if (!Game1.shouldTimePass() || ticks % 15 != 0) return;
        if (place == Yard.WorksRoom) this.Works.Update(); else if (place == Yard.DinerRoom) this.Diner.Update();
    }
    public void Leave() { this.Quiet(); this.inside = ""; }
    private void Quiet() { this.hum?.Stop(Microsoft.Xna.Framework.Audio.AudioStopOptions.Immediate); this.hum = null; }
    /// <summary>A quiet sound from afar: the farther the source, the quieter.</summary>
    public static void Murmur(string cue, Vector2 tile, float volume, int? pitch = null)
    {
        float far = Vector2.Distance(Game1.player.Tile, tile); if (far > 12) return; ICue sound; if (pitch is { } p) Game1.playSound(cue, p, out sound); else Game1.playSound(cue, out sound); if (sound != null) sound.Volume = volume * (1 - far / 14);
    }

    private void OnButton(object? sender, ButtonPressedEventArgs e)
    {
        if (!Context.IsPlayerFree || !e.Button.IsActionButton() || this.mod.Exchange is null || Game1.currentLocation?.Name is not { } place) return;
        foreach (var tile in new[] { e.Cursor.Tile, e.Cursor.GrabTile }) if (Vector2.Distance(tile, Game1.player.Tile) <= 2.5f && (place == Yard.WorksRoom && this.Works.WorkerAt(tile) is { } id && this.Works.Talk(id) || place == Yard.Name && this.Inspector.Talk(tile))) { this.mod.Helper.Input.Suppress(e.Button); return; }
    }
}

/// <summary>Workers: dressed farmer sprites. They're just sprites, not in the villager list.</summary>
internal static class Crew
{
    private sealed record Role(bool Male, int Hair, Color HairColor, int Skin, string Shirt, Color Pants, string? Hat);
    private static readonly Dictionary<string, Role> Roles = new()
    {
        ["bakery"] = new(false, 17, new(190, 110, 50), 2, "1129", new(230, 220, 205), "61"), ["dairy"] = new(true, 3, new(120, 70, 30), 0, "1003", new(70, 95, 150), "4"), ["cannery"] = new(false, 21, new(60, 35, 25), 5, "1012", new(120, 70, 50), "52"),
        ["brewery"] = new(true, 8, new(200, 150, 70), 1, "1031", new(80, 60, 45), "63"), ["smelter"] = new(true, 1, new(40, 30, 30), 4, "1009", new(60, 60, 70), "27"), ["atelier"] = new(false, 25, new(150, 60, 90), 0, "1040", new(110, 70, 140), null),
        ["bar"] = new(true, 12, new(90, 55, 30), 1, "1129", new(40, 40, 50), "61"), ["inspector"] = new(false, 27, new(120, 110, 105), 0, "1011", new(90, 92, 100), null), ["clerk"] = new(true, 5, new(100, 80, 60), 2, "1014", new(90, 70, 50), "5"),
    };
    private static readonly Dictionary<string, Farmer> Made = new();
    private static readonly int[][] Walk = { new[] { 13, 12, 14, 12 }, new[] { 7, 6, 8, 6 }, new[] { 1, 0, 2, 0 }, new[] { 7, 6, 8, 6 } };

    private static Farmer Get(string id)
    {
        if (Made.TryGetValue(id, out var f)) return f; var r = Roles[id];
        f = new Farmer(new FarmerSprite(r.Male ? "Characters\\Farmer\\farmer_base" : "Characters\\Farmer\\farmer_girl_base"), Vector2.Zero, 1, "", new List<Item>(), r.Male) { isFakeEventActor = true };
        f.changeGender(r.Male); f.changeHairStyle(r.Hair); f.changeHairColor(r.HairColor); f.changeSkinColor(r.Skin, true); f.shirtItem.Value = ItemRegistry.Create<StardewValley.Objects.Clothing>("(S)" + r.Shirt); f.pantsItem.Value = ItemRegistry.Create<StardewValley.Objects.Clothing>("(P)0"); f.pantsItem.Value.clothesColor.Value = r.Pants; f.changePantsColor(r.Pants);
        if (r.Hat != null) f.hat.Value = ItemRegistry.Create<StardewValley.Objects.Hat>("(H)" + r.Hat);
        return Made[id] = f;
    }

    /// <param name="feet">Bottom left corner of the sprite in the world.</param>
    public static void Draw(SpriteBatch b, string id, Vector2 feet, int facing, bool walking, float depth, Color? tint = null)
    {
        var f = Get(id); int frame = Walk[facing][walking ? (int)(Rooms.Now * 7) % 4 : 1]; f.FacingDirection = facing;
        b.Draw(Game1.shadowTexture, Game1.GlobalToLocal(Game1.viewport, feet + new Vector2(32, -6)), Game1.shadowTexture.Bounds, Color.White, 0f, new Vector2(Game1.shadowTexture.Bounds.Center.X, Game1.shadowTexture.Bounds.Center.Y), 4f, SpriteEffects.None, depth - 1e-5f);
        f.FarmerRenderer.draw(b, f, frame, Game1.GlobalToLocal(Game1.viewport, feet - new Vector2(0, 128)), depth, facing == 3);
    }

    /// <summary>A round of spots: stood with their back to us at one, walked to the next. Everything is computed from time, so there's nothing to store.</summary>
    public static (Vector2 Feet, int Facing, bool Walking) Round(IReadOnlyList<Vector2> stops, int seed)
    {
        const double leg = 6.5; double t = Rooms.Now + seed * 2.3; int k = (int)(t / leg); double into = t % leg;
        Vector2 Stop(int i) => stops[(int)((uint)HashCode(i, seed) % (uint)stops.Count)]; static int HashCode(int i, int s) { unchecked { int h = i * 73856093 ^ s * 19349663; h ^= h >> 13; h *= 1274126177; return h ^ h >> 16; } }
        Vector2 from = Stop(k), to = Stop(k + 1); double walk = Math.Min(4, Vector2.Distance(from, to) / 110), stay = leg - walk; if (into < stay || walk < .05) return (from, 0, false);
        float part = (float)((into - stay) / walk); var delta = to - from; return (Vector2.Lerp(from, to, part), Math.Abs(delta.X) >= Math.Abs(delta.Y) ? delta.X > 0 ? 1 : 3 : delta.Y > 0 ? 2 : 0, true);
    }
}
