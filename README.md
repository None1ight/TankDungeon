# TankDungeon

**English**: Current | **简体中文**: [README.zh-CN.md](README.zh-CN.md)

A 2D top-down co-op PVE roguelike tank shooter built with Unity (`6000.6.6f1`) and Photon PUN 2. Supports solo play and up to 4-player online co-op, with both mobile dual-joystick and PC keyboard/mouse controls.

![Gameplay HUD and Controls](docs/images/gameplay-controls.jpg)

---

## 1. Overview & Gameplay

### 1.1 Project Summary

- **Genre**: 2D top-down online co-op PVE roguelike tank shooter (Unity + Photon PUN 2).
- **Modes**: Solo play and up to 4-player online co-op.
- **Core Loop**: Pilot a tank alongside up to 3 teammates through procedurally connected dungeons, clear combat rooms, and face escalating enemy waves and bosses. Pick up new weapons, upgrades, and passive/ammo-modifying items via room-clear 3-choice rewards, treasure chests, and shops to build synergies and push deeper (up to 10 floors).

### 1.2 Controls & Default Keybindings

The game supports both **mobile dual virtual joysticks** and **PC keyboard + mouse** (toggle at runtime with `F2`, see `InputController.cs`):

| Mode | Input | Action |
|---|---|---|
| **Mobile Joysticks** | Left Stick / Right Stick | Move tank chassis / Aim turret and fire |
| **Mobile UI** | Top-left weapon panel / Right-side Reload button | Switch equipped weapon / Manual reload |
| **PC KB/M** | `W / A / S / D` / Mouse cursor + LMB or `Space` | Move tank / Aim turret and fire |
| **PC Hotkeys** | `R` / `B` / `Esc` / `F2` | Reload / Weapon panel / Pause / Toggle KB/M vs. Joystick |

---

## 2. System Design & PUN 2 Networking Architecture

### 2.1 Multiplayer Game Flow

```mermaid
flowchart TD
    A["Main Menu / Connect to Photon"] --> B["Lobby (PhotonNetworkManager)"]
    B --> C{"Create or Join Room\n(up to 4 players)"}
    C --> D["Waiting Room & Ready Check\n(NetworkUIManager)"]
    D --> E["Host Starts Game\nGameManager.StartNewGame(true)"]
    E --> F["MasterClient Generates Seed\nRPC: SyncDungeonSeed"]
    F --> G["All Clients Build Identical Dungeon\nDelayed OnDungeonGenerationComplete"]
    G --> H["Each Client Spawns Own Tank\nPhotonNetwork.Instantiate"]
    H --> I["Enter Uncleared Combat Room\nMaster Locks Doors & Spawns Waves"]
    I --> J{"All Players Down?"}
    J -- "Yes" --> K["Master Triggers GameOver\nSync End Screen"]
    J -- "No / Room Cleared" --> L["Broadcast OnRoomCleared\nUnlock Doors + 3-Choice Reward"]
    L --> M["Multiplayer Wait Barrier\nResume After All Players Choose"]
    M --> N{"Explore Other Rooms"}
    N -- "Shop / Treasure / Combat" --> I
    N -- "All Gather in End Room" --> O["Host Triggers Next Floor\nGameManager.LoadNextLevel()"]
    O --> P{"Reached Max Floor?"}
    P -- "No" --> F
    P -- "Yes" --> Q["Sync Victory Screen"]
```

### 2.2 Core Module Structure

```mermaid
flowchart TB
    subgraph Core["Core & Networking (Core)"]
        GM["GameManager\nState machine / Floor progression / Seed & outcome sync"]
        PNM["PhotonNetworkManager\nConnection / Lobby / Rooms / Player spawn"]
        WSM["WeaponSystemManager\nWeapon subsystem init & wiring"]
        RVR["RoomVictoryRewardSystem\n3-choice rewards & multiplayer wait barrier"]
    end

    subgraph World["Dungeon & Spatial Flow (Dungeon & Map)"]
        DG["DungeonGenerator\nLayout / Instantiation / Connections / Cameras"]
        DM["DungeonManager\nRoom registry & current location tracking"]
        DR["DungeonRoom & DoorNetworkManager\nRoom triggers / Door state sync"]
        RT["RoomTeleporter & EndRoomPortal\nGroup room warp / End-room floor exit"]
        MAP["DungeonMinimapSystem\n5x5 windowed minimap"]
    end

    subgraph Combat["Entities, Combat & Builds (Player / Combat / Enemy / Items)"]
        PC["PlayerController & NetworkPlayerController\nInput / Turret sync / Fire sync"]
        PS["PlayerStats & ReviveSystem\nHP & stats / Downed crawl / Teammate revive"]
        WS["WeaponSystem & WeaponUpgradeSystem\nAmmo / Reload / Upgrades / Shop"]
        BL["Bullet & EnhancedBullet & BulletModifierSystem\nBallistics / Pierce / Split / Explosion / Status"]
        EM["EnemyManager & RoomEnemyController & NetworkEnemy\nSpawn warnings / Difficulty curve / AI FSM / Drops"]
        IM["ItemManager\nPer-playerID item storage & stat modifier cache"]
    end

    subgraph Presentation["Presentation & Interaction (UI / Audio / Effects / Environment)"]
        UIM["UIManager & NetworkUIManager\nPanel state machine / Lobby / HUD / Toasts"]
        ENV["DestructibleCrate & TreasureChest\nSynced crates & treasure chests"]
        AV["AudioManager & EffectManager & HitFeedback\nAudio / VFX / Hit feedback"]
    end

    GM --> PNM & DG & WSM
    DG --> DR --> DM --> MAP
    DR --> EM
    EM -. "OnRoomCleared" .-> DR & RVR
    RVR --> WS & IM
    IM -. "Stat & ammo modifiers" .-> PS & BL
    PC --> WS --> BL
    PC --> PS
    GM -. "OnGameStateChanged" .-> UIM & EM
```

### 2.3 PUN 2 Authority & Synchronization Model

`PhotonNetworkManager` configures **`SendRate = 30Hz`** and **`SerializationRate = 25Hz`**, with `UseRpcMonoBehaviourCache = true` and `AutomaticallySyncScene = true`. The project uses a hybrid authority model combining **MasterClient authority**, **Owner authority**, and **Consensus barriers**:

```mermaid
flowchart LR
    subgraph Master["MasterClient Authority"]
        M1["Global state & floor flow\nGameManager RPC"]
        M2["Dungeon seed & start sync\nSyncDungeonSeed"]
        M3["Door open/lock state\nDoorNetworkManager RPC"]
        M4["Enemy spawn / AI FSM / Drops\nRoomEnemyController & NetworkEnemy"]
        M5["Wipe & next-floor arbitration\nRequestGameOverCheck / LoadNextLevel"]
    end

    subgraph Owner["Owner Authority (photonView.IsMine)"]
        O1["Tank chassis movement\nPhotonTransformView"]
        O2["Turret angle & alive state\nNetworkPlayerController IPunObservable"]
        O3["Local firing & visual RPC throttling\nAuthoritativeFireRPC / ContinuousFireRPC"]
        O4["HP & local item effects\nPlayerStats / ItemManager"]
    end

    subgraph Barrier["Consensus Barriers"]
        B1["Room-clear 3-choice wait\nRPC_PlayerCompletedSelection\n-> RPC_AllPlayersCompleted"]
        B2["End-room gather check\nPlayerEnteredRange / PlayerLeftRange"]
        B3["Group room teleport\nGameManager.TriggerGroupTeleport"]
        B4["Downed & teammate revive\nReviveSystem progress RPC"]
    end

    Master <--> |"PUN 2 Cloud / Room"| Owner
    Master <--> |"RPC broadcasts & aggregation"| Barrier
```

#### Subsystem Sync Matrix

| Subsystem | Authority | Mechanism | Key Scripts & Notes |
|---|---|---|---|
| **Room Connection & Start** | Host + Callbacks | PUN Callbacks + RPC | `PhotonNetworkManager` and `NetworkUIManager` handle create/join/ready list; host starts the match |
| **Dungeon Topology & Layout** | MasterClient | Seed RPC (`SyncDungeonSeed`) | Sends only a single `int seed`; every client runs `Random.InitState(seed)` to rebuild identically |
| **Room Door States** | MasterClient | RPC (`OnRoomDoorStateChanged`) | `DoorNetworkManager` indexes doors by `roomID`; only MasterClient locks/unlocks doors |
| **Room-to-Room Teleport** | Trigger → All | RPC (`TriggerGroupTeleport`) | `RoomTeleporter` broadcasts group teleport via `GameManager` so the squad stays together |
| **Player Chassis & Turret** | Owner (`IsMine`) | `PhotonTransformView` + `IPunObservable` | Chassis position syncs via `PhotonTransformView` with remote rigidbodies set to `Kinematic`; `NetworkPlayerController` streams and interpolates turret angle and alive state |
| **Player Fire & Bullets** | Owner + Split Hit Authority | RPC (`AuthoritativeFireRPC` / continuous fire RPCs) | Local shots spawn immediately for zero-latency feel; rapid-fire weapons throttle with `StartContinuousFireRPC` and `bulletRpcInterval=0.15s`; remotes play visuals without duplicating damage |
| **Player HP & Revive** | Owner / Both Participants | `IPunObservable` + 7 revive RPCs | `PlayerStats` syncs HP and downed state; `ReviveSystem` syncs progress bars and completion across rescuer and downed player |
| **Enemy AI & Animation** | MasterClient | `PhotonNetwork.Instantiate` + `IPunObservable` + RPC | Master runs AI FSM and damage; clients receive position, rotation, HP, AI state, and `facingRight` via `OnPhotonSerializeView` with delay-compensated `Lerp`; animation events use `EnemyAnimationController` RPCs |
| **Enemy Projectiles / Drops / Chests** | MasterClient | `PhotonNetwork.Instantiate` + RPC | `EnemyProjectile`, `CoinDrop`, `HealthDropItem`, and special room props are spawned by MasterClient; destruction/pickup syncs via RPC |
| **Room-Clear 3-Choice Reward** | Local Choice + Global Barrier | RPC (completion aggregation) | Items apply locally per `playerID`, report `RPC_PlayerCompletedSelection`, and resume once `RPC_AllPlayersCompleted` fires |
| **End-Room Floor Transition** | Squad Gather + Host | RPC (range enter/exit + `OnLoadNextLevel`) | `EndRoomPortal` tracks players in range; once everyone arrives, the host triggers `LoadNextLevel()` |

---

## 3. Core Features

### 3.1 Procedural Dungeon & Seed Sync

`DungeonGenerator` orchestrates `DungeonLayoutGenerator`, `DungeonRoomInstantiator`, `DungeonConnectionManager`, and `DungeonCameraManager`:

1. **Grid Expansion**: Randomly expands a target number of adjacent rooms on a 4-way grid starting from `(0, 0)`.
2. **Minimum Spanning Tree**: `CreateMinimumSpanningTree()` guarantees a fully connected layout with no islands, then maps 4-bit direction masks (`0–15`) to 16 door-configuration prefabs for seamless walls and doorways.
3. **Special Room Assignment**: Places Start, End, Treasure, Shop, and Boss rooms (Boss at the farthest reachable node from Start) and validates reachability.
4. **Deterministic Seed Sync**:
   - Flow: `Master generates seed → RPC SyncDungeonSeed(seed, level) → All clients call UnityEngine.Random.InitState(seed) and GenerateDungeon(level)`.
   - Sending a single integer keeps room positions, connections, and special rooms identical across all clients with minimal bandwidth.

### 3.2 Room Types

| Room Type | Minimap Icon | Description | In-Game Screenshot |
|---|---|---|---|
| **Start Room** | ![Start Room Icon](docs/images/icon-room-start.png) | Starting point for each floor. All players spawn here with doors open for preparation. | — |
| **Combat Room** | ![Combat Room Icon](docs/images/icon-room-battle.png) | Core arena. Locks doors on entry and spawns enemy waves with warning telegraphs; clearing unlocks doors and opens a 3-choice reward panel (all players must choose in co-op). | ![Combat Room](docs/images/room-battle.jpg) |
| **Shop Room** | ![Shop Room Icon](docs/images/icon-room-shop.png) | Spawns a merchant (`ShopTrigger`). Approach and click Open Shop to spend coins on weapons, upgrades, or items. | ![Shop Room](docs/images/room-shop.jpg) |
| **Treasure Room** | ![Treasure Room Icon](docs/images/icon-room-treasure.png) | Features a highlighted chest (`TreasureChest`). Shoot it open for coins, healing, and weapons/items. | ![Treasure Room](docs/images/room-treasure.jpg) |
| **End Room** | ![End Room Icon](docs/images/icon-room-end.png) | Houses the floor portal (`EndRoomPortal`). Solo players can advance immediately; co-op squads gather in range before the host advances. | ![End Room](docs/images/room-end.jpg) |

> Note: The generator also supports **Boss Rooms** (automatically assigned to the farthest reachable node from the Start Room) for boss encounters.

### 3.3 Weapons & Item Builds

#### Weapon Roster (verified against `Assets/Resources/Config/WeaponConfig/`)

| Weapon | Config ID | Role & Traits | Base Damage | Fire Interval | Projectile Speed | Mag / Reload |
|---|---|---|---:|---:|---:|---|
| **Standard Turret** | `assault_rifle` | Balanced starter weapon for steady mid-range output | 20 | 0.5s | 20 | 15 / 2.0s |
| **Pulse Sniper Rifle** | `pulse_sniper_rifle` | High single-shot damage and velocity, balanced by slower fire rate | 95 | 1.5s | 35 | 8 / 3.0s |
| **Heavy Machine Gun** | `heavy_machine_gun` | High-RoF suppressive fire with large mag; slows movement and aiming | 5 | 0.2s | 25 | 100 / 6.0s |
| **RPG Launcher** | `rpg_launcher` | Slow fire rate and projectile speed; detonates for AoE damage on hit | 120 | 2.0s | 8 | 3 / 3.5s |

#### Items & Ammo Modifiers

The project includes 17 items (ammo box, reactive armor, freeze ammo, piercing ammo, split ammo, drone turret, magnetic mine, overdrive core, reinforced treads, scope, etc.). `ItemManager` stores items per `playerID` and caches modifiers for:
- **Survival & Economy** (`PlayerStats`): Max HP, regen, move speed, damage reduction, coin/drop rates, and shop discounts.
- **Projectile Modifiers** (`BulletModifierSystem` + `EnhancedBullet`): Pierce count, bullet splitting, freeze/status effects, and critical bonuses.

#### ScriptableObject Data-Driven Configuration

All weapons (`WeaponConfigAsset`), weapon upgrades (`WeaponUpgradeAsset`), and items (`ItemConfigAsset`) are defined as ScriptableObjects and aggregated into `WeaponDatabase` / `ItemDatabase` for direct editing in the Unity Inspector:

| Weapon Config Example (`WeaponConfigAsset`) | Item Config Example (`ItemConfigAsset`) |
|---|---|
| ![Weapon Config](docs/images/config-weapon.jpg) | ![Item Config](docs/images/config-item.jpg) |

### 3.4 Enemy AI & Synchronization

- **Finite State Machine (FSM)**: `NetworkEnemy` transitions across `Idle` → `Move` (patrol, acquire target, chase, ranged kiting) → `Attack` (melee trigger or ranged barrage) → `TakeDamage` → `Dead` (death & drops). `BossEnemy` extends boss behaviors, and `EnemyDifficultyConfig` scales stats and spawn weights by floor depth.
- **Spawn Telegraphs**: `EnemySpawnWarningSystem` displays red warning circles at spawn points before enemies appear to prevent unfair instant contact hits.
- **Master Authority + Client Interpolation**: Only `MasterClient` runs AI logic and damage resolution. Clients receive position, rotation, HP, AI state, and `facingRight` via `IPunObservable`, smooth movement with `Vector3.Lerp` using server time delta, and sync animation events through `EnemyAnimationController` RPCs.

### 3.5 Downed Revive & Destructible Environment

- **Downed & Revive (`ReviveSystem`)**: In co-op, reaching 0 HP puts a player into a translucent, slow-moving downed state (unable to fire). A living teammate can stand close and hold the revive button to bring them back while progress bars sync via RPC. A full squad wipe triggers `GameOver` on the MasterClient.
- **Destructible Props (`DestructibleCrate` / `TreasureChest`)**: Crates and chests provide hit feedback, break animations, and loot drops. In multiplayer, the MasterClient network-instantiates dropped coins, health packs, or weapons.

---

## 4. Technical Challenges & Solutions

### 4.1 Multiplayer World Consistency

- **Challenge**: Procedural layouts would consume heavy bandwidth if synced directly, and differing client load times risk mismatched room layouts or door states.
- **Solution**:
  1. **Deterministic Seed Sync**: MasterClient broadcasts a single `int` seed (`SyncDungeonSeed`); all clients run `Random.InitState(seed)` to generate identical topologies and special rooms.
  2. **Delayed Ready Broadcast**: `NotifyDungeonComplete()` waits for instantiation before broadcasting `OnDungeonGenerationComplete`, transitioning everyone to `Playing` together.
  3. **Centralized Door & Warp Arbitration**: Doors register with `DoorNetworkManager` (MasterClient-only state RPCs), and room transitions use `GameManager.TriggerGroupTeleport` to keep the squad unified.

### 4.2 Shooting Feel & High-Frequency RPC Optimization

- **Challenge**: Network-instantiating every bullet and simulating collisions on every client causes firing latency, RPC storms on rapid-fire weapons, and duplicate damage.
- **Solution**:
  1. **Local Immediate Feedback**: Local shots spawn bullets, VFX, and audio instantly for zero-latency feel.
  2. **Visual/Damage Separation**: Remotes only play visuals via `AuthoritativeFireRPC`; networked bullets check `ShouldHandleCollision()` (`photonView.IsMine`) to prevent duplicate hits.
  3. **Rapid-Fire Throttling**: Weapons like the Heavy Machine Gun use `StartContinuousFireRPC` / `StopContinuousFireRPC` and throttle sync RPCs via `bulletRpcInterval` (default `0.15s`).

### 4.3 Network Jitter & Remote Physics Conflicts

- **Challenge**: Synced 2D rigidbodies bounce and jitter against other tanks/walls, while enemy movement stutters under uneven latency.
- **Solution**:
  1. **Kinematic Remote Isolation**: `NetworkPlayerController` switches remote rigidbodies to `Kinematic` (configurable: `Kinematic` / `LowFriction` / `Trigger`), driven cleanly by `PhotonTransformView`.
  2. **Chassis/Turret Decoupling**: Chassis position uses `PhotonTransformView`; `NetworkPlayerController.OnPhotonSerializeView` sends only turret angle and alive state with smooth interpolation.
  3. **Delay-Compensated Interpolation**: `NetworkEnemy` calculates `syncDelay` from `PhotonNetwork.Time - info.SentServerTime` and smoothly blends movement with `Vector3.Lerp`.

### 4.4 Synchronizing Asynchronous Co-op Choices

- **Challenge**: Room-clear 3-choice rewards and floor transitions are asynchronous player interactions, risking one player advancing before teammates finish picking.
- **Solution**:
  - **Reward Selection Barrier**: `RoomVictoryRewardSystem` tracks per-player completion, displays a wait panel after sending `RPC_PlayerCompletedSelection`, and fires `RPC_AllPlayersCompleted` once everyone finishes (with disconnect handling).
  - **End-Room Gather Check**: `EndRoomPortal` tracks players inside the portal via `PlayerEnteredRange` / `PlayerLeftRange` RPCs and unlocks `LoadNextLevel()` for the host only after all players gather.

---

## 5. Roguelike Design Notes

> Reference: [GCores - Roguelike Game Design Analysis (CN)](https://www.gcores.com/articles/189926)

1. **Balancing Randomness & Strategy**
   - **Procedural Dungeon Topology**: Each run and floor generates a fresh layout and special room distribution for varied routing decisions.
   - **3-Choice Builds & Random Drops**: Combat rewards, chests, and drops combine randomness with meaningful build choices.
   - **Escalating Difficulty Curve**: `EnemyDifficultyConfig` scales enemy HP, damage, speed, and spawn weights smoothly across floors.
2. **Tank Combat & Build Synergies**
   - **Distinct Weapon Roles**: Standard Turret, Pulse Sniper Rifle, Heavy Machine Gun, and RPG offer clear trade-offs in damage, fire rate, reload time, and mobility.
   - **Weapon × Item Synergies**: Pairing the Heavy Machine Gun with ammo box and split/freeze ammo creates crowd-control suppression; pairing the Pulse Sniper Rifle with crit and piercing ammo maximizes single-target burst.

---

## 6. Environment, Quick Start & Project Layout

### 6.1 Environment & Tech Stack

| Component | Version / Detail |
|---|---|
| Unity | `6000.6.6f1` |
| Rendering & 2D | Render Pipelines Core `17.6.0`, 2D Pixel Perfect `6.0.0`, 2D Tilemap, Post Processing `3.5.4` |
| Camera & UI | Cinemachine `6.6.0`, uGUI `2.6.0` (incl. TextMeshPro), Joystick Pack |
| Networking | Photon PUN 2 (`SendRate = 30`, `SerializationRate = 25`) |
| Plugins | DOTween, Easy Performant Outline (EPO), ParrelSync (local multi-instance testing) |

### 6.2 Quick Start

1. Open the repository root with **Unity `6000.6.6f1`**.
2. Open `Assets/Scenes/MainScene.unity` (the sole enabled Build Settings scene) and press **Play** to try solo mode from the main menu.
3. **Local Multiplayer Testing**:
   - Configure a valid Photon AppId in `Assets/Photon/PhotonUnityNetworking/Resources/PhotonServerSettings.asset`.
   - Use the included **ParrelSync** plugin to clone the project and run multiple Editor instances locally.

### 6.3 Directory Layout & Config Entry Points

```text
TankDungeon/
├── README.md                        # English documentation (default on GitHub)
├── README.zh-CN.md                  # Simplified Chinese documentation
├── docs/
│   └── images/                      # Gameplay screenshots, minimap icons & config previews
└── Assets/
    ├── Scenes/
    │   ├── MainScene.unity          # Main scene (build entry point)
    │   ├── SampleScene.unity        # Auxiliary/sample scene
    │   └── WeapenTest.unity         # Weapon testing scene
    ├── Scripts/
    │   ├── Core/                    # GameManager, PhotonNetworkManager, rewards & bootstrap
    │   ├── Dungeon/                 # Generator, rooms, door sync, teleporters & props
    │   ├── Player/                  # Controls, network sync, stats, revive & input adapters
    │   ├── Combat/                  # Weapons, upgrades, shop, bullets & ammo modifiers
    │   ├── Enemy/                   # Enemy AI, Boss, wave controller, difficulty & editor tools
    │   ├── Items/                   # ScriptableObject items & per-player item manager
    │   ├── Map/                     # Minimap generator & room state icons
    │   ├── UI/                      # Main menu, lobby, HUD, weapon/shop/reload/joystick UI
    │   ├── Environment/             # Destructible crates & treasure chests
    │   └── Audio/ Effects/ Utils/   # Audio, hit feedback & local player helpers
    ├── Resources/
    │   ├── Config/                  # Weapon/item databases, difficulty curves & VFX configs
    │   ├── Prefabs/                 # Manager, Player, Enemy, Dungeon, Bullets, DropItem, Objects, UI
    │   └── Arts/ Audio/ Animation/ Font/ Material/
    ├── Photon/                      # Photon PUN 2 SDK
    └── Plugins/                     # DOTween, EPO, Joystick Pack, ParrelSync
```

- **ScriptableObject Configs**: `Assets/Resources/Config/` (`WeaponDatabase.asset`, `ItemDatabase.asset`, `WeaponConfig/`, `WeaponUpgrade/`, `ItemConfig/`, `EnemyDifficultyCon/`, and `VFXConfig/`).
- **Editor Utilities**: `Assets/Scripts/Enemy/Editor/` provides `EnemyRoomConfigTool` and `EnemySpawnDebugger`.
