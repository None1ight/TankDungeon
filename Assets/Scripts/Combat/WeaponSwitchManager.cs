using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;
using Photon.Pun;
using System;

/// <summary>
/// 武器更换管理器 
/// 处理非战斗状态下的武器切换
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

    [Header("状态显示")]
    [Tooltip("当前武器显示")]
    public Text currentWeaponText;
    
    [Tooltip("选中武器显示")]
    public Text selectedWeaponText;

    [Header("武器切换热键")]
    [Tooltip("打开武器切换面板的快捷键")]
    public KeyCode weaponSwitchKey = KeyCode.Tab;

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
        
        // 监听游戏状态变化
        if (GameManager.Instance != null)
        {
            GameManager.OnGameStateChanged += OnGameStateChanged;
        }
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

        // 快速武器切换（数字键1-9）
        HandleQuickWeaponSwitch();
    }

    /// <summary>
    /// 处理快速武器切换
    /// </summary>
    private void HandleQuickWeaponSwitch()
    {
        // 检测数字键1-9
        for (int i = 1; i <= 9; i++)
        {
            if (Input.GetKeyDown(KeyCode.Alpha0 + i))
            {
                QuickSwitchToWeaponSlot(i - 1); // 转换为0-8的索引
                break;
            }
        }
    }

    /// <summary>
    /// 快速切换到指定武器槽位
    /// </summary>
    private void QuickSwitchToWeaponSlot(int slotIndex)
    {
        var ownedWeapons = WeaponUpgradeSystem.Instance?.GetOwnedWeapons();
        if (ownedWeapons == null || slotIndex >= ownedWeapons.Count) return;

        var targetWeapon = ownedWeapons[slotIndex];
        if (targetWeapon.weaponID != currentWeaponID)
        {
            SwitchToWeapon(targetWeapon.weaponID);
            
            // 显示快速切换提示
            ShowQuickSwitchFeedback(targetWeapon.weaponName);
        }
    }

    /// <summary>
    /// 显示快速切换反馈
    /// </summary>
    private void ShowQuickSwitchFeedback(string weaponName)
    {
        Debug.Log($"快速切换到: {weaponName}");
        
        // 通知HUD显示反馈
        var weaponHUD = FindObjectOfType<WeaponSwitchHUD>();
        if (weaponHUD != null)
        {
            weaponHUD.ShowQuickSwitchFeedback(weaponName);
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
        
        // 不暂停游戏，允许实时切换
        // Time.timeScale = 0f; // 移除暂停
        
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

        // 不需要恢复游戏时间，因为没有暂停
        // Time.timeScale = 1f; // 移除恢复
        
        // 触发事件
        OnWeaponSwitchPanelClosed?.Invoke();
        
        Debug.Log("武器更换面板已关闭");
    }

    /// <summary>
    /// 检查是否可以更换武器（现在随时可以切换）
    /// </summary>
    public bool CanSwitchWeapons()
    {
        // 只要游戏在运行状态就可以切换武器
        if (GameManager.Instance == null) return false;
        
        var currentState = GameManager.Instance.currentGameState;
        return currentState == GameManager.GameState.Playing || 
               currentState == GameManager.GameState.Upgrading;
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

        GameObject cellObj = Instantiate(weaponCellPrefab, weaponContainer);
        WeaponCellUI cellUI = cellObj.GetComponent<WeaponCellUI>();
        
        if (cellUI != null)
        {
            cellUI.Setup(weapon, () => OnWeaponSelected(weapon.weaponID));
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
        
        // 更新所有武器选项的选中状态
        foreach (var cell in weaponCells)
        {
            if (cell != null)
            {
                cell.SetSelected(cell.GetWeaponID() == weaponID);
            }
        }
        
        // 更新UI显示
        UpdateWeaponDisplay();
        
        // 播放选择音效
        if (AudioManager.Instance != null)
        {
            AudioManager.Instance.PlayRandomUIClickSound();
        }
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
        // 网络同步
        if (PhotonNetwork.IsMasterClient)
        {
            photonView.RPC("SyncWeaponSwitch", RpcTarget.All, weaponID);
        }
        else
        {
            // 非主客户端直接执行本地切换
            ExecuteWeaponSwitch(weaponID);
        }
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
        // 获取本地玩家的武器系统
        var localPlayer = GameManager.Instance?.GetLocalPlayer();
        if (localPlayer != null)
        {
            var weaponSystem = localPlayer.GetComponent<WeaponSystem>();
            if (weaponSystem != null)
            {
                // 切换武器
                weaponSystem.EquipWeapon(weaponID);
                currentWeaponID = weaponID;
                
                // 触发事件
                OnWeaponSwitched?.Invoke(weaponID);
                
                Debug.Log($"武器已切换为: {weaponID}");
                
                // 播放音效
                if (AudioManager.Instance != null)
                {
                    AudioManager.Instance.PlayRandomUpgradeSound();
                }
            }
        }

        // 关闭面板
        CloseWeaponSwitchPanel();
    }
    #endregion

    #region UI更新
    /// <summary>
    /// 更新当前武器信息
    /// </summary>
    private void UpdateCurrentWeapon()
    {
        var localPlayer = GameManager.Instance?.GetLocalPlayer();
        if (localPlayer != null)
        {
            var weaponSystem = localPlayer.GetComponent<WeaponSystem>();
            if (weaponSystem != null)
            {
                currentWeaponID = weaponSystem.CurrentWeaponID;
            }
        }
    }

    /// <summary>
    /// 更新武器显示
    /// </summary>
    private void UpdateWeaponDisplay()
    {
        // 更新当前武器显示
        if (currentWeaponText != null)
        {
            var currentWeapon = GetWeaponData(currentWeaponID);
            currentWeaponText.text = currentWeapon != null ? $"当前武器: {currentWeapon.weaponName}" : "当前武器: 无";
        }

        // 更新选中武器显示
        if (selectedWeaponText != null)
        {
            var selectedWeapon = GetWeaponData(selectedWeaponID);
            selectedWeaponText.text = selectedWeapon != null ? $"选中武器: {selectedWeapon.weaponName}" : "选中武器: 无";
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
    /// 游戏状态改变时
    /// </summary>
    private void OnGameStateChanged(GameManager.GameState newState)
    {
        // 在特定状态下关闭面板（如游戏结束、主菜单等）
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
    #endregion

    private void OnDestroy()
    {
        if (GameManager.Instance != null)
        {
            GameManager.OnGameStateChanged -= OnGameStateChanged;
        }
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