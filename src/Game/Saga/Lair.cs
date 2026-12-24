using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using StardewValley.Extensions;
using StardewValley.GameData;
using StardewValley.Menus;
using StardewValley.Monsters;
using StardewValley.Tools;
using ValleyExchange.Core;
using ValleyExchange.Net;
using ValleyExchange.UI;

namespace ValleyExchange.Saga;

/// <summary>Where you can walk. Dragons land on these tiles, and the seal looks for its spot on them.</summary>
internal sealed class Arena
{
    private readonly HashSet<Point> tiles = new();
    public GameLocation Place { get; }

    /// <summary>Flood fill from the player's tile over passable ground.</summary>
    public Arena(GameLocation place, Point from)
    {
        this.Place = place; var queue = new Queue<Point>(); var start = Spiral(from, 4).FirstOrDefault(p => Open(place, p), from); this.tiles.Add(start); queue.Enqueue(start);
        while (queue.TryDequeue(out var p)) foreach (var next in new[] { new Point(p.X + 1, p.Y), new Point(p.X - 1, p.Y), new Point(p.X, p.Y + 1), new Point(p.X, p.Y - 1) }) if (!this.tiles.Contains(next) && Open(place, next)) { this.tiles.Add(next); queue.Enqueue(next); }
    }

    private static bool Open(GameLocation place, Point p) => place.isTileOnMap(p) && !place.isCollidingPosition(new Rectangle(p.X * 64 + 8, p.Y * 64 + 8, 48, 48), Game1.viewport, true, 0, false, Game1.player, false, false, false, true) && !place.isWaterTile(p.X, p.Y);
    /// <summary>Tiles around the given one, nearest to farthest.</summary>
    public static IEnumerable<Point> Spiral(Point at, int radius) => from y in Enumerable.Range(-radius, radius * 2 + 1) from x in Enumerable.Range(-radius, radius * 2 + 1) orderby x * x + y * y select new Point(at.X + x, at.Y + y);

    public bool Free(Point tile) => this.tiles.Contains(tile);
    public bool Free(Vector2 world) => this.Free(new Point((int)Math.Floor(world.X / 64), (int)Math.Floor(world.Y / 64)));
    /// <summary>What share of the tile rectangle around the given one is free.</summary>
    public float Room(Point at, int halfWide, int halfHigh) { int free = 0; for (int y = -halfHigh; y <= halfHigh; y++) for (int x = -halfWide; x <= halfWide; x++) if (this.Free(new Point(at.X + x, at.Y + y))) free++; return free / (float)((halfWide * 2 + 1) * (halfHigh * 2 + 1)); }

    /// <summary>The tile nearest to a world point where the body fits: the middle and a tile to each side. The player can always reach it.</summary>
    public Vector2 Spot(Vector2 near, int half = 1)
    {
        var at = new Point((int)Math.Floor(near.X / 64), (int)Math.Floor(near.Y / 64));
        foreach (var p in Spiral(at, 9)) if (this.Room(p, half, 0) >= 1 && this.Free(new Point(p.X, p.Y + 1))) return new Vector2(p.X * 64 + 32, p.Y * 64 + 40);
        return near;
    }
}

/// <summary>
/// The lair: a seal on the ground lets you in to the boss, then the boss runs the fight itself, and the lair watches the health bar, lines, music, the clock
/// and the ending: victory, leaving, passing out or night. <see cref="Clear"/> removes everything that appeared in the world.
/// The co-op fight is in the other half of the class, CoopLair.cs; here is what everyone sees on their own screen and what the host decides.
/// </summary>
internal sealed partial class Lair
{
    private const string LightPrefix = "ValleyExchange.lair.", Shelter = "Forest", Supplied = "elixirs-used";
    /// <summary>Roomy spots away from villagers' paths (checked against all schedules) and from the rails; if taken, we look nearby.</summary>
    private static readonly Dictionary<string, Point> Wishes = new() { ["Forest"] = new(70, 20), ["Railroad"] = new(36, 53), ["Backwoods"] = new(28, 13), ["Beach"] = new(43, 15), ["Mountain"] = new(8, 32) };
    private static readonly Dictionary<string, (string Song, Color Glow, Color Bar)> Moods = new()
    {
        ["kvashnya"] = ("tribal", new Color(214, 240, 120), new Color(150, 176, 52)), ["gorislav"] = ("VolcanoMines2", new Color(255, 120, 40), new Color(232, 82, 34)), ["mytar"] = ("spirits_eve", new Color(190, 120, 255), new Color(142, 78, 206)),
        ["stuzha"] = ("VolcanoMines1", new Color(120, 220, 255), new Color(58, 146, 226)), ["zlatozub"] = ("Near The Planet Core", new Color(255, 214, 70), new Color(230, 158, 28)),
    };

    private readonly SagaHost host;
    private Market Market => this.host.Market;
    private static Farmer Hero => Game1.player;
    private Texture2D? props, extras;
    /// <summary>Lair odds and ends: seal, ice, coins.</summary>
    public Texture2D Props => this.props ??= this.host.Mod.Helper.ModContent.Load<Texture2D>("assets/bosses/fx.png");
    /// <summary>For co-op fights: the dough lump, the ice block, the chain.</summary>
    public Texture2D Extras => this.extras ??= this.host.Mod.Helper.ModContent.Load<Texture2D>("assets/bosses/coop.png");

    // Seal.
    private string scouted = ""; private Point? site; private TemporaryAnimatedSprite? scorch, glow; private float mist; private int hintedDay = -1;
    // Fight.
    private Boss? boss; private GameLocation? place; private string bossId = ""; private bool owed, fallen, staged; private int phase; private float shake, ghost, barAge, clear = 1, music;
    private string line = ""; private float lineLeft;

    public Lair(SagaHost host) { this.host = host; this.Listen(); }
    /// <summary>A fight is on. For the host, even when they're far away and the guests are fighting.</summary>
    public bool Active => this.boss != null;
    /// <summary>A deal was struck: the boss is flying off, no need to hit it anymore.</summary>
    public bool Leaving => this.boss?.Leaves == true;
    public Boss? Boss => this.boss;
    /// <summary>The battlefield: where one can land and step.</summary>
    public Arena Ground { get; private set; } = null!;

    // ───── Strength ─────

    /// <summary>
    /// The boss's health and damage. A player's hit is the average damage of the best weapon in the bag, adjusted for crits, speed and the fighter's skills.
    /// Health is hitsToWin such hits: a fight with breathers and dodges comes out at 2–3 minutes with any sword; a seasoned fighter lands more often, hence +2% per level.
    /// Damage is a sixth of the player's health plus what their armor will eat: 5–8 mistakes in a row knock you down.
    /// </summary>
    public static (int Health, int Damage) Strength(Farmer hero, double power, string boss = "")
    {
        double hitsToWin = boss switch { "kvashnya" => 115, "mytar" => 130, _ => 85 }, hit = 8; // Ground ones are easier to reach: without extra health they're taken down in a minute.
        foreach (var w in hero.Items.OfType<MeleeWeapon>().Where(w => !w.isScythe())) hit = Math.Max(hit, (w.minDamage.Value + w.maxDamage.Value) / 2.0 * (1 + w.critChance.Value * Math.Max(0, w.critMultiplier.Value - 1)) * (1 + .03 * Math.Clamp(w.speed.Value, -6, 8)));
        if (hero.professions.Contains(24)) hit *= 1.1; if (hero.professions.Contains(26)) hit *= 1.15;
        return ((int)(hit * hitsToWin * (1 + .02 * hero.CombatLevel) * power), (int)Math.Round(hero.maxHealth / 6.2 + .7 * hero.buffs.Defense));
    }

    // ───── Where the lair is ─────

    /// <summary>The location where the boss waits today: its own, or if you can't get there, the forest by the farm.</summary>
    public static string PlaceOf(string boss) { string home = SagaCatalog.Boss(boss).Lair; return Reachable(home) ? home : Shelter; }
    private static bool Reachable(string name)
    {
        if (Game1.getLocationFromName(name) is null || !Game1.isLocationAccessible(name) || name is "Mountain" or "Backwoods" && Game1.stats.DaysPlayed < 5) return false;
        // The Night Market swaps the beach for its own map: you can't get to the real one.
        foreach (string id in Game1.netWorldState.Value.ActivePassiveFestivals) if (Utility.TryGetPassiveFestivalData(id, out PassiveFestivalData data) && data.MapReplacements?.ContainsKey(name) == true) return false;
        return true;
    }

    /// <summary>
    /// The seal's spot. We search where you arrive from the real entrances, not from the hero's feet: otherwise, coming from the tide pools or the sewers, the seal would end up somewhere else.
    /// If it's someone else's map where the intended spot can't be reached, we search near the hero.
    /// </summary>
    private static Point? FindSite(GameLocation place, Point hero)
    {
        string name = place.NameOrUniqueName; if (!Wishes.TryGetValue(name, out var wish)) return null; var arena = new Arena(place, wish);
        bool entered = false; foreach (var other in Game1.locations) foreach (var gate in other.warps) entered |= gate.TargetName == name && Arena.Spiral(new Point(gate.TargetX, gate.TargetY), 3).Any(arena.Free); if (!entered) arena = new Arena(place, hero);
        bool Fits(Point p, float room) => arena.Room(p, 2, 1) >= 1 && arena.Room(p, 6, 4) >= room && !place.warps.Any(w => Math.Abs(w.X - p.X) + Math.Abs(w.Y - p.Y) < 8) && place.doesTileHaveProperty(p.X, p.Y, "TouchAction", "Back") is null;
        foreach (float room in new[] { .9f, .75f, .5f }) foreach (var p in Arena.Spiral(wish, entered ? 24 : 60)) if (Fits(p, room)) return p;
        return Arena.Spiral(wish, 60).Cast<Point?>().FirstOrDefault(p => arena.Room(p!.Value, 1, 1) >= 1);
    }

    /// <summary>Once per entry into the location decides whether the seal is here, and keeps it on the ground.</summary>
    private void Scout(float dt)
    {
        var here = Game1.currentLocation; bool open = this.Posted is { Boss: not "" }; string key = open ? $"{here.NameOrUniqueName}.{this.Posted!.Day}.{this.Posted.Boss}" : "";
        if (open && this.hintedDay != this.Posted!.Day) { this.hintedDay = this.Posted.Day; string id = this.Posted.Boss, now = this.Posted.Place; if (now != SagaCatalog.Boss(id).Lair) Game1.addHUDMessage(new Line(T.Get("lair.moved", new { boss = T.Boss(id), place = Game1.getLocationFromName(now).DisplayName }), HUDMessage.newQuest_type, 9)); }
        if (key != this.scouted)
        {
            this.RemoveSeal(); this.scouted = key; if (!open || here.NameOrUniqueName != this.Posted!.Place) return;
            this.site = FindSite(here, Hero.TilePoint); this.Ground = new Arena(here, this.site ?? Hero.TilePoint);
        }
        if (this.site is not { } at) return; var mood = Moods[this.Posted!.Boss]; var center = Center(at);
        if (this.scorch is null || !here.temporarySprites.Contains(this.scorch))
        {   // The seal is ordinary location sprites: that way it lies underfoot, not over the hero. They vanish on leaving and don't get into the save.
            TemporaryAnimatedSprite Flat(int x, float z) => new() { texture = this.Props, sourceRect = new Rectangle(x, 0, 72, 48), sourceRectStartingPos = new Vector2(x, 0), animationLength = 1, interval = 9_999_999, position = center - new Vector2(144, 96), scale = 4, layerDepth = z };
            here.temporarySprites.Add(this.scorch = Flat(0, .00001f)); here.temporarySprites.Add(this.glow = Flat(72, .00002f));
        }
        float t = (float)Game1.currentGameTime.TotalGameTime.TotalSeconds, near = Math.Clamp(1 - (Vector2.Distance(Hero.getStandingPosition(), center) - 90) / 400, 0, 1), pulse = .62f + .2f * MathF.Sin(t * 2.2f) + .18f * near;
        var lit = Color.Lerp(mood.Glow, Color.White, .3f + .2f * near) * pulse; this.glow!.color = here.IsWinterHere() ? Color.Lerp(mood.Bar, mood.Glow, .5f * pulse) : new Color(lit.R, lit.G, lit.B, (byte)(lit.A / 3)); // Translucency lower than the color: the sign glows instead of painting over the ground; on snow the glow doesn't show, so there it's colored.
        this.Light("seal", center, 1.6f + .5f * pulse, mood.Glow);
        if ((this.mist -= dt) > 0) return; this.mist = .11f; double a = Game1.random.NextDouble() * Math.PI * 2; float r = .55f + .45f * (float)Game1.random.NextDouble();
        here.temporarySprites.Add(Smoke(center + new Vector2((float)Math.Cos(a) * 128 * r, (float)Math.Sin(a) * 80 * r), Color.Lerp(mood.Glow, Color.White, .55f), .7f, 4.2f, new Vector2(.15f, -.55f)));
        if (Game1.random.NextDouble() < .35) here.temporarySprites.Add(new TemporaryAnimatedSprite("TileSheets\\animations", new Rectangle(0, 704, 64, 64), 90, 6, 0, center + new Vector2((float)Math.Cos(a) * 110 - 32, (float)Math.Sin(a) * 66 - 40), false, false, (center.Y + 60) / 10000f, 0, mood.Glow, 1, 0, 0, 0));
    }

    private static Vector2 Center(Point tile) => new(tile.X * 64 + 32, tile.Y * 64 + 32);
    /// <summary>A puff of the game's smoke, centered on the point.</summary>
    public static TemporaryAnimatedSprite Smoke(Vector2 at, Color color, float alpha, float scale, Vector2 motion, bool above = false) => new("LooseSprites\\Cursors", new Rectangle(372, 1956, 10, 10), at - new Vector2(5, 5) * scale, Game1.random.NextDouble() < .5, .008f, color) { alpha = alpha, scale = scale, scaleChange = .02f, motion = motion, layerDepth = above ? 1 : Math.Clamp((at.Y + 24) / 10000f, .001f, .99f), drawAboveAlwaysFront = above, rotationChange = (float)(Game1.random.NextDouble() - .5) * .03f };

    /// <summary>Light in the dark. The game stores a "subtractive" color in the light source, so it's inverted.</summary>
    public void Light(string id, Vector2 at, float radius, Color color)
    {
        if (this.boss != null && !this.staged) return; id = LightPrefix + id; var inverse = new Color(255 - color.R, 255 - color.G, 255 - color.B); if (Game1.currentLightSources.TryGetValue(id, out var light)) { light.position.Value = at; light.radius.Value = radius; light.color.Value = inverse; return; }
        Game1.currentLightSources[id] = new LightSource(id, 4, at, radius, inverse);
    }
    private void RemoveSeal()
    {
        foreach (var s in new[] { this.scorch, this.glow }) if (s != null) Utility.ForEachLocation(l => { l.temporarySprites.Remove(s); return true; }); this.scorch = this.glow = null; this.site = null; this.scouted = ""; Game1.currentLightSources.Remove(LightPrefix + "seal");
    }

    // ───── Entrance ─────

    /// <summary>The action button was pressed on a tile. True means we took the press for ourselves.</summary>
    public bool OnAction(GameLocation place, Vector2 tile)
    {
        if (this.Active || this.site is not { } at || this.scouted == "" || Game1.eventUp || Game1.activeClickableMenu != null || this.Posted is not { Boss: not "" } sign) return false; var center = Center(at);
        if (Math.Abs(tile.X - at.X) > 2 || Math.Abs(tile.Y - at.Y) > 1 || Vector2.Distance(Hero.getStandingPosition(), center) > 260) return false;
        if (sign.Barred.Contains(Link.Me)) { Game1.addHUDMessage(new Line(T.Get("coop.barred"), HUDMessage.error_type, 6)); return true; }
        string text = T.Get(sign.Health < .995 ? "lair.ask.hurt" : "lair.ask", new { boss = T.Boss(sign.Boss), pct = $"{Math.Max(1, (int)Math.Round(sign.Health * 100))}%", place = T.Lair(sign.Boss) });
        Game1.playSound("bigSelect"); place.createQuestionDialogue(Ui.Safe(Game1.dialogueFont, text), new[] { new Response("Fight", T.Get("lair.fight")), new Response("Leave", T.Get("lair.later")) }, (_, answer) => { if (answer == "Fight") this.Begin(); });
        return true;
    }

    /// <summary>Starts a fight, or for a guest, asks the host to. Public for tests.</summary>
    internal void Begin()
    {
        if (this.Active || this.site is not { } at) return; if (Link.Leads) this.Open(Game1.currentLocation, at, Hero); else this.host.Link.Send("lair-ask", new Plea(Game1.currentLocation.NameOrUniqueName, at.X, at.Y), Game1.MasterPlayer.UniqueMultiplayerID);
    }

    /// <param name="who">Who pressed the seal: the battlefield is measured from their tile.</param>
    private void Open(GameLocation here, Point at, Farmer who)
    {
        if (this.Active || this.Market.Saga.Arc is not { } arc) return; this.RemoveSeal(); this.Ground = new Arena(here, who.TilePoint); this.bossId = arc.Boss; this.place = here; this.Gather();
        int health = this.Vigor(), damage = Strength(Hero, this.Market.BossPower, arc.Boss).Damage; var tile = new Vector2(at.X, at.Y);
        this.boss = arc.Boss switch { "kvashnya" => new Kvashnya(this.host, tile, health, damage), "gorislav" => new Gorislav(this.host, tile, health, damage), "mytar" => new Mytar(this.host, tile, health, damage), "stuzha" => new Stuzha(this.host, tile, health, damage), _ => new Zlatozub(this.host, tile, health, damage) };
        this.boss.Field = who.TilePoint; this.boss.Seal = at; this.boss.ExperienceGained = this.Shared ? 0 : Lesson; this.boss.Resume(Math.Max(.03, arc.Health)); this.boss.currentLocation = here; here.characters.Add(this.boss);
        this.owed = this.fallen = false; if (Game1.currentLocation == here) this.Raise(this.boss, true); this.Supply(arc);
    }
    /// <summary>XP for the victory: the game gives it for the guardian by itself, the others get it from the lair's reward.</summary>
    private static int Lesson => 120 + 20 * Hero.CombatLevel;

    /// <summary>Raises the curtain on this screen: the bar, the music, and at the very start, smoke from the seal and the first line.</summary>
    private void Raise(Boss b, bool fresh)
    {
        this.staged = true; this.phase = b.Phase; this.ghost = b.HealthShare; this.barAge = 0; this.clear = 1; this.music = 0; if (!fresh) return; var glowing = Moods[this.bossId].Glow;
        for (int i = 0; i < 26; i++) { double a = i * Math.PI / 13; this.place!.temporarySprites.Add(Smoke(Center(b.Seal) + new Vector2((float)Math.Cos(a) * 120, (float)Math.Sin(a) * 76), Color.Lerp(glowing, Color.White, .3f), .9f, 4.5f, new Vector2((float)Math.Cos(a), (float)Math.Sin(a) * .65f) * 2.2f)); }
        Game1.playSound("wand"); this.Shake(8); this.Speak(0);
    }
    /// <summary>Lowers it: puts out everything the fight lit up on this screen.</summary>
    private void Lower()
    {
        this.lineLeft = 0; this.shake = 0; foreach (string id in Game1.currentLightSources.Keys.Where(k => k.StartsWith(LightPrefix)).ToList()) Game1.currentLightSources.Remove(id); if (this.staged) Game1.stopMusicTrack(MusicContext.Event); this.staged = false; this.CloseTalk();
    }

    /// <summary>Supplies bought before the fight: once per chapter, to everyone in the fight.</summary>
    private void Supply(ArcState arc)
    {
        if (!arc.Edges.Contains("elixirs") || arc.Edges.Contains(Supplied)) return; arc.Edges.Add(Supplied); this.supplies = true; this.HandOut();
    }
    /// <summary>What didn't fit in the inventory goes at your feet.</summary>
    private static void Stock(string boss)
    {
        // Life elixir and coffee for everyone; the third dish depends on the boss: against cold, spicy eel; against fire, strength; against dough and shadows, defense.
        foreach (var (id, n) in new[] { ("(O)773", 2), ("(O)395", 2), (boss switch { "stuzha" => "(O)226", "gorislav" or "zlatozub" => "(O)244", _ => "(O)235" }, 1) }) { var item = ItemRegistry.Create(id, n); if (!Hero.addItemToInventoryBool(item)) Game1.createItemDebris(item, Hero.getStandingPosition(), 2, Hero.currentLocation); }
        Game1.addHUDMessage(new Line(T.Get("lair.supplies"), HUDMessage.newQuest_type, 5));
    }

    // ───── Fight ─────

    /// <summary>Every frame while the game isn't paused.</summary>
    public void Update(GameTime time)
    {
        float dt = (float)Math.Min(.05, time.ElapsedGameTime.TotalSeconds); if (this.boss is null && !Link.Leads) this.Seek(); if (this.boss is not { } b) { if (!Game1.eventUp && Game1.currentLocation != null && Hero.health > 0 && !Game1.killScreen) this.Scout(dt); return; }
        if (Link.Leads ? !this.Lead(b, dt) : !this.Follow(b, dt)) return;
        // A fight takes minutes, and the game would tick off half a day meanwhile: the clock runs four times slower while anyone at all is in the lair.
        if (Link.Leads && Game1.shouldTimePass()) Game1.gameTimeInterval = Math.Max(0, Game1.gameTimeInterval - (int)(time.ElapsedGameTime.Milliseconds * .75));
        if (this.staged) this.Play(b, dt); if (!Link.Leads) return;
        if (b.Dead && b.DeadFor >= b.DeathSeconds) { this.Loot(b); this.Remove(); this.Reward(); }
        else if (b.Leaves && b.Depart(dt)) { this.Remove(); this.Reward(); }
    }

    /// <summary>What the fight does to my screen: bar, music, shaking, lines.</summary>
    private void Play(Boss b, float dt)
    {
        this.barAge += dt; this.lineLeft -= dt; this.ghost = Math.Max(b.HealthShare, this.ghost - dt * .22f); if (b.HealthShare > this.ghost) this.ghost = b.HealthShare; this.Talk(dt);
        if ((this.music -= dt) <= 0) { this.music = 2; if (!b.Dead && !b.Leaves && Game1.getMusicTrackName(MusicContext.Event) != Moods[this.bossId].Song) Game1.changeMusicTrack(Moods[this.bossId].Song, false, MusicContext.Event); }
        if (this.shake > .5f) { Game1.viewport.X += (int)((Game1.random.NextDouble() * 2 - 1) * this.shake); Game1.viewport.Y += (int)((Game1.random.NextDouble() * 2 - 1) * this.shake); this.shake *= MathF.Pow(.02f, dt); }
        if (b.Phase != this.phase && !b.Dead) { this.phase = b.Phase; this.Speak(this.phase); }
    }

    /// <summary>Shake the screen by this many pixels; fades on its own.</summary>
    public void Shake(float pixels) { if (this.staged) this.shake = Math.Max(this.shake, pixels); }
    private void Speak(int n) => this.Say($"boss.{this.bossId}.say.{n}");
    private void Say(string key) { if (!T.Has(key)) return; this.line = T.Get(key); this.lineLeft = 2.6f + this.line.Length * .045f; }

    /// <summary>The hit comes from inside the game's own loop over monsters, so the helpers vanish a frame later: the list can't be changed right now.</summary>
    public void OnSlain(Boss boss) { if (boss != this.boss) return; this.owed = true; this.Mourn(); this.Market.ReportFight(0); this.fallen = true; }
    private void Mourn() { if (!this.staged) return; this.Speak(3); this.Shake(14); Game1.changeMusicTrack("none", false, MusicContext.Event); }

    /// <summary>The player changed location.</summary>
    public void OnWarped(GameLocation from, GameLocation to) { if (this.boss is { } b) { if (!Link.Leads) this.Quit(); else { this.Gather(); if (this.present.Count == 0) this.Finish(); else if (this.place != to) this.Depart(b); } } this.RemoveSeal(); }

    /// <summary>The fight was cut short or already won: records the wounds, cleans up the world, gives the reward if it hasn't been taken yet. Host only.</summary>
    private void Finish()
    {
        if (this.boss is not { } b) return; bool won = b.Dead || b.Leaves; if (won) this.Loot(b, bag: true); else { this.Market.ReportFight(Math.Max(.01, b.HealthShare)); this.Tell("fled", 0, this.folk.Keys); } bool mine = this.folk.ContainsKey(Link.Me); this.Remove(); this.Reward();
        if (!won && mine) this.Jeer();
    }
    /// <summary>A taunt after whoever left.</summary>
    private void Jeer() { string flee = $"boss.{this.bossId}.say.flee", alt = $"boss.{this.bossId}.flee"; if (T.Has(flee) || T.Has(alt)) Game1.addHUDMessage(new Line(T.Get(T.Has(flee) ? flee : alt), HUDMessage.error_type, 7)); }
    private void Reward() { if (!this.owed) return; this.owed = false; this.host.Collect(); if (Game1.activeClickableMenu is null) Game1.playSound("reward"); }

    private void Remove() { this.Sweep(); this.boss = null; this.place = null; this.Lower(); this.Disband(); }

    /// <summary>Removes bosses and helpers. Leaves other monsters and the player's shots alone: our helpers don't shoot or split.</summary>
    private void Sweep(Boss? keep = null)
    {
        if (this.place is null) return; Minions.Clear(this.place, puff: keep != null); this.place.characters.RemoveWhere(n => n != keep && n != null && n.GetType().Assembly == typeof(Lair).Assembly);
    }

    /// <summary>Removes the boss and helpers from the world. Must happen before saving.</summary>
    public void Clear()
    {
        this.RemoveSeal(); if (!Link.Leads) { this.Quit(); return; } this.Finish();
        // Insurance: a foreign monster type in the save keeps the game from saving, so we check the whole world.
        Utility.ForEachLocation(l => { l.characters.RemoveWhere(n => n != null && n.GetType().Assembly == typeof(Lair).Assembly); return true; });
    }

    /// <summary>Loot: on the ground by the body; if the player left without waiting, into their inventory. After a team fight, into each one's own inventory so there's no pile to split.</summary>
    private void Loot(Boss b, bool bag = false)
    {
        if (b.Leaves) return; if (this.Shared) { this.Prizes(b); return; }
        foreach (var (id, n) in Trophies(this.bossId)) { var item = ItemRegistry.Create(id, n); if (bag && Hero.addItemToInventoryBool(item)) continue; var at = bag ? Hero.getStandingPosition() : Vector2.Lerp(Utility.PointToVector2(b.GetBoundingBox().Center), Hero.getStandingPosition(), .5f); Game1.createItemDebris(item, at, -1, bag ? null : this.place); }
    }
    private static (string, int)[] Trophies(string boss) => boss switch
    {
        "kvashnya" => new[] { ("(O)766", 40), ("(O)246", 10), ("(O)216", 5), ("(O)72", 1) },
        "gorislav" => new[] { ("(O)82", 5), ("(O)848", 12), ("(O)382", 30), ("(O)72", 2) },
        "mytar" => new[] { ("(O)769", 15), ("(O)768", 5), ("(O)336", 5), ("(O)72", 1) },
        "stuzha" => new[] { ("(O)84", 6), ("(O)62", 3), ("(O)338", 10), ("(O)72", 2) },
        _ => new[] { ("(O)336", 25), ("(O)852", 3), ("(O)166", 1), ("(O)74", 1) },
    };

    // ───── Drawing ─────

    /// <summary>On top of the world: an exclamation mark above the seal and an arrow to it if it's off screen.</summary>
    public void DrawWorld(SpriteBatch b)
    {
        if (this.Active || this.site is not { } at || this.scorch is null || Game1.activeClickableMenu != null) return; var pos = Game1.GlobalToLocal(Game1.viewport, Center(at)); float t = (float)Game1.currentGameTime.TotalGameTime.TotalSeconds, bob = MathF.Round(MathF.Sin(t * 4) * 2) * 4; var view = new Rectangle(0, 0, Game1.viewport.Width, Game1.viewport.Height);
        if (view.Contains((int)pos.X, (int)pos.Y)) { b.Draw(Game1.mouseCursors, pos + new Vector2(-10, -132 + bob), new Rectangle(403, 496, 5, 14), Color.White, 0, Vector2.Zero, 4, SpriteEffects.None, 1); return; }
        // An arrow at the edge: points to where the seal lies.
        var mid = new Vector2(view.Width / 2f, view.Height / 2f); var dir = pos - mid; float k = Math.Min((mid.X - 110) / Math.Max(1, Math.Abs(dir.X)), (mid.Y - 130) / Math.Max(1, Math.Abs(dir.Y))); var edge = mid + dir * k + Vector2.Normalize(dir) * bob;
        b.Draw(this.Props, edge, new Rectangle(176, 56, 11, 10), Color.White, MathF.Atan2(dir.Y, dir.X) - MathF.PI / 2, new Vector2(5.5f, 5), 4, SpriteEffects.None, 1);
    }

    /// <summary>Health bar, name, lines. Sits between the left edge and the clock with buffs, below the toolbar if that's at the top.</summary>
    public void DrawHud(SpriteBatch b)
    {
        if (this.boss is not { } boss || !this.staged || Game1.activeClickableMenu != null || !Game1.displayHUD) return; var glow = Moods[this.bossId].Glow;
        int right = (int)Game1.dayTimeMoneyBox.position.X - 24, left = 24, count = Game1.buffsDisplay.getNumBuffs(); if (count > 0) right = Math.Min(right, Game1.uiViewport.Width - 300 - Math.Min(count, 4) * 72); int width = Math.Min(620, right - left), x = Math.Clamp(Game1.uiViewport.Width / 2 - width / 2, left, Math.Max(left, right - width)), y = 16;
        if (Game1.onScreenMenus.OfType<Toolbar>().FirstOrDefault() is { } bar && bar.yPositionOnScreen < Game1.uiViewport.Height / 2) y = bar.yPositionOnScreen + 8;
        float show = Math.Clamp(this.barAge / .5f, 0, 1); if (boss.Dead) show = Math.Clamp((boss.DeathSeconds - boss.DeadFor) / .6f, 0, 1); if (boss.Leaves) show = 0; y -= (int)((1 - show) * 140);
        // If the boss or hero is behind the bar, it turns transparent so the hit can be seen.
        float zoom = Game1.options.zoomLevel / Game1.options.uiScale; bool Under(Rectangle w) => new Rectangle((int)((w.X - Game1.viewport.X) * zoom), (int)((w.Y - Game1.viewport.Y) * zoom), (int)(w.Width * zoom), (int)(w.Height * zoom)).Intersects(new Rectangle(x, y, width, 92));
        this.clear += Math.Clamp((!boss.Dead && (Under(boss.Figure) || Under(Hero.GetBoundingBox())) ? .42f : 1) - this.clear, -.05f, .05f); float o = this.clear;
        IClickableMenu.drawTextureBox(b, Game1.menuTexture, new Rectangle(0, 256, 60, 60), x, y, width, 92, Color.White * o, 1, false);
        // Name on the left, phases as diamonds on the right.
        Ui.Fit(b, T.Boss(this.bossId), x + 24, y + 12, width - 140, Ui.Ink * Math.Max(o, .75f), Ui.Small);
        for (int i = 0; i < 3; i++) Diamond(b, x + width - 40 - (2 - i) * 28, y + 28, i < 2 - boss.Phase + 1 && !boss.Dead ? glow : new Color(120, 84, 60), Math.Max(o, .7f));
        var r = new Rectangle(x + 22, y + 46, width - 44, 26); float d = Math.Max(o, .7f); Ui.Fill(b, r, Ui.Ink * d); r.Inflate(-4, -4); Ui.Fill(b, r, new Color(74, 40, 34) * d); int full = r.Width, now = (int)(full * boss.HealthShare) / 2 * 2, was = (int)(full * this.ghost) / 2 * 2;
        Ui.Fill(b, r.X, r.Y, was, r.Height, new Color(255, 240, 200) * d); var tone = Moods[this.bossId].Bar; Ui.Fill(b, r.X, r.Y, now, r.Height, tone * d); Ui.Fill(b, r.X, r.Y, now, 4, Color.White * .35f); Ui.Fill(b, r.X, r.Bottom - 4, now, 4, Color.Black * .18f);
        foreach (float mark in new[] { .33f, .66f }) Ui.Fill(b, r.X + full * mark - 2, r.Y, 4, r.Height, Ui.Ink * d);
        // Trouble matters more than chatter: two banners at once would cover half the screen.
        if (boss.Trouble is { } woe && !boss.Dead) { this.DrawTrouble(b, woe, x, y + 98, width); this.Point(b, woe); } else if (this.lineLeft > 0 && this.line != "") this.DrawLine(b, x, y + 98, width);
    }

    private void DrawLine(SpriteBatch b, int x, int y, int width)
    {
        // The line goes under the bar, in the game's dialogue frame: it's visible wherever the boss flies.
        float alpha = Math.Clamp(this.lineLeft / .4f, 0, 1); int wide = Math.Min(width - 40, 560); string text = Game1.parseText(Ui.Safe(Ui.Small, this.line), Ui.Small, wide - 48); var size = Ui.Small.MeasureString(text); int w = (int)size.X + 48, h = (int)size.Y + 32, bx = x + (width - w) / 2, by = y;
        IClickableMenu.drawTextureBox(b, Game1.menuTexture, new Rectangle(0, 256, 60, 60), bx, by, w, h, Color.White * alpha, 1, false); Utility.drawTextWithShadow(b, text, Ui.Small, new Vector2(bx + 24, by + 18), Ui.Ink * alpha, shadowIntensity: alpha);
    }

    private static void Diamond(SpriteBatch b, int cx, int cy, Color c, float o) { for (int i = -3; i <= 3; i++) { int w = (4 - Math.Abs(i)) * 6; Ui.Fill(b, cx - w / 2 - 2, cy + i * 3 - 1, w + 4, 3, Ui.Ink * o); } for (int i = -2; i <= 2; i++) { int w = (3 - Math.Abs(i)) * 6; Ui.Fill(b, cx - w / 2, cy + i * 3 - 1, w, 3, c * o); } }
}
