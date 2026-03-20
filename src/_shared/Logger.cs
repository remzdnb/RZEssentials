// RemzDNB - 2026

using Microsoft.Extensions.Logging;
using SPTarkov.DI.Annotations;

namespace RZEssentials._Shared;

public enum LogChannel
{
    Economy,
    ItemContext,
    ItemStats,
    Hideout,
    Traders,
    Profiles,
    Raids,
    Loot,
    MiscSettings,
    UI,
}

[Injectable(InjectionType.Singleton)]
public class RzeLogger(ILogger<RzeLogger> logger, ConfigLoader configLoader)
{
    private readonly MasterConfig _masterConfig = configLoader.Load<MasterConfig>();

    private static readonly Dictionary<LogChannel, string> Tags = new()
    {
        [LogChannel.Economy]      = "[\e[1;32mRZE_Economy\e[0m]",
        [LogChannel.ItemContext]  = "[\e[1;36mRZE_ItemContext\e[0m]",
        [LogChannel.ItemStats]    = "[\e[0;32mRZE_ItemStats\e[0m]",
        [LogChannel.Hideout]      = "[\e[1;33mRZE_Hideout\e[0m]",
        [LogChannel.Traders]      = "[\e[1;35mRZE_Traders\e[0m]",
        [LogChannel.Profiles]     = "[\e[1;34mRZE_Profiles\e[0m]",
        [LogChannel.Raids]        = "[\e[1;37mRZE_Raids\e[0m]",
        [LogChannel.Loot]         = "[\e[1;31mRZE_Loot\e[0m]",
        [LogChannel.MiscSettings] = "[\e[1;37mRZE_MiscSettings\e[0m]",
        [LogChannel.UI]           = "[\e[1;37mRZE_UI\e[0m]",
    };

    public void Info(LogChannel channel, string message)
    {
        if (!IsEnabled(channel)) return;
        logger.LogInformation($"{Tags[channel]} {message}");
    }

    public void Warning(LogChannel channel, string message)
    {
        if (!IsEnabled(channel)) return;
        logger.LogWarning($"{Tags[channel]} {message}");
    }

    public void Error(LogChannel channel, string message)
    {
        logger.LogError($"{Tags[channel]} {message}");
    }

    private bool IsEnabled(LogChannel channel) => _masterConfig.Channels.TryGetValue(channel.ToString(), out var enabled) && enabled;
}
