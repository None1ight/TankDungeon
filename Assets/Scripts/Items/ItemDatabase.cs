using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 道具数据库 - 管理游戏中所有道具配置
/// </summary>
[CreateAssetMenu(fileName = "道具数据库", menuName = "游戏系统/道具数据库", order = 0)]
public class ItemDatabase : ScriptableObject
{
    [Header("道具数据库")]
    [Space(5)]
    [Tooltip("所有道具配置")]
    public List<ItemConfigAsset> allItems = new List<ItemConfigAsset>();

    [Header("起始配置")]
    [Space(5)]
    [Tooltip("游戏开始时玩家拥有的道具")]
    public List<string> startingItems = new List<string>();

    [Header("掉落设置")]
    [Space(5)]
    [Tooltip("基础掉落概率")]
    [Range(0f, 1f)]
    public float baseDropChance = 0.3f;

    [Tooltip("BOSS掉落概率倍数")]
    public float bossDropMultiplier = 2f;

    [Tooltip("精英怪掉落倍数")]
    public float eliteDropMultiplier = 1.5f;

    [Header("调试设置")]
    [Space(5)]
    [Tooltip("调试模式")]
    public bool debugMode = false;

    [Tooltip("显示详细调试信息")]
    public bool showDetailedDebug = false;

    /// <summary>
    /// 验证数据库完整性
    /// </summary>
    public bool ValidateDatabase()
    {
        bool isValid = true;
        HashSet<string> itemIds = new HashSet<string>();

        foreach (var item in allItems)
        {
            if (item == null)
            {
                Debug.LogError("道具数据库包含空引用！");
                isValid = false;
                continue;
            }

            if (string.IsNullOrEmpty(item.itemID))
            {
                Debug.LogError($"道具 {item.name} 缺少ID！");
                isValid = false;
                continue;
            }

            if (itemIds.Contains(item.itemID))
            {
                Debug.LogError($"发现重复的道具ID: {item.itemID}");
                isValid = false;
            }
            else
            {
                itemIds.Add(item.itemID);
            }
        }

        return isValid;
    }

    /// <summary>
    /// 根据ID获取道具配置
    /// </summary>
    public ItemConfigAsset GetItemConfig(string itemID)
    {
        return allItems.Find(item => item.itemID == itemID);
    }

    /// <summary>
    /// 根据稀有度获取道具列表
    /// </summary>
    public List<ItemConfigAsset> GetItemsByRarity(ItemRarity rarity)
    {
        return allItems.FindAll(item => item.rarity == rarity);
    }

    /// <summary>
    /// 根据类型获取道具列表
    /// </summary>
    public List<ItemConfigAsset> GetItemsByType(ItemType type)
    {
        return allItems.FindAll(item => item.itemType == type);
    }

    /// <summary>
    /// 获取可掉落的道具列表
    /// </summary>
    public List<ItemConfigAsset> GetDroppableItems()
    {
        return allItems.FindAll(item => item.canDrop);
    }

    /// <summary>
    /// 获取可在商店购买的道具列表
    /// </summary>
    public List<ItemConfigAsset> GetShopItems()
    {
        // 返回所有可以在商店出现的道具（排除起始道具和纯掉落道具）
        return allItems.FindAll(item => item != null && 
                                       item.cost > 0 && 
                                       !startingItems.Contains(item.itemID));
    }

    /// <summary>
    /// 转换为运行时道具数据列表
    /// </summary>
    public List<ItemData> ToItemDataList()
    {
        List<ItemData> itemDataList = new List<ItemData>();
        
        foreach (var itemConfig in allItems)
        {
            if (itemConfig != null)
            {
                itemDataList.Add(itemConfig.ToItemData());
            }
        }
        
        return itemDataList;
    }

    /// <summary>
    /// 获取起始道具数据列表
    /// </summary>
    public List<ItemData> GetStartingItemDataList()
    {
        List<ItemData> startingItemData = new List<ItemData>();
        
        foreach (string itemID in startingItems)
        {
            ItemConfigAsset config = GetItemConfig(itemID);
            if (config != null)
            {
                startingItemData.Add(config.ToItemData());
            }
            else
            {
                Debug.LogWarning($"起始道具配置未找到: {itemID}");
            }
        }
        
        return startingItemData;
    }

    /// <summary>
    /// 获取数据库统计信息
    /// </summary>
    public string GetDatabaseStats()
    {
        var stats = new System.Text.StringBuilder();
        stats.AppendLine("=== 道具数据库统计 ===");
        stats.AppendLine($"总道具数: {allItems.Count}");
        
        // 按稀有度统计
        var rarityGroups = System.Linq.Enumerable.GroupBy(allItems, item => item.rarity);
        foreach (var group in rarityGroups)
        {
            stats.AppendLine($"{group.Key}: {System.Linq.Enumerable.Count(group)}");
        }
        
        // 按类型统计
        stats.AppendLine("\n按类型统计:");
        var typeGroups = System.Linq.Enumerable.GroupBy(allItems, item => item.itemType);
        foreach (var group in typeGroups)
        {
            stats.AppendLine($"{group.Key}: {System.Linq.Enumerable.Count(group)}");
        }
        
        stats.AppendLine($"\n可掉落道具: {GetDroppableItems().Count}");
        stats.AppendLine($"起始道具: {startingItems.Count}");
        
        return stats.ToString();
    }

    [ContextMenu("验证数据库")]
    public void ValidateDatabaseMenuItem()
    {
        bool isValid = ValidateDatabase();
        Debug.Log(isValid ? "道具数据库验证通过！" : "道具数据库验证失败！");
    }

    [ContextMenu("显示统计信息")]
    public void ShowStatsMenuItem()
    {
        Debug.Log(GetDatabaseStats());
    }
} 