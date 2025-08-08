using UnityEngine;
using System.Collections.Generic;

/// <summary>
/// 道具系统测试器 - 用于测试道具效果的应用
/// </summary>
public class ItemSystemTester : MonoBehaviour
{
    [Header("测试道具配置")]
    [Tooltip("测试伤害加成道具")]
    public float testDamageBonus = 0.5f; // 50%伤害加成
    
    [Tooltip("测试射速加成道具")]
    public float testFireRateBonus = 0.3f; // 30%射速加成
    
    [Tooltip("测试移动速度加成道具")]
    public float testMoveSpeedBonus = 0.2f; // 20%移动速度加成
    
    [Header("弹药改造测试")]
    [Tooltip("测试分裂弹药")]
    public int testSplitCount = 3;
    public float testSplitAngle = 45f;
    public float testSplitDamage = 0.7f;
    
    [Tooltip("测试冰冻弹药")]
    public float testFreezeChance = 0.3f;
    public float testFreezeDuration = 2f;
    
    [ContextMenu("测试：添加伤害加成道具")]
    public void TestAddDamageBonus()
    {
        CreateAndAddTestItem("test_damage_bonus", "测试伤害加成", 
            new List<ItemEffect> 
            {
                new ItemEffect { effectType = ItemEffectType.Damage, value = testDamageBonus }
            });
    }
    
    [ContextMenu("测试：添加射速加成道具")]
    public void TestAddFireRateBonus()
    {
        CreateAndAddTestItem("test_fire_rate_bonus", "测试射速加成",
            new List<ItemEffect>
            {
                new ItemEffect { effectType = ItemEffectType.FireRate, value = testFireRateBonus }
            });
    }
    
    [ContextMenu("测试：添加移动速度道具")]
    public void TestAddMoveSpeedBonus()
    {
        CreateAndAddTestItem("test_move_speed_bonus", "测试移动速度加成",
            new List<ItemEffect>
            {
                new ItemEffect { effectType = ItemEffectType.MoveSpeed, value = testMoveSpeedBonus }
            });
    }
    
    [ContextMenu("测试：添加分裂弹药")]
    public void TestAddSplitAmmo()
    {
        CreateAndAddTestItem("test_split_ammo", "测试分裂弹药",
            new List<ItemEffect>
            {
                new ItemEffect { effectType = ItemEffectType.SplitCount, value = testSplitCount },
                new ItemEffect { effectType = ItemEffectType.SplitAngle, value = testSplitAngle },
                new ItemEffect { effectType = ItemEffectType.SplitDamage, value = testSplitDamage }
            }, ItemType.AmmoModify, ItemRarity.Rare);
    }
    
    [ContextMenu("测试：添加冰冻弹药")]
    public void TestAddFreezeAmmo()
    {
        CreateAndAddTestItem("test_freeze_ammo", "测试冰冻弹药",
            new List<ItemEffect>
            {
                new ItemEffect { effectType = ItemEffectType.FreezeChance, value = testFreezeChance },
                new ItemEffect { effectType = ItemEffectType.FreezeDuration, value = testFreezeDuration }
            }, ItemType.AmmoModify, ItemRarity.Epic);
    }
    
    [ContextMenu("测试：添加组合道具")]
    public void TestAddComboItem()
    {
        CreateAndAddTestItem("test_combo_item", "测试组合道具",
            new List<ItemEffect>
            {
                new ItemEffect { effectType = ItemEffectType.Damage, value = 0.3f },
                new ItemEffect { effectType = ItemEffectType.FireRate, value = 0.2f },
                new ItemEffect { effectType = ItemEffectType.MoveSpeed, value = 0.1f }
            }, ItemType.Passive, ItemRarity.Legendary);
    }
    
    [ContextMenu("检查道具系统状态")]
    public void CheckItemSystemStatus()
    {
        if (ItemManager.Instance != null)
        {
            Debug.Log("=== 道具系统状态检查 ===");
            Debug.Log($"ItemManager存在: ✅");
            
            // 显示当前道具效果
            ItemManager.Instance.ShowCurrentEffects();
            
            // 显示玩家组件状态
            ItemManager.Instance.ShowPlayerComponentStatus();
            
            // 显示所有道具
            var allItems = ItemManager.Instance.GetAllItems();
            Debug.Log($"当前拥有道具数量: {allItems.Count}");
            foreach (var item in allItems)
            {
                Debug.Log($"- {item.itemName} (ID: {item.itemID}, 层数: {item.currentStacks})");
            }
        }
        else
        {
            Debug.LogError("ItemManager不存在！");
        }
    }
    
    [ContextMenu("清空所有道具")]
    public void ClearAllItems()
    {
        if (ItemManager.Instance != null)
        {
            ItemManager.Instance.ClearAllItems();
            Debug.Log("已清空所有道具");
        }
        else
        {
            Debug.LogError("ItemManager不存在！");
        }
    }
    
    [ContextMenu("测试PlayerStats直接修改")]
    public void TestDirectPlayerStatsModification()
    {
        var localPlayer = LocalPlayerHelper.GetLocalPlayer();
        if (localPlayer != null)
        {
            var playerStats = localPlayer.GetComponent<PlayerStats>();
            if (playerStats != null)
            {
                Debug.Log("=== PlayerStats直接修改测试 ===");
                Debug.Log($"修改前 - 伤害倍数: {playerStats.damageMultiplier}, 移动速度: {playerStats.moveSpeedMultiplier}");
                
                // 直接设置加成
                playerStats.SetWeaponBonuses(1.5f, 1.3f, 1.0f, 1.0f, 1.0f); // 50%伤害, 30%射速
                playerStats.SetBasicBonuses(0f, 0f, 1.2f, 0f); // 20%移动速度
                
                Debug.Log($"修改后 - 伤害倍数: {playerStats.damageMultiplier}, 移动速度: {playerStats.moveSpeedMultiplier}");
                Debug.Log("PlayerStats直接修改成功！");
            }
            else
            {
                Debug.LogError("本地玩家没有PlayerStats组件！");
            }
        }
        else
        {
            Debug.LogError("未找到本地玩家！");
        }
    }
    
    private void CreateAndAddTestItem(string itemID, string itemName, List<ItemEffect> effects, 
        ItemType itemType = ItemType.Passive, ItemRarity rarity = ItemRarity.Common)
    {
        if (ItemManager.Instance == null)
        {
            Debug.LogError("ItemManager不存在，无法添加测试道具！");
            return;
        }
        
        var testItem = new ItemData
        {
            itemID = itemID,
            itemName = itemName,
            description = $"测试道具：{itemName}",
            itemType = itemType,
            rarity = rarity,
            effects = effects,
            canStack = false,
            maxStacks = 1,
            currentStacks = 1,
            isActive = true
        };
        
        bool success = ItemManager.Instance.AddItem(testItem, false);
        if (success)
        {
            Debug.Log($"✅ 成功添加测试道具: {itemName}");
            
            // 立即检查效果是否应用
            CheckEffectApplication(effects);
        }
        else
        {
            Debug.LogError($"❌ 添加测试道具失败: {itemName}");
        }
    }
    
    private void CheckEffectApplication(List<ItemEffect> effects)
    {
        // 延迟一帧后检查效果
        StartCoroutine(CheckEffectApplicationCoroutine(effects));
    }
    
    private System.Collections.IEnumerator CheckEffectApplicationCoroutine(List<ItemEffect> effects)
    {
        yield return null; // 等待一帧
        
        Debug.Log("=== 检查道具效果应用 ===");
        foreach (var effect in effects)
        {
            float appliedValue = ItemManager.Instance.GetEffectValue(effect.effectType);
            Debug.Log($"{effect.effectType}: 预期值={effect.value}, 实际值={appliedValue}, 匹配={Mathf.Approximately(appliedValue, effect.value)}");
        }
        
        // 检查PlayerStats的值
        var localPlayer = LocalPlayerHelper.GetLocalPlayer();
        if (localPlayer != null)
        {
            var playerStats = localPlayer.GetComponent<PlayerStats>();
            if (playerStats != null)
            {
                Debug.Log($"PlayerStats状态: 伤害={playerStats.damageMultiplier}, 射速={playerStats.fireRateMultiplier}, 移动速度={playerStats.moveSpeedMultiplier}");
            }
        }
    }
    
    private void Start()
    {
        Debug.Log("道具系统测试器已加载。使用右键菜单进行测试。");
    }
} 