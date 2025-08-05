using UnityEngine;
using System.Collections.Generic;

/// <summary>
/// 武器UI管理器 - 协调所有武器相关的UI组件
/// </summary>
public class WeaponUIManager : MonoBehaviour
{
    public static WeaponUIManager Instance { get; private set; }
    
    [Header("UI组件引用")]
    [Tooltip("武器面板组件")]
    public WeaponPanel weaponPanel;
    
    [Tooltip("武器切换管理器")]
    public WeaponSwitchManager weaponSwitchManager;
    
    [Header("UI状态")]
    [Tooltip("是否自动查找组件")]
    public bool autoFindComponents = true;
    
    [Tooltip("是否启用调试日志")]
    public bool enableDebugLog = false;
    
    private void Awake()
    {
        // 单例模式
        if (Instance == null)
        {
            Instance = this;
            //DontDestroyOnLoad(gameObject);
        }
        else
        {
            Destroy(gameObject);
            return;
        }
        
        // 自动查找组件
        if (autoFindComponents)
        {
            FindUIComponents();
        }
    }
    
    private void Start()
    {
        // 验证组件完整性
        ValidateComponents();
        
        // 初始化UI系统
        InitializeUISystem();
    }
    
    /// <summary>
    /// 自动查找UI组件
    /// </summary>
    private void FindUIComponents()
    {
        if (weaponPanel == null)
        {
            weaponPanel = FindObjectOfType<WeaponPanel>();
            if (enableDebugLog && weaponPanel != null)
            {
                Debug.Log("自动找到WeaponPanel组件");
            }
        }
        
        if (weaponSwitchManager == null)
        {
            weaponSwitchManager = FindObjectOfType<WeaponSwitchManager>();
            if (enableDebugLog && weaponSwitchManager != null)
            {
                Debug.Log("自动找到WeaponSwitchManager组件");
            }
        }
    }
    
    /// <summary>
    /// 验证组件完整性
    /// </summary>
    private void ValidateComponents()
    {
        bool isValid = true;
        
        if (weaponPanel == null)
        {
            Debug.LogWarning("WeaponPanel组件未找到！请在Inspector中指定或确保场景中存在该组件。");
            isValid = false;
        }
        
        if (weaponSwitchManager == null)
        {
            Debug.LogWarning("WeaponSwitchManager组件未找到！请在Inspector中指定或确保场景中存在该组件。");
            isValid = false;
        }
        
        if (!isValid)
        {
            Debug.LogError("武器UI系统初始化失败：缺少必要组件！");
        }
        else if (enableDebugLog)
        {
            Debug.Log("武器UI系统组件验证通过");
        }
    }
    
    /// <summary>
    /// 初始化UI系统
    /// </summary>
    private void InitializeUISystem()
    {
        // 订阅武器切换事件
        if (WeaponSwitchManager.Instance != null)
        {
            WeaponSwitchManager.OnWeaponSwitched += OnWeaponSwitched;
            WeaponSwitchManager.OnWeaponSwitchPanelOpened += OnWeaponSwitchPanelOpened;
            WeaponSwitchManager.OnWeaponSwitchPanelClosed += OnWeaponSwitchPanelClosed;
        }
        
        if (enableDebugLog)
        {
            Debug.Log("武器UI系统初始化完成");
        }
    }
    
    /// <summary>
    /// 武器切换时的回调
    /// </summary>
    private void OnWeaponSwitched(string weaponID)
    {
        if (enableDebugLog)
        {
            Debug.Log($"UI系统：武器已切换到 {weaponID}");
        }
        

    }
    
    /// <summary>
    /// 武器切换面板打开时的回调
    /// </summary>
    private void OnWeaponSwitchPanelOpened()
    {
        if (enableDebugLog)
        {
            Debug.Log("UI系统：武器切换面板已打开");
        }
        
        // 可以在这里添加其他UI的响应逻辑
        // 例如禁用其他UI交互、暂停游戏等
        
        // 设置武器面板为不可交互状态
        if (weaponPanel != null)
        {
            weaponPanel.SetInteractable(false);
        }
    }
    
    /// <summary>
    /// 武器切换面板关闭时的回调
    /// </summary>
    private void OnWeaponSwitchPanelClosed()
    {
        if (enableDebugLog)
        {
            Debug.Log("UI系统：武器切换面板已关闭");
        }
        
        // 恢复武器面板的交互状态
        if (weaponPanel != null)
        {
            weaponPanel.SetInteractable(true);
        }
    }
    
    /// <summary>
    /// 打开武器切换面板
    /// </summary>
    public void OpenWeaponSwitchPanel()
    {
        if (weaponSwitchManager != null)
        {
            weaponSwitchManager.ShowWeaponSwitchPanel();
        }
        else
        {
            Debug.LogWarning("WeaponSwitchManager不存在，无法打开武器切换面板");
        }
    }
    
    /// <summary>
    /// 关闭武器切换面板
    /// </summary>
    public void CloseWeaponSwitchPanel()
    {
        if (weaponSwitchManager != null)
        {
            weaponSwitchManager.CloseWeaponSwitchPanel();
        }
        else
        {
            Debug.LogWarning("WeaponSwitchManager不存在，无法关闭武器切换面板");
        }
    }
    
    /// <summary>
    /// 刷新所有武器UI
    /// </summary>
    public void RefreshAllWeaponUI()
    {
        
        if (weaponSwitchManager != null)
        {
            weaponSwitchManager.RefreshWeaponOptions();
        }
        
        if (enableDebugLog)
        {
            Debug.Log("所有武器UI已刷新");
        }
    }
    
    /// <summary>
    /// 设置UI交互状态
    /// </summary>
    public void SetUIInteractable(bool interactable)
    {
        if (weaponPanel != null)
        {
            weaponPanel.SetInteractable(interactable);
        }
        
        // 如果设置为不可交互且面板是打开的，则关闭面板
        if (!interactable && weaponSwitchManager != null && weaponSwitchManager.IsPanelOpen())
        {
            weaponSwitchManager.CloseWeaponSwitchPanel();
        }
    }
    
    /// <summary>
    /// 获取当前UI状态信息
    /// </summary>
    public string GetUIStatusInfo()
    {
        string status = "=== 武器UI系统状态 ===\n";
        status += $"WeaponPanel: {(weaponPanel != null ? "已连接" : "未连接")}\n";
        status += $"WeaponSwitchManager: {(weaponSwitchManager != null ? "已连接" : "未连接")}\n";
        
        if (weaponSwitchManager != null)
        {
            status += $"切换面板状态: {(weaponSwitchManager.IsPanelOpen() ? "打开" : "关闭")}\n";
            status += $"当前武器: {weaponSwitchManager.GetCurrentWeaponID() ?? "无"}\n";
        }
        
        return status;
    }
    
    private void OnDestroy()
    {
        // 清理事件订阅
        if (WeaponSwitchManager.Instance != null)
        {
            WeaponSwitchManager.OnWeaponSwitched -= OnWeaponSwitched;
            WeaponSwitchManager.OnWeaponSwitchPanelOpened -= OnWeaponSwitchPanelOpened;
            WeaponSwitchManager.OnWeaponSwitchPanelClosed -= OnWeaponSwitchPanelClosed;
        }
    }
    
    /// <summary>
    /// 处理武器相关输入（供UIManager调用）
    /// </summary>
    public void HandleWeaponInput()
    {
        // 这里可以添加额外的武器输入处理逻辑
        // 基础的武器切换输入已经在WeaponSwitchManager中处理
        
        // 商店快捷键处理
        if (Input.GetKeyDown(KeyCode.Tab))
        {
            // 调用商店切换功能（如果需要）
            var shopUIManager = FindObjectOfType<WeaponShopUIManager>();
            if (shopUIManager != null)
            {
                shopUIManager.ToggleShopDisplay();
            }
        }
    }
    
    /// <summary>
    /// 创建武器槽UI（兼容性方法）
    /// </summary>
    public GameObject CreateWeaponSlotUI(Transform parent, string weaponID, int slotIndex)
    {
        Debug.LogWarning("CreateWeaponSlotUI功能需要根据实际需求在WeaponUIManager中实现");
        return null;
    }
    
    #region 调试功能
    [ContextMenu("刷新所有武器UI")]
    public void DebugRefreshAllUI()
    {
        RefreshAllWeaponUI();
    }
    
    [ContextMenu("打印UI状态")]
    public void DebugPrintUIStatus()
    {
        Debug.Log(GetUIStatusInfo());
    }
    
    [ContextMenu("打开武器切换面板")]
    public void DebugOpenWeaponPanel()
    {
        OpenWeaponSwitchPanel();
    }
    
    [ContextMenu("关闭武器切换面板")]
    public void DebugCloseWeaponPanel()
    {
        CloseWeaponSwitchPanel();
    }
    #endregion
} 