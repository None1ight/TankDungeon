using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Photon.Pun;

/// <summary>
/// 特殊房间物体生成器 - 根据房间类型动态生成对应的特殊物体
/// Boss房间：生成Boss怪物
/// Treasure房间：生成宝箱
/// Shop房间：生成商人
/// End房间：生成通往下一层的交互物
/// </summary>
public class SpecialRoomObjectManager : MonoBehaviourPun
{
    [Header("预制体配置（可选，未拖入时使用Resources备用）")]
    [Tooltip("Boss房间的Boss预制体")]
    public GameObject bossPrefab;
    
    [Tooltip("宝藏房间的宝箱预制体")]
    public GameObject treasureChestPrefab;
    
    [Tooltip("商店房间的商人预制体")]
    public GameObject merchantPrefab;
    
    [Tooltip("结束房间的下一层传送门预制体")]
    public GameObject nextLevelPortalPrefab;
    
    [Header("生成设置")]
    public float spawnDelay = 0.5f;
    
    private bool hasSpawned = false;
    private List<GameObject> spawnedObjects = new List<GameObject>();
    
    /// <summary>
    /// 玩家进入房间时触发
    /// </summary>
    public void OnPlayerEnterRoom()
    {
        if (hasSpawned || !PhotonNetwork.IsMasterClient) return;
        
        // 获取房间类型
        var dungeonRoom = GetComponent<DungeonRoom>();
        if (dungeonRoom == null) return;
        
        // 根据房间类型生成对应物体
        StartCoroutine(SpawnRoomObject(dungeonRoom));
    }
    
    /// <summary>
    /// 根据房间类型生成特殊物体
    /// </summary>
    private IEnumerator SpawnRoomObject(DungeonRoom room)
    {
        yield return new WaitForSeconds(spawnDelay);
        
        hasSpawned = true;
        
        Vector3 spawnPosition = transform.position;
        GameObject prefabToSpawn = null;
        string roomTypeName = "";
        
        // 根据房间类型获取预制体（优先使用拖入的，否则使用Resources）
        if (room.isBossRoom)
        {
            prefabToSpawn = GetPrefab(bossPrefab, "Prefabs/Boss/BossEnemy");
            roomTypeName = "Boss";
        }
        else if (room.isTreasureRoom)
        {
            prefabToSpawn = GetPrefab(treasureChestPrefab, "Prefabs/Objects/TreasureChest");
            roomTypeName = "Treasure";
        }
        else if (room.isShopRoom)
        {
            prefabToSpawn = GetPrefab(merchantPrefab, "Prefabs/Objects/Merchant");
            roomTypeName = "Shop";
        }
        else if (room.isEndRoom)
        {
            prefabToSpawn = GetPrefab(nextLevelPortalPrefab, "Prefabs/Objects/NextLevelPortal");
            roomTypeName = "End";
        }
        
        // 生成物体
        if (prefabToSpawn != null)
        {
            SpawnObject(prefabToSpawn, spawnPosition, roomTypeName, room.roomID);
        }
        else
        {
            Debug.LogWarning($"房间 {room.roomID} ({roomTypeName}) 没有找到可用的预制体");
        }
    }
    
    /// <summary>
    /// 获取预制体（优先使用拖入的，否则从Resources加载）
    /// </summary>
    private GameObject GetPrefab(GameObject assignedPrefab, string resourcePath)
    {
        // 优先使用拖入的预制体
        if (assignedPrefab != null)
        {
            return assignedPrefab;
        }
        
        // 备用：从Resources加载
        GameObject loadedPrefab = Resources.Load<GameObject>(resourcePath);
        if (loadedPrefab == null)
        {
            Debug.LogError($"无法从Resources加载预制体: {resourcePath}");
        }
        
        return loadedPrefab;
    }
    
    /// <summary>
    /// 生成物体
    /// </summary>
    private void SpawnObject(GameObject prefab, Vector3 position, string roomTypeName, int roomID)
    {
        try
        {
            // 获取网络实例化路径
            string networkPath = GetNetworkPath(prefab);
            if (string.IsNullOrEmpty(networkPath))
            {
                Debug.LogError($"无法获取预制体 {prefab.name} 的网络路径");
                return;
            }
            
            // 网络实例化
            GameObject spawnedObject = PhotonNetwork.Instantiate(networkPath, position, Quaternion.identity);
            
            if (spawnedObject != null)
            {
                spawnedObjects.Add(spawnedObject);
                ConfigureSpawnedObject(spawnedObject, roomID);
                Debug.Log($"房间 {roomID} ({roomTypeName}) 成功生成特殊物体: {prefab.name}");
            }
        }
        catch (System.Exception e)
        {
            Debug.LogError($"生成特殊物体失败: {e.Message}");
        }
    }
    
    /// <summary>
    /// 获取网络实例化路径
    /// </summary>
    private string GetNetworkPath(GameObject prefab)
    {
        // 如果预制体在Resources文件夹中，尝试常见路径
        string prefabName = prefab.name;
        string[] possiblePaths = {
            $"Prefabs/Boss/{prefabName}",
            $"Prefabs/Objects/{prefabName}",
            $"Boss/{prefabName}",
            $"Objects/{prefabName}",
            prefabName
        };
        
        foreach (string path in possiblePaths)
        {
            GameObject testLoad = Resources.Load<GameObject>(path);
            if (testLoad != null && testLoad.name == prefabName)
            {
                return path;
            }
        }
        
        Debug.LogError($"无法在Resources中找到预制体网络路径: {prefabName}");
        return null;
    }
    
    /// <summary>
    /// 配置生成的物体
    /// </summary>
    private void ConfigureSpawnedObject(GameObject obj, int roomID)
    {
        // 为Boss设置特殊属性
        var networkEnemy = obj.GetComponent<NetworkEnemy>();
        if (networkEnemy != null)
        {
            networkEnemy.spawnRoomID = roomID;
            
            var dungeonRoom = GetComponent<DungeonRoom>();
            if (dungeonRoom != null && dungeonRoom.isBossRoom)
            {
                networkEnemy.enemyLevel = Mathf.Max(networkEnemy.enemyLevel, 5);
                networkEnemy.isEliteEnemy = true;
            }
        }
    }
    
    /// <summary>
    /// 清理所有生成的物体
    /// </summary>
    public void ClearAllObjects()
    {
        if (!PhotonNetwork.IsMasterClient) return;
        
        foreach (var obj in spawnedObjects)
        {
            if (obj != null)
            {
                PhotonNetwork.Destroy(obj);
            }
        }
        
        spawnedObjects.Clear();
        hasSpawned = false;
    }
    
    /// <summary>
    /// 强制生成特殊物体（调试用）
    /// </summary>
    [ContextMenu("强制生成特殊物体")]
    public void ForceSpawn()
    {
        if (!PhotonNetwork.IsMasterClient) return;
        
        var dungeonRoom = GetComponent<DungeonRoom>();
        if (dungeonRoom != null)
        {
            hasSpawned = false;
            StartCoroutine(SpawnRoomObject(dungeonRoom));
        }
    }
    
    /// <summary>
    /// 调试房间配置
    /// </summary>
    [ContextMenu("调试房间配置")]
    public void DebugRoomConfig()
    {
        var dungeonRoom = GetComponent<DungeonRoom>();
        if (dungeonRoom == null)
        {
            Debug.LogError("没有找到DungeonRoom组件");
            return;
        }
        
        Debug.Log($"=== 房间 {dungeonRoom.roomID} 配置 ===");
        Debug.Log($"是否Boss房间: {dungeonRoom.isBossRoom} | 预制体: {(bossPrefab != null ? bossPrefab.name : "未拖入，将使用Resources")}");
        Debug.Log($"是否宝藏房间: {dungeonRoom.isTreasureRoom} | 预制体: {(treasureChestPrefab != null ? treasureChestPrefab.name : "未拖入，将使用Resources")}");
        Debug.Log($"是否商店房间: {dungeonRoom.isShopRoom} | 预制体: {(merchantPrefab != null ? merchantPrefab.name : "未拖入，将使用Resources")}");
        Debug.Log($"是否结束房间: {dungeonRoom.isEndRoom} | 预制体: {(nextLevelPortalPrefab != null ? nextLevelPortalPrefab.name : "未拖入，将使用Resources")}");
        Debug.Log($"已生成物体数量: {spawnedObjects.Count}");
        Debug.Log($"已生成标记: {hasSpawned}");
    }
} 