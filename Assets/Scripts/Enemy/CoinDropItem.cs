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
    public float floatAmplitude = 0.1f;        // 上下浮动幅度
    public float floatSpeed = 2.0f;            // 浮动速度
    public float spinSpeed = 90f;              // 旋转速度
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
    private float initialY;
    private float timer;
    private float fadeTimer;
    private bool isBlinking = false;
    private Collider2D coinCollider;
    private bool isAttracted = false;
    private Transform playerTarget;
    
    // 自动拾取
    private float autoPickupDelay = 0.5f;
    private bool canBePickedUp = false;
    
    private void Awake()
    {
        // 获取组件
        if (coinSprite == null)
        {
            coinSprite = GetComponentInChildren<SpriteRenderer>();
        }
        
        coinCollider = GetComponent<Collider2D>();
        
        // 记录初始位置
        initialY = transform.position.y;
        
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
        // 播放生成音效
        if (appearSound != null)
        {
            AudioSource.PlayClipAtPoint(appearSound, transform.position, 0.5f);
        }
        
        // 尝试从Photon实例化数据中获取信息
        if (photonView.InstantiationData != null && photonView.InstantiationData.Length > 1)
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
        
        // 初始弹射运动
        if (photonView.IsMine)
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
        
        // 记录新的初始高度
        initialY = transform.position.y;
    }
    
    private void Update()
    {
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
        // 否则上下浮动
        else if (GetComponent<Rigidbody2D>()?.isKinematic == true)
        {
            // 上下浮动效果
            float newY = initialY + Mathf.Sin(Time.time * floatSpeed) * floatAmplitude;
            transform.position = new Vector3(transform.position.x, newY, transform.position.z);
            
            // 缓慢旋转
            transform.Rotate(Vector3.forward, spinSpeed * Time.deltaTime);
        }
        
        // 更新计时器
        timer -= Time.deltaTime;
        
        // 处理闪烁
        HandleBlinking();
        
        // 超时销毁
        if (timer <= 0 && photonView.IsMine)
        {
            PhotonNetwork.Destroy(gameObject);
        }
    }
    
    /// <summary>
    /// 检查附近的玩家
    /// </summary>
    private void CheckForNearbyPlayers()
    {
        GameObject[] players = GameObject.FindGameObjectsWithTag("Player");
        
        foreach (GameObject player in players)
        {
            float distance = Vector2.Distance(transform.position, player.transform.position);
            
            if (distance <= magnetRange)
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
        // 计算方向
        Vector3 direction = (playerTarget.position - transform.position).normalized;
        
        // 逐渐增加速度
        float currentMagnetSpeed = magnetSpeed * (1f + (1f - Vector3.Distance(transform.position, playerTarget.position) / magnetRange));
        
        // 移动
        transform.position += direction * currentMagnetSpeed * Time.deltaTime;
    }
    
    /// <summary>
    /// 处理闪烁效果
    /// </summary>
    private void HandleBlinking()
    {
        if (timer <= blinkStart)
        {
            isBlinking = true;
            fadeTimer += Time.deltaTime * 5f;
            
            // 正弦波控制透明度
            if (coinSprite != null)
            {
                Color c = coinSprite.color;
                c.a = Mathf.Abs(Mathf.Sin(fadeTimer));
                coinSprite.color = c;
            }
        }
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
        gameObject.name = $"金币: {coinAmount}";
    }
    
    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!canBePickedUp) return;
        
        // 检查是否是玩家
        if (other.CompareTag("Player"))
        {
            // 如果是主机，处理拾取逻辑
            if (photonView.IsMine)
            {
                HandlePickup(other.gameObject);
            }
        }
    }
    
    /// <summary>
    /// 处理拾取逻辑
    /// </summary>
    private void HandlePickup(GameObject player)
    {
        // 通过RPC调用拾取函数
        photonView.RPC("PickupRPC", RpcTarget.All, player.GetPhotonView().ViewID);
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
        PhotonNetwork.Destroy(gameObject);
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
    /// 设置金币数量（在实例化后调用）
    /// </summary>
    public void SetCoinAmount(int amount)
    {
        coinAmount = amount;
        UpdateVisual();
    }
} 