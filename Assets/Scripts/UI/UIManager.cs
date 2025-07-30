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
        
        // 初始化商店系统UI
        InitializeShopUI();
        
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
        
        // 鼠标滚轮切换武器
        float scroll = Input.GetAxis("Mouse ScrollWheel");
        if (scroll > 0f)
        {
            weaponSystem.NextWeapon();
        }
        else if (scroll < 0f)
        {
            weaponSystem.PreviousWeapon();
        }
        
        // 装弹快捷键
        if (Input.GetKeyDown(KeyCode.R))
        {
            weaponSystem.StartReload();
        }
        
        // 瞄准状态
        bool isAiming = Input.GetMouseButton(1); // 右键瞄准
        weaponSystem.SetAiming(isAiming);
        
        // 商店快捷键
        if (Input.GetKeyDown(KeyCode.Tab))
        {
            ToggleShopDisplay();
        }
    }
    
    #endregion
    
    #region 商店系统UI管理
    
    private bool isShopDisplayed = false;
    
    /// <summary>
    /// 初始化商店UI
    /// </summary>
    private void InitializeShopUI()
    {
        // 设置刷新商店按钮
        if (refreshShopButton != null)
        {
            refreshShopButton.onClick.AddListener(() =>
            {
                WeaponShopSystem.Instance?.RefreshShopWithCost();
                UpdateShopDisplay();
            });
        }
        
        // 设置商店物品按钮
        for (int i = 0; i < shopItemButtons.Length; i++)
        {
            int index = i;
            if (shopItemButtons[i] != null)
            {
                shopItemButtons[i].onClick.AddListener(() =>
                {
                    PurchaseShopItem(index);
                });
            }
        }
    }
    
    /// <summary>
    /// 更新商店显示
    /// </summary>
    public void UpdateShopDisplay()
    {
        if (WeaponShopSystem.Instance == null) return;
        
        // 更新商店状态文本
        if (shopStatusText != null)
        {
            shopStatusText.text = WeaponShopSystem.Instance.GetShopStatusText();
        }
        
        // 更新金币显示
        if (playerCoinsText != null)
        {
            playerCoinsText.text = $"金币: {WeaponUpgradeSystem.Instance?.playerCoins ?? 0}";
        }
        
        // 如果有UI配置，使用动态创建的商店物品
        if (uiPrefabConfig != null && uiPrefabConfig.shopItemPrefab != null)
        {
            UpdateShopDisplayWithPrefabs();
        }
        else
        {
            // 使用传统的按钮数组方式
            UpdateShopDisplayTraditional();
        }
    }
    
    /// <summary>
    /// 使用预制体动态创建商店显示
    /// </summary>
    private void UpdateShopDisplayWithPrefabs()
    {
        var shopItems = WeaponShopSystem.Instance.currentShopItems;
        
        // 清理现有的商店物品UI
        if (shopUIPanel != null)
        {
            var existingItems = shopUIPanel.GetComponentsInChildren<Button>();
            foreach (var item in existingItems)
            {
                if (item.name.Contains("ShopItem"))
                {
                    Destroy(item.gameObject);
                }
            }
        }
        
        // 创建新的商店物品UI
        Transform parent = shopUIPanel?.transform ?? transform;
        for (int i = 0; i < shopItems.Count; i++)
        {
            var shopItem = shopItems[i];
            GameObject itemUI = CreateShopItemUI(parent, shopItem);
            
            if (itemUI != null)
            {
                itemUI.name = $"ShopItem_{i}";
                
                // 设置购买逻辑
                var button = itemUI.GetComponent<Button>();
                if (button != null)
                {
                    int itemIndex = i; // 捕获索引
                    button.onClick.RemoveAllListeners();
                    button.onClick.AddListener(() => PurchaseShopItem(itemIndex));
                    
                    // 设置按钮可交互性
                    button.interactable = !shopItem.isPurchased && 
                        (WeaponUpgradeSystem.Instance?.playerCoins ?? 0) >= shopItem.price;
                }
            }
        }
    }
    
    /// <summary>
    /// 传统方式更新商店显示
    /// </summary>
    private void UpdateShopDisplayTraditional()
    {
        var shopItems = WeaponShopSystem.Instance.currentShopItems;
        for (int i = 0; i < shopItemButtons.Length; i++)
        {
            if (shopItemButtons[i] != null)
            {
                bool hasItem = i < shopItems.Count;
                shopItemButtons[i].gameObject.SetActive(hasItem);
                
                if (hasItem && i < shopItemTexts.Length && shopItemTexts[i] != null)
                {
                    var item = shopItems[i];
                    shopItemTexts[i].text = $"{item.GetDisplayName()}\n价格: {item.price}\n{item.GetDescription()}";
                    shopItemButtons[i].interactable = !item.isPurchased && 
                        (WeaponUpgradeSystem.Instance?.playerCoins ?? 0) >= item.price;
                }
            }
        }
    }
    
    /// <summary>
    /// 购买商店物品
    /// </summary>
    private void PurchaseShopItem(int itemIndex)
    {
        if (WeaponShopSystem.Instance != null)
        {
            bool success = WeaponShopSystem.Instance.PurchaseItem(itemIndex);
            if (success)
            {
                UpdateShopDisplay();
                ShowNotification("购买成功！");
            }
            else
            {
                ShowNotification("购买失败：金币不足或物品已售出");
            }
        }
    }
    
    /// <summary>
    /// 切换商店显示
    /// </summary>
    public void ToggleShopDisplay()
    {
        isShopDisplayed = !isShopDisplayed;
        
        if (shopUIPanel != null)
        {
            shopUIPanel.SetActive(isShopDisplayed);
        }
        
        if (isShopDisplayed)
        {
            UpdateShopDisplay();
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
        if (uiPrefabConfig != null && uiPrefabConfig.upgradeNotifyPrefab != null)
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
        if (uiPrefabConfig != null && uiPrefabConfig.weaponUnlockPrefab != null)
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
        if (uiPrefabConfig != null)
        {
            bool isValid = uiPrefabConfig.ValidateConfig();
            if (isValid)
            {
                Debug.Log("UI配置验证通过");
            }
            else
            {
                Debug.LogWarning("UI配置存在问题，请检查UIPrefabConfig");
            }
        }
        else
        {
            Debug.LogWarning("UIPrefabConfig未分配");
        }
    }
    
    /// <summary>
    /// 动态创建商店物品UI
    /// </summary>
    public GameObject CreateShopItemUI(Transform parent, WeaponShopSystem.ShopItem shopItem)
    {
        if (uiPrefabConfig?.shopItemPrefab == null)
        {
            Debug.LogError("商店物品预制体未配置");
            return null;
        }
        
        GameObject itemUI = Instantiate(uiPrefabConfig.shopItemPrefab, parent);
        
        // 配置商店物品UI
        var itemText = itemUI.GetComponentInChildren<Text>();
        if (itemText != null)
        {
            itemText.text = $"{shopItem.GetDisplayName()}\n价格: {shopItem.price}\n{shopItem.GetDescription()}";
        }
        
        var itemButton = itemUI.GetComponent<Button>();
        if (itemButton != null)
        {
            itemButton.onClick.AddListener(() => {
                // 这里可以添加购买逻辑
                Debug.Log($"点击购买: {shopItem.GetDisplayName()}");
            });
        }
        
        return itemUI;
    }
    
    /// <summary>
    /// 动态创建武器槽UI
    /// </summary>
    public GameObject CreateWeaponSlotUI(Transform parent, string weaponID, int slotIndex)
    {
        if (uiPrefabConfig?.weaponSlotPrefab == null)
        {
            Debug.LogError("武器槽预制体未配置");
            return null;
        }
        
        GameObject slotUI = Instantiate(uiPrefabConfig.weaponSlotPrefab, parent);
        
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
        if (uiPrefabConfig == null) return null;
        
        switch (type)
        {
            case NotificationType.WeaponUnlock:
                return uiPrefabConfig.weaponUnlockPrefab;
            case NotificationType.Upgrade:
                return uiPrefabConfig.upgradeNotifyPrefab;
            case NotificationType.Info:
            default:
                return uiPrefabConfig.notificationPrefab;
        }
    }
    
    /// <summary>
    /// 创建升级选项UI
    /// </summary>
    public GameObject CreateUpgradeOptionUI(Transform parent, WeaponUpgrade upgrade)
    {
        if (uiPrefabConfig?.upgradeOptionPrefab == null)
        {
            Debug.LogError("升级选项预制体未配置");
            return null;
        }
        
        GameObject optionUI = Instantiate(uiPrefabConfig.upgradeOptionPrefab, parent);
        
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
        if (uiPrefabConfig?.damageNumberPrefab == null)
        {
            Debug.LogError("伤害数字预制体未配置");
            return null;
        }
        
        GameObject damageUI = Instantiate(uiPrefabConfig.damageNumberPrefab);
        
        // 转换世界坐标到屏幕坐标
        Vector3 screenPos = Camera.main.WorldToScreenPoint(worldPosition);
        damageUI.transform.position = screenPos;
        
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
        float duration = 1f;
        Vector3 startPos = damageUI.transform.position;
        Vector3 endPos = startPos + Vector3.up * 100f;
        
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