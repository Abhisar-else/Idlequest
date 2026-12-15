using IdleQuest.Application.DTOs;

namespace IdleQuest.Application.Interfaces.Services;

public interface IStoryService
{
    Task<StoryStateDto?> GetStateAsync(Guid playerId, CancellationToken ct = default);
    Task<StoryActionResultDto?> MarkIntroSeenAsync(Guid playerId, CancellationToken ct = default);
    Task<StoryActionResultDto?> OpenChapterAsync(
        Guid playerId, string chapterId, CancellationToken ct = default);
}
