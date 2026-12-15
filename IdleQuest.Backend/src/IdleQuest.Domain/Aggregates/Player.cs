using IdleQuest.Domain.Enums;
using IdleQuest.Domain.Events;
using IdleQuest.Domain.Progression;
using IdleQuest.Domain.Supporting;
using IdleQuest.Domain.ValueObjects;

namespace IdleQuest.Domain.Aggregates;

public class Player
{
    private readonly List<DomainEvent> _events = new();

    public Guid Id { get; set; }
    public string Username { get; set; } = "";
    public string PasswordHash { get; set; } = "";
    public string HeroName { get; set; } = "";
    public CharacterClass Class { get; set; }
    public int Level { get; set; } = 1;
    public long Experience { get; set; }
    public long ExperienceToNext { get; set; } = 420;
    public int PrestigeLevel { get; set; }
    public StatBlock BaseStats { get; set; } = StatBlock.Zero;
    public long Gold { get; set; }
    public int CurrentHp { get; set; }
    public int CurrentZoneId { get; set; } = 1;
    public DateTime LastLoginAt { get; set; }
    public int EnemiesSlain { get; set; }
    public int ItemsFound { get; set; }
    public int Revision { get; set; }

    public List<InventoryEntry> Inventory { get; set; } = new();
    public EquipmentState Equipment { get; set; } = new();
    public List<PlayerQuestState> ActiveQuests { get; set; } = new();
    public List<SkillEntry> Skills { get; set; } = new();

    public IReadOnlyCollection<DomainEvent> DomainEvents => _events;
    public void ClearEvents() => _events.Clear();
    private void Raise(DomainEvent e) => _events.Add(e);

    public static Player Create(Guid id, string username, string passwordHash, string heroName, CharacterClass cls)
    {
        var stats = BuildBaseStatsForLevel(cls, 1, 0);

        var p = new Player
        {
            Id = id,
            Username = username,
            PasswordHash = passwordHash,
            HeroName = heroName,
            Class = cls,
            Level = 1,
            Experience = 0,
            ExperienceToNext = 420,
            BaseStats = stats,
            Gold = 120,
            CurrentHp = stats.MaxHp,
            CurrentZoneId = 1,
            LastLoginAt = DateTime.UtcNow,
            Inventory = CreateStarterInventory(),
            Equipment = new EquipmentState(),
            ActiveQuests = new List<PlayerQuestState>(),
            Skills = new List<SkillEntry>()
        };

        var w = p.Inventory.FirstOrDefault(i => i.Slot == ItemSlot.Weapon);
        var a = p.Inventory.FirstOrDefault(i => i.Slot == ItemSlot.Armor);
        if (w is not null) p.Equipment.WeaponId = w.Id;
        if (a is not null) p.Equipment.ArmorId = a.Id;

        p.UnlockCompanion("forest-wolf");
        p.SetCompanionActive("forest-wolf", true);
        p.CurrentHp = p.EffectiveStats().MaxHp;

        return p;
    }

    private static List<InventoryEntry> CreateStarterInventory()
    {
        return new List<InventoryEntry>
        {
            NewInv(Guid.NewGuid(), "starter:rusty-sword", "Rusty Sword", ItemSlot.Weapon, ItemRarity.Common, 5, "⚔️"),
            NewInv(Guid.NewGuid(), "starter:cloth-tunic", "Cloth Tunic", ItemSlot.Armor, ItemRarity.Common, 4, "🧥")
        };
    }

    private static InventoryEntry NewInv(Guid id, string itemTypeId, string name, ItemSlot slot, ItemRarity rarity, int bonus, string emoji) =>
        new()
        {
            Id = id,
            ItemTypeId = itemTypeId,
            Name = name,
            Slot = slot,
            Rarity = rarity,
            Bonus = bonus,
            Emoji = emoji
        };

    public const int InventoryCapacity = 24;
    public int OccupiedInventorySlots => Inventory.Count(item =>
        item.Id != Equipment.WeaponId && item.Id != Equipment.ArmorId);

    public InventoryEntry AddInventoryItem(InventoryEntry item, int quantity = 1)
    {
        if (quantity <= 0) throw new DomainException("Item quantity must be positive.");
        item.Quantity = quantity;
        EnsureStableItemTypeId(item);
        if (item.Id == Guid.Empty) item.Id = Guid.NewGuid();

        var stack = Inventory.FirstOrDefault(existing =>
            existing.Id != Equipment.WeaponId && existing.Id != Equipment.ArmorId &&
            AreStackEquivalent(existing, item));
        if (stack is not null)
        {
            stack.Quantity = checked(stack.Quantity + quantity);
            if (item.Id != stack.Id) RemoveItemSkills(item.Id);
            return stack;
        }

        if (OccupiedInventorySlots >= InventoryCapacity)
            throw new DomainException("Inventory is full.");

        Inventory.Add(item);
        return item;
    }

    public bool HasInventorySpaceFor(InventoryEntry item)
    {
        EnsureStableItemTypeId(item);
        return OccupiedInventorySlots < InventoryCapacity || Inventory.Any(existing =>
            existing.Id != Equipment.WeaponId && existing.Id != Equipment.ArmorId &&
            AreStackEquivalent(existing, item));
    }

    public bool NormalizeInventoryStacks()
    {
        var changed = false;
        foreach (var item in Inventory)
        {
            if (item.Quantity < 1)
            {
                item.Quantity = 1;
                changed = true;
            }
            if (string.IsNullOrWhiteSpace(item.ItemTypeId))
            {
                EnsureStableItemTypeId(item);
                changed = true;
            }
        }

        foreach (var item in Inventory.ToList())
        {
            if (item.Quantity <= 1 || (item.Id != Equipment.WeaponId && item.Id != Equipment.ArmorId))
                continue;

            var remainder = CloneInventoryEntry(item, Guid.NewGuid(), item.Quantity - 1);
            CopyItemSkills(item.Id, remainder.Id);
            item.Quantity = 1;
            Inventory.Add(remainder);
            changed = true;
        }

        var mergeCandidates = Inventory
            .Where(item => item.Id != Equipment.WeaponId && item.Id != Equipment.ArmorId)
            .ToList();
        foreach (var item in mergeCandidates)
        {
            if (!Inventory.Contains(item)) continue;
            var matching = Inventory.FirstOrDefault(other => other != item &&
                other.Id != Equipment.WeaponId && other.Id != Equipment.ArmorId &&
                AreStackEquivalent(item, other));
            if (matching is null) continue;
            matching.Quantity = checked(matching.Quantity + item.Quantity);
            RemoveItemSkills(item.Id);
            Inventory.Remove(item);
            changed = true;
        }

        return changed;
    }

    private static void EnsureStableItemTypeId(InventoryEntry item)
    {
        if (!string.IsNullOrWhiteSpace(item.ItemTypeId)) return;
        item.ItemTypeId = $"legacy:{(int)item.Slot}:{(int)item.Rarity}:{item.Name}:{item.Bonus}:{item.Emoji}";
    }

    private bool AreStackEquivalent(InventoryEntry left, InventoryEntry right) =>
        EnsureStableTypeForComparison(left) == EnsureStableTypeForComparison(right) &&
        left.Name == right.Name &&
        left.Slot == right.Slot &&
        left.Rarity == right.Rarity &&
        left.Bonus == right.Bonus &&
        left.Emoji == right.Emoji &&
        ItemSkillSignature(left.Id) == ItemSkillSignature(right.Id);

    private static string EnsureStableTypeForComparison(InventoryEntry item)
    {
        EnsureStableItemTypeId(item);
        return item.ItemTypeId;
    }

    private string ItemSkillSignature(Guid itemId) => string.Join("|", Skills
        .Where(skill => IsItemSkill(skill.Id, itemId))
        .Select(skill => $"{skill.Id.Replace(itemId.ToString(), "{item}", StringComparison.Ordinal)}:{skill.Rank}")
        .OrderBy(value => value, StringComparer.Ordinal));

    private static bool IsItemSkill(string skillId, Guid itemId) =>
        skillId.Contains(itemId.ToString(), StringComparison.OrdinalIgnoreCase);

    private static InventoryEntry CloneInventoryEntry(InventoryEntry item, Guid id, int quantity) => new()
    {
        Id = id,
        ItemTypeId = item.ItemTypeId,
        Name = item.Name,
        Slot = item.Slot,
        Rarity = item.Rarity,
        Bonus = item.Bonus,
        Emoji = item.Emoji,
        Quantity = quantity
    };

    private void CopyItemSkills(Guid sourceId, Guid destinationId)
    {
        foreach (var skill in Skills.Where(skill => IsItemSkill(skill.Id, sourceId)).ToList())
        {
            Skills.Add(new SkillEntry
            {
                Id = skill.Id.Replace(sourceId.ToString(), destinationId.ToString(), StringComparison.OrdinalIgnoreCase),
                Rank = skill.Rank
            });
        }
    }

    private void RemoveItemSkills(Guid itemId) => Skills.RemoveAll(skill => IsItemSkill(skill.Id, itemId));

    private Guid SplitInventoryItem(Guid itemId, bool equipping = false)
    {
        var item = FindInventory(itemId) ?? throw new DomainException("Item not found.");
        if (item.Quantity <= 1) return item.Id;
        if (!equipping && OccupiedInventorySlots >= InventoryCapacity)
            throw new DomainException("Free an inventory slot before splitting this item stack.");
        item.Quantity--;
        var split = CloneInventoryEntry(item, Guid.NewGuid(), 1);
        CopyItemSkills(item.Id, split.Id);
        Inventory.Add(split);
        return split.Id;
    }

    private void RemoveInventoryQuantity(InventoryEntry item, int quantity)
    {
        if (quantity <= 0) throw new DomainException("Quantity must be positive.");
        if (quantity > item.Quantity) throw new DomainException("You do not have that many items.");
        if (item.Id == Equipment.WeaponId || item.Id == Equipment.ArmorId)
            throw new DomainException("Unequip the item before removing it.");
        if (quantity < item.Quantity)
        {
            item.Quantity -= quantity;
            return;
        }

        Inventory.Remove(item);
        RemoveItemSkills(item.Id);
    }

    public void RecordLogin()
    {
        LastLoginAt = DateTime.UtcNow;
    }

    public StatBlock EffectiveStats()
    {
        var eq = StatBlock.Zero;
        foreach (var item in Inventory)
        {
            if (item.Id != Equipment.WeaponId && item.Id != Equipment.ArmorId) continue;

            eq = item.Slot switch
            {
                ItemSlot.Weapon => eq.Add(new StatBlock(0, item.Bonus, 0, 0, 0, 0, 1f)),
                ItemSlot.Armor => eq.Add(new StatBlock(0, 0, item.Bonus, 0, 0, 0, 1f)),
                ItemSlot.Accessory => eq.Add(new StatBlock(0, item.Bonus / 2, item.Bonus / 2, 0, 0, 0.01f, 1f)),
                _ => eq
            };
        }

        var companionAttackMultiplier = 1f;
        var companionDefenseMultiplier = 1f;
        var companionCritMultiplier = 1f;
        foreach (var companion in GetCompanions().Where(companion => companion.Active))
        {
            var levelBonus = 1f + (companion.Level - 1) * 0.01f;
            companionAttackMultiplier += companion.Id == "forest-wolf" ? 0.08f * levelBonus : 0;
            companionDefenseMultiplier += companion.Id == "guardian-angel" ? 0.10f * levelBonus : 0;
            companionCritMultiplier += companion.Id == "baby-drake" ? 0.12f * levelBonus : 0;
        }

        var collectionBonus = GetCollectionSets()
            .Aggregate(new StatBlock(0, 0, 0, 0, 0, 0, 1f),
                (bonus, set) => bonus.Add(new StatBlock(
                    0,
                    set.ActiveAttackBonus,
                    set.ActiveDefenseBonus,
                    0,
                    0,
                    set.ActiveCritChanceBonus,
                    1f)));

        var baseWithEquipment = BaseStats.Add(eq).Add(collectionBonus);
        return baseWithEquipment with
        {
            Attack = (int)Math.Round(baseWithEquipment.Attack * companionAttackMultiplier),
            Defense = (int)Math.Round(baseWithEquipment.Defense * companionDefenseMultiplier),
            CritMultiplier = baseWithEquipment.CritMultiplier * companionCritMultiplier
        };
    }

    public void Rename(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new DomainException("Name required.");
        HeroName = name.Trim();
    }

    public void ChangeClass(CharacterClass cls)
    {
        Class = cls;
        BaseStats = BuildBaseStatsForLevel(cls, Level, PrestigeLevel);
        var eff = EffectiveStats();
        CurrentHp = Math.Min(CurrentHp, eff.MaxHp);
        if (CurrentHp <= 0) CurrentHp = eff.MaxHp;
    }

    public bool NormalizeProgressionBalance()
    {
        var expectedExperience = ProgressionBalance.ExperienceForNextLevel(Level);
        var expectedStats = BuildBaseStatsForLevel(Class, Level, PrestigeLevel);
        var changed = ExperienceToNext != expectedExperience || !StatsMatch(BaseStats, expectedStats);
        if (!changed) return false;

        if (ExperienceToNext != expectedExperience)
        {
            var oldThreshold = Math.Max(1L, ExperienceToNext);
            var progress = Math.Clamp(Experience / (double)oldThreshold, 0, 0.999999999);
            Experience = (long)Math.Floor(progress * expectedExperience);
            ExperienceToNext = expectedExperience;
        }

        var oldMaxHp = Math.Max(1, BaseStats.MaxHp);
        var healthRatio = Math.Clamp(CurrentHp / (double)oldMaxHp, 0, 1);
        BaseStats = expectedStats;
        CurrentHp = Math.Clamp((int)Math.Round(healthRatio * EffectiveStats().MaxHp), 0, EffectiveStats().MaxHp);
        return true;
    }

    private static bool StatsMatch(StatBlock current, StatBlock expected) =>
        current.MaxHp == expected.MaxHp &&
        current.Attack == expected.Attack &&
        current.Defense == expected.Defense &&
        current.Speed == expected.Speed &&
        current.MagicPower == expected.MagicPower &&
        Math.Abs(current.CritChance - expected.CritChance) < 0.00001f &&
        Math.Abs(current.CritMultiplier - expected.CritMultiplier) < 0.0001f;

    public static StatBlock BuildBaseStatsForLevel(CharacterClass characterClass, int level, int prestigeLevel)
    {
        var safeLevel = Math.Max(1, level);
        var levelsGained = safeLevel - 1;
        var startingStats = StartingStats(characterClass, prestigeLevel);
        var growth = LevelGrowth(characterClass, prestigeLevel);
        var critMultiplier = (float)(startingStats.CritMultiplier * Math.Pow(growth.CritMultiplier, levelsGained));
        return new StatBlock(
            checked(startingStats.MaxHp + growth.MaxHp * levelsGained),
            checked(startingStats.Attack + growth.Attack * levelsGained),
            checked(startingStats.Defense + growth.Defense * levelsGained),
            checked(startingStats.Speed + growth.Speed * levelsGained),
            checked(startingStats.MagicPower + growth.MagicPower * levelsGained),
            startingStats.CritChance + growth.CritChance * levelsGained,
            critMultiplier);
    }

    private static StatBlock StartingStats(CharacterClass characterClass, int prestigeLevel) => characterClass switch
    {
        CharacterClass.Warrior => new StatBlock(120, 18 + prestigeLevel * 2, 12, 10, 6, 0.05f, 1.5f),
        CharacterClass.Mage => new StatBlock(80, 10 + prestigeLevel * 2, 10, 8, 26 + prestigeLevel, 0.06f, 1.55f),
        CharacterClass.Rogue => new StatBlock(95, 16 + prestigeLevel * 2, 10, 16, 8, 0.10f, 1.65f),
        _ => throw new DomainException("Unknown character class.")
    };

    private static StatBlock LevelGrowth(CharacterClass characterClass, int prestigeLevel) => characterClass switch
    {
        CharacterClass.Warrior => new StatBlock(14, 4 + prestigeLevel, 2 + prestigeLevel / 2, 1, 0, 0.002f, 1.01f),
        CharacterClass.Mage => new StatBlock(14, 2 + prestigeLevel, 1 + prestigeLevel / 2, 1, 4 + prestigeLevel / 2, 0.001f, 1.005f),
        CharacterClass.Rogue => new StatBlock(10, 4 + prestigeLevel, 1 + prestigeLevel / 2, 2, 0, 0.005f, 1.01f),
        _ => throw new DomainException("Unknown character class.")
    };

    public void GainExperience(long amount)
    {
        if (amount <= 0) return;
        Experience += amount;
        while (Experience >= ExperienceToNext)
        {
            Experience -= ExperienceToNext;
            LevelUp();
        }
    }

    private void LevelUp()
    {
        Level++;
        ExperienceToNext = ProgressionBalance.ExperienceForNextLevel(Level);
        var growth = LevelGrowth(Class, PrestigeLevel);
        BaseStats = BaseStats.Add(growth);
        var eff = EffectiveStats();
        CurrentHp = eff.MaxHp;
        Raise(new PlayerLeveledUp(Id, Level, growth));
    }

    public void AddGold(long g) => Gold = Math.Max(0, Gold + g);

    public float GoldMultiplier =>
        GetCompanions()
            .Where(companion => companion.Active && companion.Id == "shadow-raven")
            .Select(companion => 1.10f + (companion.Level - 1) * 0.01f)
            .FirstOrDefault(1f);

    public string? GetEnchantment(Guid itemId)
    {
        var prefix = $"enchantment:{itemId}:";
        var entry = Skills.FirstOrDefault(skill => skill.Id.StartsWith(prefix, StringComparison.Ordinal));
        if (entry is null) return null;
        var enchantmentId = entry.Id[prefix.Length..];
        return ProgressionCatalog.FindEnchantment(enchantmentId)?.Id;
    }

    public void EnchantWeapon(Guid itemId, string enchantmentId)
    {
        var item = FindInventory(itemId) ?? throw new DomainException("Item not found.");
        if (item.Slot != ItemSlot.Weapon)
            throw new DomainException("Only weapons can be enchanted.");
        var enchantment = ProgressionCatalog.FindEnchantment(enchantmentId)
                          ?? throw new DomainException("Unknown enchantment.");
        if (MaterialQuantity(enchantment.EssenceId) < enchantment.EssenceQuantity)
            throw new DomainException(
                $"Not enough {ProgressionCatalog.FindMaterial(enchantment.EssenceId)?.Name}.");
        if (Gold < enchantment.GoldCost)
            throw new DomainException($"You need {enchantment.GoldCost} gold.");

        itemId = SplitInventoryItem(itemId);
        ConsumeMaterial(enchantment.EssenceId, enchantment.EssenceQuantity);
        Gold -= enchantment.GoldCost;
        var key = $"enchantment:{itemId}";
        var existing = Skills.FirstOrDefault(entry => entry.Id.StartsWith(key, StringComparison.Ordinal));
        if (existing is not null) Skills.Remove(existing);
        Skills.Add(new SkillEntry { Id = $"{key}:{enchantment.Id}", Rank = 1 });
    }

    public IReadOnlyList<CollectionSetState> GetCollectionSets()
    {
        var ownedNames = Inventory.Select(item => item.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return ProgressionCatalog.WeaponSets.Select(set =>
        {
            var ownedCount = set.ItemNames.Count(ownedNames.Contains);
            var attackBonus = ownedCount >= 3 ? set.ThreePieceAttack
                : ownedCount >= 2 ? set.TwoPieceAttack : 0;
            var defenseBonus = ownedCount >= 3 ? set.ThreePieceDefense : 0;
            var critBonus = ownedCount >= 3 ? set.ThreePieceCritChance : 0;
            return new CollectionSetState(
                set.Id,
                set.Name,
                set.Lore,
                ownedCount,
                set.ItemNames.Count,
                attackBonus,
                defenseBonus,
                critBonus,
                set.ItemNames.Where(name => !ownedNames.Contains(name)).ToList());
        }).ToList();
    }

    public int MaterialQuantity(string materialId) =>
        Skills.FirstOrDefault(entry => entry.Id == $"material:{materialId}")?.Rank ?? 0;

    public void AddMaterial(string materialId, int quantity)
    {
        if (ProgressionCatalog.FindMaterial(materialId) is null)
            throw new DomainException("Unknown material.");
        if (quantity <= 0) throw new DomainException("Material quantity must be positive.");

        var entry = Skills.FirstOrDefault(item => item.Id == $"material:{materialId}");
        if (entry is null)
            Skills.Add(new SkillEntry { Id = $"material:{materialId}", Rank = quantity });
        else
            entry.Rank += quantity;
    }

    public void ConsumeMaterial(string materialId, int quantity)
    {
        var available = MaterialQuantity(materialId);
        if (available < quantity)
            throw new DomainException($"Not enough {ProgressionCatalog.FindMaterial(materialId)?.Name ?? "materials"}.");

        var entry = Skills.First(entry => entry.Id == $"material:{materialId}");
        entry.Rank -= quantity;
        if (entry.Rank == 0) Skills.Remove(entry);
    }

    public IReadOnlyList<CompanionState> GetCompanions()
    {
        var activeIds = Skills.Where(entry => entry.Id.StartsWith("active-companion:", StringComparison.Ordinal))
            .Select(entry => entry.Id["active-companion:".Length..])
            .ToHashSet(StringComparer.Ordinal);

        return ProgressionCatalog.Companions.Select(companion =>
        {
            var unlocked = Skills.Any(entry => entry.Id == $"companion:{companion.Id}");
            var level = Skills.FirstOrDefault(entry => entry.Id == $"companion:{companion.Id}")?.Rank ?? 0;
            var xp = Skills.FirstOrDefault(entry => entry.Id == $"companion-xp:{companion.Id}")?.Rank ?? 0;
            return new CompanionState(
                companion.Id,
                companion.Name,
                companion.Emoji,
                level,
                xp,
                CompanionXpToNext(level),
                unlocked,
                activeIds.Contains(companion.Id),
                companion.Ability);
        }).ToList();
    }

    public void UnlockCompanion(string companionId)
    {
        if (ProgressionCatalog.FindCompanion(companionId) is null)
            throw new DomainException("Unknown companion.");
        if (Skills.Any(entry => entry.Id == $"companion:{companionId}")) return;

        Skills.Add(new SkillEntry { Id = $"companion:{companionId}", Rank = 1 });
        Skills.Add(new SkillEntry { Id = $"companion-xp:{companionId}", Rank = 0 });
    }

    public void FeedCompanion(string companionId, string materialId, int quantity)
    {
        if (quantity <= 0) throw new DomainException("Feed quantity must be positive.");
        if (!Skills.Any(entry => entry.Id == $"companion:{companionId}"))
            throw new DomainException("Companion is not unlocked.");
        ConsumeMaterial(materialId, quantity);

        var xpEntry = Skills.First(entry => entry.Id == $"companion-xp:{companionId}");
        var levelEntry = Skills.First(entry => entry.Id == $"companion:{companionId}");
        xpEntry.Rank += quantity * 25;
        while (xpEntry.Rank >= CompanionXpToNext(levelEntry.Rank))
        {
            xpEntry.Rank -= CompanionXpToNext(levelEntry.Rank);
            levelEntry.Rank++;
        }
    }

    public void SetCompanionActive(string companionId, bool active)
    {
        if (!Skills.Any(entry => entry.Id == $"companion:{companionId}"))
            throw new DomainException("Companion is not unlocked.");

        var id = $"active-companion:{companionId}";
        var existing = Skills.FirstOrDefault(entry => entry.Id == id);
        if (!active)
        {
            if (existing is not null) Skills.Remove(existing);
            return;
        }

        if (existing is not null) return;
        var activeCount = Skills.Count(entry => entry.Id.StartsWith("active-companion:", StringComparison.Ordinal));
        var maxActive = Level >= 20 ? 2 : 1;
        if (activeCount >= maxActive)
            throw new DomainException($"You can activate up to {maxActive} companion(s).");
        Skills.Add(new SkillEntry { Id = id, Rank = 1 });
    }

    public int BossVictoryCount(string dungeonId) =>
        Skills.FirstOrDefault(entry => entry.Id == $"boss:{dungeonId}")?.Rank ?? 0;

    public IReadOnlyList<StoryChapterState> GetStoryChapters()
    {
        var opened = Skills
            .Where(entry => entry.Id.StartsWith("story-opened:", StringComparison.Ordinal))
            .Select(entry => entry.Id["story-opened:".Length..])
            .ToHashSet(StringComparer.Ordinal);
        var completed = Skills
            .Where(entry => entry.Id.StartsWith("story-complete:", StringComparison.Ordinal))
            .Select(entry => entry.Id["story-complete:".Length..])
            .ToHashSet(StringComparer.Ordinal);
        foreach (var chapter in ProgressionCatalog.StoryChapters.Where(chapter => chapter.DungeonId is not null))
            if (BossVictoryCount(chapter.Id) > 0)
                completed.Add(chapter.Id);

        return ProgressionCatalog.StoryChapters.Select((chapter, index) =>
        {
            var previousCompleted = index == 0 ||
                completed.Contains(ProgressionCatalog.StoryChapters[index - 1].Id);
            var unlocked = chapter.DungeonId is not null &&
                Level >= chapter.RequiredLevel &&
                previousCompleted;
            return new StoryChapterState(
                chapter.Id,
                chapter.Number,
                chapter.Title,
                chapter.Subtitle,
                chapter.Location,
                chapter.Emoji,
                chapter.RequiredLevel,
                chapter.BossName,
                chapter.CompanionId,
                unlocked,
                opened.Contains(chapter.Id),
                completed.Contains(chapter.Id),
                chapter.Introduction,
                chapter.Ending,
                chapter.BossIntro,
                chapter.CompanionBackstory,
                chapter.EnemyLore);
        }).ToList();
    }

    public bool IsStoryIntroSeen() =>
        Skills.Any(entry => entry.Id == "story-intro-seen");

    public void MarkStoryIntroSeen()
    {
        if (!IsStoryIntroSeen())
            Skills.Add(new SkillEntry { Id = "story-intro-seen", Rank = 1 });
    }

    public void OpenStoryChapter(string chapterId)
    {
        var chapter = ProgressionCatalog.FindStoryChapter(chapterId)
                      ?? throw new DomainException("Unknown story chapter.");
        if (!GetStoryChapters().Any(entry => entry.Id == chapterId && entry.Unlocked))
            throw new DomainException("This story chapter is still locked.");
        var key = $"story-opened:{chapterId}";
        if (!Skills.Any(entry => entry.Id == key))
            Skills.Add(new SkillEntry { Id = key, Rank = 1 });
    }

    public void CompleteStoryChapter(string chapterId)
    {
        var chapter = ProgressionCatalog.FindStoryChapter(chapterId)
                      ?? throw new DomainException("Unknown story chapter.");
        if (chapter.DungeonId is null) return;
        var key = $"story-complete:{chapterId}";
        if (!Skills.Any(entry => entry.Id == key))
            Skills.Add(new SkillEntry { Id = key, Rank = 1 });
    }

    public bool CanEnterStoryDungeon(string dungeonId) =>
        GetStoryChapters().Any(chapter => chapter.Id == dungeonId && chapter.Unlocked);

    public void RecordBossVictory(DungeonDefinition dungeon)
    {
        var entry = Skills.FirstOrDefault(item => item.Id == $"boss:{dungeon.Id}");
        if (entry is null)
            Skills.Add(new SkillEntry { Id = $"boss:{dungeon.Id}", Rank = 1 });
        else
            entry.Rank++;
        UnlockCompanion(dungeon.CompanionId);
        AddMaterial(dungeon.MaterialId, dungeon.MaterialQuantity);
        CompleteStoryChapter(dungeon.Id);
    }

    public bool TryPhoenixRevive()
    {
        if (!Skills.Any(entry => entry.Id == "active-companion:ancient-phoenix")) return false;

        var cooldown = Skills.FirstOrDefault(entry => entry.Id.StartsWith("phoenix-cooldown:", StringComparison.Ordinal));
        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        if (cooldown is not null &&
            long.TryParse(cooldown.Id["phoenix-cooldown:".Length..], out var readyAt) &&
            readyAt > now)
            return false;

        if (cooldown is not null) Skills.Remove(cooldown);
        Skills.Add(new SkillEntry
        {
            Id = $"phoenix-cooldown:{now + 1800}",
            Rank = 1
        });
        CurrentHp = Math.Max(1, EffectiveStats().MaxHp / 3);
        return true;
    }

    public void Craft(CraftRecipe recipe)
    {
        foreach (var requirement in recipe.Materials)
            if (MaterialQuantity(requirement.Key) < requirement.Value)
                throw new DomainException($"Not enough {ProgressionCatalog.FindMaterial(requirement.Key)?.Name ?? "materials"}.");
        if (Gold < recipe.GoldCost)
            throw new DomainException($"You need {recipe.GoldCost} gold.");

        foreach (var requirement in recipe.Materials)
            ConsumeMaterial(requirement.Key, requirement.Value);
        Gold -= recipe.GoldCost;
        AddInventoryItem(new InventoryEntry
        {
            Id = Guid.NewGuid(),
            ItemTypeId = $"recipe:{recipe.Id}",
            Name = recipe.Name,
            Slot = recipe.Slot,
            Rarity = recipe.Rarity,
            Bonus = recipe.Bonus,
            Emoji = recipe.Emoji
        });
        ItemsFound++;
    }

    public Guid UpgradeItem(Guid itemId)
    {
        var item = FindInventory(itemId) ?? throw new DomainException("Item not found.");
        if (item.Slot is not (ItemSlot.Weapon or ItemSlot.Armor))
            throw new DomainException("Only weapons and armor can be upgraded.");

        var upgradeLevel = ItemUpgradeLevel(itemId);
        if (upgradeLevel >= 10)
            throw new DomainException("This item has reached its maximum upgrade level.");

        var cost = 100L * (upgradeLevel + 1);
        if (Gold < cost) throw new DomainException($"You need {cost} gold.");
        itemId = SplitInventoryItem(itemId);
        item = FindInventory(itemId)!;
        Gold -= cost;
        item.Bonus += Math.Max(1, (int)Math.Ceiling(item.Bonus * 0.10f));
        var entry = Skills.FirstOrDefault(skill => skill.Id == $"item-upgrade:{itemId}");
        if (entry is null)
            Skills.Add(new SkillEntry { Id = $"item-upgrade:{itemId}", Rank = 1 });
        else
            entry.Rank++;
        return itemId;
    }

    public int ItemUpgradeLevel(Guid itemId) =>
        Skills.FirstOrDefault(skill => skill.Id == $"item-upgrade:{itemId}")?.Rank ?? 0;

    public IReadOnlyDictionary<string, int> SalvageItem(Guid itemId, int quantity = 1)
    {
        var item = FindInventory(itemId) ?? throw new DomainException("Item not found.");
        if (item.Slot is not (ItemSlot.Weapon or ItemSlot.Armor))
            throw new DomainException("Only weapons and armor can be salvaged.");
        if (quantity <= 0 || quantity > item.Quantity)
            throw new DomainException("Choose a valid salvage quantity.");
        if (item.Id == Equipment.WeaponId || item.Id == Equipment.ArmorId)
            throw new DomainException("Unequip the item before salvaging it.");

        var materialId = item.Rarity switch
        {
            ItemRarity.Common or ItemRarity.Uncommon => "iron-ore",
            ItemRarity.Rare => "troll-hide",
            ItemRarity.Epic => "shadow-essence",
            ItemRarity.Legendary => "ancient-core",
            ItemRarity.Mythic or ItemRarity.Divine => "dragon-scale",
            _ => "iron-ore"
        };
        var materialPerItem = item.Rarity switch
        {
            ItemRarity.Common => 1,
            ItemRarity.Uncommon => 2,
            ItemRarity.Rare => 3,
            ItemRarity.Epic => 4,
            ItemRarity.Legendary => 6,
            ItemRarity.Mythic => 8,
            ItemRarity.Divine => 10,
            _ => 1
        };
        RemoveInventoryQuantity(item, quantity);
        var totalMaterial = checked(quantity * materialPerItem);
        AddMaterial(materialId, totalMaterial);
        return new Dictionary<string, int> { [materialId] = totalMaterial };
    }

    private static int CompanionXpToNext(int level) => 100 + level * 50;

    public void Prestige()
    {
        if (Level < 50) throw new DomainException("Reach level 50 to prestige.");
        PrestigeLevel++;
        Level = 1;
        Experience = 0;
        ExperienceToNext = ProgressionBalance.ExperienceForNextLevel(Level);
        Gold = Math.Max(Gold, 120);
        BaseStats = BuildBaseStatsForLevel(Class, Level, PrestigeLevel);
        CurrentHp = EffectiveStats().MaxHp;
        Raise(new PrestigeCompleted(Id, PrestigeLevel));
    }

    public InventoryEntry? FindInventory(Guid itemId) =>
        Inventory.FirstOrDefault(i => i.Id == itemId);

    public void Equip(Guid itemId)
    {
        var item = FindInventory(itemId) ?? throw new DomainException("Item not found.");
        if (item.Id == Equipment.WeaponId || item.Id == Equipment.ArmorId) return;
        if (item.Slot == ItemSlot.Weapon)
        {
            item = FindInventory(SplitInventoryItem(itemId, equipping: true))!;
            Equipment.WeaponId = item.Id;
        }
        else if (item.Slot == ItemSlot.Armor)
        {
            item = FindInventory(SplitInventoryItem(itemId, equipping: true))!;
            Equipment.ArmorId = item.Id;
        }
        else if (item.Slot == ItemSlot.Accessory) { /* optional third slot — wear as atk/def split */ }
        else throw new DomainException("Cannot equip this item type.");

        NormalizeInventoryStacks();
        if (OccupiedInventorySlots > InventoryCapacity)
            throw new DomainException("Free an inventory slot before changing this equipment slot.");
    }

    public void Unequip(ItemSlot slot)
    {
        var itemId = slot switch
        {
            ItemSlot.Weapon => Equipment.WeaponId,
            ItemSlot.Armor => Equipment.ArmorId,
            _ => null
        };
        switch (slot)
        {
            case ItemSlot.Weapon: Equipment.WeaponId = null; break;
            case ItemSlot.Armor: Equipment.ArmorId = null; break;
            default: throw new DomainException("Invalid equipment slot.");
        }
        if (itemId.HasValue) NormalizeInventoryStacks();
    }

    public WeaponFusionPlan PreviewWeaponFusion(IEnumerable<Guid> itemIds)
    {
        var selected = ResolveFusionItems(itemIds);
        var sourceRarity = selected[0].Rarity;
        var recipe = GetFusionRecipe(sourceRarity);
        if (selected.Count % recipe.RequiredCount != 0)
            throw new DomainException(
                $"Select weapons in groups of {recipe.RequiredCount} to produce multiple {recipe.ResultRarity} weapons.");

        var batchCount = selected.Count / recipe.RequiredCount;
        // The preview token normalizes selection order, so batch grouping must do the same.
        var orderedSelected = selected.OrderBy(item => item.Id).ToList();
        var materials = recipe.Materials.ToDictionary(
            requirement => requirement.Key,
            requirement => checked(requirement.Value * batchCount));
        foreach (var requirement in materials)
            if (MaterialQuantity(requirement.Key) < requirement.Value)
                throw new DomainException(
                    $"Not enough {ProgressionCatalog.FindMaterial(requirement.Key)?.Name ?? "materials"}.");

        var bonusMultiplier = recipe.RequiredCount == 3 ? 1.25f : 1.5f;
        var batchPlans = orderedSelected.Chunk(recipe.RequiredCount)
            .Select(batch =>
            {
                var highestBonus = batch.Max(item => item.Bonus);
                return new
                {
                    ResultName = GetFusionResultName(batch, recipe.ResultRarity),
                    ResultBonus = Math.Max(highestBonus + 1,
                        (int)Math.Ceiling(highestBonus * bonusMultiplier)),
                    GoldCost = recipe.GoldCost + batch.Sum(item => (long)item.Bonus) * 2
                };
            })
            .ToList();
        var outputs = batchPlans
            .GroupBy(batch => new { batch.ResultName, batch.ResultBonus })
            .Select(group => new WeaponFusionOutputPlan(
                group.Key.ResultName,
                recipe.ResultRarity,
                recipe.Emoji,
                group.Key.ResultBonus,
                group.Count()))
            .ToList();

        return recipe with
        {
            ResultName = outputs.Count == 1
                ? outputs[0].ResultName
                : $"{batchCount} {recipe.ResultRarity} weapons",
            ResultBonus = outputs.Max(output => output.ResultBonus),
            GoldCost = batchPlans.Sum(batch => batch.GoldCost),
            Materials = materials,
            Outputs = outputs
        };
    }

    public (InventoryEntry Result, WeaponFusionPlan Plan) FuseWeapons(IEnumerable<Guid> itemIds)
    {
        var (results, plan) = FuseWeaponsBatch(itemIds);
        return (results[0], plan);
    }

    public (IReadOnlyList<InventoryEntry> Results, WeaponFusionPlan Plan) FuseWeaponsBatch(IEnumerable<Guid> itemIds)
    {
        var selected = ResolveFusionItems(itemIds);
        var plan = PreviewWeaponFusion(itemIds);
        if (Gold < plan.GoldCost)
            throw new DomainException($"You need {plan.GoldCost} gold to fuse these weapons.");

        foreach (var requirement in plan.Materials)
            ConsumeMaterial(requirement.Key, requirement.Value);
        foreach (var group in selected.GroupBy(item => item.Id))
        {
            var item = group.First();
            RemoveInventoryQuantity(item, group.Count());
        }

        Gold -= plan.GoldCost;
        var results = new Dictionary<Guid, InventoryEntry>();
        foreach (var output in plan.Outputs ?? [])
        {
            var result = AddInventoryItem(new InventoryEntry
            {
                Id = Guid.NewGuid(),
                ItemTypeId = $"fusion:{(int)output.ResultRarity}:{output.ResultName}",
                Name = output.ResultName,
                Slot = ItemSlot.Weapon,
                Rarity = output.ResultRarity,
                Bonus = output.ResultBonus,
                Emoji = output.Emoji
            }, output.Quantity);
            results[result.Id] = result;
        }

        ItemsFound += plan.Outputs?.Sum(output => output.Quantity) ?? 0;
        return (results.Values.ToList(), plan);
    }

    private List<InventoryEntry> ResolveFusionItems(IEnumerable<Guid> itemIds)
    {
        var ids = itemIds?.ToList() ?? new List<Guid>();
        if (ids.Count < 2)
            throw new DomainException("Select at least two weapons to fuse.");

        var selected = ids.Select(id => FindInventory(id)
                ?? throw new DomainException("One or more selected weapons are no longer in your inventory."))
            .ToList();

        foreach (var selection in ids.GroupBy(id => id))
            if (selection.Count() > FindInventory(selection.Key)!.Quantity)
                throw new DomainException("The selected stack does not contain enough weapons.");

        if (selected.Any(item => item.Slot != ItemSlot.Weapon))
            throw new DomainException("Only weapons can be fused.");
        if (selected.Any(item => item.Id == Equipment.WeaponId))
            throw new DomainException("Unequip a weapon before fusing it.");
        if (selected.Any(item => ItemUpgradeLevel(item.Id) > 0 || GetEnchantment(item.Id) is not null))
            throw new DomainException("Upgraded or enchanted weapons cannot be fused.");
        if (selected.Select(item => item.Rarity).Distinct().Count() != 1)
            throw new DomainException("All selected weapons must have the same rarity.");

        return selected;
    }

    private static WeaponFusionPlan GetFusionRecipe(ItemRarity rarity) =>
        rarity switch
        {
            ItemRarity.Common => new(ItemRarity.Uncommon, "Uncommon Weapon", "⚔️", 0, 50, 3,
                new Dictionary<string, int>()),
            ItemRarity.Uncommon => new(ItemRarity.Rare, "Rare Weapon", "⚔️", 0, 100, 3,
                new Dictionary<string, int>()),
            ItemRarity.Rare => new(ItemRarity.Epic, "Epic Weapon", "⚔️", 0, 250, 3,
                new Dictionary<string, int>()),
            ItemRarity.Epic => new(ItemRarity.Legendary, "Legendary Weapon", "⚔️", 0, 600, 2,
                new Dictionary<string, int> { ["ancient-core"] = 2 }),
            ItemRarity.Legendary => new(ItemRarity.Mythic, "Mythic Weapon", "⚔️", 0, 1200, 2,
                new Dictionary<string, int> { ["ancient-core"] = 1 }),
            ItemRarity.Mythic => new(ItemRarity.Divine, "Divine Weapon", "⚔️", 0, 2500, 2,
                new Dictionary<string, int> { ["dragon-scale"] = 5 }),
            _ => throw new DomainException($"{rarity} weapons cannot be fused further.")
        };

    private static string GetFusionResultName(
        IReadOnlyList<InventoryEntry> selected, ItemRarity resultRarity)
    {
        var sourceName = selected[0].Name;
        if (selected.All(item => item.Name == sourceName))
        {
            if (sourceName == "David's Sling") return "Sling of the Giant Slayer";
            if (sourceName == "Sling of the Giant Slayer") return "Divine Shepherd's Sling";
            return $"{sourceName} Ascended";
        }

        return $"Ascended {resultRarity} Weapon";
    }

    public long SellItem(Guid itemId, int quantity = 1)
    {
        var item = FindInventory(itemId) ?? throw new DomainException("Item not found.");
        if (quantity <= 0 || quantity > item.Quantity)
            throw new DomainException("Choose a valid sell quantity.");
        RemoveInventoryQuantity(item, quantity);
        var price = 10 + item.Bonus * (item.Rarity switch
        {
            ItemRarity.Common => 2,
            ItemRarity.Uncommon => 4,
            ItemRarity.Rare => 8,
            ItemRarity.Epic => 14,
            ItemRarity.Legendary => 22,
            ItemRarity.Mythic => 30,
            ItemRarity.Divine => 40,
            ItemRarity.Cursed => 5,
            _ => 2
        });
        var totalPrice = checked(price * quantity);
        AddGold(totalPrice);
        return totalPrice;
    }

    public void DropItem(Guid itemId, int quantity = 1)
    {
        var item = FindInventory(itemId) ?? throw new DomainException("Item not found.");
        RemoveInventoryQuantity(item, quantity);
    }
}
