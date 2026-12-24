using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.Json;
using StardewModdingAPI;
using StardewValley;
using ValleyExchange.Core;

namespace ValleyExchange.Net;

/// <summary>
/// The ledger: every deal with the market goes through it. For the host a deal goes through at once, for a guest it's sent as a message to the host, and the reply comes later.
/// Only the host moves money, and only here, so you can't charge twice or forget to charge.
/// </summary>
internal sealed class Ledger
{
    public static readonly JsonSerializerOptions Json = new() { IncludeFields = true };
    private static readonly Dictionary<string, (MethodInfo Method, Flow Money)> Deals = typeof(Market).GetMethods().Where(m => m.GetCustomAttribute<DealAttribute>() != null).ToDictionary(m => m.Name, m => (m, m.GetCustomAttribute<DealAttribute>()!.Money));
    private sealed record Ask(int Id, string Name, string Args); private sealed record Answer(int Id, string Result); private sealed record Income(int Profit);

    private const double MostValue = 3e8;
    private readonly Market market; private readonly Link link; private readonly Dictionary<int, (Action<string> Then, double At)> waiting = new(); private int next;
    /// <summary>A deal is done: time to send the market out. Before a deal you can refresh what the core knows about the player.</summary>
    public event Action? Changed; public event Action<string>? Before;
    /// <summary>Whether a guest may make this deal right now: the host sees what their screen can't.</summary>
    public Func<long, string, bool>? Allows;
    /// <summary>The guest is waiting for the host's reply: the screen takes no new clicks. We don't hold it longer than ten seconds, but we'll accept a later reply too.</summary>
    public bool Busy => this.waiting.Values.Any(w => Now - w.At < 10);

    public Ledger(Market market, Link link)
    {
        this.market = market; this.link = link;
        link.Hear<Ask>("deal", (from, ask) => { if (!Link.Leads) return; string result = "null"; try { if (this.Admits(from) && this.Allows?.Invoke(from, ask.Name) != false) result = this.Run(from, ask.Name, ask.Args); } finally { if (ask.Id != 0) this.link.Send("deal-done", new Answer(ask.Id, result), from); } });
        link.Hear<Answer>("deal-done", (from, done) => { if (Link.FromHost(from) && this.waiting.Remove(done.Id, out var wait)) wait.Then(done.Result); });
        // The host tops up another player's wallet itself, while the player records the earnings in their stats on their own machine.
        link.Hear<Income>("deal-income", (from, income) => { if (Link.FromHost(from) && income.Profit > 0) Game1.player.totalMoneyEarned += (uint)income.Profit; });
    }

    /// <summary>A guest trades only once they have a place here: the same mod version, a family of their own and, with separate wallets, a company. Otherwise the deal would go to the host's company.</summary>
    private bool Admits(long from) => this.link.Trades(from) && this.Settled(from);
    public bool Settled(long who) => this.market.State.Kin.ContainsKey(who) && this.market.State.Partners.ContainsKey(who) == Game1.player.team.useSeparateWallets.Value;
    /// <summary>A refusal comes as null, whatever the method returns.</summary>
    private static T? Read<T>(string result) => result == "null" ? default : JsonSerializer.Deserialize<T?>(result, Json);

    /// <summary>Asks the market for a deal. then gets what the method itself would return; for a guest, when the host replies.</summary>
    public void Do<T>(string name, Action<T?> then, params object?[] args)
    {
        string packed = JsonSerializer.Serialize(args, Json);
        if (Link.Leads) { then(Read<T>(this.Run(Link.Me, name, packed))); return; }
        if (this.Busy) return; int id = ++this.next; this.waiting[id] = (result => then(Read<T>(result)), Now); this.link.Send("deal", new Ask(id, name, packed), Game1.MasterPlayer.UniqueMultiplayerID);
    }
    private static double Now => Game1.currentGameTime.TotalGameTime.TotalSeconds;
    /// <summary>Tells the market about something that already happened: a shop sale. Doesn't wait for a reply and doesn't block the screen.</summary>
    public void Tell(string name, params object?[] args)
    {
        string packed = JsonSerializer.Serialize(args, Json); if (Link.Leads) this.Run(Link.Me, name, packed); else this.link.Send("deal", new Ask(0, name, packed), Game1.MasterPlayer.UniqueMultiplayerID);
    }

    /// <summary>Carries out a deal on the player's behalf and moves their money. Host only.</summary>
    private string Run(long actor, string name, string packed)
    {
        if (!Deals.TryGetValue(name, out var deal)) throw new MissingMethodException(nameof(Market), name); var sent = new Queue<JsonElement>(JsonSerializer.Deserialize<JsonElement[]>(packed)!); int wallet = Purse.Of(actor);
        var args = deal.Method.GetParameters().Select(p => p.Name == "wallet" ? wallet : sent.Count > 0 ? sent.Dequeue().Deserialize(p.ParameterType, Json) : p.DefaultValue).ToArray();
        // One bad number would spread through prices and never leave the save, and pay for a huge batch wouldn't fit in a wallet. A refusal returns the goods.
        if (args.OfType<double>().Any(v => !double.IsFinite(v) || v < 0 || v > MostValue)) return "null";
        object? result; long was = this.market.Actor; this.market.As(actor); try { this.Before?.Invoke(name); this.market.Wallet = wallet; result = deal.Method.Invoke(this.market, args); } finally { this.market.As(was); }
        if (result != null && deal.Money != Flow.None)
        {
            int first = result is ITuple t ? (int)t[0]! : (int)result, second = result is ITuple { Length: > 1 } pair && pair[1] is int profit ? profit : first;
            if (deal.Money == Flow.Pay) this.Move(actor, -first, 0); else if (deal.Money == Flow.Earn) this.Move(actor, first, second); else this.Move(actor, first, 0);
        }
        this.Settle(); this.Changed?.Invoke(); return deal.Method.ReturnType == typeof(void) ? "null" : JsonSerializer.Serialize(result, deal.Method.ReturnType, Json);
    }

    /// <summary>Hands out what others are owed from the deal: the contract bonus, the listing fee. 0 is the farm host.</summary>
    public void Settle() { foreach (var (who, gold, profit) in this.market.TakePayouts()) this.Move(who == 0 ? Link.Me : who, gold, profit); }

    /// <summary>Changes a player's wallet. Profit goes into their stats, a returned investment doesn't.</summary>
    public void Move(long who, int gold, int profit)
    {
        if (gold == 0) return; if (who == Link.Me) { if (gold > 0) Purse.Receive(gold, profit); else Game1.player.Money = Math.Max(0, Game1.player.Money + gold); return; }
        if (Game1.GetPlayer(who) is not { } farmer) return; Game1.player.team.AddIndividualMoney(farmer, Math.Max(gold, -Purse.Of(who))); if (gold > 0 && profit > 0) this.link.Send("deal-income", new Income(Math.Min(gold, profit)), who);
    }
}
