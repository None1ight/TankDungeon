using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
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
        
        if (mainMenuButton != null)
            mainMenuButton.onClick.AddListener(OnMainMenuClicked);
        
        if (restartButton != null)
            restartButton.onClick.AddListener(OnRestartClicked);
        
        if (nextLevelButton != null)
            nextLevelButton.onClick.AddListener(OnNextLevelClicked);
        
        // 控制说明按钮
        if (showControlsButton != null)
            showControlsButton.onClick.AddListener(ShowControls);
        
        if (hideControlsButton != null)
            hideControlsButton.onClick.AddListener(HideControls);
        
        // 在Start或Awake中初始化确认按钮
        if (confirmAbilityButton != null)
        {
            confirmAbilityButton.onClick.AddListener(OnConfirmAbilityClicked);
            confirmAbilityButton.interactable = false; // 初始不可点击
        }
        
        // 设置滑块事件
        if (masterVolumeSlider != null)
            masterVolumeSlider.onValueChanged.AddListener(OnMasterVolumeChanged);
        
        if (musicVolumeSlider != null)
            musicVolumeSlider.onValueChanged.AddListener(OnMusicVolumeChanged);
        
        if (sfxVolumeSlider != null)
            sfxVolumeSlider.onValueChanged.AddListener(OnSFXVolumeChanged);
        
        // 初始化控制说明文本
        if (controlsText != null)
        {
            // 如果有InputController，使用它的控制说明
            if (InputController.Instance != null)
            {
                controlsText.text = InputController.Instance.GetControlsInfoText();
            }
            else
            {
                controlsText.text = controlsInfo;
            }
        }
        
        // 初始化面板状态
        ShowMainMenu();
        
        // 加载设置
        LoadSettings();
        
        // 初始化武器系统UI
        InitializeWeaponUI();
        
        // 初始化商店系统UI - 委托给WeaponShopUIManager
        if (weaponShopUIManager != null)
        {
            weaponShopUIManager.InitializeUI();
        }
        
        // 初始化复活系统UI
        InitializeReviveUI();
        InitializeBeingRevivedUI();
        
        // 验证UI配置
        ValidateUIConfiguration();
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
        
        // 通知游戏管理器
        if (GameManager.Instance != null)
            GameManager.Instance.SetGameState(GameManager.GameState.Paused);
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
        HideAllPanels();
        if (gameOverPanel != null) gameOverPanel.SetActive(true);
    }
    
    public void ShowVictory()
    {
        HideAllPanels();
        if (victoryPanel != null) victoryPanel.SetActive(true);
    }
    
    public void ShowUpgradePanel()
    {
        if (upgradePanel != null)
        {
            upgradePanel.SetActive(true);
            Time.timeScale = 0f; // 暂停游戏

            // 从能力管理器获取3个随机能力
            var abilities = AbilityManager.Instance.GetRandomAbilities(3);
            DisplayAbilities(abilities);
        }
    }

    private void DisplayAbilities(List<Ability> abilities)
    {
        // 清理旧的选项
        foreach (Transform child in abilityContainer)
        {
            Destroy(child.gameObject);
        }
        currentAbilityOptions.Clear();
        selectedAbilityOption = null;
        if (confirmAbilityButton != null) confirmAbilityButton.interactable = false;

        // 创建新的能力选项
        foreach (var ability in abilities)
        {
            GameObject optionGO = Instantiate(abilityOptionPrefab, abilityContainer);
            AbilityOptionUI optionUI = optionGO.GetComponent<AbilityOptionUI>();
            if (optionUI != null)
            {
                optionUI.Setup(ability, OnAbilityOptionSelected);
                currentAbilityOptions.Add(optionUI);
            }
        }
    }

    private void OnAbilityOptionSelected(AbilityOptionUI selectedOption)
    {
        selectedAbilityOption = selectedOption;

        // 更新所有选项的视觉状态
        foreach (var option in currentAbilityOptions)
        {
            option.SetSelected(option == selectedOption);
        }
        
        // 激活确认按钮
        if (confirmAbilityButton != null) confirmAbilityButton.interactable = true;
    }

    private void OnConfirmAbilityClicked()
    {
        if (selectedAbilityOption != null)
        {
            Ability selectedAbility = selectedAbilityOption.GetAbility();
            
            // 通过网络同步应用能力到本地玩家
            PlayerController localPlayer = GameManager.Instance?.GetLocalPlayer();
            if (localPlayer != null && localPlayer.isAlive)
            {
                // 使用RPC同步能力应用
                localPlayer.photonView.RPC("ApplyAbility", RpcTarget.All, 
                    selectedAbility.abilityName, 
                    (int)selectedAbility.type, 
                    selectedAbility.value);
            }

            HideUpgradePanel();
        }
    }

    public void HideUpgradePanel()
    {
        if (upgradePanel != null)
        {
            upgradePanel.SetActive(false);
            Time.timeScale = 1f; // 恢复游戏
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
    
    public void ShowControls()
    {
        if (controlsPanel != null) controlsPanel.SetActive(true);
    }
    
    public void HideControls()
    {
        if (controlsPanel != null) controlsPanel.SetActive(false);
    }
    
    public void ToggleControls()
    {
        if (controlsPanel != null)
        {
            controlsPanel.SetActive(!controlsPanel.activeSelf);
        }
    }
    
    private void HideAllPanels()
    {
        // Debug.Log("隐藏所有网络UI面板");
        
        if (mainMenuPanel != null) mainMenuPanel.SetActive(false);
        if (gameUIPanel != null) gameUIPanel.SetActive(false);
        if (pausePanel != null) pausePanel.SetActive(false);
        if (gameOverPanel != null) gameOverPanel.SetActive(false);
        if (victoryPanel != null) victoryPanel.SetActive(false);
        if (upgradePanel != null) upgradePanel.SetActive(false);
        if (settingsPanel != null) settingsPanel.SetActive(false);
        if (controlsPanel != null) controlsPanel.SetActive(false);
        
        // 隐藏网络相关面板
        NetworkUIManager networkUI = FindObjectOfType<NetworkUIManager>();
        if (networkUI != null)
        {
            networkUI.HideAllPanels();
        }
    }
    
    public void UpdateLevelText(int level)
    {
        if (levelText != null)
            levelText.text = $"关卡 {level}";
    }
    
    public void UpdateScoreText(int score)
    {
        if (scoreText != null)
            scoreText.text = $"分数: {score}";
    }
    
    public void UpdateHealthBar(float currentHealth, float maxHealth)
    {
        if (healthBar != null)
            healthBar.value = currentHealth / maxHealth;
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
    
    private void OnNextLevelClicked()
    {
        GameManager.Instance?.LoadNextLevel();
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
    
    // 响应游戏状态变化
    public void OnGameStateChanged(GameManager.GameState newState)
    {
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
                ShowGameOver();
                break;
            case GameManager.GameState.Victory:
                ShowVictory();
                break;
        }
    }
    
    // 显示控制提示（游戏中显示）
    public void ShowControlHints(bool show)
    {
        // 显示简化的控制提示
        if (controlsText != null && show)
        {
            if (InputController.Instance != null)
            {
                controlsText.text = InputController.Instance.GetControlsInfoText();
            }
            else
            {
                controlsText.text = "WASD: 移动 | 鼠标: 瞄准 | 鼠标左键: 射击 | E: 交互 | ESC: 暂停";
            }
        }
    }
    
    // 更新多人游戏UI
    public void UpdateMultiplayerUI(int playerCount, int maxPlayers)
    {
        // 更新玩家数量显示
        if (scoreText != null)
        {
            scoreText.text = $"玩家: {playerCount}/{maxPlayers}";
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
    
    #region 武器系统UI管理
    
    private WeaponSystem weaponSystem;
    
    /// <summary>
    /// 初始化武器UI
    /// </summary>
    private void InitializeWeaponUI()
    {
        // 等待本地玩家准备好后再获取武器系统
        StartCoroutine(FindLocalPlayerWeaponSystem());
        
        // 设置装弹按钮
        if (reloadButton != null)
        {
            reloadButton.onClick.AddListener(() => 
            {
                weaponSystem?.StartReload();
            });
        }
        
        // 设置武器切换按钮
        for (int i = 0; i < weaponSwitchButtons.Length; i++)
        {
            int index = i;
            if (weaponSwitchButtons[i] != null)
            {
                weaponSwitchButtons[i].onClick.AddListener(() => 
                {
                    SwitchWeapon(index);
                });
            }
        }
        
        // 设置商店切换按钮
        if (toggleShopButton != null)
        {
            toggleShopButton.onClick.AddListener(ToggleShopDisplay);
        }
    }
    
    /// <summary>
    /// 查找本地玩家的武器系统
    /// </summary>
    private System.Collections.IEnumerator FindLocalPlayerWeaponSystem()
    {
        // 等待玩家和武器系统管理器准备好
        while (GameManager.Instance == null || WeaponSystemManager.Instance == null)
        {
            yield return new WaitForSeconds(0.1f);
        }
        
        // 等待本地玩家生成
        PlayerController localPlayer = null;
        float timeout = 10f; // 10秒超时
        float timer = 0f;
        
        while (localPlayer == null && timer < timeout)
        {
            var players = FindObjectsOfType<PlayerController>();
            foreach (var player in players)
            {
                // 查找本地玩家
                if (player.photonView == null || player.photonView.IsMine || !GameManager.Instance.isMultiplayer)
                {
                    localPlayer = player;
                    break;
                }
            }
            
            if (localPlayer == null)
            {
                timer += 0.1f;
                yield return new WaitForSeconds(0.1f);
            }
        }
        
        if (localPlayer != null)
        {
            weaponSystem = localPlayer.GetComponent<WeaponSystem>();
            if (weaponSystem == null)
            {
                // 如果本地玩家没有武器系统，请求WeaponSystemManager创建
                WeaponSystemManager.Instance.SetupPlayerWeaponSystem(localPlayer);
                weaponSystem = localPlayer.GetComponent<WeaponSystem>();
            }
            
            Debug.Log($"找到本地玩家武器系统: {weaponSystem != null}");
        }
        else
        {
            Debug.LogWarning("未能找到本地玩家");
        }
    }
    
    /// <summary>
    /// 更新武器UI显示
    /// </summary>
    public void UpdateWeaponUI()
    {
        if (weaponSystem == null) return;
        
        // 更新武器状态文本
        if (weaponStatusText != null)
        {
            weaponStatusText.text = weaponSystem.GetWeaponStatusText();
        }
        
        // 更新武器图标
        if (weaponIcon != null && weaponSystem.CurrentWeapon != null)
        {
            weaponIcon.sprite = weaponSystem.CurrentWeapon.weaponIcon;
        }
        
        // 更新装弹进度
        if (reloadProgressBar != null)
        {
            float progress = weaponSystem.GetReloadProgress();
            reloadProgressBar.value = progress;
            reloadProgressBar.gameObject.SetActive(weaponSystem.IsReloading);
        }
        
        // 更新装弹按钮状态
        if (reloadButton != null)
        {
            var weapon = weaponSystem.CurrentWeapon;
            bool canReload = weapon != null && 
                           !weaponSystem.IsReloading && 
                           weaponSystem.CurrentAmmo < weapon.GetCurrentMaxAmmo();
            reloadButton.interactable = canReload;
        }
        
        // 更新武器提示文本
        if (weaponHintText != null)
        {
            weaponHintText.text = GetWeaponSwitchHint();
        }
    }
    
    /// <summary>
    /// 切换武器
    /// </summary>
    private void SwitchWeapon(int weaponIndex)
    {
        if (weaponSystem != null)
        {
            weaponSystem.SwitchWeapon(weaponIndex);
        }
    }
    
    /// <summary>
    /// 获取武器切换提示文本
    /// </summary>
    private string GetWeaponSwitchHint()
    {
        if (weaponSystem == null) return "";
        
        string hint = "武器切换:\n";
        var equippedWeapons = weaponSystem.equippedWeaponIDs;
        
        for (int i = 0; i < equippedWeapons.Count && i < 5; i++)
        {
            var weapon = WeaponUpgradeSystem.Instance?.GetWeaponData(equippedWeapons[i]);
            if (weapon != null)
            {
                string prefix = (i == weaponSystem.currentWeaponIndex) ? "► " : "  ";
                hint += $"{prefix}{i + 1}. {weapon.weaponName}\n";
            }
        }
        
        hint += "\n鼠标滚轮或数字键切换\nR键装弹，右键瞄准";
        return hint;
    }
    
    /// <summary>
    /// 处理武器相关输入
    /// </summary>
    public void HandleWeaponInput()
    {
        if (weaponSystem == null) return;
        
        // 武器切换快捷键
        if (Input.GetKeyDown(KeyCode.Alpha1)) SwitchWeapon(0);
        if (Input.GetKeyDown(KeyCode.Alpha2)) SwitchWeapon(1);
        if (Input.GetKeyDown(KeyCode.Alpha3)) SwitchWeapon(2);
        if (Input.GetKeyDown(KeyCode.Alpha4)) SwitchWeapon(3);
        if (Input.GetKeyDown(KeyCode.Alpha5)) SwitchWeapon(4);
        
        
        // 装弹快捷键
        if (Input.GetKeyDown(KeyCode.R))
        {
            weaponSystem.StartReload();
        }
        
        // 瞄准状态
        bool isAiming = Input.GetMouseButton(1); // 右键瞄准
        weaponSystem.SetAiming(isAiming);
        
        // 商店快捷键 - 委托给WeaponShopUIManager
        if (Input.GetKeyDown(KeyCode.Tab))
        {
            ToggleShopDisplay();
        }
    }
    
    #endregion
    
    #region 商店系统UI管理 - 简化版本
    
    /// <summary>
    /// 切换商店显示 - 委托给WeaponShopUIManager
    /// </summary>
    public void ToggleShopDisplay()
    {
        if (weaponShopUIManager != null)
        {
            weaponShopUIManager.ToggleShopDisplay();
        }
    }
    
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
        
        // 设置复活按钮事件
        if (reviveButton != null)
        {
            reviveButton.onClick.AddListener(OnReviveButtonClicked);
        }
        
        // 【关键】强制初始化救援UI为隐藏状态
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
        // 【关键】确保被救援UI隐藏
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
        
        Debug.Log("✅ 被救援UI已初始化并隐藏");
    }
    
    #endregion
    
    #endregion
    
    #region Update循环
    
    private void Update()
    {
        // 更新武器UI
        UpdateWeaponUI();
        
        // 处理武器输入
        HandleWeaponInput();
    }
    
    #endregion
    
    #region UI配置和动态创建
    
    /// <summary>
    /// 验证UI配置
    /// </summary>
    private void ValidateUIConfiguration()
    {
        bool isValid = ValidatePrefabConfig();
        if (isValid)
        {
            Debug.Log("UI配置验证通过");
        }
        else
        {
            Debug.LogWarning("UI配置存在问题，请检查UIManager中的预制体字段");
        }
    }
    
    /// <summary>
    /// 验证预制体配置完整性
    /// </summary>
    private bool ValidatePrefabConfig()
    {
        bool isValid = true;
        
        // 检查关键预制体是否已分配
        if (weaponSlotPrefab == null)
        {
            Debug.LogWarning("武器槽预制体未分配");
            isValid = false;
        }
        
        if (upgradeOptionPrefab_Dynamic == null)
        {
            Debug.LogWarning("升级选项预制体未分配");
            isValid = false;
        }
        
        if (notificationPrefab == null)
        {
            Debug.LogWarning("通知预制体未分配");
            isValid = false;
        }
        
        return isValid;
    }
    

    
    /// <summary>
    /// 动态创建武器槽UI
    /// </summary>
    public GameObject CreateWeaponSlotUI(Transform parent, string weaponID, int slotIndex)
    {
        if (weaponSlotPrefab == null)
        {
            Debug.LogError("武器槽预制体未配置");
            return null;
        }
        
        GameObject slotUI = Instantiate(weaponSlotPrefab, parent);
        
        // 配置武器槽UI
        var weaponData = WeaponUpgradeSystem.Instance?.GetWeaponData(weaponID);
        if (weaponData != null)
        {
            var iconImage = slotUI.GetComponentInChildren<Image>();
            if (iconImage != null && weaponData.weaponIcon != null)
            {
                iconImage.sprite = weaponData.weaponIcon;
            }
            
            var slotButton = slotUI.GetComponent<Button>();
            if (slotButton != null)
            {
                slotButton.onClick.AddListener(() => {
                    SwitchWeapon(slotIndex);
                });
            }
        }
        
        return slotUI;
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
    /// 创建升级选项UI
    /// </summary>
    public GameObject CreateUpgradeOptionUI(Transform parent, WeaponUpgrade upgrade)
    {
        if (upgradeOptionPrefab_Dynamic == null)
        {
            Debug.LogError("升级选项预制体未配置");
            return null;
        }
        
        GameObject optionUI = Instantiate(upgradeOptionPrefab_Dynamic, parent);
        
        // 配置升级选项UI
        var texts = optionUI.GetComponentsInChildren<Text>();
        if (texts.Length >= 2)
        {
            texts[0].text = upgrade.upgradeName;
            texts[1].text = upgrade.description;
        }
        
        var button = optionUI.GetComponent<Button>();
        if (button != null)
        {
            button.onClick.AddListener(() => {
                Debug.Log($"选择升级: {upgrade.upgradeName}");
                // 这里可以添加升级逻辑
            });
        }
        
        return optionUI;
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