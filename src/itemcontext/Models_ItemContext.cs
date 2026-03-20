// RemzDNB - 2026

using RZEssentials._Shared;

namespace RZEssentials.ItemContext;

// ──────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────
// masterConfig.json
// ──────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────

public class ItemContextMainConfig : IConfig
{
    public static string FileName => "itemcontext/itemContextMainConfig.json";

    public string Theme { get; set; } = "dark";
    public AmmoNameEnrichmentConfig AmmoNameEnrichment { get; set; } = new();
    public DescriptionCleanupConfig DescriptionCleanup { get; set; } = new();
    public HandbookPriceDisplayConfig HandbookPriceDisplay { get; set; } = new();
    public Dictionary<string, Dictionary<string, string>> ThemePresets { get; set; } = new();
    public List<PriceThreshold> PriceThresholds { get; set; } = new();
    public bool EnableCraftInfo   { get; set; } = true;
    public bool EnableHideoutInfo { get; set; } = true;
    public bool EnableBarterInfo  { get; set; } = true;
    public bool EnableQuestInfo { get; set; } = true;

    public Dictionary<string, string> GetTiers()
    {
        if (ThemePresets.TryGetValue(Theme, out var preset))
            return preset;

        return ThemePresets.Values.FirstOrDefault() ?? new Dictionary<string, string>();
    }
}

public class DescriptionCleanupConfig
{
    public bool Enabled { get; set; } = true;
    public List<string> Categories { get; set; } = new();
}

public class AmmoNameEnrichmentConfig
{
    public bool Enabled { get; set; } = true;
    public bool ShowPrefixes { get; set; } = true;
    public List<StatThreshold> DamageThresholds { get; set; } = new();
    public List<StatThreshold> PenetrationThresholds { get; set; } = new();
}

public class HandbookPriceDisplayConfig
{
    public bool Enabled { get; set; } = false;
    public Dictionary<string, bool> Categories { get; set; } = new();
}

public class PriceThreshold
{
    public int    MinPrice { get; set; }
    public string Tier     { get; set; } = "";
}

public class StatThreshold
{
    public int Min { get; set; }
    public string Color { get; set; } = "";
}

// ──────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────
// categoryRules.json
// ──────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────

public class CategoryRulesConfig : IConfig
{
    public static string FileName => "itemcontext/categoryRules.json";

    public Dictionary<string, string> Assignments { get; set; } = new();
}

// ──────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────
// priceRules.json
// ──────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────

public class PriceRulesConfig : IConfig
{
    public static string FileName => "itemcontext/priceRules.json";

    public bool Enabled { get; set; } = true;
    public List<string> Categories { get; set; } = new();
}

// ──────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────
// Per-TPL override files
// ──────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────

public class OverrideFile
{
    public bool Enabled { get; set; } = true;
    public Dictionary<string, string> Overrides { get; set; } = new();
}
