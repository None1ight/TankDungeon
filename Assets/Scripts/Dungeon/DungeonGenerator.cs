using UnityEngine;
using Unity.Cinemachine;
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
#if UNITY_EDITOR
    private DungeonDebugger debugger;
#endif
    
    // 数据
    private Dictionary<int, DungeonLayoutGenerator.DungeonRoom> rooms;
    private Dictionary<int, DungeonLayoutGenerator.RoomConnection> connections;
    private Transform dungeonParent;

    // 对外事件：地牢生成完成
    public event System.Action<System.Collections.Generic.IReadOnlyDictionary<int, DungeonLayoutGenerator.DungeonRoom>, System.Collections.Generic.IReadOnlyDictionary<int, DungeonLayoutGenerator.RoomConnection>> DungeonGenerated;

    // 只读访问器：提供房间与连接数据给其他系统（如小地图）
    public System.Collections.Generic.IReadOnlyDictionary<int, DungeonLayoutGenerator.DungeonRoom> Rooms => rooms;
    public System.Collections.Generic.IReadOnlyDictionary<int, DungeonLayoutGenerator.RoomConnection> Connections => connections;
    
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
        
#if UNITY_EDITOR
        debugger = new DungeonDebugger(); // 调试器
        debugger.Initialize(this); // 初始化调试器
#endif
        
        layoutGenerator.Initialize(roomCount, roomSpacing); // 初始化地牢布局生成器
        cameraManager.Initialize(cameraTransitionTime); // 初始化摄像头管理器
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

            // 触发事件，通知外部系统（如小地图）
            try
            {
                DungeonGenerated?.Invoke(Rooms, Connections);
            }
            catch (System.Exception ex)
            {
                Debug.LogError($"DungeonGenerated 事件抛出异常: {ex.Message}");
            }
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
        roomInstantiator.Initialize(roomPrefabs, dungeonParent);
        
        // 3. 实例化房间
        roomInstantiator.InstantiateRooms(rooms);
        
        // 4. 设置连接
        connectionManager.SetupConnections(rooms, connections, this);
        
        // 5. 设置摄像头
        cameraManager.SetupCameras(rooms);
        
#if UNITY_EDITOR
        // 6. 初始化调试器
        debugger.SetData(rooms, connections);
#endif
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
        
        roomInstantiator.Initialize(roomPrefabs, dungeonParent);
        roomInstantiator.InstantiateRooms(rooms);
    }
    
    private void ClearDungeon()
    {
        // 首先清理场景中残留的特殊物体（ShopTrigger和TreasureChest）
        ClearSpecialObjects();
        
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
    
    /// <summary>
    /// 清理场景中所有特殊物体，解决客户端物体残留问题
    /// </summary>
    private void ClearSpecialObjects()
    {
        try
        {
            // 查找并销毁所有ShopTrigger
            var shopTriggers = FindObjectsOfType<ShopTrigger>();
            foreach (var shopTrigger in shopTriggers)
            {
                if (shopTrigger != null)
                {
                    Debug.Log($"清理残留的ShopTrigger: {shopTrigger.name}");
                    DestroyImmediate(shopTrigger.gameObject);
                }
            }
            
            // 查找并销毁所有TreasureChest
            var treasureChests = FindObjectsOfType<TreasureChest>();
            foreach (var chest in treasureChests)
            {
                if (chest != null)
                {
                    Debug.Log($"清理残留的TreasureChest: {chest.name}");
                    DestroyImmediate(chest.gameObject);
                }
            }
            
            Debug.Log($"特殊物体清理完成 - ShopTrigger: {shopTriggers.Length}个, TreasureChest: {treasureChests.Length}个");
        }
        catch (System.Exception e)
        {
            Debug.LogError($"清理特殊物体时出错: {e.Message}");
        }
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
  
} 