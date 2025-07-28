using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections.Generic;

public partial class UIManager :MonoBehaviour{
    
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
    
    // 控制说明文本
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
}