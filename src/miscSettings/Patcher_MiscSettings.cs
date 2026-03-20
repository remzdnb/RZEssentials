// RemzDNB - 2026

using System.Reflection;
using HarmonyLib;
using Microsoft.Extensions.Logging;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Enums;
using SPTarkov.Server.Core.Servers;
using SPTarkov.Server.Core.Services;
using SPTarkov.Server.Core.Helpers;
using RZEssentials._Shared;
using SPTarkov.Server.Core.Models.Spt.Config;

namespace RZEssentials.MiscSettings;

// ─────────────────────────────────────────────────────────────────────────────
// PATCHER
// ─────────────────────────────────────────────────────────────────────────────

[Injectable(TypePriority = OnLoadOrder.PostSptModLoader)]
public class MiscSettingsPatcher(
    ILogger<MiscSettingsPatcher> logger,
    DatabaseService databaseService,
    ConfigServer configServer,
    ConfigLoader configLoader
) : IOnLoad
{
    public Task OnLoad()
    {
        var config = configLoader.Load<MiscSettingsConfig>();

        if (config.FreePostRaidHeal)
            PatchFreeHeal();

        if (config.UnlockAllOutfits)
            UnlockOutfits();

        if (config.NoRepairDegradation)
            PatchRepairDegradation();

        if (config.DisablePmcMailResponses)
        {
            var chatConfig = configServer.GetConfig<PmcChatResponse>();
            chatConfig.Victim.ResponseChancePercent = 0;
            chatConfig.Killer.ResponseChancePercent = 0;
        }

        return Task.CompletedTask;
    }

    private void PatchFreeHeal()
    {
        var globals = databaseService.GetGlobals();
        globals.Configuration.Health.HealPrice.TrialLevels = 999;
    }

    private void UnlockOutfits()
    {
        var suits = databaseService.GetTraders().GetValueOrDefault(SPTarkov.Server.Core.Models.Enums.Traders.RAGMAN)?.Suits;
        if (suits is null)
        {
            logger.LogWarning("[RZMiscSettings] Ragman suits is null : skipping UnlockAllOutfits.");
            return;
        }

        var storage = databaseService.GetTemplates().CustomisationStorage;
        var storageIds = storage.Select(s => s.Id).ToHashSet();

        foreach (var suit in suits)
        {
            if (!storageIds.Add(suit.SuiteId))
                continue;

            storage.Add(new CustomisationStorage
            {
                Id     = suit.SuiteId,
                Source = CustomisationSource.UNLOCKED_IN_GAME,
                Type   = CustomisationType.SUITE,
            });
        }
    }

    private static void PatchRepairDegradation()
    {
        var harmony = new Harmony("com.rz.essentials.repairdegradation");
        harmony.Patch(
            AccessTools.Method(typeof(RepairHelper), nameof(RepairHelper.UpdateItemDurability)),
            prefix: new HarmonyMethod(typeof(RepairDegradationPatch), nameof(RepairDegradationPatch.Prefix))
        );
    }
}

// ─────────────────────────────────────────────────────────────────────────────
// HARMONY PATCH
// ─────────────────────────────────────────────────────────────────────────────

public static class RepairDegradationPatch
{
    public static void Prefix(ref bool applyMaxDurabilityDegradation)
    {
        applyMaxDurabilityDegradation = false;
    }
}
