using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using ValleyExchange.Core;

namespace ValleyExchange.UI;

/// <summary>A tab with sub-tabs, a wallet and a pop-up reply: the common base of "Defense" and "Club".</summary>
internal abstract class Board : Page
{
    /// <summary>The last frame's buttons by name, with label scale: the in-game check presses exactly what the player sees.</summary>
    internal readonly Dictionary<string, (Rectangle Area, bool Enabled, float Scale, string? Why)> Spots = new();
    internal string Sub;
    private readonly string prefix; private readonly string[] subs;
    protected virtual IEnumerable<string> Subs => this.subs;
    protected virtual string Label(string sub) => T.Get($"{this.prefix}.sub.{sub}");
    /// <summary>The sub-tab wants attention: something on it is waiting for a reply.</summary>
    protected virtual bool Marked(string sub) => false;
    private string? toast; private bool toastGood; private double toastUntil;
    protected int First;
    /// <summary>How many list rows didn't fit: there's nowhere further to scroll.</summary>
    protected int MaxFirst;

    protected Board(ExchangeMenu menu, string prefix, params string[] subs) : base(menu) { this.prefix = prefix; this.subs = subs; this.Sub = subs[0]; }

    protected abstract void Body(SpriteBatch b, Rectangle area, Point mouse);
    protected virtual void OnSub() { }
    public override void Scroll(int rows) => this.First = Math.Clamp(this.First + rows, 0, this.MaxFirst);

    public sealed override void Draw(SpriteBatch b, Rectangle area, Point mouse)
    {
        this.Spots.Clear(); this.MaxFirst = 0; var subs = this.Subs.ToList(); if (!subs.Contains(this.Sub)) this.Sub = subs[0]; string money = T.Gold(Game1.player.Money); int purse = (int)Ui.Size(money).X + 44, w = Math.Min(230, (area.Width - purse - 20) / subs.Count), x = area.X;
        foreach (string sub in subs)
        {   // Like the big tabs, only without a frame: orange buttons are left for actions.
            var r = new Rectangle(x, area.Y, w - 6, 44); bool on = this.Sub == sub; string label = this.Label(sub); float scale = Math.Min(1, (r.Width - 16) / Ui.Size(label).X); Ui.Fill(b, r, on ? new Color(255, 206, 110) : r.Contains(mouse) ? new Color(255, 236, 190) : new Color(240, 196, 128)); Ui.Fill(b, r.X, r.Bottom - 4, r.Width, 4, on ? Ui.Down : Ui.Line);
            Ui.Center(b, label, r.Center.X, r.Y + 7, on ? Ui.Ink : Ui.Soft, scale: scale); if (this.Marked(sub)) { Ui.Fill(b, r.Right - 26, r.Y + 4, 20, 24, Ui.Ink); Ui.Fill(b, r.Right - 24, r.Y + 6, 16, 20, new Color(240, 70, 50)); Ui.Fill(b, r.Right - 18, r.Y + 9, 4, 8, Color.White); Ui.Fill(b, r.Right - 18, r.Y + 19, 4, 4, Color.White); } this.Spots["sub-" + sub] = (r, true, scale, null); this.Menu.Zone(r, () => { if (this.Sub == sub) return; this.Sub = sub; this.First = 0; this.OnSub(); Game1.playSound("smallSelect"); }); x += w;
        }
        Ui.Right(b, money, area.Right - 4, area.Y + 9); Ui.Coin(b, area.Right - purse + 4, area.Y + 9);
        this.Body(b, new Rectangle(area.X, area.Y + 56, area.Width, area.Height - 56), mouse); this.First = Math.Clamp(this.First, 0, this.MaxFirst); this.DrawToast(b, new Rectangle(area.X, area.Y - 6, area.Width - purse - 24, 0));
    }

    // ───── Buttons and money ─────

    /// <param name="why">Why it can't be pressed; empty means it can.</param>
    /// <param name="sure">Ask again: the action is irreversible or expensive.</param>
    protected void Press(SpriteBatch b, string name, Rectangle r, string label, Point mouse, Action act, string? why = null, string? tip = null, bool selected = false, bool sure = false)
    {
        this.Spots[name] = (r, why is null, Math.Min(1, (r.Width - 20) / Math.Max(1, Ui.Size(label).X)), why); this.Menu.Button(b, r, label, mouse, act, why is null, why ?? tip, selected, sure ? name : null);
    }

    /// <summary>Already bought: a green badge instead of a button, so it isn't confused with "can't".</summary>
    protected void Done(SpriteBatch b, string name, Rectangle r, string label, Point mouse, string why)
    {
        float scale = Math.Min(1, (r.Width - 20) / Math.Max(1, Ui.Size(label).X)); this.Spots[name] = (r, false, scale, why); Ui.Fill(b, r, new Color(120, 170, 80)); var inner = r; inner.Inflate(-4, -4); Ui.Fill(b, inner, new Color(222, 236, 172)); Ui.Center(b, label, r.Center.X, r.Center.Y - 16 * scale + 2, Ui.Ink, scale: scale); if (r.Contains(mouse)) this.Menu.Tip(why);
    }

    protected static string? Poor(int cost) => Game1.player.Money >= cost ? null : T.Get("no-money");

    /// <summary>The market's reply out loud: the ledger has already moved the money. Null means the deal didn't happen.</summary>
    protected static bool Paid(int? cost, string sound = "purchase") { Game1.playSound(cost is null ? "cancel" : sound); return cost != null; }

    // ───── Text ─────

    protected static string Pct(double part) => $"{Math.Round(part * 100):0}%";

    protected static int Line => Math.Max(28, Ui.Small.LineSpacing);

    /// <summary>A paragraph no taller than the given number of lines: the rest goes into a tooltip so a long translation doesn't run into its neighbors.</summary>
    protected int Para(SpriteBatch b, string text, int x, int y, int width, int lines, Point mouse, Color? color = null)
    {
        if (lines <= 0) return 0; var all = Game1.parseText(Ui.Safe(Ui.Small, text), Ui.Small, width).Split('\n').Select(l => l.TrimEnd('\r', ' ')).ToList(); bool cut = all.Count > lines; if (cut) { all = all.Take(lines).ToList(); all[^1] = all[^1].TrimEnd('.', ',', ' ') + "..."; }
        for (int i = 0; i < all.Count; i++) Ui.Text(b, all[i], x, y + i * Line, color); int h = all.Count * Line; if (cut && new Rectangle(x, y, width, h).Contains(mouse)) this.Menu.Tip(text); return h;
    }

    /// <summary>A "name: value" row with a note on hover.</summary>
    protected void Fact(SpriteBatch b, string name, string value, Rectangle r, Point mouse, Color? color = null, string? tip = null)
    {
        Ui.Right(b, value, r.Right, r.Y, color); Ui.Fit(b, name, r.X, r.Y, r.Width - Ui.Size(value).X - 16, Ui.Soft); if (tip != null && r.Contains(mouse)) this.Menu.Tip(tip);
    }

    protected static void Head(SpriteBatch b, string text, int x, int y, int width, string? right = null, Color? color = null)
    {
        float w = right is null ? 0 : Ui.Size(right).X + 16; if (right != null) Ui.Right(b, right, x + width, y, color); Ui.Fit(b, text, x, y, width - w); Ui.Fill(b, x, y + 30, width, 4, Ui.Line);
    }

    // ───── Reply to an action ─────

    protected void Say(string text, bool good = true) { this.toast = text; this.toastGood = good; this.toastUntil = Now + 7; }
    protected static double Now => Game1.currentGameTime.TotalGameTime.TotalSeconds;
    internal string? Toast => Now < this.toastUntil ? this.toast : null;

    private void DrawToast(SpriteBatch b, Rectangle area)
    {
        // Over the sub-tabs: every screen has buttons lower down, and the wallet on the right must stay visible, the change shows there.
        if (this.Toast is not { } text) return; var color = this.toastGood ? Ui.Up : Ui.Down; var r = new Rectangle(area.X, area.Y, area.Width, Ui.Wrap(b, text, 0, 0, area.Width - 48, draw: false) + 24); this.Spots["toast"] = (r, true, 1, null);
        Ui.Fill(b, r, color); var inner = r; inner.Inflate(-4, -4); Ui.Fill(b, inner, new Color(255, 244, 208)); Ui.Fill(b, r.X, r.Y, 14, r.Height, color); Ui.Wrap(b, text, r.X + 30, r.Y + 12, area.Width - 48);
        this.Menu.Zone(r, () => this.toastUntil = 0);
    }

    // ───── Company choice ─────

    /// <summary>List of companies: whom to aim the dragon at (buttons) or whom to pick for sabotage (rows).</summary>
    protected void Firms(SpriteBatch b, Rectangle area, int row, Point mouse, Action<string> pick, string? selected = null, bool sure = false, bool plain = false)
    {
        int y = area.Y; foreach (var f in Catalog.Firms)
        {
            string id = f.Id; var r = new Rectangle(area.X, y, area.Width, row - 4); string tip = this.Market.Controls(id) ? T.Get("saga.own-firm") : T.Get($"firm.{id}.kind"); bool on = id == selected;
            if (!plain) this.Press(b, "firm-" + id, r, T.Firm(id), mouse, () => pick(id), selected: on, sure: sure, tip: tip);
            else
            {   // On a short row the button frame cuts off letters.
                float scale = Math.Min(1, (r.Width - 52) / Ui.Size(T.Firm(id)).X); Ui.Fill(b, r, on ? new Color(255, 206, 110) : Color.White * (r.Contains(mouse) ? .6f : .28f)); if (on) Ui.Fill(b, r.X, r.Y, 6, r.Height, Ui.Down); Ui.Text(b, T.Firm(id), r.X + 44, r.Center.Y - 14 * scale, on ? Ui.Ink : Ui.Soft, scale: scale); this.Spots["firm-" + id] = (r, true, scale, null); this.Menu.Zone(r, () => pick(id)); if (r.Contains(mouse)) this.Menu.Tip(tip);
            }
            Ui.Fill(b, r.X + 14, r.Center.Y - 9, 18, 18, Ui.Ink); Ui.Fill(b, r.X + 16, r.Center.Y - 7, 14, 14, Ui.FirmColors[id]); y += row;
        }
    }
}

/// <summary>Story portraits and icons.</summary>
internal static class SagaArt
{
    private static Texture2D? bosses;
    public static readonly Dictionary<Threat, string> Icons = new() { [Threat.Crops] = "(O)24", [Threat.Fire] = "(O)82", [Threat.Theft] = "(O)166", [Threat.Frost] = "(O)84" };
    public static readonly Dictionary<string, string> DefenseIcons = new() { ["guards"] = "(W)3", ["walls"] = "(O)322", ["tower"] = "(T)GoldWateringCan", ["stoves"] = "(BC)13", ["scarecrows"] = "(BC)8", ["scouts"] = "(BC)95", ["vault"] = "(BC)130" };

    /// <summary>Any game item's icon fitted into a square: tall machines and fences are centered.</summary>
    public static void Icon(SpriteBatch b, string id, float x, float y, float size, float alpha = 1)
    {
        var data = ItemRegistry.GetDataOrErrorItem(id); var src = data.GetSourceRect(); float scale = size / Math.Max(src.Width, src.Height); var at = new Vector2((int)(x + (size - src.Width * scale) / 2), (int)(y + (size - src.Height * scale) / 2));
        b.Draw(data.GetTexture(), at + new Vector2(-3, 3), src, Color.Black * .25f * alpha, 0, Vector2.Zero, scale, SpriteEffects.None, .85f); b.Draw(data.GetTexture(), at, src, Color.White * alpha, 0, Vector2.Zero, scale, SpriteEffects.None, .86f);
    }

    public static string Name(Threat t) => T.Get("threat." + t.ToString().ToLowerInvariant());

    /// <summary>A 64×64 boss portrait, scaled up only by whole factors so the pixels don't blur.</summary>
    public static void Boss(SpriteBatch b, Exchange exchange, string id, int x, int y, int scale, Color? tint = null)
    {
        if (exchange.Host is not { } host) return; bosses ??= host.Mod.Helper.ModContent.Load<Texture2D>("assets/bosses/portraits.png");
        int i = Array.FindIndex(SagaCatalog.Bosses, d => d.Id == id); b.Draw(bosses, new Vector2(x, y), new Rectangle(i * 64, 0, 64, 64), tint ?? Color.White, 0, Vector2.Zero, scale, SpriteEffects.None, .87f);
    }

    /// <summary>A valley resident's face from the game's own sheet.</summary>
    public static void Npc(SpriteBatch b, string name, int x, int y, float scale)
    {
        var sheet = Game1.getCharacterFromName(name)?.Portrait ?? Game1.content.Load<Texture2D>("Portraits\\" + name); b.Draw(sheet, new Vector2(x, y), new Rectangle(0, 0, 64, 64), Color.White, 0, Vector2.Zero, scale, SpriteEffects.None, .87f);
    }
}
