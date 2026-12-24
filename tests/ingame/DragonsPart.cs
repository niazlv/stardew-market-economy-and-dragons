// The bot fights the dragons: walks, dodges warnings, hits with a sword through the real GameLocation.damageMonster.
using System; using System.Collections; using System.Collections.Generic; using System.Linq; using System.Reflection;
using Microsoft.Xna.Framework; using StardewModdingAPI; using StardewValley; using StardewValley.Menus; using StardewValley.Monsters; using StardewValley.Tools;
using ValleyExchange; using ValleyExchange.Core; using ValleyExchange.Saga;
namespace ExchangeHarness;

public sealed partial class ModEntry
{
    Lair Lair => this.market.Saga!.Lair;
    static object? Peek(object o, string name) { for (var t = o.GetType(); t != null; t = t.BaseType) { if (t.GetField(name, Any | BindingFlags.DeclaredOnly) is { } f) return f.GetValue(o); if (t.GetProperty(name, Any | BindingFlags.DeclaredOnly) is { } p) return p.GetValue(o); } throw new Exception("нет поля " + name); }

    // ───── Bot ─────

    int heals, blows, taken; float swing, clock; readonly Random luck = new(7); readonly Dictionary<object, bool> missed = new();
    void Hero(string weapon, int level, int health) { var p = Game1.player; Bag(ItemRegistry.Create(weapon)); p.CurrentToolIndex = 0; p.combatLevel.Value = level; p.experiencePoints[4] = Farmer.getBaseExperienceForLevel(level); p.newLevels.Clear(); p.maxHealth = health; p.health = health; }

    /// One bot step: it "misses" every eighth hit, sees the rest after a quarter second.
    void BotStep(Boss boss, float dt)
    {
        var p = Game1.player; var loc = p.currentLocation; var at = p.getStandingPosition(); this.clock += dt; this.swing -= dt; if (p.health < p.maxHealth * .3) { p.health = p.maxHealth; this.heals++; }
        var marks = new List<(Vector2 At, float R, float In, float Out, Vector2 V)>();
        foreach (var h in (IEnumerable)Peek(boss, "Hazards")!) { float age = (float)Peek(h, "Age")!, warn = (float)Peek(h, "Warn")!, live = (float)Peek(h, "Live")!; if (!this.missed.TryGetValue(h, out bool blind)) this.missed[h] = blind = this.luck.NextDouble() < .125; if (blind || age < .25f && warn > .3f) continue; marks.Add(((Vector2)Peek(h, "At")!, (float)Peek(h, "Radius")!, warn - age, warn + live - age, (Vector2)Peek(h, "Velocity")!)); }
        bool Bad(Vector2 q) => marks.Any(m => { if (m.V != Vector2.Zero) { for (float t = Math.Max(0, m.In); t < Math.Min(m.Out, Math.Max(0, m.In) + .7f); t += .05f) { var d = m.At + m.V * (t - Math.Max(0, m.In)) - q; if (d.X * d.X + d.Y * d.Y / .42f < (m.R + 26) * (m.R + 26)) return true; } return false; } if (m.In > 1.1f) return false; var e = m.At - q; return e.X * e.X + e.Y * e.Y / .42f < (m.R + 18) * (m.R + 18); });
        var box = boss.GetBoundingBox(); bool reach = !boss.isInvincible(); var goal = at;
        var pillar = loc.characters.OfType<IcePillar>().Where(x => x.Standing).OrderBy(x => Vector2.Distance(x.Foot, at)).FirstOrDefault(); if (pillar != null) goal = pillar.Foot + new Vector2(at.X < pillar.Foot.X ? -70 : 70, 0); else if (reach) goal = new Vector2(at.X < box.Center.X ? box.Left - 24 : box.Right + 24, box.Bottom - 20);
        if (Bad(at)) { var safe = (from r in new[] { 40, 80, 130, 190, 260 } from k in Enumerable.Range(0, 16) let q = at + new Vector2(MathF.Cos(k * MathF.PI / 8), MathF.Sin(k * MathF.PI / 8)) * r where this.Lair.Ground.Free(q) && !Bad(q) select (Vector2?)q).FirstOrDefault(); if (safe is { } s) goal = s; }
        else if (goal != at) { var step = at + Vector2.Normalize(goal - at) * Math.Min(60, Vector2.Distance(goal, at)); if (Bad(step)) goal = at; }
        if (Vector2.Distance(goal, at) > 4 && !p.hasBuff("19"))
        {
            var dir = Vector2.Normalize(goal - at) * 330 * dt; foreach (var part in new[] { dir, new Vector2(dir.X, 0), new Vector2(0, dir.Y), new Vector2(dir.Y, dir.X), new Vector2(-dir.Y, -dir.X) }) if (part.LengthSquared() > .01f && this.Lair.Ground.Free(at + part)) { p.Position += part; break; }
            p.faceDirection(Math.Abs(dir.X) > Math.Abs(dir.Y) ? dir.X > 0 ? 1 : 3 : dir.Y > 0 ? 2 : 0);
        }
        if (this.swing > 0 || p.hasBuff("19") || p.CurrentTool is not MeleeWeapon w) return; var hit = p.GetBoundingBox(); hit.Inflate(44, 44); bool target = pillar != null && pillar.GetBoundingBox().Intersects(hit) || reach && box.Intersects(hit); if (!target) return;
        this.swing = .5f; if (loc.damageMonster(hit, w.minDamage.Value, w.maxDamage.Value, false, 1, 0, w.critChance.Value, w.critMultiplier.Value, true, p)) this.blows++;
    }

    /// Fast-forwards the fight faster than real time: the boss, lair and bot live one frame per step.
    void Turbo(Boss boss, int extra)
    {
        var time = Game1.currentGameTime; float dt = Math.Min(.05f, (float)time.ElapsedGameTime.TotalSeconds); int before = Game1.player.health; this.BotStep(boss, dt);
        for (int i = 0; i < extra && this.Lair.Active && !boss.Dead; i++) { boss.update(time, Game1.currentLocation); foreach (var m in Game1.currentLocation.characters.OfType<IcePillar>().ToList()) { m.update(time, Game1.currentLocation); if (m.ShouldMonsterBeRemoved()) Game1.currentLocation.characters.Remove(m); } if (Game1.player.temporarilyInvincible) Game1.player.temporaryInvincibilityTimer += time.ElapsedGameTime.Milliseconds; this.BotStep(boss, dt); }
        if (Game1.player.health < before) this.taken++;
    }

    static readonly Dictionary<string, (int, int)> Doors = new() { ["Forest"] = (68, 5), ["Railroad"] = (29, 58), ["Backwoods"] = (45, 14), ["Beach"] = (38, 3), ["Mountain"] = (15, 36) };
    IEnumerable<int> ToLair(string boss, Season season, int hour)
    {
        var m = this.Ex.Market; Game1.stats.DaysPlayed = 60; Game1.season = season; Game1.setGraphicsForSeason(); Game1.timeOfDay = hour; Game1.player.Money = 50_000; m.Wallet = 50_000; m.State.Player.RevenueTotal = 100_000;
        m.BeginArc(boss, m.State.Day, new DayReport()); var arc = m.Saga.Arc!; arc.LairFrom = m.State.Day; arc.Demand = 12_000; string place = SagaCatalog.Boss(boss).Lair; Check("the lair is open", m.LairOpen && Lair.PlaceOf(boss) == place, place);
        var (x, y) = Doors[place]; foreach (int w in this.Go(place, x, y)) yield return w; yield return 60;
        this.shot = $"{boss}-00-far"; yield return 3; var site = (Point?)Peek(this.Lair, "site"); Check("the seal is in place", site != null, $"{site}"); var at = site!.Value; Check("there is room around the seal", this.Lair.Ground.Room(at, 4, 3) > .7f, $"{this.Lair.Ground.Room(at, 4, 3):P0}");
        Game1.player.Position = new Vector2(at.X * 64, at.Y * 64 + 130); yield return 90; this.shot = $"{boss}-01-seal"; yield return 3;
        Check("the seal responds to the action button", this.market.Saga!.OnAction(new Vector2(at.X, at.Y)) && Game1.activeClickableMenu is DialogueBox); yield return 60; this.shot = $"{boss}-02-ask"; yield return 3; foreach (int w in this.Answer("Fight")) yield return w; yield return 2; Check("the fight started", this.Lair.Active && Game1.currentLocation.characters.Contains(this.Lair.Boss!));
    }
    IEnumerable<int> Answer(string key) { var box = (DialogueBox)Game1.activeClickableMenu; for (int i = 0; i < 100 && box.transitioning; i++) yield return 1; box.finishTyping(); box.selectedResponse = Array.FindIndex(box.responses, r => r.responseKey == key); box.safetyTimer = 0; box.receiveLeftClick(box.x + 40, box.y + 40); for (int i = 0; i < 60 && Game1.activeClickableMenu != null; i++) yield return 1; }

    /// Fight to the death or to a health fraction. Each new move goes at normal speed, with screenshots.
    IEnumerable<int> Battle(Boss boss, int extra, float until = 0)
    {
        var shown = (HashSet<string>)Peek(boss, "Shown")!; var seen = new HashSet<string>(); int still = 0, n = 3; string move = ""; var phases = new HashSet<int>();
        while (this.Lair.Active && !boss.Dead && boss.HealthShare > until && this.clock < 420)
        {
            if (Game1.activeClickableMenu is DialogueBox) yield break; phases.Add(boss.Phase); foreach (string s in shown.ToList()) if (seen.Add(s)) { move = s; still = 95; n++; }
            this.Turbo(boss, still > 0 ? 0 : extra); if (still > 0) { still--; if (still % 24 == 6) this.shot = $"{boss.BossId}-{n:00}-{move}-{3 - still / 24}"; } yield return 1;
        }
        Say($"     {boss.BossId}: {this.clock:0} s, hits landed {this.blows}, hits missed {this.taken}, healed {this.heals}, phases {string.Join(",", phases)}, moves {string.Join(" ", shown)}");
    }

    IEnumerable<int> Duel(string id, Season season, int hour, int extra, string[] moves)
    {
        foreach (int w in this.Start()) yield return w; this.Hero("(W)3", 5, 130); var m = this.Ex.Market; foreach (int w in this.ToLair(id, season, hour)) yield return w; var boss = this.Lair.Boss!; Say($"     health {boss.MaxHealth}, damage {boss.DamageToFarmer}"); int time = Game1.timeOfDay;
        yield return 50; this.shot = $"{id}-03-arrive"; yield return 40; foreach (int w in this.Battle(boss, extra)) yield return w;
        if (Game1.activeClickableMenu is DialogueBox box) { yield return 60; this.shot = $"{id}-30-parley"; yield return 3; Check("offers a contract at half", boss.HealthShare is > .4f and <= .5f && box.responses.Any(r => r.responseKey == "buyout"), $"{boss.HealthShare:P0}"); foreach (int w in this.Answer("fight")) yield return w; foreach (int w in this.Battle(boss, extra)) yield return w; }
        Check("defeated", boss.Dead && boss.Health == 0); Check("all three phases", boss.Phase == 2); var shown = (HashSet<string>)Peek(boss, "Shown")!; Check("every move happened", moves.All(shown.Contains), string.Join(" ", moves.Where(x => !shown.Contains(x)))); Check("the fight has a reasonable length", this.clock is > 80 and < 270, $"{this.clock:0} s"); Check("damage to the player goes through", this.taken > 0, $"{this.taken}");
        for (int i = 0; i < 9; i++) { this.shot = $"{id}-40-death-{i}"; yield return 26; } while (this.Lair.Active) yield return 5; yield return 30; this.shot = $"{id}-50-loot"; yield return 3;
        Check("reward", id == "zlatozub" ? m.Saga.Ending == "slain" : m.Saga.Seals.Contains(id)); Check("trophies on the ground", Game1.currentLocation.debris.Count > 0 || Game1.player.Items.Count(i => i != null) > 1); Check("the lair closed", m.Saga.Arc is null && !this.Lair.Active && Game1.currentLocation.characters.All(c => c is not Monster)); Check("the clock nearly stopped", Game1.timeOfDay - time < 200, $"{time} > {Game1.timeOfDay}");
    }

    IEnumerable<int> Dragons() => this.Duel("gorislav", Season.Summer, 1000, 3, new[] { "circle", "dive", "strip", "rain", "breath", "rest", "stun", "ring" });
    IEnumerable<int> Dragons2() => this.Duel("stuzha", Season.Winter, 1400, 3, new[] { "glide", "fan", "snare", "gust", "lunge", "pillars", "rest", "stun", "ring" });
    IEnumerable<int> Dragons3() => this.Duel("zlatozub", Season.Fall, 1900, 4, new[] { "hop", "breath", "ring", "coins", "dive", "strip", "fan", "parley", "snare", "gust", "rest" });

    static bool Clean(out string left) { var names = new List<string>(); Utility.ForEachLocation(l => { names.AddRange(l.characters.Where(c => c.GetType().Assembly == typeof(Lair).Assembly).Select(c => $"{l.Name}:{c.GetType().Name}")); return true; }); names.AddRange(Game1.currentLightSources.Keys.Where(k => k.StartsWith("ValleyExchange"))); if (Game1.getMusicTrackName(StardewValley.GameData.MusicContext.Event) != "none") names.Add("music: " + Game1.getMusicTrackName(StardewValley.GameData.MusicContext.Event)); left = string.Join(" ", names); return names.Count == 0; }
    IEnumerable<int> Go(string place, int x, int y) { Game1.warpFarmer(place, x, y, 2); for (int i = 0; i < 400 && (Game1.currentLocation.Name != place || Game1.fadeToBlack || Game1.eventUp); i++) { if (Game1.CurrentEvent is { skippable: true, skipped: false } scene && !Game1.fadeToBlack) scene.skipEvent(); yield return 2; } yield return 30; }
    IEnumerable<int> Enter() { var at = ((Point?)Peek(this.Lair, "site"))!.Value; Game1.player.Position = new Vector2(at.X * 64, at.Y * 64 + 130); yield return 5; this.market.Saga!.OnAction(new Vector2(at.X, at.Y)); yield return 40; foreach (int w in this.Answer("Fight")) yield return w; yield return 5; }

    /// A night away from bed: wait until the market opens a new day, which means the save is already written.
    IEnumerable<int> Night() { int day = this.Ex.Market.State.Day; Game1.player.isInBed.Value = true; Game1.NewDay(0f); for (int i = 0; i < 600 && this.Ex.Market.State.Day == day; i++) { if (Game1.activeClickableMenu is LevelUpMenu up) up.okButtonClicked(); else if (Game1.activeClickableMenu is ShippingMenu) foreach (int w in this.Calm()) yield return w; yield return 5; } foreach (int w in this.Calm()) yield return w; yield return 30; }

    /// Leaving, a night mid-fight, saving, loading, passing out: the wounds stay, nothing of ours is left in the world.
    IEnumerable<int> Dragons4()
    {
        foreach (int w in this.Start()) yield return w; this.Hero("(W)3", 5, 130); var m = this.Ex.Market; foreach (int w in this.ToLair("stuzha", Season.Spring, 1000)) yield return w; var boss = this.Lair.Boss!; yield return 90;
        foreach (int w in this.Battle(boss, 5, .8f)) yield return w; for (int i = 0; i < 900 && !Game1.currentLocation.characters.OfType<IcePillar>().Any(); i++) yield return 1; Check("the pillars stand in the world", Game1.currentLocation.characters.OfType<IcePillar>().Any()); float share = boss.HealthShare; foreach (int w in this.Go("BusStop", 20, 12)) yield return w;
        Check("left: the fight ended", !this.Lair.Active && Clean(out _), Clean(out string left) ? "" : left); Check("the wounds are remembered", Math.Abs(m.Saga.Arc!.Health - share) < .02 && m.Saga.Arc.Fights == 1, $"{m.Saga.Arc.Health:P0}");
        foreach (int w in this.Go("Beach", 38, 3)) yield return w; foreach (int w in this.Enter()) yield return w; boss = this.Lair.Boss!; Check("came back to the wounded one", Math.Abs(boss.HealthShare - share) < .02, $"{boss.HealthShare:P0}"); foreach (int w in this.Battle(boss, 5, .6f)) yield return w; share = boss.HealthShare; Check("night fell mid-fight", this.Lair.Active);
        // Sleeps right in the middle of the fight: the day also ends this way at two in the morning.
        foreach (int w in this.Night()) yield return w; Check("the world is clean after the night", !this.Lair.Active && Clean(out left), left); Check("healed 12% overnight", Math.Abs(m.Saga.Arc!.Health - Math.Min(1, share + .12)) < .03, $"{share:P0} > {m.Saga.Arc.Health:P0}, day {Game1.Date.TotalDays}, market {m.State.Day}");
        string slot = Constants.SaveFolderName!; double health = m.Saga.Arc.Health; int day = Game1.Date.TotalDays; Game1.ExitToTitle(); while (Game1.activeClickableMenu is not TitleMenu || Context.IsWorldReady) yield return 10; yield return 60; SaveGame.Load(slot); Game1.exitActiveMenu(); while (!Context.IsWorldReady) yield return 10; yield return 60; foreach (int w in this.Calm()) yield return w;
        m = this.Ex.Market; Check("the save loaded", Game1.Date.TotalDays == day && Clean(out left), $"{left} day {day} > {Game1.Date.TotalDays}, market {m.State.Day}, chapter {m.Saga.Arc?.Boss}"); Check("the wounds survived loading", m.Saga.Arc is { } a && Math.Abs(a.Health - health) < .001);
        // Passing out: the game's usual, the boss's wounds stay.
        this.tick = 100; this.Hero("(W)3", 5, 130); foreach (int w in this.Go("Beach", 38, 3)) yield return w; foreach (int w in this.Enter()) yield return w; Check("in the fight again", this.Lair.Active); foreach (int w in this.Battle(this.Lair.Boss!, 5, .55f)) yield return w; share = this.Lair.Boss!.HealthShare; Game1.player.health = 0; for (int i = 0; i < 60 && this.Lair.Active; i++) yield return 2; Check("fainting ended the fight", !this.Lair.Active && Math.Abs(m.Saga.Arc!.Health - share) < .02 && Clean(out left), left);
        for (int i = 0; i < 400 && Game1.currentLocation.Name != "Hospital"; i++) yield return 5; Check("woke up in the hospital", Game1.currentLocation.Name == "Hospital", Game1.currentLocation.Name);
    }

    /// Spare spot, supplies, known weakness and buying out the contract mid-fight.
    IEnumerable<int> Dragons5()
    {
        foreach (int w in this.Start()) yield return w; this.Hero("(W)3", 5, 130); var m = this.Ex.Market; Game1.stats.DaysPlayed = 20; Check("the road is closed, we search in the woods", Lair.PlaceOf("gorislav") == "Forest" && Lair.PlaceOf("zlatozub") == "Mountain"); Game1.stats.DaysPlayed = 60; Check("the road is open", Lair.PlaceOf("gorislav") == "Railroad");
        Game1.season = Season.Winter; Game1.setGraphicsForSeason(); var feasts = Game1.netWorldState.Value.ActivePassiveFestivals; feasts.Add("NightMarket"); Check("the night market took the beach", Lair.PlaceOf("stuzha") == "Forest"); m.State.Player.RevenueTotal = 100_000; m.Wallet = 50_000; m.BeginArc("stuzha", m.State.Day, new DayReport()); m.Saga.Arc!.LairFrom = m.State.Day; yield return 10; this.shot = "z-hint"; yield return 5;
        foreach (int w in this.Go("Forest", 68, 5)) yield return w; var site = (Point?)Peek(this.Lair, "site"); Check("the seal is in the woods", site != null && this.Lair.Ground.Room(site.Value, 4, 3) > .7f, $"{site}"); this.shot = "z-arrow"; yield return 5; Game1.player.Position = new Vector2(site!.Value.X * 64, site.Value.Y * 64 + 130); yield return 90; this.shot = "z-forest"; yield return 5; feasts.Remove("NightMarket"); m.Saga.Arc = null;
        foreach (int w in this.ToLair("zlatozub", Season.Fall, 2000)) yield return w; var boss = this.Lair.Boss!; Check("no supplies means no supplies", Game1.player.Items.Count(i => i != null) == 1); foreach (int w in this.Go("BusStop", 20, 12)) yield return w;
        var arc = m.Saga.Arc!; arc.Edges.AddRange(new[] { "elixirs", "intel" }); arc.Health = .62; var native = new GreenSlime(new Vector2(6 * 64, 22 * 64), 0) { Speed = 0, Health = 99999, moveTowardPlayerThreshold = { Value = 0 } }; Game1.player.Money = 50_000; foreach (int w in this.Go("Mountain", 15, 36)) yield return w; Game1.currentLocation.characters.Add(native); foreach (int w in this.Enter()) yield return w; boss = this.Lair.Boss!; Check("supplies in the bag", Game1.player.Items.Count(i => i != null) == 4); yield return 120;
        foreach (int w in this.Battle(boss, 2)) yield return w; Check("a contract is offered", Game1.activeClickableMenu is DialogueBox); int money = Game1.player.Money; foreach (int w in this.Answer("buyout")) yield return w; for (int i = 0; i < 6; i++) { this.shot = $"z-leave-{i}"; yield return 25; } while (this.Lair.Active) yield return 5;
        Check("the local slime is unharmed", Game1.currentLocation.characters.Contains(native)); Check("bought out", m.Saga.Ending == "buyout" && money - Game1.player.Money == 12_000 && Clean(out _), $"{m.Saga.Ending} {money - Game1.player.Money}"); foreach (int w in this.Night()) yield return w; Check("the night after the contract", Clean(out string left), left);
    }

    /// Contract: menu closed without answering, the fight goes on; came back, the Treasurer is taken into a share.
    IEnumerable<int> Dragons7()
    {
        foreach (int w in this.Start()) yield return w; this.Hero("(W)3", 5, 130); var m = this.Ex.Market; foreach (int w in this.ToLair("zlatozub", Season.Fall, 1000)) yield return w; foreach (int w in this.Go("BusStop", 20, 12)) yield return w;
        Game1.player.Money = 5_000_000; m.TradeShares("dairy", 510, 5_000_000); m.State.Player.Brand = 60; Check("you can buy a share", m.CanPartner); m.Saga.Arc!.Health = .53; Game1.player.Money = 100; foreach (int w in this.Go("Mountain", 15, 36)) yield return w; foreach (int w in this.Enter()) yield return w;
        var boss = this.Lair.Boss!; foreach (int w in this.Battle(boss, 2)) yield return w; var box = Game1.activeClickableMenu as DialogueBox; yield return 60; this.shot = "x-poor"; yield return 3; Check("no money, no buyout, but there is a share", box != null && box.responses.All(r => r.responseKey != "buyout") && box.responses.Any(r => r.responseKey == "partner"));
        Game1.exitActiveMenu(); Game1.player.CanMove = true; Game1.dialogueUp = false; float left = boss.HealthShare; for (int i = 0; i < 1200 && boss.HealthShare >= left - .02f; i++) { this.Turbo(boss, 1); yield return 1; } Check("closed the menu, the fight goes on", this.Lair.Active && boss.HealthShare < left - .02f, $"{left:P0} > {boss.HealthShare:P0}");
        foreach (int w in this.Go("BusStop", 20, 12)) yield return w; foreach (int w in this.Go("Mountain", 15, 36)) yield return w; foreach (int w in this.Enter()) yield return w; foreach (int w in this.Battle(this.Lair.Boss!, 2)) yield return w; int money = Game1.player.Money; foreach (int w in this.Answer("partner")) yield return w; for (int i = 0; i < 600 && this.Lair.Active; i++) yield return 2;
        Check("the treasurer has a share", m.Saga.Ending == "partner" && m.Saga.Arc is null && Clean(out _), $"{m.Saga.Ending}, money {money} > {Game1.player.Money}");
    }

    /// Seals of all five bosses: spacious, a screenshot, and no villager route from any schedule passes through the sign.
    IEnumerable<int> Dragons6()
    {
        foreach (int w in this.Start()) yield return w; var m = this.Ex.Market; Game1.stats.DaysPlayed = 60; Game1.timeOfDay = 1200; m.State.Player.RevenueTotal = 100_000; var sites = new Dictionary<string, Point>();
        foreach (var boss in SagaCatalog.Bosses)
        {
            m.Saga.Arc = null; m.BeginArc(boss.Id, m.State.Day, new DayReport()); m.Saga.Arc!.LairFrom = m.State.Day; string place = Lair.PlaceOf(boss.Id); var (ex, ey) = Doors[place]; foreach (int w in this.Go(place, ex, ey)) yield return w; for (int i = 0; i < 60 && Peek(this.Lair, "site") is null; i++) yield return 2;
            if (Peek(this.Lair, "site") is not Point at) { Check($"seal {boss.Id}", false, place); continue; } sites[place] = at; Check($"seal {boss.Id}", place == boss.Lair && this.Lair.Ground.Room(at, 4, 3) > .7f, $"{place} {at.X},{at.Y}, room {this.Lair.Ground.Room(at, 4, 3):P0}"); Game1.player.Position = new Vector2(at.X * 64, at.Y * 64 + 190); yield return 80; this.shot = $"y-{boss.Id}"; yield return 4;
            // Whichever entrance you come from, the seal must lie in the same spot.
            var spots = new Dictionary<Point, List<string>>(); var find = typeof(Lair).GetMethod("FindSite", Any)!; foreach (var other in Game1.locations) foreach (var gate in other.warps.Where(g => g.TargetName == place)) { var found = (Point?)find.Invoke(null, new object[] { Game1.currentLocation, new Point(gate.TargetX, gate.TargetY) }) ?? new Point(-1, -1); if (!spots.TryGetValue(found, out var from)) spots[found] = from = new(); from.Add($"{other.Name}>{gate.TargetX},{gate.TargetY}"); }
            Check($"the same spot from all entrances: {place}", spots.Count == 1, string.Join("; ", spots.Select(x => $"{x.Key.X},{x.Key.Y}: {string.Join(" ", x.Value.Distinct().Take(4))}")));
        }
        var near = sites.Keys.ToDictionary(k => k, _ => new Dictionary<int, HashSet<string>>()); int routes = 0, unknown = 0;
        foreach (var npc in Utility.getAllVillagers().ToList())
        {
            if (npc.getMasterScheduleRawData() is not { } raw) continue;
            foreach (var (key, text) in raw.Where(r => !r.Key.EndsWith("_Replacement")).ToList())
            {
                Dictionary<int, StardewValley.Pathfinding.SchedulePathDescription> plan; try { plan = npc.parseMasterSchedule(key, text); } catch { continue; } if (plan is null) continue; string? from = npc.DefaultMap;
                foreach (var (_, step) in plan.OrderBy(x => x.Key))
                {
                    var parts = new List<List<Point>>(); Point? last = null; foreach (var p in step.route ?? new()) { if (last is not { } l || Math.Abs(l.X - p.X) + Math.Abs(l.Y - p.Y) > 1) parts.Add(new()); parts[^1].Add(p); last = p; }
                    string to = step.targetLocationName; var names = from == to ? new[] { to } : StardewValley.Pathfinding.WarpPathfindingCache.GetLocationRoute(from, to, npc.Gender); from = to; routes++;
                    if (names is null || names.Length != parts.Count) { if (parts.Count == 0) continue; unknown++; names = Enumerable.Repeat("?", parts.Count - 1).Append(to).ToArray(); }
                    for (int i = 0; i < parts.Count; i++) if (sites.TryGetValue(names[i], out var at)) foreach (var p in parts[i]) { int far = Math.Max(Math.Abs(p.X - at.X), Math.Abs(p.Y - at.Y)); if (far > 8) continue; if (!near[names[i]].TryGetValue(far, out var who)) near[names[i]][far] = who = new(); who.Add(npc.Name); }
                }
            }
            yield return 1;
        }
        Say($"     roads {routes}, without an exact route {unknown}"); foreach (var (place, rings) in near) Check($"villagers' paths missed: {place}", rings.Keys.All(k => k > 2), string.Join("; ", rings.OrderBy(r => r.Key).Take(3).Select(r => $"{r.Key} tiles {string.Join(",", r.Value.Take(5))}")));
    }
}
