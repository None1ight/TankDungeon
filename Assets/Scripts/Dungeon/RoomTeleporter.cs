using UnityEngine;
using System.Collections;
using Photon.Pun;
using System.Collections.Generic; // Added for List

/// <summary>
/// 房间传送器
/// 负责处理玩家传送和视角切换
/// </summary>
public class RoomTeleporter : MonoBehaviour
{
    private DungeonGenerator.RoomConnection connection;
    private bool isFromRoom;
    private DungeonGenerator dungeonGenerator;
    private bool canTeleport = true;
    private float teleportCooldown = 2f; // 增加冷却时间
    private bool isTeleporting = false; // 新增：防止重复传送
    
    // 全局传送状态（所有传送器共享）
    private static bool isAnyTeleporting = false;
    
    [Header("多人传送设置")]
    [SerializeField] private float multiPlayerSpacing = 1.5f; // 多人传送时玩家间距
    [SerializeField] private float maxTeleportRadius = 2.5f; // 最大传送分散半径
    
    // 缓存门配置组件以检查门状态
    private RoomDoorConfiguration doorConfiguration;

    // 房间安全边界与防挤出设置
    private const float roomHalfWidthSafe = 13f;   // x ±13
    private const float roomHalfHeightSafe = 4f;   // y ±4
    private const float boundsMargin = 0.2f;       // 边界安全余量
    private const float doorInnerBaseOffset = 0.8f; // 在原始传送点基础上再向房间内部偏移，避免贴墙
    private const bool temporarilyDisablePlayerCollisions = true; // 传送时临时关闭玩家间碰撞
    private const float playerCollisionIgnoreDuration = 0.6f;
    
    public void Initialize(DungeonGenerator.RoomConnection roomConnection, bool fromRoom, DungeonGenerator generator)
    {
        connection = roomConnection;
        isFromRoom = fromRoom;
        dungeonGenerator = generator;
        
        // 获取当前房间的门配置组件
        FindDoorConfiguration();
    }
    
    /// <summary>
    /// 查找并缓存门配置组件
    /// </summary>
    private void FindDoorConfiguration()
    {
        
        // 从当前传送点向上查找，找到房间根对象的RoomDoorConfiguration组件
        Transform current = transform;
        int searchDepth = 0;
        
        while (current != null && searchDepth < 10) // 防止无限循环
        {
            // Debug.Log($"  检查层级 {searchDepth}: {current.name}");
            
            doorConfiguration = current.GetComponent<RoomDoorConfiguration>();
            if (doorConfiguration != null)
            {
                //Debug.Log($"门配置当前状态: {doorConfiguration.currentState}");
                break;
            }
            
            current = current.parent;
            searchDepth++;
        }
        
        if (doorConfiguration == null)
        {
            Debug.LogError($"传送触发器 {gameObject.name} 未找到对应的门配置组件！");
            Debug.LogError($"搜索了 {searchDepth} 层级，传送器路径: {GetHierarchyPath(transform)}");
            
            // 尝试在场景中查找所有RoomDoorConfiguration组件
            RoomDoorConfiguration[] allConfigs = FindObjectsOfType<RoomDoorConfiguration>();
            Debug.LogError($"场景中共有 {allConfigs.Length} 个门配置组件:");
            foreach (var config in allConfigs)
            {
                Debug.LogError($"  - {config.name} 路径: {GetHierarchyPath(config.transform)}");
            }
        }
    }
    
    /// <summary>
    /// 获取GameObject在层级中的完整路径
    /// </summary>
    private string GetHierarchyPath(Transform t)
    {
        string path = t.name;
        while (t.parent != null)
        {
            t = t.parent;
            path = t.name + "/" + path;
        }
        return path;
    }
    
    private void OnTriggerEnter2D(Collider2D other)
    {
        // Player才能触发
        if (!other.CompareTag("Player")) return;

        PhotonView pv = other.GetComponent<PhotonView>();

        Debug.Log($"传送触发器被触发: 玩家={other.name}, 是否为本地玩家={pv?.IsMine}, PhotonView存在={pv != null}");

        // 只有本地玩家才能触发传送，但会传送所有玩家
        if (pv != null && pv.IsMine && canTeleport && !isTeleporting && !isAnyTeleporting)
        {
            // 强制刷新门配置引用（确保最新状态）
            if (doorConfiguration == null)
            {
                Debug.LogWarning("门配置组件为空，尝试重新查找...");
                FindDoorConfiguration();
            }
            
            // 检查门是否锁定
            bool doorBlocked = IsDoorLocked();
            Debug.Log($"门状态检查结果: doorBlocked={doorBlocked}, doorConfig存在={doorConfiguration != null}");
            
            if (doorBlocked)
            {
                Debug.LogWarning($"门被锁定/关闭，玩家 {other.name} 无法通过传送门 {gameObject.name}");
                Debug.LogWarning($"门状态: {(doorConfiguration != null ? doorConfiguration.currentState.ToString() : "门配置为空")} ");
                return;
            }
            
            Debug.Log($"本地玩家 {other.name} 触发群体传送门 {gameObject.name}");
            
            // 获取目标房间信息
            int targetRoomID = isFromRoom ? connection.toRoomID : connection.fromRoomID;
            Vector3 targetPosition = (isFromRoom ? connection.toSpawnPoint : connection.fromSpawnPoint)?.position ?? Vector3.zero;
            
            // 调整传送位置，避免玩家卡在门里
            targetPosition = AdjustTeleportPosition(targetPosition);
            
            // 检查目标房间是否需要群体传送
            //todo: 其他联机玩家进入房间 延迟3s 并且显示倒计时ui
            bool shouldGroupTeleport = ShouldTriggerGroupTeleportToRoom(targetRoomID);
            
            if (!shouldGroupTeleport)
            {
                Debug.Log($"🚶 目标房间 {targetRoomID} 使用单人传送");
                // 使用原有的单人传送逻辑
                StartCoroutine(TeleportPlayer(other.gameObject));
                return;
            }
            
            Debug.Log($"👥 目标房间 {targetRoomID} 触发群体传送");
            
            // 通过GameManager发送群体传送RPC
            if (PhotonNetwork.IsConnected && GameManager.Instance != null)
            {
                // 使用GameManager的PhotonView来发送RPC
                GameManager.Instance.photonView.RPC("TriggerGroupTeleport", RpcTarget.All, targetRoomID, targetPosition.x, targetPosition.y, targetPosition.z);
            }
            else
            {
                // 单机模式：直接执行群体传送
                StartCoroutine(ExecuteGroupTeleport(targetRoomID, targetPosition));
            }
        }
        else
        {
            // 调试非本地玩家或传送状态的情况
            if (pv != null && !pv.IsMine)
            {
                Debug.Log($"非本地玩家 {other.name} 触发传送门，被忽略");
            }
            else if (!canTeleport)
            {
                Debug.Log($"传送器冷却中，玩家 {other.name} 无法触发传送");
            }
            else if (isTeleporting)
            {
                Debug.Log($"传送器正在执行传送，玩家 {other.name} 无法触发");
            }
            else if (isAnyTeleporting)
            {
                Debug.Log($"全局传送正在进行中，玩家 {other.name} 无法触发传送");
            }
        }
    }
    
    /// <summary>
    /// 检查门是否锁定或关闭
    /// </summary>
    /// <returns>如果门锁定或关闭返回true，否则返回false</returns>
    private bool IsDoorLocked()
    {
        if (doorConfiguration == null)
        {
            Debug.LogWarning($"⚠️ 传送器 {gameObject.name} 没有门配置组件，允许通行（向后兼容）");
            return false;
        }
        
        // 获取当前门状态
        DoorState currentState = doorConfiguration.currentState;
        
        // 检查门状态，只有开启状态才允许通过
        bool isBlocked = currentState != DoorState.Open;
        
        /*// 详细的调试日志
        Debug.Log($"    门状态详细检查:");
        Debug.Log($"   门配置组件: {doorConfiguration.name}");
        Debug.Log($"   当前状态: {currentState}");
        Debug.Log($"   是否阻挡: {isBlocked}");
        Debug.Log($"   传送器: {gameObject.name}");
        */
        
        if (isBlocked)
        {
            Debug.LogWarning($"门状态检查: {currentState} - 玩家无法通过");
        }
        else
        {
            Debug.Log($"    门状态检查: {currentState} - 玩家可以通过");
        }
        
        return isBlocked;
    }
    
    /// <summary>
    /// 检查是否应该对目标房间触发群体传送
    /// </summary>
    /// <param name="targetRoomID">目标房间ID</param>
    /// <returns>如果是未访问的Normal或Boss房间返回true</returns>
    private bool ShouldTriggerGroupTeleportToRoom(int targetRoomID)
    {
        // 查找目标房间的DungeonRoom组件
        DungeonRoom[] allRooms = FindObjectsOfType<DungeonRoom>();
        DungeonRoom targetRoom = null;
        
        foreach (var room in allRooms)
        {
            if (room.roomID == targetRoomID)
            {
                targetRoom = room;
                break;
            }
        }
        
        if (targetRoom == null)
        {
            Debug.LogWarning($"未找到房间ID为 {targetRoomID} 的DungeonRoom组件，默认允许群体传送");
            return true; // 默认允许群体传送
        }
        
        // 使用DungeonRoom的ShouldTriggerGroupTeleport方法
        bool shouldTrigger = targetRoom.ShouldTriggerGroupTeleport();
        
        // 详细的传送决定日志
        string decision = shouldTrigger ? "✅ 触发群体传送" : "❌ 使用单人传送";
        string reason = "";
        if (!targetRoom.IsNormalRoom())
        {
            reason = "非Normal房间";
        }
        else if (targetRoom.hasBeenVisited)
        {
            reason = "已访问过";
        }
        else if (targetRoom.currentState == DungeonRoom.RoomState.Cleared)
        {
            reason = "已清理过";
        }
        else if (shouldTrigger)
        {
            reason = "满足所有条件";
        }
        
        Debug.Log($"🎯 目标房间 {targetRoomID} ({targetRoom.GetRoomTypeDescription()}) 传送决定: {decision} (原因: {reason})");
        
        return shouldTrigger;
    }

    #region 调试用
    
    /// <summary>
    /// 强制刷新门配置组件引用
    /// </summary>
    [ContextMenu("刷新门配置引用")]
    public void RefreshDoorConfiguration()
    {
        FindDoorConfiguration();
        Debug.Log($"门配置已刷新: {doorConfiguration?.name ?? "未找到"}");
    }
    
    /// <summary>
    /// 测试门状态检查
    /// </summary>
    [ContextMenu("测试门状态检查")]
    public void TestDoorStateCheck()
    {
        Debug.Log("=== 手动测试门状态检查 ===");
        bool isBlocked = IsDoorLocked();
        Debug.Log($"门是否阻挡传送: {isBlocked}");
        Debug.Log("=== 测试完成 ===");
    }
    
    
    
    /// <summary>
    /// 计算多玩家传送时的分散位置
    /// 保留旧方法（兼容），新实现请使用 CalculatePositionsInsideRoom
    /// </summary>
    private List<Vector3> CalculateMultiPlayerTeleportPositions(Vector3 centerPosition, int playerCount)
    {
        List<Vector3> positions = new List<Vector3>();
        
        if (playerCount <= 0)
        {
            return positions;
        }
        
        // 单个玩家时直接使用中心位置
        if (playerCount == 1)
        {
            positions.Add(centerPosition);
            return positions;
        }
        
        // 多个玩家时的分散配置（旧逻辑）
        float playerSpacing = multiPlayerSpacing; // 玩家之间的间距
        float maxRadius = maxTeleportRadius; // 最大分散半径
        
        if (playerCount == 2)
        {
            // 两个玩家：左右分布
            positions.Add(centerPosition + Vector3.left * (playerSpacing * 0.5f));
            positions.Add(centerPosition + Vector3.right * (playerSpacing * 0.5f));
        }
        else if (playerCount == 3)
        {
            // 三个玩家：三角形分布
            positions.Add(centerPosition); // 中心
            positions.Add(centerPosition + Vector3.left * playerSpacing + Vector3.down * (playerSpacing * 0.5f));
            positions.Add(centerPosition + Vector3.right * playerSpacing + Vector3.down * (playerSpacing * 0.5f));
        }
        else if (playerCount == 4)
        {
            // 四个玩家：十字形分布
            positions.Add(centerPosition + Vector3.up * playerSpacing);
            positions.Add(centerPosition + Vector3.down * playerSpacing);
            positions.Add(centerPosition + Vector3.left * playerSpacing);
            positions.Add(centerPosition + Vector3.right * playerSpacing);
        }
        else
        {
            // 更多玩家：圆形分布
            float angleStep = 360f / playerCount;
            for (int i = 0; i < playerCount; i++)
            {
                float angle = i * angleStep * Mathf.Deg2Rad;
                float radius = Mathf.Min(maxRadius, playerSpacing * Mathf.Max(1f, playerCount * 0.3f));
                
                Vector3 offset = new Vector3(
                    Mathf.Cos(angle) * radius,
                    Mathf.Sin(angle) * radius,
                    0f
                );
                
                positions.Add(centerPosition + offset);
            }
        }
        
        Debug.Log($"为 {playerCount} 个玩家计算传送位置，使用间距: {playerSpacing}");
        
        return positions;
    }
    
    /// <summary>
    /// 根据门的方向调整传送位置，避免玩家卡在门里
    /// </summary>
    /// <param name="originalPosition">原始传送位置</param>
    /// <returns>调整后的传送位置</returns>
    private Vector3 AdjustTeleportPosition(Vector3 originalPosition)
    {
        Vector3 adjustedPosition = originalPosition;
        
        // 获取传送的门方向
        DungeonLayoutGenerator.DoorDirection fromDir = isFromRoom ? connection.fromDoor : connection.toDoor;
        DungeonLayoutGenerator.DoorDirection toDir = isFromRoom ? connection.toDoor : connection.fromDoor;
        
        // 额外的安全偏移距离（在DungeonConnectionManager基础偏移之上的补充）
        float extraSafetyOffset = 0.5f;
        
        // 根据目标门的方向，进一步向房间内部偏移
        switch (toDir)
        {
            case DungeonLayoutGenerator.DoorDirection.Up:
                // 传送到上门时，额外向下偏移（进入房间内部）
                adjustedPosition += Vector3.down * extraSafetyOffset;
                Debug.Log($"传送到上门，额外向下偏移{extraSafetyOffset}个单位");
                break;
                
            case DungeonLayoutGenerator.DoorDirection.Down:
                // 传送到下门时，额外向上偏移（进入房间内部）
                adjustedPosition += Vector3.up * extraSafetyOffset;
                Debug.Log($"传送到下门，额外向上偏移{extraSafetyOffset}个单位");
                break;
                
            case DungeonLayoutGenerator.DoorDirection.Left:
                // 传送到左门时，额外向右偏移（进入房间内部）
                adjustedPosition += Vector3.right * extraSafetyOffset;
                Debug.Log($"传送到左门，额外向右偏移{extraSafetyOffset}个单位");
                break;
                
            case DungeonLayoutGenerator.DoorDirection.Right:
                // 传送到右门时，额外向左偏移（进入房间内部）
                adjustedPosition += Vector3.left * extraSafetyOffset;
                Debug.Log($"传送到右门，额外向左偏移{extraSafetyOffset}个单位");
                break;
        }
        
        Debug.Log($"传送位置最终调整: 从{fromDir}门到{toDir}门，原始位置: {originalPosition} -> 最终位置: {adjustedPosition}");
        
        return adjustedPosition;
    }
    
    /// <summary>
    /// 测试群体传送功能
    /// </summary>
    [ContextMenu("测试群体传送")]
    public void TestGroupTeleport()
    {
        if (connection == null)
        {
            Debug.LogError("传送器连接信息为空，无法测试");
            return;
        }
        
        Debug.Log("=== 测试群体传送功能 ===");
        int targetRoomID = isFromRoom ? connection.toRoomID : connection.fromRoomID;
        Vector3 targetPosition = (isFromRoom ? connection.toSpawnPoint : connection.fromSpawnPoint)?.position ?? Vector3.zero;
        
        // 调整传送位置，避免玩家卡在门里
        targetPosition = AdjustTeleportPosition(targetPosition);
        
        Debug.Log($"测试传送 - 目标房间: {targetRoomID}, 位置: {targetPosition}");
        
        if (PhotonNetwork.IsConnected && GameManager.Instance != null)
        {
            GameManager.Instance.photonView.RPC("TriggerGroupTeleport", RpcTarget.All, targetRoomID, targetPosition.x, targetPosition.y, targetPosition.z);
        }
        else
        {
            StartCoroutine(ExecuteGroupTeleport(targetRoomID, targetPosition));
        }
        Debug.Log("=== 测试完成 ===");
    }
    
    /// <summary>
    /// 测试房间访问状态检查
    /// </summary>
    [ContextMenu("测试房间访问状态")]
    public void TestRoomVisitStatus()
    {
        if (connection == null)
        {
            Debug.LogError("传送器连接信息为空，无法测试");
            return;
        }
        
        Debug.Log("=== 测试房间访问状态 ===");
        int targetRoomID = isFromRoom ? connection.toRoomID : connection.fromRoomID;
        
        bool shouldGroupTeleport = ShouldTriggerGroupTeleportToRoom(targetRoomID);
        Debug.Log($"目标房间 {targetRoomID} 是否需要群体传送: {shouldGroupTeleport}");
        
        // 显示所有房间的访问状态
        DungeonRoom[] allRooms = FindObjectsOfType<DungeonRoom>();
        Debug.Log($"场景中共有 {allRooms.Length} 个房间:");
        foreach (var room in allRooms)
        {
            Debug.Log($"  房间 {room.roomID} ({room.GetRoomTypeDescription()}): 已访问={room.hasBeenVisited}, 访问次数={room.visitCount}");
        }
        Debug.Log("=== 测试完成 ===");
    }
    
    /// <summary>
    /// 测试多玩家传送位置计算
    /// </summary>
    [ContextMenu("测试多玩家传送位置")]
    public void TestMultiPlayerTeleportPositions()
    {
        Debug.Log("=== 测试多玩家传送位置计算 ===");
        
        Vector3 testCenter = Vector3.zero;
        
        // 测试不同玩家数量的位置分布
        for (int playerCount = 1; playerCount <= 6; playerCount++)
        {
            Debug.Log($"--- {playerCount} 个玩家的位置分布 ---");
            List<Vector3> positions = CalculateMultiPlayerTeleportPositions(testCenter, playerCount);
            
            for (int i = 0; i < positions.Count; i++)
            {
                Debug.Log($"  玩家 {i + 1}: {positions[i]}");
            }
        }
        
        Debug.Log("=== 测试完成 ===");
    }
    #endregion  
    
    /// <summary>
    /// RPC: 传送所有玩家到指定房间
    /// </summary>
    [PunRPC]
    void TeleportAllPlayers(int targetRoomID, float posX, float posY, float posZ)
    {
        Vector3 targetPosition = new Vector3(posX, posY, posZ);
        Debug.Log($"[RPC] 接收到群体传送指令 - 目标房间: {targetRoomID}, 位置: {targetPosition}");
        
        StartCoroutine(ExecuteGroupTeleport(targetRoomID, targetPosition));
    }
    
    /// <summary>
    /// 本地执行群体传送逻辑
    /// </summary>
    public IEnumerator ExecuteGroupTeleport(int targetRoomID, Vector3 targetPosition)
    {
        // 防止重复传送（全局锁定）
        if (isAnyTeleporting)
        {
            Debug.LogWarning("已有群体传送正在进行中，跳过此次传送");
            yield break;
        }
        
        isAnyTeleporting = true;
        isTeleporting = true;
        canTeleport = false;
        
        Debug.Log($"开始执行群体传送 - 目标房间: {targetRoomID}, 位置: {targetPosition}");
        
        // 验证目标位置是否有效
        if (targetPosition == Vector3.zero)
        {
            Debug.LogError("目标传送位置无效，取消群体传送");
            ResetTeleportState();
            yield break;
        }
        
        // 查找所有活跃的玩家
        PlayerController[] allPlayers = FindObjectsOfType<PlayerController>();
        List<GameObject> validPlayers = new List<GameObject>();
        
        foreach (var player in allPlayers)
        {
            if (player != null && player.gameObject != null && player.gameObject.activeInHierarchy)
            {
                // 只传送存活的玩家
                if (player.isAlive)
                {
                    validPlayers.Add(player.gameObject);
                }
                else
                {
                    Debug.Log($"跳过死亡玩家: {player.name}");
                }
            }
        }
        
        Debug.Log($"找到 {validPlayers.Count} 个存活玩家需要传送");
        
        if (validPlayers.Count == 0)
        {
            Debug.LogWarning("没有找到有效的存活玩家进行传送");
            ResetTeleportState();
            yield break;
        }
        
        // 立即禁用所有门触发器，防止重复触发
        DisableAllDoorTriggers();
        
        // 播放传送音效
        AudioManager.Instance?.PlaySound("UIClick");
        
        // 禁用所有玩家控制
        List<PlayerController> playerControllers = new List<PlayerController>();
        foreach (var playerObj in validPlayers)
        {
            PlayerController pc = playerObj.GetComponent<PlayerController>();
            if (pc != null)
            {
                pc.SetControlEnabled(false);  // 修改：使用SetControlEnabled方法，会正确清零速度
                playerControllers.Add(pc);
            }
        }
        Debug.Log($"已禁用 {playerControllers.Count} 个玩家的控制");
        
        // 可选：短暂关闭玩家之间的碰撞，避免互相挤压被顶出墙外
        int playerLayer = LayerMask.NameToLayer("Player");
        bool canTogglePlayerLayer = playerLayer != -1 && temporarilyDisablePlayerCollisions;
        if (canTogglePlayerLayer)
        {
            Physics2D.IgnoreLayerCollision(playerLayer, playerLayer, true);
        }
        
        // 淡出效果
        if(DoorNetworkManager.Instance.isFadeActive)
            UIManager.Instance?.FadeOut(0.3f);
        
        yield return new WaitForSeconds(0.3f);
        
        // 计算房间中心、门方向与分散落点（受房间安全边界约束）
        Vector3 roomCenter = GetRoomCenterByID(targetRoomID, targetPosition);
        var inferredDoorDir = InferDoorDirection(roomCenter, targetPosition);
        List<Vector3> playerPositions = CalculatePositionsInsideRoom(targetPosition, roomCenter, inferredDoorDir, validPlayers.Count);
        
        // 传送所有玩家到分散的位置
        for (int i = 0; i < validPlayers.Count; i++)
        {
            var playerObj = validPlayers[i];
            if (playerObj != null)
            {
                Vector3 oldPosition = playerObj.transform.position;
                Vector3 newPosition = playerPositions[Mathf.Min(i, playerPositions.Count - 1)];
                playerObj.transform.position = newPosition;
                Debug.Log($"玩家 {playerObj.name} 传送: {oldPosition} -> {newPosition} (索引: {i})");
            }
        }
        
        // 主动更新DungeonManager的当前房间（传送后立即更新，不等待触发器）
        UpdateCurrentRoomAfterTeleport(targetRoomID);
        
        // 切换摄像头（只对本地玩家的摄像机）
        yield return new WaitForSeconds(0.1f);
        
        // 找到本地玩家的摄像机进行切换
        Camera localPlayerCamera = null;
        foreach (var playerObj in validPlayers)
        {
            PhotonView pv = playerObj.GetComponent<PhotonView>();
            if (pv != null && pv.IsMine)
            {
                localPlayerCamera = playerObj.GetComponentInChildren<Camera>();
                break;
            }
        }
        
        // 如果没有找到本地玩家摄像机（单机模式），使用第一个玩家的摄像机
        if (localPlayerCamera == null && validPlayers.Count > 0)
        {
            localPlayerCamera = validPlayers[0].GetComponentInChildren<Camera>();
        }
        
        if (localPlayerCamera != null && dungeonGenerator != null)
        {
            dungeonGenerator.SwitchToRoom(targetRoomID, localPlayerCamera);
        }
        
        // 等待摄像头切换
        yield return new WaitForSeconds(dungeonGenerator?.cameraTransitionTime ?? 1f);
        
        // 淡入效果
        if(DoorNetworkManager.Instance.isFadeActive)
            UIManager.Instance?.FadeIn(0.3f);
        yield return new WaitForSeconds(0.3f);
        
        // 重新启用所有玩家控制
        foreach (var pc in playerControllers)
        {
            if (pc != null)
            {
                pc.SetControlEnabled(true);  // 修改：使用SetControlEnabled方法
            }
        }
        Debug.Log($"已重新启用 {playerControllers.Count} 个玩家的控制");
        
        // 延迟重新启用门触发器
        yield return new WaitForSeconds(teleportCooldown);
        
        // 恢复玩家-玩家碰撞
        if (canTogglePlayerLayer)
        {
            // 额外等待一小段时间再恢复，避免刚恢复时仍在重叠
            yield return new WaitForSeconds(playerCollisionIgnoreDuration);
            Physics2D.IgnoreLayerCollision(playerLayer, playerLayer, false);
        }
        
        // 重新启用门触发器
        EnableAllDoorTriggers();
        ResetTeleportState();
    }
    
    /// <summary>
    /// 传送玩家（保留原方法作为备用）
    /// </summary>
    /// <param name="player"> 玩家 </param>
    private IEnumerator TeleportPlayer(GameObject player)
    {
        // 防止重复传送
        isTeleporting = true;
        canTeleport = false;
        
        Debug.Log($"开始传送玩家: {player.name}");
        
        // 确定目标房间和传送点
        int targetRoomID = isFromRoom ? connection.toRoomID : connection.fromRoomID;
        Transform targetSpawnPoint = isFromRoom ? connection.toSpawnPoint : connection.fromSpawnPoint;
        
        //Debug.Log($"传送信息: 从房间{connection.fromRoomID} 到房间{targetRoomID}");
        //Debug.Log($"目标传送点: {targetSpawnPoint?.name ?? "null"} 位置: {targetSpawnPoint?.position}");
        
        if (targetSpawnPoint == null)
        {
            Debug.LogError("目标传送点为空！");
            ResetTeleportState();
            yield break;
        }
        
        // 立即禁用所有门触发器，防止重复触发
        DisableAllDoorTriggers();
        
        // 播放传送音效
        AudioManager.Instance?.PlaySound("UIClick");
        
        // 禁用玩家控制
        PlayerController playerController = player.GetComponent<PlayerController>();
        if (playerController != null)
        {
            playerController.SetControlEnabled(false);  // 修改：使用SetControlEnabled方法
            Debug.Log("玩家控制已禁用");
        }
        
        // 淡出效果
        if(DoorNetworkManager.Instance.isFadeActive)
            UIManager.Instance?.FadeOut(0.3f);
        
        yield return new WaitForSeconds(0.3f);
        
        // 传送玩家
        Vector3 oldPosition = player.transform.position;
        Vector3 newPosition = targetSpawnPoint.position;
        
        // 调整传送位置，避免玩家卡在门里
        newPosition = AdjustTeleportPosition(newPosition);
        
        // 单人也进行边界约束，避免贴墙
        Vector3 roomCenterSingle = GetRoomCenterByID(targetRoomID, newPosition);
        newPosition = ClampToRoomBounds(newPosition, roomCenterSingle, boundsMargin);
        
        player.transform.position = newPosition;
        // Debug.Log($"玩家传送: {oldPosition} -> {newPosition}");
        
        // 主动更新当前房间（单人传送后立即更新）
        UpdateCurrentRoomAfterTeleport(targetRoomID);
        
        // 切换摄像头
        yield return new WaitForSeconds(0.1f);
        dungeonGenerator.SwitchToRoom(targetRoomID, player.GetComponentInChildren<Camera>());
        
        // 等待摄像头切换
        yield return new WaitForSeconds(dungeonGenerator.cameraTransitionTime);
        
        // 淡入效果
        if(DoorNetworkManager.Instance.isFadeActive)
            UIManager.Instance?.FadeIn(0.3f);
        yield return new WaitForSeconds(0.3f);
        
        // 重新启用玩家控制
        if (playerController != null)
        {
            playerController.SetControlEnabled(true);  // 修改：使用SetControlEnabled方法
            Debug.Log("玩家控制已重新启用");
        }
        
        //Debug.Log($"玩家传送到房间 {targetRoomID} 完成");
        
        // 延迟重新启用门触发器
        yield return new WaitForSeconds(teleportCooldown);
        
        // 重新启用门触发器
        EnableAllDoorTriggers();
        ResetTeleportState();
    }
    
    /// <summary>
    /// 禁用所有门触发器
    /// </summary>
    private void DisableAllDoorTriggers()
    {
        GameObject[] triggers = GameObject.FindGameObjectsWithTag("DoorTrigger");
        foreach (var trigger in triggers)
        {
            Collider2D collider = trigger.GetComponent<Collider2D>();
            if (collider != null)
            {
                collider.enabled = false;
                // Debug.Log($"禁用门触发器: {trigger.name}");
            }
        }
    }
    
    /// <summary>
    /// 启用所有门触发器
    /// </summary>
    private void EnableAllDoorTriggers()
    {
        GameObject[] triggers = GameObject.FindGameObjectsWithTag("DoorTrigger");
        foreach (var trigger in triggers)
        {
            Collider2D collider = trigger.GetComponent<Collider2D>();
            if (collider != null)
            {
                collider.enabled = true;
                // Debug.Log($"启用门触发器: {trigger.name}");
            }
        }
    }
    
    /// <summary>
    /// 重置传送状态
    /// </summary>
    private void ResetTeleportState()
    {
        isTeleporting = false;
        canTeleport = true;
        isAnyTeleporting = false; // 重置全局传送状态
    }
    
    /// <summary>
    /// 手动禁用此触发器
    /// </summary>
    public void DisableThisTrigger()
    {
        Collider2D collider = GetComponent<Collider2D>();
        if (collider != null)
        {
            collider.enabled = false;
        }
    }
    
    /// <summary>
    /// 手动启用此触发器
    /// </summary>
    public void EnableThisTrigger()
    {
        Collider2D collider = GetComponent<Collider2D>();
        if (collider != null)
        {
            collider.enabled = true;
        }
    }

    // ================= 新增：房间内安全落点计算与工具方法 =================

    /// <summary>
    /// 传送后主动更新当前房间（确保地图系统及时响应）
    /// </summary>
    /// <param name="targetRoomID">目标房间ID</param>
    private void UpdateCurrentRoomAfterTeleport(int targetRoomID)
    {
        Debug.Log($"传送后更新房间：查找目标房间ID {targetRoomID}");
        
        // 首先尝试从DungeonManager获取房间
        DungeonRoom targetRoom = null;
        var dungeonManager = DungeonManager.EnsureInstance();
        
        if (dungeonManager != null && dungeonManager.allRooms != null)
        {
            foreach (var room in dungeonManager.allRooms)
            {
                if (room != null && room.roomID == targetRoomID)
                {
                    targetRoom = room;
                    Debug.Log($"从DungeonManager找到目标房间: {targetRoomID} ({room.roomName})");
                    break;
                }
            }
        }
        
        // 如果DungeonManager中没找到，尝试场景查找
        if (targetRoom == null)
        {
            Debug.LogWarning($"DungeonManager中未找到房间ID {targetRoomID}，尝试场景查找");
            DungeonRoom[] allRooms = FindObjectsOfType<DungeonRoom>();
            Debug.Log($"场景中共找到 {allRooms.Length} 个DungeonRoom");
            
            foreach (var room in allRooms)
            {
                Debug.Log($"  检查房间: {room.name}, ID={room.roomID}, 是开始房间={room.isStartRoom}");
                if (room.roomID == targetRoomID)
                {
                    targetRoom = room;
                    Debug.Log($"从场景中找到目标房间: {targetRoomID} ({room.roomName})");
                    break;
                }
            }
        }
        
        if (targetRoom != null)
        {
            if (dungeonManager != null)
            {
                Debug.Log($"传送后主动更新当前房间: {targetRoomID} ({targetRoom.roomName})");
                dungeonManager.SetCurrentPlayerRoom(targetRoom);
                
                // 额外确保地图系统也立即更新（使用强制更新确保地图容器移动）
                var minimapSystem = FindObjectOfType<DungeonMinimapSystem>();
                if (minimapSystem != null)
                {
                    Debug.Log($"传送后强制地图系统更新到房间 {targetRoomID}");
                    minimapSystem.ForceUpdateToRoom(targetRoomID);
                }
            }
            else
            {
                Debug.LogError("传送后无法获取DungeonManager实例！");
            }
        }
        else
        {
            Debug.LogError($"传送后未找到目标房间ID {targetRoomID}！已搜索DungeonManager和场景");
            
            // 提供更多调试信息
            if (dungeonManager?.allRooms != null)
            {
                Debug.LogError($"DungeonManager中的房间列表 (共{dungeonManager.allRooms.Count}个):");
                foreach (var room in dungeonManager.allRooms)
                {
                    if (room != null)
                    {
                        Debug.LogError($"  房间: {room.roomID} - {room.roomName} (开始房间: {room.isStartRoom})");
                    }
                }
            }
            
            // 备用方案：如果是开始房间(ID=0)且找不到，尝试通过isStartRoom标记查找
            if (targetRoomID == 0)
            {
                Debug.LogWarning("尝试通过isStartRoom标记查找开始房间...");
                DungeonRoom[] allRooms = FindObjectsOfType<DungeonRoom>();
                foreach (var room in allRooms)
                {
                    if (room != null && room.isStartRoom)
                    {
                        Debug.LogWarning($"通过isStartRoom找到开始房间: {room.roomName}, 当前ID={room.roomID}");
                        
                        // 如果ID不匹配，修正它
                        if (room.roomID != 0)
                        {
                            Debug.LogError($"开始房间ID错误！应该是0，但当前是{room.roomID}，正在修正...");
                            room.roomID = 0;
                        }
                        
                        // 重新尝试更新
                        if (dungeonManager != null)
                        {
                            dungeonManager.SetCurrentPlayerRoom(room);
                            var minimapSystem = FindObjectOfType<DungeonMinimapSystem>();
                            if (minimapSystem != null)
                            {
                                minimapSystem.ForceUpdateToRoom(0);
                            }
                        }
                        return;
                    }
                }
                Debug.LogError("即使通过isStartRoom标记也无法找到开始房间！");
            }
        }
    }

    private Vector3 GetRoomCenterByID(int targetRoomID, Vector3 fallback)
    {
        DungeonRoom[] allRooms = FindObjectsOfType<DungeonRoom>();
        foreach (var room in allRooms)
        {
            if (room.roomID == targetRoomID)
            {
                return room.transform.position;
            }
        }
        // 找不到房间则使用传入位置作为近似中心
        return fallback;
    }

    private DungeonLayoutGenerator.DoorDirection InferDoorDirection(Vector3 roomCenter, Vector3 targetPosition)
    {
        Vector3 delta = targetPosition - roomCenter;
        // 判断更接近哪条边
        if (Mathf.Abs(delta.x) > Mathf.Abs(delta.y))
        {
            return delta.x > 0 ? DungeonLayoutGenerator.DoorDirection.Right : DungeonLayoutGenerator.DoorDirection.Left;
        }
        else
        {
            return delta.y > 0 ? DungeonLayoutGenerator.DoorDirection.Up : DungeonLayoutGenerator.DoorDirection.Down;
        }
    }

    private Vector3 ClampToRoomBounds(Vector3 pos, Vector3 roomCenter, float margin)
    {
        float minX = roomCenter.x - roomHalfWidthSafe + margin;
        float maxX = roomCenter.x + roomHalfWidthSafe - margin;
        float minY = roomCenter.y - roomHalfHeightSafe + margin;
        float maxY = roomCenter.y + roomHalfHeightSafe - margin;
        return new Vector3(
            Mathf.Clamp(pos.x, minX, maxX),
            Mathf.Clamp(pos.y, minY, maxY),
            pos.z
        );
    }

    private List<float> GenerateAxisPositions(float centerCoord, float minCoord, float maxCoord, int count, float spacing)
    {
        var list = new List<float>();
        float c0 = Mathf.Clamp(centerCoord, minCoord, maxCoord);
        list.Add(c0);
        int k = 1;
        while (list.Count < count)
        {
            float candidate = (k % 2 == 1)
                ? c0 + Mathf.Ceil(k / 2f) * spacing
                : c0 - Mathf.Ceil((k - 1) / 2f) * spacing;
            candidate = Mathf.Clamp(candidate, minCoord, maxCoord);
            // 避免重复
            if (!list.Contains(candidate))
            {
                list.Add(candidate);
            }
            k++;
            // 防止死循环
            if (k > 100) break;
        }
        return list;
    }

    private List<Vector3> CalculatePositionsInsideRoom(
        Vector3 targetPosition,
        Vector3 roomCenter,
        DungeonLayoutGenerator.DoorDirection doorDirection,
        int playerCount)
    {
        List<Vector3> positions = new List<Vector3>(playerCount);
        if (playerCount <= 0)
        {
            return positions;
        }

        // 基础点：在门方向上向房间内部推进一点
        Vector3 inward = Vector3.zero;
        switch (doorDirection)
        {
            case DungeonLayoutGenerator.DoorDirection.Up: inward = Vector3.down; break;
            case DungeonLayoutGenerator.DoorDirection.Down: inward = Vector3.up; break;
            case DungeonLayoutGenerator.DoorDirection.Left: inward = Vector3.right; break;
            case DungeonLayoutGenerator.DoorDirection.Right: inward = Vector3.left; break;
        }
        Vector3 basePos = targetPosition + inward * doorInnerBaseOffset;
        basePos = ClampToRoomBounds(basePos, roomCenter, boundsMargin);

        float minX = roomCenter.x - roomHalfWidthSafe + boundsMargin;
        float maxX = roomCenter.x + roomHalfWidthSafe - boundsMargin;
        float minY = roomCenter.y - roomHalfHeightSafe + boundsMargin;
        float maxY = roomCenter.y + roomHalfHeightSafe - boundsMargin;

        // 沿与门垂直的轴进行分布
        if (doorDirection == DungeonLayoutGenerator.DoorDirection.Up || doorDirection == DungeonLayoutGenerator.DoorDirection.Down)
        {
            // 顶/底门：水平分布，Y基本不变
            List<float> xs = GenerateAxisPositions(basePos.x, minX, maxX, playerCount, multiPlayerSpacing);
            for (int i = 0; i < playerCount; i++)
            {
                Vector3 p = new Vector3(xs[Mathf.Min(i, xs.Count - 1)], basePos.y, basePos.z);
                p = ClampToRoomBounds(p, roomCenter, boundsMargin);
                positions.Add(p);
            }
        }
        else
        {
            // 左/右门：垂直分布，X基本不变
            List<float> ys = GenerateAxisPositions(basePos.y, minY, maxY, playerCount, multiPlayerSpacing);
            for (int i = 0; i < playerCount; i++)
            {
                Vector3 p = new Vector3(basePos.x, ys[Mathf.Min(i, ys.Count - 1)], basePos.z);
                p = ClampToRoomBounds(p, roomCenter, boundsMargin);
                positions.Add(p);
            }
        }

        return positions;
    }
} 