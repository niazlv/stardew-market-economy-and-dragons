// Raids with several players. CoopSnap is a snapshot in one game: a second identical object plays the guest. Host…+Guest… is a pair of games: a shared raid, one guest, a latecomer, leaving, night.
using System; using System.Collections.Generic; using System.Linq;
using Microsoft.Xna.Framework; using StardewModdingAPI; using StardewValley; using StardewValley.Menus; using StardewValley.Monsters; using StardewValley.Tools;
using ValleyExchange.Core; using ValleyExchange.Saga; using ValleyExchange.Saga.Raids; using Court = ValleyExchange.Saga.Yard;
namespace ExchangeHarness;

public sealed partial class ModEntry
{
    static T Peek<T>(object it, string field) { for (var t = it.GetType(); t != null; t = t.BaseType) if (t.GetField(field, Any | System.Reflection.BindingFlags.DeclaredOnly) is { } f) return (T)f.GetValue(it)!; throw new MissingFieldException(it.GetType().Name, field); }
    static RaidScene.Tale? Told(RaidScene scene) => Peek<RaidScene.Tale?>(scene, "outcome");
    static readonly (string Boss, Threat Threat)[] Four = { ("kvashnya", Threat.Crops), ("gorislav", Threat.Fire), ("mytar", Threat.Theft), ("stuzha", Threat.Frost) };

    /// One bot step: walk to the target and hit it with what it takes. Works for both host and guest.
    sealed class Hands { public float Cool; public bool Pick; public int Hits; }
    void Step(Raid raid, Hands h, bool far = false)
    {
        h.Cool -= 1 / 60f; var hero = Game1.player; var me = Utility.PointToVector2(hero.StandingPixel); var goals = raid.Goals().ToList(); if (goals.Count == 0) return; var threat = raid.Plan.Threat;
        var (reach, period, stand) = threat switch { Threat.Fire => (30f, .75f, new Vector2(0, 62)), Threat.Frost => (50f, .55f, new Vector2(0, 40)), _ => (60f, .42f, Vector2.Zero) };
        var at = threat == Threat.Crops && !far ? goals[0].At : (far ? goals.OrderByDescending(g => Vector2.Distance(g.At + stand, me) < 900 ? -Vector2.Distance(g.At + stand, me) : -9999).First() : goals.OrderBy(g => Vector2.Distance(g.At + stand, me)).First()).At; var way = at + stand - me; float gap = way.Length();
        if (gap > reach) { hero.Position += way / gap * Math.Min(gap - reach + 1, 330 / 60f); return; } if (h.Cool > 0) return; h.Cool = period; h.Hits++; hero.faceGeneralDirection(at);
        if (threat == Threat.Fire) Use(hero.Items.OfType<WateringCan>().First(), at); else if (threat == Threat.Frost && (h.Pick = !h.Pick)) Use(hero.Items.OfType<Pickaxe>().First(), at + new Vector2(0, 20)); else Swing(at); foreach (var c in raid.Place.characters.OfType<Monster>()) c.invincibleCountdown = 0;
    }

    /// A snapshot every eight frames lands on a second identical raid, and writing it again gives the same bytes.
    IEnumerable<int> CoopSnap()
    {
        foreach (int w in this.Start()) yield return w; Sow(58, 22, 12, 8); this.Rich(); this.Ex.Market.Saga.Arc = null; int no = 0;
        foreach (bool final in new[] { false, true }) foreach (var (boss, threat) in Four)
        {
            string name = threat + (final ? "-final" : ""); bool farm = threat == Threat.Crops; foreach (int w in this.RaidGo(farm ? "Farm" : Court.Name, farm ? 64 : 24, farm ? 26 : 18)) yield return w; Game1.timeOfDay = 1900; var place = Game1.currentLocation;
            var plan = new RaidPlan { Day = this.Ex.Market.State.Day, Threat = threat, Strength = final ? 55 : 25, Final = final }; var brief = Brief.Of(this.Ex.Market, plan, ++no, final ? 2 : 1) with { Boss = boss };
            var lead = Raid.Make(this.Host, brief, place); lead.Here = lead.Watched = true; var view = Raid.Make(this.Host, brief, place); view.Leads = false; view.Here = true; int posts = 0; view.Post = h => { posts++; lead.Take(h, Game1.player.UniqueMultiplayerID); };
            int shots = 0, most = 0, bad = 0, off = 0; long bytes = 0; var wrote = new System.Diagnostics.Stopwatch(); var read = new System.Diagnostics.Stopwatch(); string? fail = null; var hands = new Hands(); lead.Return(0);
            for (int f = 1; !lead.Over && fail is null && f < 60 * 200; f++)
            {
                try
                {
                    // We hit now as the host, now as the guest.
                    var live = f / 240 % 2 == 0 ? lead : view; RaidHooks.Live = live; if (f / 1200 % 3 != 2 && (live == lead || shots > 0)) this.Step(live, hands); if (!final && f == 60 * 30) lead.Enlist(2); lead.Tick(1 / 60f); view.Tick(1 / 60f);
                    if (f % 8 == 0)
                    {
                        wrote.Start(); var data = lead.Write(); wrote.Stop(); read.Start(); view.Read(data); read.Stop(); var again = view.Write(); if (!data.AsSpan().SequenceEqual(again)) bad++; shots++; bytes += data.Length; most = Math.Max(most, data.Length);
                        if (lead.Clock != view.Clock || lead.Saved != view.Saved || lead.Lost != view.Lost || lead.Total != view.Total || lead.Goals().Count() != view.Goals().Count() || Math.Abs(lead.Meter - view.Meter) > 1e-6) off++;
                    }
                }
                catch (Exception x) { fail = x.ToString(); }
                if (f % 30 == 0) { this.Heal(); yield return 1; } if (f == 60 * 40) { RaidHooks.Live = view; this.shot = "snap-" + name; yield return 3; }
            }
            RaidHooks.Live = null; if (fail is null) lead.Settle(); lead.Dispose(false); view.Dispose(false);
            this.Check($"{name}: snapshots can be read", fail is null, fail ?? ""); this.Check($"{name}: writing again gives the same", shots > 50 && bad == 0, $"snapshots {shots}, mismatches {bad}"); this.Check($"{name}: score, time and targets are the same", off == 0, $"mismatches {off}"); this.Check($"{name}: the guest's work counts", posts > 1 && lead.Saved > 0, $"messages {posts}, saved {lead.Saved} of {lead.Total}, lost {lead.Lost}, {lead.Clock:0} s");
            this.Say($"     {name}: snapshot on average {bytes / Math.Max(1, shots)} bytes, largest {most}; write {wrote.Elapsed.TotalMilliseconds / Math.Max(1, shots):0.00} ms, read {read.Elapsed.TotalMilliseconds / Math.Max(1, shots):0.00} ms"); this.Check($"{name}: size", bytes / Math.Max(1, shots) < 4096); this.Check($"{name}: clean", Ours() == 0);
        }
    }

    // ───── Pair of games ─────

    static void Mend() { Game1.player.health = Game1.player.maxHealth; Game1.player.Stamina = Game1.player.MaxStamina; }
    static string SpotOf(Threat t) => t == Threat.Crops ? "Farm" : Court.Name;
    /// Like RaidGo, but on the guest: while the host is sending him a position, he stands nowhere.
    IEnumerable<int> Travel(string place, int x, int y) { Game1.player.isInBed.Value = false; Game1.warpFarmer(place, x, y, 2); for (int i = 0; i < 400 && (Game1.currentLocation?.NameOrUniqueName != place || Game1.fadeToBlack || Game1.locationRequest != null); i++) yield return 2; yield return 5; }
    IEnumerable<int> ToRaid(Threat t, int side) { foreach (int w in this.Travel(SpotOf(t), (t == Threat.Crops ? 64 : 24) + side, t == Threat.Crops ? 26 : 18)) yield return w; }
    static string State(Raid r) => FormattableString.Invariant($"{r.Clock:0.00}|{r.Saved}|{r.Lost}|{r.Total}|{r.Helped}|{r.Crowd}|{r.Goals().Count()}|{r.Meter:0.000}");
    static int Glows() => Game1.currentLightSources.Keys.Count(k => k.StartsWith(Raid.Mark));
    static string Text(RaidScene.Tale t) => $"{t.Threat} {t.Saved}/{t.Total} мимо {t.Lost} оборона {t.Helped} доля {t.Share:0.000} · {string.Join(", ", t.Crew.Select(f => f.Name + " " + f.Count))}";

    /// Neighboring runs freeze the machine for half a minute, and the network decides the player left. In the check we wait longer.
    static void Bide() => new HarmonyLib.Harmony("harness.patience").Patch(System.Reflection.Assembly.Load("Lidgren.Network").GetType("Lidgren.Network.NetPeerConfiguration")!.GetProperty("ConnectionTimeout")!.GetSetMethod(), new HarmonyLib.HarmonyMethod(typeof(ModEntry).GetMethod("Longer", Any)));
    static void Longer(ref float value) => value = Math.Max(value, 120);

    /// The guest gets the same bag and waits for the market copy: his yard is built from it.
    IEnumerable<int> Equip(string name = "Гость")
    {
        Bide(); foreach (int w in this.Joining(name)) yield return w; foreach (int w in this.Until(() => this.Opened != null, "host's market")) yield return w; this.Rich(1); Game1.player.isInBed.Value = false;
    }
    IEnumerable<int> Until(Func<bool> done, string what, int seconds = 40) { for (int i = 0; i < seconds * 60; i++) { if (done()) yield break; Mend(); yield return 1; } this.Check("waited until: " + what, false, $"{Game1.currentLocation?.NameOrUniqueName}, time {Game1.timeOfDay}, raid {this.Evening.Now?.Clock}, running {this.Evening.Active}"); }

    /// The host runs the raid twice as fast as real time and fights too; midway it freezes so the guest can check the score.
    IEnumerable<int> Battle(bool lead, Func<Raid, bool> bot, Func<Raid, bool>? stop = null, bool sync = true, int speed = 2, string film = "")
    {
        var hands = new Hands(); int guard = 0; bool matched = !sync; var filmed = new HashSet<int>(); int still = 0, lost = 0;
        // On a busy machine the host may go silent for a few seconds: the guest shuts down the raid and rebuilds it from a new snapshot. The result is the real end.
        while (guard++ < 60 * 110 && this.market.Saga != null && (lead ? this.Evening.Active : Told(this.Evening) is null))
        {
            if (this.Evening.Now is not { } raid) { lost++; yield return 1; continue; } if (stop?.Invoke(raid) == true) break; bool pause = false;
            if (!matched && lead && raid.Clock > 45) { if (still++ == 40) { Tell("mid", State(raid)); } pause = still > 1; if (still > 80) matched = true; }
            if (!matched && !lead && raid.Clock > 44.8) { pause = true; string file = Mark("mid"); if (System.IO.File.Exists(file) && System.IO.File.ReadAllText(file) is { Length: > 5 } text)
            {
                matched = true; var a = text.Split('|').Select(x => double.Parse(x, System.Globalization.CultureInfo.InvariantCulture)).ToArray(); var b = State(raid).Split('|').Select(x => double.Parse(x, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
                this.Check("mid-fight the guest has the same time, score and targets", Math.Abs(a[0] - b[0]) < 1.2 && Math.Abs(a[1] - b[1]) <= 1 && Math.Abs(a[2] - b[2]) <= 1 && a[3] == b[3] && a[5] == b[5] && Math.Abs(a[6] - b[6]) <= 2 && Math.Abs(a[7] - b[7]) < .08, $"host {text}, guest {State(raid)}");
            } }
            for (int i = 0; i < (pause ? 1 : speed) && this.Evening.Active; i++) { if (!pause && bot(raid)) this.Step(raid, hands, !lead); if (lead && i > 0) this.Evening.Update(Game1.currentGameTime); }
            foreach (int at in new[] { 12, 38, 75 }) if (film != "" && raid.Clock > at && filmed.Add(at)) { this.shot = $"{film}-{(lead ? "host" : "guest")}-{at}"; yield return 2; }
            Mend(); if (lead) Game1.timeOfDay = Math.Min(Game1.timeOfDay, 2200); yield return 1;
        }
        this.Say($"     hits {hands.Hits}{(lost > 0 ? $", without snapshots {lost} frames" : "")}");
    }

    IEnumerable<int> HostFight(string boss, Threat threat, double strength, bool final, string film, int guests = 1)
    {
        Bide(); foreach (int w in this.Hosting(guests)) yield return w; Game1.game1.SetWindowSize(1280, 720); this.Rich(1); if (threat == Threat.Crops) Sow(58, 22, 12, 8); for (int g = 1; g <= guests; g++) foreach (int w in this.Hear("guest-there" + (g > 1 ? g : ""))) yield return w; foreach (int w in this.ToRaid(threat, -5)) yield return w;
        var plan = this.Tonight(boss, threat, strength, final); foreach (int w in this.Until(() => this.Evening.Active, "raid", 10)) yield return w; var raid = this.Evening.Now; if (raid is null) yield break; this.Check($"raid on {guests + 1}", raid.Crowd == guests + 1, State(raid));
        foreach (int w in this.Battle(true, _ => true, film: film)) yield return w; var tale = Told(this.Evening); if (tale is null) { this.Check("there is a result", false); yield break; } Tell("tale", Text(tale)); this.Say($"     {Text(tale)}; snapshots {this.Evening.Sent.Count}, on average {this.Evening.Sent.Bytes / Math.Max(1, this.Evening.Sent.Count)} bytes, largest {this.Evening.Sent.Most}");
        this.Check("result: everyone defended", tale.Crew.Count == guests + 1 && tale.Crew.All(f => f.Count > 0), Text(tale)); if (threat != Threat.Fire) this.Check("no double counting", tale.Crew.Sum(f => f.Count) == tale.Saved, Text(tale)); this.Check("the score adds up", tale.Saved + tale.Lost + tale.Helped == tale.Total); this.Check("reported to the core", plan.Fought is { } got && Math.Abs(got - tale.Share) < 1e-9);
        yield return 120; this.shot = film + "-host-done"; yield return 4; this.Check("clean", Ours() == 0 && Glows() == 0 && RaidHooks.Live is null, $"{Ours()} {Glows()}"); for (int g = 1; g <= guests; g++) foreach (int w in this.Hear("guest-done" + (g > 1 ? g : ""))) yield return w;
    }
    IEnumerable<int> GuestFight(Threat threat, string film, string id = "")
    {
        if (id != "") foreach (int w in this.Hear("guest-there")) yield return w; // If they entered at once, they'd take the same spot.
        foreach (int w in this.Equip("Гость" + id)) yield return w; Game1.game1.SetWindowSize(1280, 720); foreach (int w in this.ToRaid(threat, id == "" ? 5 : 8)) yield return w; Tell("guest-there" + id); foreach (int w in this.Until(() => this.Evening.Active, "the guest's raid", 60)) yield return w;
        foreach (int w in this.Battle(false, _ => true, film: film)) yield return w; foreach (int w in this.Hear("tale", 20)) yield return w; yield return 20; var tale = Told(this.Evening); string host = System.IO.File.ReadAllText(Mark("tale"));
        this.Check("the guest gets the same result", tale != null && Text(tale) == host, $"{(tale is null ? "no" : Text(tale))} | {host}"); yield return 100; this.shot = film + "-guest-done"; yield return 4; this.Check("clean on the guest", this.Evening.Now is null && Glows() == 0 && RaidHooks.Live is null && Ours() == 0, $"{Ours()} {Glows()}"); Tell("guest-done" + id); yield return 60;
    }
    IEnumerable<int> HostThree() => this.HostFight("stuzha", Threat.Frost, 35, true, "three", 2); IEnumerable<int> GuestOne() => this.GuestFight(Threat.Frost, "three"); IEnumerable<int> GuestTwo() => this.GuestFight(Threat.Frost, "three2", "2");
    IEnumerable<int> HostCrops() => this.HostFight("kvashnya", Threat.Crops, 25, false, "crops"); IEnumerable<int> GuestCrops() => this.GuestFight(Threat.Crops, "crops");
    IEnumerable<int> HostFire() => this.HostFight("gorislav", Threat.Fire, 25, false, "fire"); IEnumerable<int> GuestFire() => this.GuestFight(Threat.Fire, "fire");
    IEnumerable<int> HostTheft() => this.HostFight("mytar", Threat.Theft, 25, false, "theft"); IEnumerable<int> GuestTheft() => this.GuestFight(Threat.Theft, "theft");
    IEnumerable<int> HostFrost() => this.HostFight("stuzha", Threat.Frost, 25, false, "frost"); IEnumerable<int> GuestFrost() => this.GuestFight(Threat.Frost, "frost");
    IEnumerable<int> HostSlimes() => this.HostFight("kvashnya", Threat.Crops, 45, true, "crops-final"); IEnumerable<int> GuestSlimes() => this.GuestFight(Threat.Crops, "crops-final");
    IEnumerable<int> HostChief() => this.HostFight("mytar", Threat.Theft, 45, true, "theft-final"); IEnumerable<int> GuestChief() => this.GuestFight(Threat.Theft, "theft-final");

    // ───── Arrivals and departures ─────

    /// The guest is alone in the yard, the host at home. The guest leaves midway and comes back; at 23:00 only he gets the result.
    IEnumerable<int> HostHome()
    {
        Bide(); foreach (int w in this.Hosting()) yield return w; this.Rich(1); foreach (int w in this.Hear("guest-ready")) yield return w; var plan = this.Tonight("mytar", Threat.Theft, 25, false); Game1.hudMessages.Clear(); Tell("evening"); foreach (int w in this.Until(() => this.Evening.Now != null, "the guest started a raid", 60)) yield return w;
        var raid = this.Evening.Now!; yield return 30; this.Check("the host is not in a raid", !this.Evening.Active && RaidHooks.Live is null && Glows() == 0); this.Check("the host was called", Told("Ещё можно успеть"), string.Join(" | ", Game1.hudMessages.Select(h => h.message))); this.Check("raid on one", raid.Crowd == 1 && raid.No > 0, State(raid));
        long friend = Game1.getOnlineFarmers().First(f => !f.IsLocalPlayer).UniqueMultiplayerID; var may = this.Ex.Ledger.Allows!; this.Check("no paying the dragon off while someone fights", this.market.Saga!.SceneActive && !may(friend, "PayTribute") && !may(friend, "Settle") && may(friend, "Accept")); this.shot = "home-host"; yield return 4;
        for (int i = 0; i < 60 * 90 && !System.IO.File.Exists(Mark("left")); i++) { this.Evening.Update(Game1.currentGameTime); Game1.timeOfDay = Math.Min(Game1.timeOfDay, 2200); yield return 1; } yield return 40; this.Check("the guest left: no monsters, the raid waits", Ours() == 0 && this.Evening.Now == raid && plan.Fought is null, $"{Ours()} {State(raid)}"); int saved = raid.Saved; this.Check("the guest defended alone", saved >= 3 && raid.Deeds.Values.Sum() == saved, State(raid)); yield return 60; Tell("again");
        foreach (int w in this.Until(() => Ours() > 0, "came back: the monsters are there again", 40)) yield return w; this.Check("the same raid", this.Evening.Now == raid && raid.Saved >= saved, State(raid)); foreach (int w in this.Hear("seen-again")) yield return w; Clock(2250); yield return 10; this.Check("ends at 23:00", this.Evening.Now is null && plan.Fought is > 0 and < 1 && Ours() == 0, $"share {plan.Fought}"); this.Check("the host didn't take part and has no result", Told(this.Evening) is null); foreach (int w in this.Hear("guest-done")) yield return w;
    }
    IEnumerable<int> GuestHome()
    {
        foreach (int w in this.Equip()) yield return w; Tell("guest-ready"); foreach (int w in this.Hear("evening")) yield return w; yield return 20; foreach (int w in this.ToRaid(Threat.Theft, 0)) yield return w; foreach (int w in this.Until(() => this.Evening.Active, "the guest's raid")) yield return w; int no = this.Evening.Now!.No;
        foreach (int w in this.Battle(false, _ => true, r => r.Saved >= 3 && Ours() > 0, false, film: "home")) yield return w; this.shot = "home-guest"; yield return 4; foreach (int w in this.Travel("Farm", 64, 16)) yield return w; this.Check("left: everything went out", this.Evening.Now is null && !this.Evening.Active && RaidHooks.Live is null && Glows() == 0); Tell("left"); foreach (int w in this.Hear("again")) yield return w;
        foreach (int w in this.ToRaid(Threat.Theft, 0)) yield return w; foreach (int w in this.Until(() => this.Evening.Active && Ours() > 0, "came back to the same raid")) yield return w; this.Check("the guest has the same raid", this.Evening.Now!.No == no && this.Evening.Now.Saved >= 3, State(this.Evening.Now)); yield return 60; Tell("seen-again"); foreach (int w in this.Until(() => Told(this.Evening) != null, "the guest's result")) yield return w; var tale = Told(this.Evening)!; this.Check("single-player result without names", tale.Crew.Count == 0 && tale.Saved >= 3, Text(tale)); yield return 60; this.shot = "home-guest-done"; yield return 4; Tell("guest-done"); yield return 60;
    }

    /// The host started alone, the guest came midway, helped and left; the host finished, both see the result.
    IEnumerable<int> HostLate()
    {
        Bide(); foreach (int w in this.Hosting()) yield return w; this.Rich(1); foreach (int w in this.Hear("guest-ready")) yield return w; foreach (int w in this.ToRaid(Threat.Frost, 0)) yield return w; var plan = this.Tonight("stuzha", Threat.Frost, 25, false); foreach (int w in this.Until(() => this.Evening.Active, "raid", 10)) yield return w; var raid = this.Evening.Now!; int alone = raid.Total; Clock(1850);
        foreach (int w in this.Battle(true, r => r.Clock < 12, r => r.Clock > 24, false)) yield return w; this.Check("while alone, it's for one", raid.Crowd == 1 && raid.Total == alone, State(raid)); Tell("come"); foreach (int w in this.Until(() => raid.Crowd == 2, "the guest arrived")) yield return w; yield return 5; this.Check("the raid grew", raid.Total > alone, $"was {alone}, now {raid.Total}");
        foreach (int w in this.Battle(true, _ => false, _ => System.IO.File.Exists(Mark("gone")), false, 1)) yield return w; yield return 20; this.Check("the guest left, the raid goes on", this.Evening.Active && this.Evening.Now == raid && !raid.Watched && raid.Crowd == 2, State(raid)); this.Check("the guest defended", raid.Deeds.Count == 2 && raid.Deeds.Values.Sum() == raid.Saved, State(raid));
        foreach (int w in this.Battle(true, _ => true, sync: false, speed: 3)) yield return w; var tale = Told(this.Evening)!; Tell("tale", Text(tale)); this.Check("both are in the result", tale.Crew.Count == 2 && tale.Crew.Sum(f => f.Count) == tale.Saved && plan.Fought is > 0, Text(tale)); this.Check("clean", Ours() == 0 && Glows() == 0); foreach (int w in this.Hear("guest-done")) yield return w;
    }
    IEnumerable<int> GuestLate()
    {
        foreach (int w in this.Equip()) yield return w; Game1.hudMessages.Clear(); Tell("guest-ready"); foreach (int w in this.Until(() => Told("Ещё можно успеть"), "the guest was called")) yield return w; this.Check("the guest was called", Told("Ещё можно успеть")); foreach (int w in this.Hear("come")) yield return w; foreach (int w in this.ToRaid(Threat.Frost, 6)) yield return w; foreach (int w in this.Until(() => this.Evening.Active, "the guest's raid")) yield return w; var raid = this.Evening.Now!; yield return 30; this.Check("caught the whole running raid", raid.Clock > 24 && raid.Goals().Any() && raid.Saved > 0, State(raid)); int from = raid.Saved;
        foreach (int w in this.Battle(false, _ => true, r => r.Saved >= from + 2, false, film: "late")) yield return w; this.shot = "late-guest"; yield return 4; foreach (int w in this.Travel("Farm", 64, 16)) yield return w; this.Check("left: everything went out", this.Evening.Now is null && RaidHooks.Live is null && Glows() == 0); Tell("gone"); foreach (int w in this.Hear("tale")) yield return w; yield return 20; var tale = Told(this.Evening); this.Check("the result reached the one who left too", tale != null && Text(tale) == System.IO.File.ReadAllText(Mark("tale")), tale is null ? "no" : Text(tale)); yield return 60; this.shot = "late-guest-done"; yield return 4; Tell("guest-done"); yield return 60;
    }

    /// Guest passing out, buyout mid-raid, fights turned off, night and saving.
    IEnumerable<int> HostTrouble()
    {
        Bide(); foreach (int w in this.Hosting()) yield return w; this.Rich(0); Sow(58, 22, 12, 8); foreach (int w in this.Hear("guest-ready")) yield return w; var m = this.Ex.Market;
        IEnumerable<int> Open(string mark) { foreach (int w in this.ToRaid(Threat.Crops, -4)) yield return w; this.Tonight("kvashnya", Threat.Crops, 30, false); Tell(mark); foreach (int w in this.Until(() => this.Evening.Now is { Crowd: 2 } && Ours() > 2, mark)) yield return w; foreach (int w in this.Hear(mark + "-seen")) yield return w; }
        foreach (int w in Open("faint")) yield return w; var raid = this.Evening.Now!; foreach (int w in this.Hear("fainted")) yield return w; yield return 30; this.Check("the guest fainted: the raid goes on", this.Evening.Active && this.Evening.Now == raid && !raid.Watched, State(raid)); this.Evening.Drop();
        foreach (int w in this.Hear("woke")) yield return w; foreach (int w in Open("buy")) yield return w; m.Saga.Arc = null; yield return 10; this.Check("paid the tribute: no raid", this.Evening.Now is null && Ours() == 0 && Glows() == 0); Tell("bought"); foreach (int w in this.Hear("buy-clean")) yield return w;
        foreach (int w in Open("off")) yield return w; this.market.Config.BossFights = false; yield return 60; this.Check("fights turned off: no raid", this.Evening.Now is null && Ours() == 0 && Glows() == 0 && m.Saga.Arc!.Raids[0].Fought is not null); this.market.Config.BossFights = true; foreach (int w in this.Hear("off-clean")) yield return w; yield return 40; this.Check("did not start a second time", this.Evening.Now is null);
        foreach (int w in this.Hear("guest-done")) yield return w;
    }
    IEnumerable<int> GuestTrouble()
    {
        foreach (int w in this.Equip()) yield return w; Tell("guest-ready");
        IEnumerable<int> Join(string mark) { foreach (int w in this.Hear(mark)) yield return w; foreach (int w in this.ToRaid(Threat.Crops, 4)) yield return w; foreach (int w in this.Until(() => this.Evening.Active && Ours() > 2, mark + " on the guest")) yield return w; yield return 20; Tell(mark + "-seen"); }
        bool Dark() => this.Evening.Now is null && RaidHooks.Live is null && Glows() == 0;
        foreach (int w in Join("faint")) yield return w; Game1.player.health = 0; for (int i = 0; i < 1500 && Game1.currentLocation is null or Farm; i++) yield return 1; yield return 20; this.Check("fainted: it went out for the guest", Dark(), $"{Game1.currentLocation?.NameOrUniqueName}"); Tell("fainted"); for (int i = 0; i < 900 && (Game1.eventUp || !Context.IsPlayerFree); i++) { if (Game1.currentLocation?.currentEvent is { } e) e.skipEvent(); else if (Game1.activeClickableMenu != null) Game1.exitActiveMenu(); yield return 2; } this.Rich(0); Tell("woke");
        foreach (int w in Join("buy")) yield return w; foreach (int w in this.Hear("bought")) yield return w; yield return 30; this.Check("the guest sees the tribute", Dark() && Ours() == 0 && Told(this.Evening) is null, $"{Ours()}"); Tell("buy-clean");
        foreach (int w in Join("off")) yield return w; foreach (int w in this.Until(() => Dark() && Ours() == 0, "fights are off for the guest too")) yield return w; this.Check("the guest sees that fights are off", Dark() && Ours() == 0); Tell("off-clean");
        Tell("guest-done"); yield return 60;
    }

    /// Everyone went down mid-raid: night, saving, a clean morning.
    IEnumerable<int> HostNight()
    {
        Bide(); foreach (int w in this.Hosting()) yield return w; this.Rich(0); Sow(58, 22, 12, 8); foreach (int w in this.Hear("guest-ready")) yield return w; foreach (int w in this.ToRaid(Threat.Crops, -4)) yield return w; var plan = this.Tonight("kvashnya", Threat.Crops, 30, false); Tell("night");
        foreach (int w in this.Until(() => this.Evening.Now is { Crowd: 2 } && Ours() > 2, "raid")) yield return w; foreach (int w in this.Hear("night-seen")) yield return w; Tell("bed"); foreach (int w in this.Bed()) yield return w; this.Check("the night passed, everything is cleared", Ours() == 0 && Game1.getFarm().characters.All(c => !c.modData.ContainsKey(Raid.Mark)) && plan.Fought is not null && this.Evening.Now is null, $"share {plan.Fought}, day {Game1.Date.TotalDays}");
        string save = System.IO.File.ReadAllText(System.IO.Path.Combine(Constants.CurrentSavePath!, Constants.SaveFolderName!)); this.Check("nothing of ours in the save", save.Length > 100000 && !save.Contains(Raid.Mark), $"{save.Length} characters"); foreach (int w in this.Hear("guest-done")) yield return w;
    }
    IEnumerable<int> GuestNight()
    {
        foreach (int w in this.Equip()) yield return w; Tell("guest-ready"); foreach (int w in this.Hear("night")) yield return w; foreach (int w in this.ToRaid(Threat.Crops, 4)) yield return w; foreach (int w in this.Until(() => this.Evening.Active && Ours() > 2, "the guest's raid")) yield return w; yield return 20; Tell("night-seen");
        foreach (int w in this.Hear("bed")) yield return w; foreach (int w in this.Bed()) yield return w; this.Check("the guest's morning is clean", this.Evening.Now is null && RaidHooks.Live is null && Glows() == 0 && Ours() == 0, $"day {Game1.Date.TotalDays}"); Tell("guest-done"); yield return 60;
    }
    /// Goes to bed as in multiplayer: waits until everyone is in bed.
    IEnumerable<int> Bed()
    {
        int day = Game1.Date.TotalDays; var home = Utility.getHomeOfFarmer(Game1.player); var bed = home.GetPlayerBedSpot(); foreach (int w in this.Travel(home.NameOrUniqueName, bed.X, bed.Y)) yield return w; Game1.player.isInBed.Value = Game1.player.sleptInTemporaryBed.Value = true; typeof(GameLocation).GetMethod("startSleep", Any)!.Invoke(Game1.currentLocation, null);
        for (int i = 0; i < 3000 && Game1.Date.TotalDays == day; i++) { if (i % 200 == 50) this.Say($"     night {i}: {Game1.activeClickableMenu?.GetType().Name ?? "no window"}, went to bed {Game1.netReady.GetNumberReady("sleep")} of {Game1.netReady.GetNumberRequired("sleep")}, in bed {Game1.player.isInBed.Value}, the day ends {Game1.newDay}"); yield return 2; } this.Check("morning came", Game1.Date.TotalDays == day + 1); yield return 60; foreach (int w in this.Calm()) yield return w; yield return 60;
    }

    /// The guest quit to the menu mid-raid: the host finishes it.
    IEnumerable<int> HostStay()
    {
        Bide(); foreach (int w in this.Hosting()) yield return w; this.Rich(1); foreach (int w in this.Hear("guest-there")) yield return w; foreach (int w in this.ToRaid(Threat.Theft, -4)) yield return w; var plan = this.Tonight("mytar", Threat.Theft, 45, true); foreach (int w in this.Until(() => this.Evening.Active && Ours() > 0, "raid", 20)) yield return w; var raid = this.Evening.Now!; foreach (int w in this.Hear("quit")) yield return w; foreach (int w in this.Until(() => Game1.otherFarmers.Count == 0, "the guest disconnected", 60)) yield return w; yield return 30;
        this.Check("the guest left: the raid goes on", this.Evening.Active && this.Evening.Now == raid && !raid.Watched, State(raid)); foreach (int w in this.Battle(true, _ => true, sync: false, speed: 6)) yield return w; this.Check("finished it alone", plan.Fought is > 0 && Ours() == 0 && Told(this.Evening) != null, $"share {plan.Fought}"); yield return 30; Tell("host-done");
    }
    IEnumerable<int> GuestStay() { foreach (int w in this.Leaver("quit")) yield return w; }
    /// The host quit to the menu mid-raid: the guest got thrown out, he didn't crash.
    IEnumerable<int> HostQuit()
    {
        Bide(); foreach (int w in this.Hosting()) yield return w; this.Rich(1); foreach (int w in this.Hear("guest-there")) yield return w; foreach (int w in this.ToRaid(Threat.Frost, -4)) yield return w; this.Tonight("stuzha", Threat.Frost, 30, false); foreach (int w in this.Until(() => this.Evening.Active && Ours() > 0, "raid", 20)) yield return w; foreach (int w in this.Hear("in-raid")) yield return w; yield return 60; Game1.ExitToTitle(); while (Game1.activeClickableMenu is not TitleMenu || Context.IsWorldReady) yield return 10; yield return 60; this.Check("the host is in the menu, nothing is left", RaidHooks.Live is null && this.market.Saga is null); Tell("host-left"); foreach (int w in this.Hear("guest-done")) yield return w;
    }
    IEnumerable<int> GuestQuit()
    {
        foreach (int w in this.Equip()) yield return w; foreach (int w in this.ToRaid(Threat.Frost, 4)) yield return w; Tell("guest-there"); foreach (int w in this.Until(() => this.Evening.Active && Ours() > 0, "the guest's raid", 60)) yield return w; Tell("in-raid"); for (int i = 0; i < 900 && Context.IsWorldReady; i++) yield return 5; for (int i = 0; i < 200 && Game1.activeClickableMenu is not TitleMenu; i++) yield return 5; yield return 60; this.Check("the guest is in the menu and clean", !Context.IsWorldReady && RaidHooks.Live is null && this.market.Saga is null && Glows() == 0, $"{Game1.activeClickableMenu}"); Tell("guest-done"); yield return 30;
    }
    IEnumerable<int> Leaver(string mark)
    {
        foreach (int w in this.Equip()) yield return w; foreach (int w in this.ToRaid(Threat.Theft, 4)) yield return w; Tell("guest-there"); foreach (int w in this.Until(() => this.Evening.Active && Ours() > 0, "the guest's raid", 60)) yield return w; foreach (int w in this.Battle(false, _ => true, r => r.Clock > 12, false)) yield return w; Game1.ExitToTitle(); Tell(mark); while (Game1.activeClickableMenu is not TitleMenu || Context.IsWorldReady) yield return 10; yield return 60; this.Check("the guest quit to the menu and is clean", RaidHooks.Live is null && this.market.Saga is null && Glows() == 0);
    }

    /// Rules for several players, by eye: in one game we tell the raid that two have come. There's no second player, so the queen splits and the pack leader holds on.
    IEnumerable<int> CoopLook()
    {
        foreach (int w in this.Start()) yield return w; Game1.game1.SetWindowSize(1280, 720); yield return 20; var mute = "crit slimedead slosh stoneCrack throw Ship moneyDial".Split(' ').Where(q => !Game1.soundBank.Exists(q)).ToList(); this.Check("the new sounds exist in the game", mute.Count == 0, string.Join(", ", mute)); Sow(58, 22, 12, 8); this.Rich(0); this.Host.Market.Saga.Defense["scouts"] = 2; var hero = Game1.player;
        foreach (var (boss, threat, final) in new[] { ("kvashnya", Threat.Crops, true), ("mytar", Threat.Theft, true), ("gorislav", Threat.Fire, false), ("stuzha", Threat.Frost, false) })
        {
            foreach (int w in this.Travel("FarmHouse", 5, 8)) yield return w; this.Tonight(boss, threat, 45, final); foreach (int w in this.ToRaid(threat, 0)) yield return w; Game1.timeOfDay = 1900; foreach (int w in this.Until(() => this.Evening.Active, "raid", 10)) yield return w; var raid = this.Evening.Now!; raid.Enlist(2); Vector2 at = default; string hint = "";
            IEnumerable<int> Till(Func<bool> ready) { for (int i = 0; i < 60 * 40 && this.Evening.Active && !ready(); i++) { this.Fast(6); this.Heal(); yield return 1; } }
            Monster? Main() => ((System.Collections.IEnumerable)Peek<object>(raid, "Foes")).Cast<object>().Where(f => Peek<bool>(f, "Chief")).Select(f => Peek<Monster>(f, "Body")).FirstOrDefault();
            if (threat is Threat.Crops or Threat.Theft)
            {
                foreach (int w in Till(() => Main() != null)) yield return w; var main = Main(); this.Check($"{threat}: the boss arrived", main != null); if (main is null) continue; for (int i = 0; i < 90; i++) { hero.Position = main.Position + new Vector2(-150, 40); this.Heal(); yield return 1; } hint = raid.Hint; this.shot = $"look-{threat}-chief"; yield return 4;
                int full = main.Health, hits = 0, foes = Ours(); while (hits < 60 && main.Health > 0 && this.Evening.Active) { hero.Position = main.Position + new Vector2(-60, 0); Swing(Utility.PointToVector2(main.StandingPixel)); main.invincibleCountdown = 0; hits++; this.Heal(); if (hits == 5) { yield return 8; this.shot = $"look-{threat}-hit"; yield return 4; } yield return 12; }
                this.Say($"     {threat}: health {full}, solo hits {hits}, monsters were {foes}, now {Ours()}, hint '{hint}»"); this.Check($"{threat}: the boss withstands one player's hits", hits >= (threat == Threat.Theft ? 7 : 6), $"{hits}"); if (threat == Threat.Crops) this.Check("the queen split", Ours() >= foes + 2, $"{foes} → {Ours()}");
                if (threat == Threat.Theft) { var loot = ((System.Collections.IEnumerable)Peek<object>(raid, "loot")).Cast<object>().LastOrDefault(l => Peek<bool>(l, "Lies") && Peek<int>(l, "Worth") > 1); this.Check("the golden sack is lying there", loot != null); if (loot != null) { at = Peek<Vector2>(loot, "From"); hero.Position = at + new Vector2(-140, 0); yield return 40; this.shot = "look-Theft-sack"; yield return 4; int saved = raid.Saved; hero.Position = at - new Vector2(32, 0); yield return 60; this.Check("picked up: counted as three", raid.Saved >= saved + 3, $"{saved} → {raid.Saved}"); } }
            }
            else if (threat == Threat.Fire)
            {
                var can = hero.Items.OfType<WateringCan>().First(); can.WaterLeft = 0; at = ValleyExchange.Saga.Raids.Flow.Center(YardPlan.Barrels[0]); hero.Position = at + new Vector2(-32, 70); yield return 5; int dips = 0; var water = () => Peek<float[]>(raid, "water")[0]; float first = water(); for (int i = 0; i < 9; i++) { int was = can.WaterLeft; Use(can, at); yield return 3; if (can.WaterLeft > was) { dips++; if (dips == 1) this.Check("the barrel gives one bucket, not a full watering can", can.WaterLeft == 10, $"{can.WaterLeft} of {can.waterCanMax}"); } can.WaterLeft = 0; yield return 3; }
                this.Check("the water in the barrel runs out", first == 4 && dips is 4 or 5 && water() < 1, $"buckets {first}, scooped {dips}, left {water():0.0}"); this.shot = "look-Fire-dry"; yield return 4; float low = water(); for (int i = 0; i < 40; i++) { this.Fast(8); this.Heal(); yield return 1; } this.Check("and it can be filled", water() > low, $"{low:0.0} → {water():0.0}");
            }
            else { foreach (int w in Till(() => raid.Goals().Count() >= 5)) yield return w; hero.Position = raid.Goals().First().At + new Vector2(-150, 0); yield return 30; this.shot = "look-Frost"; yield return 4; this.Say($"     hint '{raid.Hint}»"); }
            this.Evening.Clear(); yield return 5; this.Check($"{threat}: clean", Ours() == 0);
        }
    }

    // ───── Two players ─────

    static object? ChiefOf(Raid raid) => ((System.Collections.IEnumerable)Peek<object>(raid, "Foes")).Cast<object>().FirstOrDefault(f => Peek<bool>(f, "Chief"));
    static object HeartOf(Raid raid) => ((System.Collections.IEnumerable)Peek<object>(raid, "hearts")).Cast<object>().First();
    static void Smite(Monster m) { Game1.player.Position = m.Position + new Vector2(-70, 0); m.invincibleCountdown = 0; Swing(Utility.PointToVector2(m.StandingPixel)); }
    /// They hit the main one strictly in turns: host, guest, host… They come back once he's down.
    IEnumerable<int> Duel(bool lead, string tag, List<string> log)
    {
        for (int n = 0; n < 20; n++)
        {
            if (!lead) { for (int i = 0; i < 1800 && !System.IO.File.Exists(Mark($"{tag}-h{n}")) && !System.IO.File.Exists(Mark(tag + "-end")); i++) yield return 1; if (System.IO.File.Exists(Mark(tag + "-end"))) yield break; }
            if (this.Evening.Now is { } raid && ChiefOf(raid) is { } chief) { var body = Peek<Monster>(chief, "Body"); int was = body.Health; Smite(body); log.Add($"{(lead ? "х" : "г")}{was}→{body.Health}"); } else if (lead) { Tell(tag + "-end"); yield break; }
            Mend(); yield return 6; Tell($"{tag}-{(lead ? "h" : "g")}{n}"); if (lead) { for (int i = 0; i < 1800 && !System.IO.File.Exists(Mark($"{tag}-g{n}")); i++) { Mend(); yield return 1; } yield return 6; }
        }
    }

    /// Ice, water, pack leader and queen: what you come as a pair for.
    IEnumerable<int> HostDuo()
    {
        Bide(); foreach (int w in this.Hosting()) yield return w; this.Rich(0); Sow(58, 22, 12, 8); foreach (int w in this.Hear("guest-ready")) yield return w; Raid raid = null!; var hero = Game1.player;
        IEnumerable<int> Open(string boss, Threat threat, bool final, string mark) { this.Evening.Clear(); foreach (int w in this.ToRaid(threat, -3)) yield return w; Tell(mark); foreach (int w in this.Hear(mark + "-there")) yield return w; this.Tonight(boss, threat, 45, final); foreach (int w in this.Until(() => this.Evening.Now is { Crowd: 2 }, mark, 20)) yield return w; raid = this.Evening.Now!; }
        foreach (int w in Open("stuzha", Threat.Frost, false, "ice")) yield return w; foreach (int w in this.Until(() => raid.Goals().Any(), "heart", 20)) yield return w; var heart = HeartOf(raid); float Left() => Peek<float>(heart, "Left"); var foot = Peek<Vector2>(heart, "Foot"); hero.Position = foot + new Vector2(-90, -20); yield return 10;
        float a = Left(); Use(hero.Items.OfType<Pickaxe>().First(), foot - new Vector2(0, 20)); float b = Left(); Tell("struck"); foreach (int w in this.Until(() => Left() < b - .5f, "guest's hit", 20)) yield return w; float c = Left(); this.Check("heart: the second hit counts as two", a - b > .4f && b - c - 2 * (a - b) is < .06f and > -.4f, $"{a:0.00} → {b:0.00} → {c:0.00}");
        foreach (int w in Open("gorislav", Threat.Fire, false, "water")) yield return w; foreach (int w in this.Hear("aside")) yield return w; var can = hero.Items.OfType<WateringCan>().First(); can.WaterLeft = 0; yield return 30; Tell("thirsty"); foreach (int w in this.Until(() => can.WaterLeft > 0, "water from the guest", 20)) yield return w; yield return 30; this.Check("the guest poured exactly eight", can.WaterLeft == 8, $"{can.WaterLeft}"); foreach (int w in this.Hear("dipped")) yield return w; yield return 20; float water = Peek<float[]>(raid, "water")[0]; this.Check("the guest's bucket went down on the host too", water is > 2.9f and < 3.6f, $"{water:0.00}"); this.Check("water does not count as a rescue", raid.Deeds.Count == 0);
        foreach (int w in Open("mytar", Threat.Theft, true, "chief")) yield return w; for (int i = 0; i < 1800 && ChiefOf(raid) is null; i++) { this.Fast(6); this.Heal(); yield return 1; } var log = new List<string>(); foreach (int w in this.Duel(true, "duel", log)) yield return w; this.Say("     leader: " + string.Join(" ", log)); this.Check("with two players the leader falls twice as fast", log.Count is > 1 and <= 4, $"host hits {log.Count}, solo it takes all ten");
        foreach (int w in Open("kvashnya", Threat.Crops, true, "mother")) yield return w; for (int i = 0; i < 1800 && ChiefOf(raid) is null; i++) { this.Fast(6); this.Heal(); yield return 1; } int total = raid.Total; log.Clear(); foreach (int w in this.Duel(true, "slime", log)) yield return w; this.Say("     queen: " + string.Join(" ", log)); this.Check("with two players the queen doesn't split", log.Count > 1 && raid.Total <= total + 2, $"{total} → {raid.Total}"); this.Evening.Clear(); yield return 20; this.Check("clean", Ours() == 0); Tell("over"); foreach (int w in this.Hear("guest-done")) yield return w;
    }
    IEnumerable<int> GuestDuo()
    {
        foreach (int w in this.Equip()) yield return w; Tell("guest-ready"); var hero = Game1.player;
        IEnumerable<int> Join(Threat threat, string mark) { foreach (int w in this.Hear(mark)) yield return w; foreach (int w in this.ToRaid(threat, 3)) yield return w; Tell(mark + "-there"); foreach (int w in this.Until(() => this.Evening.Active && this.Evening.Now!.Plan.Threat == threat, mark + " on the guest")) yield return w; }
        foreach (int w in Join(Threat.Frost, "ice")) yield return w; foreach (int w in this.Hear("struck")) yield return w; var foot = Peek<Vector2>(HeartOf(this.Evening.Now!), "Foot"); hero.Position = foot + new Vector2(90, -20); Use(hero.Items.OfType<Pickaxe>().First(), foot - new Vector2(0, 20)); yield return 20;
        foreach (int w in Join(Threat.Fire, "water")) yield return w; var can = hero.Items.OfType<WateringCan>().First(); can.WaterLeft = 30; yield return 5; Tell("aside"); foreach (int w in this.Hear("thirsty")) yield return w; yield return 30; var mate = Game1.currentLocation.farmers.First(f => !f.IsLocalPlayer); hero.Position = mate.Position + new Vector2(80, 0); int was = can.WaterLeft; Use(can, Utility.PointToVector2(mate.StandingPixel)); yield return 20; this.Check("the guest lost just as much and dropped it on the ground", was - can.WaterLeft == 9, $"{was} → {can.WaterLeft}");
        can.WaterLeft = 5; yield return 5; var barrel = ValleyExchange.Saga.Raids.Flow.Center(YardPlan.Barrels[0]); hero.Position = barrel + new Vector2(-32, 70); Use(can, barrel); yield return 10; this.Check("the guest scooped a bucket, not the whole can", can.WaterLeft == 15, $"{can.WaterLeft}"); Tell("dipped");
        foreach (int w in Join(Threat.Theft, "chief")) yield return w; foreach (int w in this.Duel(false, "duel", new())) yield return w; foreach (int w in Join(Threat.Crops, "mother")) yield return w; foreach (int w in this.Duel(false, "slime", new())) yield return w; foreach (int w in this.Hear("over")) yield return w; yield return 30; this.Check("clean on the guest", this.Evening.Now is null && Ours() == 0 && Glows() == 0); Tell("guest-done"); yield return 60;
    }
}
