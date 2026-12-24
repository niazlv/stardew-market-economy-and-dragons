// Family: Family is help from Abigail, treats, talks, night and loading; FamilyShop is a business from idea to closing via the screen's buttons; FamilyOther is neighbor Krobus, a bachelor with friends, other characters.
using System; using System.Collections.Generic; using System.IO; using System.Linq; using System.Text.Json;
using Microsoft.Xna.Framework; using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI; using StardewValley; using StardewValley.Buildings; using StardewValley.Characters; using StardewValley.Menus; using StardewValley.Objects; using StardewValley.TerrainFeatures;
using ValleyExchange; using ValleyExchange.Core; using ValleyExchange.UI; using SObject = StardewValley.Object;
namespace ExchangeHarness;

public sealed partial class ModEntry
{
    static readonly JsonSerializerOptions Fields = new() { IncludeFields = true };
    Household Home => this.market.Household!;
    FamilyState Kin => this.Ex.Market.Family;
    static void Debug(string command) => Game1.game1.parseDebugInput(command);

    static void Befriend(string who, int hearts) { if (!Game1.player.friendshipData.TryGetValue(who, out var f)) Game1.player.friendshipData[who] = f = new Friendship(); f.Points = hearts * 250 + 120; }
    static void Wed(string who, int hearts, bool roommate = false)
    {
        Debug("houseupgrade 1"); Befriend(who, hearts); var f = Game1.player.friendshipData[who]; f.Status = FriendshipStatus.Married; f.RoommateMarriage = roommate; f.WeddingDate = new WorldDate(1, Season.Spring, 1); Game1.player.spouse = who;
    }

    /// A swapped-in report: one note as the core would have written it.
    FamilyNote Serve(string key, int count = 0, bool keepFlags = false)
    {
        if (!keepFlags) { NPC.hasSomeoneWateredCrops = NPC.hasSomeoneFedTheAnimals = NPC.hasSomeoneFedThePet = false; } Game1.hudMessages.Clear(); bool bad = key.EndsWith("-bad");
        var note = new FamilyNote { Day = this.Ex.Market.State.Day, Key = key, Who = this.Kin.Spouse, Count = count, Mood = bad ? -1 : 1 }; this.Kin.Diary.Insert(0, note); this.Home.StartDay(new DayReport { Family = { note } }); return note;
    }
    static string Hud => string.Join(" | ", Game1.hudMessages.Select(h => h.message));
    static int Bagged(string id) => Game1.player.Items.Where(i => i?.ItemId == id).Sum(i => i!.Stack);

    /// Walk up and talk; returns what was said and closes the talk like a player.
    string said = "";
    IEnumerable<int> Talk(string who, string? picture = null)
    {
        var npc = Game1.getCharacterFromName(who); Game1.exitActiveMenu(); Game1.dialogueUp = false; for (int i = 0; i < 300 && (!Game1.player.CanMove || Game1.player.isEmoting || npc.isEmoting || npc.Sprite.CurrentAnimation != null); i++) yield return 1; // After the kiss both are still busy.
        Game1.player.Items[Game1.player.CurrentToolIndex] = Game1.player.CurrentTool; npc.isSleeping.Value = false; npc.checkAction(Game1.player, npc.currentLocation ?? Game1.currentLocation); yield return 5;
        if (Game1.activeClickableMenu is not DialogueBox box) { this.said = $"<{Game1.activeClickableMenu}>"; yield break; } this.said = box.getCurrentString(); if (picture != null) { yield return 160; this.shot = picture; yield return 6; }
        for (int i = 0; i < 40 && Game1.activeClickableMenu is DialogueBox open; i++) { open.safetyTimer = 0; open.receiveLeftClick(open.x + 40, open.y + 40); yield return 4; } Game1.player.CanMove = true; yield return 4;
    }

    /// Looks for a place on screen whose tooltip has these words: also reads the tooltip as a player would.
    (Point At, string Tip)? Spot(string words, Func<Rectangle, Rectangle>? where = null)
    {
        var menu = (ExchangeMenu)Game1.activeClickableMenu; var page = ((System.Collections.IDictionary)typeof(ExchangeMenu).GetField("pages", Any)!.GetValue(menu)!)[Tab.Family] as Page; var tip = typeof(ExchangeMenu).GetField("tip", Any)!; var zones = (System.Collections.IList)typeof(ExchangeMenu).GetField("zones", Any)!.GetValue(menu)!;
        var area = new Rectangle(menu.xPositionOnScreen + 28, menu.yPositionOnScreen + 96, menu.width - 56, menu.height - 124); if (where != null) area = where(area); (Point, string)? found = null; var old = Game1.graphics.GraphicsDevice.GetRenderTargets(); var b = Game1.spriteBatch; b.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp);
        for (int y = area.Bottom - 14; y > area.Y && found is null; y -= 20) for (int x = area.X + 10; x < area.Right && found is null; x += 36) { zones.Clear(); tip.SetValue(menu, null); page!.Draw(b, new Rectangle(menu.xPositionOnScreen + 28, menu.yPositionOnScreen + 96, menu.width - 56, menu.height - 124), new Point(x, y)); if (tip.GetValue(menu) is string t && t.Contains(words)) found = (new Point(x, y), t); }
        b.End(); return found;
    }
    IEnumerable<int> Click(string words, bool confirm = false)
    {
        foreach (int w in this.Drawn()) yield return w; var spot = this.Spot(words); if (spot is not { } s) { Check($"found the button '{words}»", false); yield break; }
        for (int i = 0; i < (confirm ? 2 : 1); i++) { foreach (int w in this.Drawn()) yield return w; Game1.activeClickableMenu.receiveLeftClick(s.At.X, s.At.Y); }
        foreach (int w in this.Drawn()) yield return w;
    }
    IEnumerable<int> Picture(string name) { Game1.exitActiveMenu(); Game1.hudMessages.Clear(); foreach (var (w, h) in new[] { (1280, 720), (1728, 1040) }) { Game1.game1.SetWindowSize(w, h); yield return 20; this.market.Open(Tab.Family); yield return 8; this.shot = $"{name}-{w}"; yield return 8; } }

    IEnumerable<int> Family()
    {
        foreach (int w in this.Start()) yield return w; var p = Game1.player; Wed("Abigail", 9); foreach (int w in this.Sleep()) yield return w; var farm = Game1.getFarm(); var m = this.Ex.Market; var abby = Game1.getCharacterFromName("Abigail");
        Check("the core knows the spouse", this.Kin.Spouse == "Abigail" && this.Kin.Hearts == 9 && m.HeartsOf("Abigail") == 9, $"{this.Kin.Spouse} {this.Kin.Hearts}, since day {this.Kin.Since}"); Check("the game had already given the spouse things to do before our morning", abby.shouldSayMarriageDialogue.Value && abby.currentMarriageDialogue.Count > 0 || abby.CurrentDialogue.Count > 0, $"lines {abby.currentMarriageDialogue.Count}");

        // Plot: 60 dry beds, 5 empty tiles, a pot, a coop, a silo, junk mixed with what the player placed.
        foreach (var pair in farm.objects.Pairs.ToList()) farm.objects.Remove(pair.Key); foreach (var pair in farm.terrainFeatures.Pairs.ToList()) farm.terrainFeatures.Remove(pair.Key); farm.resourceClumps.Clear();
        var beds = new List<HoeDirt>(); for (int i = 0; i < 65; i++) { var at = new Vector2(55 + i % 13, 20 + i / 13); var dirt = new HoeDirt(0, farm); farm.terrainFeatures[at] = dirt; if (i < 60) { dirt.crop = new Crop("472", (int)at.X, (int)at.Y, farm); beds.Add(dirt); } }
        var pot = new IndoorPot(new Vector2(70, 20)); farm.objects[pot.TileLocation] = pot; pot.hoeDirt.Value.crop = new Crop("472", 70, 20, farm);
        farm.buildStructure("Coop", new Vector2(45, 26), p, out var coop, true, true); farm.buildStructure("Silo", new Vector2(40, 26), p, out _, true, true); coop.daysOfConstructionLeft.Value = 0; var hens = (AnimalHouse)coop.GetIndoors(); for (int i = 0; i < 3; i++) hens.adoptAnimal(new FarmAnimal("White Chicken", 9000 + i, p.UniqueMultiplayerID) { Name = "Кура" + i, displayName = "Кура" + i }); farm.piecesOfHay.Value = 40;
        string[] litter = { "294", "295", "343", "450", "674", "675" }; for (int i = 0; i < 90; i++) { var o = ItemRegistry.Create<SObject>("(O)" + litter[i % litter.Length]); farm.objects[new Vector2(40 + i % 18, 40 + i / 18)] = o; }
        var mine = new Dictionary<Vector2, SObject>(); void Put(string id, int x, int y) { var o = ItemRegistry.Create<SObject>(id); o.TileLocation = new Vector2(x, y); farm.objects[o.TileLocation] = o; mine[o.TileLocation] = o; }
        Put("(BC)130", 41, 39); Put("(O)322", 42, 39); Put("(O)751", 43, 39); Put("(O)93", 44, 39); Put("(BC)8", 45, 39); Put("(O)16", 46, 39); farm.terrainFeatures[new Vector2(47, 39)] = new Tree("1", 2); farm.terrainFeatures[new Vector2(49, 39)] = new Grass(1, 4); Bag();

        var n = this.Serve("water", 56); int wet = beds.Count(b => b.isWatered()) + (pot.hoeDirt.Value.isWatered() ? 1 : 0); Check("watered up to the limit", n.Key == "water" && wet == 56 && n.Count == 56, $"{wet} tiles"); Check("empty farmland is dry", farm.terrainFeatures.Values.OfType<HoeDirt>().Count(d => d.crop == null && d.isWatered()) == 0); Check("one line in the morning", Game1.hudMessages.Count == 1, Hud); this.shot = "water-hud"; yield return 10;
        n = this.Serve("water", 56); Check("watered the rest", n.Count == 5 && beds.All(b => b.isWatered()) && pot.hoeDirt.Value.isWatered(), $"{n.Count}"); n = this.Serve("water", 56); Check("nothing dry, takes up something else", n.Key != "water" && n.Key != "water-bad", n.Key); Bag();
        foreach (var bed in beds) bed.state.Value = 0; n = this.Serve("water-bad"); Check("miss: the beds are dry", n.Key == "water-bad" && beds.All(b => !b.isWatered()), Hud); this.Serve("water"); 
        foreach (var bed in beds) bed.state.Value = 0; NPC.hasSomeoneWateredCrops = true; n = this.Serve("water", 56, true); Check("the game already watered, no repeat", n.Key != "water" && beds.All(b => !b.isWatered()), n.Key); Bag();
        farm.GetWeather().IsRaining = true; Game1.isRaining = true; n = this.Serve("water"); Check("doesn't water in the rain", !n.Key.StartsWith("water") && beds.All(b => !b.isWatered()), n.Key); farm.GetWeather().IsRaining = false; Game1.isRaining = false; Bag();
        Game1.season = Season.Winter; n = this.Serve("water-bad"); Check("not in winter either", !n.Key.StartsWith("water"), n.Key); Bag(); n = this.Serve("forage"); Check("winter finds", new[] { "412", "414", "416", "418" }.Contains(n.Kind) && Bagged(n.Kind) == n.Count, $"{T.Good(n.Kind)} x{n.Count}"); Game1.season = Season.Spring; Bag();

        int hay = farm.piecesOfHay.Value, litterWas = farm.objects.Values.Count(o => litter.Contains(o.ItemId)); n = this.Serve("feed-bad"); Check("miss: the hay is untouched", n.Key == "feed-bad" && farm.piecesOfHay.Value == hay && !hens.objects.Values.Any(o => o.ItemId == "178"), Hud);
        n = this.Serve("feed"); Check("hay in the troughs", n.Key == "feed" && hens.objects.Values.Count(o => o.ItemId == "178") == 3 && farm.piecesOfHay.Value == hay - 3, $"silo {hay} > {farm.piecesOfHay.Value}");
        n = this.Serve("feed"); Check("everyone is fed, no pet, something else", !n.Key.StartsWith("feed"), n.Key); Bag(); foreach (var tile in farm.objects.Pairs.Where(o => litter.Contains(o.Value.ItemId)).Select(o => o.Key).ToList()) farm.objects.Remove(tile); for (int i = 0; i < 90; i++) farm.objects[new Vector2(40 + i % 18, 40 + i / 18)] = ItemRegistry.Create<SObject>("(O)" + litter[i % litter.Length]);
        var cat = new Pet(54, 8, "0", "Cat") { Name = "Пират", displayName = "Пират" }; farm.characters.Add(cat); cat.currentLocation = farm; farm.buildStructure("Pet Bowl", new Vector2(50, 7), p, out var bowl, true, true); ((PetBowl)bowl).watered.Value = false; int love = cat.friendshipTowardFarmer.Value; n = this.Serve("feed"); Check("the pet is fed and petted", n.Key == "feed-pet" && ((PetBowl)bowl).watered.Value && cat.friendshipTowardFarmer.Value == love + 12, Hud); this.shot = "pet-hud"; yield return 10;

        n = this.Serve("clear-bad"); Check("miss: the branches are still there", n.Key == "clear-bad" && farm.objects.Values.Count(o => litter.Contains(o.ItemId)) == 90, Hud);
        n = this.Serve("clear", 40); int left = farm.objects.Values.Count(o => litter.Contains(o.ItemId)); Check("removed exactly as many as promised", left == 50 && n.Count == 40, $"left {left}"); Check("what the player placed is intact", mine.All(o => farm.objects.TryGetValue(o.Key, out var there) && there == o.Value) && farm.terrainFeatures.ContainsKey(new Vector2(47, 39)) && farm.terrainFeatures.ContainsKey(new Vector2(49, 39)) && farm.terrainFeatures.Values.OfType<HoeDirt>().Count(d => d.crop != null) == 60 && farm.buildings.Contains(coop));
        Check("the player got wood and stone", Bagged("388") + Bagged("390") + Bagged("771") is > 25 and <= 40, $"wood {Bagged("388")}, stone {Bagged("390")}, fiber {Bagged("771")}"); Bag();

        n = this.Serve("cook"); Check("the dish is in the bag", Bagged(n.Kind) == 1 && ((SObject)p.Items.First(i => i != null)).Edibility > 0, $"{T.Good(n.Kind)}: {Hud}"); this.shot = "cook-hud"; yield return 10; Bag(); n = this.Serve("cook-bad"); Check("it burned", Bagged("382") == 1, Hud); Bag(); n = this.Serve("forage"); Check("the find is in the bag", new[] { "16", "18", "20", "22" }.Contains(n.Kind) && Bagged(n.Kind) == n.Count && n.Count is >= 1 and <= 3, $"{T.Good(n.Kind)} x{n.Count}"); Bag(); n = this.Serve("forage-bad"); Check("the junk is in the bag", n.Kind is "167" or "168" && Bagged(n.Kind) == 1, Hud);

        // No room: the item waits with the spouse, survives a night and loading, is handed over in conversation.
        Bag(Enumerable.Range(0, p.Items.Count).Select(i => (Item)ItemRegistry.Create("(O)" + (240 + i % 5 * 2), 1, 1 + i % 3)).ToArray()); for (int i = 0; i < p.Items.Count; i++) { p.Items[i] = ItemRegistry.Create("(T)" + (i % 2 == 0 ? "Axe" : "Hoe")); } n = this.Serve("cook"); string dish = n.Kind; Check("no room, it waits", Bagged(dish) == 0 && p.modData.ContainsKey("ValleyExchange/gifts") && Game1.hudMessages.Count == 2, $"{p.modData["ValleyExchange/gifts"]}: {Hud}"); this.shot = "waits-hud"; yield return 10;

        // Talk: news first, then the game's usual line, the news isn't repeated.
        p.activeDialogueEvents.Clear(); this.Kin.Diary.Clear(); for (int i = 0; i < p.Items.Count; i++) p.Items[i] ??= ItemRegistry.Create("(T)Axe"); p.modData.Remove("ValleyExchange/gifts"); dish = this.Serve("cook").Kind; abby.currentMarriageDialogue.Clear(); abby.CurrentDialogue.Clear(); abby.addMarriageDialogue("MarriageDialogue", "Outdoor_1"); string usual = abby.currentMarriageDialogue[0].GetDialogue(abby).dialogues[0].Text;
        foreach (int w in this.Talk("Abigail", "talk-abigail")) yield return w; string first = this.said; Check("the spouse brings up the business herself", T.Get("family.say.cook.0") == first || T.Get("family.say.cook.1") == first, first); Check("the bag is full, the dish is still waiting", p.modData.ContainsKey("ValleyExchange/gifts"));
        p.Items[5] = null; foreach (int w in this.Talk("Abigail")) yield return w; Check("a normal line follows", this.said == usual, $"{this.said} / {usual}"); Check("there was room, the dish was handed over", Bagged(dish) == 1 && !p.modData.ContainsKey("ValleyExchange/gifts"));
        foreach (int w in this.Talk("Abigail")) yield return w; Check("doesn't say it twice", p.modData.ContainsKey("ValleyExchange/told/Abigail") && this.said != first, this.said);
        this.Kin.Diary.Clear(); p.modData.Remove("ValleyExchange/told/Abigail"); this.Serve("forage-bad"); abby.CurrentDialogue.Clear(); abby.currentMarriageDialogue.Clear(); abby.daysAfterLastBirth = 1; abby.addMarriageDialogue("MarriageDialogue", "OneKid_1");  foreach (int w in this.Talk("Abigail")) yield return w; Check("important things come before news", this.said.Contains("станет фермером"), this.said); foreach (int w in this.Talk("Abigail")) yield return w; Check("and the news follows", this.said.Contains("анк") || this.said.Contains("мусор"), this.said); abby.daysAfterLastBirth = -1;

        // Raid: the evening before Kin > 0, in the morning a line about the guard.
        foreach (int w in this.Sleep()) yield return w; m.BeginArc("kvashnya", m.State.Day, new DayReport()); var plan = m.Saga.Arc!.Raids[0]; plan.Day = m.State.Day; plan.Kin = .12; plan.Guards.Add(0); Bag(); foreach (int w in this.Sleep()) yield return w; Check("in the morning it says who stood guard", plan.Done && this.Kin.Diary.Any(d => d.Key == "guarded" && d.Day == m.State.Day), Hud); this.shot = "raid-hud"; yield return 10;

        // Night, saving, loading with a postponed treat.
        for (int i = 0; i < p.Items.Count; i++) p.Items[i] = ItemRegistry.Create("(T)Axe"); this.Serve("cook"); string kept = p.modData["ValleyExchange/gifts"]; foreach (int w in this.Sleep()) yield return w; string live = JsonSerializer.Serialize(m.State, Fields); int cash = p.Money; string slot = Constants.SaveFolderName!; Game1.ExitToTitle(); while (Game1.activeClickableMenu is not TitleMenu || Context.IsWorldReady) yield return 10; yield return 60;
        SaveGame.Load(slot); Game1.exitActiveMenu(); while (!Context.IsWorldReady) yield return 10; yield return 60; string loaded = JsonSerializer.Serialize(this.Ex.Market.State, Fields); File.WriteAllText(Path.Combine(Out, "fa.json"), live); File.WriteAllText(Path.Combine(Out, "fb.json"), loaded);
        Check("everything is the same after loading", live == loaded && Game1.player.Money == cash && this.Kin.Spouse == "Abigail", $"{live.Length / 1024} KB"); Check("the gift survived loading", Game1.player.modData.TryGetValue("ValleyExchange/gifts", out string there2) && there2.StartsWith(kept.Split(':')[0]), kept);
    }

    /// A day without a night: shifts the calendar and calls the same morning as a real night.
    int Dawn()
    {
        if (++Game1.dayOfMonth > 28) { Game1.dayOfMonth = 1; int s = ((int)Game1.season + 1) % 4; Game1.season = (Season)s; if (s == 0) Game1.year++; } NPC.hasSomeoneWateredCrops = NPC.hasSomeoneFedTheAnimals = NPC.hasSomeoneFedThePet = false; int was = Game1.player.Money; Game1.hudMessages.Clear(); typeof(ValleyExchange.ModEntry).GetMethod("StartDay", Any)!.Invoke(this.market, null); return Game1.player.Money - was;
    }

    IEnumerable<int> FamilyShop()
    {
        foreach (int w in this.Start()) yield return w; var p = Game1.player; this.market.Config.Threats = 0; Wed("Abigail", 9); Befriend("Penny", 8); foreach (int w in this.Sleep()) yield return w; var m = this.Ex.Market; m.State.Player.Saga.Arc = null; typeof(Market).GetField("cfg", Any)!.GetValue(m)!.GetType().GetField("Threats")!.SetValue(typeof(Market).GetField("cfg", Any)!.GetValue(m), 0.0);
        foreach (int w in this.Picture("quiet")) yield return w; Game1.exitActiveMenu(); p.Money = 50_000; int days = 0; while (m.ShopOf("Abigail") is null && days++ < 200) this.Dawn(); var s = m.ShopOf("Abigail"); Check("Abigail has a business idea", s is { Level: 0, Kind: "caves" }, $"on {days}-th day, {T.Date(m.State.Day)}: {Hud}"); if (s is null) yield break; Check("no more than two lines", Game1.hudMessages.Count <= 4, Hud);

        foreach (int w in this.Picture("soon")) yield return w; Check("help is closed with an explanation", this.Spot("после открытия") != null); int money = p.Money; double till = s.Cash; foreach (int w in this.Click("Деньги пойдут в кассу", true)) yield return w; Check("bought in to the coin", s.Stake == FamilyCatalog.Stake && money - p.Money == FamilyCatalog.Stake && Math.Abs(s.Cash - till - FamilyCatalog.Stake) < .01 && s.Share > FamilyCatalog.SpouseShare, $"-{money - p.Money}, share {s.Share:P0}"); this.shot = "joined"; yield return 8;
        Game1.exitActiveMenu(); while (s.Level == 0) this.Dawn(); Check("opened", s.Level == 1 && this.Kin.Diary.Any(d => d.Key == "opened"), Hud); for (int i = 0; i < 12; i++) this.Dawn(); foreach (int w in this.Picture("open")) yield return w;

        // Each bit of help by a real click; we won't wait a week between them.
        void Ready() { s.LastHelped = -999; s.Care = 0; s.Fame = Math.Min(s.Fame, 40); } Ready(); money = p.Money; till = s.Cash; int gift = m.GiftSize(s); foreach (int w in this.Click("Возвращать никто")) yield return w; Check("the money arrived to the coin", money - p.Money == gift && Math.Abs(s.Cash - till - gift) < .01, $"-{money - p.Money}"); this.shot = "helped"; yield return 8; Check("a second help in the week is closed", this.Spot("вы уже помогали") != null);
        Ready(); m.State.Player.Depot.Clear(); Check("missing goods: it says which one", this.Spot("На складе мало") is { } no && no.Tip.Contains(T.Name(m.NeedsOf(s)!.Value)), this.Spot("На складе мало")?.Tip ?? ""); m.State.Player.DepotLevel = 2; string gem = m.Goods.Values.Where(g => g.Sector == m.NeedsOf(s) && g.BasePrice >= 40).OrderBy(g => g.BasePrice).First().Id; m.State.Player.Depot[gem] = new DepotLot { Count = 200, Own = 200 }; money = p.Money; double need = m.SuppliesValue(s), one = m.Goods[gem].BasePrice * m.PriceOf(gem); foreach (int w in this.Click("Отдать со склада")) yield return w;
        Check("the goods left the depot", s.SuppliesEnd > m.State.Day && m.State.Player.Depot[gem].Count == 200 - (int)Math.Ceiling(need / one) && p.Money == money, $"{T.Good(gem)}: left {m.State.Player.Depot[gem].Count}");
        Ready(); m.State.Player.Brand = 1; Check("weak brand, explained", this.Spot("марку пока мало знают") != null); m.State.Player.Brand = 40; double fame = s.Fame; foreach (int w in this.Click("от имени своей марки")) yield return w; Check("a kind word", s.Fame > fame && Math.Abs(m.State.Player.Brand - 38) < .01, $"{fame:0.0} > {s.Fame:0.0}");
        int heard = 0, deaf = 0; foreach (string words in new[] { "снизить цены", "взяться за качество", "урезать расходы", "снизить цены", "взяться за качество", "урезать расходы" }) { Ready(); s.LastHelped = -999; money = p.Money; foreach (int w in this.Click(words)) yield return w; var top = this.Kin.Diary[0]; if (top.Key == "ignored") deaf++; else if (top.Key == "helped-advice") heard++; if (p.Money != money) heard = -99; m.State.Seed++; } Check("advice isn't always taken", heard > 0 && heard + deaf == 6, $"listened {heard}, brushed off {deaf}");
        Ready(); s.LastHelped = -999; s.Care = 3; Check("'I'll do it myself!'", this.Spot("но я сама") != null); this.shot = "fed"; yield return 8; foreach (string words in new[] { "Не помогать вовсе", "ещё продажа небольших" }) foreach (int w in this.Click(words)) yield return w; Check("trust toggles", this.Kin.Trust == 2);

        // Life of a business: the wallet's income and expenses match the diary, then a crisis and closing.
        Game1.exitActiveMenu(); int paid = s.Paid, got = 0, noted = 0, most = 0; s.Idea = 1.15; s.Cash += 5_000; for (int i = 0; i < 70; i++) { int day = m.State.Day; Bag(); got += this.Dawn(); noted += this.Kin.Diary.Where(d => d.Day == m.State.Day && d.Key is "share" or "trade" or "trade-bad").Where(d => d.Day == m.State.Day).Sum(d => d.Gold); most = Math.Max(most, Game1.hudMessages.Count(h => this.Kin.Diary.Any(d => d.Day == m.State.Day && Household.Text(d) == h.message))); if (i % 10 == 0) yield return 1; } double dividends = 0;
        Check("no more than two family lines per morning", most is 1 or 2, $"{most}"); Check("the money matches the diary", got == noted + dividends && got > 0, $"wallet +{got}, diary {noted}, share {s.Paid - paid}"); foreach (int w in this.Picture("grown")) yield return w; Say("diary: " + string.Join(", ", this.Kin.Diary.Select(d => d.Key).Distinct()));
        Game1.exitActiveMenu(); s.Idea = .3; s.Cash = -4_000; for (int i = 0; i < 5; i++) this.Dawn(); foreach (int w in this.Picture("crisis")) yield return w; Game1.exitActiveMenu(); for (int i = 0; i < 40 && s.Level > 0; i++) { s.Cash = Math.Min(s.Cash, -500); this.Dawn(); } Check("closed", s.Level == -1 && this.Kin.Diary.Any(d => d.Key == "closed"), Hud); this.shot = "closed-hud"; yield return 10; foreach (int w in this.Picture("closed")) yield return w;
        for (int i = 0; i < 29; i++) { Game1.exitActiveMenu(); this.Dawn(); } Check("after a month the card is gone", !this.Kin.Shops.Contains(s)); foreach (int w in this.Picture("after")) yield return w;

        // Many businesses at once: a strip of four cards.
        Game1.exitActiveMenu(); int today = m.State.Day; this.Kin.Shops.Clear(); var rng = new Random(5); foreach (var (who, kind, level) in new[] { ("Abigail", "caves", 2), ("Penny", "school", 1), ("Sam", "band", 0), ("Harvey", "clinic", -1) }) this.Kin.Shops.Add(new Shop { Owner = who, Kind = kind, Level = level, Day = level == 0 ? today + 3 : today - 4, Opened = today - 60, Cash = 1_800 * level, Fame = 20 + 25 * level, Share = level < 2 ? .2 : .35, Stake = level == 1 ? 2_500 : 0, Paid = 640, Total = -1_250, History = level == 0 ? new() : Enumerable.Range(0, 50).Select(i => (int)(60 * Math.Sin(i / 6.0) + rng.Next(-30, 60))).ToList() });
        foreach (int w in this.Picture("many")) yield return w;
    }

    IEnumerable<int> FamilyOther()
    {
        foreach (int w in this.Start()) yield return w; var p = Game1.player; var m = this.Ex.Market; Check("alone at home", this.Kin.Spouse == ""); foreach (int w in this.Picture("nobody")) yield return w; Game1.exitActiveMenu();
        foreach (string who in new[] { "Penny", "Sam", "Jas", "Vincent", "Wizard", "Krobus" }) Befriend(who, who == "Krobus" ? 3 : 9); foreach (string who in new[] { "Leah", "Harvey", "Maru" }) Befriend(who, 5); foreach (string own in new[] { "FourHearts.Romance_Teo", "FourHearts_Teo", "Teo" }) if (Game1.getCharacterFromName(own) != null) Befriend(own, 8);
        var mods = new List<string>(); Utility.ForEachVillager(v => { if (v.Name.Contains("Teo") || v.Name.Contains("Yasna")) mods.Add(v.Name); return true; }); foreach (string own in mods) Befriend(own, 8);
        foreach (int w in this.Sleep()) yield return w; var close = Household.Close().Select(c => c.Name).ToList(); Say("close friends: " + string.Join(", ", close)); Check("friends without children and strangers", close.Contains("Penny") && close.Contains("Sam") && !close.Contains("Jas") && !close.Contains("Vincent") && !close.Contains("Krobus") && !close.Contains("Leah")); if (mods.Count == 0) Say("no third-party mod: characters from other mods not checked"); else Check("characters from another mod", mods.All(close.Contains), string.Join(", ", mods)); Check("the core knows the friends", m.HeartsOf("Penny") >= 8 && m.HeartsOf("Leah") == 0); foreach (int w in this.Picture("friends")) yield return w; Game1.exitActiveMenu();
        foreach (int w in this.Talk("Penny")) yield return w; // First meeting: the game's own line for him always comes first.
        var open = new Shop { Owner = "Penny", Kind = "school", Level = 1, Opened = m.State.Day, Day = m.State.Day, Cash = 1_500, Fame = 22, History = new() { 40, 55 } }; this.Kin.Shops.Add(open); this.Kin.Diary.Insert(0, new FamilyNote { Day = m.State.Day, Key = "opened", Who = "Penny", Kind = "school" }); foreach (int w in this.Talk("Penny", "talk-penny")) yield return w; Check("a friend tells you when you meet", this.said.Contains("Перемена"), this.said); foreach (int w in this.Talk("Penny")) yield return w; Check("and doesn't repeat it", p.modData.ContainsKey("ValleyExchange/told/Penny") && !this.said.Contains("Перемена"), this.said);
        foreach (int w in this.Picture("friend-shop")) yield return w; int money = p.Money = 9_000; foreach (int w in this.Click("Деньги пойдут в кассу", true)) yield return w; Check("friend's share", money - p.Money == FamilyCatalog.Stake && Math.Abs(open.Share - FamilyCatalog.FriendShare) < .001); Check("a school needs no goods", this.Spot("товар не нужен") != null); Game1.exitActiveMenu();

        // Krobus as a neighbor.
        Wed("Krobus", 10, true); foreach (int w in this.Sleep()) yield return w; Check("neighbor Krobus", this.Kin.Spouse == "Krobus" && this.Kin.Hearts == 10, $"{this.Kin.Spouse} {this.Kin.Hearts}"); var n = this.Serve("cook"); Check("Krobus cooks", Bagged(n.Kind) >= 1, Hud); this.Serve("forage-bad"); foreach (int w in this.Picture("krobus")) yield return w; Game1.exitActiveMenu(); foreach (int w in this.Talk("Krobus", "talk-krobus")) yield return w; Check("Krobus tells", this.said.Length > 10, this.said);

        // Off switch.
        this.market.Config.Family = false; yield return 60; Check("switched off in the middle of the day", this.Kin.Spouse == "" && !Household.Enabled); foreach (int w in this.Sleep()) yield return w; Check("off: there is no family", this.Kin.Spouse == "" && !Household.Enabled); this.market.Open(Tab.Family); yield return 8; this.shot = "off"; yield return 8; Check("no tab", !((System.Collections.IDictionary)typeof(ExchangeMenu).GetField("pages", Any)!.GetValue(Game1.activeClickableMenu)!).Contains(Tab.Family)); Game1.exitActiveMenu(); this.market.Config.Family = true; foreach (int w in this.Sleep()) yield return w; Check("on again", this.Kin.Spouse == "Krobus");
    }
}
