// RemzDNB - 2026

using Microsoft.Extensions.Logging;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Services;
using RZEssentials._Shared;
using SPTarkov.Server.Core.Models.Eft.Common;

namespace RZEssentials.Raids;

[Injectable(TypePriority = OnLoadOrder.PostDBModLoader + 1)]
public class RaidsPatcher(
    ILogger<RaidsPatcher> logger,
    DatabaseService databaseService,
    ConfigLoader configLoader
) : IOnLoad
{
    private readonly RaidsConfig _raidsConfig = configLoader.Load<RaidsConfig>();

    public Task OnLoad()
    {
        PatchRaidTimes();
        PatchRaidRestrictions();
        PatchNoRunThrough();

        return Task.CompletedTask;
    }

    private void PatchRaidTimes()
    {
        if (!_raidsConfig.EnableRaidTimes)
            return;

        foreach (var location in databaseService.GetLocations().GetDictionary().Values)
        {
            if (!_raidsConfig.RaidTimes.TryGetValue(location.Base.Id, out var minutes))
                continue;

            location.Base.EscapeTimeLimit = minutes;
            location.Base.EscapeTimeLimitCoop = minutes;
            location.Base.EscapeTimeLimitPVE = minutes;
        }
    }

    private void PatchRaidRestrictions()
    {
        if (!_raidsConfig.RemoveRaidRestrictions)
            return;

        var globals = databaseService.GetGlobals();
        globals.Configuration.RestrictionsInRaid = [];
    }

    private void PatchNoRunThrough()
    {
        if (!_raidsConfig.NoRunThrough)
            return;

        var globals = databaseService.GetGlobals();
        globals.Configuration.Exp.MatchEnd.SurvivedExperienceRequirement = 0;
        globals.Configuration.Exp.MatchEnd.SurvivedSecondsRequirement = 0;
    }
}
