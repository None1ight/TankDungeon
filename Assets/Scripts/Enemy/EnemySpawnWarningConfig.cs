using UnityEngine;

/// <summary>
/// 敌人生成警示特效配置
/// ScriptableObject资源，用于自定义警示特效的各种设置
/// </summary>
[CreateAssetMenu(fileName = "EnemySpawnWarningConfig", menuName = "Game/Enemy Spawn Warning Config")]
public class EnemySpawnWarningConfig : ScriptableObject
{
    [Header("基础设置")]
    [Tooltip("警示持续时间（秒）")]
    [Range(0.1f, 2f)]
    public float warningDuration = 0.5f;
    
    [Tooltip("警示特效预制体")]
    public GameObject customWarningPrefab;
    
    [Header("视觉效果")]
    [Tooltip("警示圈颜色")]
    public Color warningColor = Color.red;
    
    [Tooltip("警示圈最小尺寸")]
    [Range(0.1f, 2f)]
    public float minScale = 0.5f;
    
    [Tooltip("警示圈最大尺寸")]
    [Range(1f, 5f)]
    public float maxScale = 1.2f;
    
    [Tooltip("是否启用闪烁效果")]
    public bool enableFlashing = true;
    
    [Tooltip("闪烁频率")]
    [Range(1f, 10f)]
    public float flashFrequency = 3f;
    
    [Header("动画曲线")]
    [Tooltip("缩放动画曲线")]
    public AnimationCurve scaleCurve = AnimationCurve.EaseInOut(0f, 0.5f, 1f, 1.2f);
    
    [Tooltip("透明度动画曲线")]
    public AnimationCurve alphaCurve = AnimationCurve.EaseInOut(0f, 0f, 0.3f, 1f);
    
    [Header("音效设置")]
    [Tooltip("警示音效")]
    public AudioClip warningSound;
    
    [Tooltip("警示音效音量")]
    [Range(0f, 1f)]
    public float soundVolume = 0.7f;
    
    [Tooltip("是否启用3D音效")]
    public bool use3DSound = true;
    
    [Header("粒子效果")]
    [Tooltip("是否启用粒子效果")]
    public bool enableParticles = true;
    
    [Tooltip("粒子数量")]
    [Range(5, 50)]
    public int particleCount = 15;
    
    [Tooltip("粒子生命周期")]
    [Range(0.1f, 1f)]
    public float particleLifetime = 0.3f;
    
    [Tooltip("粒子速度")]
    [Range(1f, 10f)]
    public float particleSpeed = 2f;
    
    [Tooltip("粒子大小")]
    [Range(0.05f, 0.5f)]
    public float particleSize = 0.1f;
    
    [Header("房间类型特定设置")]
    [Tooltip("不同房间类型的警示配置")]
    public RoomTypeWarningSettings[] roomTypeSettings;
    
    [System.Serializable]
    public class RoomTypeWarningSettings
    {
        [Tooltip("房间类型")]
        public RoomEnemyController.RoomType roomType;
        
        [Tooltip("该房间类型的警示颜色")]
        public Color roomWarningColor = Color.red;
        
        [Tooltip("该房间类型的警示持续时间")]
        [Range(0.1f, 2f)]
        public float roomWarningDuration = 0.5f;
        
        [Tooltip("该房间类型的特殊音效")]
        public AudioClip roomWarningSound;
        
        [Tooltip("是否为该房间类型启用额外特效")]
        public bool enableExtraEffects = false;
    }
    
    /// <summary>
    /// 获取指定房间类型的警示设置
    /// </summary>
    public RoomTypeWarningSettings GetRoomTypeSettings(RoomEnemyController.RoomType roomType)
    {
        if (roomTypeSettings != null)
        {
            foreach (var setting in roomTypeSettings)
            {
                if (setting.roomType == roomType)
                {
                    return setting;
                }
            }
        }
        return null;
    }
    
    /// <summary>
    /// 应用配置到警示系统
    /// </summary>
    public void ApplyToWarningSystem()
    {
        if (EnemySpawnWarningSystem.Instance != null)
        {
            EnemySpawnWarningSystem.Instance.SetWarningDuration(warningDuration);
            EnemySpawnWarningSystem.Instance.SetWarningColor(warningColor);
            
            if (customWarningPrefab != null)
            {
                EnemySpawnWarningSystem.Instance.SetWarningEffectPrefab(customWarningPrefab);
            }
        }
    }
    
    /// <summary>
    /// 创建默认配置
    /// </summary>
    public static EnemySpawnWarningConfig CreateDefaultConfig()
    {
        EnemySpawnWarningConfig config = CreateInstance<EnemySpawnWarningConfig>();
        
        // 设置默认值
        config.warningDuration = 0.5f;
        config.warningColor = Color.red;
        config.minScale = 0.5f;
        config.maxScale = 1.2f;
        config.enableFlashing = true;
        config.flashFrequency = 3f;
        config.soundVolume = 0.7f;
        config.use3DSound = true;
        config.enableParticles = true;
        config.particleCount = 15;
        config.particleLifetime = 0.3f;
        config.particleSpeed = 2f;
        config.particleSize = 0.1f;
        
        // 设置动画曲线
        config.scaleCurve = AnimationCurve.EaseInOut(0f, 0.5f, 1f, 1.2f);
        config.alphaCurve = AnimationCurve.EaseInOut(0f, 0f, 0.3f, 1f);
        
        // 设置房间类型特定配置
        config.roomTypeSettings = new RoomTypeWarningSettings[]
        {
            new RoomTypeWarningSettings
            {
                roomType = RoomEnemyController.RoomType.Normal,
                roomWarningColor = Color.yellow,
                roomWarningDuration = 0.5f,
                enableExtraEffects = false
            },
            new RoomTypeWarningSettings
            {
                roomType = RoomEnemyController.RoomType.Elite,
                roomWarningColor = new Color(1f, 0.5f, 0f), // 橙色
                roomWarningDuration = 0.7f,
                enableExtraEffects = true
            },
            new RoomTypeWarningSettings
            {
                roomType = RoomEnemyController.RoomType.Boss,
                roomWarningColor = Color.red,
                roomWarningDuration = 1f,
                enableExtraEffects = true
            }
        };
        
        Debug.Log("创建了默认敌人生成警示配置");
        return config;
    }
    
    [Header("调试设置")]
    [Tooltip("是否显示调试信息")]
    public bool showDebugInfo = false;
    
    [Tooltip("是否在Scene视图中预览警示范围")]
    public bool previewInScene = true;
    
    private void OnValidate()
    {
        // 确保最小尺寸不超过最大尺寸
        if (minScale > maxScale)
        {
            minScale = maxScale;
        }
        
        // 确保持续时间合理
        if (warningDuration <= 0)
        {
            warningDuration = 0.1f;
        }
    }
} 