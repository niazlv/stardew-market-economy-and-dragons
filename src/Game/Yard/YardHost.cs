using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;
using StardewValley.GameData;
using StardewValley.GameData.Locations;
using StardewValley.Mods;
using ValleyExchange.Core;
using ValleyExchange.Saga;
using ValleyExchange.UI;
using xTile;

namespace ValleyExchange.Courtyard;

/// <summary>Trade Yard as a place: sets up the locations, maps and the path from the bus stop, watches how the buildings look.
/// The locations are ordinary game GameLocations, so the save opens without the mod too.</summary>
internal sealed class YardHost
{
    private const string Sheet = "_ValleyExchange";
    private readonly ModEntry mod; private readonly Facades facades; private readonly Rooms rooms; private readonly Stall stall;
    private Dictionary<string, Look> looks; private readonly Dictionary<string, string> seen = new();
    private Market? Market => this.mod.Exchange?.Market;

    public YardHost(ModEntry mod)
    {
        this.mod = mod; this.facades = new Facades(mod.Helper); this.stall = new Stall(mod); this.rooms = new Rooms(mod); this.looks = this.rooms.Looks = this.Looks(); var on = mod.Helper.Events;
        on.Content.AssetRequested += this.OnAsset; on.GameLoop.SaveLoaded += this.OnLoaded; on.GameLoop.DayStarted += this.OnDay; on.GameLoop.OneSecondUpdateTicked += this.OnSecond; on.GameLoop.UpdateTicked += this.OnTick;
        on.Display.RenderedStep += this.OnDraw; on.GameLoop.ReturnedToTitle += (_, _) => { this.rooms.Leave(); this.rooms.Diner.Forget(); this.Forget(); };
        void Action(string key, Func<string[], Point, bool> run) => GameLocation.RegisterTileAction("ValleyExchange." + key, (_, args, who, tile) => who.IsLocalPlayer && this.Market != null && run(args, tile));
        Action("Door", (args, _) => this.Knock(args[1])); Action("Sign", (_, _) => { Game1.drawObjectDialogue(T.Get("yard.sign")); return true; });
        Action("Stall", (_, _) => this.stall.Talk()); Action("Board", (_, _) => this.stall.ReadBoard());
    }

    // ───── Maps ─────

    private static readonly Dictionary<string, string> Places = new() { [Yard.Name] = "yard.name", [Yard.DepotRoom] = "yard.depot", [Yard.WorksRoom] = "yard.works", [Yard.DinerRoom] = "yard.diner" };
    private static readonly Dictionary<string, string> RoomOf = new() { ["depot"] = Yard.DepotRoom, ["works"] = Yard.WorksRoom, ["diner"] = Yard.DinerRoom };

    private void OnAsset(object? sender, AssetRequestedEventArgs e)
    {
        var name = e.NameWithoutLocale;
        if (name.IsEquivalentTo("Data/Locations")) { e.Edit(a => { foreach (var (id, title) in Places) a.AsDictionary<string, LocationData>().Data[id] = Describe(id, title); }); return; }
        if (!name.StartsWith("Maps/")) return;
        if (name.IsEquivalentTo("Maps/BusStop")) e.Edit(this.OpenGate, AssetEditPriority.Late);
        else if (name.BaseName.EndsWith(Sheet)) { string season = name.BaseName[5..^Sheet.Length]; e.LoadFrom(() => this.facades.Sheet(season, this.looks), AssetLoadPriority.Exclusive); }
        else if (name.IsEquivalentTo("Maps/" + Yard.Name)) { e.LoadFromModFile<Map>("assets/maps/yard.tmx", AssetLoadPriority.Exclusive); e.Edit(this.LightWindows); }
        else foreach (var (id, room) in RoomOf) if (name.IsEquivalentTo("Maps/" + room))
        {
            e.LoadFromModFile<Map>($"assets/maps/{Rooms.PlanName(id, this.rooms.Looks[id].Level)}.tmx", AssetLoadPriority.Exclusive); if (id == "works") e.Edit(a => this.rooms.Works.Furnish(a.AsMap().Data));
        }
    }

    /// <summary>Villagers don't walk here, weeds and forage don't grow.</summary>
    private static LocationData Describe(string id, string title) => new()
    {
        DisplayName = T.Get(title), DefaultArrivalTile = id == Yard.Name ? Yard.West : null, ExcludeFromNpcPathfinding = true, CanPlantHere = false, CanHaveGreenRainSpawns = false,
        MinDailyWeeds = 0, MaxDailyWeeds = 0, FirstDayWeedMultiplier = 0, MinDailyForageSpawn = 0, MaxDailyForageSpawn = 0, MaxSpawnedForageAtOnce = 0, ChanceForClay = 0,
        CreateOnLoad = new CreateLocationData { MapPath = "Maps/" + id, Type = "StardewValley.GameLocation" },
        Music = id == Yard.DinerRoom ? new() { new LocationMusicData { Id = "ValleyExchange", Track = "Saloon1", Condition = "TIME 1000 2400" } } : new(),
    };

    /// <summary>A gate in the bus stop's eastern fence. If another mod has reworked the bus stop, we don't touch other tiles around.</summary>
    private void OpenGate(IAssetData asset)
    {
        var map = asset.AsMap(); map.PatchMap(this.mod.Helper.ModContent.Load<Map>("assets/maps/busgate.tmx"), targetArea: new Rectangle(38, 13, 10, 8), patchMode: PatchMapMode.Replace);
        map.Data.Properties["Warp"] = $"{map.Data.Properties["Warp"]} {string.Join(" ", Enumerable.Range(16, 3).Select(y => $"44 {y} {Yard.Name} {Yard.West.X} {y + 1}"))}";
    }

    /// <summary>Adds window light to the lamps: it depends on the buildings' level.</summary>
    private void LightWindows(IAssetData asset)
    {
        var map = asset.AsMap().Data; var lights = new List<string> { map.Properties["Light"].ToString() };
        foreach (var (id, look) in this.looks) if (look is { Level: > 0, Harm: Harm.None }) lights.AddRange(this.facades.For(id, look.Level).Lights.Select(p => Utility.Vector2ToPoint(World(id, p) / 64f)).Select(t => $"{t.X} {t.Y} 4").Distinct());
        map.Properties["Light"] = string.Join(" ", lights);
    }

    // ───── Building looks ─────

    /// <summary>A facade point in world pixels: a house strip starts from the first row of the map, the stall from the ninth.</summary>
    private static Vector2 World(string id, Point p) => (id switch { "depot" => new Vector2(Yard.Depot.X, 1), "works" => new(Yard.Works.X, 1), "diner" => new(Yard.Diner.X, 1), _ => new(Yard.Stall.X, Yard.Stall.Y - 1) }) * 64f + p.ToVector2() * 4f;

    internal static readonly Dictionary<string, int> PlantIcons = new() { ["bakery"] = 216, ["dairy"] = 424, ["cannery"] = 344, ["brewery"] = 348, ["smelter"] = 335, ["atelier"] = 428 };

    /// <summary>Whose house stands on a lot where we ourselves have nothing: 0 is the farm host's.</summary>
    private readonly Dictionary<string, long> landlords = new();
    /// <summary>One yard for everyone: on your own empty lot you see a neighbor's house, the biggest one. You're only let inside your own.</summary>
    private Dictionary<string, Look> Street(Dictionary<string, Look> own)
    {
        this.landlords.Clear(); if (this.Market is not { Rivals: true } m) return own; var street = new Dictionary<string, Look>(own); var others = m.Houses.Where(h => h != m.Firm).Select(h => (Id: h, Looks: m.As(h, this.Looks))).ToList();
        foreach (string id in RoomOf.Keys) if (own[id].Level == 0 && others.MaxBy(o => o.Looks[id].Level) is { Looks: { } theirs } best && theirs[id].Level > 0) { street[id] = theirs[id]; this.landlords[id] = best.Id; }
        return street;
    }

    private Dictionary<string, Look> Looks()
    {
        var none = Array.Empty<int>(); if (this.Market is not { } m) return RoomOf.Keys.Append("stall").ToDictionary(k => k, _ => new Look(0, Harm.None, false, none));
        var p = m.Me; var down = m.Down; var plants = p.Plants; var harm = LastHarm(m, out int ago); bool Hit(string id) => down.ContainsKey(id) && !Sealed(m, id); int broken = plants.Count(x => Hit(x.Id));
        return new()
        {
            ["depot"] = new(p.DepotLevel, p.DepotLevel > 0 && ago < 3 ? harm : Harm.None, false, none),
            ["works"] = new(plants.Count, broken > 0 ? harm : Harm.None, broken > 0 && broken == plants.Count, plants.Select(x => PlantIcons.GetValueOrDefault(x.Id, 335)).ToArray()),
            ["diner"] = new(p.Diner.Level, Hit("diner") ? harm : Harm.None, Hit("diner"), none), ["stall"] = this.stall.Look(),
        };
    }

    /// <summary>There's no market in the menu yet: maps of the next save load empty and are reread when it appears.</summary>
    private void Forget() { this.looks = this.rooms.Looks = this.looks.ToDictionary(l => l.Key, _ => new Look(0, Harm.None, false, Array.Empty<int>())); this.seen.Clear(); }

    /// <summary>Closed by an audit, not by a calamity.</summary>
    internal static bool Sealed(Market m, string id) => m.Down.ContainsKey(id) && m.Tax.Seals.Contains(id);

    /// <summary>What the last calamity that damaged anything at all hit with, and how many days ago.</summary>
    internal static Harm LastHarm(Market m, out int ago)
    {
        ago = 99; foreach (var c in m.Chronicle)
        {
            Threat threat; if (c.Gold == 0 && c.Days == 0) continue;
            if (c.Key.StartsWith("calamity-")) { if (SagaCatalog.Calamities.FirstOrDefault(d => d.Id == c.Key[9..]) is not { } def) continue; threat = def.Threat; }
            else if (c.Key is "raid-partly" or "raid-lost" && SagaCatalog.Bosses.FirstOrDefault(b => b.Id == c.Boss) is { } boss) threat = boss.Threat;
            else continue;
            if (threat is not (Threat.Fire or Threat.Frost)) continue; ago = m.State.Day - c.Day; return threat == Threat.Fire ? Harm.Fire : Harm.Frost;
        }
        return Market.SeasonOf(m.State.Day) == 3 ? Harm.Frost : Harm.Fire;
    }

    /// <summary>Redraws the yard and rooms if something was built, broken or repaired since last time.</summary>
    private void Refresh()
    {
        var old = this.rooms.Looks; this.rooms.Looks = this.Looks(); this.looks = this.Street(this.rooms.Looks); var stale = new HashSet<string>(); bool Changed(string key, string value) { bool now = this.seen.GetValueOrDefault(key) != value; this.seen[key] = value; return now; }
        if (Changed("yard", string.Join("|", this.looks.Select(l => l.Value.Key)))) stale.Add("Maps/" + Yard.Name);
        foreach (var id in RoomOf.Keys) if (Changed(id, id == "works" ? this.rooms.Works.State() : Rooms.PlanName(id, this.rooms.Looks[id].Level))) stale.Add("Maps/" + RoomOf[id]);
        if (stale.Count == 0) return; bool yard = stale.Contains("Maps/" + Yard.Name);
        this.mod.Helper.GameContent.InvalidateCache(a => a.NameWithoutLocale.StartsWith("Maps/") && (yard && a.NameWithoutLocale.BaseName.EndsWith(Sheet) || stale.Contains(a.NameWithoutLocale.BaseName)));
        // The game places light rays from windows once a day: a new room has its windows elsewhere.
        foreach (string room in RoomOf.Values) if (stale.Contains("Maps/" + room) && Game1.getLocationFromName(room) is { } hall) { hall.lightGlows.Clear(); hall.lightGlowLayerCache.Clear(); hall.addLightGlows(); }
        if (!Context.IsWorldReady || Game1.currentLocation is not { } here || !stale.Contains("Maps/" + here.Name)) return;
        // The room grew around the player: we put them by the new door so they don't end up stuck in a wall.
        foreach (var (id, room) in RoomOf) if (here.Name == room && id != "works" && old[id].Level != this.rooms.Looks[id].Level) { Game1.player.setTileLocation(this.rooms.Plan(id).Door.ToVector2()); Game1.player.faceDirection(0); }
        here.resetForPlayerEntry();
        // A new machine could have landed right on the player.
        if (here.Name == Yard.WorksRoom && here.isCollidingPosition(Game1.player.GetBoundingBox(), Game1.viewport, true, 0, false, Game1.player)) Game1.player.setTileLocation(this.rooms.Plan("works").Door.ToVector2());
    }

    [EventPriority(EventPriority.Low)] private void OnLoaded(object? sender, SaveLoadedEventArgs e) => this.Refresh();
    [EventPriority(EventPriority.Low)] private void OnDay(object? sender, DayStartedEventArgs e) => this.Refresh();
    private void OnSecond(object? sender, OneSecondUpdateTickedEventArgs e) { if (Context.IsWorldReady && Game1.activeClickableMenu is null && !Game1.isWarping) this.Refresh(); }

    // ───── Doors ─────

    private bool Knock(string id)
    {
        var m = this.Market!; var look = this.rooms.Looks[id];
        if (look.Level == 0 && this.landlords.TryGetValue(id, out long owner)) { Game1.playSound("woodyStep"); Game1.drawObjectDialogue(T.Get("yard.other", new { name = T.Player(owner) })); this.mod.OpenLater(id == "depot" ? Tab.Market : Tab.Works); return true; }
        if (look.Level == 0) { Game1.drawObjectDialogue(T.Get($"yard.lot.{id}", new { gold = T.Gold(id switch { "depot" => BusinessCatalog.Depots[1].Cost, "diner" => BusinessCatalog.Diners[1].Cost, _ => BusinessCatalog.Plants.Min(p => p.Cost) }) })); this.mod.OpenLater(id == "depot" ? Tab.Market : Tab.Works); return true; }
        if (look.Shut) { int until = m.Down.Where(d => id == "diner" == (d.Key == "diner")).Min(d => d.Value); Game1.playSound("woodyStep"); Game1.drawObjectDialogue(T.Get("yard.shut", new { day = T.Date(until) })); return true; }
        var door = this.rooms.Plan(id).Door; Game1.playSound("doorOpen"); Game1.warpFarmer(RoomOf[id], door.X, door.Y, 0); return true;
    }

    // ───── Every frame ─────

    private void OnDraw(object? sender, RenderedStepEventArgs e)
    {
        if (e.Step != RenderSteps.World_Sorted || !Context.IsWorldReady || this.Market is null || Game1.currentLocation is not { } here) return;
        if (here.Name == Yard.Name) { this.stall.Draw(e.SpriteBatch); this.rooms.Inspector.Draw(e.SpriteBatch, this.rooms.Looks); } else this.rooms.Draw(e.SpriteBatch, here.Name);
    }

    private void OnTick(object? sender, UpdateTickedEventArgs e)
    {
        if (!Context.IsWorldReady || this.Market is not { } m) return; var here = Game1.currentLocation; this.rooms.Update(here?.Name ?? "", e.Ticks);
        if (here?.Name != Yard.Name || !e.IsMultipleOf(30) || !Game1.shouldTimePass()) return; var rng = Game1.random;
        foreach (var (id, look) in this.looks)
        {
            if (look.Level == 0 || id == "stall") continue; var plan = this.facades.For(id, look.Level);
            int busy = look.Shut || look.Harm != Harm.None ? 0 : id switch { "works" => this.rooms.Works.Busy, "diner" => Game1.timeOfDay >= 1000 && !m.Down.ContainsKey("diner") ? 1 : 0, _ => Game1.season == Season.Winter ? 1 : 0 };
            foreach (var p in plan.Smoke.Take(busy)) if (rng.NextDouble() < .6) Smoke(World(id, p) - new Vector2(16, 24), id == "works" ? Color.Gray : Color.White * .8f, id == "works" ? 2.4f : 1.8f);
            // The morning after a fire it's still smoldering.
            if (look.Harm == Harm.Fire && LastHarm(m, out int ago) == Harm.Fire && ago == 0) for (int i = 0; i < 2; i++) Smoke(World(id, new Point(rng.Next(16, plan.Width - 16), rng.Next(100, 150))), new Color(60, 55, 55), 2.6f);
        }
    }

    /// <summary>A puff of smoke, like from the game's furnaces.</summary>
    internal static void Smoke(Vector2 at, Color color, float scale)
    {
        var rng = Game1.random; Game1.currentLocation.temporarySprites.Add(new TemporaryAnimatedSprite("LooseSprites\\Cursors", new Rectangle(372, 1956, 10, 10), at + new Vector2(rng.Next(-6, 7), 0), flipped: false, .0025f, color)
            { alpha = .7f, motion = new Vector2(0f, -.6f), acceleration = new Vector2(.003f, 0f), interval = 99999f, layerDepth = 1f, scale = scale, scaleChange = .02f, rotationChange = rng.Next(-5, 6) * MathF.PI / 256f });
    }
}
