using UnityEngine;
using Photon.Pun;

/// <summary>
/// 敌人弹射物组件 
/// 处理弹射物的移动、碰撞和伤害
/// </summary>
[RequireComponent(typeof(PhotonView))]
public class EnemyProjectile : MonoBehaviour
{
    [Header("弹射物设置")]
    public float speed = 10f;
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
    }
    
    /// <summary>
    /// 初始化弹射物（本地调用）
    /// </summary>
    public void Initialize(Vector2 moveDirection, float projectileDamage, int shooterID, LayerMask playerLayer)
    {
        direction = moveDirection.normalized;
        damage = projectileDamage;
        shooterViewID = shooterID;
        targetLayer = playerLayer;
        initialized = true;
        
        // 设置刚体运动属性，降低穿透丢碰概率
        if (rb != null)
        {
            rb.velocity = direction * speed;
            rb.gravityScale = 0f;
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        }
        
        // 设置弹射物旋转朝向移动方向
        float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
        transform.rotation = Quaternion.Euler(0f, 0f, angle);
        
        // 生命周期计时由拥有者统一管理
        if (pv == null || pv.IsMine)
        {
            StartCoroutine(DestroyAfterLifetime());
        }
    }
    
    [PunRPC]
    public void RPC_Init(float dirX, float dirY, float projectileDamage, int shooterID, int playerLayerMask)
    {
        Initialize(new Vector2(dirX, dirY), projectileDamage, shooterID, (LayerMask)playerLayerMask);
    }
    
    private System.Collections.IEnumerator DestroyAfterLifetime()
    {
        float elapsed = 0f;
        while (elapsed < lifetime)
        {
            elapsed += Time.deltaTime;
            yield return null;
        }
        if (pv == null || pv.IsMine)
        {
            TryNetworkDestroy();
        }
    }
    
    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!initialized || (pv != null && !pv.IsMine)) return;
        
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
                PhotonView playerView = player.GetComponent<PhotonView>();
                if (playerView != null)
                {
                    PhotonView shooterView = PhotonView.Find(shooterViewID);
                    if (shooterView != null)
                    {
                        shooterView.RPC("DealDamageRPC", RpcTarget.All, playerView.ViewID, damage);
                    }
                }
                
                CreateHitEffect();
                TryNetworkDestroy();
                return;
            }
        }
        
        // 碰撞到墙壁或障碍物
        if (other.CompareTag("Wall") || other.CompareTag("Obstacle"))
        {
            CreateHitEffect();
            TryNetworkDestroy();
        }
    }
    
    private void TryNetworkDestroy()
    {
        if (pv != null && pv.IsMine && PhotonNetwork.IsConnected)
        {
            PhotonNetwork.Destroy(gameObject);
        }
        else
        {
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
        
        StartCoroutine(FadeOutEffect(hitEffect, effectRenderer));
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
    
    private System.Collections.IEnumerator FadeOutEffect(GameObject effect, SpriteRenderer renderer)
    {
        float fadeTime = 0.5f;
        float elapsed = 0f;
        Color originalColor = renderer.color;
        
        while (elapsed < fadeTime)
        {
            elapsed += Time.deltaTime;
            float alpha = Mathf.Lerp(originalColor.a, 0f, elapsed / fadeTime);
            renderer.color = new Color(originalColor.r, originalColor.g, originalColor.b, alpha);
            yield return null;
        }
        
        Destroy(effect);
    }
} 