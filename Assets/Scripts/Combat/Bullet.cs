using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class Bullet : MonoBehaviour
{
    [Header("子弹设置")]
    public float speed = 10f;
    public float damage = 10f;
    public float lifetime = 3f;
    public int playerID = 0;
    
    [Header("视觉效果")]
    public GameObject hitEffect;
    public TrailRenderer trail;
    
    private Rigidbody2D rb;
    private Vector2 direction;
    
    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        
        // 添加轨迹效果
        if (trail == null)
        {
            trail = GetComponent<TrailRenderer>();
        }
    }
    
    public void Initialize(float bulletSpeed, float damageMultiplier, int shooterID)
    {
        speed = bulletSpeed;
        damage *= damageMultiplier;
        playerID = shooterID;
        
        // 设置子弹方向
        direction = transform.right;
        
        // 启动生命周期
        StartCoroutine(DestroyAfterLifetime());
    }
    
    private void Start()
    {
        // 设置子弹速度
        if (rb != null)
        {
            rb.velocity = direction * speed;
        }
    }
    
    private void OnTriggerEnter2D(Collider2D other)
    {
        // 检查是否击中敌人
        Enemy enemy = other.GetComponent<Enemy>();
        if (enemy != null)
        {
            enemy.TakeDamage(damage);
            CreateHitEffect();
            Destroy(gameObject);
            return;
        }
        
        // 检查是否击中其他玩家（在多人模式下）
        PlayerController player = other.GetComponent<PlayerController>();
        if (player != null && player.playerID != playerID)
        {
            player.TakeDamage(damage);
            CreateHitEffect();
            Destroy(gameObject);
            return;
        }
        
        // 检查是否击中墙壁
        if (other.CompareTag("Wall") || other.CompareTag("Obstacle"))
        {
            CreateHitEffect();
            Destroy(gameObject);
            return;
        }
    }
    
    private void CreateHitEffect()
    {
        if (hitEffect != null)
        {
            GameObject effect = Instantiate(hitEffect, transform.position, transform.rotation);
            Destroy(effect, 2f);
        }
        
        // 播放击中音效
        AudioManager.Instance?.PlaySound("Hit");
    }
    
    private IEnumerator DestroyAfterLifetime()
    {
        yield return new WaitForSeconds(lifetime);
        Destroy(gameObject);
    }
    
    private void OnDestroy()
    {
        // 清理轨迹
        if (trail != null)
        {
            trail.transform.SetParent(null);
            Destroy(trail.gameObject, trail.time);
        }
    }
} 