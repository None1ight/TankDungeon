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
    public Slider healthBar;
    public Text coinNumText;
    
    [Tooltip("用于显示血量数字，例如 85/120。可留空以不显示数字。")]
    public Text healthValueText;
    
    [Tooltip("🔥用于显示道具属性加成，例如 +25% 伤害")]
    public Text playerStatsText;

    [HideInInspector]
    public int _lastCoinShown = int.MinValue;

    [Header("暂停UI")]
    public GameObject pausePanel;
    public Button pauseButton;
    public Button resumeButton;
    public Button menuQuitButton;
    

    [Header("游戏结束UI")]
    public GameObject gameOverPanel;
    public GameObject victoryPanel;
    public Button nextLevelButton;
    public Button winQuitButton;   
    public Button gameOverQuitButton;        // 退出游戏按钮
    public Button gameOverMainMenuButton;    // 返回主菜单按钮
    public GameObject waitingForHostPanel;
    public Text waitingStatusText;
    
    [Header("传送门触发按钮")]
    [Tooltip("外部传送门触发按钮，用于显示下一关选择面板")]
    public Button openNextLvPanelButton;
    
    [Header("设置UI")]
    public GameObject settingsPanel;
    public Slider masterVolumeSlider;
    public Slider musicVolumeSlider;
    public Slider sfxVolumeSlider;
    public Button settingBackButton;

    
    [Header("武器系统UI管理器")]
    public WeaponUIManager weaponUIManager;     // 武器UI管理器引用
    
    [Header("商店系统UI管理器")]
    public WeaponShopUIManager weaponShopUIManager; // 商店UI管理器引用
    public Button toggleShopButton;            // 切换商店按钮（在主UI中）
    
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
    
    
    [Header("UI预制体配置 - 通知UI")]
    public GameObject notificationPrefab;      // 通知预制体
    public GameObject weaponUnlockPrefab;      // 武器解锁通知预制体
    public GameObject upgradeNotifyPrefab;     // 升级通知预制体
    public GameObject damageNumberPrefab;      // 伤害数字预制体
    
    [Header("房间传送效果")]
    private GameObject fadePanel;
    private UnityEngine.UI.Image fadeImage;
    private Canvas fadeCanvas;
    
}