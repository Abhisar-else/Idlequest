using IdleQuest.Domain;
using IdleQuest.Domain.Aggregates;
using IdleQuest.Domain.Enums;
using IdleQuest.Domain.Progression;
using IdleQuest.Domain.Supporting;
using IdleQuest.Domain.ValueObjects;
using Xunit;

namespace IdleQuest.Domain.Tests;

public sealed class ProgressionTests
{
    [Fact]
    public void Catalog_ContainsUniqueMaterialIds()
    {
        var duplicateIds = ProgressionCatalog.Materials
            .GroupBy(material => material.Id)
            .Where(group => group.Count() > 1)
            .Select(group => group.Key)
            .ToList();

        Assert.Empty(duplicateIds);
    }

    [Fact]
    public void ShadowRaven_ActiveCompanion_IncreasesGoldMultiplier()
    {
        var player = CreatePlayer();
        player.Level = 20;
        player.UnlockCompanion("shadow-raven");
        player.SetCompanionActive("shadow-raven", true);

        Assert.Equal(1.10f, player.GoldMultiplier);
    }

    [Fact]
    public void UpgradeItem_StopsAtMaximumLevel()
    {
        var player = CreatePlayer();
        var item = player.Inventory.First(item => item.Slot == ItemSlot.Weapon);
        player.Gold = 100_000;

        for (var level = 0; level < 10; level++)
            player.UpgradeItem(item.Id);

        Assert.Equal(10, player.ItemUpgradeLevel(item.Id));
        Assert.Throws<DomainException>(() => player.UpgradeItem(item.Id));
    }

    [Fact]
    public void FuseWeapons_RejectsEquippedWeapon()
    {
        var player = CreatePlayer();
        var equipped = player.Inventory.First(item => item.Slot == ItemSlot.Weapon);
        player.Inventory.Add(CreateWeapon("Second Sword", ItemRarity.Common));
        player.Inventory.Add(CreateWeapon("Third Sword", ItemRarity.Common));

        Assert.Throws<DomainException>(() =>
            player.FuseWeapons([equipped.Id, player.Inventory[^2].Id, player.Inventory[^1].Id]));
    }

    [Fact]
    public void FuseWeapons_RejectsMixedRarities()
    {
        var player = CreatePlayer();
        var equipped = player.Inventory.First(item => item.Slot == ItemSlot.Weapon);
        player.Equipment.WeaponId = null;
        player.Inventory.Add(CreateWeapon("Rare Sword", ItemRarity.Rare));
        player.Inventory.Add(CreateWeapon("Second Sword", ItemRarity.Common));

        Assert.Throws<DomainException>(() =>
            player.FuseWeapons([equipped.Id, player.Inventory[^2].Id, player.Inventory[^1].Id]));
    }

    [Fact]
    public void CollectionSets_ApplyTwoPieceAndThreePieceBonuses()
    {
        var player = CreatePlayer();
        player.Inventory.AddRange(
        [
            CreateNamedItem("David's Sling", ItemSlot.Weapon),
            CreateNamedItem("Sword of Goliath", ItemSlot.Weapon),
            CreateNamedItem("Shield of Faith", ItemSlot.Armor)
        ]);

        var set = player.GetCollectionSets().Single(item => item.Id == "shepherds-valor");

        Assert.Equal(3, set.OwnedCount);
        Assert.Equal(12, set.ActiveAttackBonus);
        Assert.Equal(8, set.ActiveDefenseBonus);
        Assert.Equal(0.03f, set.ActiveCritChanceBonus);
    }

    [Fact]
    public void StoryProgress_UnlocksFirstChapterWithoutRevealingFutureChapters()
    {
        var player = CreatePlayer();
        player.Level = 5;
        var chapters = player.GetStoryChapters();

        Assert.True(chapters.Single(chapter => chapter.Id == "forest-guardian").Unlocked);
        Assert.All(chapters.Where(chapter => chapter.Id != "forest-guardian"),
            chapter => Assert.False(chapter.Unlocked));
    }

    [Fact]
    public void StoryProgress_UnlocksNextChapterOnlyAfterPreviousBossVictory()
    {
        var player = CreatePlayer();
        player.Level = 12;

        Assert.False(player.GetStoryChapters()
            .Single(chapter => chapter.Id == "shadow-tyrant").Unlocked);

        player.CompleteStoryChapter("forest-guardian");

        Assert.True(player.GetStoryChapters()
            .Single(chapter => chapter.Id == "shadow-tyrant").Unlocked);
    }

    [Fact]
    public void StoryProgress_KeepsHollowThroneLocked()
    {
        var player = CreatePlayer();
        player.Level = 50;

        Assert.False(player.GetStoryChapters()
            .Single(chapter => chapter.Id == "hollow-throne").Unlocked);
    }

    [Fact]
    public void NewPlayer_StartsWithForestWolfActive()
    {
        var player = CreatePlayer();
        var wolf = player.GetCompanions()
            .Single(companion => companion.Id == "forest-wolf");

        Assert.True(wolf.Unlocked);
        Assert.True(wolf.Active);
    }

    [Fact]
    public void GainExperience_CanCrossMultipleCubicLevelThresholds()
    {
        var player = CreatePlayer();

        player.GainExperience(1_760);

        Assert.Equal(3, player.Level);
        Assert.Equal(200, player.Experience);
        Assert.Equal(2_220, player.ExperienceToNext);
    }

    [Fact]
    public void LevelFortyFiveHealthGrowthIsLinearForEveryClass()
    {
        Assert.Equal(736, Player.BuildBaseStatsForLevel(CharacterClass.Warrior, 45, 0).MaxHp);
        Assert.Equal(696, Player.BuildBaseStatsForLevel(CharacterClass.Mage, 45, 0).MaxHp);
        Assert.Equal(535, Player.BuildBaseStatsForLevel(CharacterClass.Rogue, 45, 0).MaxHp);
    }

    [Fact]
    public void LegacyProgressionNormalizationPreservesLevelXpAndHealthPercentages()
    {
        var player = CreatePlayer();
        player.Level = 5;
        player.Experience = 928;
        player.ExperienceToNext = 1_856;
        player.BaseStats = new StatBlock(
            208, 34, 20, 14, 10, 0.058f, (float)(1.5 * Math.Pow(1.01, 4)));
        player.CurrentHp = 104;

        Assert.True(player.NormalizeProgressionBalance());

        Assert.Equal(5, player.Level);
        Assert.Equal(2_730, player.Experience);
        Assert.Equal(5_460, player.ExperienceToNext);
        Assert.Equal(88, player.CurrentHp);
        Assert.False(player.NormalizeProgressionBalance());
    }

    [Fact]
    public void MageAndRogueCombatStatsAffectCombatRules()
    {
        var stats = new StatBlock(120, 30, 10, 24, 40, 0.05f, 1.5f);
        var warriorAttack = CombatRules.ResolvePlayerAttack(
            CharacterClass.Warrior, stats, null, "Test Enemy", 0.5, 0.5, 1, 1);
        var mageAttack = CombatRules.ResolvePlayerAttack(
            CharacterClass.Mage, stats, null, "Test Enemy", 0.5, 0.5, 1, 1);

        Assert.Equal(0, warriorAttack.MagicDamage);
        Assert.True(mageAttack.MagicDamage > 0);
        Assert.True(mageAttack.TotalDamage > warriorAttack.TotalDamage);
        Assert.Equal(0, CombatRules.EvasionChance(CharacterClass.Warrior, stats.Speed));
        Assert.True(CombatRules.EnemyDamage(70, stats.Defense, 3, CharacterClass.Mage, stats.MagicPower)
            < CombatRules.EnemyDamage(70, stats.Defense, 3, CharacterClass.Warrior));
        Assert.True(CombatRules.EvasionChance(CharacterClass.Rogue, stats.Speed) >= 0.24);
        Assert.True(CombatRules.AutoAttackIntervalMilliseconds(CharacterClass.Rogue, stats.Speed) < 2_000);
        Assert.Equal(2_000, CombatRules.AutoAttackIntervalMilliseconds(CharacterClass.Mage, stats.Speed));
    }

    [Fact]
    public void BossGatesUseTheRecommendedPlayerLevelsAndGiveOneLevelOfXp()
    {
        Assert.Equal(new[] { 5, 12, 30, 42, 45 },
            ProgressionCatalog.Dungeons.Select(dungeon => dungeon.RequiredLevel));
        Assert.Equal(new[] { "4-5", "10-12", "27-30", "40-42", "45+" },
            ProgressionCatalog.Dungeons.Select(dungeon => dungeon.RecommendedLevelRange));
        Assert.All(ProgressionCatalog.Dungeons, dungeon =>
            Assert.False(string.IsNullOrWhiteSpace(dungeon.DifficultyDescription)));
        Assert.All(ProgressionCatalog.Dungeons, dungeon =>
            Assert.Equal(ProgressionBalance.ExperienceForNextLevel(dungeon.RequiredLevel), dungeon.XpReward));
    }

    [Fact]
    public void ExistingBossVictory_UnlocksNextStoryChapter()
    {
        var player = CreatePlayer();
        player.Level = 12;
        player.Skills.Add(new SkillEntry { Id = "boss:forest-guardian", Rank = 1 });

        Assert.True(player.CanEnterStoryDungeon("shadow-tyrant"));
    }

    [Fact]
    public void LockedDungeon_CannotBeEnteredWithoutPreviousChapter()
    {
        var player = CreatePlayer();
        player.Level = 27;

        Assert.False(player.CanEnterStoryDungeon("dragon-king"));
    }

    private static Player CreatePlayer() =>
        Player.Create(
            Guid.NewGuid(),
            "test-user",
            "hash",
            "Test Hero",
            CharacterClass.Warrior);

    private static InventoryEntry CreateWeapon(string name, ItemRarity rarity) =>
        new()
        {
            Id = Guid.NewGuid(),
            Name = name,
            Slot = ItemSlot.Weapon,
            Rarity = rarity,
            Bonus = 5,
            Emoji = "⚔️"
        };

    private static InventoryEntry CreateNamedItem(string name, ItemSlot slot) =>
        new()
        {
            Id = Guid.NewGuid(),
            Name = name,
            Slot = slot,
            Rarity = ItemRarity.Rare,
            Bonus = 5,
            Emoji = "⚔️"
        };
}
