using IdleQuest.Domain.Enums;
using IdleQuest.Domain.Supporting;

namespace IdleQuest.Domain.Progression;

public static class ProgressionCatalog
{
    public static IReadOnlyList<MaterialEntry> Materials { get; } =
    [
        new("goblin-tooth", "Goblin Tooth", "🦷", 0),
        new("troll-hide", "Troll Hide", "🟫", 0),
        new("ancient-core", "Ancient Core", "💎", 0),
        new("dragon-scale", "Dragon Scale", "🐉", 0),
        new("iron-ore", "Iron Ore", "⛓️", 0),
        new("fire-essence", "Fire Essence", "🔥", 0),
        new("ice-essence", "Ice Essence", "❄️", 0),
        new("lightning-essence", "Lightning Essence", "⚡", 0),
        new("holy-essence", "Holy Essence", "✨", 0),
        new("shadow-essence", "Shadow Essence", "🌑", 0),
        new("poison-essence", "Poison Essence", "☠️", 0)
    ];

    public static IReadOnlyList<CraftRecipe> Recipes { get; } =
    [
        new("shadowfang-sword", "Shadowfang Sword", "🗡️", ItemSlot.Weapon,
            ItemRarity.Epic, 35, 500,
            new Dictionary<string, int> { ["shadow-essence"] = 10, ["iron-ore"] = 5 }),
        new("trollhide-armor", "Trollhide Armor", "🥋", ItemSlot.Armor,
            ItemRarity.Rare, 28, 400,
            new Dictionary<string, int> { ["troll-hide"] = 8, ["iron-ore"] = 4 }),
        new("dragonsteel-blade", "Dragonsteel Blade", "⚔️", ItemSlot.Weapon,
            ItemRarity.Legendary, 65, 2000,
            new Dictionary<string, int> { ["dragon-scale"] = 8, ["ancient-core"] = 5 }),
        new("guardian-plate", "Guardian Plate", "🛡️", ItemSlot.Armor,
            ItemRarity.Legendary, 55, 1800,
            new Dictionary<string, int> { ["ancient-core"] = 8, ["troll-hide"] = 10 })
    ];

    public static IReadOnlyList<CompanionDefinition> Companions { get; } =
    [
        new("forest-wolf", "Forest Wolf", "🐺", "+8% attack", "Forest Guardian"),
        new("shadow-raven", "Shadow Raven", "🐦‍⬛", "+10% gold", "Shadow Tyrant"),
        new("baby-drake", "Baby Drake", "🐲", "+12% critical damage", "Dragon King"),
        new("guardian-angel", "Guardian Angel", "😇", "+10% defense", "Divine Sentinel"),
        new("ancient-phoenix", "Ancient Phoenix", "🔥", "Revive once per 30-minute cooldown", "Phoenix Sovereign")
    ];

    public static IReadOnlyList<DungeonDefinition> Dungeons { get; } =
    [
        new("forest-guardian", "Whispering Woods Raid", "🌲", 5, "4-5", "First boss; a moderate endurance fight.", 1,
            "Forest Guardian", "🐻", 310, 25, ProgressionBalance.ExperienceForNextLevel(5), 260, "forest-wolf", "goblin-tooth", 4),
        new("shadow-tyrant", "Shadow Forest Raid", "🌑", 12, "10-12", "Harder hits and a longer battle.", 2,
            "Shadow Tyrant", "🦇", 1150, 24, ProgressionBalance.ExperienceForNextLevel(12), 620, "shadow-raven", "shadow-essence", 6),
        new("dragon-king", "Dragon Peaks Raid", "🏔️", 30, "27-30", "Heavy attacks reward strong defense.", 4,
            "Dragon King", "🐉", 2000, 56, ProgressionBalance.ExperienceForNextLevel(30), 1600, "baby-drake", "dragon-scale", 8),
        new("divine-sentinel", "Cursed Ruins Raid", "🏛️", 42, "40-42", "A dangerous endurance fight.", 3,
            "Divine Sentinel", "👼", 3200, 66, ProgressionBalance.ExperienceForNextLevel(42), 2400, "guardian-angel", "ancient-core", 8),
        new("phoenix-sovereign", "Mythic Ember Dungeon", "🔥", 45, "45+", "The toughest current boss; prepare for a long fight.", 4,
            "Phoenix Sovereign", "🔥", 3500, 70, ProgressionBalance.ExperienceForNextLevel(45), 3800, "ancient-phoenix", "dragon-scale", 12)
    ];

    public static IReadOnlyList<EnchantmentDefinition> Enchantments { get; } =
    [
        new("fire", "Fire", "of Cinder", "🔥", "Burns enemies for extra damage", "fire-essence", 3, 300),
        new("ice", "Ice", "of Frost", "❄️", "Slows enemies and reduces their attack", "ice-essence", 3, 300),
        new("lightning", "Lightning", "of Thunder", "⚡", "Chance to chain extra damage", "lightning-essence", 3, 350),
        new("holy", "Holy", "of Divine Light", "✨", "Bonus damage against undead and demons", "holy-essence", 4, 500),
        new("shadow", "Shadow", "of Nightfall", "🌑", "Increases critical damage", "shadow-essence", 3, 400),
        new("poison", "Poison", "of Venom", "☠️", "Deals damage over time", "poison-essence", 3, 350)
    ];

    public static IReadOnlyList<WeaponSetDefinition> WeaponSets { get; } =
    [
        new("shepherds-valor", "Shepherd's Valor",
            "Inspired by David's sling and Goliath's sword in 1 Samuel 17.",
            ["David's Sling", "Sword of Goliath", "Shield of Faith"],
            5, 12, 8, 0.03f),
        new("moses-covenant", "Moses' Covenant",
            "Inspired by Moses' staff, the Ark, and the covenant imagery of Exodus.",
            ["Staff of Moses", "Ark of the Covenant", "Flaming Sword of Eden"],
            6, 15, 10, 0.04f),
        new("word-and-light", "Word and Light",
            "Inspired by the sword of the Spirit and the Word in Ephesians 6:17 and Hebrews 4:12.",
            ["Seraphic Edge", "Flaming Sword of Eden", "Excalibur"],
            8, 18, 12, 0.05f)
    ];

    public static IReadOnlyList<StoryChapterDefinition> StoryChapters { get; } =
    [
        new("forest-guardian", "I", "The Whispering Woods", "The Awakening",
            "Whispering Woods", "🌲", 5, "forest-guardian", "Forest Guardian",
            "forest-wolf",
            "The world has forgotten the light. Your journey has not. You begin with a Rusty Sword, a Cloth Tunic, and the determination to survive.",
            "The guardian falls to its knees. The darkness leaves its body, revealing a small wolf hiding behind the ancient throne. It approaches you, sensing that your journey has only begun.",
            "The forest remembers every warrior who has fallen.",
            "The last protector of the Whispering Woods.",
            "Goblin Scouts and Forest Trolls roam the woods, carrying fragments of the guardian's broken covenant."),
        new("shadow-tyrant", "II", "The Shadow Forest", "The First Fragment",
            "Shadow Forest", "🌑", 12, "shadow-tyrant", "Shadow Tyrant",
            "shadow-raven",
            "Beyond the woods lies a forest where sunlight has not reached for a hundred years. The souls of fallen warriors wander endlessly.",
            "As the tyrant disappears, a raven descends from the darkness. It carries a fragment of an ancient map. Dragon Peaks waits beyond the forgotten runes.",
            "Your shadow will be the last thing you see.",
            "A messenger who remembers the forgotten souls.",
            "Shadow Wraiths stalk the forest, feeding on memories stolen from fallen warriors."),
        new("dragon-king", "III", "Dragon Peaks", "The Dragon's Oath",
            "Dragon Peaks", "🏔️", 30, "dragon-king", "Dragon King",
            "baby-drake",
            "The third seal lies beyond the mountains, guarded by creatures older than human kingdoms.",
            "The dragon's flames disappear. A young drake emerges from the ashes, believing you may be the last person capable of saving its kind.",
            "No mortal has ever conquered the skies.",
            "The final descendant of the ancient dragons.",
            "Young Drakes guard the mountain paths and remember the old oath of the skies."),
        new("divine-sentinel", "IV", "The Cursed Ruins", "The Sacred Gate",
            "Cursed Ruins", "🏛️", 42, "divine-sentinel", "Divine Sentinel",
            "guardian-angel",
            "The fourth seal is hidden in a kingdom that once stood closest to the heavens. Its people became afraid when the Hollow King promised eternal life.",
            "The sentinel lowers its weapon. For the first time in centuries, the temple doors open. The final seal belongs to the one who began this darkness.",
            "Only the worthy may approach the sacred gate.",
            "A celestial warrior who abandoned heaven to protect humanity.",
            "Ruin Guardians still kneel before a throne that no longer answers."),
        new("phoenix-sovereign", "V", "The Mythic Ember", "The Final Flame",
            "Mythic Ember", "🔥", 45, "phoenix-sovereign", "Phoenix Sovereign",
            "ancient-phoenix",
            "At the edge of the known world stands the Mythic Ember, where time itself has stopped.",
            "The phoenix spreads its wings, illuminating the heavens. It offers you the final fragment of the ancient map.",
            "I have watched a thousand heroes rise. You are different.",
            "A creature that remembers every age of the world.",
            "The Ember is guarded by beings forged from the first fire and the last memory."),
        new("hollow-throne", "VI", "The Hollow Throne", "The Final Covenant",
            "The Hollow Throne", "👑", 50, null, "The Hollow King",
            "",
            "The five guardians were never the true enemy. They protected the path to the Hollow Throne.",
            "The Hollow King raises his hand, but the Last Chronicler steps between you. \"I was the first guardian,\" he says. \"I watched every hero arrive, and I chose you to reveal the truth.\"",
            "The Hollow King awaits beyond the Seven Seals. The Last Chronicler has been guiding you from the beginning.",
            "The first guardian of the Seven Seals, and the voice that guided your pilgrimage.",
            "The Hollow King remains locked until the final campaign is implemented.")
    ];

    public static MaterialEntry? FindMaterial(string id) =>
        Materials.FirstOrDefault(material => material.Id == id);

    public static CraftRecipe? FindRecipe(string id) =>
        Recipes.FirstOrDefault(recipe => recipe.Id == id);

    public static CompanionDefinition? FindCompanion(string id) =>
        Companions.FirstOrDefault(companion => companion.Id == id);

    public static DungeonDefinition? FindDungeon(string id) =>
        Dungeons.FirstOrDefault(dungeon => dungeon.Id == id);

    public static EnchantmentDefinition? FindEnchantment(string id) =>
        Enchantments.FirstOrDefault(enchantment => enchantment.Id == id);

    public static WeaponSetDefinition? FindWeaponSet(string id) =>
        WeaponSets.FirstOrDefault(set => set.Id == id);

    public static StoryChapterDefinition? FindStoryChapter(string id) =>
        StoryChapters.FirstOrDefault(chapter => chapter.Id == id);

    public static DungeonDefinition? FindDungeonByEnemyId(Guid enemyId) =>
        Dungeons.FirstOrDefault(dungeon => GetBossId(dungeon.Id) == enemyId);

    public static int DungeonWaveCount(string dungeonId) => dungeonId switch
    {
        "divine-sentinel" => 3,
        "phoenix-sovereign" => 4,
        _ => 0
    };

    public static Guid GetBossId(string dungeonId) => dungeonId switch
    {
        "forest-guardian" => Guid.Parse("10000000-0000-0000-0000-000000000001"),
        "shadow-tyrant" => Guid.Parse("10000000-0000-0000-0000-000000000002"),
        "dragon-king" => Guid.Parse("10000000-0000-0000-0000-000000000003"),
        "divine-sentinel" => Guid.Parse("10000000-0000-0000-0000-000000000004"),
        "phoenix-sovereign" => Guid.Parse("10000000-0000-0000-0000-000000000005"),
        _ => throw new ArgumentOutOfRangeException(nameof(dungeonId))
    };

    public static string? MaterialForEnemy(string enemyName) => enemyName switch
    {
        "Goblin Scout" => "goblin-tooth",
        "Forest Troll" => "troll-hide",
        "Moss Sprite" => "iron-ore",
        "Moon Bat" => "shadow-essence",
        "Shadow Wraith" => "shadow-essence",
        "Vampire Thrall" => "shadow-essence",
        "Blood Crow" => "shadow-essence",
        "Ruin Guardian" => "ancient-core",
        "Crypt Vampire" => "holy-essence",
        "Bone Knight" => "ancient-core",
        "Young Drake" => "dragon-scale",
        "Frost Wyrm" => "dragon-scale",
        "Nightmare Harpy" => "poison-essence",
        _ => null
    };
}

public sealed record CompanionDefinition(
    string Id,
    string Name,
    string Emoji,
    string Ability,
    string UnlockBoss);
