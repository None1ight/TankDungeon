using System.Collections.Generic;
using UnityEngine;

[System.Serializable]
public class WeaponUpgrade
{
    [Header("升级配件信息")]
    public string upgradeName;
    public string description;
    public Sprite upgradeIcon;
    public int upgradeLevel;
    public int maxLevel = 3;
    
    [Header("数值改进")]
    public float damageBonus = 0f;
    public float speedBonus = 0f;
    public float fireRateBonus = 0f;  // 负值表示射速更快
    public int ammoBonus = 0;
    public float reloadSpeedBonus = 0f;  // 负值表示装弹更快
    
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
    public float dropRate = 0.1f; // 怪物掉落概率
}

public enum UpgradeSource
{
    Shop,       // 商店购买
    EnemyDrop,  // 怪物掉落
    Chest,      // 宝箱
    Quest       // 任务奖励
}

[System.Serializable]
public class WeaponData
{
    [Header("武器基本信息")]
    public string weaponName;
    public string weaponID; // 唯一标识符
    public Sprite weaponIcon;
    public GameObject weaponPrefab;
    public WeaponType weaponType;
    
    [Header("子弹设置")]
    public GameObject bulletPrefab;
    public float bulletSpeed = 10f;
    public float bulletDamage = 25f;
    public float fireRate = 0.5f;
    public int maxAmmo = 30;
    public float reloadTime = 2f;
    
    [Header("移动影响")]
    public float moveSpeedMultiplier = 1f; // 使用武器时的移动速度倍数
    public float aimingSpeedMultiplier = 0.5f; // 瞄准时的移动速度倍数
    
    [Header("子弹特性")]
    public bool canBounce = false;
    public int maxBounces = 0;
    public bool canPenetrate = false;
    public int maxPenetrations = 0;
    public float bulletLifetime = 5f;
    public bool destroyOnWallHit = true;
    
    [Header("特殊效果")]
    public GameObject muzzleFlash;
    public AudioClip shootSound;
    public AudioClip reloadSound;
    
    [Header("获得设置")]
    public bool isObtained = false;
    public WeaponSource source = WeaponSource.Shop;
    public int cost = 500;
    public float dropRate = 0.05f; // 怪物掉落概率
    
    [Header("升级配件")]
    public List<WeaponUpgrade> availableUpgrades = new List<WeaponUpgrade>();
    
    // 计算最终属性（基础属性 + 升级加成）
    public float GetFinalDamage()
    {
        float bonus = 0f;
        foreach (var upgrade in availableUpgrades)
        {
            if (upgrade.isObtained)
                bonus += upgrade.damageBonus * upgrade.upgradeLevel;
        }
        return bulletDamage + bonus;
    }
    
    public float GetFinalSpeed()
    {
        float bonus = 0f;
        foreach (var upgrade in availableUpgrades)
        {
            if (upgrade.isObtained)
                bonus += upgrade.speedBonus * upgrade.upgradeLevel;
        }
        return bulletSpeed + bonus;
    }
    
    public float GetFinalFireRate()
    {
        float bonus = 0f;
        foreach (var upgrade in availableUpgrades)
        {
            if (upgrade.isObtained)
                bonus += upgrade.fireRateBonus * upgrade.upgradeLevel;
        }
        return Mathf.Max(0.05f, fireRate + bonus); // 最小射击间隔0.05秒
    }
    
    public int GetFinalMaxAmmo()
    {
        int bonus = 0;
        foreach (var upgrade in availableUpgrades)
        {
            if (upgrade.isObtained)
                bonus += upgrade.ammoBonus * upgrade.upgradeLevel;
        }
        return maxAmmo + bonus;
    }
    
    public float GetFinalReloadTime()
    {
        float bonus = 0f;
        foreach (var upgrade in availableUpgrades)
        {
            if (upgrade.isObtained)
                bonus += upgrade.reloadSpeedBonus * upgrade.upgradeLevel;
        }
        return Mathf.Max(0.5f, reloadTime + bonus); // 最小装弹时间0.5秒
    }
    
    public bool GetFinalCanBounce()
    {
        if (canBounce) return true;
        foreach (var upgrade in availableUpgrades)
        {
            if (upgrade.isObtained && upgrade.addBounce)
                return true;
        }
        return false;
    }
    
    public int GetFinalMaxBounces()
    {
        int total = maxBounces;
        foreach (var upgrade in availableUpgrades)
        {
            if (upgrade.isObtained)
                total += upgrade.bounceCountBonus * upgrade.upgradeLevel;
        }
        return total;
    }
    
    public bool GetFinalCanPenetrate()
    {
        if (canPenetrate) return true;
        foreach (var upgrade in availableUpgrades)
        {
            if (upgrade.isObtained && upgrade.addPenetration)
                return true;
        }
        return false;
    }
    
    public int GetFinalMaxPenetrations()
    {
        int total = maxPenetrations;
        foreach (var upgrade in availableUpgrades)
        {
            if (upgrade.isObtained)
                total += upgrade.penetrationCountBonus * upgrade.upgradeLevel;
        }
        return total;
    }
    
    public float GetFinalBulletLifetime()
    {
        float bonus = 0f;
        foreach (var upgrade in availableUpgrades)
        {
            if (upgrade.isObtained)
                bonus += upgrade.lifetimeBonus * upgrade.upgradeLevel;
        }
        return bulletLifetime + bonus;
    }
}

public enum WeaponType
{
    Pistol,
    Rifle,
    Shotgun,
    Sniper,
    Heavy,
    Special
}

public enum WeaponSource
{
    Shop,
    EnemyDrop,
    Chest,
    Quest,
    StartingWeapon
}

public class WeaponUpgradeSystem : MonoBehaviour
{
    [Header("玩家武器库")]
    public List<WeaponData> ownedWeapons = new List<WeaponData>();
    public List<WeaponData> allWeapons = new List<WeaponData>(); // 所有可获得的武器
    
    [Header("货币系统")]
    public int playerCoins = 0;
    
    public static WeaponUpgradeSystem Instance { get; private set; }
    
    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
            InitializeSystem();
        }
        else
        {
            Destroy(gameObject);
        }
    }
    
    private void InitializeSystem()
    {
        // 确保玩家至少有一把起始武器
        if (ownedWeapons.Count == 0 && allWeapons.Count > 0)
        {
            var startingWeapon = allWeapons.Find(w => w.source == WeaponSource.StartingWeapon);
            if (startingWeapon != null)
            {
                UnlockWeapon(startingWeapon.weaponID);
            }
        }
    }
    
    /// <summary>
    /// 解锁武器
    /// </summary>
    public bool UnlockWeapon(string weaponID)
    {
        var weapon = allWeapons.Find(w => w.weaponID == weaponID);
        if (weapon == null) return false;
        
        if (!IsWeaponOwned(weaponID))
        {
            weapon.isObtained = true;
            ownedWeapons.Add(weapon);
            Debug.Log($"解锁武器: {weapon.weaponName}");
            
            // 通知武器系统装备新武器
            var weaponSystem = FindObjectOfType<WeaponSystem>();
                    if (weaponSystem != null)
        {
            weaponSystem.OnWeaponUnlocked(weaponID);
        }
        
        // 通知UI系统显示武器解锁
        if (UIManager.Instance != null)
        {
            var unlockedWeapon = GetWeaponData(weaponID);
            if (unlockedWeapon != null)
            {
                UIManager.Instance.ShowWeaponUnlockedNotification(unlockedWeapon.weaponName);
            }
        }
            
            return true;
        }
        
        return false;
    }
    
    /// <summary>
    /// 检查武器是否已拥有
    /// </summary>
    public bool IsWeaponOwned(string weaponID)
    {
        return ownedWeapons.Exists(w => w.weaponID == weaponID);
    }
    
    /// <summary>
    /// 购买武器升级
    /// </summary>
    public bool PurchaseUpgrade(string weaponID, string upgradeName)
    {
        var weapon = ownedWeapons.Find(w => w.weaponID == weaponID);
        if (weapon == null) return false;
        
        var upgrade = weapon.availableUpgrades.Find(u => u.upgradeName == upgradeName);
        if (upgrade == null) return false;
        
        // 检查是否已达到最大等级
        if (upgrade.upgradeLevel >= upgrade.maxLevel) return false;
        
        // 检查货币是否足够
        if (playerCoins < upgrade.cost) return false;
        
        // 购买升级
        playerCoins -= upgrade.cost;
        upgrade.upgradeLevel++;
        upgrade.isObtained = true;
        
        Debug.Log($"购买升级: {weapon.weaponName} - {upgrade.upgradeName} (等级 {upgrade.upgradeLevel})");
        return true;
    }
    
    /// <summary>
    /// 获得随机武器或升级（怪物掉落）
    /// </summary>
    public void RollRandomDrop()
    {
        List<object> availableDrops = new List<object>();
        
        // 添加未拥有的武器到掉落池
        foreach (var weapon in allWeapons)
        {
            if (!weapon.isObtained && weapon.source == WeaponSource.EnemyDrop)
            {
                // 根据掉落率添加多次（提高概率）
                int entries = Mathf.RoundToInt(weapon.dropRate * 100);
                for (int i = 0; i < entries; i++)
                {
                    availableDrops.Add(weapon);
                }
            }
        }
        
        // 添加已拥有武器的升级配件到掉落池
        foreach (var weapon in ownedWeapons)
        {
            foreach (var upgrade in weapon.availableUpgrades)
            {
                if (upgrade.upgradeLevel < upgrade.maxLevel && upgrade.source == UpgradeSource.EnemyDrop)
                {
                    int entries = Mathf.RoundToInt(upgrade.dropRate * 100);
                    for (int i = 0; i < entries; i++)
                    {
                        availableDrops.Add(new { weapon, upgrade });
                    }
                }
            }
        }
        
        // 随机选择掉落
        if (availableDrops.Count > 0)
        {
            var randomDrop = availableDrops[Random.Range(0, availableDrops.Count)];
            
            if (randomDrop is WeaponData weapon)
            {
                UnlockWeapon(weapon.weaponID);
            }
            else
            {
                // 使用反射安全地获取匿名类型的属性
                var dropType = randomDrop.GetType();
                var weaponProperty = dropType.GetProperty("weapon");
                var upgradeProperty = dropType.GetProperty("upgrade");
                
                if (weaponProperty != null && upgradeProperty != null)
                {
                    WeaponData w = (WeaponData)weaponProperty.GetValue(randomDrop);
                    WeaponUpgrade u = (WeaponUpgrade)upgradeProperty.GetValue(randomDrop);
                    
                    u.upgradeLevel++;
                    u.isObtained = true;
                    Debug.Log($"获得升级: {w.weaponName} - {u.upgradeName} (等级 {u.upgradeLevel})");
                }
            }
        }
    }
    
    /// <summary>
    /// 添加货币
    /// </summary>
    public void AddCoins(int amount)
    {
        playerCoins += amount;
        Debug.Log($"获得金币: {amount}, 总计: {playerCoins}");
    }
    
    /// <summary>
    /// 获取武器数据
    /// </summary>
    public WeaponData GetWeaponData(string weaponID)
    {
        return ownedWeapons.Find(w => w.weaponID == weaponID) ?? 
               allWeapons.Find(w => w.weaponID == weaponID);
    }
    
    /// <summary>
    /// 获取武器的当前移动速度倍数
    /// </summary>
    public float GetWeaponMoveSpeedMultiplier(string weaponID, bool isAiming = false)
    {
        var weapon = GetWeaponData(weaponID);
        if (weapon == null) return 1f;
        
        float multiplier = isAiming ? weapon.aimingSpeedMultiplier : weapon.moveSpeedMultiplier;
        
        // 可以添加升级影响移动速度的逻辑
        foreach (var upgrade in weapon.availableUpgrades)
        {
            if (upgrade.isObtained && upgrade.upgradeLevel > 0)
            {
                // 这里可以添加影响移动速度的升级配件
                // multiplier += upgrade.moveSpeedBonus * upgrade.upgradeLevel;
            }
        }
        
        return multiplier;
    }
}