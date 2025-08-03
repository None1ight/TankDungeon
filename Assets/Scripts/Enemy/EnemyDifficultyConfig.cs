using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 统一的敌人难度配置系统
/// </summary>
[CreateAssetMenu(fileName = "EnemyDifficultyConfig", menuName = "Game/Enemy Difficulty Config")]
public class EnemyDifficultyConfig : ScriptableObject
{
    [Header("全局难度设置")]
    [Range(1, 100)]
    public int currentLevel = 1;
    
    [Header("基础属性倍率")]
    public float healthMultiplier = 1f;
    public float damageMultiplier = 1f;
    public float speedMultiplier = 1f;
    public float attackRangeMultiplier = 1f;
    public float detectionRangeMultiplier = 1f;
    
    [Header("生成设置")]
    public float spawnRateMultiplier = 1f;
    public int maxEnemiesMultiplier = 1;
    public float eliteChanceMultiplier = 1f;
    
    [Header("掉落设置")]
    public float experienceMultiplier = 1f;
    public float dropRateMultiplier = 1f;
    public bool enableRareDrops = false;
    
    [Header("敌人类型权重")]
    [Tooltip("敌人类型生成权重。这些权重将直接用于敌人生成，不会被等级系统覆盖。权重为0的类型不会生成。")]
    public EnemyTypeWeights enemyTypeWeights;
    
    [Header("特殊行为")]
    public bool enableAdvancedAI = false;
    public bool enableGroupBehavior = false;
    public bool enableRetreatBehavior = false;
    
    /// <summary>
    /// 创建默认的敌人难度配置
    /// </summary>
    public static EnemyDifficultyConfig CreateDefaultConfig()
    {
        EnemyDifficultyConfig config = CreateInstance<EnemyDifficultyConfig>();
        
        // 设置默认全局难度
        config.currentLevel = 1;
        config.spawnRateMultiplier = 1f;
        
        // 设置默认属性倍率
        config.healthMultiplier = 1f;
        config.damageMultiplier = 1f;
        config.speedMultiplier = 1f;
        config.attackRangeMultiplier = 1f;
        config.detectionRangeMultiplier = 1f;
        
        // 设置默认生成设置
        config.maxEnemiesMultiplier = 1;
        config.eliteChanceMultiplier = 1f;
        
        // 设置默认掉落设置
        config.experienceMultiplier = 1f;
        config.dropRateMultiplier = 1f;
        config.enableRareDrops = false;
        
        // 设置默认敌人类型权重 - 确保所有类型都有生成机会
        config.enemyTypeWeights = new EnemyTypeWeights
        {
            basicEnemyWeight = 0.3f,   // 30% - 减少Basic权重
            fastEnemyWeight = 0.25f,   // 25% - 减少Fast权重
            tankEnemyWeight = 0.25f,   // 25% - 增加Tank权重
            rangedEnemyWeight = 0.2f,  // 20% - 增加Ranged权重
            bossEnemyWeight = 0.0f     // 0% - Boss通常单独处理
        };
        
        // 设置默认特殊行为
        config.enableAdvancedAI = false;
        config.enableGroupBehavior = false;
        config.enableRetreatBehavior = false;
        
        Debug.Log("创建了默认敌人难度配置，权重分布更均衡");
        
        return config;
    }
    
    [System.Serializable]
    public class EnemyTypeWeights
    {
        [Range(0f, 1f)] 
        [Tooltip("基础敌人生成权重 - 近战，平衡属性")]
        public float basicEnemyWeight = 0.4f;
        
        [Range(0f, 1f)] 
        [Tooltip("快速敌人生成权重 - 移动快，血量少")]
        public float fastEnemyWeight = 0.3f;
        
        [Range(0f, 1f)] 
        [Tooltip("坦克敌人生成权重 - 血量高，攻击力强")]
        public float tankEnemyWeight = 0.2f;
        
        [Range(0f, 1f)] 
        [Tooltip("远程敌人生成权重 - 远程攻击")]
        public float rangedEnemyWeight = 0.1f;
        
        [Range(0f, 1f)] 
        [Tooltip("Boss敌人生成权重 - 特殊Boss敌人，通常设为0")]
        public float bossEnemyWeight = 0.0f;
        
        /// <summary>
        /// 获取归一化的权重
        /// </summary>
        public Dictionary<NetworkEnemy.EnemyType, float> GetNormalizedWeights()
        {
            float total = basicEnemyWeight + fastEnemyWeight + tankEnemyWeight + rangedEnemyWeight + bossEnemyWeight;
            
            if (total == 0) total = 1f;
            
            return new Dictionary<NetworkEnemy.EnemyType, float>
            {
                { NetworkEnemy.EnemyType.Basic, basicEnemyWeight / total },
                { NetworkEnemy.EnemyType.Fast, fastEnemyWeight / total },
                { NetworkEnemy.EnemyType.Tank, tankEnemyWeight / total },
                { NetworkEnemy.EnemyType.Ranged, rangedEnemyWeight / total },
                { NetworkEnemy.EnemyType.Boss, bossEnemyWeight / total }
            };
        }
    }
    
    /// <summary>
    /// 根据关卡自动调整难度
    /// </summary>
    public void UpdateDifficultyForLevel(int level)
    {
        currentLevel = level;
        
        // 随等级递增的难度曲线
        healthMultiplier = 1f + (level - 1) * 0.25f;
        damageMultiplier = 1f + (level - 1) * 0.15f;
        speedMultiplier = 1f + (level - 1) * 0.08f;
        
        // 生成频率随难度增加
        spawnRateMultiplier = 1f + (level - 1) * 0.1f;
        
        // 精英敌人出现概率
        eliteChanceMultiplier = Mathf.Min(1f + (level - 1) * 0.05f, 3f);
        
        // 掉落奖励
        experienceMultiplier = 1f + (level - 1) * 0.1f;
        dropRateMultiplier = 1f + (level - 1) * 0.05f;
        

        
        // 高等级启用特殊功能
        if (level >= 5)
        {
            enableAdvancedAI = true;
        }
        
        if (level >= 10)
        {
            enableGroupBehavior = true;
            enableRareDrops = true;
        }
        
        if (level >= 15)
        {
            enableRetreatBehavior = true;
        }
        
        // 调试信息：显示当前使用的权重
        #if UNITY_EDITOR
        if (Debug.isDebugBuild)
        {
            DebugPrintWeights();
        }
        #endif
    }
    
    
    
    /// <summary>
    /// 获取敌人类型权重
    /// </summary>
    public NetworkEnemy.EnemyType GetRandomEnemyType()
    {
        // 使用固定顺序的敌人类型数组确保一致的权重分布
        NetworkEnemy.EnemyType[] enemyTypes = {
            NetworkEnemy.EnemyType.Basic,
            NetworkEnemy.EnemyType.Fast,
            NetworkEnemy.EnemyType.Tank,
            NetworkEnemy.EnemyType.Ranged,
            NetworkEnemy.EnemyType.Boss
        };
        
        float[] weights = {
            enemyTypeWeights.basicEnemyWeight,
            enemyTypeWeights.fastEnemyWeight,
            enemyTypeWeights.tankEnemyWeight,
            enemyTypeWeights.rangedEnemyWeight,
            enemyTypeWeights.bossEnemyWeight
        };
        
        // 计算总权重
        float totalWeight = 0f;
        for (int i = 0; i < weights.Length; i++)
        {
            totalWeight += weights[i];
        }
        
        // 防止所有权重为0的情况
        if (totalWeight <= 0f)
        {
            Debug.LogWarning("所有敌人类型权重为0，使用默认Basic类型");
            return NetworkEnemy.EnemyType.Basic;
        }
        
        // 生成随机值
        float randomValue = Random.Range(0f, totalWeight);
        float currentWeight = 0f;
        
        // 使用累积权重方法选择敌人类型
        for (int i = 0; i < enemyTypes.Length; i++)
        {
            currentWeight += weights[i];
            if (randomValue <= currentWeight)
            {
                // 添加调试信息（仅在编辑器模式下）
                #if UNITY_EDITOR
                if (Debug.isDebugBuild)
                {
                    Debug.Log($"[敌人生成] 选择敌人类型: {enemyTypes[i]}, 权重: {weights[i]}/{totalWeight} ({(weights[i]/totalWeight*100):F1}%), 随机值: {randomValue:F3}");
                }
                #endif
                
                return enemyTypes[i];
            }
        }
        
        // 理论上不应该到达这里，但作为保险
        Debug.LogWarning("权重选择失败，使用默认Basic类型");
        return NetworkEnemy.EnemyType.Basic;
    }
    
    /// <summary>
    /// 调试方法：打印当前权重分布
    /// </summary>
    [System.Diagnostics.Conditional("UNITY_EDITOR")]
    public void DebugPrintWeights()
    {
        float totalWeight = enemyTypeWeights.basicEnemyWeight + enemyTypeWeights.fastEnemyWeight + 
                           enemyTypeWeights.tankEnemyWeight + enemyTypeWeights.rangedEnemyWeight + 
                           enemyTypeWeights.bossEnemyWeight;
        
        Debug.Log("=== 敌人类型权重分布 (使用配置文件设置) ===");
        Debug.Log($"Basic: {enemyTypeWeights.basicEnemyWeight} ({(enemyTypeWeights.basicEnemyWeight/totalWeight*100):F1}%)");
        Debug.Log($"Fast: {enemyTypeWeights.fastEnemyWeight} ({(enemyTypeWeights.fastEnemyWeight/totalWeight*100):F1}%)");
        Debug.Log($"Tank: {enemyTypeWeights.tankEnemyWeight} ({(enemyTypeWeights.tankEnemyWeight/totalWeight*100):F1}%)");
        Debug.Log($"Ranged: {enemyTypeWeights.rangedEnemyWeight} ({(enemyTypeWeights.rangedEnemyWeight/totalWeight*100):F1}%)");
        Debug.Log($"Boss: {enemyTypeWeights.bossEnemyWeight} ({(enemyTypeWeights.bossEnemyWeight/totalWeight*100):F1}%)");
        Debug.Log($"总权重: {totalWeight}");
    }
} 