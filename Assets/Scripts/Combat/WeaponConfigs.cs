using UnityEngine;
using System.Collections.Generic;

[CreateAssetMenu(fileName = "WeaponConfig", menuName = "Combat/Weapon Configuration")]
public class WeaponConfig : ScriptableObject
{
    [Header("基础武器")]
    public WeaponData pistol;
    public WeaponData rifle;
    public WeaponData shotgun;
    public WeaponData sniper;
    public WeaponData laser;
    
    [Header("特殊武器")]
    public WeaponData bounceGun;
    public WeaponData penetrator;
    public WeaponData explosive;
    
    [Header("子弹预制体配置")]
    public BulletPrefabConfig bulletPrefabConfig;
    
    public static WeaponConfig CreateDefaultConfig()
    {
        var config = CreateInstance<WeaponConfig>();
        
        // 手枪 - 平衡型武器
        config.pistol = new WeaponData
        {
            weaponName = "标准手枪",
            weaponID = "pistol_standard",
            weaponType = WeaponType.Pistol,
            bulletSpeed = 8f,
            bulletDamage = 20f,
            fireRate = 0.3f,
            maxAmmo = 15,
            reloadTime = 1.5f,
            bulletLifetime = 3f,
            destroyOnWallHit = true,
            moveSpeedMultiplier = 1f, // 不影响移动
            aimingSpeedMultiplier = 0.8f, // 瞄准时稍微减速
            source = WeaponSource.StartingWeapon,
            cost = 0,
            dropRate = 0f,
            availableUpgrades = new List<WeaponUpgrade>
            {
                new WeaponUpgrade
                {
                    upgradeName = "扩容弹夹",
                    description = "增加弹夹容量",
                    upgradeLevel = 0,
                    maxLevel = 3,
                    ammoBonus = 5,
                    source = UpgradeSource.Shop,
                    cost = 100
                },
                new WeaponUpgrade
                {
                    upgradeName = "精准瞄具",
                    description = "提高子弹速度和射程",
                    upgradeLevel = 0,
                    maxLevel = 2,
                    speedBonus = 2f,
                    lifetimeBonus = 1f,
                    source = UpgradeSource.Shop,
                    cost = 150
                }
            }
        };
        
        // 步枪 - 高射速
        config.rifle = new WeaponData
        {
            weaponName = "突击步枪",
            weaponID = "rifle_assault",
            weaponType = WeaponType.Rifle,
            bulletSpeed = 12f,
            bulletDamage = 30f,
            fireRate = 0.1f,
            maxAmmo = 30,
            reloadTime = 2f,
            bulletLifetime = 4f,
            destroyOnWallHit = true,
            moveSpeedMultiplier = 0.9f, // 轻微减速
            aimingSpeedMultiplier = 0.6f, // 瞄准时明显减速
            source = WeaponSource.Shop,
            cost = 500,
            dropRate = 0.03f,
            availableUpgrades = new List<WeaponUpgrade>
            {
                new WeaponUpgrade
                {
                    upgradeName = "高速射击",
                    description = "提高射击速度",
                    upgradeLevel = 0,
                    maxLevel = 3,
                    fireRateBonus = -0.02f, // 负值表示射速更快
                    source = UpgradeSource.Shop,
                    cost = 200
                },
                new WeaponUpgrade
                {
                    upgradeName = "重型子弹",
                    description = "增加子弹伤害",
                    upgradeLevel = 0,
                    maxLevel = 3,
                    damageBonus = 8f,
                    source = UpgradeSource.EnemyDrop,
                    dropRate = 0.15f
                }
            }
        };
        
        // 散弹枪 - 近距离高伤害
        config.shotgun = new WeaponData
        {
            weaponName = "战术散弹枪",
            weaponID = "shotgun_tactical",
            weaponType = WeaponType.Shotgun,
            bulletSpeed = 6f,
            bulletDamage = 50f,
            fireRate = 0.8f,
            maxAmmo = 8,
            reloadTime = 3f,
            bulletLifetime = 2f,
            destroyOnWallHit = true,
            moveSpeedMultiplier = 0.8f, // 明显减速
            aimingSpeedMultiplier = 0.4f, // 瞄准时大幅减速
            source = WeaponSource.Shop,
            cost = 700,
            dropRate = 0.02f,
            availableUpgrades = new List<WeaponUpgrade>
            {
                new WeaponUpgrade
                {
                    upgradeName = "快速装填",
                    description = "减少装弹时间",
                    upgradeLevel = 0,
                    maxLevel = 2,
                    reloadSpeedBonus = -0.5f,
                    source = UpgradeSource.Shop,
                    cost = 250
                },
                new WeaponUpgrade
                {
                    upgradeName = "多重弹丸",
                    description = "解锁多重射击特性",
                    upgradeLevel = 0,
                    maxLevel = 1,
                    source = UpgradeSource.EnemyDrop,
                    dropRate = 0.05f
                }
            }
        };
        
        // 狙击枪 - 高伤害远程
        config.sniper = new WeaponData
        {
            weaponName = "精密狙击枪",
            weaponID = "sniper_precision",
            weaponType = WeaponType.Sniper,
            bulletSpeed = 20f,
            bulletDamage = 100f,
            fireRate = 1.5f,
            maxAmmo = 5,
            reloadTime = 4f,
            bulletLifetime = 6f,
            destroyOnWallHit = true,
            moveSpeedMultiplier = 0.7f, // 大幅减速
            aimingSpeedMultiplier = 0.3f, // 瞄准时极大减速
            source = WeaponSource.Shop,
            cost = 1200,
            dropRate = 0.01f,
            availableUpgrades = new List<WeaponUpgrade>
            {
                new WeaponUpgrade
                {
                    upgradeName = "穿甲弹",
                    description = "子弹可以穿透敌人",
                    upgradeLevel = 0,
                    maxLevel = 1,
                    addPenetration = true,
                    penetrationCountBonus = 2,
                    source = UpgradeSource.Shop,
                    cost = 500
                },
                new WeaponUpgrade
                {
                    upgradeName = "爆头伤害",
                    description = "大幅提高伤害",
                    upgradeLevel = 0,
                    maxLevel = 2,
                    damageBonus = 25f,
                    source = UpgradeSource.EnemyDrop,
                    dropRate = 0.08f
                }
            }
        };
        
        // 激光枪 - 穿透特性
        config.laser = new WeaponData
        {
            weaponName = "等离子激光枪",
            weaponID = "laser_plasma",
            weaponType = WeaponType.Special,
            bulletSpeed = 25f,
            bulletDamage = 40f,
            fireRate = 0.2f,
            maxAmmo = 50,
            reloadTime = 2.5f,
            bulletLifetime = 8f,
            canPenetrate = true,
            maxPenetrations = 3,
            destroyOnWallHit = false,
            moveSpeedMultiplier = 0.95f, // 轻微减速
            aimingSpeedMultiplier = 0.7f,
            source = WeaponSource.Shop,
            cost = 1000,
            dropRate = 0.015f,
            availableUpgrades = new List<WeaponUpgrade>
            {
                new WeaponUpgrade
                {
                    upgradeName = "能量增幅",
                    description = "提高激光威力和穿透能力",
                    upgradeLevel = 0,
                    maxLevel = 3,
                    damageBonus = 10f,
                    penetrationCountBonus = 1,
                    source = UpgradeSource.Shop,
                    cost = 300
                },
                new WeaponUpgrade
                {
                    upgradeName = "冷却系统",
                    description = "提高射击速度和减少过热",
                    upgradeLevel = 0,
                    maxLevel = 2,
                    fireRateBonus = -0.05f,
                    ammoBonus = 15,
                    source = UpgradeSource.EnemyDrop,
                    dropRate = 0.12f
                }
            }
        };
        
        // 反弹枪 - 特殊战术武器
        config.bounceGun = new WeaponData
        {
            weaponName = "量子反弹枪",
            weaponID = "bounce_quantum",
            weaponType = WeaponType.Special,
            bulletSpeed = 10f,
            bulletDamage = 25f,
            fireRate = 0.5f,
            maxAmmo = 20,
            reloadTime = 2f,
            bulletLifetime = 5f,
            canBounce = true,
            maxBounces = 3,
            destroyOnWallHit = false,
            moveSpeedMultiplier = 1f,
            aimingSpeedMultiplier = 0.8f,
            source = WeaponSource.EnemyDrop,
            cost = 800,
            dropRate = 0.02f,
            availableUpgrades = new List<WeaponUpgrade>
            {
                new WeaponUpgrade
                {
                    upgradeName = "多重反弹",
                    description = "增加反弹次数",
                    upgradeLevel = 0,
                    maxLevel = 3,
                    bounceCountBonus = 2,
                    source = UpgradeSource.Shop,
                    cost = 350
                },
                new WeaponUpgrade
                {
                    upgradeName = "智能瞄准",
                    description = "解锁智能反弹特性",
                    upgradeLevel = 0,
                    maxLevel = 1,
                    source = UpgradeSource.EnemyDrop,
                    dropRate = 0.03f
                }
            }
        };
        
        // 穿透枪 - 群体杀伤
        config.penetrator = new WeaponData
        {
            weaponName = "重型穿透枪",
            weaponID = "penetrator_heavy",
            weaponType = WeaponType.Heavy,
            bulletSpeed = 15f,
            bulletDamage = 35f,
            fireRate = 0.4f,
            maxAmmo = 25,
            reloadTime = 2.5f,
            bulletLifetime = 4f,
            canPenetrate = true,
            maxPenetrations = 5,
            destroyOnWallHit = false,
            moveSpeedMultiplier = 0.85f,
            aimingSpeedMultiplier = 0.5f,
            source = WeaponSource.Shop,
            cost = 900,
            dropRate = 0.02f,
            availableUpgrades = new List<WeaponUpgrade>
            {
                new WeaponUpgrade
                {
                    upgradeName = "无限穿透",
                    description = "移除穿透次数限制",
                    upgradeLevel = 0,
                    maxLevel = 1,
                    penetrationCountBonus = 999,
                    source = UpgradeSource.EnemyDrop,
                    dropRate = 0.01f
                },
                new WeaponUpgrade
                {
                    upgradeName = "穿透强化",
                    description = "穿透后伤害不衰减",
                    upgradeLevel = 0,
                    maxLevel = 1,
                    damageBonus = 15f,
                    source = UpgradeSource.Shop,
                    cost = 600
                }
            }
        };
        
        return config;
    }
} 