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

    [Header("子弹特性")]
    public bool canBounce = false;
    public int maxBounces = 0;
    public int currentBounces = 0;
    public bool canPenetrate = false;
    public int maxPenetrations = 0;
    public int currentPenetrations = 0;
    public bool destroyOnWallHit = true;

    [Header("视觉效果")]
    public GameObject hitEffect;
    public GameObject trailEffect;
    public GameObject bounceEffect;
    public LayerMask hitLayers = -1;

    private Rigidbody2D rb;
    private int ownerID = -1;
    private Vector2 direction;
    private float timeAlive = 0f;
    
    // ✅ 网络状态标记
    private bool isNetworkBullet = false;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        
        // ✅ 检查是否是网络子弹
        isNetworkBullet = (photonView != null && PhotonNetwork.IsConnected && PhotonNetwork.InRoom);
        
        // 添加轨迹效果
        if (trailEffect != null)
        {
            Instantiate(trailEffect, transform);
        }
    }

    private void Start()
    {
        // Start 里不再设置 velocity，全部交给 Initialize/SetDirection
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
    public void Initialize(float bulletSpeed, float bulletDamage, int shooterID)
    {
        speed = bulletSpeed;
        damage = bulletDamage;
        ownerID = shooterID;
        // direction 必须由 SetDirection 设置
        // 不在这里设置 velocity
        Debug.Log($"子弹初始化 - 速度: {speed}, 伤害: {damage}, 射击者: {ownerID}, 网络: {isNetworkBullet}");
    }

    /// <summary>
    /// 设置子弹方向
    /// </summary>
    public void SetDirection(Vector2 newDirection)
    {
        if (newDirection.magnitude < 0.1f)
        {
            Debug.LogWarning("子弹方向向量太小！");
            newDirection = Vector2.right; // 默认向右
        }
        direction = newDirection.normalized;

        // 如果你的子弹图片是“朝上”，请用下面这行
        float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg - 90f;
        // 如果你的子弹图片是“朝右”，请用下面这行（默认）
        // float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;

        transform.rotation = Quaternion.AngleAxis(angle, Vector3.forward);

        // 设置速度
        if (rb != null)
        {
            rb.velocity = direction * speed;
        }
    }

    /// <summary>
    /// 设置子弹特性
    /// </summary>
    public void SetBulletProperties(bool bounce, int maxBounceCount, bool penetrate, int maxPenetrateCount, float lifeTime, bool destroyOnWall)
    {
        canBounce = bounce;
        maxBounces = maxBounceCount;
        canPenetrate = penetrate;
        maxPenetrations = maxPenetrateCount;
        lifetime = lifeTime;
        destroyOnWallHit = destroyOnWall;
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        // ✅ 改进的碰撞检查
        if (ShouldHandleCollision())
        {
            HandleCollision(other);
        }
    }

    private void OnCollisionEnter2D(Collision2D collision)
    {
        // ✅ 改进的碰撞检查
        if (ShouldHandleCollision())
        {
            HandleCollision(collision.collider);
        }
    }
    
    // ✅ 新增：碰撞处理检查
    private bool ShouldHandleCollision()
    {
        if (isNetworkBullet)
        {
            // 网络模式：只有拥有者处理碰撞
            return photonView != null && photonView.IsMine;
        }
        else
        {
            // 单机模式：直接处理
            return true;
        }
    }

    private void HandleCollision(Collider2D other)
    {
        // 检查是否在命中层级中
        if (!IsInLayerMask(other.gameObject, hitLayers))
        {
            return;
        }
        
        // 避免击中自己
        PlayerController player = other.GetComponent<PlayerController>();
        if (player != null && player.playerID == ownerID)
        {
            return;
        }
        
        // 处理墙壁碰撞
        if (other.CompareTag("Wall") || other.CompareTag("Obstacle"))
        {
            HandleWallCollision(other);
            return;
        }
        
        // 处理敌人碰撞
        NetworkEnemy enemy = other.GetComponent<NetworkEnemy>();
        if (enemy != null)
        {
            HandleEnemyCollision(enemy);
            return;
        }
        
        // 处理玩家碰撞
        if (player != null && player.playerID != ownerID)
        {
            HandlePlayerCollision(player);
            return;
        }
    }
    
    private void HandleWallCollision(Collider2D wall)
    {
        // 播放击中效果
        if (hitEffect != null)
        {
            Instantiate(hitEffect, transform.position, Quaternion.identity);
        }
        
        AudioManager.Instance?.PlaySound("BulletHitWall");
        
        // 检查是否需要反弹
        if (canBounce && currentBounces < maxBounces)
        {
            BounceOffWall(wall);
        }
        else if (destroyOnWallHit)
        {
            DestroyBullet();
        }
    }
    
    private void BounceOffWall(Collider2D wall)
    {
        currentBounces++;
        
        // 计算反弹方向
        Vector2 normal = GetWallNormal(wall);
        Vector2 bounceDirection = Vector2.Reflect(direction, normal);
        
        // 设置新的方向
        SetDirection(bounceDirection);
        
        // 播放反弹效果
        if (bounceEffect != null)
        {
            Instantiate(bounceEffect, transform.position, Quaternion.identity);
        }
        
        Debug.Log($"子弹反弹! 反弹次数: {currentBounces}/{maxBounces}");
    }
    
    private Vector2 GetWallNormal(Collider2D wall)
    {
        // 简单的法线计算，可以根据需要改进
        Vector2 toWall = (Vector2)wall.transform.position - (Vector2)transform.position;
        return toWall.normalized;
    }
    
    private void HandleEnemyCollision(NetworkEnemy enemy)
    {
        // 造成伤害
            if (photonView != null && PhotonNetwork.IsConnected)
            {
                enemy.photonView.RPC("TakeDamage", RpcTarget.All, damage, ownerID);
            }
            else
            {
                enemy.TakeDamage(damage, ownerID);
            }
            
            // 显示伤害数字（如果UI管理器可用）
            if (UIManager.Instance != null)
            {
                bool isCritical = Random.Range(0f, 1f) < 0.1f; // 10%暴击率示例
                UIManager.Instance.CreateDamageNumberUI(transform.position, damage, isCritical);
            }
            
        // 检查穿透
        if (canPenetrate && currentPenetrations < maxPenetrations)
        {
            currentPenetrations++;
            Debug.Log($"子弹穿透! 穿透次数: {currentPenetrations}/{maxPenetrations}");
        }
        else if (destroyOnHit)
            {
                DestroyBullet();
            }
        }
        
    private void HandlePlayerCollision(PlayerController player)
        {
            player.TakeDamage(damage);
            
            if (destroyOnHit)
            {
                DestroyBullet();
        }
    }
    
    private bool IsInLayerMask(GameObject obj, LayerMask layerMask)
    {
        return ((layerMask.value & (1 << obj.layer)) > 0);
    }
    
    private void DestroyBullet()
    {
        if (isNetworkBullet && photonView != null && photonView.IsMine)
        {
            PhotonNetwork.Destroy(gameObject);
        }
        else
        {
            Destroy(gameObject);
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