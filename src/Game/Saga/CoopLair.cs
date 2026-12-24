using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Menus;
using ValleyExchange.Core;
using ValleyExchange.Net;
using ValleyExchange.UI;

namespace ValleyExchange.Saga;

/// <summary>
/// A lair for several players. The host is the farm's owner, even if they're somewhere else right now: they let you into the fight, count who's in it, send snapshots and hand out the reward.
/// A guest sees the seal by the host's sign, asks to start, and in the fight runs the boss with the same code and corrects it with snapshots.
/// </summary>
internal sealed partial class Lair
{
    /// <summary>A sign on the map: whose lair is open, where it is and how much health it has. The host names the place: a guest has their own count of days played, and the road to the station may still be closed for them. An empty name means closed.</summary>
    private sealed record Sign(string Boss, string Place, double Health, int Day, long[] Barred);
    private sealed record Plea(string Place, int X, int Y);
    private sealed record Frame(int Fight, float Clock, byte[] Data);
    /// <summary>Everything short: 'hit number N', 'fell', 'here's your loot'.</summary>
    private sealed record Note(string What, int N, bool Yes, string Text);

    /// <summary>A snapshot eight times a second; the follower stays a bit behind so the next one arrives before it's needed.</summary>
    private const float Beat = .125f, Lag = .06f;
    private const string Tag = "ValleyExchange.no";

    private void Listen()
    {
        var link = this.host.Link;
        link.Hear<int>("lair-hello", (from, _) => { if (!Link.Leads) return; link.Send("lair-sign", this.host.ActionAllowed ? this.Now : Shut, from); this.Repay(from); });
        link.Hear<Sign>("lair-sign", (from, sign) => { if (Link.FromHost(from)) this.sign = sign; });
        link.Hear<Plea>("lair-ask", (from, plea) => { if (Link.Leads) this.Admit(from, plea); });
        link.Hear<Frame>("lair-frame", (from, f) => { if (!Link.FromHost(from)) return; if (f.Fight != this.fight) { this.fight = f.Fight; this.frames.Clear(); } this.frames.Enqueue(f); while (this.frames.Count > 20) this.frames.Dequeue(); this.newest = f.Clock; this.arrived = Time; });
        link.Hear<Note>("lair-note", (from, note) => { if (Link.Leads) this.Heed(from, note); else if (Link.FromHost(from)) this.Obey(note); });
    }
    private static double Time => Game1.currentGameTime.TotalGameTime.TotalSeconds;
    /// <summary>Guest to host.</summary>
    internal void Tell(string what, int n) { if (!Link.Leads) this.host.Link.Send("lair-note", new Note(what, n, false, ""), Game1.MasterPlayer.UniqueMultiplayerID); }
    /// <summary>Host to guests.</summary>
    private void Tell(string what, int n, IEnumerable<long> to, bool yes = false, string text = "") { foreach (long id in to.Where(id => id != Link.Me).ToList()) this.host.Link.Send("lair-note", new Note(what, n, yes, text), id); }

    // ───── Sign and entry ─────

    private static readonly Sign Shut = new("", "", 1, 0, Array.Empty<long>()); private Sign? sign; private string posted = ""; private double greeted = -99;
    /// <summary>Who took the Treasurer's gold: they can't come here until morning.</summary>
    private readonly HashSet<long> barred = new(); private int barredDay;
    private Sign Now { get { if (this.barredDay != this.Market.State.Day) { this.barredDay = this.Market.State.Day; this.barred.Clear(); } return this.Market.LairOpen && this.Market.Saga.Arc is { } arc ? new(arc.Boss, PlaceOf(arc.Boss), arc.Health, this.Market.State.Day, this.barred.ToArray()) : Shut; } }
    private Sign? Posted => Link.Leads ? this.Now : this.sign;

    /// <summary>Keeps the sign fresh for guests. Called even when fights are closed: the seal must go out for everyone.</summary>
    internal void Announce()
    {
        if (this.host.Link.Alone) { this.posted = ""; return; }
        if (!Link.Leads) { if (this.greeted < 0 || (this.sign is null && Time - this.greeted > 5)) { this.greeted = Time; this.host.Link.Send("lair-hello", 0, Game1.MasterPlayer.UniqueMultiplayerID); } return; }
        var now = this.host.ActionAllowed ? this.Now : Shut; string key = $"{now.Boss} {now.Place} {now.Health:0.000} {now.Day} {string.Join(",", now.Barred)}"; if (key != this.posted) { this.posted = key; this.host.Link.Send("lair-sign", now); }
    }

    /// <summary>A guest asks to start a fight. We trust not them but what we see ourselves: whether the lair is open and whether they're standing there.</summary>
    private void Admit(long from, Plea plea)
    {
        var now = this.Now; if (this.Active || !this.host.ActionAllowed || now.Boss == "" || Game1.GetPlayer(from) is not { currentLocation: { } here } who || here.NameOrUniqueName != plea.Place || now.Place != plea.Place || this.barred.Contains(from) || !here.isTileOnMap(plea.X, plea.Y)) return;
        this.Open(here, new Point(plea.X, plea.Y), who);
    }

    // ───── Who is in the fight ─────

    private sealed class Fighter { public float Here, Nag; public int Dealt; public bool In, Down, Bought, Stocked; public readonly Queue<(float At, int Damage)> Blows = new(); }
    private readonly Dictionary<long, Fighter> folk = new(); private readonly List<Farmer> present = new(), able = new(); private bool shared, changed, supplies, bargain; private float since; private Action? refused;
    /// <summary>Not just the host is fighting. For a guest, always.</summary>
    public bool Shared => !Link.Leads || this.shared;
    /// <summary>There's someone to fight: otherwise the boss freezes.</summary>
    public bool Manned => this.shared ? this.able.Count > 0 : Hero.health > 0;
    /// <summary>Who is in the lair and on their feet.</summary>
    public List<Farmer> Able => this.able;

    private void Gather(float dt = 0)
    {
        this.present.Clear(); this.able.Clear(); this.since += dt; foreach (var who in Game1.getOnlineFarmers())
        {
            long id = who.UniqueMultiplayerID; bool me = id == Link.Me; if (me ? Game1.currentLocation != this.place : who.currentLocation?.NameOrUniqueName != this.place?.NameOrUniqueName) continue;
            if (!this.folk.TryGetValue(id, out var f)) this.folk[id] = f = new Fighter { Nag = 1 };
            if (this.barred.Contains(id)) { if ((f.Nag -= dt) <= 0) { f.Nag = 5; this.Turn(who, 0); } continue; } // Took the gold and came back: we show them out, they don't count in the fight.
            if (me) f.Down = Hero.health <= 0 || Game1.killScreen; f.Here += dt; this.present.Add(who); if (!f.Down) this.able.Add(who);
        }
        foreach (var (id, f) in this.folk)
        {
            bool here = this.present.Any(p => p.UniqueMultiplayerID == id), stands = here && !f.Down; if (!here) f.Down = false; if (stands == f.In) continue; f.In = stands; this.changed = true; if (!here && !f.Bought && this.able.Count > 0) this.Tell("left", 0, new[] { id });
        }
        this.shared = this.folk.Keys.Any(id => id != Link.Me);
    }
    private void Disband() { this.folk.Clear(); this.present.Clear(); this.able.Clear(); this.shared = this.changed = this.supplies = this.bargain = false; this.refused = null; this.Party = 0; this.since = 0; this.mirror = null; this.fight++; }

    /// <summary>Health for everyone: the average hit of those in the fight, plus 70% for each one after the first. Whoever took the gold stays in the count: it's harder for those left.</summary>
    private int Vigor()
    {
        var all = this.folk.Where(p => p.Value.In).Select(p => Game1.GetPlayer(p.Key)).Where(f => f != null).ToList(); if (all.Count == 0) all.Add(Hero);
        return (int)(all.Average(f => (double)Strength(f!, this.Market.BossPower, this.bossId).Health) * (1 + .7 * (Math.Max(1, this.folk.Values.Count(f => f.In || f.Bought)) - 1)));
    }
    /// <summary>Records who took off how much: the boss picks its victim by this, and the lair picks who gets loot.</summary>
    internal void Count(Farmer who, int dealt) { if (!this.folk.TryGetValue(who.UniqueMultiplayerID, out var f)) return; f.Dealt += dealt; f.Blows.Enqueue((this.since, dealt)); }
    /// <summary>How much was taken off in the last ten seconds.</summary>
    internal float Heat(Farmer who) { if (!this.folk.TryGetValue(who.UniqueMultiplayerID, out var f)) return 0; while (f.Blows.TryPeek(out var old) && old.At < this.since - 10) f.Blows.Dequeue(); return f.Blows.Sum(x => x.Damage); }

    // ───── Host ─────

    private Mirror? mirror; private int fight = 1; private float beat;
    /// <summary>How many snapshots went out, their total and largest size in bytes.</summary>
    internal (int Count, long Bytes, int Most) Traffic;

    /// <summary>A host tick. False means there's no fight anymore.</summary>
    private bool Lead(Boss b, float dt)
    {
        this.Gather(dt); if (this.present.Count == 0 || (!b.Dead && !b.Leaves && (this.able.Count == 0 || Game1.timeOfDay >= 2600))) { this.Finish(); return false; }
        if (this.fallen) { this.fallen = false; this.Sweep(keep: b); } bool here = this.present.Contains(Hero); if (here != this.staged) if (here) this.Raise(b, false); else this.Depart(b);
        if (!this.shared) return true; if (b.ExperienceGained != 0) b.ExperienceGained = 0; this.HandOut();
        if (this.changed) { this.changed = false; if (!b.Dead) { double share = b.Health / (double)Math.Max(1, b.MaxHealth); b.MaxHealth = Math.Max(1, this.Vigor()); b.Health = Math.Clamp((int)Math.Ceiling(share * b.MaxHealth), b.Health > 0 ? 1 : 0, b.MaxHealth); } }
        if (this.bargain && !b.Dead && !b.Leaves && this.Market.Saga.Arc is null) this.Agree();
        if ((this.beat -= dt) > 0) return true; this.beat = Math.Max(0, this.beat + Beat); var others = this.present.Where(f => f != Hero).ToList(); if (others.Count == 0) return true;
        var data = (this.mirror ??= this.Glass()).Write(b); this.Traffic = (this.Traffic.Count + 1, this.Traffic.Bytes + data.Length, Math.Max(this.Traffic.Most, data.Length)); var frame = new Frame(this.fight, b.Clock, data); foreach (var f in others) this.host.Link.Send("lair-frame", frame, f.UniqueMultiplayerID); return true;
    }
    /// <summary>The fight's mirror: what each machine keeps for itself and how to recognize our monster that the game itself carries.</summary>
    internal Mirror Glass() => new(new() { [typeof(SagaHost)] = () => this.host, [typeof(Lair)] = () => this, [typeof(Arena)] = () => this.Ground, [typeof(Footing)] = () => null }, no => this.place?.characters.FirstOrDefault(n => NameOf(n) == no), NameOf);
    private static string? NameOf(NPC n) => n.modData.TryGetValue(Tag, out string no) ? no : null;
    internal static void Label(NPC n, int no) => n.modData[Tag] = no.ToString();

    /// <summary>This fight's supplies, to everyone who entered it.</summary>
    private void HandOut()
    {
        if (!this.supplies) return; foreach (var who in this.present) if (this.folk[who.UniqueMultiplayerID] is { Stocked: false } f) { f.Stocked = true; if (who == Hero) Stock(this.bossId); else this.Tell("supply", 0, new[] { who.UniqueMultiplayerID }, text: this.bossId); }
    }
    /// <summary>Loot to everyone who was in the fight for at least a third of it or landed at least one hit.</summary>
    private void Prizes(Boss b)
    {
        foreach (var (id, f) in this.folk) if (!f.Bought && (f.Dealt > 0 || f.Here >= b.Clock / 3)) { if (id == Link.Me) this.Prize(this.bossId); else if (this.host.Link.Trades(id)) this.Tell("prize", 0, new[] { id }, text: this.bossId); else { if (!this.Market.Board.Prizes.TryGetValue(id, out var owed)) this.Market.Board.Prizes[id] = owed = new(); owed.Add(this.bossId); } }
    }
    /// <summary>The connection dropped before the victory: the trophies waited for their owner.</summary>
    private void Repay(long who) { if (this.Market.Board.Prizes.Remove(who, out var owed)) foreach (string boss in owed) this.Tell("prize", 0, new[] { who }, text: boss); }
    private void Prize(string boss)
    {
        foreach (var (id, n) in Trophies(boss)) { var item = ItemRegistry.Create(id, n); if (!Hero.addItemToInventoryBool(item)) Game1.createItemDebris(item, Hero.getStandingPosition(), -1, null); }
        Hero.gainExperience(Farmer.combatSkill, Lesson); Game1.addHUDMessage(new Line(T.Get("coop.prize", new { boss = T.Boss(boss) }), HUDMessage.achievement_type, 8)); Game1.playSound("reward");
    }

    /// <summary>A guest reports what happened to them.</summary>
    private void Heed(long from, Note note)
    {
        if (this.boss is not { } b || !this.folk.TryGetValue(from, out var f) || Game1.GetPlayer(from) is not { } who) return;
        if (note.What == "hit") b.Struck(who, Math.Clamp(note.N, 0, b.MaxHealth)); else if (note.What == "down") f.Down = true; else if (note.What == "fight") { if (from == this.Party) this.refused?.Invoke(); } else if (!b.Dead) b.Heard(who, note.What, note.N);
    }

    // ───── Guest ─────

    private readonly Queue<Frame> frames = new(); private double arrived; private float newest; private bool down, mourned, grumbled;

    /// <summary>The game puts the boss into the world: we notice it and give it everything that doesn't travel over the network.</summary>
    private void Seek()
    {
        if (Game1.currentLocation is not { } here || here.characters.OfType<Boss>().FirstOrDefault() is not { } b) return;
        this.RemoveSeal(); b.Adopt(this.host); this.boss = b; this.place = here; this.bossId = b.BossId; this.mirror = this.Glass(); this.down = this.mourned = false;
    }
    /// <summary>The fight is over for me: I left, fell, or the boss is gone. We touch nothing in the world, the host cleans up there.</summary>
    private void Quit() { if (this.boss is null) return; this.boss = null; this.place = null; this.mirror = null; this.frames.Clear(); this.Lower(); }

    /// <summary>A follower tick: follows the host's clock and applies each snapshot at exactly the moment it was taken. False means there's nothing to show yet.</summary>
    private bool Follow(Boss b, float dt)
    {
        if (Game1.currentLocation != this.place || !this.place!.characters.Contains(b)) { this.Quit(); return false; } foreach (var n in this.place.characters) if (n is IStage s && s.Host is null) s.Adopt(this.host);
        bool fell = Hero.health <= 0 || Game1.killScreen; if (fell && !this.down) this.Tell("down", 0); this.down = fell;
        if (!b.Ready)
        {   // No fresh snapshot yet, and the tail of the last fight is no start for a new one.
            if (this.frames.Count == 0 || Time - this.arrived > .6) return false; var first = this.frames.Last(); this.frames.Clear(); if (!this.Lay(b, first, true)) return false; this.Ground = new Arena(this.place, b.Field); this.Raise(b, b.Clock < 3 && !b.Dead);
        }
        float want = this.newest + (float)Math.Min(Time - this.arrived, .25) - Lag, off = want - b.Clock, step = dt * Math.Clamp(1 + off * 2, .7f, 1.3f);
        if (Math.Abs(off) > .5f && this.frames.Count > 0) { var last = this.frames.Last(); this.frames.Clear(); this.Lay(b, last, false); }
        while (this.frames.TryPeek(out var f) && f.Clock <= b.Clock + step + 1e-4f)
        {   // We apply a late snapshot and replay what we did after it: we had run ahead.
            this.frames.Dequeue(); float gap = f.Clock - b.Clock; if (gap > 0) { Run(b, gap); step -= gap; } if (this.Lay(b, f, false) && gap < 0) Run(b, -gap);
        }
        if (b.Clock < this.newest + 1) Run(b, step); // The host went silent, so we freeze too.
        if (b.Dead && !this.mourned) { this.mourned = true; this.Mourn(); } return true;
    }
    private static void Run(Boss b, float time) { for (; time > 1e-5f; time -= .034f) { float dt = Math.Min(time, .034f); b.Tick(dt); if (b.Leaves) b.Depart(dt); } }
    private bool Lay(Boss b, Frame f, bool fresh)
    {
        try { this.mirror!.Read(f.Data, b); b.Mended(fresh); return true; }
        catch (Exception x) { if (!this.grumbled) this.host.Mod.Monitor.Log("The fight snapshot didn't apply: " + x, LogLevel.Error); this.grumbled = true; return false; }
    }

    /// <summary>The host tells me what to do.</summary>
    private void Obey(Note note)
    {
        switch (note.What)
        {
            case "supply": Stock(note.Text); break;
            case "prize": this.Prize(note.Text); break;
            case "left": Game1.addHUDMessage(new Line(T.Get("coop.left"), HUDMessage.error_type, 6)); break;
            case "fled": this.Jeer(); break;
            case "exit": this.Expel(note.N); break;
            case "talks": this.Whisper(note.Text); break;
            case "parley": if (this.boss != null) this.Haggle(note.N, note.Yes, () => this.Tell("fight", 0)); break;
        }
    }
    /// <summary>I left, and the others are still fighting.</summary>
    private void Depart(Boss b) { this.Lower(); if (!b.Dead && !this.barred.Contains(Link.Me) && Hero.health > 0) Game1.addHUDMessage(new Line(T.Get("coop.left"), HUDMessage.error_type, 6)); }

    // ───── Talks with the Treasurer ─────

    /// <summary>How many seconds the script waits for an answer. A lone player answers while the game is paused; in co-op it keeps running.</summary>
    public float Patience => this.Shared ? 19 : 1;
    private IClickableMenu? talk; private float talkLeft; private Action? silence;

    /// <param name="silent">What counts as the answer if the menu was closed or time ran out; null means nothing, the script will sort it out.</param>
    private void Ask(string text, List<Response> answers, float seconds, Action<string> then, Action? silent)
    {
        this.place!.createQuestionDialogue(Ui.Safe(Game1.dialogueFont, text), answers.ToArray(), (_, answer) => { this.talk = null; then(answer); }); this.talk = Game1.activeClickableMenu; this.talkLeft = seconds; this.silence = silent;
    }
    private void Talk(float dt) { if (this.talk is null) return; bool shut = Game1.activeClickableMenu != this.talk; if (!shut && (this.talkLeft -= dt) > 0) return; var then = this.silence; this.CloseTalk(); then?.Invoke(); }
    private void CloseTalk()
    {
        if (this.talk != null && Game1.activeClickableMenu == this.talk) { Game1.currentLocation.afterQuestion = null; Game1.currentLocation.lastQuestionKey = null; Game1.dialogueUp = false; Game1.exitActiveMenu(); Hero.CanMove = true; } this.talk = null; this.silence = null;
    }
    /// <summary>You can't put a menu over a menu: we close an open inventory, and if something from it is held in hand, we stay quiet.</summary>
    private static bool FreeHands() { if (Game1.eventUp || Hero.health <= 0) return false; if (Game1.activeClickableMenu is not { } open) return true; if (!open.readyToClose()) return false; Game1.exitActiveMenu(); return true; }

    /// <summary>The Treasurer offers a deal to whoever he's looking at. When playing alone the menu pauses the fight; 'fight' means it goes on.</summary>
    internal bool Parley(Action refused)
    {
        if (!Link.Leads) return true; if (this.boss is null || this.place is null || this.Market.Saga.Arc is not { Demand: > 0 } arc) return false; this.bargain = true;
        var who = this.boss.Prey; this.Party = who.UniqueMultiplayerID; Action no = refused; refused = this.refused = () => { this.Party = 0; no(); }; if (this.shared) { var rest = this.present.Where(f => f != who).ToList(); this.Tell("talks", 0, rest.Select(f => f.UniqueMultiplayerID), text: who.Name); if (rest.Contains(Hero)) this.Whisper(who.Name); }
        if (who == Hero) this.Haggle(arc.Demand, this.Market.CanPartner, refused); else this.Tell("parley", arc.Demand, new[] { who.UniqueMultiplayerID }, this.Market.CanPartner); return true;
    }
    /// <summary>Whoever the Treasurer is talking to: only they can close the chapter in the middle of the fight. 0 means nobody.</summary>
    internal long Party { get; set; }
    private void Whisper(string who) { this.line = T.Get("coop.talks", new { who }); this.lineLeft = 6; }
    private void Haggle(int demand, bool partner, Action refused)
    {
        if (this.Shared && !FreeHands()) { refused(); return; } var answers = new List<Response>(); string gold = T.Gold(demand); bool rich = Hero.Money >= demand;
        if (rich) answers.Add(new Response("buyout", T.Get("lair.parley.buyout", new { gold }))); if (partner) answers.Add(new Response("partner", T.Get("lair.parley.partner"))); answers.Add(new Response("fight", T.Get("lair.parley.fight")));
        string text = T.Get("lair.parley") + (rich ? "" : " " + T.Get("lair.parley.poor", new { gold }));
        // The ledger runs the deal: it takes the money itself, and a guest gets the answer from the host.
        this.Ask(text, answers, this.Shared ? 18 : float.MaxValue, answer =>
        {
            if (answer is "buyout" or "partner") this.host.Exchange.Ledger.Do<int?>(nameof(Market.Settle), cost => { if (cost is not { } paid) { refused(); return; } if (Link.Leads) this.Agree(); Game1.playSound(paid > 0 ? "purchase" : "reward"); }, answer); else refused();
        }, this.Shared ? refused : null);
    }
    /// <summary>Deal made: the boss leaves in peace.</summary>
    private void Agree() { if (this.boss is not { } b) return; this.bargain = false; this.owed = b.Leaves = true; this.Sweep(keep: b); this.lineLeft = 0; }

    /// <summary>Discord: offers me gold to leave.</summary>
    internal void Bribe(int gold, float seconds, Action<bool> answer)
    {
        if (!FreeHands()) { answer(false); return; }
        this.Ask(T.Get("coop.zlatozub.offer", new { gold = T.Gold(gold) }), new() { new("stay", T.Get("coop.zlatozub.stay")), new("take", T.Get("coop.zlatozub.take", new { gold = T.Gold(gold) })) }, seconds, a => answer(a == "take"), () => answer(false));
    }
    /// <summary>Took the gold: the money is theirs, but they're out of the fight until morning.</summary>
    internal void Buy(Farmer who, int gold)
    {
        long id = who.UniqueMultiplayerID; this.host.Exchange.Ledger.Move(id, gold, 0); this.barred.Add(id); if (this.folk.TryGetValue(id, out var f)) { f.Bought = true; f.Nag = 5; } this.Turn(who, gold);
    }
    private void Turn(Farmer who, int gold) { if (who == Hero) this.Expel(gold); else this.Tell("exit", gold, new[] { who.UniqueMultiplayerID }); }
    /// <summary>Takes me out of the lair through the nearest exit.</summary>
    private void Expel(int gold)
    {
        Game1.addHUDMessage(new Line(gold > 0 ? T.Get("coop.zlatozub.bye", new { gold = T.Gold(gold) }) : T.Get("coop.barred"), gold > 0 ? HUDMessage.newQuest_type : HUDMessage.error_type, 7)); var here = Game1.currentLocation;
        var way = here.warps.Where(w => w.TargetName != here.NameOrUniqueName && Game1.getLocationFromName(w.TargetName) != null).MinBy(w => Vector2.Distance(new Vector2(w.X, w.Y), Hero.Tile)); if (way != null) Game1.warpFarmer(way.TargetName, way.TargetX, way.TargetY, false); else Game1.warpHome();
    }

    // ───── Drawing ─────

    /// <summary>Where the trouble is: an arrow above whoever needs rescuing, and if they're off screen or under the clock, at the edge of the free area. For someone marked by an ember, an arrow to the puddle. Drawn over the interface: in the world layer the clock and banners covered it.</summary>
    private void Point(SpriteBatch b, Boss.Plight t)
    {
        if (t.Stage > 2 || t.All) return; bool ember = t.Refuge != Vector2.Zero; if (t.Mine && !ember) return; int w = Game1.uiViewport.Width, h = Game1.uiViewport.Height; float bob = MathF.Round(MathF.Sin((float)Time * 6) * 2) * 4;
        var pos = Utility.ModifyCoordinatesForUIScale(Game1.GlobalToLocal(Game1.viewport, t.Mine ? t.Refuge : t.Who.getStandingPosition())); bool Clock(Vector2 at) => at.X > w - 330 && at.Y < 330; void Arrow(Vector2 at, float turn) => b.Draw(this.Props, at, new Rectangle(176, 56, 11, 10), Color.White, turn, new Vector2(5.5f, 5), 5, SpriteEffects.None, 1);
        if (new Rectangle(40, 60, w - 80, h - 120).Contains((int)pos.X, (int)pos.Y) && !Clock(pos)) { var top = pos + new Vector2(0, -226 * Game1.options.zoomLevel / Game1.options.uiScale + bob); if (!t.Mine && !ember && t.Other is null && top.Y > 230) Arrow(top, 0); return; }
        var mid = new Vector2(w / 2f, h / 2f); var dir = pos - mid; float up = dir.Y < 0 ? mid.Y - 260 : mid.Y - 150, k = Math.Min((mid.X - 110) / Math.Max(1, Math.Abs(dir.X)), Math.Max(40, up) / Math.Max(1, Math.Abs(dir.Y))); var edge = mid + dir * k; if (Clock(edge)) edge.X = w - 330; Arrow(edge + Vector2.Normalize(dir) * bob, MathF.Atan2(dir.Y, dir.X) - MathF.PI / 2);
    }

    /// <summary>What happened and what to do: the caught player gets their own text, the others get theirs. The bar below is the time left.</summary>
    private void DrawTrouble(SpriteBatch b, Boss.Plight t, int x, int y, int width)
    {
        bool mine = t.Mine && !t.All; string key = $"coop.{this.bossId}." + t.Stage switch { 1 => "warn", 2 => "hold", 3 => "saved", _ => "lost" } + (mine && t.Stage < 3 ? ".you" : ""); if (!T.Has(key)) return;
        var other = t.Other is null ? null : t.Who == Hero ? t.Other : t.Who; string text = T.Get(key, new { who = t.All ? t.Names : mine && other != null ? other.Name : t.Who.Name, other = t.Other?.Name ?? "", gold = T.Gold(t.Gold) });
        float show = Math.Clamp(t.Age * 6, 0, 1) * (t.Stage > 2 ? Math.Clamp((2.6f - t.Age) * 3, 0, 1) : 1); int wide = Math.Min(width, 600); text = Game1.parseText(Ui.Safe(Ui.Small, text), Ui.Small, wide - 56); var size = Ui.Small.MeasureString(text); bool timed = t.Stage <= 2; int w = Math.Max(300, (int)size.X + 56), h = (int)size.Y + (timed ? 52 : 34), bx = x + (width - w) / 2;
        // The frame glows red while the trouble lasts and turns green once they're rescued.
        var tone = t.Stage switch { 1 => new Color(255, 226, 170), 2 => Color.Lerp(new Color(255, 206, 176), new Color(255, 150, 130), .5f + .5f * MathF.Sin((float)Time * 9)), 3 => new Color(206, 244, 180), _ => new Color(236, 190, 180) };
        IClickableMenu.drawTextureBox(b, Game1.menuTexture, new Rectangle(0, 256, 60, 60), bx, y, w, h, tone * show, 1, false); Utility.drawTextWithShadow(b, text, Ui.Small, new Vector2(bx + (w - (int)size.X) / 2, y + 18), Ui.Ink * show, shadowIntensity: show); if (!timed) return;
        float left = 1 - Math.Clamp(t.Age / Math.Max(.1f, t.Stage == 1 ? t.Warn : t.Limit), 0, 1); var bar = new Rectangle(bx + 24, y + h - 26, w - 48, 10); Ui.Fill(b, bar, Ui.Ink * show); bar.Inflate(-2, -2); bar.Width = (int)(bar.Width * left); Ui.Fill(b, bar, (t.Stage == 1 ? new Color(240, 180, 60) : new Color(226, 62, 40)) * show);
    }
}
