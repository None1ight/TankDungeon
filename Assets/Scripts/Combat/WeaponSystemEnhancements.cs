using UnityEngine;

/// <summary>
/// 武器系统增强组件 - 集成弹药改造系统到现有武器系统
/// </summary>
public class WeaponSystemEnhancements : MonoBehaviour
{
    [Header("增强子弹预制体")]
    [Tooltip("用于替换普通子弹的增强子弹预制体")]
    public GameObject enhancedBulletPrefab;
    
    [Header("旋转速度设置")]
    [Tooltip("玩家旋转速度加成")]
    public float baseRotationSpeed = 180f; // 基础旋转速度（度/秒）
    
    private WeaponSystem weaponSystem;
    private PlayerController playerController;
    private float originalRotationSpeed;
    private bool hasAppliedRotationBonus = false;
    
    private void Awake()
    {
        weaponSystem = GetComponent<WeaponSystem>();
        playerController = GetComponent<PlayerController>();
        
        if (playerController != null)
        {
            originalRotationSpeed = baseRotationSpeed;
        }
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
    /// 创建增强子弹（供武器系统调用）
    /// </summary>
    public GameObject CreateEnhancedBullet(Vector3 position, Quaternion rotation, float damage, int ownerID)
    {
        GameObject bulletPrefab = enhancedBulletPrefab != null ? enhancedBulletPrefab : 
                                 weaponSystem?.CurrentWeapon?.bulletPrefab;
        
        if (bulletPrefab == null)
        {
            Debug.LogWarning("没有找到可用的子弹预制体");
            return null;
        }
        
        // 创建子弹实例
        GameObject bulletObj = Instantiate(bulletPrefab, position, rotation);
        
        // 检查是否是增强子弹
        EnhancedBullet enhancedBullet = bulletObj.GetComponent<EnhancedBullet>();
        if (enhancedBullet != null)
        {
            // 获取玩家的弹药改造修改器
            var modifiers = BulletModifierSystem.GetPlayerBulletModifiers();
            
            // 初始化增强子弹
            enhancedBullet.InitializeEnhanced(damage, ownerID, modifiers);
            
            Debug.Log($"[增强子弹] 创建增强子弹 - 分裂数量: {modifiers.splitCount}, 穿透次数: {modifiers.pierceCount}, 减速效果: {modifiers.slowEffect}");
        }
        else
        {
            // 降级到普通子弹
            Bullet normalBullet = bulletObj.GetComponent<Bullet>();
            if (normalBullet != null)
            {
                normalBullet.Initialize(10f, damage, ownerID); // 使用默认速度
                Debug.Log($"[普通子弹] 创建普通子弹，伤害: {damage}");
            }
        }
        
        return bulletObj;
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
    
    #region 调试功能
    [ContextMenu("显示弹药改造状态")]
    public void ShowAmmoModificationStatus()
    {
        Debug.Log(GetAmmoModificationStatus());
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
    #endregion
} 