using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using StardewValley;
using StardewValley.Menus;

namespace ValleyExchange.UI;

/// <summary>The exchange screen: frame, tabs, tooltips. Clickable areas are rebuilt on every draw.</summary>
internal sealed class ExchangeMenu : IClickableMenu
{
    private static readonly (Tab Tab, string Icon)[] Tabs = { (Tab.Market, "336"), (Tab.News, "102"), (Tab.Contracts, "79"), (Tab.Firms, "167"), (Tab.Company, "166"), (Tab.Works, "335"), (Tab.Club, "279"), (Tab.Saga, "107"), (Tab.Family, "458"), (Tab.Neighbors, "434") };
    /// <summary>Only tabs that have a page are visible: to hide a tab is to not create it.</summary>
    private IEnumerable<(Tab Tab, string Icon)> Shown => Tabs.Where(t => this.pages.ContainsKey(t.Tab));

    public Exchange Exchange { get; }
    private readonly Dictionary<Tab, Page> pages; private Tab tab;
    private readonly List<(Rectangle Area, Action Act)> zones = new();
    private string? tip; private string? armed; private double armedUntil; private double? waitFrom;

    public ExchangeMenu(Exchange exchange, Tab tab)
    {
        this.Exchange = exchange; this.tab = tab;
        this.pages = new() { [Tab.Market] = new MarketPage(this), [Tab.News] = new NewsPage(this), [Tab.Contracts] = new ContractsPage(this), [Tab.Firms] = new FirmsPage(this), [Tab.Company] = new CompanyPage(this), [Tab.Works] = new WorksPage(this), [Tab.Club] = new ClubPage(this), [Tab.Saga] = new SagaPage(this) };
        if (Household.Enabled) this.pages[Tab.Family] = new FamilyPage(this);
        if (exchange.Market.Company) this.pages[Tab.Neighbors] = new NeighborsPage(this);
        if (!this.pages.ContainsKey(tab)) this.tab = Tab.Market;
        this.Layout();
    }

    private void Layout()
    {
        int w = Math.Min(1280, Game1.uiViewport.Width - 48), h = Math.Min(800, Game1.uiViewport.Height - 40);
        this.initialize((Game1.uiViewport.Width - w) / 2, (Game1.uiViewport.Height - h) / 2, w, h, true);
        this.upperRightCloseButton.setPosition(this.xPositionOnScreen + w - 40, this.yPositionOnScreen - 12);
    }

    public override void gameWindowSizeChanged(Rectangle oldBounds, Rectangle newBounds) => this.Layout();
    public override bool overrideSnappyMenuCursorMovementBan() => true;

    public void Go(Tab to) { if (this.tab == to || !this.pages.ContainsKey(to)) return; this.tab = to; this.armed = null; Game1.playSound("smallSelect"); }
    /// <summary>The neighboring tab, wrapping around.</summary>
    private void Step(int by) { var tabs = this.Shown.Select(t => t.Tab).ToList(); this.Go(tabs[(tabs.IndexOf(this.tab) + by + tabs.Count) % tabs.Count]); }
    public void ShowGood(string id) { ((MarketPage)this.pages[Tab.Market]).Select(id); this.Go(Tab.Market); }

    // ───── For tabs ─────

    public void Zone(Rectangle area, Action act) => this.zones.Add((area, act));
    public void Tip(string? text) { if (!string.IsNullOrEmpty(text)) this.tip = text; }

    /// <summary>A button with a caption. A gray one can't be pressed, but the tooltip explains why.</summary>
    /// <param name="confirm">Confirmation key: the first click asks again, the second does it.</param>
    public void Button(SpriteBatch b, Rectangle r, string label, Point mouse, Action act, bool enabled = true, string? tip = null, bool selected = false, string? confirm = null)
    {
        bool hover = r.Contains(mouse), asks = confirm != null && this.armed == confirm && Game1.currentGameTime.TotalGameTime.TotalSeconds < this.armedUntil;
        Ui.Button(b, r, !enabled ? new Color(190, 180, 165) : asks ? new Color(255, 170, 120) : selected ? new Color(255, 214, 120) : hover ? Color.White : new Color(255, 240, 215));
        if (asks) label = T.Get("confirm"); float scale = Math.Min(1, (r.Width - 20) / Math.Max(1, Ui.Size(label).X));
        Ui.Center(b, label, r.Center.X, r.Center.Y - 16 * scale + 2, enabled ? Ui.Ink : Ui.Soft * .7f, scale: scale);
        if (hover) this.Tip(tip); if (!enabled) return;
        this.Zone(r, confirm is null || asks ? () => { this.armed = null; act(); } : () => { this.armed = confirm; this.armedUntil = Game1.currentGameTime.TotalGameTime.TotalSeconds + 4; Game1.playSound("smallSelect"); });
    }

    public void ScrollBar(SpriteBatch b, Rectangle track, int first, int visible, int total)
    {
        if (total <= visible) return;
        drawTextureBox(b, Game1.mouseCursors, new Rectangle(403, 383, 6, 6), track.X, track.Y, 24, track.Height, Color.White, 4f, false);
        int y = track.Y + (int)((track.Height - 40) * first / (float)(total - visible));
        b.Draw(Game1.mouseCursors, new Vector2(track.X, y), new Rectangle(435, 463, 6, 10), Color.White, 0, Vector2.Zero, 4f, SpriteEffects.None, .88f);
    }

    // ───── Drawing and input ─────

    public override void draw(SpriteBatch b)
    {
        this.zones.Clear(); this.tip = null; var mouse = new Point(Game1.getMouseX(true), Game1.getMouseY(true));
        b.Draw(Game1.fadeToBlackRect, Game1.graphics.GraphicsDevice.Viewport.Bounds, Color.Black * .6f);
        drawTextureBox(b, Game1.mouseCursors, new Rectangle(384, 373, 18, 18), this.xPositionOnScreen, this.yPositionOnScreen, this.width, this.height, Color.White, 4f);

        int y = this.yPositionOnScreen + 24; this.DrawTabs(b, new Rectangle(this.xPositionOnScreen + 28, y, this.width - 56, 60), mouse);
        this.pages[this.tab].Draw(b, new Rectangle(this.xPositionOnScreen + 28, y + 72, this.width - 56, this.height - 24 - 72 - 28), mouse);
        this.DrawWait(b); this.upperRightCloseButton.draw(b);
        if (this.tip != null) drawHoverText(b, string.Join("\n", Ui.Safe(Ui.Small, this.tip).Split('\n').Select(line => Game1.parseText(line, Ui.Small, 420).TrimEnd())), Ui.Small);
        this.drawMouse(b);
    }

    /// <summary>The tab bar: however many tabs there are, the width is split by caption length, and the letter size is the same for all.
    /// Very tight: the open tab keeps its caption, the others get an icon with a tooltip.</summary>
    private void DrawTabs(SpriteBatch b, Rectangle bar, Point mouse)
    {
        const int gap = 4, edge = 16, side = 26, frame = 2 * edge + side; var tabs = this.Shown.Select(t => (t.Tab, t.Icon, Label: T.Get("tab." + t.Tab.ToString().ToLowerInvariant()))).ToList();
        int free = bar.Width - (tabs.Count - 1) * gap - tabs.Count * frame; float size = Math.Min(1, (free - tabs.Count * 5) / Math.Max(1, tabs.Sum(t => Ui.Size(t.Label).X))); bool tight = size < .7f; if (tight) size = .9f;
        float Need(Tab t, string label) => tight && t != this.tab ? 0 : Ui.Size(label).X * size + 5; float spare = Math.Max(0, free - tabs.Sum(t => Need(t.Tab, t.Label))) / tabs.Count, x = bar.X;
        foreach (var (t, icon, label) in tabs)
        {
            float need = Need(t, label), w = frame + need + spare; var r = new Rectangle((int)x, bar.Y, (int)(x + w) - (int)x, bar.Height); bool on = t == this.tab, hover = r.Contains(mouse); int left = r.X + (int)((r.Width - side - need) / 2);
            Ui.Row(b, r, on ? Color.White : hover ? new Color(245, 225, 195) : new Color(215, 185, 150)); Ui.Item(b, icon, left, r.Y + 17, side); if (need > 0) Ui.Text(b, label, left + side + 5, r.Y + 30 - 15 * size, on ? Ui.Ink : Ui.Soft, scale: size); else if (hover) this.Tip(label);
            if (on) Ui.Fill(b, r.X + 12, r.Bottom - 10, r.Width - 24, 4, Ui.Down);
            this.Zone(r, () => this.Go(t)); x += w + gap;
        }
    }

    /// <summary>The deal went off to the farm host. The answer is usually faster than the eye, so we don't mention it right away.</summary>
    private void DrawWait(SpriteBatch b)
    {
        double now = Game1.currentGameTime.TotalGameTime.TotalSeconds; if (!this.Exchange.Ledger.Busy) { this.waitFrom = null; return; } if (now - (this.waitFrom ??= now) < .5) return;
        string text = T.Get("wait"); int w = (int)Ui.Size(text).X + 100; var r = new Rectangle(this.xPositionOnScreen + (this.width - w) / 2, this.yPositionOnScreen + this.height - 46, w, 60); Ui.Row(b, r, new Color(255, 244, 208)); Ui.Text(b, text, r.X + 26, r.Y + 16, Ui.Soft);
        for (int i = 0; i < 3; i++) Ui.Fill(b, r.Right - 60 + i * 12, r.Y + 29 - ((int)(now * 4) % 4 == i ? 5 : 0), 7, 7, Ui.Gold);
    }

    public override void receiveLeftClick(int x, int y, bool playSound = true)
    {
        if (this.upperRightCloseButton.containsPoint(x, y)) { this.exitThisMenu(); return; }
        if (this.Exchange.Ledger.Busy) return; // The previous deal is still on the way: a new one based on old numbers would be a mistake.
        for (int i = this.zones.Count - 1; i >= 0; i--) if (this.zones[i].Area.Contains(x, y)) { this.zones[i].Act(); return; }
    }

    public override void receiveScrollWheelAction(int direction) => this.pages[this.tab].Scroll(direction > 0 ? -1 : 1);

    public override void receiveKeyPress(Keys key)
    {
        if (key == Keys.Escape || Game1.options.doesInputListContain(Game1.options.menuButton, key)) { this.exitThisMenu(); return; }
        if (key is Keys.Down or Keys.Up) this.pages[this.tab].Scroll(key == Keys.Down ? 1 : -1);
        if (key is Keys.Left or Keys.Right) this.Step(key == Keys.Right ? 1 : -1);
    }

    public override void receiveGamePadButton(Buttons b)
    {
        if (b is Buttons.LeftShoulder or Buttons.RightShoulder) this.Step(b == Buttons.RightShoulder ? 1 : -1);
        else if (b == Buttons.B) this.exitThisMenu();
    }
}
