using UnityEngine;
using System.Collections.Generic;

/// <summary>
/// 武器系统核心数据类型定义
/// </summary>

/// <summary>
/// 武器类型枚举
/// </summary>
public enum WeaponType
{
    Pistol,     // 手枪
    Rifle,      // 步枪
    Shotgun,    // 霰弹枪
    Sniper,     // 狙击枪
    Heavy,      // 重武器
    Special     // 特殊武器
}

/// <summary>
/// 武器来源枚举
/// </summary>
public enum WeaponSource
{
    StartingWeapon,  // 起始武器
    Shop,           // 商店购买
    EnemyDrop,      // 敌人掉落
    BossDrop,       // BOSS掉落
    Special         // 特殊获得
}

/// <summary>
/// 升级来源枚举
/// </summary>
public enum UpgradeSource
{
    Shop,           // 商店购买
    EnemyDrop,      // 敌人掉落
    BossDrop,       // BOSS掉落
    Special         // 特殊获得
}

/// <summary>
/// 运行时武器数据类
/// </summary>
[System.Serializable]
public class WeaponData
{
    [Header("基本信息")]
    public string weaponName;
    public string weaponID;
    [Tooltip("基础图标（0级）")]
    public Sprite weaponIcon;
    [Tooltip("升级图标数组（1级、2级、3级）")]
    public Sprite[] upgradeIcons = new Sprite[3];
    public GameObject weaponPrefab;
    [Tooltip("武器对应的炮台预制体")]
    public GameObject turretPrefab;
    public WeaponType weaponType;
    
    [Header("射击参数")]
    public GameObject bulletPrefab;
    public float bulletSpeed = 10f;
    public float bulletDamage = 25f;
    public float fireRate = 0.5f;
    public int maxAmmo = 30;
    public float reloadTime = 2f;
    
    [Header("移动影响")]
    public float moveSpeedMultiplier = 1f;
    public float aimingSpeedMultiplier = 0.5f;
    
    [Header("子弹特性")]
    public bool canBounce = false;
    public int maxBounces = 0;
    public bool canPenetrate = false;
    public int maxPenetrations = 0;
    public float bulletLifetime = 5f;
    public bool destroyOnWallHit = true;
    
    [Header("视听效果")]
    public GameObject muzzleFlash;
    public AudioClip shootSound;
    public AudioClip reloadSound;
    
    [Header("获得设置")]
    public bool isObtained = false;
    public WeaponSource source = WeaponSource.Shop;
    public int cost = 500;
    public float dropRate = 0.05f;
    
    [Header("升级配件")]
    public List<WeaponUpgrade> availableUpgrades = new List<WeaponUpgrade>();
    
    /// <summary>
    /// 获取当前有效的伤害值（包含升级加成）
    /// </summary>
    public float GetCurrentDamage()
    {
        float totalDamage = bulletDamage;
        foreach (var upgrade in availableUpgrades)
        {
            if (upgrade.isObtained && upgrade.upgradeLevel > 0)
            {
                totalDamage += upgrade.damageBonus * upgrade.upgradeLevel;
            }
        }
        return totalDamage;
    }
    
    /// <summary>
    /// 获取当前有效的射速（包含升级加成）
    /// </summary>
    public float GetCurrentFireRate()
    {
        float totalFireRate = fireRate;
        foreach (var upgrade in availableUpgrades)
        {
            if (upgrade.isObtained && upgrade.upgradeLevel > 0)
            {
                totalFireRate += upgrade.fireRateBonus * upgrade.upgradeLevel;
            }
        }
        return Mathf.Max(0.05f, totalFireRate); // 最小射击间隔0.05秒
    }
    
    /// <summary>
    /// 获取当前有效的弹药容量（包含升级加成）
    /// </summary>
    public int GetCurrentMaxAmmo()
    {
        int totalAmmo = maxAmmo;
        foreach (var upgrade in availableUpgrades)
        {
            if (upgrade.isObtained && upgrade.upgradeLevel > 0)
            {
                totalAmmo += upgrade.ammoBonus * upgrade.upgradeLevel;
            }
        }
        return Mathf.Max(1, totalAmmo);
    }
    
    /// <summary>
    /// 获取当前有效的子弹速度（包含升级加成）
    /// </summary>
    public float GetCurrentSpeed()
    {
        float totalSpeed = bulletSpeed;
        foreach (var upgrade in availableUpgrades)
        {
            if (upgrade.isObtained && upgrade.upgradeLevel > 0)
            {
                totalSpeed += upgrade.speedBonus * upgrade.upgradeLevel;
            }
        }
        return Mathf.Max(1f, totalSpeed);
    }
    
    /// <summary>
    /// 获取当前有效的装弹时间（包含升级加成）
    /// </summary>
    public float GetCurrentReloadTime()
    {
        float totalReloadTime = reloadTime;
        foreach (var upgrade in availableUpgrades)
        {
            if (upgrade.isObtained && upgrade.upgradeLevel > 0)
            {
                totalReloadTime += upgrade.reloadSpeedBonus * upgrade.upgradeLevel;
            }
        }
        return Mathf.Max(0.1f, totalReloadTime);
    }
    
    /// <summary>
    /// 获取当前是否具有弹跳能力（包含升级加成）
    /// </summary>
    public bool GetCurrentCanBounce()
    {
        bool result = canBounce;
        foreach (var upgrade in availableUpgrades)
        {
            if (upgrade.isObtained && upgrade.upgradeLevel > 0 && upgrade.addBounce)
            {
                result = true;
            }
        }
        return result;
    }
    
    /// <summary>
    /// 获取当前最大弹跳次数（包含升级加成）
    /// </summary>
    public int GetCurrentMaxBounces()
    {
        int totalBounces = maxBounces;
        foreach (var upgrade in availableUpgrades)
        {
            if (upgrade.isObtained && upgrade.upgradeLevel > 0)
            {
                totalBounces += upgrade.bounceCountBonus * upgrade.upgradeLevel;
            }
        }
        return Mathf.Max(0, totalBounces);
    }
    
    /// <summary>
    /// 获取当前是否具有穿透能力（包含升级加成）
    /// </summary>
    public bool GetCurrentCanPenetrate()
    {
        bool result = canPenetrate;
        foreach (var upgrade in availableUpgrades)
        {
            if (upgrade.isObtained && upgrade.upgradeLevel > 0 && upgrade.addPenetration)
            {
                result = true;
            }
        }
        return result;
    }
    
    /// <summary>
    /// 获取当前最大穿透次数（包含升级加成）
    /// </summary>
    public int GetCurrentMaxPenetrations()
    {
        int totalPenetrations = maxPenetrations;
        foreach (var upgrade in availableUpgrades)
        {
            if (upgrade.isObtained && upgrade.upgradeLevel > 0)
            {
                totalPenetrations += upgrade.penetrationCountBonus * upgrade.upgradeLevel;
            }
        }
        return Mathf.Max(0, totalPenetrations);
    }
    
    /// <summary>
    /// 获取当前子弹生存时间（包含升级加成）
    /// </summary>
    public float GetCurrentBulletLifetime()
    {
        float totalLifetime = bulletLifetime;
        foreach (var upgrade in availableUpgrades)
        {
            if (upgrade.isObtained && upgrade.upgradeLevel > 0)
            {
                totalLifetime += upgrade.lifetimeBonus * upgrade.upgradeLevel;
            }
        }
        return Mathf.Max(0.5f, totalLifetime);
    }
    
    /// <summary>
    /// 获取武器当前等级（基于已获得的升级配件数量）
    /// </summary>
    public int GetCurrentWeaponLevel()
    {
        int obtainedUpgrades = 0;
        foreach (var upgrade in availableUpgrades)
        {
            if (upgrade.isObtained)
            {
                obtainedUpgrades++;
            }
        }
        // 限制在0-3级之间
        return Mathf.Clamp(obtainedUpgrades, 0, 3);
    }
    
    /// <summary>
    /// 获取当前等级对应的武器图标
    /// </summary>
    public Sprite GetCurrentWeaponIcon()
    {
        int currentLevel = GetCurrentWeaponLevel();
        
        if (currentLevel == 0)
        {
            // 0级使用基础图标
            return weaponIcon;
        }
        else if (currentLevel <= upgradeIcons.Length && upgradeIcons[currentLevel - 1] != null)
        {
            // 1-3级使用对应的升级图标
            return upgradeIcons[currentLevel - 1];
        }
        else
        {
            // 如果升级图标未设置，使用基础图标
            return weaponIcon;
        }
    }
    
    /// <summary>
    /// 获取武器最大等级
    /// </summary>
    public int GetMaxWeaponLevel()
    {
        return 3; // 一共三个等级
    }
    
    /// <summary>
    /// 检查武器是否可以继续升级
    /// </summary>
    public bool CanUpgradeWeapon()
    {
        return GetCurrentWeaponLevel() < GetMaxWeaponLevel();
    }
}

/// <summary>
/// 运行时武器升级数据类
/// </summary>
[System.Serializable]
public class WeaponUpgrade
{
    [Header("基本信息")]
    public string upgradeName;
    public string description;
    public Sprite upgradeIcon;
    
    [Header("升级等级")]
    public int upgradeLevel = 0;
    public int maxLevel = 3;
    
    [Header("数值改进")]
    public float damageBonus = 0f;
    public float speedBonus = 0f;
    public float fireRateBonus = 0f;
    public int ammoBonus = 0;
    public float reloadSpeedBonus = 0f;
    
    [Header("特性改进")]
    public bool addBounce = false;
    public int bounceCountBonus = 0;
    public bool addPenetration = false;
    public int penetrationCountBonus = 0;
    public float lifetimeBonus = 0f;
    
    [Header("获得设置")]
    public bool isObtained = false;
    public UpgradeSource source = UpgradeSource.Shop;
    public int cost = 100;
    public float dropRate = 0.1f;
    
    /// <summary>
    /// 是否可以升级
    /// </summary>
    public bool CanUpgrade => upgradeLevel < maxLevel;
    
    /// <summary>
    /// 升级到下一级的费用
    /// </summary>
    public int GetUpgradeCost(int level)
    {
        return cost * (level + 1); // 每级费用递增
    }
} 