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
        if (photonView != null && photonView.InstantiationData != null && photonView.InstantiationData.Length > 1)
        {
            coinAmount = (int)photonView.InstantiationData[0];
            UpdateVisual();
        }

        // 播放生成特效
        if (pickupEffect != null)
        {
            GameObject effect = Instantiate(pickupEffect, transform.position, Quaternion.identity);
            Destroy(effect, 1f);
        }

        // 初始弹射运动（网络模式需要检查权限，本地模式直接执行）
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
            float force = Random.Range(1f, 3f);

            rb.AddForce(direction * force, ForceMode2D.Impulse);

            // 2秒后停止物理运动，转为浮动效果
            StartCoroutine(DisablePhysicsAfterDelay());
        }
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
            rb.velocity = Vector2.zero;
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
        // 简化逻辑：金币数量>0就能拾取，或者是网络物体且属于自己
        if (coinAmount > 0)
        {
            Debug.Log("[金币掉落] 有金币数量，开始处理拾取");
            HandlePickup(other.gameObject);
        }
        else if (photonView != null && photonView.IsMine)
        {
            Debug.Log("[金币掉落] 网络掉落物主机，开始处理拾取");
            HandlePickup(other.gameObject);
        }
        else
        {
            Debug.Log($"[金币掉落] 不可拾取 - 无金币且非主机: coinAmount={coinAmount}, photonView={photonView != null}, IsMine={photonView?.IsMine}");
        }
    }

    /// <summary>
    /// 处理拾取逻辑
    /// </summary>
    private void HandlePickup(GameObject player)
    {
        if (!canBePickedUp) return;

        // 检查是否是有效的网络对象（有PhotonView且有ViewID）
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
                Debug.LogWarning("玩家没有PhotonView组件，使用本地拾取");
                HandleLocalPickup(player);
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
        // 获取玩家对象
        PhotonView playerView = PhotonView.Find(playerViewID);
        if (playerView == null) return;

        GameObject player = playerView.gameObject;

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

        // 调用掉落系统处理拾取
        if (EnemyDropSystem.Instance != null)
        {
            EnemyDropSystem.Instance.HandleCoinPickup(coinAmount, gameObject);
        }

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

        // 主机负责销毁
        if (photonView.IsMine)
        {
            // 延迟一小段时间再销毁，让特效和音效有时间播放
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