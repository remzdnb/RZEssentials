// RemzDNB - 2026

using System.Reflection;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Services;
using RZEssentials._Shared;

namespace RZEssentials.ItemStats;

[Injectable(TypePriority = OnLoadOrder.PostSptModLoader)]
public class ItemPatcher(
    ILogger<ItemPatcher> logger,
    DatabaseService databaseService,
    ConfigLoader configLoader,
    RzeLogger log
) : IOnLoad
{
    private static readonly Dictionary<string, PropertyInfo> _propCache =
        typeof(TemplateItemProperties)
            .GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .GroupBy(p => p.Name, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

    public Task OnLoad()
    {
        var merged = LoadAndMergeConfigs();

        var items = databaseService.GetTables().Templates?.Items;
        if (items is null)
        {
            log.Error(LogChannel.ItemStats, "Templates.Items is null.");
            return Task.CompletedTask;
        }

        var patchedCount = 0;

        // ─────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────
        // Pass 1 - Category overrides
        // Iterate all DB items, walk parent chain, apply first matching category.
        // ─────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────

        if (merged.CategoryOverrides.Count > 0)
        {
            foreach (var (mongoId, item) in items)
            {
                if (item.Properties is null)
                    continue;

                var tpl = mongoId.ToString();
                var matchedCategory = FindMatchingCategory(tpl, items, merged.CategoryOverrides);
                if (matchedCategory is null)
                    continue;

                var patchedAny = false;
                patchedAny |= ApplyFlatProps(tpl, item.Properties, matchedCategory, category: true);
                patchedAny |= ApplyGridOverrides(tpl, item.Properties, matchedCategory, category: true);

                if (patchedAny)
                    patchedCount++;
            }
        }

        // ─────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────
        // Pass 2 - TPL overrides (full priority, overwrites category results)
        // ─────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────

        foreach ((string tpl, ItemOverride ov) in merged.Overrides)
        {
            if (!items.TryGetValue(tpl, out var item))
            {
                log.Warning(LogChannel.ItemStats, $"TPL '{tpl}' not found, skipping.");
                continue;
            }

            if (item.Properties is null)
            {
                log.Warning(LogChannel.ItemStats, $"TPL '{tpl}' has no properties, skipping.");
                continue;
            }

            var patchedAny = false;
            patchedAny |= ApplyFlatProps(tpl, item.Properties, ov);
            patchedAny |= ApplyGridOverrides(tpl, item.Properties, ov);

            if (patchedAny)
                patchedCount++;
        }

        log.Info(LogChannel.ItemStats, $"{patchedCount} item(s) patched.");
        return Task.CompletedTask;
    }

    // ─────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────
    // Load all *.json files from config/ (except masterConfig.json) and merge into a single ItemsConfig. Last file wins on
    // collision, with a warning.
    // ─────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────

    private ItemStatsConfig LoadAndMergeConfigs()
    {
        var configs = configLoader.LoadAll<ItemStatsConfig>("itemstats", exclude: ["masterConfig.json"]);
        var merged = new ItemStatsConfig();

        foreach (var config in configs)
        {
            if (!config.Enabled)
                continue;

            foreach (var (key, ov) in config.CategoryOverrides)
            {
                if (merged.CategoryOverrides.ContainsKey(key))
                    log.Warning(LogChannel.ItemStats, $"Duplicate CategoryOverride key '{key}' : last file wins.");

                merged.CategoryOverrides[key] = ov;
            }

            foreach (var (key, ov) in config.Overrides)
            {
                if (merged.Overrides.ContainsKey(key))
                    log.Warning(LogChannel.ItemStats, $"Duplicate Override key '{key}' : last file wins.");

                merged.Overrides[key] = ov;
            }
        }

        return merged;
    }

    // ─────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────
    // Category matching - walk parent chain, return first matching override.
    // ─────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────

    private static ItemOverride? FindMatchingCategory(
        string tpl,
        Dictionary<MongoId, TemplateItem> items,
        Dictionary<string, ItemOverride> categoryOverrides)
    {
        if (!items.TryGetValue(tpl, out var item))
            return null;

        var current = item.Parent.ToString();

        while (!string.IsNullOrEmpty(current))
        {
            if (categoryOverrides.TryGetValue(current, out var ov))
                return ov;

            if (!items.TryGetValue(current, out var parentItem))
                break;

            current = parentItem.Parent.ToString();
        }

        return null;
    }

    // ─────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────
    // Flat props via reflection.
    // ─────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────

    private bool ApplyFlatProps(string tpl, TemplateItemProperties props, ItemOverride ov, bool category = false)
    {
        if (ov.Props is null || ov.Props.Count == 0)
            return false;

        var applied = false;

        foreach (var (key, element) in ov.Props)
        {
            if (!_propCache.TryGetValue(key, out var propInfo))
            {
                if (!category)
                    log.Warning(LogChannel.ItemStats, $"'{tpl}': unknown property '{key}' : skipped.");
                continue;
            }

            try
            {
                var value = ConvertElement(element, propInfo.PropertyType);
                if (value is null)
                {
                    if (!category)
                        log.Warning(LogChannel.ItemStats, $"'{tpl}': could not convert '{key}' ({element.ValueKind}) : skipped.");
                    continue;
                }

                propInfo.SetValue(props, value);
                applied = true;
            }
            catch (Exception ex)
            {
                if (!category)
                    log.Warning(LogChannel.ItemStats, $"'{tpl}': failed to set '{key}': {ex.Message}");
            }
        }

        return applied;
    }

    // ─────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────
    // Grid overrides.
    // ─────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────

    private bool ApplyGridOverrides(string tpl, TemplateItemProperties props, ItemOverride ov, bool category = false)
    {
        if (ov.Grids is null || ov.Grids.Count == 0)
            return false;

        var grids = props.Grids?.ToList();
        if (grids is null || grids.Count == 0)
        {
            if (!category)
                log.Warning(LogChannel.ItemStats, $"'{tpl}': no grids found — grid overrides skipped.");
            return false;
        }

        var applied = false;

        foreach (var (indexStr, gridOv) in ov.Grids)
        {
            if (!int.TryParse(indexStr, out var index) || index < 0 || index >= grids.Count)
            {
                if (!category)
                    log.Warning(LogChannel.ItemStats, $"'{tpl}': invalid grid index '{indexStr}' : skipped.");
                continue;
            }

            var grid = grids[index];
            if (grid.Properties is null)
            {
                if (!category)
                    log.Warning(LogChannel.ItemStats, $"'{tpl}': grid[{index}] has no properties : skipped.");
                continue;
            }

            if (gridOv.CellsH.HasValue)    grid.Properties.CellsH   = gridOv.CellsH.Value;
            if (gridOv.CellsV.HasValue)    grid.Properties.CellsV   = gridOv.CellsV.Value;
            if (gridOv.MaxWeight.HasValue) grid.Properties.MaxWeight = gridOv.MaxWeight.Value;

            applied = true;
        }

        if (applied)
            props.Grids = grids;

        return applied;
    }

    // ─────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────
    // JsonElement → typed value converter. Pretty cool isn't it ?
    // ─────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────

    private static object? ConvertElement(JsonElement el, Type targetType)
    {
        var underlying = Nullable.GetUnderlyingType(targetType) ?? targetType;

        try
        {
            return underlying switch
            {
                _ when underlying == typeof(double)  => el.ValueKind == JsonValueKind.Number
                                                            ? el.GetDouble()
                                                            : null,
                _ when underlying == typeof(float)   => el.ValueKind == JsonValueKind.Number
                                                            ? (float)el.GetDouble()
                                                            : null,
                _ when underlying == typeof(int)     => el.ValueKind == JsonValueKind.Number
                                                            ? el.GetInt32()
                                                            : null,
                _ when underlying == typeof(long)    => el.ValueKind == JsonValueKind.Number
                                                            ? el.GetInt64()
                                                            : null,
                _ when underlying == typeof(bool)    => el.ValueKind is JsonValueKind.True or JsonValueKind.False
                                                            ? el.GetBoolean()
                                                            : null,
                _ when underlying == typeof(string)  => el.ValueKind == JsonValueKind.String
                                                            ? el.GetString()
                                                            : null,
                _ when underlying == typeof(MongoId) => el.ValueKind == JsonValueKind.String
                                                            ? new MongoId(el.GetString()!)
                                                            : null!,
                _                                    => null,
            };
        }
        catch
        {
            return null;
        }
    }
}
