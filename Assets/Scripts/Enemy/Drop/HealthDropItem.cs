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
            rb.linearVelocity = Vector2.zero;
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
        
        Debug.Log($"[生命掉落] 触发检测: {other.name}, Tag: {other.tag}, canBePickedUp={canBePickedUp}");
        
        if (!canBePickedUp) 
        {
            Debug.Log("[生命掉落] 不可拾取状态，跳过");
            return;
        }

        Debug.Log("[生命掉落] 开始处理拾取");
        
        // 新逻辑：任何玩家都可以拾取
        if (photonView == null || photonView.ViewID == 0)
        {
            Debug.Log("[生命掉落] 本地掉落物，直接处理拾取");
            HandleLocalPickup(other.gameObject);
        }
        else
        {
            Debug.Log("[生命掉落] 网络掉落物，任何人都可以拾取");
            HandlePickup(other.gameObject);
        }
    }

    /// <summary>
    /// 处理拾取逻辑
    /// </summary>
    private void HandlePickup(GameObject player)
    {
        if (!canBePickedUp) return;

        Debug.Log($"[生命拾取] 网络拾取处理，玩家: {player.name}");

        // 网络模式：通过RPC调用拾取函数
        PhotonView playerPhotonView = player.GetComponent<PhotonView>();
        
        Debug.Log($"[生命掉落] 网络拾取检查：玩家 {player.name}, 是否主机: {PhotonNetwork.IsMasterClient}, 玩家PhotonView: {playerPhotonView != null}");
        
        if (playerPhotonView != null)
        {
            Debug.Log($"[生命掉落] 玩家PhotonView ID: {playerPhotonView.ViewID}, IsMine: {playerPhotonView.IsMine}");
            
            photonView.RPC("PickupRPC", RpcTarget.All, playerPhotonView.ViewID);
            Debug.Log($"[生命掉落] 网络拾取RPC已发送：玩家 {player.name} (ViewID: {playerPhotonView.ViewID})");
        }
        else
        {
            Debug.LogWarning($"[生命拾取] 玩家 {player.name} 没有PhotonView组件");
            
            // 即使玩家没有PhotonView，但掉落物是网络对象，我们仍需要通过网络同步
            // 使用临时的RPC调用，传递玩家名称而不是ViewID
            photonView.RPC("PickupRPCByName", RpcTarget.All, player.name);
            Debug.Log($"[生命掉落] 使用玩家名称发送网络拾取RPC：{player.name}");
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

        Debug.Log($"[生命拾取] 开始本地拾取处理，玩家: {player.name}");

        // 直接处理玩家生命值恢复
        PlayerStats playerStats = player.GetComponent<PlayerStats>();
        if (playerStats != null)
        {
            // 计算实际可以恢复的生命值（不超过上限）
            float currentHealth = playerStats.currentHealth;
            float maxHealth = playerStats.maxHealth;
            float actualHeal = Mathf.Min(healthAmount, maxHealth - currentHealth);
            
            if (actualHeal > 0)
            {
                playerStats.RestoreHealth(actualHeal);
                Debug.Log($"[生命拾取] 恢复生命: {actualHeal}，玩家生命值: {playerStats.currentHealth}/{playerStats.maxHealth}");
            }
            else
            {
                Debug.Log("[生命拾取] 玩家生命值已满，无需恢复");
                // 即使生命值已满也播放拾取效果
            }
        }
        else
        {
            Debug.LogError("[生命拾取] 玩家缺少PlayerStats组件");
        }

        // 播放拾取音效
        if (pickupSound != null)
        {
            AudioSource.PlayClipAtPoint(pickupSound, transform.position, 0.8f);
        }
        
        // 播放拾取音效（通过AudioManager）
        if (AudioManager.Instance != null)
        {
            AudioManager.Instance.PlaySound("Health");
        }

        // 播放拾取特效
        if (pickupEffect != null)
        {
            GameObject effect = Instantiate(pickupEffect, transform.position, Quaternion.identity);
            Destroy(effect, 1.5f);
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
        // 防止重复拾取
        if (!canBePickedUp)
        {
            Debug.Log($"[生命掉落] RPC拾取被阻止：canBePickedUp={canBePickedUp}");
            return;
        }

        // 立即设置为不可拾取，防止重复拾取
        canBePickedUp = false;
        
        // 获取玩家对象
        PhotonView playerView = PhotonView.Find(playerViewID);
        if (playerView == null) 
        {
            Debug.LogWarning($"[生命掉落] 找不到玩家视图ID: {playerViewID}");
            return;
        }

        GameObject player = playerView.gameObject;
        Debug.Log($"[生命掉落] 处理拾取RPC：玩家 {player.name} 拾取生命");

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

        // 直接处理玩家生命值恢复（网络模式）
        PlayerStats playerStats = player.GetComponent<PlayerStats>();
        if (playerStats != null)
        {
            // 计算实际可以恢复的生命值（不超过上限）
            float currentHealth = playerStats.currentHealth;
            float maxHealth = playerStats.maxHealth;
            float actualHeal = Mathf.Min(healthAmount, maxHealth - currentHealth);
            
            if (actualHeal > 0)
            {
                playerStats.RestoreHealth(actualHeal);
                Debug.Log($"[生命拾取RPC] 恢复生命: {actualHeal}，玩家生命值: {playerStats.currentHealth}/{playerStats.maxHealth}");
            }
            else
            {
                Debug.Log("[生命拾取RPC] 玩家生命值已满，无需恢复");
            }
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

        // 确保对象仍然激活后再启动协程
        if (gameObject.activeInHierarchy)
        {
            // 主机负责销毁网络对象
            if (photonView != null && photonView.IsMine)
            {
                Debug.Log("[生命掉落] 主机销毁网络对象");
                StartCoroutine(DelayedDestroy());
            }
            else if (photonView == null)
            {
                Debug.Log("[生命掉落] 本地对象直接销毁");
                SafeDestroy();
            }
        }
        else
        {
            Debug.LogWarning("[生命掉落] 对象已不活跃，跳过销毁协程");
            // 对象已不活跃，直接尝试销毁
            SafeDestroy();
        }
    }

    /// <summary>
    /// 通过玩家名称处理拾取RPC（用于没有PhotonView的玩家）
    /// </summary>
    [PunRPC]
    private void PickupRPCByName(string playerName)
    {
        // 防止重复拾取
        if (!canBePickedUp)
        {
            Debug.Log($"[生命掉落] 名称RPC拾取被阻止：canBePickedUp={canBePickedUp}");
            return;
        }

        // 立即设置为不可拾取，防止重复拾取
        canBePickedUp = false;
        
        Debug.Log($"[生命掉落] 处理名称拾取RPC：玩家 {playerName} 拾取生命");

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

        // 查找玩家对象并恢复生命（通过名称）
        GameObject[] players = GameObject.FindGameObjectsWithTag("Player");
        foreach (GameObject player in players)
        {
            if (player.name == playerName)
            {
                PlayerStats playerStats = player.GetComponent<PlayerStats>();
                if (playerStats != null)
                {
                    // 计算实际可以恢复的生命值（不超过上限）
                    float currentHealth = playerStats.currentHealth;
                    float maxHealth = playerStats.maxHealth;
                    float actualHeal = Mathf.Min(healthAmount, maxHealth - currentHealth);
                    
                    if (actualHeal > 0)
                    {
                        playerStats.RestoreHealth(actualHeal);
                        Debug.Log($"[生命拾取名称RPC] 恢复生命: {actualHeal}，玩家生命值: {playerStats.currentHealth}/{playerStats.maxHealth}");
                    }
                    else
                    {
                        Debug.Log("[生命拾取名称RPC] 玩家生命值已满，无需恢复");
                    }
                    break;
                }
            }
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

        // 确保对象仍然激活后再启动协程
        if (gameObject.activeInHierarchy)
        {
            // 主机负责销毁网络对象
            if (photonView != null && photonView.IsMine)
            {
                Debug.Log("[生命掉落] 主机销毁网络对象（名称RPC）");
                StartCoroutine(DelayedDestroy());
            }
            else if (photonView == null)
            {
                Debug.Log("[生命掉落] 本地对象直接销毁（名称RPC）");
                SafeDestroy();
            }
        }
        else
        {
            Debug.LogWarning("[生命掉落] 对象已不活跃，跳过销毁协程（名称RPC）");
            // 对象已不活跃，直接尝试销毁
            SafeDestroy();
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