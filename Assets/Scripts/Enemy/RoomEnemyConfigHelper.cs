using UnityEngine;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// 房间敌人配置辅助器 - 简化房间敌人生成的配置管理
/// </summary>
[System.Serializable]
public class RoomEnemyConfigHelper : MonoBehaviour
{
    [Header("快速配置")]
    [Tooltip("房间类型，会自动应用对应的预设配置")]
    public RoomType quickRoomType = RoomType.Normal;
    
    [Tooltip("敌人强度等级 (1-10)")]
    [Range(1, 10)]
    public int enemyStrengthLevel = 1;
    
    [Tooltip("是否自动配置生成点")]
    public bool autoCreateSpawnPoints = true;
    
    [Tooltip("生成点数量")]
    [Range(1, 10)]
    public int spawnPointCount = 4;
    
    [Header("敌人类型配置")]
    [Tooltip("基础敌人权重")]
    [Range(0f, 1f)]
    public float basicEnemyWeight = 0.4f;
    
    [Tooltip("快速敌人权重")]
    [Range(0f, 1f)]
    public float fastEnemyWeight = 0.3f;
    
    [Tooltip("坦克敌人权重")]
    [Range(0f, 1f)]
    public float tankEnemyWeight = 0.2f;
    
    [Tooltip("远程敌人权重")]
    [Range(0f, 1f)]
    public float rangedEnemyWeight = 0.1f;
    
    [Tooltip("Boss敌人权重")]
    [Range(0f, 1f)]
    public float bossEnemyWeight = 0.0f;
    
    [Header("高级设置")]
    public bool useCustomSettings = false;
    
    [System.Serializable]
    public class CustomRoomSettings
    {
        public int maxEnemies = 5;
        public float spawnDelay = 1f;
        public float spawnInterval = 3f;
        public GameObject[] specificEnemyPrefabs;
        public EnemyDifficultyConfig customDifficultyConfig;
    }
    
    public CustomRoomSettings customSettings = new CustomRoomSettings();
    
    // 生成点范围常量
    private const float SPAWN_X_RANGE = 12f;
    private const float SPAWN_Y_RANGE = 6f;
    
    public enum RoomType
    {
        Normal,     // 普通房间 - 平衡的敌人配置
        Easy,       // 简单房间 - 较少较弱的敌人
        Hard,       // 困难房间 - 较多较强的敌人
        Boss,       // Boss房间 - 单个Boss
        Horde,      // 群体房间 - 大量弱敌
        Mixed,      // 混合房间 - 各种类型敌人
        Sniper,     // 狙击房间 - 主要是远程敌人
        Tank,       // 坦克房间 - 主要是坦克敌人
        Speed       // 速度房间 - 主要是快速敌人
    }
    
    private RoomEnemyController roomController;
    
    private void Awake()
    {
        roomController = GetComponent<RoomEnemyController>();
        if (roomController == null)
        {
            Debug.LogError($"RoomEnemyConfigHelper需要RoomEnemyController组件！GameObject: {name}");
        }
    }
    
    private void Start()
    {
        if (Application.isPlaying)
        {
            ApplyConfiguration();
        }
    }
    
    /// <summary>
    /// 应用配置到房间控制器
    /// </summary>
    [ContextMenu("应用配置")]
    public void ApplyConfiguration()
    {
        if (roomController == null)
        {
            roomController = GetComponent<RoomEnemyController>();
            if (roomController == null)
            {
                Debug.LogError("找不到RoomEnemyController组件");
                return;
            }
        }
        
        if (useCustomSettings)
        {
            ApplyCustomSettings();
        }
        else
        {
            ApplyQuickSettings();
        }
        
        // 自动创建生成点
        if (autoCreateSpawnPoints)
        {
            CreateSpawnPoints();
        }
        
        // 应用难度配置
        ApplyDifficultySettings();
        
        Debug.Log($"已应用配置到房间 {name} - 类型: {quickRoomType}, 强度: {enemyStrengthLevel}");
    }
    
    /// <summary>
    /// 应用快速设置
    /// </summary>
    private void ApplyQuickSettings()
    {
        var preset = GetRoomPreset(quickRoomType);
        
        roomController.maxEnemies = Mathf.RoundToInt(preset.baseMaxEnemies * GetStrengthMultiplier());
        roomController.spawnDelay = preset.baseSpawnDelay;
        roomController.spawnInterval = preset.baseSpawnInterval / GetStrengthMultiplier();
        
        // 设置房间类型
        roomController.roomType = ConvertToRoomControllerType(quickRoomType);
        
        // 应用敌人预制体
        ApplyEnemyPrefabs(preset);
    }
    
    /// <summary>
    /// 应用自定义设置
    /// </summary>
    private void ApplyCustomSettings()
    {
        roomController.maxEnemies = customSettings.maxEnemies;
        roomController.spawnDelay = customSettings.spawnDelay;
        roomController.spawnInterval = customSettings.spawnInterval;
        
        if (customSettings.specificEnemyPrefabs != null && customSettings.specificEnemyPrefabs.Length > 0)
        {
            roomController.enemyPrefabs = customSettings.specificEnemyPrefabs;
        }
        
        if (customSettings.customDifficultyConfig != null)
        {
            roomController.difficultyConfig = customSettings.customDifficultyConfig;
        }
    }
    
    /// <summary>
    /// 应用敌人预制体
    /// </summary>
    private void ApplyEnemyPrefabs(RoomPreset preset)
    {
        List<GameObject> selectedPrefabs = new List<GameObject>();
        
        // 根据权重和房间类型选择敌人预制体
        var availablePrefabs = FindAvailableEnemyPrefabs();
        
        foreach (var prefab in availablePrefabs)
        {
            var networkEnemy = prefab.GetComponent<NetworkEnemy>();
            if (networkEnemy == null) continue;
            
            float weight = GetEnemyTypeWeight(networkEnemy.enemyType, preset);
            
            if (weight > 0 && Random.Range(0f, 1f) < weight)
            {
                selectedPrefabs.Add(prefab);
            }
        }
        
        // 确保至少有一个敌人预制体
        if (selectedPrefabs.Count == 0 && availablePrefabs.Count > 0)
        {
            selectedPrefabs.Add(availablePrefabs[0]);
        }
        
        roomController.enemyPrefabs = selectedPrefabs.ToArray();
    }
    
    /// <summary>
    /// 获取敌人类型权重
    /// </summary>
    private float GetEnemyTypeWeight(NetworkEnemy.EnemyType enemyType, RoomPreset preset)
    {
        float baseWeight = enemyType switch
        {
            NetworkEnemy.EnemyType.Basic => basicEnemyWeight,
            NetworkEnemy.EnemyType.Fast => fastEnemyWeight,
            NetworkEnemy.EnemyType.Tank => tankEnemyWeight,
            NetworkEnemy.EnemyType.Ranged => rangedEnemyWeight,
            NetworkEnemy.EnemyType.Boss => bossEnemyWeight,
            _ => 0f
        };
        
        // 应用房间类型修正
        return baseWeight * preset.GetTypeMultiplier(enemyType);
    }
    
    /// <summary>
    /// 创建生成点
    /// </summary>
    private void CreateSpawnPoints()
    {
        // 清除现有生成点
        if (roomController.spawnPoints != null)
        {
            for (int i = 0; i < roomController.spawnPoints.Length; i++)
            {
                if (roomController.spawnPoints[i] != null)
                {
                    DestroyImmediate(roomController.spawnPoints[i].gameObject);
                }
            }
        }
        
        roomController.spawnPoints = new Transform[spawnPointCount];
        
        // 创建新的生成点
        for (int i = 0; i < spawnPointCount; i++)
        {
            GameObject spawnPoint = new GameObject($"SpawnPoint_{i + 1}");
            spawnPoint.transform.SetParent(transform);
            
            // 在房间周围随机分布生成点
            Vector3 randomPos = GetRandomSpawnPosition(i, spawnPointCount);
            spawnPoint.transform.localPosition = randomPos;
            
            roomController.spawnPoints[i] = spawnPoint.transform;
            
            // 添加视觉标识
            var gizmo = spawnPoint.AddComponent<SpawnPointGizmo>();
            gizmo.gizmoColor = Color.red;
        }
    }
    
    /// <summary>
    /// 获取随机生成位置
    /// </summary>
    private Vector3 GetRandomSpawnPosition(int index, int totalCount)
    {
        // 在指定矩形区域内随机分布
        float x = Random.Range(-SPAWN_X_RANGE, SPAWN_X_RANGE);
        float y = Random.Range(-SPAWN_Y_RANGE, SPAWN_Y_RANGE);
        
        return new Vector3(x, y, 0);
    }
    
    /// <summary>
    /// 应用难度设置
    /// </summary>
    private void ApplyDifficultySettings()
    {
        if (roomController.difficultyConfig == null)
        {
            // 创建基于强度等级的难度配置
            var config = EnemyDifficultyConfig.CreateDefaultConfig();
            config.UpdateDifficultyForLevel(enemyStrengthLevel);
            
            // 应用权重设置
            config.enemyTypeWeights.basicEnemyWeight = basicEnemyWeight;
            config.enemyTypeWeights.fastEnemyWeight = fastEnemyWeight;
            config.enemyTypeWeights.tankEnemyWeight = tankEnemyWeight;
            config.enemyTypeWeights.rangedEnemyWeight = rangedEnemyWeight;
            config.enemyTypeWeights.bossEnemyWeight = bossEnemyWeight;
            
            roomController.difficultyConfig = config;
        }
    }
    
    /// <summary>
    /// 获取强度倍数
    /// </summary>
    private float GetStrengthMultiplier()
    {
        return 0.5f + (enemyStrengthLevel * 0.15f);
    }
    
    /// <summary>
    /// 查找可用的敌人预制体
    /// </summary>
    private List<GameObject> FindAvailableEnemyPrefabs()
    {
        var prefabs = new List<GameObject>();
        
        // 首先尝试从Resources路径加载敌人预制体
        try
        {
            GameObject[] resourcePrefabs = Resources.LoadAll<GameObject>("Prefabs/Enemies");
            foreach (GameObject prefab in resourcePrefabs)
            {
                if (prefab != null && prefab.GetComponent<NetworkEnemy>() != null)
                {
                    prefabs.Add(prefab);
                }
            }
            
            if (prefabs.Count > 0)
            {
                Debug.Log($"从Resources路径找到 {prefabs.Count} 个敌人预制体");
                return prefabs;
            }
        }
        catch (System.Exception e)
        {
            Debug.LogWarning($"从Resources加载敌人预制体失败: {e.Message}");
        }
        
        // 如果Resources路径没有找到，使用现有的预制体
        if (roomController.enemyPrefabs != null)
        {
            prefabs.AddRange(roomController.enemyPrefabs.Where(p => p != null));
        }
        
        // 如果仍然没有预制体，尝试从场景中查找
        if (prefabs.Count == 0)
        {
            NetworkEnemy[] sceneEnemies = FindObjectsOfType<NetworkEnemy>();
            foreach (NetworkEnemy enemy in sceneEnemies)
            {
                if (enemy != null && !prefabs.Contains(enemy.gameObject))
                {
                    prefabs.Add(enemy.gameObject);
                }
            }
        }
        
        return prefabs;
    }
    
    /// <summary>
    /// 获取房间预设
    /// </summary>
    private RoomPreset GetRoomPreset(RoomType roomType)
    {
        return roomType switch
        {
            RoomType.Easy => new RoomPreset { baseMaxEnemies = 5, baseSpawnDelay = 2f, baseSpawnInterval = 4f },
            RoomType.Normal => new RoomPreset { baseMaxEnemies = 5, baseSpawnDelay = 1f, baseSpawnInterval = 3f },
            RoomType.Hard => new RoomPreset { baseMaxEnemies = 7, baseSpawnDelay = 0.5f, baseSpawnInterval = 2f },
            RoomType.Boss => new RoomPreset { baseMaxEnemies = 1, baseSpawnDelay = 2f, baseSpawnInterval = 10f },
            RoomType.Horde => new RoomPreset { baseMaxEnemies = 10, baseSpawnDelay = 0.2f, baseSpawnInterval = 1f },
            RoomType.Mixed => new RoomPreset { baseMaxEnemies = 6, baseSpawnDelay = 1f, baseSpawnInterval = 2.5f },
            RoomType.Sniper => new RoomPreset { baseMaxEnemies = 4, baseSpawnDelay = 1.5f, baseSpawnInterval = 4f },
            RoomType.Tank => new RoomPreset { baseMaxEnemies = 5, baseSpawnDelay = 2f, baseSpawnInterval = 6f },
            RoomType.Speed => new RoomPreset { baseMaxEnemies = 6, baseSpawnDelay = 0.5f, baseSpawnInterval = 2f },
            _ => new RoomPreset { baseMaxEnemies = 5, baseSpawnDelay = 1f, baseSpawnInterval = 3f }
        };
    }
    
    /// <summary>
    /// 转换房间类型
    /// </summary>
    private RoomEnemyController.RoomType ConvertToRoomControllerType(RoomType roomType)
    {
        return roomType switch
        {
            RoomType.Boss => RoomEnemyController.RoomType.Boss,
            _ => RoomEnemyController.RoomType.Normal
        };
    }
    
    #region 调试和测试
    
    [ContextMenu("预览配置")]
    public void PreviewConfiguration()
    {
        Debug.Log($"房间配置预览 - {name}:");
        Debug.Log($"类型: {quickRoomType}");
        Debug.Log($"强度: {enemyStrengthLevel}");
        Debug.Log($"最大敌人数: {GetRoomPreset(quickRoomType).baseMaxEnemies * GetStrengthMultiplier():F1}");
        Debug.Log($"基础敌人权重: {basicEnemyWeight}");
        Debug.Log($"快速敌人权重: {fastEnemyWeight}");
        Debug.Log($"坦克敌人权重: {tankEnemyWeight}");
        Debug.Log($"远程敌人权重: {rangedEnemyWeight}");
    }
    
    [ContextMenu("重置为默认")]
    public void ResetToDefault()
    {
        quickRoomType = RoomType.Normal;
        enemyStrengthLevel = 1;
        basicEnemyWeight = 0.4f;
        fastEnemyWeight = 0.3f;
        tankEnemyWeight = 0.2f;
        rangedEnemyWeight = 0.1f;
        bossEnemyWeight = 0.0f;
        autoCreateSpawnPoints = true;
        spawnPointCount = 4;
        useCustomSettings = false;
    }
    
    #endregion
}

/// <summary>
/// 房间预设配置
/// </summary>
public class RoomPreset
{
    public int baseMaxEnemies = 7;
    public float baseSpawnDelay = 1f;
    public float baseSpawnInterval = 3f;
    
    public float GetTypeMultiplier(NetworkEnemy.EnemyType enemyType)
    {
        // 不同房间类型对不同敌人类型的偏好
        return 1f; // 默认无修正，可以在子类中重写
    }
}

/// <summary>
/// 生成点可视化组件
/// </summary>
public class SpawnPointGizmo : MonoBehaviour
{
    public Color gizmoColor = Color.red;
    public float gizmoSize = 0.5f;
    
    private void OnDrawGizmos()
    {
        Gizmos.color = gizmoColor;
        Gizmos.DrawWireSphere(transform.position, gizmoSize);
        Gizmos.DrawLine(transform.position, transform.position + Vector3.up * gizmoSize);
    }
} 