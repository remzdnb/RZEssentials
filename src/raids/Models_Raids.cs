// RemzDNB - 2026

using RZEssentials._Shared;

namespace RZEssentials.Raids;

public class RaidsConfig : IConfig
{
    public static string FileName => "raids/raidsConfig.json";

    public bool EnableRaidTimes { get; set; } = false;
    public Dictionary<string, int> RaidTimes { get; set; } = new();

    public bool NoRunThrough { get; set; } = false;
    public bool RemoveRaidRestrictions { get; set; }
    public bool FreeParacordExtract { get; set; } = false;
    public bool FreeArmorExtract { get; set; } = false;
    public bool FreeBackpackExtract { get; set; } = false;
}
