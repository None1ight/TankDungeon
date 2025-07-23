using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Photon.Pun;

public class UIManager : MonoBehaviour
{
    public static UIManager Instance { get; private set; }
    
    [Header("主菜单UI")]
    public GameObject mainMenuPanel;
    public Button startGameButton;
    public Button multiplayerButton;
    public Button settingsButton;
    public Button quitButton;
    
    [Header("游戏UI")]
    public GameObject gameUIPanel;
    public Text levelText;
    public Text scoreText;
    public Slider healthBar;

    [Header("暂停UI")]
    public GameObject pausePanel;
    public Button pauseButton;
    public Button resumeButton;
    public Button mainMenuButton;
    
    [Header("控制说明UI")]
    public GameObject controlsPanel;
    public Text controlsText;
    public Button showControlsButton;
    public Button hideControlsButton;
    
    [Header("升级UI")]
    public GameObject upgradePanel;
    public Transform abilityContainer; // 替换旧的 upgradeContainer
    public GameObject abilityOptionPrefab; // 替换旧的 upgradeOptionPrefab
    public Button confirmAbilityButton; // 新增的确认按钮

    private List<AbilityOptionUI> currentAbilityOptions = new List<AbilityOptionUI>();
    private AbilityOptionUI selectedAbilityOption;

    [Header("游戏结束UI")]
    public GameObject gameOverPanel;
    public GameObject victoryPanel;
    public Text finalScoreText;
    public Button restartButton;
    public Button nextLevelButton;
    
    [Header("设置UI")]
    public GameObject settingsPanel;
    public Slider masterVolumeSlider;
    public Slider musicVolumeSlider;
    public Slider sfxVolumeSlider;
    public Toggle fullscreenToggle;
    
    [Header("房间传送效果")]
    private GameObject fadePanel;
    private UnityEngine.UI.Image fadeImage;
    private Canvas fadeCanvas;
    
    // 控制说明文本（网络联机统一方案）
    private readonly string controlsInfo = 
        "网络联机游戏控制说明:\n\n" +
        "移动控制:\n" +
        "  W - 向前移动\n" +
        "  S - 向后移动\n" +
        "  A - 向左移动\n" +
        "  D - 向右移动\n\n" +
        "战斗控制:\n" +
        "  鼠标移动 - 瞄准炮塔\n" +
        "  鼠标左键 - 射击\n" +
        "  空格键 - 备用射击\n\n" +
        "其他控制:\n" +
        "  E - 交互\n" +
        "  左Shift - 冲刺\n" +
        "  ESC - 暂停菜单\n" +
        "  F1 - 显示控制说明\n" +
        "  T - 聊天\n" +
        "  Tab - 计分板\n\n" ;
    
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
    }
    

    
    public void ShowMainMenu()
    {
        HideAllPanels();
        if (mainMenuPanel != null) mainMenuPanel.SetActive(true);
        
        // 通知游戏管理器
        if (GameManager.Instance != null)
            GameManager.Instance.SetGameState(GameManager.GameState.MainMenu);
    }
    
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
    
    public void ShowPauseMenu()
    {
        if (pausePanel != null) pausePanel.SetActive(true);
        
        // 通知游戏管理器
        if (GameManager.Instance != null)
            GameManager.Instance.SetGameState(GameManager.GameState.Paused);
    }
    
    public void HidePauseMenu()
    {
        if (pausePanel != null) pausePanel.SetActive(false);
        
        // 通知游戏管理器
        if (GameManager.Instance != null)
            GameManager.Instance.SetGameState(GameManager.GameState.Playing);
    }
    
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
        Debug.Log("隐藏所有网络UI面板");
        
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
    
    // --- 旧的升级代码，可以删除或注释掉 ---
    /*
    // 创建升级选项
    public void CreateUpgradeOption(TankUpgrade upgrade)
    {
        if (upgradeContainer == null || upgradeOptionPrefab == null) return;
        
        GameObject upgradeOption = Instantiate(upgradeOptionPrefab, upgradeContainer);
        
        // 设置升级选项的内容
        Text nameText = upgradeOption.transform.Find("NameText")?.GetComponent<Text>();
        Text descText = upgradeOption.transform.Find("DescText")?.GetComponent<Text>();
        Button selectButton = upgradeOption.transform.Find("SelectButton")?.GetComponent<Button>();
        
        if (nameText != null) nameText.text = upgrade.upgradeName;
        if (descText != null) descText.text = upgrade.description;
        if (selectButton != null)
        {
            selectButton.onClick.AddListener(() => {
                SelectUpgrade(upgrade);
                HideUpgradePanel();
            });
        }
    }
    
    private void SelectUpgrade(TankUpgrade upgrade)
    {
        // 应用升级到本地玩家
        PlayerController[] players = FindObjectsOfType<PlayerController>();
        foreach (var player in players)
        {
            if (player.isAlive)
            {
                player.ApplyUpgrade(upgrade);
                break; // 只升级第一个活着的玩家
            }
        }
    }
    */
    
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
} 