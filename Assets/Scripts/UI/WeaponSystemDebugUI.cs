using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 武器系统调试UI - 用于测试和显示武器系统状态
/// </summary>
public class WeaponSystemDebugUI : MonoBehaviour
{
    [Header("UI组件")]
    public Text statusText;
    public Button testModeButton;
    public Button resetSystemButton;
    public Button addCoinsButton;
    public Button unlockAllButton;
    
    [Header("设置")]
    public bool showDebugUI = true;
    public float updateInterval = 0.5f;
    
    private float lastUpdateTime;
    
    private void Start()
    {
        SetupButtons();
        
        // 根据设置显示或隐藏UI
        gameObject.SetActive(showDebugUI);
    }
    
    private void SetupButtons()
    {
        if (testModeButton != null)
        {
            testModeButton.onClick.AddListener(() =>
            {
                if (WeaponSystemManager.Instance != null)
                {
                    WeaponSystemManager.Instance.EnableTestMode();
                }
            });
        }
        
        if (resetSystemButton != null)
        {
            resetSystemButton.onClick.AddListener(() =>
            {
                if (WeaponSystemManager.Instance != null)
                {
                    WeaponSystemManager.Instance.ResetWeaponSystem();
                }
            });
        }
        
        if (addCoinsButton != null)
        {
            addCoinsButton.onClick.AddListener(() =>
            {
                if (WeaponUpgradeSystem.Instance != null)
                {
                    WeaponUpgradeSystem.Instance.AddCoins(500);
                }
            });
        }
        
        if (unlockAllButton != null)
        {
            unlockAllButton.onClick.AddListener(() =>
            {
                if (WeaponUpgradeSystem.Instance != null)
                {
                    foreach (var weapon in WeaponUpgradeSystem.Instance.allWeapons)
                    {
                        WeaponUpgradeSystem.Instance.UnlockWeapon(weapon.weaponID);
                    }
                }
            });
        }
    }
    
    private void Update()
    {
        // 定期更新状态显示
        if (Time.time - lastUpdateTime >= updateInterval)
        {
            UpdateStatusDisplay();
            lastUpdateTime = Time.time;
        }
        
        // 处理快捷键
        HandleHotkeys();
    }
    
    private void HandleHotkeys()
    {
        if (Input.GetKeyDown(KeyCode.F9))
        {
            showDebugUI = !showDebugUI;
            gameObject.SetActive(showDebugUI);
        }
        
        if (Input.GetKeyDown(KeyCode.F10))
        {
            if (WeaponSystemManager.Instance != null)
            {
                Debug.Log(WeaponSystemManager.Instance.GetSystemStatus());
            }
        }
        
        if (Input.GetKeyDown(KeyCode.F11))
        {
            if (WeaponSystemManager.Instance != null)
            {
                WeaponSystemManager.Instance.EnableTestMode();
            }
        }
    }
    
    private void UpdateStatusDisplay()
    {
        if (statusText == null) return;
        
        string status = "=== 武器系统调试信息 ===\n";
        
        // 系统状态
        if (WeaponSystemManager.Instance != null)
        {
            status += WeaponSystemManager.Instance.GetSystemStatus();
        }
        else
        {
            status += "WeaponSystemManager: 未找到\n";
        }
        
        // 子弹管理器状态
        if (BulletPrefabManager.Instance != null)
        {
            status += BulletPrefabManager.Instance.GetCacheInfo() + "\n";
        }
        
        status += "\n=== 快捷键 ===\n";
        status += "F9: 切换调试UI显示\n";
        status += "F10: 输出详细状态到控制台\n";
        status += "F11: 启用测试模式\n";
        status += "F1-F5: 切换武器\n";
        status += "R: 装弹\n";
        status += "鼠标左键/空格: 射击\n";
        status += "Tab: 切换商店\n";
        
        // 当前武器信息
        var players = FindObjectsOfType<PlayerController>();
        foreach (var player in players)
        {
            if (player.photonView == null || player.photonView.IsMine || !GameManager.Instance?.isMultiplayer == true)
            {
                var weaponSystem = player.GetComponent<WeaponSystem>();
                if (weaponSystem != null)
                {
                    status += "\n=== 当前武器 ===\n";
                    status += weaponSystem.GetWeaponStatusText();
                }
                break;
            }
        }
        
        statusText.text = status;
    }
    
    /// <summary>
    /// 显示武器解锁通知（可以被UIManager调用）
    /// </summary>
    public void ShowWeaponUnlockedNotification(string weaponName)
    {
        Debug.Log($"[武器解锁] {weaponName}");
        
        // TODO: 可以在这里添加更炫酷的通知效果
        // 比如弹出提示、播放音效等
    }
} 