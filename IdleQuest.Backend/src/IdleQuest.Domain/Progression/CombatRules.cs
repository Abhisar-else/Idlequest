using IdleQuest.Domain.Enums;
using IdleQuest.Domain.ValueObjects;

namespace IdleQuest.Domain.Progression;

public sealed record PlayerAttackResult(
    int AttackDamage,
    bool Critical,
    int MagicDamage,
    int EnchantmentDamage,
    int ChainDamage)
{
    public int TotalDamage => AttackDamage + EnchantmentDamage;
}

public readonly record struct NormalEnemyStats(int Level, int MaxHp, int Attack);
public readonly record struct BossEncounterStats(int MaxHp, int Attack);

public static class CombatRules
{
    // Interpolated encounter floors keep difficulty changes smooth between the
    // sampled levels and target the requested 85-95% normal win rate.
    private static readonly (int Level, int MaxHp, int Attack)[] NormalEnemyTargets =
    [
        (1, 45, 16),
        (3, 102, 39),
        (8, 210, 48),
        (15, 310, 76),
        (27, 590, 114),
        (35, 780, 125),
        (45, 1040, 154)
    ];

    public static NormalEnemyStats ScaleNormalEnemy(
        int baseHp,
        int baseAttack,
        int sourceLevel,
        int playerLevel)
    {
        var level = ProgressionBalance.EncounterLevelForPlayer(sourceLevel, playerLevel);
        var hp = Math.Max(20, baseHp + level * 4);
        var attack = Math.Max(5, baseAttack + level * 2);
        var target = InterpolateNormalEnemyTarget(playerLevel);
        return new NormalEnemyStats(
            level,
            Math.Max(hp, target.MaxHp),
            Math.Max(attack, target.Attack));
    }

    public static BossEncounterStats ScaleBossForClass(
        int baseHp,
        int baseAttack,
        int playerLevel,
        CharacterClass characterClass)
    {
        var hpScale = 1f;
        var attackScale = 1f;
        if (characterClass == CharacterClass.Warrior && playerLevel >= 42)
        {
            hpScale = 1.04f;
            attackScale = 1.04f;
        }
        else if (characterClass == CharacterClass.Mage && playerLevel >= 30)
        {
            hpScale = 1.05f;
            attackScale = 0.95f;
        }
        else if (characterClass == CharacterClass.Mage && playerLevel <= 12)
        {
            hpScale = 1.05f;
        }
        else if (characterClass == CharacterClass.Rogue && playerLevel <= 12)
        {
            hpScale = 0.99f;
            attackScale = 0.97f;
        }
        else if (characterClass == CharacterClass.Rogue && playerLevel >= 42)
        {
            hpScale = 1.02f;
            attackScale = 1.01f;
        }

        return new BossEncounterStats(
            Math.Max(1, (int)Math.Round(baseHp * hpScale)),
            Math.Max(1, (int)Math.Round(baseAttack * attackScale)));
    }

    private static (int MaxHp, int Attack) InterpolateNormalEnemyTarget(int playerLevel)
    {
        var level = Math.Clamp(playerLevel, NormalEnemyTargets[0].Level,
            NormalEnemyTargets[^1].Level);
        for (var index = 1; index < NormalEnemyTargets.Length; index++)
        {
            var upper = NormalEnemyTargets[index];
            if (level > upper.Level) continue;

            var lower = NormalEnemyTargets[index - 1];
            var progress = (level - lower.Level) / (double)(upper.Level - lower.Level);
            return (
                (int)Math.Round(lower.MaxHp + (upper.MaxHp - lower.MaxHp) * progress),
                (int)Math.Round(lower.Attack + (upper.Attack - lower.Attack) * progress));
        }

        var last = NormalEnemyTargets[^1];
        return (last.MaxHp, last.Attack);
    }

    public static PlayerAttackResult ResolvePlayerAttack(
        CharacterClass characterClass,
        StatBlock stats,
        string? enchantmentId,
        string enemyName,
        double attackRoll,
        double spellRoll,
        double criticalRoll,
        double chainRoll)
    {
        var physicalDamage = Math.Max(6, (int)(stats.Attack * (0.55 + ClampRoll(attackRoll) * 0.55)));
        var magicDamage = characterClass == CharacterClass.Mage
            ? Math.Max(1, (int)(stats.MagicPower * (0.45 + ClampRoll(spellRoll) * 0.35)))
            : 0;
        var damage = physicalDamage + magicDamage;
        var critical = ClampRoll(criticalRoll) < EffectiveCriticalChance(stats.CritChance);
        if (critical) damage = (int)(damage * stats.CritMultiplier);
        if (enchantmentId == "shadow" && critical)
            damage = (int)(damage * 1.50f);
        if (enchantmentId == "holy" && IsUndeadOrDemon(enemyName))
            damage = (int)(damage * 1.35f);

        var chainDamage = 0;
        if (enchantmentId == "lightning" && ClampRoll(chainRoll) < 0.25)
        {
            chainDamage = Math.Max(4, (int)(stats.Attack * 0.35f));
            damage += chainDamage;
        }

        var enchantmentDamage = enchantmentId switch
        {
            "fire" => Math.Max(3, damage / 4),
            "poison" => Math.Max(4, damage / 3),
            _ => 0
        };
        return new PlayerAttackResult(damage, critical, magicDamage, enchantmentDamage, chainDamage);
    }

    public static double EffectiveCriticalChance(float criticalChance) =>
        Math.Clamp((double)criticalChance, 0, 0.75);

    public static double EvasionChance(CharacterClass characterClass, int speed)
    {
        if (characterClass != CharacterClass.Rogue) return 0;
        return Math.Clamp(0.15 + Math.Max(0, speed - 16) * 0.015, 0.15, 0.40);
    }

    public static int EnemyDamage(
        int enemyAttack,
        int playerDefense,
        int variance,
        CharacterClass characterClass = CharacterClass.Warrior,
        int magicPower = 0)
    {
        var arcaneWard = characterClass == CharacterClass.Mage
            ? Math.Min(4, Math.Max(0, magicPower) / 20)
            : 0;
        return Math.Max(4,
            enemyAttack - playerDefense / 3 + Math.Clamp(variance, 0, 5) - arcaneWard);
    }

    public static int AutoAttackIntervalMilliseconds(CharacterClass characterClass, int speed)
    {
        const int baseInterval = 2000;
        if (characterClass != CharacterClass.Rogue) return baseInterval;

        var haste = Math.Min(0.45, 0.12 + Math.Max(0, speed - 16) * 0.004);
        return (int)Math.Round(baseInterval * (1 - haste));
    }

    public static long NormalExperienceReward(int playerLevel, int enemyLevel, double rewardRoll)
    {
        const double experienceFractionPerWin = 0.30;
        var levelFactor = Math.Clamp(1 + (enemyLevel - playerLevel) * 0.05, 0.90, 1.10);
        var variation = 0.95 + ClampRoll(rewardRoll) * 0.10;
        return Math.Max(1, (long)Math.Round(
            ProgressionBalance.ExperienceForNextLevel(playerLevel) * experienceFractionPerWin * levelFactor * variation));
    }

    public static long IdleExperiencePerHour(int playerLevel) =>
        Math.Max(15, (long)Math.Round(ProgressionBalance.ExperienceForNextLevel(playerLevel) * 0.015));

    private static double ClampRoll(double value) => Math.Clamp(value, 0, 1);

    private static bool IsUndeadOrDemon(string enemyName) =>
        enemyName.Contains("Wraith", StringComparison.OrdinalIgnoreCase) ||
        enemyName.Contains("Undead", StringComparison.OrdinalIgnoreCase) ||
        enemyName.Contains("Demon", StringComparison.OrdinalIgnoreCase) ||
        enemyName.Contains("Devil", StringComparison.OrdinalIgnoreCase) ||
        enemyName.Contains("Shadow", StringComparison.OrdinalIgnoreCase);
}
