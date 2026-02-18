using UnityEngine;
using System.Collections.Generic;
using Unity.Cinemachine;

#if UNITY_EDITOR
/// <summary>
/// 地牢调试器
/// 用于调试地牢生成和连接
/// </summary>
public class DungeonDebugger
{
    private DungeonGenerator dungeonGenerator;
    private Dictionary<int, DungeonLayoutGenerator.DungeonRoom> rooms;
    private Dictionary<int, DungeonLayoutGenerator.RoomConnection> connections;
    
    public void Initialize(DungeonGenerator generator)
    {
        dungeonGenerator = generator;
    }
    
    public void SetData(Dictionary<int, DungeonLayoutGenerator.DungeonRoom> rooms, 
                       Dictionary<int, DungeonLayoutGenerator.RoomConnection> connections)
    {
        this.rooms = rooms;
        this.connections = connections;
    }
    
    
    public void DebugCameraStatus()
    {
        Debug.Log("=== 摄像头状态调试 ===");
        
        foreach (var room in rooms.Values)
        {
            var roomCamera = GetRoomCamera(room);
            if (roomCamera != null)
            {
                Debug.Log($"房间 {room.roomID} ({room.type}): " +
                         $"摄像头优先级={roomCamera.Priority}, " +
                         $"位置={roomCamera.transform.position}, " +
                         $"Follow={roomCamera.Follow}, " +
                         $"LookAt={roomCamera.LookAt}");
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
                    var conn = connections[connectionID];
                    Debug.Log($"  连接 {connectionID}: 房间{conn.fromRoomID}({conn.fromDoor}) <-> 房间{conn.toRoomID}({conn.toDoor})");
                }
            }
            
            Debug.Log($"  实例预制体: {room.roomInstance?.name ?? "未实例化"}");
        }
        
        Debug.Log("=== 调试完成 ===");
    }
    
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
    
    public void DebugSpawnPoints()
    {
        Debug.Log("=== 传送点调试 ===");
        
        foreach (var room in rooms.Values)
        {
            Debug.Log($"房间 {room.roomID} ({room.type}):");
            
            var doorConfig = GetRoomDoorConfig(room);
            if (doorConfig != null)
            {
                Debug.Log($"  上门传送点: {doorConfig.upDoorSpawn?.position ?? Vector3.zero}");
                Debug.Log($"  下门传送点: {doorConfig.downDoorSpawn?.position ?? Vector3.zero}");
                Debug.Log($"  左门传送点: {doorConfig.leftDoorSpawn?.position ?? Vector3.zero}");
                Debug.Log($"  右门传送点: {doorConfig.rightDoorSpawn?.position ?? Vector3.zero}");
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
                    var conn = connections[connectionID];
                    Debug.Log($"  连接 {connectionID}: 房间{conn.fromRoomID} -> 房间{conn.toRoomID}");
                }
            }
        }
        
        Debug.Log("=== 传送点调试完成 ===");
    }
    
    public void DebugDoorTriggerStatus()
    {
        Debug.Log("=== 门触发器状态调试 ===");
        
        GameObject[] triggers = GameObject.FindGameObjectsWithTag("DoorTrigger");
        Debug.Log($"找到 {triggers.Length} 个门触发器:");
        
        foreach (var trigger in triggers)
        {
            Collider2D collider = trigger.GetComponent<Collider2D>();
            RoomTeleporter teleporter = trigger.GetComponent<RoomTeleporter>();
            
            Debug.Log($"触发器: {trigger.name}"+ 
                        $"  位置: {trigger.transform.position}"+
                        $"  碰撞体启用: {collider?.enabled}"+
                        $"  父物体: {trigger.transform.parent?.name}");
        }
        
        Debug.Log("=== 门触发器状态调试完成 ===");
    }
    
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
        var currentRoom = FindRoomContainingPlayer(player);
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
                var connection = connections[connectionID];
                int targetRoomID = (connection.fromRoomID == currentRoom.roomID) ? 
                                  connection.toRoomID : connection.fromRoomID;
                
                Debug.Log($"测试传送: 从房间{currentRoom.roomID} 到房间{targetRoomID}");
                
                // 手动执行传送
                dungeonGenerator.StartCoroutine(ManualTeleportPlayer(player, targetRoomID));
            }
        }
        
        Debug.Log("=== 传送测试完成 ===");
    }
    
    private DungeonLayoutGenerator.DungeonRoom FindRoomContainingPlayer(GameObject player)
    {
        Vector3 playerPos = player.transform.position;
        
        foreach (var room in rooms.Values)
        {
            // 简单的距离检查
            float distance = Vector3.Distance(playerPos, room.worldPosition);
            if (distance < 35f * 0.5f) // 在房间范围内
            {
                return room;
            }
        }
        
        return null;
    }
    
    private System.Collections.IEnumerator ManualTeleportPlayer(GameObject player, int targetRoomID)
    {
        var targetRoom = rooms.ContainsKey(targetRoomID) ? rooms[targetRoomID] : null;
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
        dungeonGenerator.SwitchToRoom(targetRoomID, player.GetComponent<Camera>());
        
        yield return new WaitForSeconds(1f);
        
        Debug.Log("手动传送完成");
    }
    
    private CinemachineVirtualCamera GetRoomCamera(DungeonLayoutGenerator.DungeonRoom room)
    {
        if (room.roomInstance != null)
        {
            return room.roomInstance.GetComponentInChildren<CinemachineVirtualCamera>();
        }
        return null;
    }
    
    private RoomDoorConfiguration GetRoomDoorConfig(DungeonLayoutGenerator.DungeonRoom room)
    {
        if (room.roomInstance != null)
        {
            return room.roomInstance.GetComponent<RoomDoorConfiguration>();
        }
        return null;
    }
    
    public void DrawGizmos(Vector2 roomSize)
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
    
    private Color GetRoomColor(DungeonLayoutGenerator.RoomType type)
    {
        switch (type)
        {
            case DungeonLayoutGenerator.RoomType.Start: return Color.green;
            case DungeonLayoutGenerator.RoomType.Boss: return Color.red;
            case DungeonLayoutGenerator.RoomType.End: return Color.blue;
            case DungeonLayoutGenerator.RoomType.Treasure: return Color.yellow;
            case DungeonLayoutGenerator.RoomType.Shop: return Color.cyan;
            default: return Color.white;
        }
    }

    public void ValidateBossRoomPlacement()
    {
        if (rooms == null || rooms.Count == 0)
        {
            Debug.LogWarning("没有可用的房间数据");
            return;
        }
        
        // 找到起始房间和Boss房间
        DungeonLayoutGenerator.DungeonRoom startRoom = null;
        DungeonLayoutGenerator.DungeonRoom bossRoom = null;
        
        foreach (var room in rooms.Values)
        {
            if (room.type == DungeonLayoutGenerator.RoomType.Start)
                startRoom = room;
            else if (room.type == DungeonLayoutGenerator.RoomType.Boss)
                bossRoom = room;
        }
        
        if (startRoom == null)
        {
            Debug.LogError("未找到起始房间");
            return;
        }
        
        if (bossRoom == null)
        {
            Debug.LogError("未找到Boss房间");
            return;
        }
        
        Debug.Log($"=== Boss房间位置验证 ===");
        Debug.Log($"起始房间: ID {startRoom.roomID}, 网格位置 {startRoom.gridPosition}, 世界位置 {startRoom.worldPosition}");
        Debug.Log($"Boss房间: ID {bossRoom.roomID}, 网格位置 {bossRoom.gridPosition}, 世界位置 {bossRoom.worldPosition}");
        
        // 计算直线距离
        float directDistance = Vector2Int.Distance(startRoom.gridPosition, bossRoom.gridPosition);
        Debug.Log($"起始房间到Boss房间的直线距离: {directDistance:F2} 网格单位");
        
        // 使用布局生成器计算最短路径距离
        var distances = CalculateRoomDistances(startRoom.roomID);
        if (distances.ContainsKey(bossRoom.roomID))
        {
            Debug.Log($"起始房间到Boss房间的最短路径距离: {distances[bossRoom.roomID]} 步");
        }
        
        // 列出所有房间的距离信息
        Debug.Log($"=== 所有房间距离信息 ===");
        foreach (var room in rooms.Values)
        {
            if (distances.ContainsKey(room.roomID))
            {
                Debug.Log($"房间 {room.roomID} ({room.type}): 距离 {distances[room.roomID]} 步, 网格位置 {room.gridPosition}");
            }
        }
    }
    
    // 辅助方法：计算房间距离（重用布局生成器的逻辑）
    private Dictionary<int, int> CalculateRoomDistances(int startRoomID)
    {
        Dictionary<int, int> distances = new Dictionary<int, int>();
        Dictionary<int, bool> visited = new Dictionary<int, bool>();
        Queue<int> queue = new Queue<int>();
        
        // 初始化
        foreach (var room in rooms.Values)
        {
            distances[room.roomID] = int.MaxValue;
            visited[room.roomID] = false;
        }
        
        // 起始房间距离为0
        distances[startRoomID] = 0;
        visited[startRoomID] = true;
        queue.Enqueue(startRoomID);
        
        // BFS遍历
        while (queue.Count > 0)
        {
            int currentRoomID = queue.Dequeue();
            var currentRoom = rooms[currentRoomID];
            
            // 遍历当前房间的所有连接
            foreach (int connectionID in currentRoom.connectionIDs)
            {
                if (!connections.ContainsKey(connectionID)) continue;
                
                var connection = connections[connectionID];
                int neighborRoomID;
                
                // 确定邻居房间ID
                if (connection.fromRoomID == currentRoomID)
                {
                    neighborRoomID = connection.toRoomID;
                }
                else if (connection.toRoomID == currentRoomID)
                {
                    neighborRoomID = connection.fromRoomID;
                }
                else
                {
                    continue;
                }
                
                // 如果邻居房间未访问过
                if (!visited[neighborRoomID])
                {
                    visited[neighborRoomID] = true;
                    distances[neighborRoomID] = distances[currentRoomID] + 1;
                    queue.Enqueue(neighborRoomID);
                }
            }
        }
        
        return distances;
    }
} 
#endif