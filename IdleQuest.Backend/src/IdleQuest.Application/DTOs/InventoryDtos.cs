namespace IdleQuest.Application.DTOs;

public sealed record InventoryItemDto(
    Guid Id,
    string Name,
    string Slot,
    string Rarity,
    int Bonus,
    string Emoji,
    string? Enchantment = null,
    string? EnchantmentEffect = null,
    string? DisplayName = null);

public sealed record EquippedDto(InventoryItemDto? Weapon, InventoryItemDto? Armor);

public sealed record WeaponFusionRequest(IReadOnlyList<Guid> ItemIds = null!);

public sealed record WeaponFusionPreviewDto(
    IReadOnlyList<Guid> ItemIds,
    string ResultName,
    string ResultRarity,
    int ResultBonus,
    string Emoji,
    long GoldCost,
    int RequiredCount,
    IReadOnlyDictionary<string, int> Materials);

public sealed record WeaponFusionResultDto(
    InventoryItemDto Result,
    PlayerSummaryDto Player,
    long GoldCost);
