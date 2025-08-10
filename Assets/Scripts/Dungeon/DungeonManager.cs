using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Photon.Pun;

/// <summary>
/// 地牢管理器 - 管理所有房间和敌人生成
/// </summary>
public class DungeonManager : MonoBehaviourPun
{
    public static DungeonManager Instance { get; private set; }
    
    /// <summary>
    /// 确保DungeonManager实例存在，如果不存在则尝试查找或创建
    /// </summary>
    /// <returns>DungeonManager实例</returns>
    public static DungeonManager EnsureInstance()
    {
        if (Instance != null)
        {
            return Instance;
        }
        
        // 尝试在场景中查找
        var dungeonManager = FindObjectOfType<DungeonManager>();
        if (dungeonManager != null)
        {
            Debug.LogWarning("DungeonManager.EnsureInstance: 在场景中找到实例，但单例Instance为空，重新设置");
            Instance = dungeonManager;
            return dungeonManager;
        }
        
        // 如果是单机模式，创建新实例
        if (!PhotonNetwork.IsConnected)
        {
            Debug.LogWarning("DungeonManager.EnsureInstance: 创建新的DungeonManager实例");
            var go = new GameObject("DungeonManager (Auto-Created)");
            dungeonManager = go.AddComponent<DungeonManager>();
            return dungeonManager; // Awake方法会自动设置Instance
        }
        
        Debug.LogError("DungeonManager.EnsureInstance: 在联机模式下无法创建实例，请确保场景中存在DungeonManager");
        return null;
    }
    
    [Header("地牢设置")]
    public int maxRooms = 10;
    public int currentLevel = 1;
    public bool generateOnStart = true;
    
    [Header("房间状态")]
    public List<DungeonRoom> allRooms = new List<DungeonRoom>();
    public List<DungeonRoom> clearedRooms = new List<DungeonRoom>();
    public DungeonRoom currentPlayerRoom;
    
    [Header("调试")]
    public bool showDebugInfo = false;
    
    private void Awake()
    {
        // 单例模式
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
            Debug.Log("DungeonManager: 单例实例已创建并设置为 DontDestroyOnLoad");
        }
        else
        {
            Debug.LogWarning($"DungeonManager: 检测到重复实例，销毁 {gameObject.name}");
            Destroy(gameObject);
            return;
        }
    }
    
    private void Start()
    {
        Debug.Log("DungeonManager: Start方法被调用");
        
        // 检查PhotonView是否存在，如果不存在则认为是单机模式
        bool shouldGenerate = generateOnStart && (photonView == null || photonView.IsMine);
        
        if (shouldGenerate)
        {
            Debug.Log("DungeonManager: 开始生成地牢");
            GenerateDungeon();
        }
        else
        {
            Debug.Log($"DungeonManager: 跳过地牢生成 - generateOnStart={generateOnStart}, photonView存在={photonView != null}, IsMine={photonView?.IsMine ?? false}");
        }
    }
    
    /// <summary>
    /// 生成地牢
    /// </summary>
    [PunRPC]
    public void GenerateDungeon()
    {
        // 这里将调用实际的地牢生成算法
        Debug.Log("生成地牢");
        
        // 注册现有的房间
        FindAndRegisterAllRooms();
    }
    
    /// <summary>
    /// 查找并注册所有房间
    /// </summary>
    private void FindAndRegisterAllRooms()
    {
        DungeonRoom[] rooms = FindObjectsOfType<DungeonRoom>();
        
        allRooms.Clear();
        foreach (DungeonRoom room in rooms)
        {
            RegisterRoom(room);
        }
        
        Debug.Log($"找到并注册了 {allRooms.Count} 个房间");
    }
    
    /// <summary>
    /// 注册房间
    /// </summary>
    public void RegisterRoom(DungeonRoom room)
    {
        if (!allRooms.Contains(room))
        {
            allRooms.Add(room);
            
            // 只有当房间ID未设置（负数或特殊值）时才自动分配ID
            // 房间ID为0是有效的（通常是开始房间），不应该被修改
            if (room.roomID < 0)
            {
                room.roomID = allRooms.Count - 1; // 从0开始编号
                Debug.Log($"为房间 {room.roomName} 自动分配ID: {room.roomID}");
            }
            else
            {
                Debug.Log($"注册房间: {room.roomName}, ID: {room.roomID}");
            }
        }
    }
    
    /// <summary>
    /// 房间已清理的回调
    /// </summary>
    public void OnRoomCleared(DungeonRoom room)
    {
        if (!clearedRooms.Contains(room))
        {
            clearedRooms.Add(room);
            
            // 检查是否已清理所有房间
            CheckAllRoomsCleared();
        }
    }
    
    /// <summary>
    /// 检查是否清理了所有房间
    /// </summary>
    private void CheckAllRoomsCleared()
    {
        if (clearedRooms.Count >= allRooms.Count)
        {
            OnAllRoomsCleared();
        }
    }
    
    /// <summary>
    /// 所有房间清理完毕处理
    /// </summary>
    private void OnAllRoomsCleared()
    {
        Debug.Log("所有房间已清理！触发下一关或胜利条件");
        
        // 这里可以添加关卡完成的逻辑
    }
    
    /// <summary>
    /// 设置当前玩家所在房间
    /// </summary>
    public void SetCurrentPlayerRoom(DungeonRoom room)
    {
        Debug.Log($"DungeonManager.SetCurrentPlayerRoom 被调用: 新房间={room?.roomID ?? -1}, 当前房间={currentPlayerRoom?.roomID ?? -1}");
        
        if (currentPlayerRoom != room)
        {
            var oldRoomID = currentPlayerRoom?.roomID ?? -1;
            currentPlayerRoom = room;
            
            Debug.Log($"DungeonManager: 房间发生变化，从房间 {oldRoomID} 切换到房间 {room?.roomID ?? -1}");
            
            // 通知小地图系统更新房间容器位置
            if (room != null)
            {
                var minimapSystem = FindObjectOfType<DungeonMinimapSystem>();
                if (minimapSystem != null)
                {
                    Debug.Log($"DungeonManager: 找到地图系统，准备通知切换到房间 {room.roomID}");
                    minimapSystem.HandleRoomChanged(room.roomID);
                    Debug.Log($"DungeonManager: 已通知地图系统切换到房间 {room.roomID}");
                }
                else
                {
                    Debug.LogError("DungeonManager: 未找到DungeonMinimapSystem组件！");
                }
            }
            else
            {
                Debug.LogWarning("DungeonManager: 新房间为空，不通知地图系统");
            }
        }
        else
        {
            Debug.Log($"DungeonManager: 房间未变化，保持在房间 {room?.roomID ?? -1}");
        }
    }
    
    /// <summary>
    /// 获取指定ID的房间
    /// </summary>
    public DungeonRoom GetRoomByID(int roomID)
    {
        return allRooms.Find(room => room.roomID == roomID);
    }

    #region 调试方法

    /// <summary>
    /// 显示DungeonManager状态信息
    /// </summary>
    [ContextMenu("显示DungeonManager状态")]
    public void ShowDungeonManagerStatus()
    {
        Debug.Log("=== DungeonManager状态信息 ===");
        Debug.Log($"已注册房间数: {allRooms?.Count ?? 0}");
        Debug.Log($"已清理房间数: {clearedRooms?.Count ?? 0}");
        Debug.Log($"当前玩家房间: {currentPlayerRoom?.roomID ?? -1} ({currentPlayerRoom?.roomName ?? "无"})");
        Debug.Log($"当前关卡: {currentLevel}");
        Debug.Log($"最大房间数: {maxRooms}");
        
        if (allRooms != null && allRooms.Count > 0)
        {
            Debug.Log("=== 所有房间列表 ===");
            foreach (var room in allRooms)
            {
                if (room != null)
                {
                    var status = room == currentPlayerRoom ? " [当前]" : "";
                    Debug.Log($"房间 {room.roomID}: {room.roomName} ({room.currentState}){status}");
                }
            }
        }
        
        Debug.Log("=== DungeonManager状态信息结束 ===");
    }

    /// <summary>
    /// 验证房间ID的完整性
    /// </summary>
    [ContextMenu("验证房间ID完整性")]
    public void ValidateRoomIDs()
    {
        Debug.Log("=== 验证房间ID完整性 ===");
        
        if (allRooms == null || allRooms.Count == 0)
        {
            Debug.LogWarning("没有注册的房间");
            return;
        }
        
        Debug.Log($"已注册房间数量: {allRooms.Count}");
        
        // 检查重复的房间ID
        var roomIDCounts = new System.Collections.Generic.Dictionary<int, int>();
        var startRoomCount = 0;
        
        foreach (var room in allRooms)
        {
            if (room == null)
            {
                Debug.LogError("发现null房间！");
                continue;
            }
            
            if (roomIDCounts.ContainsKey(room.roomID))
            {
                roomIDCounts[room.roomID]++;
            }
            else
            {
                roomIDCounts[room.roomID] = 1;
            }
            
            if (room.isStartRoom)
            {
                startRoomCount++;
                Debug.Log($"开始房间: {room.roomName}, ID: {room.roomID}");
            }
            
            Debug.Log($"房间: {room.roomName}, ID: {room.roomID}, 类型: {room.GetRoomTypeDescription()}");
        }
        
        // 检查重复ID
        foreach (var kv in roomIDCounts)
        {
            if (kv.Value > 1)
            {
                Debug.LogError($"房间ID {kv.Key} 重复出现 {kv.Value} 次！");
            }
        }
        
        // 检查开始房间
        if (startRoomCount == 0)
        {
            Debug.LogError("没有找到开始房间！");
        }
        else if (startRoomCount > 1)
        {
            Debug.LogError($"发现 {startRoomCount} 个开始房间！");
        }
        else
        {
            Debug.Log("✅ 开始房间检查通过");
        }
        
        Debug.Log("=== 房间ID验证完成 ===");
    }

    #endregion
} 