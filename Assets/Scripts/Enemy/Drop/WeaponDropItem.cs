using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Photon.Pun;

/// <summary>
/// 武器掉落物品 - 处理可拾取的武器掉落物
/// </summary>
public class WeaponDropItem : MonoBehaviourPun, IPunObservable
{
    [Header("掉落物设置")]
    public float floatAmplitude = 0.2f;      // 上下浮动幅度
    public float floatSpeed = 1.0f;          // 浮动速度
    public float rotationSpeed = 30f;        // 旋转速度
    public float lifeTime = 20f;             // 存在时间
    public float blinkStart = 5f;            // 开始闪烁的剩余时间

    [Header("视觉效果")]
    public SpriteRenderer itemSprite;
    public GameObject pickupEffect;
    public Color highlightColor = Color.yellow;

    [Header("音效")]
    public AudioClip pickupSound;
    public AudioClip appearSound;

    // 内部变量
    private string weaponID;
    private float initialY;
    private float timer;
    private float fadeTimer;
    private Vector3 initialScale;
    private Collider2D itemCollider;

    // 拾取检测
    private bool canBePickedUp = false;
    private float pickupDelay = 1f;

    [Header("生命周期")]
    public float lifetime = 30f; // 掉落物生存时间
    private float spawnTime;
    private bool isDestroying = false; // 防止重复销毁

    private void Awake()
    {
        // 获取组件
        if (itemSprite == null)
        {
            itemSprite = GetComponentInChildren<SpriteRenderer>();
        }

        itemCollider = GetComponent<Collider2D>();

        // 记录初始位置
        initialY = transform.position.y;
        initialScale = transform.localScale;

        // 设置参数
        timer = lifeTime;

        // 禁用碰撞器一段时间，防止生成后立即拾取
        if (itemCollider != null)
        {
            itemCollider.enabled = false;
        }

        // 延迟启用拾取
        StartCoroutine(EnablePickup());
    }

    private void Start()
    {
        spawnTime = Time.time;

        // 播放生成音效
        if (appearSound != null)
        {
            AudioSource.PlayClipAtPoint(appearSound, transform.position);
        }

        // 尝试从Photon实例化数据中获取信息（网络模式）
        if (photonView != null && photonView.InstantiationData != null && photonView.InstantiationData.Length > 1)
        {
            weaponID = (string)photonView.InstantiationData[0];
            UpdateVisual();
            Debug.Log($"[武器掉落] 从网络数据设置武器ID: {weaponID}");
        }
        else
        {
            Debug.Log($"[武器掉落] 网络数据不可用，photonView: {photonView != null}, 等待SetWeaponID调用");
        }

        // 播放生成特效
        if (pickupEffect != null)
        {
            GameObject effect = Instantiate(pickupEffect, transform.position, Quaternion.identity);
            Destroy(effect, 2f);
        }
    }

    private void Update()
    {
        // 防止在销毁过程中继续执行
        if (isDestroying) return;

        try
        {
            // 检查超时销毁
            if (Time.time - spawnTime > lifetime)
            {
                StartDestroy();
                return;
            }

            // 上下浮动效果
            float newY = initialY + Mathf.Sin(Time.time * floatSpeed) * floatAmplitude;
            transform.position = new Vector3(transform.position.x, newY, transform.position.z);

            // 缓慢旋转
            transform.Rotate(Vector3.forward, rotationSpeed * Time.deltaTime);

            // 更新计时器
            timer -= Time.deltaTime;

            // 处理闪烁
            HandleBlinking();

            // 超时销毁（使用timer作为主要检查）
            if (timer <= 0)
            {
                StartDestroy();
            }
        }
        catch (System.Exception e)
        {
            Debug.LogError($"WeaponDropItem Update错误: {e.Message}");
            // 发生错误时安全销毁
            StartDestroy();
        }
    }

    /// <summary>
    /// 更新掉落物行为（原Update中的逻辑）
    /// </summary>
    private void UpdateDropItemBehavior()
    {
        // 检查组件是否存在
        if (transform == null) return;

        // 简单的上下浮动效果
        if (canBePickedUp)
        {
            float bobOffset = Mathf.Sin(Time.time * 2f) * 0.1f;
            Vector3 pos = transform.position;
            pos.y += bobOffset * Time.deltaTime;
            transform.position = pos;
        }

        // 旋转效果
        if (transform != null)
        {
            transform.Rotate(0, 0, 90f * Time.deltaTime);
        }
    }

    /// <summary>
    /// 处理闪烁效果
    /// </summary>
    private void HandleBlinking()
    {
        if (timer <= blinkStart)
        {
            fadeTimer += Time.deltaTime * 5f;

            // 正弦波控制透明度
            if (itemSprite != null)
            {
                Color c = itemSprite.color;
                c.a = Mathf.Abs(Mathf.Sin(fadeTimer));
                itemSprite.color = c;
            }
        }
    }

    /// <summary>
    /// 更新掉落物视觉效果
    /// </summary>
    private void UpdateVisual()
    {
        if (string.IsNullOrEmpty(weaponID)) return;

        if (WeaponUpgradeSystem.Instance != null)
        {
            WeaponData weaponData = WeaponUpgradeSystem.Instance.GetWeaponData(weaponID);
            if (weaponData != null && weaponData.weaponIcon != null && itemSprite != null)
            {
                itemSprite.sprite = weaponData.weaponIcon;

                // 更新物品名称
                gameObject.name = $"掉落物: {weaponData.weaponName}";
            }
        }
    }

        private void OnTriggerEnter2D(Collider2D other)
    {
        // 只处理玩家，忽略其他掉落物
        if (!other.CompareTag("Player")) return;
        
        Debug.Log($"[武器掉落] 触发检测: {other.name}, Tag: {other.tag}, Layer: {other.gameObject.layer}");
        Debug.Log($"[武器掉落] 状态: canBePickedUp={canBePickedUp}, weaponID={weaponID}, photonView={photonView != null}");
        
        if (!canBePickedUp) 
        {
            Debug.Log("[武器掉落] 不可拾取状态，跳过");
            return;
        }
        
        if (string.IsNullOrEmpty(weaponID))
        {
            Debug.LogWarning("[武器掉落] weaponID为空，无法拾取");
            return;
        }
        
        Debug.Log("[武器掉落] 检测到玩家标签匹配");
        
        // 最终简化逻辑：只要有武器ID就能拾取，或者是网络物体且属于自己
        if (!string.IsNullOrEmpty(weaponID))
        {
            Debug.Log("[武器掉落] 有武器ID，开始处理拾取");
            HandlePickup(other.gameObject);
        }
        else if (photonView != null && photonView.IsMine)
        {
            Debug.Log("[武器掉落] 网络掉落物主机，开始处理拾取");
            HandlePickup(other.gameObject);
        }
        else
        {
            Debug.Log($"[武器掉落] 不可拾取 - 无武器ID且非主机: weaponID='{weaponID}', photonView={photonView != null}, IsMine={photonView?.IsMine}");
        }
    }

        /// <summary>
    /// 处理拾取逻辑
    /// </summary>
    private void HandlePickup(GameObject player)
    {
        if (!canBePickedUp || string.IsNullOrEmpty(weaponID)) return;
        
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
                HandleLocalPickup(player);
            }
        }
        else
        {
            // 本地模式：直接处理拾取
            Debug.Log("[武器掉落] 本地掉落物，直接处理拾取");
            HandleLocalPickup(player);
        }
    }

        /// <summary>
    /// 本地拾取处理
    /// </summary>
    private void HandleLocalPickup(GameObject player)
    {
        if (isDestroying) return;
        
        // 防止重复拾取
        canBePickedUp = false;
        
        try
        {
            // 播放拾取音效
            if (pickupSound != null)
            {
                AudioSource.PlayClipAtPoint(pickupSound, transform.position, 0.7f);
            }
            
            // 播放拾取特效
            if (pickupEffect != null)
            {
                GameObject effect = Instantiate(pickupEffect, transform.position, Quaternion.identity);
                Destroy(effect, 1f);
            }
            
            // 调用掉落系统处理拾取
            if (EnemyDropSystem.Instance != null && !string.IsNullOrEmpty(weaponID))
            {
                EnemyDropSystem.Instance.HandleWeaponPickupLocal(weaponID);
            }
            
            // 安全销毁
            StartDestroy();
        }
        catch (System.Exception e)
        {
            Debug.LogError($"处理武器拾取时出错: {e.Message}");
            StartDestroy();
        }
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
            Destroy(effect, 2f);
        }

        // 调用掉落系统处理拾取
        if (EnemyDropSystem.Instance != null)
        {
            EnemyDropSystem.Instance.HandleWeaponPickup(weaponID, gameObject);
        }

        // 禁用视觉效果
        if (itemSprite != null)
        {
            itemSprite.enabled = false;
        }

        // 禁用碰撞
        if (itemCollider != null)
        {
            itemCollider.enabled = false;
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
        Debug.Log($"[武器掉落] 开始拾取延迟，等待时间: {pickupDelay}秒");
        yield return new WaitForSeconds(pickupDelay);
        
        canBePickedUp = true;
        if (itemCollider != null)
        {
            itemCollider.enabled = true;
            Debug.Log($"[武器掉落] 拾取已启用，碰撞器已启用");
        }
        else
        {
            Debug.LogError("[武器掉落] itemCollider为空，无法启用碰撞器！");
        }
        
        // 播放视觉提示
        StartCoroutine(PickupAvailableEffect());
    }

    /// <summary>
    /// 拾取可用的视觉提示
    /// </summary>
    private IEnumerator PickupAvailableEffect()
    {
        if (itemSprite != null)
        {
            // 保存原始颜色
            Color originalColor = itemSprite.color;

            // 短暂高亮
            itemSprite.color = highlightColor;

            // 缩放效果 - 使用Unity原生方法替代LeanTween
            float duration = 0.2f;
            float elapsed = 0;

            // 放大
            while (elapsed < duration)
            {
                float t = elapsed / duration;
                transform.localScale = Vector3.Lerp(initialScale, initialScale * 1.2f, t);
                elapsed += Time.deltaTime;
                yield return null;
            }

            // 确保达到目标大小
            transform.localScale = initialScale * 1.2f;

            yield return new WaitForSeconds(0.2f);

            // 缩小
            elapsed = 0;
            while (elapsed < duration)
            {
                float t = elapsed / duration;
                transform.localScale = Vector3.Lerp(initialScale * 1.2f, initialScale, t);
                elapsed += Time.deltaTime;
                yield return null;
            }

            // 确保恢复原始大小
            transform.localScale = initialScale;

            // 恢复原始颜色
            itemSprite.color = originalColor;
        }
    }

    /// <summary>
    /// 延迟销毁
    /// </summary>
    private IEnumerator DelayedDestroy()
    {
        yield return new WaitForSeconds(0.5f);
        PhotonNetwork.Destroy(gameObject);
    }

    /// <summary>
    /// 安全销毁方法
    /// </summary>
    private void StartDestroy()
    {
        if (isDestroying) return;

        isDestroying = true;

        try
        {
            // 播放消失特效
            if (pickupEffect != null)
            {
                GameObject effect = Instantiate(pickupEffect, transform.position, Quaternion.identity);
                Destroy(effect, 1f);
            }

            // 网络销毁或本地销毁
            if (photonView != null && PhotonNetwork.IsConnected && photonView.IsMine)
            {
                PhotonNetwork.Destroy(gameObject);
            }
            else
            {
                Destroy(gameObject);
            }
        }
        catch (System.Exception e)
        {
            Debug.LogError($"销毁WeaponDropItem时出错: {e.Message}");
            // 强制销毁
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
            // 发送武器ID
            stream.SendNext(weaponID);
        }
        else
        {
            // 接收武器ID
            weaponID = (string)stream.ReceiveNext();

            // 更新视觉效果
            UpdateVisual();
        }
    }

        /// <summary>
    /// 设置武器ID（在实例化后调用）
    /// </summary>
    public void SetWeaponID(string id)
    {
        Debug.Log($"[武器掉落] SetWeaponID调用: {id}");
        weaponID = id;
        UpdateVisual();
        
        // 确保拾取功能启用（本地掉落物需要）
        if (!canBePickedUp)
        {
            Debug.Log("[武器掉落] 启用拾取功能");
            canBePickedUp = true;
            if (itemCollider != null)
            {
                itemCollider.enabled = true;
            }
        }
        Debug.Log($"[武器掉落] SetWeaponID完成: weaponID={weaponID}, canBePickedUp={canBePickedUp}");
    }
}