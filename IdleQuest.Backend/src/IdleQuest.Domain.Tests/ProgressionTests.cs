using IdleQuest.Domain;
using IdleQuest.Domain.Aggregates;
using IdleQuest.Domain.Enums;
using IdleQuest.Domain.Progression;
using IdleQuest.Domain.Supporting;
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
        var chapters = player.GetStoryChapters();

        Assert.True(chapters.Single(chapter => chapter.Id == "forest-guardian").Unlocked);
        Assert.All(chapters.Where(chapter => chapter.Id != "forest-guardian"),
            chapter => Assert.False(chapter.Unlocked));
    }

    [Fact]
    public void StoryProgress_UnlocksNextChapterOnlyAfterPreviousBossVictory()
    {
        var player = CreatePlayer();
        player.Level = 8;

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
    public void ExistingBossVictory_UnlocksNextStoryChapter()
    {
        var player = CreatePlayer();
        player.Level = 8;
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
