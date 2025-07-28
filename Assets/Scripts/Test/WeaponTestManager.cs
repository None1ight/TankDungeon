using UnityEngine;
using TMPro;
using UnityEngine.UI;

public class WeaponTestManager : MonoBehaviour
{
    [Header("测试设置")]
    public bool enableTestMode = true;
    public int startingCoins = 1000;
    public bool unlockAllWeapons = false;
    
    [Header("测试组件引用")]
    public GameObject playerPrefab;
    public Transform playerSpawnPoint;
    
    [Header("测试UI")]
    public Text statusText;
    public Button addCoinsButton;
    public Button refreshShopButton;
    public Button unlockAllButton;
    public Button testDropButton;
    
    private PlayerController testPlayer;
    private WeaponSystem testWeaponSystem;
    
    private void Start()
    {
        InitializeTestEnvironment();
        SetupTestUI();
        SpawnTestPlayer();
        SetupWeaponSystems();
    }
    
    private void InitializeTestEnvironment()
    {
        Debug.Log("=== 武器系统测试环境初始化 ===");
        
        // 设置游戏状态
        if (GameManager.Instance != null)
        {
            GameManager.Instance.isMultiplayer = false;
            GameManager.Instance.SetGameState(GameManager.GameState.Playing);
        }
    }
    
    private void SetupTestUI()
    {
        if (addCoinsButton != null)
            addCoinsButton.onClick.AddListener(() => AddTestCoins(100));
        if (refreshShopButton != null)
            refreshShopButton.onClick.AddListener(() => RefreshShop());
        if (unlockAllButton != null)
            unlockAllButton.onClick.AddListener(() => UnlockAllWeapons());
        if (testDropButton != null)
            testDropButton.onClick.AddListener(() => TestEnemyDrop());
    }
    
    private void SpawnTestPlayer()
    {
        Vector3 spawnPos = playerSpawnPoint != null ? playerSpawnPoint.position : Vector3.zero;
        
        if (playerPrefab != null)
        {
            GameObject playerObj = Instantiate(playerPrefab, spawnPos, Quaternion.identity);
            testPlayer = playerObj.GetComponent<PlayerController>();
            testWeaponSystem = playerObj.GetComponent<WeaponSystem>();
            
            if (testWeaponSystem == null)
            {
                testWeaponSystem = playerObj.AddComponent<WeaponSystem>();
            }
        }
        else
        {
            CreateSimpleTestPlayer(spawnPos);
        }
        
        Debug.Log("测试玩家创建完成");
    }
    
    private void CreateSimpleTestPlayer(Vector3 position)
    {
        GameObject playerObj = new GameObject("TestPlayer");
        playerObj.transform.position = position;
        
        // 添加视觉组件
        var sr = playerObj.AddComponent<SpriteRenderer>();
        sr.color = Color.blue;
        // 创建简单的正方形精灵
        sr.sprite = CreateSquareSprite();
        
        // 添加物理组件
        playerObj.AddComponent<Rigidbody2D>();
        playerObj.AddComponent<CircleCollider2D>();
        
        // 添加控制器
        testPlayer = playerObj.AddComponent<PlayerController>();
        testWeaponSystem = playerObj.AddComponent<WeaponSystem>();
        
        // 创建射击点
        GameObject firePoint = new GameObject("FirePoint");
        firePoint.transform.SetParent(playerObj.transform);
        firePoint.transform.localPosition = Vector3.right * 0.5f;
        testPlayer.firePoint = firePoint.transform;
    }
    
    private Sprite CreateSquareSprite()
    {
        Texture2D texture = new Texture2D(32, 32);
        Color[] pixels = new Color[32 * 32];
        for (int i = 0; i < pixels.Length; i++)
            pixels[i] = Color.white;
        texture.SetPixels(pixels);
        texture.Apply();
        
        return Sprite.Create(texture, new Rect(0, 0, 32, 32), Vector2.one * 0.5f);
    }
    
    private void SetupWeaponSystems()
    {
        StartCoroutine(InitializeWeaponData());
    }
    
    private System.Collections.IEnumerator InitializeWeaponData()
    {
        yield return null;
        
        SetupInitialWeaponData();
        
        if (WeaponUpgradeSystem.Instance != null)
        {
            WeaponUpgradeSystem.Instance.AddCoins(startingCoins);
        }
        
        if (unlockAllWeapons)
        {
            UnlockAllWeapons();
        }
        
        Debug.Log("武器系统数据初始化完成");
    }
    
    private void SetupInitialWeaponData()
    {
        if (WeaponUpgradeSystem.Instance == null) return;
        
        var config = WeaponConfig.CreateDefaultConfig();
        
        WeaponUpgradeSystem.Instance.allWeapons.Clear();
        WeaponUpgradeSystem.Instance.allWeapons.Add(config.pistol);
        WeaponUpgradeSystem.Instance.allWeapons.Add(config.rifle);
        WeaponUpgradeSystem.Instance.allWeapons.Add(config.shotgun);
        WeaponUpgradeSystem.Instance.allWeapons.Add(config.sniper);
        WeaponUpgradeSystem.Instance.allWeapons.Add(config.laser);
        WeaponUpgradeSystem.Instance.allWeapons.Add(config.bounceGun);
        WeaponUpgradeSystem.Instance.allWeapons.Add(config.penetrator);
        
        Debug.Log($"添加了 {WeaponUpgradeSystem.Instance.allWeapons.Count} 种武器到系统中");
    }
    
    private void Update()
    {
        if (enableTestMode)
        {
            HandleTestInput();
            UpdateStatusDisplay();
        }
    }
    
    private void HandleTestInput()
    {
        if (Input.GetKeyDown(KeyCode.F1)) AddTestCoins(100);
        if (Input.GetKeyDown(KeyCode.F2)) RefreshShop();
        if (Input.GetKeyDown(KeyCode.F3)) UnlockAllWeapons();
        if (Input.GetKeyDown(KeyCode.F4)) TestEnemyDrop();
        if (Input.GetKeyDown(KeyCode.F5)) CreateTestEnemy();
    }
    
    private void UpdateStatusDisplay()
    {
        if (statusText == null) return;
        
        string status = "=== 武器系统测试状态 ===\n";
        
        if (WeaponUpgradeSystem.Instance != null)
        {
            status += $"金币: {WeaponUpgradeSystem.Instance.playerCoins}\n";
            status += $"已拥有武器: {WeaponUpgradeSystem.Instance.ownedWeapons.Count}\n";
        }
        
        if (testWeaponSystem != null)
        {
            status += $"装备武器: {testWeaponSystem.equippedWeaponIDs.Count}\n";
            
            var currentWeapon = testWeaponSystem.CurrentWeapon;
            if (currentWeapon != null)
            {
                status += $"当前武器: {currentWeapon.weaponName}\n";
                status += $"弹药: {testWeaponSystem.CurrentAmmo}/{currentWeapon.GetFinalMaxAmmo()}\n";
                if (testWeaponSystem.IsReloading)
                {
                    status += $"装弹进度: {(testWeaponSystem.GetReloadProgress() * 100):F0}%\n";
                }
            }
        }
        
        if (WeaponShopSystem.Instance != null)
        {
            status += $"商店物品: {WeaponShopSystem.Instance.currentShopItems.Count}\n";
        }
        
        status += "\n=== 测试快捷键 ===\n";
        status += "F1: 添加100金币\n";
        status += "F2: 刷新商店\n";
        status += "F3: 解锁所有武器\n";
        status += "F4: 测试敌人掉落\n";
        status += "F5: 创建测试敌人\n";
        status += "\n=== 武器操作 ===\n";
        status += "数字键1-5: 切换武器\n";
        status += "鼠标滚轮: 切换武器\n";
        status += "R键: 装弹\n";
        status += "右键: 瞄准\n";
        status += "左键: 射击\n";
        status += "Tab键: 商店\n";
        
        statusText.text = status;
    }
    
    public void AddTestCoins(int amount)
    {
        WeaponUpgradeSystem.Instance?.AddCoins(amount);
        Debug.Log($"添加了 {amount} 金币");
    }
    
    public void RefreshShop()
    {
        WeaponShopSystem.Instance?.RefreshShop();
        Debug.Log("商店已刷新");
    }
    
    public void UnlockAllWeapons()
    {
        if (WeaponUpgradeSystem.Instance == null) return;
        
        foreach (var weapon in WeaponUpgradeSystem.Instance.allWeapons)
        {
            WeaponUpgradeSystem.Instance.UnlockWeapon(weapon.weaponID);
        }
        
        Debug.Log("解锁了所有武器");
    }
    
    /// <summary>
    public void TestEnemyDrop()
    {
        Vector3 dropPosition = testPlayer != null ? testPlayer.transform.position : Vector3.zero;
        WeaponShopSystem.Instance?.HandleEnemyDrop(dropPosition, Random.Range(1, 5));
        Debug.Log("测试敌人掉落");
    }
    
    public void CreateTestEnemy()
    {
        Vector3 enemyPos = testPlayer != null ? 
            testPlayer.transform.position + Vector3.right * 3f : 
            Vector3.right * 3f;
            
        GameObject enemy = new GameObject("TestEnemy");
        enemy.transform.position = enemyPos;
        
        var sr = enemy.AddComponent<SpriteRenderer>();
        sr.color = Color.red;
        sr.sprite = CreateSquareSprite();
        
        enemy.AddComponent<CircleCollider2D>();
        
        var dropScript = enemy.AddComponent<WeaponDropExample>();
        dropScript.enemyLevel = Random.Range(1, 5);
        dropScript.isMiniBoss = Random.value < 0.2f;
        dropScript.isBoss = Random.value < 0.05f;
        
        Debug.Log("创建了测试敌人");
    }
}