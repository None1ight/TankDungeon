using UnityEngine;

/// <summary>
/// 敌人动画配置预设 - 提供常见的动画参数配置
/// 可以快速应用到EnemyAnimationController组件
/// </summary>
[CreateAssetMenu(fileName = "EnemyAnimationConfig", menuName = "Game/Enemy Animation Config")]
public class EnemyAnimationConfig : ScriptableObject
{
    [Header("配置信息")]
    public string configName = "默认配置";
    [TextArea(2, 4)]
    public string description = "描述这个配置适用于什么类型的敌人";
    
    [Header("参数类型设置")]
    [Tooltip("是否使用布尔参数控制移动（如isMoving），否则使用浮点参数（如Speed）")]
    public bool useMovingBool = true;
    
    [Header("布尔参数名称")]
    public string movingBoolParameter = "isMoving";
    public string isDeadBoolParameter = "isDead";
    
    [Header("浮点参数名称")]
    public string speedFloatParameter = "Speed";
    
    [Header("触发器参数名称")]
    public string attackTriggerParameter = "attackTrigger";
    public string takeDamageTriggerParameter = "takeDamageTrigger";
    public string deathTriggerParameter = "deathTrigger";
    
    [Header("状态名称（可选）")]
    public string idleStateName = "";
    public string movementStateName = "";
    public string attackStateName = "";
    public string takeDamageStateName = "";
    public string deathStateName = "";
    
    [Header("动画设置")]
    [Range(0.01f, 1f)]
    public float movementThreshold = 0.1f;
    public bool enableStateChecking = true;
    public bool enableNetworkSync = true;
    
    /// <summary>
    /// 将此配置应用到动画控制器
    /// </summary>
    public void ApplyToController(EnemyAnimationController controller)
    {
        if (controller == null)
        {
            Debug.LogError("EnemyAnimationController为空，无法应用配置");
            return;
        }
        
        // 通过反射设置私有字段（需要在EnemyAnimationController中提供公共方法）
        controller.ApplyConfig(this);
        
        Debug.Log($"已将配置 '{configName}' 应用到敌人 {controller.name}");
    }
    
    /// <summary>
    /// 创建标准配置预设
    /// </summary>
    [ContextMenu("创建标准预设")]
    public void CreateStandardPresets()
    {
        // 这个方法可以在编辑器中调用来生成常用配置
        Debug.Log("请在项目中手动创建配置资源文件");
    }
}

/// <summary>
/// 标准敌人动画配置预设
/// </summary>
public static class EnemyAnimationPresets
{
    /// <summary>
    /// 获取基础敌人配置（使用布尔参数）
    /// </summary>
    public static EnemyAnimationConfig GetBasicEnemyConfig()
    {
        var config = ScriptableObject.CreateInstance<EnemyAnimationConfig>();
        config.configName = "基础敌人配置";
        config.description = "适用于大多数敌人，使用布尔参数控制移动";
        
        config.useMovingBool = true;
        config.movingBoolParameter = "isMoving";
        config.isDeadBoolParameter = "isDead";
        config.attackTriggerParameter = "attackTrigger";
        config.takeDamageTriggerParameter = "takeDamageTrigger";
        config.deathTriggerParameter = "deathTrigger";
        
        config.movementThreshold = 0.1f;
        config.enableStateChecking = true;
        config.enableNetworkSync = true;
        
        return config;
    }
    
    /// <summary>
    /// 获取高级敌人配置（使用浮点参数和状态检查）
    /// </summary>
    public static EnemyAnimationConfig GetAdvancedEnemyConfig()
    {
        var config = ScriptableObject.CreateInstance<EnemyAnimationConfig>();
        config.configName = "高级敌人配置";
        config.description = "适用于复杂敌人，使用浮点参数和精确状态检查";
        
        config.useMovingBool = false;
        config.speedFloatParameter = "Speed";
        config.isDeadBoolParameter = "isDead";
        config.attackTriggerParameter = "Attack";
        config.takeDamageTriggerParameter = "TakeDamage";
        config.deathTriggerParameter = "Death";
        
        config.idleStateName = "Idle";
        config.movementStateName = "Movement";
        config.attackStateName = "Attack";
        config.takeDamageStateName = "TakeDamage";
        config.deathStateName = "Death";
        
        config.movementThreshold = 0.1f;
        config.enableStateChecking = true;
        config.enableNetworkSync = true;
        
        return config;
    }
    
    /// <summary>
    /// 获取你当前Animator的配置
    /// </summary>
    public static EnemyAnimationConfig GetYourCurrentConfig()
    {
        var config = ScriptableObject.CreateInstance<EnemyAnimationConfig>();
        config.configName = "你的当前配置";
        config.description = "基于你提供的Animator参数结构";
        
        config.useMovingBool = true;
        config.movingBoolParameter = "isMoving";
        config.isDeadBoolParameter = "isDead";
        config.attackTriggerParameter = "attackTrigger";
        config.takeDamageTriggerParameter = "takeDamageTrigger";
        config.deathTriggerParameter = "deathTrigger";
        
        // 如果你有具体的状态名称，可以在这里设置
        config.idleStateName = "Enemy1_idle";
        config.movementStateName = "Enemy1_movement";
        config.attackStateName = "Enemy1_attack";
        config.takeDamageStateName = "Enemy1_takedamage";
        config.deathStateName = "Enemy1_death";
        
        config.movementThreshold = 0.1f;
        config.enableStateChecking = true;
        config.enableNetworkSync = true;
        
        return config;
    }
} 