using IdleQuest.Domain.Enums;
using IdleQuest.Domain.Supporting;

namespace IdleQuest.Domain.Progression;

public static class ProgressionCatalog
{
    public static IReadOnlyList<MaterialEntry> Materials { get; } =
    [
        new("goblin-tooth", "Goblin Tooth", "🦷", 0),
        new("troll-hide", "Troll Hide", "🟫", 0),
        new("shadow-essence", "Shadow Essence", "🌑", 0),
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
        new("forest-guardian", "Whispering Woods Raid", "🌲", 1, 1,
            "Forest Guardian", "🐻", 320, 22, 320, 260, "forest-wolf", "goblin-tooth", 4),
        new("shadow-tyrant", "Shadow Forest Raid", "🌑", 8, 2,
            "Shadow Tyrant", "🦇", 760, 42, 720, 620, "shadow-raven", "shadow-essence", 6),
        new("dragon-king", "Dragon Peaks Raid", "🏔️", 27, 4,
            "Dragon King", "🐉", 2200, 82, 1800, 1600, "baby-drake", "dragon-scale", 8),
        new("divine-sentinel", "Cursed Ruins Raid", "🏛️", 40, 3,
            "Divine Sentinel", "👼", 3400, 105, 2800, 2400, "guardian-angel", "ancient-core", 8),
        new("phoenix-sovereign", "Mythic Ember Dungeon", "🔥", 45, 4,
            "Phoenix Sovereign", "🔥", 5200, 135, 4200, 3800, "ancient-phoenix", "dragon-scale", 12)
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

    public static DungeonDefinition? FindDungeonByEnemyId(Guid enemyId) =>
        Dungeons.FirstOrDefault(dungeon => GetBossId(dungeon.Id) == enemyId);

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
        "Shadow Wraith" => "shadow-essence",
        "Ruin Guardian" => "ancient-core",
        "Young Drake" => "dragon-scale",
        _ => null
    };
}

public sealed record CompanionDefinition(
    string Id,
    string Name,
    string Emoji,
    string Ability,
    string UnlockBoss);
