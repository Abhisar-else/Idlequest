using IdleQuest.Domain.Enums;

namespace IdleQuest.Domain.Supporting;

public sealed class InventoryEntry
{
    public Guid Id { get; set; }
    public string ItemTypeId { get; set; } = "";
    public string Name { get; set; } = "";
    public ItemSlot Slot { get; set; }
    public ItemRarity Rarity { get; set; }
    public int Bonus { get; set; }
    public string Emoji { get; set; } = "?";
    public int Quantity { get; set; } = 1;
}

public sealed class EquipmentState
{
    public Guid? WeaponId { get; set; }
    public Guid? ArmorId { get; set; }
}

public sealed class PlayerQuestState
{
    public Guid QuestId { get; set; }
    public int Progress { get; set; }
    public bool Completed { get; set; }
}

public sealed class SkillEntry
{
    public string Id { get; set; } = "";
    public int Rank { get; set; }
}

public sealed class CombatLogLine
{
    public DateTime At { get; set; }
    public string Message { get; set; } = "";
    public string Severity { get; set; } = "info";
}

public sealed record WeaponFusionOutputPlan(
    string ResultName,
    ItemRarity ResultRarity,
    string Emoji,
    int ResultBonus,
    int Quantity);

public sealed record WeaponFusionPlan(
    ItemRarity ResultRarity,
    string ResultName,
    string Emoji,
    int ResultBonus,
    long GoldCost,
    int RequiredCount,
    IReadOnlyDictionary<string, int> Materials,
    IReadOnlyList<WeaponFusionOutputPlan>? Outputs = null);

public sealed record MaterialEntry(string Id, string Name, string Emoji, int Quantity);

public sealed record CompanionState(
    string Id,
    string Name,
    string Emoji,
    int Level,
    int Experience,
    int ExperienceToNext,
    bool Unlocked,
    bool Active,
    string Ability);

public sealed record CraftRecipe(
    string Id,
    string Name,
    string Emoji,
    ItemSlot Slot,
    ItemRarity Rarity,
    int Bonus,
    long GoldCost,
    IReadOnlyDictionary<string, int> Materials);

public sealed record DungeonDefinition(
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
    string MaterialId,
    int MaterialQuantity);

public sealed record EnchantmentDefinition(
    string Id,
    string Name,
    string Suffix,
    string Emoji,
    string Effect,
    string EssenceId,
    int EssenceQuantity,
    long GoldCost);

public sealed record WeaponSetDefinition(
    string Id,
    string Name,
    string Lore,
    IReadOnlyList<string> ItemNames,
    int TwoPieceAttack,
    int ThreePieceAttack,
    int ThreePieceDefense,
    float ThreePieceCritChance);

public sealed record CollectionSetState(
    string Id,
    string Name,
    string Lore,
    int OwnedCount,
    int RequiredCount,
    int ActiveAttackBonus,
    int ActiveDefenseBonus,
    float ActiveCritChanceBonus,
    IReadOnlyList<string> MissingItems);

public sealed record StoryChapterDefinition(
    string Id,
    string Number,
    string Title,
    string Subtitle,
    string Location,
    string Emoji,
    int RequiredLevel,
    string? DungeonId,
    string BossName,
    string CompanionId,
    string Introduction,
    string Ending,
    string BossIntro,
    string CompanionBackstory,
    string EnemyLore);

public sealed record StoryChapterState(
    string Id,
    string Number,
    string Title,
    string Subtitle,
    string Location,
    string Emoji,
    int RequiredLevel,
    string BossName,
    string CompanionId,
    bool Unlocked,
    bool Opened,
    bool Completed,
    string Introduction,
    string Ending,
    string BossIntro,
    string CompanionBackstory,
    string EnemyLore);
