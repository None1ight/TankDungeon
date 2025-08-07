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
    
    [Header("警示特效配置")]
    public EnemySpawnWarningConfig warningConfig;
    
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
        End,        // 结束房间
        Shop,       // 商店房间
        Treasure    // 宝藏房间
    }
    
    private void Awake()
    {
        // 确保有默认配置
        if (difficultyConfig == null)
        {
            difficultyConfig = Resources.Load<EnemyDifficultyConfig>("DefaultEnemyDifficulty");
            
            // 如果Resources中也没有，则创建一个运行时默认配置
            if (difficultyConfig == null)
            {
                Debug.LogWarning($"房间 {roomID} 未找到Resources中的难度配置，创建运行时默认配置");
                difficultyConfig = EnemyDifficultyConfig.CreateDefaultConfig();
            }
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
            return;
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
        
        // 验证敌人预制体配置
        ValidateEnemyPrefabs();
        
        // 验证难度配置
        ValidateDifficultyConfig();
    }
    
    /// <summary>
    /// 验证敌人预制体配置
    /// </summary>
    private void ValidateEnemyPrefabs()
    {
        Debug.Log($"=== 房间 {roomID} 敌人预制体验证 ===");
        
        Dictionary<NetworkEnemy.EnemyType, int> enemyTypeCounts = new Dictionary<NetworkEnemy.EnemyType, int>();
        
        foreach (GameObject prefab in enemyPrefabs)
        {
            if (prefab == null)
            {
                Debug.LogWarning($"房间 {roomID} 存在空的敌人预制体引用");
                continue;
            }
            
            NetworkEnemy enemy = prefab.GetComponent<NetworkEnemy>();
            if (enemy == null)
            {
                Debug.LogWarning($"房间 {roomID} 预制体 {prefab.name} 缺少NetworkEnemy组件");
                continue;
            }
            
            // 统计敌人类型
            if (!enemyTypeCounts.ContainsKey(enemy.enemyType))
            {
                enemyTypeCounts[enemy.enemyType] = 0;
            }
            enemyTypeCounts[enemy.enemyType]++;
            
            Debug.Log($"✅ 预制体: {prefab.name} -> 类型: {enemy.enemyType}");
        }
        
        Debug.Log($"敌人类型统计:");
        foreach (var kvp in enemyTypeCounts)
        {
            Debug.Log($"  - {kvp.Key}: {kvp.Value} 个预制体");
        }
    }
    
    /// <summary>
    /// 验证难度配置
    /// </summary>
    private void ValidateDifficultyConfig()
    {
        if (difficultyConfig == null)
        {
            Debug.LogWarning($"房间 {roomID} 缺少难度配置");
            return;
        }
        
        Debug.Log($"=== 房间 {roomID} 难度配置验证 ===");
        Debug.Log($"基础权重:");
        Debug.Log($"  - Basic: {difficultyConfig.enemyTypeWeights.basicEnemyWeight}");
        Debug.Log($"  - Fast: {difficultyConfig.enemyTypeWeights.fastEnemyWeight}");
        Debug.Log($"  - Tank: {difficultyConfig.enemyTypeWeights.tankEnemyWeight}");
        Debug.Log($"  - Ranged: {difficultyConfig.enemyTypeWeights.rangedEnemyWeight}");
        Debug.Log($"  - Boss: {difficultyConfig.enemyTypeWeights.bossEnemyWeight}");
        
        // 测试权重选择10次
        Debug.Log($"权重选择测试 (10次):");
        for (int i = 0; i < 10; i++)
        {
            NetworkEnemy.EnemyType selectedType = difficultyConfig.GetRandomEnemyType();
            Debug.Log($"  测试 {i+1}: {selectedType}");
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
        
        // 检查房间是否应该生成敌人
        if (!ShouldSpawnEnemies())
            return;
        
        // 主机负责生成逻辑
        if (PhotonNetwork.IsMasterClient)
        {
            // 对于运行时生成的房间，直接调用方法而不是RPC
            if (photonView != null && photonView.ViewID != 0)
            {
                // 有效的PhotonView，使用RPC
                photonView.RPC("StartEnemySpawning", RpcTarget.All);
            }
            else
            {
                // 运行时生成的房间，直接调用本地方法，然后通过网络事件同步
                StartEnemySpawning();
                
                // 通过EnemyManager通知其他客户端
                if (EnemyManager.Instance != null && EnemyManager.Instance.photonView != null)
                {
                    EnemyManager.Instance.photonView.RPC("StartRoomSpawning", RpcTarget.Others, roomID);
                }
            }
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
    public void StartEnemySpawning()
    {
        if (spawningActive || roomCleared) return;
        
        // 检查是否为起始房间 - 起始房间不应该生成敌人
        DungeonRoom dungeonRoom = GetComponent<DungeonRoom>();
        if (dungeonRoom != null && dungeonRoom.isStartRoom)
        {
            Debug.Log($"房间 {roomID} 是起始房间，跳过敌人生成");
            return;
        }
        
        // 检查房间类型是否应该生成敌人
        if (!ShouldSpawnEnemiesForRoomType())
        {
            Debug.Log($"房间 {roomID} 类型为 {roomType}，跳过敌人生成");
            return;
        }
        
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
    public void StopEnemySpawning()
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
        // 获取房间类型配置
        EnemySpawnConfig spawnConfig = GetSpawnConfigForRoomType();
        
        Debug.Log($"房间 {roomID} ({roomType}) 开始生成敌人，配置：最大敌人={spawnConfig.maxEnemies}, 间隔={spawnConfig.spawnInterval}s");
        
        // 初始延迟
        yield return new WaitForSeconds(spawnDelay);
        
        int spawnedCount = 0;
        
        while (spawningActive && spawnedCount < spawnConfig.maxEnemies)
        {
            // 检查当前活跃敌人数量
            if (activeEnemies.Count < spawnConfig.maxEnemies)
            {
                SpawnSingleEnemyWithConfig(spawnConfig);
                spawnedCount++;
            }
            
            // 应用难度和房间类型调整的生成间隔
            float adjustedInterval = spawnConfig.spawnInterval / (difficultyConfig?.spawnRateMultiplier ?? 1f);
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
        
        // 获取Resources路径
        string resourcePath;
        
#if UNITY_EDITOR
        resourcePath = GetEnemyResourcePath(enemyPrefab);
#else
        resourcePath = GetEnemyResourcePathRuntime(enemyPrefab);
#endif
        
        if (string.IsNullOrEmpty(resourcePath))
        {
            Debug.LogError($"无法获取敌人预制体的Resources路径: {enemyPrefab.name}");
            return;
        }
        
        // 显示生成警示特效，然后生成敌人
        StartCoroutine(SpawnEnemyWithWarningLegacy(resourcePath, spawnPoint, enemyPrefab));
    }
    
    /// <summary>
    /// 带警示特效的敌人生成协程（旧版本方法）
    /// </summary>
    private IEnumerator SpawnEnemyWithWarningLegacy(string resourcePath, Transform spawnPoint, GameObject enemyPrefab)
    {
        // 显示警示特效并等待
        float waitTime = GetWarningTimeForRoomType();
        
        if (EnemySpawnWarningSystem.Instance != null)
        {
            // 应用房间类型特定的警示配置
            ApplyRoomSpecificWarningSettings();
            
            // 显示警示特效（不使用回调，直接等待时间）
            EnemySpawnWarningSystem.Instance.ShowSpawnWarning(spawnPoint.position);
        }
        
        // 等待警示时间
        yield return new WaitForSeconds(waitTime);
        
        // 现在生成敌人
        GameObject enemyObj = PhotonNetwork.Instantiate(
            resourcePath, 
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
        
        Debug.Log($"房间 {roomID} 生成敌人: {enemyPrefab.name}，位置: {spawnPoint.position}");
    }
    
    /// <summary>
    /// 根据房间配置生成单个敌人
    /// </summary>
    private void SpawnSingleEnemyWithConfig(EnemySpawnConfig config)
    {
        if (enemyPrefabs == null || enemyPrefabs.Length == 0) return;
        
        // 选择敌人类型（根据房间配置）
        GameObject enemyPrefab = SelectEnemyPrefabWithConfig(config);
        if (enemyPrefab == null) return;
        
        // 选择生成点
        Transform spawnPoint = SelectSpawnPoint();
        
        // 获取Resources路径
        string resourcePath;
        
#if UNITY_EDITOR
        resourcePath = GetEnemyResourcePath(enemyPrefab);
#else
        resourcePath = GetEnemyResourcePathRuntime(enemyPrefab);
#endif
        
        if (string.IsNullOrEmpty(resourcePath))
        {
            Debug.LogError($"无法获取敌人预制体的Resources路径: {enemyPrefab.name}");
            return;
        }
        
        // 显示生成警示特效，然后生成敌人
        StartCoroutine(SpawnEnemyWithWarning(resourcePath, spawnPoint, enemyPrefab, config));
    }
    
    /// <summary>
    /// 带警示特效的敌人生成协程
    /// </summary>
    private IEnumerator SpawnEnemyWithWarning(string resourcePath, Transform spawnPoint, GameObject enemyPrefab, EnemySpawnConfig config)
    {
        // 显示警示特效并等待
        float waitTime = GetWarningTimeForRoomType();
        
        if (EnemySpawnWarningSystem.Instance != null)
        {
            // 应用房间类型特定的警示配置
            ApplyRoomSpecificWarningSettings();
            
            // 显示警示特效（不使用回调，直接等待时间）
            EnemySpawnWarningSystem.Instance.ShowSpawnWarning(spawnPoint.position);
        }
        
        // 等待警示时间
        yield return new WaitForSeconds(waitTime);
        
        // 现在生成敌人
        GameObject enemyObj = PhotonNetwork.Instantiate(
            resourcePath, 
            spawnPoint.position, 
            spawnPoint.rotation
        );
        
        // 配置敌人
        NetworkEnemy enemy = enemyObj.GetComponent<NetworkEnemy>();
        if (enemy != null)
        {
            ConfigureSpawnedEnemyWithConfig(enemy, config);
            RegisterEnemy(enemy);
        }
        
        Debug.Log($"房间 {roomID} ({roomType}) 生成敌人: {enemyPrefab.name}，位置: {spawnPoint.position}");
    }
    
    /// <summary>
    /// 应用房间类型特定的警示设置
    /// </summary>
    private void ApplyRoomSpecificWarningSettings()
    {
        if (warningConfig != null && EnemySpawnWarningSystem.Instance != null)
        {
            var roomSettings = warningConfig.GetRoomTypeSettings(roomType);
            if (roomSettings != null)
            {
                // 应用房间特定的警示设置
                EnemySpawnWarningSystem.Instance.SetWarningDuration(roomSettings.roomWarningDuration);
                EnemySpawnWarningSystem.Instance.SetWarningColor(roomSettings.roomWarningColor);
                
                Debug.Log($"房间 {roomID} 应用特定警示配置: 颜色={roomSettings.roomWarningColor}, 持续时间={roomSettings.roomWarningDuration}s");
            }
            else
            {
                // 使用默认配置
                warningConfig.ApplyToWarningSystem();
                Debug.Log($"房间 {roomID} 使用默认警示配置");
            }
        }
    }
    
    /// <summary>
    /// 根据房间类型获取警示等待时间
    /// </summary>
    private float GetWarningTimeForRoomType()
    {
        if (warningConfig != null)
        {
            var roomSettings = warningConfig.GetRoomTypeSettings(roomType);
            if (roomSettings != null)
            {
                return roomSettings.roomWarningDuration;
            }
            return warningConfig.warningDuration;
        }
        
        // 默认根据房间类型返回不同的等待时间
        switch (roomType)
        {
            case RoomType.Boss:
                return 1f;
            case RoomType.Elite:
                return 0.7f;
            case RoomType.Normal:
            default:
                return 0.5f;
        }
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
    /// 根据房间配置选择敌人预制体
    /// </summary>
    private GameObject SelectEnemyPrefabWithConfig(EnemySpawnConfig config)
    {
        // 如果配置要求使用权重选择，则使用EnemyDifficultyConfig的权重系统
        if (config.useWeightedSelection)
        {
            if (difficultyConfig != null)
            {
                NetworkEnemy.EnemyType targetType = difficultyConfig.GetRandomEnemyType();
                
                // 查找对应类型的预制体
                foreach (GameObject prefab in enemyPrefabs)
                {
                    NetworkEnemy enemy = prefab.GetComponent<NetworkEnemy>();
                    if (enemy != null && enemy.enemyType == targetType)
                    {
                        Debug.Log($"房间 {roomID} 根据权重配置选择敌人类型: {targetType}");
                        return prefab;
                    }
                }
                
                Debug.LogWarning($"房间 {roomID} 未找到权重选择的敌人类型 {targetType} 的预制体，回退到随机选择");
            }
            else
            {
                Debug.LogWarning($"房间 {roomID} 缺少难度配置，无法使用权重选择");
            }
        }
        
        // 如果有指定的敌人类型偏好，使用偏好选择
        if (config.preferredEnemyTypes != null && config.preferredEnemyTypes.Length > 0)
        {
            // 优先选择配置中指定的敌人类型
            NetworkEnemy.EnemyType targetType = config.preferredEnemyTypes[
                UnityEngine.Random.Range(0, config.preferredEnemyTypes.Length)
            ];
            
            // 查找对应类型的预制体
            foreach (GameObject prefab in enemyPrefabs)
            {
                NetworkEnemy enemy = prefab.GetComponent<NetworkEnemy>();
                if (enemy != null && enemy.enemyType == targetType)
                {
                    Debug.Log($"房间 {roomID} 根据偏好配置选择敌人类型: {targetType}");
                    return prefab;
                }
            }
        }
        
        // 如果没找到指定类型，回退到默认选择
        Debug.Log($"房间 {roomID} 回退到默认随机选择");
        return SelectEnemyPrefab();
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
    /// 根据房间配置配置生成的敌人
    /// </summary>
    private void ConfigureSpawnedEnemyWithConfig(NetworkEnemy enemy, EnemySpawnConfig config)
    {
        // 设置房间ID
        enemy.spawnRoomID = roomID;
        
        // 应用难度配置
        if (difficultyConfig != null)
        {
            enemy.ApplyDifficultyConfig(difficultyConfig);
        }
        
        // 根据房间类型和配置设置特殊属性
        switch (roomType)
        {
            case RoomType.Normal:
                // 普通房间敌人无特殊设置
                break;
                
            case RoomType.Elite:
                // 精英房间的敌人有概率成为精英
                if (config.allowEliteEnemies && UnityEngine.Random.value < 0.7f)
                {
                    enemy.isEliteEnemy = true;
                    enemy.enemyLevel = Mathf.Max(enemy.enemyLevel, 2);
                }
                break;
                
            case RoomType.Boss:
                // Boss房间的敌人等级较高
                enemy.enemyLevel = Mathf.Max(enemy.enemyLevel, 5);
                break;
        }
        
        Debug.Log($"配置敌人: 房间{roomID}({roomType}), 敌人类型:{enemy.enemyType}, 等级:{enemy.enemyLevel}, 精英:{enemy.isEliteEnemy}");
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
        // 如果房间已经被标记为清理完成，直接返回
        if (roomCleared) return;
        
        // 检查是否还有活跃的敌人
        if (activeEnemies.Count == 0)
        {
            // 如果没有敌人且还在生成，先停止生成
            if (spawningActive)
            {
                Debug.Log($"房间 {roomID} 没有活跃敌人，停止生成");
                StopEnemySpawning();
            }
            
            // 标记房间为已清理
            if (PhotonNetwork.IsMasterClient)
            {
                string masterName = PhotonNetwork.LocalPlayer?.NickName ?? "主机";
                Debug.Log($"🎯 主机 {masterName} 准备发送房间清理RPC - 房间ID: {roomID}");
                Debug.Log($"   - PhotonView存在: {photonView != null}");
                Debug.Log($"   - PhotonView ID: {(photonView != null ? photonView.ViewID.ToString() : "NULL")}");
                Debug.Log($"   - PhotonView是我的: {(photonView != null ? photonView.IsMine : false)}");
                Debug.Log($"   - 当前房间玩家数: {PhotonNetwork.CurrentRoom?.PlayerCount ?? 0}");
                
                if (photonView != null)
                {
                    try
                    {
                        // 发送RPC给所有玩家
                        photonView.RPC("MarkRoomCleared", RpcTarget.All);
                        Debug.Log($"✅ 主机 {masterName} 成功发送房间清理RPC");
                        
                        // 记录发送给谁
                        if (PhotonNetwork.CurrentRoom != null)
                        {
                            foreach (var player in PhotonNetwork.CurrentRoom.Players.Values)
                            {
                                Debug.Log($"   📤 发送给玩家: {player.NickName} (ID: {player.ActorNumber})");
                            }
                        }
                    }
                    catch (System.Exception e)
                    {
                        Debug.LogError($"❌ 主机 {masterName} 发送房间清理RPC失败: {e.Message}");
                    }
                }
                else
                {
                    Debug.LogError($"❌ 主机 {masterName} PhotonView为空，无法发送RPC！");
                }
            }
            else
            {
                string clientName = PhotonNetwork.LocalPlayer?.NickName ?? "客户端";
                Debug.Log($"⚠️ 客户端 {clientName} 检测到房间清理，但不是主机，等待主机RPC...");
                
                // 启动超时检测，如果5秒内没收到RPC则报告问题
                StartCoroutine(WaitForRoomClearRPC());
            }
        }
    }
    
    /// <summary>
    /// 标记房间已清理
    /// </summary>
    [PunRPC]
    private void MarkRoomCleared()
    {
        string playerName = PhotonNetwork.IsConnected && PhotonNetwork.LocalPlayer != null 
            ? PhotonNetwork.LocalPlayer.NickName 
            : "单机玩家";
            
        Debug.Log($"🏆 玩家 {playerName} 收到房间清理RPC - 房间ID: {roomID}");
        
        roomCleared = true;
        
        // 检查是否有订阅者
        if (OnRoomCleared != null)
        {
            Debug.Log($"🎯 玩家 {playerName} 触发OnRoomCleared事件 - 订阅者数量: {OnRoomCleared.GetInvocationList().Length}");
            OnRoomCleared?.Invoke(roomID);
        }
        else
        {
            Debug.LogWarning($"⚠️ 玩家 {playerName} OnRoomCleared事件没有订阅者！");
        }
        
        Debug.Log($"✅ 玩家 {playerName} 房间 {roomID} 已清理完毕");
    }
    
    /// <summary>
    /// 客户端等待房间清理RPC的超时检测
    /// </summary>
    private System.Collections.IEnumerator WaitForRoomClearRPC()
    {
        string clientName = PhotonNetwork.LocalPlayer?.NickName ?? "客户端";
        float startTime = Time.time;
        float timeoutSeconds = 5f;
        
        Debug.Log($"⏰ 客户端 {clientName} 开始等待房间清理RPC，超时时间: {timeoutSeconds}秒");
        
        // 等待直到房间被标记为清理完成，或者超时
        while (!roomCleared && (Time.time - startTime) < timeoutSeconds)
        {
            yield return new WaitForSeconds(0.1f);
        }
        
        if (roomCleared)
        {
            Debug.Log($"✅ 客户端 {clientName} 成功收到房间清理RPC，用时: {Time.time - startTime:F2}秒");
        }
        else
        {
            Debug.LogError($"❌ 客户端 {clientName} 等待房间清理RPC超时！");
            Debug.LogError($"   - 等待时间: {timeoutSeconds}秒");
            Debug.LogError($"   - 网络连接状态: {PhotonNetwork.IsConnected}");
            Debug.LogError($"   - 在房间内: {PhotonNetwork.InRoom}");
            Debug.LogError($"   - PhotonView存在: {photonView != null}");
            Debug.LogError($"   - PhotonView ID: {(photonView != null ? photonView.ViewID.ToString() : "NULL")}");
            
            // 诊断网络问题
            DiagnoseNetworkIssue();
        }
    }
    
    /// <summary>
    /// 诊断网络问题
    /// </summary>
    private void DiagnoseNetworkIssue()
    {
        string clientName = PhotonNetwork.LocalPlayer?.NickName ?? "客户端";
        Debug.LogError($"🔍 客户端 {clientName} 网络问题诊断:");
        
        // 检查基本网络状态
        Debug.LogError($"   📡 网络状态:");
        Debug.LogError($"      - IsConnected: {PhotonNetwork.IsConnected}");
        Debug.LogError($"      - InRoom: {PhotonNetwork.InRoom}");
        Debug.LogError($"      - ConnectionState: {PhotonNetwork.NetworkClientState}");
        Debug.LogError($"      - IsMasterClient: {PhotonNetwork.IsMasterClient}");
        
        // 检查房间信息
        if (PhotonNetwork.CurrentRoom != null)
        {
            Debug.LogError($"   🏠 房间信息:");
            Debug.LogError($"      - 房间名: {PhotonNetwork.CurrentRoom.Name}");
            Debug.LogError($"      - 玩家数量: {PhotonNetwork.CurrentRoom.PlayerCount}");
            Debug.LogError($"      - 最大玩家数: {PhotonNetwork.CurrentRoom.MaxPlayers}");
            
            Debug.LogError($"   👥 房间内玩家:");
            foreach (var player in PhotonNetwork.CurrentRoom.Players.Values)
            {
                Debug.LogError($"      - {player.NickName} (ID: {player.ActorNumber}, IsMaster: {player.IsMasterClient})");
            }
        }
        else
        {
            Debug.LogError($"   ❌ CurrentRoom为空！");
        }
        
        // 检查PhotonView
        Debug.LogError($"   🌐 PhotonView状态:");
        Debug.LogError($"      - photonView存在: {photonView != null}");
        if (photonView != null)
        {
            Debug.LogError($"      - ViewID: {photonView.ViewID}");
            Debug.LogError($"      - IsMine: {photonView.IsMine}");
            Debug.LogError($"      - OwnerActorNr: {photonView.OwnerActorNr}");
            Debug.LogError($"      - ObservedComponents数量: {photonView.ObservedComponents.Count}");
        }
        
        // 检查RoomEnemyController实例
        var allRoomControllers = FindObjectsOfType<RoomEnemyController>();
        Debug.LogError($"   🏗️ 场景中RoomEnemyController数量: {allRoomControllers.Length}");
        for (int i = 0; i < allRoomControllers.Length; i++)
        {
            var controller = allRoomControllers[i];
            Debug.LogError($"      [{i}] GameObject: {controller.gameObject.name}, Active: {controller.gameObject.activeInHierarchy}");
        }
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
    /// 判断房间是否应该生成敌人
    /// </summary>
    private bool ShouldSpawnEnemies()
    {
        // 房间已清理，不生成敌人
        if (roomCleared)
        {
            Debug.Log($"房间 {roomID} 已清理，跳过敌人生成");
            return false;
        }
        
        return ShouldSpawnEnemiesForRoomType();
    }
    
    /// <summary>
    /// 根据房间类型判断是否应该生成敌人
    /// </summary>
    private bool ShouldSpawnEnemiesForRoomType()
    {
        switch (roomType)
        {
            case RoomType.Normal:
            case RoomType.Elite:
            case RoomType.Boss:
                Debug.Log($"房间 {roomID} 类型为 {roomType}，开始生成敌人");
                return true;
                
            case RoomType.Start:
            case RoomType.End:
            case RoomType.Shop:
            case RoomType.Treasure:
                Debug.Log($"房间 {roomID} 类型为 {roomType}，不生成敌人");
                return false;
                
            default:
                Debug.Log($"房间 {roomID} 未知类型 {roomType}，不生成敌人");
                return false;
        }
    }
    
    /// <summary>
    /// 根据房间类型获取敌人生成配置
    /// </summary>
    private EnemySpawnConfig GetSpawnConfigForRoomType()
    {
        switch (roomType)
        {
            case RoomType.Start:
                // 起始房间不生成敌人
                return new EnemySpawnConfig
                {
                    maxEnemies = 0,
                    spawnInterval = 0f,
                    allowEliteEnemies = false,
                    preferredEnemyTypes = null,
                    useWeightedSelection = false
                };
                
            case RoomType.Normal:
                return new EnemySpawnConfig
                {
                    maxEnemies = this.maxEnemies,
                    spawnInterval = 2f,
                    allowEliteEnemies = false,
                    preferredEnemyTypes = null, // 移除限制，使用权重配置
                    useWeightedSelection = true
                };
                
            case RoomType.Elite:
                return new EnemySpawnConfig
                {
                    maxEnemies = Mathf.Max(2, this.maxEnemies - 2), // 精英房间敌人数量稍少但更强
                    spawnInterval = 3f,
                    allowEliteEnemies = true,
                    preferredEnemyTypes = new[] { NetworkEnemy.EnemyType.Tank, NetworkEnemy.EnemyType.Ranged, NetworkEnemy.EnemyType.Fast },
                    useWeightedSelection = false // 精英房间使用指定类型
                };
                
            case RoomType.Boss:
                return new EnemySpawnConfig
                {
                    maxEnemies = 1, // Boss房间通常只有一个Boss
                    spawnInterval = 0f,
                    allowEliteEnemies = true,
                    preferredEnemyTypes = new[] { NetworkEnemy.EnemyType.Boss },
                    useWeightedSelection = false
                };
                
            case RoomType.Shop:
            case RoomType.Treasure:
                // 商店和宝藏房间不生成敌人
                return new EnemySpawnConfig
                {
                    maxEnemies = 0,
                    spawnInterval = 0f,
                    allowEliteEnemies = false,
                    preferredEnemyTypes = null,
                    useWeightedSelection = false
                };
                
            default:
                return new EnemySpawnConfig
                {
                    maxEnemies = this.maxEnemies,
                    spawnInterval = 2f,
                    allowEliteEnemies = false,
                    preferredEnemyTypes = null, // 移除限制，使用权重配置
                    useWeightedSelection = true
                };
        }
    }
    
    /// <summary>
    /// 敌人生成配置结构
    /// </summary>
    private class EnemySpawnConfig
    {
        public int maxEnemies;
        public float spawnInterval;
        public bool allowEliteEnemies;
        public NetworkEnemy.EnemyType[] preferredEnemyTypes;
        public bool useWeightedSelection = false; // 是否使用权重配置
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
    
    /// <summary>
    /// 获取敌人预制体在Resources文件夹中的路径（仅在编辑器中可用）
    /// </summary>
#if UNITY_EDITOR
    private string GetEnemyResourcePath(GameObject enemyPrefab)
    {
        if (enemyPrefab == null) return null;
        
        // 获取预制体的完整路径
        string assetPath = UnityEditor.AssetDatabase.GetAssetPath(enemyPrefab);
        
        if (string.IsNullOrEmpty(assetPath))
        {
            Debug.LogError($"无法获取预制体路径: {enemyPrefab.name}");
            return null;
        }
        
        // 检查是否在Resources文件夹中
        int resourcesIndex = assetPath.IndexOf("Resources/");
        if (resourcesIndex == -1)
        {
            Debug.LogError($"预制体不在Resources文件夹中: {assetPath}");
            return null;
        }
        
        // 提取Resources路径（去除Assets/...Resources/前缀和.prefab后缀）
        string resourcePath = assetPath.Substring(resourcesIndex + "Resources/".Length);
        if (resourcePath.EndsWith(".prefab"))
        {
            resourcePath = resourcePath.Substring(0, resourcePath.Length - ".prefab".Length);
        }
        
        Debug.Log($"敌人预制体Resources路径: {resourcePath} (来源: {assetPath})");
        return resourcePath;
    }
#endif
    
    /// <summary>
    /// 运行时版本的获取Resources路径（不使用编辑器API）
    /// </summary>
    private string GetEnemyResourcePathRuntime(GameObject enemyPrefab)
    {
        if (enemyPrefab == null) return null;
        
        // 在运行时，我们需要预先配置好的路径映射
        // 或者使用预制体名称在Resources中查找
        string prefabName = enemyPrefab.name;
        
        // 尝试常见的敌人预制体路径（根据你的文件夹结构）
        string[] possiblePaths = {
            $"Prefabs/Enemy/{prefabName}",      // Assets/Resources/Prefabs/Enemy/
            $"Enemy/{prefabName}",              // Assets/Resources/Enemy/
            $"Enemies/{prefabName}",            // Assets/Resources/Enemies/
            prefabName                          // 直接在Resources根目录
        };
        
        foreach (string path in possiblePaths)
        {
            GameObject testLoad = Resources.Load<GameObject>(path);
            if (testLoad != null)
            {
                Debug.Log($"✅ 找到敌人预制体路径: {path}");
                return path;
            }
            else
            {
                Debug.Log($"🔍 尝试路径失败: {path}");
            }
        }
        
        Debug.LogError($"❌ 无法在Resources中找到敌人预制体: {prefabName}");
        Debug.LogError($"请确保预制体位于以下路径之一：");
        foreach (string path in possiblePaths)
        {
            Debug.LogError($"  - Assets/Resources/{path}.prefab");
        }
        
        return null;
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