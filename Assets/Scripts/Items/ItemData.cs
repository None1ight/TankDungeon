using UnityEngine;
using System.Collections.Generic;

/// <summary>
/// 运行时道具数据 - 游戏过程中的道具实例
/// </summary>
[System.Serializable]
public class ItemData
{
    [Header("基本信息")]
    public string itemID;
    public string itemName;
    public string description;
    public Sprite itemIcon;
    public ItemType itemType;
    public ItemRarity rarity;

    [Header("效果属性")]
    public List<ItemEffect> effects;
    public bool canStack;
    public int maxStacks;
    public int currentStacks;

    [Header("经济属性")]
    public int cost;
    public float dropWeight;

    [Header("运行时状态")]
    public bool isActive = true;
    public float acquiredTime;

    /// <summary>
    /// 默认构造函数
    /// </summary>
    public ItemData()
    {
        effects = new List<ItemEffect>();
        currentStacks = 1;
        acquiredTime = Time.time;
    }

    /// <summary>
    /// 复制构造函数
    /// </summary>
    public ItemData(ItemData other)
    {
        itemID = other.itemID;
        itemName = other.itemName;
        description = other.description;
        itemIcon = other.itemIcon;
        itemType = other.itemType;
        rarity = other.rarity;
        effects = new List<ItemEffect>(other.effects);
        canStack = other.canStack;
        maxStacks = other.maxStacks;
        currentStacks = other.currentStacks;
        cost = other.cost;
        dropWeight = other.dropWeight;
        isActive = other.isActive;
        acquiredTime = Time.time;
    }

    /// <summary>
    /// 增加叠加层数
    /// </summary>
    public bool AddStack(int amount = 1)
    {
        if (!canStack) return false;

        int newStacks = currentStacks + amount;
        if (newStacks > maxStacks)
        {
            currentStacks = maxStacks;
            return false; // 达到最大层数
        }

        currentStacks = newStacks;
        return true;
    }

    /// <summary>
    /// 减少叠加层数
    /// </summary>
    public bool RemoveStack(int amount = 1)
    {
        currentStacks = Mathf.Max(0, currentStacks - amount);
        return currentStacks > 0;
    }

    /// <summary>
    /// 获取指定类型的效果值
    /// </summary>
    public float GetEffectValue(ItemEffectType effectType)
    {
        float totalValue = 0f;
        
        foreach (var effect in effects)
        {
            if (effect.effectType == effectType)
            {
                totalValue += effect.value * currentStacks;
            }
        }
        
        return totalValue;
    }

    /// <summary>
    /// 检查是否有指定类型的效果
    /// </summary>
    public bool HasEffect(ItemEffectType effectType)
    {
        return effects.Exists(effect => effect.effectType == effectType);
    }

    /// <summary>
    /// 获取稀有度颜色
    /// </summary>
    public Color GetRarityColor()
    {
        switch (rarity)
        {
            case ItemRarity.Common:
                return Color.white;
            case ItemRarity.Uncommon:
                return Color.green;
            case ItemRarity.Rare:
                return Color.blue;
            case ItemRarity.Epic:
                return Color.magenta;
            case ItemRarity.Legendary:
                return new Color(1f, 0.5f, 0f); // 橙色
            default:
                return Color.gray;
        }
    }

    /// <summary>
    /// 获取完整的描述文本（包含效果值）
    /// </summary>
    public string GetFullDescription()
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine(description);
        
        if (effects.Count > 0)
        {
            sb.AppendLine();
            sb.AppendLine("效果:");
            
            foreach (var effect in effects)
            {
                float effectValue = effect.value * currentStacks;
                string valueText = effectValue > 0 ? $"+{effectValue}" : effectValue.ToString();
                sb.AppendLine($"• {GetEffectTypeName(effect.effectType)}: {valueText}");
            }
        }
        
        if (canStack && maxStacks > 1)
        {
            sb.AppendLine();
            sb.AppendLine($"叠加: {currentStacks}/{maxStacks}");
        }
        
        return sb.ToString();
    }

    /// <summary>
    /// 获取效果类型的显示名称
    /// </summary>
    private string GetEffectTypeName(ItemEffectType effectType)
    {
        switch (effectType)
        {
            // 基础属性
            case ItemEffectType.MaxHealth: return "最大生命值";
            case ItemEffectType.HealthRegen: return "生命回复";
            case ItemEffectType.MoveSpeed: return "移动速度";
            case ItemEffectType.DamageReduction: return "伤害减免";
            
            // 武器属性  
            case ItemEffectType.Damage: return "伤害";
            case ItemEffectType.FireRate: return "射速";
            case ItemEffectType.BulletSpeed: return "子弹速度";
            case ItemEffectType.AmmoCapacity: return "弹药容量";
            case ItemEffectType.ReloadSpeed: return "装弹速度";
            
            // 战斗效果
            case ItemEffectType.CriticalChance: return "暴击率";
            case ItemEffectType.CriticalDamage: return "暴击伤害";
            case ItemEffectType.PierceChance: return "穿透概率";
            case ItemEffectType.BounceCount: return "弹跳次数";
            case ItemEffectType.ExplosionRadius: return "爆炸半径";
            
            // 经济属性
            case ItemEffectType.CoinMultiplier: return "金币倍数";
            case ItemEffectType.DropRateBonus: return "掉落率加成";
            case ItemEffectType.ShopDiscount: return "商店折扣";
            
            // 立即效果
            case ItemEffectType.InstantCoin: return "立即金币";
            case ItemEffectType.InstantHealth: return "立即生命";
            
            // 弹药改造
            case ItemEffectType.PierceCount: return "穿透次数";
            case ItemEffectType.PierceDamageDecay: return "穿透伤害衰减";
            case ItemEffectType.SplitCount: return "分裂数量";
            case ItemEffectType.SplitAngle: return "分裂角度";
            case ItemEffectType.SplitDamage: return "分裂伤害比例";
            case ItemEffectType.SlowEffect: return "减速效果";
            case ItemEffectType.FreezeChance: return "冻结概率";
            case ItemEffectType.FreezeDuration: return "冻结持续时间";
            case ItemEffectType.RotationSpeed: return "旋转速度";
            
            default: return effectType.ToString();
        }
    }

    /// <summary>
    /// 转换为字典格式（用于序列化）
    /// </summary>
    public System.Collections.Generic.Dictionary<string, object> ToDictionary()
    {
        return new System.Collections.Generic.Dictionary<string, object>
        {
            {"itemID", itemID},
            {"itemName", itemName},
            {"description", description},
            {"itemType", (int)itemType},
            {"rarity", (int)rarity},
            {"currentStacks", currentStacks},
            {"isActive", isActive},
            {"acquiredTime", acquiredTime}
        };
    }

    /// <summary>
    /// 从字典格式恢复（用于反序列化）
    /// </summary>
    public static ItemData FromDictionary(System.Collections.Generic.Dictionary<string, object> dict)
    {
        var itemData = new ItemData
        {
            itemID = dict.GetValueOrDefault("itemID", "").ToString(),
            itemName = dict.GetValueOrDefault("itemName", "").ToString(),
            description = dict.GetValueOrDefault("description", "").ToString(),
            itemType = (ItemType)(int)dict.GetValueOrDefault("itemType", 0),
            rarity = (ItemRarity)(int)dict.GetValueOrDefault("rarity", 0),
            currentStacks = (int)dict.GetValueOrDefault("currentStacks", 1),
            isActive = (bool)dict.GetValueOrDefault("isActive", true),
            acquiredTime = (float)dict.GetValueOrDefault("acquiredTime", Time.time)
        };
        
        return itemData;
    }
} 