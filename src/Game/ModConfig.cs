using StardewModdingAPI;
using StardewModdingAPI.Utilities;

namespace ValleyExchange;

/// <summary>Settings in config.json and in the Generic Mod Config Menu, if it's installed.</summary>
public sealed class ModConfig
{
    public KeybindList OpenKey { get; set; } = new(SButton.K);
    /// <summary>Market depth: 0.5 is harsh, 1 is as intended, 2 means prices barely drop from sales.</summary>
    public float MarketDepth { get; set; } = 1f;
    /// <summary>How wide the random price swings are.</summary>
    public float Volatility { get; set; } = 1f;
    public bool Events { get; set; } = true;
    /// <summary>Shop prices follow the market too.</summary>
    public bool ShopPrices { get; set; } = true;
    public bool Tooltips { get; set; } = true;
    public bool HudButton { get; set; } = true;
    public bool MorningNews { get; set; } = true;
    /// <summary>How often bosses and small calamities come: 0 is never, 0.5 rarely, 1 about once a season.</summary>
    public float Threats { get; set; } = 1f;
    /// <summary>Profit tax on the business, audits and tip-offs.</summary>
    public bool Taxes { get; set; } = true;
    /// <summary>Fights and evening raids in the world. Off: defense, tribute and insurance decide it all.</summary>
    public bool BossFights { get; set; } = true;
    /// <summary>Spouse and close friends help out and open their own businesses. Takes effect from the next morning.</summary>
    public bool Family { get; set; } = true;
    /// <summary>In multiplayer: whether you can report another player's company to the tax office.</summary>
    public bool Grudges { get; set; } = true;
}

public interface IGenericModConfigMenuApi
{
    void Register(IManifest mod, System.Action reset, System.Action save, bool titleScreenOnly = false);
    void AddKeybindList(IManifest mod, System.Func<KeybindList> getValue, System.Action<KeybindList> setValue, System.Func<string> name, System.Func<string>? tooltip = null, string? fieldId = null);
    void AddBoolOption(IManifest mod, System.Func<bool> getValue, System.Action<bool> setValue, System.Func<string> name, System.Func<string>? tooltip = null, string? fieldId = null);
    void AddNumberOption(IManifest mod, System.Func<float> getValue, System.Action<float> setValue, System.Func<string> name, System.Func<string>? tooltip = null, float? min = null, float? max = null, float? interval = null, System.Func<float, string>? formatValue = null, string? fieldId = null);
}
