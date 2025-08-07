using UnityEngine;

/// <summary>
/// 敌人生成警示特效系统使用指南
/// 
/// === 系统概述 ===
/// 该系统在敌人生成前0.5秒显示警示特效，提醒玩家即将有敌人在该位置生成。
/// 支持不同房间类型的自定义警示效果，包括颜色、持续时间、音效等。
/// 
/// === 快速设置 ===
/// 1. EnemySpawnWarningSystem 会自动创建并作为单例存在
/// 2. 在 RoomEnemyController 上设置 warningConfig 引用
/// 3. 创建 EnemySpawnWarningConfig 资源文件进行自定义配置
/// 
/// === 详细配置说明 ===
/// 
/// 1. 创建警示配置文件：
///    - 右键 Assets → Create → Game → Enemy Spawn Warning Config
///    - 命名为 "DefaultEnemySpawnWarningConfig"
///    - 在 RoomEnemyController 的 warningConfig 字段中引用该文件
/// 
/// 2. 基础设置：
///    - warningDuration: 警示持续时间（0.1-2秒）
///    - customWarningPrefab: 自定义警示特效预制体（可选）
/// 
/// 3. 视觉效果设置：
///    - warningColor: 警示圈颜色
///    - minScale/maxScale: 缩放范围
///    - enableFlashing: 是否启用闪烁
///    - flashFrequency: 闪烁频率
/// 
/// 4. 动画曲线：
///    - scaleCurve: 缩放动画曲线
///    - alphaCurve: 透明度动画曲线
/// 
/// 5. 音效设置：
///    - warningSound: 警示音效
///    - soundVolume: 音效音量
///    - use3DSound: 是否使用3D音效
/// 
/// 6. 粒子效果：
///    - enableParticles: 是否启用粒子效果
///    - particleCount: 粒子数量
///    - particleLifetime: 粒子生命周期
///    - particleSpeed: 粒子速度
///    - particleSize: 粒子大小
/// 
/// 7. 房间类型特定设置：
///    - roomTypeSettings: 不同房间类型的特殊配置
///    - 可为 Normal、Elite、Boss 房间设置不同的警示效果
/// 
/// === 网络同步 ===
/// 系统自动处理PUN2网络同步：
/// - 只有Master Client触发警示特效
/// - 所有客户端都会显示警示特效
/// - 通过RPC同步警示位置
/// 
/// === 自定义警示预制体 ===
/// 如果需要自定义警示特效：
/// 1. 创建包含以下组件的预制体：
///    - SpriteRenderer（用于显示警示圈）
///    - ParticleSystem（可选，用于粒子效果）
/// 2. 在 EnemySpawnWarningConfig 的 customWarningPrefab 字段中引用
/// 3. 系统会自动应用动画和颜色设置
/// 
/// === 编程接口 ===
/// 
/// // 手动显示警示特效
/// EnemySpawnWarningSystem.Instance.ShowSpawnWarning(position, callback);
/// 
/// // 设置警示持续时间
/// EnemySpawnWarningSystem.Instance.SetWarningDuration(0.8f);
/// 
/// // 设置警示颜色
/// EnemySpawnWarningSystem.Instance.SetWarningColor(Color.blue);
/// 
/// // 设置自定义预制体
/// EnemySpawnWarningSystem.Instance.SetWarningEffectPrefab(myPrefab);
/// 
/// === 性能考虑 ===
/// - 警示特效使用对象池机制，无需担心频繁创建/销毁
/// - 粒子效果可选，可在低端设备上禁用
/// - 音效支持3D空间化，但也可设为2D以减少计算
/// 
/// === 调试功能 ===
/// - showDebugInfo: 显示调试日志
/// - previewInScene: 在Scene视图中预览警示范围
/// 
/// === 故障排除 ===
/// 
/// Q: 警示特效不显示
/// A: 检查 RoomEnemyController 是否设置了 warningConfig，
///    确保 EnemySpawnWarningSystem 已初始化
/// 
/// Q: 颜色/持续时间不正确
/// A: 检查房间类型特定设置是否覆盖了默认配置
/// 
/// Q: 网络同步问题
/// A: 确保只有Master Client触发警示，检查PhotonView设置
/// 
/// Q: 音效不播放
/// A: 检查AudioManager是否存在，音效文件是否正确设置
/// 
/// === 扩展建议 ===
/// 1. 添加不同敌人类型的特殊警示效果
/// 2. 根据玩家距离调整警示强度
/// 3. 添加屏幕边缘警示指示器
/// 4. 实现警示特效的渐入渐出过渡
/// </summary>
public class EnemySpawnWarningSystem_Usage : MonoBehaviour
{
    [Header("示例配置")]
    [Tooltip("示例：如何在代码中使用警示系统")]
    public bool showExampleUsage = false;
    
    [Space(10)]
    [Tooltip("测试警示特效")]
    public bool testWarning = false;
    
    [Tooltip("测试位置")]
    public Transform testPosition;
    
    private void Update()
    {
        // 示例：如何在代码中手动触发警示特效
        if (showExampleUsage && Input.GetKeyDown(KeyCode.T))
        {
            ExampleUsage();
        }
        
        // 测试功能
        if (testWarning && testPosition != null)
        {
            testWarning = false;
            TestWarningEffect();
        }
    }
    
    /// <summary>
    /// 示例：如何在代码中使用警示系统
    /// </summary>
    private void ExampleUsage()
    {
        Vector3 spawnPosition = transform.position;
        
        // 基础用法：显示警示特效
        if (EnemySpawnWarningSystem.Instance != null)
        {
            EnemySpawnWarningSystem.Instance.ShowSpawnWarning(spawnPosition, () => {
                Debug.Log("警示特效完成，可以在这里执行后续逻辑");
                // 这里可以生成敌人或执行其他逻辑
            });
        }
        
        // 高级用法：动态设置警示效果
        if (EnemySpawnWarningSystem.Instance != null)
        {
            // 设置特殊颜色（比如Boss警示用红色）
            EnemySpawnWarningSystem.Instance.SetWarningColor(Color.red);
            
            // 设置更长的警示时间（比如Boss需要更长警示）
            EnemySpawnWarningSystem.Instance.SetWarningDuration(1f);
            
            // 显示警示
            EnemySpawnWarningSystem.Instance.ShowSpawnWarning(spawnPosition);
        }
    }
    
    /// <summary>
    /// 测试警示特效
    /// </summary>
    private void TestWarningEffect()
    {
        if (EnemySpawnWarningSystem.Instance != null && testPosition != null)
        {
            Debug.Log($"测试警示特效，位置: {testPosition.position}");
            EnemySpawnWarningSystem.Instance.ShowSpawnWarning(testPosition.position, () => {
                Debug.Log("测试警示特效完成");
            });
        }
        else
        {
            Debug.LogWarning("无法测试警示特效：系统未初始化或测试位置未设置");
        }
    }
    
    /// <summary>
    /// 创建默认配置示例
    /// </summary>
    [ContextMenu("创建默认配置")]
    private void CreateDefaultConfigExample()
    {
        var config = EnemySpawnWarningConfig.CreateDefaultConfig();
        Debug.Log("已创建默认配置，请在Project窗口中保存为资源文件");
    }
} 