using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using ValleyExchange.Core;

namespace ValleyExchange.UI;

/// <summary>Family: spouse, trust and diary on the left, close ones' businesses on the right. The owner runs a business, the player can buy in and help now and then.</summary>
internal sealed class FamilyPage : Page
{
    private const float Note = .85f;
    private readonly Dictionary<string, NPC?> people = new(); private readonly Dictionary<FamilyNote, (int Width, string Text)> wrapped = new();
    private readonly List<(string Name, int Hearts)> close;
    private string chosen = ""; private int first, last;
    private FamilyState Family => this.Market.Family;

    public FamilyPage(ExchangeMenu menu) : base(menu) { this.close = Household.Close(1); }

    public override void Scroll(int rows) => this.first = Math.Clamp(this.first + rows, 0, this.last);

    public override void Draw(SpriteBatch b, Rectangle area, Point mouse)
    {
        int split = (int)(area.Width * .37); this.DrawHome(b, new Rectangle(area.X, area.Y, split - 14, area.Height), mouse);
        var right = new Rectangle(area.X + split + 14, area.Y, area.Width - split - 14, area.Height); var shops = this.Family.Shops.OrderBy(s => s.Level < 0).ThenBy(s => s.Owner != this.Family.Spouse).ThenByDescending(s => s.Opened).Take(5).ToList();
        if (shops.Count == 0) { this.DrawNobody(b, right, mouse); return; }
        var now = shops.FirstOrDefault(s => NameTag(s) == this.chosen) ?? shops[0]; this.chosen = NameTag(now);
        if (shops.Count > 1) { this.DrawStrip(b, shops, new Rectangle(right.X, right.Y, right.Width, 76), mouse); right.Y += 86; right.Height -= 86; }
        this.DrawShop(b, now, right, mouse);
    }
    /// <summary>One owner can have both a closed business and a new one.</summary>
    private static string NameTag(Shop s) => $"{s.Owner}/{s.Opened}/{s.Kind}/{s.Level < 0}";

    // ───── Odds and ends ─────

    private NPC? Person(string who) { if (!this.people.TryGetValue(who, out var npc)) this.people[who] = npc = Game1.getCharacterFromName(who); return npc; }
    private string NameOf(string who) => this.Person(who)?.displayName ?? who;
    private string Sex(string who) => this.Person(who)?.Gender == Gender.Female ? ".f" : ".m";

    /// <summary>A framed portrait. A portrait sheet always has two columns, so mods with larger redrawn ones work too.</summary>
    /// <param name="mood">0 is normal, 1 is happy, 2 is sad: the order of frames in the game.</param>
    private void Portrait(SpriteBatch b, string who, int x, int y, int size, int mood = 0, bool faded = false)
    {
        var frame = new Rectangle(x, y, size + 8, size + 8); Ui.Fill(b, frame, Ui.Ink); frame.Inflate(-4, -4); Ui.Fill(b, frame, new Color(250, 206, 130)); Ui.Fill(b, frame.X, frame.Y + size * 5 / 8, size, size - size * 5 / 8, new Color(240, 186, 106));
        if (this.Person(who)?.Portrait is not { } sheet) { Ui.Center(b, "?", frame.Center.X, frame.Center.Y - 24, Ui.Soft, Ui.Big); return; }
        int cell = sheet.Width / 2; var src = new Rectangle(mood % 2 * cell, mood / 2 * cell, cell, cell); if (src.Bottom > sheet.Height) src = new Rectangle(0, 0, cell, Math.Min(cell, sheet.Height));
        b.Draw(sheet, frame, src, faded ? new Color(196, 184, 170) : Color.White);
    }

    private static void Hearts(SpriteBatch b, int x, int y, int full, int max, int row, int step = 24)
    {
        for (int i = 0; i < max; i++) b.Draw(Game1.mouseCursors, new Vector2(x + i % row * step, y + i / row * 22), new Rectangle(i < full ? 211 : 218, 428, 7, 6), i < full ? Color.White : Color.White * .6f, 0, Vector2.Zero, 3f, SpriteEffects.None, .88f);
    }

    /// <summary>A smaller paragraph. Returns the height.</summary>
    private static int Small(SpriteBatch b, string text, int x, int y, int width, Color? color = null, int lines = 9)
    {
        var rows = Game1.parseText(Ui.Safe(Ui.Small, text), Ui.Small, (int)(width / Note)).Split('\n').Select(r => r.TrimEnd('\r')).Where(r => r != "").ToList(); if (rows.Count > lines) { rows = rows.Take(lines).ToList(); rows[^1] = rows[^1].TrimEnd() + "..."; }
        for (int i = 0; i < rows.Count; i++) Ui.Text(b, rows[i], x, y + i * 26, color ?? Ui.Soft, scale: Note); return rows.Count * 26;
    }

    // ───── House ─────

    private void DrawHome(SpriteBatch b, Rectangle area, Point mouse)
    {
        var f = this.Family; int y = area.Y;
        if (f.Spouse == "")
        {
            Ui.Title(b, T.Get("kin.alone"), area.X, y, area.Width); y += 50; y += Small(b, T.Get("kin.alone.about"), area.X, y, area.Width) + 14;
        }
        else
        {
            var mood = this.Market.ShopOf(f.Spouse) is { RedDays: > 0 } ? 2 : f.Hearts >= 10 ? 1 : 0; this.Portrait(b, f.Spouse, area.X, y, 128, mood); int x = area.X + 152, w = area.Right - x;
            Ui.Title(b, this.NameOf(f.Spouse), x, y, w); int days = Game1.player.GetDaysMarried(); Ui.Fit(b, T.Get(Game1.player.hasRoommate() ? "kin.roommate" : "kin.together", new { days = T.Days(days) }), x, y + 46, w, Ui.Soft); Hearts(b, x, y + 86, f.Hearts, Math.Max(14, f.Hearts), 7); y += 150;
            Ui.Text(b, T.Get("kin.trust"), area.X, y); y += 34; int third = (area.Width - 12) / 3;
            for (int i = 0; i < 3; i++)
            {
                int level = i; var r = new Rectangle(area.X + i * (third + 6), y, third, 48); this.Menu.Button(b, r, T.Get($"kin.trust.{i}"), mouse, () => this.Exchange.Do<bool>(nameof(Market.SetTrust), ok => Game1.playSound(ok ? "smallSelect" : "cancel"), level), tip: T.Get($"kin.trust.{i}.tip"), selected: f.Trust == i);
                if (f.Trust == i) Ui.Fill(b, r.X + 10, r.Bottom - 11, r.Width - 20, 4, Ui.Down); else Ui.Fill(b, new Rectangle(r.X + 4, r.Y + 4, r.Width - 8, r.Height - 8), new Color(255, 236, 190) * .24f);
            }
            y += 54; y += Small(b, f.Trust > 0 && f.Hearts < 4 ? T.Get("kin.trust.early") : T.Get($"kin.trust.{f.Trust}.about"), area.X, y, area.Width, lines: 2) + 10;
        }
        this.DrawDiary(b, new Rectangle(area.X, y, area.Width, area.Bottom - y));
    }

    private void DrawDiary(SpriteBatch b, Rectangle area)
    {
        var diary = this.Family.Diary; Ui.Text(b, T.Get("kin.diary"), area.X, area.Y); var well = new Rectangle(area.X, area.Y + 34, area.Width, area.Height - 34); Ui.Well(b, well);
        if (diary.Count == 0) { this.first = this.last = 0; Small(b, T.Get("kin.diary.empty"), well.X + 18, well.Y + 16, well.Width - 36); return; }
        int width = well.Width - 60, bottom = well.Bottom - 10; if (this.wrapped.Count > 300) this.wrapped.Clear(); string Lines(FamilyNote n) { if (!this.wrapped.TryGetValue(n, out var w) || w.Width != width) this.wrapped[n] = w = (width, Game1.parseText(Ui.Safe(Ui.Small, Household.Text(n)), Ui.Small, (int)(width / Note)).Replace("\r", "").TrimEnd('\n')); return w.Text; }
        int Tall(int i) => Lines(diary[i]).Split('\n').Length * 25 + 10 + (i == this.first || diary[i].Day != diary[i - 1].Day ? 26 : 0);
        // The last page: how many lines from the end still fit whole.
        int room = well.Height - 20, from = diary.Count; while (from > 0 && (room -= Lines(diary[from - 1]).Split('\n').Length * 25 + 10 + (from == diary.Count || diary[from - 1].Day != diary[from].Day ? 26 : 0)) >= 0) from--;
        this.last = Math.Min(from, diary.Count - 1); this.first = Math.Clamp(this.first, 0, this.last); int y = well.Y + 12, shown = 0;
        for (int i = this.first; i < diary.Count && y + Tall(i) <= bottom + 6; i++, shown++)
        {
            var n = diary[i]; var rows = Lines(n).Split('\n'); if (i == this.first || n.Day != diary[i - 1].Day) { Ui.Text(b, n.Day == this.State.Day ? T.Get("kin.today") : T.Date(n.Day), well.X + 14, y, Ui.Soft, scale: .8f); y += 26; }
            var tone = n.Mood > 0 ? Ui.Up : n.Mood < 0 ? Ui.Down : Ui.Line; var box = new Rectangle(well.X + 12, y, width + 18, rows.Length * 25 + 6); if (n.Mood != 0) Ui.Fill(b, box, tone * .13f); Ui.Fill(b, box.X, box.Y, 4, box.Height, tone);
            for (int k = 0; k < rows.Length; k++) Ui.Text(b, rows[k], box.X + 12, y + 3 + k * 25, scale: Note); y += rows.Length * 25 + 10;
        }
        this.Menu.ScrollBar(b, new Rectangle(well.Right - 30, well.Y + 8, 24, well.Height - 16), this.first, diary.Count - this.last, diary.Count);
    }

    // ───── Businesses ─────

    private static string SizeOf(Shop s) => T.Get($"kin.size.{s.Level}");

    private void DrawStrip(SpriteBatch b, List<Shop> shops, Rectangle area, Point mouse)
    {
        int w = (area.Width - (shops.Count - 1) * 8) / shops.Count, x = area.X;
        foreach (var s in shops)
        {
            var r = new Rectangle(x, area.Y, w, area.Height); string tag = NameTag(s); bool on = tag == this.chosen; Ui.Fill(b, r, on ? new Color(255, 222, 150) : r.Contains(mouse) ? Color.White * .4f : Color.White * .2f); if (on) Ui.Fill(b, r.X, r.Bottom - 4, r.Width, 4, Ui.Down);
            this.Portrait(b, s.Owner, r.X + 4, r.Y + 2, 60, MoodOf(s), s.Level < 0); int left = r.X + 82, room = r.Right - left - 6;
            Ui.Fit(b, this.NameOf(s.Owner), left, r.Y + 8, room, s.Level < 0 ? Ui.Soft : Ui.Ink); string state = s.Level < 0 ? T.Get("kin.closed") : s.Level == 0 ? T.Get("kin.soon") : s.RedDays > 0 ? T.Get("kin.debt") : SizeOf(s);
            float scale = Math.Min(Note, room / Math.Max(1, Ui.Size(state).X)); Ui.Text(b, state, left, r.Y + 38, s.Level > 0 && s.RedDays > 0 ? Ui.Down : s.Level == 0 ? Ui.Gold : Ui.Soft, scale: scale);
            this.Menu.Zone(r, () => { this.chosen = tag; Game1.playSound("smallSelect"); }); x += w + 8;
        }
    }

    private static int MoodOf(Shop s) => s.Level < 0 || s.RedDays > 0 ? 2 : s.Level == 0 || Trend(s) > 0 && s.WeekProfit > 0 ? 1 : 0;
    /// <summary>Where profit is heading: the last week against the one before. 1 is up, -1 is down, 0 is flat or too early to tell.</summary>
    private static int Trend(Shop s)
    {
        if (s.History.Count < 10) return 0; double now = s.History.TakeLast(7).Average(), was = s.History.SkipLast(7).TakeLast(7).Average(), step = FamilyCatalog.Turnover[Math.Max(1, s.Level)] * .06; return now > was + step ? 1 : now < was - step ? -1 : 0;
    }

    private void DrawShop(SpriteBatch b, Shop s, Rectangle area, Point mouse)
    {
        int y = area.Y, x = area.X + 152, w = area.Right - x; bool closed = s.Level < 0; this.Portrait(b, s.Owner, area.X, y, 128, MoodOf(s), closed);
        Ui.Title(b, T.Get($"shop.{s.Kind}.name"), x, y, w, closed ? Ui.Soft : null); int text = 48 + Small(b, T.Get($"shop.{s.Kind}.about"), x, y + 48, w, lines: 2); string temper = $"{this.NameOf(s.Owner)}: {this.Character(s.Owner)}"; Ui.Text(b, temper, x, y + text + 6, Ui.Gold, scale: Math.Min(Note, w / Math.Max(1, Ui.Size(temper).X))); y += 148;

        int foot = closed ? 66 : 146, middle = Math.Clamp(area.Bottom - y - foot, 164, 340), stake = closed ? 0 : this.Market.StakeCost(s);
        int step = closed ? 32 : Math.Clamp((middle - (stake > 0 ? 54 : 0)) / (s.Level == 0 ? 4 : stake > 0 ? 5 : 6), 24, 36); // Lines spread apart while there's room, and squeeze when there's a button below.
        var left = new Rectangle(area.X, y, (int)(area.Width * .52), middle); int sx = left.Right + 18, sw = area.Right - sx, sy = y;
        if (s.Level == 0) this.DrawSoon(b, s, left); else this.Menu.Tip(Ui.Chart(b, s.History, left, closed ? s.Day : this.State.Day, v => T.Num(v), 0, closed ? Ui.Soft : s.WeekProfit >= 0 ? Ui.Up : Ui.Down, mouse, fromZero: true));
        void Row(string key, string value, Color? color = null, string? tip = null)
        {
            string name = T.Get(key); Ui.Text(b, name, sx, sy, Ui.Soft); float room = sw - Ui.Size(name).X - 10, scale = Math.Min(1, room / Math.Max(1, Ui.Size(value).X)); Ui.Right(b, value, area.Right, sy + (1 - scale) * 14, color, scale: scale);
            if (tip != null && new Rectangle(sx, sy, sw, step).Contains(mouse)) this.Menu.Tip(tip); sy += step;
        }

        if (closed)
        {
            Row("kin.lived", T.Days(s.Day - s.Opened)); Row("kin.earned", T.Gold(s.Total), s.Total >= 0 ? Ui.Up : Ui.Down); Row("kin.gave", T.Gold(s.Paid), s.Paid > 0 ? Ui.Up : Ui.Soft); if (s.Stake > 0) Row("kin.put", T.Gold(s.Stake)); y += middle + 14;
            int rest = this.Family.Rest.GetValueOrDefault(s.Owner) - this.State.Day; Small(b, T.Get("kin.farewell") + " " + T.Get(rest > 0 ? "kin.rest" : "kin.again", new { days = T.Days(rest) }), area.X, y, area.Width, lines: 2); return;
        }

        int gift = this.Market.GiftSize(s); string cash = s.Level == 0 ? "" : s.Cash < 0 ? "kin.cash.debt" : s.Cash < gift * 1.5 ? "kin.cash.thin" : s.Cash < gift * 5 ? "kin.cash.fine" : "kin.cash.rich";
        if (s.Level > 0) Row("kin.size", SizeOf(s), tip: T.Get("kin.size.tip")); Row("kin.cash", (cash == "" ? "" : T.Get(cash) + ", ") + T.Gold(s.Cash), s.Cash < 0 ? Ui.Down : cash == "kin.cash.thin" ? Ui.Gold : null, T.Get("kin.cash.tip"));
        string fame = T.Get(s.Fame < 30 ? "kin.fame.0" : s.Fame < 55 ? "kin.fame.1" : "kin.fame.2"); Ui.Text(b, T.Get("kin.fame"), sx, sy, Ui.Soft); var meter = new Rectangle(area.Right - 130, sy + 4, 130, 20); Ui.Meter(b, meter, s.Fame / 100, new Color(240, 180, 50)); if (new Rectangle(sx, sy, sw, step).Contains(mouse)) this.Menu.Tip($"{fame}. {T.Get("kin.fame.tip")}"); sy += step;
        bool trying = s.BoostEnd >= this.State.Day; Row("kin.focus", T.Get("kin.focus." + s.Focus), tip: trying ? T.Get("kin.focus.trying", new { days = T.Days(s.BoostEnd - this.State.Day + 1) }) : T.Get("kin.focus.tip"));
        Row("kin.share", s.Share > 0 ? T.Get("kin.share.value", new { pct = $"{s.Share * 100:0}%", gold = T.Gold(s.Paid) }) : T.Get("kin.share.none"), s.Share > 0 ? Ui.Gold : Ui.Soft, T.Get(s.Owner == this.Family.Spouse ? "kin.share.home" : "kin.share.tip"));
        if (stake > 0)
        {
            string owner = s.Owner;
            bool can = Game1.player.Money >= stake; double after = s.Owner == this.Family.Spouse ? FamilyCatalog.SpouseShare + FamilyCatalog.StakeBonus : FamilyCatalog.FriendShare;
            this.Menu.Button(b, new Rectangle(sx, y + middle - 46, sw, 46), T.Get("kin.join", new { gold = T.Gold(stake) }), mouse, () => this.Exchange.Do<int?>(nameof(Market.JoinShop), paid => { if (paid != null) this.first = 0; Game1.playSound(paid is null ? "cancel" : "reward"); }, owner), can, can ? T.Get("kin.join.tip", new { pct = $"{after * 100:0}%" }) : T.Get("no-money"), confirm: "join" + s.Owner);
        }
        else if (s.Stake > 0) Row("kin.put", T.Gold(s.Stake), Ui.Soft);
        y += middle + 10;

        // The owner's answer to today's help matters more than observations: there's still a week until the next one anyway.
        var answer = this.Family.Diary.FirstOrDefault(n => n.Who == s.Owner && n.Day == this.State.Day && (n.Key.StartsWith("helped") || n.Key == "ignored" || n.Key == "joined" && s.Level == 0)); string say = answer is null ? "" : $"family.say.{answer.Key}.{answer.Day % 2}";
        if (answer != null) Small(b, $"«{Household.Text(answer, say)}»", area.X, y, area.Width, Ui.Ink, 2); else Small(b, this.Signs(s), area.X, y, area.Width, s.RedDays > 0 ? Ui.Down : null, 2); y = area.Bottom - 80;
        this.DrawHelp(b, s, new Rectangle(area.X, y, area.Width, 80), mouse);
    }

    private void DrawSoon(SpriteBatch b, Shop s, Rectangle box)
    {
        Ui.Well(b, box); int left = Math.Max(0, s.Day - this.State.Day); int y = box.Center.Y - 50; Ui.Center(b, T.Get("kin.prepares"), box.Center.X, y); Ui.Meter(b, new Rectangle(box.X + 40, y + 38, box.Width - 80, 24), 1 - left / (double)FamilyCatalog.Prepare, new Color(240, 180, 50)); Ui.Center(b, T.Get("kin.opens", new { date = T.Date(s.Day), days = T.Days(left) }), box.Center.X, y + 70, Ui.Soft, scale: Note);
    }

    /// <summary>Character in words: it shows whether they'll listen to advice and what to expect.</summary>
    private string Character(string who)
    {
        var t = this.Market.TemperOf(who); var list = new List<string>(); if (t.Nerve >= .6) list.Add("bold"); else if (t.Nerve <= .3) list.Add("shy"); if (t.Sense >= .65) list.Add("sharp"); else if (t.Sense <= .45) list.Add("clumsy"); if (t.Pride >= .5) list.Add("proud"); else if (t.Pride <= .2) list.Add("open");
        return list.Count == 0 ? T.Get("kin.temper.even") : string.Join(", ", list.Select(k => T.Get("kin.temper." + k)));
    }

    /// <summary>What an outsider can see. It doesn't say outright what the business lacks: the player decides.</summary>
    private string Signs(Shop s)
    {
        if (s.Level == 0) return T.Get("kin.sign.soon"); var def = FamilyCatalog.Shop(s.Kind); var signs = new List<string>(); int trend = Trend(s); double season = def.Seasons[Market.SeasonOf(this.State.Day)];
        if (s.RedDays > 0) signs.Add(T.Get("kin.sign.debt", new { days = T.Days(s.RedDays) })); else if (s.Cash < this.Market.GiftSize(s) * 1.5) signs.Add(T.Get("kin.sign.cash"));
        if (s.Fame < 40) signs.Add(T.Get("kin.sign.fame")); if (trend < 0) signs.Add(T.Get("kin.sign.down")); else if (trend > 0) signs.Add(T.Get("kin.sign.up"));
        if (season <= .9) signs.Add(T.Get("kin.sign.offseason")); if (def.Buys is { } buys && this.Market.SectorPrice(buys) > 1.12) signs.Add(T.Get("kin.sign.costs", new { sector = T.Name(buys) })); if (def.Sells is { } sells && this.Market.SectorPrice(sells) < .9) signs.Add(T.Get("kin.sign.cheap", new { sector = T.Name(sells) }));
        if (s.SuppliesEnd >= this.State.Day) signs.Add(T.Get("kin.sign.stocked", new { days = T.Days(s.SuppliesEnd - this.State.Day + 1) }));
        return signs.Count == 0 ? T.Get("kin.sign.calm") : string.Join(" ", signs.Take(3));
    }

    private void DrawHelp(SpriteBatch b, Shop s, Rectangle area, Point mouse)
    {
        int wait = this.Market.HelpWait(s), wallet = Game1.player.Money, gift = this.Market.GiftSize(s); bool fed = this.Market.Fed(s), open = s.Level > 0 && wait == 0 && !fed; string? why = s.Level == 0 ? T.Get("kin.help.soon") : wait > 0 ? T.Get("kin.help.wait", new { days = T.Days(wait) }) : fed ? T.Get("kin.help.fed" + this.Sex(s.Owner)) : null;
        int gap = 8, w = (area.Width - 5 * gap - 14) / 6, x = area.X, advice = area.X + 3 * (w + gap) + 14; Ui.Fit(b, why is null || s.Level == 0 ? T.Get("kin.help") : wait > 0 ? T.Get("kin.help.later", new { days = T.Days(wait) }) : T.Get("kin.help.self" + this.Sex(s.Owner)), area.X, area.Y, advice - area.X - 20, why != null && s.Level > 0 ? Ui.Gold : Ui.Ink); Ui.Text(b, T.Get("kin.advice"), advice, area.Y);
        string owner = s.Owner; void Button(string how, bool can, string tip)
        {
            string label = T.Get("kin.help." + how); this.Menu.Button(b, new Rectangle(x, area.Y + 32, w, 48), label, mouse, () => this.Exchange.Do<(int Cost, bool Worked)?>(nameof(Market.HelpShop), got =>
            {
                if (got is not { } done) { Game1.playSound("cancel"); return; }
                this.first = 0; Game1.playSound(!done.Worked ? "cancel" : done.Cost > 0 ? "purchase" : "give_gift");
            }, owner, how), open && can, why ?? tip); x += w + gap;
        }

        Button("money", wallet >= gift, wallet >= gift ? T.Get("kin.help.money.tip", new { gold = T.Gold(gift) }) : T.Get("kin.help.money.no", new { gold = T.Gold(gift) }));
        var sector = this.Market.NeedsOf(s); double need = this.Market.SuppliesValue(s), have = sector is null ? 0 : this.Market.Me.Depot.Where(l => this.Market.Goods[l.Key].Sector == sector).Sum(l => l.Value.Count * this.Market.Goods[l.Key].BasePrice * this.Market.PriceOf(l.Key));
        Button("goods", sector != null && have >= need, sector is not { } kind ? T.Get("kin.help.goods.none") : T.Get(have >= need ? "kin.help.goods.tip" : "kin.help.goods.no", new { sector = T.Name(kind), gold = T.Gold(need), have = T.Gold(have) }));
        Button("word", this.Market.Me.Brand >= 2, T.Get(this.Market.Me.Brand >= 2 ? "kin.help.word.tip" : "kin.help.word.no")); x = advice;
        foreach (string focus in new[] { "price", "quality", "thrift" }) Button("advice." + focus, true, T.Get($"kin.help.advice.{focus}.tip"));
    }

    // ───── While nobody has started anything ─────

    /// <summary>What comes next: preparations, opening, help. Shown while there's room under the people cards.</summary>
    private static void DrawSteps(SpriteBatch b, Rectangle area)
    {
        Ui.Text(b, T.Get("kin.steps"), area.X, area.Y); int w = (area.Width - 24) / 3, h = Math.Min(area.Height - 38, 164);
        for (int i = 0; i < 3; i++) { var r = new Rectangle(area.X + i * (w + 12), area.Y + 38, w, h); Ui.Well(b, r); Ui.Fit(b, T.Get($"kin.step.{i}"), r.X + 16, r.Y + 14, w - 32); Small(b, T.Get($"kin.step.{i}.about"), r.X + 16, r.Y + 46, w - 32, lines: (h - 56) / 26); }
    }

    private void DrawNobody(SpriteBatch b, Rectangle area, Point mouse)
    {
        var f = this.Family; bool ready = f.Spouse != "" || this.close.Any(c => c.Hearts >= 8); int y = area.Y; Ui.Title(b, T.Get(ready ? "kin.quiet" : "kin.nobody"), area.X, y, area.Width); y += 50; y += Small(b, T.Get(ready ? "kin.quiet.about" : "kin.nobody.about"), area.X, y, area.Width) + 18;
        var list = this.close.AsEnumerable(); if (f.Spouse != "") list = list.Prepend((f.Spouse, f.Hearts)); var cards = list.Take(Math.Max(2, (area.Bottom - y - 38) / 108 * 2)).ToList(); if (cards.Count == 0) { DrawSteps(b, new Rectangle(area.X, y, area.Width, area.Bottom - y)); return; }
        Ui.Text(b, T.Get(ready ? "kin.dreamers" : "kin.closest"), area.X, y); y += 38; int w = (area.Width - 12) / 2;
        for (int i = 0; i < cards.Count; i++)
        {
            var (who, hearts) = cards[i]; bool home = who == f.Spouse, near = home ? hearts >= 6 : hearts >= 8; var r = new Rectangle(area.X + i % 2 * (w + 12), y + i / 2 * 108, w, 100); Ui.Fill(b, r, near ? new Color(255, 236, 180) : Color.White * .2f); Ui.Fill(b, r.X, r.Y, 4, r.Height, near ? Ui.Gold : Ui.Line);
            this.Portrait(b, who, r.X + 14, r.Y + 14, 64, near ? 1 : 0); int x = r.X + 98, room = r.Right - x - 10; Ui.Fit(b, this.NameOf(who), x, r.Y + 8, room);
            int all = Math.Max(hearts, home ? 6 : 8); Hearts(b, x, r.Y + 42, hearts, all, all, Math.Min(24, room / all)); int rest = f.Rest.GetValueOrDefault(who, -999) - this.State.Day;
            string line = !near ? T.Get("kin.need", new { n = (home ? 6 : 8) - hearts }) : rest > 0 ? T.Get("kin.resting") : f.Failures.GetValueOrDefault(who) > 0 ? T.Get("kin.rethinks") : T.Get("kin.dreams", new { shop = T.Get($"shop.{this.Market.TemperOf(who).Shop}.name") });
            float scale = Math.Min(Note, room / Math.Max(1, Ui.Size(line).X)); Ui.Text(b, line, x, r.Y + 66, Ui.Soft, scale: scale);
        }
        y += (cards.Count + 1) / 2 * 108 + 14; if (area.Bottom - y >= 178) DrawSteps(b, new Rectangle(area.X, y, area.Width, area.Bottom - y));
    }
}
