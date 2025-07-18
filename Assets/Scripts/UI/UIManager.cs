using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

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
    public GameObject pausePanel;
    public Button pauseButton;
    public Button resumeButton;
    public Button mainMenuButton;
    
    [Header("虚拟摇杆")]
    public Joystick moveJoystick;
    public Joystick aimJoystick;
    public Button fireButton;
    
    [Header("升级UI")]
    public GameObject upgradePanel;
    public Transform upgradeContainer;
    public GameObject upgradeOptionPrefab;
    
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
        
        if (fireButton != null)
            fireButton.onClick.AddListener(OnFireClicked);
        
        if (restartButton != null)
            restartButton.onClick.AddListener(OnRestartClicked);
        
        if (nextLevelButton != null)
            nextLevelButton.onClick.AddListener(OnNextLevelClicked);
        
        // 设置音量滑块
        if (masterVolumeSlider != null)
            masterVolumeSlider.onValueChanged.AddListener(OnMasterVolumeChanged);
        
        if (musicVolumeSlider != null)
            musicVolumeSlider.onValueChanged.AddListener(OnMusicVolumeChanged);
        
        if (sfxVolumeSlider != null)
            sfxVolumeSlider.onValueChanged.AddListener(OnSFXVolumeChanged);
        
        // 初始化UI状态
        ShowMainMenu();
    }
    
    public void ShowMainMenu()
    {
        HideAllPanels();
        if (mainMenuPanel != null)
            mainMenuPanel.SetActive(true);
        
        // 播放主菜单音乐
        AudioManager.Instance?.PlayMainMenuMusic();
    }
    
    public void ShowGameUI()
    {
        HideAllPanels();
        if (gameUIPanel != null)
            gameUIPanel.SetActive(true);
        
        // 播放游戏音乐
        AudioManager.Instance?.PlayGameplayMusic();
    }
    
    public void ShowPauseMenu()
    {
        if (pausePanel != null)
            pausePanel.SetActive(true);
        
        GameManager.Instance?.SetGameState(GameManager.GameState.Paused);
    }
    
    public void HidePauseMenu()
    {
        if (pausePanel != null)
            pausePanel.SetActive(false);
        
        GameManager.Instance?.SetGameState(GameManager.GameState.Playing);
    }
    
    public void ShowGameOver()
    {
        if (gameOverPanel != null)
            gameOverPanel.SetActive(true);
    }
    
    public void ShowVictory()
    {
        if (victoryPanel != null)
            victoryPanel.SetActive(true);
    }
    
    public void ShowUpgradeUI()
    {
        if (upgradePanel != null)
            upgradePanel.SetActive(true);
        
        GameManager.Instance?.SetGameState(GameManager.GameState.Paused);
    }
    
    public void HideUpgradeUI()
    {
        if (upgradePanel != null)
            upgradePanel.SetActive(false);
        
        GameManager.Instance?.SetGameState(GameManager.GameState.Playing);
    }
    
    public void ShowSettings()
    {
        if (settingsPanel != null)
            settingsPanel.SetActive(true);
        
        // 加载当前设置
        LoadSettings();
    }
    
    public void HideSettings()
    {
        if (settingsPanel != null)
            settingsPanel.SetActive(false);
    }
    
    private void HideAllPanels()
    {
        if (mainMenuPanel != null) mainMenuPanel.SetActive(false);
        if (gameUIPanel != null) gameUIPanel.SetActive(false);
        if (pausePanel != null) pausePanel.SetActive(false);
        if (gameOverPanel != null) gameOverPanel.SetActive(false);
        if (victoryPanel != null) victoryPanel.SetActive(false);
        if (upgradePanel != null) upgradePanel.SetActive(false);
        if (settingsPanel != null) settingsPanel.SetActive(false);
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
        GameManager.Instance?.StartNewGame(false);
        ShowGameUI();
    }
    
    private void OnMultiplayerClicked()
    {
        GameManager.Instance?.StartNewGame(true);
        ShowGameUI();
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
    
    private void OnFireClicked()
    {
        // 手动射击
        PlayerController[] players = FindObjectsOfType<PlayerController>();
        foreach (var player in players)
        {
            if (player.isAlive)
            {
                player.Fire();
            }
        }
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
} 