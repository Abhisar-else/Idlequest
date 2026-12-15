namespace IdleQuest.Application.DTOs;

public sealed record MaterialDto(string Id, string Name, string Emoji, int Quantity);

public sealed record CraftRecipeDto(
    string Id,
    string Name,
    string Emoji,
    string Slot,
    string Rarity,
    int Bonus,
    long GoldCost,
    IReadOnlyDictionary<string, int> Materials);

public sealed record DungeonDto(
    string Id,
    string Name,
    string Emoji,
    int RequiredLevel,
    string RecommendedLevelRange,
    string DifficultyDescription,
    int ZoneId,
    string BossName,
    string BossEmoji,
    int BossHp,
    int BossAttack,
    long XpReward,
    long GoldReward,
    string CompanionId,
    string CompanionName,
    int Victories,
    bool Unlocked,
    int WaveCount = 0);

public sealed record ProgressionStateDto(
    IReadOnlyList<MaterialDto> Materials,
    IReadOnlyList<CompanionStateDto> Companions,
    IReadOnlyList<CraftRecipeDto> Recipes,
    IReadOnlyList<DungeonDto> Dungeons,
    IReadOnlyList<EnchantmentDto> Enchantments,
    IReadOnlyList<CollectionSetDto> CollectionSets,
    long Gold,
    int Level);

public sealed record CompanionStateDto(
    string Id,
    string Name,
    string Emoji,
    int Level,
    int Experience,
    int ExperienceToNext,
    bool Unlocked,
    bool Active,
    string Ability);

public sealed record FeedCompanionRequest(string CompanionId, string MaterialId, int Quantity);

public sealed record CompanionActiveRequest(string CompanionId, bool Active);

public sealed record ItemActionRequest(Guid ItemId, int Quantity = 1);

public sealed record CraftRequest(string RecipeId);

public sealed record EnchantRequest(Guid ItemId, string EnchantmentId);

public sealed record EnchantmentDto(
    string Id,
    string Name,
    string Suffix,
    string Emoji,
    string Effect,
    string EssenceId,
    string EssenceName,
    int EssenceQuantity,
    long GoldCost);

public sealed record CollectionSetDto(
    string Id,
    string Name,
    string Lore,
    int OwnedCount,
    int RequiredCount,
    int ActiveAttackBonus,
    int ActiveDefenseBonus,
    float ActiveCritChanceBonus,
    IReadOnlyList<string> MissingItems);

public sealed record ProgressionActionResultDto(
    ProgressionStateDto State,
    string Message);
