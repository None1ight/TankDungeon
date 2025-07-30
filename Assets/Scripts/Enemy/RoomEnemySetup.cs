using UnityEngine;
using UnityEditor;
using System.Collections;
using System.Collections.Generic;
using Photon.Pun;

#if UNITY_EDITOR
/// <summary>
/// 房间敌人设置工具 - 在编辑器中帮助快速配置房间敌人生成
/// </summary>
[ExecuteInEditMode]
public class RoomEnemySetup : MonoBehaviour
{
    [Header("房间设置")]
    public string roomName = "未命名房间";
    public int roomID = 0;
    public bool isStartRoom = false;
    public bool isEndRoom = false;
    public bool isBossRoom = false;
    
    [Header("敌人生成设置")]
    public List<GameObject> enemyPrefabs = new List<GameObject>();
    public int maxEnemies = 5;
    public float spawnInterval = 3f;
    public bool spawnWhenPlayerEnters = true;
    public float enemySpawnDelay = 1.0f;
    
    [Header("门设置")]
    public bool hasUpDoor = true;
    public bool hasDownDoor = true;
    public bool hasLeftDoor = true;
    public bool hasRightDoor = true;
    public bool startLocked = false;
    
    [Header("自动创建")]
    [ SerializeField]
    private bool autoCreateComponents = false;
    
    private void OnValidate()
    {
        if (autoCreateComponents)
        {
            autoCreateComponents = false;
            CreateRoomComponents();
        }
    }
    
    [ContextMenu("创建房间组件")]
    public void CreateRoomComponents()
    {
        // 确保有Collider2D作为房间边界
        Collider2D roomBoundary = GetComponent<Collider2D>();
        if (roomBoundary == null)
        {
            BoxCollider2D boxCollider = gameObject.AddComponent<BoxCollider2D>();
            boxCollider.isTrigger = true;
            boxCollider.size = new Vector2(26f, 13f); // 默认房间大小
            boxCollider.offset = new Vector2(0, 0.5f);
            Debug.Log("已添加房间边界碰撞器");
        }
        
        // 添加DungeonRoom组件
        DungeonRoom dungeonRoom = GetComponent<DungeonRoom>();
        if (dungeonRoom == null)
        {
            dungeonRoom = gameObject.AddComponent<DungeonRoom>();
            Debug.Log("已添加DungeonRoom组件");
        }
        
        // 设置DungeonRoom属性
        dungeonRoom.roomName = roomName;
        dungeonRoom.roomID = roomID;
        dungeonRoom.spawnDelay = enemySpawnDelay;
        dungeonRoom.isStartRoom = isStartRoom;
        dungeonRoom.isEndRoom = isEndRoom;
        dungeonRoom.isBossRoom = isBossRoom;
        
        // 添加PhotonView组件
        PhotonView photonView = GetComponent<PhotonView>();
        if (photonView == null)
        {
            photonView = gameObject.AddComponent<PhotonView>();
            photonView.Synchronization = ViewSynchronization.Off; // 不需要实时同步
            photonView.ObservedComponents = new List<Component>();
            Debug.Log("已添加PhotonView组件");
        }
        
        // 添加RoomDoorConfiguration组件
        RoomDoorConfiguration doorConfig = GetComponent<RoomDoorConfiguration>();
        if (doorConfig == null)
        {
            doorConfig = gameObject.AddComponent<RoomDoorConfiguration>();
            Debug.Log("已添加RoomDoorConfiguration组件");
        }
        
        // 设置门配置
        doorConfig.hasUpDoor = hasUpDoor;
        doorConfig.hasDownDoor = hasDownDoor;
        doorConfig.hasLeftDoor = hasLeftDoor;
        doorConfig.hasRightDoor = hasRightDoor;
        doorConfig.startLocked = startLocked;
        
        // 添加门配置的PhotonView组件
        PhotonView doorPhotonView = doorConfig.GetComponent<PhotonView>();
        if (doorPhotonView == null)
        {
            doorPhotonView = doorConfig.gameObject.AddComponent<PhotonView>();
            doorPhotonView.Synchronization = ViewSynchronization.Off;
            doorPhotonView.ObservedComponents = new List<Component>();
        }
        
        // 创建敌人生成器
        SetupEnemySpawner();
        
        // 更新DungeonRoom引用
        dungeonRoom.doorConfiguration = doorConfig;
    }
    
    private void SetupEnemySpawner()
    {
        // 查找敌人生成器
        EnemySpawner spawner = GetComponentInChildren<EnemySpawner>();
        
        if (spawner == null)
        {
            // 创建敌人生成器对象，在房间子物体
            GameObject spawnerObj = new GameObject("EnemySpawner");
            spawnerObj.transform.SetParent(transform);
            spawnerObj.transform.localPosition = Vector3.zero;
            
            spawner = spawnerObj.AddComponent<EnemySpawner>();
            
            // 添加PhotonView
            PhotonView spawnerView = spawnerObj.AddComponent<PhotonView>();
            spawnerView.Synchronization = ViewSynchronization.Off;
            spawnerView.ObservedComponents = new List<Component>();
            
            Debug.Log("已创建敌人生成器");
        }
        
        // 设置生成器属性
        spawner.roomID = roomID;
        spawner.spawnOnStart = false; // 由房间控制生成
        spawner.maxEnemiesPerRoom = maxEnemies;
        spawner.spawnInterval = spawnInterval;
        
        // 添加预制体
        if (spawner.enemyPrefabs == null || spawner.enemyPrefabs.Length == 0)
        {
            spawner.enemyPrefabs = enemyPrefabs.ToArray();
        }
        
        // 查找或创建生成点
        SetupSpawnPoints(spawner);
    }
    
    private void SetupSpawnPoints(EnemySpawner spawner)
    {
        // 查找现有的生成点
        Transform spawnPointsHolder = transform.Find("SpawnPoints");
        
        if (spawnPointsHolder == null)
        {
            // 创建生成点容器
            spawnPointsHolder = new GameObject("SpawnPoints").transform;
            spawnPointsHolder.SetParent(transform);
            spawnPointsHolder.localPosition = Vector3.zero;
        }
        
        // 如果没有足够的生成点，创建默认的
        List<Transform> spawnPoints = new List<Transform>();
        foreach (Transform child in spawnPointsHolder)
        {
            spawnPoints.Add(child);
        }
        
        // 至少创建4个生成点
        int pointsToCreate = Mathf.Max(0, 4 - spawnPoints.Count);
        for (int i = 0; i < pointsToCreate; i++)
        {
            // 创建在房间四角的生成点
            GameObject point = new GameObject("SpawnPoint_" + (spawnPoints.Count + 1));
            point.transform.SetParent(spawnPointsHolder);
            
            // 根据索引放置在不同位置
            float x = (i % 2 == 0) ? -8f : 8f;
            float y = (i < 2) ? -4f : 4f;
            point.transform.localPosition = new Vector3(x, y, 0);
            
            spawnPoints.Add(point.transform);
        }
        
        // 更新敌人生成器的生成点
        spawner.spawnPoints = spawnPoints.ToArray();
        
        Debug.Log($"已设置 {spawnPoints.Count} 个敌人生成点");
    }
    
    [ContextMenu("应用房间设置到组件")]
    public void ApplySettings()
    {
        DungeonRoom room = GetComponent<DungeonRoom>();
        if (room != null)
        {
            room.roomName = roomName;
            room.roomID = roomID;
            room.spawnDelay = enemySpawnDelay;
            room.isStartRoom = isStartRoom;
            room.isEndRoom = isEndRoom;
            room.isBossRoom = isBossRoom;
        }
        
        RoomDoorConfiguration doorConfig = GetComponent<RoomDoorConfiguration>();
        if (doorConfig != null)
        {
            doorConfig.hasUpDoor = hasUpDoor;
            doorConfig.hasDownDoor = hasDownDoor;
            doorConfig.hasLeftDoor = hasLeftDoor;
            doorConfig.hasRightDoor = hasRightDoor;
            doorConfig.startLocked = startLocked;
            doorConfig.UpdateDoorObjects();
        }
        
        EnemySpawner spawner = GetComponentInChildren<EnemySpawner>();
        if (spawner != null)
        {
            spawner.roomID = roomID;
            spawner.maxEnemiesPerRoom = maxEnemies;
            spawner.spawnInterval = spawnInterval;
            spawner.enemyPrefabs = enemyPrefabs.ToArray();
        }
        
        Debug.Log("已更新组件设置");
    }
}

#if UNITY_EDITOR
[CustomEditor(typeof(RoomEnemySetup))]
public class RoomEnemySetupEditor : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();
        
        RoomEnemySetup setup = (RoomEnemySetup)target;
        
        EditorGUILayout.Space();
        if (GUILayout.Button("创建房间组件"))
        {
            setup.CreateRoomComponents();
        }
        
        if (GUILayout.Button("应用设置到组件"))
        {
            setup.ApplySettings();
        }
    }
}
#endif

#endif 