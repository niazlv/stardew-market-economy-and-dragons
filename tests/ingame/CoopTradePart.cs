// A market for two: HostTrade+GuestTrade have separate wallets, HostShare+GuestShare a shared ledger.
using System; using System.Collections.Generic; using System.IO; using System.Linq; using System.Text.Json;
using Microsoft.Xna.Framework; using StardewModdingAPI; using StardewValley; using StardewValley.Menus;
using ValleyExchange; using ValleyExchange.Core; using ValleyExchange.Net; using SObject = StardewValley.Object;
namespace ExchangeHarness;

public sealed partial class ModEntry
{
    static string Read(string name) => File.ReadAllText(Mark(name));
    static readonly JsonSerializerOptions Flat = new() { IncludeFields = true };
    string Snapshot() => JsonSerializer.Serialize(this.Ex.Market.State, Flat);
    IEnumerable<int> Until(Func<bool> done, int seconds = 10) { for (int i = 0; i < seconds * 20 && !done(); i++) yield return 3; }
    /// Checks the guest's copy against the host's market: both stay quiet for half a second, the host writes his, the guest compares.
    IEnumerable<int> Compare(string at)
    {
        if (Context.IsMainPlayer) { yield return 60; Tell("state-" + at, this.Snapshot()); foreach (int w in this.Hear("same-" + at)) yield return w; yield break; }
        foreach (int w in this.Hear("state-" + at)) yield return w; yield return 45; string theirs = Read("state-" + at), mine = this.Snapshot();
        if (mine != theirs) { int i = 0; while (i < Math.Min(mine.Length, theirs.Length) && mine[i] == theirs[i]) i++; Say($"on the guest: …{mine.Substring(Math.Max(0, i - 80), Math.Min(160, mine.Length - Math.Max(0, i - 80)))}"); Say($"on the host: …{theirs.Substring(Math.Max(0, i - 80), Math.Min(160, theirs.Length - Math.Max(0, i - 80)))}"); }
        this.Check($"the market copy is the same ({at})", mine == theirs, $"{mine.Length / 1024} KB"); Tell("same-" + at);
    }
    static Farmer Visitor => Game1.otherFarmers.Values.First();
    PlayerState HisFirm => this.Ex.Market.As(Visitor.UniqueMultiplayerID, () => this.Ex.Market.Me);

    IEnumerable<int> HostTrade()
    {
        foreach (int w in this.Hosting(1, true)) yield return w; foreach (int w in this.Hear("guest-market")) yield return w; var m = this.Ex.Market; long id = Visitor.UniqueMultiplayerID; var team = Game1.player.team;
        this.Check("a company is set up for the guest", m.Rivals && m.Houses.Count == 2 && m.State.Kin.ContainsKey(id) && m.State.Guests == 1); team.SetIndividualMoney(Visitor, 500_000); Game1.player.Money = 300_000; yield return 30; Tell("rich"); foreach (int w in this.Hear("bought")) yield return w;
        this.Check("the guest's purchases are in the guest's company", this.HisFirm.DepotLevel == 1 && this.HisFirm.Depot.GetValueOrDefault("24")?.Count == 100 && m.Me.DepotLevel == 0); int wallet = team.GetIndividualMoney(Visitor); this.Check("the guest's money adds up", wallet == int.Parse(Read("bought")), $"{wallet}"); this.Check("own things untouched", Game1.player.Money == 300_000);
        foreach (int w in this.Compare("bought")) yield return w;
        // The host flooded the market and the guest sees the price; then takes a good from a listing.
        double v = m.DepthOf("24") * 5, was = m.PriceOf("24"); m.RecordSale("24", v, v * m.SellFactor("24", v), 0); Tell("dump", $"{m.PriceOf("24"):R}"); foreach (int w in this.Hear("posted")) yield return w; int? got = null; this.Ex.Do<int?>(nameof(Market.UpgradeDepot), _ => { }); var post = m.Board.Listings.Single(); int money = Game1.player.Money;
        this.Ex.Do<int?>(nameof(Market.TakeListing), r => got = r, post.Id, 30); this.Check("the guest's listing was taken", got == -30 * post.Price && Game1.player.Money == money + got && m.Lot("24")!.Count == 30, $"{got}"); Tell("taken", post.Price.ToString()); foreach (int w in this.Compare("board")) yield return w;
        foreach (int w in this.Hear("shop")) yield return w; this.Check("the guest's stall sale is credited to the guest", Math.Abs(this.HisFirm.RevenueToday - double.Parse(Read("shop"))) < 1, $"{this.HisFirm.RevenueToday}");
        // Night: each one ships the same good in their own bin.
        Game1.getFarm().getShippingBin(Game1.player).Add(Make("24", 60)); double before = m.Me.RevenueToday, his = this.HisFirm.RevenueToday; Tell("night"); foreach (int w in this.Hear("packed")) yield return w; money = Game1.player.Money; foreach (int w in this.Sleep()) yield return w;
        int mine = m.Me.RevenueHistory[^1] - (int)before, theirs = this.HisFirm.RevenueHistory[^1] - (int)his; this.Check("the host's night income is recorded as paid", Math.Abs(mine - this.shippingTotal) <= 60, $"{mine} and {this.shippingTotal}"); foreach (int w in this.Hear("morning")) yield return w;
        this.Check("the guest's night income is recorded as paid", Math.Abs(theirs - int.Parse(Read("morning"))) <= 60, $"{theirs} and {Read("morning")}"); this.Check("both have the same price, brand included", Math.Abs((double)mine / this.shippingTotal - 1) < .05); foreach (int w in this.Compare("morning")) yield return w;
        // The guest leaves: his company is under management.
        foreach (int w in this.Hear("bye")) yield return w; foreach (int w in this.Until(() => Game1.otherFarmers.Count == 0, 30)) yield return w; yield return 90; this.Check("the one who left is marked", m.Away.Contains(id) && m.Crew == 1); foreach (int w in this.Sleep()) yield return w; this.Check("the day goes on without the guest", m.State.Partners.ContainsKey(id) && m.State.Guests == 0);
        var copy = (Copy)typeof(ValleyExchange.ModEntry).GetField("copy", Any)!.GetValue(this.market)!; Say($"market messages {copy.Traffic.Count}, total {copy.Traffic.Bytes / 1024} KB, largest {copy.Traffic.Largest / 1024} KB; sync {copy.Effort.Total / Math.Max(1, copy.Effort.Count):0.0} ms, worst {copy.Effort.Worst:0.0} ms, times {copy.Effort.Count}"); Tell("host-done");
    }

    IEnumerable<int> GuestTrade()
    {
        foreach (int w in this.Joining()) yield return w; foreach (int w in this.Until(() => this.Opened != null, 20)) yield return w; this.Check("the market is open on the guest", this.Opened != null); var m = this.Ex.Market; var p = Game1.player; foreach (int w in this.Until(() => m.Rivals)) yield return w; this.Check("the guest has their own company", m.Firm == p.UniqueMultiplayerID && m.Me != m.State.Player);
        Tell("guest-market"); foreach (int w in this.Hear("rich")) yield return w; foreach (int w in this.Until(() => p.Money == 500_000)) yield return w; int cost = BusinessCatalog.Depots[1].Cost; int? paid = null, bill = null; bool answered = false;
        this.Ex.Do<int?>(nameof(Market.UpgradeDepot), r => { paid = r; answered = true; }); this.Check("the guest is waiting for a reply", this.Ex.Ledger.Busy && !answered); foreach (int w in this.Until(() => answered)) yield return w; this.Check("the depot is open", paid == cost && m.Me.DepotLevel == 1 && !this.Ex.Ledger.Busy, $"{paid}"); foreach (int w in this.Until(() => p.Money == 500_000 - cost)) yield return w; this.Check("money is charged once", p.Money == 500_000 - cost, $"{p.Money}");
        int asked = m.BuyCost("24", 100); this.Ex.Do<int?>(nameof(Market.Buy), r => bill = r, "24", 100); foreach (int w in this.Until(() => bill != null)) yield return w; this.Check("the price is the one that was on screen", bill == asked && m.Lot("24")?.Count == 100, $"{bill} and {asked}"); foreach (int w in this.Until(() => p.Money == 500_000 - cost - asked)) yield return w;
        bool refused = false; answered = false; this.Ex.Do<int?>(nameof(Market.Buy), r => { refused = r == null; answered = true; }, "24", 100_000); foreach (int w in this.Until(() => answered)) yield return w; this.Check("can't buy extra", refused && p.Money == 500_000 - cost - asked); Tell("bought", p.Money.ToString()); foreach (int w in this.Compare("bought")) yield return w;
        foreach (int w in this.Hear("dump")) yield return w; double price = double.Parse(Read("dump")); foreach (int w in this.Until(() => Math.Abs(m.PriceOf("24") - price) < 1e-9, 5)) yield return w; this.Check("the price dropped for the guest too", Math.Abs(m.PriceOf("24") - price) < 1e-9, $"{m.PriceOf("24"):0.00}");
        this.Ex.Do<int?>(nameof(Market.PostListing), _ => Tell("posted"), true, "24", 50, 40); foreach (int w in this.Hear("taken")) yield return w; int expect = 500_000 - cost - asked + 30 * 40 - (int)Math.Ceiling(30 * 40 * .02); foreach (int w in this.Until(() => p.Money == expect)) yield return w; this.Check("the listing payment arrived", p.Money == expect, $"{p.Money} and {expect}"); foreach (int w in this.Compare("board")) yield return w;
        Bag(Make("188", 30)); int unit = p.Items[0].sellToStorePrice(-1L); double full = m.PriceOf("188"); this.Ex.OnShopSale(p.Items[0], unit, 30); this.Check("the price at the stall sagged right away", m.PriceOf("188") < full); Tell("shop", (unit * 30).ToString()); foreach (int w in this.Hear("night")) yield return w;
        Bag(); Game1.getFarm().getShippingBin(p).Add(Make("24", 90)); yield return 30; Tell("packed"); int day = m.State.Day, money = p.Money; foreach (int w in this.Sleep()) yield return w; int total = this.shippingTotal; foreach (int w in this.Until(() => m.State.Day > day, 20)) yield return w;
        this.Check("the new day arrived", m.State.Day == day + 1 && m.State.Day == Game1.Date.TotalDays); this.Check("the payout matches the shipping screen", p.Money - money == total, $"+{p.Money - money}, screen {total}"); Tell("morning", total.ToString()); foreach (int w in this.Compare("morning")) yield return w;
        this.market.Open(ValleyExchange.Tab.Market); yield return 20; this.shot = "guest-market"; yield return 10; Game1.exitActiveMenu(); Tell("bye"); Game1.ExitToTitle(); while (Context.IsWorldReady) yield return 5; yield return 30;
    }

    IEnumerable<int> HostShare()
    {
        foreach (int w in this.Hosting(1, false)) yield return w; foreach (int w in this.Hear("guest-market")) yield return w; var m = this.Ex.Market; var p = Game1.player; this.Check("shared ledger, one company", !m.Rivals && m.Company && m.Crew == 2); p.Money = 900_000; m.State.Player.DepotLevel = 1; yield return 40; Tell("rich"); foreach (int w in this.Hear("bought")) yield return w;
        this.Check("the guest spent shared money", p.Money == int.Parse(Read("bought")) && m.Lot("24")?.Count == 100, $"{p.Money}");
        // Shared contract: both hand in from their bags.
        m.Board.Deal = new JointDeal { Id = 777, Good = "24", Buyer = Catalog.Buyers[0], Quantity = 40, Factor = 1.2, Start = m.State.Day, Due = m.State.Day + 5, Crew = 2 }; yield return 45; Tell("deal"); foreach (int w in this.Hear("gave")) yield return w; this.Check("the guest's contribution is under their name", m.Board.Deal!.Given.GetValueOrDefault(Visitor.UniqueMultiplayerID) == 25 && m.Board.Deal.Total == 25);
        Bag(Make("24", 50)); int money = p.Money, prize = m.DealPrize(m.Board.Deal, true), count = 0, plain = this.Ex.PlainPrice(p.Items[0]) * 15; this.Ex.GiveFromBag(m.Board.Deal, (n, _) => count = n); this.Check("collected by the two of them", count == 15 && p.Items[0].Stack == 35 && m.Board.Deal == null && m.Board.Feed[0].Key == "deal-all"); this.Check("payment and the whole bonus go to the shared ledger", Math.Abs(p.Money - money - prize - plain * 1.2) <= 2, $"+{p.Money - money}"); foreach (int w in this.Compare("shared order")) yield return w;
        // Dragon: the guest pays the tribute, both get the letter.
        m.State.Player.RevenueTotal = 1e6; m.BeginArc("mytar", m.State.Day, new DayReport()); m.Saga.Arc!.Demand = 12_000; m.Saga.Arc.DemandDay = m.State.Day; p.mailbox.Clear(); yield return 45; Tell("arc"); foreach (int w in this.Hear("paid")) yield return w; this.Check("the guest's tribute closed the chapter", m.Saga.Arc == null && m.Record("mytar").Paid == 1); this.Check("the host has the letter", p.mailbox.Contains("ValleyExchange.mytar.paid")); foreach (int w in this.Compare("tribute")) yield return w;
        money = p.Money; Game1.getFarm().getShippingBin(p).Add(Make("24", 35)); Tell("night"); foreach (int w in this.Hear("packed")) yield return w; foreach (int w in this.Sleep()) yield return w; this.Check("the shared shipping bin is sold", this.shippingTotal > 0 && p.Money > money, $"screen {this.shippingTotal}, ledger +{p.Money - money}"); foreach (int w in this.Compare("morning")) yield return w; Tell("host-done");
    }

    IEnumerable<int> GuestShare()
    {
        foreach (int w in this.Joining()) yield return w; foreach (int w in this.Until(() => this.Opened != null, 20)) yield return w; var m = this.Ex.Market; var p = Game1.player; foreach (int w in this.Until(() => m.Company)) yield return w; this.Check("company shared, family separate", !m.Rivals && m.Me == m.State.Player && m.Family != m.State.Player.Family); Tell("guest-market"); foreach (int w in this.Hear("rich")) yield return w; foreach (int w in this.Until(() => p.Money == 900_000 && m.Me.DepotLevel == 1)) yield return w;
        int asked = m.BuyCost("24", 100); int? bill = null; this.Ex.Do<int?>(nameof(Market.Buy), r => bill = r, "24", 100); foreach (int w in this.Until(() => bill != null && p.Money == 900_000 - asked)) yield return w; this.Check("bought with shared money", bill == asked && p.Money == 900_000 - asked, $"{p.Money}"); Tell("bought", p.Money.ToString()); foreach (int w in this.Hear("deal")) yield return w; foreach (int w in this.Until(() => m.Board.Deal != null)) yield return w;
        Bag(Make("24", 10, 2), Make("24", 15)); int count = 0, got = 0; this.Ex.GiveFromBag(m.Board.Deal!, (n, g) => (count, got) = (n, g)); this.Check("the item left the bag right away", p.Items.All(i => i == null)); foreach (int w in this.Until(() => count > 0)) yield return w; this.Check("the shared order accepted it", count == 25 && got > 0, $"{count} for {got}");
        Bag(Make("24", 5)); bool back = false; this.Ex.Do<int?>(nameof(Market.GiveToDeal), r => back = r == null, 1, 5, 100.0); foreach (int w in this.Until(() => back)) yield return w; this.Check("a wrong number is refused", back); bool nothing = false; this.Ex.DeliverFromBag(new Contract { Id = 12345, Good = "24", Quantity = 5 }, (n, g) => nothing = n == 0 && g == 0); foreach (int w in this.Until(() => nothing)) yield return w; this.Check("the order is already gone, the goods came back", nothing && p.Items.Where(i => i != null).Sum(i => i.Stack) == 5); Tell("gave"); foreach (int w in this.Compare("shared order")) yield return w;
        foreach (int w in this.Hear("arc")) yield return w; foreach (int w in this.Until(() => m.Saga.Arc is { Demand: > 0 })) yield return w; p.mailbox.Clear(); int? paid = null; int money = p.Money; this.Ex.Do<int?>(nameof(Market.PayTribute), r => paid = r); foreach (int w in this.Until(() => paid != null && p.mailbox.Count > 0)) yield return w; this.Check("the tribute is paid", paid == 12_000 && m.Saga.Arc == null, $"{paid}"); this.Check("the guest has the letter", p.mailbox.Contains("ValleyExchange.mytar.paid"), string.Join(",", p.mailbox)); Tell("paid"); foreach (int w in this.Compare("tribute")) yield return w;
        foreach (int w in this.Hear("night")) yield return w; Tell("packed"); int day = m.State.Day; foreach (int w in this.Sleep()) yield return w; foreach (int w in this.Until(() => m.State.Day > day, 20)) yield return w; this.Check("the new day arrived", m.State.Day == day + 1); foreach (int w in this.Compare("morning")) yield return w; foreach (int w in this.Hear("host-done")) yield return w;
    }
}
/// Guest without the mod: HostPlain+BareGuest. The game must keep going, the host's market must count his shipping, fights must close.
public sealed partial class ModEntry
{
    IEnumerable<int> HostPlain()
    {
        foreach (int w in this.Hosting(1, true)) yield return w; foreach (int w in this.Hear("bare-in")) yield return w; yield return 150; var m = this.Ex.Market; var link = this.Ex.Link; this.Check("a player without the mod is found", link.Misfits().Any() || !link.Ready, $"ready {link.Ready}"); this.Check("fights and raids are closed", !link.Ready);
        this.Check("the host is told", Game1.hudMessages.Any(h => h.message.Contains("Гость")), string.Join(" | ", Game1.hudMessages.Select(h => h.message))); this.shot = "bare-host"; yield return 10; m.State.Player.DepotLevel = 1; Game1.player.Money = 50_000; int? bill = null; this.Ex.Do<int?>(nameof(Market.Buy), r => bill = r, "24", 10); this.Check("the host trades as usual", bill > 0 && m.Lot("24")?.Count == 10);
        double was = m.PriceOf("188"); Tell("night"); foreach (int w in this.Hear("packed")) yield return w; foreach (int w in this.Sleep()) yield return w; this.Check("the guest's shipping knocked the price down", m.PriceOf("188") < was, $"{was:0.00} → {m.PriceOf("188"):0.00}"); Tell("host-done"); yield return 60;
    }
    IEnumerable<int> BareGuest()
    {
        foreach (int w in this.Joining()) yield return w; this.Check("the guest doesn't have the mod", this.market == null); Tell("bare-in"); foreach (int w in this.Hear("night")) yield return w; var crop = Make("188", 400); int plain = crop.sellToStorePrice(-1L) * 400, money = Game1.player.Money; Game1.getFarm().getShippingBin(Game1.player).Add(crop); yield return 30; Tell("packed");
        foreach (int w in this.Sleep()) yield return w; this.Check("paid the usual price", Game1.player.Money - money == plain && this.shippingTotal == plain, $"+{Game1.player.Money - money}, usually {plain}"); foreach (int w in this.Hear("host-done")) yield return w;
    }
}
/// Old parts call the order hand-in the old way.
static class OldCalls { public static (int Count, int Paid) DeliverFromBag(this Exchange x, Contract c) { (int, int) r = default; x.DeliverFromBag(c, (n, g) => r = (n, g)); return r; } }
