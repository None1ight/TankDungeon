# TankDungeon

**English**: [README.md](README.md) | **简体中文**: 当前文档

基于 Unity（`6000.6.6f1`）与 Photon PUN 2 开发的 2D 俯视角多人合作 PVE 肉鸽（Roguelike）坦克射击游戏。支持单人游玩与最多 4 人联机协作，同时适配移动端双虚拟摇杆与 PC 键鼠操作。

![游戏界面与操作说明](docs/images/gameplay-controls.jpg)

---

## 一、游戏介绍与玩法概述

### 1.1 项目基本信息

- **游戏类型**：2D 俯视角多人联网合作 PVE 肉鸽坦克射击游戏（Unity + Photon PUN 2）。
- **游玩模式**：支持单机游玩与最多 4 人联机合作。
- **核心流程**：玩家操控坦克，与最多 3 名队友在随机生成的连通地牢中合作探索，清理战斗房间、挑战更强波次的敌人与 Boss；通过清房三选一奖励、宝箱与商店获取新武器、武器升级及被动/弹药改造道具，不断构筑流派并向更深层地牢推进（最多 10 关）。

### 1.2 操作逻辑与默认键位

游戏同时支持 **移动端双虚拟摇杆** 与 **PC 键鼠** 两种输入模式（运行中可按 `F2` 切换，见 `InputController.cs`）：

| 模式 | 操作 | 功能 |
|---|---|---|
| **移动端摇杆** | 左摇杆 / 右摇杆 | 坦克底盘移动 / 炮塔瞄准并射击 |
| **移动端 UI** | 左上角武器面板 / 右侧「换弹」按钮 | 切换已装备武器 / 手动换弹 |
| **PC 键鼠** | `W / A / S / D` / 鼠标指针 + 左键或 `Space` | 坦克移动 / 炮塔瞄准并射击 |
| **PC 快捷键** | `R` / `B` / `Esc` / `F2` | 手动换弹 / 武器切换面板 / 暂停 / 切换键鼠与摇杆模式 |

---

## 二、游戏系统设计与 PUN 2 网络同步架构

### 2.1 多人模式游戏流程

```mermaid
flowchart TD
    A["主菜单 / 启动连接 Photon"] --> B["进入大厅 (PhotonNetworkManager)"]
    B --> C{"创建或加入房间\n(最多 4 人)"}
    C --> D["房间等待与准备\n(NetworkUIManager)"]
    D --> E["房主点击开始游戏\nGameManager.StartNewGame(true)"]
    E --> F["主机生成随机种子\nRPC: SyncDungeonSeed"]
    F --> G["全员用同一种子生成一致地牢\n延迟广播 OnDungeonGenerationComplete"]
    G --> H["各端实例化己方坦克\nPhotonNetwork.Instantiate"]
    H --> I["进入未清理战斗房\n主机锁门并按波次刷怪"]
    I --> J{"全员阵亡?"}
    J -- "是" --> K["主机判定 GameOver\n同步结束界面"]
    J -- "否 / 敌人全灭" --> L["广播 OnRoomCleared\n解锁房门 + 弹出三选一奖励"]
    L --> M["多人等待屏障\n全员选完奖励后继续探索"]
    M --> N{"探索其他房间"}
    N -- "商店 / 宝箱 / 战斗房" --> I
    N -- "终点房全员集合" --> O["房主点击下一关\nGameManager.LoadNextLevel()"]
    O --> P{"达到最大关卡?"}
    P -- "否" --> F
    P -- "是" --> Q["同步 Victory 通关结算"]
```

### 2.2 游戏核心模块结构

```mermaid
flowchart TB
    subgraph Core["控制中枢与网络层 (Core)"]
        GM["GameManager\n状态机 / 关卡推进 / 种子与胜负同步"]
        PNM["PhotonNetworkManager\n连接 / 大厅 / 房间 / 玩家实例化"]
        WSM["WeaponSystemManager\n武器子系统初始化与装配"]
        RVR["RoomVictoryRewardSystem\n三选一奖励与多人等待屏障"]
    end

    subgraph World["地牢与空间流转 (Dungeon & Map)"]
        DG["DungeonGenerator\n布局生成 / 房间实例化 / 连接 / 镜头"]
        DM["DungeonManager\n房间注册与当前位置跟踪"]
        DR["DungeonRoom & DoorNetworkManager\n进房触发 / 门状态同步"]
        RT["RoomTeleporter & EndRoomPortal\n群体切房传送 / 终点集合切关"]
        MAP["DungeonMinimapSystem\n5x5 窗口小地图"]
    end

    subgraph Combat["实体、战斗与构筑 (Player / Combat / Enemy / Items)"]
        PC["PlayerController & NetworkPlayerController\n操控 / 炮塔同步 / 射击同步"]
        PS["PlayerStats & ReviveSystem\n血量属性 / 倒地低速移动 / 队友救援"]
        WS["WeaponSystem & WeaponUpgradeSystem\n弹药 / 换弹 / 升级 / 商店"]
        BL["Bullet & EnhancedBullet & BulletModifierSystem\n弹道 / 穿透 / 分裂 / 爆炸 / 状态异常"]
        EM["EnemyManager & RoomEnemyController & NetworkEnemy\n波次预警 / 难度曲线 / AI 状态机 / 掉落"]
        IM["ItemManager\n按 playerID 隔离存储道具与效果缓存"]
    end

    subgraph Presentation["交互与表现 (UI / Audio / Effects / Environment)"]
        UIM["UIManager & NetworkUIManager\n面板状态机 / 联机大厅 / HUD / 通知"]
        ENV["DestructibleCrate & TreasureChest\n可破坏箱子与宝箱同步"]
        AV["AudioManager & EffectManager & HitFeedback\n音效 / 粒子 / 受击反馈"]
    end

    GM --> PNM & DG & WSM
    DG --> DR --> DM --> MAP
    DR --> EM
    EM -. "OnRoomCleared" .-> DR & RVR
    RVR --> WS & IM
    IM -. "属性与弹药修正" .-> PS & BL
    PC --> WS --> BL
    PC --> PS
    GM -. "OnGameStateChanged" .-> UIM & EM
```

### 2.3 PUN 2 网络层设计与同步架构

项目在 `PhotonNetworkManager` 中将底层网络参数配置为 **`SendRate = 30Hz`、`SerializationRate = 25Hz`**，启用 `UseRpcMonoBehaviourCache = true` 与 `AutomaticallySyncScene = true`，采用 **「主机权威 + 归属端权威 + 多人协作屏障」** 的混合权威模型：

```mermaid
flowchart LR
    subgraph Master["主机权威 (MasterClient)"]
        M1["全局状态与关卡流转\nGameManager RPC"]
        M2["地牢种子与开局同步\nSyncDungeonSeed"]
        M3["房门开关与锁门\nDoorNetworkManager RPC"]
        M4["敌人生成 / AI 状态机 / 掉落\nRoomEnemyController & NetworkEnemy"]
        M5["全员阵亡与切关仲裁\nRequestGameOverCheck / LoadNextLevel"]
    end

    subgraph Owner["归属端权威 (photonView.IsMine)"]
        O1["坦克底盘位移\nPhotonTransformView"]
        O2["炮塔朝向与存活态\nNetworkPlayerController IPunObservable"]
        O3["本地射击与高频视觉限流\nAuthoritativeFireRPC / ContinuousFireRPC"]
        O4["血量与本地道具效果\nPlayerStats / ItemManager"]
    end

    subgraph Barrier["多人协作屏障 (Consensus)"]
        B1["清房三选一等待\nRPC_PlayerCompletedSelection\n-> RPC_AllPlayersCompleted"]
        B2["终点房全员就位\nPlayerEnteredRange / PlayerLeftRange"]
        B3["跨房群体传送\nGameManager.TriggerGroupTeleport"]
        B4["倒地与队友拉起\nReviveSystem 进度 RPC"]
    end

    Master <--> |"PUN 2 Cloud / Room"| Owner
    Master <--> |"RPC 广播与状态汇总"| Barrier
```

#### 各子系统网络同步机制一览

| 同步模块 | 权威方 | 同步方式 | 关键脚本与机制 |
|---|---|---|---|
| **房间连接与开局** | 房主 + 各端回调 | PUN Callbacks + RPC | `PhotonNetworkManager`、`NetworkUIManager` 管理建房/加房/准备列表，由房主发起开局 |
| **地牢拓扑与布局** | 主机 | 种子 RPC（`SyncDungeonSeed`） | 仅同步单个 `int seed`，全员执行 `Random.InitState(seed)` 确定性重建 |
| **房间门状态** | 主机 | RPC（`OnRoomDoorStateChanged`） | `DoorNetworkManager` 按 `roomID` 集中管理所有房门，仅主机下发锁门/开门 |
| **跨房切屏传送** | 触发端 → 全员 | RPC（`TriggerGroupTeleport`） | `RoomTeleporter` 经 `GameManager` 广播群体传送，避免多人分散在不同房间 |
| **玩家底盘与炮塔** | 归属端（`IsMine`） | `PhotonTransformView` + `IPunObservable` | 底盘位置由 `PhotonTransformView` 同步，远程玩家刚体切为 `Kinematic` 防碰撞抖动；`NetworkPlayerController` 单独流式同步炮塔角与存活态并插值 |
| **玩家开火与子弹** | 归属端 + 碰撞权责分离 | RPC（`AuthoritativeFireRPC` / 连续射击 RPC） | 本地立即生成子弹与反馈；高射速武器通过 `StartContinuousFireRPC` 与 `bulletRpcInterval=0.15s` 限流；远程仅播放视觉弹道，不重复结算伤害 |
| **玩家血量与复活** | 归属端 / 救援双方 | `IPunObservable` + 7 个复活 RPC | `PlayerStats` 同步血量与死亡态；`ReviveSystem` 通过 RPC 同步施救者/被救者双端进度条与复活完成 |
| **敌人 AI 与动画** | 主机 | `PhotonNetwork.Instantiate` + `IPunObservable` + RPC | 主机运行 AI 状态机并结算伤害；客机通过 `OnPhotonSerializeView` 接收位置、旋转、血量、AI 状态与精灵朝向，结合时间差 `Lerp` 插值；动画事件经 `EnemyAnimationController` RPC 广播 |
| **敌人子弹 / 掉落 / 宝箱** | 主机 | `PhotonNetwork.Instantiate` + RPC | `EnemyProjectile`、`CoinDrop`、`HealthDropItem` 与特殊房间物体由主机网络实例化，破坏与拾取经 RPC 同步 |
| **清房三选一奖励** | 各自选择 + 全局屏障 | RPC（完成态汇总） | 道具按 `playerID` 本地应用，选完后上报 `RPC_PlayerCompletedSelection`，全员完成后广播 `RPC_AllPlayersCompleted` |
| **终点房进入下一关** | 全员集合 + 房主触发 | RPC（进出范围 + `OnLoadNextLevel`） | `EndRoomPortal` 统计就位人数，全员到达后房主触发 `LoadNextLevel()` 同步切关 |

---

## 三、游戏主要功能介绍

### 3.1 地牢生成与多端种子同步

地牢生成由 `DungeonGenerator` 编排 `DungeonLayoutGenerator`、`DungeonRoomInstantiator`、`DungeonConnectionManager` 与 `DungeonCameraManager` 分步完成：

1. **网格房间扩展**：以起点 `(0, 0)` 为基准在四方向网格上随机扩展指定数量的相邻房间。
2. **最小生成树连通**：通过 `CreateMinimumSpanningTree()` 构建无孤岛的连通拓扑，再按上/右/下/左 4 向位掩码（`0–15`）自动匹配 16 种门配置预制体，确保门道与墙壁严丝合缝。
3. **特殊房间分配与校验**：依次分配起始房、终点房、宝藏房、商店房与距离起点最远的 Boss 房，并校验 Boss 房可达性。
4. **种子同步保证多端一致**：
   - 流程：`主机生成随机种子 → RPC 广播 SyncDungeonSeed(seed, level) → 各端调用 UnityEngine.Random.InitState(seed) 并执行 GenerateDungeon(level)`。
   - 仅传输 1 个整型种子即可保证所有客户端生成的房间位置、连接关系与特殊房分布一致，大幅降低网络开销。

### 3.2 游戏房间类型

| 房间类型 | 小地图图标 | 房间描述 | 实机场景 |
|---|---|---|---|
| **初始房间** | ![初始房间图标](docs/images/icon-room-start.png) | 每层地牢的起点，所有玩家在此出生，房门默认开启，用于休整与出发。 | — |
| **战斗房间** | ![战斗房间图标](docs/images/icon-room-battle.png) | 核心战斗场所。玩家进入后锁门并伴随预警刷怪；清敌后解锁房门并弹出三选一奖励面板，多人模式下需全员选完奖励。 | ![战斗房间](docs/images/room-battle.jpg) |
| **商店房间** | ![商店房间图标](docs/images/icon-room-shop.png) | 房间中央生成商人（`ShopTrigger`），玩家靠近后可点击「打开商店」按钮使用金币购买武器、升级或道具。 | ![商店房间](docs/images/room-shop.jpg) |
| **奖励房间** | ![奖励房间图标](docs/images/icon-room-treasure.png) | 房间中央生成高光宝箱（`TreasureChest`），玩家需多次射击击破宝箱，掉落大量金币、生命回复与武器/道具。 | ![奖励房间](docs/images/room-treasure.jpg) |
| **结束房间** | ![结束房间图标](docs/images/icon-room-end.png) | 房间中央生成关卡传送道具（`EndRoomPortal`）。单人模式可直接进入下一关；多人模式需全员就位后由房主点击按钮切关。 | ![结束房间](docs/images/room-end.jpg) |

> 注：地牢生成器同时支持 **Boss 房间**（自动分配在距离初始房间最远的可达节点），用于承载 Boss 战配置。

### 3.3 武器与道具构筑系统

#### 武器清单（数值核验自 `Assets/Resources/Config/WeaponConfig/`）

| 武器名称 | 配置 ID | 定位与特点 | 基础伤害 | 射击间隔 | 弹速 | 弹匣 / 换弹 |
|---|---|---|---:|---:|---:|---|
| **普通炮塔** | `assault_rifle` | 初始武器，各项属性均衡，适合中距离稳定输出 | 20 | 0.5s | 20 | 15 发 / 2.0s |
| **脉冲狙击枪** | `pulse_sniper_rifle` | 单发高伤高速，通过较低射速平衡爆发能力 | 95 | 1.5s | 35 | 8 发 / 3.0s |
| **重型机枪** | `heavy_machine_gun` | 高射速大弹匣连发压制，携带时会降低移速与瞄准移速 | 5 | 0.2s | 25 | 100 发 / 6.0s |
| **RPG 火箭筒** | `rpg_launcher` | 低射速低弹速，命中敌人或障碍物后触发范围爆炸伤害 | 120 | 2.0s | 8 | 3 发 / 3.5s |

#### 道具与弹药改造系统

项目内置 17 种道具（弹药箱、外挂装甲、冰冻弹药、穿透弹药、分裂弹药、浮游炮、磁力地雷、过载核心、强化履带、瞄准镜等），通过 `ItemManager` 按 `playerID` 隔离存储并缓存属性修正值，分别作用于：
- **基础生存与经济**（`PlayerStats`）：最大生命、生命回复、移速、减伤、金币/掉落率与商店折扣。
- **子弹特效改造**（`BulletModifierSystem` + `EnhancedBullet`）：穿透次数、子弹分裂、冰冻/异常状态与暴击加成。

#### ScriptableObject 数据驱动配置

全部武器（`WeaponConfigAsset`）、武器升级（`WeaponUpgradeAsset`）与道具（`ItemConfigAsset`）均采用 ScriptableObject 配置并汇总至 `WeaponDatabase` / `ItemDatabase`，可在 Unity Inspector 中直观调整数值与图标：

| 武器配置示例（`WeaponConfigAsset`） | 道具配置示例（`ItemConfigAsset`） |
|---|---|
| ![武器配置](docs/images/config-weapon.jpg) | ![道具配置](docs/images/config-item.jpg) |

### 3.4 敌人 AI 与多端同步

- **有限状态机（FSM）**：`NetworkEnemy` 在 `Idle`（待机）→ `Move`（含巡逻、索敌、追击以及远程敌人的距离拉扯）→ `Attack`（近战触发器或远程弹幕攻击）→ `TakeDamage`（受击反馈）→ `Dead`（死亡与掉落结算）之间切换；通过 `BossEnemy` 扩展 Boss 行为，并配合 `EnemyDifficultyConfig` 随关卡深度提升属性与刷怪权重。
- **刷怪预警**：进入战斗房后，`EnemySpawnWarningSystem` 先在刷怪点显示红圈预警再生成敌人，降低突发贴脸挫败感。
- **主机权威 + 客机插值**：仅 `MasterClient` 运行 AI 状态机与伤害结算；其他客户端通过 `IPunObservable` 接收位置、旋转、血量、AI 状态与精灵朝向（`facingRight`），在移动态结合服务器时间差用 `Vector3.Lerp` 平滑插值，并经 `EnemyAnimationController` 的 RPC 同步动画事件。

### 3.5 倒地救援与环境交互

- **倒地与队友救援（`ReviveSystem`）**：多人模式下玩家生命值归零后进入半透明低速移动的倒地状态（无法射击）；存活队友靠近并长按救援按钮即可拉起队友，双方通过 RPC 实时同步救援进度条。全员倒地后由主机触发 `GameOver`。
- **可破坏环境（`DestructibleCrate` / `TreasureChest`）**：场景木箱与宝箱支持受击反馈、破坏动画与掉落物生成，多人模式下由主机统一网络实例化掉落金币、血包或武器。

---

## 四、技术难点与解决方案

### 4.1 多人世界一致性（随机地牢与房间状态）

- **难点**：肉鸽地牢每次布局随机，直接同步整张地图会产生大量流量；同时各端加载耗时不同，容易出现房间结构或门状态错位。
- **解决方案**：
  1. **确定性种子同步**：主机广播唯一 `int` 种子（`SyncDungeonSeed`），全员用 `Random.InitState(seed)` 本地生成一致的房间拓扑与特殊房分布。
  2. **延迟就绪通知**：主机发完种子后经 `NotifyDungeonComplete()` 延迟广播 `OnDungeonGenerationComplete`，待各端实例化完成后再统一进入 `Playing` 并生成玩家。
  3. **门与切房集中仲裁**：所有房门注册至 `DoorNetworkManager`，仅主机有权发送门状态变更 RPC；跨房走 `GameManager.TriggerGroupTeleport` 群体传送，避免队伍分散在不同房间。

### 4.2 战斗射击手感与高频网络同步优化

- **难点**：每颗子弹都走网络实例化并在远程重复判定碰撞，既会带来明显开火延迟，又会在高射速武器下引发 RPC 风暴与双倍伤害。
- **解决方案**：
  1. **本地即时反馈（客户端预测）**：本地玩家开火时立即生成子弹与声画效果，提供零延迟手感。
  2. **伤害权责与视觉分离**：远程端通过 `AuthoritativeFireRPC` 仅还原射击表现，不重复结算伤害；网络实体子弹由 `ShouldHandleCollision()` 校验归属权（`photonView.IsMine`）防止重复扣血。
  3. **高射速武器频控与连续射击同步**：针对重型机枪等高射速武器，使用 `StartContinuousFireRPC` / `StopContinuousFireRPC` 同步连续开火表现，并通过 `bulletRpcInterval`（默认 `0.15s`）限制射击同步 RPC 频率。

### 4.3 网络延迟抖动与远程物理冲突

- **难点**：2D 物理刚体在网络同步位置时容易与其他坦克/墙体发生碰撞回弹抖动；敌人移动在弱网下容易瞬移卡顿。
- **解决方案**：
  1. **远程玩家运动学隔离**：`NetworkPlayerController` 将远程玩家刚体设为 `Kinematic`（可配置 `Kinematic` / `LowFriction` / `Trigger`），完全由 `PhotonTransformView` 驱动底盘位置，消除多人碰撞抖动。
  2. **底盘与炮塔解耦同步**：底盘位置交由 `PhotonTransformView`，`NetworkPlayerController.OnPhotonSerializeView` 仅传输炮塔角度与存活状态并平滑插值，减少冗余数据。
  3. **动态延迟插值**：`NetworkEnemy` 依据 `PhotonNetwork.Time - info.SentServerTime` 计算 `syncDelay`，在移动态通过 `Vector3.Lerp` 平滑过渡位置与朝向。

### 4.4 多人异步节奏对齐

- **难点**：清房三选一奖励与终点房切关属于玩家异步交互，容易出现一人切关导致队友漏选奖励。
- **解决方案**：
  - **奖励选择屏障**：`RoomVictoryRewardSystem` 维护全员选择状态字典，本地选完后展示等待面板并上报 `RPC_PlayerCompletedSelection`，待全员（含中途离开容错）完成后广播 `RPC_AllPlayersCompleted`。
  - **终点集合确认**：`EndRoomPortal` 经 `PlayerEnteredRange` / `PlayerLeftRange` RPC 追踪传送区内玩家，多人模式下全员集合后才由房主触发 `LoadNextLevel()`。

---

## 五、肉鸽游戏设计思路

> 设计参考：[机核网 - 肉鸽游戏设计分析](https://www.gcores.com/articles/189926)

1. **随机性与策略性的平衡**
   - **随机地牢拓扑**：每次开局与每层切关生成新的房间连通结构与特殊房分布，带来不同的探索路径与资源取舍。
   - **随机掉落与三选一构筑**：清房三选一、宝箱与敌人掉落提供武器、升级与道具的随机组合，兼顾局内惊喜感与主动构筑决策。
   - **渐进式难度曲线**：通过 `EnemyDifficultyConfig` 随关卡深度平滑提升敌人生命、伤害、移速与刷怪权重，驱动玩家持续成长。
2. **坦克战斗与流派构筑**
   - **差异化武器定位**：普通炮塔、脉冲狙击枪、重型机枪与 RPG 在伤害、射速、换弹与移速影响上各具取舍。
   - **武器 × 道具协同放大**：例如重型机枪搭配弹药箱、分裂/冰冻弹药形成高覆盖控场流；脉冲狙击枪搭配暴击与穿透弹药强化单点爆发，鼓励玩家围绕核心武器构建流派。

---

## 六、开发环境、快速开始与工程结构

### 6.1 开发环境与技术栈

| 项目 | 配置 |
|---|---|
| Unity 版本 | `6000.6.6f1` |
| 渲染与 2D | Render Pipelines Core `17.6.0`、2D Pixel Perfect `6.0.0`、2D Tilemap、Post Processing `3.5.4` |
| 镜头与 UI | Cinemachine `6.6.0`、uGUI `2.6.0`（含 TextMeshPro）、Joystick Pack |
| 联机框架 | Photon PUN 2（`SendRate = 30`，`SerializationRate = 25`） |
| 辅助插件 | DOTween、Easy Performant Outline（EPO）、ParrelSync（本地多开联调） |

### 6.2 快速开始

1. 使用 **Unity `6000.6.6f1`** 打开项目根目录。
2. 打开主场景 `Assets/Scenes/MainScene.unity`（Build Settings 唯一启用的构建场景），点击 Play 即可进入主菜单体验单机模式。
3. **本地联机调试**：
   - 在 `Assets/Photon/PhotonUnityNetworking/Resources/PhotonServerSettings.asset` 中配置可用的 Photon AppId。
   - 可通过已安装的 **ParrelSync** 插件克隆工程实现本机双开联调。

### 6.3 目录结构与配置入口

```text
TankDungeon/
├── README.md                        # 英文说明（GitHub 默认首页）
├── README.zh-CN.md                  # 中文说明（本文档）
├── docs/
│   └── images/                      # 实机截图、小地图图标与配置示意图
└── Assets/
    ├── Scenes/
    │   ├── MainScene.unity          # 游戏主场景（构建入口）
    │   ├── SampleScene.unity        # 辅助/示例场景
    │   └── WeapenTest.unity         # 武器测试场景
    ├── Scripts/
    │   ├── Core/                    # GameManager、PhotonNetworkManager、奖励与全局引导
    │   ├── Dungeon/                 # 地牢生成、房间、门同步、传送器、特殊房间物体
    │   ├── Player/                  # 坦克控制、网络同步、属性状态、复活与输入适配
    │   ├── Combat/                  # 武器系统、升级、商店、子弹与弹药改造特效
    │   ├── Enemy/                   # 敌人 AI、Boss、波次控制、难度配置、掉落与编辑工具
    │   ├── Items/                   # ScriptableObject 道具数据与按玩家分离的道具管理
    │   ├── Map/                     # 小地图生成与房间状态图标
    │   ├── UI/                      # 主界面、联机大厅、HUD、武器/商店/换弹/摇杆 UI
    │   ├── Environment/             # 可破坏木箱与宝箱
    │   └── Audio/ Effects/ Utils/   # 音频、受击反馈与本地玩家工具类
    ├── Resources/
    │   ├── Config/                  # 武器/道具数据库、难度曲线与预警配置（ScriptableObject）
    │   ├── Prefabs/                 # Manager、Player、Enemy、Dungeon、Bullets、DropItem、Objects、UI
    │   └── Arts/ Audio/ Animation/ Font/ Material/
    ├── Photon/                      # Photon PUN 2 SDK
    └── Plugins/                     # DOTween、EPO、Joystick Pack、ParrelSync
```

- **ScriptableObject 配置位置**：`Assets/Resources/Config/` 下的 `WeaponDatabase.asset`、`ItemDatabase.asset`、`WeaponConfig/`、`WeaponUpgrade/`、`ItemConfig/`、`EnemyDifficultyCon/` 与 `VFXConfig/`。
- **编辑器辅助工具**：`Assets/Scripts/Enemy/Editor/` 内置 `EnemyRoomConfigTool` 与 `EnemySpawnDebugger` 窗口。
