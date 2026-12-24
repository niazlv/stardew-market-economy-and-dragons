// The "Tax office" screen: every action is a real button press, money is checked against the core to the coin.
// The screen is opened on a stand of the same height as the "Defense" sub-tab, so the part doesn't depend on other screens.
using System; using System.Collections.Generic; using System.IO; using System.Linq; using System.Text.Json;
using Microsoft.Xna.Framework; using Microsoft.Xna.Framework.Graphics; using StardewModdingAPI; using StardewValley; using StardewValley.Menus;
using ValleyExchange; using ValleyExchange.Core; using ValleyExchange.UI;
namespace ExchangeHarness;

internal sealed class TaxStand : Page
{
    public readonly TaxPage Tax; public Point? Mouse;
    public TaxStand(ExchangeMenu menu) : base(menu) { this.Tax = new TaxPage(menu); }
    public override void Draw(SpriteBatch b, Rectangle area, Point mouse)
    {
        for (int i = 0; i < 4; i++) { var r = new Rectangle(area.X + i * 200, area.Y, 194, 44); Ui.Fill(b, r, i == 3 ? new Color(255, 206, 110) : new Color(240, 196, 128)); Ui.Fill(b, r.X, r.Bottom - 4, r.Width, 4, i == 3 ? Ui.Down : Ui.Line); Ui.Center(b, i == 3 ? T.Get("tab.tax") : "...", r.Center.X, r.Y + 7); }
        string money = T.Gold(Game1.player.Money); Ui.Right(b, money, area.Right - 4, area.Y + 9); this.Tax.Draw(b, new Rectangle(area.X, area.Y + 56, area.Width, area.Height - 56), this.Mouse ?? new Point(-1, -1));
    }
}

public sealed partial class ModEntry
{
    TaxStand taxStand = null!; TaxPage TaxView => this.taxStand.Tax; TaxState Tx => this.Ex.Market.Tax;
    void TaxOpen()
    {
        this.market.Open(Tab.Saga); var menu = (ExchangeMenu)Game1.activeClickableMenu; this.taxStand = new TaxStand(menu); ((Dictionary<Tab, Page>)typeof(ExchangeMenu).GetField("pages", Any)!.GetValue(menu)!)[Tab.Saga] = this.taxStand;
    }

    IEnumerable<int> TaxClick(string name, bool sure = false)
    {
        for (int i = sure ? 2 : 1; i > 0; i--)
        {
            foreach (int k in this.Drawn()) yield return k; if (!this.TaxView.Spots.TryGetValue(name, out var s) || !s.Enabled) { Check("button " + name, false, this.TaxView.Spots.ContainsKey(name) ? "inactive: " + s.Why : "not on screen: " + string.Join(", ", this.TaxView.Spots.Keys)); yield break; }
            Game1.activeClickableMenu.receiveLeftClick(s.Area.Center.X, s.Area.Center.Y);
        }
        foreach (int k in this.Drawn()) yield return k;
    }
    /// Disabled, explains why, and clicking changes nothing.
    IEnumerable<int> TaxDead(params string[] names)
    {
        foreach (int k in this.Drawn()) yield return k;
        foreach (string name in names) { bool there = this.TaxView.Spots.TryGetValue(name, out var s); int money = Game1.player.Money; string before = TaxJson(); if (there) for (int i = 0; i < 2; i++) Game1.activeClickableMenu.receiveLeftClick(s.Area.Center.X, s.Area.Center.Y); Check($"{name} is inactive and explained", there && !s.Enabled && !string.IsNullOrEmpty(s.Why) && money == Game1.player.Money && before == TaxJson(), there ? s.Why ?? "no reason" : "not on screen"); }
    }
    string TaxJson() => JsonSerializer.Serialize(this.Tx, new JsonSerializerOptions { IncludeFields = true });

    /// Screenshot at both sizes. Also: buttons don't overlap, stick out of the frame or shrink too much.
    IEnumerable<int> TaxShots(string name, int settle = 90)
    {
        foreach (var (w, h) in new[] { (1280, 720), (1728, 1040) })
        {
            Game1.game1.SetWindowSize(w, h); yield return 12; var menu = (ExchangeMenu)Game1.activeClickableMenu; menu.gameWindowSizeChanged(default, default); yield return settle; foreach (int k in this.Drawn()) yield return k;
            var all = this.TaxView.Spots.ToList(); var frame = new Rectangle(menu.xPositionOnScreen + 24, menu.yPositionOnScreen + 24, menu.width - 48, menu.height - 48); var bad = new List<string>();
            for (int i = 0; i < all.Count; i++) { if (!frame.Contains(all[i].Value.Area)) bad.Add($"{all[i].Key} за рамкой"); if (all[i].Value.Scale < .8f) bad.Add($"{all[i].Key} мелко {all[i].Value.Scale:0.00}"); for (int j = i + 1; j < all.Count; j++) if (all[i].Value.Area.Intersects(all[j].Value.Area)) bad.Add($"{all[i].Key} на {all[j].Key}"); }
            Check($"layout {name} {w}", bad.Count == 0, bad.Count == 0 ? $"buttons {all.Count}" : string.Join(", ", bad)); this.shot = $"{name}-{w}"; yield return 4;
        }
    }
    /// Screenshot with the cursor over a spot. The game draws the tooltip at the real mouse, so we measure its size separately: it must fit in 720 too.
    IEnumerable<int> TaxShot(string name, Point? mouse = null)
    {
        this.taxStand.Mouse = mouse; foreach (int k in this.Drawn()) yield return k; string tip = (string?)typeof(ExchangeMenu).GetField("tip", Any)!.GetValue(Game1.activeClickableMenu) ?? ""; var size = Game1.smallFont.MeasureString(ValleyExchange.UI.Ui.Safe(Game1.smallFont, tip));
        if (mouse != null) Check("hint " + name, tip != "" && size.X <= 520 && size.Y <= 400, $"{size.X:0}x{size.Y:0}: {tip.Replace("\n", " / ")}"); this.shot = name; yield return 3; this.taxStand.Mouse = null;
    }
    Point TaxSpot(string name) => this.TaxView.Spots.TryGetValue(name, out var s) ? s.Area.Center : new Point(-1, -1);

    /// The next morning without sleep: the date and the same path the mod uses to meet a real day.
    IEnumerable<int> TaxMorning()
    {
        var date = new WorldDate(); date.TotalDays = Game1.Date.TotalDays + 1; Game1.year = date.Year; Game1.season = date.Season; Game1.dayOfMonth = date.DayOfMonth; Game1.hudMessages.Clear();
        typeof(ValleyExchange.ModEntry).GetMethod("StartDay", Any)!.Invoke(this.market, null); yield return 1;
    }
    string[] TaxHud => Game1.hudMessages.Select(m => m.message).Where(s => s.Contains("роверка") || s.Contains("налогов")).ToArray();

    void TaxWorks(Market m, int wallet = 3_000_000)
    {
        var p = Game1.player; p.Money = 3_000_000; m.State.Player.Brand = 42; m.State.Player.RevenueTotal = 90_000; for (int i = 0; i < 3; i++) m.UpgradeDepot(p.Money); foreach (var (id, n) in new[] { ("24", 120), ("190", 60), ("348", 40), ("424", 80) }) m.Deposit(id, n);
        m.BuildPlant("bakery", p.Money); m.BuildPlant("dairy", p.Money); m.UpgradeDiner(p.Money); p.Money = wallet;
    }
    /// Without chapters and calamities: this season it's already decided, there was a calamity recently. Don't touch IsBusy: the core looks for a free day until it finds one.
    static void TaxCalm(Market m) { m.Saga.Arc = null; m.Saga.DecidedSeason = m.State.Day / 28; m.Saga.LastCalamity = m.State.Day + 99; }
    Random TaxDice(string method, object arg) => (Random)typeof(Market).GetMethod(method, Any)!.Invoke(this.Ex.Market, new[] { arg })!;
    /// Picks a seed for which the next move turns out the way the check needs.
    void TaxLuck(bool good, double risk) { var m = this.Ex.Market; for (int i = 0; i < 500; i++) { if (this.TaxDice("TaxDice", m.Tax.Audit!.Turns.Count + 101).NextDouble() >= risk == good) return; m.State.Seed++; } throw new Exception("не везёт"); }

    // ───── Dossier, bill, tip-off ─────

    IEnumerable<int> Tax()
    {
        foreach (int w in this.Start()) yield return w; var m = this.Ex.Market; var p = Game1.player; var t = m.Tax; int money; m.Saga.Arc = null;
        this.TaxOpen(); foreach (int w in this.TaxShots("01-empty", 10)) yield return w; foreach (int w in this.TaxDead("invite")) yield return w;
        this.TaxWorks(m); t.Profit = 48_260; t.Heat = 44; t.Hidden = 3_180; t.Debt = 6_400; int today = m.State.Day; t.Reasons.AddRange(new[] { ("file-trim", 11.0, "", 1), ("smear", 3, "", 4), ("snitch", 12, "joja", 7), ("denounce-caught", 15, "dairy", 12), ("file-honest", -15, "", 29), ("growth", 7, "", 33), ("cartel", 4, "", 36) }.Select(r => new HeatNote { Key = r.Item1, Delta = r.Item2, Firm = r.Item3, Day = today - r.Item4 }));
        foreach (int w in this.TaxShots("02-peace", 10)) yield return w;

        foreach (int w in this.TaxClick("accountant")) yield return w; Check("the accountant is hired, no money taken right away", t.Accountant && p.Money == 3_000_000); t.Heat = 8; t.Hidden = 0; t.Debt = 0; t.BadgeUntil = today + 40; foreach (int w in this.TaxShots("03-badge", 10)) yield return w; foreach (int w in this.TaxClick("accountant")) yield return w; Check("the accountant is let go", !t.Accountant); t.BadgeUntil = -1;
        for (int i = 0; i < 4; i++) { Game1.activeClickableMenu.receiveLeftClick(this.taxStand.Tax.Spots["accountant"].Area.X - 700, this.taxStand.Tax.Spots["accountant"].Area.Y); foreach (int k in this.Drawn()) yield return k; }

        // Tip-off: the poor can't, a successful one, an exposed one; money and shares as the core decided.
        p.Money = 10; foreach (int w in this.TaxDead("denounce")) yield return w; p.Money = 3_000_000; foreach (int w in this.TaxClick("denounce")) yield return w; foreach (int w in this.TaxShots("04-denounce", 10)) yield return w; foreach (int w in this.TaxClick("back")) yield return w; Check("decided not to write", this.TaxView.Spots.ContainsKey("denounce"));
        foreach (bool caught in new[] { false, true })
        {
            string firm = caught ? "fleet" : "joja"; m.State.Player.LastUsed.Remove("denounce"); for (int i = 0; i < 900; i++) { var dice = this.TaxDice("DealDice", "denounce" + firm); if (dice.NextDouble() < m.DenounceChance(firm) && dice.NextDouble() < BusinessCatalog.Deals["denounce"].Risk == caught) break; m.State.Seed++; }
            foreach (int w in this.TaxClick("denounce")) yield return w; money = p.Money; int cost = m.DealCost("denounce"); double heat = t.Heat, share = m.State.Firms[firm].SharePrice, brand = m.State.Player.Brand; foreach (int w in this.TaxClick("firm-" + firm, true)) yield return w;
            Check(caught ? "the denunciation is exposed" : "the denunciation succeeded", money - p.Money == cost && m.State.Events.Any(e => e.Kind == "audit-firm" && e.Firm == firm) && Math.Abs(m.State.Firms[firm].SharePrice - share * .86) < .01 && Math.Abs(t.Heat - heat - (caught ? 15 : 2)) < .01 && (m.State.Player.Brand < brand) == caught, $"-{money - p.Money} g, attention +{t.Heat - heat:0}");
            foreach (int w in this.TaxShots(caught ? "06-caught" : "05-worked", 10)) yield return w; foreach (int w in this.TaxDead("denounce")) yield return w;
        }
        m.State.Player.LastUsed.Remove("denounce"); foreach (int w in this.TaxClick("denounce")) yield return w; foreach (int w in this.TaxDead("firm-joja")) yield return w; foreach (int w in this.TaxClick("back")) yield return w;

        // The first of the month: the bill equals what was promised. Three tax returns and a late payment.
        while (Game1.dayOfMonth != 28) foreach (int w in this.TaxMorning()) yield return w; t.Heat = 20; t.Hidden = 0; t.Profit = 61_500; t.Reasons.Clear(); foreach (int k in this.Drawn()) yield return k; int promised = this.TaxView.Expected; foreach (int w in this.TaxMorning()) yield return w;
        Check("the bill equals the promised one", t.Bill != null && Math.Abs(t.Bill!.Due - promised) <= .12 * Math.Abs(t.Bill.Profit - 61_500) + 10, $"promised {promised}, got {t.Bill?.Due}"); foreach (int w in this.TaxShots("07-bill", 10)) yield return w; Check("can't invite an audit while a bill is open", !m.CanInvite); foreach (int w in this.TaxClick("view-file")) yield return w; foreach (int w in this.TaxDead("invite")) yield return w; foreach (int w in this.TaxShots("08-file-with-bill", 10)) yield return w; foreach (int w in this.TaxClick("view-bill")) yield return w;
        p.Money = m.FilingCost("trim") + 5; foreach (int w in this.TaxDead("file-honest")) yield return w; foreach (int w in this.TaxShot("09-poor", this.TaxSpot("file-honest"))) yield return w; p.Money = 3_000_000; var bill = t.Bill!;
        foreach (string how in TaxCatalog.Filings.Keys)
        {
            t.Bill = new TaxBill { Profit = bill.Profit, Due = bill.Due, Deadline = bill.Deadline }; t.Hidden = 0; t.Heat = 20; foreach (int k in this.Drawn()) yield return k; double after = this.TaxView.HeatAfter(how); money = p.Money; int cost = m.FilingCost(how); foreach (int w in this.TaxClick("file-" + how, true)) yield return w;
            Check("filed " + how, t.Bill is null && money - p.Money == cost && Math.Abs(t.Hidden - (bill.Due - cost)) < .01 && Math.Abs(t.Heat - after) < .01, $"-{cost} g, hidden {t.Hidden:0}, attention {t.Heat:0}");
        }
        t.Bill = new TaxBill { Profit = bill.Profit, Due = bill.Due, Deadline = m.State.Day + 2 }; t.Hidden = 0; t.Heat = 5; money = p.Money; var said = new List<string>(); for (int i = 0; i < 3; i++) { foreach (int w in this.TaxMorning()) yield return w; said.Add(string.Join(" | ", this.TaxHud)); }
        Check("an overdue bill became hidden income with a penalty", t.Bill is null && Math.Abs(t.Hidden - bill.Due * 1.15) < 1, $"{t.Hidden:0} of {bill.Due}"); Check("reminded a day before and on the last day, then silence", said[0].Contains("до завтра") && said[1].Contains("Последний день") && said[2] == "", string.Join(" / ", said));
        this.market.Config.Taxes = false; typeof(Market).GetField("cfg", Any)!.SetValue(m, new MarketSettings { Taxes = false }); foreach (int w in this.TaxShots("10-off", 10)) yield return w;
    }

    // ───── Duel ─────

    /// One whole audit: a move of the test's choice each day, a full-screen verdict next morning.
    IEnumerable<int> TaxFight(string want, Func<AuditState, string?> pick)
    {
        var m = this.Ex.Market; var t = m.Tax; var p = Game1.player; string trace = $"{t.Audit!.Case:0}"; this.TaxOpen(); foreach (int k in this.Drawn()) yield return k;
        while (t.Audit is { } a)
        {
            if (pick(a) is { } move)
            {
                int money = p.Money, cost = m.MoveCost(move); double risk = m.MoveRisk(move), before = a.Case; if (move == "snitch") { foreach (int w in this.TaxClick("move-snitch")) yield return w; foreach (int w in this.TaxClick("firm-calico", true)) yield return w; } else foreach (int w in this.TaxClick("move-" + move, cost > 0 || risk > 0)) yield return w;
                if (!a.Moved || money - p.Money != cost) Check("move " + move, false, $"-{money - p.Money} at price {cost}, made: {a.Moved}"); trace += $" {move}{a.Case - before:+0;-0}";
            }
            int wallet = p.Money, debt = t.Debt, paid = t.PaidTotal; foreach (int w in this.TaxMorning()) yield return w;
            if (t.Audit != null) { trace += $" |{a.Case:0}"; if (this.TaxHud.Length != 1) Check("one line in the morning", false, string.Join(" / ", this.TaxHud)); continue; }
            var last = TaxDesk.Verdict(m); Check("verdict " + want, last?.Key == "tax-" + want, $"{trace} |{a.Case:0}, collected {last?.Gold}"); Check("collected = from the wallet + installments", last != null && last.Gold == t.PaidTotal - paid + (t.Debt - debt), $"{t.PaidTotal - paid} + {t.Debt - debt}, wallet {p.Money - wallet:+0;-0}"); Check("the verdict was announced in the morning", this.TaxHud.Any(h => h.Contains("Вердикт")), string.Join(" / ", this.TaxHud));
        }
        this.taxStand = null!; this.TaxOpen(); yield return 40; this.shot = $"30-{want}-stamping"; yield return 60; foreach (int w in this.TaxShots("31-" + want, 80)) yield return w; foreach (int w in this.TaxClick("verdict")) yield return w; Check("the folder is closed and never comes up again", TaxDesk.Verdict(m) is null && this.TaxView.Spots.ContainsKey("accountant"));
    }
    void TaxInvite(double heat, double hidden) { var t = this.Tx; t.Audit = null; t.Bill = null; t.Debt = 0; t.Heat = heat; t.Hidden = hidden; t.LastAudit = -999; t.BadgeUntil = -1; if (!this.Ex.Market.InviteAudit()) throw new Exception("проверку не позвать"); t.Audit!.Invited = false; }

    IEnumerable<int> TaxDuel()
    {
        foreach (int w in this.Start()) yield return w; var m = this.Ex.Market; var p = Game1.player; var t = m.Tax; this.TaxWorks(m, 400_000); TaxCalm(m); this.TaxOpen();
        t.Heat = 5; foreach (int w in this.TaxClick("invite", true)) yield return w; Check("the audit is invited", t.Audit is { Invited: true, Moved: false }, $"case {t.Audit?.Case:0}, watching {t.Audit?.Target}"); foreach (int w in this.TaxShots("20-first-day", 10)) yield return w; foreach (int w in this.TaxDead("move-confess")) yield return w;
        foreach (int w in this.TaxClick("view-file")) yield return w; foreach (int w in this.TaxDead("invite")) yield return w; foreach (int w in this.TaxClick("view-audit")) yield return w; int cash = p.Money; p.Money = 20; foreach (int w in this.TaxDead("move-lawyer", "move-tea", "move-expert", "move-bribe")) yield return w; p.Money = cash;

        // Each move: success, failure, price, limit. We set the case and what's sealed ourselves.
        this.TaxInvite(60, 9_000); var a = t.Audit!; foreach (var move in TaxCatalog.Moves) foreach (bool good in new[] { true, false })
        {
            double risk = m.MoveRisk(move.Id); if (!good && risk == 0) continue; a.Moved = false; a.Used.Clear(); a.Case = 60; t.Hidden = 9_000; foreach (int k in this.Drawn()) yield return k; this.TaxLuck(good, risk); int money = p.Money, cost = m.MoveCost(move.Id); double force = m.MoveForce(move.Id), heat = t.Heat;
            if (move.Id == "snitch") { foreach (int w in this.TaxClick("move-snitch")) yield return w; if (good) foreach (int w in this.TaxShots("21-point-at", 10)) yield return w; foreach (int w in this.TaxClick("firm-winery", true)) yield return w; } else foreach (int w in this.TaxClick("move-" + move.Id, cost > 0 || risk > 0)) yield return w;
            var turn = a.Turns.LastOrDefault(); Check($"{move.Id} {(good ? "succeeded" : "backfired")}", turn?.Move == move.Id && turn.Good == good && money - p.Money == cost && a.Moved && (good ? 60 - a.Case >= force * .84 && 60 - a.Case <= force * 1.16 : a.Case > 60) && (move.Id != "confess" || t.Hidden == 0) && (move.Id != "bribe" || good || t.Heat > heat), $"-{money - p.Money} g, case 60 > {a.Case:0}");
            yield return 34; this.shot = $"22-{move.Id}-{(good ? "good" : "bad")}"; yield return 4;
        }
        foreach (int w in this.TaxDead(TaxCatalog.Moves.Select(x => "move-" + x.Id).ToArray())) yield return w; foreach (int w in this.TaxShots("23-moved")) yield return w;
        a.Moved = false; a.Turns.Clear(); a.Used["lawyer"] = 1; foreach (int w in this.TaxDead("move-lawyer")) yield return w;
        // Tooltips and hit preview under the cursor, all five places.
        foreach (string target in TaxCatalog.Targets) { a.Target = target; a.Plant = target == "plants" ? "dairy" : ""; a.Case = 52; foreach (int k in this.Drawn()) yield return k; foreach (int w in this.TaxShot("24-look-" + target, this.TaxSpot(target == "plants" ? "move-expert" : target == "family" ? "move-bribe" : "move-papers"))) yield return w; }
        foreach (var move in TaxCatalog.Moves) foreach (int w in this.TaxShot("25-tip-" + move.Id, this.TaxSpot("move-" + move.Id))) yield return w;
    }

    IEnumerable<int> TaxVerdicts()
    {
        foreach (int w in this.Start()) yield return w; var m = this.Ex.Market; var p = Game1.player; this.TaxWorks(m, 400_000); TaxCalm(m);
        string? Best(AuditState a) => TaxCatalog.Moves.Where(x => x.Id is "papers" or "tour" or "tea" or "expert" && m.MovesLeft(x.Id) > 0).OrderByDescending(x => m.MoveForce(x.Id)).First().Id;
        this.TaxInvite(5, 0); foreach (int w in this.TaxFight("clean", Best)) yield return w; Check("a badge and reputation for being clean", m.Badge && m.Tax.Heat == 0);
        this.TaxInvite(45, 2_000); foreach (int w in this.TaxFight("remarks", a => a.Turns.Count == 0 ? "confess" : Best(a))) yield return w;
        this.TaxInvite(60, 6_000); foreach (int w in this.TaxFight("fine", a => a.Case <= 52 ? null : m.MovesLeft("expert") > 0 ? "expert" : m.MovesLeft("tea") > 0 ? "tea" : null)) yield return w; // Keep the case between a reprimand and a rout.
        p.Money = 30_000; this.TaxInvite(100, 40_000); foreach (int w in this.TaxFight("crush", _ => null)) yield return w; Check("the best workshop is sealed, the rest goes in installments", m.Tax.Seals.Count > 0 && m.Tax.Debt > 0, $"{string.Join(", ", m.Tax.Seals)}, {m.Tax.Debt} g."); foreach (int w in this.TaxShots("32-after-crush", 10)) yield return w;
    }

    // ───── English: different font and different line length ─────

    IEnumerable<int> TaxEnglish()
    {
        foreach (int w in this.Start()) yield return w; var m = this.Ex.Market; var t = m.Tax; this.TaxWorks(m, 300_000); TaxCalm(m); LocalizedContentManager.CurrentLanguageCode = LocalizedContentManager.LanguageCode.en; yield return 60;
        t.Heat = 44; t.Profit = 48_000; t.Hidden = 3_000; t.Debt = 6_400; foreach (var (key, firm, delta, ago) in new[] { ("snitch", "joja", 12.0, 7), ("file-trim", "", 11.0, 1) }) t.Reasons.Insert(0, new HeatNote { Key = key, Firm = firm, Delta = delta, Day = m.State.Day - ago });
        this.TaxOpen(); foreach (int w in this.TaxShots("50-peace")) yield return w; foreach (int w in this.TaxClick("denounce")) yield return w; foreach (int w in this.TaxShots("51-denounce", 10)) yield return w;
        t.Bill = new TaxBill { Profit = 61_000, Due = 6_720, Deadline = m.State.Day + 5 }; this.TaxOpen(); foreach (int w in this.TaxShots("52-bill")) yield return w;
        this.TaxInvite(60, 9_000); this.TaxOpen(); foreach (int w in this.TaxShots("53-duel")) yield return w; foreach (var move in TaxCatalog.Moves) foreach (int w in this.TaxShot("54-tip-" + move.Id, this.TaxSpot("move-" + move.Id))) yield return w; foreach (int w in this.TaxClick("move-tea", true)) yield return w; foreach (int w in this.TaxShots("55-moved")) yield return w;
        m.State.Player.Brand = 42; Game1.player.Money = 9_000; t.Audit!.Case = 95; while (t.Audit != null) foreach (int w in this.TaxMorning()) yield return w; this.TaxOpen(); foreach (int w in this.TaxShots("56-verdict", 110)) yield return w;
    }

    // ───── Real nights, saving and loading mid-audit ─────

    IEnumerable<int> TaxNight()
    {
        foreach (int w in this.Start()) yield return w; var m = this.Ex.Market; var p = Game1.player; this.TaxWorks(m, 200_000); TaxCalm(m); this.TaxOpen(); foreach (int w in this.TaxClick("invite", true)) yield return w; foreach (int w in this.TaxClick("move-papers")) yield return w; Game1.exitActiveMenu(); var a = m.Tax.Audit!; double first = a.Case;
        foreach (int w in this.Sleep()) yield return w; a = m.Tax.Audit!; Check("the night added to the case and gave a new move", !a.Moved && a.Turns.Count == 2 && a.Case > first, $"{first:0} > {a.Case:0}, watching {a.Target}"); this.shot = "40-morning"; yield return 6; this.TaxOpen(); foreach (int w in this.TaxClick("move-tour")) yield return w; foreach (int w in this.TaxShots("41-second-day")) yield return w; Game1.exitActiveMenu();
        foreach (int w in this.Sleep()) yield return w; string live = this.TaxJson(); int cash = p.Money; string slot = Constants.SaveFolderName!; Game1.ExitToTitle(); while (Game1.activeClickableMenu is not TitleMenu || Context.IsWorldReady) yield return 10; yield return 60;
        SaveGame.Load(slot); Game1.exitActiveMenu(); while (!Context.IsWorldReady) yield return 10; yield return 60; Check("the audit survived saving", live == this.TaxJson() && Game1.player.Money == cash, $"case {this.Tx.Audit?.Case:0}, moves {this.Tx.Audit?.Turns.Count}");
        m = this.Ex.Market; this.TaxOpen(); foreach (int w in this.TaxShots("42-loaded")) yield return w; foreach (int w in this.TaxClick("move-papers")) yield return w; Check("after loading we keep making moves", m.Tax.Audit!.Moved); Game1.exitActiveMenu();
        while (m.Tax.Audit != null) foreach (int w in this.Sleep()) yield return w; var last = TaxDesk.Verdict(m); Check("the verdict came on a real morning", last != null && last.Day == m.State.Day, last?.Key ?? "no"); this.TaxOpen(); foreach (int w in this.TaxShots("43-verdict", 100)) yield return w; foreach (int w in this.TaxClick("verdict")) yield return w;
        Check("the read mark is in the hero's save", Game1.player.modData.ContainsKey("ValleyExchange.TaxVerdict")); Game1.exitActiveMenu();
    }
}
