using System;
using UnityEngine;
using UnityEngine.UI;
using Photon.Pun;

/// <summary>
/// 商店触发器 - 使用OnTrigger2D检测玩家进入/离开范围
/// 只负责触发逻辑，UI管理交给UIManager和WeaponShopUIManager
/// </summary>
[RequireComponent(typeof(CircleCollider2D))]
public class ShopTrigger : MonoBehaviour
{
    [Header("触发器设置")] [Tooltip("玩家标签")] public string playerTag = "Player";
    
    [Header("输入控制")] [Tooltip("打开商店的快捷键")] public KeyCode openShopKey = KeyCode.E;

    [Tooltip("是否启用键盘快捷键")] public bool enableKeyboardInput = true;

    [Header("调试设置")] [Tooltip("是否显示触发范围的线框")]
    public bool showDebugWireframe = true;

    [Tooltip("线框颜色")] public Color wireframeColor = Color.yellow;

    // 私有变量
    private bool playerInRange = false;
    private WeaponShopUIManager shopUIManager;
    private Button shopButton;
    private CircleCollider2D triggerCollider;

    private void Start()
    {
        Debug.Log($"[ShopTrigger] Start方法被调用，网络状态: IsConnected={PhotonNetwork.IsConnected}, InRoom={PhotonNetwork.InRoom}");
        
        // 获取商店UI管理器引用
        if (UIManager.Instance == null)
        {
            Debug.LogError("[ShopTrigger] UIManager.Instance 为 null！");
        }
        else
        {
            Debug.Log($"[ShopTrigger] UIManager.Instance 存在");
            shopUIManager = UIManager.Instance.weaponShopUIManager;
            
            if (shopUIManager == null)
            {
                Debug.LogError("[ShopTrigger] UIManager.Instance.weaponShopUIManager 为 null！");
            }
            else
            {
                Debug.Log("[ShopTrigger] 成功获取WeaponShopUIManager引用");
            }
        }

        // 设置Collider2D
        SetupTriggerCollider();

        if (UIManager.Instance != null)
        {
            shopButton = UIManager.Instance.toggleShopButton;
            
            if (shopButton == null)
            {
                Debug.LogError("[ShopTrigger] UIManager.Instance.toggleShopButton 为 null！");
            }
            else
            {
                Debug.Log("[ShopTrigger] 成功获取商店按钮引用");
            }
        }

        // 初始化按钮状态（不重新绑定事件，保持UIManager的逻辑）
        if (shopButton != null)
        {
            shopButton.gameObject.SetActive(false);
        }
        else
        {
            Debug.LogWarning("ShopTrigger: toggleShopButton在UIManager中未配置");
        }
    }

    /// <summary>
    /// 设置触发器Collider
    /// </summary>
    private void SetupTriggerCollider()
    {
        triggerCollider = GetComponent<CircleCollider2D>();
        if (triggerCollider == null)
        {
            triggerCollider = gameObject.AddComponent<CircleCollider2D>();
        }

        triggerCollider.isTrigger = true;
        triggerCollider.radius = 3f; // 默认半径
    }

    private void Update()
    {
        HandleKeyboardInput();
    }

    /// <summary>
    /// 处理键盘输入
    /// </summary>
    private void HandleKeyboardInput()
    {
        if (!enableKeyboardInput || !playerInRange) return;

        // 检查是否按下开店快捷键，直接使用现有的ToggleShopDisplay逻辑
        if (Input.GetKeyDown(openShopKey))
        {
            if (shopUIManager != null)
            {
                shopUIManager.ToggleShopDisplay();

                // 根据商店状态更新按钮显示
                if (shopUIManager.IsShopDisplayed())
                {
                    HideOpenShopButton();
                }
            }
        }
    }

    #region 2D Trigger Events

    /// <summary>
    /// 玩家进入触发器范围
    /// </summary>
    private void OnTriggerEnter2D(Collider2D other)
    {
        if (other.CompareTag(playerTag))
        {
            // 检查是否是本地玩家
            if (IsLocalPlayer(other.gameObject))
            {
                playerInRange = true;
                OnPlayerEnterRange();
                Debug.Log("[ShopTrigger] 本地玩家进入商店触发范围");
            }
            else
            {
                Debug.Log("[ShopTrigger] 远程玩家进入范围，忽略");
            }
        }
    }

    /// <summary>
    /// 玩家离开触发器范围
    /// </summary>
    private void OnTriggerExit2D(Collider2D other)
    {
        if (other.CompareTag(playerTag))
        {
            // 检查是否是本地玩家
            if (IsLocalPlayer(other.gameObject))
            {
                playerInRange = false;
                OnPlayerExitRange();
                Debug.Log("[ShopTrigger] 本地玩家离开商店触发范围");
            }
            else
            {
                Debug.Log("[ShopTrigger] 远程玩家离开范围，忽略");
            }
        }
    }

    /// <summary>
    /// 检查是否是本地玩家
    /// </summary>
    private bool IsLocalPlayer(GameObject player)
    {
        // 检查玩家对象是否有PhotonView组件
        var photonView = player.GetComponent<PhotonView>();
        if (photonView != null)
        {
            // 如果有PhotonView，检查是否是本地玩家
            bool isLocal = photonView.IsMine;
            Debug.Log($"[ShopTrigger] 玩家 {player.name} PhotonView.IsMine: {isLocal}");
            return isLocal;
        }
        
        // 如果没有PhotonView，可能是单机模式，默认为本地玩家
        Debug.Log($"[ShopTrigger] 玩家 {player.name} 没有PhotonView，视为本地玩家");
        return true;
    }

    #endregion

    /// <summary>
    /// 玩家进入范围
    /// </summary>
    private void OnPlayerEnterRange()
    {
        Debug.Log("[ShopTrigger] 本地玩家进入商店触发范围");

        // 检查shopUIManager状态
        if (shopUIManager == null)
        {
            Debug.LogError("[ShopTrigger] shopUIManager 为 null，无法显示商店按钮");
            return;
        }

        Debug.Log($"[ShopTrigger] shopUIManager 存在，当前商店显示状态: {shopUIManager.IsShopDisplayed()}");

        // 只有在商店未打开时才显示按钮
        if (!shopUIManager.IsShopDisplayed())
        {
            ShowOpenShopButton();
        }
        else
        {
            Debug.Log("[ShopTrigger] 商店已打开，不显示按钮");
        }
    }

    /// <summary>
    /// 玩家离开范围
    /// </summary>
    private void OnPlayerExitRange()
    {
        Debug.Log("玩家离开商店触发范围");

        // 隐藏打开商店的按钮
        HideOpenShopButton();

        // 如果商店是打开的，关闭它
        if (shopUIManager != null && shopUIManager.IsShopDisplayed())
        {
            shopUIManager.HideShop();
        }
    }

    /// <summary>
    /// 显示商店按钮
    /// </summary>
    private void ShowOpenShopButton()
    {
        if (shopButton != null)
        {
            shopButton.gameObject.SetActive(true);
            Debug.Log($"[ShopTrigger] 商店按钮已显示，按钮对象: {shopButton.name}, 激活状态: {shopButton.gameObject.activeInHierarchy}");
            
            // 检查按钮的父对象状态
            Transform parent = shopButton.transform.parent;
            while (parent != null)
            {
                Debug.Log($"[ShopTrigger] 按钮父对象 {parent.name} 激活状态: {parent.gameObject.activeInHierarchy}");
                parent = parent.parent;
            }
        }
        else
        {
            Debug.LogError("[ShopTrigger] shopButton 为 null，无法显示按钮");
            
            // 尝试重新获取按钮引用
            if (UIManager.Instance != null)
            {
                shopButton = UIManager.Instance.toggleShopButton;
                if (shopButton != null)
                {
                    Debug.Log("[ShopTrigger] 重新获取按钮引用成功，再次尝试显示");
                    shopButton.gameObject.SetActive(true);
                }
                else
                {
                    Debug.LogError("[ShopTrigger] 重新获取按钮引用失败，UIManager.toggleShopButton 仍为 null");
                }
            }
            else
            {
                Debug.LogError("[ShopTrigger] UIManager.Instance 为 null，无法重新获取按钮引用");
            }
        }
    }

    /// <summary>
    /// 隐藏商店按钮
    /// </summary>
    private void HideOpenShopButton()
    {
        if (shopButton != null)
        {
            shopButton.gameObject.SetActive(false);
            Debug.Log("[ShopTrigger] 商店按钮已隐藏");
        }
    }



    /// <summary>
    /// 商店关闭时的回调 - 需要在商店UI管理器中调用此方法
    /// </summary>
    public void OnShopClosed()
    {
        // 如果玩家仍在范围内，重新显示按钮
        if (playerInRange)
        {
            ShowOpenShopButton();
        }
    }




}