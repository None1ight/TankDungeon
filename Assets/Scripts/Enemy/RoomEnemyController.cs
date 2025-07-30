using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Photon.Pun;
using System;

/// <summary>
/// 房间敌人控制器 - 负责单个房间内的敌人生成、管理和状态控制
/// </summary>
public class RoomEnemyController : MonoBehaviourPun
{
    [Header("房间设置")]
    public int roomID = -1;
    public RoomType roomType = RoomType.Normal;
    
    [Header("敌人配置")]
    public GameObject[] enemyPrefabs;
    public Transform[] spawnPoints;
    public int maxEnemies = 5;
    public float spawnDelay = 1f;
    public float spawnInterval = 3f;
    
    [Header("房间状态")]
    public bool playerInRoom = false;
    public bool roomCleared = false;
    public bool spawningActive = false;
    
    [Header("难度配置")]
    public EnemyDifficultyConfig difficultyConfig;
    
    // 私有状态
    private List<NetworkEnemy> activeEnemies = new List<NetworkEnemy>();
    private Coroutine spawnCoroutine;
    private bool initialized = false;
    
    // 事件
    public static event Action<int> OnRoomCleared;
    public static event Action<int, int> OnEnemyCountChanged;
    
    public enum RoomType
    {
        Normal,     // 普通房间
        Elite,      // 精英房间
        Boss,       // Boss房间
        Start,      // 起始房间
        End         // 结束房间
    }
    
    private void Awake()
    {
        // 确保有默认配置
        if (difficultyConfig == null)
        {
            difficultyConfig = Resources.Load<EnemyDifficultyConfig>("DefaultEnemyDifficulty");
        }
    }
    
    private void Start()
    {
        if (!initialized)
        {
            Initialize();
        }
    }
    
    /// <summary>
    /// 初始化房间敌人控制器
    /// </summary>
    private void Initialize()
    {
        // 验证配置
        ValidateConfiguration();
        
        // 根据房间类型调整配置
        AdjustConfigurationForRoomType();
        
        // 注册到管理器
        if (EnemyManager.Instance != null)
        {
            EnemyManager.Instance.RegisterRoomController(this);
        }
        
        initialized = true;
        Debug.Log($"房间 {roomID} 敌人控制器初始化完成，类型: {roomType}");
    }
    
    /// <summary>
    /// 验证配置完整性
    /// </summary>
    private void ValidateConfiguration()
    {
        if (enemyPrefabs == null || enemyPrefabs.Length == 0)
        {
            Debug.LogWarning($"房间 {roomID} 没有配置敌人预制体");
        }
        
        if (spawnPoints == null || spawnPoints.Length == 0)
        {
            Debug.LogWarning($"房间 {roomID} 没有配置生成点，使用当前位置");
            spawnPoints = new Transform[] { transform };
        }
        
        if (maxEnemies <= 0)
        {
            maxEnemies = 3;
            Debug.LogWarning($"房间 {roomID} 最大敌人数量无效，设置为默认值: {maxEnemies}");
        }
    }
    
    /// <summary>
    /// 根据房间类型调整配置
    /// </summary>
    private void AdjustConfigurationForRoomType()
    {
        switch (roomType)
        {
            case RoomType.Elite:
                maxEnemies = Mathf.RoundToInt(maxEnemies * 1.5f);
                spawnInterval *= 0.8f; // 生成更快
                break;
                
            case RoomType.Boss:
                maxEnemies = Mathf.Min(maxEnemies, 2); // Boss房间敌人较少
                spawnInterval *= 2f; // 生成较慢
                break;
                
            case RoomType.Start:
                maxEnemies = 0; // 起始房间无敌人
                break;
                
            case RoomType.End:
                maxEnemies = Mathf.RoundToInt(maxEnemies * 2f); // 终点房间敌人较多
                break;
        }
    }
    
    /// <summary>
    /// 玩家进入房间
    /// </summary>
    public void OnPlayerEnterRoom()
    {
        if (playerInRoom) return;
        
        playerInRoom = true;
        
        // 起始房间和已清理房间不生成敌人
        if (roomType == RoomType.Start || roomCleared)
            return;
        
        // 主机负责生成逻辑
        if (PhotonNetwork.IsMasterClient)
        {
            photonView.RPC("StartEnemySpawning", RpcTarget.All);
        }
        
        Debug.Log($"玩家进入房间 {roomID}");
    }
    
    /// <summary>
    /// 玩家离开房间
    /// </summary>
    public void OnPlayerExitRoom()
    {
        playerInRoom = false;
        
        // 停止生成（但不清理已有敌人）
        if (PhotonNetwork.IsMasterClient && spawningActive)
        {
            photonView.RPC("StopEnemySpawning", RpcTarget.All);
        }
        
        Debug.Log($"玩家离开房间 {roomID}");
    }
    
    /// <summary>
    /// 开始敌人生成
    /// </summary>
    [PunRPC]
    private void StartEnemySpawning()
    {
        if (spawningActive || roomCleared) return;
        
        spawningActive = true;
        
        if (PhotonNetwork.IsMasterClient)
        {
            spawnCoroutine = StartCoroutine(SpawnEnemiesCoroutine());
        }
        
        Debug.Log($"房间 {roomID} 开始生成敌人");
    }
    
    /// <summary>
    /// 停止敌人生成
    /// </summary>
    [PunRPC]
    private void StopEnemySpawning()
    {
        spawningActive = false;
        
        if (spawnCoroutine != null)
        {
            StopCoroutine(spawnCoroutine);
            spawnCoroutine = null;
        }
        
        Debug.Log($"房间 {roomID} 停止生成敌人");
    }
    
    /// <summary>
    /// 敌人生成协程
    /// </summary>
    private IEnumerator SpawnEnemiesCoroutine()
    {
        // 初始延迟
        yield return new WaitForSeconds(spawnDelay);
        
        int spawnedCount = 0;
        
        while (spawningActive && spawnedCount < maxEnemies)
        {
            // 检查当前活跃敌人数量
            if (activeEnemies.Count < maxEnemies)
            {
                SpawnSingleEnemy();
                spawnedCount++;
            }
            
            // 应用难度调整的生成间隔
            float adjustedInterval = spawnInterval / (difficultyConfig?.spawnRateMultiplier ?? 1f);
            yield return new WaitForSeconds(adjustedInterval);
        }
        
        Debug.Log($"房间 {roomID} 完成敌人生成，总计: {spawnedCount}");
    }
    
    /// <summary>
    /// 生成单个敌人
    /// </summary>
    private void SpawnSingleEnemy()
    {
        if (enemyPrefabs == null || enemyPrefabs.Length == 0) return;
        
        // 选择敌人类型
        GameObject enemyPrefab = SelectEnemyPrefab();
        if (enemyPrefab == null) return;
        
        // 选择生成点
        Transform spawnPoint = SelectSpawnPoint();
        
        // 网络实例化
        GameObject enemyObj = PhotonNetwork.Instantiate(
            enemyPrefab.name, 
            spawnPoint.position, 
            spawnPoint.rotation
        );
        
        // 配置敌人
        NetworkEnemy enemy = enemyObj.GetComponent<NetworkEnemy>();
        if (enemy != null)
        {
            ConfigureSpawnedEnemy(enemy);
            RegisterEnemy(enemy);
        }
        
        Debug.Log($"房间 {roomID} 生成敌人: {enemyPrefab.name}");
    }
    
    /// <summary>
    /// 选择敌人预制体
    /// </summary>
    private GameObject SelectEnemyPrefab()
    {
        if (difficultyConfig != null)
        {
            // 使用难度配置选择敌人类型
            NetworkEnemy.EnemyType targetType = difficultyConfig.GetRandomEnemyType();
            
            // 查找对应类型的预制体
            foreach (GameObject prefab in enemyPrefabs)
            {
                NetworkEnemy enemy = prefab.GetComponent<NetworkEnemy>();
                if (enemy != null && enemy.enemyType == targetType)
                {
                    return prefab;
                }
            }
        }
        
        // 默认随机选择
        return enemyPrefabs[UnityEngine.Random.Range(0, enemyPrefabs.Length)];
    }
    
    /// <summary>
    /// 选择生成点
    /// </summary>
    private Transform SelectSpawnPoint()
    {
        // 简单随机选择，可以扩展为更智能的选择算法
        return spawnPoints[UnityEngine.Random.Range(0, spawnPoints.Length)];
    }
    
    /// <summary>
    /// 配置生成的敌人
    /// </summary>
    private void ConfigureSpawnedEnemy(NetworkEnemy enemy)
    {
        // 设置房间ID
        enemy.spawnRoomID = roomID;
        
        // 应用难度配置
        if (difficultyConfig != null)
        {
            enemy.ApplyDifficultyConfig(difficultyConfig);
        }
        
        // 根据房间类型设置特殊属性
        switch (roomType)
        {
            case RoomType.Elite:
                enemy.isEliteEnemy = true;
                break;
                
            case RoomType.Boss:
                enemy.enemyLevel = Mathf.Max(enemy.enemyLevel, 5);
                break;
        }
    }
    
    /// <summary>
    /// 注册敌人
    /// </summary>
    public void RegisterEnemy(NetworkEnemy enemy)
    {
        if (!activeEnemies.Contains(enemy))
        {
            activeEnemies.Add(enemy);
            enemy.OnEnemyDeath += OnEnemyDied;
            
            OnEnemyCountChanged?.Invoke(roomID, activeEnemies.Count);
            Debug.Log($"房间 {roomID} 注册敌人，当前数量: {activeEnemies.Count}");
        }
    }
    
    /// <summary>
    /// 注销敌人
    /// </summary>
    public void UnregisterEnemy(NetworkEnemy enemy)
    {
        if (activeEnemies.Contains(enemy))
        {
            activeEnemies.Remove(enemy);
            enemy.OnEnemyDeath -= OnEnemyDied;
            
            OnEnemyCountChanged?.Invoke(roomID, activeEnemies.Count);
            
            // 检查房间是否清理完毕
            CheckRoomCleared();
            
            Debug.Log($"房间 {roomID} 注销敌人，剩余数量: {activeEnemies.Count}");
        }
    }
    
    /// <summary>
    /// 处理敌人死亡事件
    /// </summary>
    private void OnEnemyDied(NetworkEnemy enemy)
    {
        UnregisterEnemy(enemy);
    }
    
    /// <summary>
    /// 检查房间是否已清理
    /// </summary>
    private void CheckRoomCleared()
    {
        if (!roomCleared && activeEnemies.Count == 0 && !spawningActive)
        {
            photonView.RPC("MarkRoomCleared", RpcTarget.All);
        }
    }
    
    /// <summary>
    /// 标记房间已清理
    /// </summary>
    [PunRPC]
    private void MarkRoomCleared()
    {
        roomCleared = true;
        OnRoomCleared?.Invoke(roomID);
        Debug.Log($"房间 {roomID} 已清理完毕");
    }
    
    /// <summary>
    /// 强制清理所有敌人
    /// </summary>
    public void ClearAllEnemies()
    {
        if (PhotonNetwork.IsMasterClient)
        {
            photonView.RPC("ClearAllEnemiesRPC", RpcTarget.All);
        }
    }
    
    /// <summary>
    /// 清理所有敌人RPC
    /// </summary>
    [PunRPC]
    private void ClearAllEnemiesRPC()
    {
        StopEnemySpawning();
        
        // 销毁所有活跃敌人
        for (int i = activeEnemies.Count - 1; i >= 0; i--)
        {
            if (activeEnemies[i] != null)
            {
                if (PhotonNetwork.IsMasterClient)
                {
                    PhotonNetwork.Destroy(activeEnemies[i].gameObject);
                }
            }
        }
        
        activeEnemies.Clear();
        OnEnemyCountChanged?.Invoke(roomID, 0);
    }
    
    /// <summary>
    /// 获取当前敌人数量
    /// </summary>
    public int GetCurrentEnemyCount()
    {
        return activeEnemies.Count;
    }
    
    /// <summary>
    /// 房间是否已清理
    /// </summary>
    public bool IsRoomCleared()
    {
        return roomCleared || (activeEnemies.Count == 0 && !spawningActive);
    }
    
    /// <summary>
    /// 更新难度配置
    /// </summary>
    public void UpdateDifficultyConfig(EnemyDifficultyConfig newConfig)
    {
        difficultyConfig = newConfig;
        
        // 应用到已有敌人
        foreach (NetworkEnemy enemy in activeEnemies)
        {
            if (enemy != null)
            {
                enemy.ApplyDifficultyConfig(difficultyConfig);
            }
        }
    }
    
    private void OnDestroy()
    {
        // 清理事件订阅
        foreach (NetworkEnemy enemy in activeEnemies)
        {
            if (enemy != null)
            {
                enemy.OnEnemyDeath -= OnEnemyDied;
            }
        }
        
        // 从管理器注销
        if (EnemyManager.Instance != null)
        {
            EnemyManager.Instance.UnregisterRoomController(this);
        }
    }
} 