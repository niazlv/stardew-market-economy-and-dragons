using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using ValleyExchange.Core;

static partial class FamilyTests
{
    static string Save(object value) => JsonSerializer.Serialize(value, Json);
    static DayReport Day(Market m) => m.AdvanceDay(Array.Empty<string>());
    static readonly (string, int)[] Alone = Array.Empty<(string, int)>();

    static void Rules(List<GoodDef> goods, Action<string, bool, string> check)
    {
        var start = Save(Market.Create(goods, 17, 0, new MarketSettings()).State);
        // One non-perishable good is enough for the local rules.
        // The wallet and saving are checked on the full market.
        var woodOnly = goods.Where(g => g.Id == "388").ToList();
        Market Fresh(double threats = 0) => new(woodOnly, new MarketState { Seed = 17 }, new MarketSettings { Threats = threats });
        Household();
        Participation();
        Advice();
        LifeCycle();
        Payments();
        Wallet();
        Chores();
        Guard();
        Reload();

        void Household()
        {
            var m = Fresh();
            var friends = new[] { ("Leah", 8), ("Leah", 8), ("Sam", 7), ("", 10) };
            m.SetHousehold("", 12, friends);
            check("no spouse, a friend with 8 hearts, repeats and filtering out", m.HeartsOf("") == 0 &&
                m.HeartsOf("Leah") == 8 && m.HeartsOf("Sam") == 0, "");
            var shop = new Shop { Owner = "Leah", Kind = "gallery", Level = 1 };
            var other = new Shop { Owner = "Sam", Kind = "band", Level = 1 };
            m.Family.Shops.AddRange(new[] { shop, other });
            m.Join(shop, FamilyCatalog.Stake);
            check("investing in a friend's business", shop.Share == FamilyCatalog.FriendShare, "");
            m.SetHousehold("Leah", 12, friends);
            check("an empty name does not become a friend while there is a spouse", m.HeartsOf("") == 0, "");
            double married = FamilyCatalog.SpouseShare + FamilyCatalog.StakeBonus;
            check("a friend became the spouse", m.HeartsOf("Leah") == 12 && shop.Share == married, "");
            Day(m);
            m.SetHousehold("Sam", 10, friends);
            check("change of spouse", m.Family.Since == m.State.Day && shop.Share == FamilyCatalog.FriendShare &&
                other.Share == FamilyCatalog.SpouseShare && m.HeartsOf("Leah") == 8, "");
            m.SetHousehold("", 10, Alone);
            check("after a divorce the businesses live on, only the paid stake remains", m.ShopOf("Sam") == other &&
                other.Share == 0 && m.ShopOf("Leah") == shop && shop.Share == FamilyCatalog.FriendShare, "");
            m.SetHousehold("Leah", 11, friends);
            check("return to a former spouse", m.ShopOf("Leah") == shop && shop.Share == married, "");

            var another = Fresh();
            another.State.Seed++;
            var names = Enumerable.Range(0, 100).Select(i => "Мод.Ясна" + i).ToList();
            check("character depends on the name, not on the seed or the day", names.All(n => m.TemperOf(n) == another.TemperOf(n)) &&
                names.Select(m.TemperOf).Distinct().Count() > 1, "");
            check("every business has a description and demand for four seasons", names.Concat(FamilyCatalog.Tempers.Keys)
                .Select(n => m.TemperOf(n).Shop).Concat(FamilyCatalog.Shops.Select(s => s.Id))
                .All(id => id.Length > 0 && FamilyCatalog.Shops.Count(s => s.Id == id && s.Seasons.Length == 4) == 1), "");
        }

        void Participation()
        {
            var m = Fresh();
            var s = new Shop { Owner = "Leah", Kind = "gallery", Day = 7 };
            m.Family.Shops.Add(s);
            const int stake = FamilyCatalog.Stake;
            check("contribution one short and exact, joining again", m.Join(s, stake - 1) == null && s.Cash == 0 &&
                m.Join(s, stake) == stake && m.Join(s, stake) == null && s.Cash == stake && s.Stake == stake, "");
            bool Refused(string how, int wallet = 10000)
            {
                string before = Save(m.State.Player);
                return m.Help(s, how, wallet) == null && Save(m.State.Player) == before;
            }
            check("help before opening", Refused("money"), "");
            s = new Shop { Owner = "Sam", Kind = "band", Level = -1 };
            m.Family.Shops.Add(s);
            check("a closed business can't be helped or bought into", m.Join(s, stake) == null && Refused("money"), "");
            s = new Shop { Owner = "Emily", Kind = "tailor", Level = 1 };
            m.Family.Shops.Add(s);
            m.State.Day = 14;
            check("two full weeks since opening is too late", m.StakeCost(s) == 0 && m.Join(s, stake) == null, "");
            s.Opened = 1;
            check("up to two weeks it's still possible", m.Join(s, stake) == stake, "");
            check("unknown method", Refused("advice.unknown"), "");
            int gift = m.GiftSize(s);
            double cash = s.Cash;
            check("money help one short and exact", Refused("money", gift - 1) &&
                m.Help(s, "money", gift) == (gift, true) && s.Cash == cash + gift, "");
            m.State.Day += 6;
            check("too early", m.HelpWait(s) == 1 && Refused("money"), "");
            m.State.Day++;
            m.State.Player.Brand = 1.99;
            check("weak brand", Refused("word"), "");
            m.State.Player.Brand = 2;
            check("a week has passed, brand exactly 2", m.Help(s, "word", 0) == (0, true) && m.State.Player.Brand == 0, "");
            m.State.Day += 7;
            check("while fed, turns help down", m.Fed(s) && Refused("money"), "");

            s = new Shop { Owner = "Penny", Kind = "school", Level = 1 };
            m.Family.Shops.Add(s);
            var p = m.State.Player;
            p.DepotLevel = 3;
            const string wood = "388";
            int need = (int)m.SuppliesValue(s) / m.Goods[wood].BasePrice;
            int bought = m.Buy(wood, 20, 10000)!.Value;
            m.Deposit(wood, need - 21);
            // We fix a unit multiplier after the purchase to get an exact boundary.
            m.State.Goods[wood].Bias = m.State.Goods[wood].Stock = 0;
            s.Kind = "books";
            check("one item short", Refused("goods"), "");
            m.Deposit(wood, 1);
            s.Kind = "school";
            check("no industry for supplies", m.NeedsOf(s) == null && Refused("goods"), "");
            s.Kind = "books";
            check("just enough for a delivery, bought and own", need * m.Goods[wood].BasePrice == m.SuppliesValue(s) &&
                m.Help(s, "goods", 0) == (0, true) && m.DepotUsed == 0 && p.BusinessToday == -bought &&
                s.SuppliesEnd == m.State.Day + 10, "");
            m.State.Day += 7;
            m.Deposit(wood, need + 50);
            m.State.Goods[wood].Bias = Math.Log(1.13);
            double unit = m.PriceOf(wood) * m.Goods[wood].BasePrice;
            var help = m.Help(s, "goods", 0);
            double value = (need + 50 - m.DepotUsed) * unit;
            check("the surplus stays in the depot, rounded to whole items", help == (0, true) &&
                value >= m.SuppliesValue(s) && value < m.SuppliesValue(s) + unit && m.Lot(wood)?.Own == m.DepotUsed, "");
        }

        void Advice()
        {
            var m = Fresh();
            int Listen(string owner, int hearts, string focus)
            {
                m.SetHousehold(owner, hearts, Alone);
                int heard = 0;
                for (int day = 1; day <= 512; day++)
                {
                    m.State.Day = day;
                    var s = new Shop { Owner = owner, Level = 1, Kind = "school", Cash = 0 };
                    if (m.Help(s, "advice." + focus, 0) == (0, true)) heard++;
                }
                return heard;
            }
            int low = Listen("Emily", 4, "thrift"), high = Listen("Emily", 10, "thrift");
            int proud = Listen("Sebastian", 10, "thrift");
            check("listens more often with high hearts and low pride", high > low && high > proud,
                $"4 and 10 hearts {low}, {high} of 512, proud {proud}");
            var a = Fresh();
            var b = Fresh();
            var twin = Fresh();
            bool same = true, better = true;
            int accepted = 0, ignored = 0;
            Shop Setup(Market market)
            {
                market.SetHousehold("Emily", 10, Alone);
                var s = new Shop { Owner = "Emily", Level = 1, Kind = "school", Cash = 100 };
                market.Family.Shops.Clear();
                market.Family.Shops.Add(s);
                return s;
            }
            for (int i = 0; i < 40; i++)
            {
                var x = Setup(a);
                var y = Setup(b);
                var z = Setup(twin);
                var good = a.Help(x, "advice.thrift", 0);
                var bad = b.Help(y, "advice.quality", 0);
                same &= twin.Help(z, "advice.thrift", 0) == good && Save(x) == Save(z);
                same &= good != null && good == bad && a.Help(x, "advice.price", 0) == null;
                same &= Save(Day(a)) == Save(Day(twin)) && Save(a.State) == Save(twin.State);
                Day(b);
                if (good?.Worked == true)
                {
                    accepted++;
                    better &= x.Boost > 0 && y.Boost < 0 && x.Skill > y.Skill && x.Total > y.Total;
                }
                else { ignored++; same &= Save(x) == Save(y); }
            }
            check("one roll per day, a refusal is final too", same && ignored > 0 && accepted > 0, "");
            check("good advice beats bad advice in experience and profit", better && accepted > 0, $"{accepted} pairs");
        }

        void LifeCycle()
        {
            var m = Fresh();
            m.SetHousehold("Abigail", 10, Alone);
            m.Family.Trust = 0;
            int planned = -1;
            for (int i = 0; i < 224 && planned < 0; i++)
                if (Day(m).Family.Any(n => n.Key == "plans")) planned = m.State.Day;
            var s = m.ShopOf("Abigail");
            check("without threats the spouse starts a business after two weeks", planned >= 14 && s?.Level == 0 &&
                s.Day == planned + 7, $"day {planned}");
            if (s == null) return;
            bool waiting = true;
            for (int i = 1; i < 7; i++) waiting &= !Day(m).Family.Any(n => n.Key == "opened") && s.Level == 0;
            check("a week of preparation before opening", waiting && Day(m).Family.Any(n => n.Key == "opened") &&
                s.Level == 1 && s.Opened == planned + 7, "");
            // Create conditions for growth, then remove demand. AdvanceDay makes all the transitions.
            s.Cash = 50000;
            s.Fame = 90;
            s.Idea = 2;
            var levels = new List<int>();
            for (int i = 0; i < 28 && s.Level < 3; i++)
                levels.AddRange(Day(m).Family.Where(n => n.Key == "grew").Select(n => n.Count));
            check("growth from size one to size three", levels.SequenceEqual(new[] { 2, 3 }) && s.Level == 3, "");
            s.Cash = s.Idea = 0;
            int crisis = 0, closed = 0;
            for (int i = 0; i < 35 && s.Level >= 0; i++)
                foreach (var n in Day(m).Family)
                {
                    if (n.Key == "crisis") crisis = n.Day;
                    if (n.Key == "closed") closed = n.Day;
                }
            check("crisis and closing", crisis > s.Opened && closed > crisis && s.Level == -1 &&
                m.ShopOf(s.Owner) == null && m.Family.Failures.GetValueOrDefault(s.Owner) == 1, "");
            int rest = m.Family.Rest.GetValueOrDefault(s.Owner);
            bool retained = true, paused = true;
            for (int i = 1; i <= 28; i++)
            {
                Day(m);
                retained &= m.Family.Shops.Contains(s) == (i < 28);
                paused &= m.ShopOf(s.Owner) == null;
            }
            check("a closed business disappears after 28 days", retained, "");
            while (m.State.Day < closed + 224 && m.ShopOf(s.Owner) == null) Day(m);
            check("another try after five weeks of rest", paused && rest == closed + 35 &&
                m.State.Day >= rest && m.ShopOf(s.Owner) is { Level: 0 } next && next.Kind != s.Kind, "");
        }

        void Payments()
        {
            var m = Fresh();
            m.State.Day = 6;
            var s = new Shop { Owner = "Penny", Kind = "school", Level = 1, Share = FamilyCatalog.FriendShare,
                WeekProfit = 1000, Cash = 1000, Idea = 0 };
            m.Family.Shops.Add(s);
            var first = Day(m);
            check("below the reserve there is no payout even for a profitable week", s.Paid == 0 &&
                first.Money == 0 && !first.Family.Any(n => n.Key == "share"), "");
            // The host can wind up a losing business with a positive balance.
            s.Cash = 1_000_000;
            s.WeekProfit = 5000;
            int shares = 0, back = 0, money = 0;
            for (int i = 0; i < 560 && s.Level >= 0; i++)
            {
                var r = Day(m);
                money += r.Money;
                shares += r.Family.Where(n => n.Key == "share").Sum(n => n.Gold);
                back += r.Family.Where(n => n.Key == "closed").Sum(n => n.Gold);
            }
            check("the stake and a nonzero balance match Paid and the reports", shares > 0 && back > 0 &&
                s.Level == -1 && back == (int)(s.Cash * s.Share) && shares + back == s.Paid && money == s.Paid,
                $"{shares} + {back} = {s.Paid}");
        }

        void Wallet()
        {
            var m = Load(goods, start);
            var solo = Load(goods, start);
            m.Wallet = solo.Wallet = 75000;
            m.Family.Trust = 0;
            var friends = FamilyCatalog.Tempers.Keys.Select(n => (n, 9)).Append(("Sam", 9)).ToArray();
            bool safe = true, bounds = true, unique = true;
            int maxFriends = 0, income = 0;
            // The family's profit lands in the business history the next morning.
            for (int i = 0; i < 224; i++)
            {
                m.SetHousehold("Abigail", 10, friends);
                var a = Day(m);
                var b = Day(solo);
                int paid = a.Family.Where(n => n.Key is "share" or "closed").Sum(n => n.Gold);
                income += paid;
                safe &= m.Wallet == 75000 && paid >= 0 && a.Money == b.Money + paid &&
                    m.State.Player.BusinessToday == paid && m.Family.LastHelp == 0;
                var live = m.Family.Shops.Where(s => s.Level >= 0).ToArray();
                int count = live.Count(s => s.Owner != m.Family.Spouse);
                maxFriends = Math.Max(maxFriends, count);
                unique &= count <= 2 && live.Select(s => s.Owner).Distinct().Count() == live.Length;
                bounds &= m.Family.Shops.All(s => s.Level is >= -1 and <= 3 && s.Fame is >= 0 and <= 100 &&
                    s.Skill is >= 0 and <= .4 && double.IsFinite(s.Cash) && Math.Abs(s.Cash) <= int.MaxValue);

                // We compare both the report and the whole market, allowing only recorded payouts and the diary.
                b.Money += paid;
                b.Family = a.Family;
                solo.State.Player.BusinessToday = paid;
                safe &= Save(a) == Save(b) && goods.All(g => m.PriceOf(g.Id) == solo.PriceOf(g.Id));
                if (m.State.Day % 28 != 0) continue;
                var empty = solo.Family;
                solo.State.Player.Family = m.Family;
                safe &= Save(m.State) == Save(solo.State);
                solo.State.Player.Family = empty;
            }
            check("Trust 0, without Join and Help the market is the same, the wallet only fills up", safe && income > 0, $"+{income}");
            check("limits of level, ledger, fame and experience", bounds, "");
            check("one business per owner, up to two friends", unique && maxFriends == 2, "");
        }

        void Chores()
        {
            foreach (int size in new[] { 7, 87, 1000 })
            {
                var m = Fresh();
                var manual = Fresh();
                m.State.Player.DepotLevel = manual.State.Player.DepotLevel = 3;
                m.SetHousehold("Abigail", 5, Alone);
                m.Wallet = 40000;
                bool valid = true;
                int trades = 0, last = 0, jobs = 0;
                for (int i = 0; i < 280; i++)
                {
                    m.Family.Trust = i < 112 ? 1 : 2;
                    m.Deposit("388", size - m.DepotUsed);
                    manual.Deposit("388", size - manual.DepotUsed);
                    var r = Day(m);
                    var baseline = Day(manual);
                    if (r.Family.Count > 0)
                    {
                        valid &= m.State.Day - last >= 3 && r.Family.Count == 1 &&
                            !r.Family.Any(n => n.Key.StartsWith("guard"));
                        last = m.State.Day;
                        if (m.Family.Trust == 1) jobs++;
                    }
                    var sale = r.Family.SingleOrDefault(n => n.Key is "trade" or "trade-bad");
                    if (sale != null)
                    {
                        trades++;
                        var sold = manual.Sell("388", sale.Count);
                        valid &= sold.HasValue && sale.Gold == (int)(sold.Value.Paid * (sale.Key == "trade" ? 1.15 : .8));
                        valid &= m.Family.Trust == 2 && sale.Count > 0 && sale.Count <= size / 8 &&
                            sale.Count <= 60 && sale.Kind == "388" && sale.Gold > 0;
                    }
                    valid &= m.DepotUsed == size - (sale?.Count ?? 0) && m.DepotUsed == manual.DepotUsed &&
                        m.PriceOf("388") == manual.PriceOf("388") && r.Money == baseline.Money + (sale?.Gold ?? 0) &&
                        m.State.Player.BusinessToday == r.Money && m.Wallet == 40000;
                }
                check($"trust, cooldown and selling from {size} pcs.", valid && jobs > 0 && (size < 8 ? trades == 0 : trades > 0),
                    $"sales {trades}");
            }

            var repair = Fresh(1);
            repair.SetHousehold("Abigail", 5, Alone);
            bool validRepair = true;
            int fixes = 0;
            for (int i = 0; i < 112; i++)
            {
                int end = repair.State.Day + 2;
                repair.Saga.Down["dairy"] = end;
                var r = Day(repair);
                bool fixedToday = r.Family.Any(n => n.Key == "repair" && n.Kind == "dairy");
                if (fixedToday) fixes++;
                validRepair &= repair.Saga.Down.GetValueOrDefault("dairy") == (fixedToday ? repair.State.Day : end);
            }
            check("repair cuts the downtime to today", validRepair && fixes > 0, $"{fixes} repairs");
        }

        void Guard()
        {
            var m = Fresh(1);
            m.Wallet = 100000;
            m.SetHousehold("Abigail", 5, Alone);
            var arc = m.Saga.Arc = new ArcState { Boss = SagaCatalog.Bosses[0].Id };
            for (int day = 4; day <= 124; day += 4)
                arc.Raids.Add(new RaidPlan { Day = day, Strength = 100, Threat = Threat.Theft });
            bool valid = true;
            int guarded = 0, alone = 0;
            for (int i = 0; i < 121; i++)
            {
                var r = Day(m);
                var guard = r.Family.SingleOrDefault(n => n.Key is "guard" or "guard-bad");
                valid &= guard == null || m.RaidTonight != null;
                if (m.RaidTonight is { } plan)
                {
                    valid &= plan.Kin == (guard == null ? 0 : guard.Key == "guard" ? .12 : .03);
                    if (guard == null) alone++; else guarded++;
                    var copy = Load(woodOnly, Save(m.State), 1);
                    copy.Wallet = m.Wallet;
                    copy.RaidTonight!.Kin = 0;
                    var unguarded = Day(copy).Raid!;
                    var actual = Day(m).Raid!;
                    i++;
                    valid &= unguarded.GoldLost > 0 && Math.Abs(1 - actual.Repelled -
                        (1 - unguarded.Repelled) * (1 - plan.Kin)) < 1e-12 &&
                        actual.GoldLost == (int)(unguarded.GoldLost * (1 - plan.Kin));
                }
            }
            check("guards only on a raid evening, losses lower by exactly Kin", valid && guarded > 0 && alone > 0,
                $"with security {guarded}, without {alone}");
        }

        void Reload()
        {
            var old = Load(goods, "{\"Player\":{}}");
            check("old JSON without Family", Save(old.Family) == Save(new FamilyState()) && Day(old).Family.Count == 0, "");
            var m = Load(goods, start);
            m.Family.Trust = 2;
            m.State.Player.DepotLevel = 3;
            m.Deposit("388", 900);
            var friends = new[] { ("Leah", 9), ("Sam", 8), ("Emily", 9) };
            DayReport Step(Market market)
            {
                market.SetHousehold("Abigail", 10, friends);
                return Day(market);
            }
            for (int i = 0; i < 56; i++) Step(m);
            var s = m.Family.Shops.First(x => x.Level > 0);
            m.Help(s, "advice." + m.NeedOf(s), 0);
            var copy = Load(goods, Save(m.State));
            int matched = 0;
            while (matched < 60 && Save(Step(m)) == Save(Step(copy)) && Save(m.State) == Save(copy.State)) matched++;
            check("after loading all reports and states match day by day", matched == 60, $"{matched}/60");
        }
    }
}
