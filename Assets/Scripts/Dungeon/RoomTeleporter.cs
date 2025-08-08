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
                Debug.LogWarning($"门状态: {(doorConfiguration != null ? doorConfiguration.currentState.ToString() : "门配置为空")}");
                return;
            }
            
            Debug.Log($"本地玩家 {other.name} 触发群体传送门 {gameObject.name}");
            
            // 获取目标房间信息
            int targetRoomID = isFromRoom ? connection.toRoomID : connection.fromRoomID;
            Vector3 targetPosition = (isFromRoom ? connection.toSpawnPoint : connection.fromSpawnPoint)?.position ?? Vector3.zero;
            
            // 调整传送位置，避免玩家卡在门里
            targetPosition = AdjustTeleportPosition(targetPosition);
            
            // 检查目标房间是否需要群体传送
            bool shouldGroupTeleport = ShouldTriggerGroupTeleportToRoom(targetRoomID);
            
            if (!shouldGroupTeleport)
            {
                Debug.Log($"目标房间 {targetRoomID} 不需要群体传送（已访问过或非Normal/Boss房间），使用单人传送");
                // 使用原有的单人传送逻辑
                StartCoroutine(TeleportPlayer(other.gameObject));
                return;
            }
            
            Debug.Log($"目标房间 {targetRoomID} 需要群体传送（未访问的Normal/Boss房间）");
            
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
        Debug.Log($"目标房间 {targetRoomID} ({targetRoom.GetRoomTypeDescription()}) 群体传送检查结果: {shouldTrigger}");
        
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
    /// </summary>
    /// <param name="centerPosition">中心传送位置</param>
    /// <param name="playerCount">玩家数量</param>
    /// <returns>每个玩家的传送位置列表</returns>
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
        
        // 多个玩家时的分散配置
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
                pc.enabled = false;
                playerControllers.Add(pc);
            }
        }
        Debug.Log($"已禁用 {playerControllers.Count} 个玩家的控制");
        
        // 淡出效果
        if(DoorNetworkManager.Instance.isFadeActive)
            UIManager.Instance?.FadeOut(0.3f);
        
        yield return new WaitForSeconds(0.3f);
        
        // 传送所有玩家到分散的位置
        List<Vector3> playerPositions = CalculateMultiPlayerTeleportPositions(targetPosition, validPlayers.Count);
        
        for (int i = 0; i < validPlayers.Count; i++)
        {
            var playerObj = validPlayers[i];
            if (playerObj != null)
            {
                Vector3 oldPosition = playerObj.transform.position;
                Vector3 newPosition = playerPositions[i];
                playerObj.transform.position = newPosition;
                Debug.Log($"玩家 {playerObj.name} 传送: {oldPosition} -> {newPosition} (位置索引: {i})");
            }
        }
        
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
                pc.enabled = true;
            }
        }
        Debug.Log($"已重新启用 {playerControllers.Count} 个玩家的控制");
        
        Debug.Log($"群体传送到房间 {targetRoomID} 完成");
        
        // 延迟重新启用门触发器
        yield return new WaitForSeconds(teleportCooldown);
        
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
            playerController.enabled = false;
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
        
        player.transform.position = newPosition;
        // Debug.Log($"玩家传送: {oldPosition} -> {newPosition}");
        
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
            playerController.enabled = true;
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
} 