using UnityEngine;
using UnityEngine.UI;
using System.Collections;
using TMPro;

/// <summary>
/// 武器面板UI - 显示当前武器图标和子弹数量，点击进入武器切换界面
/// 新增：换弹按钮和进度条功能
/// </summary>
public class WeaponPanel : MonoBehaviour
{
    [Header("UI组件")]
    [Tooltip("武器图标")]
    public Image weaponIcon;
    
    [Tooltip("子弹数量文本")]
    public Text bulletCountText;
    
    [Tooltip("武器名称文本")]
    public Text weaponNameText;
    
    [Tooltip("面板按钮")]
    public Button panelButton;
    
    [Header("换弹UI组件")]
    [Tooltip("换弹按钮")]
    public Button reloadButton;
    
    [Tooltip("换弹进度条")]
    public Image reloadProgressImage;
    
    [Tooltip("换弹进度文本")]
    public Text reloadProgressText;
    
    [Tooltip("换弹状态提示")]
    public GameObject reloadingIndicator;
    
    [Header("默认显示")]
    [Tooltip("没有武器时显示的默认图标")]
    public Sprite defaultWeaponIcon;
    
    [Header("换弹UI设置")]
    [Tooltip("是否显示换弹按钮")]
    public bool showReloadButton = true;
    
    [Tooltip("是否显示换弹进度条")]
    public bool showReloadProgress = true;
    
    [Tooltip("换弹按钮文本")]
    public string reloadButtonText = "换弹";
    
    // 私有变量
    private WeaponSystem weaponSystem;
    private string currentWeaponID = "";
    private bool wasReloading = false; // 用于检测换弹状态变化

    private void Awake()
    {
        // 设置按钮点击事件
        if (panelButton != null)
        {
            panelButton.onClick.AddListener(OnPanelClicked);
        }
        
        // 设置换弹按钮点击事件
        if (reloadButton != null)
        {
            reloadButton.onClick.AddListener(OnReloadButtonClicked);
            
            // 设置换弹按钮文本
            var buttonText = reloadButton.GetComponentInChildren<Text>();
            if (buttonText != null)
            {
                buttonText.text = reloadButtonText;
            }
        }
        
        // 初始化换弹UI状态
        InitializeReloadUI();
    }

    private void Start()
    {
        // 获取武器系统引用
        StartCoroutine(LocalPlayerHelper.WaitForLocalPlayerWeaponSystem(OnWeaponSystemFound, 10f));
    }
    
    /// <summary>
    /// 初始化换弹UI状态
    /// </summary>
    private void InitializeReloadUI()
    {
        // 初始隐藏换弹进度相关UI
        if (reloadProgressImage != null)
        {
            reloadProgressImage.gameObject.SetActive(false);
            reloadProgressImage.fillAmount = 0f;
        }
        
        if (reloadProgressText != null)
        {
            reloadProgressText.gameObject.SetActive(false);
            reloadProgressText.text = "";
        }
        
        if (reloadingIndicator != null)
        {
            reloadingIndicator.SetActive(false);
        }
        
        // 根据设置显示/隐藏换弹按钮
        if (reloadButton != null)
        {
            reloadButton.gameObject.SetActive(showReloadButton);
        }
    }
    
    /// <summary>
    /// 找到武器系统后的回调
    /// </summary>
    private void OnWeaponSystemFound(WeaponSystem foundWeaponSystem)
    {
        weaponSystem = foundWeaponSystem;
        
        if (weaponSystem != null)
        {
            // 初始化显示
            UpdateWeaponDisplay();
            
            // 订阅武器切换事件
            if (WeaponSwitchManager.Instance != null)
            {
                WeaponSwitchManager.OnWeaponSwitched += OnWeaponSwitched;
                Debug.Log("[WeaponPanel] 已订阅武器切换事件");
            }
            else
            {
                Debug.LogWarning("[WeaponPanel] WeaponSwitchManager实例不存在，无法订阅武器切换事件");
            }
            
            // 订阅武器升级事件
            WeaponUpgradeSystem.OnWeaponUpgraded += OnWeaponUpgraded;
            Debug.Log("[WeaponPanel] 已订阅武器升级事件");
        }
    }

    private void Update()
    {
        // 实时更新子弹数量
        UpdateBulletCount();
        
        // 实时更新换弹UI状态
        UpdateReloadUI();
        
        // 实时监控武器变化
        MonitorWeaponChanges();
    }

    /// <summary>
    /// 监控武器变化（简单快速解决方案）
    /// </summary>
    private void MonitorWeaponChanges()
    {
        if (weaponSystem == null) return;
        
        // 获取当前武器ID
        string newWeaponID = weaponSystem.CurrentWeaponID;
        
        // 检查武器是否发生变化
        if (newWeaponID != currentWeaponID)
        {
            Debug.Log($"[WeaponPanel] 检测到武器变化: {currentWeaponID} -> {newWeaponID}");
            currentWeaponID = newWeaponID;
            UpdateWeaponDisplay();
        }
    }

    /// <summary>
    /// 面板点击事件
    /// </summary>
    private void OnPanelClicked()
    {
        if (WeaponSwitchManager.Instance != null)
        {
            WeaponSwitchManager.Instance.ShowWeaponSwitchPanel();
        }
        else
        {
            Debug.LogWarning("WeaponSwitchManager实例不存在");
        }
    }

    /// <summary>
    /// 武器切换事件处理
    /// </summary>
    private void OnWeaponSwitched(string weaponID)
    {
        Debug.Log($"[WeaponPanel] 接收到武器切换事件: {weaponID}");
        currentWeaponID = weaponID;
        UpdateWeaponDisplay();
    }
    
    /// <summary>
    /// 武器升级事件处理
    /// </summary>
    private void OnWeaponUpgraded(string weaponID)
    {
        // 如果升级的是当前武器，刷新显示
        if (weaponSystem != null && weaponSystem.CurrentWeaponID == weaponID)
        {
            UpdateWeaponDisplay();
            
            // 更新炮台Sprite为升级后的图标
            var localPlayer = LocalPlayerHelper.GetLocalPlayer();
            if (localPlayer != null)
            {
                localPlayer.UpdateTurretSprite(weaponID);
            }
        }
    }

    /// <summary>
    /// 更新武器显示
    /// </summary>
    private void UpdateWeaponDisplay()
    {
        Debug.Log($"[WeaponPanel] 开始更新武器显示，当前武器ID: {currentWeaponID}");
        
        if (weaponSystem == null) 
        {
            Debug.LogWarning("[WeaponPanel] WeaponSystem为空，无法更新武器显示");
            return;
        }

        var currentWeapon = weaponSystem.CurrentWeapon;
        if (currentWeapon != null)
        {
            Debug.Log($"[WeaponPanel] 获取到当前武器: {currentWeapon.weaponName} (ID: {currentWeapon.weaponID})");
            
            // 更新武器图标（使用当前等级对应的图标）
            if (weaponIcon != null)
            {
                Sprite currentIcon = currentWeapon.GetCurrentWeaponIcon();
                if (currentIcon != null)
                {
                    weaponIcon.sprite = currentIcon;
                    Debug.Log($"[WeaponPanel] 更新武器图标成功: {currentWeapon.weaponName}");
                }
                else
                {
                    weaponIcon.sprite = defaultWeaponIcon;
                    Debug.LogWarning($"[WeaponPanel] 武器图标为空，使用默认图标: {currentWeapon.weaponName}");
                }
            }
            else
            {
                Debug.LogWarning("[WeaponPanel] weaponIcon组件为空");
            }

            // 更新武器名称
            if (weaponNameText != null)
            {
                weaponNameText.text = currentWeapon.weaponName;
                Debug.Log($"[WeaponPanel] 更新武器名称: {currentWeapon.weaponName}");
            }
            else
            {
                Debug.LogWarning("[WeaponPanel] weaponNameText组件为空");
            }

            // 更新当前武器ID
            currentWeaponID = currentWeapon.weaponID;
            Debug.Log($"[WeaponPanel] 武器显示更新成功，当前武器: {currentWeapon.weaponName} (ID: {currentWeaponID})");
        }
        else
        {
            Debug.LogWarning("[WeaponPanel] CurrentWeapon为空，显示默认状态");
            
            // 没有武器时显示默认状态
            if (weaponIcon != null)
            {
                weaponIcon.sprite = defaultWeaponIcon;
                Debug.Log("[WeaponPanel] 显示默认武器图标");
            }

            if (weaponNameText != null)
            {
                weaponNameText.text = "无武器";
                Debug.Log("[WeaponPanel] 显示无武器文本");
            }

            currentWeaponID = "";
            Debug.Log("[WeaponPanel] 重置当前武器ID为空");
        }
    }

    /// <summary>
    /// 更新子弹数量显示
    /// </summary>
    private void UpdateBulletCount()
    {
        if (bulletCountText == null || weaponSystem == null) return;

        var currentWeapon = weaponSystem.CurrentWeapon;
        if (currentWeapon != null)
        {
            int currentAmmo = weaponSystem.CurrentAmmo;
            int maxAmmo = weaponSystem.GetCurrentWeaponMaxAmmo();
            
            bulletCountText.text = $"{currentAmmo}/{maxAmmo}";
            
            // 根据弹药状态改变颜色
            if (currentAmmo == 0)
            {
                bulletCountText.color = Color.red; // 没有子弹时显示红色
            }
            else if (currentAmmo < maxAmmo * 0.3f)
            {
                bulletCountText.color = Color.yellow; // 子弹不足时显示黄色
            }
            else
            {
                bulletCountText.color = Color.white; // 正常状态显示白色
            }
        }
        else
        {
            bulletCountText.text = "0/0";
            bulletCountText.color = Color.gray;
        }
    }

    /// <summary>
    /// 换弹按钮点击事件
    /// </summary>
    private void OnReloadButtonClicked()
    {
        if (weaponSystem == null) 
        {
            Debug.LogWarning("[WeaponPanel] WeaponSystem为空，无法换弹");
            return;
        }
        
        // 检查是否可以换弹
        if (weaponSystem.IsReloading)
        {
            Debug.Log("[WeaponPanel] 正在换弹中，无法重复换弹");
            return;
        }
        
        var currentWeapon = weaponSystem.CurrentWeapon;
        if (currentWeapon == null)
        {
            Debug.LogWarning("[WeaponPanel] 没有当前武器，无法换弹");
            return;
        }
        
        // 检查是否需要换弹
        int currentAmmo = weaponSystem.CurrentAmmo;
        int maxAmmo = weaponSystem.GetCurrentWeaponMaxAmmo();
        
        if (currentAmmo >= maxAmmo)
        {
            Debug.Log("[WeaponPanel] 弹药已满，无需换弹");
            return;
        }
        
        // 开始换弹
        weaponSystem.StartReload();
        Debug.Log($"[WeaponPanel] 手动触发换弹: {currentWeapon.weaponName}");
    }
    
    /// <summary>
    /// 更新换弹UI状态
    /// </summary>
    private void UpdateReloadUI()
    {
        if (weaponSystem == null) return;
        
        bool isReloading = weaponSystem.IsReloading;
        var currentWeapon = weaponSystem.CurrentWeapon;
        
        // 检测换弹状态变化
        if (isReloading != wasReloading)
        {
            wasReloading = isReloading;
            OnReloadStateChanged(isReloading);
        }
        
        if (isReloading && currentWeapon != null)
        {
            // 显示换弹进度
            float progress = weaponSystem.GetReloadProgress();
            UpdateReloadProgress(progress);
        }
        else
        {
            // 隐藏换弹进度UI
            HideReloadProgress();
        }
        
        // 更新换弹按钮状态
        UpdateReloadButtonState();
    }
    
    /// <summary>
    /// 换弹状态变化时调用
    /// </summary>
    private void OnReloadStateChanged(bool isReloading)
    {
        if (isReloading)
        {
            Debug.Log("[WeaponPanel] 开始显示换弹进度");
            ShowReloadProgress();
        }
        else
        {
            Debug.Log("[WeaponPanel] 换弹完成，隐藏进度UI");
            HideReloadProgress();
        }
    }
    
    /// <summary>
    /// 显示换弹进度UI
    /// </summary>
    private void ShowReloadProgress()
    {
        if (!showReloadProgress) return;
        
        if (reloadProgressImage != null)
        {
            reloadProgressImage.gameObject.SetActive(true);
            reloadProgressImage.fillAmount = 0f;
        }
        
        if (reloadProgressText != null)
        {
            reloadProgressText.gameObject.SetActive(true);
            reloadProgressText.text = "换弹中... 0%";
        }
        
        if (reloadingIndicator != null)
        {
            reloadingIndicator.SetActive(true);
        }
    }
    
    /// <summary>
    /// 隐藏换弹进度UI
    /// </summary>
    private void HideReloadProgress()
    {
        if (reloadProgressImage != null)
        {
            reloadProgressImage.gameObject.SetActive(false);
        }
        
        if (reloadProgressText != null)
        {
            reloadProgressText.gameObject.SetActive(false);
        }
        
        if (reloadingIndicator != null)
        {
            reloadingIndicator.SetActive(false);
        }
    }
    
    /// <summary>
    /// 更新换弹进度
    /// </summary>
    private void UpdateReloadProgress(float progress)
    {
        // 限制进度值在0-1之间
        progress = Mathf.Clamp01(progress);
        
        if (reloadProgressImage != null && reloadProgressImage.gameObject.activeInHierarchy)
        {
            reloadProgressImage.fillAmount = progress;
        }
        
        if (reloadProgressText != null && reloadProgressText.gameObject.activeInHierarchy)
        {
            int percentage = Mathf.RoundToInt(progress * 100f);
            reloadProgressText.text = $"换弹中... {percentage}%";
        }
    }
    
    /// <summary>
    /// 更新换弹按钮状态
    /// </summary>
    private void UpdateReloadButtonState()
    {
        if (reloadButton == null || !showReloadButton) return;
        
        if (weaponSystem == null)
        {
            reloadButton.interactable = false;
            return;
        }
        
        var currentWeapon = weaponSystem.CurrentWeapon;
        if (currentWeapon == null)
        {
            reloadButton.interactable = false;
            return;
        }
        
        // 判断是否可以换弹
        bool canReload = !weaponSystem.IsReloading && 
                        weaponSystem.CurrentAmmo < weaponSystem.GetCurrentWeaponMaxAmmo();
        
        reloadButton.interactable = canReload;
        
        // 更新按钮颜色反馈
        var colors = reloadButton.colors;
        if (weaponSystem.IsReloading)
        {
            colors.normalColor = Color.gray;
            colors.disabledColor = Color.gray;
        }
        else if (canReload)
        {
            colors.normalColor = Color.white;
            colors.disabledColor = Color.gray;
        }
        else
        {
            //colors.normalColor = Color.green; // 弹药已满时显示绿色
           // colors.disabledColor = Color.green;
        }
        reloadButton.colors = colors;
    }

    /// <summary>
    /// 设置面板交互状态
    /// </summary>
    public void SetInteractable(bool interactable)
    {
        if (panelButton != null)
        {
            panelButton.interactable = interactable;
        }
    }

    private void OnDestroy()
    {
        // 取消订阅事件
        if (WeaponSwitchManager.Instance != null)
        {
            WeaponSwitchManager.OnWeaponSwitched -= OnWeaponSwitched;
        }
        
        // 取消订阅武器升级事件
        WeaponUpgradeSystem.OnWeaponUpgraded -= OnWeaponUpgraded;
    }
} 