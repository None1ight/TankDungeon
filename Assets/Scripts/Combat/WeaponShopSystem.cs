using System.Collections.Generic;
using UnityEngine;
using System.Linq;

/// <summary>
/// 武器商店和掉落系统
/// </summary>
public class WeaponShopSystem : MonoBehaviour
{
    [Header("商店设置")]
    public int dailyRefreshCost = 50; // 刷新商店的费用
    public int maxShopItems = 6; // 商店最大物品数量
    public float upgradeDropChance = 0.7f; // 升级配件掉落概率相对于武器
    
    [Header("当前商店物品")]
    public List<ShopItem> currentShopItems = new List<ShopItem>();
    
    public static WeaponShopSystem Instance { get; private set; }
    
    [System.Serializable]
    public class ShopItem
    {
        public ShopItemType itemType;
        public string weaponID;      // 如果是武器
        public string upgradeName;   // 如果是升级配件
        public string itemID;        // 如果是道具
        public int price;
        public bool isPurchased = false;
        
        public string GetDisplayName()
        {
            if (itemType == ShopItemType.Weapon)
            {
                var weapon = WeaponUpgradeSystem.Instance?.GetWeaponData(weaponID);
                return weapon?.weaponName ?? "未知武器";
            }
            else if (itemType == ShopItemType.Upgrade)
            {
                var weapon = WeaponUpgradeSystem.Instance?.GetWeaponData(weaponID);
                if (weapon != null)
                {
                    var upgrade = weapon.availableUpgrades.Find(u => u.upgradeName == upgradeName);
                    return $"{weapon.weaponName} - {upgrade?.upgradeName ?? "未知升级"}";
                }
            }
            return "未知物品";
        }
        
        public string GetDescription()
        {
            if (itemType == ShopItemType.Weapon)
            {
                var weapon = WeaponUpgradeSystem.Instance?.GetWeaponData(weaponID);
                if (weapon != null)
                {
                    return $"伤害: {weapon.bulletDamage}, 射速: {weapon.fireRate:F1}s, 弹药: {weapon.maxAmmo}";
                }
            }
            else if (itemType == ShopItemType.Upgrade)
            {
                var weapon = WeaponUpgradeSystem.Instance?.GetWeaponData(weaponID);
                if (weapon != null)
                {
                    var upgrade = weapon.availableUpgrades.Find(u => u.upgradeName == upgradeName);
                    if (upgrade != null)
                    {
                        return upgrade.description + $" (等级 {upgrade.upgradeLevel + 1})";
                    }
                }
            }
            return "暂无描述";
        }
    }
    
    public enum ShopItemType
    {
        Weapon,
        Upgrade,
        Item // 新增道具类型
    }
    
    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            //DontDestroyOnLoad(gameObject);
        }
        else
        {
            Destroy(gameObject);
        }
    }
    
    private void Start()
    {
        // 初始化商店
        RefreshShop();
    }
    
    /// <summary>
    /// 刷新商店物品
    /// </summary>
    public void RefreshShop()
    {
        currentShopItems.Clear();
        
        if (WeaponUpgradeSystem.Instance == null) return;
        
        List<ShopItem> availableItems = GenerateAvailableItems();
        
        // 随机选择商店物品
        while (currentShopItems.Count < maxShopItems && availableItems.Count > 0)
        {
            int randomIndex = Random.Range(0, availableItems.Count);
            currentShopItems.Add(availableItems[randomIndex]);
            availableItems.RemoveAt(randomIndex);
        }
        
        Debug.Log($"商店已刷新，当前物品数量: {currentShopItems.Count}");
    }
    
    /// <summary>
    /// 生成可用的商店物品列表
    /// </summary>
    private List<ShopItem> GenerateAvailableItems()
    {
        List<ShopItem> items = new List<ShopItem>();
        
        // 添加未拥有的武器
        foreach (var weapon in WeaponUpgradeSystem.Instance.allWeapons)
        {
            if (!WeaponUpgradeSystem.Instance.IsWeaponOwned(weapon.weaponID) && 
                weapon.source == WeaponSource.Shop)
            {
                items.Add(new ShopItem
                {
                    itemType = ShopItemType.Weapon,
                    weaponID = weapon.weaponID,
                    price = weapon.cost
                });
            }
        }
        
        // 添加已拥有武器的升级配件
        foreach (var weapon in WeaponUpgradeSystem.Instance.GetOwnedWeapons())
        {
            foreach (var upgrade in weapon.availableUpgrades)
            {
                if (upgrade.upgradeLevel < upgrade.maxLevel && 
                    upgrade.source == UpgradeSource.Shop)
                {
                    items.Add(new ShopItem
                    {
                        itemType = ShopItemType.Upgrade,
                        weaponID = weapon.weaponID,
                        upgradeName = upgrade.upgradeName,
                        price = upgrade.cost
                    });
                }
            }
        }
        
        return items;
    }
    
    /// <summary>
    /// 购买物品
    /// </summary>
    public bool PurchaseItem(int itemIndex)
    {
        if (itemIndex < 0 || itemIndex >= currentShopItems.Count)
        {
            Debug.LogWarning("无效的物品索引");
            return false;
        }
        
        var item = currentShopItems[itemIndex];
        if (item.isPurchased)
        {
            Debug.LogWarning("物品已购买");
            return false;
        }
        
        if (WeaponUpgradeSystem.Instance.playerCoins < item.price)
        {
            Debug.LogWarning("金币不足");
            return false;
        }
        
        // 扣除金币
        WeaponUpgradeSystem.Instance.playerCoins -= item.price;
        item.isPurchased = true;
        
        // 处理购买逻辑
        if (item.itemType == ShopItemType.Weapon)
        {
            WeaponUpgradeSystem.Instance.UnlockWeapon(item.weaponID);
            Debug.Log($"购买武器: {item.GetDisplayName()}");
        }
        else if (item.itemType == ShopItemType.Upgrade)
        {
            WeaponUpgradeSystem.Instance.PurchaseUpgrade(item.weaponID, item.upgradeName);
            Debug.Log($"购买升级: {item.GetDisplayName()}");
        }
        
        return true;
    }
    
    /// <summary>
    /// 付费刷新商店
    /// </summary>
    public bool RefreshShopWithCost()
    {
        if (WeaponUpgradeSystem.Instance.playerCoins < dailyRefreshCost)
        {
            Debug.LogWarning("金币不足以刷新商店");
            return false;
        }
        
        WeaponUpgradeSystem.Instance.playerCoins -= dailyRefreshCost;
        RefreshShop();
        Debug.Log($"已付费刷新商店，消耗金币: {dailyRefreshCost}");
        return true;
    }
    
    /// <summary>
    /// 怪物掉落处理
    /// </summary>
    public void HandleEnemyDrop(Vector3 dropPosition, int enemyLevel = 1)
    {
        // 计算掉落概率（基于敌人等级）
        float baseDropChance = 0.1f; // 基础10%掉落率
        float actualDropChance = baseDropChance + (enemyLevel * 0.02f); // 每级增加2%
        
        if (Random.value > actualDropChance) return;
        
        // 确定掉落类型
        List<object> possibleDrops = new List<object>();
        
        // 添加未拥有的武器（较低概率）
        foreach (var weapon in WeaponUpgradeSystem.Instance.allWeapons)
        {
            if (!WeaponUpgradeSystem.Instance.IsWeaponOwned(weapon.weaponID) && 
                weapon.source == WeaponSource.EnemyDrop)
            {
                // 武器掉落权重较低
                for (int i = 0; i < Mathf.RoundToInt(weapon.dropRate * 100); i++)
                {
                    possibleDrops.Add(weapon);
                }
            }
        }
        
        // 添加已拥有武器的升级配件（较高概率）
        foreach (var weapon in WeaponUpgradeSystem.Instance.GetOwnedWeapons())
        {
            foreach (var upgrade in weapon.availableUpgrades)
            {
                if (upgrade.upgradeLevel < upgrade.maxLevel && 
                    upgrade.source == UpgradeSource.EnemyDrop)
                {
                    // 升级配件掉落权重较高
                    float weight = upgrade.dropRate * upgradeDropChance * 100;
                    for (int i = 0; i < Mathf.RoundToInt(weight); i++)
                    {
                        possibleDrops.Add(new { weapon, upgrade });
                    }
                }
            }
        }
        
        // 执行掉落
        if (possibleDrops.Count > 0)
        {
            var randomDrop = possibleDrops[Random.Range(0, possibleDrops.Count)];
            
            if (randomDrop is WeaponData weapon)
            {
                CreateWeaponDrop(weapon, dropPosition);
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
                    CreateUpgradeDrop(w, u, dropPosition);
                }
            }
        }
    }
    
    /// <summary>
    /// 创建武器掉落物
    /// </summary>
    private void CreateWeaponDrop(WeaponData weapon, Vector3 position)
    {
        // 这里应该创建一个可拾取的物品GameObject
        // 为了简化，我们直接给玩家
        WeaponUpgradeSystem.Instance.UnlockWeapon(weapon.weaponID);
        
        // 给予一些金币作为奖励
        int coinReward = Random.Range(10, 30);
        WeaponUpgradeSystem.Instance.AddCoins(coinReward);
        
        Debug.Log($"掉落武器: {weapon.weaponName} (+{coinReward} 金币)");
        
        // TODO: 创建实际的掉落物体
        // GameObject dropItem = Instantiate(weaponDropPrefab, position, Quaternion.identity);
        // dropItem.GetComponent<WeaponDrop>().Setup(weapon);
    }
    
    /// <summary>
    /// 创建升级配件掉落物
    /// </summary>
    private void CreateUpgradeDrop(WeaponData weapon, WeaponUpgrade upgrade, Vector3 position)
    {
        // 这里应该创建一个可拾取的物品GameObject
        // 为了简化，我们直接给玩家
        upgrade.upgradeLevel++;
        upgrade.isObtained = true;
        
        // 给予一些金币作为奖励
        int coinReward = Random.Range(5, 15);
        WeaponUpgradeSystem.Instance.AddCoins(coinReward);
        
        Debug.Log($"掉落升级: {weapon.weaponName} - {upgrade.upgradeName} (等级 {upgrade.upgradeLevel}) (+{coinReward} 金币)");
        
        // TODO: 创建实际的掉落物体
        // GameObject dropItem = Instantiate(upgradeDropPrefab, position, Quaternion.identity);
        // dropItem.GetComponent<UpgradeDrop>().Setup(weapon, upgrade);
    }
    
    /// <summary>
    /// 获取商店状态信息
    /// </summary>
    public string GetShopStatusText()
    {
        string status = $"商店 (金币: {WeaponUpgradeSystem.Instance?.playerCoins ?? 0})\n";
        status += $"刷新费用: {dailyRefreshCost} 金币\n\n";
        
        for (int i = 0; i < currentShopItems.Count; i++)
        {
            var item = currentShopItems[i];
            string itemStatus = item.isPurchased ? "[已购买]" : $"[{item.price} 金币]";
            status += $"{i + 1}. {item.GetDisplayName()} {itemStatus}\n";
            status += $"   {item.GetDescription()}\n\n";
        }
        
        return status;
    }
} 