using UnityEngine;
using System.Collections.Generic;

[CreateAssetMenu(fileName = "WeaponTestConfig", menuName = "Testing/Weapon Test Configuration")]
public class WeaponTestConfig : ScriptableObject
{
    [Header("测试模式设置")]
    public bool enableOfflineMode = true;      // 启用离线模式
    public bool enableDebugUI = true;          // 启用调试UI
    public bool enableCheatMode = true;        // 启用作弊模式
    public bool skipNetworkCheck = true;       // 跳过网络检查
    
    [Header("测试场景配置")]
    public string testSceneName = "WeaponTestScene";
    public Vector3 playerSpawnPosition = Vector3.zero;
    public Vector3 cameraPosition = new Vector3(0, 0, -10);
    
    [Header("测试玩家配置")]
    public GameObject testPlayerPrefab;        // 测试玩家预制体
    public bool giveAllWeapons = true;         // 给予所有武器
    public bool unlimitedAmmo = false;         // 无限弹药
    public bool fastReload = false;            // 快速装弹
    public int startingCoins = 10000;          // 起始金币
    
    [Header("测试武器列表")]
    public List<string> testWeaponIDs = new List<string>
    {
        "pistol_standard",
        "rifle_assault", 
        "shotgun_tactical",
        "sniper_precision",
        "laser_plasma"
    };
    
    [Header("测试升级配置")]
    public bool enableAllUpgrades = true;      // 启用所有升级
    public bool maxLevelUpgrades = false;      // 最大等级升级
    
    [Header("测试敌人配置")]
    public GameObject[] testEnemyPrefabs;      // 测试敌人预制体
    public int enemySpawnCount = 5;            // 敌人生成数量
    public float enemySpawnRadius = 10f;       // 敌人生成半径
    public bool enableEnemyDrops = true;       // 启用敌人掉落
    
    [Header("测试UI配置")]
    public bool showWeaponStats = true;        // 显示武器统计
    public bool showPerformanceStats = true;   // 显示性能统计
    public bool showDebugControls = true;      // 显示调试控制
    
    [Header("快捷键配置")]
    public KeyCode giveAllWeaponsKey = KeyCode.F1;
    public KeyCode unlimitedAmmoKey = KeyCode.F2;
    public KeyCode spawnEnemyKey = KeyCode.F3;
    public KeyCode clearEnemiesKey = KeyCode.F4;
    public KeyCode addCoinsKey = KeyCode.F5;
    public KeyCode resetTestKey = KeyCode.F12;
    
    /// <summary>
    /// 验证测试配置
    /// </summary>
    public bool ValidateTestConfig()
    {
        bool isValid = true;
        
        if (testPlayerPrefab == null)
        {
            Debug.LogError("测试玩家预制体未设置");
            isValid = false;
        }
        
        if (testWeaponIDs.Count == 0)
        {
            Debug.LogWarning("测试武器列表为空");
        }
        
        if (enableEnemyDrops && testEnemyPrefabs.Length == 0)
        {
            Debug.LogWarning("启用了敌人掉落但没有设置敌人预制体");
        }
        
        return isValid;
    }
    
    /// <summary>
    /// 获取测试配置摘要
    /// </summary>
    public string GetConfigSummary()
    {
        string summary = "武器系统测试配置:\n";
        summary += $"- 离线模式: {enableOfflineMode}\n";
        summary += $"- 调试UI: {enableDebugUI}\n";
        summary += $"- 作弊模式: {enableCheatMode}\n";
        summary += $"- 测试武器数量: {testWeaponIDs.Count}\n";
        summary += $"- 起始金币: {startingCoins}\n";
        summary += $"- 敌人预制体数量: {testEnemyPrefabs.Length}\n";
        
        return summary;
    }
}

// WeaponTestManager类已在Assets/Scripts/Test/WeaponTestManager.cs中定义
// 这里只保留配置类 