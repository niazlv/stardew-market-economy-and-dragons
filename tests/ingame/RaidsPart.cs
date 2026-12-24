// Evening raids: the bot plays each scene perfectly, not at all and halfway. Parts: Raids (clock, leaving, night, saving), RaidsFaint (passing out), RaidsBeds (bed damage), RaidsCrops, RaidsFire, RaidsTheft, RaidsFrost, RaidsLook (screenshots).
using System; using System.Collections.Generic; using System.Linq;
using Microsoft.Xna.Framework; using StardewModdingAPI; using StardewValley; using StardewValley.Menus; using StardewValley.Monsters; using StardewValley.TerrainFeatures; using StardewValley.Tools;
using ValleyExchange.Core; using ValleyExchange.Saga; using ValleyExchange.Saga.Raids; using Court = ValleyExchange.Saga.Yard;
namespace ExchangeHarness;

public sealed partial class ModEntry
{
    SagaHost Host => this.market.Saga!; RaidScene Evening => this.Host.Raid;
    static int Ours() { int n = 0; Utility.ForEachLocation(l => { n += l.characters.Count(c => c.modData.ContainsKey(Raid.Mark)); return true; }); return n; }

    /// Sows a field in front of the house: peppers, melons on the edge and some ripe crops.
    static List<Vector2> Sow(int x0, int y0, int w, int h)
    {
        var farm = Game1.getFarm(); var got = new List<Vector2>(); farm.resourceClumps.Clear();
        for (int y = y0 - 14; y < y0 + h + 14; y++) for (int x = x0 - 16; x < x0 + w + 14; x++) { var t = new Vector2(x, y); farm.objects.Remove(t); farm.terrainFeatures.Remove(t); }
        for (int y = y0; y < y0 + h; y++) for (int x = x0; x < x0 + w; x++) { var t = new Vector2(x, y); if (!farm.isTilePassable(t)) continue; var dirt = new HoeDirt(1, farm); farm.terrainFeatures[t] = dirt; dirt.crop = new Crop(y % 3 == 0 ? "472" : y % 3 == 1 ? "475" : "474", x, y, farm); for (int i = 0; i < 3; i++) dirt.crop.newDay(1); got.Add(t); }
        return got;
    }

    void Rich(int level = 2)
    {
        var p = this.Ex.Market.State.Player; p.DepotLevel = 2; if (p.Plants.Count == 0) p.Plants.Add(new PlantState { Id = BusinessCatalog.Plants[0].Id, Level = 1 }); p.Diner.Level = 1; p.RevenueTotal = 100_000; var s = this.Ex.Market.Saga; s.Defense.Clear(); if (level > 0) foreach (var d in SagaCatalog.Defenses) s.Defense[d.Id] = level;
        Game1.player.maxHealth = 200; Game1.player.health = 200; Game1.player.Stamina = 270; Bag(ItemRegistry.Create("(T)WateringCan"), ItemRegistry.Create("(T)Pickaxe"), ItemRegistry.Create("(W)3"));
    }

    /// Sets a raid for this evening.
    RaidPlan Tonight(string boss, Threat threat, double strength, bool final)
    {
        var m = this.Ex.Market; this.Evening.Clear(); m.Saga.Arc = null; m.BeginArc(boss, m.State.Day, new DayReport()); var plan = new RaidPlan { Day = m.State.Day, Threat = threat, Strength = strength, Final = final }; m.Saga.Arc!.Raids[0] = plan; Game1.timeOfDay = 1900; Game1.gameTimeInterval = 0; return plan;
    }
    IEnumerable<int> RaidGo(string place, int x, int y)
    {
        Game1.player.isInBed.Value = false; Game1.warpFarmer(place, x, y, 2); for (int i = 0; i < 200 && (Game1.currentLocation.NameOrUniqueName != place || Game1.fadeToBlack || Game1.locationRequest != null); i++) yield return 2; yield return 5;
    }
    void Fast(int times) { for (int i = 0; i < times && this.Evening.Active; i++) { this.Evening.Update(Game1.currentGameTime); } }
    void Heal() { Game1.player.health = Game1.player.maxHealth; Game1.player.Stamina = 270; Game1.timeOfDay = Math.Min(Game1.timeOfDay, 2200); }

    // ───── Bot ─────

    /// Plays like a live person: walks at running speed, hits no more often than the weapon allows. half: plays for the first half of the time, then stands and watches.
    IEnumerable<int> Play(string mode, float reach, float period, Vector2 stand, bool nearest, Action<Vector2> hit, int speed = 14)
    {
        float cool = 0; var hero = Game1.player; int guard = 0; bool filmed = false;
        while (this.Evening.Active && guard++ < 60 * 60)
        {
            for (int i = 0; i < speed && this.Evening.Active; i++)
            {
                cool -= 1 / 60f; var raid = this.Evening.Now!; bool on = mode == "full" || (mode == "half" && raid.Clock < raid.Length / 2); var me = Utility.PointToVector2(hero.StandingPixel); var goals = raid.Goals().ToList();
                if (on && goals.Count > 0)
                {
                    var at = nearest ? goals.OrderBy(g => Vector2.Distance(g.At + stand, me)).First().At : goals[0].At; var way = at + stand - me; float far = way.Length();
                    if (far > reach) hero.Position += way / far * Math.Min(far - reach + 1, 330 / 60f); else if (cool <= 0) { cool = period; hero.faceGeneralDirection(at); hit(at); foreach (var c in raid.Place.characters.OfType<Monster>()) c.invincibleCountdown = 0; }
                }
                this.Evening.Update(Game1.currentGameTime);
            }
            if (mode == "full" && !filmed && this.Evening.Now is { Clock: > 48 } now) { filmed = true; this.shot = $"{now.Plan.Threat}{(now.Plan.Final ? "-final" : "")}-play"; }
            this.Heal(); yield return 1;
        }
    }
    static void Swing(Vector2 at) { var w = Game1.player.Items.OfType<MeleeWeapon>().First(); Game1.player.CurrentToolIndex = Game1.player.Items.IndexOf(w); Game1.currentLocation.damageMonster(new Rectangle((int)at.X - 56, (int)at.Y - 56, 112, 112), w.minDamage.Value, w.maxDamage.Value, false, 1f, 0, 0f, 1f, true, Game1.player); }
    static void Use(Tool t, Vector2 at) { Game1.player.CurrentToolIndex = Game1.player.Items.IndexOf(t); Game1.player.toolPower.Value = 0; t.DoFunction(Game1.currentLocation, (int)at.X, (int)at.Y, 0, Game1.player); }

    /// Three runs of one scene: perfectly, not at all, halfway. Checks the share, the ending and cleanliness.
    IEnumerable<int> Trio(string boss, Threat threat, double strength, bool final, int defense, Func<string, IEnumerable<int>> play, Point stand)
    {
        this.Rich(defense); string name = $"{threat}{(final ? "-final" : "")} сила {strength} оборона {defense}"; string spot = threat == Threat.Crops ? "Farm" : Court.Name;
        foreach (string mode in new[] { "full", "none", "half" })
        {
            foreach (int w in this.RaidGo("FarmHouse", 5, 8)) yield return w; var plan = this.Tonight(boss, threat, strength, final); foreach (int w in this.RaidGo(spot, stand.X, stand.Y)) yield return w; Game1.timeOfDay = 1900; Game1.gameTimeInterval = 0; for (int i = 0; i < 30 && !this.Evening.Active; i++) yield return 1;
            Check($"{name}: the scene started ({mode})", this.Evening.Active); var raid = this.Evening.Now; foreach (int w in play(mode)) yield return w; double got = plan.Fought ?? -1;
            bool ok = mode switch { "full" => got >= (final ? .6 : .75), "none" => got is >= 0 and <= .12, _ => got is >= .2 and <= .85 };
            Check($"{name}: {mode}", ok, $"share {got:0.00}, total {raid?.Total}, on their own {raid?.Saved}, lost {raid?.Lost}, defense {raid?.Helped}, {raid?.Clock:0} s"); Check($"{name}: the share is the same as in the scene", raid != null && Math.Abs(raid.Score - got) < 1e-9 && raid.Saved + raid.Lost + raid.Helped == raid.Total); Check($"{name}: clean", !this.Evening.Active && Ours() == 0 && this.Ex.Market.RaidTonight is null && !Game1.currentLightSources.Keys.Any(k => k.StartsWith(Raid.Mark)));
            if (mode == "full") { yield return 130; this.shot = $"{threat}{(final ? "-final" : "")}-won"; } yield return 10;
        }
    }

    IEnumerable<int> RaidsCrops()
    {
        foreach (int w in this.Start()) yield return w; var beds = Sow(58, 22, 12, 8); IEnumerable<int> Bot(string mode) => this.Play(mode, 60, .42f, Vector2.Zero, false, Swing);
        foreach (int w in this.Trio("kvashnya", Threat.Crops, 22, false, 0, Bot, new Point(64, 26))) yield return w; foreach (int w in this.Trio("kvashnya", Threat.Crops, 55, true, 2, Bot, new Point(64, 26))) yield return w;
        Check("the crops are intact in the scene", beds.All(t => Game1.getFarm().terrainFeatures[t] is HoeDirt { crop: { } c } && !c.dead.Value));
    }
    IEnumerable<int> RaidsFire()
    {
        foreach (int w in this.Start()) yield return w; int refills = 0;
        IEnumerable<int> Bot(string mode) { var can = Game1.player.Items.OfType<WateringCan>().First(); can.WaterLeft = 12; return this.Play(mode, 30, .75f, new Vector2(0, 62), true, at => { int before = can.WaterLeft; Use(can, at); if (can.WaterLeft > before) refills++; }); }
        foreach (int w in this.Trio("gorislav", Threat.Fire, 22, false, 0, Bot, new Point(24, 16))) yield return w; foreach (int w in this.Trio("gorislav", Threat.Fire, 55, true, 2, Bot, new Point(24, 16))) yield return w; Check("the watering can was filled from the barrel", refills > 0, $"{refills} times");
    }
    IEnumerable<int> RaidsTheft()
    {
        foreach (int w in this.Start()) yield return w; IEnumerable<int> Bot(string mode) => this.Play(mode, 60, .42f, Vector2.Zero, true, Swing);
        foreach (int w in this.Trio("mytar", Threat.Theft, 22, false, 0, Bot, new Point(24, 18))) yield return w; foreach (int w in this.Trio("mytar", Threat.Theft, 55, true, 2, Bot, new Point(24, 18))) yield return w;
    }
    IEnumerable<int> RaidsFrost()
    {
        foreach (int w in this.Start()) yield return w; bool pick = true; IEnumerable<int> Bot(string mode) => this.Play(mode, 50, .55f, new Vector2(0, 40), true, at => { pick = !pick; if (pick) Use(Game1.player.Items.OfType<Pickaxe>().First(), at + new Vector2(0, 20)); else Swing(at); });
        foreach (int w in this.Trio("stuzha", Threat.Frost, 22, false, 0, Bot, new Point(24, 18))) yield return w; foreach (int w in this.Trio("stuzha", Threat.Frost, 55, true, 2, Bot, new Point(24, 18))) yield return w;
    }

    static void Clock(int before) { Game1.timeOfDay = before; Game1.gameTimeInterval = 0; Game1.performTenMinuteClockUpdate(); }
    static bool Told(string part) => Game1.hudMessages.Any(h => h.message.Contains(part));

    /// Evening by the clock: reminder, no-show, no yard, being late, leaving and returning, night mid-scene, saving and loading.
    IEnumerable<int> Raids()
    {
        foreach (int w in this.Start()) yield return w; var m = this.Ex.Market; var beds = Sow(58, 22, 12, 8); this.Rich();

        // Reminder at 17:00 and a complaint about an empty bag.
        var plan = this.Tonight("gorislav", Threat.Fire, 25, false); Bag(); Game1.hudMessages.Clear(); Clock(1650); yield return 2; Check("at 17:00 it says where and when", Told("Торговый двор") && Told("19:00"), string.Join(" | ", Game1.hudMessages.Select(h => h.message))); Check("at 17:00 it mentions the watering can", Told("ейка")); int said = Game1.hudMessages.Count; Clock(1700); yield return 2; Check("only one reminder", Game1.hudMessages.Count <= said); this.Rich();
        // Didn't come: no scene, the defense alone decides.
        Clock(1850); yield return 5; Check("at 19:00 you were called", Told("Ещё можно успеть")); foreach (int t in new[] { 2000, 2250, 2300 }) { Clock(t); yield return 3; } Check("didn't come, no share", plan.Fought is null && !this.Evening.Active && Ours() == 0);
        // No yard: stay silent and don't crash.
        plan = this.Tonight("gorislav", Threat.Fire, 25, false); var yard = Court.Place!; Game1.locations.Remove(yard); Game1._locationLookup.Clear(); Check("there really is no yard", Court.Place is null); Game1.hudMessages.Clear(); Clock(1650); Clock(1850); for (int i = 0; i < 20; i++) { this.Evening.Update(Game1.currentGameTime); yield return 1; } Check("quiet without the yard", plan.Fought is null && !this.Evening.Active && Game1.hudMessages.Count == 0); Game1.locations.Add(yard); Game1._locationLookup.Clear();

        // An hour and a half late.
        plan = this.Tonight("mytar", Threat.Theft, 25, false); Game1.timeOfDay = 2030; foreach (int w in this.RaidGo(Court.Name, 24, 18)) yield return w; Game1.timeOfDay = 2030; for (int i = 0; i < 30 && !this.Evening.Active; i++) yield return 1; yield return 5; var raid = this.Evening.Now!; Check("the latecomer caught what was left", this.Evening.Active && raid.Clock > 50 && raid.Lost > 0 && raid.Lost < raid.Total, $"{raid.Clock:0} s, carried off {raid.Lost} of {raid.Total}");
        // Left and came back.
        for (int i = 0; i < 400 && Ours() == 0; i++) { this.Fast(1); yield return 1; } Check("thieves in the yard", Ours() > 0); foreach (int w in this.RaidGo("Farm", 64, 16)) yield return w; Check("left: no monsters, the scene waits", Ours() == 0 && !this.Evening.Active && this.Evening.Now == raid && plan.Fought is null); float left = raid.Clock;
        foreach (int w in this.RaidGo(Court.Name, 24, 18)) yield return w; for (int i = 0; i < 30 && !this.Evening.Active; i++) yield return 1; Check("came back: the same scene", this.Evening.Active && this.Evening.Now == raid && raid.Clock >= left); Clock(2250); yield return 3; Check("ends at 23:00", !this.Evening.Active && plan.Fought is not null && Ours() == 0, $"share {plan.Fought:0.00}"); double once = plan.Fought ?? -1; Clock(2300); yield return 3; Check("reported once", plan.Fought == once && this.Evening.Now is null);

        // Night mid-payback: slimes on the farm, Mother Dough nearby, the player went to bed.
        plan = this.Tonight("kvashnya", Threat.Crops, 60, true); foreach (int w in this.RaidGo("Farm", 64, 26)) yield return w; Game1.timeOfDay = 1900; for (int i = 0; i < 600 && Ours() < 5; i++) { this.Fast(3); this.Heal(); yield return 1; } Check("slimes on the farm", Ours() >= 5, $"{Ours()}"); int alive = beds.Count(t => Game1.getFarm().terrainFeatures[t] is HoeDirt { crop: { } c } && !c.dead.Value); Check("the beds are intact until morning", alive == beds.Count);
        foreach (int w in this.Sleep()) yield return w; Check("everything is cleared at night", Ours() == 0 && plan.Fought is not null && plan.Done, $"share {plan.Fought:0.00}, beaten back {plan.Repelled:0.00}"); int dead = beds.Count(t => Game1.getFarm().terrainFeatures.TryGetValue(t, out var f) && f is HoeDirt { crop: { } c } && c.dead.Value); Check("in the morning some beds are eaten, but no more than half", dead > 0 && dead <= beds.Count / 2, $"{dead} of {beds.Count}"); Game1.player.Position = new Vector2(9, 9) * 64; foreach (int w in this.RaidGo("Farm", 64, 31)) yield return w; Game1.timeOfDay = 900; yield return 20; this.shot = "morning"; yield return 6;

        // Saving and loading.
        foreach (int w in this.Sleep()) yield return w; int day = Game1.Date.TotalDays; string slot = Constants.SaveFolderName!; string save = System.IO.File.ReadAllText(System.IO.Path.Combine(Constants.CurrentSavePath!, slot)); Check("nothing of ours in the save", !save.Contains(Raid.Mark)); Game1.ExitToTitle(); while (Game1.activeClickableMenu is not TitleMenu || Context.IsWorldReady) yield return 10; yield return 60;
        SaveGame.Load(slot); Game1.exitActiveMenu(); while (!Context.IsWorldReady) yield return 10; yield return 60; Check("the load is clean", Game1.Date.TotalDays == day && Ours() == 0 && !this.Evening.Active);
        // After loading the scene is set up again: same hooks, new host.
        this.Rich(); plan = this.Tonight("stuzha", Threat.Frost, 20, false); foreach (int w in this.RaidGo(Court.Name, 24, 18)) yield return w; Game1.timeOfDay = 1900; for (int i = 0; i < 30 && !this.Evening.Active; i++) yield return 1; Check("the scene runs after loading", this.Evening.Active); this.Evening.Clear(); Check("and gets cleared", Ours() == 0 && plan.Fought is not null);
    }

    /// Passing out mid-raid: no monsters, what you managed counts.
    IEnumerable<int> RaidsFaint()
    {
        foreach (int w in this.Start()) yield return w; this.Rich(0); foreach (int w in this.RaidGo(Court.Name, 24, 18)) yield return w; var plan = this.Tonight("mytar", Threat.Theft, 25, false); for (int i = 0; i < 30 && !this.Evening.Active; i++) yield return 1; var raid = this.Evening.Now!;
        foreach (int w in this.Play("half", 60, .42f, Vector2.Zero, true, Swing)) { yield return w; if (raid.Saved >= 3) break; } int saved = raid.Saved; for (int i = 0; i < 300 && Ours() == 0; i++) { this.Fast(2); yield return 1; }
        Check("managed to save", saved >= 3 && Ours() > 0, $"{saved} of {raid.Total}"); Game1.player.health = 0; for (int i = 0; i < 1500 && Game1.currentLocation.NameOrUniqueName == Court.Name; i++) yield return 1; Check("didn't wake up in the yard", Game1.currentLocation.NameOrUniqueName != Court.Name, Game1.currentLocation.NameOrUniqueName); yield return 3; Check("no monsters after fainting", Ours() == 0 && !this.Evening.Active, $"monsters {Ours()}, scene {this.Evening.Active}, time {Game1.timeOfDay}, share {plan.Fought}");
        for (int i = 0; i < 900 && (Game1.eventUp || !Context.IsPlayerFree); i++) { if (Game1.currentLocation.currentEvent is { } e) e.skipEvent(); else if (Game1.activeClickableMenu != null) Game1.exitActiveMenu(); yield return 2; }
        if (Game1.timeOfDay < 2250) Clock(2250); yield return 5; Check("what you managed to do is counted", plan.Fought is > 0 and < .6 && raid.Saved == saved, $"share {plan.Fought:0.00}, saved {raid.Saved} of {raid.Total}"); foreach (int w in this.Sleep()) yield return w; Check("the night after fainting is clean", Ours() == 0 && plan.Done);
    }

    /// Bed damage: exact share, half is the limit, other spots are untouched.
    IEnumerable<int> RaidsBeds()
    {
        foreach (int w in this.Start()) yield return w; var farm = Game1.getFarm(); Game1.player.isInBed.Value = false; int Dead(GameLocation l) => l.terrainFeatures.Values.Count(f => f is HoeDirt { crop: { } c } && c.dead.Value); void Plant(GameLocation l, int x, int y, string seed) { var d = new HoeDirt(1, l); l.terrainFeatures[new Vector2(x, y)] = d; d.crop = new Crop(seed, x, y, l); }
        var house = Game1.getLocationFromName("Greenhouse"); var isle = Game1.getLocationFromName("IslandWest"); for (int i = 0; i < 30; i++) { Plant(house, 4 + i % 10, 10 + i / 10, "472"); if (isle != null) Plant(isle, 60 + i % 10, 40 + i / 10, "472"); }
        var pot = new StardewValley.Objects.IndoorPot(new Vector2(66, 18)); farm.objects[new Vector2(66, 18)] = pot; pot.hoeDirt.Value.crop = new Crop("472", 66, 18, farm); int shot = 0;
        foreach (var (share, want) in new[] { (.1, .1), (.25, .25), (.5, .5), (.9, .5), (0.0, 0.0) })
        {
            var beds = Sow(56, 22, 14, 9); int n = CropDamage.Apply(share, 100 + shot); int expect = Math.Min((int)Math.Round(beds.Count * want), beds.Count / 2); Check($"share {share}", n == expect && Dead(farm) == n, $"died {n} of {beds.Count}, expected {expect}"); Check("the soil remains", beds.All(t => farm.terrainFeatures.TryGetValue(t, out var f) && f is HoeDirt { crop: not null }));
            var gone = beds.Where(t => ((HoeDirt)farm.terrainFeatures[t]).crop.dead.Value).ToHashSet(); if (n >= 10) Check("in clumps", gone.Count(t => new[] { new Vector2(1, 0), new Vector2(-1, 0), new Vector2(0, 1), new Vector2(0, -1) }.Any(d => gone.Contains(t + d))) >= gone.Count * .7);
            if (n > 0) { foreach (int w in this.RaidGo("Farm", 63, 32)) yield return w; Game1.timeOfDay = 900; yield return 10; this.shot = $"beds-{++shot}"; yield return 6; }
        }
        // Expensive ripe crops go last.
        var field = Sow(56, 22, 14, 9); foreach (var t in field.Where(t => t.X < 60)) { var c = ((HoeDirt)farm.terrainFeatures[t]).crop = new Crop("486", (int)t.X, (int)t.Y, farm); c.growCompletely(); } CropDamage.Apply(.5, 7); Check("the ripe starfruit is intact", field.Where(t => t.X < 60).All(t => !((HoeDirt)farm.terrainFeatures[t]).crop.dead.Value));
        // Fences: not gone, just tilted.
        field = Sow(56, 22, 14, 9); for (int x = 55; x < 71; x++) farm.objects[new Vector2(x, 32)] = new Fence(new Vector2(x, 32), "322", false); int fences = farm.objects.Values.Count(o => o is Fence); CropDamage.Apply(.4, 9); int bent = farm.objects.Values.Count(o => o is Fence { health.Value: <= 1 }); Check("the fences are in place, no more than two broken", farm.objects.Values.Count(o => o is Fence) == fences && bent <= 2, $"broken {bent}");
        // A typo in a sound name is silent and only writes to the log, so we check them all at once.
        var mute = "Cowboy_gunshot Duggy Ship axchop breakingGlass clubSmash coldSpell crow crystal dwoop fireball flameSpell flameSpellHit frozen ghost glug leafrustle moneyDial newArtifact serpentHit shadowDie slime slosh steam throw thunder thunder_small wateringCan wind windstorm woodWhack woodyHit stoneCrack questcomplete reward cowboy_outlawsong cowboy_boss VolcanoMines1 VolcanoMines2 spirits_eve Icicles".Split(' ').Where(c => !Game1.soundBank.Exists(c)).ToList(); Check("all sounds exist in the game", mute.Count == 0, string.Join(", ", mute));
        Check("the greenhouse, island and pot are intact", Dead(house) == 0 && (isle is null || Dead(isle) == 0) && !pot.hoeDirt.Value.crop.dead.Value, isle is null ? "there is no island" : "");
    }

    IEnumerable<int> RaidsLook()
    {
        foreach (int w in this.Start()) yield return w; Game1.game1.SetWindowSize(1600, 900); yield return 20; Sow(58, 22, 12, 8); this.Rich();
        var shots = new (string Boss, Threat T, double S, bool F)[] { ("kvashnya", Threat.Crops, 30, false), ("gorislav", Threat.Fire, 30, false), ("mytar", Threat.Theft, 30, false), ("stuzha", Threat.Frost, 30, false), ("kvashnya", Threat.Crops, 50, true), ("gorislav", Threat.Fire, 50, true), ("mytar", Threat.Theft, 50, true), ("stuzha", Threat.Frost, 50, true), ("zlatozub", Threat.Crops, 70, true), ("zlatozub", Threat.Fire, 70, true), ("zlatozub", Threat.Theft, 70, true), ("zlatozub", Threat.Frost, 70, true) };
        string only = Environment.GetEnvironmentVariable("ONLY") ?? "";
        foreach (var (boss, threat, strength, final) in shots)
        {
            this.tick = 100;
            string name = (boss == "zlatozub" ? "Gold-" : "") + threat + (final ? "-final" : ""); if (only != "" && !only.Split(',').Contains(name)) continue; bool farm = threat == Threat.Crops; foreach (int w in this.RaidGo("Farm", 64, 16)) yield return w; if (!farm) foreach (int w in this.RaidGo(Court.Name, 24, 19)) yield return w; else Game1.player.Position = new Vector2(63, 27) * 64; Game1.hudMessages.Clear(); this.Tonight(boss, threat, strength, final); for (int i = 0; i < 30 && !this.Evening.Active; i++) yield return 1; Game1.timeOfDay = 2000; if (threat == Threat.Fire) Game1.player.Position = new Vector2(24, 15) * 64; yield return 5;
            foreach (int at in boss == "zlatozub" ? new[] { 30 } : new[] { 6, 16, 30, 55 }) { while (this.Evening.Now is { } r && r.Clock < at) { this.Fast(4); this.Heal(); yield return 1; } for (int i = 0; i < 40; i++) { this.Heal(); yield return 1; } this.shot = $"{name}-{at:00}"; yield return 4; }
            // Boss up close: we catch the moment he's next to the player.
            if (final && this.Evening.Now is { } last)
            {
                T Of<T>(string field) => (T)last.GetType().GetField(field, Any)!.GetValue(last)!; var hero = Game1.player; Vector2 Boss() => Of<Vector2>(threat switch { Threat.Crops => "queen", Threat.Fire => "dragon", Threat.Theft => "taxman", _ => "snake" });
                if (threat == Threat.Fire) hero.Position = new Vector2(24, 14) * 64; for (int i = 0; i < 1500 && this.Evening.Active; i++) { this.Heal(); bool near = threat switch { Threat.Crops => (last.Clock > 61 || boss == "zlatozub") && Of<float>("queenHop") >= 1, Threat.Theft => Of<float>("taxSeen") is > 3 and < 9, _ => Of<bool>("flying") && Math.Abs(Boss().X - hero.Position.X) < 60 }; if (near) break; yield return 1; }
                if (threat is Threat.Crops or Threat.Theft) { var at = Boss() + new Vector2(threat == Threat.Crops ? -300 : 260, threat == Threat.Crops ? -60 : 40); hero.Position = at; for (int i = 0; i < 30; i++) { this.Heal(); yield return 1; } }
                this.shot = name + "-boss"; yield return 4;
            }
            this.Evening.OnTime(2300); for (int i = 0; i < 110; i++) yield return 1; this.shot = name + "-done"; yield return 4; Check(name + " cleared", Ours() == 0);
        }
    }
}
