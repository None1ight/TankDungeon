using UnityEngine;
using System.Collections.Generic;

/// <summary>
/// 道具配置资产 - 单个道具的完整配置
/// </summary>
[CreateAssetMenu(fileName = "新道具配置", menuName = "游戏系统/道具配置资产", order = 1)]
public class ItemConfigAsset : ScriptableObject
{
    [Header("道具基本信息")]
    [Space(5)]
    [Tooltip("唯一标识符，不能重复")]
    public string itemID = "";
    
    [Tooltip("道具在UI中显示的名称")]
    public string itemName = "新道具";
    
    [Tooltip("道具描述")]
    [TextArea(3, 6)]
    public string description = "";
    
    [Tooltip("道具在UI中显示的图标")]
    public Sprite itemIcon;
    
    [Tooltip("道具类型分类")]
    public ItemType itemType = ItemType.Passive;
    
    [Tooltip("道具稀有度")]
    public ItemRarity rarity = ItemRarity.Common;

    [Header("道具效果")]
    [Space(5)]
    [Tooltip("道具提供的属性修正")]
    public List<ItemEffect> effects = new List<ItemEffect>();
    
    [Tooltip("是否可以叠加（同一道具多次获得）")]
    public bool canStack = false;
    
    [Tooltip("最大叠加层数")]
    [Range(1, 99)]
    public int maxStacks = 1;

    [Header("获得设置")]
    [Space(5)]
    [Tooltip("是否可以从掉落获得")]
    public bool canDrop = true;
    
    [Tooltip("购买/解锁费用")]
    public int cost = 100;
    
    [Tooltip("掉落权重（越高越容易掉落）")]
    [Range(0f, 100f)]
    public float dropWeight = 10f;

    [Header("视觉效果")]
    [Space(5)]
    [Tooltip("获得道具时的音效")]
    public AudioClip pickupSound;
    
    [Tooltip("道具效果的粒子特效")]
    public GameObject effectPrefab;

    /// <summary>
    /// 转换为运行时道具数据
    /// </summary>
    public ItemData ToItemData()
    {
        return new ItemData
        {
            itemID = this.itemID,
            itemName = this.itemName,
            description = this.description,
            itemIcon = this.itemIcon,
            itemType = this.itemType,
            rarity = this.rarity,
            effects = new List<ItemEffect>(this.effects),
            canStack = this.canStack,
            maxStacks = this.maxStacks,
            currentStacks = 1,
            cost = this.cost,
            dropWeight = this.dropWeight
        };
    }

    /// <summary>
    /// 验证配置有效性
    /// </summary>
    public bool ValidateConfig()
    {
        bool isValid = true;
        
        if (string.IsNullOrEmpty(itemID))
        {
            Debug.LogError($"道具 {name} 缺少ID！", this);
            isValid = false;
        }
        
        if (string.IsNullOrEmpty(itemName))
        {
            Debug.LogError($"道具 {itemID} 缺少名称！", this);
            isValid = false;
        }
        
        if (itemIcon == null)
        {
            Debug.LogWarning($"道具 {itemID} 缺少图标！", this);
        }
        
        if (effects.Count == 0)
        {
            Debug.LogWarning($"道具 {itemID} 没有任何效果！", this);
        }
        
        return isValid;
    }
}

/// <summary>
/// 道具类型枚举
/// </summary>
public enum ItemType
{
    Passive,        // 被动道具
    Active,         // 主动道具
    Consumable,     // 消耗品
    Upgrade,        // 升级材料
    Summon,         // 召唤物 (新增)
    AmmoModify,     // 弹药改造 (新增)
    Trap            // 陷阱 (新增)
}

/// <summary>
/// 道具稀有度枚举
/// </summary>
public enum ItemRarity
{
    Common,         // 普通 (白色)
    Uncommon,       // 稀有 (绿色)
    Rare,           // 珍稀 (蓝色)
    Epic,           // 史诗 (紫色)
    Legendary       // 传说 (橙色)
}

/// <summary>
/// 道具效果数据
/// </summary>
[System.Serializable]
public class ItemEffect
{
    [Tooltip("效果类型")]
    public ItemEffectType effectType;
    
    [Tooltip("效果数值")]
    public float value;
    
    [Tooltip("效果描述")]
    public string description;
}

/// <summary>
/// 道具效果类型枚举 - 已清理未实现的效果
/// </summary>
public enum ItemEffectType
{
    // 基础属性（已实现）
    MaxHealth,          // 最大生命值
    HealthRegen,        // 生命回复
    MoveSpeed,          // 移动速度
    DamageReduction,    // 伤害减免
    
    // 武器属性（已实现）
    Damage,             // 伤害
    FireRate,           // 射速
    BulletSpeed,        // 子弹速度
    AmmoCapacity,       // 弹药容量
    ReloadSpeed,        // 装弹速度
    
    // 战斗效果（已实现）
    CriticalChance,     // 暴击率
    CriticalDamage,     // 暴击伤害
    
    // 经济属性（已实现）
    CoinMultiplier,     // 金币倍数
    DropRateBonus,      // 掉落率加成
    ShopDiscount,       // 商店折扣
    
    // 立即效果（已实现）
    InstantCoin,        // 立即获得金币
    InstantHealth,      // 立即恢复生命
    
    // 弹药改造（已在BulletModifierSystem中实现）
    PierceCount,        // 穿透次数
    PierceDamageDecay,  // 穿透伤害衰减
    SplitCount,         // 分裂数量
    SplitAngle,         // 分裂角度
    SplitDamage,        // 分裂伤害比例
    SlowEffect,         // 减速效果
    FreezeChance,       // 冻结概率
    FreezeDuration,     // 冻结持续时间
    RotationSpeed,      // 旋转速度
    
    // 简单战斗效果（容易实现）
    BounceCount,        // 弹跳次数
    ExplosionRadius,    // 爆炸半径
    PierceChance,       // 穿透概率
} 