// RemzDNB 2026

using Microsoft.Extensions.Logging;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Services;
using RZEssentials._Shared;

namespace RZEssentials.ItemContext;

[Injectable(TypePriority = OnLoadOrder.PostSptModLoader + 1001)]
public class LocalesPatcher(
    RzeLogger rzeLogger,
    DatabaseService databaseService,
    LocaleService localeService,
    ConfigLoader configLoader
) : IOnLoad
{
    private readonly ItemContextMainConfig _itemContextMainConfig = configLoader.Load<ItemContextMainConfig>();

    private const string AmmoCategoryId = "5485a8684bdc2da71d8b4567";

    private static readonly string[] ContainerCategoryIds =
    [
        "566965d44bdc2d814c8b4571", // LootContainer
        "5671435f4bdc2d96058b4569", // LockableContainer
        "5448bf274bdc2dfc2f8b456a", // MobContainer (secure)
        "566168634bdc2d144c8b456c", // SearchableItem (backpacks, vests...)
    ];

    private const string GreyHeader = "<color=grey>";
    private const string RedTag     = "<color=#ff4444>";
    private const string GreenTag   = "<color=#44ff44>";
    private const string WhiteTag   = "<color=white>";
    private const string HighlightTag = "<color=#ffff00>";
    private const string CloseTag   = "</color>";
    private const string Bullet     = "▸ ";

    public Task OnLoad()
    {
        var handbookItems = databaseService.GetTables().Templates?.Handbook?.Items;

        var items = databaseService.GetTables().Templates?.Items;
        if (items is null)
        {
            rzeLogger.Error(LogChannel.ItemContext, "LocalePatcher : Templates.Items is null — aborting.");
            return Task.CompletedTask;
        }

        var enLocale = localeService.GetLocaleDb("en");

        // Build ammo TPL set
        // ─────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────

        var ammoTpls = _itemContextMainConfig.AmmoNameEnrichment.Enabled
            ? BuildCategoryTplSet(AmmoCategoryId, items)
            : [];

        // Build description cleanup TPL set
        // ─────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────

        var cleanupTpls = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (_itemContextMainConfig.DescriptionCleanup.Enabled)
        {
            foreach (var categoryId in _itemContextMainConfig.DescriptionCleanup.Categories)
                foreach (var tpl in BuildCategoryTplSet(categoryId, items))
                    cleanupTpls.Add(tpl);
        }

        // Build container TPL set
        // ─────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────

        var containerTpls = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var categoryId in ContainerCategoryIds)
            foreach (var tpl in BuildCategoryTplSet(categoryId, items))
                containerTpls.Add(tpl);

        // Build craft map
        // ─────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────

        var craftMap   = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        var hideoutMap = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        var barterMap  = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        var questMap   = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);

        if (_itemContextMainConfig.EnableCraftInfo)
        {
            var recipes = databaseService.GetTables().Hideout?.Production?.Recipes;
            if (recipes is not null)
            {
                foreach (var recipe in recipes)
                {
                    if (recipe.EndProduct == default) continue;

                    var ingredients = recipe.Requirements?
                        .Where(r => r.Type == "Item" && r.TemplateId is not null)
                        .ToList();

                    if (ingredients is null || ingredients.Count == 0) continue;

                    var endName  = ResolveShortName(recipe.EndProduct.ToString(), enLocale, items);
                    var endCount = recipe.Count ?? 1;
                    var endStr   = endCount > 1 ? $"{endName} x{endCount}" : endName;

                    var parts = ingredients.Select(req => (
                        Tpl:  req.TemplateId!.ToString(),
                        Line: $"{ResolveShortName(req.TemplateId!.ToString(), enLocale, items)} x{req.Count ?? 1}"
                    )).ToList();

                    foreach (var (tpl, _) in parts)
                    {
                        if (!craftMap.TryGetValue(tpl, out var lines))
                            craftMap[tpl] = lines = [];
                        lines.Add(BuildRecipeLine(endStr, parts, tpl));
                    }
                }
            }
        }

        // Build hideout map
        // ─────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────

        if (_itemContextMainConfig.EnableHideoutInfo)
        {
            var areas = databaseService.GetTables().Hideout?.Areas;
            if (areas is not null)
            {
                foreach (var area in areas)
                {
                    if (area.Stages is null || !area.Type.HasValue) continue;

                    var areaName = area.Type.Value.ToString();

                    foreach (var (levelStr, stage) in area.Stages)
                    {
                        if (levelStr == "0") continue;

                        var reqs = stage.Requirements?
                            .Where(r => r.Type == "Item")
                            .ToList();

                        if (reqs is null || reqs.Count == 0) continue;

                        var label = $"{areaName} Lvl {levelStr}";

                        var parts = reqs.Select(req => (
                            Tpl:  req.TemplateId!.ToString(),
                            Line: $"{ResolveShortName(req.TemplateId!.ToString(), enLocale, items)} x{req.Count ?? 1}"
                        )).ToList();

                        foreach (var (tpl, _) in parts)
                        {
                            if (!hideoutMap.TryGetValue(tpl, out var lines))
                                hideoutMap[tpl] = lines = [];
                            lines.Add(BuildRecipeLine(label, parts, tpl));
                        }
                    }
                }
            }
        }

        // Build barter map
        // ─────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────

        if (_itemContextMainConfig.EnableBarterInfo)
        {
            var currencyTpls = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "5449016a4bdc2d6f028b456f",
                "5696686a4bdc2da3298b456a",
                "569668774bdc2da2298b4568",
            };

            foreach (var (_, trader) in databaseService.GetTraders())
            {
                if (trader.Assort?.BarterScheme is null) continue;

                var nickname = trader.Base?.Nickname ?? "?";

                foreach (var (assortId, schemeList) in trader.Assort.BarterScheme)
                {
                    foreach (var scheme in schemeList)
                    {
                        if (scheme.All(s => currencyTpls.Contains(s.Template.ToString()))) continue;

                        var loyaltyLevel = trader.Assort.LoyalLevelItems.TryGetValue(assortId, out var ll) ? ll : 1;
                        var rootItem = trader.Assort.Items.FirstOrDefault(i => i.Id == assortId);
                        if (rootItem is null) continue;

                        var soldName = ResolveShortName(rootItem.Template.ToString(), enLocale, items);
                        var label    = $"{soldName} ({nickname} LL{loyaltyLevel})";

                        var parts = scheme.Select(s => (
                            Tpl:  s.Template.ToString(),
                            Line: $"{ResolveShortName(s.Template.ToString(), enLocale, items)} x{(int)s.Count}"
                        )).ToList();

                        foreach (var (tpl, _) in parts)
                        {
                            if (!barterMap.TryGetValue(tpl, out var lines))
                                barterMap[tpl] = lines = [];
                            lines.Add(BuildRecipeLine(label, parts, tpl));
                        }
                    }
                }
            }
        }

        // Build quest map
        // ─────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────

        if (_itemContextMainConfig.EnableQuestInfo)
        {
            var quests  = databaseService.GetTables().Templates?.Quests;
            var traders = databaseService.GetTraders();

            if (quests is not null)
            {
                foreach (var (_, quest) in quests)
                {
                    var conditions = quest.Conditions?.AvailableForFinish;
                    if (conditions is null) continue;

                    var traderName = traders.TryGetValue(quest.TraderId, out var trader)
                        ? trader.Base?.Nickname ?? "?"
                        : "?";

                    var questName = enLocale.TryGetValue($"{quest.Id} name", out var qn) && !string.IsNullOrWhiteSpace(qn)
                        ? qn
                        : quest.QuestName ?? quest.Id.ToString();

                    var label = $"{questName} ({traderName})";

                    foreach (var condition in conditions)
                    {
                        if (condition.ConditionType != "HandoverItem" &&
                            condition.ConditionType != "FindItem"      &&
                            condition.ConditionType != "LeaveItemAtLocation")
                            continue;

                        var targets = condition.Target?.IsList == true
                            ? condition.Target.List
                            : condition.Target?.IsItem == true && condition.Target.Item is not null
                                ? [condition.Target.Item]
                                : null;
                        if (targets is null || targets.Count == 0) continue;

                        var count  = (int)(condition.Value ?? 1);
                        var fir    = condition.OnlyFoundInRaid == true ? " FIR" : "";
                        var suffix = $"{label}{fir}";

                        foreach (var tpl in targets)
                        {
                            if (!questMap.TryGetValue(tpl, out var lines))
                                questMap[tpl] = lines = [];

                            var line = $"{suffix} = {RedTag}{ResolveShortName(tpl, enLocale, items)} x{count}{CloseTag}";
                            if (!lines.Contains(line))
                                lines.Add(line);
                        }
                    }
                }
            }
        }

        if (ammoTpls.Count == 0 && cleanupTpls.Count == 0 && containerTpls.Count == 0 &&
            craftMap.Count == 0 && hideoutMap.Count == 0 && barterMap.Count == 0 && questMap.Count == 0)
            return Task.CompletedTask;

        // Build patch map
        // ─────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────

        var patches = BuildPatchMap(ammoTpls, cleanupTpls, containerTpls, craftMap, hideoutMap, barterMap, questMap, items, handbookItems, _itemContextMainConfig);

        if (patches.Count == 0)
            return Task.CompletedTask;

        // Build white name set
        // ─────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────

        var whiteNameKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (mongoId, _) in items)
        {
            var key = $"{mongoId} Name";
            if (enLocale.ContainsKey(key))
                whiteNameKeys.Add(key);
        }

        // Attach transformer to every language
        // ─────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────

        foreach (var (_, lazyLoad) in databaseService.GetLocales().Global)
        {
            lazyLoad.AddTransformer(dict =>
            {
                if (dict is null) return dict;

                foreach (var key in whiteNameKeys)
                    if (dict.TryGetValue(key, out var name) && !string.IsNullOrEmpty(name))
                        dict[key] = $"<color=white>{name}</color>";

                ApplyPatches(dict, patches);
                return dict;
            });
        }

        rzeLogger.Info(LogChannel.ItemContext,
            $"{ammoTpls.Count} ammo enriched, {cleanupTpls.Count} desc cleared, {containerTpls.Count} containers enriched, " +
            $"{craftMap.Count} craft / {hideoutMap.Count} hideout / {barterMap.Count} barter / {questMap.Count} quest info injected.");

        return Task.CompletedTask;
    }

    // ─────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────
    // Build patch map
    // ─────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────

    private static Dictionary<string, (string? Name, string? Description)> BuildPatchMap(
        HashSet<string> ammoTpls,
        HashSet<string> cleanupTpls,
        HashSet<string> containerTpls,
        Dictionary<string, List<string>> craftMap,
        Dictionary<string, List<string>> hideoutMap,
        Dictionary<string, List<string>> barterMap,
        Dictionary<string, List<string>> questMap,
        Dictionary<MongoId, TemplateItem> items,
        IReadOnlyList<HandbookItem>? handbookItems,
        ItemContextMainConfig itemContextMainConfig)
    {
        var patches = new Dictionary<string, (string? Name, string? Description)>(StringComparer.OrdinalIgnoreCase);

        // Ammo name enrichment
        // ─────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────

        foreach (var tpl in ammoTpls)
        {
            if (!items.TryGetValue(tpl, out var item) || item.Properties is null) continue;

            var dmg = (int)Math.Ceiling((double)(item.Properties.Damage           ?? 0));
            var pen = (int)Math.Ceiling((double)(item.Properties.PenetrationPower ?? 0));

            var dmgStr = ColoredStat(dmg, itemContextMainConfig.AmmoNameEnrichment.DamageThresholds);
            var penStr = ColoredStat(pen, itemContextMainConfig.AmmoNameEnrichment.PenetrationThresholds);

            var nameOverride = itemContextMainConfig.AmmoNameEnrichment.ShowPrefixes
                ? $"[dmg:{dmgStr}/pen:{penStr}]"
                : $"[{dmgStr}/{penStr}]";

            patches[tpl] = (nameOverride, null);
        }

        // Handbook price display
        // ─────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────

        if (itemContextMainConfig.HandbookPriceDisplay.Enabled)
        {
            if (handbookItems is not null)
            {
                var handbookPrices = handbookItems.ToDictionary(
                    e => e.Id.ToString(),
                    e => (int)(e.Price ?? 0),
                    StringComparer.OrdinalIgnoreCase);

                foreach (var (categoryId, enabled) in itemContextMainConfig.HandbookPriceDisplay.Categories)
                {
                    if (!enabled) continue;

                    foreach (var tpl in BuildCategoryTplSet(categoryId, items))
                    {
                        if (!handbookPrices.TryGetValue(tpl, out var price) || price <= 0) continue;

                        patches[tpl] = patches.TryGetValue(tpl, out var existing)
                            ? ($"{existing.Name} [{price}₽]", existing.Description)
                            : ($"[{price}₽]", null);
                    }
                }
            }
        }

        // Description cleanup
        // ─────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────

        foreach (var tpl in cleanupTpls)
        {
            patches[tpl] = patches.TryGetValue(tpl, out var existing)
                ? (existing.Name, "")
                : (null, "");
        }

        // Container size + efficiency
        // ─────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────

        foreach (var tpl in containerTpls)
        {
            if (!items.TryGetValue(tpl, out var item) || item.Properties is null) continue;

            var grids = item.Properties.Grids?.ToList();
            if (grids is null || grids.Count == 0) continue;

            var itemW     = item.Properties.Width  ?? 1;
            var itemH     = item.Properties.Height ?? 1;
            var itemSlots = itemW * itemH;

            var totalContainerSlots = grids.Sum(g => (g.Properties?.CellsH ?? 0) * (g.Properties?.CellsV ?? 0));
            if (totalContainerSlots <= 0) continue;

            var efficiency      = itemSlots > 0 ? (double)totalContainerSlots / itemSlots : 0;
            var efficiencyColor = efficiency > 1.0 ? GreenTag : efficiency < 1.0 ? RedTag : WhiteTag;
            var efficiencyStr   = $"{efficiencyColor}x{efficiency:F1}{CloseTag}";

            var containerBlock =
                $"{GreyHeader}[ Size ]{CloseTag}\n" +
                $"{Bullet}Size: {itemW}x{itemH} ({itemSlots} slots)\n" +
                $"{Bullet}Capacity: {totalContainerSlots} slots\n" +
                $"{Bullet}Efficiency: {efficiencyStr}";

            patches[tpl] = patches.TryGetValue(tpl, out var existing)
                ? (existing.Name, string.IsNullOrEmpty(existing.Description)
                    ? containerBlock
                    : $"{existing.Description}\n\n{containerBlock}")
                : (null, containerBlock);
        }

        AppendSection(patches, craftMap,   "[ Crafts ]");
        AppendSection(patches, hideoutMap, "[ Hideout ]");
        AppendSection(patches, barterMap,  "[ Barters ]");
        AppendSection(patches, questMap,   "[ Quests ]");

        return patches;
    }

    // ─────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────
    // Helpers — identiques à avant
    // ─────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────

    private static void AppendSection(
        Dictionary<string, (string? Name, string? Description)> patches,
        Dictionary<string, List<string>> map,
        string header)
    {
        if (map.Count == 0) return;

        foreach (var (tpl, lines) in map)
        {
            var block = $"{GreyHeader}{header}{CloseTag}\n{string.Join("\n", lines.Select(l => $"{Bullet}{l}"))}";

            patches[tpl] = patches.TryGetValue(tpl, out var existing)
                ? (existing.Name, string.IsNullOrEmpty(existing.Description)
                    ? block
                    : $"{existing.Description}\n\n{block}")
                : (null, block);
        }
    }

    private static void ApplyPatches(
        Dictionary<string, string> dict,
        Dictionary<string, (string? Name, string? Description)> patches)
    {
        foreach (var (tpl, (nameOverride, descOverride)) in patches)
        {
            if (nameOverride is not null && dict.TryGetValue($"{tpl} Name", out var existingName))
                dict[$"{tpl} Name"] = $"{existingName} {nameOverride}";

            if (descOverride is not null)
                dict[$"{tpl} Description"] = descOverride;
        }
    }

    private static string BuildRecipeLine(string label, List<(string Tpl, string Line)> parts, string currentTpl)
    {
        var ingredients = string.Join(" + ", parts.Select(p =>
            p.Tpl == currentTpl
                ? $"{HighlightTag}{p.Line}{CloseTag}"
                : p.Line
        ));
        return $"{label} = {ingredients}";
    }

    private static string ColoredStat(int value, List<StatThreshold> thresholds)
    {
        var color = thresholds
            .OrderByDescending(t => t.Min)
            .FirstOrDefault(t => value >= t.Min)?
            .Color;

        return color is not null
            ? $"<color={color}>{value}</color>"
            : value.ToString();
    }

    private static string ResolveShortName(
        string tpl,
        Dictionary<string, string> enLocale,
        Dictionary<MongoId, TemplateItem> items)
    {
        if (enLocale.TryGetValue($"{tpl} ShortName", out var sn) && !string.IsNullOrWhiteSpace(sn)) return sn;
        if (enLocale.TryGetValue($"{tpl} Name",      out var n)  && !string.IsNullOrWhiteSpace(n))  return n;
        if (items.TryGetValue(tpl, out var item) && !string.IsNullOrWhiteSpace(item.Name))           return item.Name;
        return tpl;
    }

    private static HashSet<string> BuildCategoryTplSet(
        string categoryId,
        Dictionary<MongoId, TemplateItem> items)
    {
        var result = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var (mongoId, item) in items)
        {
            if (item.Properties is null) continue;

            var current = item.Parent.ToString();
            while (!string.IsNullOrEmpty(current))
            {
                if (current == categoryId)
                {
                    result.Add(mongoId.ToString());
                    break;
                }
                if (!items.TryGetValue(current, out var parent)) break;
                current = parent.Parent.ToString();
            }
        }

        return result;
    }
}
