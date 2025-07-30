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
    public float spawnDelay = 1.0f;
    public bool lockDoorsOnEnter = true;
    public bool unlockDoorsWhenCleared = true;
    
    [Header("额外选项")]
    public bool isStartRoom = false;    // 是起始房间
    public bool isEndRoom = false;      // 是结束房间
    public bool isBossRoom = false;     // 是Boss房间
    
    private List<GameObject> playersInRoom = new List<GameObject>();
    private bool hasActivated = false;
    
    private void Awake()
    {
        // 初始化新敌人系统
        if (roomEnemyController == null)
        {
            roomEnemyController = GetComponent<RoomEnemyController>();
        }
        
        // 初始化房间边界
        if (roomBoundary == null)
        {
            roomBoundary = GetComponent<Collider2D>();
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
        // 注册房间到地牢管理器
        if (DungeonManager.Instance != null)
        {
            DungeonManager.Instance.RegisterRoom(this);
        }
        
        // 配置敌人系统2.0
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
            else
                roomEnemyController.roomType = RoomEnemyController.RoomType.Normal;
                
            Debug.Log($"配置房间 {roomID} 敌人控制器，类型: {roomEnemyController.roomType}");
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
    }
    
    private void OnTriggerEnter2D(Collider2D other)
    {
        // 检测玩家进入房间
        if (other.CompareTag("Player"))
        {
            PlayerEnterRoom(other.gameObject);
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
            
            // 如果是主机且房间尚未激活，则开始敌人生成
            if (photonView.IsMine && currentState == RoomState.Waiting && !hasActivated)
            {
                ActivateRoom();
            }
            
            // 新系统：通知房间敌人控制器
            if (roomEnemyController != null)
            {
                roomEnemyController.OnPlayerEnterRoom();
            }
            
            // 通知地牢管理器当前玩家所在房间
            if (DungeonManager.Instance != null)
            {
                DungeonManager.Instance.SetCurrentPlayerRoom(this);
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
        currentState = RoomState.Active;
        
        // 锁定所有门
        if (lockDoorsOnEnter && doorConfiguration != null)
        {
            Debug.Log($"   房间 {roomName} 激活，尝试锁定门"+
            $"   房间PhotonView: {photonView?.ViewID}"+
            $"   门配置PhotonView: {doorConfiguration.photonView?.ViewID}");
            
            doorConfiguration.LockAllDoors();
        }
        
        // 延迟生成敌人
        StartCoroutine(DelayedEnemySpawn());
        
        Debug.Log($"房间 {roomName} (ID: {roomID}) 已激活，开始生成敌人");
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
        // 只有主机执行检查
        if (!photonView.IsMine) return;
        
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
    
    #region 调试方法
    
    /// <summary>
    /// 调试房间ID设置
    /// </summary>
    [ContextMenu("调试房间ID")]
    public void DebugRoomID()
    {
        Debug.Log($"=== 房间ID调试信息 ===");
        Debug.Log($"房间名称: {roomName}");
        Debug.Log($"房间ID: {roomID}");
        Debug.Log($"GameObject名称: {gameObject.name}");
        Debug.Log($"门配置: {(doorConfiguration != null ? "存在" : "不存在")}");
        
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
    /// 调试房间网络状态
    /// </summary>
    [ContextMenu("调试房间网络状态")]
    public void DebugRoomNetworkStatus()
    {
        Debug.Log("=== 房间网络状态调试 ==="+
            $"房间名称: {roomName}"+
            $"房间ID: {roomID}"+
            $"房间状态: {currentState}"+
            $"是否为主机: {PhotonNetwork.IsMasterClient}"+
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
    
    #endregion
    
    private void OnDestroy()
    {
        // 注销门配置
        if (DoorNetworkManager.Instance != null)
        {
            DoorNetworkManager.Instance.UnregisterRoomDoor(roomID);
        }
    }
}