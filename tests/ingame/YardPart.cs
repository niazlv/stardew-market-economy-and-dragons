// The Trade Yard on foot: walk up, go in, click, sleep over. Screenshots of every season and level.
using System; using System.Collections.Generic; using System.IO; using System.Linq;
using Microsoft.Xna.Framework; using StardewModdingAPI; using StardewValley; using ValleyExchange; using ValleyExchange.Core; using ValleyExchange.Saga; using ValleyExchange.UI; using StardewValley.Menus; using StardewValley.Pathfinding; using YardMap = ValleyExchange.Saga.Yard;
namespace ExchangeHarness;

public sealed partial class ModEntry
{
    static readonly string[] AllPlants = { "bakery", "dairy", "cannery", "brewery", "smelter", "atelier" };

    IEnumerable<int> GoTo(string place, int x, int y, int facing = 2)
    {
        Game1.warpFarmer(place, x, y, facing); for (int i = 0; i < 600; i++) { yield return 2; if (Game1.currentLocation?.Name == place && !Game1.isWarping && !Game1.fadeToBlack && Context.IsPlayerFree) break; } yield return 20;
    }
    /// <summary>Screenshot: zoom .5 puts the whole yard in frame.</summary>
    IEnumerable<int> YardSnap(string name, float zoom = 1f, int wait = 8)
    {
        Game1.displayHUD = false; Game1.options.desiredBaseZoomLevel = zoom; yield return wait; this.shot = name; yield return 6; while (this.shot != null) yield return 1;
    }
    /// <summary>Building levels, season and hour: the yard must notice this itself within a second.</summary>
    IEnumerable<int> Scene(int depot, int plants, int diner, Season season = Season.Spring, int time = 1200)
    {
        var p = this.Ex.Market.State.Player; p.DepotLevel = depot; p.Diner.Level = diner; p.Plants.Clear(); foreach (var id in AllPlants.Take(plants)) p.Plants.Add(new PlantState { Id = id, Level = 1 + plants / 3, LastMade = 9 });
        Game1.timeOfDay = time; if (Game1.season != season) { Game1.season = season; Game1.setGraphicsForSeason(); }
        Game1.outdoorLight = Color.White; yield return 70;
    }

    IEnumerable<int> Yard()
    {
        foreach (int w in this.Start()) yield return w; Game1.game1.SetWindowSize(1728, 1040); yield return 20;
        var yard = ValleyExchange.Saga.Yard.Place; Check("the yard exists", yard != null && yard.GetType() == typeof(GameLocation), $"{yard?.GetType()}"); if (yard is null) yield break;
        Check("the size matches the contract", yard.Map.Layers[0].LayerWidth == 48 && yard.Map.Layers[0].LayerHeight == 34); string name = ValleyExchange.Saga.Yard.Name;
        foreach (int w in this.GoTo("BusStop", 38, 17, 1)) yield return w; foreach (int w in this.YardSnap("bus")) yield return w;
        foreach (int w in this.GoTo(name, 24, 18)) yield return w;
        foreach (var (shot, d, n, r, season, time) in new[] { ("yard-0", 0, 0, 0, Season.Spring, 1200), ("yard-1", 1, 1, 1, Season.Summer, 1200), ("yard-2", 2, 3, 2, Season.Fall, 1600), ("yard-4", 4, 6, 4, Season.Winter, 1200), ("yard-3night", 3, 4, 3, Season.Spring, 2100), ("yard-4night", 4, 6, 4, Season.Fall, 2300) })
        {
            foreach (int w in this.Scene(d, n, r, season, time)) yield return w; foreach (int w in this.YardSnap(shot, .52f, 60)) yield return w;
        }
        foreach (int w in this.Family("Haley", "florist", 3)) yield return w; foreach (int w in this.Scene(2, 4, 3)) yield return w; foreach (int w in this.GoTo(name, 31, 15, 0)) yield return w; foreach (int w in this.YardSnap("stall-3", 1f, 30)) yield return w;
        foreach (var (shot, who, kind, level, red) in new[] { ("stall-soon", "Haley", "florist", 0, 0), ("stall-1", "Leah", "gallery", 1, 0), ("stall-2", "Emily", "tailor", 2, 0), ("stall-crisis", "Abigail", "caves", 2, 3), ("stall-closed", "Shane", "poultry", -1, 0) }) { foreach (int w in this.Family(who, kind, level, red)) yield return w; foreach (int w in this.YardSnap(shot, 1f, 20)) yield return w; }
        this.Ex.Market.Tax.Audit = new AuditState { Start = this.Ex.Market.State.Day, End = this.Ex.Market.State.Day + 4, Target = "plants", Next = "diner", Plant = "bakery" }; this.Ex.Market.Saga.Down["bakery"] = this.Ex.Market.State.Day + 1; this.Ex.Market.Tax.Seals.Add("bakery"); yield return 70; foreach (int w in this.GoTo(name, 26, 16, 0)) yield return w; foreach (int w in this.YardSnap("inspector", 1f, 200)) yield return w;
        this.Ex.Market.Tax.Audit = null; this.Ex.Market.Tax.Seals.Clear(); this.Ex.Market.Saga.Down.Clear();
        var saga = this.Ex.Market.Saga; int day = this.Ex.Market.State.Day; saga.Chronicle.Insert(0, new Chronicle { Day = day, Key = "raid-lost", Boss = "gorislav", Gold = 500, Share = .4, Days = 3 }); foreach (var id in AllPlants) saga.Down[id] = day + 3; saga.Down["diner"] = day + 4;
        foreach (int w in this.GoTo(name, 24, 18)) yield return w; foreach (int w in this.Scene(4, 6, 4)) yield return w; foreach (int w in this.YardSnap("yard-fire", .52f, 240)) yield return w;
        saga.Chronicle.Insert(0, new Chronicle { Day = day, Key = "raid-lost", Boss = "stuzha", Gold = 500, Share = .4, Days = 3 }); saga.Down.Remove("bakery");
        foreach (int w in this.Scene(3, 4, 3, Season.Winter, 1500)) yield return w; foreach (int w in this.YardSnap("yard-frost", .52f, 60)) yield return w;
    }

    /// <summary>A close one's business in the needed state.</summary>
    IEnumerable<int> Family(string who, string kind, int level, int red = 0, string focus = "quality")
    {
        var m = this.Ex.Market; m.Family.Shops.Clear(); m.Family.Shops.Add(new Shop { Owner = who, Kind = kind, Level = level, RedDays = red, Focus = focus, Day = level < 0 ? m.State.Day - 2 : m.State.Day + 4, Opened = m.State.Day - 9 }); yield return 70;
    }
    void FillDepot(double share)
    {
        var m = this.Ex.Market; var d = m.State.Player.Depot; d.Clear(); var ids = new[] { "262", "184", "258", "436", "442", "378", "380", "440", "256", "304", "398", "334" }.Where(m.Goods.ContainsKey).ToArray(); int left = (int)(m.DepotSize * share), i = 0;
        foreach (var id in ids) { int n = i == ids.Length - 1 ? left : (int)(left * .3); if (n > 0) d[id] = new DepotLot { Count = n, Own = n }; left -= n; i++; }
    }
    void OpenDiner(double rating)
    {
        var d = this.Ex.Market.State.Player.Diner; int day = this.Ex.Market.State.Day; d.Menu.Clear(); d.Orders.Clear(); d.Reviews.Clear(); int n = 0; foreach (var id in new[] { "199", "194", "221", "196", "214", "218", "205" }) { d.Menu[id] = day - 3; d.Orders[id] = 3 + n++; }
        d.Rating = rating; d.Guests = BusinessCatalog.Diners[d.Level].Seats * 9 / 10; d.Reviews.Add(new Review { Who = "Pam", Dish = "199", Stars = 5, Day = day, Text = 0 }); d.Reviews.Add(new Review { Who = "Lewis", Dish = "221", Stars = 2, Day = day, Text = 1 });
    }

    IEnumerable<int> Yard2()
    {
        foreach (int w in this.Start()) yield return w; Game1.game1.SetWindowSize(1728, 1040); yield return 20; string depot = ValleyExchange.Saga.Yard.DepotRoom, works = ValleyExchange.Saga.Yard.WorksRoom, diner = ValleyExchange.Saga.Yard.DinerRoom; var p = this.Ex.Market.State.Player;
        foreach (int w in this.Scene(1, 1, 1)) yield return w; this.FillDepot(0); foreach (int w in this.GoTo(depot, 6, 8, 0)) yield return w; foreach (int w in this.YardSnap("depot-1empty", 1f, 30)) yield return w; this.FillDepot(.5); foreach (int w in this.YardSnap("depot-1", 1f, 30)) yield return w;
        foreach (int w in this.GoTo(works, 14, 18, 0)) yield return w; foreach (int w in this.YardSnap("works-1", .8f, 60)) yield return w;
        foreach (int w in this.GoTo(diner, 7, 9, 0)) yield return w; foreach (int w in this.YardSnap("diner-1empty", 1f, 30)) yield return w; this.OpenDiner(3.4); foreach (int w in this.YardSnap("diner-1", 1f, 60)) yield return w;
        foreach (int w in this.Scene(3, 6, 2, Season.Spring, 1900)) yield return w; this.OpenDiner(4.2); foreach (int w in this.GoTo(diner, 7, 17, 0)) yield return w; foreach (int w in this.YardSnap("diner-2", .8f, 60)) yield return w;
        this.FillDepot(.8); foreach (int w in this.GoTo(depot, 11, 12, 0)) yield return w; foreach (int w in this.YardSnap("depot-3", .9f, 60)) yield return w;
        foreach (int w in this.Scene(4, 6, 4, Season.Fall, 1300)) yield return w; this.FillDepot(.95); foreach (int w in this.GoTo(depot, 13, 16, 0)) yield return w; foreach (int w in this.YardSnap("depot-4", .75f, 60)) yield return w;
        p.Plants[2].Paused = true; p.Plants[4].Level = 5; var saga = this.Ex.Market.Saga; int day = this.Ex.Market.State.Day; foreach (int w in this.GoTo(works, 14, 17, 0)) yield return w; foreach (int w in this.YardSnap("works-6", .68f, 200)) yield return w;
        saga.Chronicle.Insert(0, new Chronicle { Day = day, Key = "raid-lost", Boss = "gorislav", Gold = 500, Share = .4, Days = 3 }); saga.Down["bakery"] = saga.Down["smelter"] = day + 3; yield return 80; foreach (int w in this.YardSnap("works-fire", .68f, 200)) yield return w; saga.Down.Clear(); saga.Chronicle.Clear();
        this.OpenDiner(4.6); foreach (int w in this.GoTo(diner, 14, 25, 0)) yield return w; foreach (int w in this.YardSnap("diner-4", .55f, 60)) yield return w; foreach (int w in this.Scene(4, 6, 3, Season.Winter, 2100)) yield return w; this.OpenDiner(2.7); foreach (int w in this.YardSnap("diner-3", .65f, 60)) yield return w;
    }

    // ───── On foot ─────

    /// <summary>Walks to the tile by itself, as in a game scene: no path found means the check failed.</summary>
    IEnumerable<int> Walk(int x, int y, string what)
    {
        var p = Game1.player; string from = p.currentLocation.Name; p.controller = new PathFindController(p, p.currentLocation, new Point(x, y), -1); if (p.controller.pathToEndPoint is null) { Check(what, false, "there is no road"); p.controller = null; yield break; }
        for (int i = 0; i < 900 && p.controller != null && p.currentLocation.Name == from && !Game1.isWarping; i++) yield return 1; p.controller = null; if (!Game1.isWarping && p.currentLocation.Name == from) Check(what, p.TilePoint == new Point(x, y), $"{p.TilePoint}");
    }
    /// <summary>Steps toward a warp until the game changes the location itself: 0 up, 1 right, 2 down, 3 left.</summary>
    IEnumerable<int> Push(int direction, string expect, string what)
    {
        var p = Game1.player; string from = p.currentLocation.Name; for (int i = 0; i < 200 && p.currentLocation.Name == from && !Game1.isWarping; i++) { p.setMoving((byte)new[] { 1, 2, 4, 8 }[direction]); p.MovePosition(Game1.currentGameTime, Game1.viewport, p.currentLocation); yield return 1; }
        p.Halt(); for (int i = 0; i < 300; i++) { yield return 2; if (p.currentLocation.Name != from && !Game1.isWarping && !Game1.fadeToBlack && Context.IsPlayerFree) break; } yield return 10; Check(what, p.currentLocation.Name == expect, $"{p.currentLocation.Name} {p.TilePoint}");
    }
    bool Act(int x, int y) => Game1.currentLocation.checkAction(new xTile.Dimensions.Location(x, y), Game1.viewport, Game1.player);
    /// <summary>Right mouse button on a tile through SMAPI events: the game only listens to real input in the active window, and we mustn't take it away from the person.</summary>
    void Click(int x, int y)
    {
        var smapi = typeof(Context).Assembly; var tile = new Vector2(x, y); object cursor = Activator.CreateInstance(smapi.GetType("StardewModdingAPI.Framework.CursorPosition")!, tile * 64f, tile * 64f, tile, tile)!;
        var args = Activator.CreateInstance(typeof(StardewModdingAPI.Events.ButtonPressedEventArgs), Any, null, new[] { SButton.MouseRight, cursor, Game1.input }, null)!; var input = this.Helper.Events.Input;
        object bus = input.GetType().BaseType!.GetField("EventManager", Any)!.GetValue(input)!; object pressed = bus.GetType().GetField("ButtonPressed", Any)?.GetValue(bus) ?? bus.GetType().GetProperty("ButtonPressed", Any)!.GetValue(bus)!;
        pressed.GetType().GetMethods(Any).First(m => m.Name == "Raise" && m.GetParameters() is { Length: 1 } ps && ps[0].ParameterType == args.GetType()).Invoke(pressed, new[] { args });
    }
    static Tab Shown => (Tab)typeof(ExchangeMenu).GetField("tab", Any)!.GetValue(Game1.activeClickableMenu)!;
    IEnumerable<int> Close() { for (int i = 0; i < 30 && Game1.activeClickableMenu != null; i++) { if (Game1.activeClickableMenu is DialogueBox d) { d.safetyTimer = 0; d.receiveLeftClick(d.x + 40, d.y + 40); yield return 12; } else Game1.exitActiveMenu(); yield return 6; } }

    IEnumerable<int> Yard3()
    {
        foreach (int w in this.Start()) yield return w; var m = this.Ex.Market; string yard = YardMap.Name; foreach (int w in this.Scene(1, 6, 1)) yield return w; this.FillDepot(.5); this.OpenDiner(3.8); foreach (int w in this.Family("Haley", "florist", 2)) yield return w;

        // From the bus stop down the path to the yard.
        foreach (int w in this.GoTo("BusStop", 30, 17, 1)) yield return w; foreach (int w in this.Walk(43, 17, "по остановке до калитки")) yield return w; foreach (int w in this.Push(1, yard, "калитка ведёт во двор")) yield return w; var place = Game1.currentLocation;
        var bad = new List<string>(); for (int y = YardMap.Open.Y; y < YardMap.Open.Bottom; y++) for (int x = YardMap.Open.X; x < YardMap.Open.Right; x++) if (!place.isTilePassable(new xTile.Dimensions.Location(x, y), Game1.viewport) || place.IsTileOccupiedBy(new Vector2(x, y), CollisionMask.All & ~CollisionMask.Farmers)) bad.Add($"{x},{y}"); Check("the lot is clear", bad.Count == 0, string.Join(" ", bad.Take(8)));
        foreach (var (at, title) in new[] { (YardMap.South, "юг"), (YardMap.East, "восток"), (YardMap.West, "запад") }) Check("exit " + title + " is free", place.isTilePassable(new xTile.Dimensions.Location(at.X, at.Y), Game1.viewport)); Check("there is water in the well", place.CanRefillWateringCanOnTile(17, 13) && place.CanRefillWateringCanOnTile(5, 13));

        // Into every building and back.
        foreach (var (id, door, room, face) in new[] { ("склад", YardMap.DepotDoor, YardMap.DepotRoom, 0), ("цеха", YardMap.WorksDoor, YardMap.WorksRoom, 0), ("ресторан", YardMap.DinerDoor, YardMap.DinerRoom, 0) })
        {
            foreach (int w in this.Walk(door.X, door.Y, id + ": к двери")) yield return w; Game1.player.faceDirection(face); Check(id + ": the door responds", this.Act(door.X, door.Y - 1)); for (int i = 0; i < 300; i++) { yield return 2; if (Game1.currentLocation.Name == room && !Game1.isWarping && !Game1.fadeToBlack && Context.IsPlayerFree) break; } yield return 10;
            Check(id + ": inside", Game1.currentLocation.Name == room && Game1.currentLocation.GetType() == typeof(GameLocation), $"{Game1.currentLocation.Name} {Game1.player.TilePoint}"); var map = Game1.currentLocation.Map; var acts = new List<(string Act, Point At)>();
            for (int y = 0; y < map.Layers[0].LayerHeight; y++) for (int x = 0; x < map.Layers[0].LayerWidth; x++) if (Game1.currentLocation.doesTileHaveProperty(x, y, "Action", "Buildings") is { } a) acts.Add((a, new(x, y)));
            var desk = acts.First(a => a.Act.Contains("Desk")).At; Check(id + ": office desk", this.Act(desk.X, desk.Y) && Game1.activeClickableMenu is ExchangeMenu && Shown == (id == "склад" ? Tab.Market : Tab.Works)); yield return 10; Game1.exitActiveMenu(); yield return 10;
            foreach (string kind in new[] { "Rack 0", "Plant bakery", "Rating" }) if (acts.FirstOrDefault(a => a.Act.EndsWith(kind)) is { Act: not null } hit) { Check($"{id}: {kind}", this.Act(hit.At.X, hit.At.Y) && Game1.activeClickableMenu is DialogueBox box && !box.getCurrentString().Contains("no translation"), (Game1.activeClickableMenu as DialogueBox)?.getCurrentString() ?? ""); foreach (int w in this.Close()) yield return w; }
            if (id == "ресторан")
            {
                int spoke = 0; foreach (var hit in acts.Where(a => a.Act.Contains("Guest"))) { this.Act(hit.At.X, hit.At.Y); if (Game1.activeClickableMenu is not DialogueBox { characterDialogue.speaker: { } npc }) continue; string text = (Game1.activeClickableMenu as DialogueBox)!.getCurrentString(); foreach (int w in this.Close()) yield return w; if (spoke++ == 0) { Check("guest review", text.Length > 5 && !text.Contains("no translation"), $"{npc.Name}: {text}"); Check("the guest stayed in their own life", npc.currentLocation != Game1.currentLocation && Game1.currentLocation.characters.Count == 0); } if (spoke > 1) break; }
                Check("there are guests", spoke > 0);
            }
            var exit = Game1.currentLocation.warps[0]; foreach (int w in this.Walk(exit.X, exit.Y - 1, id + ": к выходу")) yield return w; foreach (int w in this.Push(2, yard, id + ": наружу")) yield return w; Check(id + ": came out to their own door", Math.Abs(Game1.player.TilePoint.X - door.X) + Math.Abs(Game1.player.TilePoint.Y - door.Y - 1) <= 1, $"{Game1.player.TilePoint}");
        }

        // Stall, board, vacant lot, repair, signpost.
        foreach (var (x, y, key) in new[] { (31, 13, "прилавок"), (33, 13, "доска") }) { Check(key + " responds", this.Act(x, y) && Game1.activeClickableMenu is DialogueBox box && !box.getCurrentString().Contains("no translation"), (Game1.activeClickableMenu as DialogueBox)?.getCurrentString() ?? ""); var later = typeof(ValleyExchange.ModEntry).GetField("openLater", Any)!; if (key == "доска") Check("the board leads to 'Family'", later.GetValue(this.market) is Tab.Family); later.SetValue(this.market, null); foreach (int w in this.Close()) yield return w; }
        m.Saga.Down["diner"] = m.State.Day + 3; yield return 70; Check("repairs: no entry", this.Act(38, 12) && Game1.activeClickableMenu is DialogueBox, (Game1.activeClickableMenu as DialogueBox)?.getCurrentString() ?? ""); foreach (int w in this.Close()) yield return w; m.Saga.Down.Clear();
        int level = m.State.Player.DepotLevel; m.State.Player.DepotLevel = 0; yield return 70; Check("the empty lot invites you to build", this.Act(10, 12) && Game1.activeClickableMenu is DialogueBox, (Game1.activeClickableMenu as DialogueBox)?.getCurrentString() ?? ""); for (int i = 0; i < 60 && Game1.activeClickableMenu is not ExchangeMenu; i++) { if (Game1.activeClickableMenu is DialogueBox d) { d.safetyTimer = 0; d.receiveLeftClick(d.x + 40, d.y + 40); } yield return 6; } Check("and opens the exchange", Game1.activeClickableMenu is ExchangeMenu && Shown == Tab.Market, $"{Game1.activeClickableMenu}"); Game1.exitActiveMenu(); m.State.Player.DepotLevel = level; yield return 70;

        foreach (int w in this.Walk(2, 18, "к выходу со двора")) yield return w; foreach (int w in this.Push(3, "BusStop", "обратно на остановку")) yield return w;

        // Night, saving, loading. The file must not contain our types: otherwise it won't open without the mod.
        foreach (int w in this.Sleep()) yield return w; string slot = Constants.SaveFolderName!, file = Path.Combine(Constants.CurrentSavePath!, slot), save = File.ReadAllText(file); Check("the yard is in the save", save.Contains("<name>" + yard + "</name>")); Check("none of our types are in the save", !save.Contains("type=\"ValleyExchange") && !save.Contains("ValleyExchange.Courtyard"), string.Join(" ", System.Text.RegularExpressions.Regex.Matches(save, "type=\"[^\"]*Valley[^\"]*\"").Select(x => x.Value).Distinct().Take(3)));
        Check("no residents in the yard", Game1.locations.Where(l => l.Name.StartsWith("ValleyExchange_")).All(l => l.characters.Count == 0)); Game1.ExitToTitle(); while (Game1.activeClickableMenu is not TitleMenu || Context.IsWorldReady) yield return 10; yield return 60;
        SaveGame.Load(slot); Game1.exitActiveMenu(); while (!Context.IsWorldReady) yield return 10; yield return 80; Check("after loading the yard is in place", YardMap.Place != null && YardMap.Place.Map.Layers[0].LayerWidth == 48 && Game1.locations.Count(l => l.Name.StartsWith("ValleyExchange_")) == 4);
        foreach (int w in this.GoTo(YardMap.DepotRoom, 6, 9, 0)) yield return w; Check("the depot remembers its level", Game1.currentLocation.Map.Layers[0].LayerWidth == 13); foreach (int w in this.YardSnap("loaded", 1f, 20)) yield return w;
        foreach (int w in this.GoTo(YardMap.WorksRoom, 14, 18, 0)) yield return w; int stands = 0; var hall = Game1.currentLocation.Map; for (int y = 0; y < hall.Layers[0].LayerHeight; y++) for (int x = 0; x < hall.Layers[0].LayerWidth; x++) if (Game1.currentLocation.doesTileHaveProperty(x, y, "Action", "Buildings")?.Contains("Plant") == true) stands++; Check("machines are in place after loading", stands >= 24, $"{stands}");
    }

    IEnumerable<int> Yard4()
    {
        foreach (int w in this.Start()) yield return w; Game1.game1.SetWindowSize(1728, 1040); var m = this.Ex.Market; string yard = YardMap.Name; foreach (int w in this.Scene(2, 6, 2)) yield return w; this.OpenDiner(4.1); foreach (int w in this.GoTo(yard, 24, 16, 0)) yield return w; var place = Game1.currentLocation;
        // Inspector: stands by the right building, answers a real click; a sealed workshop is open but idle.
        m.Tax.Audit = new AuditState { Start = m.State.Day, End = m.State.Day + 4, Target = "plants", Next = "diner", Plant = "bakery" }; m.Saga.Down["bakery"] = m.State.Day + 1; m.Tax.Seals.Add("bakery"); Game1.timeOfDay = 1200; yield return 70; Point? met = null;
        for (int i = 0; i < 8 && met is null; i++) { foreach (int x in new[] { 22, 26, 28 }) { foreach (int w in this.Walk(x, 14, "к инспектору")) yield return w; Game1.player.faceDirection(0); yield return 4; this.Click(x, 13); yield return 8; if (Game1.activeClickableMenu is DialogueBox) { met = new(x, 13); break; } } }
        Check("the inspector responds", met != null, (Game1.activeClickableMenu as DialogueBox)?.getCurrentString() ?? ""); foreach (int w in this.YardSnap("inspector-talk", 1f, 60)) yield return w; foreach (int w in this.Close()) yield return w; Check("the inspector is not a villager", place.characters.Count == 0 && Game1.getCharacterFromName("ValleyExchange_Inspector") is null);
        foreach (int w in this.Walk(24, 13, "к опечатанной двери")) yield return w; Game1.player.faceDirection(0); this.Act(24, 12); for (int i = 0; i < 200; i++) { yield return 2; if (Game1.currentLocation.Name == YardMap.WorksRoom && !Game1.isWarping && !Game1.fadeToBlack && Context.IsPlayerFree) break; } Check("sealed workshops let nobody in", Game1.currentLocation.Name == YardMap.WorksRoom); foreach (int w in this.YardSnap("works-sealed", .7f, 60)) yield return w;
        m.Tax.Audit = null; m.Tax.Seals.Clear(); m.Saga.Down.Clear();

        // A worker at the machine answers a click: he walks around, so we click all over the bakery plot.
        foreach (int w in this.GoTo(YardMap.WorksRoom, 4, 6, 0)) yield return w; bool spoke = false; for (int i = 0; i < 20 && !spoke; i++) { for (int x = 2; x < 8 && !spoke; x++) { this.Click(x, 5); spoke = Game1.activeClickableMenu is DialogueBox; } yield return 20; } Check("the worker responds", spoke, (Game1.activeClickableMenu as DialogueBox)?.getCurrentString() ?? ""); foreach (int w in this.Close()) yield return w;

        // The sealed restaurant is empty, nobody at the stall in the evening.
        m.Tax.Audit = new AuditState { Start = m.State.Day, End = m.State.Day + 4, Target = "diner", Next = "depot" }; m.Saga.Down["diner"] = m.State.Day + 1; m.Tax.Seals.Add("diner"); Game1.timeOfDay = 1300; foreach (int w in this.GoTo(yard, 38, 16, 0)) yield return w; foreach (int w in this.YardSnap("diner-tape", 1f, 60)) yield return w; foreach (int w in this.GoTo(YardMap.DinerRoom, 7, 15, 0)) yield return w; foreach (int w in this.YardSnap("diner-sealed", .8f, 60)) yield return w;
        m.Tax.Audit.Target = "depot"; m.Saga.Down.Clear(); m.Tax.Seals.Clear(); foreach (int w in this.GoTo(yard, 10, 16, 0)) yield return w; foreach (int w in this.YardSnap("depot-tape", 1f, 60)) yield return w; m.Tax.Audit = null;
        foreach (int w in this.Family("Haley", "florist", 2)) yield return w; Game1.timeOfDay = 1900; foreach (int w in this.GoTo(yard, 31, 15, 0)) yield return w; foreach (int w in this.YardSnap("stall-evening", 1f, 60)) yield return w; Check("in the evening the stall responds", this.Act(31, 13) && Game1.activeClickableMenu is DialogueBox, (Game1.activeClickableMenu as DialogueBox)?.getCurrentString() ?? ""); foreach (int w in this.Close()) yield return w;
        // Several businesses: the biggest is in view, for the married it's the spouse's business.
        m.Family.Shops.Add(new Shop { Owner = "Leah", Kind = "gallery", Level = 1, Focus = "quality", Opened = m.State.Day - 3 }); string? Front() { typeof(Game1).GetMethod("exitActiveMenu")!.Invoke(null, null); this.Act(31, 13); return (Game1.activeClickableMenu as DialogueBox)?.characterDialogue?.speaker?.Name; }
        Game1.timeOfDay = 1200; yield return 70; Check("the biggest business is on display", Front() == "Haley"); foreach (int w in this.Close()) yield return w; m.Family.Spouse = "Leah"; yield return 70; Check("the spouse's shop is on display", Front() == "Leah"); foreach (int w in this.Close()) yield return w; m.Family.Spouse = "";
        foreach (string who in new[] { "Emily", "Shane", "Abigail", "Penny" }) m.Family.Shops.Add(new Shop { Owner = who, Kind = "books", Level = 1, Focus = "quality" }); this.Act(33, 13); Check("the board has two pages", Game1.activeClickableMenu is DialogueBox { dialogues.Count: 2 }); typeof(ValleyExchange.ModEntry).GetField("openLater", Any)!.SetValue(this.market, null); foreach (int w in this.YardSnap("board", 1f, 60)) yield return w; foreach (int w in this.Close()) yield return w;
        Game1.timeOfDay = 1500; var sky = Game1.netWorldState.Value.GetWeatherForLocation("Default"); sky.IsRaining = true; Game1.isRaining = true; foreach (int w in this.GoTo(yard, 24, 18)) yield return w; Check("it rains in the yard too", Game1.currentLocation.IsRainingHere()); foreach (int w in this.YardSnap("yard-rain", .52f, 60)) yield return w;
    }
}
