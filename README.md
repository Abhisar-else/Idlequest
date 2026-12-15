# IdleQuest

Idle RPG with a **.NET 8** backend (clean architecture: Domain → Application → Infrastructure → API) and a **vanilla front-end** (`IdleQuest.Backend/src/IdleQuest.API/wwwroot/index.html` + Tailwind).

---

## Repository layout

```
├── IdleQuest.Backend/
│   ├── IdleQuest.sln
│   ├── global.json            # SDK: .NET 8 (roll-forward)
│   ├── docker-compose.yml     # Optional local Redis
│   ├── DEPENDENCIES.txt       # What to install (SDK, Docker, etc.)
│   ├── run-api.cmd            # Windows: start API
│   └── src/
│       ├── IdleQuest.Domain/          # Aggregates, value objects, domain events
│       ├── IdleQuest.Application/     # DTOs, interfaces, application services
│       ├── IdleQuest.Infrastructure/  # EF Core, JWT, cache, SignalR, seed
│       └── IdleQuest.API/             # Controllers, middleware, Program.cs
```

---

## What you need installed

| Requirement | Notes |
|-------------|--------|
| **.NET 8 SDK** | [Download](https://dotnet.microsoft.com/download/dotnet/8.0) — `dotnet --version` should show `8.0.x`. |
| **NuGet packages** | Restored automatically on `dotnet build` / `dotnet run` (no manual install). |

**Optional:** **Docker** + `docker compose up -d` in `IdleQuest.Backend` for **Redis** (see `docker-compose.yml`). If `ConnectionStrings:Redis` is empty, the API uses **in-memory** distributed cache and still runs on a single machine.

**Optional:** `dotnet dev-certs https --trust` for trusted HTTPS in development.

Details: `IdleQuest.Backend/DEPENDENCIES.txt`.

---

## Run the API

```bash
cd IdleQuest.Backend
dotnet run --project src/IdleQuest.API
```

Or on Windows: double-click `IdleQuest.Backend/run-api.cmd`.

- **HTTP / HTTPS** ports are shown in the console; defaults are in `src/IdleQuest.API/Properties/launchSettings.json` (e.g. `http://localhost:5098`, `https://localhost:7098`).
- **Swagger** (OpenAPI) is enabled only in **Development** — open `/swagger` on the HTTPS or HTTP base URL.
- **Health:** `GET /health` (no auth).
- **Database:** **SQLite** file `idlequest.db` is created in the **current working directory** when the API runs (EF Core `EnsureCreated` + **seed** on startup: zones, enemies, items, merchant NPC, sample quests).

Configuration: `IdleQuest.Backend/src/IdleQuest.API/appsettings.json` (`ConnectionStrings:IdleQuest`, `Jwt`, `AllowedOrigins`).

Set a unique JWT signing key before starting the API:

```bash
cd IdleQuest.Backend/src/IdleQuest.API
dotnet user-secrets init
dotnet user-secrets set "Jwt:SecretKey" "<your-32+-character-secret>"
```

---

## Architecture (implemented)

```
┌─────────────────────────┐
│  Browser UI (optional) │   index.html / Live Server / VS Code
└────────────┬────────────┘
             │  HTTPS + JWT (Bearer)     │  WebSocket (SignalR)
             ▼                             ▼
┌────────────────────────────────────────────────────────────┐
│  IdleQuest.API — controllers, JWT, CORS, Swagger (dev),    │
│  ExceptionHandlingMiddleware → DomainException → HTTP 400   │
└────────────────────────────┬───────────────────────────────┘
                             │
┌────────────────────────────▼───────────────────────────────┐
│  Application — PlayerAppService, CombatService, WorldService,
│  InventoryService, QuestAppService, SaveLoadService, NpcAppService,
│  IDomainEventDispatcher, DTOs                               │
└──────────────┬─────────────────────────────┬─────────────┘
               │                               │
┌──────────────▼──────────────┐   ┌────────────▼──────────────┐
│  Domain                     │   │  Infrastructure          │
│  Player, Enemy, Quest, …    │   │  EF Core SQLite          │
│  StatBlock, DomainEvent     │   │  JWT + BCrypt            │
│                             │   │  Redis or memory cache    │
│                             │   │  SignalR GameHub + notifier │
│                             │   │  Repositories, seed       │
└─────────────────────────────┘   └───────────────────────────┘
```

**SignalR:** Hub URL `/hubs/game`. Pass the JWT as query **`access_token`** (same token as `Authorization: Bearer`).

**Redis:** If `ConnectionStrings:Redis` is set, StackExchange Redis is used for **distributed cache** and optionally **SignalR scale-out** (`AddStackExchangeRedis` on the SignalR builder in `Program.cs`).

**Design notes**

- **DDD-style** aggregates and **domain events** (`PlayerLeveledUp`, `PrestigeCompleted`) with handlers that push SignalR notifications where wired.
- **`StatBlock`** composes with **`Add()`** for effective stats.
- **Idle rewards:** `POST /api/combat/idle-rewards` uses `LastLoginAt`, capped at **8 hours** of simulated offline gains (no separate background “auto-save every 2 minutes” worker in this repo).

---

## API endpoints

Base URL example: `http://localhost:5098/api` (adjust to your run output).

| Method | Path | Auth |
|--------|------|------|
| POST | `/auth/register` | Body: `username`, `password`, `heroName`, **`class`** (JSON property name is `class`) |
| POST | `/auth/login` | Returns JWT + `refreshToken` |
| POST | `/auth/guest` | Creates or restores a browser guest hero; returns JWT + `guestId` |
| POST | `/auth/refresh` | Body: `{ "refreshToken": "..." }` |
| GET | `/player/me` | Bearer |
| PATCH | `/player/me/rename` | Body: `{ "name": "..." }` |
| PATCH | `/player/me/class` | Body: `{ "class": "Warrior" }` |
| POST | `/player/me/prestige` | Bearer |
| GET | `/player/leaderboard` | Public |
| GET | `/inventory` | Bearer |
| POST | `/inventory/equip/{itemId}` | Bearer |
| DELETE | `/inventory/equip/{slot}` | `slot` = `weapon` or `armor` |
| POST | `/inventory/{itemId}/sell?quantity=2` | Bearer; `quantity` defaults to 1 |
| POST | `/inventory/{itemId}/drop?quantity=2` | Bearer; `quantity` defaults to 1 |
| POST | `/inventory/fusion/preview` | Bearer; body `{ "itemIds": [...] }` |
| POST | `/inventory/fusion` | Bearer; body `{ "itemIds": [...] }` |
| GET | `/progression` | Bearer |
| POST | `/progression/craft` | Bearer; body `{ "recipeId": "..." }` |
| POST | `/progression/upgrade` | Bearer; body `{ "itemId": "..." }` |
| POST | `/progression/salvage` | Bearer; body `{ "itemId": "...", "quantity": 1 }` |
| POST | `/progression/companions/feed` | Bearer; body `{ "companionId": "...", "materialId": "...", "quantity": 1 }` |
| POST | `/progression/companions/active` | Bearer; body `{ "companionId": "...", "active": true }` |
| POST | `/progression/enchant` | Bearer; body `{ "itemId": "...", "enchantmentId": "holy" }` |
| POST | `/combat/dungeon/{dungeonId}` | Bearer |
| GET | `/story` | Bearer |
| POST | `/story/intro-seen` | Bearer |
| POST | `/story/chapters/{chapterId}/open` | Bearer |
| GET | `/quests/available` | Bearer |
| GET | `/quests/active` | Bearer; includes authoritative objective type and progress |
| POST | `/quests/{id}/accept` | Bearer |
| POST | `/quests/{id}/complete` | Bearer |
| POST | `/combat/start/{zoneId}` | Bearer |
| POST | `/combat/{sessionId}/attack` | Bearer |
| POST | `/combat/{sessionId}/flee` | Bearer |
| POST | `/combat/idle-rewards` | Bearer |
| GET | `/npcs/zone/{zoneId}` | Public |
| POST | `/npcs/{id}/dialogue` | Bearer |
| GET | `/npcs/{id}/shop` | Bearer |
| POST | `/npcs/{npcId}/shop/{itemId}` | Bearer |
| GET | `/world/zones` | Bearer |
| POST | `/world/zones/{zoneId}/travel` | Bearer |
| GET | `/saves` | Bearer |
| POST | `/saves/{slot}` | Slot enum name: `Auto`, `Manual1`, … |
| POST | `/saves/{slot}/load` | Bearer |

### Tests

```bash
cd IdleQuest.Backend
dotnet test IdleQuest.sln
```

The domain test project covers progression catalogs, Shadow Raven gold scaling,
upgrade limits, fusion item protection, collection bonuses, and inventory stack operations.

---

## Progression and combat balance

XP to the next level starts at 420 and grows by 18% each level, rounding each new threshold up to the next whole XP. Excess XP carries across level ups. Existing saves keep their level and their fractional progress toward the next level when the old threshold is migrated. The full level 1–45 XP and base-stat table is in [`IdleQuest.Backend/docs/progression-levels-1-45.csv`](IdleQuest.Backend/docs/progression-levels-1-45.csv).

Warriors gain 14 HP, 4 attack, and 2 defense per level. Mages gain 14 HP, 2 attack, 1 defense, and 4 magic power; their magic power also provides a small arcane ward in combat. Rogues gain 10 HP, 4 attack, 1 defense, and 2 speed; speed improves evasion and auto-attack cadence. Normal enemy HP and attack scale against interpolated player-level targets. New vampire, bat, sprite, skeleton, wyrm, and harpy encounters are seeded into the existing zones without removing prior enemies.

The deterministic combat audit runs 10,000 simulations per tested class and encounter band. It reports win rate, turns, fight duration, damage taken, HP remaining after wins, expected and observed critical rates, expected and observed drops, XP and gold rates, fights and minutes per level, and estimated attempts per victory. Boss HP and attack receive small class and level adjustments; the live dungeon service uses the same rule as the simulation. Current seeded boss win rates are 60.8–80.6% per class, with 68.2–73.7% average win rates per boss. Results are emitted by `CombatBalanceSimulationTests` with detailed test output. Normal-fight assertions check the class-average band and report individual class outcomes.

## Quests and boss dungeons

The quest board includes hunt, exploration, gathering, crafting, and boss quests. Objective progress is updated by server combat victories, material drops, travel, and successful crafting; claiming a quest reward is rejected until its objective is complete. The active-quest API supplies the saved progress used by the UI.

Boss dungeons require both the listed level and victory over each earlier story boss. The current level gates are Forest Guardian 5, Shadow Tyrant 12, Dragon King 30, Divine Sentinel 42, and Phoenix Sovereign 45. Dragon King is recommended for levels 27–30, but level 30 remains the entry requirement because level-27 combat simulations fall below the tested balance target. The dungeon list and story dialogue use the same server unlock state, so locked entries display the level or prior-boss requirement.

Divine Sentinel's dungeon adds three enemy waves before its boss; Phoenix Sovereign's dungeon adds four. Wave kills grant normal encounter rewards and quest progress, restore a small amount of HP, then advance the same manual or automatic combat session. Existing SQLite combat sessions gain additive wave-state columns at startup. Story dialogue can be skipped per scene or disabled persistently from the story journal; the preference is stored in the current browser.

## Inventory stacks

Inventory entries carry a stable `ItemTypeId` and positive `Quantity`. Pickup, shop, loot, crafted rewards, saves, and fusion use the same stack-aware domain operation. A stack matches only when its type identifier, name, category, rarity, bonus, emoji, and item-specific upgrade/enchantment/property skills match. Legacy rows receive a deterministic fallback key built from their full stored properties; startup merges only rows with matching keys and matching item skills. Equipped rows remain separate.

Equipping from a stack splits one copy into its own equipped entry. Unequipping compacts identical unequipped copies back together. Upgrade and enchant actions split one copy first. Use consumes one consumable, while salvage, sell, drop, and fusion validate and consume the requested count. Upgraded or enchanted weapons are excluded from fusion so their per-item properties cannot be discarded. The 24-slot display counts occupied unequipped stacks; equipped items do not use an inventory slot. Crafting materials already use a quantity field in player skills and remain displayed as material stacks.

Existing SQLite databases receive additive, idempotent columns for item type, quantity, and the player concurrency revision. Existing inventory rows are retained and default to quantity 1 before safe grouping. Saved-game versions 1 and 2 remain readable; version 3 stores stack metadata and player skills. A player revision is checked on each update so overlapping reward or inventory writes cannot silently overwrite a newer stack count.

The inventory cards show a quantity badge only for stacks larger than one, expose quantity in the item details, and support quantity-aware sell, salvage, drop, and multi-copy fusion. `characters.svg` contains original pixel-style Warrior, Mage, and Rogue sprites; existing item artwork in `items.svg` and existing monster art are preserved.

### SignalR (server → client) — current wiring

| Event | When |
|--------|------|
| `LevelUp` | Domain handler after level-up |
| `Prestige` | Domain handler after prestige |
| `CombatStarted` | Combat started |
| `CombatUpdate` | After attack / flee (also sent to caller from hub) |
| `CombatVictory` | Enemy defeated |
| `PlayerEnteredZone` | Hub `JoinZone` |
| `WorldState` | Hub `RequestWorldState` |

---

## Front-end and `api-client.js`

The API serves the playable UI from `IdleQuest.Backend/src/IdleQuest.API/wwwroot/index.html`; it uses the same-origin API routes and the current game endpoints. `js/api-client.js` remains an optional helper for other pages and exposes the global **`idleQuestApi`** object (no bundler). Set **`idleQuestApi.API_BASE_URL`** to match your API (scheme + host + port + `/api`).

For another page, load `js/api-client.js` and call the API using the same origin/CORS rules as in `appsettings.json` → `AllowedOrigins`.

### Example: login (fetch)

```js
const res = await fetch('http://localhost:5098/api/auth/login', {
  method: 'POST',
  headers: { 'Content-Type': 'application/json' },
  body: JSON.stringify({ username: 'hero1', password: 'yourPassword' })
});
const data = await res.json();
if (data.token) localStorage.setItem('token', data.token);
```

### Example: SignalR (JavaScript client)

Add `@microsoft/signalr` or a CDN script, then connect with the same base URL as the site and pass the token:

```js
const connection = new signalR.HubConnectionBuilder()
  .withUrl('http://localhost:5098/hubs/game', {
    accessTokenFactory: () => localStorage.getItem('token')
  })
  .withAutomaticReconnect()
  .build();
connection.on('LevelUp', payload => console.log(payload));
await connection.start();
```

---

## NuGet packages (reference)

Versions are pinned in the `.csproj` files; restore is automatic.

**IdleQuest.Infrastructure**

- `Microsoft.EntityFrameworkCore.Sqlite`
- `Microsoft.EntityFrameworkCore.Design` (private assets / tooling)
- `Microsoft.AspNetCore.SignalR.StackExchangeRedis`
- `Microsoft.Extensions.Caching.StackExchangeRedis`
- `Microsoft.AspNetCore.Authentication.JwtBearer`
- `BCrypt.Net-Next`

**IdleQuest.API**

- `Swashbuckle.AspNetCore`
- `Microsoft.AspNetCore.SignalR.StackExchangeRedis`

---

## Moving to SQL Server or EF migrations

Default setup uses **SQLite** and **`EnsureCreated`** + seed for a friction-free clone-and-run workflow.

For production you typically:

1. Switch **`UseSqlite`** to **`UseSqlServer`** (or another provider) in `IdleQuest.Infrastructure` registration.
2. Replace **`EnsureCreated`** with **EF Core migrations** (`dotnet ef migrations add`, `dotnet ef database update`) and move seed data to migrations or an explicit seed runner.

---

## Scaling ideas (roadmap)

| Goal | Direction |
|------|-----------|
| Multiple API instances | Redis for SignalR backplane + shared cache (already optional when Redis is configured) |
| Stronger persistence | SQL Server / Postgres + migrations |
| Heavy combat load | Queue-backed processing |
| Analytics | Publish domain events to a bus / warehouse |
