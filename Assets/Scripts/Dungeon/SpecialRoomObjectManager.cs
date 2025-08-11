using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Photon.Pun;

/// <summary>
/// 根据房间类型动态生成对应的特殊物体
/// 或控制房间内物体的显示/隐藏
/// Boss房间：生成Boss怪物
/// Treasure房间：生成宝箱
/// Shop房间：生成商人
/// End房间：生成通往下一层的交互物
/// 支持两种模式：预制体生成模式 和 GameObject控制模式
/// </summary>
[RequireComponent(typeof(PhotonView))]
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
    
    [Header("GameObject控制模式（隐藏/显示房间内特定物体）")]
    [Tooltip("Boss房间需要显示的GameObject列表")]
    public GameObject[] bossRoomObjects;
    
    [Tooltip("宝藏房间需要显示的GameObject列表")]
    public GameObject[] treasureRoomObjects;
    
    [Tooltip("商店房间需要显示的GameObject列表")]
    public GameObject[] shopRoomObjects;
    
    [Tooltip("结束房间需要显示的GameObject列表")]
    public GameObject[] endRoomObjects;
    
    [Tooltip("普通房间需要显示的GameObject列表")]
    public GameObject[] normalRoomObjects;
    
    [Tooltip("起始房间需要显示的GameObject列表")]
    public GameObject[] startRoomObjects;
    
    [Header("管理模式")]
    [Tooltip("选择管理模式：预制体生成 或 GameObject控制")]
    public RoomObjectMode objectMode = RoomObjectMode.SpawnPrefabs;
    
    [Header("生成设置")]
    public float spawnDelay = 0.5f;
    
    private bool hasSpawned = false;
    private bool hasConfiguredObjects = false;
    private List<GameObject> spawnedObjects = new List<GameObject>();
    
    public enum RoomObjectMode
    {
        SpawnPrefabs,    // 生成预制体模式
        ControlObjects   // 控制GameObject显示/隐藏模式
    }
    
    private void Start()
    {
        // 在Start时就配置GameObject显示状态（如果是控制模式）
        if (objectMode == RoomObjectMode.ControlObjects)
        {
            ConfigureRoomObjects();
        }
    }
    
    private void OnDestroy()
    {
        // 停止所有可能运行的协程
        StopAllCoroutines();
        
        // 清理生成的物体列表
        spawnedObjects.Clear();
    }
    
    /// <summary>
    /// 玩家进入房间时触发
    /// </summary>
    public void OnPlayerEnterRoom()
    {
        if (objectMode == RoomObjectMode.SpawnPrefabs)
        {
            // 预制体生成模式
        if (hasSpawned || !PhotonNetwork.IsMasterClient) return;
        
            var dungeonRoom = GetComponent<DungeonRoom>();
            if (dungeonRoom == null) return;
            
            StartCoroutine(SpawnRoomObject(dungeonRoom));
        }
        else if (objectMode == RoomObjectMode.ControlObjects)
        {
            // GameObject控制模式 - 确保对象配置正确
            if (!hasConfiguredObjects)
            {
                ConfigureRoomObjects();
            }
        }
        
        // 无论哪种模式，都验证一下生成物体的父物体设置（防止网络同步问题）
        StartCoroutine(ValidateSpawnedObjectsParent());
    }
    
    /// <summary>
    /// 验证所有生成物体的父物体设置是否正确
    /// </summary>
    private IEnumerator ValidateSpawnedObjectsParent()
    {
        // 延迟一点时间，确保所有网络同步完成
        yield return new WaitForSeconds(1.0f);
        
        if (objectMode != RoomObjectMode.SpawnPrefabs) yield break;
        
        int fixedCount = 0;
        for (int i = spawnedObjects.Count - 1; i >= 0; i--)
        {
            var obj = spawnedObjects[i];
            if (obj == null)
            {
                // 移除已销毁的物体引用
                spawnedObjects.RemoveAt(i);
                continue;
            }
            
            // 检查父物体是否正确设置
            if (obj.transform.parent != transform)
            {
                obj.transform.SetParent(transform, true);
                fixedCount++;
                Debug.Log($"验证修复：生成物体 {obj.name} 的父物体设置");
            }
        }
        
        if (fixedCount > 0)
        {
            Debug.Log($"房间 {name} 验证修复了 {fixedCount} 个生成物体的父物体设置");
        }
    }
    
    /// <summary>
    /// 配置房间内GameObject的显示/隐藏状态
    /// </summary>
    private void ConfigureRoomObjects()
    {
        if (hasConfiguredObjects) return;
        
        var dungeonRoom = GetComponent<DungeonRoom>();
        if (dungeonRoom == null) return;
        
        // 首先隐藏所有特殊房间对象
        HideAllRoomObjects();
        
        // 根据房间类型显示对应的对象
        if (dungeonRoom.isBossRoom)
        {
            ShowObjects(bossRoomObjects, "Boss房间");
        }
        else if (dungeonRoom.isTreasureRoom)
        {
            ShowObjects(treasureRoomObjects, "宝藏房间");
        }
        else if (dungeonRoom.isShopRoom)
        {
            ShowObjects(shopRoomObjects, "商店房间");
        }
        else if (dungeonRoom.isEndRoom)
        {
            ShowObjects(endRoomObjects, "结束房间");
        }
        else if (dungeonRoom.isStartRoom)
        {
            ShowObjects(startRoomObjects, "起始房间");
        }
        else
        {
            // 普通房间
            ShowObjects(normalRoomObjects, "普通房间");
        }
        
        hasConfiguredObjects = true;
        Debug.Log($"房间 {dungeonRoom.roomID} GameObject配置完成");
    }
    
    /// <summary>
    /// 隐藏所有房间特殊对象
    /// </summary>
    private void HideAllRoomObjects()
    {
        HideObjects(bossRoomObjects);
        HideObjects(treasureRoomObjects);
        HideObjects(shopRoomObjects);
        HideObjects(endRoomObjects);
        HideObjects(normalRoomObjects);
        HideObjects(startRoomObjects);
    }
    
    /// <summary>
    /// 隐藏指定的GameObject数组
    /// </summary>
    private void HideObjects(GameObject[] objects)
    {
        if (objects == null) return;
        
        foreach (var obj in objects)
        {
            if (obj != null)
            {
                obj.SetActive(false);
            }
        }
    }
    
    /// <summary>
    /// 显示指定的GameObject数组
    /// </summary>
    private void ShowObjects(GameObject[] objects, string roomTypeName)
    {
        if (objects == null || objects.Length == 0) return;
        
        foreach (var obj in objects)
        {
            if (obj != null)
            {
                obj.SetActive(true);
                Debug.Log($"{roomTypeName} 显示对象: {obj.name}");
            }
        }
    }
    
    /// <summary>
    /// 根据房间类型生成特殊物体（预制体生成模式）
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
            prefabToSpawn = GetPrefab(bossPrefab, "Prefabs/Enemy/Boss");
            roomTypeName = "Boss";
        }
        else if (room.isTreasureRoom)
        {
            prefabToSpawn = GetPrefab(treasureChestPrefab, "Prefabs/Objects/TreasureChest");
            roomTypeName = "Treasure";
        }
        else if (room.isShopRoom)
        {
            prefabToSpawn = GetPrefab(merchantPrefab, "Prefabs/Objects/ShopTrigger");
            roomTypeName = "Shop";
        }
        else if (room.isEndRoom)
        {
            prefabToSpawn = GetPrefab(nextLevelPortalPrefab, "Prefabs/Objects/EndRoomPortal");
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
                var spawnedView = spawnedObject.GetComponent<PhotonView>();
                spawnedObjects.Add(spawnedObject);
                ConfigureSpawnedObject(spawnedObject, roomID);
                
                // 立即在主机上设置父物体
                spawnedObject.transform.SetParent(transform, true);
                Debug.Log($"主机立即设置生成物体 {spawnedObject.name} 的父物体为房间 {name}");
                
                // 通过RPC确保所有客户端也设置正确的父物体
                if (spawnedView != null && photonView != null)
                {
                    photonView.RPC("RPC_EnsureObjectParent", RpcTarget.Others, spawnedView.ViewID, photonView.ViewID);
                }
                
                Debug.Log($"房间 {roomID} ({roomTypeName}) 成功生成特殊物体: {prefab.name}");
            }
        }
        catch (System.Exception e)
        {
            Debug.LogError($"生成特殊物体失败: {e.Message}");
        }
    }
    
    /// <summary>
    /// 确保物体父物体设置正确的RPC（仅发送给其他客户端）
    /// </summary>
    [PunRPC]
    private void RPC_EnsureObjectParent(int spawnedViewID, int roomManagerViewID)
    {
        // 使用简单的查找和设置，不使用协程
        var spawned = PhotonView.Find(spawnedViewID);
        var roomManager = PhotonView.Find(roomManagerViewID);
        
        if (spawned != null && roomManager != null)
        {
            // 直接设置父物体
            spawned.transform.SetParent(roomManager.transform, true);
            Debug.Log($"客户端通过RPC设置生成物体 {spawned.name} 的父物体为房间 {roomManager.name}");
        }
        else
        {
            // 如果立即找不到，启动简单的重试机制
            StartCoroutine(RetrySetParent(spawnedViewID, roomManagerViewID, 3)); // 最多重试3次
        }
    }
    
    /// <summary>
    /// 简单的重试机制，最多重试几次
    /// </summary>
    private IEnumerator RetrySetParent(int spawnedViewID, int roomManagerViewID, int maxRetries)
    {
        for (int i = 0; i < maxRetries; i++)
        {
            yield return new WaitForSeconds(0.2f); // 每次间隔0.2秒
            
            var spawned = PhotonView.Find(spawnedViewID);
            var roomManager = PhotonView.Find(roomManagerViewID);
            
            if (spawned != null && roomManager != null)
            {
                spawned.transform.SetParent(roomManager.transform, true);
                Debug.Log($"客户端重试成功：设置生成物体 {spawned.name} 的父物体为房间 {roomManager.name} (重试次数: {i + 1})");
                yield break; // 成功后退出
            }
        }
        
        Debug.LogWarning($"客户端重试失败：无法设置ViewID {spawnedViewID} 的父物体 (重试了 {maxRetries} 次)");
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
        if (objectMode == RoomObjectMode.SpawnPrefabs)
        {
            // 清理生成的预制体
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
        else if (objectMode == RoomObjectMode.ControlObjects)
        {
            // 重置GameObject状态
            HideAllRoomObjects();
            hasConfiguredObjects = false;
        }
    }
    
    /// <summary>
    /// 切换到指定的管理模式
    /// </summary>
    public void SetObjectMode(RoomObjectMode mode)
    {
        if (objectMode != mode)
        {
            // 清理当前模式的状态
            ClearAllObjects();
            
            objectMode = mode;
            
            // 如果切换到控制模式，立即配置对象
            if (mode == RoomObjectMode.ControlObjects)
            {
                ConfigureRoomObjects();
            }
            
            Debug.Log($"特殊房间管理器切换到模式: {mode}");
        }
    }
    
    /// <summary>
    /// 强制重新配置房间对象
    /// </summary>
    [ContextMenu("重新配置房间对象")]
    public void ReconfigureRoomObjects()
    {
        if (objectMode == RoomObjectMode.ControlObjects)
        {
            hasConfiguredObjects = false;
            ConfigureRoomObjects();
        }
        else
        {
            hasSpawned = false;
            var dungeonRoom = GetComponent<DungeonRoom>();
            if (dungeonRoom != null && PhotonNetwork.IsMasterClient)
            {
                StartCoroutine(SpawnRoomObject(dungeonRoom));
            }
        }
    }
    
    /// <summary>
    /// 强制生成特殊物体（调试用）
    /// </summary>
    [ContextMenu("强制生成特殊物体")]
    public void ForceSpawn()
    {
        if (objectMode == RoomObjectMode.SpawnPrefabs)
    {
        if (!PhotonNetwork.IsMasterClient) return;
        
        var dungeonRoom = GetComponent<DungeonRoom>();
        if (dungeonRoom != null)
        {
            hasSpawned = false;
            StartCoroutine(SpawnRoomObject(dungeonRoom));
            }
        }
        else
        {
            ReconfigureRoomObjects();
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
        Debug.Log($"管理模式: {objectMode}");
        
        if (objectMode == RoomObjectMode.SpawnPrefabs)
        {
        Debug.Log($"是否Boss房间: {dungeonRoom.isBossRoom} | 预制体: {(bossPrefab != null ? bossPrefab.name : "未拖入，将使用Resources")}");
        Debug.Log($"是否宝藏房间: {dungeonRoom.isTreasureRoom} | 预制体: {(treasureChestPrefab != null ? treasureChestPrefab.name : "未拖入，将使用Resources")}");
        Debug.Log($"是否商店房间: {dungeonRoom.isShopRoom} | 预制体: {(merchantPrefab != null ? merchantPrefab.name : "未拖入，将使用Resources")}");
        Debug.Log($"是否结束房间: {dungeonRoom.isEndRoom} | 预制体: {(nextLevelPortalPrefab != null ? nextLevelPortalPrefab.name : "未拖入，将使用Resources")}");
        Debug.Log($"已生成物体数量: {spawnedObjects.Count}");
        Debug.Log($"已生成标记: {hasSpawned}");
        }
        else
        {
            Debug.Log($"是否Boss房间: {dungeonRoom.isBossRoom} | 对象数量: {(bossRoomObjects != null ? bossRoomObjects.Length : 0)}");
            Debug.Log($"是否宝藏房间: {dungeonRoom.isTreasureRoom} | 对象数量: {(treasureRoomObjects != null ? treasureRoomObjects.Length : 0)}");
            Debug.Log($"是否商店房间: {dungeonRoom.isShopRoom} | 对象数量: {(shopRoomObjects != null ? shopRoomObjects.Length : 0)}");
            Debug.Log($"是否结束房间: {dungeonRoom.isEndRoom} | 对象数量: {(endRoomObjects != null ? endRoomObjects.Length : 0)}");
            Debug.Log($"是否起始房间: {dungeonRoom.isStartRoom} | 对象数量: {(startRoomObjects != null ? startRoomObjects.Length : 0)}");
            Debug.Log($"普通房间对象数量: {(normalRoomObjects != null ? normalRoomObjects.Length : 0)}");
            Debug.Log($"已配置对象标记: {hasConfiguredObjects}");
        }
    }
    
    /// <summary>
    /// 测试显示所有对象（调试用）
    /// </summary>
    [ContextMenu("测试显示所有对象")]
    public void TestShowAllObjects()
    {
        if (objectMode == RoomObjectMode.ControlObjects)
        {
            ShowObjects(bossRoomObjects, "Boss房间测试");
            ShowObjects(treasureRoomObjects, "宝藏房间测试");
            ShowObjects(shopRoomObjects, "商店房间测试");
            ShowObjects(endRoomObjects, "结束房间测试");
            ShowObjects(startRoomObjects, "起始房间测试");
            ShowObjects(normalRoomObjects, "普通房间测试");
        }
    }
    
    /// <summary>
    /// 测试隐藏所有对象（调试用）
    /// </summary>
    [ContextMenu("测试隐藏所有对象")]
    public void TestHideAllObjects()
    {
        if (objectMode == RoomObjectMode.ControlObjects)
        {
            HideAllRoomObjects();
        }
    }
    
    /// <summary>
    /// 验证并修复所有生成物体的父物体设置
    /// </summary>
    [ContextMenu("验证父物体设置")]
    public void ValidateAndFixParentSettings()
    {
        if (objectMode != RoomObjectMode.SpawnPrefabs) return;
        
        int fixedCount = 0;
        for (int i = spawnedObjects.Count - 1; i >= 0; i--)
        {
            var obj = spawnedObjects[i];
            if (obj == null)
            {
                // 移除已销毁的物体引用
                spawnedObjects.RemoveAt(i);
                continue;
            }
            
            // 检查父物体是否正确设置
            if (obj.transform.parent != transform)
            {
                obj.transform.SetParent(transform, true);
                fixedCount++;
                Debug.Log($"修复了生成物体 {obj.name} 的父物体设置");
            }
        }
        
        if (fixedCount > 0)
        {
            Debug.Log($"共修复了 {fixedCount} 个生成物体的父物体设置");
        }
        else
        {
            Debug.Log("所有生成物体的父物体设置都正确");
        }
    }
    
    /// <summary>
    /// 获取当前房间所有正确设置父物体的生成物体数量
    /// </summary>
    public int GetValidSpawnedObjectsCount()
    {
        if (objectMode != RoomObjectMode.SpawnPrefabs) return 0;
        
        int validCount = 0;
        foreach (var obj in spawnedObjects)
        {
            if (obj != null && obj.transform.parent == transform)
            {
                validCount++;
            }
        }
        return validCount;
    }
} 