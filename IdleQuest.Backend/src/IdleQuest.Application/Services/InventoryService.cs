using IdleQuest.Application.DTOs;
using IdleQuest.Application.Interfaces.Repositories;
using IdleQuest.Application.Interfaces.Services;
using IdleQuest.Application.Mapping;
using IdleQuest.Domain;
using IdleQuest.Domain.Aggregates;
using IdleQuest.Domain.Enums;
using IdleQuest.Domain.Progression;
using IdleQuest.Domain.Supporting;
using System.Security.Cryptography;
using System.Text;

namespace IdleQuest.Application.Services;

public sealed class InventoryService : IInventoryService
{
    private readonly IPlayerRepository _players;
    private readonly IZoneRepository _zones;
    private readonly ICacheService _cache;

    public InventoryService(IPlayerRepository players, IZoneRepository zones, ICacheService cache)
    {
        _players = players;
        _zones   = zones;
        _cache   = cache;
    }

    public async Task<(IReadOnlyList<InventoryItemDto> Items, EquippedDto Equipped)?> GetInventoryAsync(
        Guid playerId, CancellationToken ct = default)
    {
        var p = await _players.GetByIdAsync(playerId, ct);
        if (p is null) return null;

        var items = p.Inventory.Select(item => MapInv(p, item)).ToList();
        InventoryItemDto? w = null, a = null;
        foreach (var i in p.Inventory)
        {
            if (i.Id == p.Equipment.WeaponId) w = MapInv(p, i);
            if (i.Id == p.Equipment.ArmorId)  a = MapInv(p, i);
        }

        return (items, new EquippedDto(w, a));
    }

    public async Task<PlayerSummaryDto?> EquipAsync(Guid playerId, Guid itemId, CancellationToken ct = default)
    {
        var p = await _players.GetByIdAsync(playerId, ct) ?? throw new DomainException("Player not found.");
        p.Equip(itemId);
        await _players.UpdateAsync(p, ct);
        await _cache.RemoveAsync($"player:{playerId}", ct);
        var z = await _zones.GetByIdAsync(p.CurrentZoneId, ct);
        return PlayerMapper.ToSummary(p, z?.Name);
    }

    public async Task<PlayerSummaryDto?> UnequipAsync(Guid playerId, ItemSlot slot, CancellationToken ct = default)
    {
        var p = await _players.GetByIdAsync(playerId, ct) ?? throw new DomainException("Player not found.");
        p.Unequip(slot);
        await _players.UpdateAsync(p, ct);
        await _cache.RemoveAsync($"player:{playerId}", ct);
        var z = await _zones.GetByIdAsync(p.CurrentZoneId, ct);
        return PlayerMapper.ToSummary(p, z?.Name);
    }

    public async Task<(PlayerSummaryDto? Player, long GoldGained)?> SellAsync(
        Guid playerId, Guid itemId, int quantity = 1, CancellationToken ct = default)
    {
        var p = await _players.GetByIdAsync(playerId, ct) ?? throw new DomainException("Player not found.");
        var gold = p.SellItem(itemId, quantity);
        await _players.UpdateAsync(p, ct);
        await _cache.RemoveAsync($"player:{playerId}", ct);
        var z = await _zones.GetByIdAsync(p.CurrentZoneId, ct);
        return (PlayerMapper.ToSummary(p, z?.Name), gold);
    }

    public async Task<PlayerSummaryDto?> DropAsync(
        Guid playerId, Guid itemId, int quantity = 1, CancellationToken ct = default)
    {
        var p = await _players.GetByIdAsync(playerId, ct) ?? throw new DomainException("Player not found.");
        p.DropItem(itemId, quantity);
        await _players.UpdateAsync(p, ct);
        await _cache.RemoveAsync($"player:{playerId}", ct);
        var z = await _zones.GetByIdAsync(p.CurrentZoneId, ct);
        return PlayerMapper.ToSummary(p, z?.Name);
    }

    /// <summary>
    /// Uses a consumable item. Health Potion restores HP proportional to its MaxHp stat bonus.
    /// The item is removed from inventory after use.
    /// </summary>
    public async Task<PlayerSummaryDto?> UseAsync(Guid playerId, Guid itemId, CancellationToken ct = default)
    {
        var p = await _players.GetByIdAsync(playerId, ct) ?? throw new DomainException("Player not found.");
        var item = p.FindInventory(itemId) ?? throw new DomainException("Item not found in inventory.");

        if (item.Slot != ItemSlot.Consumable)
            throw new DomainException("Only consumable items can be used.");

        var eff = p.EffectiveStats();

        // item.Bonus stores (Attack + Defense + MaxHp/10) from GrantRealLoot / BuyAsync.
        // Health Potion: StatBonus = (MaxHp:30, Atk:0, Def:0) → Bonus = 0+0+30/10 = 3
        // Restore HP using the raw bonus * 10 as a proxy for the original MaxHp stat,
        // clamped to the player's effective max HP.
        var healAmount = Math.Max(20, item.Bonus * 10);
        p.CurrentHp = Math.Min(eff.MaxHp, p.CurrentHp + healAmount);

        // Remove the consumed item from inventory
        p.DropItem(itemId, 1);

        await _players.UpdateAsync(p, ct);
        await _cache.RemoveAsync($"player:{playerId}", ct);

        var z = await _zones.GetByIdAsync(p.CurrentZoneId, ct);
        return PlayerMapper.ToSummary(p, z?.Name);
    }

    public async Task<WeaponFusionPreviewDto?> PreviewWeaponFusionAsync(
        Guid playerId, IReadOnlyList<Guid> itemIds, CancellationToken ct = default)
    {
        var p = await _players.GetByIdAsync(playerId, ct) ?? throw new DomainException("Player not found.");
        itemIds ??= Array.Empty<Guid>();
        var plan = p.PreviewWeaponFusion(itemIds);
        var previewToken = CreateFusionPreviewToken(p, itemIds);
        return new WeaponFusionPreviewDto(
            itemIds.ToList(),
            plan.ResultName,
            plan.ResultRarity.ToString(),
            plan.ResultBonus,
            plan.Emoji,
            plan.GoldCost,
            plan.RequiredCount,
            plan.Materials,
            previewToken,
            (plan.Outputs ?? Array.Empty<WeaponFusionOutputPlan>())
                .Select(output => new WeaponFusionOutputDto(
                    output.ResultName,
                    output.ResultRarity.ToString(),
                    output.ResultBonus,
                    output.Emoji,
                    output.Quantity))
                .ToList());
    }

    public async Task<WeaponFusionResultDto?> FuseWeaponsAsync(
        Guid playerId, IReadOnlyList<Guid> itemIds, string? previewToken, CancellationToken ct = default)
    {
        var p = await _players.GetByIdAsync(playerId, ct) ?? throw new DomainException("Player not found.");
        itemIds ??= Array.Empty<Guid>();
        var computedPreviewToken = CreateFusionPreviewToken(p, itemIds);
        if (!string.Equals(computedPreviewToken, previewToken, StringComparison.Ordinal))
            throw new DomainException("Fusion preview is stale. Review the selected weapons again.");
        var (results, plan) = p.FuseWeaponsBatch(itemIds);
        await _players.UpdateAsync(p, ct);
        await _cache.RemoveAsync($"player:{playerId}", ct);
        var z = await _zones.GetByIdAsync(p.CurrentZoneId, ct);
        return new WeaponFusionResultDto(
            MapInv(p, results[0]),
            PlayerMapper.ToSummary(p, z?.Name),
            plan.GoldCost,
            results.Select(result => MapInv(p, result)).ToList());
    }

    private static InventoryItemDto MapInv(Player p, InventoryEntry i)
    {
        var enchantmentId = p.GetEnchantment(i.Id);
        var enchantment = enchantmentId is null
            ? null
            : ProgressionCatalog.FindEnchantment(enchantmentId);
        return new InventoryItemDto(
            i.Id,
            i.Name,
            i.Slot.ToString(),
            i.Rarity.ToString(),
            i.Bonus,
            p.ItemUpgradeLevel(i.Id),
            i.Emoji,
            enchantment?.Name,
            enchantment?.Effect,
            enchantment is null ? i.Name : $"{i.Name} {enchantment.Suffix}",
            i.Quantity,
            i.ItemTypeId);
    }

    private static string CreateFusionPreviewToken(Player player, IEnumerable<Guid> itemIds)
    {
        var selected = itemIds.GroupBy(id => id).OrderBy(group => group.Key)
            .Select(group => player.FindInventory(group.Key))
            .Where(item => item is not null)
            .Select(item => $"{item!.Id:N}|{item.ItemTypeId}|{item.Name}|{item.Slot}|{item.Rarity}|{item.Bonus}|{item.Emoji}|{item.Quantity}|{player.ItemUpgradeLevel(item.Id)}|{player.GetEnchantment(item.Id)}|{item.Id == player.Equipment.WeaponId}");
        var counts = itemIds.GroupBy(id => id).OrderBy(group => group.Key).Select(group => group.Count());
        var payload = string.Join("\n", selected.Zip(counts, (item, count) => $"{item}|selected:{count}"));
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(payload));
        return Convert.ToHexString(hash);
    }
}
