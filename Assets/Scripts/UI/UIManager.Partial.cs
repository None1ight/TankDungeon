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
    public Button settingBackButton;

    
    [Header("武器系统UI")]
    public GameObject weaponUIPanel;           // 武器UI面板
    public Text weaponStatusText;              // 武器状态文本
    public Button[] weaponSwitchButtons;       // 武器切换按钮数组
    public Button reloadButton;                // 装弹按钮
    public Slider reloadProgressBar;           // 装弹进度条
    public Image weaponIcon;                   // 武器图标
    public Text weaponHintText;                // 武器提示文本
    
    [Header("商店系统UI管理器")]
    public WeaponShopUIManager weaponShopUIManager; // 商店UI管理器引用
    public Button toggleShopButton;            // 保留切换商店按钮（因为可能在主UI中）
    
    [Header("升级系统UI")]
    public GameObject upgradeUIPanel;          // 升级UI面板
    public Text upgradeStatusText;             // 升级状态文本
    public Transform upgradeContainer;         // 升级容器
    public GameObject upgradeOptionPrefab;     // 升级选项预制体
    
    [Header("通知系统UI")]
    public GameObject notificationPanel;       // 通知面板
    public Text notificationText;              // 通知文本
    public float notificationDuration = 3f;    // 通知持续时间
    
    [Header("复活系统UI")]
    public GameObject reviveUIPanel;           // 复活UI面板（救援者使用）
    public Button reviveButton;                // 复活按钮
    public Slider reviveProgressBar;           // 复活进度条
    public Text reviveProgressText;            // 复活进度文本
    
    [Header("被救援状态UI")]
    public GameObject beingRevivedPanel;       // 被救援状态面板（死亡者使用）
    public Text beingRevivedProcessText;              // 被救援提示文本
    public Slider beingRevivedProgressBar;     // 被救援进度条
    
    [Header("UI预制体配置 - 武器UI")]
    public GameObject weaponSlotPrefab;        // 武器槽预制体
    public GameObject weaponIconPrefab;        // 武器图标预制体
    public GameObject weaponInfoPrefab;        // 武器信息预制体
    public GameObject reloadProgressPrefab;    // 装弹进度预制体
    
    [Header("UI预制体配置 - 升级UI")]
    public GameObject upgradeOptionPrefab_Dynamic;     // 升级选项预制体（动态创建用）
    public GameObject upgradeProgressPrefab;   // 升级进度预制体
    public GameObject upgradeStatPrefab;       // 升级属性预制体
    
    [Header("UI预制体配置 - 通知UI")]
    public GameObject notificationPrefab;      // 通知预制体
    public GameObject weaponUnlockPrefab;      // 武器解锁通知预制体
    public GameObject upgradeNotifyPrefab;     // 升级通知预制体
    public GameObject damageNumberPrefab;      // 伤害数字预制体
    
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