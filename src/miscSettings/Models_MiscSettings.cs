// RemzDNB - 2026

using RZEssentials._Shared;

namespace RZEssentials.MiscSettings;

// ─────────────────────────────────────────────────────────────────────────────
// CONFIG
// ─────────────────────────────────────────────────────────────────────────────

public class MiscSettingsConfig : IConfig
{
    public static string FileName => "miscSettings/miscSettingsConfig.json";

    public bool FreePostRaidHeal { get; set; } = false;
    public bool NoRepairDegradation { get; set; } = false;
    public bool UnlockAllOutfits { get; set; } = false;
    public bool DisablePmcMailResponses { get; set; } = false;

    public List<string> SpecialSlotsAllowlist { get; set; } = [];
    public List<string> SpecialSlotsBlocklist { get; set; } = [];
}
