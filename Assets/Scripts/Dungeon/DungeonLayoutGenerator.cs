using UnityEngine;
using System.Collections.Generic;

/// <summary>
/// 用于生成地牢布局的类，包含房间位置、连接及门配置等信息的生成逻辑。
/// </summary>
public class DungeonLayoutGenerator
{
    // 定义房间类
    public class DungeonRoom
    {
        public int roomID;
        public Vector2Int gridPosition;
        public Vector3 worldPosition;
        public RoomType type;
        public DoorConfigData doorConfigData;
        public GameObject roomInstance;
        // 连接ID列表
        public List<int> connectionIDs = new List<int>();
        
        /// <summary>
        /// 构造函数，用于初始化
        /// </summary>
        /// <param name="id">房间ID</param>
        /// <param name="gridPos">房间网格位置</param>
        /// <param name="worldPos">房间世界坐标/param>
        /// <param name="roomType">房间类型</param>
        public DungeonRoom(int id, Vector2Int gridPos, Vector3 worldPos, RoomType roomType)
        {
            roomID = id;
            gridPosition = gridPos;
            worldPosition = worldPos;
            type = roomType;
        }
    }
    
    /// <summary>
    ///  定义房间连接类
    /// </summary>
    public class RoomConnection
    {
        // 连接ID
        public int connectionID;
        // 起始房间ID
        public int fromRoomID;
        // 目标房间ID
        public int toRoomID;
        // 起始门方向
        public DoorDirection fromDoor;
        // 目标门方向
        public DoorDirection toDoor;
        
        //初始化
        public RoomConnection(int id, int fromRoom, int toRoom, DoorDirection fromDir, DoorDirection toDir)
        {
            connectionID = id;
            fromRoomID = fromRoom;
            toRoomID = toRoom;
            fromDoor = fromDir;
            toDoor = toDir;
        }
    }
    
    // 定义门配置数据类
    [System.Serializable]
    public class DoorConfigData
    {
        public bool hasUpDoor;
        // 是否有上门
        public bool hasDownDoor;
        // 是否有下门
        public bool hasLeftDoor;
        // 是否有左门
        public bool hasRightDoor;
        // 是否有右门

        /// <summary>
        /// 获取当前门配置的唯一标识ID。
        /// 该方法根据门的存在情况（上、下、左、右）计算一个整数ID，用于唯一标识不同的门配置。
        /// </summary>
        /// <returns>返回一个整数，表示基于门存在情况的独特配置ID。</returns>
        public int GetConfigurationID()
            // 获取配置ID
        {
            int id = 0;
            if (hasUpDoor) id |= 1;
            if (hasDownDoor) id |= 2;
            if (hasLeftDoor) id |= 4;
            if (hasRightDoor) id |= 8;
            return id;
        }
    }
    
    public enum RoomType
    {
    // 定义房间类型枚举
        Start, Normal, Boss, End, Treasure, Shop
    }
    
    public enum DoorDirection
    {
    // 定义门方向枚举
        Up, Down, Left, Right
    }
    
    // 配置参数
    private int roomCount;
    private float roomSpacing;
    private Dictionary<int, DungeonRoom> rooms = new Dictionary<int, DungeonRoom>();
    private Dictionary<int, RoomConnection> connections = new Dictionary<int, RoomConnection>();
    private int currentRoomID = 0;
    private int connectionIDCounter = 0;
    
    public Dictionary<int, DungeonRoom> Rooms => rooms;
    public Dictionary<int, RoomConnection> Connections => connections;
    
    public void Initialize(int roomCount, float roomSpacing)
    {
        this.roomCount = roomCount;
        this.roomSpacing = roomSpacing;
    }
    
    public void GenerateLayout()
    {
        rooms.Clear();
        connections.Clear();
    // 生成布局方法
        currentRoomID = 0;
        connectionIDCounter = 0;
        
        GenerateRoomPositions();
        DetermineRoomConnections();
        AssignDoorConfigurations();
    }
    
    private void GenerateRoomPositions()
    {
        HashSet<Vector2Int> occupiedPositions = new HashSet<Vector2Int>();
        
        // 生成起始房间
        // 生成房间位置方法
        Vector2Int startGridPos = Vector2Int.zero;
        Vector3 startWorldPos = GridToWorldPosition(startGridPos);
        
        DungeonRoom startRoom = new DungeonRoom(currentRoomID++, startGridPos, startWorldPos, RoomType.Start);
        rooms.Add(startRoom.roomID, startRoom);
        occupiedPositions.Add(startGridPos);
        
        // 生成其他房间
        GenerateConnectedRooms(occupiedPositions);
        
        // 设置特殊房间类型
        SetSpecialRoomTypes();
    }
    
    private void GenerateConnectedRooms(HashSet<Vector2Int> occupiedPositions)
    {
        DoorDirection[] directions = { DoorDirection.Up, DoorDirection.Right, DoorDirection.Down, DoorDirection.Left };
        
        for (int i = 1; i < roomCount; i++)
        {
            // 生成连接房间方法
            Vector2Int newGridPos = Vector2Int.zero;
            bool foundValidPosition = false;
            int maxAttempts = 20;
            
            for (int attempt = 0; attempt < maxAttempts; attempt++)
            {
                // 随机选择一个已存在的房间作为起点
                DungeonRoom baseRoom = rooms[Random.Range(0, rooms.Count)];
                
                // 随机选择一个方向
                DoorDirection direction = directions[Random.Range(0, directions.Length)];
                newGridPos = baseRoom.gridPosition + GetGridOffset(direction);
                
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
        }
    }
    
    private void SetSpecialRoomTypes()
    {
        if (rooms.Count < 3) return;
        
        // 设置Boss房间（倒数第二个）
        if (rooms.Count > 2)
        // 设置特殊房间类型方法
        {
            rooms[rooms.Count - 2].type = RoomType.Boss;
        }
        
        // 随机设置宝藏房间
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
        CreateMinimumSpanningTree();
    }
    
    private void CreateMinimumSpanningTree()
    // 确定房间连接方法
    {
        List<DungeonRoom> connectedRooms = new List<DungeonRoom>();
        List<DungeonRoom> unconnectedRooms = new List<DungeonRoom>(rooms.Values);
        
        if (unconnectedRooms.Count > 0)
    // 创建最小生成树方法
        {
            connectedRooms.Add(unconnectedRooms[0]);
            unconnectedRooms.RemoveAt(0);
        }
        
        while (unconnectedRooms.Count > 0)
        {
            DungeonRoom closestRoom = null;
            DungeonRoom closestConnectedRoom = null;
            float closestDistance = float.MaxValue;
            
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
                CreateDirectConnection(closestConnectedRoom, closestRoom);
                connectedRooms.Add(closestRoom);
                unconnectedRooms.Remove(closestRoom);
            }
        }
    }
    
    private void CreateDirectConnection(DungeonRoom room1, DungeonRoom room2)
    {
        Vector2Int direction = room2.gridPosition - room1.gridPosition;
        DoorDirection fromDir = GetDoorDirectionFromOffset(direction);
        DoorDirection toDir = GetOppositeDoorDirection(fromDir);
        
    // 创建直接连接方法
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
    }
    
    private void AssignDoorConfigurations()
    {
        foreach (var room in rooms.Values)
        {
            bool hasUp = false, hasDown = false, hasLeft = false, hasRight = false;
            
    // 分配门配置方法
            foreach (int connectionID in room.connectionIDs)
            {
                if (!connections.ContainsKey(connectionID)) continue;
                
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
            
            room.doorConfigData = new DoorConfigData
            {
                hasUpDoor = hasUp,
                hasDownDoor = hasDown,
                hasLeftDoor = hasLeft,
                hasRightDoor = hasRight
            };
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
} 