namespace IdleQuest.Application.DTOs;

public sealed record QuestDto(
    Guid Id,
    string Title,
    int RequiredLevel,
    long GoldReward,
    long XpReward,
    IReadOnlyList<string> Objectives,
    string Type = "Quest",
    string ObjectiveId = "",
    int TargetAmount = 1,
    int Progress = 0,
    bool Completed = false);
