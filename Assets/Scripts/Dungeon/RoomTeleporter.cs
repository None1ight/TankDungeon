using UnityEngine;
using System.Collections;
using Photon.Pun;

public class RoomTeleporter : MonoBehaviour
{
    private DungeonGenerator.RoomConnection connection;
    private bool isFromRoom;
    private DungeonGenerator dungeonGenerator;
    private bool canTeleport = true;
    private float teleportCooldown = 2f; // 增加冷却时间
    private bool isTeleporting = false; // 新增：防止重复传送
    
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
        Debug.Log($"🔍 开始查找门配置组件 for 传送器: {gameObject.name}");
        Debug.Log($"传送器层级路径: {GetHierarchyPath(transform)}");
        
        // 从当前传送点向上查找，找到房间根对象的RoomDoorConfiguration组件
        Transform current = transform;
        int searchDepth = 0;
        
        while (current != null && searchDepth < 10) // 防止无限循环
        {
            Debug.Log($"  检查层级 {searchDepth}: {current.name}");
            
            doorConfiguration = current.GetComponent<RoomDoorConfiguration>();
            if (doorConfiguration != null)
            {
                Debug.Log($"✅ 找到门配置组件在: {current.name} (层级 {searchDepth})");
                Debug.Log($"门配置当前状态: {doorConfiguration.currentState}");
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

        // 增强调试：记录所有触发尝试
        Debug.Log($"传送触发器被触发: 玩家={other.name}, 是否为本地玩家={pv?.IsMine}, PhotonView存在={pv != null}");

        // 有本地玩家才能触发传送和视角切换！
        if (pv != null && pv.IsMine && canTeleport && !isTeleporting)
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
            
            Debug.Log($"✅ 本地玩家 {other.name} 成功触发传送门 {gameObject.name}");
            StartCoroutine(TeleportPlayer(other.gameObject));
        }
        else
        {
            // 调试非本地玩家的情况
            if (pv != null && !pv.IsMine)
            {
                Debug.Log($"非本地玩家 {other.name} 触发传送门，被忽略");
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
        
        // 详细的调试日志
        Debug.Log($"🚪 门状态详细检查:");
        Debug.Log($"   门配置组件: {doorConfiguration.name}");
        Debug.Log($"   当前状态: {currentState}");
        Debug.Log($"   是否阻挡: {isBlocked}");
        Debug.Log($"   传送器: {gameObject.name}");
        
        if (isBlocked)
        {
            Debug.LogWarning($"门状态检查: {currentState} - 玩家无法通过");
        }
        else
        {
            Debug.Log($"✅ 门状态检查: {currentState} - 玩家可以通过");
        }
        
        return isBlocked;
    }
    
    /// <summary>
    /// 获取当前门状态（用于调试）
    /// </summary>
    /// <returns>门的当前状态</returns>
    public DoorState GetDoorState()
    {
        return doorConfiguration?.currentState ?? DoorState.Open;
    }
    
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
    /// 调试传送器信息
    /// </summary>
    [ContextMenu("调试传送器信息")]
    public void DebugTeleporterInfo()
    {
        Debug.Log("=== 传送器调试信息 ===");
        Debug.Log($"传送器名称: {gameObject.name}");
        Debug.Log($"层级路径: {GetHierarchyPath(transform)}");
        Debug.Log($"连接信息: FromRoom={connection?.fromRoomID}, ToRoom={connection?.toRoomID}");
        Debug.Log($"门配置组件: {(doorConfiguration != null ? doorConfiguration.name : "未找到")}");
        if (doorConfiguration != null)
        {
            Debug.Log($"门当前状态: {doorConfiguration.currentState}");
        }
        Debug.Log($"传送冷却: canTeleport={canTeleport}, isTeleporting={isTeleporting}");
        Debug.Log("=== 调试完成 ===");
    }
    
    /// <summary>
    /// 传送玩家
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
        UIManager.Instance?.FadeOut(0.3f);
        yield return new WaitForSeconds(0.3f);
        
        // 传送玩家
        Vector3 oldPosition = player.transform.position;
        Vector3 newPosition = targetSpawnPoint.position;
        
        player.transform.position = newPosition;
        // Debug.Log($"玩家传送: {oldPosition} -> {newPosition}");
        
        // 切换摄像头
        yield return new WaitForSeconds(0.1f);
        dungeonGenerator.SwitchToRoom(targetRoomID, player.GetComponentInChildren<Camera>());
        
        // 等待摄像头切换
        yield return new WaitForSeconds(dungeonGenerator.cameraTransitionTime);
        
        // 淡入效果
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