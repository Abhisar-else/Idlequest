using IdleQuest.Domain.Aggregates;
using IdleQuest.Domain.Enums;
using IdleQuest.Domain.Progression;
using IdleQuest.Domain.ValueObjects;
using Xunit;
using Xunit.Abstractions;

namespace IdleQuest.Domain.Tests;

public sealed class CombatBalanceSimulationTests
{
    private const int BattlesPerScenario = 10_000;
    private readonly ITestOutputHelper _output;

    public CombatBalanceSimulationTests(ITestOutputHelper output) => _output = output;

    [Fact]
    public void ProgressionCurveMatchesRoundedGrowthMilestonesAndKeepsStartingLevelRequirement()
    {
        Assert.Equal(420, ProgressionBalance.ExperienceForNextLevel(1));
        Assert.Equal(420, ProgressionBalance.TotalExperienceForLevel(2));
        Assert.Equal(3_011, ProgressionBalance.TotalExperienceForLevel(6));
        Assert.Equal(8_048, ProgressionBalance.TotalExperienceForLevel(10));
        Assert.Equal(3_417_325, ProgressionBalance.TotalExperienceForLevel(45));
        Assert.Equal(615_559, ProgressionBalance.ExperienceForNextLevel(45));
    }

    [Fact]
    public void NormalEncountersRunTenThousandSeededBattlesPerClassAndLevelBand()
    {
        var bands = new[]
        {
            new NormalScenario(3, 3, 45, 10),
            new NormalScenario(8, 8, 90, 18),
            new NormalScenario(15, 12, 110, 22),
            new NormalScenario(27, 28, 320, 40),
            new NormalScenario(35, 28, 320, 40),
            new NormalScenario(45, 28, 320, 40)
        };

        foreach (var scenario in bands)
        {
            var classWinRates = new List<double>();
            foreach (var characterClass in Enum.GetValues<CharacterClass>())
            {
                var seed = 20261215 + (int)characterClass * 10_000 + scenario.PlayerLevel;
                var result = Simulate(characterClass, scenario.PlayerLevel, scenario.EnemyLevel,
                    scenario.EnemyHp, scenario.EnemyAttack, BattlesPerScenario, seed, boss: false);
                var repeated = Simulate(characterClass, scenario.PlayerLevel, scenario.EnemyLevel,
                    scenario.EnemyHp, scenario.EnemyAttack, BattlesPerScenario, seed, boss: false);

                Assert.Equal(result, repeated);
                Assert.Equal(BattlesPerScenario, result.Battles);
                Assert.InRange(result.WinRate, 0, 1);
                Assert.True(result.AverageTurns > 0);
                Assert.True(result.AverageDurationSeconds > 0);
                Assert.True(result.XpPerHour > CombatRules.IdleExperiencePerHour(scenario.PlayerLevel));
                Assert.InRange(result.FightsPerLevel, 3, 6);
                Assert.InRange(result.DropRate, 0.40, 0.50);
                classWinRates.Add(result.WinRate);

                _output.WriteLine(
                    $"Normal {characterClass,-7} Lv{scenario.PlayerLevel,2}: win={result.WinRate:P1}, " +
                    $"turns={result.AverageTurns:F2}, duration={result.AverageDurationSeconds:F1}s, " +
                    $"damage={result.AverageDamageReceived:F1}, HP-left={result.AverageHpRemainingOnVictory:F1}, " +
                    $"crit={result.CriticalRate:P1} (expected {result.ExpectedCriticalRate:P1}, " +
                    $"delta {result.CriticalRateDifference:+0.0%;-0.0%;0.0%}), XP/h={result.XpPerHour:F0}, " +
                    $"fights/level={result.FightsPerLevel:F2}, level-min={result.MinutesPerLevel:F2}, " +
                    $"drops={result.DropRate:P1} (expected {result.ExpectedDropRate:P1}), " +
                    $"attempts/win={result.AttemptsPerWin:F2}, gold/h={result.GoldPerHour:F0}");
            }

            var classAverageWinRate = classWinRates.Average();
            Assert.InRange(classAverageWinRate, 0.85, 0.95);
            _output.WriteLine(
                $"Normal Lv{scenario.PlayerLevel,2} class-average win={classAverageWinRate:P1}");
        }
    }

    [Fact]
    public void BossEncountersRunTenThousandSeededBattlesPerClassAndBoss()
    {
        foreach (var boss in ProgressionCatalog.Dungeons)
        {
            var winRates = new List<double>();
            foreach (var characterClass in Enum.GetValues<CharacterClass>())
            {
                var seed = 20300101 + (int)characterClass * 100_000 + boss.RequiredLevel;
                var bossStats = CombatRules.ScaleBossForClass(
                    boss.BossHp, boss.BossAttack, boss.RequiredLevel, characterClass);
                var result = Simulate(characterClass, boss.RequiredLevel, boss.RequiredLevel,
                    bossStats.MaxHp, bossStats.Attack, BattlesPerScenario, seed, boss: true, bossXp: boss.XpReward);
                var repeated = Simulate(characterClass, boss.RequiredLevel, boss.RequiredLevel,
                    bossStats.MaxHp, bossStats.Attack, BattlesPerScenario, seed, boss: true, bossXp: boss.XpReward);
                Assert.Equal(result, repeated);
                Assert.Equal(BattlesPerScenario, result.Battles);
                Assert.InRange(result.WinRate, 0, 1);
                Assert.True(result.WinRate is >= 0.60 and <= 0.85,
                    $"{boss.BossName} at level {boss.RequiredLevel} for {characterClass} has a {result.WinRate:P1} win rate.");
                winRates.Add(result.WinRate);

                _output.WriteLine(
                    $"Boss {boss.BossName,-18} {characterClass,-7} Lv{boss.RequiredLevel,2}: " +
                    $"win={result.WinRate:P1}, turns={result.AverageTurns:F2}, " +
                    $"duration={result.AverageDurationSeconds:F1}s, " +
                    $"damage={result.AverageDamageReceived:F1}, " +
                    $"HP-left={result.AverageHpRemainingOnVictory:F1}, " +
                    $"crit={result.CriticalRate:P1} (expected {result.ExpectedCriticalRate:P1}, " +
                    $"delta {result.CriticalRateDifference:+0.0%;-0.0%;0.0%}), " +
                    $"attempts/win={result.AttemptsPerWin:F2}, " +
                    $"XP/h={result.XpPerHour:F0}, gold/h={result.GoldPerHour:F0}");
            }

            var classAverageWinRate = winRates.Average();
            Assert.InRange(classAverageWinRate, 0.60, 0.80);
            _output.WriteLine($"Boss {boss.BossName,-18} class-average win={classAverageWinRate:P1}");
        }
    }

    [Fact]
    public void LevelOneEncounterBandExcludesTheLevelEightForestTroll()
    {
        var goblin = CreateEnemy("Goblin Scout", 3);
        var troll = CreateEnemy("Forest Troll", 8);

        var eligible = ProgressionBalance.EligibleEnemies([goblin, troll], 1);

        Assert.Equal([goblin], eligible);
        Assert.Equal(3, ProgressionBalance.EncounterLevelForPlayer(goblin.Level, 1));
        Assert.Equal(new NormalEnemyStats(3, 57, 16), CombatRules.ScaleNormalEnemy(45, 10, 3, 1));
        Assert.Equal(new NormalEnemyStats(3, 102, 39), CombatRules.ScaleNormalEnemy(45, 10, 3, 3));
    }

    private static SimulationResult Simulate(
        CharacterClass characterClass,
        int playerLevel,
        int sourceEnemyLevel,
        int baseEnemyHp,
        int baseEnemyAttack,
        int battleCount,
        int seed,
        bool boss,
        long bossXp = 0)
    {
        var player = Player.Create(Guid.NewGuid(), "simulation", "hash", "Simulator", characterClass);
        player.GainExperience(ProgressionBalance.TotalExperienceForLevel(playerLevel));
        var stats = player.EffectiveStats();
        var scaledEnemy = CombatRules.ScaleNormalEnemy(
            baseEnemyHp,
            baseEnemyAttack,
            sourceEnemyLevel,
            playerLevel);
        var enemyLevel = boss ? sourceEnemyLevel : scaledEnemy.Level;
        var enemyHp = boss ? baseEnemyHp : scaledEnemy.MaxHp;
        var enemyAttack = boss ? baseEnemyAttack : scaledEnemy.Attack;
        var random = new Random(seed);

        var wins = 0;
        var totalTurns = 0L;
        var totalCriticalHits = 0L;
        var totalDamageReceived = 0L;
        var totalHpRemainingOnVictory = 0L;
        var totalExperience = 0L;
        var totalGold = 0L;
        var drops = 0;
        var totalSeconds = 0d;
        var attackIntervalSeconds = CombatRules.AutoAttackIntervalMilliseconds(characterClass, stats.Speed) / 1000d;

        for (var battle = 0; battle < battleCount; battle++)
        {
            var currentHp = stats.MaxHp;
            var currentEnemyHp = enemyHp;
            var turns = 0;

            while (currentHp > 0 && currentEnemyHp > 0 && turns < 500)
            {
                var attack = CombatRules.ResolvePlayerAttack(
                    characterClass,
                    stats,
                    null,
                    "Simulation Enemy",
                    random.NextDouble(),
                    random.NextDouble(),
                    random.NextDouble(),
                    random.NextDouble());
                totalCriticalHits += attack.Critical ? 1 : 0;
                currentEnemyHp -= attack.TotalDamage;
                turns++;
                if (currentEnemyHp <= 0) break;

                if (random.NextDouble() < CombatRules.EvasionChance(characterClass, stats.Speed))
                    continue;

                var damage = CombatRules.EnemyDamage(enemyAttack, stats.Defense, random.Next(6),
                    characterClass, stats.MagicPower);
                currentHp = Math.Max(0, currentHp - damage);
                totalDamageReceived += damage;
            }

            totalTurns += turns;
            totalSeconds += turns * attackIntervalSeconds;
            if (currentEnemyHp > 0) continue;

            wins++;
            totalHpRemainingOnVictory += currentHp;
            var xp = boss
                ? bossXp
                : CombatRules.NormalExperienceReward(playerLevel, enemyLevel, random.NextDouble());
            totalExperience += xp;
            totalGold += boss
                ? ProgressionCatalog.Dungeons.First(dungeon => dungeon.RequiredLevel == playerLevel).GoldReward
                : 18 + random.Next(45) + enemyLevel * 2;
            if (!boss && random.NextDouble() < 0.45) drops++;
        }

        var winRate = wins / (double)battleCount;
        var averageTurns = totalTurns / (double)battleCount;
        var averageSeconds = totalSeconds / battleCount;
        var experiencePerHour = totalSeconds == 0 ? 0 : totalExperience / totalSeconds * 3600;
        var goldPerHour = totalSeconds == 0 ? 0 : totalGold / totalSeconds * 3600;
        var averageExperiencePerWin = wins == 0 ? 0 : totalExperience / (double)wins;
        var winsPerLevel = averageExperiencePerWin == 0
            ? double.PositiveInfinity
            : ProgressionBalance.ExperienceForNextLevel(playerLevel) / averageExperiencePerWin;
        var fightsPerLevel = winRate == 0 ? double.PositiveInfinity : winsPerLevel / winRate;
        var minutesPerLevel = fightsPerLevel * averageSeconds / 60;
        var criticalRate = totalTurns == 0 ? 0 : totalCriticalHits / (double)totalTurns;
        var dropRate = wins == 0 ? 0 : drops / (double)wins;
        var expectedCriticalRate = CombatRules.EffectiveCriticalChance(stats.CritChance);
        var expectedDropRate = boss ? 0 : 0.45;
        var attemptsPerWin = winRate == 0 ? double.PositiveInfinity : 1 / winRate;

        return new SimulationResult(battleCount, winRate, averageTurns,
            averageSeconds, totalDamageReceived / (double)battleCount,
            wins == 0 ? 0 : totalHpRemainingOnVictory / (double)wins,
            criticalRate, expectedCriticalRate, criticalRate - expectedCriticalRate,
            experiencePerHour, fightsPerLevel, minutesPerLevel,
            dropRate, expectedDropRate, attemptsPerWin, goldPerHour);
    }

    private static Enemy CreateEnemy(string name, int level) => new()
    {
        Id = Guid.NewGuid(),
        Name = name,
        Level = level,
        Stats = StatBlock.Zero
    };

    private sealed record NormalScenario(int PlayerLevel, int EnemyLevel, int EnemyHp, int EnemyAttack);

    private sealed record SimulationResult(
        int Battles,
        double WinRate,
        double AverageTurns,
        double AverageDurationSeconds,
        double AverageDamageReceived,
        double AverageHpRemainingOnVictory,
        double CriticalRate,
        double ExpectedCriticalRate,
        double CriticalRateDifference,
        double XpPerHour,
        double FightsPerLevel,
        double MinutesPerLevel,
        double DropRate,
        double ExpectedDropRate,
        double AttemptsPerWin,
        double GoldPerHour);
}
