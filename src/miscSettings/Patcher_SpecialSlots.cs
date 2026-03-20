// RemzDNB - 2026

using Microsoft.Extensions.Logging;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Services;
using RZEssentials._Shared;

namespace RZEssentials.MiscSettings;

// ─────────────────────────────────────────────────────────────────────────────
// SPECIAL SLOTS PATCHER
//
// Patches the Filters on SpecialSlot1/2/3 of all known pocket templates.
// Allowlist  → adds TPLs to the slot filter (+ sets DiscardLimit = -1)
// Blocklist  → removes TPLs from the slot filter
// ─────────────────────────────────────────────────────────────────────────────

[Injectable(TypePriority = OnLoadOrder.PostSptModLoader)]
public class SpecialSlotsPatcher(
    ILogger<SpecialSlotsPatcher> logger,
    DatabaseService databaseService,
    ConfigLoader configLoader
) : IOnLoad
{
    // All vanilla pocket TPLs that carry SpecialSlots.
    private static readonly string[] PocketTpls =
    [
        "627a4e6b255f7527fb05a0f6", // Standard pockets (1x4)
        "65e080be269cbd5c5005e529", // Unheard / post-quest pockets
        "557ffd194bdc2d28148b457f", // Scav pockets
    ];

    public Task OnLoad()
    {
        var config = configLoader.Load<MiscSettingsConfig>();

        if (config.SpecialSlotsAllowlist.Count == 0 && config.SpecialSlotsBlocklist.Count == 0)
            return Task.CompletedTask;

        var items = databaseService.GetTables().Templates?.Items;
        if (items is null)
        {
            logger.LogError("[RZSpecialSlots] Templates.Items is null, aborting.");
            return Task.CompletedTask;
        }

        foreach (var tpl in PocketTpls)
        {
            if (!items.TryGetValue(new MongoId(tpl), out var pocketTemplate))
            {
                logger.LogWarning("[RZSpecialSlots] Pocket TPL '{Tpl}' not found in DB, skipping.", tpl);
                continue;
            }

            var slots = pocketTemplate.Properties?.Slots;
            if (slots is null)
                continue;

            foreach (var slot in slots)
            {
                // Only touch SpecialSlot entries
                if (slot.Name is null || !slot.Name.StartsWith("SpecialSlot", StringComparison.OrdinalIgnoreCase))
                    continue;

                var filtersList = slot.Properties?.Filters?.ToList();
                if (filtersList is null || filtersList.Count == 0)
                    continue;

                var filterEntry = filtersList[0];
                if (filterEntry.Filter is null)
                    continue;

                // Allowlist — add TPLs that aren't already present
                foreach (var allowTpl in config.SpecialSlotsAllowlist)
                {
                    var id = new MongoId(allowTpl);
                    filterEntry.Filter.Add(id);

                    // Probable bandaid ?
                    if (items.TryGetValue(id, out var allowedItem) && allowedItem.Properties is not null)
                    {
                        allowedItem.Properties.DiscardLimit = -1;
                        allowedItem.Properties.InsuranceDisabled = true;
                    }
                }

                // Blocklist : remove TPLs that are present
                foreach (var blockTpl in config.SpecialSlotsBlocklist)
                {
                    filterEntry.Filter.Remove(new MongoId(blockTpl));
                }
            }
        }

        logger.LogInformation(
            "[RZSpecialSlots] Done — {AllowCount} allowlisted, {BlockCount} blocklisted.",
            config.SpecialSlotsAllowlist.Count,
            config.SpecialSlotsBlocklist.Count
        );

        return Task.CompletedTask;
    }
}
