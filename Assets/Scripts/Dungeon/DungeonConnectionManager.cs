using UnityEngine;
using System.Collections.Generic;

/// <summary>
/// 地牢连接管理器
/// 用于管理地牢中的连接和传送点
/// </summary>
public class DungeonConnectionManager
{
    /// <summary>
    /// 连接数据
    /// 用于存储连接的传送点
    /// </summary>
    public class ConnectionData
    {
        public Transform fromSpawnPoint;
        public Transform toSpawnPoint;
        
        public ConnectionData(Transform from, Transform to)
        {
            fromSpawnPoint = from;
            toSpawnPoint = to;
        }
    }
    
    private Dictionary<int, ConnectionData> connectionData = new Dictionary<int, ConnectionData>();
    
    /// <summary>
    /// 设置连接
    /// 用于设置地牢中的连接和传送点
    /// </summary>
    public void SetupConnections(Dictionary<int, DungeonLayoutGenerator.DungeonRoom> rooms,
                                Dictionary<int, DungeonLayoutGenerator.RoomConnection> connections,
                                DungeonGenerator dungeonGenerator)
    {
        connectionData.Clear();
        
        foreach (var connection in connections.Values)
        {
            DungeonLayoutGenerator.DungeonRoom fromRoom = rooms[connection.fromRoomID];
            DungeonLayoutGenerator.DungeonRoom toRoom = rooms[connection.toRoomID];
            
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
            Transform fromSpawnPoint = GetDoorSpawnPoint(fromRoom, connection.fromDoor);
            Transform toSpawnPoint = GetDoorSpawnPoint(toRoom, connection.toDoor);
            
            if (fromSpawnPoint == null || toSpawnPoint == null)
            {
                Debug.LogError($"连接 {connection.connectionID} 缺少传送点");
                continue;
            }
            
            connectionData.Add(connection.connectionID, new ConnectionData(fromSpawnPoint, toSpawnPoint));
            
            // 创建传送触发器
            CreateDoorTrigger(connection, fromSpawnPoint, true, dungeonGenerator);//isFromRoom  
            CreateDoorTrigger(connection, toSpawnPoint, false, dungeonGenerator);
        }
    }
    
    private bool ValidateRoomConnection(DungeonLayoutGenerator.DungeonRoom room, DungeonLayoutGenerator.DoorDirection direction)
    {
        if (room.roomInstance == null) return false;
        
        RoomDoorConfiguration doorConfig = room.roomInstance.GetComponent<RoomDoorConfiguration>();
        if (doorConfig == null) return false;
        
        switch (direction)
        {
            case DungeonLayoutGenerator.DoorDirection.Up: return doorConfig.hasUpDoor;
            case DungeonLayoutGenerator.DoorDirection.Down: return doorConfig.hasDownDoor;
            case DungeonLayoutGenerator.DoorDirection.Left: return doorConfig.hasLeftDoor;
            case DungeonLayoutGenerator.DoorDirection.Right: return doorConfig.hasRightDoor;
            default: return false;
        }
    }
    
    /// <summary>
    /// 获取传送点
    /// 用于获取地牢中的传送点
    /// </summary>
    /// <returns>传送点</returns>
    private Transform GetDoorSpawnPoint(DungeonLayoutGenerator.DungeonRoom room, DungeonLayoutGenerator.DoorDirection direction)
    {
        if (room.roomInstance == null) return null;
        
        RoomDoorConfiguration doorConfig = room.roomInstance.GetComponent<RoomDoorConfiguration>();
        if (doorConfig == null) return null;
        
        Transform spawnPoint = null;

        // 传送点位置向房间内部偏移，避免玩家卡在门的碰撞器里
        float offsetTowardsRoom = 1.5f; // 向房间内部偏移的距离
        switch (direction)
        {
            case DungeonLayoutGenerator.DoorDirection.Up: 
                spawnPoint = doorConfig.upDoorSpawn;
                // 上门的传送点向下偏移（进入房间内部）
                spawnPoint.position += Vector3.down * offsetTowardsRoom;
                break;
            case DungeonLayoutGenerator.DoorDirection.Down: 
                spawnPoint = doorConfig.downDoorSpawn;
                // 下门的传送点向上偏移（进入房间内部）
                spawnPoint.position += Vector3.up * offsetTowardsRoom;
                break;
            case DungeonLayoutGenerator.DoorDirection.Left: 
                spawnPoint = doorConfig.leftDoorSpawn;
                // 左门的传送点向右偏移（进入房间内部）
                //spawnPoint.position += Vector3.right * offsetTowardsRoom;
                break;
            case DungeonLayoutGenerator.DoorDirection.Right: 
                spawnPoint = doorConfig.rightDoorSpawn;
                // 右门的传送点向左偏移（进入房间内部）
                // spawnPoint.position += Vector3.left * offsetTowardsRoom;
                break;
            default: 
                spawnPoint = doorConfig.roomCenter;
                break;
        }
        
        if (spawnPoint == null)
        {
            Debug.LogError($"房间 {room.roomID} 在 {direction} 方向缺少传送点！");
            spawnPoint = CreateDefaultSpawnPoint(room, direction);
        }
        
        return spawnPoint;
    }
    
    private Transform CreateDefaultSpawnPoint(DungeonLayoutGenerator.DungeonRoom room, DungeonLayoutGenerator.DoorDirection direction)
    {
        if (room.roomInstance == null) return null;
        
        Vector3 localPosition = Vector3.zero;
        string spawnName = "";
        
        switch (direction)
        {
            case DungeonLayoutGenerator.DoorDirection.Up:
                localPosition = Vector3.up * 6f;
                spawnName = "UpSpawn";
                break;
            case DungeonLayoutGenerator.DoorDirection.Down:
                localPosition = Vector3.down * 6f;
                spawnName = "DownSpawn";
                break;
            case DungeonLayoutGenerator.DoorDirection.Left:
                localPosition = Vector3.left * 13f;
                spawnName = "LeftSpawn";
                break;
            case DungeonLayoutGenerator.DoorDirection.Right:
                localPosition = Vector3.right * 13f;
                spawnName = "RightSpawn";
                break;
        }
        
        GameObject spawnObj = new GameObject(spawnName);
        spawnObj.transform.SetParent(room.roomInstance.transform);
        spawnObj.transform.localPosition = localPosition;
        
        Debug.Log($"创建默认传送点: {spawnName} 在房间 {room.roomID}");
        return spawnObj.transform;
    }

    /// <summary>
    /// 创建门触发器
    /// 用于在指定的传送点位置创建一个门触发器，该触发器与给定的连接相关联，并根据是否为起始房间设置相应的传送逻辑。
    /// </summary>
    /// <param name="connection">房间之间的连接信息</param>
    /// <param name="spawnPoint">触发器将被创建的tramsform</param>
    /// <param name="isFromRoom">指示此触发器是否位于连接的起始房间</param>
    /// <param name="dungeonGenerator">地牢生成器实例，用于初始化传送逻辑</param>
    private void CreateDoorTrigger(DungeonLayoutGenerator.RoomConnection connection, Transform spawnPoint,
        bool isFromRoom, DungeonGenerator dungeonGenerator)
    {
        if (spawnPoint == null) return;
        
        GameObject triggerObj = new GameObject($"DoorTrigger_{connection.connectionID}_{(isFromRoom ? "From" : "To")}");
        triggerObj.transform.position = spawnPoint.position;
        triggerObj.transform.SetParent(spawnPoint);
        
        BoxCollider2D trigger = triggerObj.AddComponent<BoxCollider2D>();
        trigger.isTrigger = true;
        trigger.size = Vector2.one * 2f;
        
        // 创建适配的连接数据给RoomTeleporter使用
        var legacyConnection = CreateLegacyConnection(connection, spawnPoint, isFromRoom);
        
        RoomTeleporter teleporter = triggerObj.AddComponent<RoomTeleporter>();
        teleporter.Initialize(legacyConnection, isFromRoom, dungeonGenerator);
        
        triggerObj.tag = "DoorTrigger";
    }

    // 创建传送点
    private DungeonGenerator.RoomConnection CreateLegacyConnection(DungeonLayoutGenerator.RoomConnection connection, Transform spawnPoint, bool isFromRoom)
    {
        // 创建一个DungeonGenerator.RoomConnection对象
        var legacyConnection = new DungeonGenerator.RoomConnection(
            connection.connectionID,
            connection.fromRoomID,
            connection.toRoomID,
            connection.fromDoor,
            connection.toDoor
        );
        
        // 设置传送点
        if (isFromRoom)
        {
            // 如果是从房间传送点，则设置fromSpawnPoint为传入的spawnPoint
            // toSpawnPoint为connectionData中对应connectionID的toSpawnPoint
            legacyConnection.fromSpawnPoint = spawnPoint;
            legacyConnection.toSpawnPoint = connectionData[connection.connectionID].toSpawnPoint;
        }
        else
        {
            // 如果是到房间传送点，则设置fromSpawnPoint为connectionData中对应connectionID的fromSpawnPoint，toSpawnPoint为传入的spawnPoint
            legacyConnection.fromSpawnPoint = connectionData[connection.connectionID].fromSpawnPoint;
            legacyConnection.toSpawnPoint = spawnPoint;
        }
        
        return legacyConnection;
    }
    
    public void ClearDoorTriggers()
    {
        GameObject[] triggers = GameObject.FindGameObjectsWithTag("DoorTrigger");
        foreach (var trigger in triggers)
        {
            if (trigger != null)
            {
                Object.DestroyImmediate(trigger);
            }
        }
    }
    
    public void EnableRoomDoorTriggers(int roomID, Dictionary<int, DungeonLayoutGenerator.DungeonRoom> rooms)
    {
        DungeonLayoutGenerator.DungeonRoom room = rooms.ContainsKey(roomID) ? rooms[roomID] : null;
        if (room == null) return;
        
        foreach (int connectionID in room.connectionIDs)
        {
            SetDoorTriggersState(connectionID, true);
        }
    }
    
    public void DisableRoomDoorTriggers(int roomID, Dictionary<int, DungeonLayoutGenerator.DungeonRoom> rooms)
    {
        DungeonLayoutGenerator.DungeonRoom room = rooms.ContainsKey(roomID) ? rooms[roomID] : null;
        if (room == null) return;
        
        foreach (int connectionID in room.connectionIDs)
        {
            SetDoorTriggersState(connectionID, false);
        }
    }
    
    private void SetDoorTriggersState(int connectionID, bool enabled)
    {
        GameObject[] triggers = GameObject.FindGameObjectsWithTag("DoorTrigger");
        foreach (var trigger in triggers)
        {
            if (trigger.name.Contains($"DoorTrigger_{connectionID}_"))
            {
                Collider2D collider = trigger.GetComponent<Collider2D>();
                if (collider != null)
                {
                    collider.enabled = enabled;
                }
            }
        }
    }
} 