// Fights with several players: CoopMirror is the boss snapshot in one game; the Host…+Guest… pairs are each boss in full, joining mid-fight, passing out, quitting the game, night.
// Both games of a pair write down where they saw the boss and how; at the end the host compares the records by wall clock.
using System; using System.Collections; using System.Collections.Generic; using System.Globalization; using System.IO; using System.Linq;
using Microsoft.Xna.Framework; using StardewValley; using StardewValley.Menus; using StardewValley.Monsters; using StardewValley.Tools;
using ValleyExchange.Core; using ValleyExchange.Net; using ValleyExchange.Saga;
namespace ExchangeHarness;

public sealed partial class ModEntry
{
    static readonly Dictionary<string, (Season Season, int Hour)> When = new() { ["kvashnya"] = (Season.Spring, 1200), ["gorislav"] = (Season.Summer, 1000), ["mytar"] = (Season.Fall, 1900), ["stuzha"] = (Season.Winter, 1400), ["zlatozub"] = (Season.Fall, 1900) };

    // ───── Snapshot in one game ─────

    IEnumerable<int> CoopMirror()
    {
        foreach (int w in this.Start()) yield return w; this.Hero("(W)3", 5, 130); var m = this.Ex.Market; var p = Game1.player;
        foreach (string id in When.Keys)
        {
            this.tick = 100; m.Saga.Arc = null; m.Saga.Seals.Clear(); foreach (int w in this.ToLair(id, When[id].Season, When[id].Hour)) yield return w; var boss = this.Lair.Boss!; var type = boss.GetType();
            var echo = (Boss)Activator.CreateInstance(type, true)!; echo.Adopt(this.market.Saga!); echo.currentLocation = boss.currentLocation; var write = this.Lair.Glass(); var read = this.Lair.Glass(); int frame = 0, most = 0, n = 0, wrong = 0; long sum = 0; double apart = 0, worst = 0, ms = 0; string first = "", odd = ""; bool ready = false; float step = 1 / 60f; int cut = 0;
            while (this.Lair.Active && !boss.Dead && boss.Clock < 52)
            {
                if (Game1.activeClickableMenu is DialogueBox) { yield return 20; foreach (int w in this.Answer("fight")) yield return w; continue; }
                for (int k = 0; k < 4 && this.Lair.Active && !boss.Dead && Game1.activeClickableMenu is null; k++)
                {
                    if (k > 0) boss.update(Game1.currentGameTime, Game1.currentLocation); this.BotStep(boss, step); float dt = boss.Clock - echo.Clock;
                    if (ready && dt > 0) { var keep = (p.Position, p.health, p.Money, p.temporarilyInvincible, p.temporaryInvincibilityTimer); p.temporarilyInvincible = true; try { echo.Tick(dt); } catch (Exception x) when (odd == "") { odd = x.ToString(); } (p.Position, p.health, p.Money, p.temporarilyInvincible, p.temporaryInvincibilityTimer) = keep; }
                    if (frame++ % 8 != 0) continue; var watch = System.Diagnostics.Stopwatch.StartNew(); var data = write.Write(boss); if (ready) { double d = Vector2.Distance(boss.GetBoundingBox().Center.ToVector2(), echo.GetBoundingBox().Center.ToVector2()); apart += d; worst = Math.Max(worst, d); }
                    read.Read(data, echo); echo.Mended(!ready); ms += watch.Elapsed.TotalMilliseconds; ready = true; var again = read.Write(echo); n++; sum += data.Length; most = Math.Max(most, data.Length); if (!data.AsSpan().SequenceEqual(again) && !(TryPeek(boss, "pillars") is IEnumerable ice && ice.Cast<NPC>().Any(x => !boss.currentLocation.characters.Contains(x))) /* a pillar smashed this very frame: the follower drops it at once */) { wrong++; if (first == "") first = $"на {boss.Clock:0.0} с: {data.Length} и {again.Length}, разница с {Enumerable.Range(0, Math.Min(data.Length, again.Length)).FirstOrDefault(i => data[i] != again[i])}"; }
                }
                if (cut < 2 && boss.Clock > 16 + 18 * cut) { cut++; int want = (int)(boss.MaxHealth * (cut == 1 ? .64 : .32)); if (boss.Health > want) { boss.Health = want + 1; for (int i = 0; i < 200 && boss.Health > want; i++) { if (!boss.isInvincible()) boss.takeDamage(1, 0, 0, false, 0, p); yield return 1; } } } yield return 1;
            }
            Check($"{id}: the snapshot round-trips byte for byte", n > 100 && wrong == 0, $"snapshots {n}, mismatched {wrong} {first}"); Check($"{id}: the follower runs without errors", odd == "", odd); Check($"{id}: the follower stays close between snapshots", apart / Math.Max(1, n) <= 40, $"on average {apart / Math.Max(1, n):0.0}, worst {worst:0}"); Say($"     {id}: {boss.Clock:0} s of fight, phase {boss.Phase}, snapshot {sum / Math.Max(1, n)} bytes on average, {most} max, {ms / Math.Max(1, n):0.00} ms; team tricks {string.Join(" ", (HashSet<string>?)TryPeek(boss, "Shown") ?? new())}");
            this.Lair.Clear(); m.Saga.Arc = null; yield return 40; Check($"{id}: clean", Clean(out string left), left);
        }
    }
    static object? TryPeek(object o, string name) { try { return Peek(o, name); } catch { return null; } }

    // ───── Shared fight ─────

    /// Watchdog: if the game goes silent, it writes whether the game is busy computing or the system is holding it, and where it stopped. Without it you can't tell a hang from an overloaded machine.
    static long beatAt; static volatile string spot = ""; static void Here(System.Reflection.MethodBase __originalMethod) => spot = __originalMethod.DeclaringType!.Name + "." + __originalMethod.Name; static void Gone(System.Reflection.MethodBase __originalMethod) => spot = "после " + __originalMethod.DeclaringType!.Name + "." + __originalMethod.Name;
    void Guard()
    {
        beatAt = Environment.TickCount64; this.Helper.Events.GameLoop.UpdateTicked += (_, _) => beatAt = Environment.TickCount64; var h = new HarmonyLib.Harmony("harness.guard"); HarmonyLib.HarmonyMethod Own(string n) => new(typeof(ModEntry).GetMethod(n, Any)); foreach (var (type, name) in new[] { (typeof(Lair), "Update"), (typeof(Lair), "DrawHud"), (typeof(Lair), "Follow"), (typeof(Lair), "Lay"), (typeof(Boss), "Tick"), (typeof(Boss), "draw"), (typeof(Mirror), "Read"), (typeof(Mirror), "Write"), (typeof(ModEntry), "BotStep"), (typeof(ModEntry), "Mate") }) if (type.GetMethods(Any).FirstOrDefault(m => m.Name == name && !m.IsAbstract && m.DeclaringType == type) is { } m) h.Patch(m, Own("Here"), Own("Gone"));
        var me = System.Diagnostics.Process.GetCurrentProcess(); new System.Threading.Thread(() =>
        {
            while (true)
            {
                System.Threading.Thread.Sleep(250); long quiet = Environment.TickCount64 - beatAt; if (quiet < 2500) continue; me.Refresh(); var cpu = me.TotalProcessorTime; int gc = GC.CollectionCount(2); long wall = Environment.TickCount64; try { System.Diagnostics.Process.Start("/usr/bin/sample", $"{Environment.ProcessId} 1 -file {Path.Combine(Out, $"stall-{Part}-{wall}.txt")}")?.WaitForExit(8000); } catch { }
                System.Threading.Thread.Sleep(1000); me.Refresh(); Say($"     !! game silent for {quiet / 1000.0:0.0} s, at '{spot}', over {(Environment.TickCount64 - wall) / 1000.0:0.0} s it used {(me.TotalProcessorTime - cpu).TotalSeconds:0.0} s of CPU, garbage collections {GC.CollectionCount(2) - gc}, memory {GC.GetTotalMemory(false) >> 20} MB"); while (Environment.TickCount64 - beatAt > 2500) System.Threading.Thread.Sleep(100); Say("     !! game is back");
            }
        }) { IsBackground = true }.Start();
    }

    /// The lair's songs: the town has its own music, and it's none of our business.
    static HashSet<string> Songs => ((IDictionary)typeof(Lair).GetField("Moods", Any)!.GetValue(null)!).Values.Cast<object>().Select(v => (string)Peek(v, "Item1")!).ToHashSet();
    static bool Marked(string name) => File.Exists(Mark(name));
    static bool Leads => Game1.IsMasterGame;
    static string Side => Leads ? "host" : "guest";
    readonly List<string> trace = new(); readonly HashSet<string> snapped = new(); readonly Queue<(float At, string Name)> film = new(); readonly HashSet<int> stages = new(); float played, hurtBy; int life; string cageInfo = ""; Boss.Plight? woe;
    float Wall(ref long was) { long now = DateTime.UtcNow.Ticks; float dt = was == 0 ? 0 : (now - was) / 1e7f; was = now; return Math.Min(.1f, dt); }

    void Film(string name, float after = 0) { if (this.snapped.Add(name)) this.film.Enqueue((this.played + after, name)); }
    void Record(Boss b) { var c = b.GetBoundingBox().Center; this.trace.Add(string.Create(CultureInfo.InvariantCulture, $"{DateTime.UtcNow.Ticks / 10000} {b.Clock:0.000} {c.X} {c.Y} {b.Phase} {b.Health} {b.MaxHealth}")); }

    void Step(Vector2 goal, float dt)
    {
        var p = Game1.player; var at = p.getStandingPosition(); if (Vector2.Distance(goal, at) < 6 || p.hasBuff("19")) return; var dir = Vector2.Normalize(goal - at) * 330 * dt;
        // Goes around bushes on one side until it gets stuck: otherwise it would be stamping in place.
        for (int i = 0; i < 9; i++) { float a = i * .35f * this.side; var part = new Vector2(dir.X * MathF.Cos(a) - dir.Y * MathF.Sin(a), dir.X * MathF.Sin(a) + dir.Y * MathF.Cos(a)); if (this.Lair.Ground.Free(at + part)) { p.Position += part; return; } } this.side = -this.side;
    }
    int side = 1;
    /// Bot in a shared fight: rescues if told to, otherwise watches the trouble and does nothing.
    void Mate(Boss boss, float dt, bool save)
    {
        var p = Game1.player; var at = p.getStandingPosition(); if (p.health < p.maxHealth * .3) { p.health = p.maxHealth; this.heals++; } if (boss.Trouble is not { Stage: 2 } t || t.All) { this.BotStep(boss, dt); return; }
        this.swing -= dt; var cage = p.currentLocation.characters.OfType<Cage>().FirstOrDefault(); if (cage != null) this.Film($"{boss.BossId}-{Side}-{(save ? "save" : "lost")}-cage", 1.2f); if (!save) return;
        if (t.Other != null) { if (t.Mine) { var from = (t.Who == p ? t.Other : t.Who).getStandingPosition(); var off = at - from; if (off == Vector2.Zero) off = new Vector2(1, 0); this.Step(at + Vector2.Normalize(off) * 200, dt); } return; }
        if (t.Refuge != Vector2.Zero) { if (t.Mine) this.Step(t.Refuge, dt); return; } if (t.Mine || cage is null) return;
        this.Step(cage.Foot + new Vector2(at.X < cage.Foot.X ? -80 : 80, 0), dt); if (this.swing > 0 || p.CurrentTool is not MeleeWeapon w) return; var hit = p.GetBoundingBox(); hit.Inflate(44, 44); if (!cage.GetBoundingBox().Intersects(hit)) return; this.swing = .5f; bool landed = p.currentLocation.damageMonster(hit, w.minDamage.Value, w.maxDamage.Value, false, 1, 0, 0, 0, true, p); this.cageInfo = $"удар по кому: {landed}, осталось {cage.Health}"; if (!Leads) Say("     " + this.cageInfo);
    }
    /// Fights until told to stop; answers the Treasurer, records the boss's trail and takes screenshots of new trouble stages.
    IEnumerable<int> Join(string mode, Func<bool> stop, float limit, string gold = "stay")
    {
        long was = 0; float from = this.played; while (this.played - from < limit && !stop())
        {
            float dt = this.Wall(ref was); this.played += dt; this.tick = 100; if (this.film.TryPeek(out var next) && next.At <= this.played) { this.film.Dequeue(); this.shot = next.Name; yield return 24; was = 0; } // Under load the window is redrawn rarely: we wait so the frame is fresh.
            if (this.Lair.Boss is { Ready: true } b && this.Lair.Active)
            {
                this.Record(b); if (b.Trouble is { } t) { this.woe = t; if (this.stages.Add(t.Stage)) { if (t.Stage == 4) this.hurtBy = this.life - Game1.player.health; this.Film($"{b.BossId}-{Side}-{mode}-{t.Stage}", t.Stage is 1 or 2 ? .8f : .25f); } }
                this.life = Game1.player.health;
                // We step away so the ice block or dough lump goes off screen: the pointer must be fully visible.
                if (mode == "lost" && b.Trouble is { Stage: 2, All: false, Mine: false, Other: null, Age: > 2 } gone && gone.Refuge == Vector2.Zero && this.snapped.Add("far")) { var home = Game1.player.Position; Game1.player.Position = home + new Vector2(home.X > 1500 ? -1100 : 1100, 0); yield return 20; this.shot = $"{b.BossId}-{Side}-far"; yield return 24; Game1.player.Position = home; was = 0; }
                if (Game1.activeClickableMenu is DialogueBox box && box.responses is { Length: > 0 } options) { if (this.snapped.Add(mode + options[0].responseKey)) { for (int i = 0; i < 60 && box.transitioning; i++) yield return 1; box.finishTyping(); this.shot = $"{b.BossId}-{Side}-{mode}-talk-{options[0].responseKey}"; yield return 45; } else yield return 20; if (Game1.activeClickableMenu == box) foreach (int w in this.Answer(options.Any(o => o.responseKey == "take") ? gold : "fight")) yield return w; was = 0; continue; }
                if (!b.Dead && Game1.activeClickableMenu is null && !Game1.fadeToBlack) this.Mate(b, dt, mode != "lost");
            }
            yield return 1;
        }
    }
    static void Wound(Boss b, double share) { int want = (int)(b.MaxHealth * share); if (b.Health > want) b.Health = want; }
    int Dealt(Farmer who) { foreach (DictionaryEntry e in (IDictionary)Peek(this.Lair, "folk")!) if ((long)e.Key == who.UniqueMultiplayerID) return (int)Peek(e.Value!, "Dealt")!; return -1; }
    static Farmer Pal => Game1.getOnlineFarmers().First(f => f != Game1.player);

    /// <param name="calendar">Change the season to suit the boss. Not before a night: in the morning the market would count 28 extra days and close the chapter.</param>
    void Prepare(string id, bool calendar = true)
    {
        var m = this.Ex.Market; Game1.stats.DaysPlayed = 60; if (calendar) { Game1.season = When[id].Season; Game1.setGraphicsForSeason(); } Game1.timeOfDay = When[id].Hour; Game1.player.Money = 50_000; m.Wallet = 50_000; m.State.Player.RevenueTotal = 100_000; m.Saga.Arc = null; m.BeginArc(id, m.State.Day, new DayReport()); var arc = m.Saga.Arc!; arc.LairFrom = m.State.Day; arc.Demand = 200_000;
    }
    /// Where the lair is: the host's sign tells the guest.
    string Where(string id) => TryPeek(this.Lair, "Posted") is { } sign ? (string)Peek(sign, "Place")! : "";
    /// Like Go, but works for a guest too: while the new location travels to them over the network, they have no location at all.
    IEnumerable<int> Trek(string place, int x, int y) { Game1.warpFarmer(place, x, y, 2); foreach (int w in this.Until(() => { if (Game1.CurrentEvent is { skippable: true, skipped: false } scene && !Game1.fadeToBlack) scene.skipEvent(); return Game1.currentLocation?.Name == place && !Game1.fadeToBlack && !Game1.eventUp && Game1.player.currentLocation == Game1.currentLocation; }, 40)) yield return w; yield return 30; }
    IEnumerable<int> Arrive(string id, bool starts)
    {
        foreach (int w in this.Until(() => this.Where(id) != "", 10)) yield return w; string place = this.Where(id); var (x, y) = Doors[place]; foreach (int w in this.Trek(place, x, y)) yield return w; for (int i = 0; i < 100 && Peek(this.Lair, "site") is null; i++) yield return 5; var site = (Point?)Peek(this.Lair, "site"); Check("the seal is visible", site != null, $"{place} {site}"); if (site is not { } at) throw new Exception("печати нет");
        Game1.player.Position = new Vector2(at.X * 64 + (starts ? 0 : 128), at.Y * 64 + 130); yield return 60; this.shot = $"{id}-{Side}-seal"; yield return 30; Tell(Side + "-there"); foreach (int w in this.Hear((Leads ? "guest" : "host") + "-there")) yield return w;
        if (starts) foreach (int w in this.Enter()) yield return w; for (int i = 0; i < 300 && !(this.Lair.Active && this.Lair.Boss!.Ready); i++) yield return 2; Check("the fight started", this.Lair.Active && this.Lair.Boss!.Ready && this.Lair.Boss!.BossId == id); yield return 60; this.shot = $"{id}-{Side}-start"; yield return 30;
    }

    /// The whole fight as a pair: both hitting, rescue, punishment, victory.
    IEnumerable<int> HostDuo(string id, bool starts)
    {
        foreach (int w in this.Hosting(1, true)) yield return w; this.tick = 100; this.Guard(); foreach (int w in this.Wait("guest-ready")) yield return w; this.Hero("(W)3", 5, 130); this.Prepare(id); Tell("arc"); foreach (int w in this.Arrive(id, starts)) yield return w; var boss = this.Lair.Boss!; bool gold = id == "zlatozub"; int xp = Game1.player.experiencePoints[4], alone = Lair.Strength(Game1.player, this.Ex.Market.BossPower, id).Health; boss.Calm = 999;
        Check("health is scaled for two", Math.Abs(boss.MaxHealth / (double)alone - 1.7) < .06, $"{boss.MaxHealth} vs {alone} for one");
        foreach (int w in this.Join("fight", () => boss.Clock > 20 && this.Dealt(Pal) > 0 && this.Dealt(Game1.player) > 0, 45)) yield return w; Check("both players hit", this.Dealt(Pal) > 0 && this.Dealt(Game1.player) > 0, $"host {this.Dealt(Game1.player)}, guest {this.Dealt(Pal)}");
        Wound(boss, .62); this.stages.Clear(); boss.Calm = 1; Tell("save"); foreach (int w in this.Join("save", () => this.stages.Contains(3) && boss.Trouble is null || this.stages.Contains(4), 60)) yield return w; Check("the team trick happened and the player was rescued", this.stages.SetEquals(new[] { 1, 2, 3 }), string.Join(",", this.stages.OrderBy(x => x)) + (this.woe is { } a ? $" caught {(a.All ? "everyone" : a.Who.Name)}" : "") + " " + this.cageInfo); foreach (int w in this.Join("rest", () => boss.Trouble is null, 6)) yield return w;
        if (gold) { Wound(boss, .49); foreach (int w in this.Join("parley", () => boss.HealthShare <= .49f && ((HashSet<string>)Peek(boss, "Shown")!).Contains("parley") && !(bool)Peek(boss, "Aloof")!, 40)) yield return w; Check("the Treasurer bargained", ((HashSet<string>)Peek(boss, "Shown")!).Contains("parley") && !boss.Leaves); Wound(boss, .32); }
        int cash = Game1.player.Money, life = boss.Health; float before = boss.HealthShare; this.stages.Clear(); boss.Calm = 1; Tell("lost"); foreach (int w in this.Join("lost", () => { if (boss.Trouble is { Stage: 2 }) life = Math.Min(life, boss.Health); return this.stages.Contains(4) && boss.Trouble is null || this.stages.Contains(3); }, 60)) yield return w; Check("no rescue: punishment", this.stages.SetEquals(new[] { 1, 2, 4 }), string.Join(",", this.stages.OrderBy(x => x)) + (this.woe is { } z ? $" caught {(z.All ? z.Names : z.Who.Name)}, me -{(this.stages.Contains(4) ? this.hurtBy : 0)}" : ""));
        if (id == "kvashnya") Check("Mother Dough grew", boss.Health > life, $"{life} > {boss.Health}"); if (id == "mytar") { Check("the debt was collected", Game1.player.Money < cash, $"{cash} > {Game1.player.Money}"); var arc = this.Ex.Market.Saga.Arc!; Check("each company remembers its own fines", arc.Hoard.Gold > 0 && arc.Hoards.GetValueOrDefault(Pal.UniqueMultiplayerID)?.Gold > 0, $"{arc.Hoard.Gold} and {arc.Hoards.GetValueOrDefault(Pal.UniqueMultiplayerID)?.Gold}"); } if (gold) { Check("the guest is out of the count, the dragon is no weaker", !Peek2<List<Farmer>>("able").Contains(Pal) && Math.Abs(boss.MaxHealth / (double)alone - 1.7) < .06, $"{boss.MaxHealth}"); }
        Check("the punishment isn't lethal", Game1.player.health > 0); boss.Calm = 999; Tell("finish"); Wound(boss, .3); foreach (int w in this.Join("finish", () => boss.Dead, 14)) yield return w; Wound(boss, .02); foreach (int w in this.Join("finish", () => boss.Dead, 60)) yield return w; Check("defeated", boss.Dead); this.Film($"{id}-host-death", 1);
        var traffic = this.Lair.Traffic; Say($"     snapshots {traffic.Count} for {boss.Clock:0} s ({traffic.Count / boss.Clock:0.0} per second), {traffic.Bytes / Math.Max(1, traffic.Count)} bytes on average, {traffic.Most} max"); int bag = Game1.player.Items.Count(i => i != null);
        foreach (int w in this.Join("end", () => !this.Lair.Active, 15)) yield return w; Tell("host-over"); yield return 30; this.shot = $"{id}-host-prize"; yield return 30; Check("I got the loot", Game1.player.Items.Count(i => i != null) > bag, string.Join(", ", Game1.player.Items.Where(i => i != null).Select(i => $"{i.Name}×{i.Stack}"))); Check("XP", Game1.player.experiencePoints[4] > xp, $"+{Game1.player.experiencePoints[4] - xp}"); Check("the chapter is closed", this.Ex.Market.Saga.Arc is null); Check("clean", Clean(out string left), left);
        if (id == "kvashnya") { foreach (int w in this.Wait("guest-looted")) yield return w; this.Ex.Market.Board.Prizes[Pal.UniqueMultiplayerID] = new() { id }; Tell("owed"); }
        foreach (int w in this.Wait("guest-done")) yield return w; if (id == "kvashnya") Check("the debt in trophies is paid once", this.Ex.Market.Board.Prizes.Count == 0); this.Compare(gold);
    }
    T Peek2<T>(string name) => (T)Peek(this.Lair, name)!;
    void Compare(bool cut)
    {
        static List<double[]> Load(IEnumerable<string> lines) => lines.Select(l => l.Split(' ').Select(s => double.Parse(s, CultureInfo.InvariantCulture)).ToArray()).ToList(); var mine = Load(this.trace); var guest = Load(File.ReadAllLines(Mark("trace"))); double sum = 0, same = 0, most = 0; int n = 0, phase = 0, health = 0, j = 0, k = 0; var late = new List<double>();
        foreach (var g in guest) { while (j + 1 < mine.Count && mine[j + 1][0] <= g[0]) j++; if (Math.Abs(mine[j][0] - g[0]) > 60) continue; var h = mine[j]; double d = Math.Sqrt((h[2] - g[2]) * (h[2] - g[2]) + (h[3] - g[3]) * (h[3] - g[3])); sum += d; most = Math.Max(most, d); n++; late.Add(h[1] - g[1]); if (h[4] != g[4]) phase++; if (Math.Abs(h[5] - g[5]) > h[6] * .02) health++; while (k + 1 < mine.Count && mine[k + 1][1] <= g[1]) k++; same += Math.Sqrt((mine[k][2] - g[2]) * (mine[k][2] - g[2]) + (mine[k][3] - g[3]) * (mine[k][3] - g[3])); }
        late.Sort(); Check("both see the boss in the same place", n > 500 && sum / n <= 40, $"at the same instant {sum / Math.Max(1, n):0.0} px (worst {most:0}), by the fight clock {same / Math.Max(1, n):0.0}; frames {n}, guest lags by {(late.Count > 0 ? late[late.Count / 2] : 0):0.000} s"); Check("phase and health match", n > 0 && phase < n * .02 && health < n * .02, $"mismatched: phase {phase}, health {health} of {n}");
    }

    IEnumerable<int> GuestDuo(string id, bool starts)
    {
        var bad = new List<string>(); int laid = 0; Glasses = (glass, data, root) => { if (TryPeek(root, "pillars") is IEnumerable ice && ice.Cast<object?>().Any(x => x is null)) return; laid++; var again = glass.Write(root); /* the pillar travels over the game's network and may not have arrived yet*/ if (!data.AsSpan().SequenceEqual(again) && bad.Count < 3) bad.Add($"{((Boss)root).Clock:0.0} с: {data.Length} и {again.Length}"); }; new HarmonyLib.Harmony("harness.glass").Patch(typeof(Mirror).GetMethod("Read", Any), postfix: new HarmonyLib.HarmonyMethod(typeof(ModEntry).GetMethod(nameof(Glimpse), Any)));
        foreach (int w in this.Joining()) yield return w; foreach (int w in this.Until(() => this.Opened != null, 30)) yield return w; this.tick = 100; this.Hero("(W)3", 5, 130); this.Guard(); Tell("guest-ready"); foreach (int w in this.Wait("arc")) yield return w; foreach (int w in this.Until(() => this.Ex.Market.Saga.Arc?.Boss == id, 20)) yield return w; Check("the guest shares the host's market", this.Ex.Market.Saga.Arc?.Boss == id); bool gold = id == "zlatozub"; foreach (int w in this.Arrive(id, starts)) yield return w; int xp = Game1.player.experiencePoints[4], bag = Game1.player.Items.Count(i => i != null); var boss = this.Lair.Boss!; string den = Game1.currentLocation!.Name;
        foreach (int w in this.Join("fight", () => Marked("save"), 60)) yield return w; this.stages.Clear(); foreach (int w in this.Join("save", () => Marked("lost"), 110)) yield return w; Check("the guest saw the catch and the rescue", this.stages.IsSupersetOf(new[] { 1, 2, 3 }) && !this.stages.Contains(4), string.Join(",", this.stages.OrderBy(x => x)));
        if (id == "kvashnya") { int? paid = -1; bool told = false; this.Ex.Do<int?>(nameof(Market.Chip), x => { paid = x; told = true; }, 10); foreach (int w in this.Until(() => told, 8)) yield return w; Check("no buying peace while the others fight", told && paid is null && this.Ex.Market.Saga.Arc is { Demand: > 0 } now && now.Chips.Count == 0, $"{told} {paid} {this.Ex.Market.Saga.Arc?.Demand}"); }
        this.stages.Clear(); int cash = Game1.player.Money; foreach (int w in this.Join("lost", () => Marked("finish") || gold && Game1.currentLocation != boss.currentLocation, 70, "take")) yield return w;
        if (gold)
        {
            for (int i = 0; i < 300 && (Game1.fadeToBlack || this.Lair.Active || Game1.currentLocation?.Name == den); i++) yield return 2; Check("took the gold and left", Game1.player.Money == cash + 6000 && !this.Lair.Active && Game1.currentLocation?.Name != den, $"{cash} > {Game1.player.Money}, {Game1.currentLocation?.Name}"); yield return 60; this.shot = $"{id}-guest-out"; yield return 30;
            var (x, y) = Doors[den]; foreach (int w in this.Trek(den, x, y)) yield return w; for (int i = 0; i < 400 && (Game1.fadeToBlack || Game1.currentLocation?.Name == den); i++) yield return 2; Check("no way back", Game1.currentLocation?.Name != den, $"{Game1.currentLocation?.Name}"); foreach (int w in this.Wait("host-over")) yield return w;
        }
        else
        {
            Check("the guest saw the punishment", this.stages.IsSupersetOf(new[] { 1, 2, 4 }), string.Join(",", this.stages.OrderBy(x => x)) + $" me -{(this.stages.Contains(4) ? this.hurtBy : 0)}, alive: {Game1.player.health}"); if (id == "mytar") Check("the debt was collected from the guest too", Game1.player.Money < cash, $"{cash} > {Game1.player.Money}");
            foreach (int w in this.Join("finish", () => boss.Dead || !this.Lair.Active, 100)) yield return w; Check("the guest sees the death", boss.Dead); this.Film($"{id}-guest-death", 1); foreach (int w in this.Join("end", () => !this.Lair.Active, 15)) yield return w; yield return 60; this.shot = $"{id}-guest-prize"; yield return 30;
            Check("the boss is gone", !Game1.currentLocation.characters.OfType<Boss>().Any() && !this.Lair.Active); Check("the guest got the loot", Game1.player.Items.Count(i => i != null) > bag, string.Join(", ", Game1.player.Items.Where(i => i != null).Select(i => $"{i.Name}×{i.Stack}"))); Check("the guest got XP", Game1.player.experiencePoints[4] > xp, $"+{Game1.player.experiencePoints[4] - xp}");
            if (id == "kvashnya") { int Pile() => Game1.player.Items.Where(i => i != null).Sum(i => i.Stack); int had = Pile(); Tell("guest-looted"); foreach (int w in this.Wait("owed")) yield return w; typeof(Lair).GetField("sign", Any)!.SetValue(this.Lair, null); foreach (int w in this.Until(() => Pile() > had, 12)) yield return w; Check("trophies wait for whoever dropped out", Pile() > had, $"{had} > {Pile()}"); }
        }
        Check("the guest's side is clean", Clean(out string left) || left.StartsWith("music: ") && !Songs.Contains(left[7..]), left); Check("every snapshot applied byte for byte", laid > 100 && bad.Count == 0, $"snapshots {laid} {string.Join("; ", bad)}"); foreach (int w in this.Until(() => this.Ex.Market.Saga.Arc is null, 10)) yield return w; Check("the guest's market knows the chapter is over", this.Ex.Market.Saga.Arc is null && this.Ex.Market.Saga.Seals.Contains(id) == (id != "zlatozub"), string.Join(",", this.Ex.Market.Saga.Seals)); File.WriteAllLines(Mark("trace"), this.trace); Tell("guest-done"); yield return 60;
    }
    static Action<Mirror, byte[], object>? Glasses; static void Glimpse(Mirror __instance, byte[] data, object root) => Glasses?.Invoke(__instance, data, root);

    IEnumerable<int> HostDough() => this.HostDuo("kvashnya", false); IEnumerable<int> GuestDough() => this.GuestDuo("kvashnya", true);
    IEnumerable<int> HostEmber() => this.HostDuo("gorislav", true); IEnumerable<int> GuestEmber() => this.GuestDuo("gorislav", false);
    IEnumerable<int> HostChain() => this.HostDuo("mytar", true); IEnumerable<int> GuestChain() => this.GuestDuo("mytar", false);
    IEnumerable<int> HostIce() => this.HostDuo("stuzha", false); IEnumerable<int> GuestIce() => this.GuestDuo("stuzha", true);
    IEnumerable<int> HostGold() => this.HostDuo("zlatozub", true); IEnumerable<int> GuestGold() => this.GuestDuo("zlatozub", false);

    // ───── Edge cases ─────

    double Alone(string id) => Lair.Strength(Game1.player, this.Ex.Market.BossPower, id).Health;
    IEnumerable<int> Until(Func<bool> done, float seconds) { long was = 0; for (float t = 0; t < seconds && !done(); t += this.Wall(ref was)) { this.tick = 100; yield return 1; } }

    /// The host fights alone; a guest joins mid-fight, falls, comes back, quits the game. At the end the host turns fights off.
    IEnumerable<int> HostEdge()
    {
        const string id = "stuzha"; foreach (int w in this.Hosting(1, true)) yield return w; this.tick = 100; this.Guard(); foreach (int w in this.Wait("guest-ready")) yield return w; this.Hero("(W)3", 5, 130); this.Prepare(id); var (x, y) = Doors[Lair.PlaceOf(id)]; foreach (int w in this.Trek(Lair.PlaceOf(id), x, y)) yield return w; foreach (int w in this.Until(() => Peek(this.Lair, "site") != null, 5)) yield return w; foreach (int w in this.Enter()) yield return w;
        var boss = this.Lair.Boss!; boss.Calm = 999; Check("alone: health is scaled for one", boss.MaxHealth == (int)this.Alone(id), $"{boss.MaxHealth}"); foreach (int w in this.Join("alone", () => boss.Clock > 10, 20)) yield return w; Wound(boss, .6); foreach (int w in this.Join("alone", () => boss.Clock > 14, 10)) yield return w; float share = boss.HealthShare; Tell("join"); foreach (int w in this.Until(() => boss.MaxHealth > this.Alone(id) * 1.5, 40)) yield return w;
        Check("a second player joined: more health, same share", Math.Abs(boss.MaxHealth / this.Alone(id) - 1.7) < .06 && Math.Abs(boss.HealthShare - share) < .02, $"{boss.MaxHealth}, {share:P0} > {boss.HealthShare:P0}"); foreach (int w in this.Wait("guest-in")) yield return w; foreach (int w in this.Join("two", () => Marked("guest-fell"), 40)) yield return w; share = boss.HealthShare;
        foreach (int w in this.Join("fell", () => boss.MaxHealth < this.Alone(id) * 1.1, 25)) yield return w; yield return 10; Check("the guest fell: the fight goes on for one", this.Lair.Active && !boss.Dead && Math.Abs(boss.MaxHealth - this.Alone(id)) < 2 && boss.Prey == Game1.player, $"{boss.MaxHealth}, target {boss.Prey.Name}"); foreach (int w in this.Join("fell", () => Marked("guest-back"), 60)) yield return w; Check("the guest is back", boss.MaxHealth > this.Alone(id) * 1.5 && this.Lair.Able.Count == 2, $"{boss.MaxHealth}");
        boss.Calm = 1; this.stages.Clear(); foreach (int w in this.Join("lost", () => this.stages.Contains(2), 20)) yield return w; Tell("quit"); foreach (int w in this.Join("lost", () => Game1.otherFarmers.Count == 0, 40)) yield return w; foreach (int w in this.Join("quit", () => false, 4)) yield return w; Check("the guest quit the game: the fight goes on", this.Lair.Active && !boss.Dead && boss.Trouble is null && this.Lair.Able.Count == 1 && !Game1.currentLocation.characters.OfType<Cage>().Any(), $"online {Game1.getOnlineFarmers().Count}, trouble {boss.Trouble?.Stage}"); float clock = boss.Clock; foreach (int w in this.Join("quit", () => false, 3)) yield return w; Check("the boss lives on", boss.Clock > clock + 2);
        share = boss.HealthShare; this.market.Config.BossFights = false; yield return 60; Check("fights turned off: clean, wounds saved", !this.Lair.Active && Clean(out string left) && Math.Abs(this.Ex.Market.Saga.Arc!.Health - share) < .03, Clean(out left) ? $"{this.Ex.Market.Saga.Arc!.Health:P0}" : left);
    }
    IEnumerable<int> GuestEdge()
    {
        const string id = "stuzha"; foreach (int w in this.Joining()) yield return w; foreach (int w in this.Until(() => this.Opened != null, 30)) yield return w; this.tick = 100; this.Guard(); this.Hero("(W)3", 5, 130); Tell("guest-ready"); foreach (int w in this.Wait("join")) yield return w; foreach (int w in this.Until(() => this.Where(id) != "", 10)) yield return w; string place = this.Where(id); var (x, y) = Doors[place]; foreach (int w in this.Trek(place, x, y)) yield return w; foreach (int w in this.Until(() => this.Lair.Active && this.Lair.Boss!.Ready, 6)) yield return w;
        var boss = this.Lair.Boss!; Check("joined mid-fight: sees everything at once", this.Lair.Active && boss.Ready && boss.Clock > 10 && boss.Phase == 1, $"clock {boss.Clock:0.0}, phase {boss.Phase}"); yield return 30; this.shot = "edge-guest-joined"; yield return 30; Tell("guest-in"); foreach (int w in this.Join("two", () => false, 8)) yield return w;
        Game1.player.health = 0; Tell("guest-fell"); foreach (int w in this.Until(() => Game1.currentLocation?.Name == "Hospital" && !Game1.fadeToBlack, 40)) yield return w; Check("passed out: everything went out for the guest", !this.Lair.Active && Clean(out string left), Clean(out left) ? $"{Game1.currentLocation?.Name}" : left); foreach (int w in this.Calm2()) yield return w; this.Hero("(W)3", 5, 130); foreach (int w in this.Trek(place, x, y)) yield return w; foreach (int w in this.Until(() => this.Lair.Active && this.Lair.Boss!.Ready, 6)) yield return w;
        Check("came back to the same fight", this.Lair.Active && this.Lair.Boss!.Clock > boss.Clock, $"{(this.Lair.Active ? this.Lair.Boss!.Clock : 0):0}"); Tell("guest-back"); foreach (int w in this.Join("lost", () => Marked("quit"), 40)) yield return w; Game1.ExitToTitle(); foreach (int w in this.Until(() => Game1.activeClickableMenu is TitleMenu && !Context2, 30)) yield return w; Check("quit to the menu", Game1.activeClickableMenu is TitleMenu); yield return 60;
    }
    static bool Context2 => StardewModdingAPI.Context.IsWorldReady;
    IEnumerable<int> Calm2() { foreach (int w in this.Until(() => { if (Game1.CurrentEvent is { } e && !Game1.fadeToBlack) { e.skippable = true; if (!e.skipped) e.skipEvent(); } else if (Game1.activeClickableMenu is DialogueBox or LetterViewerMenu) Game1.exitActiveMenu(); return StardewModdingAPI.Context.IsPlayerFree; }, 25)) yield return w; }

    /// The host is on the farm, the guest fights alone: leaving, night mid-fight, victory.
    IEnumerable<int> HostAway()
    {
        const string id = "gorislav"; foreach (int w in this.Hosting(1, true)) yield return w; this.tick = 100; this.Guard(); new HarmonyLib.Harmony("harness.night").Patch(typeof(Utility).GetMethod("pickFarmEvent", Any), postfix: new HarmonyLib.HarmonyMethod(typeof(ModEntry).GetMethod("NoNightEvent", Any))); foreach (int w in this.Wait("guest-ready")) yield return w; this.Hero("(W)3", 5, 130); this.Prepare(id, false); var m = this.Ex.Market; Game1.player.eventsSeen.Add("65"); /* the scene with Demetrius about the cave*/ foreach (int w in this.Trek("Farm", 64, 18)) yield return w; int bag = Game1.player.Items.Count(i => i != null); Tell("arc");
        foreach (int w in this.Until(() => this.Lair.Active, 60)) yield return w; var boss = this.Lair.Boss!; var from = boss.GetBoundingBox().Center; int time = Game1.timeOfDay; foreach (int w in this.Until(() => Marked("guest-fought"), 40)) yield return w; Check("host outside the lair: the fight goes on", this.Lair.Active && boss.Clock > 4 && boss.GetBoundingBox().Center != from && boss.Prey != Game1.player, $"clock {boss.Clock:0}, target {boss.Prey.Name}"); Check("the guest's hits count", this.Dealt(Pal) > 0, $"{this.Dealt(Pal)}"); Check("nothing on my screen", Clean2(out string left), left); this.shot = "away-host"; yield return 30; float share = boss.HealthShare;
        Tell("leave"); foreach (int w in this.Until(() => !this.Lair.Active, 30)) yield return w; Check("the guest left: wounds saved", !this.Lair.Active && Math.Abs(m.Saga.Arc!.Health - share) < .1, $"{share:P0} > {m.Saga.Arc!.Health:P0}"); foreach (int w in this.Until(() => this.Lair.Active, 60)) yield return w; Check("the guest is back, the boss is wounded", this.Lair.Active && this.Lair.Boss!.HealthShare < .995, $"{this.Lair.Boss?.HealthShare:P0}"); foreach (int w in this.Wait("guest-bed")) yield return w;
        int day = m.State.Day; LieDown(); foreach (int w in this.Morning(Game1.dayOfMonth)) yield return w; Check("night: the world is clean, the chapter is intact", !this.Lair.Active && Clean(out left) && m.Saga.Arc != null && m.State.Day != day, $"{left} day {day} > {m.State.Day}, chapter {m.Saga.Arc?.Boss}"); Game1.timeOfDay = 1000; foreach (int w in this.Trek("Farm", 64, 18)) yield return w; Tell("morning");
        foreach (int w in this.Until(() => this.Lair.Active, 60)) yield return w; boss = this.Lair.Boss!; foreach (int w in this.Until(() => boss.Clock > 6, 20)) yield return w; Wound(boss, .02); foreach (int w in this.Until(() => !this.Lair.Active, 60)) yield return w; Check("the guest won, the chapter is closed", boss.Dead && m.Saga.Seals.Contains(id) && m.Saga.Arc is null); Check("whoever didn't fight got no loot", Game1.player.Items.Count(i => i != null) == bag, $"{Game1.player.Items.Count(i => i != null)}"); foreach (int w in this.Wait("guest-done")) yield return w;
    }
    static bool Clean2(out string left) { var n = Game1.currentLightSources.Keys.Where(k => k.StartsWith("ValleyExchange")).ToList(); string song = Game1.getMusicTrackName(StardewValley.GameData.MusicContext.Event); if (song != "none") n.Add("music: " + song); left = string.Join(" ", n); return n.Count == 0; }
    /// Waits for the other game's sign without hitting the overall limit of 150 seconds: on a loaded machine the second game lags by minutes.
    IEnumerable<int> Wait(string name) { foreach (int w in this.Hear(name, 400)) { this.tick = 100; yield return w; } }
    static void LieDown() { Game1.player.isInBed.Value = true; typeof(GameLocation).GetMethod("startSleep", Any)!.Invoke(Game1.currentLocation, null); }
    /// The game picks the farm's night event by the day counter, and the test swapped it: then morning doesn't come until the event is watched to the end.
    static void NoNightEvent(ref StardewValley.Events.FarmEvent __result) { if (__result != null) File.AppendAllText(Path.Combine(Out, Part + ".log"), $"     ночное событие игры убрано: {__result.GetType().Name}\n"); __result = null!; }
    /// A night for two: both close their reports until each one's day begins. The date alone isn't enough: it changes before the game saves.
    IEnumerable<int> Morning(int date)
    {
        bool dawn = false; void Dawn(object? o, StardewModdingAPI.Events.DayStartedEventArgs e) => dawn = true; this.Helper.Events.GameLoop.DayStarted += Dawn; var fade = (StardewValley.BellsAndWhistles.ScreenFade)typeof(Game1).GetField("screenFade", Any)!.GetValue(null)!;
        foreach (int w in this.Until(() =>
        {
            if (Game1.dayOfMonth == date && Game1.newDay && !Game1.fadeToBlack) { Game1.nonWarpFade = true; fade.FadeScreenToBlack(0); } // The hero isn't in bed, and the game won't fade out by itself.
            if (Game1.activeClickableMenu is ShippingMenu ship) { if (ship.CanReceiveInput()) ship.receiveLeftClick(ship.okButton.bounds.Center.X, ship.okButton.bounds.Center.Y); } else if (Game1.activeClickableMenu is LevelUpMenu up) up.okButtonClicked(); else if (Game1.activeClickableMenu is LetterViewerMenu) Game1.exitActiveMenu(); else if (Game1.activeClickableMenu is DialogueBox box) { Say("     morning dialogue: " + box.getCurrentString()); box.closeDialogue(); }
            return dawn && StardewModdingAPI.Context.IsPlayerFree && !Game1.newDay;
        }, 200)) yield return w;
        this.Helper.Events.GameLoop.DayStarted -= Dawn; if (!dawn || !StardewModdingAPI.Context.IsPlayerFree) Say($"     morning didn't come: dawn {dawn}, can move {StardewModdingAPI.Context.CanPlayerMove}, scene {Game1.CurrentEvent?.id}, date {date} > {Game1.dayOfMonth}, menu {Game1.activeClickableMenu}, event {Game1.farmEvent}, night menus {string.Join(",", Game1.endOfNightMenus)}, newDay {Game1.newDay}, fading {Game1.fadeToBlack} {Game1.fadeToBlackAlpha:0.00}"); yield return 60;
    }
    IEnumerable<int> GuestAway()
    {
        const string id = "gorislav"; foreach (int w in this.Joining()) yield return w; foreach (int w in this.Until(() => this.Opened != null, 30)) yield return w; this.tick = 100; this.Guard(); this.Hero("(W)3", 5, 130); Tell("guest-ready"); foreach (int w in this.Wait("arc")) yield return w; foreach (int w in this.Until(() => this.Where(id) != "", 10)) yield return w; string place = this.Where(id); var (x, y) = Doors[place]; int xp = Game1.player.experiencePoints[4];
        IEnumerable<int> In() { foreach (int w in this.Trek(place, x, y)) yield return w; foreach (int w in this.Until(() => Peek(this.Lair, "site") != null, 8)) yield return w; foreach (int w in this.Enter()) yield return w; foreach (int w in this.Until(() => this.Lair.Active && this.Lair.Boss!.Ready, 8)) yield return w; Check("the guest started the fight on their own", this.Lair.Active); }
        foreach (int w in In()) yield return w; foreach (int w in this.Join("solo", () => this.blows > 2, 30)) yield return w; this.shot = "away-guest"; yield return 30; Tell("guest-fought"); foreach (int w in this.Join("solo", () => Marked("leave"), 20)) yield return w; foreach (int w in this.Trek("BusStop", 20, 12)) yield return w; Check("left: the guest's side is clean", !this.Lair.Active && Clean(out string left), Clean(out left) ? "" : left); yield return 60;
        foreach (int w in In()) yield return w; foreach (int w in this.Join("solo", () => false, 5)) yield return w; int day = Game1.dayOfMonth; LieDown(); Tell("guest-bed"); foreach (int w in this.Morning(day)) yield return w; Check("night for the guest: clean", Game1.dayOfMonth != day && !this.Lair.Active && Clean(out left), $"{Game1.dayOfMonth} {left}"); this.Hero("(W)3", 5, 130); foreach (int w in this.Wait("morning")) yield return w; foreach (int w in this.Until(() => this.Where(id) != "", 10)) yield return w; place = this.Where(id); (x, y) = Doors[place]; int bag = Game1.player.Items.Count(i => i != null); foreach (int w in In()) yield return w; var boss = this.Lair.Boss!;
        foreach (int w in this.Join("win", () => boss.Dead || !this.Lair.Active, 60)) yield return w; Check("the victory shows", boss.Dead); foreach (int w in this.Join("win", () => !this.Lair.Active, 15)) yield return w; yield return 60; Check("the guest got loot and XP", Game1.player.Items.Count(i => i != null) > bag && Game1.player.experiencePoints[4] > xp, $"+{Game1.player.experiencePoints[4] - xp}"); Check("clean", Clean(out left), left); Tell("guest-done"); yield return 60;
    }

    static bool Supplied() => Game1.player.Items.Any(i => i?.ItemId == "773") && Game1.player.Items.Any(i => i?.ItemId == "395") && Game1.player.Items.Any(i => i?.ItemId == "235");
    /// Three players: health for three, two in the chain, the third watching, loot for all.
    IEnumerable<int> HostTrio()
    {
        const string id = "mytar"; foreach (int w in this.Hosting(2, true)) yield return w; this.tick = 100; foreach (int w in this.Wait("a-ready")) yield return w; foreach (int w in this.Wait("b-ready")) yield return w; this.Hero("(W)3", 5, 130); this.Prepare(id); this.Ex.Market.Saga.Arc!.Edges.Add("elixirs"); Tell("arc"); var (x, y) = Doors[this.Where(id)]; foreach (int w in this.Trek(this.Where(id), x, y)) yield return w; foreach (int w in this.Until(() => Peek(this.Lair, "site") != null, 8)) yield return w; foreach (int w in this.Wait("a-there")) yield return w; foreach (int w in this.Wait("b-there")) yield return w; foreach (int w in this.Enter()) yield return w;
        var boss = this.Lair.Boss!; boss.Calm = 999; Check("the host got supplies", Supplied()); Check("health is scaled for three", Math.Abs(boss.MaxHealth / this.Alone(id) - 2.4) < .08, $"{boss.MaxHealth} vs {this.Alone(id)}"); bool All() => Game1.getOnlineFarmers().All(f => this.Dealt(f) > 0); foreach (int w in this.Join("trio", () => boss.Clock > 15 && All(), 45)) yield return w; Check("all three hit", All(), string.Join(", ", Game1.getOnlineFarmers().Select(f => $"{f.Name} {this.Dealt(f)}")));
        Wound(boss, .62); boss.Calm = 1; foreach (int w in this.Join("trio", () => this.stages.Contains(3) && boss.Trouble is null || this.stages.Contains(4), 60)) yield return w; Check("two broke the chain", this.stages.SetEquals(new[] { 1, 2, 3 }), $"{string.Join(",", this.stages.OrderBy(k => k))} {this.woe?.Who.Name} and {this.woe?.Other?.Name}"); boss.Calm = 999; Wound(boss, .02); int bag = Game1.player.Items.Count(i => i != null); foreach (int w in this.Join("trio", () => !this.Lair.Active, 70)) yield return w; Check("victory, I got the loot", boss.Dead && Game1.player.Items.Count(i => i != null) > bag);
        var t = this.Lair.Traffic; Say($"     snapshots {t.Count}, {t.Bytes / Math.Max(1, t.Count)} bytes on average, {t.Most} max"); foreach (int w in this.Wait("a-done")) yield return w; foreach (int w in this.Wait("b-done")) yield return w;
    }
    IEnumerable<int> Third(string me, string name)
    {
        const string id = "mytar"; if (me == "b") foreach (int w in this.Wait("a-ready")) yield return w; foreach (int w in this.Joining(name)) yield return w; foreach (int w in this.Until(() => this.Opened != null, 30)) yield return w; this.tick = 100; this.Hero("(W)3", 5, 130); Tell(me + "-ready"); foreach (int w in this.Wait("arc")) yield return w; foreach (int w in this.Until(() => this.Where(id) != "", 10)) yield return w; var (x, y) = Doors[this.Where(id)]; foreach (int w in this.Trek(this.Where(id), x, y)) yield return w; foreach (int w in this.Until(() => Peek(this.Lair, "site") != null, 8)) yield return w; var at = (Point)Peek(this.Lair, "site")!; Game1.player.Position = new Vector2(at.X * 64 + (me == "a" ? 128 : -128), at.Y * 64 + 130); Tell(me + "-there");
        foreach (int w in this.Until(() => this.Lair.Active && this.Lair.Boss!.Ready, 60)) yield return w; Check("the fight is visible", this.Lair.Active); foreach (int w in this.Until(Supplied, 5)) yield return w; Check("the guest got supplies too", Supplied()); var boss = this.Lair.Boss!; int bag = Game1.player.Items.Count(i => i != null); foreach (int w in this.Join("trio-" + me, () => !this.Lair.Active, 200)) yield return w; yield return 60; Check("saw the trouble", this.stages.IsSupersetOf(new[] { 1, 2, 3 }), $"{string.Join(",", this.stages.OrderBy(k => k))}, mine: {this.woe?.Mine}"); Check("victory and loot", boss.Dead && Game1.player.Items.Count(i => i != null) > bag); Check("clean", Clean(out string left), left); Tell(me + "-done"); yield return 60;
    }
    IEnumerable<int> GuestTrioA() => this.Third("a", "Гость"); IEnumerable<int> GuestTrioB() => this.Third("b", "Друг");
}
