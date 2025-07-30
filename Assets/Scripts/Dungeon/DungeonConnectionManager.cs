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
            CreateDoorTrigger(connection, fromSpawnPoint, true, dungeonGenerator);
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
        switch (direction)
        {
            case DungeonLayoutGenerator.DoorDirection.Up: 
                spawnPoint = doorConfig.upDoorSpawn;
                break;
            case DungeonLayoutGenerator.DoorDirection.Down: 
                spawnPoint = doorConfig.downDoorSpawn;
                break;
            case DungeonLayoutGenerator.DoorDirection.Left: 
                spawnPoint = doorConfig.leftDoorSpawn;
                break;
            case DungeonLayoutGenerator.DoorDirection.Right: 
                spawnPoint = doorConfig.rightDoorSpawn;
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
    
    // 创建向后兼容的连接数据
    private DungeonGenerator.RoomConnection CreateLegacyConnection(DungeonLayoutGenerator.RoomConnection connection, Transform spawnPoint, bool isFromRoom)
    {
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
            legacyConnection.fromSpawnPoint = spawnPoint;
            legacyConnection.toSpawnPoint = connectionData[connection.connectionID].toSpawnPoint;
        }
        else
        {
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