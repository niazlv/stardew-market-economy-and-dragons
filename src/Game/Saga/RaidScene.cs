using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Menus;
using StardewValley.Monsters;
using StardewValley.Tools;
using ValleyExchange.Core;
using ValleyExchange.Net;
using ValleyExchange.Saga.Raids;
using ValleyExchange.UI;

namespace ValleyExchange.Saga;

/// <summary>
/// An evening raid the player came out to: reminds them, starts the right scene, reports the result to the core and cleans up.
/// What happens inside is decided by the classes in Raids; here it's when to start, what to do if the player left, and what to show on screen.
/// With several players there's one raid for all: the farm host runs it while at least someone is on site, and sends snapshots there. A guest doesn't start or end a raid, only sees it.
/// </summary>
internal sealed class RaidScene
{
    private const int Remind = 1700, Start = 1900, End = 2300;
    /// <summary>Here means this machine's player is in the raid, live means the raid is running in front of at least someone.</summary>
    private readonly SagaHost host; private Raid? raid; private bool here, live, music; private float leftAt; private RaidPlan? reminded, called, cried;
    /// <summary>Who beat off how much, for the results screen. We don't list a lone name there.</summary>
    internal sealed record Fighter(string Name, int Count);
    /// <summary>Results on screen after the raid. The guest gets them ready-made: they have no market of their own.</summary>
    internal sealed record Tale(Threat Threat, int Saved, int Total, int Lost, int Helped, double Share, List<Fighter> Crew);
    private Tale? outcome; private float shown;
    // Raid mail. A snapshot is self-contained: the guest both builds the scene from it and catches it up.
    private sealed record Snap(Brief Brief, byte[] Data);
    private sealed record Gesture(int No, Raid.Hand Hand);
    private sealed record Word(bool Call, Threat Threat, string Boss);
    private Brief? brief; private int count, pause, broken = -1; private float silence; private readonly HashSet<long> crew = new();
    /// <summary>A snapshot every this many frames; after this many seconds of silence the guest considers the raid gone.</summary>
    private const int Every = 8; private const float Silence = 5;
    /// <summary>For the log and checks: how many snapshots went out, their total and largest size.</summary>
    internal (int Count, long Bytes, int Most) Sent;

    public RaidScene(SagaHost host)
    {
        this.host = host; RaidHooks.Live = null; RaidHooks.Install(host.Mod); var link = host.Link;
        link.Hear<Snap>("raid-frame", (from, f) => { if (FromHost(from)) this.OnFrame(f); });
        link.Hear<Tale>("raid-end", (from, t) => { if (!FromHost(from)) return; bool seen = this.here; this.Shed(); this.Tell(t, seen); });
        link.Hear<int>("raid-drop", (from, _) => { if (FromHost(from)) this.Shed(); });
        link.Hear<Word>("raid-word", (from, w) => { if (FromHost(from) && host.ActionAllowed) this.Hearken(w); });
        link.Hear<Gesture>("raid-hand", (from, g) => { if (Link.Leads && this.live && this.raid is { } now && now.No == g.No) now.Take(g.Hand, from); });
        link.Hear<bool>("raid-ask", (from, _) => { if (Link.Leads && this.host.ActionAllowed && this.host.Market.RaidTonight is { } plan && Game1.timeOfDay >= Remind && Game1.timeOfDay < End) link.Send("raid-word", this.Tidings(plan, Game1.timeOfDay >= Start), from); });
        if (!Link.Leads) link.Send("raid-ask", true, Game1.MasterPlayer.UniqueMultiplayerID); // Joined mid-evening: there may already be a call for help.
    }
    private static bool FromHost(long from) => !Link.Leads && from == Game1.MasterPlayer.UniqueMultiplayerID;
    /// <summary>A raid is running and the player is taking part in it.</summary>
    public bool Active => this.raid != null && this.here;
    internal Raid? Now => this.raid;
    /// <summary>Somebody is fighting the raid off right now, not necessarily the host. A guest only knows about their own.</summary>
    internal bool Running => Link.Leads && this.raid != null && this.live;

    private static GameLocation? PlaceOf(Threat threat) => threat == Threat.Crops ? Game1.getFarm() : Yard.Place;
    /// <summary>The guest's location is new after every warp, so we recognize it by name.</summary>
    private static bool Fits(Threat threat, GameLocation place) => threat == Threat.Crops ? place is Farm : place.NameOrUniqueName == Yard.Name;
    private static string PlaceName(Threat threat) => T.Get(threat == Threat.Crops ? "raid.place.farm" : "raid.place.yard");
    /// <summary>How many scene seconds have passed by the game clock: ten minutes is seven seconds.</summary>
    private static float SinceStart => (Utility.ConvertTimeToMinutes(Game1.timeOfDay) - Utility.ConvertTimeToMinutes(Start)) * .7f + Game1.gameTimeInterval / (float)Math.Max(1, Game1.realMilliSecondsPerGameTenMinutes) * 7;

    // ───── Time ─────

    /// <summary>Every 10 game minutes.</summary>
    public void OnTime(int time)
    {
        if (!Link.Leads) return; if (time >= End) { if (this.raid != null) this.Finish(true); return; }
        if (this.raid != null || this.host.Market.RaidTonight is not { } plan || PlaceOf(plan.Threat) is not { } place) return;
        if (time >= Remind && time < Start && this.reminded != plan) { this.reminded = plan; var word = this.Tidings(plan, false); this.Hearken(word); this.host.Link.Send("raid-word", word); }
        if (time >= Start) this.Call(plan, place);
    }
    /// <summary>Calls for help those who aren't on site: each one once per raid.</summary>
    private void Call(RaidPlan plan, GameLocation place)
    {
        var word = this.Tidings(plan, true); if (this.called != plan && Game1.currentLocation != place) { this.called = plan; this.Hearken(word); }
        if (this.cried != plan) { this.cried = plan; this.host.Link.Send("raid-word", word); }
    }
    private Word Tidings(RaidPlan plan, bool call) => new(call, plan.Threat, this.host.Market.Saga.Arc!.Boss);
    /// <summary>A reminder or call for this machine's player: everyone has their own bag.</summary>
    private void Hearken(Word word)
    {
        if (word.Call) { if (Game1.currentLocation is { } at && Fits(word.Threat, at)) return; Say(T.Get("raid.call", new { place = PlaceName(word.Threat) }), HUDMessage.error_type); Game1.playSound("crow"); return; }
        Say(T.Get($"raid.remind.{Kind(word.Threat)}", new { who = T.Boss(word.Boss) })); if (Unarmed(word.Threat) is { } lack) Say(T.Get(lack), HUDMessage.error_type);
    }
    private static string Kind(Threat threat) => threat.ToString().ToLowerInvariant();
    private static void Say(string text, int icon = HUDMessage.newQuest_type) => Game1.addHUDMessage(new Line(text, icon, 9));
    /// <summary>What's missing from the bag for tonight's raid; null means it's all there.</summary>
    private static string? Unarmed(Threat threat)
    {
        bool Has<TItem>() => Game1.player.Items.Any(i => i is TItem); bool blade = Game1.player.Items.Any(i => i is Slingshot || (i is MeleeWeapon w && !w.isScythe()));
        return threat switch { Threat.Fire => Has<WateringCan>() ? null : "raid.lack.can", Threat.Frost => blade || Has<Pickaxe>() ? null : "raid.lack.pick", _ => blade ? null : "raid.lack.blade" };
    }

    public void Update(GameTime time)
    {
        float dt = (float)Math.Min(.05, time.ElapsedGameTime.TotalSeconds); if (this.outcome != null && (this.shown += dt) > 8) this.outcome = null;
        // When passing out, the warp event is late, so we notice the departure ourselves too.
        if (this.here && this.raid is { } left && Game1.currentLocation is { } now && !ReferenceEquals(now, left.Place)) this.OnWarped(left.Place, now);
        bool away = Game1.eventUp || Game1.farmEvent != null || Game1.killScreen; if (!Link.Leads) { this.Watch(dt, away); return; }
        // Paid them off, diverted the raid to a rival, or the evening ended while the player wasn't around.
        if (this.raid is { } old) { if (!ReferenceEquals(this.host.Market.RaidTonight, old.Plan)) { this.Drop(); return; } if (Game1.timeOfDay >= End) { this.Finish(true); return; } }
        if (this.raid is null) { if (Game1.timeOfDay >= Start && Game1.timeOfDay < End && this.host.Market.RaidTonight is { } plan && PlaceOf(plan.Threat) is { } place && Muster(place, away) is > 0 and var first) this.Begin(plan, place, first); else return; }
        var raid = this.raid!; int here = Muster(raid.Place, away); if (here == 0) { if (this.live && !(away && ReferenceEquals(Game1.currentLocation, raid.Place))) this.Abandon(); return; }
        bool me = !away && ReferenceEquals(Game1.currentLocation, raid.Place), enter = me && !this.here; if (enter) { this.here = raid.Here = true; RaidHooks.Live = raid; this.crew.Add(Link.Me); }
        foreach (var who in raid.Place.farmers) if (!who.IsLocalPlayer) this.crew.Add(who.UniqueMultiplayerID); raid.Watched = here > (me ? 1 : 0); if (here > raid.Crowd) { raid.Enlist(here); this.brief = this.brief! with { Crowd = here }; }
        if (!this.live) { this.live = true; raid.Return(Math.Max(0, SinceStart - this.leftAt)); } if (enter) this.Play();
        raid.Tick(dt); if (raid.Over) this.Finish(false); else this.Cast(raid);
    }

    /// <summary>How many players are at the raid site right now.</summary>
    private static int Muster(GameLocation place, bool away) => (!away && ReferenceEquals(Game1.currentLocation, place) ? 1 : 0) + place.farmers.Count(f => !f.IsLocalPlayer);

    private void Begin(RaidPlan plan, GameLocation place, int crowd)
    {
        // A latecomer finds what's left: the scene lives through the missed time at once.
        Sweep(); this.outcome = null; this.crew.Clear(); this.Sent = default; this.pause = 0; this.brief = Brief.Of(this.host.Market, plan, ++this.count + plan.Day * 100, crowd); this.raid = Raid.Make(this.host, this.brief, place);
        this.leftAt = 0; this.here = this.live = false; if (ReferenceEquals(Game1.currentLocation, place)) Game1.playSound(plan.Final ? "thunder" : "crow"); if (!this.host.Link.Alone) this.Call(plan, place);
    }

    /// <summary>A snapshot for those on site.</summary>
    private void Cast(Raid raid)
    {
        if (!raid.Watched || --this.pause > 0) return; this.pause = Every; var data = raid.Write(); this.Sent = (this.Sent.Count + 1, this.Sent.Bytes + data.Length, Math.Max(this.Sent.Most, data.Length)); var frame = new Snap(this.brief!, data);
        foreach (var who in raid.Place.farmers) if (!who.IsLocalPlayer) this.host.Link.Send("raid-frame", frame, who.UniqueMultiplayerID);
    }

    // ───── Guest ─────

    private void OnFrame(Snap frame)
    {
        if (!this.host.ActionAllowed || Game1.currentLocation is not { } place || !Fits(frame.Brief.Plan.Threat, place) || this.broken == frame.Brief.No) return;
        try
        {
            if (this.raid is not { } raid || raid.No != frame.Brief.No || !ReferenceEquals(raid.Place, place))
            {
                this.Shed(); raid = Raid.Make(this.host, frame.Brief, place); raid.Leads = false; raid.Here = true; int no = raid.No; long master = Game1.MasterPlayer.UniqueMultiplayerID; raid.Post = hand => this.host.Link.Send("raid-hand", new Gesture(no, hand), master);
                this.raid = raid; this.here = this.live = true; this.outcome = null; RaidHooks.Live = raid; this.Play(); Game1.playSound(raid.Plan.Final ? "thunder" : "crow");
            }
            raid.Read(frame.Data); this.silence = 0;
        }
        catch (Exception e) { this.broken = frame.Brief.No; this.host.Mod.Monitor.Log($"Couldn't read the raid snapshot, the raid isn't visible on this machine: {e}", LogLevel.Error); this.Shed(); }
    }
    private void Watch(float dt, bool away) { if (this.raid is not { } raid) return; if ((this.silence += dt) > Silence) { this.Shed(); return; } if (!away) raid.Tick(dt); }
    /// <summary>Puts out the raid on the guest side. We don't touch the monsters: they're the host's, and removing them would reach everyone.</summary>
    private void Shed() { if (Link.Leads || this.raid is not { } raid) return; this.raid = null; this.here = this.live = false; raid.Dispose(false); RaidHooks.Live = null; this.Hush(); }

    // ───── End ─────

    private void Play() { string track = this.raid!.Music; if (!Game1.soundBank.Exists(track)) return; Game1.changeMusicTrack(track, false, StardewValley.GameData.MusicContext.Event); this.music = true; }
    private void Hush() { if (!this.music) return; this.music = false; Game1.stopMusicTrack(StardewValley.GameData.MusicContext.Event); }

    public void OnWarped(GameLocation from, GameLocation to)
    {
        if (this.raid is not { } raid || !this.here || ReferenceEquals(to, raid.Place)) return; if (!Link.Leads) { this.Shed(); return; }
        this.here = raid.Here = false; RaidHooks.Live = null; raid.Dim(); this.Hush(); if (!raid.Place.farmers.Any(f => !f.IsLocalPlayer)) this.Abandon();
    }
    /// <summary>Nobody left on site: the visitors go about their business without witnesses until someone comes back.</summary>
    private void Abandon() { this.live = false; this.leftAt = SinceStart; this.raid!.Watched = false; this.raid.Leave(); }

    /// <summary>Tallies the result and reports to the core: exactly once per raid, while it's still the same day.</summary>
    private void Finish(bool quiet, bool night = false)
    {
        if (this.raid is not { } raid) return; this.raid = null; bool seen = this.here; this.here = this.live = false; raid.Settle(); double score = raid.Score; raid.Dispose(seen && !quiet); RaidHooks.Live = null; this.Hush();
        this.host.Market.ReportScene(score); this.host.Mod.Monitor.Log($"Raid {raid.Key}: strength {raid.Plan.Strength}, total {raid.Total}, saved {raid.Saved}, lost {raid.Lost}, taken by defense {raid.Helped}, share {score:0.00}, {raid.Clock:0} s.{(raid.Crowd < 2 ? "" : $" Players {raid.Crowd}: {string.Join(", ", raid.Deeds.Select(d => $"{Game1.GetPlayer(d.Key)?.Name} {d.Value}"))}.")}{(this.Sent.Count == 0 ? "" : $" Snapshots {this.Sent.Count}, average {this.Sent.Bytes / this.Sent.Count} bytes, largest {this.Sent.Most}.")}", LogLevel.Debug);
        var tale = new Tale(raid.Plan.Threat, raid.Saved, raid.Total, raid.Lost, raid.Helped, score, this.crew.Count < 2 ? new() : this.crew.Select(id => new Fighter(Game1.GetPlayer(id)?.Name ?? "?", raid.Deeds.GetValueOrDefault(id))).OrderByDescending(f => f.Count).Take(4).ToList());
        foreach (long id in this.crew) if (id != Link.Me) { if (night) this.host.Link.Send("raid-drop", 0, id); else this.host.Link.Send("raid-end", tale, id); } if (this.crew.Contains(Link.Me)) this.Tell(tale, seen);
    }
    /// <summary>Results on screen for those who took part, even if they've already left.</summary>
    private void Tell(Tale tale, bool seen) { this.outcome = tale; this.shown = 0; if (seen) Game1.playSound(tale.Share >= .8 ? "questcomplete" : tale.Share >= .4 ? "reward" : "ghost"); }

    /// <summary>No more raid: the visitors leave, there's nothing to report.</summary>
    public void Drop()
    {
        if (this.raid is { } raid) { bool seen = this.here; this.raid = null; this.here = this.live = false; raid.Dispose(seen); if (raid.Leads && Context.IsWorldReady) foreach (long id in this.crew) if (id != Link.Me) this.host.Link.Send("raid-drop", 0, id); } RaidHooks.Live = null; this.Hush();
    }

    public bool OnAction(GameLocation place, Vector2 tile) => this.Active && ReferenceEquals(place, this.raid!.Place) && this.raid.OnAction(Utility.Vector2ToPoint(tile));

    /// <summary>Ends the raid and removes everything from the world. Must happen before saving.</summary>
    public void Clear() { if (Link.Leads) this.Finish(true, true); else this.Shed(); this.outcome = null; this.Hush(); RaidHooks.Live = null; if (Link.Leads) Sweep(); }
    /// <summary>Finds ours by the tag, wherever they are: a monster in a save is a monster forever.</summary>
    private static void Sweep() => Utility.ForEachLocation(place => { place.characters.RemoveWhere(npc => npc is Monster && npc.modData.ContainsKey(Raid.Mark)); return true; });

    // ───── Screen ─────

    public void DrawWorld(SpriteBatch b) { if (this.Active && ReferenceEquals(Game1.currentLocation, this.raid!.Place)) this.raid.PaintTop(b); }

    public void DrawHud(SpriteBatch b)
    {
        if (!Game1.displayHUD) return; if (this.Active) { this.Arrows(b); this.Banner(b); } else if (this.outcome != null) this.Summary(b);
    }

    private static readonly Rectangle Frame = new(384, 373, 18, 18);
    private static void Panel(SpriteBatch b, Rectangle r) => IClickableMenu.drawTextureBox(b, Game1.mouseCursors, Frame, r.X, r.Y, r.Width, r.Height, Color.White, 4f, true);
    private static Color Paint(Threat t) => t switch { Threat.Crops => new(104, 168, 48), Threat.Fire => new(232, 120, 32), Threat.Theft => new(138, 92, 190), _ => new(70, 150, 220) };

    private void Banner(SpriteBatch b)
    {
        var raid = this.raid!; int w = Math.Clamp(Game1.uiViewport.Width * 36 / 100, 500, 580); var r = new Rectangle(12, 12, w, 132); Panel(b, r); // On the left: in the center it would cover the dragon and the doors.
        int left = Math.Max(0, (int)(raid.Length - raid.Clock)); string clock = left > 0 ? $"{left / 60}:{left % 60:00}" : T.Get("raid.last"); int cw = (int)Ui.Size(clock).X; int x = r.X + 24, inner = r.Width - 48;
        if (raid.Plan.Final) { string tag = T.Get("raid.final"); int tw = (int)(Ui.Size(tag).X * .8f) + 20; var box = new Rectangle(r.Right - 24 - cw - 14 - tw, r.Y + 24, tw, 28); Ui.Fill(b, box, Ui.Ink); box.Inflate(-3, -3); Ui.Fill(b, box, Ui.Down); Ui.Text(b, tag, box.X + 7, box.Y - 1, Ui.Paper, scale: .8f); inner -= tw + 10; }
        Ui.Fit(b, T.Get("raid.title." + raid.Key), x, r.Y + 20, inner - cw - 14, Ui.Ink, Ui.Big); Ui.Right(b, clock, r.Right - 24, r.Y + 24, left is > 0 and < 20 ? Ui.Down : Ui.Soft);
        Ui.Fit(b, raid.Hint, x, r.Y + 58, r.Width - 48, Ui.Soft); string text = $"{T.Get("raid.meter." + raid.Key)} {raid.Meter:P0}"; int lw = (int)Ui.Size(text).X; Ui.Text(b, text, x, r.Y + 88, Paint(raid.Plan.Threat).Deeper()); Ui.Meter(b, new Rectangle(x + lw + 14, r.Y + 92, r.Width - 48 - lw - 14, 20), raid.Meter, Paint(raid.Plan.Threat));
    }

    /// <summary>Arrows along the screen edge. Without scouts only the couple of nearest troubles are visible, with them all of them.</summary>
    private void Arrows(SpriteBatch b)
    {
        int room = this.raid!.Scouts switch { 0 => 2, 1 => 4, 2 => 8, _ => 20 }; int vw = Game1.uiViewport.Width, vh = Game1.uiViewport.Height; var middle = new Vector2(vw / 2f, vh / 2f); var used = new List<float>();
        foreach (var goal in this.raid.Goals())
        {
            if (used.Count >= room) break; var at = Utility.ModifyCoordinatesForUIScale(Game1.GlobalToLocal(Game1.viewport, goal.At)); if (at.X > 40 && at.Y > 40 && at.X < vw - 40 && at.Y < vh - 60) continue;
            var way = at - middle; float turn = (float)Math.Atan2(way.Y, way.X); if (used.Any(u => Math.Abs(MathHelper.WrapAngle(u - turn)) < .2f)) continue; used.Add(turn);
            float k = Math.Min((way.X > 0 ? vw - 100 - middle.X : middle.X - 56) / Math.Max(1, Math.Abs(way.X)), (way.Y > 0 ? vh - 150 - middle.Y : middle.Y - 186) / Math.Max(1, Math.Abs(way.Y))); var pos = middle + way * k;
            // The arrow isn't visible under the clock and wallet, so we move it lower.
            if (pos.X > vw - 340 && pos.Y < 340) pos.Y = 340; if (pos.X < 640 && pos.Y < 186) pos.Y = 186; float pulse = (float)Math.Sin(Game1.currentGameTime.TotalGameTime.TotalSeconds * (goal.Loud ? 11 : 4)) * (goal.Loud ? 9 : 4); pos += Vector2.Normalize(way) * pulse;
            var tip = new Vector2(Props.Pointer.Width / 2f, Props.Pointer.Height / 2f); var sheet = Props.Sheet(this.host.Mod); b.Draw(sheet, pos + new Vector2(-4, 4), Props.Pointer, Color.Black * .3f, turn + MathHelper.PiOver2, tip, 4, SpriteEffects.None, .9f); b.Draw(sheet, pos, Props.Pointer, goal.Tint, turn + MathHelper.PiOver2, tip, 4, SpriteEffects.None, .91f);
        }
    }

    private void Summary(SpriteBatch b)
    {
        var o = this.outcome!; float slide = Math.Min(1, this.shown * 3), away = Math.Max(0, this.shown - 7.5f) * 2; int w = Math.Clamp(Game1.uiViewport.Width - 660, 480, 620), h = o.Crew.Count > 1 ? 272 : 196; var r = new Rectangle((Game1.uiViewport.Width - w) / 2, (int)(24 - (h + 64) * (1 - slide) * (1 - slide) - (h + 64) * away), w, h); if (r.Right > Game1.uiViewport.Width - 330) r.X = Math.Max(12, Game1.uiViewport.Width - 330 - w); Panel(b, r);
        var tint = o.Share >= .8 ? Ui.Up : o.Share >= .4 ? Ui.Gold : Ui.Down; Ui.Center(b, T.Get("raid.done." + (o.Share >= .8 ? "good" : o.Share >= .4 ? "half" : "bad")), r.Center.X, r.Y + 22, tint, Ui.Big); float full = Math.Clamp((this.shown - .5f) / 1.2f, 0, 1); double now = o.Share * full * (2 - full);
        Ui.Meter(b, new Rectangle(r.X + 40, r.Y + 74, r.Width - 80 - 84, 24), now, tint); Ui.Right(b, $"{now:P0}", r.Right - 40, r.Y + 70, tint); Ui.Center(b, T.Get($"raid.done.{Kind(o.Threat)}", new { n = o.Saved, total = o.Total, lost = o.Lost }), r.Center.X, r.Y + 108, Ui.Ink); Ui.Center(b, o.Helped > 0 ? T.Get("raid.done.help", new { n = o.Helped }) : T.Get("raid.done.tail"), r.Center.X, r.Y + 142, Ui.Soft);
        if (o.Crew.Count < 2) return; int room = (r.Width - 48) / o.Crew.Count; Ui.Fill(b, new Rectangle(r.X + 40, r.Y + 180, r.Width - 80, 2), Ui.Soft * .4f);
        for (int i = 0; i < o.Crew.Count; i++) { int left = r.X + 24 + room * i; float wide = Math.Min(room - 16, Ui.Size(o.Crew[i].Name).X); Ui.Fit(b, o.Crew[i].Name, left + (int)(room - wide) / 2, r.Y + 188, (int)wide + 1, Ui.Soft); Ui.Center(b, o.Crew[i].Count.ToString(), left + room / 2, r.Y + 218, i == 0 ? tint : Ui.Ink); }
    }
}

internal static class Shades { /// <summary>The same color but darker: for letters on paper.</summary>
    public static Color Deeper(this Color c) => new((int)(c.R * .62f), (int)(c.G * .62f), (int)(c.B * .62f)); }
