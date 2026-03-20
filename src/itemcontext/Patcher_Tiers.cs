// RemzDNB 2026

using System.Reflection;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Services;
using RZEssentials._Shared;

namespace RZEssentials.ItemContext;

[Injectable(TypePriority = OnLoadOrder.PostSptModLoader + 10)]
public class TiersPatcher(RzeLogger rzeLogger, DatabaseService databaseService, ConfigLoader configLoader) : IOnLoad
{
    private readonly ItemContextMainConfig _itemContextMainConfig = configLoader.Load<ItemContextMainConfig>();
    private readonly CategoryRulesConfig _categoryRules = configLoader.Load<CategoryRulesConfig>();
    private readonly PriceRulesConfig _priceRules = configLoader.Load<PriceRulesConfig>();

    public Task OnLoad()
    {
        var items = databaseService.GetTables().Templates?.Items;
        if (items is null)
        {
            rzeLogger.Error(LogChannel.ItemContext, "Templates.Items is null — aborting.");
            return Task.CompletedTask;
        }

        var handbook = databaseService.GetTables().Templates?.Handbook;

        // Load configs
        // ─────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────

        var tiers = _itemContextMainConfig?.GetTiers();
        if (tiers is null || tiers.Count == 0)
        {
            rzeLogger.Error(LogChannel.ItemContext, "masterConfig.json is empty or missing — aborting.");
            return Task.CompletedTask;
        }

        var tplOverrides = LoadAndMergeOverrides();

        // Pre-sort price thresholds descending so first match wins
        _itemContextMainConfig!.PriceThresholds.Sort((a, b) => b.MinPrice.CompareTo(a.MinPrice));

        // Build handbook price lookup
        var handbookPrices = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        if (handbook?.Items is not null)
        {
            foreach (var entry in handbook.Items) {
                handbookPrices[entry.Id.ToString()] = (int)(entry.Price ?? 0);
            }
        }

        var defaultColor = tiers.GetValueOrDefault("Default", "default");

        // Build price rule category set for fast lookup (same DB IDs as categoryRules)
        var priceRuleCategories = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (_priceRules?.Enabled == true)
        {
            foreach (var cat in _priceRules.Categories) {
                priceRuleCategories.Add(cat);
            }
        }

        int pass1 = 0, pass2 = 0, pass3 = 0;

        // Pass 1 - Category assignments
        // Walk DB parent chain to find most specific category match. Every item gets at least Default.
        // ─────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────

        foreach (var (mongoId, item) in items)
        {
            if (item.Properties is null) continue;

            if (item.Properties.QuestItem == true && tiers.ContainsKey("Quest"))
            {
                item.Properties.BackgroundColor = tiers["Quest"];
                pass1++;
                continue;
            }

            var tier = _categoryRules?.Assignments is not null
                ? FindCategoryTier(mongoId.ToString(), items, _categoryRules.Assignments)
                : null;

            item.Properties.BackgroundColor = tier is not null && tiers.TryGetValue(tier, out var c) ? c : defaultColor;
            pass1++;
        }

        // Pass 2 - Price-based tiering
        // Walk DB parent chain to find if item belongs to a priceRules category, then resolve tier from handbook
        // price + masterConfig PriceThresholds.
        // ─────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────

        if (priceRuleCategories.Count > 0 && _itemContextMainConfig.PriceThresholds.Count > 0)
        {
            foreach (var (mongoId, item) in items)
            {
                if (item.Properties is null) continue;

                var tpl = mongoId.ToString();
                if (!handbookPrices.TryGetValue(tpl, out var price) || price <= 0) continue;

                var categoryId = FindMatchingCategory(tpl, items, priceRuleCategories);
                if (categoryId is null) continue;

                var tier = ResolvePriceTier(price, _itemContextMainConfig.PriceThresholds) ?? "Default";

                if (!tiers.TryGetValue(tier, out var color)) continue;

                item.Properties.BackgroundColor = color;
                pass2++;
            }
        }

        // Pass 3 - Per-TPL overrides (absolute priority)
        // ─────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────

        foreach (var (tpl, tierName) in tplOverrides)
        {
            if (!items.TryGetValue(tpl, out var item))
            {
                rzeLogger.Info(LogChannel.ItemContext, $"Override TPL '{tpl}' not found in DB : skipped.");
                continue;
            }

            if (item.Properties is null) continue;

            if (!tiers.TryGetValue(tierName, out var color))
            {
                rzeLogger.Warning(LogChannel.ItemContext, $"Override TPL '{tpl}': unknown tier '{tierName}' : skipped.");
                continue;
            }

            item.Properties.BackgroundColor = color;
            pass3++;
        }

        // Pass 4 - Ammo boxes inherit tier from their cartridge
        // ─────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────

        foreach (var (mongoId, item) in items)
        {
            if (item.Properties?.StackSlots is null) continue;

            var cartridgeTpl = item.Properties.StackSlots
                .FirstOrDefault(s => s.Name == "cartridges")?
                .Properties?.Filters?
                .FirstOrDefault()?
                .Filter?
                .FirstOrDefault()
                .ToString();

            if (cartridgeTpl is null) continue;
            if (!items.TryGetValue(cartridgeTpl, out var cartridge)) continue;
            if (cartridge.Properties?.BackgroundColor is null) continue;

            item.Properties.BackgroundColor = cartridge.Properties.BackgroundColor;
        }

        return Task.CompletedTask;
    }

    // Resolve price against sorted (desc) threshold list
    // ─────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────

    private static string? ResolvePriceTier(int price, List<PriceThreshold> thresholds)
    {
        foreach (var threshold in thresholds)
        {
            if (price >= threshold.MinPrice)
                return threshold.Tier;
        }
        return null;
    }

    // Walk DB parent chain, return first matching category tier
    // ─────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────

    private static string? FindCategoryTier(
        string tpl,
        Dictionary<MongoId, TemplateItem> items,
        Dictionary<string, string> assignments)
    {
        if (!items.TryGetValue(tpl, out var item))
            return null;

        var current = item.Parent.ToString();

        while (!string.IsNullOrEmpty(current))
        {
            if (assignments.TryGetValue(current, out var tier))
                return tier;

            if (!items.TryGetValue(current, out var parent))
                break;

            current = parent.Parent.ToString();
        }

        return null;
    }

    // Walk DB parent chain, return first category ID present in the set
    // ─────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────

    private static string? FindMatchingCategory(
        string tpl,
        Dictionary<MongoId, TemplateItem> items,
        HashSet<string> categories)
    {
        if (!items.TryGetValue(tpl, out var item))
            return null;

        var current = item.Parent.ToString();

        while (!string.IsNullOrEmpty(current))
        {
            if (categories.Contains(current))
                return current;

            if (!items.TryGetValue(current, out var parent))
                break;

            current = parent.Parent.ToString();
        }

        return null;
    }

    // Merge all *.json from config/ (excluding reserved files)
    // ─────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────

    private Dictionary<string, string> LoadAndMergeOverrides()
    {
        var merged = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        var files = configLoader.LoadAll<OverrideFile>(
            "itemcontext", exclude: [MasterConfig.FileName, CategoryRulesConfig.FileName, PriceRulesConfig.FileName]
        );

        foreach (var file in files)
        {
            if (!file.Enabled) continue;

            foreach (var (tpl, tier) in file.Overrides)
            {
                if (merged.ContainsKey(tpl))
                    rzeLogger.Warning(LogChannel.ItemContext, $"Duplicate TPL override '{tpl}' : last file wins.");

                merged[tpl] = tier;
            }
        }

        return merged;
    }
}
