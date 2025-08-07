using System.Collections.Generic;
using UnityEngine;
using Photon.Pun;
using System;

/// <summary>
/// 道具管理器 - 管理玩家在游戏过程中获得的道具
/// </summary>
public class ItemManager : MonoBehaviourPun
{
    public static ItemManager Instance { get; private set; }

    [Header("道具配置")]
    [Tooltip("道具数据库")]
    public ItemDatabase itemDatabase;

    [Header("玩家道具")]
    [Tooltip("玩家当前拥有的道具")]
    [SerializeField] private List<ItemData> playerItems = new List<ItemData>();

    [Header("道具效果")]
    [Tooltip("是否自动应用道具效果")]
    public bool autoApplyEffects = true;

    // 事件
    public static event Action<ItemData> OnItemAdded;
    public static event Action<ItemData> OnItemRemoved;
    public static event Action<ItemData> OnItemStackChanged;

    // 缓存的效果值
    private Dictionary<ItemEffectType, float> cachedEffects = new Dictionary<ItemEffectType, float>();
    private bool effectsCacheDirty = true;
    
    // 玩家组件缓存
    private PlayerStats playerStats;
    private PlayerController playerController;
    private bool componentsInitialized = false;

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }
        else
        {
            Destroy(gameObject);
        }
    }

    private void Start()
    {
        InitializeItemManager();
    }

    private void InitializeItemManager()
    {
        // 加载道具数据库
        if (itemDatabase == null)
        {
            itemDatabase = Resources.Load<ItemDatabase>("ItemDatabase");
        }

        // 给予起始道具
        if (itemDatabase != null)
        {
            var startingItems = itemDatabase.GetStartingItemDataList();
            foreach (var item in startingItems)
            {
                AddItem(item, false); // 起始道具不触发网络同步
            }
        }

        // 初始化效果缓存
        RefreshEffectsCache();
    }

    #region 道具管理
    /// <summary>
    /// 添加道具
    /// </summary>
    public bool AddItem(string itemID, bool networkSync = true)
    {
        if (itemDatabase == null) return false;

        var itemConfig = itemDatabase.GetItemConfig(itemID);
        if (itemConfig == null)
        {
            Debug.LogWarning($"未找到道具配置: {itemID}");
            return false;
        }

        return AddItem(itemConfig.ToItemData(), networkSync);
    }

    /// <summary>
    /// 添加道具（使用ItemData）
    /// </summary>
    public bool AddItem(ItemData newItem, bool networkSync = true)
    {
        if (newItem == null) return false;

        // 检查是否已有相同道具
        var existingItem = GetItem(newItem.itemID);
        if (existingItem != null && existingItem.canStack)
        {
            // 可叠加道具，增加层数
            if (existingItem.AddStack(newItem.currentStacks))
            {
                effectsCacheDirty = true;
                OnItemStackChanged?.Invoke(existingItem);
                
                if (networkSync && photonView.IsMine)
                {
                    photonView.RPC("SyncItemStack", RpcTarget.Others, existingItem.itemID, existingItem.currentStacks);
                }
                
                Debug.Log($"道具叠加: {existingItem.itemName} ({existingItem.currentStacks}/{existingItem.maxStacks})");
                
                // 应用即时效果
                ApplyInstantEffects(newItem);
                
                // 立即刷新并应用所有道具效果
                RefreshEffectsCache();
                
                return true;
            }
            else
            {
                Debug.Log($"道具 {existingItem.itemName} 已达到最大叠加层数");
                return false;
            }
        }
        else if (existingItem != null)
        {
            Debug.Log($"道具 {newItem.itemName} 不可叠加，已拥有");
            return false;
        }

        // 添加新道具
        playerItems.Add(newItem);
        effectsCacheDirty = true;
        OnItemAdded?.Invoke(newItem);

        if (networkSync && photonView.IsMine)
        {
            photonView.RPC("SyncItemAdd", RpcTarget.Others, newItem.itemID, newItem.currentStacks);
        }

        Debug.Log($"获得道具: {newItem.itemName}");
        
        // 应用即时效果
        ApplyInstantEffects(newItem);
        
        // 立即刷新并应用所有道具效果
        RefreshEffectsCache();
        
        return true;
    }

    /// <summary>
    /// 移除道具
    /// </summary>
    public bool RemoveItem(string itemID, int amount = 1, bool networkSync = true)
    {
        var item = GetItem(itemID);
        if (item == null) return false;

        if (item.canStack && item.currentStacks > amount)
        {
            // 减少层数
            item.RemoveStack(amount);
            effectsCacheDirty = true;
            OnItemStackChanged?.Invoke(item);
            
            if (networkSync && photonView.IsMine)
            {
                photonView.RPC("SyncItemStack", RpcTarget.Others, item.itemID, item.currentStacks);
            }
        }
        else
        {
            // 完全移除道具
            playerItems.Remove(item);
            effectsCacheDirty = true;
            OnItemRemoved?.Invoke(item);
            
            if (networkSync && photonView.IsMine)
            {
                photonView.RPC("SyncItemRemove", RpcTarget.Others, item.itemID);
            }
        }

        Debug.Log($"移除道具: {item.itemName}");
        
        // 立即刷新并应用所有道具效果
        RefreshEffectsCache();
        
        return true;
    }

    /// <summary>
    /// 获取道具
    /// </summary>
    public ItemData GetItem(string itemID)
    {
        return playerItems.Find(item => item.itemID == itemID);
    }

    /// <summary>
    /// 检查是否拥有道具
    /// </summary>
    public bool HasItem(string itemID)
    {
        return GetItem(itemID) != null;
    }

    /// <summary>
    /// 获取所有道具
    /// </summary>
    public List<ItemData> GetAllItems()
    {
        return new List<ItemData>(playerItems);
    }

    /// <summary>
    /// 根据类型获取道具
    /// </summary>
    public List<ItemData> GetItemsByType(ItemType itemType)
    {
        return playerItems.FindAll(item => item.itemType == itemType);
    }
    #endregion

    #region 道具效果
    /// <summary>
    /// 获取指定效果类型的总加成
    /// </summary>
    public float GetEffectValue(ItemEffectType effectType)
    {
        if (effectsCacheDirty)
        {
            RefreshEffectsCache();
        }

        return cachedEffects.GetValueOrDefault(effectType, 0f);
    }

    /// <summary>
    /// 检查是否有指定效果
    /// </summary>
    public bool HasEffect(ItemEffectType effectType)
    {
        return GetEffectValue(effectType) != 0f;
    }

    /// <summary>
    /// 刷新效果缓存
    /// </summary>
    private void RefreshEffectsCache()
    {
        cachedEffects.Clear();

        foreach (var item in playerItems)
        {
            if (!item.isActive) continue;

            foreach (var effect in item.effects)
            {
                float currentValue = cachedEffects.GetValueOrDefault(effect.effectType, 0f);
                cachedEffects[effect.effectType] = currentValue + (effect.value * item.currentStacks);
            }
        }

        effectsCacheDirty = false;
        
        // 应用效果到玩家
        if (autoApplyEffects)
        {
            ApplyEffectsToPlayer();
        }
    }

    /// <summary>
    /// 初始化玩家组件引用
    /// </summary>
    private void InitializePlayerComponents()
    {
        if (componentsInitialized) return;
        
        // 使用LocalPlayerHelper查找本地玩家组件
        PlayerController localPlayer = LocalPlayerHelper.GetLocalPlayer();
        if (localPlayer != null)
        {
            playerController = localPlayer;
            playerStats = localPlayer.GetComponent<PlayerStats>();
            
            if (playerStats != null)
            {
                componentsInitialized = true;
                Debug.Log($"ItemManager: 本地玩家组件初始化完成 - 玩家ID: {playerController.playerID}");
            }
            else
            {
                Debug.LogWarning($"ItemManager: 本地玩家 {playerController.playerID} 缺少PlayerStats组件");
            }
        }
        else
        {
            Debug.LogWarning("ItemManager: 未找到本地玩家");
        }
    }

    /// <summary>
    /// 应用效果到玩家
    /// </summary>
    private void ApplyEffectsToPlayer()
    {
        // 确保玩家组件已初始化
        InitializePlayerComponents();
        
        if (!componentsInitialized)
        {
            Debug.LogWarning("ItemManager: 玩家组件未初始化，跳过效果应用");
            return;
        }

        ApplyAllEffectsToPlayerStats();
        
        Debug.Log("道具效果已应用到玩家");
    }
    
    /// <summary>
    /// 将所有道具效果统一应用到PlayerStats
    /// </summary>
    private void ApplyAllEffectsToPlayerStats()
    {
        if (playerStats == null) return;
        
        // 基础属性
        float maxHealthBonus = GetEffectValue(ItemEffectType.MaxHealth);
        float healthRegenBonus = GetEffectValue(ItemEffectType.HealthRegen);
        float moveSpeedBonus = GetEffectValue(ItemEffectType.MoveSpeed);
        float damageReductionBonus = GetEffectValue(ItemEffectType.DamageReduction);
        
        // 武器属性
        float damageBonus = GetEffectValue(ItemEffectType.Damage);
        float fireRateBonus = GetEffectValue(ItemEffectType.FireRate);
        float bulletSpeedBonus = GetEffectValue(ItemEffectType.BulletSpeed);
        float ammoCapacityBonus = GetEffectValue(ItemEffectType.AmmoCapacity);
        float reloadSpeedBonus = GetEffectValue(ItemEffectType.ReloadSpeed);
        
        // 特殊效果
        float criticalChanceBonus = GetEffectValue(ItemEffectType.CriticalChance);
        float criticalDamageBonus = GetEffectValue(ItemEffectType.CriticalDamage);
        float pierceChanceBonus = GetEffectValue(ItemEffectType.PierceChance);
        float bounceCountBonus = GetEffectValue(ItemEffectType.BounceCount);
        float explosionRadiusBonus = GetEffectValue(ItemEffectType.ExplosionRadius);
        
        // 经济属性
        float coinMultiplier = GetEffectValue(ItemEffectType.CoinMultiplier);
        float dropRateBonus = GetEffectValue(ItemEffectType.DropRateBonus);
        float shopDiscountBonus = GetEffectValue(ItemEffectType.ShopDiscount);
        
        // 应用到PlayerStats
        playerStats.SetBasicBonuses(
            maxHealthBonus, 
            healthRegenBonus, 
            1f + moveSpeedBonus, 
            damageReductionBonus
        );
        
        playerStats.SetWeaponBonuses(
            1f + damageBonus, 
            1f + fireRateBonus, 
            1f + bulletSpeedBonus, 
            1f + ammoCapacityBonus, 
            1f + reloadSpeedBonus
        );
        
        playerStats.SetSpecialEffectBonuses(
            criticalChanceBonus, 
            1f + criticalDamageBonus, 
            pierceChanceBonus, 
            Mathf.RoundToInt(bounceCountBonus),
            1f + explosionRadiusBonus
        );
        
        playerStats.SetEconomicBonuses(
            1f + coinMultiplier, 
            1f + dropRateBonus, 
            shopDiscountBonus
        );
    }
    
    /// <summary>
    /// 应用即时效果（获得道具时立即触发）
    /// </summary>
    private void ApplyInstantEffects(ItemData item)
    {
        // 确保玩家组件已初始化
        InitializePlayerComponents();
        
        if (playerStats == null) return;
        
        foreach (var effect in item.effects)
        {
            switch (effect.effectType)
            {
                case ItemEffectType.InstantHealth:
                    playerStats.RestoreHealth(effect.value * item.currentStacks);
                    Debug.Log($"即时恢复生命值: {effect.value * item.currentStacks}");
                    break;
                    
                case ItemEffectType.InstantCoin:
                    // 使用WeaponUpgradeSystem管理金币
                    if (WeaponUpgradeSystem.Instance != null)
                    {
                        WeaponUpgradeSystem.Instance.AddCoins((int)(effect.value * item.currentStacks));
                        Debug.Log($"即时获得金币: {effect.value * item.currentStacks}");
                    }
                    break;
            }
        }
    }
    
    /// <summary>
    /// 获取金币倍数（供外部系统使用）
    /// </summary>
    public float GetCoinMultiplier()
    {
        if (playerStats != null)
        {
            return playerStats.coinMultiplier;
        }
        return 1f + GetEffectValue(ItemEffectType.CoinMultiplier);
    }
    
    /// <summary>
    /// 获取掉落率加成（供外部系统使用）
    /// </summary>
    public float GetDropRateMultiplier()
    {
        if (playerStats != null)
        {
            return playerStats.dropRateMultiplier;
        }
        return 1f + GetEffectValue(ItemEffectType.DropRateBonus);
    }
    
    /// <summary>
    /// 获取商店折扣（供外部系统使用）
    /// </summary>
    public float GetShopDiscount()
    {
        if (playerStats != null)
        {
            return playerStats.shopDiscountBonus;
        }
        return GetEffectValue(ItemEffectType.ShopDiscount);
    }
    #endregion

    #region 网络同步
    [PunRPC]
    private void SyncItemAdd(string itemID, int stacks)
    {
        if (itemDatabase == null) return;

        var itemConfig = itemDatabase.GetItemConfig(itemID);
        if (itemConfig != null)
        {
            var itemData = itemConfig.ToItemData();
            itemData.currentStacks = stacks;
            AddItem(itemData, false); // 不触发网络同步
        }
    }

    [PunRPC]
    private void SyncItemRemove(string itemID)
    {
        RemoveItem(itemID, 999, false); // 移除所有层数，不触发网络同步
    }

    [PunRPC]
    private void SyncItemStack(string itemID, int newStacks)
    {
        var item = GetItem(itemID);
        if (item != null)
        {
            item.currentStacks = newStacks;
            effectsCacheDirty = true;
            OnItemStackChanged?.Invoke(item);
        }
    }
    #endregion

    #region 实用功能
    /// <summary>
    /// 清空所有道具
    /// </summary>
    public void ClearAllItems()
    {
        var itemsCopy = new List<ItemData>(playerItems);
        foreach (var item in itemsCopy)
        {
            OnItemRemoved?.Invoke(item);
        }
        
        playerItems.Clear();
        RefreshEffectsCache();
        
        Debug.Log("所有道具已清空");
    }

    /// <summary>
    /// 获取道具统计信息
    /// </summary>
    public string GetItemStats()
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine("=== 玩家道具统计 ===");
        sb.AppendLine($"道具总数: {playerItems.Count}");
        
        // 按类型统计
        var typeGroups = System.Linq.Enumerable.GroupBy(playerItems, item => item.itemType);
        foreach (var group in typeGroups)
        {
            sb.AppendLine($"{group.Key}: {System.Linq.Enumerable.Count(group)}");
        }
        
        // 按稀有度统计
        sb.AppendLine("\n按稀有度统计:");
        var rarityGroups = System.Linq.Enumerable.GroupBy(playerItems, item => item.rarity);
        foreach (var group in rarityGroups)
        {
            sb.AppendLine($"{group.Key}: {System.Linq.Enumerable.Count(group)}");
        }
        
        return sb.ToString();
    }

    /// <summary>
    /// 保存道具数据到字典
    /// </summary>
    public Dictionary<string, object> SaveItemData()
    {
        var saveData = new Dictionary<string, object>();
        var itemList = new List<Dictionary<string, object>>();
        
        foreach (var item in playerItems)
        {
            itemList.Add(item.ToDictionary());
        }
        
        saveData["playerItems"] = itemList;
        return saveData;
    }

    /// <summary>
    /// 从字典加载道具数据
    /// </summary>
    public void LoadItemData(Dictionary<string, object> saveData)
    {
        ClearAllItems();
        
        if (saveData.ContainsKey("playerItems"))
        {
            var itemList = (List<Dictionary<string, object>>)saveData["playerItems"];
            foreach (var itemDict in itemList)
            {
                var itemData = ItemData.FromDictionary(itemDict);
                AddItem(itemData, false);
            }
        }
    }
    #endregion

    #region 调试功能
    [ContextMenu("显示道具统计")]
    public void ShowItemStats()
    {
        Debug.Log(GetItemStats());
    }

    [ContextMenu("刷新效果缓存")]
    public void ForceRefreshEffects()
    {
        RefreshEffectsCache();
        Debug.Log("效果缓存已刷新");
    }

    [ContextMenu("测试添加道具")]
    public void TestAddItem()
    {
        AddItem("placeholder_item");
    }
    
    [ContextMenu("显示当前效果")]
    public void ShowCurrentEffects()
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine("=== 当前道具效果 ===");
        
        if (effectsCacheDirty)
        {
            sb.AppendLine("⚠️ 效果缓存需要刷新");
            RefreshEffectsCache();
        }
        
        if (cachedEffects.Count == 0)
        {
            sb.AppendLine("没有任何道具效果");
        }
        else
        {
            foreach (var effect in cachedEffects)
            {
                sb.AppendLine($"{effect.Key}: {effect.Value}");
            }
        }
        
        sb.AppendLine($"\n玩家组件初始化状态: {componentsInitialized}");
        if (playerStats != null)
        {
            sb.AppendLine($"PlayerStats存在: ✅");
            sb.AppendLine($"伤害倍数: {playerStats.damageMultiplier}");
            sb.AppendLine($"射速倍数: {playerStats.fireRateMultiplier}");
            sb.AppendLine($"移动速度倍数: {playerStats.moveSpeedMultiplier}");
        }
        else
        {
            sb.AppendLine("PlayerStats: ❌");
        }
        
        Debug.Log(sb.ToString());
    }
    
    [ContextMenu("强制刷新道具效果")]
    public void ForceRefreshAndApplyEffects()
    {
        Debug.Log("强制刷新道具效果...");
        RefreshEffectsCache();
        Debug.Log("道具效果刷新完成！");
    }
    
    [ContextMenu("显示玩家组件状态")]
    public void ShowPlayerComponentStatus()
    {
        Debug.Log(LocalPlayerHelper.GetDebugInfo());
        
        Debug.Log($"ItemManager组件初始化状态: {componentsInitialized}");
        Debug.Log($"PlayerController: {(playerController != null ? "✅" : "❌")}");
        Debug.Log($"PlayerStats: {(playerStats != null ? "✅" : "❌")}");
        
        if (!componentsInitialized)
        {
            Debug.Log("尝试重新初始化玩家组件...");
            componentsInitialized = false; // 重置状态
            InitializePlayerComponents();
        }
    }
    #endregion
} 