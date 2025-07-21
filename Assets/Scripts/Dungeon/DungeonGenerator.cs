using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class DungeonGenerator : MonoBehaviour
{
    [Header("地牢设置")]
    public int dungeonWidth = 50;
    public int dungeonHeight = 50;
    public int roomCount = 10;
    public int roomSize = 8; // 统一房间大小
    
    [Header("房间类型")]
    public GameObject startRoomPrefab;
    public GameObject[] normalRoomPrefabs;
    public GameObject[] specialRoomPrefabs;
    public GameObject bossRoomPrefab;
    public GameObject endRoomPrefab;
    public GameObject hiddenRoomPrefab;
    
    [Header("墙壁和地板")]
    public GameObject wallPrefab;
    public GameObject floorPrefab;
    public GameObject doorPrefab;
    public GameObject hiddenDoorPrefab;
    
    [Header("门设置")]
    public GameObject doorNorthPrefab;
    public GameObject doorSouthPrefab;
    public GameObject doorEastPrefab;
    public GameObject doorWestPrefab;
    
    [Header("生成设置")]
    public int maxAttempts = 100;
    public float roomSpacing = 2f;
    public int hiddenRoomCount = 2; // 隐藏房间数量
    
    // 地牢数据
    private Room[,] dungeonGrid;
    private List<Room> generatedRooms = new List<Room>();
    private List<Room> hiddenRooms = new List<Room>();
    private Dictionary<Vector2Int, Door> doors = new Dictionary<Vector2Int, Door>();
    
    [System.Serializable]
    public class Room
    {
        public Vector2Int position;
        public Vector2Int size;
        public RoomType type;
        public bool isConnected = false;
        public bool isHidden = false;
        public bool isDiscovered = false;
        public List<Door> doors = new List<Door>();
        public List<Vector2Int> doorPositions = new List<Vector2Int>();
        
        public Room(Vector2Int pos, Vector2Int roomSize, RoomType roomType)
        {
            position = pos;
            size = roomSize;
            type = roomType;
        }
        
        public bool Intersects(Room other, int spacing = 0)
        {
            return position.x - spacing < other.position.x + other.size.x &&
                   position.x + size.x + spacing > other.position.x &&
                   position.y - spacing < other.position.y + other.size.y &&
                   position.y + size.y + spacing > other.position.y;
        }
        
        public Vector2Int GetCenter()
        {
            return position + size / 2;
        }
        
        public bool HasDoorAt(Vector2Int doorPos)
        {
            return doorPositions.Contains(doorPos);
        }
    }
    
    [System.Serializable]
    public class Door
    {
        public Vector2Int position;
        public DoorDirection direction;
        public DoorState state;
        public Room room1;
        public Room room2;
        public GameObject doorObject;
        
        public Door(Vector2Int pos, DoorDirection dir, Room r1, Room r2)
        {
            position = pos;
            direction = dir;
            room1 = r1;
            room2 = r2;
            state = DoorState.Closed;
        }
    }
    
    public enum RoomType
    {
        Start,
        Normal,
        Large,      // 大房间
        Small,      // 小房间
        Boss,
        End,
        Treasure,
        Shop,
        Hidden      // 隐藏房间
    }
    
    public enum DoorDirection
    {
        North,
        South,
        East,
        West
    }
    
    public enum DoorState
    {
        Open,
        Closed,
        Hidden,
        Locked
    }
    
    private void Start()
    {
        if (GameManager.Instance != null)
        {
            GameManager.Instance.dungeonGenerator = this;
        }
    }
    
    public void GenerateDungeon(int level)
    {
        // 清理现有地牢
        ClearDungeon();
        
        // 初始化地牢网格
        dungeonGrid = new Room[dungeonWidth, dungeonHeight];
        
        // 生成房间
        GenerateRooms(level);
        
        // 连接房间
        ConnectRooms();
        
        // 生成隐藏房间
        GenerateHiddenRooms();
        
        // 生成门
        GenerateDoors();
        
        // 放置房间内容
        PlaceRoomContents();
        
        // 生成墙壁和地板
        GenerateWallsAndFloors();
        
        // 放置玩家
        PlacePlayers();
        
        Debug.Log($"地牢生成完成，共生成 {generatedRooms.Count} 个房间，{hiddenRooms.Count} 个隐藏房间");
    }
    
    private void GenerateRooms(int level)
    {
        // 生成起始房间
        Room startRoom = new Room(
            new Vector2Int(dungeonWidth / 2, dungeonHeight / 2),
            new Vector2Int(roomSize, roomSize),
            RoomType.Start
        );
        
        generatedRooms.Add(startRoom);
        
        // 生成其他房间
        int attempts = 0;
        int roomsGenerated = 1;
        
        while (roomsGenerated < roomCount && attempts < maxAttempts)
        {
            attempts++;
            
            // 随机选择房间类型
            RoomType roomType = GetRandomRoomType(level);
            
            // 随机选择房间位置
            Vector2Int roomPos = new Vector2Int(
                Random.Range(1, dungeonWidth - roomSize - 1),
                Random.Range(1, dungeonHeight - roomSize - 1)
            );
            
            Room newRoom = new Room(roomPos, new Vector2Int(roomSize, roomSize), roomType);
            
            // 检查房间是否与其他房间重叠
            bool validPosition = true;
            foreach (var existingRoom in generatedRooms)
            {
                if (newRoom.Intersects(existingRoom, 2))
                {
                    validPosition = false;
                    break;
                }
            }
            
            if (validPosition)
            {
                generatedRooms.Add(newRoom);
                roomsGenerated++;
            }
        }
        
        // 设置特殊房间
        SetSpecialRooms(level);
    }
    
    private RoomType GetRandomRoomType(int level)
    {
        float random = Random.value;
        
        if (random < 0.6f) return RoomType.Normal;
        if (random < 0.75f) return RoomType.Small;
        if (random < 0.85f) return RoomType.Large;
        if (random < 0.90f) return RoomType.Treasure;
        return RoomType.Shop;
    }
    
    private void SetSpecialRooms(int level)
    {
        if (generatedRooms.Count < 3) return;
        
        // 设置Boss房间（最后一个房间）
        Room bossRoom = generatedRooms[generatedRooms.Count - 1];
        bossRoom.type = RoomType.Boss;
        
        // 设置终点房间（倒数第二个房间）
        if (generatedRooms.Count > 2)
        {
            Room endRoom = generatedRooms[generatedRooms.Count - 2];
            endRoom.type = RoomType.End;
        }
    }
    
    private void ConnectRooms()
    {
        // 使用最小生成树算法连接房间
        List<Room> connectedRooms = new List<Room>();
        List<Room> unconnectedRooms = new List<Room>(generatedRooms);
        
        // 从起始房间开始
        connectedRooms.Add(unconnectedRooms[0]);
        unconnectedRooms.RemoveAt(0);
        
        while (unconnectedRooms.Count > 0)
        {
            Room closestRoom = null;
            Room closestConnectedRoom = null;
            float closestDistance = float.MaxValue;
            
            // 找到最近的未连接房间
            foreach (var unconnected in unconnectedRooms)
            {
                foreach (var connected in connectedRooms)
                {
                    float distance = Vector2Int.Distance(
                        unconnected.GetCenter(),
                        connected.GetCenter()
                    );
                    
                    if (distance < closestDistance)
                    {
                        closestDistance = distance;
                        closestRoom = unconnected;
                        closestConnectedRoom = connected;
                    }
                }
            }
            
            if (closestRoom != null)
            {
                // 连接房间
                ConnectTwoRooms(closestConnectedRoom, closestRoom);
                connectedRooms.Add(closestRoom);
                unconnectedRooms.Remove(closestRoom);
            }
        }
    }
    
    private void ConnectTwoRooms(Room room1, Room room2)
    {
        Vector2Int center1 = room1.GetCenter();
        Vector2Int center2 = room2.GetCenter();
        
        // 确定连接方向
        if (Mathf.Abs(center1.x - center2.x) > Mathf.Abs(center1.y - center2.y))
        {
            // 水平连接
            if (center1.x < center2.x)
            {
                // room1在左边，room2在右边
                CreateDoor(room1, room2, DoorDirection.East, DoorDirection.West);
            }
            else
            {
                // room2在左边，room1在右边
                CreateDoor(room2, room1, DoorDirection.East, DoorDirection.West);
            }
        }
        else
        {
            // 垂直连接
            if (center1.y < center2.y)
            {
                // room1在下边，room2在上边
                CreateDoor(room1, room2, DoorDirection.North, DoorDirection.South);
            }
            else
            {
                // room2在下边，room1在上边
                CreateDoor(room2, room1, DoorDirection.North, DoorDirection.South);
            }
        }
    }
    
    private void CreateDoor(Room room1, Room room2, DoorDirection dir1, DoorDirection dir2)
    {
        Vector2Int doorPos = CalculateDoorPosition(room1, dir1);
        
        Door door = new Door(doorPos, dir1, room1, room2);
        doors[doorPos] = door;
        
        room1.doors.Add(door);
        room1.doorPositions.Add(doorPos);
        room2.doors.Add(door);
        room2.doorPositions.Add(doorPos);
    }
    
    private Vector2Int CalculateDoorPosition(Room room, DoorDirection direction)
    {
        Vector2Int center = room.GetCenter();
        
        switch (direction)
        {
            case DoorDirection.North:
                return new Vector2Int(center.x, room.position.y + room.size.y);
            case DoorDirection.South:
                return new Vector2Int(center.x, room.position.y);
            case DoorDirection.East:
                return new Vector2Int(room.position.x + room.size.x, center.y);
            case DoorDirection.West:
                return new Vector2Int(room.position.x, center.y);
            default:
                return center;
        }
    }
    
    private void GenerateHiddenRooms()
    {
        for (int i = 0; i < hiddenRoomCount; i++)
        {
            // 随机选择一个已生成的房间作为隐藏房间的入口
            Room entranceRoom = generatedRooms[Random.Range(0, generatedRooms.Count)];
            
            // 在入口房间附近生成隐藏房间
            Vector2Int hiddenRoomPos = FindHiddenRoomPosition(entranceRoom);
            
            if (hiddenRoomPos != Vector2Int.zero)
            {
                Room hiddenRoom = new Room(hiddenRoomPos, new Vector2Int(roomSize, roomSize), RoomType.Hidden);
                hiddenRoom.isHidden = true;
                hiddenRoom.isDiscovered = false;
                
                hiddenRooms.Add(hiddenRoom);
                
                // 创建隐藏门连接
                CreateHiddenDoor(entranceRoom, hiddenRoom);
            }
        }
    }
    
    private Vector2Int FindHiddenRoomPosition(Room entranceRoom)
    {
        // 在入口房间周围寻找合适的位置
        for (int attempt = 0; attempt < 20; attempt++)
        {
            Vector2Int offset = new Vector2Int(
                Random.Range(-roomSize - 2, roomSize + 2),
                Random.Range(-roomSize - 2, roomSize + 2)
            );
            
            Vector2Int hiddenPos = entranceRoom.position + offset;
            
            // 检查位置是否有效
            if (hiddenPos.x >= 0 && hiddenPos.x + roomSize < dungeonWidth &&
                hiddenPos.y >= 0 && hiddenPos.y + roomSize < dungeonHeight)
            {
                Room testRoom = new Room(hiddenPos, new Vector2Int(roomSize, roomSize), RoomType.Hidden);
                
                bool validPosition = true;
                foreach (var room in generatedRooms)
                {
                    if (testRoom.Intersects(room, 2))
                    {
                        validPosition = false;
                        break;
                    }
                }
                
                if (validPosition)
                {
                    return hiddenPos;
                }
            }
        }
        
        return Vector2Int.zero;
    }
    
    private void CreateHiddenDoor(Room entranceRoom, Room hiddenRoom)
    {
        // 创建隐藏门
        Vector2Int doorPos = CalculateDoorPosition(entranceRoom, DoorDirection.North);
        Door hiddenDoor = new Door(doorPos, DoorDirection.North, entranceRoom, hiddenRoom);
        hiddenDoor.state = DoorState.Hidden;
        
        doors[doorPos] = hiddenDoor;
        entranceRoom.doors.Add(hiddenDoor);
        entranceRoom.doorPositions.Add(doorPos);
        hiddenRoom.doors.Add(hiddenDoor);
        hiddenRoom.doorPositions.Add(doorPos);
    }
    
    private void GenerateDoors()
    {
        foreach (var door in doors.Values)
        {
            GameObject doorPrefab = GetDoorPrefab(door.direction);
            if (doorPrefab != null)
            {
                Vector3 doorPosition = new Vector3(door.position.x, door.position.y, 0);
                GameObject doorObject = Instantiate(doorPrefab, doorPosition, Quaternion.identity);
                door.doorObject = doorObject;
                
                // 设置门的状态
                SetDoorState(door, door.state);
            }
        }
    }
    
    private GameObject GetDoorPrefab(DoorDirection direction)
    {
        switch (direction)
        {
            case DoorDirection.North: return doorNorthPrefab;
            case DoorDirection.South: return doorSouthPrefab;
            case DoorDirection.East: return doorEastPrefab;
            case DoorDirection.West: return doorWestPrefab;
            default: return doorPrefab;
        }
    }
    
    public void SetDoorState(Door door, DoorState state)
    {
        door.state = state;
        
        if (door.doorObject != null)
        {
            switch (state)
            {
                case DoorState.Open:
                    door.doorObject.SetActive(false); // 隐藏门，表示开启
                    break;
                case DoorState.Closed:
                    door.doorObject.SetActive(true);
                    // 可以添加关闭的视觉效果
                    break;
                case DoorState.Hidden:
                    door.doorObject.SetActive(false);
                    // 可以添加隐藏的视觉效果
                    break;
                case DoorState.Locked:
                    door.doorObject.SetActive(true);
                    // 可以添加锁定的视觉效果
                    break;
            }
        }
    }
    
    public void DiscoverHiddenRoom(Room hiddenRoom)
    {
        if (hiddenRoom.isHidden && !hiddenRoom.isDiscovered)
        {
            hiddenRoom.isDiscovered = true;
            
            // 显示隐藏房间的门
            foreach (var door in hiddenRoom.doors)
            {
                if (door.state == DoorState.Hidden)
                {
                    SetDoorState(door, DoorState.Closed);
                }
            }
            
            Debug.Log("发现隐藏房间！");
        }
    }
    
    private void PlaceRoomContents()
    {
        // 放置普通房间内容
        foreach (var room in generatedRooms)
        {
            if (!room.isHidden)
            {
                PlaceRoomContent(room);
            }
        }
        
        // 放置隐藏房间内容
        foreach (var room in hiddenRooms)
        {
            PlaceHiddenRoomContent(room);
        }
    }
    
    private void PlaceRoomContent(Room room)
    {
        Vector3 roomCenter = new Vector3(room.position.x + room.size.x / 2f, room.position.y + room.size.y / 2f, 0);
        
        switch (room.type)
        {
            case RoomType.Start:
                if (startRoomPrefab != null)
                    Instantiate(startRoomPrefab, roomCenter, Quaternion.identity);
                break;
            case RoomType.Boss:
                if (bossRoomPrefab != null)
                    Instantiate(bossRoomPrefab, roomCenter, Quaternion.identity);
                PlaceBossContent(room);
                break;
            case RoomType.End:
                if (endRoomPrefab != null)
                    Instantiate(endRoomPrefab, roomCenter, Quaternion.identity);
                break;
            case RoomType.Treasure:
                PlaceTreasureContent(room);
                break;
            case RoomType.Shop:
                PlaceShopContent(room);
                break;
            default:
                PlaceNormalContent(room);
                break;
        }
    }
    
    private void PlaceNormalContent(Room room)
    {
        Vector3 roomCenter = new Vector3(room.position.x + room.size.x / 2f, room.position.y + room.size.y / 2f, 0);
        
        // 根据房间类型放置不同数量的敌人
        int enemyCount = room.type == RoomType.Large ? Random.Range(3, 6) : 
                        room.type == RoomType.Small ? Random.Range(1, 2) : 
                        Random.Range(1, 4);
        
        for (int i = 0; i < enemyCount; i++)
        {
            Vector3 enemyPos = roomCenter + new Vector3(
                Random.Range(-room.size.x / 2f + 1, room.size.x / 2f - 1),
                Random.Range(-room.size.y / 2f + 1, room.size.y / 2f - 1),
                0
            );
            
            // 这里可以实例化敌人预制体
            // Instantiate(enemyPrefab, enemyPos, Quaternion.identity);
        }
        
        // 随机放置道具
        if (Random.value < 0.3f)
        {
            Vector3 powerUpPos = roomCenter + new Vector3(
                Random.Range(-room.size.x / 3f, room.size.x / 3f),
                Random.Range(-room.size.y / 3f, room.size.y / 3f),
                0
            );
            
            // 这里可以实例化道具预制体
            // Instantiate(powerUpPrefab, powerUpPos, Quaternion.identity);
        }
    }
    
    private void PlaceBossContent(Room room)
    {
        Vector3 roomCenter = new Vector3(room.position.x + room.size.x / 2f, room.position.y + room.size.y / 2f, 0);
        
        // 放置Boss
        // Instantiate(bossPrefab, roomCenter, Quaternion.identity);
    }
    
    private void PlaceTreasureContent(Room room)
    {
        Vector3 roomCenter = new Vector3(room.position.x + room.size.x / 2f, room.position.y + room.size.y / 2f, 0);
        
        // 放置宝箱和道具
        // Instantiate(treasureChestPrefab, roomCenter, Quaternion.identity);
    }
    
    private void PlaceShopContent(Room room)
    {
        Vector3 roomCenter = new Vector3(room.position.x + room.size.x / 2f, room.position.y + room.size.y / 2f, 0);
        
        // 放置商店NPC和商品
        // Instantiate(shopKeeperPrefab, roomCenter, Quaternion.identity);
    }
    
    private void PlaceHiddenRoomContent(Room room)
    {
        Vector3 roomCenter = new Vector3(room.position.x + room.size.x / 2f, room.position.y + room.size.y / 2f, 0);
        
        if (hiddenRoomPrefab != null)
            Instantiate(hiddenRoomPrefab, roomCenter, Quaternion.identity);
        
        // 隐藏房间通常包含特殊奖励
        // Instantiate(specialRewardPrefab, roomCenter, Quaternion.identity);
    }
    
    private void GenerateWallsAndFloors()
    {
        // 为每个房间生成墙壁和地板
        foreach (var room in generatedRooms)
        {
            GenerateRoomWallsAndFloor(room);
        }
        
        foreach (var room in hiddenRooms)
        {
            GenerateRoomWallsAndFloor(room);
        }
    }
    
    private void GenerateRoomWallsAndFloor(Room room)
    {
        // 生成地板
        for (int x = room.position.x; x < room.position.x + room.size.x; x++)
        {
            for (int y = room.position.y; y < room.position.y + room.size.y; y++)
            {
                Vector3 floorPos = new Vector3(x, y, 0);
                if (floorPrefab != null)
                {
                    Instantiate(floorPrefab, floorPos, Quaternion.identity);
                }
            }
        }
        
        // 生成墙壁（房间边界）
        // 这里可以添加墙壁生成逻辑
    }
    
    private void PlacePlayers()
    {
        // 在起始房间放置玩家
        if (generatedRooms.Count > 0)
        {
            Room startRoom = generatedRooms[0];
            Vector3 playerSpawnPos = new Vector3(
                startRoom.position.x + startRoom.size.x / 2f,
                startRoom.position.y + startRoom.size.y / 2f,
                0
            );
            
            // 这里可以实例化玩家预制体
            // Instantiate(playerPrefab, playerSpawnPos, Quaternion.identity);
        }
    }
    
    private void ClearDungeon()
    {
        // 清理现有的地牢对象
        GameObject[] dungeonObjects = GameObject.FindGameObjectsWithTag("Dungeon");
        foreach (var obj in dungeonObjects)
        {
            DestroyImmediate(obj);
        }
        
        generatedRooms.Clear();
        hiddenRooms.Clear();
        doors.Clear();
    }
    
    // 公共方法：动态调整地图
    public void AddNewRoom(Vector2Int position, RoomType type)
    {
        Room newRoom = new Room(position, new Vector2Int(roomSize, roomSize), type);
        generatedRooms.Add(newRoom);
        
        // 连接到最近的房间
        Room nearestRoom = FindNearestRoom(newRoom);
        if (nearestRoom != null)
        {
            ConnectTwoRooms(nearestRoom, newRoom);
        }
        
        // 生成房间内容
        PlaceRoomContent(newRoom);
        GenerateRoomWallsAndFloor(newRoom);
    }
    
    private Room FindNearestRoom(Room targetRoom)
    {
        Room nearestRoom = null;
        float nearestDistance = float.MaxValue;
        
        foreach (var room in generatedRooms)
        {
            if (room == targetRoom) continue;
            
            float distance = Vector2Int.Distance(targetRoom.GetCenter(), room.GetCenter());
            if (distance < nearestDistance)
            {
                nearestDistance = distance;
                nearestRoom = room;
            }
        }
        
        return nearestRoom;
    }
    
    // 调试方法：在Scene视图中显示地牢布局
    private void OnDrawGizmos()
    {
        if (generatedRooms == null) return;
        
        // 绘制普通房间
        foreach (var room in generatedRooms)
        {
            Color roomColor = GetRoomColor(room.type);
            Gizmos.color = roomColor;
            Vector3 roomCenter = new Vector3(room.position.x + room.size.x / 2f, room.position.y + room.size.y / 2f, 0);
            Gizmos.DrawWireCube(roomCenter, new Vector3(room.size.x, room.size.y, 1));
        }
        
        // 绘制隐藏房间
        foreach (var room in hiddenRooms)
        {
            Gizmos.color = Color.magenta;
            Vector3 roomCenter = new Vector3(room.position.x + room.size.x / 2f, room.position.y + room.size.y / 2f, 0);
            Gizmos.DrawWireCube(roomCenter, new Vector3(room.size.x, room.size.y, 1));
        }
        
        // 绘制门
        Gizmos.color = Color.yellow;
        foreach (var door in doors.Values)
        {
            Vector3 doorPos = new Vector3(door.position.x, door.position.y, 0);
            Gizmos.DrawSphere(doorPos, 0.2f);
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
            case RoomType.Large: return Color.gray;
            case RoomType.Small: return Color.white;
            default: return Color.white;
        }
    }
} 