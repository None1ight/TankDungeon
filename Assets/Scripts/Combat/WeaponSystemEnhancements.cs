using UnityEngine;
using System.Collections.Generic;

/// <summary>
/// 武器系统增强组件 - 集成弹药改造系统到现有武器系统
/// 支持为不同武器配置不同的增强子弹预制体（方案1）
/// </summary>
public class WeaponSystemEnhancements : MonoBehaviour
{
    [System.Serializable]
    public class WeaponBulletMapping
    {
        [Tooltip("武器ID（对应WeaponConfigAsset中的weaponID）")]
        public string weaponID;
        
        [Tooltip("该武器专用的增强子弹预制体")]
        public GameObject enhancedBulletPrefab;
        
        [Tooltip("是否强制使用增强子弹（即使没有弹药改造道具）")]
        public bool forceUseEnhanced = false;
        
        [Tooltip("增强优先级（数值越高优先级越高）")]
        public int priority = 0;
    }
    
    [Header("武器增强子弹映射")]
    [Tooltip("为每种武器配置专用的增强子弹预制体")]
    public List<WeaponBulletMapping> weaponBulletMappings = new List<WeaponBulletMapping>();
    
    [Header("默认增强子弹")]
    [Tooltip("当武器没有专用增强子弹时使用的默认增强子弹预制体")]
    public GameObject defaultEnhancedBulletPrefab;
    
    [Header("⚙️ 增强模式设置")]
    [Tooltip("增强子弹使用策略")]
    public EnhancementStrategy enhancementStrategy = EnhancementStrategy.OnlyWithItems;
    
    public enum EnhancementStrategy
    {
        Never,              // 从不使用增强子弹
        OnlyWithItems,      // 只有在拥有弹药改造道具时才使用增强子弹
        Always,             // 总是使用增强子弹（如果可用）
        WeaponSpecific      // 根据武器配置决定
    }
    
    [Header("🔄 旋转速度设置")]
    [Tooltip("玩家旋转速度加成")]
    public float baseRotationSpeed = 180f; // 基础旋转速度（度/秒）
    
    private WeaponSystem weaponSystem;
    private PlayerController playerController;
    private float originalRotationSpeed;
    private bool hasAppliedRotationBonus = false;
    
    // 缓存映射字典，提高查找效率
    private Dictionary<string, WeaponBulletMapping> weaponMappingCache;
    
    private void Awake()
    {
        weaponSystem = GetComponent<WeaponSystem>();
        playerController = GetComponent<PlayerController>();
        
        if (playerController != null)
        {
            originalRotationSpeed = baseRotationSpeed;
        }
        
        // 构建映射缓存
        BuildMappingCache();
    }
    
    /// <summary>
    /// 构建武器映射缓存
    /// </summary>
    private void BuildMappingCache()
    {
        weaponMappingCache = new Dictionary<string, WeaponBulletMapping>();
        
        foreach (var mapping in weaponBulletMappings)
        {
            if (!string.IsNullOrEmpty(mapping.weaponID))
            {
                weaponMappingCache[mapping.weaponID] = mapping;
            }
        }
        
        Debug.Log($"[武器增强] 已缓存 {weaponMappingCache.Count} 个武器的增强子弹映射");
    }
    
    private void Start()
    {
        // 确保StatusEffectManager存在
        if (StatusEffectManager.Instance == null)
        {
            GameObject statusManager = new GameObject("StatusEffectManager");
            statusManager.AddComponent<StatusEffectManager>();
            DontDestroyOnLoad(statusManager);
        }
    }
    
    private void Update()
    {
        // 应用旋转速度加成
        ApplyRotationSpeedBonus();
    }
    
    /// <summary>
    /// 创建增强子弹（供武器系统调用）- 新的智能版本
    /// </summary>
    public GameObject CreateEnhancedBullet(Vector3 position, Quaternion rotation, float damage, int ownerID)
    {
        return CreateEnhancedBullet(position, rotation, damage, ownerID, null);
    }
    
    /// <summary>
    /// 创建增强子弹（指定武器ID版本）
    /// </summary>
    public GameObject CreateEnhancedBullet(Vector3 position, Quaternion rotation, float damage, int ownerID, string weaponID)
    {
        // 获取子弹速度（从weaponSystem获取，但这里没有道具加成）
        float bulletSpeed = GetBulletSpeedFromWeapon(weaponID);
        return CreateEnhancedBullet(position, rotation, damage, ownerID, weaponID, bulletSpeed);
    }
    
    /// <summary>
    /// 创建增强子弹，支持传入武器ID和预计算的速度（包含道具加成）
    /// </summary>
    public GameObject CreateEnhancedBullet(Vector3 position, Quaternion rotation, float damage, int ownerID, string weaponID, float bulletSpeed)
    {
        // 如果没有指定武器ID，从当前武器获取
        if (string.IsNullOrEmpty(weaponID))
        {
            weaponID = weaponSystem?.CurrentWeaponID;
            Debug.LogWarning($"[武器增强] 没有指定weaponID，使用当前武器: {weaponID}");
        }
        else
        {
            Debug.Log($"[武器增强] 使用指定的weaponID: {weaponID}, 速度: {bulletSpeed}");
        }
        
        // 获取应该使用的子弹预制体
        GameObject bulletPrefab = GetBulletPrefabForWeapon(weaponID);
        
        if (bulletPrefab == null)
        {
            Debug.LogWarning($"[武器增强] 武器 {weaponID} 没有找到可用的子弹预制体");
            return null;
        }
        
        // 创建子弹实例
        GameObject bulletObj = Instantiate(bulletPrefab, position, rotation);
        
        // 初始化子弹（传入预计算的速度）
        InitializeBullet(bulletObj, damage, ownerID, weaponID, bulletSpeed);
        
        return bulletObj;
    }
    
    /// <summary>
    /// 获取指定武器应该使用的子弹预制体
    /// </summary>
    private GameObject GetBulletPrefabForWeapon(string weaponID)
    {
        // 1. 首先检查是否有武器专用的增强子弹
        if (!string.IsNullOrEmpty(weaponID) && weaponMappingCache != null && weaponMappingCache.ContainsKey(weaponID))
        {
            var mapping = weaponMappingCache[weaponID];
            
            // 如果该武器强制使用增强子弹
            if (mapping.forceUseEnhanced && mapping.enhancedBulletPrefab != null)
            {
                Debug.Log($"[武器增强] 武器 {weaponID} 强制使用专用增强子弹: {mapping.enhancedBulletPrefab.name}");
                return mapping.enhancedBulletPrefab;
            }
            
            // 根据增强策略决定是否使用增强子弹
            if (ShouldUseEnhancedBullet(weaponID) && mapping.enhancedBulletPrefab != null)
            {
                Debug.Log($"[武器增强] 武器 {weaponID} 使用专用增强子弹: {mapping.enhancedBulletPrefab.name}");
                return mapping.enhancedBulletPrefab;
            }
        }
        
        // 2. 检查是否使用默认增强子弹
        if (ShouldUseEnhancedBullet(weaponID) && defaultEnhancedBulletPrefab != null)
        {
            Debug.Log($"[武器增强] 武器 {weaponID} 使用默认增强子弹: {defaultEnhancedBulletPrefab.name}");
            return defaultEnhancedBulletPrefab;
        }
        
        // 3. 使用武器原始的子弹预制体
        var weaponData = WeaponUpgradeSystem.Instance?.GetWeaponData(weaponID);
        if (weaponData?.bulletPrefab != null)
        {
            Debug.Log($"[武器增强] 武器 {weaponID} 使用原始子弹: {weaponData.bulletPrefab.name}");
            return weaponData.bulletPrefab;
        }
        
        Debug.LogWarning($"[武器增强] 武器 {weaponID} 没有配置子弹预制体！");
        return null;
    }
    
    /// <summary>
    /// 判断是否应该使用增强子弹
    /// </summary>
    private bool ShouldUseEnhancedBullet(string weaponID)
    {
        switch (enhancementStrategy)
        {
            case EnhancementStrategy.Never:
                return false;
                
            case EnhancementStrategy.Always:
                return true;
                
            case EnhancementStrategy.OnlyWithItems:
                return IsAmmoModificationEnabled();
                
            case EnhancementStrategy.WeaponSpecific:
                if (!string.IsNullOrEmpty(weaponID) && weaponMappingCache != null && weaponMappingCache.ContainsKey(weaponID))
                {
                    return weaponMappingCache[weaponID].forceUseEnhanced || IsAmmoModificationEnabled();
                }
                return IsAmmoModificationEnabled();
                
            default:
                return IsAmmoModificationEnabled();
        }
    }
    
    /// <summary>
    /// 初始化子弹
    /// </summary>
    private void InitializeBullet(GameObject bulletObj, float damage, int ownerID, string weaponID)
    {
        // 从武器配置获取基础速度（没有道具加成）
        float bulletSpeed = GetBulletSpeedFromWeapon(weaponID);
        InitializeBullet(bulletObj, damage, ownerID, weaponID, bulletSpeed);
    }
    
    /// <summary>
    /// 初始化子弹（使用预计算的速度，包含道具加成）
    /// </summary>
    private void InitializeBullet(GameObject bulletObj, float damage, int ownerID, string weaponID, float bulletSpeed)
    {
        // 检查是否是增强子弹
        EnhancedBullet enhancedBullet = bulletObj.GetComponent<EnhancedBullet>();
        if (enhancedBullet != null)
        {
            // 获取玩家的弹药改造修改器
            var modifiers = BulletModifierSystem.GetPlayerBulletModifiers();
            
            // 初始化增强子弹
            enhancedBullet.InitializeEnhanced(damage, ownerID, modifiers);
            
            // 设置子弹速度（使用传入的预计算速度，包含道具加成）
            if (bulletSpeed > 0)
            {
                enhancedBullet.speed = bulletSpeed;
            }
            
            Debug.Log($"[增强子弹] 武器 {weaponID} 创建增强子弹 - 速度: {bulletSpeed}, 分裂: {modifiers.splitCount}, 穿透: {modifiers.pierceCount}, 减速: {modifiers.slowEffect:P0}");
        }
        else
        {
            // 降级到普通子弹
            Bullet normalBullet = bulletObj.GetComponent<Bullet>();
            if (normalBullet != null)
            {
                normalBullet.Initialize(bulletSpeed > 0 ? bulletSpeed : 10f, damage, ownerID);
                Debug.Log($"[普通子弹] 武器 {weaponID} 创建普通子弹，速度: {bulletSpeed}, 伤害: {damage}");
            }
        }
    }
    
    /// <summary>
    /// 从武器配置获取子弹速度
    /// </summary>
    private float GetBulletSpeedFromWeapon(string weaponID)
    {
        var weaponData = WeaponUpgradeSystem.Instance?.GetWeaponData(weaponID);
        return weaponData?.bulletSpeed ?? 10f;
    }
    
    /// <summary>
    /// 应用旋转速度加成
    /// </summary>
    private void ApplyRotationSpeedBonus()
    {
        if (ItemManager.Instance == null || playerController == null) return;
        
        float rotationSpeedBonus = ItemManager.Instance.GetEffectValue(ItemEffectType.RotationSpeed);
        
        if (rotationSpeedBonus != 0)
        {
            if (!hasAppliedRotationBonus)
            {
                hasAppliedRotationBonus = true;
                Debug.Log($"[旋转加成] 应用旋转速度加成: {rotationSpeedBonus}");
            }
            
            // 计算最终旋转速度
            float finalRotationSpeed = originalRotationSpeed + rotationSpeedBonus;
            
            // 这里可以根据PlayerController的具体实现来应用旋转速度
            // 例如：playerController.rotationSpeed = finalRotationSpeed;
            // 或者通过修改瞄准灵敏度等方式实现
            
            ApplyRotationSpeedToPlayer(finalRotationSpeed);
        }
        else if (hasAppliedRotationBonus)
        {
            // 重置旋转速度
            hasAppliedRotationBonus = false;
            ApplyRotationSpeedToPlayer(originalRotationSpeed);
            Debug.Log("[旋转加成] 重置旋转速度");
        }
    }
    
    /// <summary>
    /// 将旋转速度应用到玩家
    /// </summary>
    private void ApplyRotationSpeedToPlayer(float rotationSpeed)
    {
        // 这里需要根据PlayerController的具体实现来修改
        // 可能需要修改瞄准速度、转向速度或其他相关参数
        
        // 示例实现（需要根据实际的PlayerController接口调整）:
        if (playerController != null)
        {
            // 假设PlayerController有一个aimSensitivity属性
            // playerController.aimSensitivity = rotationSpeed / baseRotationSpeed;
            
            // 或者直接设置旋转速度
            // playerController.rotationSpeed = rotationSpeed;
            
            Debug.Log($"[旋转速度] 设置玩家旋转速度为: {rotationSpeed}");
        }
    }
    
    /// <summary>
    /// 检查是否启用了弹药改造系统
    /// </summary>
    public bool IsAmmoModificationEnabled()
    {
        if (ItemManager.Instance == null) return false;
        
        var modifiers = BulletModifierSystem.GetPlayerBulletModifiers();
        
        return modifiers.splitCount > 0 || 
               modifiers.pierceCount > 0 || 
               modifiers.slowEffect > 0 || 
               modifiers.freezeChance > 0 ||
               modifiers.rotationSpeed != 0;
    }
    
    /// <summary>
    /// 获取弹药改造状态信息
    /// </summary>
    public string GetAmmoModificationStatus()
    {
        if (ItemManager.Instance == null) return "道具管理器未初始化";
        
        var modifiers = BulletModifierSystem.GetPlayerBulletModifiers();
        var status = new System.Text.StringBuilder();
        
        status.AppendLine("=== 弹药改造状态 ===");
        status.AppendLine($"增强策略: {enhancementStrategy}");
        status.AppendLine($"武器映射数量: {weaponMappingCache?.Count ?? 0}");
        status.AppendLine($"当前武器: {weaponSystem?.CurrentWeaponID ?? "无"}");
        
        if (modifiers.splitCount > 0)
            status.AppendLine($"分裂数量: {modifiers.splitCount} (角度: {modifiers.splitAngle}°, 伤害比例: {modifiers.splitDamageRatio:P0})");
            
        if (modifiers.pierceCount > 0)
            status.AppendLine($"增强穿透: {modifiers.pierceCount} 次 (伤害衰减: {modifiers.pierceDamageDecay:P0})");
            
        if (modifiers.slowEffect > 0)
            status.AppendLine($"减速效果: {modifiers.slowEffect:P0}");
            
        if (modifiers.freezeChance > 0)
            status.AppendLine($"冻结几率: {modifiers.freezeChance:P0} (持续: {modifiers.freezeDuration}s)");
            
        if (modifiers.rotationSpeed != 0)
            status.AppendLine($"旋转速度加成: {modifiers.rotationSpeed}°/s");
        
        if (!IsAmmoModificationEnabled())
            status.AppendLine("无弹药改造效果");
        
        return status.ToString();
    }
    
    /// <summary>
    /// 添加武器子弹映射
    /// </summary>
    public void AddWeaponMapping(string weaponID, GameObject enhancedBulletPrefab, bool forceUse = false, int priority = 0)
    {
        var mapping = new WeaponBulletMapping
        {
            weaponID = weaponID,
            enhancedBulletPrefab = enhancedBulletPrefab,
            forceUseEnhanced = forceUse,
            priority = priority
        };
        
        weaponBulletMappings.Add(mapping);
        
        // 更新缓存
        if (weaponMappingCache == null)
            weaponMappingCache = new Dictionary<string, WeaponBulletMapping>();
            
        weaponMappingCache[weaponID] = mapping;
        
        Debug.Log($"[武器增强] 添加武器映射: {weaponID} -> {enhancedBulletPrefab?.name} (强制: {forceUse})");
    }
    
    #region 调试功能
    [ContextMenu("显示弹药改造状态")]
    public void ShowAmmoModificationStatus()
    {
        Debug.Log(GetAmmoModificationStatus());
    }
    
    [ContextMenu("显示武器映射")]
    public void ShowWeaponMappings()
    {
        Debug.Log("=== 武器子弹映射 ===");
        foreach (var mapping in weaponBulletMappings)
        {
            Debug.Log($"武器ID: {mapping.weaponID} -> 增强子弹: {mapping.enhancedBulletPrefab?.name} (强制: {mapping.forceUseEnhanced}, 优先级: {mapping.priority})");
        }
    }
    
    [ContextMenu("测试创建增强子弹")]
    public void TestCreateEnhancedBullet()
    {
        if (playerController != null)
        {
            CreateEnhancedBullet(
                transform.position + transform.forward, 
                transform.rotation, 
                25f, 
                playerController.playerID
            );
        }
    }
    
    [ContextMenu("重建映射缓存")]
    public void RebuildMappingCache()
    {
        BuildMappingCache();
    }
    
    [ContextMenu("测试当前武器子弹预制体")]
    public void TestCurrentWeaponBulletPrefab()
    {
        string weaponID = weaponSystem?.CurrentWeaponID;
        GameObject prefab = GetBulletPrefabForWeapon(weaponID);
        Debug.Log($"当前武器 {weaponID} 将使用子弹预制体: {prefab?.name ?? "无"}");
    }
    #endregion
} 