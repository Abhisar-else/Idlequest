using IdleQuest.Application.DTOs;
using IdleQuest.Application.Interfaces.Repositories;
using IdleQuest.Application.Interfaces.Services;
using IdleQuest.Domain;
using IdleQuest.Domain.Aggregates;
using IdleQuest.Domain.Progression;

namespace IdleQuest.Application.Services;

public sealed class ProgressionService : IProgressionService
{
    private readonly IPlayerRepository _players;
    private readonly ICacheService _cache;
    private readonly IQuestRepository _quests;

    public ProgressionService(IPlayerRepository players, ICacheService cache, IQuestRepository quests)
    {
        _players = players;
        _cache = cache;
        _quests = quests;
    }

    public async Task<ProgressionStateDto?> GetStateAsync(
        Guid playerId, CancellationToken ct = default)
    {
        var player = await _players.GetByIdAsync(playerId, ct);
        return player is null ? null : Map(player);
    }

    public async Task<ProgressionActionResultDto?> CraftAsync(
        Guid playerId, string recipeId, CancellationToken ct = default)
    {
        var recipe = ProgressionCatalog.FindRecipe(recipeId)
                     ?? throw new DomainException("Unknown crafting recipe.");
        var player = await _players.GetByIdAsync(playerId, ct)
                     ?? throw new DomainException("Player not found.");
        player.Craft(recipe);
        await AdvanceCraftQuests(player, recipe.Id, ct);
        return await PersistAndMap(player, $"{recipe.Name} crafted.", ct);
    }

    private async Task AdvanceCraftQuests(Player player, string recipeId, CancellationToken ct)
    {
        foreach (var state in player.ActiveQuests.Where(quest => !quest.Completed))
        {
            var quest = await _quests.GetByIdAsync(state.QuestId, ct);
            var objective = quest?.Objectives.FirstOrDefault();
            if (objective is null || objective.Id != $"craft:{recipeId}") continue;

            state.Progress = Math.Min(objective.TargetAmount, state.Progress + 1);
            if (state.Progress >= objective.TargetAmount)
                state.Completed = true;
        }
    }

    public async Task<ProgressionActionResultDto?> UpgradeAsync(
        Guid playerId, Guid itemId, CancellationToken ct = default)
    {
        var player = await _players.GetByIdAsync(playerId, ct)
                     ?? throw new DomainException("Player not found.");
        var item = player.FindInventory(itemId) ?? throw new DomainException("Item not found.");
        player.UpgradeItem(itemId);
        return await PersistAndMap(player, $"{item.Name} upgraded.", ct);
    }

    public async Task<ProgressionActionResultDto?> SalvageAsync(
        Guid playerId, Guid itemId, int quantity = 1, CancellationToken ct = default)
    {
        var player = await _players.GetByIdAsync(playerId, ct)
                     ?? throw new DomainException("Player not found.");
        var item = player.FindInventory(itemId) ?? throw new DomainException("Item not found.");
        var materials = player.SalvageItem(itemId, quantity);
        var material = materials.Single();
        var materialName = ProgressionCatalog.FindMaterial(material.Key)?.Name ?? "materials";
        return await PersistAndMap(
            player, $"{item.Name} salvaged into {material.Value} {materialName}.", ct);
    }

    public async Task<ProgressionActionResultDto?> FeedCompanionAsync(
        Guid playerId, string companionId, string materialId, int quantity, CancellationToken ct = default)
    {
        var player = await _players.GetByIdAsync(playerId, ct)
                     ?? throw new DomainException("Player not found.");
        player.FeedCompanion(companionId, materialId, quantity);
        var companion = ProgressionCatalog.FindCompanion(companionId)
                        ?? throw new DomainException("Unknown companion.");
        return await PersistAndMap(player, $"{companion.Name} gained experience.", ct);
    }

    public async Task<ProgressionActionResultDto?> SetCompanionActiveAsync(
        Guid playerId, string companionId, bool active, CancellationToken ct = default)
    {
        var player = await _players.GetByIdAsync(playerId, ct)
                     ?? throw new DomainException("Player not found.");
        player.SetCompanionActive(companionId, active);
        var companion = ProgressionCatalog.FindCompanion(companionId)
                        ?? throw new DomainException("Unknown companion.");
        return await PersistAndMap(
            player, $"{companion.Name} {(active ? "activated" : "rested")}.", ct);
    }

    public async Task<ProgressionActionResultDto?> EnchantAsync(
        Guid playerId, Guid itemId, string enchantmentId, CancellationToken ct = default)
    {
        var player = await _players.GetByIdAsync(playerId, ct)
                     ?? throw new DomainException("Player not found.");
        var item = player.FindInventory(itemId) ?? throw new DomainException("Item not found.");
        var enchantment = ProgressionCatalog.FindEnchantment(enchantmentId)
                          ?? throw new DomainException("Unknown enchantment.");
        player.EnchantWeapon(itemId, enchantmentId);
        return await PersistAndMap(
            player, $"{item.Name} enchanted with {enchantment.Name}.", ct);
    }

    private async Task<ProgressionActionResultDto> PersistAndMap(
        Player player, string message, CancellationToken ct)
    {
        await _players.UpdateAsync(player, ct);
        await _cache.RemoveAsync($"player:{player.Id}", ct);
        return new ProgressionActionResultDto(Map(player), message);
    }

    private static ProgressionStateDto Map(Player player) =>
        new(
            ProgressionCatalog.Materials.Select(material =>
                new MaterialDto(material.Id, material.Name, material.Emoji, player.MaterialQuantity(material.Id))).ToList(),
            player.GetCompanions().Select(companion =>
                new CompanionStateDto(
                    companion.Id,
                    companion.Name,
                    companion.Emoji,
                    companion.Level,
                    companion.Experience,
                    companion.ExperienceToNext,
                    companion.Unlocked,
                    companion.Active,
                    companion.Ability)).ToList(),
            ProgressionCatalog.Recipes.Select(recipe =>
                new CraftRecipeDto(
                    recipe.Id,
                    recipe.Name,
                    recipe.Emoji,
                    recipe.Slot.ToString(),
                    recipe.Rarity.ToString(),
                    recipe.Bonus,
                    recipe.GoldCost,
                    recipe.Materials)).ToList(),
            ProgressionCatalog.Dungeons.Select(dungeon =>
            {
                var companion = ProgressionCatalog.FindCompanion(dungeon.CompanionId)!;
                var displayLevel = Math.Max(player.Level, dungeon.RequiredLevel);
                var bossStats = CombatRules.ScaleBossForClass(
                    dungeon.BossHp, dungeon.BossAttack, displayLevel, player.Class);
                return new DungeonDto(
                    dungeon.Id,
                    dungeon.Name,
                    dungeon.Emoji,
                    dungeon.RequiredLevel,
                    dungeon.RecommendedLevelRange,
                    dungeon.DifficultyDescription,
                    dungeon.ZoneId,
                    dungeon.BossName,
                    dungeon.BossEmoji,
                    bossStats.MaxHp,
                    bossStats.Attack,
                    dungeon.XpReward,
                    dungeon.GoldReward,
                    companion.Id,
                    companion.Name,
                    player.BossVictoryCount(dungeon.Id),
                    player.CanEnterStoryDungeon(dungeon.Id),
                    ProgressionCatalog.DungeonWaveCount(dungeon.Id));
            }).ToList(),
            ProgressionCatalog.Enchantments.Select(enchantment =>
                new EnchantmentDto(
                    enchantment.Id,
                    enchantment.Name,
                    enchantment.Suffix,
                    enchantment.Emoji,
                    enchantment.Effect,
                    enchantment.EssenceId,
                    ProgressionCatalog.FindMaterial(enchantment.EssenceId)?.Name ?? "Essence",
                    enchantment.EssenceQuantity,
                    enchantment.GoldCost)).ToList(),
            player.GetCollectionSets().Select(set =>
                new CollectionSetDto(
                    set.Id,
                    set.Name,
                    set.Lore,
                    set.OwnedCount,
                    set.RequiredCount,
                    set.ActiveAttackBonus,
                    set.ActiveDefenseBonus,
                    set.ActiveCritChanceBonus,
                    set.MissingItems)).ToList(),
            player.Gold,
            player.Level);
}
