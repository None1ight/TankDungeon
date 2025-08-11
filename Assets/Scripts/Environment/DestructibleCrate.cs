using System.Collections;
using UnityEngine;
using Photon.Pun;

/// <summary>
/// 简化的可破坏箱子 - 被玩家子弹击中即销毁
/// 支持PUN2网络同步和销毁动画
/// </summary>
public class DestructibleCrate : MonoBehaviourPun, IPunObservable
{
    [Header("箱子属性")]
    public bool isDestroyed = false;
    
    [Header("掉落配置")]
    public GameObject coinDropPrefab;
    public GameObject healthDropPrefab;
    public int minCoinDrop = 30;
    public int maxCoinDrop = 60;
    public float coinDropChance = 0.8f; // 80%概率掉落金币
    public float healthDropChance = 0.1f; // 10%概率掉落生命
    
    [Header("动画设置")]
    public Animator crateAnimator;
    public string destroyTrigger = "destroyTrigger";
    public float destroyAnimationTime = 0.4f;
    
    [Header("视觉效果")]
    public GameObject destroyEffect;
    
    [Header("音效")]
    public AudioClip hitSound;
    public AudioClip destroySound;
    
    [Header("物理设置")]
    public bool canBeHitByBullets = true; // 是否可以被子弹击中
    
    // 内部变量
    protected SpriteRenderer spriteRenderer;
    protected Collider2D crateCollider;
    
    private void Awake()
    {
        // 获取组件
        spriteRenderer = GetComponent<SpriteRenderer>();
        crateCollider = GetComponent<Collider2D>();
        
        if (crateAnimator == null)
        {
            crateAnimator = GetComponent<Animator>();
        }
        
       /* // 简化网络配置：运行时生成的箱子统一使用本地模式
        if (photonView != null && photonView.ViewID == 0)
        {
            // 运行时生成的箱子，移除PhotonView避免网络错误
            Debug.Log($"[箱子配置] {gameObject.name} - 运行时生成，切换到本地模式");
            DestroyImmediate(photonView);
        }*/
        
        // 简化日志输出
       // string mode = (photonView != null && photonView.ViewID != 0) ? "网络模式" : "本地模式";
        // Debug.Log($"[箱子初始化] {gameObject.name} - {mode}");
    }
    
    protected virtual void Start()
    {
       // Debug.Log($"[可破坏箱子] 初始化完成: {gameObject.name}");
    }
    
    /// <summary>
    /// 子弹碰撞检测
    /// </summary>
    private void OnTriggerEnter2D(Collider2D other)
    {
        // 检查是否已被摧毁
        if (isDestroyed || !canBeHitByBullets) return;
        
        // 关键修复：只有主机处理碰撞检测
        if (PhotonNetwork.IsConnected && PhotonNetwork.InRoom)
        {
            if (!PhotonNetwork.IsMasterClient)
            {
                // 非主机直接返回，不处理碰撞
                return;
            }
        }
        
        // 检查是否是玩家的子弹
        Bullet bullet = other.GetComponent<Bullet>();
        if (bullet != null && IsPlayerBullet(bullet))
        {
            Debug.Log($"[箱子碰撞] 主机检测到玩家子弹击中箱子: {gameObject.name}");
            HandleBulletHit();
        }
    }
    
    /// <summary>
    /// 判断是否是玩家子弹
    /// </summary>
    private bool IsPlayerBullet(Bullet bullet)
    {
        // 检查子弹来源是否是玩家
        return bullet.bulletSource == Bullet.BulletSource.Player;
    }
    
    /// <summary>
    /// 处理子弹击中
    /// </summary>
    private void HandleBulletHit()
    {
        // 防止重复销毁
        if (isDestroyed) return;
        
        Debug.Log("[箱子销毁] 主机权威处理销毁");
        
        // 先发送测试RPC验证通信
        SendTestRPC();
        
        // 处理销毁
        ProcessMasterDestroy();
    }
    
    /// <summary>
    /// 主机处理销毁（包含掉落物生成和同步）
    /// </summary>
    private void ProcessMasterDestroy()
    {
        // 防止重复销毁
        if (isDestroyed) return;
        
        Debug.Log("[箱子销毁] 开始处理销毁流程");
        
        // 详细检查PhotonView状态
        bool hasPhotonView = photonView != null;
        bool hasValidViewID = hasPhotonView && photonView.ViewID != 0;
        bool isConnected = PhotonNetwork.IsConnected;
        bool inRoom = PhotonNetwork.InRoom;
        bool isMaster = PhotonNetwork.IsMasterClient;
        
        Debug.Log($"[箱子销毁] PhotonView状态检查:");
        Debug.Log($"  - hasPhotonView: {hasPhotonView}");
        Debug.Log($"  - ViewID: {(hasPhotonView ? photonView.ViewID.ToString() : "null")}");
        Debug.Log($"  - isConnected: {isConnected}");
        Debug.Log($"  - inRoom: {inRoom}");
        Debug.Log($"  - isMasterClient: {isMaster}");
        
        // 1. 先通知客户端执行视觉效果（在本地销毁之前）
        if (isConnected && inRoom && hasPhotonView && hasValidViewID)
        {
            Debug.Log($"[箱子销毁] 🚀 发送RPC通知客户端 - ViewID: {photonView.ViewID}");
            try
            {
                photonView.RPC("DestroyCrateVisualRPC", RpcTarget.Others);
                Debug.Log("[箱子销毁] ✅ RPC发送成功");
            }
            catch (System.Exception e)
            {
                Debug.LogError($"[箱子销毁] ❌ RPC发送失败: {e.Message}");
            }
        }
        else if (isConnected && inRoom)
        {
            // 备用方案：使用GameManager发送全局RPC
            Debug.Log($"[箱子销毁] 🔄 使用GameManager全局RPC同步 - 位置: {transform.position}");
            if (GameManager.Instance != null)
            {
                GameManager.Instance.DestroyBoxAtPosition(transform.position);
            }
            else
            {
                Debug.LogError("[箱子销毁] ❌ GameManager.Instance 为空");
            }
        }
        else
        {
            Debug.LogWarning($"[箱子销毁] ⚠️ 跳过RPC发送，原因: 连接={isConnected}, 房间={inRoom}, PhotonView={hasPhotonView}, ViewID有效={hasValidViewID}");
        }
        
        // 2. 本地销毁（包含掉落物生成）
        DestroyCrate();
    }
    
    /// <summary>
    /// 销毁箱子（本地调用，不涉及网络）
    /// </summary>
    protected virtual void DestroyCrate()
    {
        if (isDestroyed) return;
        
        isDestroyed = true;
        
        Debug.Log($"[箱子销毁] {gameObject.name} 开始销毁");
        
        // 播放击中音效
        if (hitSound != null)
        {
            AudioSource.PlayClipAtPoint(hitSound, transform.position, 0.7f);
        }
        
        // 禁用碰撞器，防止重复触发
        if (crateCollider != null)
        {
            crateCollider.enabled = false;
        }
        
        // 播放销毁动画
        if (crateAnimator != null && !string.IsNullOrEmpty(destroyTrigger))
        {
            crateAnimator.SetTrigger(destroyTrigger);
            Debug.Log($"[箱子动画] 触发销毁动画: {destroyTrigger}");
        }
        
        // 等待动画播放完成后执行最终销毁
        StartCoroutine(FinalDestroy());
    }
    
    /// <summary>
    /// 最终销毁协程
    /// </summary>
    private IEnumerator FinalDestroy()
    {
        // 等待动画播放完成
        yield return new WaitForSeconds(destroyAnimationTime);
        
        // 播放销毁音效
        if (destroySound != null)
        {
            AudioSource.PlayClipAtPoint(destroySound, transform.position);
        }
        
        // 播放销毁特效
        if (destroyEffect != null)
        {
            GameObject effect = Instantiate(destroyEffect, transform.position, Quaternion.identity);
            Destroy(effect, 2f);
        }
        
        // 生成掉落物（只有主机生成，避免重复）
        bool shouldGenerateDrops = false;
        if (PhotonNetwork.IsConnected && PhotonNetwork.InRoom)
        {
            // 网络模式：只有主机生成掉落物
            shouldGenerateDrops = PhotonNetwork.IsMasterClient;
        }
        else
        {
            // 单机模式：直接生成
            shouldGenerateDrops = true;
        }
        
        if (shouldGenerateDrops)
        {
            Debug.Log("[箱子掉落] 主机生成掉落物");
            GenerateDrops();
        }
        else
        {
            Debug.Log("[箱子掉落] 客户端跳过掉落物生成");
        }
        
        // 隐藏视觉效果
        if (spriteRenderer != null)
        {
            spriteRenderer.enabled = false;
        }
        
        // 延迟销毁游戏对象
        yield return new WaitForSeconds(0.5f);
        
        // 安全销毁GameObject
        SafeDestroy();
    }
    
    /// <summary>
    /// 客户端最终销毁协程（不生成掉落物）
    /// </summary>
    private IEnumerator FinalDestroyClientSide()
    {
        // 等待动画播放完成
        yield return new WaitForSeconds(destroyAnimationTime);
        
        Debug.Log($"[箱子销毁] 客户端动画播放完成，开始最终销毁: {gameObject.name}");
        
        // 播放销毁音效（与主机时机一致）
        if (destroySound != null)
        {
            AudioSource.PlayClipAtPoint(destroySound, transform.position);
        }
        
        // 播放销毁特效（与主机时机一致）
        if (destroyEffect != null)
        {
            GameObject effect = Instantiate(destroyEffect, transform.position, Quaternion.identity);
            Destroy(effect, 2f);
        }
        
        // 客户端不生成掉落物，直接隐藏和销毁
        
        // 隐藏视觉效果
        if (spriteRenderer != null)
        {
            spriteRenderer.enabled = false;
            Debug.Log("[箱子销毁] 客户端隐藏sprite");
        }
        
        // 延迟销毁游戏对象
        yield return new WaitForSeconds(0.5f);
        
        // 安全销毁GameObject
        SafeDestroy();
    }
    
    /// <summary>
    /// 安全销毁GameObject
    /// </summary>
    private void SafeDestroy()
    {
        try
        {
            // 详细检查网络组件状态
            bool hasPhotonView = photonView != null;
            bool hasValidViewID = hasPhotonView && photonView.ViewID != 0;
            bool isNetworkConnected = PhotonNetwork.IsConnected && PhotonNetwork.InRoom;
            bool isMine = hasPhotonView && photonView.IsMine;
            
            Debug.Log($"[箱子销毁] 销毁状态检查: hasPhotonView={hasPhotonView}, hasValidViewID={hasValidViewID}, isNetworkConnected={isNetworkConnected}, isMine={isMine}");
            
            // 必须同时满足所有条件才使用网络销毁：有PhotonView、有效ViewID、网络连接、并且是自己的对象
            if (hasPhotonView && hasValidViewID && isNetworkConnected && isMine)
            {
                Debug.Log($"[箱子销毁] 使用网络销毁: {gameObject.name} (ViewID: {photonView.ViewID})");
                try
                {
                    PhotonNetwork.Destroy(gameObject);
                }
                catch (System.Exception netDestroyError)
                {
                    Debug.LogError($"[箱子销毁] 网络销毁失败: {netDestroyError.Message}，改用本地销毁");
                    Destroy(gameObject);
                }
            }
            else
            {
                // 本地销毁（单人模式、没有PhotonView、ViewID为0等情况）
                string reason = !hasPhotonView ? "无PhotonView" : 
                               !hasValidViewID ? "ViewID无效" : 
                               !isNetworkConnected ? "网络未连接" : 
                               !isMine ? "非本地对象" : "未知原因";
                Debug.Log($"[箱子销毁] 使用本地销毁: {gameObject.name} (原因: {reason})");
                Destroy(gameObject);
            }
        }
        catch (System.Exception e)
        {
            Debug.LogError($"[箱子销毁] 销毁失败: {e.Message}，强制本地销毁");
            if (gameObject != null)
            {
                Destroy(gameObject);
            }
        }
    }
    
    /// <summary>
    /// 生成掉落物
    /// </summary>
    protected virtual void GenerateDrops()
    {
        Vector3 dropPosition = transform.position;
        Debug.Log($"[箱子掉落] 开始生成掉落物：{gameObject.name} 位置: {dropPosition}，网络状态：连接={PhotonNetwork.IsConnected}，房间={PhotonNetwork.InRoom}，主机={PhotonNetwork.IsMasterClient}");
        
        // 金币掉落
        float coinRoll = Random.value;
        Debug.Log($"[箱子掉落] 金币掉落检查：随机值={coinRoll:F3}，掉落概率={coinDropChance:F3}，结果={coinRoll <= coinDropChance}");
        if (coinRoll <= coinDropChance)
        {
            int coinAmount = Random.Range(minCoinDrop, maxCoinDrop + 1);
            Debug.Log($"[箱子掉落] 开始生成金币：数量={coinAmount}");
            GenerateCoinDrop(dropPosition, coinAmount);
        }
        
        // 生命掉落
        float healthRoll = Random.value;
        Debug.Log($"[箱子掉落] 生命掉落检查：随机值={healthRoll:F3}，掉落概率={healthDropChance:F3}，结果={healthRoll <= healthDropChance}");
        if (healthRoll <= healthDropChance)
        {
            Debug.Log("[箱子掉落] 开始生成生命");
            GenerateHealthDrop(dropPosition);
        }
        
        Debug.Log($"[箱子掉落] ✅ 掉落物生成流程完成：{gameObject.name}");
    }
    
    /// <summary>
    /// 生成金币掉落
    /// </summary>
    protected void GenerateCoinDrop(Vector3 position, int amount)
    {
        // 先检查预制体是否存在
        GameObject prefabCheck = Resources.Load<GameObject>("Prefabs/DropItem/CoinDrop");
        if (prefabCheck == null)
        {
            Debug.LogWarning("[箱子掉落] 跳过金币生成：找不到预制体路径 Prefabs/DropItem/CoinDrop");
            return;
        }
        
        // 检查是否在网络环境中
        if (PhotonNetwork.IsConnected && PhotonNetwork.InRoom)
        {
            Debug.Log($"[箱子掉落] 主机网络生成金币：位置 {position}, 数量 {amount}");
            // 网络模式：主机使用PhotonNetwork.Instantiate生成同步的掉落物
            GenerateNetworkCoinDrop(position, amount);
        }
        else
        {
            Debug.Log($"[箱子掉落] 单机模式生成金币：位置 {position}, 数量 {amount}");
            // 单机模式：使用本地Instantiate
            GenerateLocalCoinDrop(position, amount);
        }
    }
    
    /// <summary>
    /// 生成网络同步金币掉落
    /// </summary>
    private void GenerateNetworkCoinDrop(Vector3 position, int amount)
    {
        // 检查网络状态
        if (!PhotonNetwork.IsConnected || !PhotonNetwork.InRoom)
        {
            Debug.LogWarning("[箱子掉落] 网络未连接，使用本地模式生成金币");
            GenerateLocalCoinDrop(position, amount);
            return;
        }

        try
        {
            Debug.Log($"[箱子掉落] 开始网络金币生成：位置 {position}，数量 {amount}");

            // 生成随机种子用于同步散布效果
            int scatterSeed = Random.Range(1000, 9999);
            
            // 使用网络实例化，传递金币数量和散布种子
            GameObject coinObj = PhotonNetwork.Instantiate(
                "Prefabs/DropItem/CoinDrop", 
                position, 
                Quaternion.identity,
                0,
                new object[] { amount, scatterSeed }  // 传递金币数量和散布种子
            );
            
            Debug.Log($"[箱子掉落] PhotonNetwork.Instantiate 调用完成，返回对象: {(coinObj != null ? coinObj.name : "null")}，散布种子: {scatterSeed}");
            
            // 金币数量已通过InstantiationData传递，不需要再单独设置
            if (coinObj != null)
            {
                Debug.Log($"[箱子掉落] ✅ 网络金币生成成功: {coinObj.name} 位置: {position} 数量: {amount} ViewID: {coinObj.GetComponent<PhotonView>()?.ViewID}");
            }
            else
            {
                Debug.LogError("[箱子掉落] ❌ PhotonNetwork.Instantiate 返回 null，预制体可能没有正确配置");
            }
        }
        catch (System.Exception e)
        {
            Debug.LogError($"[箱子掉落] ❌ 网络金币生成异常: {e.Message}\n堆栈: {e.StackTrace}");
        }
    }
    
    /// <summary>
    /// 生成本地金币掉落
    /// </summary>
    private void GenerateLocalCoinDrop(Vector3 position, int amount)
    {
        // 使用Resources加载金币掉落预制体
        if (coinDropPrefab == null)
        {
            coinDropPrefab = Resources.Load<GameObject>("Prefabs/DropItem/CoinDrop");
            if(!coinDropPrefab)
            {
                Debug.LogError("无法加载金币掉落预制体: Prefabs/DropItem/CoinDrop");
                return;
            }
        }
        
        // 本地实例化金币掉落物
        GameObject coinObj = Instantiate(coinDropPrefab, position, Quaternion.identity);
        Debug.Log($"[箱子掉落] 本地金币掉落物生成: {coinObj.name} 位置: {position}");
        
        // 设置金币数量
        CoinDropItem coinItem = coinObj.GetComponent<CoinDropItem>();
        if (coinItem != null)
        {
            Debug.Log($"[箱子掉落] 设置金币数量: {amount}");
            coinItem.SetCoinAmount(amount);
        }
        else
        {
            Debug.LogError("[箱子掉落] 金币掉落物缺少CoinDropItem组件！");
        }
    }
    
    /// <summary>
    /// 生成生命掉落
    /// </summary>
    protected void GenerateHealthDrop(Vector3 position)
    {
        // 先检查预制体是否存在
        GameObject prefabCheck = Resources.Load<GameObject>("Prefabs/DropItem/HealthDropItem");
        if (prefabCheck == null)
        {
            Debug.LogWarning("[箱子掉落] 跳过生命生成：找不到预制体路径 Prefabs/DropItem/HealthDropItem");
            return;
        }
        
        // 检查是否在网络环境中
        if (PhotonNetwork.IsConnected && PhotonNetwork.InRoom)
        {
            Debug.Log($"[箱子掉落] 主机网络生成生命：位置 {position}");
            // 网络模式：主机使用PhotonNetwork.Instantiate生成同步的掉落物
            GenerateNetworkHealthDrop(position);
        }
        else
        {
            Debug.Log($"[箱子掉落] 单机模式生成生命：位置 {position}");
            // 单机模式：使用本地Instantiate
            GenerateLocalHealthDrop(position);
        }
    }
    
    /// <summary>
    /// 生成网络同步生命掉落
    /// </summary>
    private void GenerateNetworkHealthDrop(Vector3 position)
    {
        // 检查网络状态
        if (!PhotonNetwork.IsConnected || !PhotonNetwork.InRoom)
        {
            Debug.LogWarning("[箱子掉落] 网络未连接，使用本地模式生成生命");
            GenerateLocalHealthDrop(position);
            return;
        }

        try
        {
            Debug.Log($"[箱子掉落] 开始网络生命生成：位置 {position}");

            // 使用网络实例化生命掉落物（预制体检查已在上层完成）
            GameObject healthObj = PhotonNetwork.Instantiate(
                "Prefabs/DropItem/HealthDropItem", 
                position, 
                Quaternion.identity
            );
            
            Debug.Log($"[箱子掉落] PhotonNetwork.Instantiate 调用完成，返回对象: {(healthObj != null ? healthObj.name : "null")}");
            
            if (healthObj != null)
            {
                Debug.Log($"[箱子掉落] ✅ 网络生命生成成功: {healthObj.name} 位置: {position} ViewID: {healthObj.GetComponent<PhotonView>()?.ViewID}");
            }
            else
            {
                Debug.LogError("[箱子掉落] ❌ PhotonNetwork.Instantiate 返回 null，预制体可能没有正确配置");
            }
        }
        catch (System.Exception e)
        {
            Debug.LogError($"[箱子掉落] ❌ 网络生命生成异常: {e.Message}\n堆栈: {e.StackTrace}");
        }
    }
    
    /// <summary>
    /// 生成本地生命掉落
    /// </summary>
    private void GenerateLocalHealthDrop(Vector3 position)
    {
        // 使用Resources加载生命掉落预制体
        if (healthDropPrefab == null)
        {
            healthDropPrefab = Resources.Load<GameObject>("Prefabs/DropItem/HealthDropItem");
            if(healthDropPrefab == null)
            {
                Debug.LogError("无法加载生命掉落预制体: Prefabs/DropItem/HealthDropItem");
                return;
            }
        }
        
        // 本地实例化生命掉落物
        GameObject healthObj = Instantiate(healthDropPrefab, position, Quaternion.identity);
        Debug.Log($"[箱子掉落] 本地生命掉落物生成: {healthObj.name} 位置: {position}");
    }
    
    /// <summary>
    /// 客户端请求销毁RPC - 只有主机接收
    /// </summary>
    [PunRPC]
    private void RequestDestroyCrateRPC()
    {
        // 只有主机处理这个请求
        if (PhotonNetwork.IsMasterClient)
        {
            Debug.Log($"[箱子同步] 主机收到客户端销毁请求");
            
            // 防止重复销毁
            if (!isDestroyed)
            {
                // 主机处理销毁和掉落物生成
                ProcessMasterDestroy();
            }
        }
    }
    
    /// <summary>
    /// 客户端请求销毁RPC（带射击者ID）- 只有主机接收
    /// </summary>
    [PunRPC]
    private void RequestDestroyCrateFromClient(int shooterID)
    {
        // 只有主机处理这个请求
        if (PhotonNetwork.IsMasterClient)
        {
            Debug.Log($"[箱子同步] 主机收到客户端销毁请求，射击者ID: {shooterID}");
            
            // 防止重复销毁
            if (!isDestroyed)
            {
                // 主机处理销毁和掉落物生成
                ProcessMasterDestroy();
            }
        }
    }
    
    /// <summary>
    /// 广播销毁箱子RPC - 所有客户端接收
    /// </summary>
    [PunRPC]
    private void DestroyCrateRPC()
    {
        Debug.Log($"[箱子同步] 收到销毁广播RPC: {gameObject.name}");
        
        // 防止重复销毁
        if (!isDestroyed)
        {
            // 客户端只执行视觉效果，主机执行完整销毁
            if (PhotonNetwork.IsMasterClient)
            {
                DestroyCrate(); // 主机执行完整销毁（包含掉落物）
            }
            else
            {
                DestroyCrateVisualOnly(); // 客户端只执行视觉效果
            }
        }
    }
    
    /// <summary>
    /// 客户端视觉效果RPC - 只有客户端执行，不生成掉落物
    /// </summary>
    [PunRPC]
    private void DestroyCrateVisualRPC()
    {
        Debug.Log($"[箱子同步] ✅ 客户端收到视觉效果RPC: {gameObject.name}，当前isDestroyed={isDestroyed}");
        
        // 客户端只执行视觉效果，不生成掉落物
        DestroyCrateVisualOnly();
    }

    /// <summary>
    /// 客户端销毁箱子位置RPC - 只有客户端执行，不生成掉落物
    /// </summary>
    [PunRPC]
    private void DestroyBoxAtPositionRPC(float x, float y, float z)
    {
        Debug.Log($"[箱子同步] ✅ 客户端收到销毁位置RPC: {gameObject.name}，位置: ({x}, {y}, {z})");
        // 客户端只执行视觉效果，不生成掉落物
        DestroyCrateVisualOnly();
    }
    
    /// <summary>
    /// 客户端接收销毁命令（由GameManager全局RPC调用）
    /// </summary>
    public void ClientReceiveDestroyCommand()
    {
        Debug.Log($"[箱子同步] 客户端通过GameManager接收销毁命令: {gameObject.name}");
        DestroyCrateVisualOnly();
    }
    
    /// <summary>
    /// 客户端视觉效果（不包含掉落物生成）
    /// </summary>
    private void DestroyCrateVisualOnly()
    {
        if (isDestroyed) 
        {
            Debug.Log($"[箱子销毁] 客户端跳过重复销毁: {gameObject.name}");
            return;
        }
        
        isDestroyed = true;
        Debug.Log($"[箱子销毁] ✅ 客户端开始执行视觉效果: {gameObject.name}");
        
        // 播放击中音效（立即播放）
        if (hitSound != null)
        {
            AudioSource.PlayClipAtPoint(hitSound, transform.position, 0.7f);
        }
        
        // 禁用碰撞
        if (crateCollider != null)
        {
            crateCollider.enabled = false;
        }
        
        // 播放销毁动画
        if (crateAnimator != null && !string.IsNullOrEmpty(destroyTrigger))
        {
            crateAnimator.SetTrigger(destroyTrigger);
            Debug.Log($"[箱子动画] 客户端触发销毁动画: {destroyTrigger}");
        }
        
        // 注意：销毁音效和特效移到FinalDestroyClientSide中播放，与主机时机一致
        
        // 客户端不生成掉落物！
        Debug.Log("[箱子掉落] 客户端跳过掉落物生成");
        
        // 注意：不要立即隐藏sprite，让动画正常播放
        // sprite会在FinalDestroyClientSide协程中延迟隐藏
        
        // 启动销毁协程（等待动画播放完成后再隐藏和销毁）
        StartCoroutine(FinalDestroyClientSide());
    }
    
    /// <summary>
    /// 测试RPC通信是否正常
    /// </summary>
    [PunRPC]
    private void TestRPC(string message)
    {
        Debug.Log($"[测试RPC] ✅ 收到测试消息: {message} - 箱子: {gameObject.name}");
    }
    
    /// <summary>
    /// 发送测试RPC
    /// </summary>
    private void SendTestRPC()
    {
        if (PhotonNetwork.IsConnected && PhotonNetwork.InRoom && photonView != null && photonView.ViewID != 0)
        {
            Debug.Log($"[测试RPC] 🚀 发送测试RPC - ViewID: {photonView.ViewID}");
            photonView.RPC("TestRPC", RpcTarget.Others, $"来自主机的测试消息 - 时间: {Time.time:F2}");
        }
    }
    
    /// <summary>
    /// 网络同步 - 运行时生成的箱子不需要实时同步
    /// </summary>
    public void OnPhotonSerializeView(PhotonStream stream, PhotonMessageInfo info)
    {
        // 运行时生成的箱子使用本地模式，不需要网络同步
        // 保留此方法仅为满足IPunObservable接口要求
    }
    
    /*
    /// <summary>
    /// 调试信息
    /// </summary>
    private void OnDrawGizmosSelected()
    {
        // 绘制箱子的碰撞范围
        if (crateCollider != null)
        {
            Gizmos.color = isDestroyed ? Color.red : Color.green;
            Gizmos.DrawWireCube(transform.position, crateCollider.bounds.size);
        }

        // 显示状态信息（编辑器模式下可见）
        #if UNITY_EDITOR
        UnityEditor.Handles.Label(transform.position + Vector3.up * 1f,
            $"状态: {(isDestroyed ? "已摧毁" : "完好")}\n动画时间: {destroyAnimationTime}s");
        #endif
    }*/
}