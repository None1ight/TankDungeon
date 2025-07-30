using UnityEngine;
using UnityEngine.Tilemaps;
using System.Collections.Generic;
using Cinemachine;
using Photon.Pun;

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
    public Vector2 roomSize = new Vector2(30f, 16f); // 世界坐标中的房间大小
    public float roomSpacing = 35f; // 房间间距
    
    [Header("摄像头设置")]
    public float cameraTransitionTime = 1f;
    
    // 地牢数据
    private Dictionary<int, DungeonRoom> rooms = new Dictionary<int, DungeonRoom>();
    private Dictionary<int, RoomConnection> connections = new Dictionary<int, RoomConnection>();
    private int currentRoomID = 0;
    private int connectionIDCounter = 0;
    private Transform dungeonParent; // 地牢父物体
    
    [System.Serializable]
    public class DungeonRoom
    {
        public int roomID;
        public Vector2Int gridPosition;
        public Vector3 worldPosition;
        public RoomType type;
        public RoomDoorConfiguration doorConfig;
        public DoorConfigData doorConfigData; // 临时门配置数据
        public GameObject roomInstance;
        public CinemachineVirtualCamera roomCamera;
        public List<int> connectionIDs = new List<int>();
        
        public DungeonRoom(int id, Vector2Int gridPos, Vector3 worldPos, RoomType roomType)
        {
            roomID = id;
            gridPosition = gridPos;
            worldPosition = worldPos;
            type = roomType;
        }
        
        // 从房间实例获取摄像头
        public CinemachineVirtualCamera GetRoomCamera()
        {
            if (roomInstance != null)
            {
                // 从房间实例中查找VirtualCamera
                CinemachineVirtualCamera camera = roomInstance.GetComponentInChildren<CinemachineVirtualCamera>();
                if (camera != null)
                {
                    return camera;
                }
                else
                {
                    Debug.LogWarning($"房间 {roomID} 实例中没有找到CinemachineVirtualCamera组件");
                }
            }
            return null;
        }
    }
    
    //房间连接
    [System.Serializable]
    public class RoomConnection
    {
        public int connectionID;
        public int fromRoomID;
        public int toRoomID;
        public DoorDirection fromDoor;
        public DoorDirection toDoor;
        public Transform fromSpawnPoint;
        public Transform toSpawnPoint;
        
        public RoomConnection(int id, int fromRoom, int toRoom, DoorDirection fromDir, DoorDirection toDir)
        {
            connectionID = id;
            fromRoomID = fromRoom;
            toRoomID = toRoom;
            fromDoor = fromDir;
            toDoor = toDir;
        }
    }
    
    //房间类型
    public enum RoomType
    {
        Start, Normal, Boss, End, Treasure, Shop
    }
    
    public enum DoorDirection
    {
        Up, Down, Left, Right
    }
    
    // 简单的门配置数据结构（非MonoBehaviour）
    [System.Serializable]
    public class DoorConfigData
    {
        public bool hasUpDoor;
        public bool hasDownDoor;
        public bool hasLeftDoor;
        public bool hasRightDoor;
        
        public int GetConfigurationID()
        {
            int id = 0;
            if (hasUpDoor) id |= 1;      // 位 0
            if (hasDownDoor) id |= 2;    // 位 1
            if (hasLeftDoor) id |= 4;    // 位 2
            if (hasRightDoor) id |= 8;   // 位 3
            return id;
        }
    }
    
    public void GenerateDungeon(int level)
    {
        Debug.Log($"开始生成地牢 - 等级: {level}");
        
        try
        {
            ClearDungeon();
            CreateDungeonParent();
            
            // 创建门网络管理器（如果需要）
            Debug.Log("检查并创建门网络管理器");
            CreateDoorNetworkManagerSafely();
            
            GenerateRoomLayout();
            DetermineRoomConnections();
            InstantiateRooms();
            SetupConnections();
            SetupCameras();
            
            // 在地牢生成完成后再尝试创建门网络管理器
            // CreateDoorNetworkManagerAfterGeneration(); // 暂时注释，确保地牢生成正常
            
            Debug.Log($"地牢生成完成 - 房间数: {rooms.Count}");
        }
        catch (System.Exception e)
        {
            Debug.LogError($"地牢生成失败: {e.Message}");
            Debug.LogError($"堆栈跟踪: {e.StackTrace}");
            
            // 创建紧急备用地牢
            CreateEmergencyDungeon();
        }
    }

    private void CreateDungeonParent()
    {
        // 创建地牢父物体
        GameObject dungeonParentObj = new GameObject($"Dungeon_Level_{Time.time}");
        dungeonParent = dungeonParentObj.transform;
        dungeonParent.position = Vector3.zero;
        
        Debug.Log($"创建地牢父物体: {dungeonParentObj.name}");
    }
    
    /// <summary>
    /// 创建门网络管理器
    /// </summary>
    private void CreateDoorNetworkManager()
    {
        Debug.Log($"开始创建门网络管理器: 是否为主机={PhotonNetwork.IsMasterClient}");
        
        // 只有主机创建门网络管理器
        if (!PhotonNetwork.IsMasterClient) 
        {
            Debug.Log("非主机，跳过创建门网络管理器");
            return;
        }
        
        // 检查是否已存在
        if (DoorNetworkManager.Instance != null)
        {
            Debug.Log("门网络管理器已存在，跳过创建");
            return;
        }
        
        try
        {
            Debug.Log("步骤1: 创建GameObject");
            // 创建门网络管理器GameObject作为根对象
            GameObject doorManagerObj = new GameObject("DoorNetworkManager");
            if (doorManagerObj == null)
            {
                Debug.LogError("创建门网络管理器GameObject失败");
                return;
            }
            
            Debug.Log("步骤2: GameObject创建成功，开始添加DoorNetworkManager组件");
            
            // 先添加PhotonView组件，确保网络环境准备好
            PhotonView photonView = doorManagerObj.AddComponent<PhotonView>();
            if (photonView == null)
            {
                Debug.LogError("添加PhotonView组件失败");
                DestroyImmediate(doorManagerObj);
                return;
            }
            
            Debug.Log("步骤3: PhotonView组件添加成功，开始添加DoorNetworkManager组件");
            
            // 然后添加DoorNetworkManager组件
            DoorNetworkManager doorManager = doorManagerObj.AddComponent<DoorNetworkManager>();
            if (doorManager == null)
            {
                Debug.LogError("添加DoorNetworkManager组件失败");
                DestroyImmediate(doorManagerObj);
                return;
            }
            
            Debug.Log("步骤4: DoorNetworkManager组件添加成功，配置PhotonView");
            
            // 配置PhotonView（暂时不添加到ObservedComponents，避免潜在问题）
            // photonView.ObservedComponents.Add(doorManager);
            
            Debug.Log("门网络管理器创建完成");
        }
        catch (System.Exception e)
        {
            Debug.LogError($"创建门网络管理器时发生异常: {e.Message}");
            Debug.LogError($"异常堆栈: {e.StackTrace}");
            
            // 如果创建失败，尝试不使用网络功能继续运行
            Debug.LogWarning("门网络管理器创建失败，尝试创建简化版本");
            CreateSimpleDoorNetworkManager();
        }
    }
    
    /// <summary>
    /// 创建简化的门网络管理器（无网络功能）
    /// </summary>
    private void CreateSimpleDoorNetworkManager()
    {
        try
        {
            Debug.Log("创建简化版门网络管理器");
            
            GameObject doorManagerObj = new GameObject("DoorNetworkManager_Simple");
            DoorNetworkManager doorManager = doorManagerObj.AddComponent<DoorNetworkManager>();
            
            if (doorManager != null)
            {
                Debug.Log("简化版门网络管理器创建成功");
            }
            else
            {
                Debug.LogError("简化版门网络管理器创建失败");
            }
        }
        catch (System.Exception e)
        {
            Debug.LogError($"创建简化版门网络管理器失败: {e.Message}");
        }
    }
    
    /// <summary>
    /// 安全地创建门网络管理器
    /// </summary>
    private void CreateDoorNetworkManagerSafely()
    {
        // 检查是否已存在
        if (DoorNetworkManager.Instance != null)
        {
            Debug.Log("门网络管理器已存在，跳过创建");
            return;
        }
        
        // 只有主机且网络已连接时才创建网络版本
        if (PhotonNetwork.IsMasterClient && PhotonNetwork.IsConnected)
        {
            Debug.Log("作为主机创建网络门管理器");
            
            try
            {
                CreateDoorNetworkManager();
            }
            catch (System.Exception e)
            {
                Debug.LogError($"创建网络门管理器失败: {e.Message}，创建简化版本");
                CreateSimpleDoorNetworkManager();
            }
        }
        else
        {
            Debug.Log("创建本地门管理器（非主机或未连接网络）");
            CreateSimpleDoorNetworkManager();
        }
    }
    
    private void CreateEmergencyDungeon()
    {
        Debug.Log("创建紧急备用地牢");
        
        // 清理可能的残留
        ClearDungeon();
        
        // 创建地牢父物体
        CreateDungeonParent();
        
        // 创建单个房间
        Vector3 roomPos = Vector3.zero;
        DungeonRoom emergencyRoom = new DungeonRoom(0, Vector2Int.zero, roomPos, RoomType.Start);
        emergencyRoom.doorConfig = null; // 将在房间实例化时设置
        emergencyRoom.doorConfigData = null; // 紧急情况下使用预制体默认配置
        
        rooms.Add(0, emergencyRoom);
        
        Debug.Log("紧急备用地牢创建完成");
    }
    
    private void GenerateRoomLayout()
    {
        rooms.Clear();
        currentRoomID = 0;
        
        // 使用更好的房间布局算法
        GenerateNonOverlappingRooms();
        
        // 设置特殊房间类型
        SetSpecialRoomTypes();
    }

    private void GenerateNonOverlappingRooms()
    {
        HashSet<Vector2Int> occupiedPositions = new HashSet<Vector2Int>();
        
        // 生成起始房间
        Vector2Int startGridPos = Vector2Int.zero;
        Vector3 startWorldPos = GridToWorldPosition(startGridPos);
        
        DungeonRoom startRoom = new DungeonRoom(currentRoomID++, startGridPos, startWorldPos, RoomType.Start);
        rooms.Add(startRoom.roomID, startRoom);
        occupiedPositions.Add(startGridPos);
        
        // 生成其他房间 - 使用连接的方式避免重叠
        GenerateConnectedRooms(occupiedPositions, startRoom);
    }

    private void GenerateConnectedRooms(HashSet<Vector2Int> occupiedPositions, DungeonRoom lastRoom)
    {
        DoorDirection[] directions = { DoorDirection.Up, DoorDirection.Right, DoorDirection.Down, DoorDirection.Left };
        
        for (int i = 1; i < roomCount; i++)
        {
            Vector2Int newGridPos = Vector2Int.zero;
            bool foundValidPosition = false;
            int maxAttempts = 20;
            
            // 尝试在已存在房间的邻近位置放置新房间
            for (int attempt = 0; attempt < maxAttempts; attempt++)
            {
                // 随机选择一个已存在的房间作为起点
                DungeonRoom baseRoom = rooms[Random.Range(0, rooms.Count)];
                
                // 随机选择一个方向
                DoorDirection direction = directions[Random.Range(0, directions.Length)];
                newGridPos = baseRoom.gridPosition + GetGridOffset(direction);
                
                // 检查位置是否被占用
                if (!occupiedPositions.Contains(newGridPos))
                {
                    foundValidPosition = true;
                    break;
                }
            }
            
            if (!foundValidPosition)
            {
                Debug.LogWarning($"无法为房间 {i} 找到合适的位置");
                continue;
            }
            
            Vector3 worldPos = GridToWorldPosition(newGridPos);
            RoomType roomType = (i == roomCount - 1) ? RoomType.End : RoomType.Normal;
            
            DungeonRoom newRoom = new DungeonRoom(currentRoomID++, newGridPos, worldPos, roomType);
            rooms.Add(newRoom.roomID, newRoom);
            occupiedPositions.Add(newGridPos);
            
            //Debug.Log($"生成房间 {newRoom.roomID} 在位置 {newGridPos}");
        }
    }
    
    private void SetSpecialRoomTypes()
    {
        if (rooms.Count < 3) return;
        
        // 设置Boss房间（倒数第二个）
        if (rooms.Count > 2)
        {
            rooms[rooms.Count - 2].type = RoomType.Boss;
        }
        
        // 随机设置一些宝藏房间
        int treasureCount = Mathf.Min(2, rooms.Count / 3);
        var normalRooms = new List<DungeonRoom>();
        
        foreach (var room in rooms.Values)
        {
            if (room.type == RoomType.Normal)
                normalRooms.Add(room);
        }
        
        for (int i = 0; i < treasureCount && normalRooms.Count > 0; i++)
        {
            int randomIndex = Random.Range(0, normalRooms.Count);
            normalRooms[randomIndex].type = RoomType.Treasure;
            normalRooms.RemoveAt(randomIndex);
        }
    }
    
    private void DetermineRoomConnections()
    {
        connections.Clear();
        connectionIDCounter = 0;
        
        // 使用更智能的连接策略
        CreateSmartConnections();
    }

    private void CreateSmartConnections()
    {
        // 首先确保所有房间连通（使用最小生成树）
        CreateMinimumSpanningTree();
        
        // 然后为每个房间分配合适的门配置
        AssignOptimalDoorConfigurations();

    }

    private void CreateMinimumSpanningTree()
    {
        List<DungeonRoom> connectedRooms = new List<DungeonRoom>();
        List<DungeonRoom> unconnectedRooms = new List<DungeonRoom>(rooms.Values);
        
        // 从起始房间开始
        if (unconnectedRooms.Count > 0)
        {
            connectedRooms.Add(unconnectedRooms[0]);
            unconnectedRooms.RemoveAt(0);
        }
        
        while (unconnectedRooms.Count > 0)
        {
            DungeonRoom closestRoom = null;
            DungeonRoom closestConnectedRoom = null;
            float closestDistance = float.MaxValue;
            
            // 找到最近的未连接房间
            foreach (var unconnected in unconnectedRooms)
            {
                foreach (var connected in connectedRooms)
                {
                    float distance = Vector2Int.Distance(unconnected.gridPosition, connected.gridPosition);
                    
                    if (distance < closestDistance)
                    {
                        closestDistance = distance;
                        closestRoom = unconnected;
                        closestConnectedRoom = connected;
                    }
                }
            }
            
            if (closestRoom != null && closestConnectedRoom != null)
            {
                // 创建连接
                CreateDirectConnection(closestConnectedRoom, closestRoom);
                connectedRooms.Add(closestRoom);
                unconnectedRooms.Remove(closestRoom);
            }
        }
    }

    private void CreateDirectConnection(DungeonRoom room1, DungeonRoom room2)
    {
        // 确定连接方向
        Vector2Int direction = room2.gridPosition - room1.gridPosition;
        DoorDirection fromDir = GetDoorDirectionFromOffset(direction);
        DoorDirection toDir = GetOppositeDoorDirection(fromDir);
        
        // 创建连接
        RoomConnection connection = new RoomConnection(
            connectionIDCounter++,
            room1.roomID,
            room2.roomID,
            fromDir,
            toDir
        );
        
        connections.Add(connection.connectionID, connection);
        room1.connectionIDs.Add(connection.connectionID);
        room2.connectionIDs.Add(connection.connectionID);
        
        //Debug.Log($"MST连接: 房间{room1.roomID}({fromDir}) <-> 房间{room2.roomID}({toDir})");
    }

    private void AssignOptimalDoorConfigurations()
    {
        foreach (var room in rooms.Values)
        {
            if (room == null)
            {
                Debug.LogError("房间对象为空！");
                continue;
            }

            // 根据连接确定需要的门配置
            bool hasUp = false, hasDown = false, hasLeft = false, hasRight = false;
            
            foreach (int connectionID in room.connectionIDs)
            {
                if (!connections.ContainsKey(connectionID))
                {
                    Debug.LogWarning($"连接ID {connectionID} 不存在！");
                    continue;
                }
                
                RoomConnection connection = connections[connectionID];
                
                if (connection.fromRoomID == room.roomID)
                {
                    switch (connection.fromDoor)
                    {
                        case DoorDirection.Up: hasUp = true; break;
                        case DoorDirection.Down: hasDown = true; break;
                        case DoorDirection.Left: hasLeft = true; break;
                        case DoorDirection.Right: hasRight = true; break;
                    }
                }
                else if (connection.toRoomID == room.roomID)
                {
                    switch (connection.toDoor)
                    {
                        case DoorDirection.Up: hasUp = true; break;
                        case DoorDirection.Down: hasDown = true; break;
                        case DoorDirection.Left: hasLeft = true; break;
                        case DoorDirection.Right: hasRight = true; break;
                    }
                }
            }
            
            // 创建简单的门配置数据结构
            try
            {
                // 不能直接new MonoBehaviour，所以创建一个临时的门配置数据
                var tempConfig = new DoorConfigData
                {
                    hasUpDoor = hasUp,
                    hasDownDoor = hasDown,
                    hasLeftDoor = hasLeft,
                    hasRightDoor = hasRight
                };
                
                // 将临时配置存储到room中（稍后会在实例化时应用）
                room.doorConfigData = tempConfig;
                
                int configID = tempConfig.GetConfigurationID();
                Debug.Log($"房间 {room.roomID} 门配置: 上{hasUp} 下{hasDown} 左{hasLeft} 右{hasRight} (配置ID: {configID})");
                
                // 验证门配置与连接匹配
                ValidateRoomDoorConfigurationData(room, tempConfig);
            }
            catch (System.Exception e)
            {
                Debug.LogError($"创建房间 {room.roomID} 门配置失败: {e.Message}");
                
                // 设置为null，将在房间实例化时从组件获取
                room.doorConfig = null;
                room.doorConfigData = null;
            }
        }
    }

    // 验证房间门配置与连接的一致性
    private void ValidateRoomDoorConfiguration(DungeonRoom room)
    {
        if (room.doorConfig == null) return;

        foreach (int connectionID in room.connectionIDs)
        {
            if (!connections.ContainsKey(connectionID)) continue;
            
            RoomConnection connection = connections[connectionID];
            DoorDirection requiredDoor;
            
            if (connection.fromRoomID == room.roomID)
            {
                requiredDoor = connection.fromDoor;
            }
            else if (connection.toRoomID == room.roomID)
            {
                requiredDoor = connection.toDoor;
            }
            else
            {
                continue;
            }
            
            bool hasDoor = false;
            switch (requiredDoor)
            {
                case DoorDirection.Up: hasDoor = room.doorConfig.hasUpDoor; break;
                case DoorDirection.Down: hasDoor = room.doorConfig.hasDownDoor; break;
                case DoorDirection.Left: hasDoor = room.doorConfig.hasLeftDoor; break;
                case DoorDirection.Right: hasDoor = room.doorConfig.hasRightDoor; break;
            }
            
            if (!hasDoor)
            {
                Debug.LogError($" 房间 {room.roomID} 缺少必需的 {requiredDoor} 门！连接ID: {connectionID}");
            }
            else
            {
                Debug.Log($" 房间 {room.roomID} {requiredDoor} 门配置正确");
            }
         }
     }
     
     // 验证房间门配置数据与连接的一致性
     private void ValidateRoomDoorConfigurationData(DungeonRoom room, DoorConfigData configData)
     {
         if (configData == null) return;

         foreach (int connectionID in room.connectionIDs)
         {
             if (!connections.ContainsKey(connectionID)) continue;
             
             RoomConnection connection = connections[connectionID];
             DoorDirection requiredDoor;
             
             if (connection.fromRoomID == room.roomID)
             {
                 requiredDoor = connection.fromDoor;
             }
             else if (connection.toRoomID == room.roomID)
             {
                 requiredDoor = connection.toDoor;
             }
             else
             {
                 continue;
             }
             
             bool hasDoor = false;
             switch (requiredDoor)
             {
                 case DoorDirection.Up: hasDoor = configData.hasUpDoor; break;
                 case DoorDirection.Down: hasDoor = configData.hasDownDoor; break;
                 case DoorDirection.Left: hasDoor = configData.hasLeftDoor; break;
                 case DoorDirection.Right: hasDoor = configData.hasRightDoor; break;
             }
             
             if (!hasDoor)
             {
                 Debug.LogError($" 房间 {room.roomID} 缺少必需的 {requiredDoor} 门！连接ID: {connectionID}");
             }
             else
             {
                 Debug.Log($" 房间 {room.roomID} {requiredDoor} 门配置正确");
             }
          }
      }

   

    // 验证房间是否有指定方向的门
    private bool ValidateRoomHasDoor(DungeonRoom room, DoorDirection direction)
    {
        // 优先使用doorConfigData，如果没有则使用doorConfig
        if (room.doorConfigData != null)
        {
            switch (direction)
            {
                case DoorDirection.Up: return room.doorConfigData.hasUpDoor;
                case DoorDirection.Down: return room.doorConfigData.hasDownDoor;
                case DoorDirection.Left: return room.doorConfigData.hasLeftDoor;
                case DoorDirection.Right: return room.doorConfigData.hasRightDoor;
                default: return false;
            }
        }
        else if (room.doorConfig != null)
        {
            switch (direction)
            {
                case DoorDirection.Up: return room.doorConfig.hasUpDoor;
                case DoorDirection.Down: return room.doorConfig.hasDownDoor;
                case DoorDirection.Left: return room.doorConfig.hasLeftDoor;
                case DoorDirection.Right: return room.doorConfig.hasRightDoor;
                default: return false;
            }
        }
        
        return false;
    }


    private bool HasPrefabForConfig(RoomType roomType, int configID)
    {
        GameObject[] variants = GetRoomVariants(roomType);
        
        // 检查特殊房间变体
        if (variants != null && configID < variants.Length && variants[configID] != null)
            return true;
        
        // 检查普通房间
        if (configID < roomPrefabs.Length && roomPrefabs[configID] != null)
            return true;
        
        return false;
    }

    private int FindClosestAvailableConfig(RoomType roomType, int requiredConfig)
    {
        // 寻找包含所有必需门的配置
        for (int config = requiredConfig; config < 16; config++)
        {
            // 检查这个配置是否包含所有必需的门
            if ((config & requiredConfig) == requiredConfig && HasPrefabForConfig(roomType, config))
            {
                return config;
            }
        }
        
        // 如果找不到，使用四门全开作为备用
        if (HasPrefabForConfig(roomType, 15))
            return 15;
        
        // 最后的备用方案：使用任何可用的配置
        for (int config = 0; config < 16; config++)
        {
            if (HasPrefabForConfig(roomType, config))
                return config;
        }
        
        Debug.LogError($"房间类型 {roomType} 没有任何可用的预制体配置！");
        return 0;
    }

    private List<int> GetAvailableConfigsForRoom(DungeonRoom room)
    {
        List<int> availableConfigs = new List<int>();
        GameObject[] variants = GetRoomVariants(room.type);
        
        // 检查哪些配置ID有对应的预制体
        for (int i = 0; i < 16; i++)
        {
            if (variants != null && i < variants.Length && variants[i] != null)
            {
                availableConfigs.Add(i);
            }
            else if (i < roomPrefabs.Length && roomPrefabs[i] != null)
            {
                availableConfigs.Add(i);
            }
        }
        
        return availableConfigs;
    }

    private GameObject[] GetRoomVariants(RoomType roomType)
    {
        switch (roomType)
        {
            case RoomType.Start: return startRoomVariants;
            case RoomType.Boss: return bossRoomVariants;
            case RoomType.End: return endRoomVariants;
            case RoomType.Treasure: return treasureRoomVariants;
            case RoomType.Shop: return shopRoomVariants;
            default: return roomPrefabs;
        }
    }

    private void CreateConnectionsBasedOnRoomConfigs()
    {
        // 为每个房间找到可以连接的邻居房间
        foreach (var room in rooms.Values)
        {
            ConnectRoomToNeighbors(room);
        }
    }

    private void ConnectRoomToNeighbors(DungeonRoom room)
    {
        // 检查每个方向是否可以连接
        DoorDirection[] directions = { DoorDirection.Up, DoorDirection.Down, DoorDirection.Left, DoorDirection.Right };
        
        foreach (DoorDirection direction in directions)
        {
            if (!HasDoorInDirection(room, direction))
                continue;
                
            // 找到这个方向的邻居房间
            Vector2Int neighborGridPos = room.gridPosition + GetGridOffset(direction);
            DungeonRoom neighborRoom = FindRoomAtGridPosition(neighborGridPos);
            
            if (neighborRoom != null && HasDoorInDirection(neighborRoom, GetOppositeDoorDirection(direction)))
            {
                // 检查是否已经有连接
                if (!HasConnectionBetweenRooms(room.roomID, neighborRoom.roomID))
                {
                    CreateConnection(room, neighborRoom, direction);
                }
            }
        }
    }

    private bool HasDoorInDirection(DungeonRoom room, DoorDirection direction)
    {
        // 优先使用doorConfigData，如果没有则使用doorConfig
        if (room.doorConfigData != null)
        {
            switch (direction)
            {
                case DoorDirection.Up: return room.doorConfigData.hasUpDoor;
                case DoorDirection.Down: return room.doorConfigData.hasDownDoor;
                case DoorDirection.Left: return room.doorConfigData.hasLeftDoor;
                case DoorDirection.Right: return room.doorConfigData.hasRightDoor;
                default: return false;
            }
        }
        else if (room.doorConfig != null)
        {
            switch (direction)
            {
                case DoorDirection.Up: return room.doorConfig.hasUpDoor;
                case DoorDirection.Down: return room.doorConfig.hasDownDoor;
                case DoorDirection.Left: return room.doorConfig.hasLeftDoor;
                case DoorDirection.Right: return room.doorConfig.hasRightDoor;
                default: return false;
            }
        }
        
        return false;
    }

    private DungeonRoom FindRoomAtGridPosition(Vector2Int gridPos)
    {
        foreach (var room in rooms.Values)
        {
            if (room.gridPosition == gridPos)
                return room;
        }
        return null;
    }

    private bool HasConnectionBetweenRooms(int roomID1, int roomID2)
    {
        foreach (var connection in connections.Values)
        {
            if ((connection.fromRoomID == roomID1 && connection.toRoomID == roomID2) ||
                (connection.fromRoomID == roomID2 && connection.toRoomID == roomID1))
            {
                return true;
            }
        }
        return false;
    }

    private void CreateConnection(DungeonRoom room1, DungeonRoom room2, DoorDirection direction)
    {
        DoorDirection oppositeDirection = GetOppositeDoorDirection(direction);
        
        RoomConnection connection = new RoomConnection(
            connectionIDCounter++,
            room1.roomID,
            room2.roomID,
            direction,
            oppositeDirection
        );
        
        connections.Add(connection.connectionID, connection);
        room1.connectionIDs.Add(connection.connectionID);
        room2.connectionIDs.Add(connection.connectionID);
        
        Debug.Log($"创建连接: 房间{room1.roomID}({direction}) <-> 房间{room2.roomID}({oppositeDirection})");
    }
    
    private RoomDoorConfiguration DetermineRoomDoorConfig(DungeonRoom room)
    {
        bool hasUp = false, hasDown = false, hasLeft = false, hasRight = false;
        
        foreach (int connectionID in room.connectionIDs)
        {
            RoomConnection connection = connections[connectionID];
            
            if (connection.fromRoomID == room.roomID)
            {
                // 这是从这个房间出去的连接
                switch (connection.fromDoor)
                {
                    case DoorDirection.Up: hasUp = true; break;
                    case DoorDirection.Down: hasDown = true; break;
                    case DoorDirection.Left: hasLeft = true; break;
                    case DoorDirection.Right: hasRight = true; break;
                }
            }
            else if (connection.toRoomID == room.roomID)
            {
                // 这是进入这个房间的连接
                switch (connection.toDoor)
                {
                    case DoorDirection.Up: hasUp = true; break;
                    case DoorDirection.Down: hasDown = true; break;
                    case DoorDirection.Left: hasLeft = true; break;
                    case DoorDirection.Right: hasRight = true; break;
                }
            }
        }
        
        RoomDoorConfiguration config = new RoomDoorConfiguration();
        config.hasUpDoor = hasUp;
        config.hasDownDoor = hasDown;  
        config.hasLeftDoor = hasLeft;
        config.hasRightDoor = hasRight;

        return config;
    }
    
    /// <summary>
    /// 实例化房间
    /// </summary>
    private void InstantiateRooms()
    {
        foreach (var room in rooms.Values)
        {
            // 使用doorConfigData来获取配置ID
            int configID = 0; // 默认配置ID（无门）
            if (room.doorConfigData != null)
            {
                configID = room.doorConfigData.GetConfigurationID();
                Debug.Log($"房间 {room.roomID} 使用门配置ID: {configID} (上:{room.doorConfigData.hasUpDoor} 下:{room.doorConfigData.hasDownDoor} 左:{room.doorConfigData.hasLeftDoor} 右:{room.doorConfigData.hasRightDoor})");
            }
            else
            {
                Debug.LogWarning($"房间 {room.roomID} 的门配置数据为空，使用默认配置ID: {configID}");
            }
            
            GameObject roomPrefab = GetRoomPrefab(room.type, configID);
            
            if (roomPrefab != null)
            {
                room.roomInstance = Instantiate(roomPrefab, room.worldPosition, Quaternion.identity, dungeonParent);
                room.roomInstance.name = $"Room_{room.roomID}_{room.type}_Config{configID}";
                
                // 获取并验证房间的门配置组件
                RoomDoorConfiguration doorConfig = room.roomInstance.GetComponent<RoomDoorConfiguration>();
                if (doorConfig != null)
                {
                    // 如果有门配置数据，则应用到组件；否则保持预制体的默认设置
                    if (room.doorConfigData != null)
                    {
                        // 强制设置门配置以确保匹配
                        doorConfig.hasUpDoor = room.doorConfigData.hasUpDoor;
                        doorConfig.hasDownDoor = room.doorConfigData.hasDownDoor;
                        doorConfig.hasLeftDoor = room.doorConfigData.hasLeftDoor;
                        doorConfig.hasRightDoor = room.doorConfigData.hasRightDoor;
                        Debug.Log($"房间 {room.roomID} 应用门配置: 上{room.doorConfigData.hasUpDoor} 下{room.doorConfigData.hasDownDoor} 左{room.doorConfigData.hasLeftDoor} 右{room.doorConfigData.hasRightDoor}");
                    }
                    else
                    {
                        Debug.Log($"房间 {room.roomID} 使用预制体的默认门配置");
                    }
                    
                    // 更新房间的门配置引用
                    room.doorConfig = doorConfig;
                    
                    // Debug.Log($"房间 {room.roomID} 门配置: 上{doorConfig.hasUpDoor} 下{doorConfig.hasDownDoor} 左{doorConfig.hasLeftDoor} 右{doorConfig.hasRightDoor}");
                    
                    // 获取外部DungeonRoom组件并设置房间类型标志
                    global::DungeonRoom dungeonRoom = room.roomInstance.GetComponent<global::DungeonRoom>();
                    if (dungeonRoom != null)
                    {
                        // 设置房间ID和名称
                        dungeonRoom.roomID = room.roomID;
                        dungeonRoom.roomName = $"Room_{room.roomID}_{room.type}";
                        
                        // 设置房间类型标志
                        dungeonRoom.isStartRoom = (room.type == RoomType.Start);
                        dungeonRoom.isEndRoom = (room.type == RoomType.End);
                        dungeonRoom.isBossRoom = (room.type == RoomType.Boss);
                        
                        Debug.Log($"设置房间 {room.roomID} 类型: {room.type}, Start={dungeonRoom.isStartRoom}, Boss={dungeonRoom.isBossRoom}, End={dungeonRoom.isEndRoom}");
                    }
                    else
                    {
                        Debug.LogError($"房间预制体缺少DungeonRoom组件: {roomPrefab.name}");
                    }
                }
                else
                {
                    Debug.LogError($"房间预制体缺少RoomDoorConfiguration组件: {roomPrefab.name}");
                }
            }
            else
            {
                Debug.LogError($"找不到房间预制体: Type={room.type}, ConfigID={configID}");
                // 创建备用房间
                CreateFallbackRoom(room, configID);
            }
        }
    }

    private void CreateFallbackRoom(DungeonRoom room, int configID)
    {
        // 如果找不到对应配置的预制体，使用配置ID为15（四门全开）的预制体作为备用
        GameObject fallbackPrefab = null;
        
        // 先尝试普通房间的全门配置
        if (roomPrefabs.Length > 15 && roomPrefabs[15] != null)
        {
            fallbackPrefab = roomPrefabs[15];
        }
        // 如果全门配置也没有，使用第一个可用的预制体
        else
        {
            for (int i = 0; i < roomPrefabs.Length; i++)
            {
                if (roomPrefabs[i] != null)
                {
                    fallbackPrefab = roomPrefabs[i];
                    break;
                }
            }
        }
        
        if (fallbackPrefab != null)
        {
            room.roomInstance = Instantiate(fallbackPrefab, room.worldPosition, Quaternion.identity, dungeonParent);
            room.roomInstance.name = $"Room_{room.roomID}_{room.type}_Fallback";
            
            RoomDoorConfiguration doorConfig = room.roomInstance.GetComponent<RoomDoorConfiguration>();
            if (doorConfig != null)
            {
                // 如果有门配置数据，则应用到组件；否则保持预制体的默认设置
                if (room.doorConfigData != null)
                {
                    // 强制设置正确的门配置
                    doorConfig.hasUpDoor = room.doorConfigData.hasUpDoor;
                    doorConfig.hasDownDoor = room.doorConfigData.hasDownDoor;
                    doorConfig.hasLeftDoor = room.doorConfigData.hasLeftDoor;
                    doorConfig.hasRightDoor = room.doorConfigData.hasRightDoor;
                    Debug.Log($"备用房间 {room.roomID} 应用门配置: 上{room.doorConfigData.hasUpDoor} 下{room.doorConfigData.hasDownDoor} 左{room.doorConfigData.hasLeftDoor} 右{room.doorConfigData.hasRightDoor}");
                }
                else
                {
                    Debug.Log($"备用房间 {room.roomID} 使用预制体的默认门配置");
                }
                
                room.doorConfig = doorConfig;
                
                // 同时也设置DungeonRoom的房间类型
                global::DungeonRoom dungeonRoom = room.roomInstance.GetComponent<global::DungeonRoom>();
                if (dungeonRoom != null)
                {
                    // 设置房间ID和名称
                    dungeonRoom.roomID = room.roomID;
                    dungeonRoom.roomName = $"Room_{room.roomID}_{room.type}_Fallback";
                    
                    // 设置房间类型标志
                    dungeonRoom.isStartRoom = (room.type == RoomType.Start);
                    dungeonRoom.isEndRoom = (room.type == RoomType.End);
                    dungeonRoom.isBossRoom = (room.type == RoomType.Boss);
                    
                    Debug.Log($"设置备用房间 {room.roomID} 类型: {room.type}, Start={dungeonRoom.isStartRoom}, Boss={dungeonRoom.isBossRoom}, End={dungeonRoom.isEndRoom}");
                }
                else
                {
                    Debug.LogError($"备用房间预制体缺少DungeonRoom组件: {fallbackPrefab.name}");
                }
            }
            
            Debug.LogWarning($"使用备用房间预制体: 原配置ID={configID}, 房间={room.roomID}");
        }
        else
        {
            Debug.LogError("没有可用的房间预制体！");
        }
    }
    
    private void SetupConnections()
    {
        foreach (var connection in connections.Values)
        {
            DungeonRoom fromRoom = rooms[connection.fromRoomID];
            DungeonRoom toRoom = rooms[connection.toRoomID];
            
            // 验证门配置是否匹配连接
            if (!ValidateRoomConnection(fromRoom, connection.fromDoor))
            {
                Debug.LogError($"房间 {fromRoom.roomID} 在 {connection.fromDoor} 方向没有门，但连接需要此门！");
                continue;
            }
            
            if (!ValidateRoomConnection(toRoom, connection.toDoor))
            {
                Debug.LogError($"房间 {toRoom.roomID} 在 {connection.toDoor} 方向没有门，但连接需要此门！");
                continue;
            }
            
            // 获取传送点
            connection.fromSpawnPoint = GetDoorSpawnPoint(fromRoom, connection.fromDoor);
            connection.toSpawnPoint = GetDoorSpawnPoint(toRoom, connection.toDoor);
            
            if (connection.fromSpawnPoint == null)
            {
                Debug.LogError($"房间 {fromRoom.roomID} 缺少 {connection.fromDoor} 方向的传送点！");
                continue;
            }
            
            if (connection.toSpawnPoint == null)
            {
                Debug.LogError($"房间 {toRoom.roomID} 缺少 {connection.toDoor} 方向的传送点！");
                continue;
            }
            
            // 在门位置创建传送触发器
            CreateDoorTrigger(connection, connection.fromSpawnPoint, true);
            CreateDoorTrigger(connection, connection.toSpawnPoint, false);
            
            // Debug.Log($"创建连接: 房间{fromRoom.roomID}({connection.fromDoor}) <-> 房间{toRoom.roomID}({connection.toDoor})");
        }
    }
    
    private GameObject GetRoomPrefab(RoomType roomType, int configID)
    {
        GameObject[] variants = null;
        
        switch (roomType)
        {
            case RoomType.Start:
                variants = startRoomVariants;
                break;
            case RoomType.Boss:
                variants = bossRoomVariants;
                break;
            case RoomType.End:
                variants = endRoomVariants;
                break;
            case RoomType.Treasure:
                variants = treasureRoomVariants;
                break;
            case RoomType.Shop:
                variants = shopRoomVariants;
                break;
            default:
                variants = roomPrefabs;
                break;
        }
        
        // 如果特殊房间变体不存在，使用普通房间
        if (variants == null || configID >= variants.Length || variants[configID] == null)
        {
            if (configID < roomPrefabs.Length)
                return roomPrefabs[configID];
        }
        else
        {
            return variants[configID];
        }
        
        return null;
    }
    
    private Transform GetDoorSpawnPoint(DungeonRoom room, DoorDirection direction)
    {
        if (room.doorConfig == null)
        {
            Debug.LogError($"房间 {room.roomID} 的 doorConfig 为空！");
            return null;
        }
        
        Transform spawnPoint = null;
        switch (direction)
        {
            case DoorDirection.Up: 
                spawnPoint = room.doorConfig.upDoorSpawn;
                break;
            case DoorDirection.Down: 
                spawnPoint = room.doorConfig.downDoorSpawn;
                break;
            case DoorDirection.Left: 
                spawnPoint = room.doorConfig.leftDoorSpawn;
                break;
            case DoorDirection.Right: 
                spawnPoint = room.doorConfig.rightDoorSpawn;
                break;
            default: 
                spawnPoint = room.doorConfig.roomCenter;
                break;
        }
        
        if (spawnPoint == null)
        {
            Debug.LogError($"房间 {room.roomID} 在 {direction} 方向缺少传送点！");
            // 创建默认传送点
            spawnPoint = CreateDefaultSpawnPoint(room, direction);
        }
        
        // Debug.Log($"获取传送点: 房间{room.roomID} {direction}方向 -> {spawnPoint?.name ?? "null"} 位置:{spawnPoint?.position}");
        return spawnPoint;
    }

    // 新增：创建默认传送点
    private Transform CreateDefaultSpawnPoint(DungeonRoom room, DoorDirection direction)
    {
        if (room.roomInstance == null)
        {
            Debug.LogError($"房间 {room.roomID} 的实例为空，无法创建传送点！");
            return null;
        }
        
        Vector3 localPosition = Vector3.zero;
        string spawnName = "";
        
        switch (direction)
        {
            case DoorDirection.Up:
                localPosition = Vector3.up * 6f;
                spawnName = "UpSpawn";
                break;
            case DoorDirection.Down:
                localPosition = Vector3.down * 6f;
                spawnName = "DownSpawn";
                break;
            case DoorDirection.Left:
                localPosition = Vector3.left * 13f;
                spawnName = "LeftSpawn";
                break;
            case DoorDirection.Right:
                localPosition = Vector3.right * 13f;
                spawnName = "RightSpawn";
                break;
        }
        
        GameObject spawnObj = new GameObject(spawnName);
        spawnObj.transform.SetParent(room.roomInstance.transform);
        spawnObj.transform.localPosition = localPosition;
        
        Debug.Log($"创建默认传送点: {spawnName} 在房间 {room.roomID} 位置 {spawnObj.transform.position}");
        return spawnObj.transform;
    }
    /// <summary>
    /// 创建门触发器
    /// </summary>
    /// <param name="connection"> 连接</param>
    /// <param name="spawnPoint"> 传送点 </param>
    /// <param name="isFromRoom">  </param>
    private void CreateDoorTrigger(RoomConnection connection, Transform spawnPoint, bool isFromRoom)
    {
        if (spawnPoint == null)
        {
            Debug.LogError($"无法创建门触发器：传送点为空！连接ID: {connection.connectionID}");
            return;
        }
        
        GameObject triggerObj = new GameObject($"DoorTrigger_{connection.connectionID}_{(isFromRoom ? "From" : "To")}");
        triggerObj.transform.position = spawnPoint.position;
        triggerObj.transform.SetParent(spawnPoint);
        
        BoxCollider2D trigger = triggerObj.AddComponent<BoxCollider2D>();
        trigger.isTrigger = true;
        trigger.size = Vector2.one * 2f; // 减小触发器大小，避免重叠
        
        RoomTeleporter teleporter = triggerObj.AddComponent<RoomTeleporter>();
        teleporter.Initialize(connection, isFromRoom, this);
        
        triggerObj.tag = "DoorTrigger";
        
        // Debug.Log($"创建门触发器: {triggerObj.name} 在位置 {spawnPoint.position} (房间: {spawnPoint.parent?.name})");
    }
    
    private void SetupCameras()
    {
        DungeonRoom startRoom = null;
        
        // 首先找到起始房间
        foreach (var room in rooms.Values)
        {
            if (room.type == RoomType.Start)
            {
                startRoom = room;
                break;
            }
        }
        
        // 设置所有摄像头
        foreach (var room in rooms.Values)
        {
            // 从房间实例中获取摄像头
            room.roomCamera = room.GetRoomCamera();
            
            if (room.roomCamera != null)
            {
                // 设置摄像头为固定位置模式
                SetupFixedCamera(room.roomCamera, room.worldPosition);
                
                // 设置优先级：起始房间高优先级，其他房间低优先级
                bool isStartRoom = (room.type == RoomType.Start);
                room.roomCamera.Priority = isStartRoom ? 10 : 0;
                
                // 如果是起始房间，确保摄像头立即激活
                if (isStartRoom)
                {
                    // Debug.Log($"设置起始房间摄像头: 房间{room.roomID} 位置{room.worldPosition}");
                }
            }
            else
            {
                Debug.LogError($"房间 {room.roomID} 没有找到摄像头！请确保房间预制体包含CinemachineVirtualCamera组件");
            }
        }
        
        // 确保起始房间摄像头正确激活
        if (startRoom != null && startRoom.roomCamera != null)
        {
            // 强制激活起始房间摄像头
            ForceActivateCamera(startRoom.roomCamera);
            Debug.Log($"起始房间摄像头已激活: 房间{startRoom.roomID}");
        }
    }

    /// <summary>
    /// 设置固定摄像头
    /// </summary>
    /// <param name="camera"> 摄像头 </param>
    /// <param name="roomPosition"> 房间位置 </param>
    private void SetupFixedCamera(CinemachineVirtualCamera camera, Vector3 roomPosition)
    {
        // 设置摄像头位置为房间中心
        camera.transform.position = roomPosition + Vector3.back * 10f;
        
        // 移除Follow和LookAt，使摄像头不跟随任何目标
        camera.Follow = null;
        camera.LookAt = null;
        
        // 获取Body组件并设置为固定位置
        var body = camera.GetCinemachineComponent<CinemachineFramingTransposer>();
        if (body != null)
        {
            // 设置为固定位置模式
            body.m_XDamping = 0f;
            body.m_YDamping = 0f;
            body.m_ZDamping = 0f;
            
            // 设置固定的跟踪偏移
            body.m_TrackedObjectOffset = Vector3.zero;
        }
        
        // 确保摄像头使用正交投影（2D游戏）
        camera.m_Lens.Orthographic = true;
        
        // 设置合适的视野大小
        camera.m_Lens.OrthographicSize = 8f;
        
        // Debug.Log($"设置固定摄像头: 位置{roomPosition}");
    }

    // 新增：强制激活摄像头
    private void ForceActivateCamera(CinemachineVirtualCamera camera)
    {
        // 确保摄像头优先级最高
        camera.Priority = 10;
        
        // 立即更新摄像头状态
        var brain = Camera.main?.GetComponent<CinemachineBrain>();
        if (brain != null)
        {
            brain.enabled = false;
            brain.enabled = true;
        }
    }
    
    // 辅助方法
    private Vector3 GridToWorldPosition(Vector2Int gridPos)
    {
        return new Vector3(gridPos.x * roomSpacing, gridPos.y * roomSpacing, 0);
    }
    
    private Vector2Int GetGridOffset(DoorDirection direction)
    {
        switch (direction)
        {
            case DoorDirection.Up: return Vector2Int.up;
            case DoorDirection.Down: return Vector2Int.down;
            case DoorDirection.Left: return Vector2Int.left;
            case DoorDirection.Right: return Vector2Int.right;
            default: return Vector2Int.zero;
        }
    }
    
    private DoorDirection GetDoorDirectionFromOffset(Vector2Int offset)
    {
        if (offset.y > 0) return DoorDirection.Up;
        if (offset.y < 0) return DoorDirection.Down;
        if (offset.x < 0) return DoorDirection.Left;
        return DoorDirection.Right;
    }
    
    private DoorDirection GetOppositeDoorDirection(DoorDirection direction)
    {
        switch (direction)
        {
            case DoorDirection.Up: return DoorDirection.Down;
            case DoorDirection.Down: return DoorDirection.Up;
            case DoorDirection.Left: return DoorDirection.Right;
            case DoorDirection.Right: return DoorDirection.Left;
            default: return DoorDirection.Up;
        }
    }
    
    private void ClearDungeon()
    {
        // 清理现有房间
        foreach (var room in rooms.Values)
        {
            if (room.roomInstance != null)
            {
                DestroyImmediate(room.roomInstance);
            }
        }
        
        // 清理门触发器
        ClearDoorTriggers();
        
        // 清理地牢父物体
        if (dungeonParent != null)
        {
            DestroyImmediate(dungeonParent.gameObject);
            dungeonParent = null;
        }
        
        rooms.Clear();
        connections.Clear();
    }
    
    // 公共方法
    public DungeonRoom GetRoom(int roomID)
    {
        return rooms.ContainsKey(roomID) ? rooms[roomID] : null;
    }
    
    public void SwitchToRoom(int roomID, Camera playerCamera)
    {
        // Ignore calls from non-local players
        if (playerCamera == null) return;

        DungeonRoom targetRoom = GetRoom(roomID);
        if (targetRoom == null) return;
        
        // Deactivate all virtual cameras first to avoid conflicts
        foreach (var room in rooms.Values)
        {
            var vcam = room.GetRoomCamera();
            if (vcam != null)
            {
                vcam.Priority = 0;
            }
        }
        
        // Activate the target room's camera
        var targetVcam = targetRoom.GetRoomCamera();
        if (targetVcam != null)
        {
            targetVcam.Priority = 10;

            // Force the specific player's brain to update
            var brain = playerCamera.GetComponent<Cinemachine.CinemachineBrain>();
            if (brain != null)
            {
                brain.enabled = false;
                brain.enabled = true;
            }
        }
    }

    // 新增：重置摄像头到固定位置
    private void ResetCameraToFixedPosition(CinemachineVirtualCamera camera, Vector3 roomPosition)
    {
        camera.transform.position = roomPosition + Vector3.back * 10f;
        
        // 确保摄像头不跟随任何目标
        camera.Follow = null;
        camera.LookAt = null;
    }
    
    // 调试可视化
    private void OnDrawGizmos()
    {
        if (rooms == null) return;
        
        foreach (var room in rooms.Values)
        {
            // 绘制房间区域
            Gizmos.color = GetRoomColor(room.type);
            Gizmos.DrawWireCube(room.worldPosition, new Vector3(roomSize.x, roomSize.y, 1));
            
            // 绘制房间ID
            #if UNITY_EDITOR
            UnityEditor.Handles.Label(room.worldPosition, room.roomID.ToString());
            #endif
        }
        
        // 绘制连接
        Gizmos.color = Color.yellow;
        foreach (var connection in connections.Values)
        {
            if (rooms.ContainsKey(connection.fromRoomID) && rooms.ContainsKey(connection.toRoomID))
            {
                Vector3 fromPos = rooms[connection.fromRoomID].worldPosition;
                Vector3 toPos = rooms[connection.toRoomID].worldPosition;
                Gizmos.DrawLine(fromPos, toPos);
            }
        }
    }
    
    private Color GetRoomColor(RoomType type)
    {
        switch (type)
        {
            case RoomType.Start: return Color.green;
            case RoomType.Boss: return Color.red;
            case RoomType.End: return Color.blue;
            case RoomType.Treasure: return Color.yellow;
            case RoomType.Shop: return Color.cyan;
            default: return Color.white;
        }
    }

    private bool ValidateRoomConnection(DungeonRoom room, DoorDirection direction)
    {
        if (room.doorConfig == null) return false;
        
        switch (direction)
        {
            case DoorDirection.Up: return room.doorConfig.hasUpDoor;
            case DoorDirection.Down: return room.doorConfig.hasDownDoor;
            case DoorDirection.Left: return room.doorConfig.hasLeftDoor;
            case DoorDirection.Right: return room.doorConfig.hasRightDoor;
            default: return false;
        }
    }

    // 新增：调试摄像头状态
    [ContextMenu("调试摄像头状态")]
    public void DebugCameraStatus()
    {
        Debug.Log("=== 摄像头状态调试 ===");
        
        foreach (var room in rooms.Values)
        {
            if (room.roomCamera != null)
            {
                Debug.Log($"房间 {room.roomID} ({room.type}): " +
                         $"摄像头优先级={room.roomCamera.Priority}, " +
                         $"位置={room.roomCamera.transform.position}, " +
                         $"Follow={room.roomCamera.Follow}, " +
                         $"LookAt={room.roomCamera.LookAt}");
            }
        }
        
        // 检查当前激活的摄像头
        var brain = Camera.main?.GetComponent<CinemachineBrain>();
        if (brain != null)
        {
            var activeCamera = brain.ActiveVirtualCamera;
            if (activeCamera != null)
            {
                Debug.Log($"当前激活的摄像头: {activeCamera.Name}");
            }
        }
        
        Debug.Log("=== 调试完成 ===");
    }

    // 新增：手动激活起始房间摄像头
    [ContextMenu("激活起始房间摄像头")]
    public void ActivateStartRoomCamera()
    {
        foreach (var room in rooms.Values)
        {
            if (room.type == RoomType.Start && room.roomCamera != null)
            {
                // 降低所有摄像头优先级
                // 移除这些行
                // foreach (var camera in roomCameras)
                // {
                //     if (camera != null) camera.Priority = 0;
                // }
                
                // 激活起始房间摄像头
                room.roomCamera.Priority = 10;
                Debug.Log($"手动激活起始房间摄像头: 房间{room.roomID}");
                break;
            }
        }
    }

    // 新增：测试传送功能
    [ContextMenu("测试房间传送")]
    public void TestRoomTeleportation()
    {
        Debug.Log("=== 测试房间传送 ===");
        
        // 找到玩家
        GameObject player = GameObject.FindGameObjectWithTag("Player");
        if (player == null)
        {
            Debug.LogError("找不到玩家！确保玩家有 'Player' 标签");
            return;
        }
        
        // 找到起始房间
        DungeonRoom startRoom = null;
        foreach (var room in rooms.Values)
        {
            if (room.type == RoomType.Start)
            {
                startRoom = room;
                break;
            }
        }
        
        if (startRoom == null)
        {
            Debug.LogError("找不到起始房间！");
            return;
        }
        
        // 找到第一个连接
        if (startRoom.connectionIDs.Count > 0)
        {
            int connectionID = startRoom.connectionIDs[0];
            if (connections.ContainsKey(connectionID))
            {
                RoomConnection connection = connections[connectionID];
                int targetRoomID = (connection.fromRoomID == startRoom.roomID) ? 
                                  connection.toRoomID : connection.fromRoomID;
                
                Debug.Log($"测试传送: 从房间{startRoom.roomID} 到房间{targetRoomID}");
                // 传入本地玩家的Camera
                SwitchToRoom(targetRoomID, player.GetComponent<Camera>());
            }
        }
        
        Debug.Log("=== 传送测试完成 ===");
    }

    // 新增：列出所有门触发器
    [ContextMenu("列出所有门触发器")]
    public void ListAllDoorTriggers()
    {
        Debug.Log("=== 所有门触发器 ===");
        
        GameObject[] triggers = GameObject.FindGameObjectsWithTag("DoorTrigger");
        Debug.Log($"找到 {triggers.Length} 个门触发器:");
        
        foreach (var trigger in triggers)
        {
            RoomTeleporter teleporter = trigger.GetComponent<RoomTeleporter>();
            if (teleporter != null)
            {
                Debug.Log($"触发器: {trigger.name} 位置: {trigger.transform.position}");
            }
        }
        
        Debug.Log("=== 门触发器列表完成 ===");
    }

    // 新增：调试传送点
    [ContextMenu("调试传送点")]
    public void DebugSpawnPoints()
    {
        Debug.Log("=== 传送点调试 ===");
        
        foreach (var room in rooms.Values)
        {
            Debug.Log($"房间 {room.roomID} ({room.type}):");
            
            if (room.doorConfig != null)
            {
                Debug.Log($"  上门传送点: {room.doorConfig.upDoorSpawn?.position ?? Vector3.zero}");
                Debug.Log($"  下门传送点: {room.doorConfig.downDoorSpawn?.position ?? Vector3.zero}");
                Debug.Log($"  左门传送点: {room.doorConfig.leftDoorSpawn?.position ?? Vector3.zero}");
                Debug.Log($"  右门传送点: {room.doorConfig.rightDoorSpawn?.position ?? Vector3.zero}");
            }
            else
            {
                Debug.LogError($"  房间 {room.roomID} 的 doorConfig 为空！");
            }
            
            // 检查连接
            foreach (int connectionID in room.connectionIDs)
            {
                if (connections.ContainsKey(connectionID))
                {
                    RoomConnection conn = connections[connectionID];
                    Debug.Log($"  连接 {connectionID}: 房间{conn.fromRoomID} -> 房间{conn.toRoomID}");
                }
            }
        }
        
        Debug.Log("=== 传送点调试完成 ===");
    }

    // 新增：测试玩家传送
    [ContextMenu("测试玩家传送到下一个房间")]
    public void TestPlayerTeleportation()
    {
        Debug.Log("=== 测试玩家传送 ===");
        
        // 找到玩家
        GameObject player = GameObject.FindGameObjectWithTag("Player");
        if (player == null)
        {
            Debug.LogError("找不到玩家！");
            return;
        }
        
        // 找到玩家当前所在的房间
        DungeonRoom currentRoom = FindRoomContainingPlayer(player);
        if (currentRoom == null)
        {
            Debug.LogError("找不到玩家所在的房间！");
            return;
        }
        
        Debug.Log($"玩家当前在房间 {currentRoom.roomID}");
        
        // 找到第一个连接
        if (currentRoom.connectionIDs.Count > 0)
        {
            int connectionID = currentRoom.connectionIDs[0];
            if (connections.ContainsKey(connectionID))
            {
                RoomConnection connection = connections[connectionID];
                int targetRoomID = (connection.fromRoomID == currentRoom.roomID) ? 
                                  connection.toRoomID : connection.fromRoomID;
                
                Debug.Log($"测试传送: 从房间{currentRoom.roomID} 到房间{targetRoomID}");
                
                // 手动执行传送
                StartCoroutine(ManualTeleportPlayer(player, targetRoomID));
            }
        }
        
        Debug.Log("=== 传送测试完成 ===");
    }

    // 查找玩家所在房间
    private DungeonRoom FindRoomContainingPlayer(GameObject player)
    {
        Vector3 playerPos = player.transform.position;
        
        foreach (var room in rooms.Values)
        {
            // 简单的距离检查
            float distance = Vector3.Distance(playerPos, room.worldPosition);
            if (distance < roomSpacing * 0.5f) // 在房间范围内
            {
                return room;
            }
        }
        
        return null;
    }

    /// <summary>
    /// 手动传送玩家
    /// </summary>
    private System.Collections.IEnumerator ManualTeleportPlayer(GameObject player, int targetRoomID)
    {
        DungeonRoom targetRoom = GetRoom(targetRoomID);
        if (targetRoom == null)
        {
            Debug.LogError($"目标房间 {targetRoomID} 不存在！");
            yield break;
        }
        
        // 使用房间中心作为传送点
        Vector3 targetPosition = targetRoom.worldPosition;
        
        Debug.Log($"手动传送玩家到房间 {targetRoomID} 位置 {targetPosition}");
        
        // 传送玩家
        player.transform.position = targetPosition;
        
        // 切换摄像头
        SwitchToRoom(targetRoomID, player.GetComponent<Camera>());
        
        yield return new WaitForSeconds(1f);
        
        Debug.Log("手动传送完成");
    }

    /// <summary>
    /// 强制更新摄像头
    /// </summary>
    private void ForceCameraUpdate()
    {
        var brain = Camera.main?.GetComponent<CinemachineBrain>();
        if (brain != null)
        {
            // 强制刷新摄像头状态
            brain.enabled = false;
            brain.enabled = true;
            
            // 等待一帧后再次确认
            StartCoroutine(ConfirmCameraSwitch());
        }
    }

    /// <summary>
    /// 确认摄像头切换
    /// </summary>
    private System.Collections.IEnumerator ConfirmCameraSwitch()
    {
        yield return null; // 等待一帧
        
        var brain = Camera.main?.GetComponent<CinemachineBrain>();
        if (brain != null && brain.ActiveVirtualCamera != null)
        {
            Debug.Log($"确认摄像头切换完成: {brain.ActiveVirtualCamera.Name}");
        }
        else
        {
            Debug.LogWarning("摄像头切换可能未成功完成");
        }
    }

    /// <summary>
    /// 清理门触发器
    /// </summary>
    private void ClearDoorTriggers()
    {
        GameObject[] triggers = GameObject.FindGameObjectsWithTag("DoorTrigger");
        foreach (var trigger in triggers)
        {
            if (trigger != null)
            {
                DestroyImmediate(trigger);
                Debug.Log($"清理门触发器: {trigger.name}");
            }
        }
    }

    /// <summary>
    /// 获取特定连接的门触发器
    /// </summary>
    public RoomTeleporter[] GetDoorTriggersForConnection(int connectionID)
    {
        List<RoomTeleporter> teleporters = new List<RoomTeleporter>();
        
        GameObject[] triggers = GameObject.FindGameObjectsWithTag("DoorTrigger");
        foreach (var trigger in triggers)
        {
            RoomTeleporter teleporter = trigger.GetComponent<RoomTeleporter>();
            if (teleporter != null)
            {
                // 这里需要添加方法来获取连接ID，或者通过名称判断
                if (trigger.name.Contains($"DoorTrigger_{connectionID}_"))
                {
                    teleporters.Add(teleporter);
                }
            }
        }
        
        return teleporters.ToArray();
    }

    /// <summary>
    /// 禁用特定房间的所有门触发器
    /// </summary>
    public void DisableRoomDoorTriggers(int roomID)
    {
        DungeonRoom room = GetRoom(roomID);
        if (room == null) return;
        
        foreach (int connectionID in room.connectionIDs)
        {
            RoomTeleporter[] teleporters = GetDoorTriggersForConnection(connectionID);
            foreach (var teleporter in teleporters)
            {
                teleporter.DisableThisTrigger();
            }
        }
    }

    /// <summary>
    /// 启用特定房间的所有门触发器
    /// </summary>
    public void EnableRoomDoorTriggers(int roomID)
    {
        DungeonRoom room = GetRoom(roomID);
        if (room == null) return;
        
        foreach (int connectionID in room.connectionIDs)
        {
            RoomTeleporter[] teleporters = GetDoorTriggersForConnection(connectionID);
            foreach (var teleporter in teleporters)
            {
                teleporter.EnableThisTrigger();
            }
        }
    }

    /// <summary>
    /// 调试门触发器状态
    /// </summary>
    [ContextMenu("调试门触发器状态")]
    public void DebugDoorTriggerStatus()
    {
        Debug.Log("=== 门触发器状态调试 ===");
        
        GameObject[] triggers = GameObject.FindGameObjectsWithTag("DoorTrigger");
        Debug.Log($"找到 {triggers.Length} 个门触发器:");
        
        foreach (var trigger in triggers)
        {
            Collider2D collider = trigger.GetComponent<Collider2D>();
            RoomTeleporter teleporter = trigger.GetComponent<RoomTeleporter>();
            
            Debug.Log($"触发器: {trigger.name}");
            Debug.Log($"  位置: {trigger.transform.position}");
            Debug.Log($"  碰撞体启用: {collider?.enabled}");
            Debug.Log($"  父物体: {trigger.transform.parent?.name}");
        }
        
        Debug.Log("=== 门触发器状态调试完成 ===");
    }

    /// <summary>
    /// 禁用所有门触发器
    /// </summary>
    [ContextMenu("禁用所有门触发器")]
    public void DisableAllDoorTriggers()
    {
        GameObject[] triggers = GameObject.FindGameObjectsWithTag("DoorTrigger");
        foreach (var trigger in triggers)
        {
            Collider2D collider = trigger.GetComponent<Collider2D>();
            if (collider != null)
            {
                collider.enabled = false;
                Debug.Log($"禁用门触发器: {trigger.name}");
            }
        }
    }

    /// <summary>
    /// 启用所有门触发器
    /// </summary>
    [ContextMenu("启用所有门触发器")]
    public void EnableAllDoorTriggers()
    {
        GameObject[] triggers = GameObject.FindGameObjectsWithTag("DoorTrigger");
        foreach (var trigger in triggers)
        {
            Collider2D collider = trigger.GetComponent<Collider2D>();
            if (collider != null)
            {
                collider.enabled = true;
                Debug.Log($"启用门触发器: {trigger.name}");
            }
        }
    }

    /// <summary>
    /// 调试房间摄像头
    /// </summary>
    [ContextMenu("调试房间摄像头")]
    public void DebugRoomCameras()
    {
        Debug.Log("=== 房间摄像头调试 ===");
        
        foreach (var room in rooms.Values)
        {
            CinemachineVirtualCamera camera = room.GetRoomCamera();
            
            if (camera != null)
            {
                Debug.Log($"房间 {room.roomID} ({room.type}): 摄像头={camera.name}, 优先级={camera.Priority}, 位置={camera.transform.position}");
            }
            else
            {
                Debug.LogError($"房间 {room.roomID} ({room.type}): 没有找到摄像头！");
            }
        }
        
        Debug.Log("=== 房间摄像头调试完成 ===");
    }

    /// <summary>
    /// 验证所有房间都有摄像头
    /// </summary>
    [ContextMenu("验证房间摄像头")]
    public void ValidateRoomCameras()
    {
        Debug.Log("=== 验证房间摄像头 ===");
        
        bool allValid = true;
        foreach (var room in rooms.Values)
        {
            CinemachineVirtualCamera camera = room.GetRoomCamera();
            if (camera == null)
            {
                Debug.LogError($"房间 {room.roomID} ({room.type}) 缺少摄像头！");
                allValid = false;
            }
        }
        
        if (allValid)
        {
            Debug.Log("所有房间都有摄像头");
        }
        else
        {
            Debug.LogError("部分房间缺少摄像头");
        }
        
        Debug.Log("=== 验证完成 ===");
    }
    
    /// <summary>
    /// 调试房间门配置生成
    /// </summary>
    [ContextMenu("调试房间门配置生成")]
    public void DebugRoomDoorGeneration()
    {
        Debug.Log("=== 房间门配置生成调试 ===");
        
        foreach (var room in rooms.Values)
        {
            Debug.Log($"房间 {room.roomID} ({room.type}):");
            Debug.Log($"  网格位置: {room.gridPosition}");
            Debug.Log($"  世界位置: {room.worldPosition}");
            Debug.Log($"  连接数量: {room.connectionIDs.Count}");
            
            if (room.doorConfigData != null)
            {
                int configID = room.doorConfigData.GetConfigurationID();
                Debug.Log($"  门配置ID: {configID}");
                Debug.Log($"  门配置: 上{room.doorConfigData.hasUpDoor} 下{room.doorConfigData.hasDownDoor} 左{room.doorConfigData.hasLeftDoor} 右{room.doorConfigData.hasRightDoor}");
            }
            else
            {
                Debug.LogWarning($"  门配置数据为空!");
            }
            
            // 显示连接信息
            foreach (int connectionID in room.connectionIDs)
            {
                if (connections.ContainsKey(connectionID))
                {
                    RoomConnection conn = connections[connectionID];
                    Debug.Log($"  连接 {connectionID}: 房间{conn.fromRoomID}({conn.fromDoor}) <-> 房间{conn.toRoomID}({conn.toDoor})");
                }
            }
            
            Debug.Log($"  实例预制体: {room.roomInstance?.name ?? "未实例化"}");
        }
        
        Debug.Log("=== 调试完成 ===");
    }
} 