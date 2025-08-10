using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;
using Photon.Pun;
using System;

/// <summary>
/// 武器更换管理器 
/// </summary>
public class WeaponSwitchManager : MonoBehaviourPun
{
    public static WeaponSwitchManager Instance { get; private set; }

    [Header("武器更换UI")]
    [Tooltip("武器更换面板")]
    public GameObject weaponSwitchPanel;
    
    [Tooltip("武器选择容器")]
    public Transform weaponContainer;
    
    [Tooltip("武器选择单元格预制体")]
    public GameObject weaponCellPrefab;
    
    [Tooltip("确认按钮")]
    public Button confirmButton;
    
    [Tooltip("取消按钮")]
    public Button cancelButton;


    [Header("武器切换热键")]
    [Tooltip("打开武器切换面板的快捷键")]
    public KeyCode weaponSwitchKey = KeyCode.B;

    // 事件
    public static event Action<string> OnWeaponSwitched;
    public static event Action OnWeaponSwitchPanelOpened;
    public static event Action OnWeaponSwitchPanelClosed;

    // 私有状态
    private List<WeaponCellUI> weaponCells = new List<WeaponCellUI>();
    private string selectedWeaponID;
    private string currentWeaponID;
    private bool isPanelOpen = false;

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }
        else
        {
            Destroy(gameObject);
        }
    }

    private void Start()
    {
        InitializeUI();
        
        // 隐藏面板
        if (weaponSwitchPanel != null)
        {
            weaponSwitchPanel.SetActive(false);
        }
        
        // 监听游戏状态变化（简化版本：只在游戏结束时关闭面板）
        if (GameManager.Instance != null)
        {
            GameManager.OnGameStateChanged += OnGameStateChanged;
        }
        
        // 订阅武器单元格点击事件
        WeaponCellUI.OnWeaponCellClicked += OnWeaponSelected;
    }

    private void Update()
    {
        if (!CanSwitchWeapons()) return;

        // 检测武器切换热键
        if (Input.GetKeyDown(weaponSwitchKey))
        {
            if (isPanelOpen)
            {
                CloseWeaponSwitchPanel();
            }
            else
            {
                ShowWeaponSwitchPanel();
            }
        }

    }
    

    private void InitializeUI()
    {
        // 设置确认按钮
        if (confirmButton != null)
        {
            confirmButton.onClick.RemoveAllListeners();
            confirmButton.onClick.AddListener(ConfirmWeaponSwitch);
        }

        // 设置取消按钮
        if (cancelButton != null)
        {
            cancelButton.onClick.RemoveAllListeners();
            cancelButton.onClick.AddListener(CloseWeaponSwitchPanel);
        }
    }

    #region 面板控制
    /// <summary>
    /// 显示武器更换面板
    /// </summary>
    public void ShowWeaponSwitchPanel()
    {
        if (!CanSwitchWeapons())
        {
            Debug.Log("当前状态不允许更换武器");
            return;
        }

        if (isPanelOpen) return;

        isPanelOpen = true;
        
        // 获取当前武器
        UpdateCurrentWeapon();
        
        // 显示面板
        if (weaponSwitchPanel != null)
        {
            weaponSwitchPanel.SetActive(true);
        }

        // 生成武器选项
        PopulateWeaponOptions();
        
        // 不暂停游戏
        // Time.timeScale = 0f;
        
        // 触发事件
        OnWeaponSwitchPanelOpened?.Invoke();
        
        Debug.Log("武器更换面板已打开");
    }

    /// <summary>
    /// 关闭武器更换面板
    /// </summary>
    public void CloseWeaponSwitchPanel()
    {
        if (!isPanelOpen) return;

        isPanelOpen = false;
        selectedWeaponID = null;
        
        // 隐藏面板
        if (weaponSwitchPanel != null)
        {
            weaponSwitchPanel.SetActive(false);
        }

        // 联网游戏不要暂停
        // Time.timeScale = 1f;
        // 触发事件
        OnWeaponSwitchPanelClosed?.Invoke();
        
        Debug.Log("武器更换面板已关闭");
    }

    /// <summary>
    /// 检查是否可以更换武器（随时可以切换）
    /// </summary>
    public bool CanSwitchWeapons()
    {
        // 随时都可以切换武器
        return true;
    }
    #endregion

    #region 武器选项生成
    /// <summary>
    /// 填充武器选项
    /// </summary>
    private void PopulateWeaponOptions()
    {
        // 清理旧的选项
        ClearWeaponOptions();

        // 获取玩家拥有的武器
        var ownedWeapons = WeaponUpgradeSystem.Instance?.GetOwnedWeapons();
        if (ownedWeapons == null || ownedWeapons.Count == 0)
        {
            Debug.LogWarning("玩家没有拥有任何武器");
            return;
        }

        // 创建武器选项
        foreach (var weapon in ownedWeapons)
        {
            CreateWeaponOption(weapon);
        }

        // 更新UI显示
        UpdateWeaponDisplay();
    }

    /// <summary>
    /// 创建武器选项UI
    /// </summary>
    private void CreateWeaponOption(WeaponData weapon)
    {
        if (weaponCellPrefab == null || weaponContainer == null) return;
        // weaponContainer.transform.position = Vector3.zero;
        GameObject cellObj = Instantiate(weaponCellPrefab, weaponContainer);
        WeaponCellUI cellUI = cellObj.GetComponent<WeaponCellUI>();
        
        if (cellUI != null)
        {
            cellUI.Initialize(weapon);
            weaponCells.Add(cellUI);
            
            // 如果是当前武器，标记为已装备
            if (weapon.weaponID == currentWeaponID)
            {
                cellUI.SetEquipped(true);
            }
        }
    }

    /// <summary>
    /// 清理武器选项
    /// </summary>
    private void ClearWeaponOptions()
    {
        foreach (var cell in weaponCells)
        {
            if (cell != null && cell.gameObject != null)
            {
                Destroy(cell.gameObject);
            }
        }
        weaponCells.Clear();
    }
    #endregion

    #region 武器选择处理
    /// <summary>
    /// 当武器被选中时
    /// </summary>
    private void OnWeaponSelected(string weaponID)
    {
        selectedWeaponID = weaponID;
        
        // 更新UI显示（包括所有武器单元格的状态）
        UpdateWeaponDisplay();
        
        // 播放选择音效
        if (AudioManager.Instance != null)
        {
            AudioManager.Instance.PlayRandomUIClickSound();
        }
        
        Debug.Log($"武器已选择: {weaponID}");
    }

    /// <summary>
    /// 确认武器更换
    /// </summary>
    private void ConfirmWeaponSwitch()
    {
        if (string.IsNullOrEmpty(selectedWeaponID))
        {
            Debug.Log("请先选择一个武器");
            return;
        }

        if (selectedWeaponID == currentWeaponID)
        {
            Debug.Log("已装备该武器");
            CloseWeaponSwitchPanel();
            return;
        }

        // 执行武器更换
        SwitchToWeapon(selectedWeaponID);
    }

    /// <summary>
    /// 切换到指定武器
    /// </summary>
    private void SwitchToWeapon(string weaponID)
    {
        // 武器切换是个人行为，直接执行本地切换
        // 不需要网络同步给其他玩家
        ExecuteWeaponSwitch(weaponID);
        
        Debug.Log($"武器切换：{weaponID}");
    }

    [PunRPC]
    private void SyncWeaponSwitch(string weaponID)
    {
        ExecuteWeaponSwitch(weaponID);
    }

    /// <summary>
    /// 执行武器切换
    /// </summary>
    private void ExecuteWeaponSwitch(string weaponID)
    {
        // 使用LocalPlayerHelper获取本地玩家的武器系统
        var weaponSystem = LocalPlayerHelper.GetLocalPlayerWeaponSystem();
        if (weaponSystem != null)
        {
            // 使用新的切换方法，确保真正切换到指定武器
            bool switchSuccess = weaponSystem.SwitchToWeaponByID(weaponID);
            if (switchSuccess)
            {
                currentWeaponID = weaponID;
                
                // 获取本地玩家并更新炮台Sprite
                var localPlayer = LocalPlayerHelper.GetLocalPlayer();
                if (localPlayer != null)
                {
                    localPlayer.UpdateTurretSprite(weaponID);
                }
                
                // 触发事件通知UI更新
                OnWeaponSwitched?.Invoke(weaponID);
                
                Debug.Log($"武器已切换为: {weaponID}");
                
                // 播放音效
                if (AudioManager.Instance != null)
                {
                    AudioManager.Instance.PlayRandomUpgradeSound();
                }
            }
            else
            {
                Debug.LogError($"武器切换失败: {weaponID}");
            }
        }
        else
        {
            Debug.LogError($"ExecuteWeaponSwitch: 无法找到本地玩家的武器系统，无法切换到武器: {weaponID}");
        }
    }

    #endregion

    #region UI更新
    /// <summary>
    /// 更新当前武器信息
    /// </summary>
    private void UpdateCurrentWeapon()
    {
        var weaponSystem = LocalPlayerHelper.GetLocalPlayerWeaponSystem();
        if (weaponSystem != null)
        {
            currentWeaponID = weaponSystem.CurrentWeaponID;
        }
    }

    /// <summary>
    /// 更新武器显示
    /// </summary>
    private void UpdateWeaponDisplay()
    {
        // 更新当前武器显示
        var currentWeapon = GetWeaponData(currentWeaponID);
        Debug.Log($"当前武器: {(currentWeapon != null ? $"当前武器: {currentWeapon.weaponName}" : "当前武器: 无")}");

        // 更新选中武器显示
        var selectedWeapon = GetWeaponData(selectedWeaponID);
        Debug.Log($"选中武器: {(selectedWeapon != null ? $"选中武器: {selectedWeapon.weaponName}" : "选中武器: 无")}");

        // 更新所有武器单元格的选中状态
        foreach (var cell in weaponCells)
        {
            if (cell != null)
            {
                string cellWeaponID = cell.GetWeaponID();
                
                // 设置选中状态
                bool isSelected = !string.IsNullOrEmpty(selectedWeaponID) && cellWeaponID == selectedWeaponID;
                cell.SetSelected(isSelected);
                
                // 设置装备状态（当前使用的武器）
                bool isEquipped = !string.IsNullOrEmpty(currentWeaponID) && cellWeaponID == currentWeaponID;
                cell.SetEquipped(isEquipped);
                
                Debug.Log($"武器单元格 {cellWeaponID}: 选中={isSelected}, 装备={isEquipped}");
            }
        }

        // 更新确认按钮状态
        if (confirmButton != null)
        {
            confirmButton.interactable = !string.IsNullOrEmpty(selectedWeaponID) && selectedWeaponID != currentWeaponID;
        }
    }

    /// <summary>
    /// 获取武器数据
    /// </summary>
    private WeaponData GetWeaponData(string weaponID)
    {
        if (string.IsNullOrEmpty(weaponID)) return null;
        return WeaponUpgradeSystem.Instance?.GetOwnedWeaponData(weaponID);
    }
    #endregion

    #region 游戏状态处理
    /// <summary>
    /// 游戏状态改变时 - 简化版本：只在游戏结束时关闭面板
    /// </summary>
    private void OnGameStateChanged(GameManager.GameState newState)
    {
        // 只在游戏结束相关状态时关闭面板，保证用户体验
        if ((newState == GameManager.GameState.GameOver || 
             newState == GameManager.GameState.MainMenu ||
             newState == GameManager.GameState.Victory) && isPanelOpen)
        {
            CloseWeaponSwitchPanel();
        }
    }
    #endregion

    #region 公共接口
    /// <summary>
    /// 是否正在显示武器切换面板
    /// </summary>
    public bool IsPanelOpen()
    {
        return isPanelOpen;
    }

    /// <summary>
    /// 获取当前装备的武器ID
    /// </summary>
    public string GetCurrentWeaponID()
    {
        return currentWeaponID;
    }

    /// <summary>
    /// 强制刷新武器选项
    /// </summary>
    public void RefreshWeaponOptions()
    {
        if (isPanelOpen)
        {
            PopulateWeaponOptions();
        }
    }
    
    /// <summary>
    /// 触发武器切换事件（供外部调用）
    /// </summary>
    public void TriggerWeaponSwitchedEvent(string weaponID)
    {
        OnWeaponSwitched?.Invoke(weaponID);
        Debug.Log($"[WeaponSwitchManager] 外部触发武器切换事件: {weaponID}");
    }
    #endregion

    private void OnDestroy()
    {
        if (GameManager.Instance != null)
        {
            GameManager.OnGameStateChanged -= OnGameStateChanged;
        }
        
        // 取消订阅武器单元格点击事件
        WeaponCellUI.OnWeaponCellClicked -= OnWeaponSelected;
    }

    #region 调试功能
    [ContextMenu("显示武器切换面板")]
    public void ShowPanelDebug()
    {
        ShowWeaponSwitchPanel();
    }

    [ContextMenu("关闭武器切换面板")]
    public void ClosePanelDebug()
    {
        CloseWeaponSwitchPanel();
    }
    #endregion
} 