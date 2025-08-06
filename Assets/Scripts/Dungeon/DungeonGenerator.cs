using UnityEngine;
using Cinemachine;
using System.Collections.Generic;
using Photon.Pun;

/// <summary>
/// DungeonGenerator 类用于生成和管理地牢布局。
/// 该类提供了一系列功能，创建房间、连接房间、以及通过摄像机切换房间视图。
/// 它还支持多种类型的特殊房间（如起始房间、Boss 房间、终点房间等），并提供了调试工具来测试和调整地牢配置。
/// </summary>
/// <remarks>
/// 需要正确设置房间预制体和其他相关参数以确保地牢能够正确生成。
/// </remarks>
public class DungeonGenerator : MonoBehaviour
{
    [Header("预制房间设置")]
    [Tooltip("16种门配置的房间预制体，按配置ID排序 (0-15)")]
    public GameObject[] roomPrefabs = new GameObject[16];
    
    [Header("特殊房间预制体")]
    public GameObject[] startRoomVariants = new GameObject[16];
    public GameObject[] bossRoomVariants = new GameObject[16];
    public GameObject[] endRoomVariants = new GameObject[16];
    public GameObject[] treasureRoomVariants = new GameObject[16];
    public GameObject[] shopRoomVariants = new GameObject[16];
    
    [Header("地牢设置")]
    public int roomCount = 8;
    public Vector2 roomSizeDrawGizmos = new Vector2(30f, 16f);
    public float roomSpacing = 35f;
    
    [Header("摄像头设置")]
    public float cameraTransitionTime = 1f;
    
    // 组件系统
    private DungeonLayoutGenerator layoutGenerator;
    private DungeonRoomInstantiator roomInstantiator;
    private DungeonConnectionManager connectionManager;
    private DungeonCameraManager cameraManager;
    private DungeonDebugger debugger;
    
    // 数据
    private Dictionary<int, DungeonLayoutGenerator.DungeonRoom> rooms;
    private Dictionary<int, DungeonLayoutGenerator.RoomConnection> connections;
    private Transform dungeonParent;
    
    public class RoomConnection : DungeonLayoutGenerator.RoomConnection
    {
        public Transform fromSpawnPoint;
        public Transform toSpawnPoint;
        
        public RoomConnection(int id, int fromRoom, int toRoom,
            DungeonLayoutGenerator.DoorDirection fromDir, DungeonLayoutGenerator.DoorDirection toDir)
            : base(id, fromRoom, toRoom, fromDir, toDir) { }
    }
    private void Awake()
    {
        InitializeComponents();
    }
    
    private void InitializeComponents()
    {
        layoutGenerator = new DungeonLayoutGenerator(); // 地牢布局生成器
        roomInstantiator = new DungeonRoomInstantiator(); // 房间实例化器
        connectionManager = new DungeonConnectionManager(); // 房间连接管理器
        cameraManager = new DungeonCameraManager(); // 摄像头管理器
        debugger = new DungeonDebugger(); // 调试器
        
        layoutGenerator.Initialize(roomCount, roomSpacing); // 初始化地牢布局生成器
        cameraManager.Initialize(cameraTransitionTime); // 初始化摄像头管理器
        debugger.Initialize(this); // 初始化调试器
    }
    
    public void GenerateDungeon(int level)
    {
        Debug.Log($"开始生成地牢 - 等级: {level}");
        
        try
        {
            ClearDungeon();
            CreateDungeonParent();
            CreateDoorNetworkManagerSafely();
            
            // 使用组件系统生成地牢
            GenerateWithComponents();
            
            Debug.Log($"地牢生成完成 - 房间数: {rooms.Count}");
        }
        catch (System.Exception e)
        {
            Debug.LogError($"地牢生成失败: {e.Message}");
            CreateEmergencyDungeon();
        }
    }
    
    private void GenerateWithComponents()
    {
        // 1. 生成布局
        layoutGenerator.GenerateLayout();
        rooms = layoutGenerator.Rooms;
        connections = layoutGenerator.Connections;
        
        // 2. 初始化房间实例化器
        roomInstantiator.Initialize(roomPrefabs, startRoomVariants, bossRoomVariants,
                                   endRoomVariants, treasureRoomVariants, shopRoomVariants, dungeonParent);
        
        // 3. 实例化房间
        roomInstantiator.InstantiateRooms(rooms);
        
        // 4. 设置连接
        connectionManager.SetupConnections(rooms, connections, this);
        
        // 5. 设置摄像头
        cameraManager.SetupCameras(rooms);
        
        // 6. 初始化调试器
        debugger.SetData(rooms, connections);
    }
    
    private void CreateDungeonParent()
    {
        GameObject dungeonParentObj = new GameObject($"Dungeon_Level_{Time.time}");
        dungeonParent = dungeonParentObj.transform;
        dungeonParent.position = Vector3.zero;
    }
    
    private void CreateDoorNetworkManagerSafely()
    {
        if (DoorNetworkManager.Instance != null) return;
        
        if (PhotonNetwork.IsMasterClient && PhotonNetwork.IsConnected)
        {
            CreateDoorNetworkManager();
        }
        else
        {
            CreateSimpleDoorNetworkManager();
        }
    }
    
    private void CreateDoorNetworkManager()
    {
        try
        {
            GameObject doorManagerObj = new GameObject("DoorNetworkManager");
            PhotonView photonView = doorManagerObj.AddComponent<PhotonView>();
            DoorNetworkManager doorManager = doorManagerObj.AddComponent<DoorNetworkManager>();
            Debug.Log("门网络管理器创建完成");
        }
        catch (System.Exception e)
        {
            Debug.LogError($"创建门网络管理器失败: {e.Message}");
            CreateSimpleDoorNetworkManager();
        }
    }
    
    private void CreateSimpleDoorNetworkManager()
    {
        try
        {
            GameObject doorManagerObj = new GameObject("DoorNetworkManager_Simple");
            doorManagerObj.AddComponent<DoorNetworkManager>();
            Debug.Log("简化版门网络管理器创建完成");
        }
        catch (System.Exception e)
        {
            Debug.LogError($"创建简化版门网络管理器失败: {e.Message}");
        }
    }
    
    private void CreateEmergencyDungeon()
    {
        Debug.Log("创建紧急备用地牢");
        ClearDungeon();
        CreateDungeonParent();
        
        // 创建单个起始房间
        var emergencyRoom = new DungeonLayoutGenerator.DungeonRoom(0, Vector2Int.zero, Vector3.zero, 
                                                                   DungeonLayoutGenerator.RoomType.Start);
        rooms = new Dictionary<int, DungeonLayoutGenerator.DungeonRoom> { { 0, emergencyRoom } };
        connections = new Dictionary<int, DungeonLayoutGenerator.RoomConnection>();
        
        roomInstantiator.Initialize(roomPrefabs, startRoomVariants, bossRoomVariants,
                                   endRoomVariants, treasureRoomVariants, shopRoomVariants, dungeonParent);
        roomInstantiator.InstantiateRooms(rooms);
    }
    
    private void ClearDungeon()
    {
        if (rooms != null)
        {
            foreach (var room in rooms.Values)
            {
                if (room.roomInstance != null)
                {
                    DestroyImmediate(room.roomInstance);
                }
            }
        }
        
        connectionManager?.ClearDoorTriggers();
        
        if (dungeonParent != null)
        {
            DestroyImmediate(dungeonParent.gameObject);
            dungeonParent = null;
        }
        
        rooms?.Clear();
        connections?.Clear();
    }
    
    // 公共接口方法（
    public DungeonLayoutGenerator.DungeonRoom GetRoom(int roomID)
    {
        return rooms != null && rooms.ContainsKey(roomID) ? rooms[roomID] : null;
    }
    
    public void SwitchToRoom(int roomID, Camera playerCamera)
    {
        cameraManager?.SwitchToRoom(roomID, playerCamera, rooms);
    }
    
    // 调试方法 - 通过ContextMenu调用
    [ContextMenu("调试摄像头状态")]
    public void DebugCameraStatus() => debugger?.DebugCameraStatus();
    
    [ContextMenu("调试房间门配置生成")]
    public void DebugRoomDoorGeneration() => debugger?.DebugRoomDoorGeneration();
    
    [ContextMenu("列出所有门触发器")]
    public void ListAllDoorTriggers() => debugger?.ListAllDoorTriggers();
    
    [ContextMenu("调试传送点")]
    public void DebugSpawnPoints() => debugger?.DebugSpawnPoints();
    
    [ContextMenu("调试门触发器状态")]
    public void DebugDoorTriggerStatus() => debugger?.DebugDoorTriggerStatus();
    
    [ContextMenu("测试玩家传送到下一个房间")]
    public void TestPlayerTeleportation() => debugger?.TestPlayerTeleportation();
    
    [ContextMenu("验证Boss房间位置和距离")]
    public void ValidateBossRoomPlacement() => debugger?.ValidateBossRoomPlacement();
    
    [ContextMenu("验证所有特殊房间类型")]
    public void ValidateAllRoomTypes()
    {
        if (rooms == null || rooms.Count == 0)
        {
            Debug.LogWarning("没有可用的房间数据");
            return;
        }
        
        Debug.Log("=== 所有房间类型验证 ===");
        
        int startCount = 0, normalCount = 0, bossCount = 0, endCount = 0, treasureCount = 0, shopCount = 0;
        
        foreach (var room in rooms.Values)
        {
            Debug.Log($"房间 {room.roomID}: 类型 {room.type}, 网格位置 {room.gridPosition}");
            
            switch (room.type)
            {
                case DungeonLayoutGenerator.RoomType.Start: startCount++; break;
                case DungeonLayoutGenerator.RoomType.Normal: normalCount++; break;
                case DungeonLayoutGenerator.RoomType.Boss: bossCount++; break;
                case DungeonLayoutGenerator.RoomType.End: endCount++; break;
                case DungeonLayoutGenerator.RoomType.Treasure: treasureCount++; break;
                case DungeonLayoutGenerator.RoomType.Shop: shopCount++; break;
            }
        }
        
        Debug.Log($"=== 房间类型统计 ===");
        Debug.Log($"起始房间: {startCount} 个");
        Debug.Log($"普通房间: {normalCount} 个");
        Debug.Log($"Boss房间: {bossCount} 个");
        Debug.Log($"终点房间: {endCount} 个");
        Debug.Log($"宝藏房间: {treasureCount} 个");
        Debug.Log($"商店房间: {shopCount} 个");
        Debug.Log($"总房间数: {rooms.Count} 个");
        
        // 验证房间类型的合理性
        if (startCount != 1) Debug.LogWarning($"起始房间数量异常: {startCount} (应该为1)");
        if (bossCount != 1) Debug.LogWarning($"Boss房间数量异常: {bossCount} (应该为1)");
        if (endCount != 1) Debug.LogWarning($"终点房间数量异常: {endCount} (应该为1)");
        if (shopCount == 0) Debug.LogWarning("没有商店房间，可能影响游戏体验");
        
        Debug.Log("=== 验证完成 ===");
    }
    
    
    [ContextMenu("激活起始房间摄像头")]
    public void ActivateStartRoomCamera()
    {
        if (rooms == null) return;
        
        foreach (var room in rooms.Values)
        {
            if (room.type == DungeonLayoutGenerator.RoomType.Start && room.roomInstance != null)
            {
                var camera = room.roomInstance.GetComponentInChildren<CinemachineVirtualCamera>();
                if (camera != null)
                {
                    camera.Priority = 10;
                    Debug.Log($"手动激活起始房间摄像头: 房间{room.roomID}");
                    break;
                }
            }
        }
    }
    
    [ContextMenu("禁用所有门触发器")]
    public void DisableAllDoorTriggers()
    {
        GameObject[] triggers = GameObject.FindGameObjectsWithTag("DoorTrigger");
        foreach (var trigger in triggers)
        {
            Collider2D collider = trigger.GetComponent<Collider2D>();
            if (collider != null) collider.enabled = false;
        }
    }
    
    [ContextMenu("启用所有门触发器")]
    public void EnableAllDoorTriggers()
    {
        GameObject[] triggers = GameObject.FindGameObjectsWithTag("DoorTrigger");
        foreach (var trigger in triggers)
        {
            Collider2D collider = trigger.GetComponent<Collider2D>();
            if (collider != null) collider.enabled = true;
        }
    }
    
    // 可视化调试
    private void OnDrawGizmos()
    {
        debugger?.DrawGizmos(roomSizeDrawGizmos);
    }
} 