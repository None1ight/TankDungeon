using UnityEngine;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// 武器数据库 - 统一管理所有武器配置的ScriptableObject
/// </summary>
[CreateAssetMenu(fileName = "武器数据库", menuName = "武器系统/武器数据库", order = 0)]
public class WeaponDatabase : ScriptableObject
{
    [Header("🗄️ 武器数据库")]
    [Space(10)]
    [Tooltip("所有可用的武器配置")]
    public List<WeaponConfigAsset> allWeapons = new List<WeaponConfigAsset>();
    
    [Header("🎯 起始配置")]
    [Space(5)]
    [Tooltip("玩家开始游戏时默认拥有的武器")]
    public List<WeaponConfigAsset> startingWeapons = new List<WeaponConfigAsset>();
    
    [Header("💰 经济设置")]
    [Space(5)]
    [Tooltip("玩家初始金币数量")]
    [Range(0, 10000)]
    public int initialPlayerCoins = 1000;
    
    [Tooltip("击杀敌人获得的基础金币")]
    [Range(1, 500)]
    public int coinsPerEnemy = 50;
    
    [Header("🎲 掉落设置")]
    [Space(5)]
    [Tooltip("敌人掉落武器/升级的基础概率")]
    [Range(0f, 1f)]
    public float baseDropChance = 0.1f;
    
    [Tooltip("BOSS掉落概率倍数")]
    [Range(1f, 10f)]
    public float bossDropMultiplier = 3f;
    
    [Tooltip("精英怪掉落倍数")]
    [Range(1f, 5f)]
    public float eliteDropMultiplier = 2f;
    
    [Header("🎮 游戏平衡配置")]
    [Space(5)]
    [Tooltip("武器伤害全局倍数")]
    [Range(0.1f, 5f)]
    public float globalDamageMultiplier = 1f;
    
    [Tooltip("射速全局倍数")]
    [Range(0.1f, 5f)]
    public float globalFireRateMultiplier = 1f;
    
    [Tooltip("弹药容量全局倍数")]
    [Range(0.5f, 3f)]
    public float globalAmmoMultiplier = 1f;
    
    [Header("🔧 调试设置")]
    [Space(5)]
    [Tooltip("启动时是否解锁所有武器")]
    public bool unlockAllWeaponsOnStart = false;
    
    [Tooltip("启动时是否给予大量金币")]
    public bool giveMaxCoinsOnStart = false;
    
    [Tooltip("显示详细调试信息")]
    public bool enableDetailedLogging = false;
    
    [Header("🔍 调试信息")]
    [Space(5)]
    [SerializeField, ReadOnly] 
    private int totalWeaponsCount;
    
    [SerializeField, ReadOnly] 
    private int startingWeaponsCount;
    
    private void OnValidate()
    {
        // 自动更新统计信息
        totalWeaponsCount = allWeapons?.Count ?? 0;
        startingWeaponsCount = startingWeapons?.Count ?? 0;
        
        // 验证数据完整性
        ValidateDatabase();
    }
    
    /// <summary>
    /// 验证数据库完整性
    /// </summary>
    public bool ValidateDatabase()
    {
        bool isValid = true;
        HashSet<string> weaponIDs = new HashSet<string>();
        
        // 检查武器ID重复
        foreach (var weapon in allWeapons)
        {
            if (weapon == null)
            {
                Debug.LogWarning("武器数据库中存在空的武器配置", this);
                continue;
            }
            
            if (weaponIDs.Contains(weapon.weaponID))
            {
                Debug.LogError($"发现重复的武器ID: {weapon.weaponID}", this);
                isValid = false;
            }
            else
            {
                weaponIDs.Add(weapon.weaponID);
            }
            
            // 验证个别武器配置
            if (!weapon.ValidateConfig())
            {
                isValid = false;
            }
        }
        
        // 检查起始武器是否都在总武器列表中
        foreach (var startingWeapon in startingWeapons)
        {
            if (startingWeapon != null && !allWeapons.Contains(startingWeapon))
            {
                Debug.LogWarning($"起始武器 {startingWeapon.weaponName} 不在总武器列表中", this);
            }
        }
        
        return isValid;
    }
    
    /// <summary>
    /// 获取指定ID的武器配置
    /// </summary>
    public WeaponConfigAsset GetWeaponConfig(string weaponID)
    {
        return allWeapons.FirstOrDefault(w => w != null && w.weaponID == weaponID);
    }
    
    /// <summary>
    /// 获取指定类型的所有武器
    /// </summary>
    public List<WeaponConfigAsset> GetWeaponsByType(WeaponType weaponType)
    {
        return allWeapons.Where(w => w != null && w.weaponType == weaponType).ToList();
    }
    
    /// <summary>
    /// 获取指定来源的所有武器
    /// </summary>
    public List<WeaponConfigAsset> GetWeaponsBySource(WeaponSource source)
    {
        return allWeapons.Where(w => w != null && w.source == source).ToList();
    }
    
    /// <summary>
    /// 转换为运行时武器数据列表
    /// </summary>
    public List<WeaponData> ToWeaponDataList()
    {
        List<WeaponData> weaponDataList = new List<WeaponData>();
        
        foreach (var weaponAsset in allWeapons)
        {
            if (weaponAsset != null)
            {
                weaponDataList.Add(weaponAsset.ToWeaponData());
            }
        }
        
        return weaponDataList;
    }
    
    /// <summary>
    /// 获取起始武器数据列表
    /// </summary>
    public List<WeaponData> GetStartingWeaponDataList()
    {
        List<WeaponData> startingWeaponDataList = new List<WeaponData>();
        
        foreach (var weaponAsset in startingWeapons)
        {
            if (weaponAsset != null)
            {
                startingWeaponDataList.Add(weaponAsset.ToWeaponData());
            }
        }
        
        return startingWeaponDataList;
    }
    
    /// <summary>
    /// 快速创建默认武器配置（编辑器用）
    /// </summary>
    [ContextMenu("创建默认武器配置")]
    public void CreateDefaultWeapons()
    {
        #if UNITY_EDITOR
        if (allWeapons.Count > 0)
        {
            if (!UnityEditor.EditorUtility.DisplayDialog("创建默认配置", 
                "当前数据库已有武器配置，是否清空并重新创建？", 
                "是", "取消"))
            {
                return;
            }
        }
        
        allWeapons.Clear();
        startingWeapons.Clear();
        
        // 这里可以添加自动创建默认武器的逻辑
        Debug.Log("请手动添加武器配置，或通过代码实现自动创建逻辑");
        
        UnityEditor.EditorUtility.SetDirty(this);
        #endif
    }
    
    /// <summary>
    /// 获取数据库统计信息
    /// </summary>
    public string GetDatabaseStats()
    {
        var stats = $"=== 武器数据库统计 ===\n";
        stats += $"总武器数量: {totalWeaponsCount}\n";
        stats += $"起始武器数量: {startingWeaponsCount}\n";
        stats += $"初始金币: {initialPlayerCoins}\n";
        
        // 按类型统计
        var typeStats = new Dictionary<WeaponType, int>();
        foreach (var weapon in allWeapons)
        {
            if (weapon != null)
            {
                if (!typeStats.ContainsKey(weapon.weaponType))
                    typeStats[weapon.weaponType] = 0;
                typeStats[weapon.weaponType]++;
            }
        }
        
        stats += "\n按类型分布:\n";
        foreach (var kvp in typeStats)
        {
            stats += $"  {kvp.Key}: {kvp.Value}把\n";
        }
        
        return stats;
    }
    
    /// <summary>
    /// 应用配置到武器系统
    /// </summary>
    public void ApplyToWeaponSystem()
    {
        if (WeaponUpgradeSystem.Instance != null)
        {
            WeaponUpgradeSystem.Instance.weaponDatabase = this;
            WeaponUpgradeSystem.Instance.playerCoins = initialPlayerCoins;
            
            if (unlockAllWeaponsOnStart)
            {
                WeaponUpgradeSystem.Instance.UnlockAllWeapons();
            }
            
            if (giveMaxCoinsOnStart)
            {
                WeaponUpgradeSystem.Instance.AddCoins(50000);
            }
            
            if (enableDetailedLogging)
            {
                Debug.Log("✅ 已启用详细调试日志");
            }
            
            Debug.Log("✅ 武器数据库配置已应用到系统");
        }
        else
        {
            Debug.LogWarning("⚠️ 未找到武器升级系统实例");
        }
    }
    
    /// <summary>
    /// 获取经过全局倍数调整后的伤害值
    /// </summary>
    public float GetAdjustedDamage(float baseDamage)
    {
        return baseDamage * globalDamageMultiplier;
    }
    
    /// <summary>
    /// 获取经过全局倍数调整后的射速
    /// </summary>
    public float GetAdjustedFireRate(float baseFireRate)
    {
        return baseFireRate / globalFireRateMultiplier; // 倍数越高射速越快
    }
    
    /// <summary>
    /// 获取经过全局倍数调整后的弹药容量
    /// </summary>
    public int GetAdjustedAmmo(int baseAmmo)
    {
        return Mathf.RoundToInt(baseAmmo * globalAmmoMultiplier);
    }
}

/// <summary>
/// ReadOnly属性 - 在Inspector中显示为只读
/// </summary>
public class ReadOnlyAttribute : PropertyAttribute { }

#if UNITY_EDITOR
[UnityEditor.CustomPropertyDrawer(typeof(ReadOnlyAttribute))]
public class ReadOnlyDrawer : UnityEditor.PropertyDrawer
{
    public override void OnGUI(Rect position, UnityEditor.SerializedProperty property, GUIContent label)
    {
        GUI.enabled = false;
        UnityEditor.EditorGUI.PropertyField(position, property, label, true);
        GUI.enabled = true;
    }
}
#endif
