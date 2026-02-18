using UnityEngine;
using Photon.Pun;

/// <summary>
/// 敌人弹射物组件 
/// 处理弹射物的移动、碰撞和伤害
/// </summary>
[RequireComponent(typeof(PhotonView))]
[RequireComponent(typeof(Rigidbody2D))]
[RequireComponent(typeof(Collider2D))]
public class EnemyProjectile : MonoBehaviour
{
    [Header("弹射物设置")]
    public float speed = 5f;  // 降低默认速度从10f到5f
    public float lifetime = 5f;
    
    private Vector2 direction;
    private float damage;
    private int shooterViewID;
    private LayerMask targetLayer;
    private Rigidbody2D rb;
    private PhotonView pv;
    
    private bool initialized = false;
    
    private void Awake()
    {
        pv = GetComponent<PhotonView>();
        rb = GetComponent<Rigidbody2D>();
        if (rb == null)
        {
            rb = gameObject.AddComponent<Rigidbody2D>();
        }
        // 配置刚体为2D触发碰撞的合理设置
        rb.gravityScale = 0f;
        rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        rb.interpolation = RigidbodyInterpolation2D.Interpolate;

        // 确保存在一个触发器碰撞器
        var col = GetComponent<Collider2D>();
        if (col == null)
        {
            col = gameObject.AddComponent<CircleCollider2D>();
        }
        col.isTrigger = true;
        // 如果是CircleCollider2D且半径过小，给个默认半径
        if (col is CircleCollider2D circle && circle.radius <= 0.001f)
        {
            circle.radius = 0.15f;
        }
    }
    
    /// <summary>
    /// 初始化弹射物（本地调用）
    /// </summary>
    public void Initialize(Vector2 moveDirection, float projectileDamage, int shooterID, LayerMask playerLayer, float customSpeed = -1f)
    {
        direction = moveDirection.normalized;
        damage = projectileDamage;
        shooterViewID = shooterID;
        targetLayer = playerLayer;
        initialized = true;
        
        // 使用自定义速度，如果未指定则使用默认值
        float finalSpeed = customSpeed > 0 ? customSpeed : speed;
        
        // 设置刚体运动属性，降低穿透丢碰概率
        if (rb != null)
        {
            rb.linearVelocity = direction * finalSpeed;
            rb.gravityScale = 0f;
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        }
        
        // 设置弹射物旋转朝向移动方向
        float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
        transform.rotation = Quaternion.Euler(0f, 0f, angle);
        
        // 生命周期计时：
        // - 对于网络实例，仅拥有者计时
        // - 对于非网络实例，本地计时
        bool shouldStartLifetime = (pv == null) || (pv != null && pv.IsMine);
        if (shouldStartLifetime)
        {
            Debug.Log($"[EnemyProjectile] 启动生命周期计时，ViewID: {pv?.ViewID}，速度: {finalSpeed}");
            StartCoroutine(DestroyAfterLifetime());
        }
        else
        {
            Debug.Log($"[EnemyProjectile] 非拥有者跳过生命周期计时，ViewID: {pv?.ViewID}");
        }
    }
    
    [PunRPC]
    public void RPC_Init(float dirX, float dirY, float projectileDamage, int shooterID, int playerLayerMask, float customSpeed = -1f)
    {
        Initialize(new Vector2(dirX, dirY), projectileDamage, shooterID, (LayerMask)playerLayerMask, customSpeed);
    }
    
    private System.Collections.IEnumerator DestroyAfterLifetime()
    {
        float elapsed = 0f;
        while (elapsed < lifetime)
        {
            elapsed += Time.deltaTime;
            yield return null;
        }
        
        Debug.Log($"[EnemyProjectile] 子弹生命周期结束，准备销毁");
        // 简化判断：拥有者或本地实例负责销毁
        bool shouldDestroy = (pv == null) || (pv != null && pv.IsMine);
        if (shouldDestroy)
        {
            TryNetworkDestroy();
        }
        else
        {
            Debug.Log($"[EnemyProjectile] 非拥有者跳过超时销毁，ViewID: {pv?.ViewID}");
        }
    }
    
    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!initialized) return;
        
        // 简化判断：只有拥有者处理碰撞，或者是本地非网络子弹
        bool shouldHandleCollision = (pv == null) || (pv != null && pv.IsMine);
        if (!shouldHandleCollision) 
        {
            Debug.Log($"[EnemyProjectile] 非拥有者跳过碰撞处理，ViewID: {pv?.ViewID}");
            return;
        }
        
        Debug.Log($"[EnemyProjectile] 检测到碰撞: {other.name}, Tag: {other.tag}, Layer: {other.gameObject.layer}");
        
        // 优先通过组件识别玩家（更健壮）
        PlayerController player = other.GetComponent<PlayerController>();
        bool isPlayerLayer = ((1 << other.gameObject.layer) & targetLayer) != 0;
        
        if (player != null || isPlayerLayer)
        {
            if (player == null)
            {
                // 尝试在父层次中查找PlayerController
                player = other.GetComponentInParent<PlayerController>();
            }
            
            if (player != null)
            {
                Debug.Log($"[EnemyProjectile] 命中玩家: {player.name}");
                PhotonView playerView = player.GetComponent<PhotonView>();
                if (playerView != null)
                {
                    PhotonView shooterView = PhotonView.Find(shooterViewID);
                    if (shooterView != null)
                    {
                        shooterView.RPC("DealDamageRPC", RpcTarget.All, playerView.ViewID, damage);
                        Debug.Log($"[EnemyProjectile] 发送伤害RPC: 玩家ViewID={playerView.ViewID}, 伤害={damage}");
                    }
                    else
                    {
                        Debug.LogWarning($"[EnemyProjectile] 找不到射击者，ViewID: {shooterViewID}");
                    }
                }
                
                CreateHitEffect();
                TryNetworkDestroy();
                return;
            }
        }
        
        // 碰撞到墙壁或障碍物 - 扩大检测范围
        if (other.CompareTag("Wall") || other.CompareTag("Obstacle") || 
            other.CompareTag("Untagged") && other.gameObject.layer == LayerMask.NameToLayer("Default"))
        {
            Debug.Log($"[EnemyProjectile] 命中墙壁/障碍物: {other.name}");
            CreateHitEffect();
            TryNetworkDestroy();
        }
        else
        {
            Debug.Log($"[EnemyProjectile] 未识别的碰撞对象: {other.name}, Tag: {other.tag}");
        }
    }
    
    private void TryNetworkDestroy()
    {
        Debug.Log($"[EnemyProjectile] 尝试销毁子弹，ViewID: {pv?.ViewID}, IsMine: {pv?.IsMine}, IsConnected: {PhotonNetwork.IsConnected}");
        
        // 简化判断逻辑
        if (pv != null && PhotonNetwork.IsConnected && pv.ViewID > 0)
        {
            // 网络实例，只有拥有者可以销毁
            if (pv.IsMine)
            {
                Debug.Log($"[EnemyProjectile] 网络销毁子弹，ViewID: {pv.ViewID}");
                PhotonNetwork.Destroy(gameObject);
            }
            else
            {
                Debug.LogWarning($"[EnemyProjectile] 非拥有者无法销毁网络子弹，ViewID: {pv.ViewID}");
            }
        }
        else
        {
            // 本地实例，直接销毁
            Debug.Log($"[EnemyProjectile] 本地销毁子弹");
            Destroy(gameObject);
        }
    }
    
    private void CreateHitEffect()
    {
        GameObject hitEffect = new GameObject("ProjectileHitEffect");
        hitEffect.transform.position = transform.position;
        
        SpriteRenderer effectRenderer = hitEffect.AddComponent<SpriteRenderer>();
        
        Texture2D explosionTexture = CreateExplosionTexture();
        Sprite explosionSprite = Sprite.Create(explosionTexture, new Rect(0, 0, explosionTexture.width, explosionTexture.height), Vector2.one * 0.5f);
        effectRenderer.sprite = explosionSprite;
        effectRenderer.color = new Color(1f, 0.5f, 0f, 0.8f);
        
        // 添加独立的效果管理组件，避免依赖即将销毁的子弹对象
        var effectManager = hitEffect.AddComponent<ProjectileHitEffectManager>();
        effectManager.Initialize(effectRenderer, 0.5f);
    }
    
    /// <summary>
    /// 调试方法：列出场景中所有可能的墙壁对象标签
    /// </summary>
    [ContextMenu("Debug Scene Wall Tags")]
    public void DebugSceneWallTags()
    {
        var allColliders = FindObjectsOfType<Collider2D>();
        Debug.Log($"[EnemyProjectile] 场景中发现 {allColliders.Length} 个碰撞体:");
        
        foreach (var col in allColliders)
        {
            if (!col.isTrigger && col.gameObject != gameObject) // 排除触发器和自身
            {
                Debug.Log($"  - {col.name}: Tag='{col.tag}', Layer={LayerMask.LayerToName(col.gameObject.layer)}({col.gameObject.layer})");
            }
        }
    }
    
    /// <summary>
    /// 调试方法：测试击中效果创建和销毁
    /// </summary>
    [ContextMenu("Test Hit Effect")]
    public void TestHitEffect()
    {
        Debug.Log("[EnemyProjectile] 测试击中效果创建...");
        CreateHitEffect();
    }
    
    private Texture2D CreateExplosionTexture()
    {
        int size = 32;
        Texture2D texture = new Texture2D(size, size);
        Color[] pixels = new Color[size * size];
        
        Vector2 center = Vector2.one * size * 0.5f;
        float radius = size * 0.4f;
        
        for (int x = 0; x < size; x++)
        {
            for (int y = 0; y < size; y++)
            {
                float distance = Vector2.Distance(new Vector2(x, y), center);
                if (distance <= radius)
                {
                    float alpha = 1f - (distance / radius);
                    float angle = Mathf.Atan2(y - center.y, x - center.x);
                    float starFactor = Mathf.Abs(Mathf.Sin(angle * 4)) * 0.5f + 0.5f;
                    alpha *= starFactor;
                    pixels[y * size + x] = new Color(1f, 0.8f, 0.2f, alpha);
                }
                else
                {
                    pixels[y * size + x] = Color.clear;
                }
            }
        }
        
        texture.SetPixels(pixels);
        texture.Apply();
        return texture;
    }
    

} 

/// <summary>
/// 独立的击中效果管理器，不依赖子弹对象的生命周期
/// </summary>
public class ProjectileHitEffectManager : MonoBehaviour
{
    public void Initialize(SpriteRenderer renderer, float fadeTime)
    {
        StartCoroutine(FadeOutEffect(renderer, fadeTime));
    }
    
    private System.Collections.IEnumerator FadeOutEffect(SpriteRenderer renderer, float fadeTime)
    {
        float elapsed = 0f;
        Color originalColor = renderer.color;
        
        while (elapsed < fadeTime && renderer != null)
        {
            elapsed += Time.deltaTime;
            float alpha = Mathf.Lerp(originalColor.a, 0f, elapsed / fadeTime);
            renderer.color = new Color(originalColor.r, originalColor.g, originalColor.b, alpha);
            yield return null;
        }
        
        // 销毁整个效果对象
        if (gameObject != null)
        {
            Destroy(gameObject);
        }
    }
} 