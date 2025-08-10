using UnityEngine;
using UnityEngine;
using UnityEngine.UI;
using System.Collections;

/// <summary>
/// 换弹UI管理器 - 统一管理换弹相关的UI显示和交互
/// </summary>
public class ReloadUIManager : MonoBehaviour
{
    public static ReloadUIManager Instance { get; private set; }
    
    [Header("全局换弹UI组件")]
    [Tooltip("全局换弹提示面板")]
    public GameObject globalReloadPanel;
    
    [Tooltip("全局换弹进度条")]
    public Slider globalReloadSlider;
    
    [Tooltip("全局换弹文本")]
    public Text globalReloadText;
    
    [Tooltip("换弹完成提示")]
    public GameObject reloadCompleteIndicator;
    
    [Header("换弹UI设置")]
    [Tooltip("是否启用全局换弹UI")]
    public bool enableGlobalReloadUI = true;
    
    [Tooltip("换弹完成提示持续时间")]
    public float reloadCompleteDisplayTime = 1f;
    
    [Tooltip("换弹UI动画速度")]
    public float uiAnimationSpeed = 2f;
    
    [Header("换弹按键提示")]
    [Tooltip("换弹按键提示文本")]
    public Text reloadKeyHintText;
    
    [Tooltip("换弹按键")]
    public KeyCode reloadKey = KeyCode.R;
    
    [Tooltip("是否显示按键提示")]
    public bool showKeyHint = true;
    
    // 私有变量
    private WeaponSystem weaponSystem;
    private bool isShowingReloadUI = false;
    private Coroutine reloadCompleteCoroutine;
    
    private void Awake()
    {
        // 单例模式
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }
        else
        {
            Destroy(gameObject);
            return;
        }
    }
    
    private void Start()
    {
        // 初始化UI状态
        InitializeReloadUI();
        
        // 获取武器系统引用
        StartCoroutine(LocalPlayerHelper.WaitForLocalPlayerWeaponSystem(OnWeaponSystemFound, 10f));
    }
    
    /// <summary>
    /// 初始化换弹UI
    /// </summary>
    private void InitializeReloadUI()
    {
        // 隐藏所有换弹UI
        if (globalReloadPanel != null)
        {
            globalReloadPanel.SetActive(false);
        }
        
        if (globalReloadSlider != null)
        {
            globalReloadSlider.value = 0f;
        }
        
        if (reloadCompleteIndicator != null)
        {
            reloadCompleteIndicator.SetActive(false);
        }
        
        // 设置按键提示
        UpdateKeyHintText();
    }
    
    /// <summary>
    /// 找到武器系统后的回调
    /// </summary>
    private void OnWeaponSystemFound(WeaponSystem foundWeaponSystem)
    {
        weaponSystem = foundWeaponSystem;
        Debug.Log("[ReloadUIManager] 已连接到武器系统");
    }
    
    private void Update()
    {
        // 检查换弹状态并更新UI
        UpdateReloadStatus();
        
        // 更新按键提示显示
        UpdateKeyHintDisplay();
    }
    
    /// <summary>
    /// 更新换弹状态
    /// </summary>
    private void UpdateReloadStatus()
    {
        if (weaponSystem == null || !enableGlobalReloadUI) return;
        
        bool isReloading = weaponSystem.IsReloading;
        
        if (isReloading && !isShowingReloadUI)
        {
            // 开始显示换弹UI
            ShowGlobalReloadUI();
            isShowingReloadUI = true;
        }
        else if (!isReloading && isShowingReloadUI)
        {
            // 隐藏换弹UI并显示完成提示
            HideGlobalReloadUI();
            ShowReloadCompleteIndicator();
            isShowingReloadUI = false;
        }
        else if (isReloading && isShowingReloadUI)
        {
            // 更新换弹进度
            float progress = weaponSystem.GetReloadProgress();
            UpdateGlobalReloadProgress(progress);
        }
    }
    
    /// <summary>
    /// 显示全局换弹UI
    /// </summary>
    private void ShowGlobalReloadUI()
    {
        if (globalReloadPanel != null)
        {
            globalReloadPanel.SetActive(true);
        }
        
        if (globalReloadSlider != null)
        {
            globalReloadSlider.value = 0f;
        }
        
        if (globalReloadText != null)
        {
            globalReloadText.text = "换弹中... 0%";
        }
        
        Debug.Log("[ReloadUIManager] 显示全局换弹UI");
    }
    
    /// <summary>
    /// 隐藏全局换弹UI
    /// </summary>
    private void HideGlobalReloadUI()
    {
        if (globalReloadPanel != null)
        {
            globalReloadPanel.SetActive(false);
        }
        
        Debug.Log("[ReloadUIManager] 隐藏全局换弹UI");
    }
    
    /// <summary>
    /// 更新全局换弹进度
    /// </summary>
    private void UpdateGlobalReloadProgress(float progress)
    {
        progress = Mathf.Clamp01(progress);
        
        if (globalReloadSlider != null)
        {
            globalReloadSlider.value = progress;
        }
        
        if (globalReloadText != null)
        {
            int percentage = Mathf.RoundToInt(progress * 100f);
            globalReloadText.text = $"换弹中... {percentage}%";
        }
    }
    
    /// <summary>
    /// 显示换弹完成提示
    /// </summary>
    private void ShowReloadCompleteIndicator()
    {
        if (reloadCompleteIndicator == null) return;
        
        // 停止之前的协程
        if (reloadCompleteCoroutine != null)
        {
            StopCoroutine(reloadCompleteCoroutine);
        }
        
        // 启动新的完成提示协程
        reloadCompleteCoroutine = StartCoroutine(ReloadCompleteSequence());
    }
    
    /// <summary>
    /// 换弹完成提示序列
    /// </summary>
    private IEnumerator ReloadCompleteSequence()
    {
        // 显示完成提示
        reloadCompleteIndicator.SetActive(true);
        
        // 等待指定时间
        yield return new WaitForSeconds(reloadCompleteDisplayTime);
        
        // 隐藏完成提示
        reloadCompleteIndicator.SetActive(false);
        
        reloadCompleteCoroutine = null;
    }
    
    /// <summary>
    /// 更新按键提示文本
    /// </summary>
    private void UpdateKeyHintText()
    {
        if (reloadKeyHintText != null && showKeyHint)
        {
            reloadKeyHintText.text = $"按 {reloadKey} 换弹";
        }
    }
    
    /// <summary>
    /// 更新按键提示显示
    /// </summary>
    private void UpdateKeyHintDisplay()
    {
        if (reloadKeyHintText == null || !showKeyHint) return;
        
        if (weaponSystem == null)
        {
            reloadKeyHintText.gameObject.SetActive(false);
            return;
        }
        
        // 只有在可以换弹时才显示提示
        bool canReload = weaponSystem.CanStartReload();
        bool shouldShowHint = canReload && !weaponSystem.IsReloading;
        
        reloadKeyHintText.gameObject.SetActive(shouldShowHint);
    }
    
    /// <summary>
    /// 手动触发换弹（供其他脚本调用）
    /// </summary>
    public void TriggerReload()
    {
        if (weaponSystem != null && weaponSystem.CanStartReload())
        {
            weaponSystem.StartReload();
            Debug.Log("[ReloadUIManager] 手动触发换弹");
        }
    }
    
    /// <summary>
    /// 设置换弹UI启用状态
    /// </summary>
    public void SetReloadUIEnabled(bool enabled)
    {
        enableGlobalReloadUI = enabled;
        
        if (!enabled)
        {
            HideGlobalReloadUI();
            if (reloadCompleteIndicator != null)
            {
                reloadCompleteIndicator.SetActive(false);
            }
        }
    }
    
    /// <summary>
    /// 设置按键提示显示状态
    /// </summary>
    public void SetKeyHintEnabled(bool enabled)
    {
        showKeyHint = enabled;
        if (reloadKeyHintText != null)
        {
            reloadKeyHintText.gameObject.SetActive(enabled);
        }
    }
    
    /// <summary>
    /// 获取当前换弹状态信息
    /// </summary>
    public string GetReloadStatusInfo()
    {
        if (weaponSystem == null) return "武器系统未连接";
        
        string status = "=== 换弹状态信息 ===\n";
        status += $"是否正在换弹: {weaponSystem.IsReloading}\n";
        status += $"可以开始换弹: {weaponSystem.CanStartReload()}\n";
        status += $"当前弹药: {weaponSystem.CurrentAmmo}\n";
        
        if (weaponSystem.CurrentWeapon != null)
        {
            status += $"最大弹药: {weaponSystem.GetCurrentWeaponMaxAmmo()}\n";
            status += $"换弹进度: {weaponSystem.GetReloadProgress() * 100:F1}%\n";
        }
        
        return status;
    }
    
    private void OnDestroy()
    {
        // 清理协程
        if (reloadCompleteCoroutine != null)
        {
            StopCoroutine(reloadCompleteCoroutine);
        }
    }
    
    #region 调试功能
    [ContextMenu("手动触发换弹")]
    public void DebugTriggerReload()
    {
        TriggerReload();
    }
    
    [ContextMenu("打印换弹状态")]
    public void DebugPrintReloadStatus()
    {
        Debug.Log(GetReloadStatusInfo());
    }
    
    [ContextMenu("切换全局UI显示")]
    public void DebugToggleGlobalUI()
    {
        SetReloadUIEnabled(!enableGlobalReloadUI);
        Debug.Log($"全局换弹UI: {(enableGlobalReloadUI ? "启用" : "禁用")}");
    }
    #endregion
} 