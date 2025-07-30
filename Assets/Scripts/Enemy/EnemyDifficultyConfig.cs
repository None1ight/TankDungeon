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
    public EnemyTypeWeights enemyTypeWeights = new EnemyTypeWeights();
    
    [Header("特殊行为")]
    public bool enableAdvancedAI = false;
    public bool enableGroupBehavior = false;
    public bool enableRetreatBehavior = false;
    
    [System.Serializable]
    public class EnemyTypeWeights
    {
        [Range(0f, 1f)] public float basicEnemyWeight = 0.4f;
        [Range(0f, 1f)] public float fastEnemyWeight = 0.3f;
        [Range(0f, 1f)] public float tankEnemyWeight = 0.2f;
        [Range(0f, 1f)] public float rangedEnemyWeight = 0.1f;
        [Range(0f, 1f)] public float bossEnemyWeight = 0.0f;
        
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
    }
    
    /// <summary>
    /// 获取敌人类型权重
    /// </summary>
    public NetworkEnemy.EnemyType GetRandomEnemyType()
    {
        var weights = enemyTypeWeights.GetNormalizedWeights();
        float randomValue = Random.Range(0f, 1f);
        float currentWeight = 0f;
        
        foreach (var kvp in weights)
        {
            currentWeight += kvp.Value;
            if (randomValue <= currentWeight)
            {
                return kvp.Key;
            }
        }
        
        return NetworkEnemy.EnemyType.Basic;
    }
} 