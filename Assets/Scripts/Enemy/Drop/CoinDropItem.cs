using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Photon.Pun;

/// <summary>
/// 金币掉落物品 - 处理可拾取的金币
/// </summary>
public class CoinDropItem : MonoBehaviourPun, IPunObservable
{
    [Header("金币设置")]
    public float lifeTime = 30f;               // 存在时间
    public float magnetRange = 3f;             // 吸附范围
    public float magnetSpeed = 5f;             // 吸附速度
    public float blinkStart = 8f;              // 开始闪烁的剩余时间

    [Header("金币类型设置")]
    public Color smallCoinColor = Color.yellow;           // 小额金币颜色
    public Color mediumCoinColor = new Color(1f, 0.8f, 0f);  // 中额金币颜色
    public Color largeCoinColor = new Color(1f, 0.6f, 0f);   // 大额金币颜色
    public Vector3 smallCoinScale = new Vector3(0.8f, 0.8f, 0.8f);    // 小额金币缩放
    public Vector3 mediumCoinScale = new Vector3(1f, 1f, 1f);         // 中额金币缩放
    public Vector3 largeCoinScale = new Vector3(1.3f, 1.3f, 1.3f);    // 大额金币缩放

    [Header("视觉效果")]
    public SpriteRenderer coinSprite;
    public GameObject pickupEffect;
    public ParticleSystem trailEffect;

    [Header("音效")]
    public AudioClip pickupSound;
    public AudioClip appearSound;

    // 内部变量
    private int coinAmount;
    private float timer;
    private float fadeTimer;
    private Collider2D coinCollider;
    private bool isAttracted = false;
    private Transform playerTarget;

    // 自动拾取
    private float autoPickupDelay = 0.5f;
    private bool canBePickedUp = true;

    // 散布种子
    private int scatterSeed;


    private void Awake()
    {
        // 获取组件
        if (coinSprite == null)
        {
            coinSprite = GetComponentInChildren<SpriteRenderer>();
        }


        coinCollider = GetComponent<Collider2D>();

        // 设置参数
        timer = lifeTime;

        // 禁用碰撞器一段时间，防止生成后立即拾取
        if (coinCollider != null)
        {
            coinCollider.enabled = false;
        }

        // 延迟启用拾取
        StartCoroutine(EnablePickup());
    }

    private void Start()
    {
        // 尝试从Photon实例化数据中获取信息（网络模式）
        if (photonView != null && photonView.InstantiationData != null && photonView.InstantiationData.Length >= 2)
        {
            coinAmount = (int)photonView.InstantiationData[0];
            // 获取散布种子（新增）
            scatterSeed = (int)photonView.InstantiationData[1];
            Debug.Log($"[金币初始化] 从网络数据获取：金币数量={coinAmount}, 散布种子={scatterSeed}");
            UpdateVisual();
        }
        else if (photonView != null && photonView.InstantiationData != null && photonView.InstantiationData.Length >= 1)
        {
            // 兼容旧版本，只有金币数量
            coinAmount = (int)photonView.InstantiationData[0];
            scatterSeed = GetFallbackSeed(); // 生成备用种子
            Debug.Log($"[金币初始化] 从网络数据获取（兼容模式）：金币数量={coinAmount}, 备用种子={scatterSeed}");
            UpdateVisual();
        }

        // 播放生成特效
        if (pickupEffect != null)
        {
            GameObject effect = Instantiate(pickupEffect, transform.position, Quaternion.identity);
            Destroy(effect, 1f);
        }

        // 修复：所有客户端都执行散布效果，确保视觉一致性
        ApplyInitialForce();
    }

    /// <summary>
    /// 应用初始弹射力
    /// </summary>
    private void ApplyInitialForce()
    {
        Rigidbody2D rb = GetComponent<Rigidbody2D>();
        if (rb != null)
        {
            // 使用网络同步的随机种子确保所有客户端散布效果一致
            int randomSeed = GetNetworkSyncedSeed();
            Random.InitState(randomSeed);
            
            // 随机方向弹射
            float angle = Random.Range(0f, 360f) * Mathf.Deg2Rad;
            Vector2 direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            float force = Random.Range(1f, 3f);

            rb.AddForce(direction * force, ForceMode2D.Impulse);
            
            Debug.Log($"[金币散布] 应用散布效果 - 种子: {randomSeed}, 角度: {angle * Mathf.Rad2Deg:F1}°, 力度: {force:F2}");

            // 2秒后停止物理运动，转为浮动效果
            StartCoroutine(DisablePhysicsAfterDelay());
        }
    }
    
    /// <summary>
    /// 获取网络同步的随机种子
    /// </summary>
    private int GetNetworkSyncedSeed()
    {
        // 如果有传递的散布种子，优先使用
        if (scatterSeed != 0)
        {
            return scatterSeed;
        }
        
        // 备用方案：基于位置和ViewID生成一致的随机种子
        return GetFallbackSeed();
    }
    
    /// <summary>
    /// 获取备用随机种子
    /// </summary>
    private int GetFallbackSeed()
    {
        Vector3 pos = transform.position;
        int seed = Mathf.RoundToInt(pos.x * 1000) + Mathf.RoundToInt(pos.y * 1000);
        
        // 如果是网络对象，添加ViewID确保唯一性
        if (photonView != null && photonView.ViewID != 0)
        {
            seed += photonView.ViewID;
        }
        else
        {
            // 本地对象使用时间戳
            seed += Mathf.RoundToInt(Time.time * 100);
        }
        
        return seed;
    }

    /// <summary>
    /// 延迟关闭物理效果
    /// </summary>
    private IEnumerator DisablePhysicsAfterDelay()
    {
        yield return new WaitForSeconds(1f);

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

            // 检查位置是否有效
            if (!IsValidPosition(transform.position) || !IsValidPosition(player.transform.position))
                continue;

            float distance = Vector2.Distance(transform.position, player.transform.position);

            if (distance <= magnetRange && distance > 0f)
            {
                isAttracted = true;
                playerTarget = player.transform;

                // 启用拖尾效果
                if (trailEffect != null)
                {
                    trailEffect.Play();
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

        // 计算距离和方向
        Vector3 targetPos = playerTarget.position;
        Vector3 currentPos = transform.position;
        Vector3 direction = targetPos - currentPos;
        float distance = direction.magnitude;

        // 检查距离是否有效
        if (distance < 0.01f)
        {
            // 已经到达玩家位置，触发拾取
            isAttracted = false;
            return;
        }

        // 防止除零和NaN
        if (distance > 0f && magnetRange > 0f)
        {
            direction.Normalize();

            // 计算移动速度
            float speedMultiplier = Mathf.Clamp01(1f - distance / magnetRange) + 1f;
            float currentMagnetSpeed = magnetSpeed * speedMultiplier;

            // 计算新位置
            Vector3 newPosition = currentPos + direction * currentMagnetSpeed * Time.deltaTime;

            // 验证新位置是否有效
            if (IsValidPosition(newPosition))
            {
                transform.position = newPosition;
            }
            else
            {
                // 位置无效，停止吸引
                isAttracted = false;
            }
        }
        else
        {
            isAttracted = false;
        }
    }

    /// <summary>
    /// 处理闪烁效果
    /// </summary>
    private void HandleBlinking()
    {
        if (timer <= blinkStart && coinSprite != null)
        {
            fadeTimer += Time.deltaTime * 5f;

            // 正弦波控制透明度
            Color c = coinSprite.color;
            c.a = Mathf.Abs(Mathf.Sin(fadeTimer));
            coinSprite.color = c;
        }
    }

    /// <summary>
    /// 验证位置是否有效
    /// </summary>
    private bool IsValidPosition(Vector3 position)
    {
        // 检查是否为NaN或无穷大
        if (float.IsNaN(position.x) || float.IsNaN(position.y) || float.IsNaN(position.z) ||
            float.IsInfinity(position.x) || float.IsInfinity(position.y) || float.IsInfinity(position.z))
        {
            return false;
        }

        // 检查位置是否在合理范围内
        const float maxDistance = 10000f;
        if (Mathf.Abs(position.x) > maxDistance ||
            Mathf.Abs(position.y) > maxDistance ||
            Mathf.Abs(position.z) > maxDistance)
        {
            return false;
        }

        return true;
    }

    /// <summary>
    /// 更新金币视觉效果
    /// </summary>
    private void UpdateVisual()
    {
        if (coinSprite == null) return;

        // 根据金币数量设置外观
        if (coinAmount < 10)
        {
            // 小额金币
            coinSprite.color = smallCoinColor;
            transform.localScale = smallCoinScale;
        }
        else if (coinAmount < 30)
        {
            // 中额金币
            coinSprite.color = mediumCoinColor;
            transform.localScale = mediumCoinScale;
        }
        else
        {
            // 大额金币
            coinSprite.color = largeCoinColor;
            transform.localScale = largeCoinScale;
        }

        // 更新物品名称
        gameObject.name = $"coin: {coinAmount}";
    }

        private void OnTriggerEnter2D(Collider2D other)
    {
        // 只处理玩家，忽略其他掉落物
        if (!other.CompareTag("Player")) return;
        
        Debug.Log($"[金币掉落] 触发检测: {other.name}, Tag: {other.tag}, Layer: {other.gameObject.layer}");
        Debug.Log($"[金币掉落] 状态: canBePickedUp={canBePickedUp}, coinAmount={coinAmount}, photonView={photonView != null}");
        
        if (!canBePickedUp) 
        {
            Debug.Log("[金币掉落] 不可拾取状态，跳过");
            return;
        }
        
        Debug.Log("[金币掉落] 检测到玩家标签匹配");
        
        // 新逻辑：任何玩家都可以拾取掉落物
        if (coinAmount > 0)
        {
            Debug.Log($"[金币掉落] 金币可拾取，数量: {coinAmount}，开始处理拾取");
            HandlePickup(other.gameObject);
        }
        else
        {
            Debug.Log($"[金币掉落] 金币已被拾取或无效: coinAmount={coinAmount}");
        }
    }

    /// <summary>
    /// 处理拾取逻辑
    /// </summary>
    private void HandlePickup(GameObject player)
    {
        if (!canBePickedUp) return;

        // 检查是否是网络对象
        if (photonView != null && photonView.ViewID != 0)
        {
            // 网络模式：任何玩家都可以拾取，但需要通过网络同步
            PhotonView playerPhotonView = player.GetComponent<PhotonView>();
            
            Debug.Log($"[金币掉落] 网络拾取检查：玩家 {player.name}, 是否主机: {PhotonNetwork.IsMasterClient}, 玩家PhotonView: {playerPhotonView != null}");
            
            if (playerPhotonView != null)
            {
                Debug.Log($"[金币掉落] 玩家PhotonView ID: {playerPhotonView.ViewID}, IsMine: {playerPhotonView.IsMine}");
                
                // 通过RPC通知所有客户端拾取
                photonView.RPC("PickupRPC", RpcTarget.All, playerPhotonView.ViewID);
                Debug.Log($"[金币掉落] 网络拾取RPC已发送：玩家 {player.name} (ViewID: {playerPhotonView.ViewID})");
            }
            else
            {
                Debug.LogWarning($"[金币掉落] 玩家 {player.name} 没有PhotonView组件");
                
                // 即使玩家没有PhotonView，但掉落物是网络对象，我们仍需要通过网络同步
                // 使用临时的RPC调用，传递玩家名称而不是ViewID
                photonView.RPC("PickupRPCByName", RpcTarget.All, player.name);
                Debug.Log($"[金币掉落] 使用玩家名称发送网络拾取RPC：{player.name}");
            }
        }
        else
        {
            // 本地模式：直接处理拾取
            Debug.Log("[金币掉落] 本地掉落物，直接处理拾取");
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
            AudioSource.PlayClipAtPoint(pickupSound, transform.position);
        }

        // 播放拾取特效
        if (pickupEffect != null)
        {
            GameObject effect = Instantiate(pickupEffect, transform.position, Quaternion.identity);
            Destroy(effect, 1f);
        }

        // 调用掉落系统处理拾取（本地版本）
        if (EnemyDropSystem.Instance != null)
        {
            EnemyDropSystem.Instance.HandleCoinPickupLocal(coinAmount);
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
        if (!canBePickedUp || coinAmount <= 0)
        {
            Debug.Log($"[金币掉落] RPC拾取被阻止：canBePickedUp={canBePickedUp}, coinAmount={coinAmount}");
            return;
        }

        // 立即设置为不可拾取，防止重复拾取
        canBePickedUp = false;
        
        // 获取玩家对象
        PhotonView playerView = PhotonView.Find(playerViewID);
        if (playerView == null) 
        {
            Debug.LogWarning($"[金币掉落] 找不到玩家视图ID: {playerViewID}");
            return;
        }

        GameObject player = playerView.gameObject;
        Debug.Log($"[金币掉落] 处理拾取RPC：玩家 {player.name} 拾取 {coinAmount} 金币");

        // 播放拾取音效
        if (pickupSound != null)
        {
            AudioSource.PlayClipAtPoint(pickupSound, transform.position);
        }

        // 播放拾取特效
        if (pickupEffect != null)
        {
            GameObject effect = Instantiate(pickupEffect, transform.position, Quaternion.identity);
            Destroy(effect, 1f);
        }

        // 🔥 修复：只有拾取者的客户端才添加金币
        // 检查当前客户端是否是拾取者
        if (playerView.IsMine)
        {
            // 只有拾取者的客户端添加金币
            if (EnemyDropSystem.Instance != null)
            {
                EnemyDropSystem.Instance.HandleCoinPickupLocal(coinAmount);
                Debug.Log($"[金币掉落] 拾取者获得金币: {coinAmount}");
            }
        }
        else
        {
            // 其他客户端只播放视觉效果，不添加金币
            Debug.Log($"[金币掉落] 非拾取者客户端，只播放视觉效果");
        }

        // 清空金币数量，防止再次拾取
        coinAmount = 0;

        // 禁用视觉效果
        if (coinSprite != null)
        {
            coinSprite.enabled = false;
        }

        // 禁用碰撞
        if (coinCollider != null)
        {
            coinCollider.enabled = false;
        }

        // 禁用拖尾效果
        if (trailEffect != null)
        {
            trailEffect.Stop();
        }

        // 确保对象仍然激活后再启动协程
        if (gameObject.activeInHierarchy)
        {
            // 主机负责销毁网络对象
            if (photonView != null && photonView.IsMine)
            {
                Debug.Log("[金币掉落] 主机销毁网络对象");
                StartCoroutine(DelayedDestroy());
            }
            else if (photonView == null)
            {
                Debug.Log("[金币掉落] 本地对象直接销毁");
                SafeDestroy();
            }
        }
        else
        {
            Debug.LogWarning("[金币掉落] 对象已不活跃，跳过销毁协程");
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
        if (!canBePickedUp || coinAmount <= 0)
        {
            Debug.Log($"[金币掉落] 名称RPC拾取被阻止：canBePickedUp={canBePickedUp}, coinAmount={coinAmount}");
            return;
        }

        // 立即设置为不可拾取，防止重复拾取
        canBePickedUp = false;
        
        Debug.Log($"[金币掉落] 处理名称拾取RPC：玩家 {playerName} 拾取 {coinAmount} 金币");

        // 播放拾取音效
        if (pickupSound != null)
        {
            AudioSource.PlayClipAtPoint(pickupSound, transform.position);
        }

        // 播放拾取特效
        if (pickupEffect != null)
        {
            GameObject effect = Instantiate(pickupEffect, transform.position, Quaternion.identity);
            Destroy(effect, 1f);
        }

        // 🔥 修复：只有本地玩家才添加金币
        // 检查拾取者是否是当前本地玩家
        PlayerController localPlayer = LocalPlayerHelper.GetLocalPlayer();
        if (localPlayer != null && localPlayer.name == playerName)
        {
            // 只有拾取者（本地玩家）才添加金币
            if (EnemyDropSystem.Instance != null)
            {
                EnemyDropSystem.Instance.HandleCoinPickup(coinAmount, gameObject);
                Debug.Log($"[金币掉落] 本地玩家拾取者获得金币: {coinAmount}");
            }
        }
        else
        {
            // 其他客户端只播放视觉效果，不添加金币
            Debug.Log($"[金币掉落] 非本地玩家拾取，当前客户端只播放视觉效果");
        }

        // 清空金币数量，防止再次拾取
        coinAmount = 0;

        // 禁用视觉效果
        if (coinSprite != null)
        {
            coinSprite.enabled = false;
        }

        // 禁用碰撞
        if (coinCollider != null)
        {
            coinCollider.enabled = false;
        }

        // 禁用拖尾效果
        if (trailEffect != null)
        {
            trailEffect.Stop();
        }

        // 主机负责销毁网络对象
        if (photonView != null && photonView.IsMine)
        {
            Debug.Log("[金币掉落] 主机销毁网络对象（名称RPC）");
            StartCoroutine(DelayedDestroy());
        }
        else if (photonView == null)
        {
            Debug.Log("[金币掉落] 本地对象直接销毁（名称RPC）");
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
        if (coinCollider != null)
        {
            coinCollider.enabled = true;
        }
    }

    /// <summary>
    /// 延迟销毁
    /// </summary>
    private IEnumerator DelayedDestroy()
    {
        yield return new WaitForSeconds(0.3f);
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
            // 发送金币数量
            stream.SendNext(coinAmount);
        }
        else
        {
            // 接收金币数量
            coinAmount = (int)stream.ReceiveNext();

            // 更新视觉效果
            UpdateVisual();
        }
    }





    /// <summary>
    /// 设置金币数量
    /// </summary>
    public void SetCoinAmount(int amount)
    {
        coinAmount = amount;
        UpdateVisual();
    }
}