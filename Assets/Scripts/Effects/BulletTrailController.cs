using UnityEngine;

[System.Serializable]
public class TrailSettings
{
    [Header("拖尾基础设置")]
    public float time = 0.3f;
    public float startWidth = 0.1f;
    public float endWidth = 0.01f;
    public float minVertexDistance = 0.1f;
    
    [Header("颜色设置")]
    public Color startColor = Color.white;
    public Color endColor = Color.white;
    [Range(0f, 1f)]
    public float startAlpha = 1f;
    [Range(0f, 1f)]
    public float endAlpha = 0f;
    
    [Header("材质设置")]
    public Material trailMaterial;
}

public enum BulletType
{
    Normal,    // 普通子弹
    Sniper,    // 狙击子弹
    MachineGun // 机枪子弹
}

public class BulletTrailController : MonoBehaviour
{
    [Header("子弹类型")]
    public BulletType bulletType = BulletType.Normal;
    
    [Header("拖尾预设")]
    public TrailSettings normalBulletTrail;
    public TrailSettings sniperBulletTrail;
    public TrailSettings machineGunBulletTrail;
    
    private TrailRenderer trailRenderer;
    
    void Start()
    {
        // 获取或添加TrailRenderer组件
        trailRenderer = GetComponent<TrailRenderer>();
        if (trailRenderer == null)
        {
            trailRenderer = gameObject.AddComponent<TrailRenderer>();
        }
        
        // 初始化拖尾预设
        InitializeTrailPresets();
        
        // 应用当前选择的拖尾类型
        ApplyTrailSettings();
    }
    
    void InitializeTrailPresets()
    {
        // 普通子弹设置 - 短白色拖尾
        normalBulletTrail = new TrailSettings
        {
            time = 0.2f,
            startWidth = 0.08f,
            endWidth = 0.01f,
            minVertexDistance = 0.05f,
            startColor = new Color(1f, 1f, 1f, 1f), // 白色
            endColor = new Color(0.8f, 0.8f, 1f, 1f), // 淡白色
            startAlpha = 1f,
            endAlpha = 0f
        };
        
        // 狙击子弹设置 - 长淡蓝色拖尾
        sniperBulletTrail = new TrailSettings
        {
            time = 0.6f,
            startWidth = 0.12f,
            endWidth = 0.005f,
            minVertexDistance = 0.08f,
            startColor = new Color(0.5f, 0.8f, 1f, 1f), // 淡蓝色
            endColor = new Color(0.2f, 0.4f, 0.8f, 1f), // 深蓝色
            startAlpha = 1f,
            endAlpha = 0f
        };
        
        // 机枪子弹设置 - 黄色拖尾
        machineGunBulletTrail = new TrailSettings
        {
            time = 0.25f,
            startWidth = 0.06f,
            endWidth = 0.015f,
            minVertexDistance = 0.04f,
            startColor = new Color(1f, 1f, 0.3f, 1f), // 亮黄色
            endColor = new Color(1f, 0.6f, 0f, 1f), // 橙黄色
            startAlpha = 1f,
            endAlpha = 0f
        };
    }
    
    public void SetBulletType(BulletType newType)
    {
        bulletType = newType;
        ApplyTrailSettings();
    }
    
    void ApplyTrailSettings()
    {
        TrailSettings settings = GetCurrentTrailSettings();
        
        // 应用基础设置
        trailRenderer.time = settings.time;
        trailRenderer.startWidth = settings.startWidth;
        trailRenderer.endWidth = settings.endWidth;
        trailRenderer.minVertexDistance = settings.minVertexDistance;
        
        // 创建颜色渐变
        Gradient gradient = new Gradient();
        gradient.SetKeys(
            new GradientColorKey[] {
                new GradientColorKey(settings.startColor, 0.0f),
                new GradientColorKey(settings.endColor, 1.0f)
            },
            new GradientAlphaKey[] {
                new GradientAlphaKey(settings.startAlpha, 0.0f),
                new GradientAlphaKey(settings.endAlpha, 1.0f)
            }
        );
        trailRenderer.colorGradient = gradient;
        
        // 应用材质（如果有的话）
        if (settings.trailMaterial != null)
        {
            trailRenderer.material = settings.trailMaterial;
        }
        else
        {
            // 如果没有指定材质，创建默认的自发光材质
            CreateDefaultEmissiveMaterial();
        }
        
        // 设置渲染属性
        trailRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        trailRenderer.receiveShadows = false;
        trailRenderer.sortingOrder = 10; // 确保拖尾在前面渲染
    }
    
    TrailSettings GetCurrentTrailSettings()
    {
        switch (bulletType)
        {
            case BulletType.Normal:
                return normalBulletTrail;
            case BulletType.Sniper:
                return sniperBulletTrail;
            case BulletType.MachineGun:
                return machineGunBulletTrail;
            default:
                return normalBulletTrail;
        }
    }
    
    void CreateDefaultEmissiveMaterial()
    {
        // 创建自发光材质
        Material emissiveMaterial = new Material(Shader.Find("Sprites/Default"));
        
        // 根据子弹类型设置发光颜色
        Color emissiveColor = Color.white;
        switch (bulletType)
        {
            case BulletType.Normal:
                emissiveColor = Color.white;
                break;
            case BulletType.Sniper:
                emissiveColor = new Color(0.5f, 0.8f, 1f);
                break;
            case BulletType.MachineGun:
                emissiveColor = Color.yellow;
                break;
        }
        
        emissiveMaterial.color = emissiveColor;
        trailRenderer.material = emissiveMaterial;
    }
    
    // 公共方法用于控制拖尾
    public void EnableTrail()
    {
        if (trailRenderer != null)
            trailRenderer.enabled = true;
    }
    
    public void DisableTrail()
    {
        if (trailRenderer != null)
            trailRenderer.enabled = false;
    }
    
    public void ClearTrail()
    {
        if (trailRenderer != null)
            trailRenderer.Clear();
    }
    
    // 在编辑器中实时预览效果
    void OnValidate()
    {
        if (Application.isPlaying && trailRenderer != null)
        {
            ApplyTrailSettings();
        }
    }
    
    // 子弹销毁时清理拖尾
    void OnDestroy()
    {
        ClearTrail();
    }
} 