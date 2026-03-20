// RemzDNB - 2026

using RZEssentials._Shared;

namespace RZEssentials.Quests;

public record QuestsMainConfig : IConfig
{
    public static string ConfigFolderName => "quests/";
    public static string FileName => ConfigFolderName + "questsMainConfig.json";

    public bool DisableAllQuests { get; set; } = false;
}

/*
public class QuestChainConfig
{
    public string TraderId { get; set; } = "";
    public List<string> QuestIds { get; set; } = new();

    [System.Text.Json.Serialization.JsonIgnore]
    public string BucketName { get; set; } = "";  // "RZChain_{traderId}"

    [System.Text.Json.Serialization.JsonIgnore]
    public string IndexKey { get; set; } = "";    // "rzchain_{traderId}"
}

public class QuestsConfig
{
    public const string FileName = "questsConfig.json";

    /// <summary>Master switch — désactive tout le système de quêtes si false.</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>
    /// Liste des chaînes de quêtes. Une chaîne par trader.
    /// Chaque chaîne s'affiche indépendamment chez son trader, et boucle à l'infini.
    /// </summary>
    public List<QuestChainConfig> Chains { get; set; } = new();
}*/

