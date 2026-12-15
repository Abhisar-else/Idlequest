using IdleQuest.Application.DTOs;

namespace IdleQuest.Application.Interfaces.Services;

public interface IProgressionService
{
    Task<ProgressionStateDto?> GetStateAsync(Guid playerId, CancellationToken ct = default);
    Task<ProgressionActionResultDto?> CraftAsync(
        Guid playerId, string recipeId, CancellationToken ct = default);
    Task<ProgressionActionResultDto?> UpgradeAsync(
        Guid playerId, Guid itemId, CancellationToken ct = default);
    Task<ProgressionActionResultDto?> SalvageAsync(
        Guid playerId, Guid itemId, int quantity = 1, CancellationToken ct = default);
    Task<ProgressionActionResultDto?> FeedCompanionAsync(
        Guid playerId, string companionId, string materialId, int quantity, CancellationToken ct = default);
    Task<ProgressionActionResultDto?> SetCompanionActiveAsync(
        Guid playerId, string companionId, bool active, CancellationToken ct = default);
    Task<ProgressionActionResultDto?> EnchantAsync(
        Guid playerId, Guid itemId, string enchantmentId, CancellationToken ct = default);
}
