using UnityEngine;
using System.Collections.Generic;

/// <summary>
/// 子弹改造系统 - 管理弹药的各种增强效果
/// </summary>
public static class BulletModifierSystem
{
    /// <summary>
    /// 子弹修改器数据
    /// </summary>
    public struct BulletModifiers
    {
        // 分裂系统
        public int splitCount;
        public float splitAngle;
        public float splitDamageRatio;
        
        // 穿透增强
        public int pierceCount;
        public float pierceDamageDecay;
        
        // 状态效果
        public float slowEffect;
        public float freezeChance;
        public float freezeDuration;
        
        // 旋转效果
        public float rotationSpeed;
    }
    
    /// <summary>
    /// 从ItemManager获取当前玩家的子弹修改器
    /// </summary>
    public static BulletModifiers GetPlayerBulletModifiers()
    {
        if (ItemManager.Instance == null)
            return new BulletModifiers();
            
        var modifiers = new BulletModifiers();
        
        // 从道具系统获取各种效果值
        modifiers.splitCount = Mathf.RoundToInt(ItemManager.Instance.GetEffectValue(ItemEffectType.SplitCount));
        modifiers.splitAngle = ItemManager.Instance.GetEffectValue(ItemEffectType.SplitAngle);
        modifiers.splitDamageRatio = ItemManager.Instance.GetEffectValue(ItemEffectType.SplitDamage);
        
        modifiers.pierceCount = Mathf.RoundToInt(ItemManager.Instance.GetEffectValue(ItemEffectType.PierceCount));
        modifiers.pierceDamageDecay = ItemManager.Instance.GetEffectValue(ItemEffectType.PierceDamageDecay);
        
        modifiers.slowEffect = ItemManager.Instance.GetEffectValue(ItemEffectType.SlowEffect);
        modifiers.freezeChance = ItemManager.Instance.GetEffectValue(ItemEffectType.FreezeChance);
        modifiers.freezeDuration = ItemManager.Instance.GetEffectValue(ItemEffectType.FreezeDuration);
        
        modifiers.rotationSpeed = ItemManager.Instance.GetEffectValue(ItemEffectType.RotationSpeed);
        
        return modifiers;
    }
    
    /// <summary>
    /// 应用子弹修改器到子弹实例
    /// </summary>
    public static void ApplyModifiers(EnhancedBullet bullet, BulletModifiers modifiers, int ownerID)
    {
        if (bullet == null) return;
        
        // 设置分裂参数
        if (modifiers.splitCount > 0)
        {
            bullet.SetSplitProperties(modifiers.splitCount, modifiers.splitAngle, modifiers.splitDamageRatio);
        }
        
        // 设置增强穿透
        if (modifiers.pierceCount > 0 || modifiers.pierceDamageDecay > 0)
        {
            bullet.SetEnhancedPierceProperties(modifiers.pierceCount, modifiers.pierceDamageDecay);
        }
        
        // 设置状态效果
        if (modifiers.slowEffect > 0 || modifiers.freezeChance > 0)
        {
            bullet.SetStatusEffects(modifiers.slowEffect, modifiers.freezeChance, modifiers.freezeDuration);
        }
        
        // 设置旋转效果
        if (modifiers.rotationSpeed != 0)
        {
            bullet.SetRotationSpeed(modifiers.rotationSpeed);
        }
        
        bullet.SetOwnerID(ownerID);
    }
    
    /// <summary>
    /// 创建分裂子弹
    /// </summary>
    public static void CreateSplitBullets(Vector3 originPosition, Vector2 originalDirection, 
        GameObject bulletPrefab, BulletModifiers modifiers, float baseDamage, int ownerID)
    {
        if (modifiers.splitCount <= 0 || bulletPrefab == null) return;
        
        // 计算分裂伤害，如果没有设置SplitDamage则使用默认值50%
        float defaultSplitDamageRatio = 0.5f;
        float splitDamageRatio = modifiers.splitDamageRatio > 0 ? modifiers.splitDamageRatio : defaultSplitDamageRatio;
        float splitDamage = baseDamage * Mathf.Max(0.1f, splitDamageRatio);
        
        // 计算分裂角度
        float baseAngle = Mathf.Atan2(originalDirection.y, originalDirection.x) * Mathf.Rad2Deg;
        float angleStep = modifiers.splitAngle / modifiers.splitCount;
        float startAngle = baseAngle - (modifiers.splitAngle * 0.5f);
        
        for (int i = 0; i < modifiers.splitCount; i++)
        {
            float currentAngle = startAngle + (angleStep * i);
            Vector2 splitDirection = new Vector2(
                Mathf.Cos(currentAngle * Mathf.Deg2Rad),
                Mathf.Sin(currentAngle * Mathf.Deg2Rad)
            ).normalized;
            
            // 创建分裂子弹
            GameObject splitBulletObj = Object.Instantiate(bulletPrefab, originPosition, Quaternion.identity);
            
            // 检查是否是增强子弹
            EnhancedBullet splitBullet = splitBulletObj.GetComponent<EnhancedBullet>();
            if (splitBullet != null)
            {
                // 初始化分裂子弹，但不再分裂（避免无限分裂）
                var splitModifiers = modifiers;
                splitModifiers.splitCount = 0; // 分裂子弹不再分裂
                
                splitBullet.InitializeEnhanced(splitDamage, ownerID, splitModifiers);
                splitBullet.SetDirection(splitDirection);
                
                // 标记为分裂子弹
                splitBullet.MarkAsSplitBullet();
            }
            else
            {
                // 兼容普通子弹
                Bullet normalBullet = splitBulletObj.GetComponent<Bullet>();
                if (normalBullet != null)
                {
                    normalBullet.Initialize(10f, splitDamage, ownerID); // 使用默认速度
                    normalBullet.SetDirection(splitDirection);
                }
            }
        }
    }
}

/// <summary>
/// 状态效果类型
/// </summary>
public enum StatusEffectType
{
    Slow,
    Freeze
}

/// <summary>
/// 状态效果数据结构
/// </summary>
public class StatusEffect
{
    public GameObject target;
    public StatusEffectType type;
    public float intensity;
    public float duration;
    public float originalValue;
} 

/// <summary>
/// 状态效果管理器 - 处理减速和冻结效果
/// </summary>
public class StatusEffectManager : MonoBehaviour
{
    public static StatusEffectManager Instance { get; private set; }
    
    private Dictionary<EntityId, StatusEffect> activeEffects = new Dictionary<EntityId, StatusEffect>();
    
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
    
    private void Update()
    {
        // 更新所有状态效果
        var keysToRemove = new List<EntityId>();
        
        foreach (var kvp in activeEffects)
        {
            var effect = kvp.Value;
            effect.duration -= Time.deltaTime;
            
            if (effect.duration <= 0)
            {
                // 效果结束，移除效果
                RemoveStatusEffect(kvp.Key, effect.type);
                keysToRemove.Add(kvp.Key);
            }
        }
        
        // 清理过期效果
        foreach (EntityId key in keysToRemove)
        {
            activeEffects.Remove(key);
        }
    }
    
    /// <summary>
    /// 应用状态效果到目标
    /// </summary>
    public void ApplyStatusEffect(GameObject target, StatusEffectType type, float intensity, float duration)
    {
        if (target == null) return;
        
        EntityId targetID = target.GetEntityId();
        
        // 检查是否已有相同类型的效果
        if (activeEffects.ContainsKey(targetID))
        {
            var existingEffect = activeEffects[targetID];
            if (existingEffect.type == type)
            {
                // 刷新持续时间和强度
                existingEffect.duration = Mathf.Max(existingEffect.duration, duration);
                existingEffect.intensity = Mathf.Max(existingEffect.intensity, intensity);
                return;
            }
        }
        
        // 创建新的状态效果
        var newEffect = new StatusEffect
        {
            target = target,
            type = type,
            intensity = intensity,
            duration = duration,
            originalValue = GetOriginalValue(target, type)
        };
        
        activeEffects[targetID] = newEffect;
        ApplyEffectToTarget(newEffect);
    }
    
    private float GetOriginalValue(GameObject target, StatusEffectType type)
    {
        switch (type)
        {
            case StatusEffectType.Slow:
                PlayerController player = target.GetComponent<PlayerController>();
                if (player != null) return player.moveSpeed;
                
                NetworkEnemy enemy = target.GetComponent<NetworkEnemy>();
                if (enemy != null) return enemy.moveSpeed;
                break;
                
            case StatusEffectType.Freeze:
                return 1f; // 冻结效果的原始值为1（正常状态）
        }
        
        return 1f;
    }
    
    private void ApplyEffectToTarget(StatusEffect effect)
    {
        switch (effect.type)
        {
            case StatusEffectType.Slow:
                ApplySlowEffect(effect);
                break;
                
            case StatusEffectType.Freeze:
                ApplyFreezeEffect(effect);
                break;
        }
    }
    
    private void ApplySlowEffect(StatusEffect effect)
    {
        PlayerController player = effect.target.GetComponent<PlayerController>();
        if (player != null)
        {
            // 直接修改移动速度，避免使用不存在的方法
            float originalSpeed = effect.originalValue;
            player.moveSpeed = originalSpeed * (1f - effect.intensity);
            return;
        }
        
        NetworkEnemy enemy = effect.target.GetComponent<NetworkEnemy>();
        if (enemy != null)
        {
            // 直接修改移动速度
            float originalSpeed = effect.originalValue;
            enemy.moveSpeed = originalSpeed * (1f - effect.intensity);
        }
    }
    
    private void ApplyFreezeEffect(StatusEffect effect)
    {
        PlayerController player = effect.target.GetComponent<PlayerController>();
        if (player != null)
        {
            // 冻结效果：将移动速度设为0
            player.moveSpeed = 0f;
            return;
        }
        
        NetworkEnemy enemy = effect.target.GetComponent<NetworkEnemy>();
        if (enemy != null)
        {
            // 冻结效果：将移动速度设为0
            enemy.moveSpeed = 0f;
        }
    }
    
    private void RemoveStatusEffect(EntityId targetID, StatusEffectType type)
    {
        if (!activeEffects.ContainsKey(targetID)) return;
        
        var effect = activeEffects[targetID];
        
        // 恢复原始值
        switch (type)
        {
            case StatusEffectType.Slow:
            case StatusEffectType.Freeze:
                PlayerController player = effect.target?.GetComponent<PlayerController>();
                if (player != null)
                {
                    // 恢复原始移动速度
                    player.moveSpeed = effect.originalValue;
                    return;
                }
                
                NetworkEnemy enemy = effect.target?.GetComponent<NetworkEnemy>();
                if (enemy != null)
                {
                    // 恢复原始移动速度
                    enemy.moveSpeed = effect.originalValue;
                }
                break;
        }
    }
}

 