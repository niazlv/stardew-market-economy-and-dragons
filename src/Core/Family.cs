using System;
using System.Collections.Generic;
using System.Linq;

namespace ValleyExchange.Core;

/// <summary>Spouse and close friends. They help now and then, not always well, and run their own business themselves:
/// they trade every day, make decisions every Monday, make mistakes, grow or close down.
/// Nobody takes anything from the player's wallet without their consent.</summary>
public sealed partial class Market
{
    public FamilyState Family => this.State.Kin.Count > 0 && this.State.Kin.TryGetValue(this.Actor, out var own) ? own : this.State.Player.Family;
    private readonly Dictionary<long, Dictionary<string, int>> circles = new();
    /// <summary>Each player has their own family, even if the money is shared.</summary>
    private long Person => this.State.Kin.ContainsKey(this.Actor) ? this.Actor : 0;
    private Dictionary<string, int> Friends => this.circles.TryGetValue(this.Person, out var all) ? all : this.circles[this.Person] = new();

    /// <summary>Every morning before AdvanceDay the game reports who the player lives with and who they're friends with at 8 hearts or more.</summary>
    public void SetHousehold(string spouse, int hearts, IEnumerable<(string Name, int Hearts)> close)
    {
        var f = this.Family; if (f.Spouse != spouse) { f.Spouse = spouse; f.Since = this.State.Day; f.LastHelp = this.State.Day; foreach (var s in f.Shops) s.Share = this.ShareOf(s); }
        f.Hearts = spouse == "" ? 0 : hearts; this.circles[this.Person] = close.Where(c => !string.IsNullOrEmpty(c.Name) && c.Name != spouse && c.Hearts >= 8).GroupBy(c => c.Name).ToDictionary(g => g.Key, g => g.First().Hearts);
    }

    public Temper TemperOf(string who) => FamilyCatalog.Tempers.TryGetValue(who, out var t) ? t
        : new(Hash01(who + "nerve"), .3 + .5 * Hash01(who + "sense"), Hash01(who + "pride") * .8, FamilyCatalog.Shops[(int)(Hash01(who + "shop") * FamilyCatalog.Shops.Length)].Id);
    public int HeartsOf(string who) => who == this.Family.Spouse ? this.Family.Hearts : this.Friends.GetValueOrDefault(who);
    public Shop? ShopOf(string who) => this.Family.Shops.FirstOrDefault(s => s.Owner == who && s.Level >= 0);
    private double ShareOf(Shop s) => (s.Owner == this.Family.Spouse ? FamilyCatalog.SpouseShare : 0) + (s.Stake > 0 ? s.Owner == this.Family.Spouse ? FamilyCatalog.StakeBonus : FamilyCatalog.FriendShare : 0);
    private static double FixedCost(Shop s) => FamilyCatalog.Turnover[Math.Max(1, s.Level)] * FamilyCatalog.FixedShare * (s.Focus == "thrift" ? .85 : 1);

    // ───── How the player can help ─────

    /// <summary>You can buy a share while the business is being set up or is less than two weeks old.</summary>
    public int StakeCost(Shop s) => s.Level < 0 || s.Stake > 0 || (s.Level > 0 && this.State.Day - s.Opened >= 14) ? 0 : FamilyCatalog.Stake;
    public int? Join(Shop s, int wallet)
    {
        int cost = this.StakeCost(s); if (cost == 0 || wallet < cost) return null;
        s.Stake = cost; s.Cash += cost; s.Share = this.ShareOf(s); this.Note(null, "joined", s.Owner, s.Kind, cost, mood: 1); return cost;
    }

    /// <summary>Same by the name of the business owner: this way the request can be sent as a message.</summary>
    [Deal(Flow.Pay)] public int? JoinShop(string owner, int wallet) => this.ShopOf(owner) is { } s ? this.Join(s, wallet) : null;
    [Deal(Flow.Pay)] public (int Cost, bool Worked)? HelpShop(string owner, string how, int wallet) => this.ShopOf(owner) is { } s ? this.Help(s, how, wallet) : null;
    [Deal] public bool SetTrust(int trust) { this.Family.Trust = Math.Clamp(trust, 0, 2); return true; }

    /// <summary>Days until the next help.</summary>
    public int HelpWait(Shop s) => Math.Max(0, s.LastHelped + FamilyCatalog.HelpPause - this.State.Day);
    /// <summary>"I'll do it myself!": they won't let you babysit forever, unless the business is sinking.</summary>
    public bool Fed(Shop s) => s.Care >= 2 && s.RedDays == 0;
    public int GiftSize(Shop s) => (int)(Math.Round(FixedCost(s) * 4 / 100) * 100);
    public Sector? NeedsOf(Shop s) => FamilyCatalog.Shop(s.Kind) is var d ? d.Buys ?? d.Sells : null;
    /// <summary>How many goods (in money) are enough for ten days of work.</summary>
    public double SuppliesValue(Shop s) => FamilyCatalog.Turnover[Math.Max(1, s.Level)] * FamilyCatalog.GoodsShare * 6;

    /// <summary>What the business really lacks. The screen hints at it in words rather than answering outright.</summary>
    public string NeedOf(Shop s) => s.Cash < FixedCost(s) * 8 ? "thrift" : s.Fame < 45 ? "price" : "quality";

    /// <returns>Gold to charge; whether it worked; null if you can't help.</returns>
    public (int Cost, bool Worked)? Help(Shop s, string how, int wallet)
    {
        if (s.Level < 1 || this.HelpWait(s) > 0 || this.Fed(s) || !FamilyCatalog.Helps.Contains(how)) return null;
        int cost = 0; bool ok = true;
        if (how == "money") { cost = this.GiftSize(s); if (wallet < cost) return null; s.Cash += cost; }
        else if (how == "goods")
        {
            if (this.NeedsOf(s) is not { } sector) return null; double need = this.SuppliesValue(s);
            var lots = this.Me.Depot.Keys.Where(id => this.defs[id].Sector == sector).OrderBy(id => this.defs[id].BasePrice).ThenBy(id => id, StringComparer.Ordinal).ToList();
            if (lots.Sum(id => (double)this.Me.Depot[id].Count * this.defs[id].BasePrice * this.PriceOf(id)) < need) return null;
            foreach (string id in lots) { if (need <= 0) break; double one = this.defs[id].BasePrice * this.PriceOf(id); int n = Math.Min(this.Me.Depot[id].Count, (int)Math.Ceiling(need / one)); this.Me.BusinessToday -= this.Take(id, n); need -= n * one; }
            s.SuppliesEnd = this.State.Day + 10;
        }
        else if (how == "word") { if (this.Me.Brand < 2) return null; s.Fame = Math.Min(100, s.Fame + 3 + 7 * this.Me.Brand / 100); this.Me.Brand -= 2; }
        else
        {   // Advice: first they have to listen, then it has to be to the point.
            string focus = how["advice.".Length..]; var t = this.TemperOf(s.Owner);
            ok = this.DealDice("advice" + s.Owner).NextDouble() < .45 + .045 * this.HeartsOf(s.Owner) - .4 * t.Pride;
            if (ok) { bool right = focus == this.NeedOf(s); s.Focus = focus; s.Boost = right ? .1 : -.06; s.BoostEnd = this.State.Day + 14; if (right) s.Skill = Math.Min(.4, s.Skill + .03); }
        }
        s.LastHelped = this.State.Day; s.Care += 1; this.Note(null, ok ? "helped-" + how.Split('.')[0] : "ignored", s.Owner, s.Kind, cost, mood: ok ? 1 : 0); return (cost, ok);
    }

    // ───── Every day ─────

    private void Note(DayReport? report, string key, string who, string kind = "", double gold = 0, int count = 0, int mood = 0)
    {
        var note = new FamilyNote { Day = this.State.Day, Key = key, Who = who, Kind = kind, Gold = (int)gold, Count = count, Mood = mood };
        this.Family.Diary.Insert(0, note); if (this.Family.Diary.Count > 50) this.Family.Diary.RemoveAt(50); report?.Family.Add(note);
    }

    /// <summary>Guests' families with shared money: the money goes into it, and each gets their own news.</summary>
    private Dictionary<long, List<FamilyNote>> MoveKin(int day, Dictionary<long, DayReport> reports)
    {
        var notes = new Dictionary<long, List<FamilyNote>>(); long was = this.Actor;
        foreach (long id in this.State.Kin.Keys.Where(id => !reports.ContainsKey(id)).OrderBy(k => k)) { this.Actor = id; var own = new DayReport(); this.MoveFamily(day, own); reports[0].Money += own.Money; notes[id] = own.Family; }
        this.Actor = was; return notes;
    }

    /// <summary>Hands-on tasks are done by the player's machine: it also reports what the spouse did instead of what was planned.</summary>
    [Deal] public bool Amend(string who, string was, string key, string kind, int count)
    {
        if (this.Family.Diary.FirstOrDefault(n => n.Day == this.State.Day && n.Who == who && n.Key == was) is not { } note) return false; note.Key = key; note.Kind = kind; note.Count = count; return true;
    }
    [Deal] public bool Jot(string who, string key, int mood) { this.Note(null, key, who, mood: mood); return true; }

    private void MoveFamily(int day, DayReport report)
    {
        var f = this.Family; var rng = new Random(unchecked(this.State.Seed * 48611 + day * 15485863 + (int)(this.Person ^ (this.Person >> 32)) * 7919));
        foreach (var s in f.Shops.ToList()) if (s.Level == 0) { if (day >= s.Day) { s.Level = 1; s.Opened = day; this.Note(report, "opened", s.Owner, s.Kind); } } else if (s.Level > 0) this.RunShop(s, rng, day, report);
        f.Shops.RemoveAll(s => s.Level < 0 && day - s.Day >= 28);
        this.MaybeOpen(rng, day, report);
        if (f.Spouse != "") this.SpouseHelps(rng, day, report);
    }

    /// <summary>New businesses get started in spring through fall at the start of the week; friends, no more than two at once.</summary>
    private void MaybeOpen(Random rng, int day, DayReport report)
    {
        if (day % 7 != 1) return; var f = this.Family;
        foreach (string who in this.Friends.Keys.OrderBy(k => k, StringComparer.Ordinal).Prepend(f.Spouse))
        {
            bool spouse = who == f.Spouse; double roll = rng.NextDouble();
            if (who == "" || this.Taken(who) || f.Shops.Any(s => s.Owner == who && s.Level >= 0) || f.Rest.GetValueOrDefault(who, -999) > day || (spouse ? day - f.Since < 14 || f.Hearts < 6 : f.Shops.Count(s => s.Level >= 0 && s.Owner != f.Spouse) >= 2)) continue;
            var t = this.TemperOf(who); if (roll > (spouse ? .45 : .12) * (.5 + t.Nerve)) continue;
            // After a failure they try something else: the first time something they love, after that anything.
            int fails = f.Failures.GetValueOrDefault(who); string kind = fails == 0 ? t.Shop : FamilyCatalog.Shops.Where(x => x.Id != t.Shop && f.Shops.All(s => s.Kind != x.Id)).ElementAt(rng.Next(10)).Id;
            var shop = new Shop { Owner = who, Kind = kind, Day = day + FamilyCatalog.Prepare, Cash = FamilyCatalog.Savings * (.8 + .4 * rng.NextDouble()), Idea = .7 + .44 * rng.NextDouble() + .12 * t.Sense + .03 * Math.Min(3, fails) };
            shop.Share = this.ShareOf(shop); f.Shops.Insert(0, shop); this.Note(report, "plans", who, kind);
        }
    }

    /// <summary>There is one villager for everyone: if they already run a business another player knows about, they won't open a second.</summary>
    private bool Taken(string who) => this.State.Kin.Count > 0 && this.State.Kin.Values.Append(this.State.Player.Family).Any(f => f != this.Family && f.Shops.Any(s => s.Owner == who && s.Level >= 0));

    private void RunShop(Shop s, Random rng, int day, DayReport report)
    {
        var def = FamilyCatalog.Shop(s.Kind); var t = this.TemperOf(s.Owner); double turnover = FamilyCatalog.Turnover[s.Level], cost = FixedCost(s);
        s.Wave = .9 * s.Wave + Gauss(rng) * .06; s.Care = Math.Max(0, s.Care - .09); double boost = s.BoostEnd >= day ? s.Boost : 0;
        double demand = s.Idea * def.Seasons[SeasonOf(day)] * (.68 + .5 * s.Fame / 100) * Math.Exp(s.Wave) * (1 + boost) * (def.Sells is { } sells ? Math.Clamp(this.SectorPrice(sells), .7, 1.4) : 1) * (s.Focus == "price" ? 1.03 : 1);
        double goods = FamilyCatalog.GoodsShare * (def.Buys is { } buys ? Math.Clamp(this.SectorPrice(buys), .7, 1.4) : 1) * (s.Focus == "price" ? 1.08 : 1) * (s.SuppliesEnd >= day ? .35 : 1);
        double profit = turnover * demand * (1 - goods) - cost; s.Cash += profit; s.WeekProfit += profit; s.Total += profit; Push(s.History, (int)Math.Round(profit));
        // Fame drifts toward what the venture is worth; low prices attract faster, but won't raise it past a certain point.
        double cap = Math.Min(100, 100 * (s.Idea - .45) + (s.Focus == "quality" ? 14 : 0) + 25 * s.Skill); s.Fame += (cap - s.Fame) * (s.Focus == "price" ? .035 : .02); s.Fame = Math.Clamp(s.Fame, 0, 100);

        if (s.Cash < 0) { if (++s.RedDays == 1) this.Note(report, "crisis", s.Owner, s.Kind, -s.Cash, mood: -1); if (s.RedDays > 16) { this.CloseShop(s, day, report); return; } }
        else s.RedDays = 0;
        if (day % 7 == 0) this.ShopWeek(s, def, t, rng, report);
    }

    /// <summary>Monday: the owner sums up, shares the profit and decides what's next. Doesn't ask the player.</summary>
    private void ShopWeek(Shop s, ShopDef def, Temper t, Random rng, DayReport report)
    {
        double cost = FixedCost(s), reserve = cost * (20 - 8 * t.Nerve), sense = t.Sense + s.Skill;
        if (s.Share > 0 && s.WeekProfit > 0 && s.Cash > reserve)
        {
            int pay = (int)(Math.Min(s.WeekProfit, s.Cash - reserve) * s.Share);
            if (pay >= 20) { s.Cash -= pay; s.Paid += pay; report.Money += pay; this.Me.BusinessToday += pay; this.Note(report, "share", s.Owner, s.Kind, pay, mood: 1); }
        }
        s.WeekProfit = 0; double roll = rng.NextDouble(), slip = .16 * (1.25 - sense), luck = .09;
        if (roll < slip) { double loss = cost * (3 + 6 * rng.NextDouble()); s.Cash -= loss; s.Total -= loss; s.Skill = Math.Min(.4, s.Skill + .05); this.Note(report, "slip-" + rng.Next(4), s.Owner, s.Kind, loss, mood: -1); }
        else if (roll > 1 - luck) { double win = cost * (3 + 5 * rng.NextDouble()); s.Cash += win; s.Total += win; s.Fame = Math.Min(100, s.Fame + 4); this.Note(report, "luck-" + rng.Next(4), s.Owner, s.Kind, win, mood: 1); }

        double month = s.History.TakeLast(14).DefaultIfEmpty().Average();
        if (s.Level < 3 && s.Cash > FamilyCatalog.Turnover[s.Level + 1] * FamilyCatalog.FixedShare * (26 - 14 * t.Nerve) && month > cost * (.22 - .14 * t.Nerve) && s.Fame > 40)
        { s.Level++; s.Cash -= FamilyCatalog.Turnover[s.Level] * FamilyCatalog.FixedShare * 6; s.Fame -= 5; this.Note(report, "grew", s.Owner, s.Kind, count: s.Level, mood: 1); return; }
        // There's still money but it isn't working: the owner admits the venture flopped. Stubborn ones hang on longer, support gives strength.
        if (s.History.Count >= 42 && s.Level == 1 && s.History.TakeLast(28).Average() < -.08 * cost && rng.NextDouble() < (.22 - .14 * t.Pride) * (s.Care > .3 ? .5 : 1)) { this.CloseShop(s, this.State.Day, report); return; }
        if (s.Level > 1 && s.Cash < 0) { s.Level--; this.Note(report, "shrank", s.Owner, s.Kind, count: s.Level, mood: -1); return; }
        // Without advice the owner is more likely to guess right the more sense they have; otherwise they stubbornly stick to the old way.
        if (s.BoostEnd < this.State.Day && rng.NextDouble() < sense * .6) { string need = this.NeedOf(s); if (need != s.Focus) { s.Focus = need; this.Note(report, "turn-" + need, s.Owner, s.Kind); } }
    }

    private void CloseShop(Shop s, int day, DayReport report)
    {
        s.Level = -1; s.Day = day; this.Family.Failures[s.Owner] = this.Family.Failures.GetValueOrDefault(s.Owner) + 1; this.Family.Rest[s.Owner] = day + 35;
        int back = (int)(Math.Max(0, s.Cash) * s.Share); report.Money += back; s.Paid += back; this.Me.BusinessToday += back;
        this.Note(report, "closed", s.Owner, s.Kind, back, day - s.Opened, -1);
    }

    // ───── Help around the house ─────

    /// <summary>Every week or week and a half the spouse takes something on by themselves. A miss can be funny and cheap, but never ruinous.</summary>
    private void SpouseHelps(Random rng, int day, DayReport report)
    {
        var f = this.Family; var p = this.Me; if (f.Trust == 0 || f.Hearts < 4 || day - f.Since < 3 || day - f.LastHelp < 3) return;
        var t = this.TemperOf(f.Spouse); bool busy = this.ShopOf(f.Spouse) is { RedDays: > 0 }, raid = this.RaidTonight != null;
        double chance = raid ? .25 + .5 * t.Nerve : .08 + .015 * f.Hearts; if (rng.NextDouble() > chance * (busy ? .4 : 1)) return;
        bool good = rng.NextDouble() < Math.Min(.92, .5 + .3 * t.Sense + .02 * f.Hearts); int mood = good ? 1 : -1; string who = f.Spouse; f.LastHelp = day;
        if (raid) { var plan = this.RaidTonight!; double help = good ? .12 : .03; plan.Kin = plan.Kin == 0 ? help : 1 - (1 - plan.Kin) * (1 - help); plan.Guards.Add(this.Person); this.Note(report, good ? "guard" : "guard-bad", who, mood: mood); return; }

        var jobs = FamilyCatalog.Chores.Concat(new[] { "word" }).ToList(); var down = this.Down.Where(d => d.Value > day && !this.Tax.Seals.Contains(d.Key)).OrderByDescending(d => d.Value).Select(d => d.Key).FirstOrDefault();
        if (down != null) { jobs.Add("repair"); jobs.Add("repair"); jobs.Add("repair"); } if (p.Diner.Level > 0) jobs.Add("diner"); var lots = p.Depot.Where(d => d.Value.Count >= 8).Select(d => d.Key).OrderBy(k => k, StringComparer.Ordinal).ToList(); if (f.Trust >= 2 && lots.Count > 0) { jobs.Add("trade"); jobs.Add("trade"); jobs.Add("trade"); }
        string job = jobs[rng.Next(jobs.Count)], bad = good ? "" : "-bad";
        switch (job)
        {
            case "repair": if (good) this.Down[down!]--; this.Note(report, job + bad, who, down!, mood: mood); break;
            case "diner": p.Diner.Popularity = Math.Clamp(p.Diner.Popularity + (good ? 4 : -2), 0, 100); this.Note(report, job + bad, who, mood: mood); break;
            case "word": p.Brand += good ? 1.5 : -.5; this.ClampBrand(); this.Note(report, job + bad, who, mood: mood); break;
            case "trade":
            {   // Sells a small batch: if it goes well, above market; if not, gives a discount out of politeness.
                string id = lots[rng.Next(lots.Count)]; int n = Math.Min(p.Depot[id].Count / 8, 60); if (this.Sell(id, n) is not { } sold) break;
                int paid = (int)(sold.Paid * (good ? 1.15 : .8)); p.BusinessToday += paid - sold.Paid; report.Money += paid; this.Note(report, job + bad, who, id, paid, n, mood); break;
            }
            default: this.Note(report, job + bad, who, count: good ? 20 + 4 * f.Hearts : 0, mood: mood); break;
        }
    }
}
