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
    [Tooltip("所有玩家的道具数据 - 按玩家ID分离存储")]
    [SerializeField] private Dictionary<int, List<ItemData>> allPlayersItems = new Dictionary<int, List<ItemData>>();
    
    [Tooltip("本地玩家ID")]
    private int localPlayerID = -1;
    
    [Header("道具效果")]
    [Tooltip("是否自动应用道具效果")]
    public bool autoApplyEffects = true;

    // 事件
    public static event Action<ItemData> OnItemAdded;
    public static event Action<ItemData> OnItemRemoved;
    public static event Action<ItemData> OnItemStackChanged;
    
    // 缓存的效果值 - 按玩家分离
    private Dictionary<int, Dictionary<ItemEffectType, float>> allPlayersCachedEffects = new Dictionary<int, Dictionary<ItemEffectType, float>>();
    private bool effectsCacheDirty = true;
    
    // 🔥 便捷属性：获取本地玩家的道具列表
    private List<ItemData> playerItems => GetPlayerItems(localPlayerID);
    
    // 🔥 便捷属性：获取本地玩家的效果缓存
    private Dictionary<ItemEffectType, float> cachedEffects => GetPlayerCachedEffects(localPlayerID);
    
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
        // 初始化本地玩家ID
        InitializeLocalPlayerID();
        
        // 初始化道具管理器
        InitializeItemManager();
    }
    
    #region 🔥 新增：按玩家分离的数据管理
    
    /// <summary>
    /// 初始化本地玩家ID
    /// </summary>
    private void InitializeLocalPlayerID()
    {
        PlayerController localPlayer = LocalPlayerHelper.GetLocalPlayer();
        if (localPlayer != null)
        {
            localPlayerID = localPlayer.playerID;
            Debug.Log($"ItemManager: 初始化本地玩家ID = {localPlayerID}");
            
            // 确保本地玩家有道具列表
            if (!allPlayersItems.ContainsKey(localPlayerID))
            {
                allPlayersItems[localPlayerID] = new List<ItemData>();
            }
            
            // 确保本地玩家有效果缓存
            if (!allPlayersCachedEffects.ContainsKey(localPlayerID))
            {
                allPlayersCachedEffects[localPlayerID] = new Dictionary<ItemEffectType, float>();
            }
        }
        else
        {
            Debug.LogWarning("ItemManager: 无法获取本地玩家ID");
        }
    }
    
    /// <summary>
    /// 获取指定玩家的道具列表
    /// </summary>
    private List<ItemData> GetPlayerItems(int playerID)
    {
        if (!allPlayersItems.ContainsKey(playerID))
        {
            allPlayersItems[playerID] = new List<ItemData>();
        }
        return allPlayersItems[playerID];
    }
    
    /// <summary>
    /// 获取指定玩家的效果缓存
    /// </summary>
    private Dictionary<ItemEffectType, float> GetPlayerCachedEffects(int playerID)
    {
        if (!allPlayersCachedEffects.ContainsKey(playerID))
        {
            allPlayersCachedEffects[playerID] = new Dictionary<ItemEffectType, float>();
        }
        return allPlayersCachedEffects[playerID];
    }
    
    /// <summary>
    /// 确保本地玩家ID已初始化（动态初始化）
    /// </summary>
    private bool EnsureLocalPlayerID()
    {
        if (localPlayerID != -1) return true; // 已经初始化
        
        Debug.Log("[道具系统] 尝试动态初始化本地玩家ID...");
        
        PlayerController localPlayer = LocalPlayerHelper.GetLocalPlayer();
        if (localPlayer != null)
        {
            localPlayerID = localPlayer.playerID;
            Debug.Log($"[道具系统] 动态初始化成功 - 本地玩家ID: {localPlayerID}");
            
            // 确保本地玩家有道具列表
            if (!allPlayersItems.ContainsKey(localPlayerID))
            {
                allPlayersItems[localPlayerID] = new List<ItemData>();
            }
            
            // 确保本地玩家有效果缓存
            if (!allPlayersCachedEffects.ContainsKey(localPlayerID))
            {
                allPlayersCachedEffects[localPlayerID] = new Dictionary<ItemEffectType, float>();
            }
            
            return true;
        }
        else
        {
            Debug.LogWarning("[道具系统] 无法获取本地玩家，初始化失败");
            return false;
        }
    }
    
    #endregion

    private void InitializeItemManager()
    {
        // 加载道具数据库
        if (itemDatabase == null)
        {
            itemDatabase = Resources.Load<ItemDatabase>("Config/ItemDatabase");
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
        
        // 🔥 修复：动态确保本地玩家ID已初始化
        if (!EnsureLocalPlayerID())
        {
            Debug.LogError("[道具添加] 无法初始化本地玩家ID，道具添加失败！");
            return false;
        }
        
        Debug.Log($"[道具添加] 本地玩家ID: {localPlayerID}, 准备添加道具: {newItem.itemName}");
        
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
        // 🔥 修复：确保本地玩家ID已初始化
        if (!EnsureLocalPlayerID())
        {
            Debug.LogWarning("[道具移除] 无法初始化本地玩家ID，移除失败");
            return false;
        }
        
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
        // 🔥 修复：确保本地玩家ID已初始化
        if (!EnsureLocalPlayerID())
        {
            Debug.LogWarning("[道具效果查询] 无法初始化本地玩家ID，返回默认值0");
            return 0f;
        }
        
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
        // 🔥 修复：确保本地玩家ID已初始化
        if (!EnsureLocalPlayerID())
        {
            Debug.LogWarning("[效果缓存刷新] 无法初始化本地玩家ID，跳过缓存刷新");
            return;
        }
        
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
        
        // 🔥 重要修改：ItemManager应该只管理本地玩家的道具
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
                Debug.Log($"ItemManager: 确认只管理本地玩家 {playerController.playerID} 的道具");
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
        
        // 🔥 修复：确保本地玩家ID已初始化
        if (!EnsureLocalPlayerID())
        {
            Debug.LogWarning("[道具效果应用] 无法初始化本地玩家ID，跳过效果应用");
            return;
        }
        
        // 验证只应用本地玩家的道具效果
        Debug.Log($"[道具效果应用] 本地玩家ID: {localPlayerID}, 玩家组件ID: {playerController?.playerID}");
        Debug.Log($"[道具效果应用] 本地玩家道具数量: {playerItems?.Count ?? 0}");
        
        if (localPlayerID != playerController?.playerID)
        {
            Debug.LogWarning($"[道具效果应用] 玩家ID不匹配！本地ID: {localPlayerID}, 组件ID: {playerController?.playerID}");
        }
        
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
        
        // 🔥 新增：子弹特效属性
        int splitCount = Mathf.RoundToInt(GetEffectValue(ItemEffectType.SplitCount));
        float splitAngle = GetEffectValue(ItemEffectType.SplitAngle);
        float splitDamageRatio = GetEffectValue(ItemEffectType.SplitDamage);
        int pierceCount = Mathf.RoundToInt(GetEffectValue(ItemEffectType.PierceCount));
        float pierceDamageDecay = GetEffectValue(ItemEffectType.PierceDamageDecay);
        
        // 🔥 修复：使用PlayerStats的正确方法来设置基础属性
        // 这样能确保血量正确重新计算而不是累加
        playerStats.SetBasicBonuses(maxHealthBonus, healthRegenBonus, 1f + moveSpeedBonus, damageReductionBonus);
        
        Debug.Log($"[道具效果] 玩家 {playerController?.playerID} 基础属性已应用: 血量+{maxHealthBonus}, 回复+{healthRegenBonus}, 速度x{1f + moveSpeedBonus}, 减伤+{damageReductionBonus}");
        
        // 武器属性
        playerStats.damageMultiplier = 1f + damageBonus;
        playerStats.fireRateMultiplier = 1f - fireRateBonus; // 注意：fireRate是间隔时间，所以减法是加速
        playerStats.bulletSpeedMultiplier = 1f + bulletSpeedBonus;
        playerStats.ammoCapacityMultiplier = 1f + ammoCapacityBonus;
        playerStats.reloadSpeedMultiplier = 1f + reloadSpeedBonus;
        
        // 特殊效果
        playerStats.criticalChanceBonus = criticalChanceBonus;
        playerStats.criticalDamageMultiplier = 1f + criticalDamageBonus;
        playerStats.pierceChanceBonus = pierceChanceBonus;
        playerStats.bounceCountBonus = Mathf.RoundToInt(bounceCountBonus);
        playerStats.explosionRadiusMultiplier = 1f + explosionRadiusBonus;
        
        // 经济属性
        playerStats.coinMultiplier = 1f + coinMultiplier;
        playerStats.dropRateMultiplier = 1f + dropRateBonus;
        playerStats.shopDiscountBonus = shopDiscountBonus;
        
        // 🔥 子弹特效属性
        playerStats.SetBulletEffectBonuses(
            splitCount,
            splitAngle > 0 ? splitAngle : 60f, // 默认角度
            splitDamageRatio > 0 ? splitDamageRatio : 0.5f, // 默认伤害比例
            pierceCount,
            pierceDamageDecay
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
        Debug.Log($"[网络同步] 接收道具添加通知: {itemID} x{stacks} (不应用到本地ItemManager)");
        
        // 🔥 重要：不再直接添加到本地ItemManager
        // 这个RPC只是为了通知，实际道具效果通过PlayerStats同步
        // 每个客户端只管理自己的道具，通过PlayerStats网络同步来获取其他玩家的效果
        
        Debug.Log($"[网络同步] 道具添加通知已接收，效果将通过PlayerStats同步");
    }

    [PunRPC]
    private void SyncItemRemove(string itemID)
    {
        Debug.Log($"[网络同步] 接收道具移除通知: {itemID} (不应用到本地ItemManager)");
        
        // 🔥 重要：不再直接移除本地道具
        // 同样只是通知，效果通过PlayerStats同步
        
        Debug.Log($"[网络同步] 道具移除通知已接收，效果将通过PlayerStats同步");
    }

    [PunRPC]
    private void SyncItemStack(string itemID, int newStacks)
    {
        Debug.Log($"[网络同步] 接收道具堆叠更新通知: {itemID} -> {newStacks} (不应用到本地ItemManager)");
        
        // 🔥 重要：不再直接修改本地道具堆叠
        // 效果通过PlayerStats同步
        
        Debug.Log($"[网络同步] 道具堆叠通知已接收，效果将通过PlayerStats同步");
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