using IdleQuest.Application.DTOs;
using IdleQuest.Application.Interfaces.Repositories;
using IdleQuest.Application.Interfaces.Services;
using IdleQuest.Domain.Aggregates;

namespace IdleQuest.Application.Services;

public sealed class StoryService : IStoryService
{
    private readonly IPlayerRepository _players;
    private readonly ICacheService _cache;

    public StoryService(IPlayerRepository players, ICacheService cache)
    {
        _players = players;
        _cache = cache;
    }

    public async Task<StoryStateDto?> GetStateAsync(
        Guid playerId, CancellationToken ct = default)
    {
        var player = await _players.GetByIdAsync(playerId, ct);
        return player is null ? null : Map(player);
    }

    public async Task<StoryActionResultDto?> MarkIntroSeenAsync(
        Guid playerId, CancellationToken ct = default)
    {
        var player = await _players.GetByIdAsync(playerId, ct)
                     ?? throw new Domain.DomainException("Player not found.");
        player.MarkStoryIntroSeen();
        return await PersistAndMap(player, "Opening story recorded.", ct);
    }

    public async Task<StoryActionResultDto?> OpenChapterAsync(
        Guid playerId, string chapterId, CancellationToken ct = default)
    {
        var player = await _players.GetByIdAsync(playerId, ct)
                     ?? throw new Domain.DomainException("Player not found.");
        player.OpenStoryChapter(chapterId);
        return await PersistAndMap(player, "Chapter opened.", ct);
    }

    private async Task<StoryActionResultDto> PersistAndMap(
        Player player, string message, CancellationToken ct)
    {
        await _players.UpdateAsync(player, ct);
        await _cache.RemoveAsync($"player:{player.Id}", ct);
        return new StoryActionResultDto(Map(player), message);
    }

    private static StoryStateDto Map(Player player) =>
        new(
            player.IsStoryIntroSeen(),
            player.GetStoryChapters().Select(chapter =>
                new StoryChapterDto(
                    chapter.Id,
                    chapter.Number,
                    chapter.Title,
                    chapter.Subtitle,
                    chapter.Location,
                    chapter.Emoji,
                    chapter.RequiredLevel,
                    chapter.BossName,
                    chapter.CompanionId,
                    chapter.Unlocked,
                    chapter.Opened,
                    chapter.Completed,
                    chapter.Introduction,
                    chapter.Ending,
                    chapter.BossIntro,
                    chapter.CompanionBackstory,
                    chapter.EnemyLore)).ToList());
}
