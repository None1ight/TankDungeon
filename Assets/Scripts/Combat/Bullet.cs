using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Photon.Pun;

public class Bullet : MonoBehaviourPun
{
    [Header("子弹属性")]
    public float speed = 10f;
    public float damage = 25f;
    public float lifetime = 5f;
    public bool destroyOnHit = true;

    [Header("视觉效果")]
    public GameObject hitEffect;
    public GameObject trailEffect;
    public LayerMask hitLayers = -1;

    private Rigidbody2D rb;
    private int ownerID = -1;
    private Vector2 direction;
    private float timeAlive = 0f;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        
        // 添加轨迹效果
        if (trailEffect != null)
        {
            Instantiate(trailEffect, transform);
        }
    }

    private void Start()
    {
        // 设置子弹运动
        if (rb != null && direction != Vector2.zero)
        {
            rb.velocity = direction * speed;
        }
    }

    private void Update()
    {
        // 生命周期管理
        timeAlive += Time.deltaTime;
        if (timeAlive >= lifetime)
        {
            DestroyBullet();
        }
    }

    /// <summary>
    /// 初始化子弹
    /// </summary>
    /// <param name="bulletSpeed">子弹速度</param>
    /// <param name="bulletDamage">子弹伤害</param>
    /// <param name="shooterID">射击者ID</param>
    public void Initialize(float bulletSpeed, float bulletDamage, int shooterID)
    {
        speed = bulletSpeed;
        damage = bulletDamage;
        ownerID = shooterID;
        
        // 设置方向为当前朝向
        direction = transform.right; // 假设子弹朝向右边
        
        if (rb != null)
        {
            rb.velocity = direction * speed;
        }

        Debug.Log($"子弹初始化 - 速度: {speed}, 伤害: {damage}, 射击者: {ownerID}");
    }

    /// <summary>
    /// 设置子弹方向
    /// </summary>
    /// <param name="newDirection">新方向</param>
    public void SetDirection(Vector2 newDirection)
    {
        direction = newDirection.normalized;
        
        // 更新子弹朝向
        float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
        transform.rotation = Quaternion.AngleAxis(angle, Vector3.forward);
        
        if (rb != null)
        {
            rb.velocity = direction * speed;
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        // 只有网络拥有者处理碰撞
        if (!photonView.IsMine) return;
        
        HandleCollision(other);
    }

    private void OnCollisionEnter2D(Collision2D collision)
    {
        // 只有网络拥有者处理碰撞
        if (!photonView.IsMine) return;
        
        HandleCollision(collision.collider);
    }

    private void HandleCollision(Collider2D other)
    {
        // 检查是否在碰撞层
        if (hitLayers != -1 && (hitLayers.value & (1 << other.gameObject.layer)) == 0) return;

        // 不能击中自己
        PlayerController player = other.GetComponent<PlayerController>();
        if (player != null && player.playerID == ownerID) return;

        // 处理不同类型的碰撞
        if (other.CompareTag("Player"))
        {
            HitPlayer(other);
        }
        else if (other.CompareTag("Enemy"))
        {
            HitEnemy(other);
        }
        else if (other.CompareTag("Wall") || other.CompareTag("Obstacle"))
        {
            HitWall(other);
        }
        else
        {
            // 默认碰撞处理
            HitDefault(other);
        }
    }

    private void HitPlayer(Collider2D playerCollider)
    {
        PlayerStats playerStats = playerCollider.GetComponent<PlayerStats>();
        if (playerStats != null)
        {
            // 通过RPC对玩家造成伤害
            playerStats.photonView.RPC("TakeDamage", RpcTarget.All, damage, ownerID);
            Debug.Log($"子弹击中玩家 {playerStats.GetComponent<PlayerController>().playerID}，造成 {damage} 伤害");
        }

        CreateHitEffect(playerCollider.transform.position);
        
        if (destroyOnHit)
        {
            DestroyBullet();
        }
    }

    private void HitEnemy(Collider2D enemyCollider)
    {
        // 处理敌人受伤逻辑
        var enemy = enemyCollider.GetComponent<Enemy>();
        if (enemy != null)
        {
            enemy.TakeDamage(damage, ownerID);
            Debug.Log($"子弹击中敌人，造成 {damage} 伤害");
        }

        CreateHitEffect(enemyCollider.transform.position);
        
        if (destroyOnHit)
        {
            DestroyBullet();
        }
    }

    private void HitWall(Collider2D wallCollider)
    {
        CreateHitEffect(wallCollider.ClosestPoint(transform.position));
        
        // 播放撞墙音效
        AudioManager.Instance?.PlaySound("BulletHitWall");
        
        if (destroyOnHit)
        {
            DestroyBullet();
        }
    }

    private void HitDefault(Collider2D collider)
    {
        CreateHitEffect(collider.ClosestPoint(transform.position));
        
        if (destroyOnHit)
        {
            DestroyBullet();
        }
    }

    private void CreateHitEffect(Vector3 position)
    {
        if (hitEffect != null)
        {
            GameObject effect = Instantiate(hitEffect, position, Quaternion.identity);
            
            // 自动销毁效果
            Destroy(effect, 2f);
        }
        
        // 播放击中音效
        AudioManager.Instance?.PlaySound("BulletHit");
    }

    private void DestroyBullet()
    {
        // 只有网络拥有者能销毁子弹
        if (photonView.IsMine)
        {
            PhotonNetwork.Destroy(gameObject);
        }
    }

    #region 网络同步
    public void OnPhotonSerializeView(PhotonStream stream, PhotonMessageInfo info)
    {
        if (stream.IsWriting)
        {
            // 发送位置和速度
            stream.SendNext(transform.position);
            stream.SendNext(rb.velocity);
        }
        else
        {
            // 接收位置和速度
            Vector3 networkPosition = (Vector3)stream.ReceiveNext();
            Vector2 networkVelocity = (Vector2)stream.ReceiveNext();
            
            // 插值位置
            transform.position = Vector3.Lerp(transform.position, networkPosition, Time.deltaTime * 20f);
            
            if (rb != null)
            {
                rb.velocity = networkVelocity;
            }
        }
    }
    #endregion

    #region 调试功能
    private void OnDrawGizmos()
    {
        // 绘制子弹轨迹
        Gizmos.color = Color.red;
        Gizmos.DrawLine(transform.position, transform.position + (Vector3)(direction * speed * 0.1f));
    }

    [ContextMenu("测试销毁")]
    public void TestDestroy()
    {
        DestroyBullet();
    }
    #endregion
} 