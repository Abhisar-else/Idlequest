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
    bool Unlocked);

public sealed record ProgressionStateDto(
    IReadOnlyList<MaterialDto> Materials,
    IReadOnlyList<CompanionStateDto> Companions,
    IReadOnlyList<CraftRecipeDto> Recipes,
    IReadOnlyList<DungeonDto> Dungeons,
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

public sealed record ItemActionRequest(Guid ItemId);

public sealed record CraftRequest(string RecipeId);

public sealed record ProgressionActionResultDto(
    ProgressionStateDto State,
    string Message);
