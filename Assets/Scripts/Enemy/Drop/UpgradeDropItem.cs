using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Photon.Pun;

/// <summary>
/// 武器升级掉落物品 - 处理可拾取的武器升级配件
/// </summary>
public class UpgradeDropItem : MonoBehaviourPun, IPunObservable
{
    [Header("掉落物设置")]
    public float floatAmplitude = 0.15f;      // 上下浮动幅度
    public float floatSpeed = 1.2f;           // 浮动速度
    public float rotationSpeed = 45f;         // 旋转速度
    public float lifeTime = 25f;              // 存在时间
    public float blinkStart = 5f;             // 开始闪烁的剩余时间
    
    [Header("视觉效果")]
    public SpriteRenderer itemSprite;
    public GameObject pickupEffect;
    public Color highlightColor = new Color(0.8f, 1f, 0.8f); // 亮绿色
    
    [Header("音效")]
    public AudioClip pickupSound;
    public AudioClip appearSound;
    
    // 内部变量
    private string weaponID;
    private string upgradeName;
    private float initialY;
    private float timer;
    private float fadeTimer;
    private Vector3 initialScale;
    private Collider2D itemCollider;
    
    // 拾取检测
    private bool canBePickedUp = true;
    private float pickupDelay = 0.8f;
    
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
        // 播放生成音效
        if (appearSound != null)
        {
            AudioSource.PlayClipAtPoint(appearSound, transform.position);
        }
        
        // 尝试从Photon实例化数据中获取信息
        if (photonView.InstantiationData != null && photonView.InstantiationData.Length > 2)
        {
            weaponID = (string)photonView.InstantiationData[0];
            upgradeName = (string)photonView.InstantiationData[1];
            UpdateVisual();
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
        // 上下浮动效果
        float newY = initialY + Mathf.Sin(Time.time * floatSpeed) * floatAmplitude;
        transform.position = new Vector3(transform.position.x, newY, transform.position.z);
        
        // 缓慢旋转
        transform.Rotate(Vector3.forward, rotationSpeed * Time.deltaTime);
        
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
        if (string.IsNullOrEmpty(weaponID) || string.IsNullOrEmpty(upgradeName)) return;
        
        if (WeaponUpgradeSystem.Instance != null)
        {
            WeaponData weaponData = WeaponUpgradeSystem.Instance.GetWeaponData(weaponID);
            if (weaponData != null)
            {
                // 查找升级配件
                WeaponUpgrade upgrade = weaponData.availableUpgrades.Find(u => u.upgradeName == upgradeName);
                
                if (upgrade != null && upgrade.upgradeIcon != null && itemSprite != null)
                {
                    // 显示升级图标
                    itemSprite.sprite = upgrade.upgradeIcon;
                    
                    // 更新物品名称
                    gameObject.name = $"升级配件: {weaponData.weaponName} - {upgrade.upgradeName}";
                }
            }
        }
    }
    
    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!canBePickedUp) return;
        
        // 检查是否是玩家
        if (other.CompareTag("Player"))
        {
            // 本地掉落物直接处理，网络掉落物检查权限
            if (photonView == null)
            {
                HandlePickup(other.gameObject);
            }
            else if (photonView.IsMine)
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
        if (!canBePickedUp || string.IsNullOrEmpty(weaponID) || string.IsNullOrEmpty(upgradeName)) return;
        
        if (photonView != null)
        {
            // 网络模式：通过RPC调用拾取函数
        photonView.RPC("PickupRPC", RpcTarget.All, player.GetPhotonView().ViewID);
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
        if (EnemyDropSystem.Instance != null)
        {
            EnemyDropSystem.Instance.HandleUpgradePickupLocal(weaponID, upgradeName);
        }
        
        // 直接销毁物品
        Destroy(gameObject);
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
            EnemyDropSystem.Instance.HandleUpgradePickup(weaponID, upgradeName, gameObject);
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
        yield return new WaitForSeconds(pickupDelay);
        
        canBePickedUp = true;
        if (itemCollider != null)
        {
            itemCollider.enabled = true;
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
            
            // 缩放效果 - 使用Unity原生方法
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
    /// 网络同步
    /// </summary>
    public void OnPhotonSerializeView(PhotonStream stream, PhotonMessageInfo info)
    {
        if (stream.IsWriting)
        {
            // 发送数据
            stream.SendNext(weaponID);
            stream.SendNext(upgradeName);
        }
        else
        {
            // 接收数据
            weaponID = (string)stream.ReceiveNext();
            upgradeName = (string)stream.ReceiveNext();
            
            // 更新视觉效果
            UpdateVisual();
        }
    }
    
    /// <summary>
    /// 设置武器与升级ID（在实例化后调用）
    /// </summary>
    public void SetUpgradeInfo(string weapId, string upgradeId)
    {
        weaponID = weapId;
        upgradeName = upgradeId;
        UpdateVisual();
    }
} 