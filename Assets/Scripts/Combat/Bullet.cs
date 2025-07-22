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
            // 允许后续反弹逻辑
            // 如果你想让子弹遇到非hitLayers物体反弹，可以在这里加反弹处理
            return;
        }
        
        // 避免击中自己
        PlayerController player = other.GetComponent<PlayerController>();
        if (player != null && player.playerID == ownerID)
        {
            return;
        }
        
        // 处理伤害
        if (player != null)
        {
            player.TakeDamage(damage);
            Debug.Log($"子弹击中玩家 {player.playerID}，造成 {damage} 伤害");
        }
        
        // 处理敌人
        Enemy enemy = other.GetComponent<Enemy>();
        if (enemy != null)
        {
            enemy.TakeDamage(damage, ownerID);
            Debug.Log($"子弹击中敌人，造成 {damage} 伤害");
        }

        // 处理墙体
        if (other.gameObject.CompareTag("Wall") || other.gameObject.layer == LayerMask.NameToLayer("Wall"))
        {
            // 这里可以加反弹逻辑
            // 目前直接销毁
            if (destroyOnHit)
            {
                DestroyBullet();
                return;
            }
        }
        
        // 创建击中效果
        if (hitEffect != null)
        {
            Vector3 hitPoint = other.ClosestPoint(transform.position);
            Instantiate(hitEffect, hitPoint, Quaternion.identity);
        }
        
        // 播放击中音效
        AudioManager.Instance?.PlaySound("BulletHit");
        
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