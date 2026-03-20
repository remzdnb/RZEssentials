// RemzDNB - 2026

using System.Text.Json;
using Microsoft.Extensions.Logging;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Spt.Config;
using SPTarkov.Server.Core.Servers;
using SPTarkov.Server.Core.Services;
using SPTarkov.Server.Core.Services.Image;
using SPTarkov.Server.Core.Utils;
using RZEssentials._Shared;

namespace RZEssentials.Quests;

// ──────────────────────────────────────────────────────────────────────────────
// QUEST REGISTRAR
// Structure attendue :
//   db/customQuests/<TraderName>/quests.json
//   db/locales/en.json, fr.json, etc.
//   images/*.png|jpg
// ──────────────────────────────────────────────────────────────────────────────

[Injectable(TypePriority = OnLoadOrder.PostSptModLoader + 1)]
public class Patcher_Quests(
    ILogger<Patcher_Quests> logger,
    DatabaseService databaseService,
    ImageRouterService imageRouterService,
    ConfigLoader configLoader,
    ConfigServer configServer,
    JsonUtil jsonUtil
) : IOnLoad
{
    private readonly QuestsMainConfig _questsMainConfig = configLoader.Load<QuestsMainConfig>();

    public Task OnLoad()
    {
        if (_questsMainConfig.DisableAllQuests)
        {
            databaseService.GetQuests().Clear();
            configServer.GetConfig<QuestConfig>().RepeatableQuests.Clear();
        }

        return Task.CompletedTask;
    }
}


// ──────────────────────────────────────────────────────────────────────────────
// QUEST REGISTRAR
// Structure attendue :
//   db/customQuests/<TraderName>/quests.json
//   db/locales/en.json, fr.json, etc.
//   images/*.png|jpg
// ──────────────────────────────────────────────────────────────────────────────
/*
[Injectable(TypePriority = OnLoadOrder.PostSptModLoader + 2)]
public class QuestRegistrar(
    ILogger<QuestRegistrar> logger,
    DatabaseService databaseService,
    ImageRouterService imageRouterService,
    ConfigLoader configLoader,
    JsonUtil jsonUtil
) : IOnLoad
{
    private static readonly JsonSerializerOptions _jsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    private static readonly string _modDir = System.IO.Path.Combine(
        AppContext.BaseDirectory, "user", "mods", "RZFreeTarkov"
    );

    public Task OnLoad()
    {
        return Task.CompletedTask;

        var config = configLoader.Load<QuestsConfig>(QuestsConfig.FileName);
        if (!config.Enabled)
        {
            logger.LogInformation("[RZFreeTarkov] Quest system disabled.");
            return Task.CompletedTask;
        }

        LoadQuests();
        LoadLocales();
        LoadImages();

        return Task.CompletedTask;
    }

    // ── Load quests ────────────────────────────────────────────────────────────
    // Parcourt db/customQuests/<Trader>/quests.json

    private void LoadQuests()
    {
        var baseDir = System.IO.Path.Combine(_modDir, "db", "customQuests");
        if (!Directory.Exists(baseDir))
        {
           // logger.LogWarning("[RZFreeTarkov] No db/customQuests/ directory found, skipping.");
            return;
        }

        var questDb = databaseService.GetQuests();
        var totalLoaded = 0;

        foreach (var traderDir in Directory.GetDirectories(baseDir))
        {
            var traderName = System.IO.Path.GetFileName(traderDir);
            var questFile = System.IO.Path.Combine(traderDir, "quests.json");

            if (!File.Exists(questFile))
            {
                logger.LogWarning("[RZFreeTarkov] No quests.json in {Trader}/, skipping.", traderName);
                continue;
            }

            try
            {
                var json = File.ReadAllText(questFile);
                var questDict = jsonUtil.Deserialize<Dictionary<string, Quest>>(json);
                if (questDict is null)
                    continue;

                foreach (var (id, quest) in questDict)
                {
                    questDb[new MongoId(id)] = quest;
                    totalLoaded++;
                    logger.LogInformation("[RZFreeTarkov] Injected key: '{Key}', quest.Id: '{QuestId}'",
                        new MongoId(id).ToString(), quest.Id.ToString() ?? "NULL");
                }
            }
            catch (Exception ex)
            {
            //    logger.LogError("[RZFreeTarkov] Failed to load {Trader}/quests.json: {Error}", traderName, ex.Message);
            }
        }

        logger.LogInformation("[RZFreeTarkov] {Count} quest(s) loaded.", totalLoaded);
    }

    // ── Load locales ───────────────────────────────────────────────────────────
    // Lit db/locales/<lang>.json — un seul fichier par langue pour toutes les quetes

    private void LoadLocales()
    {
        var localesDir = System.IO.Path.Combine(_modDir, "db", "locales");
        if (!Directory.Exists(localesDir))
        {
           // logger.LogWarning("[RZFreeTarkov] No db/locales/ directory found, skipping locale loading.");
            return;
        }

        var localeFiles = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
        foreach (var file in Directory.GetFiles(localesDir, "*.json"))
        {
            var lang = System.IO.Path.GetFileNameWithoutExtension(file);
            try
            {
                var dict = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(file), _jsonOptions);
                if (dict is not null)
                    localeFiles[lang] = dict;
            }
            catch (Exception ex)
            {
               // logger.LogError("[RZFreeTarkov] Failed to load locale {Lang}.json: {Error}", lang, ex.Message);
            }
        }

        if (localeFiles.Count == 0) return;

        var fallback = localeFiles.TryGetValue("en", out var en) ? en : localeFiles.Values.First();

        foreach (var (lang, lazyLocale) in databaseService.GetLocales().Global)
        {
            var capturedLang = lang;
            lazyLocale.AddTransformer(localeDict =>
            {
                if (localeDict is null) return localeDict;
                var source = localeFiles.TryGetValue(capturedLang, out var found) ? found : fallback;
                foreach (var (key, value) in source)
                    localeDict[key] = value;
                return localeDict;
            });
        }

        //logger.LogInformation("[RZFreeTarkov] Locales loaded for {Count} language(s).", localeFiles.Count);
    }

    // ── Load images ────────────────────────────────────────────────────────────

    private void LoadImages()
    {
        var imagesDir = System.IO.Path.Combine(_modDir, "images");
        if (!Directory.Exists(imagesDir)) return;

        foreach (var file in Directory.GetFiles(imagesDir))
        {
            var ext = System.IO.Path.GetExtension(file).ToLowerInvariant();
            if (ext is not (".png" or ".jpg" or ".jpeg")) continue;

            var name = System.IO.Path.GetFileNameWithoutExtension(file);
            imageRouterService.AddRoute($"/files/quest/icon/{name}", file);
            //logger.LogInformation("[RZFreeTarkov] Registered image: /files/quest/icon/{Name}", name);
        }
    }
}

// ──────────────────────────────────────────────────────────────────────────────
// QUEST CHAIN HOOK
// - GetCompleteProfilePostfix : injecte la premiere quete de chaque chaine
//   en AvailableForStart au login si le profil ne la contient pas encore.
// - QuestCompletePrefix : AVANT que SPT calcule le delta, injecte la quete
//   suivante dans la chaine en AvailableForStart — elle apparait dans le delta
//   nativement cote client sans refresh.
// ──────────────────────────────────────────────────────────────────────────────
/*
[Injectable(TypePriority = OnLoadOrder.PostSptModLoader + 2)]
public class QuestChainHook(
    ILogger<QuestChainHook> logger,
    ConfigLoader configLoader,
    ProfileHelper profileHelper,
    QuestHelper questHelper
) : IOnLoad
{
    internal static ProfileHelper? StaticProfileHelper;
    internal static QuestHelper? StaticQuestHelper;
    internal static ILogger? StaticLogger;
    internal static List<List<string>> Chains = new();

    public Task OnLoad()
    {
        StaticProfileHelper = profileHelper;
        StaticQuestHelper = questHelper;
        StaticLogger = logger;

        var config = configLoader.Load<QuestsConfig>(QuestsConfig.FileName);
        if (config.Enabled)
            Chains = config.Chains;

        var harmony = new Harmony("com.rz.freemode.questchain");
        harmony.PatchAll(typeof(GetCompleteProfilePostfix).Assembly);

        logger.LogInformation("[RZFreeTarkov] Quest chain hook installed ({Count} chain(s)).", Chains.Count);
        return Task.CompletedTask;
    }

    // Trouve la quete suivante dans la chaine (boucle sur la premiere si on est a la fin)
    internal static string? GetNextQuestId(string completedId)
    {
        foreach (var chain in Chains)
        {
            var idx = chain.IndexOf(completedId);
            if (idx < 0) continue;
            var nextIdx = (idx + 1) % chain.Count;
            return chain[nextIdx];
        }
        return null;
    }
}

// Au login, injecte la premiere quete de chaque chaine si pas encore dans le profil.
[HarmonyPatch(typeof(ProfileController), nameof(ProfileController.GetCompleteProfile))]
public static class GetCompleteProfilePostfix
{
    [HarmonyPostfix]
    public static void Postfix(MongoId sessionId)
    {
        var profile = QuestChainHook.StaticProfileHelper?.GetPmcProfile(sessionId);
        if (profile?.Info is null) return;

        foreach (var chain in QuestChainHook.Chains)
        {
            if (chain.Count == 0) continue;
            var startId = new MongoId(chain.First());
            if (profile.Quests.Any(q => q.QId == startId)) continue;

            profile.Quests.Add(new QuestStatus
            {
                QId = startId,
                Status = QuestStatusEnum.AvailableForStart,
                StartTime = 0,
                StatusTimers = new Dictionary<QuestStatusEnum, double>(),
                CompletedConditions = [],
                AvailableAfter = 0,
            });

            QuestChainHook.StaticLogger?.LogInformation(
                "[RZFreeTarkov] Initialized chain start: {Id}", startId);
        }
    }
}

// PREFIX — s'execute AVANT que SPT calcule le questDelta.
// Injecte la quete suivante en AvailableForStart dans le profil
// pour qu'elle apparaisse dans le delta envoye au client.
[HarmonyPatch(typeof(QuestHelper), nameof(QuestHelper.CompleteQuest))]
public static class QuestCompletePrefix
{
    [HarmonyPrefix]
    public static void Prefix(PmcData pmcData, CompleteQuestRequestData request)
    {
        var completedId = request.QuestId.ToString();
        var nextId = QuestChainHook.GetNextQuestId(completedId);
        if (nextId is null) return;

        var mongoId = new MongoId(nextId);
        var existing = pmcData.Quests.FirstOrDefault(q => q.QId == mongoId);

        if (existing is not null)
            QuestChainHook.StaticQuestHelper?.ResetQuestState(
                pmcData, QuestStatusEnum.AvailableForStart, mongoId);
        else
            pmcData.Quests.Add(new QuestStatus
            {
                QId = mongoId,
                Status = QuestStatusEnum.AvailableForStart,
                StartTime = 0,
                StatusTimers = new Dictionary<QuestStatusEnum, double>(),
                CompletedConditions = [],
                AvailableAfter = 0,
            });

        QuestChainHook.StaticLogger?.LogInformation(
            "[RZFreeTarkov] Quest '{Completed}' completed — next quest '{Next}' set to AvailableForStart.",
            completedId, nextId);
    }
}

// Patch GetDeltaQuests pour inclure les quetes dont le statut a change
// (pas seulement les nouvelles quetes).
[HarmonyPatch(typeof(QuestHelper), nameof(QuestHelper.GetDeltaQuests))]
public static class GetDeltaQuestsPostfix
{
    [HarmonyPostfix]
    public static void Postfix(
        IEnumerable<Quest> before,
        IEnumerable<Quest> after,
        ref IEnumerable<Quest> __result)
    {
        var beforeDict = before.ToDictionary(q => q.Id, q => q.SptStatus);
        var statusChanged = after.Where(q =>
            beforeDict.TryGetValue(q.Id, out var oldStatus) && oldStatus != q.SptStatus).ToList();

        foreach (var q in statusChanged)
        {
            var oldStatus = beforeDict[q.Id];
            QuestChainHook.StaticLogger?.LogInformation(
                "[RZFreeTarkov] Status changed: {Id} {Old} -> {New}", q.Id, oldStatus, q.SptStatus);
        }

        __result = __result.Concat(statusChanged);
    }
}


// ──────────────────────────────────────────────────────────────────────────────
// QUEST RESET HOOK
// ──────────────────────────────────────────────────────────────────────────────
/*
[Injectable(TypePriority = OnLoadOrder.PostDBModLoader + 3)]
public class QuestResetHook(
    ILogger<QuestResetHook> logger,
    ConfigLoader configLoader,
    QuestHelper questHelper,
    EventOutputHolder eventOutputHolder
) : IOnLoad
{
    internal static QuestHelper? StaticQuestHelper;
    internal static EventOutputHolder? StaticEventOutputHolder;
    internal static ILogger? StaticLogger;
    internal static HashSet<string> RzQuestIds = new(StringComparer.OrdinalIgnoreCase);

    public Task OnLoad()
    {
        StaticQuestHelper = questHelper;
        StaticEventOutputHolder = eventOutputHolder;
        StaticLogger = logger;

        var config = configLoader.Load<QuestsConfig>(QuestsConfig.FileName);
        if (config.Enabled)
            foreach (var id in config.RepeatableQuestIds)
                if (!string.IsNullOrWhiteSpace(id))
                    RzQuestIds.Add(id);

        var harmony = new Harmony("com.rz.freemode.questreset");
        harmony.PatchAll(typeof(QuestCompletePostfix).Assembly);
        harmony.PatchAll(typeof(QuestCompletePrefix).Assembly);
        harmony.PatchAll(typeof(QuestCompleteDebug).Assembly);

        logger.LogInformation("[RZFreeTarkov] Quest reset hook installed ({Count} repeatable quest(s)).", RzQuestIds.Count);
        return Task.CompletedTask;
    }
}

[HarmonyPatch(typeof(QuestHelper), nameof(QuestHelper.CompleteQuest))]
public static class QuestCompletePostfix
{
    [HarmonyPostfix]
    public static void Postfix(PmcData pmcData, CompleteQuestRequestData request, MongoId sessionID, ItemEventRouterResponse __result)
    {
        var completedId = request.QuestId.ToString();
        if (!QuestResetHook.RzQuestIds.Contains(completedId)) return;

        if (__result.ProfileChanges.TryGetValue(sessionID, out var changes))
        {
            // Retirer la version Success du delta
            changes.Quests.RemoveAll(q => q.Id == request.QuestId);
            changes.QuestsStatus.RemoveAll(q => q.QId == request.QuestId);

            // Ajouter la version AvailableForStart
            var questFromDb = QuestResetHook.StaticQuestHelper?.GetQuestsFromDb()
                .FirstOrDefault(q => q.Id == request.QuestId);
            if (questFromDb is not null)
            {
                questFromDb.SptStatus = QuestStatusEnum.AvailableForStart;
                changes.Quests.Add(questFromDb);
            }
        }
    }
}

[HarmonyPatch(typeof(QuestHelper), nameof(QuestHelper.CompleteQuest))]
public static class QuestCompletePrefix
{
    [HarmonyPrefix]
    public static void Prefix(PmcData pmcData, CompleteQuestRequestData request)
    {
        var completedId = request.QuestId.ToString();

        if (!QuestResetHook.RzQuestIds.Contains(completedId))
            return;

        if (QuestResetHook.StaticQuestHelper is null)
            return;

        QuestResetHook.StaticQuestHelper.ResetQuestState(pmcData, QuestStatusEnum.AvailableForStart, request.QuestId);
        QuestResetHook.StaticLogger?.LogInformation("[RZFreeTarkov] Quest '{Id}' pre-reset to AvailableForStart.", completedId);
    }
}

[HarmonyPatch(typeof(QuestHelper), nameof(QuestHelper.CompleteQuest))]
public static class QuestCompleteDebug
{
    [HarmonyPostfix]
    public static void Postfix(ItemEventRouterResponse __result, MongoId sessionID)
    {
        if (__result.ProfileChanges.TryGetValue(sessionID, out var changes))
        {
            foreach (var q in changes.Quests)
                QuestResetHook.StaticLogger?.LogInformation(
                    "[RZFreeTarkov] questDelta contains: {Id} status={Status}", q.Id, q.SptStatus);
        }
    }
}*/
