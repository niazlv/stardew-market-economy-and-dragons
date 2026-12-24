using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using ValleyExchange.Core;

static partial class FamilyTests
{
    static readonly JsonSerializerOptions Json = new() { IncludeFields = true };
    static Market Load(List<GoodDef> goods, string save, double threats = 0) => new(goods, JsonSerializer.Deserialize<MarketState>(save, Json)!, new MarketSettings { Threats = threats });

    public static bool Run(string part, List<GoodDef> goods, Action<string, bool, string> check)
    {
        if (part == "family") Rules(goods, check);
        else if (part == "familybots") Bots(goods, check);
        else return false;
        return true;
    }

    record Life(string Who, int Opened, int Closed, int BestLevel, double Paid, double Given, int Notes, double FirstYearAlive, int Helps, int Refused);

    /// <summary>0 is don't interfere, 1 is only buy in, 2 is help sensibly, 3 is help at random at the first chance.</summary>
    static Life Live(Market m, string who, int style, int years = 3)
    {
        var rng = new Random(7); int opened = 0, closed = 0, best = 0, notes = 0, helps = 0, refused = 0; double paid = 0, given = 0; int firstOpen = -1, firstEnd = -1;
        m.State.Player.Brand = 40; int start = m.State.Day;
        for (int d = 0; d < 112 * years; d++)
        {
            m.SetHousehold(who, 10, Array.Empty<(string, int)>()); var r = m.AdvanceDay(Array.Empty<string>()); m.State.Player.Brand = 40; notes += r.Family.Count;
            foreach (var n in r.Family) { if (n.Key == "opened") { opened++; if (firstOpen < 0) firstOpen = m.State.Day; } if (n.Key == "closed") { closed++; if (firstEnd < 0) firstEnd = m.State.Day; } if (n.Key == "share") paid += n.Gold; }
            if (m.ShopOf(who) is not { } s) continue; best = Math.Max(best, s.Level); if (style > 0) given += m.Join(s, 1_000_000) ?? 0;
            if (style < 2 || s.Level < 1 || m.HelpWait(s) > 0) continue; if (m.Fed(s)) { refused++; continue; }
            string how = style == 3 ? FamilyCatalog.Helps[rng.Next(FamilyCatalog.Helps.Length)] : s.RedDays > 0 ? "money" : s.Cash < 1_000 * s.Level || s.Focus != m.NeedOf(s) ? "advice." + m.NeedOf(s) : s.Fame < 40 || s.History.TakeLast(14).Average() < 0 ? "word" : "";
            if (how != "" && m.Help(s, how, 1_000_000) is { } h) { given += h.Cost; helps++; }
        }
        return new(who, opened, closed, best, paid, given, notes, firstOpen < 0 ? double.NaN : firstEnd < 0 || firstEnd - firstOpen > 112 ? 1 : 0, helps, refused);
    }

    static void Bots(List<GoodDef> goods, Action<string, bool, string> check)
    {
        int seeds = 4; var saves = Enumerable.Range(1, seeds).AsParallel().Select(s => JsonSerializer.Serialize(Market.Create(goods, s, 0, new MarketSettings()).State, Json)).ToArray();
        var names = FamilyCatalog.Tempers.Keys.Append("Тэо").Append("Ясна").ToArray(); var all = new Life[4, names.Length, seeds];
        Parallel.For(0, 4 * names.Length * seeds, new ParallelOptions { MaxDegreeOfParallelism = 5 }, i => { int st = i % 4, n = i / 4 % names.Length, s = i / 4 / names.Length; all[st, n, s] = Live(Load(goods, saves[s]), names[n], st); });
        string[] titles = { "stay out of it", "buy a share", "help sensibly", "help at random" }; var alive = new double[4]; var net = new double[4];
        Console.WriteLine("style              alive after a year  closings  best size 1/2/3   share over 3 years  invested  news  help  refusals");
        for (int st = 0; st < 4; st++)
        {
            var l = Enumerable.Range(0, names.Length).SelectMany(n => Enumerable.Range(0, seeds).Select(s => all[st, n, s])).ToList(); var known = l.Where(x => !double.IsNaN(x.FirstYearAlive)).ToList();
            alive[st] = known.Average(x => x.FirstYearAlive); net[st] = l.Average(x => x.Paid - x.Given);
            Console.WriteLine($"{titles[st],-18} {alive[st],10:P0} {l.Average(x => x.Closed),12:0.0} {string.Join("/", new[] { 1, 2, 3 }.Select(b => l.Count(x => x.BestLevel == b))),16} {l.Average(x => x.Paid),18:0} {l.Average(x => x.Given),9:0} {l.Average(x => x.Notes),8:0} {l.Average(x => x.Helps),8:0} {l.Average(x => x.Refused),7:0}");
        }
        foreach (int n in Enumerable.Range(0, names.Length)) Console.WriteLine($"  {names[n],-10} closings {string.Join(" / ", Enumerable.Range(0, 4).Select(st => Enumerable.Range(0, seeds).Average(s => all[st, n, s].Closed).ToString("0.0")))}   share {string.Join(" / ", Enumerable.Range(0, 4).Select(st => Enumerable.Range(0, seeds).Average(s => all[st, n, s].Paid).ToString("0")))}");
        check("without help a noticeable part survives, but not all", alive[0] is > .35 and < .75, $"{alive[0]:P0}");
        check("sensible help saves, but guarantees nothing", alive[2] - alive[0] is > .08 and < .4 && alive[2] < .92, $"{alive[0]:P0} → {alive[2]:P0}");
        check("sensible help is better than random", alive[2] > alive[3] || net[2] > net[3], $"{alive[3]:P0}, {net[3]:0} vs {net[2]:0}");
        check("you can't get rich on someone else's business", Enumerable.Range(0, 4).All(st => net[st] / 336 < 400), $"{net.Max() / 336:0} g./day");
    }
}
