using UnityEngine;
using System.Collections.Generic;

/// <summary>
/// 子弹预制体管理器 - 动态创建和管理子弹预制体
/// </summary>
public class BulletPrefabManager : MonoBehaviour
{
    public static BulletPrefabManager Instance { get; private set; }
    
    [Header("子弹预制体缓存")]
    private Dictionary<string, GameObject> bulletPrefabs = new Dictionary<string, GameObject>();
    
    [Header("子弹设置")]
    public Material defaultBulletMaterial;
    public Color[] weaponTypeColors = {
        Color.yellow,                           // Pistol
        Color.red,                              // Rifle  
        new Color(1f, 0.5f, 0f),               // Shotgun - Orange
        Color.blue,                             // Sniper
        Color.green,                            // Special
        new Color(0.5f, 0f, 1f)                // Heavy - Purple
    };
    
    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
            Debug.Log("BulletPrefabManager 初始化");
        }
        else
        {
            Destroy(gameObject);
        }
    }
    
    /// <summary>
    /// 获取或创建子弹预制体
    /// </summary>
    public GameObject GetBulletPrefab(WeaponType weaponType, string weaponID)
    {
        // 检查缓存
        if (bulletPrefabs.ContainsKey(weaponID))
        {
            return bulletPrefabs[weaponID];
        }
        
        // 创建新的子弹预制体
        GameObject bulletPrefab = CreateBulletPrefab(weaponType, weaponID);
        bulletPrefabs[weaponID] = bulletPrefab;
        
        return bulletPrefab;
    }
    
    /// <summary>
    /// 创建子弹预制体
    /// </summary>
    private GameObject CreateBulletPrefab(WeaponType weaponType, string weaponID)
    {
        // 创建基础对象
        GameObject bullet = new GameObject($"Bullet_{weaponID}");
        
        // 添加视觉组件
        SpriteRenderer spriteRenderer = bullet.AddComponent<SpriteRenderer>();
        spriteRenderer.sprite = CreateBulletSprite(weaponType);
        spriteRenderer.color = GetWeaponTypeColor(weaponType);
        spriteRenderer.sortingOrder = 10; // 确保子弹在其他对象上方
        
        if (defaultBulletMaterial != null)
        {
            spriteRenderer.material = defaultBulletMaterial;
        }
        
        // 添加物理组件
        Rigidbody2D rb = bullet.AddComponent<Rigidbody2D>();
        rb.gravityScale = 0f; // 子弹不受重力影响
        rb.linearDamping = 0f;
        rb.angularDamping = 0f;
        
        // 添加碰撞体
        CircleCollider2D collider = bullet.AddComponent<CircleCollider2D>();
        collider.radius = 0.1f;
        collider.isTrigger = true; // 使用触发器检测碰撞
        
        // 添加子弹脚本
        Bullet bulletScript = bullet.AddComponent<Bullet>();
        
        // 根据武器类型设置默认属性
        SetupBulletByWeaponType(bulletScript, weaponType);
        
        // 添加轨迹效果（可选）
        if (weaponType == WeaponType.Special)
        {
            AddTrailEffect(bullet);
        }
        
        Debug.Log($"创建了 {weaponType} 类型的子弹预制体: {weaponID}");
        
        return bullet;
    }
    
    /// <summary>
    /// 创建子弹精灵
    /// </summary>
    private Sprite CreateBulletSprite(WeaponType weaponType)
    {
        // 根据武器类型创建不同大小的子弹
        Vector2Int size = GetBulletSize(weaponType);
        
        Texture2D texture = new Texture2D(size.x, size.y);
        Color[] pixels = new Color[size.x * size.y];
        
        // 创建一个圆形子弹
        Vector2 center = new Vector2(size.x / 2f, size.y / 2f);
        float radius = Mathf.Min(size.x, size.y) / 2f - 1f;
        
        for (int y = 0; y < size.y; y++)
        {
            for (int x = 0; x < size.x; x++)
            {
                Vector2 pixelPos = new Vector2(x, y);
                float distance = Vector2.Distance(pixelPos, center);
                
                if (distance <= radius)
                {
                    // 内部像素
                    float alpha = 1f - (distance / radius) * 0.3f; // 中心更亮
                    pixels[y * size.x + x] = new Color(1f, 1f, 1f, alpha);
                }
                else
                {
                    // 外部透明
                    pixels[y * size.x + x] = Color.clear;
                }
            }
        }
        
        texture.SetPixels(pixels);
        texture.Apply();
        
        return Sprite.Create(texture, new Rect(0, 0, size.x, size.y), Vector2.one * 0.5f);
    }
    
    /// <summary>
    /// 获取武器类型的子弹大小
    /// </summary>
    private Vector2Int GetBulletSize(WeaponType weaponType)
    {
        switch (weaponType)
        {
            case WeaponType.Pistol:
                return new Vector2Int(8, 8);
            case WeaponType.Rifle:
                return new Vector2Int(6, 12);
            case WeaponType.Shotgun:
                return new Vector2Int(6, 6);
            case WeaponType.Sniper:
                return new Vector2Int(4, 16);
            case WeaponType.Special:
                return new Vector2Int(10, 10);
            case WeaponType.Heavy:
                return new Vector2Int(12, 12);
            default:
                return new Vector2Int(8, 8);
        }
    }
    
    /// <summary>
    /// 获取武器类型的颜色
    /// </summary>
    private Color GetWeaponTypeColor(WeaponType weaponType)
    {
        int index = (int)weaponType;
        if (index >= 0 && index < weaponTypeColors.Length)
        {
            return weaponTypeColors[index];
        }
        return Color.white;
    }

    /// <summary>
    /// 根据武器类型设置子弹的属性
    /// </summary>
    /// <param name="bulletScript">要配置的子弹脚本实例</param>
    /// <param name="weaponType">决定子弹属性的武器类型</param>
    private void SetupBulletByWeaponType(Bullet bulletScript, WeaponType weaponType)
    {
        switch (weaponType)
        {
            case WeaponType.Pistol:
                bulletScript.speed = 12f;
                bulletScript.damage = 25f;
                bulletScript.lifetime = 3f;
                break;
            case WeaponType.Rifle:
                bulletScript.speed = 15f;
                bulletScript.damage = 35f;
                bulletScript.lifetime = 4f;
                break;
            case WeaponType.Shotgun:
                bulletScript.speed = 10f;
                bulletScript.damage = 20f;
                bulletScript.lifetime = 2f;
                break;
            case WeaponType.Sniper:
                bulletScript.speed = 25f;
                bulletScript.damage = 100f;
                bulletScript.lifetime = 6f;
                bulletScript.canPenetrate = true;
                bulletScript.maxPenetrations = 1;
                break;
            case WeaponType.Special:
                bulletScript.speed = 20f;
                bulletScript.damage = 30f;
                bulletScript.lifetime = 4f;
                bulletScript.canPenetrate = true;
                bulletScript.maxPenetrations = 2;
                break;
            case WeaponType.Heavy:
                bulletScript.speed = 18f;
                bulletScript.damage = 60f;
                bulletScript.lifetime = 5f;
                bulletScript.canPenetrate = true;
                bulletScript.maxPenetrations = 5;
                break;
        }
    }
    
    /// <summary>
    /// 添加轨迹效果
    /// </summary>
    private void AddTrailEffect(GameObject bullet)
    {
        TrailRenderer trail = bullet.AddComponent<TrailRenderer>();
        trail.time = 0.3f;
        trail.startWidth = 0.1f;
        trail.endWidth = 0.01f;
        trail.material = new Material(Shader.Find("Sprites/Default"));
        
        // 设置轨迹颜色渐变
        Gradient gradient = new Gradient();
        gradient.SetKeys(
            new GradientColorKey[] { new GradientColorKey(Color.cyan, 0.0f), new GradientColorKey(Color.cyan, 1.0f) },
            new GradientAlphaKey[] { new GradientAlphaKey(1.0f, 0.0f), new GradientAlphaKey(0.0f, 1.0f) }
        );
        trail.colorGradient = gradient;
    }
    
    /// <summary>
    /// 清理缓存
    /// </summary>
    public void ClearCache()
    {
        foreach (var prefab in bulletPrefabs.Values)
        {
            if (prefab != null)
            {
                Destroy(prefab);
            }
        }
        bulletPrefabs.Clear();
        Debug.Log("子弹预制体缓存已清理");
    }
    
    /// <summary>
    /// 获取缓存状态信息
    /// </summary>
    public string GetCacheInfo()
    {
        return $"子弹预制体缓存: {bulletPrefabs.Count} 个";
    }
} 