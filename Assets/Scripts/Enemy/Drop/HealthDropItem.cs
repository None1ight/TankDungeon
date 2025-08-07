using System.Collections;
using UnityEngine;
using Photon.Pun;

/// <summary>
/// 生命掉落物品 - 处理可拾取的生命值恢复道具
/// </summary>
public class HealthDropItem : MonoBehaviourPun, IPunObservable
{
    [Header("生命设置")]
    public float healthAmount = 20f;          // 恢复的生命值
    public float lifeTime = 25f;              // 存在时间
    public float magnetRange = 2.5f;          // 吸附范围
    public float magnetSpeed = 4f;            // 吸附速度
    public float blinkStart = 6f;             // 开始闪烁的剩余时间

    [Header("视觉效果")]
    public SpriteRenderer healthSprite;
    public GameObject pickupEffect;
    public ParticleSystem healingEffect;
    public Color healthColor = new Color(1f, 0.2f, 0.2f); // 红色
    public Vector3 normalScale = Vector3.one;

    [Header("音效")]
    public AudioClip pickupSound;
    public AudioClip appearSound;

    // 内部变量
    private float timer;
    private float fadeTimer;
    private float initialY;
    private Collider2D healthCollider;
    private bool isAttracted = false;
    private Transform playerTarget;
    private bool canBePickedUp = false;
    private float autoPickupDelay = 0.6f;

    private void Awake()
    {
        // 获取组件
        if (healthSprite == null)
        {
            healthSprite = GetComponentInChildren<SpriteRenderer>();
        }

        healthCollider = GetComponent<Collider2D>();
        
        // 记录初始位置
        initialY = transform.position.y;
        
        // 设置参数
        timer = lifeTime;

        // 禁用碰撞器一段时间，防止生成后立即拾取
        if (healthCollider != null)
        {
            healthCollider.enabled = false;
        }

        // 延迟启用拾取
        StartCoroutine(EnablePickup());
    }

    private void Start()
    {
        // 尝试从Photon实例化数据中获取信息（网络模式）
        if (photonView != null && photonView.InstantiationData != null && photonView.InstantiationData.Length > 0)
        {
            healthAmount = (float)photonView.InstantiationData[0];
        }

        // 播放生成音效
        if (appearSound != null)
        {
            AudioSource.PlayClipAtPoint(appearSound, transform.position, 0.6f);
        }

        // 播放生成特效
        if (pickupEffect != null)
        {
            GameObject effect = Instantiate(pickupEffect, transform.position, Quaternion.identity);
            Destroy(effect, 1.5f);
        }

        // 更新视觉效果
        UpdateVisual();

        // 应用初始弹射力（网络模式需要检查权限，本地模式直接执行）
        if (photonView == null || photonView.IsMine)
        {
            ApplyInitialForce();
        }
    }

    /// <summary>
    /// 应用初始弹射力
    /// </summary>
    private void ApplyInitialForce()
    {
        Rigidbody2D rb = GetComponent<Rigidbody2D>();
        if (rb != null)
        {
            // 随机方向弹射
            float angle = Random.Range(0f, 360f) * Mathf.Deg2Rad;
            Vector2 direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            float force = Random.Range(0.8f, 2f);

            rb.AddForce(direction * force, ForceMode2D.Impulse);

            // 1.5秒后停止物理运动，转为浮动效果
            StartCoroutine(DisablePhysicsAfterDelay());
        }
    }

    /// <summary>
    /// 延迟关闭物理效果
    /// </summary>
    private IEnumerator DisablePhysicsAfterDelay()
    {
        yield return new WaitForSeconds(1.2f);

        Rigidbody2D rb = GetComponent<Rigidbody2D>();
        if (rb != null)
        {
            rb.velocity = Vector2.zero;
            rb.angularVelocity = 0f;
            rb.isKinematic = true;
        }
    }

    private void Update()
    {
        // 安全检查
        if (transform == null) return;

        // 上下浮动效果
        float newY = initialY + Mathf.Sin(Time.time * 1.5f) * 0.1f;
        transform.position = new Vector3(transform.position.x, newY, transform.position.z);

        // 检查玩家是否在磁力范围内
        if (canBePickedUp && !isAttracted)
        {
            CheckForNearbyPlayers();
        }

        // 被吸引向玩家
        if (isAttracted && playerTarget != null)
        {
            MoveTowardsPlayer();
        }

        // 计时器处理
        timer -= Time.deltaTime;
        HandleBlinking();

        if (timer <= 0)
        {
            SafeDestroy();
        }
    }

    /// <summary>
    /// 检查附近的玩家
    /// </summary>
    private void CheckForNearbyPlayers()
    {
        if (transform == null) return;

        GameObject[] players = GameObject.FindGameObjectsWithTag("Player");

        foreach (GameObject player in players)
        {
            if (player == null || player.transform == null) continue;

            float distance = Vector2.Distance(transform.position, player.transform.position);

            if (distance <= magnetRange && distance > 0f)
            {
                isAttracted = true;
                playerTarget = player.transform;

                // 启用治疗效果
                if (healingEffect != null)
                {
                    healingEffect.Play();
                }

                break;
            }
        }
    }

    /// <summary>
    /// 朝玩家移动
    /// </summary>
    private void MoveTowardsPlayer()
    {
        if (playerTarget == null || transform == null)
        {
            isAttracted = false;
            return;
        }

        Vector3 direction = (playerTarget.position - transform.position).normalized;
        float distance = Vector3.Distance(transform.position, playerTarget.position);

        if (distance > 0.05f)
        {
            // 计算移动速度，距离越近速度越快
            float speedMultiplier = Mathf.Clamp01(1f - distance / magnetRange) + 1f;
            float currentSpeed = magnetSpeed * speedMultiplier;

            transform.position += direction * currentSpeed * Time.deltaTime;
        }
    }

    /// <summary>
    /// 处理闪烁效果
    /// </summary>
    private void HandleBlinking()
    {
        if (timer <= blinkStart && healthSprite != null)
        {
            fadeTimer += Time.deltaTime * 4f;

            // 正弦波控制透明度
            Color c = healthSprite.color;
            c.a = Mathf.Abs(Mathf.Sin(fadeTimer));
            healthSprite.color = c;
        }
    }

    /// <summary>
    /// 更新生命掉落物视觉效果
    /// </summary>
    private void UpdateVisual()
    {
        if (healthSprite == null) return;

        // 设置生命掉落物的外观
        healthSprite.color = healthColor;
        transform.localScale = normalScale;

        // 更新物品名称
        gameObject.name = $"Health: +{healthAmount}";
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        // 只处理玩家
        if (!other.CompareTag("Player")) return;
        
        if (!canBePickedUp) return;
        
        // 检查玩家是否需要治疗
        PlayerStats playerStats = other.GetComponent<PlayerStats>();
        if (playerStats != null && playerStats.currentHealth >= playerStats.maxHealth)
        {
            // 玩家生命值已满，不拾取
            return;
        }

        // 本地掉落物直接处理，网络掉落物检查权限
        if (photonView == null)
        {
            HandleLocalPickup(other.gameObject);
        }
        else if (photonView.IsMine)
        {
            HandlePickup(other.gameObject);
        }
    }

    /// <summary>
    /// 处理拾取逻辑
    /// </summary>
    private void HandlePickup(GameObject player)
    {
        if (!canBePickedUp) return;

        // 检查是否是有效的网络对象
        if (photonView != null && photonView.ViewID != 0 && photonView.IsMine)
        {
            // 网络模式：通过RPC调用拾取函数
            PhotonView playerPhotonView = player.GetComponent<PhotonView>();
            if (playerPhotonView != null)
            {
                photonView.RPC("PickupRPC", RpcTarget.All, playerPhotonView.ViewID);
            }
            else
            {
                HandleLocalPickup(player);
            }
        }
        else
        {
            // 本地模式：直接处理拾取
            HandleLocalPickup(player);
        }
    }

    /// <summary>
    /// 本地拾取处理
    /// </summary>
    private void HandleLocalPickup(GameObject player)
    {
        if (!canBePickedUp) return;

        // 防止重复拾取
        canBePickedUp = false;

        // 播放拾取音效
        if (pickupSound != null)
        {
            AudioSource.PlayClipAtPoint(pickupSound, transform.position, 0.8f);
        }

        // 播放拾取特效
        if (pickupEffect != null)
        {
            GameObject effect = Instantiate(pickupEffect, transform.position, Quaternion.identity);
            Destroy(effect, 1.5f);
        }

        // 调用掉落系统处理拾取（本地版本）
        if (EnemyDropSystem.Instance != null)
        {
            EnemyDropSystem.Instance.HandleHealthPickupLocal(healthAmount);
        }

        // 安全销毁
        SafeDestroy();
    }

    /// <summary>
    /// 拾取RPC - 所有客户端执行
    /// </summary>
    [PunRPC]
    private void PickupRPC(int playerViewID)
    {
        // 获取玩家对象
        PhotonView playerView = PhotonView.Find(playerViewID);
        if (playerView == null) return;

        GameObject player = playerView.gameObject;

        // 播放拾取音效
        if (pickupSound != null)
        {
            AudioSource.PlayClipAtPoint(pickupSound, transform.position, 0.8f);
        }

        // 播放拾取特效
        if (pickupEffect != null)
        {
            GameObject effect = Instantiate(pickupEffect, transform.position, Quaternion.identity);
            Destroy(effect, 1.5f);
        }

        // 调用掉落系统处理拾取
        if (EnemyDropSystem.Instance != null)
        {
            EnemyDropSystem.Instance.HandleHealthPickup(healthAmount, gameObject, player);
        }

        // 禁用视觉效果
        if (healthSprite != null)
        {
            healthSprite.enabled = false;
        }

        // 禁用碰撞
        if (healthCollider != null)
        {
            healthCollider.enabled = false;
        }

        // 禁用治疗效果
        if (healingEffect != null)
        {
            healingEffect.Stop();
        }

        // 主机负责销毁
        if (photonView.IsMine)
        {
            StartCoroutine(DelayedDestroy());
        }
    }

    /// <summary>
    /// 延迟启用拾取
    /// </summary>
    private IEnumerator EnablePickup()
    {
        yield return new WaitForSeconds(autoPickupDelay);

        canBePickedUp = true;
        if (healthCollider != null)
        {
            healthCollider.enabled = true;
        }
    }

    /// <summary>
    /// 延迟销毁
    /// </summary>
    private IEnumerator DelayedDestroy()
    {
        yield return new WaitForSeconds(0.4f);
        SafeDestroy();
    }

    /// <summary>
    /// 安全销毁方法
    /// </summary>
    private void SafeDestroy()
    {
        try
        {
            // 本地掉落物直接销毁，网络掉落物检查权限
            if (photonView != null && PhotonNetwork.IsConnected && photonView.IsMine)
            {
                PhotonNetwork.Destroy(gameObject);
            }
            else
            {
                Destroy(gameObject);
            }
        }
        catch
        {
            // 如果网络销毁失败，使用本地销毁
            if (gameObject != null)
            {
                Destroy(gameObject);
            }
        }
    }

    /// <summary>
    /// 网络同步
    /// </summary>
    public void OnPhotonSerializeView(PhotonStream stream, PhotonMessageInfo info)
    {
        if (stream.IsWriting)
        {
            // 发送生命值数量
            stream.SendNext(healthAmount);
        }
        else
        {
            // 接收生命值数量
            healthAmount = (float)stream.ReceiveNext();

            // 更新视觉效果
            UpdateVisual();
        }
    }

    /// <summary>
    /// 设置生命值数量
    /// </summary>
    public void SetHealthAmount(float amount)
    {
        healthAmount = amount;
        UpdateVisual();
    }
} 