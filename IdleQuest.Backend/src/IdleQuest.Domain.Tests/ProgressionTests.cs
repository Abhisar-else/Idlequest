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
    public void InventoryPickup_MergesMatchingItemsButSeparatesDifferentTypeAndRarity()
    {
        var player = CreatePlayer();
        var first = CreateWeapon("Iron Sword", ItemRarity.Common);
        first.ItemTypeId = "catalog:iron-sword";
        player.AddInventoryItem(first);

        var same = CreateWeapon("Iron Sword", ItemRarity.Common);
        same.ItemTypeId = "catalog:iron-sword";
        Assert.Same(first, player.AddInventoryItem(same));
        Assert.Equal(2, first.Quantity);

        var differentType = CreateWeapon("Iron Sword", ItemRarity.Common);
        differentType.ItemTypeId = "quest:iron-sword";
        player.AddInventoryItem(differentType);

        var differentRarity = CreateWeapon("Iron Sword", ItemRarity.Rare);
        differentRarity.ItemTypeId = "catalog:iron-sword";
        player.AddInventoryItem(differentRarity);

        Assert.Equal(3, player.Inventory.Count(item => item.Name == "Iron Sword"));
        Assert.Equal(2, player.Inventory.Single(item => item.ItemTypeId == "catalog:iron-sword" &&
            item.Rarity == ItemRarity.Common).Quantity);
    }

    [Fact]
    public void InventoryStack_UpgradeSplitsOneCopyAndKeepsTheRestUnchanged()
    {
        var player = CreatePlayer();
        player.Gold = 10_000;
        var stack = CreateWeapon("Stacked Sword", ItemRarity.Common);
        stack.ItemTypeId = "catalog:stacked-sword";
        player.AddInventoryItem(stack);
        player.AddInventoryItem(new InventoryEntry
        {
            Id = Guid.NewGuid(), ItemTypeId = stack.ItemTypeId, Name = stack.Name,
            Slot = stack.Slot, Rarity = stack.Rarity, Bonus = stack.Bonus, Emoji = stack.Emoji
        });

        var upgradedId = player.UpgradeItem(stack.Id);

        Assert.Equal(1, stack.Quantity);
        Assert.Equal(1, player.FindInventory(upgradedId)!.Quantity);
        Assert.Equal(0, player.ItemUpgradeLevel(stack.Id));
        Assert.Equal(1, player.ItemUpgradeLevel(upgradedId));
        Assert.Equal(5, stack.Bonus);
        Assert.True(player.FindInventory(upgradedId)!.Bonus > stack.Bonus);
    }

    [Fact]
    public void InventoryStack_UpgradeNeedsRoomToSplitWithoutSpendingGold()
    {
        var player = CreatePlayer();
        player.Gold = 10_000;
        var stack = CreateWeapon("Capacity Stack", ItemRarity.Common);
        stack.ItemTypeId = "catalog:capacity-stack";
        player.AddInventoryItem(stack, 2);
        for (var index = 0; index < Player.InventoryCapacity - 1; index++)
        {
            var unique = CreateWeapon($"Capacity {index}", ItemRarity.Common);
            unique.ItemTypeId = $"test:capacity-{index}";
            player.AddInventoryItem(unique);
        }

        Assert.Equal(Player.InventoryCapacity, player.OccupiedInventorySlots);
        Assert.Throws<DomainException>(() => player.UpgradeItem(stack.Id));
        Assert.Equal(10_000, player.Gold);
        Assert.Equal(2, stack.Quantity);
    }

    [Fact]
    public void InventoryStack_DifferentEnchantmentsRemainSeparate()
    {
        var player = CreatePlayer();
        var fire = CreateWeapon("Enchanted Sword", ItemRarity.Rare);
        fire.ItemTypeId = "catalog:enchanted-sword";
        var shadow = CreateWeapon("Enchanted Sword", ItemRarity.Rare);
        shadow.ItemTypeId = fire.ItemTypeId;
        player.Skills.Add(new SkillEntry { Id = $"enchantment:{fire.Id}:fire", Rank = 1 });
        player.Skills.Add(new SkillEntry { Id = $"enchantment:{shadow.Id}:shadow", Rank = 1 });

        player.AddInventoryItem(fire);
        player.AddInventoryItem(shadow);

        Assert.Equal(1, fire.Quantity);
        Assert.Equal(1, shadow.Quantity);
        Assert.Equal(2, player.Inventory.Count(item => item.ItemTypeId == fire.ItemTypeId));
    }

    [Fact]
    public void EnchantingOneCopy_SplitsTheStackAndKeepsTheOtherCopyUnenchanted()
    {
        var player = CreatePlayer();
        player.Gold = 10_000;
        player.AddMaterial("fire-essence", 3);
        var stack = CreateWeapon("Enchantment Stack", ItemRarity.Rare);
        stack.ItemTypeId = "catalog:enchantment-stack";
        player.AddInventoryItem(stack, 2);

        player.EnchantWeapon(stack.Id, "fire");

        Assert.Equal(1, stack.Quantity);
        Assert.Null(player.GetEnchantment(stack.Id));
        var enchanted = Assert.Single(player.Inventory, item => player.GetEnchantment(item.Id) == "fire");
        Assert.Equal(1, enchanted.Quantity);
        Assert.Equal(0, player.MaterialQuantity("fire-essence"));
    }

    [Fact]
    public void CraftingConsumesRequiredMaterialsAndStacksMatchingRecipeOutputs()
    {
        var player = CreatePlayer();
        player.Gold = 10_000;
        player.AddMaterial("shadow-essence", 21);
        player.AddMaterial("iron-ore", 11);
        var recipe = ProgressionCatalog.FindRecipe("shadowfang-sword")!;

        player.Craft(recipe);
        player.Craft(recipe);

        Assert.Equal(1, player.MaterialQuantity("shadow-essence"));
        Assert.Equal(1, player.MaterialQuantity("iron-ore"));
        var crafted = Assert.Single(player.Inventory, item => item.ItemTypeId == "recipe:shadowfang-sword");
        Assert.Equal(2, crafted.Quantity);
    }

    [Fact]
    public void InventoryStack_EquipSplitsOneCopyAndUnequipMergesItBack()
    {
        var player = CreatePlayer();
        var stack = CreateWeapon("Stacked Sword", ItemRarity.Common);
        stack.ItemTypeId = "catalog:equip-stack";
        player.AddInventoryItem(stack);
        player.AddInventoryItem(new InventoryEntry
        {
            Id = Guid.NewGuid(), ItemTypeId = stack.ItemTypeId, Name = stack.Name,
            Slot = stack.Slot, Rarity = stack.Rarity, Bonus = stack.Bonus, Emoji = stack.Emoji
        });

        player.Equip(stack.Id);
        var equippedId = player.Equipment.WeaponId;

        Assert.NotEqual(stack.Id, equippedId);
        Assert.Equal(1, stack.Quantity);
        Assert.Equal(1, player.FindInventory(equippedId!.Value)!.Quantity);
        Assert.Equal(2, player.Inventory.Where(item => item.ItemTypeId == stack.ItemTypeId)
            .Sum(item => item.Quantity));

        player.Unequip(ItemSlot.Weapon);

        var restored = Assert.Single(player.Inventory, item => item.ItemTypeId == stack.ItemTypeId);
        Assert.Equal(2, restored.Quantity);
    }

    [Fact]
    public void SalvageSellAndDrop_RemoveOnlyRequestedStackQuantity()
    {
        var player = CreatePlayer();
        var stack = CreateWeapon("Common Stack", ItemRarity.Common);
        stack.ItemTypeId = "catalog:common-stack";
        player.AddInventoryItem(stack, 3);

        var materials = player.SalvageItem(stack.Id, 1);
        Assert.Equal(1, materials["iron-ore"]);
        Assert.Equal(2, stack.Quantity);

        var gold = player.SellItem(stack.Id, 1);
        Assert.Equal(20, gold);
        Assert.Equal(1, stack.Quantity);

        player.DropItem(stack.Id, 1);
        Assert.Null(player.FindInventory(stack.Id));
        Assert.Throws<DomainException>(() => player.DropItem(stack.Id, 1));
    }

    [Fact]
    public void FusionConsumesTheRequestedCopiesFromOneStack()
    {
        var player = CreatePlayer();
        player.Gold = 100_000;
        var stack = CreateWeapon("Fusion Sword", ItemRarity.Common);
        stack.ItemTypeId = "catalog:fusion-sword";
        player.AddInventoryItem(stack, 3);

        var preview = player.PreviewWeaponFusion([stack.Id, stack.Id, stack.Id]);
        Assert.Equal(3, preview.RequiredCount);

        var (result, _) = player.FuseWeapons([stack.Id, stack.Id, stack.Id]);

        Assert.Null(player.FindInventory(stack.Id));
        Assert.Contains(result, player.Inventory);
    }

    [Fact]
    public void LegacyInventoryNormalizationMergesOnlyUnchangedIdenticalRows()
    {
        var player = CreatePlayer();
        var first = CreateWeapon("Old Sword", ItemRarity.Common);
        var second = CreateWeapon("Old Sword", ItemRarity.Common);
        var upgraded = CreateWeapon("Old Sword", ItemRarity.Common);
        upgraded.Bonus++;
        player.Inventory.AddRange([first, second, upgraded]);

        Assert.True(player.NormalizeInventoryStacks());

        Assert.Contains(player.Inventory, item => item.Name == "Old Sword" && item.Bonus == 5 && item.Quantity == 2);
        Assert.Equal(1, upgraded.Quantity);
        Assert.Equal(2, player.Inventory.Count(item => item.Name == "Old Sword"));
        Assert.False(player.NormalizeInventoryStacks());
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
    public void GainExperience_CanCrossMultipleRoundedGrowthThresholds()
    {
        var player = CreatePlayer();

        player.GainExperience(1_760);

        Assert.Equal(4, player.Level);
        Assert.Equal(258, player.Experience);
        Assert.Equal(692, player.ExperienceToNext);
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
        Assert.Equal(408, player.Experience);
        Assert.Equal(817, player.ExperienceToNext);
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
    public void EveryPlayableBossMatchesItsStoryChapterAndUnlocksWithinTheRecommendedRange()
    {
        Assert.Equal(5, ProgressionCatalog.Dungeons.Select(dungeon => dungeon.Id).Distinct().Count());
        Assert.Equal(ProgressionCatalog.Dungeons.Count,
            ProgressionCatalog.Dungeons.Select(dungeon => ProgressionCatalog.GetBossId(dungeon.Id)).Distinct().Count());

        foreach (var dungeon in ProgressionCatalog.Dungeons)
        {
            var chapter = ProgressionCatalog.FindStoryChapter(dungeon.Id);
            Assert.NotNull(chapter);
            Assert.Equal(dungeon.Id, chapter!.DungeonId);
            Assert.Equal(dungeon.RequiredLevel, chapter.RequiredLevel);
            Assert.Equal(dungeon.BossName, chapter.BossName);
            var levelRange = dungeon.RecommendedLevelRange.TrimEnd('+').Split('-', StringSplitOptions.RemoveEmptyEntries);
            var recommendedStart = int.Parse(levelRange[0]);
            var recommendedEnd = levelRange.Length > 1 ? int.Parse(levelRange[1]) : recommendedStart;
            Assert.InRange(dungeon.RequiredLevel, recommendedStart, recommendedEnd);
        }
    }

    [Fact]
    public void EachBossDungeonOpensAtItsGateAfterPriorBossVictories()
    {
        foreach (var (dungeon, index) in ProgressionCatalog.Dungeons.Select((dungeon, index) => (dungeon, index)))
        {
            var player = CreatePlayer();
            player.Level = dungeon.RequiredLevel;
            foreach (var previous in ProgressionCatalog.Dungeons.Take(index))
                player.Skills.Add(new SkillEntry { Id = $"boss:{previous.Id}", Rank = 1 });

            Assert.True(player.CanEnterStoryDungeon(dungeon.Id),
                $"{dungeon.BossName} should open at level {dungeon.RequiredLevel} after earlier bosses are defeated.");
        }
    }

    [Fact]
    public void LaterBossDungeonsHaveThreeAndFourEnemyWaves()
    {
        Assert.Equal(0, ProgressionCatalog.DungeonWaveCount("forest-guardian"));
        Assert.Equal(0, ProgressionCatalog.DungeonWaveCount("shadow-tyrant"));
        Assert.Equal(0, ProgressionCatalog.DungeonWaveCount("dragon-king"));
        Assert.Equal(3, ProgressionCatalog.DungeonWaveCount("divine-sentinel"));
        Assert.Equal(4, ProgressionCatalog.DungeonWaveCount("phoenix-sovereign"));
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
