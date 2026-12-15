namespace IdleQuest.Application.DTOs;

public sealed record InventoryItemDto(
    Guid Id,
    string Name,
    string Slot,
    string Rarity,
    int Bonus,
    int UpgradeLevel,
    string Emoji,
    string? Enchantment = null,
    string? EnchantmentEffect = null,
    string? DisplayName = null,
    int Quantity = 1,
    string? ItemTypeId = null);

public sealed record EquippedDto(InventoryItemDto? Weapon, InventoryItemDto? Armor);

public sealed record WeaponFusionRequest(IReadOnlyList<Guid> ItemIds = null!, string? PreviewToken = null);

public sealed record WeaponFusionPreviewDto(
    IReadOnlyList<Guid> ItemIds,
    string ResultName,
    string ResultRarity,
    int ResultBonus,
    string Emoji,
    long GoldCost,
    int RequiredCount,
    IReadOnlyDictionary<string, int> Materials,
    string PreviewToken,
    IReadOnlyList<WeaponFusionOutputDto>? Outputs = null);

public sealed record WeaponFusionOutputDto(
    string ResultName,
    string ResultRarity,
    int ResultBonus,
    string Emoji,
    int Quantity);

public sealed record WeaponFusionResultDto(
    InventoryItemDto Result,
    PlayerSummaryDto Player,
    long GoldCost,
    IReadOnlyList<InventoryItemDto>? Results = null);
