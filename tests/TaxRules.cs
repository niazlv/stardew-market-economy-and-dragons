using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using ValleyExchange.Core;

static partial class TaxTests
{
    static string Save(object value) => JsonSerializer.Serialize(value, Json);
    static DayReport Day(Market m) => m.AdvanceDay(Array.Empty<string>());
    static bool Near(double a, double b) => Math.Abs(a - b) < 1e-7;

    static void Rules(List<GoodDef> goods, Action<string, bool, string> check)
    {
        const int cash = 1_000_000;
        string firm = Catalog.Firms[0].Id;
        var small = goods.Where(g => g.Id == "388").DefaultIfEmpty(goods.First()).ToList();
        Market Fresh(int seed = 17, int day = 0, MarketSettings? cfg = null) =>
            new(small, new MarketState { Seed = seed, Day = day }, cfg ?? new MarketSettings { Taxes = true });
        Market Farm()
        {
            var m = new Market(goods, new MarketState { Seed = 17 }, new MarketSettings { Taxes = true });
            m.BuildPlant("dairy", cash);
            return m;
        }
        void Ok(string name, bool pass, string detail = "") => check(name, pass, detail);
        bool Reason(Market m, string key, double before = 0) =>
            m.Tax.Reasons.FirstOrDefault() is { } n && n.Day == m.State.Day && n.Key == key &&
            n.Delta > 0 && Near(m.Tax.Heat, before + n.Delta);

        Disabled();
        Bills();
        Attention();
        Letters();
        Inspection();
        Overlap();
        Moves();
        Verdicts();
        Invitations();
        Persistence();
        Wallet();

        void Disabled()
        {
            var cfg = new MarketSettings();
            var m = Fresh(cfg: cfg);
            var baseline = Fresh(cfg: new MarketSettings());
            m.Tax.Accountant = true;
            m.Tax.Debt = 500;
            bool same = true;
            foreach (var x in new[] { m, baseline })
            {
                x.State.Player.DepotLevel = 1;
                x.Smear(Sector.Vegetables, cash);
                x.Sabotage(firm, cash);
            }
            for (int i = 0; i < 55; i++)
            {
                m.State.Player.BusinessToday = baseline.State.Player.BusinessToday = 2000;
                var r = Day(m);
                var b = Day(baseline);
                same &= Save(r) == Save(b) && Save(m.State.Goods) == Save(baseline.State.Goods) &&
                    Save(m.State.Firms) == Save(baseline.State.Firms) && m.Tax is { Heat: 0, Profit: 0, Bill: null, Audit: null, Reasons.Count: 0 };
            }
            Ok("off: market and money match day by day, no attention or charges", same &&
                !m.InviteAudit() && m.Denounce(firm, cash) == null && m.Tax.Debt == 500);
            cfg.Taxes = true;
            Day(m);
            Ok("after turning on there is no bill for what was missed", m.Tax.Bill == null);

            m = Fresh(day: 27, cfg: cfg);
            m.State.Player.BusinessToday = 20000;
            Day(m);
            cfg.Taxes = false;
            bool blocked = m.Tax.Bill != null && m.File("honest", cash) == null;
            Day(m);
            Ok("turning off with a bill open cancels the payment", blocked && m.Tax is { Bill: null, Hidden: 0, PaidTotal: 0 });

            cfg.Taxes = true;
            m.State.Player.Diner.Level = 1;
            m.InviteAudit();
            cfg.Taxes = false;
            blocked = m.Saga.Down.ContainsKey("diner") && m.Answer("papers", cash) == null;
            var free = Fresh(day: m.State.Day, cfg: cfg);
            free.State.Player.Diner.Level = 1;
            Ok("the audit is turned off before the night's work", blocked && Day(m).Business == Day(free).Business &&
                m.Tax is { Audit: null, Seals.Count: 0 } && !m.Saga.Down.Any());
        }

        void Bills()
        {
            foreach (int profit in new[] { -5000, 5000, 6000, 25000 })
            {
                var m = Fresh();
                m.State.Player.BusinessToday = profit;
                bool early = false;
                for (int i = 1; i < 28; i++) { Day(m); early |= m.Tax.Bill != null; }
                var r = Day(m);
                Ok($"season {profit}, the bill comes only on the 1st", !early && m.Tax.Profit == 0 &&
                    (profit == 25000 ? m.Tax.Bill is { Profit: 25000, Due: 2400, Deadline: 33 } && r.Letters.Contains("inspector.bill") : m.Tax.Bill == null));
            }
            foreach (var (how, cost, heat) in new[] { ("honest", 2400, -15), ("trim", 1440, 11), ("shadow", 360, 26) })
            {
                var m = Fresh();
                m.Tax.Hidden = 37;
                m.Tax.Heat = 20;
                m.Tax.Bill = new() { Due = 2400, Deadline = 6 };
                string old = Save(m.Tax);
                Ok("declaration " + how, m.File("?", cash) == null && m.File(how, cost - 1) == null && Save(m.Tax) == old &&
                    m.FilingCost(how) == cost && m.File(how, cost) == cost && m.File(how, cash) == null &&
                    m.Tax.Hidden == 37 + 2400 - cost && m.Tax.PaidTotal == cost && m.Tax.Heat == 20 + heat &&
                    m.Tax.Reasons.Single().Key == "file-" + how && m.Tax.Reasons[0].Delta == heat);
            }
            var late = Fresh(day: 27);
            late.State.Player.BusinessToday = 25000;
            Day(late);
            bool valid = true;
            for (int i = 0; i < 5; i++) valid &= Day(late).Money == 0 && late.Tax.Bill != null && late.Tax.Hidden == 0;
            var last = Day(late);
            Ok("six days to answer, on the seventh morning a penalty without a charge", valid && last.Money == 0 &&
                late.Tax.Bill == null && Near(late.Tax.Hidden, 2760) && Reason(late, "late"));
        }

        void Attention()
        {
            foreach (bool badge in new[] { false, true })
            foreach (bool accountant in new[] { false, true })
            {
                var m = Fresh();
                if (badge) m.Tax.BadgeUntil = 5;
                m.Tax.Accountant = accountant;
                m.Tax.Bill = new() { Due = 1000 };
                m.File("shadow", cash);
                Ok($"attention eases, badge {badge}, accountant {accountant}", Reason(m, "file-shadow") &&
                    Near(m.Tax.Heat, 26 * (badge ? .5 : 1) * (accountant ? .8 : 1)));
            }
            var x = Fresh(day: 2);
            var smear = x.Smear(Sector.Vegetables, cash);
            Ok("PR", smear != null && Reason(x, smear.Value.Caught ? "smear-caught" : "smear"));
            double heat = x.Tax.Heat;
            var sab = x.Sabotage(firm, cash);
            Ok("sabotage", sab != null && Reason(x, sab.Value.Caught ? "sabotage-caught" : "sabotage", heat));
            x.State.Firms[firm].Owned = 501;
            x.SetPolicy(firm, FirmPolicy.Restrict);
            heat = x.Tax.Heat;
            Day(x);
            Ok("cartel and natural cooling", Reason(x, "cartel", heat - .25));
            x = Fresh();
            x.State.Player.BusinessHistory.AddRange(Enumerable.Repeat(0, 27));
            x.State.Player.BusinessToday = 7000;
            Day(x);
            Ok("profit jump", Reason(x, "growth"));
            for (int i = 0; i < 22; i++)
            {
                x.Tax.Bill = new() { Due = 500 };
                x.File(i < 6 ? "trim" : "shadow", cash);
            }
            Ok("cap and the last 16 reasons", x.Tax.Heat == 100 && x.Tax.Reasons.Count == 16 && x.Tax.Reasons.All(n => n.Key == "file-shadow"));
            for (int i = 0; i < 8; i++) { x.Tax.Bill = new() { Due = 500 }; x.File("honest", cash); }
            Ok("attention doesn't go below zero", x.Tax.Heat == 0);
            bool caught = false;
            for (int seed = 1; seed <= 64 && !caught; seed++)
            {
                x = Fresh(seed);
                x.Saga.Arc = Chapter();
                caught = x.Redirect(firm, cash) is { Caught: true } && Reason(x, "redirect");
            }
            Ok("an exposed false lead", caught);
        }

        void Letters()
        {
            var m = Fresh();
            int price = m.DealCost("denounce");
            string old = Save(m.State);
            Ok("a denunciation with no target or money", price == 3000 && m.Denounce("", cash) == null && m.Denounce("?", cash) == null &&
                m.Denounce(firm, price - 1) == null && Save(m.State) == old);
            bool valid = true;
            var outcomes = new HashSet<(bool, bool)>();
            var byDay = new HashSet<bool>();
            for (int seed = 1; seed <= 64; seed++)
            {
                m = Fresh(seed);
                double quote = m.State.Firms[firm].SharePrice;
                var result = m.Denounce(firm, price)!.Value;
                outcomes.Add((result.Worked, result.Caught));
                byDay.Add(Fresh(1, seed).Denounce(firm, price)!.Value.Worked);
                string after = Save(m.State);
                valid &= result.Cost == price && result == Fresh(seed).Denounce(firm, price) &&
                    Reason(m, result.Caught ? "denounce-caught" : "denounce") && m.Tax.Reasons[0].Firm == firm &&
                    m.Denounce(firm, cash) == null && m.Denounce(Catalog.Firms[1].Id, cash) == null && Save(m.State) == after &&
                    Near(m.State.Firms[firm].SharePrice, quote * (result.Worked ? .86 : 1)) &&
                    (result.Worked ? m.State.Events.Single() is { Kind: "audit-firm", Supply: .6, End: 9 } e && e.Firm == firm : !m.State.Events.Any());
                if (result.Worked)
                {
                    m.State.Player.LastUsed.Clear(); // we check the event ban separately from the pause
                    valid &= m.Denounce(firm, cash) == null && m.DealWait("denounce") == 0;
                }
            }
            Ok("seed and day, price, handwriting, repeat ban, issue and shares", valid && outcomes.Count == 4 && byDay.Count == 2);
            m = Fresh();
            m.Denounce(firm, cash);
            for (int i = 0; i < 13; i++) Day(m);
            bool wait = m.Denounce(firm, cash) == null;
            Day(m);
            Ok("a 14-day denunciation pause", wait && m.Denounce(firm, cash) != null);
        }

        void Inspection()
        {
            var m = Farm();
            m.State.Player.DepotLevel = 1;
            m.State.Player.Diner.Level = 1;
            m.Family.Shops.Add(new() { Owner = "Leah", Kind = "gallery", Level = 1, Share = .2, Stake = 5000 });
            bool valid = m.TaxTargets().SequenceEqual(TaxCatalog.Targets) && m.InviteAudit();
            var a = m.Tax.Audit!;
            for (int i = 0; i < 5; i++)
            {
                string next = a.Next;
                valid &= m.Tax.Audit == a && m.TaxTargets().Contains(a.Target) && !a.Moved &&
                    m.Answer("papers", cash) != null && a.Moved && m.Answer("tea", cash) == null;
                Day(m);
                valid &= i == 4 ? next == "" && m.Tax.Audit == null : next != "" && a.Target == next;
            }
            Ok("five answers one a day, the forecast comes true", valid && a.Turns.Count(t => t.Move == "papers") == 5 && m.Answer("tea", cash) == null);

            foreach (string gone in new[] { "plants", "depot", "family" })
            {
                m = Fresh();
                var p = m.State.Player;
                p.Diner.Level = 1;
                if (gone == "plants") p.Plants.Add(new() { Id = "dairy", Level = 1 });
                if (gone == "depot") p.DepotLevel = 1;
                if (gone == "family") m.Family.Shops.Add(new() { Owner = "Leah", Kind = "gallery", Level = 1, Share = .2 });
                m.InviteAudit();
                a = m.Tax.Audit!;
                a.Next = gone;
                p.Plants.Clear();
                p.DepotLevel = 0;
                m.Family.Shops.Clear();
                Day(m);
                bool replaced = a.Target == "diner" && a.Next == "diner" && !m.DepotSealed;
                p.Diner.Level = 0;
                Day(m);
                Ok("disappears " + gone + ", then the last target", replaced && a.Target == "" && a.Next == "" && !m.Tax.Seals.Any() && !m.Saga.Down.Any());
                for (int i = 0; i < 6; i++) Day(m);
                Ok("skipping answers without property " + gone, m.Tax.Audit == null && m.Tax.LastAudit == 5);
            }

            m = Fresh();
            m.State.Player.DepotLevel = 1;
            string id = small.First().Id;
            m.Deposit(id, 3);
            m.InviteAudit();
            m.Tax.Audit!.Next = "depot";
            Day(m);
            var off = Load(small, Save(m.State), false);
            Ok("loading without taxes opens the depot", !off.DepotSealed && off.Tax.Audit == null && off.Buy(id, 1, cash) != null);
            bool sealedDepot = m.DepotSealed && m.Buy(id, 1, cash) == null && m.Sell(id, 1) == null && m.Withdraw(id, 1, cash) == 0;
            Day(m);
            Ok("the depot seal lasts a day, your own stays available", sealedDepot && !m.DepotSealed && m.Buy(id, 1, cash) != null && m.Sell(id, 1) != null);

            m = Farm();
            m.InviteAudit();
            m.State.Player.Diner.Level = 1;
            m.Tax.Audit!.Next = "diner";
            bool plant = m.Tax.Audit.Plant == "dairy" && m.Saga.Down["dairy"] == 1 && m.Tax.Seals.SequenceEqual(new[] { "dairy" });
            Day(m);
            bool diner = m.Saga.Down.Count == 1 && m.Saga.Down["diner"] == 2 && m.Tax.Seals.SequenceEqual(new[] { "diner" });
            Day(m);
            Ok("the workshop and restaurant are sealed for exactly one night", plant && diner && !m.Saga.Down.ContainsKey("diner") && !m.Tax.Seals.Contains("diner"));

            var cfg = new MarketSettings { Taxes = true, Threats = 1 };
            m = Fresh(cfg: cfg);
            m.State.Player.Diner.Level = 1;
            m.Saga.Down["diner"] = 8;
            m.InviteAudit();
            Day(m);
            cfg.Taxes = false;
            Day(m);
            Ok("the audit and turning it off don't shorten calamity downtime", m.Saga.Down.GetValueOrDefault("diner") == 8);
        }

        void Overlap()
        {
            var cfg = new MarketSettings { Taxes = true, Threats = 1 };
            var m = Fresh(cfg: cfg);
            m.State.Player.Diner.Level = 1;
            m.InviteAudit();
            m.Saga.Arc = Chapter();
            m.Saga.Arc.Raids.Insert(0, new() { Day = 0, Threat = Threat.Frost, Strength = 100 });
            var r = Day(m);
            int end = 1 + r.Raid!.PlantDays;
            cfg.Taxes = false;
            Day(m);
            Ok("frost on audit night, removing the seal doesn't fix the restaurant", end > 2 && m.Saga.Down.GetValueOrDefault("diner") == end && !m.Tax.Seals.Any());

            cfg.Taxes = true;
            m = Fresh(cfg: cfg);
            m.State.Player.Plants.Add(new() { Id = "dairy", Level = 1 });
            m.Saga.Arc = Chapter();
            m.InviteAudit();
            m.Tax.Audit!.Case = 100;
            for (int i = 0; i < 4; i++) Day(m);
            m.Saga.Arc.Raids.Insert(0, new() { Day = 4, Threat = Threat.Fire, Strength = 100 });
            end = 5 + Day(m).Raid!.PlantDays;
            bool longer = m.Saga.Down["dairy"] == 15;
            cfg.Taxes = false;
            var restored = new Market(small, JsonSerializer.Deserialize<MarketState>(Save(m.State), Json)!, cfg);
            Ok("after a shutdown and loading without taxes the original repair time remains", longer &&
                end > 5 && restored.Saga.Down.GetValueOrDefault("dairy") == end && !restored.Tax.Seals.Any());

            // The same morning and with the same seed the spouse really takes on an ordinary repair.
            bool repaired = false, intact = true;
            for (int seed = 1; seed <= 128; seed++)
            {
                foreach (bool seal in new[] { false, true })
                {
                    m = Fresh(seed, 4, new() { Taxes = true, Threats = 1 });
                    m.SetHousehold("Abigail", 14, Array.Empty<(string, int)>());
                    m.Family.Since = m.Family.LastHelp = 0;
                    m.Saga.Down["dairy"] = 14;
                    if (seal) m.Tax.Seals.Add("dairy");
                    var day = Day(m);
                    if (seal) intact &= m.Saga.Down["dairy"] == 14 && day.Family.All(n => !n.Key.StartsWith("repair"));
                    else repaired |= m.Saga.Down["dairy"] == 13;
                }
            }
            Ok("the spouse fixes an ordinary breakdown, but not a seal", repaired && intact);
        }

        void Moves()
        {
            foreach (var move in TaxCatalog.Moves)
            {
                var m = Fresh();
                m.State.Player.DepotLevel = 1;
                m.InviteAudit();
                var a = m.Tax.Audit!;
                string id = move.Id;
                bool valid = m.MovesLeft(id) == (id == "confess" ? 0 : move.Limit);
                if (id == "confess") valid &= m.Answer(id, cash) == null;
                if (id == "snitch") valid &= m.Answer(id, cash) == null && m.Answer(id, cash, "?") == null;
                if (id is "papers" or "tour") valid &= m.MoveRisk(id) == 0;
                valid &= !a.Moved && a.Turns.Count == 0 && m.Answer("?", cash) == null;
                m.Tax.Hidden = 2000;
                valid &= m.MoveRisk(id) == (id switch { "papers" => .4, "tour" => .25, "bribe" => .45, "snitch" => .3, _ => 0 });
                foreach (string at in TaxCatalog.Targets)
                {
                    a.Target = at;
                    valid &= Near(m.MoveForce(id), move.Force * (move.Best.Contains(at) ? 1.5 : move.Worst.Contains(at) ? .4 : 1));
                }
                a.Target = "depot";
                int first = m.MoveCost(id);
                valid &= first == (id switch { "confess" => 2700, "bribe" => 1500, _ => m.ClubPrice(move.Cost) });
                for (int i = 0; i < move.Limit; i++)
                {
                    int cost = m.MoveCost(id);
                    a.Case = 50;
                    valid &= cost == first * (i + 1) && m.MovesLeft(id) == move.Limit - i && m.Answer(id, cost - 1, firm) == null;
                    var answer = m.Answer(id, cost, firm);
                    valid &= answer?.Cost == cost && a.Case is >= 0 and <= 100 && (answer?.Good == true ? a.Case < 50 : a.Case > 50);
                    if (id == "confess") valid &= a.Confessed && m.Tax.Hidden == 0 && m.Verdict(0) == "remarks";
                    Day(m);
                }
                Ok("price, limit, risk and strength " + id, valid && m.MovesLeft(id) == 0 && m.Answer(id, cash, firm) == null);
            }
            bool bad = false, good = false;
            for (int seed = 1; seed <= 64; seed++)
            {
                var m = Fresh(seed);
                m.State.Player.DepotLevel = 1;
                m.InviteAudit();
                var a = m.Tax.Audit!;
                a.Case = 99;
                if (m.Answer("bribe", cash) is { Good: false })
                {
                    Day(m);
                    bad |= a.Case == 100 && m.Tax.Reasons.First().Key == "bribe" && Near(m.Tax.Heat, 14.75);
                }
                else
                {
                    Day(m);
                    a.Case = 1;
                    good |= m.Answer("papers", cash) is { Good: true } && a.Case == 0;
                }
            }
            Ok("a bribe gets exposed, the case bounds hold on reply and in the morning", bad && good);
        }

        void Verdicts()
        {
            var m = Fresh();
            Ok("bounds 15, 40, 70", m.Verdict(15) == "clean" && m.Verdict(15.01) == "remarks" &&
                m.Verdict(40) == "remarks" && m.Verdict(40.01) == "fine" && m.Verdict(70) == "fine" && m.Verdict(70.01) == "crush");
            m.Tax.Hidden = .5;
            Ok("with underpayment there is no clean result", m.Verdict(0) == "remarks");
            foreach (int wallet in new[] { -100000, 0, 3, 403, 100000 })
            {
                m = Fresh();
                m.Wallet = wallet;
                m.Tax.Hidden = 1000;
                m.State.Player.DepotLevel = 1;
                m.InviteAudit();
                for (int i = 0; i < 4; i++) Day(m);
                m.Tax.Audit!.Case = 45;
                int fine = 1500 + (int)(.012 * Math.Max(wallet, 0));
                int now = Math.Min(fine, Math.Max(wallet, 0) / 4);
                var r = Day(m);
                Ok($"fine at wallet {wallet}", r.Letters.Contains("inspector.fine") && r.Money == -now &&
                    m.Tax.FineGold == fine && m.Tax.Debt == fine - now && m.Tax.PaidTotal == now && m.Tax.Hidden == 0);
            }
            m = Farm();
            m.Tax.Debt = 1500;
            m.Tax.LastAudit = 0;
            int left = 1500, done = 0;
            bool valid = true, partial = false;
            for (int i = 0; i < 56; i++)
            {
                var r = Day(m);
                int part = Math.Min(left, Math.Max(0, r.Business) * 3 / 10);
                left -= part;
                partial |= part > 0 && left > 0;
                valid &= r.Money == r.Business - part && m.Tax.Debt == left && m.Tax.PaidTotal == 1500 - left;
                done += r.Saga.Count(n => n.Key == "tax-debt-done");
            }
            Ok("no more than 30% a day, the rest down to zero once", valid && partial && left == 0 && done == 1, $"rest {left}");
            m = Fresh();
            m.Tax.Debt = 10;
            Day(m);
            m.State.Player.Diner.Level = 1;
            Ok("no profit, no payment", Day(m).Business < 0 && m.Tax.Debt == 10);

            m = Farm();
            m.State.Player.Plants.Add(new() { Id = "bakery", Level = 1 });
            m.InviteAudit();
            m.Tax.Audit!.Case = 100;
            for (int i = 0; i < 5; i++) Day(m);
            m.SetHousehold("Abigail", 14, Array.Empty<(string, int)>());
            valid = m.Tax.Lost == 1 && m.State.Player.Plants.Count == 2;
            for (int i = 0; i < 10; i++)
            {
                valid &= m.Saga.Down.Count == 1 && m.Saga.Down.GetValueOrDefault("dairy") == 15 && m.Tax.Seals.Contains("dairy");
                Day(m);
            }
            Ok("shutdown for 10 days, the best workshop, the spouse doesn't lift the seal", valid && !m.Saga.Down.Any() && !m.Tax.Seals.Any());
            m.Tax.Heat = 100;
            m.State.Player.Plants.Clear();
            m.State.Player.DepotLevel = 1;
            m.Tax.Profit = 0;
            valid = true;
            while (m.State.Day < 33) { valid &= !m.CanInvite && !m.InviteAudit() && m.Tax.Audit == null; Day(m); }
            Ok("the pause after a verdict is exactly 28 days", valid && m.CanInvite);
        }

        ArcState Chapter() => new() { Boss = "mytar", Start = 6, Raids = { new() { Day = 10, Strength = 100 } } };

        void Invitations()
        {
            var m = Fresh(17, 6, new() { Taxes = true, Threats = 1 });
            bool blocked = !m.InviteAudit();
            m.State.Player.DepotLevel = 1;
            m.Tax.Bill = new() { Due = 1000, Deadline = 12 };
            blocked &= !m.InviteAudit();
            m.Tax.Bill = null;
            m.Tax.Heat = 100;
            m.Saga.Arc = Chapter();
            Day(m);
            Ok("a chapter rules out a scheduled audit, an invitation weakens Mr. Tithe", blocked && m.Tax.Audit == null &&
                m.InviteAudit() && !m.InviteAudit() && m.NextRaid!.Strength == 60 && m.Saga.Chronicle.Any(n => n.Key == "tax-mytar"));

            foreach (bool invited in new[] { false, true })
            {
                m = Fresh(day: 6);
                m.State.Player.DepotLevel = 1;
                m.Tax.Heat = 100;
                if (invited) m.InviteAudit(); else Day(m);
                bool valid = m.Tax.Audit is { } a && a.Invited == invited && Near(a.Case, 18 + .3 * m.Tax.Heat - (invited ? 6 : 0));
                for (int i = 0; i < 5; i++) { m.Answer("papers", cash); Day(m); }
                int duration = invited ? 84 : 56;
                valid &= m.Badge && m.Tax.Clean == 1;
                m.State.Day += duration - 1;
                valid &= m.Badge;
                Day(m);
                Ok($"badge for {duration} days", valid && !m.Badge);
            }

            bool bounce = false;
            for (int seed = 1; seed <= 256 && !bounce; seed++)
            {
                m = Fresh(seed, 6);
                m.State.Player.DepotLevel = 1;
                Day(m);
                if (!Reason(m, "snitch")) continue;
                string rival = m.Tax.Reasons[0].Firm;
                var honest = Fresh(seed, 6);
                honest.State.Player.DepotLevel = 1;
                honest.Tax.BadgeUntil = 20;
                var r = Day(honest);
                bounce = honest.Tax.Heat == 0 && !honest.Tax.Reasons.Any() && r.Saga.Any(n => n.Key == "tax-bounce" && n.Firm == rival) &&
                    honest.State.Events.Any(e => e.Kind == "audit-firm" && e.Firm == rival) &&
                    Near(honest.State.Firms[rival].SharePrice, .86 * m.State.Firms[rival].SharePrice);
            }
            Ok("a rival's denunciation gives attention, with a badge it goes back to the sender", bounce);
        }

        void Persistence()
        {
            var state = JsonNode.Parse(Save(Farm().State))!;
            bool removed = state["Player"]!.AsObject().Remove("Tax");
            var m = Load(goods, state.ToJsonString());
            Ok("an old save without Tax", removed && Save(m.Tax) == Save(new TaxState()) && m.InviteAudit());
            m.Answer("tea", cash);
            Day(m);
            m.Answer("papers", cash);
            var copy = Load(goods, Save(m.State));
            bool same = copy.Tax.Audit is { Moved: true, Turns.Count: 3 };
            for (int i = 0; i < 60; i++)
            {
                var r = Day(m);
                var b = Day(copy);
                m.Wallet += r.Money;
                copy.Wallet += b.Money;
                same &= Save(r) == Save(b) && m.Wallet == copy.Wallet && Save(m.State) == Save(copy.State);
            }
            Ok("JSON mid-audit, reports and state 60 days in a row", same && m.Tax.LastAudit >= 5);
        }

        void Wallet()
        {
            // In isolation the depot has no income. We check every transition, not just the result of the series.
            bool valid = true;
            int paid = 0;
            for (int seed = 1; seed <= 16; seed++)
            {
                var m = Fresh(seed);
                m.State.Player.DepotLevel = 1;
                m.Wallet = 50000;
                m.Tax.Accountant = seed % 2 == 0;
                var rng = new Random(seed);
                void Spend(int? cost)
                {
                    if (cost == null) return;
                    valid &= cost >= 0 && cost <= m.Wallet;
                    m.Wallet -= cost.Value;
                    paid += cost.Value;
                }
                for (int day = 0; day < 70; day++)
                {
                    m.State.Player.BusinessToday = 1000;
                    if (rng.Next(3) == 0) m.InviteAudit();
                    if (rng.Next(4) == 0) Spend(m.Denounce(firm, m.Wallet)?.Cost);
                    Spend(m.File(TaxCatalog.Filings.Keys.ElementAt(rng.Next(3)), m.Wallet));
                    for (int i = 0; i < 3; i++)
                        Spend(m.Answer(TaxCatalog.Moves[rng.Next(TaxCatalog.Moves.Length)].Id, m.Wallet, firm)?.Cost);
                    var r = Day(m);
                    valid &= r.Money <= 0;
                    m.Wallet += r.Money;
                }
            }
            var broke = Fresh();
            broke.Wallet = -100000;
            broke.State.Player.DepotLevel = 1;
            broke.InviteAudit();
            broke.Tax.Audit!.Case = 100;
            for (int i = 0; i < 5; i++) valid &= Day(broke).Money <= 0;
            var rich = Fresh();
            rich.State.Player.DepotLevel = 1;
            rich.Tax.Hidden = 2_000_000_000;
            rich.InviteAudit();
            Ok("large sums don't flip the sign of the fine and admission price", rich.FineFor("crush") == int.MaxValue &&
                rich.Answer("confess", cash) == null && rich.Tax.Hidden == 2_000_000_000);
            Ok("series of calls bring no money", valid && paid > 0);
        }
    }
}
