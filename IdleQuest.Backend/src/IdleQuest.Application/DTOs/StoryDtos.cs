namespace IdleQuest.Application.DTOs;

public sealed record StoryChapterDto(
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

public sealed record StoryStateDto(
    bool IntroSeen,
    IReadOnlyList<StoryChapterDto> Chapters);

public sealed record StoryActionResultDto(
    StoryStateDto State,
    string Message);
