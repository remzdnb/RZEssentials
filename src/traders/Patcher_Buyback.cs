// RemzDNB - 2026

using Microsoft.Extensions.Logging;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Services;
using RZEssentials._Shared;

namespace RZEssentials.Traders;

[Injectable(TypePriority = OnLoadOrder.RagfairCallbacks - 1)]
public class Patcher_Buyback(ILogger<Patcher_Buyback> logger, DatabaseService databaseService, ConfigLoader configLoader) : IOnLoad
{
    public Task OnLoad()
    {
        var masterConfig = configLoader.Load<MasterConfig>();
        var buybackConfig = configLoader.Load<BuybackConfig>();
        if (buybackConfig.Rules.Count == 0)
            return Task.CompletedTask;

        var traders = databaseService.GetTraders();
        var handbookTpls = databaseService.GetTables().Templates?.Handbook?.Items.Select(i => i.Id).ToHashSet();

        foreach (var (traderId, rule) in buybackConfig.Rules)
        {
            if (!traders.TryGetValue(traderId, out var trader))
            {
                if (masterConfig.EnableDevLogs) {
                    logger.LogWarning("[RZCustomEconomy] Buyback: trader '{Id}' not found, skipping.", traderId);
                }

                continue;
            }

            if (rule.Mode == BuybackMode.Default)
                continue;

            trader.Base.ItemsBuy = BuildItemBuyData(traderId, rule, handbookTpls);
        }

        return Task.CompletedTask;
    }

    private ItemBuyData BuildItemBuyData(string traderId, BuybackRule rule, HashSet<MongoId>? handbookTpls)
    {
        switch (rule.Mode)
        {
            case BuybackMode.Disabled:
                return new ItemBuyData { Category = new HashSet<MongoId>(), IdList = new HashSet<MongoId>() };

            case BuybackMode.Categories:
                var categories = rule.Categories.Select(c => new MongoId(c)).ToHashSet();
                return new ItemBuyData { Category = categories, IdList = new HashSet<MongoId>() };

            case BuybackMode.AllWithBlacklist:
                if (handbookTpls is null)
                {
                    logger.LogWarning("[RZCustomEconomy] Buyback: {Id}: handbook is null, cannot build buyback whitelist.", traderId);
                    return new ItemBuyData { Category = new HashSet<MongoId>(), IdList = new HashSet<MongoId>() };
                }

                var blacklist = rule.Blacklist.Select(t => new MongoId(t)).ToHashSet();
                var idList = handbookTpls.Where(tpl => !blacklist.Contains(tpl)).ToHashSet();
                return new ItemBuyData { Category = new HashSet<MongoId>(), IdList = idList };

            default:
                logger.LogWarning("[RZCustomEconomy] Buyback: {Id}: unknown mode '{Mode}' -- disabling.", traderId, rule.Mode);
                return new ItemBuyData { Category = new HashSet<MongoId>(), IdList = new HashSet<MongoId>() };
        }
    }
}
