using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using Photon.Pun;

public partial class UIManager : MonoBehaviour
{
    
    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
            InitializeUI();
        }
        else
        {
            Destroy(gameObject);
        }
    }
    
    // 添加Start方法来订阅事件
    private void Start()
    {
        // 延迟订阅，确保GameManager已经初始化
        StartCoroutine(DelayedSubscribe());
        
        // 🔥 新增：订阅道具事件来更新UI
        SubscribeToItemEvents();
    }
    
    /// <summary>
    /// 🔥 新增：订阅道具事件
    /// </summary>
    private void SubscribeToItemEvents()
    {
        ItemManager.OnItemAdded += OnItemChanged;
        ItemManager.OnItemRemoved += OnItemChanged;
        ItemManager.OnItemStackChanged += OnItemChanged;
        
        Debug.Log("UIManager: 已订阅道具事件");
    }
    
    /// <summary>
    /// 🔥 新增：道具变化时的UI更新回调
    /// </summary>
    private void OnItemChanged(ItemData item)
    {
        Debug.Log($"UIManager: 道具变化，更新UI - {item.itemName}");
        
        // 触发PlayerStats的UI更新
        var localPlayer = LocalPlayerHelper.GetLocalPlayer();
        if (localPlayer != null)
        {
            var playerStats = localPlayer.GetComponent<PlayerStats>();
            if (playerStats != null)
            {
                playerStats.ForceUpdateUI();
            }
        }
    }
    
    private IEnumerator DelayedSubscribe()
    {
        // 等待GameManager初始化
        while (GameManager.Instance == null)
        {
            yield return new WaitForSeconds(0.1f);
        }
        
        Debug.Log("UIManager: 开始订阅GameManager事件");
        // 订阅GameManager的游戏状态变化事件
        GameManager.OnGameStateChanged += OnGameStateChanged;
        Debug.Log("UIManager: GameManager事件订阅完成");
    }

    // 添加OnDestroy方法来取消订阅事件
    private void OnDestroy()
    {
        // 取消订阅事件，防止内存泄漏
        if (GameManager.Instance != null)
        {
            GameManager.OnGameStateChanged -= OnGameStateChanged;
        }
        
        // 🔥 新增：取消订阅道具事件
        ItemManager.OnItemAdded -= OnItemChanged;
        ItemManager.OnItemRemoved -= OnItemChanged;
        ItemManager.OnItemStackChanged -= OnItemChanged;
    }
    
    private void InitializeUI()
    {
        // 设置按钮事件
        if (startGameButton != null)
            startGameButton.onClick.AddListener(OnStartGameClicked);
        
        if (multiplayerButton != null)
            multiplayerButton.onClick.AddListener(OnMultiplayerClicked);
        
        if (settingsButton != null)
            settingsButton.onClick.AddListener(OnSettingsClicked);
        
        if(settingBackButton != null)
            settingBackButton.onClick.AddListener(OnSettingsBackClicked);
        
        if (quitButton != null)
            quitButton.onClick.AddListener(OnQuitClicked);
        
        if (pauseButton != null)
            pauseButton.onClick.AddListener(OnPauseClicked);
        
        if (resumeButton != null)
            resumeButton.onClick.AddListener(OnResumeClicked);
        
        if (menuQuitButton != null)
            menuQuitButton.onClick.AddListener(OnQuitClicked);
        
        if (nextLevelButton != null)
            nextLevelButton.onClick.AddListener(OnNextLevelClicked);

        if (openNextLvPanelButton != null)
            openNextLvPanelButton.onClick.AddListener(OnOpenNextLvPanelClicked);

        // 
        if (gameOverQuitButton != null)
            gameOverQuitButton.onClick.AddListener(OnGameOverQuitClicked);
        
        if (gameOverMainMenuButton != null)
            gameOverMainMenuButton.onClick.AddListener(OnBackMainMenuClicked);

        if (winQuitButton != null)
            winQuitButton.onClick.AddListener(OnGameOverQuitClicked);
        
        // 音量
        if (masterVolumeSlider != null)
            masterVolumeSlider.onValueChanged.AddListener(OnMasterVolumeChanged);
        
        if (musicVolumeSlider != null)
            musicVolumeSlider.onValueChanged.AddListener(OnMusicVolumeChanged);
        
        if (sfxVolumeSlider != null)
            sfxVolumeSlider.onValueChanged.AddListener(OnSFXVolumeChanged);
        
        
        // 初始化面板状态
        ShowMainMenu();
        
        // 加载设置
        LoadSettings();
        
        // 初始化武器UI管理器
        InitializeWeaponUIManager();
        
        // 初始化商店系统UI - 委托给WeaponShopUIManager
        if (weaponShopUIManager != null)
        {
            weaponShopUIManager.InitializeUI();
        }
        
        // 初始化复活系统UI
        InitializeReviveUI();
        InitializeBeingRevivedUI();
    }
    

    /// <summary>
    /// 显示主菜单
    /// </summary>
    public void ShowMainMenu()
    {
        HideAllPanels();
        if (mainMenuPanel != null) mainMenuPanel.SetActive(true);
        
        // 通知游戏管理器
        if (GameManager.Instance != null)
            GameManager.Instance.SetGameState(GameManager.GameState.MainMenu);
    }
    
    /// <summary>
    /// 显示游戏UI
    /// </summary>
    public void ShowGameUI()
    {
        Debug.Log("UIManager: 显示游戏UI");
        HideAllPanels();
        
        if (gameUIPanel != null) 
        {
            gameUIPanel.SetActive(true);
            Debug.Log("游戏UI面板已激活");
        }
        else
        {
            Debug.LogError("gameUIPanel is null!");
        }
        
        // 通知游戏管理器进入游戏状态
        if (GameManager.Instance != null)
        {
            GameManager.Instance.SetGameState(GameManager.GameState.Playing);
        }
    }
    
    /// <summary>
    /// 显示暂停菜单
    /// </summary>
    public void ShowPauseMenu()
    {
        if (pausePanel != null) pausePanel.SetActive(true);
        
    
    }
    
    /// <summary>
    /// 隐藏暂停菜单
    /// </summary>
    public void HidePauseMenu()
    {
        if (pausePanel != null) pausePanel.SetActive(false);
        
        // 通知游戏管理器
        if (GameManager.Instance != null)
            GameManager.Instance.SetGameState(GameManager.GameState.Playing);
    }
    
    /// <summary>
    /// 显示游戏结束
    /// </summary>
    public void ShowGameOver()
    {
        Debug.Log("UIManager: ShowGameOver方法被调用");
        HideAllPanels();
        
        if (gameOverPanel != null)
        {
            gameOverPanel.SetActive(true);
            
            
            Debug.Log("UIManager: GameOver面板已激活");
        }
        else
        {
            Debug.LogError("UIManager: gameOverPanel为null！请在Inspector中分配GameOver面板");
        }
    }
    

    
    public void ShowVictory()
    {
        HideAllPanels();
        if (victoryPanel != null) 
        {
            victoryPanel.SetActive(true);
            
            // 设置下一关按钮的权限
            SetNextLevelButtonPermission();
        }
    }
    
    /// <summary>
    /// 设置下一关按钮的权限（房主专用）
    /// </summary>
    private void SetNextLevelButtonPermission()
    {
        if (GameManager.Instance != null && GameManager.Instance.isMultiplayer)
        {
            bool isMasterClient = PhotonNetwork.IsMasterClient;
            
            // 设置按钮交互性
            if (nextLevelButton != null)
            {
                nextLevelButton.interactable = isMasterClient;
                
                // 设置按钮颜色（房主正常，非房主灰色）
                var colors = nextLevelButton.colors;
                colors.normalColor = isMasterClient ? Color.white : Color.gray;
                colors.highlightedColor = isMasterClient ? new Color(0.9f, 0.9f, 0.9f) : Color.gray;
                colors.selectedColor = isMasterClient ? new Color(0.8f, 0.8f, 0.8f) : Color.gray;
                nextLevelButton.colors = colors;
            }
            
            // 非房主显示等待面板
            if (!isMasterClient)
            {
                if (waitingForHostPanel != null)
                {
                    waitingForHostPanel.SetActive(true);
                }
                
                if (waitingStatusText != null)
                {
                    waitingStatusText.text = "等待房主操作。。。";
                    waitingStatusText.color = Color.yellow;
                }
            }
            else
            {
                // 房主隐藏等待面板
                if (waitingForHostPanel != null)
                {
                    waitingForHostPanel.SetActive(false);
                }
            }
        }
        else
        {
            // 单人模式：正常显示
            if (nextLevelButton != null)
            {
                nextLevelButton.interactable = true;
                var colors = nextLevelButton.colors;
                colors.normalColor = Color.white;
                colors.highlightedColor = new Color(0.9f, 0.9f, 0.9f);
                colors.selectedColor = new Color(0.8f, 0.8f, 0.8f);
                nextLevelButton.colors = colors;
            }
            
            // 单人模式隐藏等待面板
            if (waitingForHostPanel != null)
            {
                waitingForHostPanel.SetActive(false);
            }
        }
    }
    
    /// <summary>
    /// 显示等待主机状态
    /// </summary>
    public void ShowWaitingForHost()
    {
        Debug.Log("UIManager: ShowWaitingForHost方法被调用");
        HideAllPanels();
        
        if (waitingForHostPanel != null)
        {
            waitingForHostPanel.SetActive(true);
            
            // 更新等待状态文本
            if (waitingStatusText != null)
            {
                if (PhotonNetwork.IsMasterClient)
                {
                    waitingStatusText.text = "正在加载下一关...";
                }
                else
                {
                    waitingStatusText.text = "等待主机进入下一关...";
                }
            }
            
            Debug.Log("UIManager: 等待主机面板已激活");
        }
        else
        {
            Debug.LogError("UIManager: waitingForHostPanel为null！请在Inspector中分配等待主机面板");
        }
    }
    
    
    public void ShowSettings()
    {
        if (settingsPanel != null) settingsPanel.SetActive(true);
    }
    
    public void HideSettings()
    {
        if (settingsPanel != null) settingsPanel.SetActive(false);
    }

    private void HideAllPanels()
    {
        // Debug.Log("隐藏所有网络UI面板");
        
        if (mainMenuPanel != null) mainMenuPanel.SetActive(false);
        if (gameUIPanel != null) gameUIPanel.SetActive(false);
        if (pausePanel != null) pausePanel.SetActive(false);
        if (gameOverPanel != null) gameOverPanel.SetActive(false);
        if (victoryPanel != null) victoryPanel.SetActive(false);
        if (settingsPanel != null) settingsPanel.SetActive(false);
        if (waitingForHostPanel != null) waitingForHostPanel.SetActive(false);
        
        // 隐藏网络相关面板
        NetworkUIManager networkUI = FindObjectOfType<NetworkUIManager>();
        if (networkUI != null)
        {
            networkUI.HideAllPanels();
        }
    }
    
    
    public void UpdateHealthBar(float currentHealth, float maxHealth)
    {
        if (healthBar != null)
            healthBar.value = currentHealth / Mathf.Max(1f, maxHealth);
        
        // 同步更新血量数值文本（示例：85/120）
        if (healthValueText != null)
        {
            int cur = Mathf.RoundToInt(currentHealth);
            int max = Mathf.RoundToInt(maxHealth);
            healthValueText.text = $"{cur}/{max}";
        }
    }

    public void UpdateCoin(int coinNum)
    {
        if(coinNumText != null)
            coinNumText.text = coinNum.ToString();
    }
    
    // 按钮事件处理
    private void OnStartGameClicked()
    {
        Debug.Log("单人游戏按钮被点击");
        
        // 隐藏主菜单
        HideAllPanels();
        
        // 启动单人游戏
        if (GameManager.Instance != null)
        {
            GameManager.Instance.StartNewGame(false); // false表示单人游戏
        }
        else
        {
            Debug.LogError("GameManager实例未找到！");
        }
    }
    
    private void OnMultiplayerClicked()
    {
        // 显示网络连接界面，而不是直接开始游戏
        ShowNetworkConnectionUI();
    }

    // 新增方法：显示网络连接界面
    public void ShowNetworkConnectionUI()
    {
        HideAllPanels();
        
        // 找到NetworkUIManager并显示连接界面
        NetworkUIManager networkUI = FindObjectOfType<NetworkUIManager>();
        if (networkUI != null)
        {
            networkUI.ShowConnectionPanel();
        }
        else
        {
            Debug.LogError("NetworkUIManager未找到！");
        }
    }
    
    private void OnSettingsClicked()
    {
        ShowSettings();
    }
    private void OnSettingsBackClicked()
    {
        HideSettings();
    }
    
    
    private void OnQuitClicked()
    {
        #if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
        #else
            Application.Quit();
        #endif
    }
    
    private void OnPauseClicked()
    {
        ShowPauseMenu();
    }
    
    private void OnResumeClicked()
    {
        HidePauseMenu();
    }
    
    private void OnMainMenuClicked()
    {
        ShowMainMenu();
    }
    
    private void OnRestartClicked()
    {
        GameManager.Instance?.StartNewGame(GameManager.Instance.isMultiplayer);
        ShowGameUI();
    }
    
    // 音量设置
    private void OnMasterVolumeChanged(float value)
    {
        AudioManager.Instance?.SetMasterVolume(value);
    }
    
    private void OnMusicVolumeChanged(float value)
    {
        AudioManager.Instance?.SetMusicVolume(value);
    }
    
    private void OnSFXVolumeChanged(float value)
    {
        AudioManager.Instance?.SetSFXVolume(value);
    }
    
    private void LoadSettings()
    {
        if (AudioManager.Instance != null)
        {
            if (masterVolumeSlider != null)
                masterVolumeSlider.value = AudioManager.Instance.masterVolume;
            
            if (musicVolumeSlider != null)
                musicVolumeSlider.value = AudioManager.Instance.musicVolume;
            
            if (sfxVolumeSlider != null)
                sfxVolumeSlider.value = AudioManager.Instance.sfxVolume;
        }
    }
    
    // GameOver面板按钮事件处理
    private void OnGameOverQuitClicked()
    {
        Debug.Log("GameOver: 退出游戏");
        
        // 只在单人模式下恢复时间缩放
        if (GameManager.Instance == null || !GameManager.Instance.isMultiplayer)
        {
            Time.timeScale = 1f;
        }
        
        // 如果是多人游戏，先离开房间
        if (GameManager.Instance != null && GameManager.Instance.isMultiplayer)
        {
            if (PhotonNetworkManager.Instance != null)
            {
                PhotonNetworkManager.Instance.LeaveRoom();
            }
        }
        
        // 退出游戏
        #if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
        #else
            Application.Quit();
        #endif
    }

    private void OnBackMainMenuClicked()
    {
        Debug.Log("返回主菜单");
        
        // 只在单人模式下恢复时间缩放
        if (GameManager.Instance == null || !GameManager.Instance.isMultiplayer)
        {
            Time.timeScale = 1f;
        }
        
        // 如果是多人游戏，需要正确处理房间退出
        if (GameManager.Instance != null && GameManager.Instance.isMultiplayer)
        {
            if (PhotonNetworkManager.Instance != null)
            {
                Debug.Log("多人游戏：开始离开房间流程");
                // 订阅离开房间事件，在离开房间后再重新加载场景
                PhotonNetworkManager.Instance.OnLeftRoomEvent += OnLeftRoomForMainMenu;
                
                // 开始离开房间
                PhotonNetworkManager.Instance.LeaveRoom();
                
                // 显示离开房间的提示（可选）
                ShowLeavingRoomUI();
            }
            else
            {
                Debug.LogError("PhotonNetworkManager未找到，直接重新加载场景");
                ReloadSceneToMainMenu();
            }
        }
        else
        {
            // 单机模式：直接重新加载场景
            Debug.Log("单机模式：直接重新加载场景");
            ReloadSceneToMainMenu();
        }
    }
    
    /// <summary>
    /// 离开房间完成后的回调
    /// </summary>
    private void OnLeftRoomForMainMenu()
    {
        Debug.Log("离开房间完成，重新加载场景到主菜单");
        
        // 取消订阅事件
        if (PhotonNetworkManager.Instance != null)
        {
            PhotonNetworkManager.Instance.OnLeftRoomEvent -= OnLeftRoomForMainMenu;
        }
        
        // 清理所有游戏数据
        CleanupGameData();
        
        // 重新加载场景
        ReloadSceneToMainMenu();
    }
    
    /// <summary>
    /// 显示正在离开房间的UI提示
    /// </summary>
    private void ShowLeavingRoomUI()
    {
        // 可以显示一个简单的"正在返回主菜单..."的提示
        Debug.Log("显示离开房间提示UI");
        // 这里可以添加一个简单的loading提示
    }
    
    /// <summary>
    /// 清理游戏数据
    /// </summary>
    private void CleanupGameData()
    {
        Debug.Log("清理游戏数据");
        
        // 清理GameManager中的玩家列表
        if (GameManager.Instance != null)
        {
            GameManager.Instance.activePlayers.Clear();
        }
        
        // 重置武器系统（如果需要）
        // WeaponUpgradeSystem可能有DontDestroyOnLoad，根据需求决定是否重置
    }
    
    /// <summary>
    /// 重新加载场景到主菜单
    /// </summary>
    private void ReloadSceneToMainMenu()
    {
        Debug.Log("重新加载场景到主菜单");
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }
    
    #region EndRoomPortal集成
    
    // EndRoomPortal引用，用于处理传送门交互
    private EndRoomPortal currentEndPortal;
    
    /// <summary>
    /// 设置传送门按钮状态
    /// </summary>
    /// <param name="canProceed">是否可以进入下一关（来自EndRoomPortal的条件检查）</param>
    /// <param name="endPortal">当前的EndRoomPortal引用</param>
    public void SetEndPortalButtonState(bool canProceed, EndRoomPortal endPortal)
    {
        currentEndPortal = endPortal;
        
        // 控制外部传送门按钮
        if (openNextLvPanelButton != null)
        {
            bool shouldShow = canProceed && endPortal != null;
            
            // 多人模式下需要额外验证房主权限
            // 这里进行双重检查，确保逻辑一致性
            if (GameManager.Instance != null && GameManager.Instance.isMultiplayer)
            {
                bool isMasterClient = PhotonNetwork.IsMasterClient;
                shouldShow = shouldShow && isMasterClient;
                
                Debug.Log($"[传送门按钮] 多人模式状态检查: canProceed={canProceed}, isMasterClient={isMasterClient}, 最终shouldShow={shouldShow}");
            }
            else
            {
                Debug.Log($"[传送门按钮] 单人模式状态检查: canProceed={canProceed}, shouldShow={shouldShow}");
            }
            
            openNextLvPanelButton.gameObject.SetActive(shouldShow);
            openNextLvPanelButton.interactable = shouldShow;
            
            Debug.Log($"外部传送门按钮状态更新: 显示={shouldShow}, 可交互={shouldShow}");
        }
        
        // 原有的nextLevelButton逻辑保持不变（用于Victory面板中）
        if (GameManager.Instance != null && GameManager.Instance.currentGameState == GameManager.GameState.Playing)
        {
            if (nextLevelButton != null)
            {
                // 设置按钮的可见性和交互性
                bool shouldShow = canProceed && endPortal != null;
                nextLevelButton.gameObject.SetActive(shouldShow);
                nextLevelButton.interactable = shouldShow;
                
                Debug.Log($"内部EndPortal按钮状态更新: 显示={shouldShow}, 可交互={shouldShow}");
            }
        }
    }
    
    /// <summary>
    /// 重写OnNextLevelClicked方法，集成EndRoomPortal逻辑
    /// </summary>
    private void OnNextLevelClicked()
    {
    
        // 原有的Victory面板下一关逻辑
        if (GameManager.Instance != null && GameManager.Instance.currentGameState == GameManager.GameState.Victory)
        {
            // 多人模式下检查房主权限
            if (GameManager.Instance.isMultiplayer)
            {
                if (!PhotonNetwork.IsMasterClient)
                {
                    Debug.LogWarning("只有房主可以进入下一关");
                    
                    // 显示等待面板
                    if (waitingForHostPanel != null)
                    {
                        waitingForHostPanel.SetActive(true);
                    }
                    
                    if (waitingStatusText != null)
                    {
                        waitingStatusText.text = "等待房主操作。。。";
                        waitingStatusText.color = Color.red;
                    }
                    return;
                }
            }
            
            GameManager.Instance?.LoadNextLevel();
        }
    }
    
    /// <summary>
    /// 外部传送门按钮点击事件 - 显示下一关选择面板
    /// </summary>
    private void OnOpenNextLvPanelClicked()
    {
        Debug.Log("[UIManager] 外部传送门按钮被点击");
        
        // 检查游戏状态
        if (GameManager.Instance == null)
        {
            Debug.LogError("GameManager实例未找到");
            return;
        }
        
        // 只在游戏进行中才允许触发
        if (GameManager.Instance.currentGameState != GameManager.GameState.Playing)
        {
            Debug.LogWarning("只能在游戏进行中触发传送门");
            ShowNotification("当前状态无法操作传送门！");
            return;
        }
        
        // 多人模式下检查房主权限
        if (GameManager.Instance.isMultiplayer)
        {
            if (!PhotonNetwork.IsMasterClient)
            {
                Debug.LogWarning("只有房主可以触发下一关面板");
                ShowNotification("只有房主可以操作传送门！");
                return;
            }
            
            // 检查网络连接状态
            if (!PhotonNetwork.IsConnectedAndReady || !PhotonNetwork.InRoom)
            {
                Debug.LogWarning("网络连接不稳定，无法操作传送门");
                ShowNotification("网络连接不稳定，请稍后再试！");
                return;
            }
        }
        
        // 检查EndRoomPortal引用和状态
        if (currentEndPortal != null)
        {
            Debug.Log("[UIManager] 通过外部按钮触发传送门");
            currentEndPortal.TriggerNextLevel();
        }
        else
        {
            Debug.LogWarning("没有找到当前的EndRoomPortal引用");
            ShowNotification("传送门尚未激活！请确保玩家在传送门范围内。");
        }
    }
    
    /// <summary>
    /// 清理EndRoomPortal引用
    /// </summary>
    public void ClearEndPortalReference()
    {
        currentEndPortal = null;
        
        // 隐藏外部传送门按钮
        if (openNextLvPanelButton != null)
        {
            openNextLvPanelButton.gameObject.SetActive(false);
        }
        
        // 隐藏内部传送门按钮
        if (nextLevelButton != null && GameManager.Instance != null && GameManager.Instance.currentGameState == GameManager.GameState.Playing)
        {
            nextLevelButton.gameObject.SetActive(false);
        }
    }
    
    
    #endregion
    
    // 响应游戏状态变化
    public void OnGameStateChanged(GameManager.GameState newState)
    {
        Debug.Log($"UIManager: 接收到游戏状态变化 -> {newState}");
        
        // 状态变化时清理EndRoomPortal引用（除了Playing状态）
        if (newState != GameManager.GameState.Playing)
        {
            ClearEndPortalReference();
        }
        
        switch (newState)
        {
            case GameManager.GameState.MainMenu:
                ShowMainMenu();
                break;
            case GameManager.GameState.Playing:
                ShowGameUI();
                break;
            case GameManager.GameState.Paused:
                ShowPauseMenu();
                break;
            case GameManager.GameState.GameOver:
                Debug.Log("UIManager: 准备显示GameOver面板");
                ShowGameOver();
                break;
            case GameManager.GameState.Victory:
                ShowVictory();
                break;
            case GameManager.GameState.WaitingForHost:
                Debug.Log("UIManager: 准备显示等待主机面板");
                ShowWaitingForHost();
                break;
        }
    }

    /// <summary>
    /// 淡出效果
    /// </summary>
    /// <param name="duration">淡出时间</param>
    /// <param name="onComplete">淡出完成回调</param>
    public void FadeOut(float duration, System.Action onComplete = null)
    {
        CreateFadePanelIfNeeded();
        StartCoroutine(FadeCoroutine(0f, 1f, duration, onComplete));
    }

    /// <summary>
    /// 淡入效果
    /// </summary>
    /// <param name="duration">淡入时间</param>
    /// <param name="onComplete">淡入完成回调</param>
    public void FadeIn(float duration, System.Action onComplete = null)
    {
        CreateFadePanelIfNeeded();
        StartCoroutine(FadeCoroutine(1f, 0f, duration, onComplete));
    }

    private void CreateFadePanelIfNeeded()
    {
        if (fadePanel != null) return;
        
        // 创建专用的淡入淡出Canvas
        GameObject canvasObj = new GameObject("FadeCanvas");
        fadeCanvas = canvasObj.AddComponent<Canvas>();
        fadeCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        fadeCanvas.sortingOrder = 1000; // 确保在最顶层
        canvasObj.AddComponent<UnityEngine.UI.GraphicRaycaster>();
        DontDestroyOnLoad(canvasObj);
        
        // 创建淡入淡出面板
        fadePanel = new GameObject("FadePanel");
        fadePanel.transform.SetParent(canvasObj.transform, false);
        
        // 添加RectTransform并设置为全屏
        RectTransform rectTransform = fadePanel.AddComponent<RectTransform>();
        rectTransform.anchorMin = Vector2.zero;
        rectTransform.anchorMax = Vector2.one;
        rectTransform.offsetMin = Vector2.zero;
        rectTransform.offsetMax = Vector2.zero;
        
        // 添加Image组件
        fadeImage = fadePanel.AddComponent<UnityEngine.UI.Image>();
        fadeImage.color = new Color(0, 0, 0, 0); // 黑色，初始透明
        
        // 初始状态为不可见
        fadePanel.SetActive(false);
    }

    private IEnumerator FadeCoroutine(float startAlpha, float targetAlpha, float duration, System.Action onComplete)
    {
        CreateFadePanelIfNeeded();
        
        if (fadePanel != null) fadePanel.SetActive(true);
        
        float elapsed = 0f;
        Color color = fadeImage.color;
        
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float alpha = Mathf.Lerp(startAlpha, targetAlpha, elapsed / duration);
            color.a = alpha;
            fadeImage.color = color;
            yield return null;
        }
        
        color.a = targetAlpha;
        fadeImage.color = color;
        
        if (targetAlpha <= 0f && fadePanel != null)
        {
            fadePanel.SetActive(false);
        }
        
        onComplete?.Invoke();
    }
    
    #region 武器系统UI管理 - 已迁移到WeaponUIManager
    
    /// <summary>
    /// 初始化武器UI管理器
    /// </summary>
    private void InitializeWeaponUIManager()
    {
        // 自动查找WeaponUIManager如果没有手动设置
        if (weaponUIManager == null)
        {
            weaponUIManager = FindObjectOfType<WeaponUIManager>();
            if (weaponUIManager == null)
            {
                Debug.LogWarning("场景中没有找到WeaponUIManager组件！请添加WeaponUIManager到场景中。");
            }
            else
            {
                Debug.Log("自动找到WeaponUIManager组件");
            }
        }
        
        // 设置商店切换按钮（如果存在）
        if (toggleShopButton != null && weaponShopUIManager != null)
        {
            toggleShopButton.onClick.AddListener(() => {
                Debug.Log("[UIManager] 商店按钮被点击");
                weaponShopUIManager.ToggleShopDisplay();
            });
            Debug.Log("[UIManager] 商店按钮事件绑定成功");
        }
        else
        {
            if (toggleShopButton == null)
                Debug.LogWarning("[UIManager] toggleShopButton 未配置");
            if (weaponShopUIManager == null)
                Debug.LogWarning("[UIManager] weaponShopUIManager 未配置");
        }
    }
    
    // 武器系统UI管理功能已完全迁移到WeaponUIManager中
    // 如需访问武器相关功能，请使用 weaponUIManager 引用
    #endregion
    
    #region 商店系统UI管理 - 简化版本

    
    /// <summary>
    /// 更新商店显示 - 委托给WeaponShopUIManager
    /// </summary>
    public void UpdateShopDisplay()
    {
        if (weaponShopUIManager != null)
        {
            weaponShopUIManager.UpdateShopDisplay();
        }
    }
    
    #endregion
    
    #region 通知系统
    
    /// <summary>
    /// 显示通知
    /// </summary>
    public void ShowNotification(string message)
    {
        if (notificationText != null)
        {
            notificationText.text = message;
        }
        
        if (notificationPanel != null)
        {
            notificationPanel.SetActive(true);
            StartCoroutine(HideNotificationAfterDelay());
        }
        
        Debug.Log($"通知: {message}");
    }
    
    /// <summary>
    /// 显示升级通知
    /// </summary>
    public void ShowUpgradeNotification(string weaponName, string upgradeName, int level)
    {
        string message = $"升级获得: {weaponName} - {upgradeName} 等级 {level}";
        
        // 优先使用预制体通知
        if (upgradeNotifyPrefab != null)
        {
            ShowNotificationWithPrefab(message, NotificationType.Upgrade);
        }
        else
        {
            ShowNotification(message);
        }
    }
    
    /// <summary>
    /// 显示武器解锁通知
    /// </summary>
    public void ShowWeaponUnlockedNotification(string weaponName)
    {
        string message = $"新武器解锁: {weaponName}";
        
        // 优先使用预制体通知
        if (weaponUnlockPrefab != null)
        {
            ShowNotificationWithPrefab(message, NotificationType.WeaponUnlock);
        }
        else
        {
            ShowNotification(message);
        }
    }
    
    private IEnumerator HideNotificationAfterDelay()
    {
        yield return new WaitForSeconds(notificationDuration);
        
        if (notificationPanel != null)
        {
            notificationPanel.SetActive(false);
        }
    }
    
    #endregion
    
    #region 复活系统UI管理
    
    /// <summary>
    /// 初始化复活系统UI
    /// </summary>
    private void InitializeReviveUI()
    {
        // 验证UI组件完整性 
        ValidateReviveUIComponents();
        
        if (reviveButton != null)
        {
            reviveButton.onClick.AddListener(OnReviveButtonClicked);
        }
        
        // 【初始化救援UI为隐藏
        if (reviveUIPanel != null)
        {
            reviveUIPanel.SetActive(false);
        }
        HideReviveUI();
        
        Debug.Log("✅ 救援UI已初始化并隐藏");
    }
    
    /// <summary>
    /// 验证复活UI组件的完整性
    /// </summary>
    private void ValidateReviveUIComponents()
    {
        bool isValid = true;
        
        if (reviveUIPanel == null)
        {
            Debug.LogError("UIManager: reviveUIPanel 未分配！");
            isValid = false;
        }
        
        if (reviveButton == null)
        {
            Debug.LogError("UIManager: reviveButton 未分配！");
            isValid = false;
        }
        
        if (reviveProgressBar == null)
        {
            Debug.LogError("UIManager: reviveProgressBar 未分配！");
            isValid = false;
        }
        
        if (reviveProgressText == null)
        {
            Debug.LogWarning("UIManager: reviveProgressText 未分配，可能影响用户体验");
        }
        
        
        if (isValid)
        {
            Debug.Log("UIManager: 复活UI组件验证通过");
        }
        else
        {
            Debug.LogError("UIManager: 复活UI组件验证失败，请检查Inspector中的字段分配");
        }
    }
    
    /// <summary>
    /// 显示救援UI（救援者使用）
    /// </summary>
    /// <param name="targetPlayerName">目标玩家名称</param>
    public void ShowReviveUI(string targetPlayerName)
    {
        // 确保被救援UI隐藏
        HideBeingRevivedUI();
        
        // 激活救援UI主面板
        SetReviveUIActive(true);
        
        // 显示救援按钮，隐藏进度条
        SetReviveButtonVisible(true);
        SetReviveProgressVisible(false);
        

    }
    
    /// <summary>
    /// 隐藏救援UI（救援者UI）
    /// </summary>
    public void HideReviveUI()
    {
        // 隐藏整个救援UI面板
        SetReviveUIActive(false);
        
        // 重置所有UI组件状态
        SetReviveButtonVisible(false);
        SetReviveProgressVisible(false);
        ResetReviveTexts();
        

    }
    
    /// <summary>
    /// 显示复活进度
    /// </summary>
    public void ShowReviveProgress()
    {
        // 隐藏按钮，显示进度条
        SetReviveButtonVisible(false);
        SetReviveProgressVisible(true);
        
        // 重置进度值
        SetReviveProgressValue(0f);
        
        // 更新提示文本
        SetReviveProgressText("0%");
        
        Debug.Log("[UIManager] 显示复活进度");
    }
    
    /// <summary>
    /// 更新复活进度
    /// </summary>
    /// <param name="progress">进度值 (0-1)</param>
    public void UpdateReviveProgress(float progress)
    {
        // 限制进度值范围
        progress = Mathf.Clamp01(progress);
        
        // 更新进度条
        SetReviveProgressValue(progress);
        
        // 更新进度文本
        int percentage = Mathf.RoundToInt(progress * 100f);
        SetReviveProgressText($"{percentage}%");
    }
    
    /// <summary>
    /// 复活完成处理
    /// </summary>
    public void OnReviveCompleted()
    {
        HideReviveUI();
        ShowNotification("队友复活成功！");
        Debug.Log("[UIManager] 复活完成，UI已隐藏");
    }
    
    /// <summary>
    /// 复活取消处理
    /// </summary>
    public void OnReviveCancelled()
    {
        HideReviveUI();
        ShowNotification("复活已取消");
        Debug.Log("[UIManager] 复活取消，UI已隐藏");
    }
    
    /// <summary>
    /// 复活按钮点击事件
    /// </summary>
    private void OnReviveButtonClicked()
    {
        Debug.Log("[UIManager] 复活按钮被点击");
        
        // 通知复活系统开始复活
        var localPlayer = GameManager.Instance?.GetLocalPlayer();
        if (localPlayer != null)
        {
            var reviveSystem = localPlayer.GetComponent<ReviveSystem>();
            if (reviveSystem != null)
            {
                reviveSystem.OnReviveButtonPressed();
            }
            else
            {
                Debug.LogError("[UIManager] 本地玩家没有ReviveSystem组件");
            }
        }
        else
        {
            Debug.LogError("[UIManager] 找不到本地玩家");
        }
    }
    
    #region 复活UI字段操作方法 - 统一管理所有UI组件
    
    /// <summary>
    /// 设置复活UI面板激活状态
    /// </summary>
    private void SetReviveUIActive(bool active)
    {
        if (reviveUIPanel != null)
        {
            reviveUIPanel.SetActive(active);
        }
    }
    
    /// <summary>
    /// 设置复活按钮可见性
    /// </summary>
    private void SetReviveButtonVisible(bool visible)
    {
        if (reviveButton != null)
        {
            reviveButton.gameObject.SetActive(visible);
            if (visible)
            {
                reviveButton.interactable = true;
            }
        }
    }
    
    /// <summary>
    /// 设置复活进度条可见性
    /// </summary>
    private void SetReviveProgressVisible(bool visible)
    {
        if (reviveProgressBar != null)
        {
            reviveProgressBar.gameObject.SetActive(visible);
        }
        
        if (reviveProgressText != null)
        {
            reviveProgressText.gameObject.SetActive(visible);
        }
    }
    
    /// <summary>
    /// 设置复活进度值
    /// </summary>
    private void SetReviveProgressValue(float value)
    {
        if (reviveProgressBar != null)
        {
            reviveProgressBar.value = value;
        }
    }
    
    
    /// <summary>
    /// 设置复活进度文本
    /// </summary>
    private void SetReviveProgressText(string text)
    {
        if (reviveProgressText != null)
        {
            reviveProgressText.text = text;
        }
    }
    

    
    /// <summary>
    /// 重置所有复活文本
    /// </summary>
    private void ResetReviveTexts()
    {
        SetReviveProgressText("");

    }
    
    #endregion
    
    #region 被救援状态UI管理
    
    /// <summary>
    /// 显示被救援状态UI（被救援者使用）
    /// </summary>
    public void ShowBeingRevivedUI(string reviverName)
    {
        // 【关键】确保救援UI隐藏
        HideReviveUI();
        
        if (beingRevivedPanel != null)
        {
            SetBeingRevivedUIActive(true);
            SetBeingRevivedText($"正在被 {reviverName} 救援...");
            SetBeingRevivedProgressValue(0f);
        }
        

    }
    
    /// <summary>
    /// 隐藏被救援状态UI（被救援者UI）
    /// </summary>
    public void HideBeingRevivedUI()
    {
        if (beingRevivedPanel != null)
        {
            SetBeingRevivedUIActive(false);
        }
        

    }
    
    /// <summary>
    /// 更新被救援进度
    /// </summary>
    public void UpdateBeingRevivedProgress(float progress)
    {
        SetBeingRevivedProgressValue(progress);
        
        int percentage = Mathf.RoundToInt(progress * 100);
        SetBeingRevivedText($"正在被救援中～（{percentage}%）");
    }
    
    /// <summary>
    /// 被救援完成
    /// </summary>
    public void OnBeingRevivedCompleted()
    {
        HideBeingRevivedUI();
        ShowNotification("你已被队友救援！");
    }
    
    /// <summary>
    /// 被救援取消
    /// </summary>
    public void OnBeingRevivedCancelled()
    {
        HideBeingRevivedUI();
        ShowNotification("救援已中断");
    }
    
    // 被救援UI组件控制助手方法
    private void SetBeingRevivedUIActive(bool active)
    {
        if (beingRevivedPanel != null)
        {
            beingRevivedPanel.SetActive(active);
        }
    }
    
    private void SetBeingRevivedText(string text)
    {
        if (beingRevivedProcessText != null)
        {
            beingRevivedProcessText.text = text;
        }
    }
    
    /// <summary>
    /// 设置被救援进度值
    /// </summary>
    private void SetBeingRevivedProgressValue(float value)
    {
        if (beingRevivedProgressBar != null)
        {
            beingRevivedProgressBar.value = value;
        }
    }
    
    /// <summary>
    /// 初始化被救援UI
    /// </summary>
    private void InitializeBeingRevivedUI()
    {
        // 【关键】强制初始化被救援UI为隐藏状态
        if (beingRevivedPanel != null)
        {
            beingRevivedPanel.SetActive(false);
        }
        HideBeingRevivedUI();
        
        Debug.Log("被救援UI已初始化并隐藏");
    }
    
    #endregion
    
    #endregion
    
    #region Update循环
    
    private void Update()
    {
        // 武器UI更新已迁移到WeaponUIManager中自动处理
        // 但可以委托处理武器输入
        if (weaponUIManager != null)
        {
            weaponUIManager.HandleWeaponInput();
        }
        
        // 金币UI每帧刷新（仅当数值变化时写入）
        if (coinNumText != null && WeaponUpgradeSystem.Instance != null)
        {
            int coins = WeaponUpgradeSystem.Instance.playerCoins;
            if (coins != _lastCoinShown)
            {
                _lastCoinShown = coins;
                coinNumText.text = coins.ToString();
            }
        }
        
        // 实时检查外部传送门按钮的权限状态（多人游戏中房主状态可能变化）
        if (openNextLvPanelButton != null && currentEndPortal != null && 
            GameManager.Instance != null && GameManager.Instance.isMultiplayer)
        {
            bool currentlyVisible = openNextLvPanelButton.gameObject.activeSelf;
            bool isMasterClient = PhotonNetwork.IsMasterClient;
            
            // 如果房主状态发生变化，需要重新评估按钮状态
            if (currentlyVisible && !isMasterClient)
            {
                // 不再是房主，立即隐藏按钮
                openNextLvPanelButton.gameObject.SetActive(false);
                Debug.Log("[传送门按钮] 房主权限丢失，隐藏按钮");
            }
            else if (!currentlyVisible && isMasterClient && GameManager.Instance.currentGameState == GameManager.GameState.Playing)
            {
                // 成为新房主，需要重新检查传送门状态
                // 让EndRoomPortal重新评估是否应该显示按钮
                Debug.Log("[传送门按钮] 获得房主权限，重新检查传送门状态");
                if (currentEndPortal != null)
                {
                    // 触发传送门重新评估UI状态
                    currentEndPortal.ForceUpdateUIVisibility();
                }
            }
        }
        
        // EndRoomPortal集成调试验证（仅在开发模式下）
        #if UNITY_EDITOR
        if (currentEndPortal != null && Input.GetKeyDown(KeyCode.P))
        {
            Debug.Log($"[调试] 当前EndRoomPortal: {currentEndPortal.name}, 外部按钮状态: {(openNextLvPanelButton != null ? openNextLvPanelButton.gameObject.activeSelf.ToString() : "null")}, 内部按钮状态: {(nextLevelButton != null ? nextLevelButton.gameObject.activeSelf.ToString() : "null")}");
        }
        #endif
        
        // 如需要可以在这里添加其他UI更新逻辑
    }
    
    #endregion
    
    #region UI配置和动态创建
    

    
    /// <summary>
    /// 动态创建武器槽UI - 已迁移到WeaponUIManager
    /// </summary>
    public GameObject CreateWeaponSlotUI(Transform parent, string weaponID, int slotIndex)
    {
        // 此功能已迁移到WeaponUIManager中
        if (weaponUIManager != null)
        {
            Debug.LogWarning("武器UI创建功能已迁移到WeaponUIManager，请使用 weaponUIManager 进行操作");
        }
        else
        {
            Debug.LogError("WeaponUIManager未配置，无法创建武器槽UI");
        }
        return null;
    }
    
    /// <summary>
    /// 动态创建通知UI
    /// </summary>
    public GameObject CreateNotificationUI(string message, NotificationType type = NotificationType.Info)
    {
        GameObject prefab = GetNotificationPrefab(type);
        if (prefab == null)
        {
            Debug.LogError($"通知预制体未配置: {type}");
            return null;
        }
        
        GameObject notificationUI = Instantiate(prefab, notificationPanel?.transform ?? transform);
        
        var notificationText = notificationUI.GetComponentInChildren<Text>();
        if (notificationText != null)
        {
            notificationText.text = message;
        }
        
        // 自动销毁通知
        StartCoroutine(DestroyNotificationAfterDelay(notificationUI, notificationDuration));
        
        return notificationUI;
    }
    
    /// <summary>
    /// 根据通知类型获取预制体
    /// </summary>
    private GameObject GetNotificationPrefab(NotificationType type)
    {
        switch (type)
        {
            case NotificationType.WeaponUnlock:
                return weaponUnlockPrefab;
            case NotificationType.Upgrade:
                return upgradeNotifyPrefab;
            case NotificationType.Info:
            default:
                return notificationPrefab;
        }
    }
    
    /// <summary>
    /// 创建伤害数字UI
    /// </summary>
    public GameObject CreateDamageNumberUI(Vector3 worldPosition, float damage, bool isCritical = false)
    {
        if (damageNumberPrefab == null)
        {
            Debug.LogError("伤害数字预制体未配置");
            return null;
        }
        
        GameObject damageUI = Instantiate(damageNumberPrefab);
        
        
        damageUI.transform.position = worldPosition;
        
        var damageText = damageUI.GetComponentInChildren<Text>();
        if (damageText != null)
        {
            damageText.text = damage.ToString();
            if (isCritical)
            {
                damageText.color = Color.red;
                damageText.fontSize = (int)(damageText.fontSize * 1.5f);
            }
        }
        
        // 添加动画效果
        StartCoroutine(AnimateDamageNumber(damageUI));
        
        return damageUI;
    }
    
    /// <summary>
    /// 伤害数字动画
    /// </summary>
    private IEnumerator AnimateDamageNumber(GameObject damageUI)
    {
        float duration = 2f;
        Vector3 startPos = damageUI.transform.position;
        Vector3 endPos = startPos + Vector3.up * 2f;
        
        for (float t = 0; t < duration; t += Time.deltaTime)
        {
            float progress = t / duration;
            damageUI.transform.position = Vector3.Lerp(startPos, endPos, progress);
            
            var canvasGroup = damageUI.GetComponent<CanvasGroup>();
            if (canvasGroup != null)
            {
                canvasGroup.alpha = 1f - progress;
            }
            
            yield return null;
        }
        
        Destroy(damageUI);
    }
    
    /// <summary>
    /// 延迟销毁通知
    /// </summary>
    private IEnumerator DestroyNotificationAfterDelay(GameObject notification, float delay)
    {
        yield return new WaitForSeconds(delay);
        
        if (notification != null)
        {
            Destroy(notification);
        }
    }
    
    /// <summary>
    /// 重构ShowNotification方法以使用动态创建
    /// </summary>
    public void ShowNotificationWithPrefab(string message, NotificationType type = NotificationType.Info)
    {
        CreateNotificationUI(message, type);
    }
    
    #endregion
}

/// <summary>
/// 通知类型枚举
/// </summary>
public enum NotificationType
{
    Info,           // 普通信息
    WeaponUnlock,   // 武器解锁
    Upgrade,        // 升级通知
    Warning,        // 警告
    Error           // 错误
} 