// Screenshots for the README, in English. Run: PARTS="CoverPages CoverYard CoverFire CoverDragon" tests/ingame/run.sh
using System; using System.Collections.Generic; using System.Linq;
using HarmonyLib; using Microsoft.Xna.Framework; using Microsoft.Xna.Framework.Graphics; using StardewModdingAPI; using StardewValley.BellsAndWhistles; using StardewValley; using StardewValley.Menus; using StardewValley.Tools;
using ValleyExchange; using ValleyExchange.Core; using ValleyExchange.Saga; using ValleyExchange.UI; using Court = ValleyExchange.Saga.Yard;
namespace ExchangeHarness;

public sealed partial class ModEntry
{
    static bool ForCover => Part.StartsWith("Cover");
    /// No key hints and no mouse pointer in the pictures. Called every tick.
    static void Tidy() { if (!ForCover) return; Game1.options.hardwareCursor = true; for (int i = Game1.onScreenMenus.Count - 1; i >= 0; i--) if (Game1.onScreenMenus[i] is ButtonTutorialMenu) Game1.onScreenMenus.RemoveAt(i); }

    IEnumerable<int> Frame(string name) { var menu = (ExchangeMenu)Game1.activeClickableMenu; menu.gameWindowSizeChanged(default, default); foreach (int k in this.Drawn()) yield return k; yield return 90; foreach (int k in this.Drawn()) yield return k; this.shot = name; yield return 4; while (this.shot != null) yield return 1; }

    IEnumerable<int> CoverPages()
    {
        Watch(); foreach (int w in this.Start()) yield return w; var m = this.Ex.Market; var p = Game1.player; Game1.game1.SetWindowSize(1440, 810); yield return 30; p.Money = 1_250_000; this.Thrive(m, false); TaxCalm(m); Bag(Make("24", 35), Make("334", 5), Make("348", 8, 0, "268"), Make("190", 12, 2)); Game1.hudMessages.Clear();
        this.market.Open(Tab.Market); foreach (int k in this.Frame("market")) yield return k; foreach (string good in new[] { "24", "348", "334", "184" }) { this.Screen.ShowGood(good); foreach (int k in this.Frame("market-" + good)) yield return k; }
        this.market.Open(Tab.Works); foreach (int k in this.Frame("works")) yield return k; foreach (int k in this.Press("Restaurant")) yield return k; foreach (int k in this.Frame("diner")) yield return k; this.market.Open(Tab.Firms); foreach (int k in this.Frame("firms")) yield return k; this.market.Open(Tab.Company); foreach (int k in this.Frame("company")) yield return k;
        // Family
        Game1.exitActiveMenu(); Wed("Abigail", 9); Game1.player.friendshipData["Abigail"].WeddingDate = new WorldDate { TotalDays = Game1.Date.TotalDays - 83 }; Befriend("Penny", 8); Befriend("Sam", 8); int today = m.State.Day; this.Kin.Shops.Clear();
        this.Kin.Spouse = "Abigail"; this.Kin.Hearts = 9; this.Kin.Since = Math.Max(1, today - 40); var dice = new Random(3);
        foreach (var (who, kind, level) in new[] { ("Abigail", "caves", 2), ("Penny", "school", 1), ("Sam", "band", 0) }) this.Kin.Shops.Add(new Shop { Owner = who, Kind = kind, Level = level, Day = level == 0 ? today + 3 : today - 4, Opened = today - 60, Cash = 1_800 * level, Fame = 20 + 25 * level, Stake = level == 2 ? 2_000 : 0, Share = level == 2 ? .15 : 0, Paid = 1_240 * level, History = Enumerable.Range(0, 28).Select(i => (int)(180 + i * 9 + 90 * Math.Sin(i * .7) + dice.Next(-70, 70))).ToList() });
        this.Kin.Diary.Clear(); foreach (var (ago, key, who, kind, gold, n, mood) in new[] { (0, "water", "Abigail", "", 0, 48, 1), (0, "share", "Abigail", "caves", 310, 0, 1), (1, "cook", "Abigail", "", 0, 1, 1), (2, "plans", "Sam", "band", 0, 0, 0), (3, "trade", "Abigail", "348", 4_670, 10, 1), (5, "guard", "Abigail", "", 0, 0, 1), (6, "grew", "Abigail", "caves", 0, 0, 1) }) this.Kin.Diary.Add(new FamilyNote { Day = today - ago, Key = key, Who = who, Kind = kind, Gold = gold, Count = n, Mood = mood });
        yield return 60; this.market.Open(Tab.Family); foreach (int k in this.Frame("family")) yield return k;
        // Taxes
        Game1.exitActiveMenu(); var t = m.Tax; t.Heat = 44; t.Profit = 48_000; t.Hidden = 3_000; p.Money = 300_000; this.TaxInvite(60, 9_000); this.Show(Tab.Saga, "tax"); foreach (int k in this.Frame("taxes")) yield return k; t.Audit = null;
        // Saga pages
        Game1.exitActiveMenu(); this.Begin(m, "gorislav", 6); this.Show(Tab.Saga, "threat"); foreach (int k in this.Frame("threat")) yield return k; this.Show(Tab.Saga, "defense"); foreach (int k in this.Frame("defense")) yield return k; m.Saga.Arc = null;
    }

    IEnumerable<int> CoverNeighbors()
    {
        Watch(); foreach (int w in this.Start()) yield return w; Game1.game1.SetWindowSize(1440, 810); yield return 30; var m = this.Ex.Market; this.Settle(m, true); Game1.GetPlayer(Anna).Name = "Hazel"; Game1.GetPlayer(Boris).Name = "Otis"; Gossip(m); Bag(Make("24", 12)); this.Order(m, false);
        foreach (string sub in new[] { "who", "deal", "board" }) { this.Show(Tab.Neighbors, sub); foreach (int k in this.Frame("neighbors-" + sub)) yield return k; }
    }

    IEnumerable<int> CoverYard()
    {
        foreach (int w in this.Start()) yield return w; Game1.game1.SetWindowSize(1600, 900); yield return 20; Bag(); foreach (int w in this.GoTo(Court.Name, 24, 17)) yield return w; Look(1.2f); foreach (int w in this.Family("Haley", "florist", 3)) yield return w; Game1.hudMessages.Clear();
        foreach (var (name, d, n, r, season, time, zoom) in new[] { ("yard-spring", 3, 4, 3, Season.Spring, 1200, .6f), ("yard-fall", 4, 6, 4, Season.Fall, 1500, .6f), ("yard-night", 4, 6, 4, Season.Fall, 2200, .6f), ("yard-winter", 4, 6, 4, Season.Winter, 1200, .6f), ("yard-close", 3, 4, 3, Season.Summer, 1300, .8f) }) { foreach (int w in this.Scene(d, n, r, season, time)) yield return w; foreach (int w in this.YardSnap(name, zoom, 90)) yield return w; }
        Look(null); foreach (int w in this.Scene(4, 6, 4)) yield return w; foreach (var (room, x, y) in new[] { (Court.DinerRoom, 9, 9), (Court.WorksRoom, 9, 9), (Court.DepotRoom, 9, 9) }) { foreach (int w in this.GoTo(room, x, y)) yield return w; foreach (int w in this.YardSnap(room[(room.IndexOf('_') + 1)..], 1f, 120)) yield return w; }
    }

    /// Holds the camera so that the row given is at the top of the picture; null lets it follow the farmer again.
    static float? top; static bool held; static void Look(float? row) { top = row; if (!held) new Harmony("harness.camera").Patch(AccessTools.Method(typeof(Game1), "UpdateViewPort"), postfix: new HarmonyMethod(typeof(ModEntry), nameof(Hold))); held = true; }
    static void Hold() { if (top is { } row) Game1.viewport.Y = (int)(row * 64); }
    static bool Never() => false;

    /// Ashton over the burning yard: the picture for the top of the README, plain and with the name on it.
    IEnumerable<int> CoverFire()
    {
        foreach (int w in this.Start()) yield return w; Game1.game1.SetWindowSize(1600, 800); yield return 20; this.Rich(1); var me = this.Ex.Market.State.Player; me.DepotLevel = 4; me.Diner.Level = 4; me.Plants.Clear(); foreach (var id in AllPlants) me.Plants.Add(new PlantState { Id = id, Level = 3, LastMade = 9 });
        new Harmony("harness.brave").Patch(AccessTools.Method(typeof(Farmer), nameof(Farmer.takeDamage)), prefix: new HarmonyMethod(typeof(ModEntry), nameof(Never)));
        foreach (int w in this.RaidGo(Court.Name, 24, 19)) yield return w; yield return 70; Game1.hudMessages.Clear(); this.Tonight("gorislav", Threat.Fire, 50, true); for (int i = 0; i < 60 && !this.Evening.Active; i++) yield return 1; Game1.timeOfDay = 2000; Game1.player.CurrentToolIndex = 0; Game1.options.desiredBaseZoomLevel = .75f; Look(2.4f); Game1.displayHUD = false; bool title = false;
        this.Helper.Events.Display.Rendered += (_, e) => { if (title) Title(e.SpriteBatch); };
        int n = 0; for (int i = 0; i < 6000 && this.Evening.Active && n < 16; i++)
        {
            this.Heal(); var raid = this.Evening.Now!; bool flying = (bool)Peek(raid, "flying")!; var at = (Vector2)Peek(raid, "dragon")!; if (raid.Clock < 25) { this.Fast(3); yield return 1; continue; } float gap = at.X - Game1.player.Position.X;
            Game1.player.Position = new Vector2(26, 15) * 64; Game1.player.faceDirection(0); if (flying && Math.Abs(gap) < 520 && i % 9 == 0) { foreach (bool named in new[] { true, false }) { title = named; foreach (int w in this.Drawn()) yield return w; this.shot = $"fire-{n:00}{(named ? "-title" : "")}"; while (this.shot != null) yield return 1; } title = false; n++; } yield return 1;
        }
        Game1.displayHUD = true;
    }
    static void Title(SpriteBatch b)
    {
        float was = SpriteText.fontPixelZoom; int w = b.GraphicsDevice.Viewport.Width, h = b.GraphicsDevice.Viewport.Height; for (int i = 0; i < 40; i++) b.Draw(Game1.fadeToBlackRect, new Rectangle(0, h * (60 + i) / 100, w, h / 100 + 1), Color.Black * Math.Min(.6f, i * .035f));
        void Line(string text, float zoom, int y, Color color) { SpriteText.fontPixelZoom = zoom; int x = (w - SpriteText.getWidthOfString(text)) / 2; foreach (var (dx, dy) in new[] { (-1, 0), (1, 0), (0, -1), (0, 1), (1, 1), (-1, 1), (1, -1), (-1, -1), (0, 2) }) SpriteText.drawString(b, text, x + (int)(dx * zoom), y + (int)(dy * zoom), color: new Color(60, 22, 14)); SpriteText.drawString(b, text, x, y, color: color); }
        Line("Valley Exchange", 13, h * 68 / 100, new Color(255, 214, 92)); Line("Trade, build, and pay the dragon back", 5, h * 87 / 100, new Color(255, 244, 214)); SpriteText.fontPixelZoom = was;
    }

    IEnumerable<int> CoverDragon()
    {
        foreach (int w in this.Start()) yield return w; Game1.game1.SetWindowSize(1440, 810); this.Hero("(W)3", 5, 130); foreach (int w in this.ToLair("gorislav", Season.Summer, 1000)) yield return w; var boss = this.Lair.Boss!; int n = 0; yield return 50;
        for (int i = 0; i < 3600 && this.Lair.Active && !boss.Dead && boss.HealthShare > .55f && n < 26; i++) { this.Turbo(boss, 0); if (i % 110 == 60) { this.shot = $"dragon-{n++:00}"; } yield return 1; }
    }
}
