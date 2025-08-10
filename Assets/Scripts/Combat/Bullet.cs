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

    [Header("RPG爆炸功能")]
    [Tooltip("是否启用RPG爆炸功能")]
    public bool isRpgBullet = false;
    [Tooltip("爆炸半径")]
    public float explosionRadius = 2.5f;
    [Tooltip("爆炸伤害")]
    public float explosionDamage = 80f;
    [Tooltip("伤害衰减系数(0=无衰减,1=边缘无伤害)")]
    [Range(0f, 1f)]
    public float damageFalloff = 0f;
    [Tooltip("爆炸特效缩放")]
    public float explosionScale = 1f;
    [Tooltip("是否撞墙也爆炸")]
    public bool explodeOnWall = true;
    [Tooltip("爆炸检测层")]
    public LayerMask explosionHitLayers = ~0;

    public enum BulletSource
    {
        Player,    // 玩家发射的子弹
        Enemy,     // 敌人发射的子弹
        Unknown    // 未知来源（默认）
    }
    
    [Header("子弹来源类型")]
    public BulletSource bulletSource = BulletSource.Unknown;

    private Rigidbody2D rb;
    private int ownerID = -1;
    private Vector2 direction;
    
    // 公共属性用于访问ownerID
    public int OwnerID => ownerID;
    private float timeAlive = 0f;
    private PlayerStats ownerStats; // 射击者的PlayerStats引用
    
    // 网络状态标记
    private bool isNetworkBullet = false;
    
    // RPG爆炸状态
    private bool hasExploded = false;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        
        // 检查是否是网络子弹（更准确的检测）
        isNetworkBullet = (photonView != null && PhotonNetwork.IsConnected && PhotonNetwork.InRoom && photonView.ViewID > 0);
        
        // 添加轨迹效果
        if (trailEffect != null)
        {
            Instantiate(trailEffect, transform);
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
    public void Initialize(float bulletSpeed, float bulletDamage, int shooterID)
    {
        speed = bulletSpeed;
        damage = bulletDamage;
        ownerID = shooterID;
        
        // 自动判断子弹来源类型
        if (shooterID > 0)
        {
            bulletSource = BulletSource.Player;
            
            // 获取射击者的PlayerStats引用
            if (bulletSource == BulletSource.Player)
            {
                PlayerController[] players = FindObjectsOfType<PlayerController>();
                foreach (var player in players)
                {
                    if (player.playerID == shooterID)
                    {
                        ownerStats = player.GetComponent<PlayerStats>();
                        break;
                    }
                }
            }
        }
        else
        {
            bulletSource = BulletSource.Enemy;
        }
        
        // direction 必须由 SetDirection 设置
        // 不在这里设置 velocity
        Debug.Log($"子弹初始化 - 速度: {speed}, 伤害: {damage}, 射击者: {ownerID}, 来源: {bulletSource}, 网络: {isNetworkBullet}");
    }
    
    /// <summary>
    /// 初始化子弹（带来源类型）
    /// </summary>
    public void Initialize(float bulletSpeed, float bulletDamage, int shooterID, BulletSource source)
    {
        speed = bulletSpeed;
        damage = bulletDamage;
        ownerID = shooterID;
        bulletSource = source;
        
        Debug.Log($"子弹初始化 - 速度: {speed}, 伤害: {damage}, 射击者: {ownerID}, 来源: {bulletSource}, 网络: {isNetworkBullet}");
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
        Debug.Log($"[子弹触发] 检测到Trigger碰撞: {other.gameObject.name}, Layer: {other.gameObject.layer}");
        
        if (ShouldHandleCollision())
        {
            Debug.Log($"[子弹触发] 通过Trigger检查，开始处理碰撞");
            HandleCollision(other);
        }
        else
        {
            Debug.Log($"[子弹触发] 未通过Trigger检查 - 网络子弹: {isNetworkBullet}, 是否拥有者: {(photonView != null ? photonView.IsMine : "null")}");
        }
    }
    
    // 碰撞处理检查
    private bool ShouldHandleCollision()
    {
        // 检查是否是真正的网络子弹（通过PhotonNetwork.Instantiate创建）
        bool isTrueNetworkBullet = (photonView != null && PhotonNetwork.IsConnected && PhotonNetwork.InRoom && photonView.ViewID > 0);
        
        Debug.Log($"[碰撞检查] 网络状态 - 连接: {PhotonNetwork.IsConnected}, 房间: {PhotonNetwork.InRoom}, photonView: {photonView != null}, ViewID: {(photonView != null ? photonView.ViewID.ToString() : "null")}, 真正网络子弹: {isTrueNetworkBullet}");
        
        if (isTrueNetworkBullet)
        {
            // 真正的网络子弹：只有拥有者处理碰撞
            bool canHandle = photonView.IsMine;
            Debug.Log($"[碰撞检查] 网络子弹 - 是否拥有者: {canHandle}");
            return canHandle;
        }
        else
        {
            // 本地子弹或单机模式：直接处理
            Debug.Log($"[碰撞检查] 本地子弹 - 允许处理碰撞");
            return true;
        }
    }

    private void HandleCollision(Collider2D other)
    {
        Debug.Log($"[碰撞处理] 开始处理 {other.gameObject.name} 的碰撞");
        
        // 检查是否在命中层级中 (临时禁用层级检查)
        if (false && !IsInLayerMask(other.gameObject, hitLayers))
        {
            Debug.Log($"[碰撞处理] {other.gameObject.name} 不在命中层级中 - Layer: {other.gameObject.layer}, hitLayers: {hitLayers.value}");
            return;
        }
        
        // Debug.Log($"[碰撞处理] {other.gameObject.name} 通过层级检查");
        
        // 避免击中自己
        PlayerController player = other.GetComponent<PlayerController>();
        if (player != null && player.playerID == ownerID)
        {
            return;
        }
        
        // RPG模式：检查是否应该触发爆炸
        if (isRpgBullet && !hasExploded)
        {
            bool shouldExplode = false;
            
            // 检查命中目标类型
            bool hitEnemy = other.GetComponent<NetworkEnemy>() != null;
            bool hitCrate = other.GetComponent<DestructibleCrate>() != null;
            bool hitWall = other.CompareTag("Wall") || other.CompareTag("Obstacle");
            
            if (hitEnemy || hitCrate || (explodeOnWall && hitWall))
            {
                shouldExplode = true;
            }
            
            if (shouldExplode)
            {
                TriggerRpgExplosion();
                return;
            }
        }
        
        // 处理箱子碰撞
        DestructibleCrate crate = other.GetComponent<DestructibleCrate>();
        if (crate != null)
        {
            Debug.Log($"[箱子碰撞] 找到箱子组件: {crate.name}, 子弹即将被销毁");
            // 箱子会在其OnTriggerEnter2D中处理伤害
            // 子弹击中箱子后应该被销毁
            if (!isRpgBullet) // RPG模式已在上面处理爆炸
            {
                DestroyBullet();
            }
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
            Debug.Log($"[敌人碰撞] 找到敌人组件: {enemy.name}, 开始处理伤害");
            if (!isRpgBullet) // RPG模式已在上面处理爆炸
            {
                HandleEnemyCollision(enemy);
            }
            return;
        }
        else
        {
            Debug.Log($"[敌人碰撞] {other.gameObject.name} 没有 NetworkEnemy 组件");
        }
        
        // 处理玩家碰撞 - 智能队友保护
        if (player != null && player.playerID != ownerID)
        {
            // 检查是否是玩家射击的子弹（通过ownerID判断）
            if (IsPlayerBullet())
            {
                // 玩家的子弹不应该伤害其他玩家（队友保护）
                Debug.Log($"[队友保护] 玩家子弹击中队友 {player.name}，不造成伤害");
                return;
            }
            else
            {
                // 敌人的子弹可以伤害玩家
                Debug.Log($"[敌人攻击] 敌人子弹击中玩家 {player.name}，造成伤害");
                HandlePlayerCollision(player);
                return;
            }
        }
    }
    
    private void HandleWallCollision(Collider2D wall)
    {
        // RPG模式下撞墙可能触发爆炸
        if (isRpgBullet && explodeOnWall && !hasExploded)
        {
            TriggerRpgExplosion();
            return;
        }
        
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
        Vector2 toWall = (Vector2)wall.transform.position - (Vector2)transform.position;
        return toWall.normalized;
    }
    
    private void HandleEnemyCollision(NetworkEnemy enemy)
    {
        // 计算最终伤害（包含暴击）
        float finalDamage = damage;
        bool isCritical = false;
        
        if (ownerStats != null && bulletSource == BulletSource.Player)
        {
            // 检查暴击
            if (ownerStats.RollCriticalHit())
            {
                finalDamage = ownerStats.CalculateCriticalDamage(damage);
                isCritical = true;
                Debug.Log($"[暴击] 子弹造成暴击伤害: {finalDamage} (基础伤害: {damage})");
            }
        }
        
        Debug.Log($"[敌人伤害] 开始处理敌人 {enemy.name} 的伤害，伤害值: {finalDamage}");
        
        // 造成伤害 - 修复多倍伤害bug（简化策略：只有主机处理伤害）
        if (PhotonNetwork.IsConnected && PhotonNetwork.InRoom)
        {
            // 网络模式：只有主机处理伤害计算，避免多倍伤害
            if (PhotonNetwork.IsMasterClient)
            {
                Debug.Log($"[敌人伤害] 主机模式 - 处理伤害");
                enemy.TakeDamage(finalDamage, ownerID);
            }
            else
            {
                Debug.Log($"[敌人伤害] 客户端模式 - 跳过伤害处理，只显示视觉效果");
            }
        }
        else
        {
            Debug.Log($"[敌人伤害] 单机模式 - 直接造成伤害");
            enemy.TakeDamage(finalDamage, ownerID);
        }
        
        // 所有客户端都显示本地视觉效果
        ShowLocalHitEffects(enemy.transform.position, isCritical);
        
        // 检查穿透（包含道具加成）
        bool shouldPenetrate = canPenetrate && currentPenetrations < maxPenetrations;
        
        // 检查道具的穿透概率加成
        if (!shouldPenetrate && ownerStats != null && bulletSource == BulletSource.Player)
        {
            if (ownerStats.RollPierceHit())
            {
                shouldPenetrate = true;
                Debug.Log($"[道具穿透] 子弹通过道具加成获得穿透机会!");
            }
        }
        
        if (shouldPenetrate)
        {
            currentPenetrations++;
            Debug.Log($"[子弹穿透] 子弹穿透! 穿透次数: {currentPenetrations}/{maxPenetrations}");
        }
        else
        {
            Debug.Log($"[子弹销毁] 无法穿透或已达穿透上限，销毁子弹");
            DestroyBullet();
        }
    }
    
    /// <summary>
    /// 显示本地命中特效（不涉及伤害计算）
    /// </summary>
    private void ShowLocalHitEffects(Vector3 hitPosition, bool isCritical = false)
    {
        // 显示伤害数字（如果UI管理器可用）
        if (UIManager.Instance != null)
        {
            UIManager.Instance.CreateDamageNumberUI(hitPosition, damage, isCritical);
        }
        
        // 播放命中音效
        AudioManager.Instance?.PlaySound("BulletHitEnemy");
        
        // 播放命中特效
        if (hitEffect != null)
        {
            Instantiate(hitEffect, hitPosition, Quaternion.identity);
        }
    }

    /// <summary>
    /// 处理子弹与玩家碰撞的逻辑
    /// </summary>
    /// <param name="player">与子弹发生碰撞的玩家控制器实例</param>
    private void HandlePlayerCollision(PlayerController player)
    {
        Debug.Log($"[玩家伤害] 开始处理玩家 {player.name} 的伤害，伤害值: {damage}");
        
        // 造成伤害 - 修复多倍伤害bug（简化策略：只有主机处理伤害）
        if (PhotonNetwork.IsConnected && PhotonNetwork.InRoom)
        {
            // 网络模式：只有主机处理伤害计算，避免多倍伤害
            if (PhotonNetwork.IsMasterClient)
            {
                Debug.Log($"[玩家伤害] 主机模式 - 处理伤害");
                player.TakeDamage(damage);
            }
            else
            {
                Debug.Log($"[玩家伤害] 客户端模式 - 跳过伤害处理，只显示视觉效果");
            }
        }
        else
        {
            Debug.Log($"[玩家伤害] 单机模式 - 直接造成伤害");
            player.TakeDamage(damage);
        }
        
        // 所有客户端都显示本地视觉效果
        ShowLocalHitEffects(player.transform.position);
        
        // 修复销毁bug：所有客户端的子弹都按相同逻辑处理销毁
        if (destroyOnHit)
        {
            DestroyBullet();
        }
    }
    
    /// <summary>
    /// 判断子弹是否来自玩家（而不是敌人）
    /// </summary>
    private bool IsPlayerBullet()
    {
        // 优先使用明确的子弹来源标识
        if (bulletSource == BulletSource.Player)
        {
            return true;
        }
        else if (bulletSource == BulletSource.Enemy)
        {
            return false;
        }
        
        // 如果来源未知，则通过ownerID判断
        // 玩家ID通常是正数（从1开始），敌人使用负数或0
        return ownerID > 0;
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
    private float networkLag = 0f;
    private Vector3 networkPosition;
    private Vector2 networkVelocity;
    private float lastReceiveTime;
    
    public void OnPhotonSerializeView(PhotonStream stream, PhotonMessageInfo info)
    {
        if (stream.IsWriting)
        {
            // 发送位置、速度、标量速度和时间戳
            stream.SendNext(transform.position);
            stream.SendNext(rb != null ? rb.velocity : Vector2.zero);
            stream.SendNext(speed); // 新增：同步标量速度
            stream.SendNext(timeAlive);
        }
        else
        {
            // 接收数据
            networkPosition = (Vector3)stream.ReceiveNext();
            networkVelocity = (Vector2)stream.ReceiveNext();
            float networkSpeed = (float)stream.ReceiveNext(); // 新增：接收标量速度
            float networkTimeAlive = (float)stream.ReceiveNext();
            
            // 计算网络延迟
            networkLag = Mathf.Abs((float)(PhotonNetwork.Time - info.SentServerTime));
            lastReceiveTime = Time.time;
            
            // 使用预测位置补偿延迟
            Vector3 predictedPosition = networkPosition + (Vector3)networkVelocity * networkLag;
            
                         // 根据子弹速度和网络质量调整插值强度
             float interpolationSpeed;
             if (BulletSyncOptimizer.Instance != null)
             {
                 interpolationSpeed = BulletSyncOptimizer.Instance.GetRecommendedInterpolationSpeed(speed);
                 BulletSyncOptimizer.Instance.RecordSyncLag(networkLag);
             }
             else
             {
                 interpolationSpeed = Mathf.Clamp(speed * 0.8f, 30f, 100f);
             }
            
            // 如果距离太远，直接设置位置（避免子弹"追赶"效果）
            float distance = Vector3.Distance(transform.position, predictedPosition);
            if (distance > speed * 0.2f) // 如果距离超过0.2秒的移动距离
            {
                transform.position = predictedPosition;
            }
            else
            {
                // 平滑插值到预测位置
                transform.position = Vector3.Lerp(transform.position, predictedPosition, 
                    Time.deltaTime * interpolationSpeed);
            }
            
            // 同步速度
            if (rb != null)
            {
                rb.velocity = networkVelocity;
            }
            
            // 同步标量速度（重要：确保speed变量与实际速度一致）
            if (Mathf.Abs(speed - networkSpeed) > 0.1f)
            {
                speed = networkSpeed;
                Debug.Log($"[子弹网络] 同步速度: {speed}");
            }
            
            // 同步生命时间（防止子弹生命周期不同步）
            if (Mathf.Abs(timeAlive - networkTimeAlive) > 0.1f)
            {
                timeAlive = networkTimeAlive;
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
        
        // RPG模式下绘制爆炸范围
        if (isRpgBullet)
        {
            Gizmos.color = new Color(1f, 0.5f, 0f, 0.3f);
            Gizmos.DrawSphere(transform.position, explosionRadius);
            Gizmos.color = new Color(1f, 0.5f, 0f, 1f);
            Gizmos.DrawWireSphere(transform.position, explosionRadius);
        }
    }

    [ContextMenu("测试销毁")]
    public void TestDestroy()
    {
        DestroyBullet();
    }
    #endregion

    #region RPG爆炸功能
    
    /// <summary>
    /// 触发RPG爆炸
    /// </summary>
    private void TriggerRpgExplosion()
    {
        if (hasExploded || !isRpgBullet) return;
        hasExploded = true;

        Vector3 explosionPos = transform.position;
        Debug.Log($"[RPG爆炸] 在位置 {explosionPos} 触发爆炸，半径: {explosionRadius}");

        // 广播爆炸视觉效果
        if (PhotonNetwork.IsConnected && photonView != null && photonView.ViewID > 0)
        {
            photonView.RPC(nameof(RPC_PlayRpgExplosion), RpcTarget.All, explosionPos, explosionScale);
        }
        else
        {
            PlayRpgExplosionLocal(explosionPos, explosionScale);
        }

        // 主机结算爆炸伤害
        if (!PhotonNetwork.IsConnected || PhotonNetwork.IsMasterClient)
        {
            ApplyRpgExplosionDamage(explosionPos);
        }

        // 销毁子弹
        DestroyBullet();
    }

    /// <summary>
    /// RPC播放爆炸视觉效果
    /// </summary>
    [PunRPC]
    private void RPC_PlayRpgExplosion(Vector3 pos, float scale)
    {
        PlayRpgExplosionLocal(pos, scale);
    }

    /// <summary>
    /// 播放本地爆炸效果
    /// </summary>
    private void PlayRpgExplosionLocal(Vector3 pos, float scale)
    {
        // 播放爆炸特效
        if (EffectManager.Instance != null)
        {
            EffectManager.Instance.PlayExplosionEffect(pos, scale);
        }
        
        // 播放爆炸音效
        AudioManager.Instance?.PlaySound("Explosion");
        
        Debug.Log($"[RPG爆炸] 播放爆炸特效，位置: {pos}, 缩放: {scale}");
    }

    /// <summary>
    /// 应用RPG爆炸范围伤害
    /// </summary>
    private void ApplyRpgExplosionDamage(Vector3 center)
    {
        Debug.Log($"[RPG爆炸] 开始范围伤害结算，中心: {center}, 半径: {explosionRadius}");
        
        var hits = Physics2D.OverlapCircleAll(center, explosionRadius, explosionHitLayers);
        Debug.Log($"[RPG爆炸] 检测到 {hits.Length} 个目标");

        foreach (var hit in hits)
        {
            if (hit == null) continue;

            // 处理敌人伤害
            var enemy = hit.GetComponent<NetworkEnemy>();
            if (enemy != null)
            {
                float finalDamage = CalculateExplosionDamage(center, enemy.transform.position);
                Debug.Log($"[RPG爆炸] 对敌人 {enemy.name} 造成 {finalDamage} 伤害");
                enemy.TakeDamage(finalDamage, ownerID);
                continue;
            }

            // 跳过宝箱（不被AoE炸毁）
            if (hit.GetComponent<TreasureChest>() != null)
            {
                Debug.Log($"[RPG爆炸] 跳过宝箱 {hit.name}");
                continue;
            }

            // 处理普通可破坏箱子
            var crate = hit.GetComponent<DestructibleCrate>();
            if (crate != null && !crate.isDestroyed)
            {
                Debug.Log($"[RPG爆炸] 炸毁箱子 {crate.name}");
                
                if (PhotonNetwork.IsConnected && crate.photonView != null && crate.photonView.ViewID > 0)
                {
                    // 网络模式：通知主机销毁箱子
                    crate.photonView.RPC("RequestDestroyCrateRPC", RpcTarget.MasterClient);
                }
                else
                {
                    // 单机模式：直接销毁
                    crate.SendMessage("DestroyCrate", SendMessageOptions.DontRequireReceiver);
                }
            }
        }
        
        Debug.Log($"[RPG爆炸] 范围伤害结算完成");
    }

    /// <summary>
    /// 计算爆炸伤害（考虑距离衰减）
    /// </summary>
    private float CalculateExplosionDamage(Vector3 center, Vector3 targetPos)
    {
        if (damageFalloff <= 0f) 
        {
            return explosionDamage;
        }

        float distance = Vector3.Distance(center, targetPos);
        float normalizedDistance = Mathf.Clamp01(distance / explosionRadius);
        float damageMultiplier = Mathf.Lerp(1f, 1f - damageFalloff, normalizedDistance);
        
        return explosionDamage * damageMultiplier;
    }

    /// <summary>
    /// 设置RPG模式参数
    /// </summary>
    public void SetRpgMode(bool enabled, float radius = 2.5f, float damage = 80f, float falloff = 0f, bool wallExplode = true)
    {
        isRpgBullet = enabled;
        explosionRadius = radius;
        explosionDamage = damage;
        damageFalloff = falloff;
        explodeOnWall = wallExplode;
        
        Debug.Log($"[RPG设置] 子弹RPG模式: {enabled}, 半径: {radius}, 伤害: {damage}");
    }

    #endregion
} 