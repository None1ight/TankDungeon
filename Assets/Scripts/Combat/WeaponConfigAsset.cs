using UnityEngine;
using System.Collections.Generic;

/// <summary>
/// 武器配置资产 - 可在Project窗口中创建和管理
/// </summary>
[CreateAssetMenu(fileName = "新武器配置", menuName = "武器系统/武器配置资产", order = 1)]
public class WeaponConfigAsset : ScriptableObject
{
    [Header("武器基本信息")]
    [Space(5)]
    [Tooltip("武器显示名称")]
    public string weaponName = "新武器";
    
    [Tooltip("唯一标识符，不能重复")]
    public string weaponID = "weapon_001";
    
    [Tooltip("武器基础图标（0级）")]
    public Sprite weaponIcon;
    
    [Tooltip("武器升级图标数组（1级、2级、3级）")]
    public Sprite[] upgradeIcons = new Sprite[3];
    
    [Tooltip("武器对应的炮台预制体")]
    public GameObject turretPrefab;
    
    [Tooltip("武器类型分类")]
    public WeaponType weaponType = WeaponType.Pistol;
    
    [Header("射击参数")]
    [Space(5)]
    [Tooltip("子弹预制体")]
    public GameObject bulletPrefab;
    
    [Tooltip("子弹飞行速度")]
    [Range(1f, 50f)]
    public float bulletSpeed = 10f;
    
    [Tooltip("单发伤害")]
    [Range(1f, 200f)]
    public float bulletDamage = 25f;
    
    [Tooltip("射击间隔时间（秒）")]
    [Range(0.05f, 5f)]
    public float fireRate = 0.5f;
    
    [Tooltip("弹夹容量")]
    [Range(1, 200)]
    public int maxAmmo = 30;
    
    [Tooltip("装弹时间（秒）")]
    [Range(0.5f, 10f)]
    public float reloadTime = 2f;
    
    [Header("移动影响")]
    [Space(5)]
    [Tooltip("装备此武器时的移动速度倍数")]
    [Range(0.1f, 2f)]
    public float moveSpeedMultiplier = 1f;
    
    [Tooltip("瞄准时的移动速度倍数")]
    [Range(0.1f, 1f)]
    public float aimingSpeedMultiplier = 0.5f;
    
    [Header("子弹特性")]
    [Space(5)]
    [Tooltip("子弹是否可以弹跳")]
    public bool canBounce = false;
    
    [Tooltip("最大弹跳次数")]
    [Range(0, 10)]
    public int maxBounces = 0;
    
    [Tooltip("子弹是否可以穿透")]
    public bool canPenetrate = false;
    
    [Tooltip("最大穿透次数")]
    [Range(0, 10)]
    public int maxPenetrations = 0;
    
    [Tooltip("子弹生存时间（秒）")]
    [Range(0.5f, 15f)]
    public float bulletLifetime = 5f;
    
    [Tooltip("撞墙是否销毁")]
    public bool destroyOnWallHit = true;
    
    [Header("视听效果")]
    [Space(5)]
    [Tooltip("枪口火花效果")]
    public GameObject muzzleFlash;
    
    [Tooltip("射击音效")]
    public AudioClip shootSound;
    
    [Tooltip("装弹音效")]
    public AudioClip reloadSound;
    
    [Header("获得设置")]
    [Space(5)]
    [Tooltip("武器来源")]
    public WeaponSource source = WeaponSource.Shop;
    
    [Tooltip("购买/解锁费用")]
    [Range(0, 10000)]
    public int cost = 500;
    
    [Tooltip("怪物掉落概率（0-1）")]
    [Range(0f, 1f)]
    public float dropRate = 0.05f;
    
    [Header("升级配件")]
    [Space(5)]
    [Tooltip("此武器可用的升级配件列表")]
    public List<WeaponUpgradeAsset> availableUpgrades = new List<WeaponUpgradeAsset>();
    
    /// <summary>
    /// 转换为运行时WeaponData
    /// </summary>
    public WeaponData ToWeaponData()
    {
        // 创建一个新的WeaponData对象
        WeaponData data = new WeaponData
        {
            // 将当前对象的属性赋值给新的WeaponData对象
            weaponName = this.weaponName,
            weaponID = this.weaponID,
            weaponIcon = this.weaponIcon,
            upgradeIcons = (Sprite[])this.upgradeIcons.Clone(),
            turretPrefab = this.turretPrefab,
            weaponType = this.weaponType,
            bulletPrefab = this.bulletPrefab,
            bulletSpeed = this.bulletSpeed,
            bulletDamage = this.bulletDamage,
            fireRate = this.fireRate,
            maxAmmo = this.maxAmmo,
            reloadTime = this.reloadTime,
            moveSpeedMultiplier = this.moveSpeedMultiplier,
            aimingSpeedMultiplier = this.aimingSpeedMultiplier,
            canBounce = this.canBounce,
            maxBounces = this.maxBounces,
            canPenetrate = this.canPenetrate,
            maxPenetrations = this.maxPenetrations,
            bulletLifetime = this.bulletLifetime,
            destroyOnWallHit = this.destroyOnWallHit,
            muzzleFlash = this.muzzleFlash,
            shootSound = this.shootSound,
            reloadSound = this.reloadSound,
            source = this.source,
            cost = this.cost,
            dropRate = this.dropRate,
            // 创建一个新的WeaponUpgrade列表
            availableUpgrades = new List<WeaponUpgrade>()
        };
        
        // 转换升级配件
        foreach (var upgradeAsset in availableUpgrades)
        {
            // 如果升级配件不为空
            if (upgradeAsset != null)
            {
                // 将升级配件转换为WeaponUpgrade对象，并添加到列表中
                data.availableUpgrades.Add(upgradeAsset.ToWeaponUpgrade());
            }
        }
        
        // 返回新的WeaponData对象
        return data;
    }
    
    /// <summary>
    /// 验证配置有效性
    /// </summary>
    public bool ValidateConfig()
    {
        if (string.IsNullOrEmpty(weaponName))
        {
            Debug.LogError($"武器名称不能为空: {name}");
            return false;
        }
        
        if (string.IsNullOrEmpty(weaponID))
        {
            Debug.LogError($"武器ID不能为空: {weaponName}");
            return false;
        }
        
        if (bulletDamage <= 0)
        {
            Debug.LogError($"子弹伤害必须大于0: {weaponName}");
            return false;
        }
        
        return true;
    }
}

/// <summary>
/// 武器升级配件资产
/// </summary>
[CreateAssetMenu(fileName = "新升级配件", menuName = "武器系统/升级配件资产", order = 2)]
public class WeaponUpgradeAsset : ScriptableObject
{
    [Header("升级配件信息")]
    [Space(5)]
    [Tooltip("升级配件名称")]
    public string upgradeName = "新升级配件";
    
    [Tooltip("升级描述")]
    [TextArea(2, 4)]
    public string description = "描述升级效果...";
    
    [Tooltip("升级配件图标")]
    public Sprite upgradeIcon;
    
    [Tooltip("升级等级")]
    [Range(0, 5)]
    public int upgradeLevel = 1;
    
    [Tooltip("最大升级等级")]
    [Range(1, 10)]
    public int maxLevel = 3;
    
    [Header("数值改进")]
    [Space(5)]
    [Tooltip("伤害加成")]
    [Range(-50f, 100f)]
    public float damageBonus = 0f;
    
    [Tooltip("速度加成")]
    [Range(-10f, 20f)]
    public float speedBonus = 0f;
    
    [Tooltip("射速改进（负值=更快）")]
    [Range(-2f, 2f)]
    public float fireRateBonus = 0f;
    
    [Tooltip("弹药容量加成")]
    [Range(-20, 50)]
    public int ammoBonus = 0;
    
    [Tooltip("装弹速度改进（负值=更快）")]
    [Range(-5f, 5f)]
    public float reloadSpeedBonus = 0f;
    
    [Header("特性改进")]
    [Space(5)]
    [Tooltip("添加弹跳能力")]
    public bool addBounce = false;
    
    [Tooltip("弹跳次数加成")]
    [Range(0, 5)]
    public int bounceCountBonus = 0;
    
    [Tooltip("添加穿透能力")]
    public bool addPenetration = false;
    
    [Tooltip("穿透次数加成")]
    [Range(0, 5)]
    public int penetrationCountBonus = 0;
    
    [Tooltip("子弹生存时间加成")]
    [Range(-5f, 10f)]
    public float lifetimeBonus = 0f;
    
    [Header("获得设置")]
    [Space(5)]
    [Tooltip("升级来源")]
    public UpgradeSource source = UpgradeSource.Shop;
    
    [Tooltip("购买费用")]
    [Range(0, 5000)]
    public int cost = 100;
    
    [Tooltip("怪物掉落概率(0-1)")]
    [Range(0f, 1f)]
    public float dropRate = 0.1f;
    
    /// <summary>
    /// 转换为运行时WeaponUpgrade
    /// </summary>
    public WeaponUpgrade ToWeaponUpgrade()
    {
        return new WeaponUpgrade
        {
            upgradeName = this.upgradeName,
            description = this.description,
            upgradeIcon = this.upgradeIcon,
            upgradeLevel = this.upgradeLevel,
            maxLevel = this.maxLevel,
            damageBonus = this.damageBonus,
            speedBonus = this.speedBonus,
            fireRateBonus = this.fireRateBonus,
            ammoBonus = this.ammoBonus,
            reloadSpeedBonus = this.reloadSpeedBonus,
            addBounce = this.addBounce,
            bounceCountBonus = this.bounceCountBonus,
            addPenetration = this.addPenetration,
            penetrationCountBonus = this.penetrationCountBonus,
            lifetimeBonus = this.lifetimeBonus,
            source = this.source,
            cost = this.cost,
            dropRate = this.dropRate,
            isObtained = false
        };
    }
}
