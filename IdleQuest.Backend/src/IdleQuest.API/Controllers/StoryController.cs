using IdleQuest.API.Auth;
using IdleQuest.Application.Interfaces.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace IdleQuest.API.Controllers;

[Authorize]
[ApiController]
[Route("api/story")]
public sealed class StoryController : ControllerBase
{
    private readonly IStoryService _story;

    public StoryController(IStoryService story) => _story = story;

    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken ct)
    {
        var state = await _story.GetStateAsync(User.GetPlayerId(), ct);
        return state is null ? NotFound() : Ok(state);
    }

    [HttpPost("intro-seen")]
    public async Task<IActionResult> MarkIntroSeen(CancellationToken ct)
    {
        var result = await _story.MarkIntroSeenAsync(User.GetPlayerId(), ct);
        return result is null ? NotFound() : Ok(result);
    }

    [HttpPost("chapters/{chapterId}/open")]
    public async Task<IActionResult> OpenChapter(string chapterId, CancellationToken ct)
    {
        var result = await _story.OpenChapterAsync(User.GetPlayerId(), chapterId, ct);
        return result is null ? NotFound() : Ok(result);
    }
}
