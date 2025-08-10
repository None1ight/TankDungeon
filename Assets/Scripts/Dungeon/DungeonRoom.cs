using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Photon.Pun;

/// <summary>
/// 地牢房间 - 处理单个房间内的敌人生成和状态管理
/// </summary>
public class DungeonRoom : MonoBehaviourPun
{
    public enum RoomState
    {
        Inactive,   // 未激活
        Waiting,    // 等待玩家进入
        Active,     // 战斗中
        Cleared     // 已清理
    }

    [Header("房间设置")]
    public string roomName = "未命名房间";
    public int roomID = 0;
    public RoomState currentState = RoomState.Waiting;

    [Header("门和边界")]
    public RoomDoorConfiguration doorConfiguration;   // 直接引用门配置
    public Collider2D roomBoundary;

    [Header("敌人系统")]
    public RoomEnemyController roomEnemyController;
    public SpecialRoomObjectManager specialObjectManager; // 新增：特殊房间物体管理器
    public float spawnDelay = 1.0f;
    public bool lockDoorsOnEnter = true;
    public bool unlockDoorsWhenCleared = true;

    [Header("额外选项")]
    public bool isStartRoom = false;    // 是起始房间
    public bool isEndRoom = false;      // 是结束房间
    public bool isBossRoom = false;     // 是Boss房间
    public bool isShopRoom = false;     // 是商店房间
    public bool isTreasureRoom = false; // 是宝藏房间

    [Header("访问跟踪")]
    public bool hasBeenVisited = false; // 是否已被访问过
    public int visitCount = 0;          // 访问次数

    private List<GameObject> playersInRoom = new List<GameObject>();
    private bool hasActivated = false;

    private void Awake()
    {
        // 初始化新敌人系统
        if (roomEnemyController == null)
        {
            roomEnemyController = GetComponent<RoomEnemyController>();
        }

        // 初始化特殊房间物体管理器
        if (specialObjectManager == null)
        {
            specialObjectManager = GetComponent<SpecialRoomObjectManager>();
        }

        // 初始化房间边界
        if (roomBoundary == null)
        {
            roomBoundary = GetComponent<Collider2D>();
        }
        // 运行时校验：确保触发器开启，否则OnTrigger事件不会触发
        if (roomBoundary != null && !roomBoundary.isTrigger)
        {
            Debug.LogWarning($"[DungeonRoom] 房间 {roomName}(ID:{roomID}) 的Collider2D未勾选 isTrigger，将无法触发OnTriggerEnter2D/Stay2D。建议在预制体上勾选 isTrigger。", this);
        }

        // 初始化门配置
        if (doorConfiguration == null)
        {
            doorConfiguration = GetComponent<RoomDoorConfiguration>();
        }

        // 延迟注册门配置，等待 Start() 时正确的 roomID 被设置
        // 注册将在 Start() 方法中进行

        // 如果是起始房间，设置为已清理状态
        if (isStartRoom)
        {
            currentState = RoomState.Cleared;
        }
    }

    private void Start()
    {
        // 初始化本地数据
        playersInRoom = new List<GameObject>();

        // 获取组件引用
        if (roomBoundary == null)
        {
            roomBoundary = GetComponent<Collider2D>();
        }

        // 获取房间敌人控制器
        if (roomEnemyController == null)
        {
            roomEnemyController = GetComponent<RoomEnemyController>();
        }

        // 获取特殊房间物体管理器
        if (specialObjectManager == null)
        {
            specialObjectManager = GetComponent<SpecialRoomObjectManager>();
        }

        // 获取门配置
        if (doorConfiguration == null)
        {
            doorConfiguration = GetComponent<RoomDoorConfiguration>();
        }

        // 注册自己到地牢管理器（如果是主机或单机模式）
        if (IsOwnerOrSinglePlayer() && DungeonManager.Instance != null)
        {
            DungeonManager.Instance.RegisterRoom(this);
        }

        // 配置敌人
        if (roomEnemyController != null)
        {
            // 同步房间ID和类型
            roomEnemyController.roomID = roomID;

            // 根据房间属性设置类型
            if (isStartRoom)
                roomEnemyController.roomType = RoomEnemyController.RoomType.Start;
            else if (isBossRoom)
                roomEnemyController.roomType = RoomEnemyController.RoomType.Boss;
            else if (isEndRoom)
                roomEnemyController.roomType = RoomEnemyController.RoomType.End;
            else if (isShopRoom)
                roomEnemyController.roomType = RoomEnemyController.RoomType.Shop;
            else if (isTreasureRoom)
                roomEnemyController.roomType = RoomEnemyController.RoomType.Treasure;
            else
                roomEnemyController.roomType = RoomEnemyController.RoomType.Normal;

            Debug.Log($"配置房间 {roomID} 敌人控制器，类型: {roomEnemyController.roomType}");

            // 监听静态事件，当任何房间清理完成时检查是否是当前房间
            RoomEnemyController.OnRoomCleared += OnRoomEnemyControllerCleared;
        }

        // 注册门配置到门网络管理器（此时 roomID 已经被正确设置）
        if (doorConfiguration != null && DoorNetworkManager.Instance != null)
        {
            // 使用正确的 roomID 注册
            DoorNetworkManager.Instance.RegisterRoomDoor(roomID, doorConfiguration);
            Debug.Log($"房间 {roomID} ({roomName}) 的门配置已正确注册到门网络管理器");
        }
        else if (doorConfiguration != null)
        {
            Debug.LogWarning($"房间 {roomID} ({roomName}) 的门配置无法注册：门网络管理器不存在");
        }
        else
        {
            Debug.LogWarning($"房间 {roomID} ({roomName}) 没有门配置组件");
        }

        // 如果是起始房间，确保门是打开的
        if (isStartRoom && doorConfiguration != null)
        {
            doorConfiguration.OpenAllDoors();
        }

        // 初始状态设置
        if (currentState == RoomState.Inactive)
        {
            currentState = RoomState.Waiting;
        }

        Debug.Log($"房间 {roomName} (ID: {roomID}) 初始化完成，状态: {currentState}");
    }

    /// <summary>
    /// 处理房间敌人控制器的清理事件
    /// </summary>
    private void OnRoomEnemyControllerCleared(int clearedRoomID)
    {
        // 只处理当前房间的清理事件
        if (clearedRoomID == roomID && IsOwnerOrSinglePlayer())
        {
            Debug.Log($"接收到房间 {roomID} 敌人控制器清理事件，检查房间状态");
            CheckRoomCleared();
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        // 检测玩家进入房间
        if (other.CompareTag("Player"))
        {

            PlayerEnterRoom(other.gameObject);
        }
    }

    // 兜底：玩家通过传送等方式直接出现在房间内部时，Enter可能不触发，借助Stay保证进入一次
    private void OnTriggerStay2D(Collider2D other)
    {
        if (other.CompareTag("Player"))
        {
            if (!playersInRoom.Contains(other.gameObject))
            {
                PlayerEnterRoom(other.gameObject);
            }
            else
            {
                // 只有本地玩家时才确保DungeonManager已记录当前房间
                if (IsLocalPlayer(other.gameObject))
                {
                    var dungeonManager = GetOrCreateDungeonManager();
                    if (dungeonManager != null && dungeonManager.currentPlayerRoom != this)
                    {
                        Debug.Log($"DungeonRoom(Stay): 检测到本地玩家在房间 {roomID}，但DungeonManager记录的不是当前房间，进行修正");
                        dungeonManager.SetCurrentPlayerRoom(this);
                    }
                }
            }
        }
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        // 检测玩家离开房间
        if (other.CompareTag("Player"))
        {
            PlayerExitRoom(other.gameObject);
        }
    }

    /// <summary>
    /// 玩家进入房间处理
    /// </summary>
    public void PlayerEnterRoom(GameObject player)
    {
        if (!playersInRoom.Contains(player))
        {
            playersInRoom.Add(player);

            // 更新访问跟踪
            if (!hasBeenVisited)
            {
                hasBeenVisited = true;
                Debug.Log($"房间 {roomID} ({roomName}) 首次被访问");
            }
            visitCount++;

            // 如果是主机且房间尚未激活，则开始敌人生成
            // 但跳过已经清理的房间（如起始房间）
            if (IsOwnerOrSinglePlayer() && currentState == RoomState.Waiting && !hasActivated)
            {
                ActivateRoom();
            }

            // 新系统：通知房间敌人控制器（只有需要战斗的房间才通知）
            if (roomEnemyController != null && ShouldRoomHaveCombat())
            {
                roomEnemyController.OnPlayerEnterRoom();
                Debug.Log($"房间 {roomID} 需要战斗，通知敌人控制器");
            }
            else if (roomEnemyController != null)
            {
                Debug.Log($"房间 {roomID} 不需要战斗，跳过敌人控制器通知");
            }

            // 新系统：通知特殊房间物体管理器
            if (specialObjectManager != null)
            {
                specialObjectManager.OnPlayerEnterRoom();
            }

            // 只有本地玩家进入房间时才通知地牢管理器更新地图
            if (IsLocalPlayer(player))
            {
                var dungeonManager = GetOrCreateDungeonManager();
                if (dungeonManager != null)
                {
                    Debug.Log($"DungeonRoom: 本地玩家进入房间 {roomID} ({roomName})，通知DungeonManager");
                    dungeonManager.SetCurrentPlayerRoom(this);
                }
                else
                {
                    Debug.LogError($"DungeonRoom: 无法获取或创建DungeonManager！无法设置当前玩家房间 {roomID}");
                }
            }
            else
            {
                Debug.Log($"DungeonRoom: 远程玩家 {player.name} 进入房间 {roomID} ({roomName})，不更新本地地图");
            }
        }
    }

    /// <summary>
    /// 玩家离开房间处理
    /// </summary>
    public void PlayerExitRoom(GameObject player)
    {
        if (playersInRoom.Contains(player))
        {
            playersInRoom.Remove(player);

            // 新系统：通知房间敌人控制器
            if (roomEnemyController != null)
            {
                roomEnemyController.OnPlayerExitRoom();
            }
        }
    }

    /// <summary>
    /// 激活房间，开始生成敌人
    /// </summary>
    [PunRPC]
    public void ActivateRoom()
    {
        if (currentState != RoomState.Waiting) return;

        hasActivated = true;

        // 检查是否需要战斗的房间
        bool needsCombat = ShouldRoomHaveCombat();

        if (needsCombat)
        {
            // 需要战斗的房间设置为激活状态并锁门
            currentState = RoomState.Active;

            // 锁定所有门
            if (lockDoorsOnEnter && doorConfiguration != null)
            {
                Debug.Log($"房间 {roomName} 激活战斗模式，锁定门");
                doorConfiguration.LockAllDoors();
            }

            // 延迟生成敌人
            StartCoroutine(DelayedEnemySpawn());
            Debug.Log($"房间 {roomName} (ID: {roomID}) 已激活，开始生成敌人");
        }
        else
        {
            // 不需要战斗的房间直接设置为已清理状态
            currentState = RoomState.Cleared;

            // 确保门是开启的
            if (doorConfiguration != null)
            {
                doorConfiguration.UnlockAllDoors();
                Debug.Log($"房间 {roomName} 无需战斗，保持门开启");
            }

            Debug.Log($"房间 {roomName} (ID: {roomID}) 已激活，无需战斗");
        }
    }

    /// <summary>
    /// 延迟生成敌人
    /// </summary>
    private IEnumerator DelayedEnemySpawn()
    {
        yield return new WaitForSeconds(spawnDelay);

        // 使用新系统RoomEnemyController
        if (roomEnemyController != null)
        {
            // 新系统已经在PlayerEnterRoom中自动处理敌人生成
            Debug.Log($"房间 {roomName} 使用新敌人系统，敌人生成已自动启动");
        }
        else
        {
            Debug.LogWarning($"房间 {roomName} 没有配置 RoomEnemyController！请使用部署工具添加新敌人系统。");
        }
    }

    /// <summary>
    /// 检查房间是否已清理
    /// </summary>
    public void CheckRoomCleared()
    {
        // 只有主机执行检查（如果没有PhotonView，则单机模式直接执行）
        if (!IsOwnerOrSinglePlayer()) return;

        bool roomIsCleared = false;

        // 使用新系统RoomEnemyController
        if (roomEnemyController != null)
        {
            roomIsCleared = roomEnemyController.IsRoomCleared();
        }
        else
        {
            // 没有敌人系统的房间（如起始房间）直接标记为已清理
            roomIsCleared = true;
            Debug.LogWarning($"房间 {roomName} 没有配置 RoomEnemyController，直接标记为已清理");
        }

        if (roomIsCleared)
        {
            RoomCleared();
        }
    }

    /// <summary>
    /// 房间已清理处理
    /// </summary>
    [PunRPC]
    public void RoomCleared()
    {
        if (currentState == RoomState.Cleared) return;

        currentState = RoomState.Cleared;

        // 解锁所有门
        if (unlockDoorsWhenCleared && doorConfiguration != null)
        {
            doorConfiguration.UnlockAllDoors();
        }

        // 新系统会自动处理敌人停止生成和清理
        // RoomEnemyController 监听房间清理事件并自动停止生成

        // 通知地牢管理器房间已清理
        if (DungeonManager.Instance != null)
        {
            DungeonManager.Instance.OnRoomCleared(this);
        }

        Debug.Log($"房间 {roomName} (ID: {roomID}) 已清理");
    }

    /// <summary>
    /// 获取房间内敌人数量
    /// </summary>
    public int GetEnemyCount()
    {
        return roomEnemyController?.GetCurrentEnemyCount() ?? 0;
    }

    /// <summary>
    /// 获取房间内的玩家数量
    /// </summary>
    public int GetPlayerCount()
    {
        return playersInRoom.Count;
    }

    /// <summary>
    /// 判断房间是否需要战斗
    /// </summary>
    private bool ShouldRoomHaveCombat()
    {
        // 起始房间不需要战斗
        if (isStartRoom)
            return false;

        // 结束房间不需要战斗
        if (isEndRoom)
            return false;

        // 商店房间不需要战斗
        if (isShopRoom)
            return false;

        // 宝藏房间不需要战斗
        if (isTreasureRoom)
            return false;

        // 检查是否有敌人控制器且配置了敌人
        if (roomEnemyController != null)
        {
            // 检查是否有敌人预制体配置
            if (roomEnemyController.enemyPrefabs != null && roomEnemyController.enemyPrefabs.Length > 0)
            {
                // 检查房间类型，只有Normal房间和Boss房间需要战斗
                RoomEnemyController.RoomType roomType = roomEnemyController.roomType;
                return roomType == RoomEnemyController.RoomType.Normal ||
                       roomType == RoomEnemyController.RoomType.Boss;
            }
        }

        // 默认不需要战斗
        return false;
    }

    #region 调试方法

    /// <summary>
    /// 调试房间ID设置
    /// </summary>
    [ContextMenu("调试房间ID")]
    public void DebugRoomID()
    {
        Debug.Log($"=== 房间ID调试信息 ===" +
                $"房间名称: {roomName}" +
                $"房间ID: {roomID}" +
                $"GameObject名称: {gameObject.name}" +
                $"门配置: {(doorConfiguration != null ? "存在" : "不存在")}");


        if (DoorNetworkManager.Instance != null)
        {
            bool isRegistered = DoorNetworkManager.Instance.IsRoomRegistered(roomID);
            Debug.Log($"是否已注册到门网络管理器: {isRegistered}");
        }
        else
        {
            Debug.LogWarning("门网络管理器不存在");
        }

        Debug.Log("===================");
    }

    /// <summary>
    /// 调试房间战斗状态
    /// </summary>
    [ContextMenu("调试房间战斗状态")]
    public void DebugCombatStatus()
    {
        Debug.Log($"=== 房间战斗状态调试 ===");
        Debug.Log($"房间名称: {roomName} (ID: {roomID})");
        Debug.Log($"房间状态: {currentState}");
        Debug.Log($"是起始房间: {isStartRoom}");
        Debug.Log($"是结束房间: {isEndRoom}");
        Debug.Log($"是Boss房间: {isBossRoom}");
        Debug.Log($"是商店房间: {isShopRoom}");
        Debug.Log($"是宝藏房间: {isTreasureRoom}");
        Debug.Log($"是否需要战斗: {ShouldRoomHaveCombat()}");
        Debug.Log($"已激活: {hasActivated}");
        Debug.Log($"房间内玩家数: {playersInRoom.Count}");

        if (roomEnemyController != null)
        {
            Debug.Log($"敌人控制器: 存在");
            Debug.Log($"敌人控制器类型: {roomEnemyController.roomType}");
            Debug.Log($"敌人预制体数量: {roomEnemyController.enemyPrefabs?.Length ?? 0}");
            Debug.Log($"当前敌人数量: {roomEnemyController.GetCurrentEnemyCount()}");
        }
        else
        {
            Debug.Log($"敌人控制器: 不存在");
        }

        if (doorConfiguration != null)
        {
            Debug.Log($"门状态: {doorConfiguration.currentState}");
        }
        else
        {
            Debug.Log($"门配置: 不存在");
        }

        Debug.Log("====================");
    }

    /// <summary>
    /// 测试锁定门
    /// </summary>
    [ContextMenu("测试锁定房间门")]
    public void TestLockRoomDoors()
    {
        Debug.Log($"=== 手动测试锁定房间门: {roomName} (ID: {roomID}) ===");

        if (doorConfiguration != null)
        {
            Debug.Log($"主机状态: {PhotonNetwork.IsMasterClient}");
            Debug.Log($"房间PhotonView: ViewID={photonView?.ViewID}, IsMine={photonView?.IsMine}");
            Debug.Log($"门配置PhotonView: ViewID={doorConfiguration.photonView?.ViewID}, IsMine={doorConfiguration.photonView?.IsMine}");

            doorConfiguration.LockAllDoors();
        }
        else
        {
            Debug.LogError("门配置组件为空！");
        }
    }

    /// <summary>
    /// 测试解锁门
    /// </summary>
    [ContextMenu("测试解锁房间门")]
    public void TestUnlockRoomDoors()
    {
        Debug.Log($"=== 手动测试解锁房间门: {roomName} ===");

        if (doorConfiguration != null)
        {
            doorConfiguration.UnlockAllDoors();
        }
        else
        {
            Debug.LogError("门配置组件为空！");
        }
    }

    /// <summary>
    /// 强制设置房间为已清理状态
    /// </summary>
    [ContextMenu("强制清理房间")]
    public void ForceRoomCleared()
    {
        Debug.Log($"=== 强制清理房间: {roomName} ===");

        currentState = RoomState.Cleared;

        // 解锁所有门
        if (doorConfiguration != null)
        {
            doorConfiguration.UnlockAllDoors();
            Debug.Log("已解锁所有门");
        }

        // 停止敌人生成
        if (roomEnemyController != null)
        {
            roomEnemyController.StopEnemySpawning();
            roomEnemyController.ClearAllEnemies();
            Debug.Log("已停止敌人生成并清理所有敌人");
        }

        Debug.Log($"房间 {roomName} 已强制设置为清理状态");
    }

    /// <summary>
    /// 调试房间网络状态
    /// </summary>
    [ContextMenu("调试房间网络状态")]
    public void DebugRoomNetworkStatus()
    {
        Debug.Log("=== 房间网络状态调试 ===" +
            $"房间名称: {roomName}" +
            $"房间ID: {roomID}" +
            $"房间状态: {currentState}" +
            $"是否为主机: {PhotonNetwork.IsMasterClient}" +
            $"房间PhotonView: 存在={photonView != null}, ViewID={photonView?.ViewID}, IsMine={photonView?.IsMine}");


        if (doorConfiguration != null)
        {
            Debug.Log($"门配置: 存在=true, 状态={doorConfiguration.currentState}");
            Debug.Log($"门配置PhotonView: 存在={doorConfiguration.photonView != null}, ViewID={doorConfiguration.photonView?.ViewID}, IsMine={doorConfiguration.photonView?.IsMine}");
        }
        else
        {
            Debug.LogError("门配置组件为空！");
        }

        Debug.Log($"房间内玩家数量: {playersInRoom.Count}");
        Debug.Log("=== 调试完成 ===");
    }

    [ContextMenu("测试敌人清理和门解锁")]
    public void TestEnemyClearAndDoorUnlock()
    {
        Debug.Log("=== 开始测试敌人清理和门解锁功能 ===");

        if (roomEnemyController != null)
        {
            Debug.Log($"房间 {roomID} 当前敌人数量: {roomEnemyController.GetCurrentEnemyCount()}");
            Debug.Log($"房间 {roomID} 是否已清理: {roomEnemyController.IsRoomCleared()}");

            // 强制清理所有敌人来测试
            Debug.Log("强制清理所有敌人以测试门解锁功能...");
            roomEnemyController.ClearAllEnemies();

            // 延迟检查结果
            StartCoroutine(DelayedTestResult());
        }
        else
        {
            Debug.LogWarning("房间没有敌人控制器，无法测试");
        }
    }

    /// <summary>
    /// 测试群体传送触发条件
    /// </summary>
    [ContextMenu("测试群体传送触发条件")]
    public void TestGroupTeleportTrigger()
    {
        Debug.Log("=== 测试群体传送触发条件 ===");
        Debug.Log($"房间 {roomID} ({roomName})");
        Debug.Log($"房间类型: {GetRoomTypeDescription()}");
        Debug.Log($"是Normal房间: {IsNormalRoom()}");
        Debug.Log($"是Boss房间: {IsBossRoom()}");
        Debug.Log($"已被访问: {hasBeenVisited}");
        Debug.Log($"访问次数: {visitCount}");
        Debug.Log($"当前状态: {currentState}");
        Debug.Log($"是否应该触发群体传送: {ShouldTriggerGroupTeleport()}");
        Debug.Log("=== 测试完成 ===");
    }

    private IEnumerator DelayedTestResult()
    {
        yield return new WaitForSeconds(1f);

        Debug.Log($"测试结果 - 房间状态: {currentState}");
        if (doorConfiguration != null)
        {
            Debug.Log($"测试结果 - 门状态: {doorConfiguration.currentState}");
        }

        if (currentState == RoomState.Cleared)
        {
            Debug.Log("✅ 测试成功：房间已清理，门应该已解锁");
        }
        else
        {
            Debug.LogError("❌ 测试失败：房间状态不正确");
        }
    }

    #endregion

    private void OnDestroy()
    {
        // 注销敌人控制器事件监听
        RoomEnemyController.OnRoomCleared -= OnRoomEnemyControllerCleared;

        // 注销门配置
        if (DoorNetworkManager.Instance != null)
        {
            DoorNetworkManager.Instance.UnregisterRoomDoor(roomID);
        }

        // 从地牢管理器注销
        if (DungeonManager.Instance != null)
        {
            // 这里不需要显式注销，因为DungeonManager会在场景销毁时自动清理
        }
    }

    #region 房间访问和类型检查辅助方法

    /// <summary>
    /// 检查是否是Normal房间（非特殊房间）
    /// </summary>
    public bool IsNormalRoom()
    {
        return !isStartRoom && !isEndRoom && !isBossRoom && !isShopRoom && !isTreasureRoom;
    }

    /// <summary>
    /// 检查是否是Boss房间
    /// </summary>
    public bool IsBossRoom()
    {
        return isBossRoom;
    }

    /// <summary>
    /// 检查房间是否需要群体传送（仅未探索过的Normal房间）
    /// </summary>
    public bool ShouldTriggerGroupTeleport()
    {
        bool isNormalRoom = IsNormalRoom(); // 只有Normal房间，不包括Boss房间
        bool isFirstVisit = !hasBeenVisited;
        bool isNotCleared = currentState != RoomState.Cleared;

        Debug.Log($"房间 {roomID} 群体传送检查: 是Normal房间={isNormalRoom}, 首次访问={isFirstVisit}, 未清理={isNotCleared}, 当前状态={currentState}");
        
        // 严格的群体传送条件：必须是Normal房间 且 首次访问 且 未清理
        bool shouldTrigger = isNormalRoom && isFirstVisit && isNotCleared;
        
        Debug.Log($"房间 {roomID} 最终群体传送决定: {shouldTrigger}");
        return shouldTrigger;
    }

    /// <summary>
    /// 获取房间类型描述
    /// </summary>
    public string GetRoomTypeDescription()
    {
        if (isStartRoom) return "Start";
        if (isBossRoom) return "Boss";
        if (isEndRoom) return "End";
        if (isShopRoom) return "Shop";
        if (isTreasureRoom) return "Treasure";
        return "Normal";
    }
    #endregion

    #region 玩家识别辅助方法

    /// <summary>
    /// 判断指定玩家是否是本地玩家
    /// </summary>
    /// <param name="player">玩家GameObject</param>
    /// <returns>如果是本地玩家返回true</returns>
    private bool IsLocalPlayer(GameObject player)
    {
        if (player == null) return false;
        
        // 检查PhotonView组件
        PhotonView photonView = player.GetComponent<PhotonView>();
        if (photonView != null)
        {
            // 联机模式：检查是否是本地拥有的玩家
            bool isLocal = photonView.IsMine;
            Debug.Log($"玩家 {player.name} 联机模式检查: IsMine={isLocal}");
            return isLocal;
        }
        else
        {
            // 单机模式：通过GameManager检查是否是本地玩家
            var gameManager = GameManager.Instance;
            if (gameManager != null)
            {
                var localPlayer = gameManager.GetLocalPlayer();
                bool isLocal = localPlayer != null && localPlayer.gameObject == player;
                Debug.Log($"玩家 {player.name} 单机模式检查: 是本地玩家={isLocal}");
                return isLocal;
            }
            else
            {
                Debug.LogWarning($"无法获取GameManager，假设玩家 {player.name} 是本地玩家");
                return true; // 默认情况下假设是本地玩家
            }
        }
    }

    /// <summary>
    /// 测试玩家识别功能
    /// </summary>
    [ContextMenu("测试玩家识别")]
    public void TestPlayerIdentification()
    {
        Debug.Log("=== 测试玩家识别功能 ===");
        Debug.Log($"房间: {roomName} (ID: {roomID})");
        Debug.Log($"房间内玩家数量: {playersInRoom.Count}");
        
        foreach (var player in playersInRoom)
        {
            if (player != null)
            {
                bool isLocal = IsLocalPlayer(player);
                var photonView = player.GetComponent<PhotonView>();
                Debug.Log($"玩家: {player.name}, 是本地玩家: {isLocal}, PhotonViewID: {photonView?.ViewID ?? -1}, IsMine: {photonView?.IsMine ?? false}");
            }
        }
        
        Debug.Log("=== 玩家识别测试完成 ===");
    }

    #endregion

    #region DungeonManager辅助方法

    /// <summary>
    /// 获取或创建DungeonManager实例
    /// </summary>
    /// <returns>DungeonManager实例，如果无法创建则返回null</returns>
    private DungeonManager GetOrCreateDungeonManager()
    {
        // 首先尝试获取现有实例
        if (DungeonManager.Instance != null)
        {
            return DungeonManager.Instance;
        }

        // 如果实例为空，尝试在场景中查找
        var dungeonManager = FindObjectOfType<DungeonManager>();
        if (dungeonManager != null)
        {
            Debug.LogWarning("DungeonRoom: 在场景中找到DungeonManager，但Instance为空，可能存在初始化问题");
            return dungeonManager;
        }

        // 如果场景中也没有，尝试创建一个新的（仅在单机模式下）
        if (!PhotonNetwork.IsConnected)
        {
            Debug.LogWarning("DungeonRoom: DungeonManager不存在，在单机模式下创建新实例");
            var go = new GameObject("DungeonManager");
            dungeonManager = go.AddComponent<DungeonManager>();
            return dungeonManager;
        }

        Debug.LogError("DungeonRoom: 在联机模式下无法创建DungeonManager，请确保场景中存在DungeonManager");
        return null;
    }

    #endregion

    /// <summary>
    /// 检查当前实例是否为拥有者（主机）或者是单机模式
    /// </summary>
    /// <returns>如果是拥有者或单机模式返回true</returns>
    private bool IsOwnerOrSinglePlayer()
    {
        // 如果没有PhotonView组件，则认为是单机模式
        if (photonView == null)
        {
            return true;
        }

        // 如果没有连接到Photon网络，则认为是单机模式
        if (!PhotonNetwork.IsConnected)
        {
            return true;
        }

        // 如果连接了，则检查是否为拥有者
        return photonView.IsMine;
    }
}