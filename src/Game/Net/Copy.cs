using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.Json;
using StardewModdingAPI;
using StardewValley;
using ValleyExchange.Core;

namespace ValleyExchange.Net;

/// <summary>Rules the farm host sets for everyone.</summary>
internal sealed class Rules { public MarketSettings Market = new(); public bool Fights, Family; }

/// <summary>
/// The market copy at the guests. The host cuts the state into parts (good, company, news…), compares with what was sent and sends what changed.
/// The guest puts the parts into their copy: screens read it as a normal market, but only the host can change it.
/// </summary>
internal sealed class Copy
{
    private sealed record Whole(string State, string Rules, string? Report); private sealed record Patch(string Parts);

    private readonly ModEntry mod; private readonly Link link; private Dictionary<string, string> sent = new(); private int ticks;
    /// <summary>The guest received the whole market: on joining (without a report) or in the morning.</summary>
    public event Action<MarketState, Rules, DayReport?>? Arrived;
    /// <summary>A guest has joined and is ready to trade: the host sets up their company before sending. If the host can't see their character yet, the guest will ask again.</summary>
    public event Action<long>? Asked;
    /// <summary>The host changed the settings in the middle of the game.</summary>
    public event Action<Rules>? Ruled;
    public void SendRules() => this.link.Send("market-rules", this.mod.HostRules);
    /// <summary>How much was sent in this time: for checks.</summary>
    public (int Count, long Bytes, int Largest) Traffic { get; private set; }
    /// <summary>How many milliseconds sync takes on the host: average and worst.</summary>
    public (int Count, double Total, double Worst) Effort { get; private set; }

    public Copy(ModEntry mod, Link link)
    {
        this.mod = mod; this.link = link;
        link.Hear<string>("market-ask", (from, _) => { if (!Link.Leads || this.mod.Exchange is not { } x) return; this.Asked?.Invoke(from); if (x.Ledger.Settled(from)) this.SendWhole(x.Market, from, null); });
        link.Hear<Whole>("market", (from, w) => { if (Link.FromHost(from)) this.Arrived?.Invoke(Open<MarketState>(w.State), Open<Rules>(w.Rules), w.Report is { } r ? Open<DayReport>(r) : null); });
        link.Hear<Rules>("market-rules", (from, rules) => { if (Link.FromHost(from)) this.Ruled?.Invoke(rules); });
        link.Hear<Patch>("market-part", (from, p) => { if (Link.FromHost(from) && this.mod.Exchange is { } x) Apply(x.Market.State, Open<Dictionary<string, string>>(p.Parts)); });
    }

    // ───── Packing ─────

    private static string Pack<T>(T body)
    {
        using var memory = new MemoryStream(); using (var pack = new DeflateStream(memory, CompressionLevel.Fastest, true)) JsonSerializer.Serialize(pack, body, Ledger.Json); return Convert.ToBase64String(memory.GetBuffer(), 0, (int)memory.Length);
    }
    private static T Open<T>(string packed) { using var pack = new DeflateStream(new MemoryStream(Convert.FromBase64String(packed)), CompressionMode.Decompress); return JsonSerializer.Deserialize<T>(pack, Ledger.Json)!; }

    // ───── Host ─────

    private sealed class Misc { public int Seed, Day, NextId, Guests; public Dictionary<long, int> Purses = new(); }

    /// <summary>Parts of the state. The text is built on demand: syncing everything at once is a whole-frame stutter.</summary>
    private static List<(string Key, Func<string> Text)> Cut(MarketState s)
    {
        var parts = new List<(string, Func<string>)>(); void Add<T>(string key, T part) => parts.Add((key, () => JsonSerializer.Serialize(part, Ledger.Json)));
        foreach (var (id, good) in s.Goods) Add("good:" + id, good); foreach (var (id, firm) in s.Firms) Add("firm:" + id, firm);
        Add("events", s.Events); Add("archive", s.Archive); Add("player", s.Player); Add("board", s.Board); Add("misc", new Misc { Seed = s.Seed, Day = s.Day, NextId = s.NextId, Guests = s.Guests, Purses = s.Purses });
        foreach (var (id, p) in s.Partners) Add("partner:" + id, p); foreach (var (id, f) in s.Kin) Add("kin:" + id, f); Add("partners", s.Partners.Keys.ToList()); Add("kins", s.Kin.Keys.ToList()); return parts;
    }

    public void SendWhole(Market market, long to, DayReport? report)
    {
        this.Push(market); var whole = new Whole(Pack(market.State), Pack(this.mod.HostRules), report is null ? null : Pack(report)); this.link.Send("market", whole, to); this.Count(whole.State.Length);
    }

    /// <summary>Sends everyone what changed since last time.</summary>
    /// <param name="slice">Which share to sync: every Slices-th part, starting from this one. -1 means everything at once.</param>
    public void Push(Market market, int slice = -1)
    {
        if (!Link.Leads) return; if (this.link.Alone) { this.sent.Clear(); return; }
        var watch = System.Diagnostics.Stopwatch.StartNew(); var fresh = new Dictionary<string, string>(); var parts = Cut(market.State);
        for (int i = Math.Max(0, slice); i < parts.Count; i += slice < 0 ? 1 : Slices) { string text = parts[i].Text(); if (!this.sent.TryGetValue(parts[i].Key, out string? old) || old != text) this.sent[parts[i].Key] = fresh[parts[i].Key] = text; }
        if (slice >= 0) { double ms = watch.Elapsed.TotalMilliseconds; this.Effort = (this.Effort.Count + 1, this.Effort.Total + ms, Math.Max(this.Effort.Worst, ms)); }
        if (fresh.Count == 0) return; string packed = Pack(fresh); this.link.Send("market-part", new Patch(packed)); this.Count(packed.Length);
    }
    private const int Slices = 15;
    private void Count(int size) => this.Traffic = (this.Traffic.Count + 1, this.Traffic.Bytes + size, Math.Max(this.Traffic.Largest, size));

    /// <summary>Twice a second: the host's market also changes outside the ledger: shop sales, fights, other mods.</summary>
    public void Update(Market market) { if (++this.ticks % 2 == 0) this.Push(market, this.ticks / 2 % Slices); }

    // ───── Guest ─────

    public void Ask() { this.sent.Clear(); this.link.Send("market-ask", "", Game1.MasterPlayer.UniqueMultiplayerID); }

    private static void Apply(MarketState s, Dictionary<string, string> parts)
    {
        T J<T>(string text) => JsonSerializer.Deserialize<T>(text, Ledger.Json)!;
        foreach (var (key, text) in parts)
        {
            int cut = key.IndexOf(':'); string kind = cut < 0 ? key : key[..cut], id = cut < 0 ? "" : key[(cut + 1)..];
            switch (kind)
            {
                case "good": s.Goods[id] = J<GoodState>(text); break; case "firm": s.Firms[id] = J<FirmState>(text); break;
                case "events": s.Events = J<List<ActiveEvent>>(text); break; case "archive": s.Archive = J<List<ActiveEvent>>(text); break;
                case "player": s.Player = J<PlayerState>(text); break; case "board": s.Board = J<BoardState>(text); break;
                case "partner": s.Partners[long.Parse(id)] = J<PlayerState>(text); break; case "kin": s.Kin[long.Parse(id)] = J<FamilyState>(text); break;
                case "misc": var m = J<Misc>(text); (s.Seed, s.Day, s.NextId, s.Guests, s.Purses) = (m.Seed, m.Day, m.NextId, m.Guests, m.Purses); break;
            }
        }
        // We remove the gone ones last: the list is shorter than the dictionary.
        if (parts.TryGetValue("partners", out string? alive)) { var keep = J<List<long>>(alive); foreach (long gone in s.Partners.Keys.Except(keep).ToList()) s.Partners.Remove(gone); }
        if (parts.TryGetValue("kins", out alive)) { var keep = J<List<long>>(alive); foreach (long gone in s.Kin.Keys.Except(keep).ToList()) s.Kin.Remove(gone); }
    }
}
