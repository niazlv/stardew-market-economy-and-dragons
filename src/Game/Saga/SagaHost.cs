using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewValley;
using ValleyExchange.Core;

namespace ValleyExchange.Saga;

/// <summary>Connects the core's story with the game world: letters, morning results, the lair and raids.</summary>
internal sealed class SagaHost
{
    public ModEntry Mod { get; }
    public Exchange Exchange { get; }
    public Market Market => this.Exchange.Market;
    public Lair Lair { get; }
    public RaidScene Raid { get; }
    public Whims Whims { get; }
    public Net.Link Link => this.Mod.Link;
    /// <summary>Fights are open only if everyone online has our mod of the same version: an unknown monster drops the connection of whoever doesn't know it.</summary>
    public bool ActionAllowed => this.Mod.HostRules.Fights && this.Link.Ready;
    /// <summary>Someone is fighting: for the host it counts even when only guests are there.</summary>
    public bool SceneActive => this.Lair.Active || this.Raid.Active || this.Raid.Running;

    public SagaHost(ModEntry mod, Exchange exchange)
    {
        this.Mod = mod; this.Exchange = exchange; this.Lair = new Lair(this); this.Raid = new RaidScene(this); this.Whims = new Whims(this); exchange.Host = this;
        // A guest elsewhere doesn't see the fight: the host won't let them close the chapter behind the fighters' backs. In his lair the Treasurer bargains with one person at a time.
        exchange.Ledger.Allows = (who, deal) => !this.SceneActive || !(deal is nameof(Core.Market.PayTribute) or nameof(Core.Market.PayTributeInGoods) or nameof(Core.Market.Chip) or nameof(Core.Market.Haggle) || deal == nameof(Core.Market.Settle) && this.Lair.Party != who);
        this.Market.IsBusy = day => IsFeast(day); this.Link.Hear<List<string>>("spoils", (_, letters) => { if (!Net.Link.Leads) this.Announce(letters); });
    }

    /// <summary>A festival tomorrow or today: the farm and forest are crowded, awkward to raid.</summary>
    private static bool IsFeast(int day)
    {
        if (day < 0) return false; var date = new WorldDate(); date.TotalDays = day; if (Utility.isFestivalDay(date.DayOfMonth, date.Season) || Utility.IsPassiveFestivalDay(date.DayOfMonth, date.Season, null)) return true;
        return Game1.getAllFarmers().Any(p => p.friendshipData.Values.Any(f => f.WeddingDate != null && f.WeddingDate.TotalDays == day));
    }

    // ───── Letters ─────

    public const string MailPrefix = "ValleyExchange.";
    /// <summary>All the story letters. The numbers inside change, so the table is rebuilt every morning.</summary>
    public void FillMail(IDictionary<string, string> mail)
    {
        foreach (var boss in SagaCatalog.Bosses) foreach (string kind in new[] { "omen", "demand", "last", "slain", "stood", "paid", "fled", "buyout", "partner" })
        {
            string key = $"letter.{boss.Id}.{kind}"; if (!T.Has(key)) continue;
            var record = this.Market.Record(boss.Id); string gold = T.Gold(record.Demand), day = T.Date(record.Finale);
            mail[MailPrefix + $"{boss.Id}.{kind}"] = $"{T.Get(key, new { farm = Game1.player.farmName.Value, name = Game1.player.Name, gold, day, place = T.Lair(boss.Id) })}[#]{T.Boss(boss.Id)}";
        }
        var tax = this.Market.Tax;
        foreach (string kind in new[] { "bill", "notice", "clean", "remarks", "fine", "crush" })
            if (T.Has("letter.inspector." + kind)) mail[MailPrefix + "inspector." + kind] = $"{T.Get("letter.inspector." + kind, new { farm = Game1.player.farmName.Value, name = Game1.player.Name, gold = T.Gold(kind == "bill" ? tax.BillGold : tax.FineGold), day = T.Date(kind == "bill" ? tax.BillDay : tax.NoticeDay) })}[#]{T.Get("inspector.name")}";
    }
    private void Post(IEnumerable<string> letters)
    {
        var list = letters.ToList(); if (list.Count == 0) return; this.Mod.Helper.GameContent.InvalidateCache("Data/mail");
        foreach (string id in list) if (T.Has("letter." + id)) { Game1.player.mailReceived.Remove(MailPrefix + id); Game1.player.mailbox.Add(MailPrefix + id); }
    }

    // ───── Morning and evening ─────

    public void StartDay(DayReport report)
    {
        this.Post(report.Letters); void Say(string text, int icon = HUDMessage.newQuest_type) => Game1.addHUDMessage(new Line(text, icon));
        if (report.Raid is { } raid)
        {
            int plots = raid.Plots; bool bad = raid.Repelled < .85;
            Say(T.Get(raid.Firm != null ? "hud.raid.rival" : raid.Repelled >= .85 ? "hud.raid.held" : "hud.raid.lost", new { who = T.Source(raid.Source), firm = raid.Firm is null ? "" : T.Firm(raid.Firm), pct = $"{raid.Repelled:P0}" }), bad && raid.Firm is null ? HUDMessage.error_type : HUDMessage.achievement_type);
            var losses = new List<string>(); if (raid.GoodsValue > 0) losses.Add(T.Get("loss.goods", new { gold = T.Gold(raid.GoodsValue) })); if (raid.GoldLost > 0) losses.Add(T.Get("loss.gold", new { gold = T.Gold(raid.GoldLost) })); if (plots > 0) losses.Add(T.Get("loss.crops", new { n = plots })); if (raid.PlantDays > 0) losses.Add(T.Get("loss.plants", new { days = T.Days(raid.PlantDays) }));
            if (losses.Count > 0) Say(T.Get("hud.losses", new { list = string.Join(", ", losses) }), HUDMessage.error_type); if (raid.Insurance > 0) Say(T.Get("hud.insurance", new { gold = T.Gold(raid.Insurance) }), HUDMessage.newQuest_type);
        }
        foreach (var line in report.Saga.Where(l => l.Key is "omen" or "demand" or "lair" or "tonight" or "tonight-final" || l.Key.StartsWith("end-"))) Say(T.Chron(line));
        if (TaxDesk.Morning(this.Market) is { } tax) Say(tax);
    }

    /// <summary>Nothing of ours must be left in the world before the night: the game saves all monsters by type.</summary>
    public void EndDay() { this.Raid.Clear(); this.Lair.Clear(); this.Whims.EndDay(); }

    /// <summary>The showdown happened during the day: victory, buyout or contract. The host hands out the reward to all companies and letters to all people.</summary>
    public void Collect()
    {
        if (!Net.Link.Leads || !this.Market.HasSpoils) return; var mail = new Dictionary<long, List<string>>();
        foreach (long id in this.Market.Houses) { var (gold, letters) = this.Market.As(id, this.Market.CollectSpoils); this.Exchange.Ledger.Move(id == 0 ? Net.Link.Me : id, gold, 0); mail[id] = letters; } // Got back what was theirs, that's not earnings.
        foreach (long id in this.Market.State.Kin.Keys.Where(this.Link.Trades)) this.Link.Send("spoils", mail.GetValueOrDefault(id) ?? mail[0], id); this.Announce(mail[0]);
    }
    private void Announce(List<string> letters)
    {
        this.Post(letters); if (letters.Count > 0 && this.Market.Chronicle.Count > 0) Game1.addHUDMessage(new Line(T.Chron(this.Market.Chronicle[0]), HUDMessage.achievement_type, 9));
    }

    public void Update(GameTime time)
    {
        if (!Context.IsWorldReady) return; this.Lair.Announce(); this.Whims.Update(time);
        // Fights were turned off in the settings, or the farm was opened to guests in the middle of a battle.
        if (!this.ActionAllowed && (this.SceneActive || this.Raid.Now != null)) { this.Raid.Clear(); this.Lair.Clear(); }
        if (!this.ActionAllowed || Game1.paused || (!Game1.shouldTimePass() && Game1.activeClickableMenu != null)) return; this.Lair.Update(time); this.Raid.Update(time);
    }
    public void DrawWorld(SpriteBatch b) { if (!this.ActionAllowed || Game1.eventUp) return; this.Lair.DrawWorld(b); this.Raid.DrawWorld(b); }
    public void DrawHud(SpriteBatch b) { if (!this.ActionAllowed || Game1.eventUp) return; this.Lair.DrawHud(b); this.Raid.DrawHud(b); }
    public bool OnAction(Vector2 tile) => this.ActionAllowed && (this.Lair.OnAction(Game1.currentLocation, tile) || this.Raid.OnAction(Game1.currentLocation, tile));
}
