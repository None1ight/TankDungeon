using System.Collections;
using UnityEngine;
using Photon.Pun;

/// <summary>
/// 敌人生成警示特效系统
/// 在敌人生成前显示警示特效，提醒玩家即将有敌人在该位置生成
/// </summary>
public class EnemySpawnWarningSystem : MonoBehaviourPun
{
    [Header("警示特效配置")]
    [Tooltip("警示特效预制体")]
    public GameObject warningEffectPrefab;
    
    [Tooltip("警示持续时间（秒）")]
    public float warningDuration = 0.5f;
    
    [Tooltip("警示特效缩放动画")]
    public AnimationCurve warningScaleCurve = AnimationCurve.EaseInOut(0f, 0.5f, 1f, 1.2f);
    
    [Tooltip("警示特效透明度动画")]
    public AnimationCurve warningAlphaCurve = AnimationCurve.EaseInOut(0f, 0f, 0.3f, 1f);
    
    [Header("音效配置")]
    [Tooltip("警示音效")]
    public AudioClip warningSound;
    
    [Tooltip("警示音效音量")]
    [Range(0f, 1f)]
    public float warningSoundVolume = 0.7f;
    
    [Header("视觉效果")]
    [Tooltip("警示圈颜色")]
    public Color warningColor = Color.red;
    
    [Tooltip("是否启用闪烁效果")]
    public bool enableFlashing = true;
    
    [Tooltip("闪烁频率")]
    public float flashFrequency = 3f;
    
    private static EnemySpawnWarningSystem _instance;
    public static EnemySpawnWarningSystem Instance
    {
        get
        {
            if (_instance == null)
            {
                _instance = FindObjectOfType<EnemySpawnWarningSystem>();
                if (_instance == null)
                {
                    GameObject warningSystemObj = new GameObject("EnemySpawnWarningSystem");
                    _instance = warningSystemObj.AddComponent<EnemySpawnWarningSystem>();
                    DontDestroyOnLoad(warningSystemObj);
                }
            }
            return _instance;
        }
    }
    
    private void Awake()
    {
        if (_instance == null)
        {
            _instance = this;
            DontDestroyOnLoad(gameObject);
            InitializeDefaultEffect();
        }
        else if (_instance != this)
        {
            Destroy(gameObject);
        }
    }
    
    /// <summary>
    /// 初始化默认警示特效
    /// </summary>
    private void InitializeDefaultEffect()
    {
        if (warningEffectPrefab == null)
        {
            warningEffectPrefab = CreateDefaultWarningEffect();
        }
    }
    
    /// <summary>
    /// 创建默认的警示特效预制体
    /// </summary>
    private GameObject CreateDefaultWarningEffect()
    {
        GameObject warningEffect = new GameObject("DefaultWarningEffect");
        
        // 添加SpriteRenderer组件
        SpriteRenderer spriteRenderer = warningEffect.AddComponent<SpriteRenderer>();
        
        // 创建一个简单的圆形纹理
        Texture2D circleTexture = CreateCircleTexture(128, warningColor);
        Sprite circleSprite = Sprite.Create(
            circleTexture, 
            new Rect(0, 0, circleTexture.width, circleTexture.height), 
            new Vector2(0.5f, 0.5f)
        );
        
        spriteRenderer.sprite = circleSprite;
        spriteRenderer.sortingOrder = 10; // 确保在其他对象之上
        
        // 设置初始透明度
        Color color = spriteRenderer.color;
        color.a = 0f;
        spriteRenderer.color = color;
        
        // 添加粒子系统（可选）
        ParticleSystem particles = warningEffect.AddComponent<ParticleSystem>();
        ConfigureWarningParticles(particles);
        
        return warningEffect;
    }
    
    /// <summary>
    /// 创建圆形纹理
    /// </summary>
    private Texture2D CreateCircleTexture(int size, Color color)
    {
        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        Vector2 center = new Vector2(size / 2f, size / 2f);
        float radius = size / 2f - 2f; // 稍小一点，留出边距
        
        for (int x = 0; x < size; x++)
        {
            for (int y = 0; y < size; y++)
            {
                Vector2 pos = new Vector2(x, y);
                float distance = Vector2.Distance(pos, center);
                
                if (distance <= radius)
                {
                    // 根据距离创建渐变效果
                    float alpha = Mathf.Lerp(0.8f, 0.2f, distance / radius);
                    Color pixelColor = color;
                    pixelColor.a = alpha;
                    texture.SetPixel(x, y, pixelColor);
                }
                else
                {
                    texture.SetPixel(x, y, Color.clear);
                }
            }
        }
        
        texture.Apply();
        return texture;
    }
    
    /// <summary>
    /// 配置警示粒子效果
    /// </summary>
    private void ConfigureWarningParticles(ParticleSystem particles)
    {
        var main = particles.main;
        main.startLifetime = 0.3f;
        main.startSpeed = 2f;
        main.startSize = 0.1f;
        main.startColor = warningColor;
        main.maxParticles = 20;
        
        var emission = particles.emission;
        emission.rateOverTime = 0;
        emission.SetBursts(new ParticleSystem.Burst[]
        {
            new ParticleSystem.Burst(0.0f, 15)
        });
        
        var shape = particles.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 1f;
        
        var velocityOverLifetime = particles.velocityOverLifetime;
        velocityOverLifetime.enabled = true;
        velocityOverLifetime.radial = new ParticleSystem.MinMaxCurve(3f);
        
        var colorOverLifetime = particles.colorOverLifetime;
        colorOverLifetime.enabled = true;
        Gradient gradient = new Gradient();
        gradient.SetKeys(
            new GradientColorKey[] { new GradientColorKey(warningColor, 0.0f), new GradientColorKey(warningColor, 1.0f) },
            new GradientAlphaKey[] { new GradientAlphaKey(1.0f, 0.0f), new GradientAlphaKey(0.0f, 1.0f) }
        );
        colorOverLifetime.color = gradient;
    }
    
    /// <summary>
    /// 显示敌人生成警示特效
    /// </summary>
    /// <param name="spawnPosition">生成位置</param>
    /// <param name="callback">警示结束后的回调</param>
    public void ShowSpawnWarning(Vector3 spawnPosition, System.Action callback = null)
    {
        // 简化逻辑：直接显示警示特效，无需网络同步
        // 因为敌人生成本身已经有网络同步，警示特效只是本地视觉效果
        StartCoroutine(ShowWarningCoroutine(spawnPosition, callback));
    }
    
    /// <summary>
    /// 显示警示特效的协程
    /// </summary>
    private IEnumerator ShowWarningCoroutine(Vector3 spawnPosition, System.Action callback)
    {
        // 实例化警示特效
        GameObject warningInstance = Instantiate(warningEffectPrefab, spawnPosition, Quaternion.identity);
        
        // TODO: 播放警示音效
        
        
        // 获取组件
        SpriteRenderer spriteRenderer = warningInstance.GetComponent<SpriteRenderer>();
        ParticleSystem particles = warningInstance.GetComponent<ParticleSystem>();
        
        // 设置初始状态
        if (spriteRenderer != null)
        {
            Color initialColor = warningColor;
            initialColor.a = 0f;
            spriteRenderer.color = initialColor;
        }
        
        // 播放粒子效果
        if (particles != null)
        {
            particles.Play();
        }
        
        // 执行警示动画
        float elapsedTime = 0f;
        
        while (elapsedTime < warningDuration)
        {
            float normalizedTime = elapsedTime / warningDuration;
            
            if (spriteRenderer != null)
            {
                // 缩放动画
                float scale = warningScaleCurve.Evaluate(normalizedTime);
                warningInstance.transform.localScale = Vector3.one * scale;
                
                // 透明度动画
                float alpha = warningAlphaCurve.Evaluate(normalizedTime);
                
                // 闪烁效果
                if (enableFlashing)
                {
                    float flashValue = Mathf.Sin(normalizedTime * flashFrequency * 2f * Mathf.PI) * 0.5f + 0.5f;
                    alpha *= flashValue;
                }
                
                Color color = warningColor;
                color.a = alpha;
                spriteRenderer.color = color;
            }
            
            elapsedTime += Time.deltaTime;
            yield return null;
        }
        
        // 清理
        if (warningInstance != null)
        {
            Destroy(warningInstance);
        }
        
        // 执行回调
        callback?.Invoke();
        
        Debug.Log($"敌人生成警示特效完成，位置: {spawnPosition}");
    }
    
    
    /// <summary>
    /// 网络同步显示敌人生成警示特效
    /// </summary>
    /// <param name="spawnPosition">生成位置</param>
    /// <param name="callback">警示结束后的回调</param>
    public void ShowSpawnWarningNetworked(Vector3 spawnPosition, System.Action callback = null)
    {
        if (PhotonNetwork.IsMasterClient)
        {
            // 主机发送RPC到所有客户端
            photonView.RPC("ShowSpawnWarningRPC", RpcTarget.All, spawnPosition.x, spawnPosition.y, spawnPosition.z);
        }
        
        // 本地回调处理
        if (callback != null)
        {
            StartCoroutine(DelayedCallback(callback));
        }
    }

    [PunRPC]
    void ShowSpawnWarningRPC(float x, float y, float z)
    {
        Vector3 spawnPosition = new Vector3(x, y, z);
        ShowSpawnWarning(spawnPosition);
    }

    private IEnumerator DelayedCallback(System.Action callback)
    {
        yield return new WaitForSeconds(warningDuration);
        callback?.Invoke();
    }
    
    /// <summary>
    /// 设置警示特效预制体
    /// </summary>
    public void SetWarningEffectPrefab(GameObject prefab)
    {
        warningEffectPrefab = prefab;
    }
    
    /// <summary>
    /// 设置警示持续时间
    /// </summary>
    public void SetWarningDuration(float duration)
    {
        warningDuration = duration;
    }
    
    /// <summary>
    /// 设置警示颜色
    /// </summary>
    public void SetWarningColor(Color color)
    {
        warningColor = color;
    }
} 