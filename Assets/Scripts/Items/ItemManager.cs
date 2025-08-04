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
    /// 应用效果到玩家
    /// </summary>
    private void ApplyEffectsToPlayer()
    {
        var playerStats = FindObjectOfType<PlayerStats>();
        if (playerStats == null) return;

        // TODO: 实现具体的效果应用逻辑
        // 例如：增加最大生命值、移动速度等
        
        Debug.Log("道具效果已应用到玩家");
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
    #endregion
} 