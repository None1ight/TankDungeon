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
        
        // 查找玩家组件
        playerStats = FindObjectOfType<PlayerStats>();
        playerController = FindObjectOfType<PlayerController>();
        
        if (playerStats != null && playerController != null)
        {
            componentsInitialized = true;
            Debug.Log("ItemManager: 玩家组件初始化完成");
        }
        else
        {
            Debug.LogWarning("ItemManager: 未找到完整的玩家组件");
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

        ApplyHealthEffects();
        ApplyMovementEffects(); 
        ApplyWeaponEffects();
        ApplyShieldEffects();
        ApplyEconomicEffects();
        
        Debug.Log("道具效果已应用到玩家");
    }
    
    /// <summary>
    /// 应用生命值相关效果
    /// </summary>
    private void ApplyHealthEffects()
    {
        if (playerStats == null) return;
        
        // 最大生命值加成
        float maxHealthBonus = GetEffectValue(ItemEffectType.MaxHealth);
        if (maxHealthBonus != 0)
        {
            float originalMaxHealth = playerStats.maxHealth;
            playerStats.maxHealth = originalMaxHealth + maxHealthBonus;
            
            // 如果当前血量比例保持不变
            float healthRatio = playerStats.currentHealth / originalMaxHealth;
            playerStats.currentHealth = playerStats.maxHealth * healthRatio;
            
            Debug.Log($"应用最大生命值加成: +{maxHealthBonus}, 新最大生命值: {playerStats.maxHealth}");
        }
        
        // 生命恢复加成
        float healthRegenBonus = GetEffectValue(ItemEffectType.HealthRegen);
        if (healthRegenBonus != 0)
        {
            playerStats.healthRegenRate += healthRegenBonus;
            Debug.Log($"应用生命恢复加成: +{healthRegenBonus}/s");
        }
    }
    
    /// <summary>
    /// 应用移动效果
    /// </summary>
    private void ApplyMovementEffects()
    {
        if (playerController == null) return;
        
        // 移动速度加成 - 直接使用SetWeaponSpeedMultiplier方法
        float moveSpeedBonus = GetEffectValue(ItemEffectType.MoveSpeed);
        if (moveSpeedBonus != 0)
        {
            float speedMultiplier = 1f + moveSpeedBonus;
            playerController.SetWeaponSpeedMultiplier(speedMultiplier);
            Debug.Log($"应用移动速度加成: +{moveSpeedBonus * 100}%, 新速度倍数: {speedMultiplier}");
        }
        
        // 旋转速度加成
        float rotationSpeedBonus = GetEffectValue(ItemEffectType.RotationSpeed);
        if (rotationSpeedBonus != 0)
        {
            // 如果PlayerController有旋转速度属性，在这里应用
            Debug.Log($"应用旋转速度加成: +{rotationSpeedBonus}");
        }
    }
    
    /// <summary>
    /// 应用武器效果
    /// </summary>
    private void ApplyWeaponEffects()
    {
        if (playerController == null) return;
        
        // 伤害加成 - 注意：由于武器系统独立管理升级，道具的伤害加成需要通过其他方式实现
        float damageBonus = GetEffectValue(ItemEffectType.Damage);
        if (damageBonus != 0)
        {
            // TODO: 需要实现道具伤害加成的机制，可能需要在WeaponSystem中添加支持
            Debug.Log($"道具伤害加成: +{damageBonus * 100}% (注意：当前未实现，需要修改武器系统)");
        }
        
        // 射速加成 - 注意：由于武器系统独立管理升级，道具的射速加成需要通过其他方式实现
        float fireRateBonus = GetEffectValue(ItemEffectType.FireRate);
        if (fireRateBonus != 0)
        {
            // TODO: 需要实现道具射速加成的机制，可能需要在WeaponSystem中添加支持
            Debug.Log($"道具射速加成: +{fireRateBonus * 100}% (注意：当前未实现，需要修改武器系统)");
        }
        
        // 其他武器效果可以通过WeaponUpgradeSystem应用
        ApplyWeaponUpgradeEffects();
    }
    
    /// <summary>
    /// 应用武器升级系统效果
    /// </summary>
    private void ApplyWeaponUpgradeEffects()
    {
        if (WeaponUpgradeSystem.Instance == null) return;
        
        // 暴击率
        float critChance = GetEffectValue(ItemEffectType.CriticalChance);
        // 暴击伤害
        float critDamage = GetEffectValue(ItemEffectType.CriticalDamage);
        // 穿透
        float pierceChance = GetEffectValue(ItemEffectType.PierceChance);
        
        // 这些效果需要通过WeaponUpgradeSystem或其他系统应用
        Debug.Log($"武器升级效果 - 暴击率: +{critChance}, 暴击伤害: +{critDamage}, 穿透: +{pierceChance}");
    }
    
    /// <summary>
    /// 应用护盾效果
    /// </summary>
    private void ApplyShieldEffects()
    {
        if (playerStats == null) return;
        
        // 伤害减免
        float damageReduction = GetEffectValue(ItemEffectType.DamageReduction);
        if (damageReduction != 0)
        {
            // 这里可以修改PlayerStats的伤害减免属性
            Debug.Log($"应用伤害减免: +{damageReduction * 100}%");
        }
    }
    
    /// <summary>
    /// 应用经济效果
    /// </summary>
    private void ApplyEconomicEffects()
    {
        // 金币倍数
        float coinMultiplier = GetEffectValue(ItemEffectType.CoinMultiplier);
        if (coinMultiplier != 0)
        {
            // 这个效果需要在获得金币时应用
            Debug.Log($"金币倍数加成: +{coinMultiplier * 100}%");
        }
        
        // 掉落率加成
        float dropRateBonus = GetEffectValue(ItemEffectType.DropRateBonus);
        if (dropRateBonus != 0)
        {
            // 这个效果需要在敌人掉落时应用
            Debug.Log($"掉落率加成: +{dropRateBonus * 100}%");
        }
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
        return 1f + GetEffectValue(ItemEffectType.CoinMultiplier);
    }
    
    /// <summary>
    /// 获取掉落率加成（供外部系统使用）
    /// </summary>
    public float GetDropRateMultiplier()
    {
        return 1f + GetEffectValue(ItemEffectType.DropRateBonus);
    }
    
    /// <summary>
    /// 获取商店折扣（供外部系统使用）
    /// </summary>
    public float GetShopDiscount()
    {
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
        
        foreach (var effect in cachedEffects)
        {
            sb.AppendLine($"{effect.Key}: {effect.Value}");
        }
        
        Debug.Log(sb.ToString());
    }
    #endregion
} 