using IdleQuest.API.Auth;
using IdleQuest.Application.DTOs;
using IdleQuest.Application.Interfaces.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace IdleQuest.API.Controllers;

[Authorize]
[ApiController]
[Route("api/progression")]
public sealed class ProgressionController : ControllerBase
{
    private readonly IProgressionService _progression;

    public ProgressionController(IProgressionService progression) => _progression = progression;

    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken ct)
    {
        var state = await _progression.GetStateAsync(User.GetPlayerId(), ct);
        return state is null ? NotFound() : Ok(state);
    }

    [HttpPost("craft")]
    public async Task<IActionResult> Craft([FromBody] CraftRequest request, CancellationToken ct)
    {
        var result = await _progression.CraftAsync(
            User.GetPlayerId(), request?.RecipeId ?? "", ct);
        return result is null ? NotFound() : Ok(result);
    }

    [HttpPost("upgrade")]
    public async Task<IActionResult> Upgrade([FromBody] ItemActionRequest request, CancellationToken ct)
    {
        var result = await _progression.UpgradeAsync(User.GetPlayerId(), request.ItemId, ct);
        return result is null ? NotFound() : Ok(result);
    }

    [HttpPost("salvage")]
    public async Task<IActionResult> Salvage([FromBody] ItemActionRequest request, CancellationToken ct)
    {
        var result = await _progression.SalvageAsync(User.GetPlayerId(), request.ItemId, request.Quantity, ct);
        return result is null ? NotFound() : Ok(result);
    }

    [HttpPost("companions/feed")]
    public async Task<IActionResult> Feed(
        [FromBody] FeedCompanionRequest request, CancellationToken ct)
    {
        var result = await _progression.FeedCompanionAsync(
            User.GetPlayerId(),
            request?.CompanionId ?? "",
            request?.MaterialId ?? "",
            request?.Quantity ?? 0,
            ct);
        return result is null ? NotFound() : Ok(result);
    }

    [HttpPost("companions/active")]
    public async Task<IActionResult> SetActive(
        [FromBody] CompanionActiveRequest request, CancellationToken ct)
    {
        var result = await _progression.SetCompanionActiveAsync(
            User.GetPlayerId(), request?.CompanionId ?? "", request?.Active ?? false, ct);
        return result is null ? NotFound() : Ok(result);
    }

    [HttpPost("enchant")]
    public async Task<IActionResult> Enchant(
        [FromBody] EnchantRequest request, CancellationToken ct)
    {
        var result = await _progression.EnchantAsync(
            User.GetPlayerId(),
            request?.ItemId ?? Guid.Empty,
            request?.EnchantmentId ?? "",
            ct);
        return result is null ? NotFound() : Ok(result);
    }
}
