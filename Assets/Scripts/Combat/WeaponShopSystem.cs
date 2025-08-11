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
    // public float upgradeDropChance = 0.7f; // 升级配件掉落概率相对于武器 [已禁用]
    
    [Header("商店物品生成概率")]
    [Tooltip("武器在商店中出现的权重")]
    [Range(0f, 10f)]
    public float weaponSpawnWeight = 3f;
    
    [Tooltip("武器升级在商店中出现的权重")]
    [Range(0f, 10f)]
    public float upgradeSpawnWeight = 4f;
    
    [Tooltip("道具在商店中出现的权重")]
    [Range(0f, 10f)]
    public float itemSpawnWeight = 3f;
    
    [Header("数据库引用")]
    [Tooltip("武器数据库引用")]
    public WeaponDatabase weaponDatabase;
    
    [Tooltip("道具数据库引用")]
    public ItemDatabase itemDatabase;
    
    [Header("道具系统设置")]
    [Tooltip("商店中道具的价格倍数")]
    [Range(0.5f, 2f)]
    public float itemPriceMultiplier = 1.2f;
    
    [Tooltip("按稀有度调整价格")]
    public bool adjustPriceByRarity = true;
    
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
            else if (itemType == ShopItemType.Item)
            {
                var itemData = ItemManager.Instance?.itemDatabase?.GetItemConfig(itemID);
                return itemData?.itemName ?? "未知道具";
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
            else if (itemType == ShopItemType.Item)
            {
                var itemData = ItemManager.Instance?.itemDatabase?.GetItemConfig(itemID);
                if (itemData != null)
                {
                    return itemData.description;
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
        
        if (WeaponUpgradeSystem.Instance == null || weaponDatabase == null) 
        {
            Debug.LogWarning("武器升级系统或武器数据库未初始化，无法刷新商店");
            return;
        }
        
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
        
        // 生成武器物品（按权重）
        GenerateWeaponItems(items);
        
        // 生成升级物品（按权重）
        GenerateUpgradeItems(items);
        
        // 生成道具物品（按权重）
        GenerateItemItems(items);
        
        // 按权重随机排序
        items = ShuffleItemsByWeight(items);
        
        return items;
    }
    
    /// <summary>
    /// 生成武器商店物品
    /// </summary>
    private void GenerateWeaponItems(List<ShopItem> items)
    {
        if (weaponDatabase == null || WeaponUpgradeSystem.Instance == null) return;
        
        foreach (var weaponConfig in weaponDatabase.allWeapons)
        {
            if (weaponConfig != null && 
                !WeaponUpgradeSystem.Instance.IsWeaponOwned(weaponConfig.weaponID) && 
                weaponConfig.source == WeaponSource.Shop)
            {
                // 按权重添加多次以提高出现概率
                for (int i = 0; i < Mathf.RoundToInt(weaponSpawnWeight); i++)
                {
                    items.Add(new ShopItem
                    {
                        itemType = ShopItemType.Weapon,
                        weaponID = weaponConfig.weaponID,
                        price = weaponConfig.cost
                    });
                }
            }
        }
    }
    
    /// <summary>
    /// 生成升级商店物品
    /// </summary>
    private void GenerateUpgradeItems(List<ShopItem> items)
    {
        if (WeaponUpgradeSystem.Instance == null) return;
        
        foreach (var weapon in WeaponUpgradeSystem.Instance.GetOwnedWeapons())
        {
            foreach (var upgrade in weapon.availableUpgrades)
            {
                if (upgrade.upgradeLevel < upgrade.maxLevel && 
                    upgrade.source == UpgradeSource.Shop)
                {
                    // 按权重添加多次
                    for (int i = 0; i < Mathf.RoundToInt(upgradeSpawnWeight); i++)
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
        }
    }
    
    /// <summary>
    /// 生成道具商店物品
    /// </summary>
    private void GenerateItemItems(List<ShopItem> items)
    {
        if (itemDatabase == null || ItemManager.Instance == null) return;
        
        var availableItems = itemDatabase.GetShopItems();
        foreach (var itemConfig in availableItems)
        {
            // 检查是否已经拥有且不可堆叠
            if (!itemConfig.canStack && ItemManager.Instance.HasItem(itemConfig.itemID))
                continue;
                
            // 如果可以堆叠，检查是否达到最大层数
            if (itemConfig.canStack)
            {
                var ownedItem = ItemManager.Instance.GetItem(itemConfig.itemID);
                if (ownedItem != null && ownedItem.currentStacks >= itemConfig.maxStacks)
                    continue;
            }
            
            // 计算价格（基于稀有度调整）
            int itemPrice = CalculateItemPrice(itemConfig);
            
            // 按权重和稀有度添加
            float rarityWeight = GetRarityWeight(itemConfig.rarity);
            int spawnCount = Mathf.RoundToInt(itemSpawnWeight * rarityWeight);
            
            for (int i = 0; i < spawnCount; i++)
            {
                items.Add(new ShopItem
                {
                    itemType = ShopItemType.Item,
                    itemID = itemConfig.itemID,
                    price = itemPrice
                });
            }
        }
    }
    
    /// <summary>
    /// 计算道具价格
    /// </summary>
    private int CalculateItemPrice(ItemConfigAsset itemConfig)
    {
        float basePrice = itemConfig.cost * itemPriceMultiplier;
        
        if (adjustPriceByRarity)
        {
            float rarityMultiplier = GetRarityPriceMultiplier(itemConfig.rarity);
            basePrice *= rarityMultiplier;
        }
        
        return Mathf.RoundToInt(basePrice);
    }
    
    /// <summary>
    /// 获取稀有度权重（影响出现概率）
    /// </summary>
    private float GetRarityWeight(ItemRarity rarity)
    {
        switch (rarity)
        {
            case ItemRarity.Common: return 1.5f;
            case ItemRarity.Uncommon: return 1.0f;
            case ItemRarity.Rare: return 0.6f;
            case ItemRarity.Epic: return 0.3f;
            case ItemRarity.Legendary: return 0.1f;
            default: return 1.0f;
        }
    }
    
    /// <summary>
    /// 获取稀有度价格倍数
    /// </summary>
    private float GetRarityPriceMultiplier(ItemRarity rarity)
    {
        switch (rarity)
        {
            case ItemRarity.Common: return 0.8f;
            case ItemRarity.Uncommon: return 1.0f;
            case ItemRarity.Rare: return 1.5f;
            case ItemRarity.Epic: return 2.0f;
            case ItemRarity.Legendary: return 3.0f;
            default: return 1.0f;
        }
    }
    
    /// <summary>
    /// 按权重随机打乱物品列表
    /// </summary>
    private List<ShopItem> ShuffleItemsByWeight(List<ShopItem> items)
    {
        // 使用 Fisher-Yates 洗牌算法
        for (int i = items.Count - 1; i > 0; i--)
        {
            int randomIndex = Random.Range(0, i + 1);
            ShopItem temp = items[i];
            items[i] = items[randomIndex];
            items[randomIndex] = temp;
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
        
        if (!WeaponUpgradeSystem.Instance.HasEnoughCoins(item.price))
        {
            Debug.LogWarning("金币不足");
            return false;
        }
        
        // 扣除金币
        if (!WeaponUpgradeSystem.Instance.SpendCoins(item.price))
        {
            Debug.LogWarning("金币扣除失败");
            return false;
        }
        item.isPurchased = true;
        
        // 处理购买逻辑
        bool purchaseSuccess = false;
        
        if (item.itemType == ShopItemType.Weapon)
        {
            WeaponUpgradeSystem.Instance.UnlockWeapon(item.weaponID);
            Debug.Log($"购买武器: {item.GetDisplayName()}");
            purchaseSuccess = true;
        }
        else if (item.itemType == ShopItemType.Upgrade)
        {
            WeaponUpgradeSystem.Instance.PurchaseUpgrade(item.weaponID, item.upgradeName);
            Debug.Log($"购买升级: {item.GetDisplayName()}");
            purchaseSuccess = true;
        }
        else if (item.itemType == ShopItemType.Item)
        {
            purchaseSuccess = PurchaseItemLogic(item);
        }
        
        if (!purchaseSuccess)
        {
            // 退还金币
            WeaponUpgradeSystem.Instance.AddCoins(item.price);
            item.isPurchased = false;
            Debug.LogWarning("购买失败，已退还金币");
        }
        
        return purchaseSuccess;
    }
    
    /// <summary>
    /// 处理道具购买逻辑
    /// </summary>
    private bool PurchaseItemLogic(ShopItem shopItem)
    {
        if (ItemManager.Instance == null)
        {
            Debug.LogError("ItemManager实例不存在");
            return false;
        }
        
        // 从数据库获取道具配置
        var itemConfig = itemDatabase?.GetItemConfig(shopItem.itemID);
        if (itemConfig == null)
        {
            Debug.LogError($"找不到道具配置: {shopItem.itemID}");
            return false;
        }
        
        // 检查是否可以购买
        if (!itemConfig.canStack && ItemManager.Instance.HasItem(shopItem.itemID))
        {
            Debug.LogWarning($"道具 {itemConfig.itemName} 不可堆叠且已拥有");
            return false;
        }
        
        if (itemConfig.canStack)
        {
            var existingItem = ItemManager.Instance.GetItem(shopItem.itemID);
            if (existingItem != null && existingItem.currentStacks >= itemConfig.maxStacks)
            {
                Debug.LogWarning($"道具 {itemConfig.itemName} 已达到最大堆叠数量");
                return false;
            }
        }
        
        // 添加道具到玩家库存
        bool addResult = ItemManager.Instance.AddItem(shopItem.itemID);
        
        if (addResult)
        {
            Debug.Log($"购买道具成功: {itemConfig.itemName}");
            
            // 🔥 新增：触发UI刷新
            var localPlayer = LocalPlayerHelper.GetLocalPlayer();
            if (localPlayer != null)
            {
                var playerStats = localPlayer.GetComponent<PlayerStats>();
                if (playerStats != null)
                {
                    playerStats.ForceUpdateUI();
                }
            }
            
            // 播放购买音效（如果需要）
            if (AudioManager.Instance != null)
            {
                AudioManager.Instance.PlaySound("ItemPurchase");
            }
        }
        
        return addResult;
    }
    
    /// <summary>
    /// 付费刷新商店
    /// </summary>
    public bool RefreshShopWithCost()
    {
        if (!WeaponUpgradeSystem.Instance.HasEnoughCoins(dailyRefreshCost))
        {
            Debug.LogWarning("金币不足以刷新商店");
            return false;
        }
        
        if (WeaponUpgradeSystem.Instance.SpendCoins(dailyRefreshCost))
        {
            RefreshShop();
            Debug.Log($"已付费刷新商店，消耗金币: {dailyRefreshCost}");
            return true;
        }
        else
        {
            Debug.LogWarning("金币扣除失败，无法刷新商店");
            return false;
        }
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
        if (weaponDatabase != null)
        {
            foreach (var weaponConfig in weaponDatabase.allWeapons)
            {
                if (weaponConfig != null && 
                    !WeaponUpgradeSystem.Instance.IsWeaponOwned(weaponConfig.weaponID) && 
                    weaponConfig.source == WeaponSource.EnemyDrop)
                {
                    // 武器掉落权重较低
                    for (int i = 0; i < Mathf.RoundToInt(weaponConfig.dropRate * 100); i++)
                    {
                        possibleDrops.Add(weaponConfig.ToWeaponData());
                    }
                }
            }
        }
        
        // 添加已拥有武器的升级配件（较高概率）
        foreach (var weapon in WeaponUpgradeSystem.Instance.GetOwnedWeapons())
        {
            foreach (var upgrade in weapon.availableUpgrades)
            {
                // 升级配件掉落已禁用
                // if (upgrade.upgradeLevel < upgrade.maxLevel && 
                //     upgrade.source == UpgradeSource.EnemyDrop)
                // {
                //     float weight = upgrade.dropRate * 0.7f * 100;
                //     for (int i = 0; i < Mathf.RoundToInt(weight); i++)
                //     {
                //         possibleDrops.Add(new { weapon, upgrade });
                //     }
                // }
            }
        }
        
        // 添加道具掉落
        if (itemDatabase != null)
        {
            var droppableItems = itemDatabase.GetDroppableItems();
            foreach (var itemConfig in droppableItems)
            {
                // 道具掉落权重基于稀有度
                float rarityWeight = GetRarityWeight(itemConfig.rarity);
                float dropWeight = itemConfig.dropWeight * rarityWeight * 50; // 调整道具掉落基数
                
                for (int i = 0; i < Mathf.RoundToInt(dropWeight); i++)
                {
                    possibleDrops.Add(itemConfig);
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
            else if (randomDrop is ItemConfigAsset itemConfig)
            {
                CreateItemDrop(itemConfig, dropPosition);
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
        
        // 触发武器升级事件
        WeaponUpgradeSystem.TriggerWeaponUpgradeEvent(weapon.weaponID);
        
        // TODO: 创建实际的掉落物体
        // GameObject dropItem = Instantiate(upgradeDropPrefab, position, Quaternion.identity);
        // dropItem.GetComponent<UpgradeDrop>().Setup(weapon, upgrade);
    }
    
    /// <summary>
    /// 创建道具掉落物
    /// </summary>
    private void CreateItemDrop(ItemConfigAsset itemConfig, Vector3 position)
    {
        // 这里应该创建一个可拾取的物品GameObject
        // 为了简化，我们直接给玩家
        if (ItemManager.Instance != null)
        {
            bool success = ItemManager.Instance.AddItem(itemConfig.itemID);
            if (success)
            {
                // 给予一些金币作为奖励
                int coinReward = Mathf.RoundToInt(itemConfig.cost * 0.1f);
                WeaponUpgradeSystem.Instance.AddCoins(coinReward);
                
                Debug.Log($"掉落道具: {itemConfig.itemName} (+{coinReward} 金币)");
            }
        }
        
        // TODO: 创建实际的掉落物体
        // GameObject dropItem = Instantiate(itemDropPrefab, position, Quaternion.identity);
        // dropItem.GetComponent<ItemDrop>().Setup(itemConfig);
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