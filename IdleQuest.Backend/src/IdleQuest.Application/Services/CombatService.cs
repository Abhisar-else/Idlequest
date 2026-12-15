using IdleQuest.Application.DTOs;
using IdleQuest.Application.Interfaces.Repositories;
using IdleQuest.Application.Interfaces.Services;
using IdleQuest.Domain;
using IdleQuest.Domain.Aggregates;
using IdleQuest.Domain.Enums;
using IdleQuest.Domain.Progression;
using IdleQuest.Domain.Supporting;

namespace IdleQuest.Application.Services;

public sealed class CombatService : ICombatService
{
    private static Random Rng => Random.Shared;

    private readonly IPlayerRepository _players;
    private readonly IEnemyRepository _enemies;
    private readonly ICombatSessionRepository _sessions;
    private readonly IZoneRepository _zones;
    private readonly IItemRepository _items;
    private readonly IQuestRepository _quests;
    private readonly IDomainEventDispatcher _dispatcher;
    private readonly IGameHubNotifier _hub;
    private readonly ICacheService _cache;

    public CombatService(
        IPlayerRepository players,
        IEnemyRepository enemies,
        ICombatSessionRepository sessions,
        IZoneRepository zones,
        IItemRepository items,
        IQuestRepository quests,
        IDomainEventDispatcher dispatcher,
        IGameHubNotifier hub,
        ICacheService cache)
    {
        _players    = players;
        _enemies    = enemies;
        _sessions   = sessions;
        _zones      = zones;
        _items      = items;
        _quests     = quests;
        _dispatcher = dispatcher;
        _hub        = hub;
        _cache      = cache;
    }

    // ── StartAsync ──────────────────────────────────────────────────────────
    public async Task<CombatStateDto> StartAsync(Guid playerId, int zoneId, CancellationToken ct = default)
    {
        var player = await _players.GetByIdAsync(playerId, ct)
                     ?? throw new DomainException("Player not found.");
        var zone = await _zones.GetByIdAsync(zoneId, ct)
                   ?? throw new DomainException("Unknown zone.");

        if (player.Level < zone.RecommendedLevel - 5 && zone.Id > 1)
            throw new DomainException("You are too weak for this zone.");

        // ── FIX: Revive the player if they died ────────────────────────────
        // Root cause of the death loop: player.CurrentHp stays 0 in the DB
        // after a defeat. Every subsequent StartAsync then immediately fires
        // a defeat on the first enemy retaliation (Math.Max(0, 0 - dmg) = 0).
        // Solution: restore HP to 60 % of max on every new combat session.
        // This mirrors common idle-RPG design (AFK Arena, Idle Heroes) where
        // heroes fully restore before each fight so the game stays playable.
        if (player.CurrentHp <= 0)
        {
            var eff = player.EffectiveStats();
            player.CurrentHp = Math.Max(1, (int)(eff.MaxHp * 0.60f));
            // Persist the revive so the sidebar HP bar reflects reality
            await _players.UpdateAsync(player, ct);
            await _cache.RemoveAsync($"player:{playerId}", ct);
        }

        // Close any orphaned session still marked Ongoing
        var existing = await _sessions.GetActiveForPlayerAsync(playerId, ct);
        if (existing is not null)
        {
            existing.Result = CombatResult.Fled;
            await _sessions.UpdateAsync(existing, ct);
        }

        var enemy  = await _enemies.GetRandomForZoneAsync(zoneId, player.Level, ct);
        var scaledEnemy = CombatRules.ScaleNormalEnemy(
            enemy.Stats.MaxHp,
            enemy.Stats.Attack,
            enemy.Level,
            player.Level);
        var enemyLevel = scaledEnemy.Level;

        var session = new CombatSession
        {
            Id            = Guid.NewGuid(),
            PlayerId      = playerId,
            EnemyEntityId = enemy.Id,
            EnemyName     = enemy.Name,
            EnemyEmoji    = enemy.Emoji,
            EnemyLevel    = enemyLevel,
            EnemyHp       = scaledEnemy.MaxHp,
            EnemyMaxHp    = scaledEnemy.MaxHp,
            EnemyAttack   = scaledEnemy.Attack,
            ZoneId        = zoneId,
            Result        = CombatResult.Ongoing,
            Log           = new List<CombatLogLine>()
        };
        session.Log.Add(new CombatLogLine
        {
            At       = DateTime.UtcNow,
            Message  = $"Encountered {enemy.Name}!",
            Severity = "red"
        });

        await _sessions.AddAsync(session, ct);

        await _hub.NotifyPlayerAsync(playerId, "CombatStarted", new
        {
            sessionId = session.Id,
            enemyName = enemy.Name,
            enemyHp   = session.EnemyHp
        });

        return Map(session, player);
    }

    public async Task<CombatStateDto> StartDungeonAsync(
        Guid playerId, string dungeonId, CancellationToken ct = default)
    {
        var player = await _players.GetByIdAsync(playerId, ct)
                     ?? throw new DomainException("Player not found.");
        var dungeon = ProgressionCatalog.FindDungeon(dungeonId)
                      ?? throw new DomainException("Unknown dungeon.");
        if (player.Level < dungeon.RequiredLevel)
            throw new DomainException($"Reach level {dungeon.RequiredLevel} to enter this dungeon.");
        if (!player.CanEnterStoryDungeon(dungeonId))
            throw new DomainException("Complete the previous chapter before entering this dungeon.");

        if (player.CurrentHp <= 0)
        {
            player.CurrentHp = Math.Max(1, player.EffectiveStats().MaxHp / 2);
            await _players.UpdateAsync(player, ct);
        }

        var existing = await _sessions.GetActiveForPlayerAsync(playerId, ct);
        if (existing is not null)
        {
            existing.Result = CombatResult.Fled;
            await _sessions.UpdateAsync(existing, ct);
        }

        var waveCount = ProgressionCatalog.DungeonWaveCount(dungeonId);
        var session = new CombatSession
        {
            Id = Guid.NewGuid(),
            PlayerId = playerId,
            ZoneId = dungeon.ZoneId,
            DungeonId = dungeon.Id,
            WaveCount = waveCount,
            WaveNumber = waveCount > 0 ? 1 : 0,
            IsBoss = waveCount == 0,
            Result = CombatResult.Ongoing,
            Log = new List<CombatLogLine>()
        };

        if (waveCount > 0)
            {
            await LoadDungeonWaveEnemy(session, player, ct);
            session.Log.Add(new CombatLogLine
                {
                    At = DateTime.UtcNow,
                Message = $"Entered {dungeon.Name}. Wave 1 of {waveCount} begins; {dungeon.BossName} waits beyond the waves!",
                    Severity = "red"
            });
                }
        else
        {
            SetDungeonBoss(session, player, dungeon);
            session.Log.Add(new CombatLogLine
            {
                At = DateTime.UtcNow,
                Message = $"Entered {dungeon.Name}. {dungeon.BossName} awaits!",
                Severity = "red"
            });
            }

        await _sessions.AddAsync(session, ct);
        await _hub.NotifyPlayerAsync(playerId, "CombatStarted", new
        {
            sessionId = session.Id,
            enemyName = session.EnemyName,
            enemyHp = session.EnemyHp,
            isBoss = session.IsBoss,
            waveNumber = session.WaveNumber,
            waveCount = session.WaveCount
        });
        return Map(session, player);
    }

    // ── AttackAsync ─────────────────────────────────────────────────────────
    public async Task<CombatStateDto> AttackAsync(Guid sessionId, Guid playerId, CancellationToken ct = default)
    {
        var session = await _sessions.GetByIdAsync(sessionId, ct)
                      ?? throw new DomainException("Combat session not found.");

        if (session.PlayerId != playerId)
            throw new DomainException("Not your combat.");

        if (session.Result != CombatResult.Ongoing)
        {
            var stale = await _players.GetByIdAsync(playerId, ct);
            return Map(session, stale);
        }

        var player = await _players.GetByIdAsync(playerId, ct)
                     ?? throw new DomainException("Player not found.");
        var eff = player.EffectiveStats();

        // Player attacks
        var enchantmentId = player.Equipment.WeaponId is Guid weaponId
            ? player.GetEnchantment(weaponId)
            : null;
        var enchantment = enchantmentId is null
            ? null
            : ProgressionCatalog.FindEnchantment(enchantmentId);
        var attack = CombatRules.ResolvePlayerAttack(
            player.Class,
            eff,
            enchantment?.Id,
            session.EnemyName,
            Rng.NextDouble(),
            Rng.NextDouble(),
            Rng.NextDouble(),
            Rng.NextDouble());
        session.EnemyHp -= attack.TotalDamage;

        if (enchantment?.Id == "ice")
            session.EnemyAttack = Math.Max(1, (int)(session.EnemyAttack * 0.80f));

        session.Log.Add(new CombatLogLine
        {
            At       = DateTime.UtcNow,
            Message  = attack.Critical
                ? $"Critical hit for {attack.AttackDamage}!"
                : $"You hit for {attack.AttackDamage}",
            Severity = "orange"
        });
        if (attack.MagicDamage > 0)
        {
            session.Log.Add(new CombatLogLine
            {
                At = DateTime.UtcNow,
                Message = $"Arcane spell dealt {attack.MagicDamage} bonus damage",
                Severity = "sky"
            });
        }
        if (attack.EnchantmentDamage > 0)
        {
            session.Log.Add(new CombatLogLine
            {
                At = DateTime.UtcNow,
                Message = $"{enchantment!.Name} dealt {attack.EnchantmentDamage} {(
                    enchantment.Id == "fire" ? "burn" : "poison")} damage",
                Severity = "purple"
            });
        }
        if (attack.ChainDamage > 0)
        {
            session.Log.Add(new CombatLogLine
            {
                At = DateTime.UtcNow,
                Message = $"Lightning chained for {attack.ChainDamage} bonus damage",
                Severity = "sky"
            });
        }
        if (enchantment?.Id == "ice")
        {
            session.Log.Add(new CombatLogLine
            {
                At = DateTime.UtcNow,
                Message = "Ice slowed the enemy's attack.",
                Severity = "sky"
            });
        }

        if (session.EnemyHp <= 0)
        {
            // ── Victory ──────────────────────────────────────────────────
            session.EnemyHp = 0;

            var dungeon = ProgressionCatalog.FindDungeonByEnemyId(session.EnemyEntityId);
            if (session.WaveCount > 0 && !session.IsBoss && dungeon is null)
            {
                await CompleteDungeonWaveAsync(session, player, ct);
            }
            else
            {
                session.Result = CombatResult.Victory;
            var xp = dungeon?.XpReward ?? CombatRules.NormalExperienceReward(
                player.Level, session.EnemyLevel, Rng.NextDouble());
            var baseGold = dungeon?.GoldReward ?? 18 + Rng.Next(45) + session.EnemyLevel * 2;
            var gold = (long)Math.Round(baseGold * player.GoldMultiplier);

            player.GainExperience(xp);
            player.AddGold(gold);
            player.EnemiesSlain++;

            string? lootFound = null;
            string? materialFound = null;
            if (dungeon is not null)
            {
                player.RecordBossVictory(dungeon);
                materialFound = $"{dungeon.MaterialQuantity} {ProgressionCatalog.FindMaterial(dungeon.MaterialId)?.Name}";
                await AdvanceGatherQuests(player, dungeon.MaterialId, dungeon.MaterialQuantity, ct);
            }
            else
            {
                lootFound = await GrantRealLoot(player, ct);
                var materialDrop = GrantEnemyMaterial(player, session.EnemyName);
                materialFound = materialDrop.Message;
                if (materialDrop.MaterialId is not null)
                    await AdvanceGatherQuests(player, materialDrop.MaterialId, materialDrop.Quantity, ct);
            }
            await AdvanceCombatQuests(player, session.ZoneId, dungeon?.Id, ct);

            // FIX: also do a partial HP regen on victory so longer play
            // sessions feel rewarding, not punishing. Restores 20 % of max HP
            // (capped at full). This mirrors most idle RPGs' between-fight heal.
            var maxHp = player.EffectiveStats().MaxHp;
            player.CurrentHp = Math.Min(maxHp, player.CurrentHp + (int)(maxHp * 0.20f));

            await _players.UpdateAsync(player, ct);
            await _dispatcher.DispatchAsync(player.DomainEvents, ct);
            player.ClearEvents();

            await _hub.NotifyPlayerAsync(playerId, "CombatVictory", new
            {
                xpGained   = xp,
                goldGained = gold,
                lootCount  = lootFound is null ? 0 : 1,
                boss = dungeon is not null,
                companionUnlocked = dungeon?.CompanionId
            });

            var rewards = $"Victory! +{xp} XP, +{gold} Gold";
            if (lootFound is not null) rewards += $". Found {lootFound}";
            if (materialFound is not null) rewards += $". Gathered {materialFound}";
            session.Log.Add(new CombatLogLine
            {
                At       = DateTime.UtcNow,
                Message  = rewards,
                Severity = "emerald"
            });
        }
        }
        else
        {
            // ── Enemy retaliates ──────────────────────────────────────────
            var evades = Rng.NextDouble() < CombatRules.EvasionChance(player.Class, eff.Speed);
            var enemyDmg = evades
                ? 0
                : CombatRules.EnemyDamage(session.EnemyAttack, eff.Defense, Rng.Next(6),
                    player.Class, eff.MagicPower);
            player.CurrentHp = Math.Max(0, player.CurrentHp - enemyDmg);
            session.Log.Add(new CombatLogLine
            {
                At       = DateTime.UtcNow,
                Message  = evades ? "You evaded the enemy's attack!" : $"Enemy hits for {enemyDmg}",
                Severity = evades ? "sky" : "red"
            });

            if (player.CurrentHp <= 0)
            {
                if (player.TryPhoenixRevive())
                {
                    session.Log.Add(new CombatLogLine
                    {
                        At = DateTime.UtcNow,
                        Message = "Ancient Phoenix revived you!",
                        Severity = "purple"
                    });
                }
                else
                {
                    session.Result = CombatResult.Defeat;
                    player.CurrentHp = 0;

                    var penalty = (long)(player.Gold * 0.05);
                    player.Gold = Math.Max(0, player.Gold - penalty);

                    session.Log.Add(new CombatLogLine
                    {
                        At = DateTime.UtcNow,
                        Message = penalty > 0
                            ? $"Defeated! Lost {penalty} gold."
                            : "You were defeated...",
                        Severity = "red"
                    });
                }
            }

            await _players.UpdateAsync(player, ct);
        }

        await _sessions.UpdateAsync(session, ct);
        await _cache.RemoveAsync($"player:{playerId}", ct);

        var dto = Map(session, player);
        await _hub.NotifyPlayerAsync(playerId, "CombatUpdate", dto);
        return dto;
    }

    // ── FleeAsync ───────────────────────────────────────────────────────────
    public async Task<CombatStateDto> FleeAsync(Guid sessionId, Guid playerId, CancellationToken ct = default)
    {
        var session = await _sessions.GetByIdAsync(sessionId, ct)
                      ?? throw new DomainException("Combat session not found.");

        if (session.PlayerId != playerId)
            throw new DomainException("Not your combat.");

        session.Result = CombatResult.Fled;
        session.Log.Add(new CombatLogLine
        {
            At       = DateTime.UtcNow,
            Message  = "You fled from battle!",
            Severity = "amber"
        });

        await _sessions.UpdateAsync(session, ct);
        var player = await _players.GetByIdAsync(playerId, ct);
        return Map(session, player!);
    }

    // ── ClaimIdleRewardsAsync ───────────────────────────────────────────────
    public async Task<IdleRewardsDto> ClaimIdleRewardsAsync(Guid playerId, CancellationToken ct = default)
    {
        var player = await _players.GetByIdAsync(playerId, ct)
                     ?? throw new DomainException("Player not found.");
        var now     = DateTime.UtcNow;
        var offline = now - player.LastLoginAt;
        if (offline < TimeSpan.Zero) offline = TimeSpan.Zero;

        var capped = Math.Min(8.0, offline.TotalHours);
        var xp     = (long)(capped * CombatRules.IdleExperiencePerHour(player.Level));
        var gold = (long)(capped * (8 + player.Level * 2) * player.GoldMultiplier);

        player.GainExperience(xp);
        player.AddGold(gold);
        player.RecordLogin();

        // FIX: also fully restore HP when claiming idle rewards.
        // If the player died and comes back hours later, they should be
        // able to play — claiming idle rewards acts as a "rest" action.
        var maxHp = player.EffectiveStats().MaxHp;
        player.CurrentHp = maxHp;

        await _players.UpdateAsync(player, ct);
        await _dispatcher.DispatchAsync(player.DomainEvents, ct);
        player.ClearEvents();
        await _cache.RemoveAsync($"player:{playerId}", ct);

        return new IdleRewardsDto(xp, gold, capped);
    }

    // ── Private helpers ─────────────────────────────────────────────────────

    private async Task CompleteDungeonWaveAsync(
        CombatSession session, Player player, CancellationToken ct)
    {
        var xp = CombatRules.NormalExperienceReward(player.Level, session.EnemyLevel, Rng.NextDouble());
        var gold = (long)Math.Round((18 + Rng.Next(45) + session.EnemyLevel * 2) * player.GoldMultiplier);
        player.GainExperience(xp);
        player.AddGold(gold);
        player.EnemiesSlain++;

        var loot = await GrantRealLoot(player, ct);
        var material = GrantEnemyMaterial(player, session.EnemyName);
        if (material.MaterialId is not null)
            await AdvanceGatherQuests(player, material.MaterialId, material.Quantity, ct);
        await AdvanceCombatQuests(player, session.ZoneId, null, ct);

        var maxHp = player.EffectiveStats().MaxHp;
        player.CurrentHp = Math.Min(maxHp, player.CurrentHp + Math.Max(1, (int)(maxHp * 0.10f)));

        var dungeon = ProgressionCatalog.FindDungeon(session.DungeonId!)
            ?? throw new DomainException("The active dungeon no longer exists.");
        string transition;
        if (session.WaveNumber < session.WaveCount)
        {
            session.WaveNumber++;
            await LoadDungeonWaveEnemy(session, player, ct);
            transition = $"Wave {session.WaveNumber} of {session.WaveCount} begins. Encountered {session.EnemyName}!";
        }
        else
        {
            SetDungeonBoss(session, player, dungeon);
            transition = $"All {session.WaveCount} waves are clear. {dungeon.BossName} enters the battle!";
        }

        var rewardMessage = $"Wave cleared! +{xp} XP, +{gold} Gold.";
        if (loot is not null) rewardMessage += $" Found {loot}.";
        if (material.Message is not null) rewardMessage += $" Gathered {material.Message}.";
        session.Log.Add(new CombatLogLine
        {
            At = DateTime.UtcNow,
            Message = rewardMessage + " " + transition,
            Severity = "emerald"
        });

        await _players.UpdateAsync(player, ct);
        await _dispatcher.DispatchAsync(player.DomainEvents, ct);
        player.ClearEvents();
    }

    private async Task LoadDungeonWaveEnemy(
        CombatSession session, Player player, CancellationToken ct)
    {
        var enemy = await _enemies.GetRandomForZoneAsync(session.ZoneId, player.Level, ct);
        var scaled = CombatRules.ScaleNormalEnemy(
            enemy.Stats.MaxHp, enemy.Stats.Attack, enemy.Level, player.Level);
        session.EnemyEntityId = enemy.Id;
        session.EnemyName = enemy.Name;
        session.EnemyEmoji = enemy.Emoji;
        session.EnemyLevel = scaled.Level;
        session.EnemyHp = scaled.MaxHp;
        session.EnemyMaxHp = scaled.MaxHp;
        session.EnemyAttack = scaled.Attack;
        session.IsBoss = false;
    }

    private static void SetDungeonBoss(
        CombatSession session, Player player, DungeonDefinition dungeon)
    {
        var bossStats = CombatRules.ScaleBossForClass(
            dungeon.BossHp, dungeon.BossAttack, player.Level, player.Class);
        session.EnemyEntityId = ProgressionCatalog.GetBossId(dungeon.Id);
        session.EnemyName = dungeon.BossName;
        session.EnemyEmoji = dungeon.BossEmoji;
        session.EnemyLevel = dungeon.RequiredLevel;
        session.EnemyHp = bossStats.MaxHp;
        session.EnemyMaxHp = bossStats.MaxHp;
        session.EnemyAttack = bossStats.Attack;
        session.IsBoss = true;
    }

    private async Task<string?> GrantRealLoot(Player player, CancellationToken ct)
    {
        if (Rng.NextDouble() > 0.45) return null;

        var allItems = await _items.GetAllAsync(ct);
        var eligibleItems = allItems
            .Where(item => IsRarityUnlocked(item.Rarity, player.Level))
            .ToList();
        if (eligibleItems.Count == 0) return null;

        var rarityWeights = new Dictionary<ItemRarity, int>
        {
            [ItemRarity.Common] = 60,
            [ItemRarity.Uncommon] = 30,
            [ItemRarity.Rare] = 20,
            [ItemRarity.Epic] = 12,
            [ItemRarity.Legendary] = 8,
            [ItemRarity.Mythic] = 4,
            [ItemRarity.Divine] = 2,
            [ItemRarity.Cursed] = 2
        };
        var availableRarities = eligibleItems
            .Select(item => item.Rarity)
            .Distinct()
            .ToList();
        var totalWeight = availableRarities.Sum(rarity => rarityWeights[rarity]);
        var rarityRoll = Rng.Next(totalWeight);
        var selectedRarity = availableRarities[0];
        foreach (var rarity in availableRarities)
        {
            rarityRoll -= rarityWeights[rarity];
            if (rarityRoll < 0)
            {
                selectedRarity = rarity;
                break;
            }
        }

        var rarityItems = eligibleItems.Where(item => item.Rarity == selectedRarity).ToList();
        var template = rarityItems[Rng.Next(rarityItems.Count)];
        var inventoryItem = new InventoryEntry
        {
            Id     = Guid.NewGuid(),
            ItemTypeId = $"catalog:{template.Id:N}",
            Name   = template.Name,
            Slot   = template.Slot,
            Rarity = template.Rarity,
            Bonus  = template.StatBonus.Attack + template.StatBonus.Defense
                     + template.StatBonus.MaxHp / 10,
            Emoji  = template.Emoji
        };
        if (!player.HasInventorySpaceFor(inventoryItem)) return null;
        player.AddInventoryItem(inventoryItem);
        player.ItemsFound++;
        return template.Name;
    }

    private static (string? Message, string? MaterialId, int Quantity) GrantEnemyMaterial(Player player, string enemyName)
    {
        var materialId = ProgressionCatalog.MaterialForEnemy(enemyName);
        if (materialId is null || Rng.NextDouble() > 0.65) return (null, null, 0);

        var quantity = 1 + Rng.Next(3);
        player.AddMaterial(materialId, quantity);
        var material = ProgressionCatalog.FindMaterial(materialId);
        return ($"{quantity} {material?.Name ?? "materials"}", materialId, quantity);
    }

    private static bool IsRarityUnlocked(ItemRarity rarity, int level) => rarity switch
    {
        ItemRarity.Common or ItemRarity.Uncommon => true,
        ItemRarity.Rare => level >= 5,
        ItemRarity.Epic => level >= 15,
        ItemRarity.Cursed => level >= 25,
        ItemRarity.Legendary => level >= 27,
        ItemRarity.Mythic => level >= 35,
        ItemRarity.Divine => level >= 40,
        _ => false
    };

    private async Task AdvanceCombatQuests(Player player, int zoneId, string? dungeonId, CancellationToken ct)
    {
        if (player.ActiveQuests.Count == 0) return;

        foreach (var state in player.ActiveQuests.Where(q => !q.Completed))
        {
            var quest = await _quests.GetByIdAsync(state.QuestId, ct);
            if (quest is null) continue;

            var objective = quest.Objectives.FirstOrDefault();
            if (objective is null) continue;
            var objectiveParts = objective.Id.Split(':', 2);
            var objectiveType = objectiveParts[0];
            var scope = objectiveParts.Length == 2 ? objectiveParts[1] : null;

            var matches = objectiveType switch
            {
                "kill" => scope is null || scope == zoneId.ToString(),
                "boss" => dungeonId is not null && scope == dungeonId,
                _ => false
            };
            if (!matches) continue;

            state.Progress = Math.Min(objective.TargetAmount, state.Progress + 1);
            if (state.Progress >= objective.TargetAmount)
                state.Completed = true;
        }
    }

    private async Task AdvanceGatherQuests(
        Player player, string materialId, int quantity, CancellationToken ct)
    {
        if (quantity <= 0 || player.ActiveQuests.Count == 0) return;

        foreach (var state in player.ActiveQuests.Where(quest => !quest.Completed))
        {
            var quest = await _quests.GetByIdAsync(state.QuestId, ct);
            var objective = quest?.Objectives.FirstOrDefault();
            if (objective is null || objective.Id != $"gather:{materialId}") continue;

            state.Progress = Math.Min(objective.TargetAmount, state.Progress + quantity);
            if (state.Progress >= objective.TargetAmount)
                state.Completed = true;
        }
    }

    private static CombatStateDto Map(CombatSession s, Player? p)
    {
        var eff = p?.EffectiveStats();
        var log = s.Log
                    .OrderByDescending(l => l.At)
                    .Take(12)
                    .Select(l => l.Message)
                    .ToList();

        return new CombatStateDto(
            s.Id,
            s.EnemyEntityId,
            s.EnemyName,
            s.EnemyEmoji,
            s.EnemyLevel,
            s.EnemyHp,
            s.EnemyMaxHp,
            p?.CurrentHp ?? 0,
            eff?.MaxHp   ?? 0,
            s.Result,
            log,
            s.WaveNumber,
            s.WaveCount,
            s.IsBoss);
    }
}
