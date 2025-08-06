using UnityEngine;
using System.Collections.Generic;
using Photon.Pun;

/// <summary>
/// 地牢房间实例化器
/// 负责根据地牢布局生成房间实例
/// </summary>
public class DungeonRoomInstantiator
{
    private GameObject[] roomPrefabs;
    private GameObject[] startRoomVariants;
    private GameObject[] bossRoomVariants;
    private GameObject[] endRoomVariants;
    private GameObject[] treasureRoomVariants;
    private GameObject[] shopRoomVariants;
    private Transform dungeonParent;
    
    public void Initialize(GameObject[] roomPrefabs, GameObject[] startRoomVariants, GameObject[] bossRoomVariants,
                          GameObject[] endRoomVariants, GameObject[] treasureRoomVariants, GameObject[] shopRoomVariants,
                          Transform dungeonParent)
    {
        this.roomPrefabs = roomPrefabs;
        this.startRoomVariants = startRoomVariants;
        this.bossRoomVariants = bossRoomVariants;
        this.endRoomVariants = endRoomVariants;
        this.treasureRoomVariants = treasureRoomVariants;
        this.shopRoomVariants = shopRoomVariants;
        this.dungeonParent = dungeonParent;
    }
    
    public void InstantiateRooms(Dictionary<int, DungeonLayoutGenerator.DungeonRoom> rooms)
    {
        foreach (var room in rooms.Values)
        {
            InstantiateRoom(room);
        }
    }
    
    private void InstantiateRoom(DungeonLayoutGenerator.DungeonRoom room)
    {
        int configID = 0;
        if (room.doorConfigData != null)
        {
            configID = room.doorConfigData.GetConfigurationID();
            Debug.Log($"房间 {room.roomID} 使用门配置ID: {configID}");
        }
        else
        {
            Debug.LogWarning($"房间 {room.roomID} 的门配置数据为空，使用默认配置ID: {configID}");
        }
        
        GameObject roomPrefab = GetRoomPrefab(room.type, configID);
        
        if (roomPrefab != null)
        {
            room.roomInstance = Object.Instantiate(roomPrefab, room.worldPosition, Quaternion.identity, dungeonParent);
            room.roomInstance.name = $"Room_{room.roomID}_{room.type}_Config{configID}";
            
            SetupRoomComponents(room);
        }
        else
        {
            Debug.LogError($"找不到房间预制体: Type={room.type}, ConfigID={configID}");
            CreateFallbackRoom(room, configID);
        }
    }
    
    private void SetupRoomComponents(DungeonLayoutGenerator.DungeonRoom room)
    {
        // 设置门配置组件
        RoomDoorConfiguration doorConfig = room.roomInstance.GetComponent<RoomDoorConfiguration>();
        if (doorConfig != null)
        {
            if (room.doorConfigData != null)
            {
                doorConfig.hasUpDoor = room.doorConfigData.hasUpDoor;
                doorConfig.hasDownDoor = room.doorConfigData.hasDownDoor;
                doorConfig.hasLeftDoor = room.doorConfigData.hasLeftDoor;
                doorConfig.hasRightDoor = room.doorConfigData.hasRightDoor;
                // Debug.Log($"房间 {room.roomID} 应用门配置");
            }
            
            doorConfig.UpdateDoorObjects();
        }
        else
        {
            Debug.LogError($"房间预制体缺少RoomDoorConfiguration组件: {room.roomInstance.name}");
        }
        
        // 设置DungeonRoom组件
        DungeonRoom dungeonRoom = room.roomInstance.GetComponent<DungeonRoom>();
        if (dungeonRoom != null)
        {
            dungeonRoom.roomID = room.roomID;
            dungeonRoom.roomName = $"Room_{room.roomID}_{room.type}";
            dungeonRoom.isStartRoom = (room.type == DungeonLayoutGenerator.RoomType.Start);
            dungeonRoom.isEndRoom = (room.type == DungeonLayoutGenerator.RoomType.End);
            dungeonRoom.isBossRoom = (room.type == DungeonLayoutGenerator.RoomType.Boss);
            dungeonRoom.isShopRoom = (room.type == DungeonLayoutGenerator.RoomType.Shop);
            dungeonRoom.isTreasureRoom = (room.type == DungeonLayoutGenerator.RoomType.Treasure);   
            
            // 配置PhotonView（如果存在）
            SetupRoomPhotonView(room.roomInstance);
            
            // 配置RoomEnemyController（如果存在）
            SetupRoomEnemyController(room.roomInstance, room.roomID);
            
            // Debug.Log($"设置房间 {room.roomID} 类型: {room.type}");
        }
        else
        {
            Debug.LogError($"房间预制体缺少DungeonRoom组件: {room.roomInstance.name}");
        }
    }
    
    private void CreateFallbackRoom(DungeonLayoutGenerator.DungeonRoom room, int configID)
    {
        GameObject fallbackPrefab = GetFallbackPrefab();
        
        if (fallbackPrefab != null)
        {
            room.roomInstance = Object.Instantiate(fallbackPrefab, room.worldPosition, Quaternion.identity, dungeonParent);
            room.roomInstance.name = $"Room_{room.roomID}_{room.type}_Fallback";
            
            SetupRoomComponents(room);
            Debug.LogWarning($"使用备用房间预制体: 原配置ID={configID}, 房间={room.roomID}");
        }
        else
        {
            Debug.LogError("没有可用的房间预制体！");
        }
    }
    
    private GameObject GetFallbackPrefab()
    {
        // 尝试使用全门配置的预制体
        if (roomPrefabs.Length > 15 && roomPrefabs[15] != null)
        {
            return roomPrefabs[15];
        }
        
        // 使用第一个可用的预制体
        for (int i = 0; i < roomPrefabs.Length; i++)
        {
            if (roomPrefabs[i] != null)
            {
                return roomPrefabs[i];
            }
        }
        
        return null;
    }
    
    private GameObject GetRoomPrefab(DungeonLayoutGenerator.RoomType roomType, int configID)
    {
        GameObject[] variants = GetRoomVariants(roomType);
        
        // 检查特殊房间变体
        if (variants != null && configID < variants.Length && variants[configID] != null)
        {
            return variants[configID];
        }
        
        // 检查普通房间
        if (configID < roomPrefabs.Length && roomPrefabs[configID] != null)
        {
            return roomPrefabs[configID];
        }
        
        return null;
    }
    
    private GameObject[] GetRoomVariants(DungeonLayoutGenerator.RoomType roomType)
    {
        switch (roomType)
        {
            case DungeonLayoutGenerator.RoomType.Start: return startRoomVariants;
            case DungeonLayoutGenerator.RoomType.Boss: return bossRoomVariants;
            case DungeonLayoutGenerator.RoomType.End: return endRoomVariants;
            case DungeonLayoutGenerator.RoomType.Treasure: return treasureRoomVariants;
            case DungeonLayoutGenerator.RoomType.Shop: return shopRoomVariants;
            default: return roomPrefabs;
        }
    }
    
    /// <summary>
    /// 配置房间的PhotonView
    /// </summary>
    private void SetupRoomPhotonView(GameObject roomInstance)
    {
        PhotonView photonView = roomInstance.GetComponent<PhotonView>();
        if (photonView != null && PhotonNetwork.IsConnected)
        {
            // 为运行时生成的房间分配动态ViewID
            if (photonView.ViewID == 0)
            {
                bool success = PhotonNetwork.AllocateSceneViewID(photonView);
                if (success)
                {
                    Debug.Log($"为房间 {roomInstance.name} 成功分配PhotonView ID: {photonView.ViewID}");
                }
                else
                {
                    // Debug.LogWarning($"为房间 {roomInstance.name} 分配PhotonView ID失败");
                }
            }
            
            // 确保PhotonView配置正确
            photonView.Synchronization = ViewSynchronization.UnreliableOnChange;
            photonView.enabled = true;
        }
    }
    
    /// <summary>
    /// 配置房间的敌人控制器
    /// </summary>
    private void SetupRoomEnemyController(GameObject roomInstance, int roomID)
    {
        RoomEnemyController roomController = roomInstance.GetComponent<RoomEnemyController>();
        if (roomController != null)
        {
            // 设置房间ID
            roomController.roomID = roomID;
            
            // 注册到EnemyManager
            if (EnemyManager.Instance != null)
            {
                EnemyManager.Instance.RegisterRoomController(roomController);
            }
            
            Debug.Log($"配置房间 {roomID} 的敌人控制器");
        }
    }
} 