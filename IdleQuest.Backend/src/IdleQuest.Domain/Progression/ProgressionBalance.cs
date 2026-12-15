using IdleQuest.Domain.Aggregates;

namespace IdleQuest.Domain.Progression;

public readonly record struct EnemyLevelRange(int Minimum, int Maximum);

public static class ProgressionBalance
{
    private const long StartingExperienceRequirement = 420;
    private const double ExperienceGrowthFactor = 1.18;

    public static long TotalExperienceForLevel(int level)
    {
        var safeLevel = Math.Max(1, level);
        var total = 0L;
        for (var currentLevel = 1; currentLevel < safeLevel; currentLevel++)
        {
            var required = ExperienceForNextLevel(currentLevel);
            if (total > long.MaxValue - required) return long.MaxValue;
            total += required;
        }

        return total;
    }

    public static long ExperienceForNextLevel(int currentLevel)
    {
        var level = Math.Max(1, currentLevel);
        var requirement = StartingExperienceRequirement;
        for (var nextLevel = 1; nextLevel < level; nextLevel++)
        {
            var roundedRequirement = Math.Ceiling(requirement * ExperienceGrowthFactor);
            if (!double.IsFinite(roundedRequirement) || roundedRequirement >= long.MaxValue)
                return long.MaxValue;
            requirement = (long)roundedRequirement;
        }

        return requirement;
    }

    public static EnemyLevelRange EnemyRangeForLevel(int playerLevel)
    {
        var level = Math.Max(1, playerLevel);
        return level switch
        {
            <= 3 => new EnemyLevelRange(1, 3),
            <= 6 => new EnemyLevelRange(2, 6),
            <= 10 => new EnemyLevelRange(5, 10),
            <= 15 => new EnemyLevelRange(9, 15),
            <= 20 => new EnemyLevelRange(14, 20),
            _ => new EnemyLevelRange(Math.Max(1, level - 3),
                (int)Math.Min(int.MaxValue, (long)level + 3))
        };
    }

    public static IReadOnlyList<Enemy> EligibleEnemies(
        IReadOnlyList<Enemy> enemies,
        int playerLevel)
    {
        if (enemies.Count == 0) return Array.Empty<Enemy>();

        var range = EnemyRangeForLevel(playerLevel);
        var eligible = enemies
            .Where(enemy => enemy.Level >= range.Minimum && enemy.Level <= range.Maximum)
            .ToList();
        if (eligible.Count > 0) return eligible;

        var level = Math.Max(1, playerLevel);
        var closestDistance = enemies.Min(enemy => Math.Abs((long)enemy.Level - level));
        return enemies
            .Where(enemy => Math.Abs((long)enemy.Level - level) == closestDistance)
            .ToList();
    }

    public static int EncounterLevelForPlayer(int enemyLevel, int playerLevel)
    {
        var level = Math.Max(1, playerLevel);
        var minimum = Math.Max(1, level - 3);
        var maximum = (int)Math.Min(int.MaxValue, (long)level + 3);
        return Math.Clamp(enemyLevel, minimum, maximum);
    }
}
