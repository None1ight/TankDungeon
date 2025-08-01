using UnityEngine;
using Photon.Pun;

/// <summary>
/// 敌人弹射物组件 
/// 处理弹射物的移动、碰撞和伤害
/// </summary>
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
    
    /// <summary>
    /// 初始化弹射物
    /// </summary>
    public void Initialize(Vector2 moveDirection, float projectileDamage, int shooterID, LayerMask playerLayer)
    {
        direction = moveDirection.normalized;
        damage = projectileDamage;
        shooterViewID = shooterID;
        targetLayer = playerLayer;
        
        // 获取刚体组件
        rb = GetComponent<Rigidbody2D>();
        
        // 设置弹射物移动
        if (rb != null)
        {
            rb.velocity = direction * speed;
        }
        
        // 设置弹射物旋转朝向移动方向
        float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
        transform.rotation = Quaternion.Euler(0f, 0f, angle);
        
        // 设置生命周期
        Destroy(gameObject, lifetime);
    }
    
    private void OnTriggerEnter2D(Collider2D other)
    {
        // 检查是否碰撞到目标层级的对象
        if (((1 << other.gameObject.layer) & targetLayer) != 0)
        {
            // 检查是否是玩家
            PlayerController player = other.GetComponent<PlayerController>();
            if (player != null)
            {
                // 获取玩家的PhotonView
                PhotonView playerView = other.GetComponent<PhotonView>();
                if (playerView != null)
                {
                    // 通过RPC对所有客户端同步伤害
                    PhotonView shooterView = PhotonView.Find(shooterViewID);
                    if (shooterView != null)
                    {
                        shooterView.RPC("DealDamageRPC", RpcTarget.All, playerView.ViewID, damage);
                    }
                }
                
                // 创建击中效果
                CreateHitEffect();
                
                // 销毁弹射物
                Destroy(gameObject);
            }
        }
        // 检查是否碰撞到墙壁或障碍物
        else if (other.CompareTag("Wall") || other.CompareTag("Obstacle"))
        {
            // 创建击中效果
            CreateHitEffect();
            
            // 销毁弹射物
            Destroy(gameObject);
        }
    }
    
    /// <summary>
    /// 创建击中效果
    /// </summary>
    private void CreateHitEffect()
    {
        // 创建简单的击中效果
        GameObject hitEffect = new GameObject("ProjectileHitEffect");
        hitEffect.transform.position = transform.position;
        
        SpriteRenderer effectRenderer = hitEffect.AddComponent<SpriteRenderer>();
        
        // 爆炸效果纹理
        Texture2D explosionTexture = CreateExplosionTexture();
        Sprite explosionSprite = Sprite.Create(explosionTexture, new Rect(0, 0, explosionTexture.width, explosionTexture.height), Vector2.one * 0.5f);
        effectRenderer.sprite = explosionSprite;
        effectRenderer.color = new Color(1f, 0.5f, 0f, 0.8f); // 橙色爆炸效果
        
        // 添加简单的淡出效果
        StartCoroutine(FadeOutEffect(hitEffect, effectRenderer));
    }
    
    /// <summary>
    /// 创建爆炸效果纹理
    /// </summary>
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
                    // 创建星形爆炸效果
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
    
    /// <summary>
    /// 淡出效果协程
    /// </summary>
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
        
        // 销毁效果对象
        Destroy(effect);
    }
} 