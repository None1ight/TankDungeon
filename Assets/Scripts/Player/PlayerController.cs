using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class PlayerController : MonoBehaviour
{
    [Header("坦克设置")]
    public float moveSpeed = 5f;
    public float rotationSpeed = 180f;
    public float turretRotationSpeed = 200f;
    
    [Header("射击设置")]
    public GameObject bulletPrefab;
    public Transform firePoint;
    public float fireRate = 0.5f;
    public float bulletSpeed = 10f;
    
    [Header("玩家状态")]
    [Tooltip("网络自动设置")]
    public int playerID = 0;
    public bool HasReachedEnd { get; private set; } = false;
    public bool isAlive = true;
    
    [Header("坦克组件")]
    public Transform tankBody;
    public Transform turret;
    
    [Header("输入控制")]
    public KeyCode moveUpKey = KeyCode.W;
    public KeyCode moveDownKey = KeyCode.S;
    public KeyCode moveLeftKey = KeyCode.A;
    public KeyCode moveRightKey = KeyCode.D;
    public KeyCode fireKey = KeyCode.Space;
    public bool useMouseAiming = true;
    public bool useAutoFire = false;
    
    // 私有变量
    private Rigidbody2D rb;
    private float nextFireTime;
    private Vector2 moveInput;
    private Vector2 aimDirection;
    private Camera playerCamera;
    
    // 坦克升级系统
    [System.Serializable]
    public class TankUpgrades
    {
        public float damageMultiplier = 1f;
        public float speedMultiplier = 1f;
        public float fireRateMultiplier = 1f;
        public float healthMultiplier = 1f;
    }
    
    public TankUpgrades upgrades = new TankUpgrades();
    
    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        
        // 获取主摄像机
        playerCamera = Camera.main;
        if (playerCamera == null)
        {
            playerCamera = FindObjectOfType<Camera>();
        }
        
        // 注册到游戏管理器
        if (GameManager.Instance != null)
        {
            GameManager.Instance.RegisterPlayer(this);
        }
    }
    
    private void Start()
    {
        // 初始化坦克组件
        InitializeTankComponents();
        
        // 设置输入控制器
        SetupInputController();
    }
    
    private void InitializeTankComponents()
    {
        // 如果没有指定坦克身体，使用自身
        if (tankBody == null)
        {
            tankBody = transform;
        }
        
        // 如果没有指定炮塔，尝试查找
        if (turret == null)
        {
            Transform turretChild = transform.Find("Turret");
            if (turretChild != null)
            {
                turret = turretChild;
            }
            else
            {
                // 如果没有找到炮塔，创建一个简单的炮塔引用
                turret = tankBody;
            }
        }
        
        // 如果没有指定开火点，尝试查找或创建
        if (firePoint == null)
        {
            Transform firePointChild = turret.Find("FirePoint");
            if (firePointChild != null)
            {
                firePoint = firePointChild;
            }
            else
            {
                // 创建开火点
                GameObject firePointObj = new GameObject("FirePoint");
                firePointObj.transform.SetParent(turret);
                firePointObj.transform.localPosition = Vector3.right; // 向右偏移
                firePoint = firePointObj.transform;
            }
        }
    }
    
    private void SetupInputController()
    {
        // 如果有InputController实例，让它设置我们的输入映射
        if (InputController.Instance != null)
        {
            InputController.Instance.SetupPlayerController(this);
        }
        else
        {
            Debug.LogWarning($"玩家 {playerID}: InputController 未找到，使用默认控制方案");
        }
    }
    
    private void Update()
    {
        if (!isAlive || GameManager.Instance.currentGameState != GameManager.GameState.Playing)
            return;
            
        HandleKeyboardInput();
        HandleMouseInput();
        HandleShooting();
    }
    
    private void FixedUpdate()
    {
        if (!isAlive || GameManager.Instance.currentGameState != GameManager.GameState.Playing)
            return;
            
        HandleMovement();
        HandleTurretRotation();
    }
    
    private void HandleKeyboardInput()
    {
        // 如果有InputController，使用它的输入映射
        if (InputController.Instance != null)
        {
            moveInput = InputController.Instance.GetPlayerMoveInput(playerID);
        }
        else
        {
            // 备用的直接键盘输入
            moveInput = Vector2.zero;
            
            if (Input.GetKey(moveUpKey))
                moveInput.y += 1f;
            if (Input.GetKey(moveDownKey))
                moveInput.y -= 1f;
            if (Input.GetKey(moveLeftKey))
                moveInput.x -= 1f;
            if (Input.GetKey(moveRightKey))
                moveInput.x += 1f;
            
            // 标准化输入向量，防止斜向移动过快
            if (moveInput.magnitude > 1f)
            {
                moveInput = moveInput.normalized;
            }
        }
    }
    
    private void HandleMouseInput()
    {
        if (useMouseAiming && playerCamera != null)
        {
            // 如果有InputController，使用它的瞄准计算
            if (InputController.Instance != null)
            {
                aimDirection = InputController.Instance.GetAimDirection(turret.position, playerCamera);
            }
            else
            {
                // 备用的直接鼠标输入
                Vector3 mouseWorldPos = playerCamera.ScreenToWorldPoint(Input.mousePosition);
                mouseWorldPos.z = 0f;
                
                // 计算从炮塔到鼠标的方向
                Vector2 direction = (mouseWorldPos - turret.position).normalized;
                aimDirection = direction;
            }
        }
    }
    
    private void HandleMovement()
    {
        if (moveInput.magnitude > 0.1f)
        {
            // 计算移动方向
            Vector2 moveDirection = moveInput.normalized;
            
            // 应用移动
            Vector2 velocity = moveDirection * moveSpeed * upgrades.speedMultiplier;
            rb.velocity = velocity;
            
            // 坦克身体朝向移动方向
            float angle = Mathf.Atan2(moveDirection.y, moveDirection.x) * Mathf.Rad2Deg;
            float currentAngle = tankBody.rotation.eulerAngles.z;
            float targetAngle = angle;
            
            // 使用插值平滑旋转
            float newAngle = Mathf.LerpAngle(currentAngle, targetAngle, rotationSpeed * Time.fixedDeltaTime / 180f);
            tankBody.rotation = Quaternion.Euler(0, 0, newAngle);
        }
        else
        {
            // 停止移动
            rb.velocity = Vector2.zero;
        }
    }
    
    private void HandleTurretRotation()
    {
        if (useMouseAiming && aimDirection.magnitude > 0.1f)
        {
            // 计算炮塔朝向
            float angle = Mathf.Atan2(aimDirection.y, aimDirection.x) * Mathf.Rad2Deg;
            Quaternion targetRotation = Quaternion.Euler(0, 0, angle);
            
            // 平滑旋转炮塔
            turret.rotation = Quaternion.RotateTowards(turret.rotation, targetRotation, 
                turretRotationSpeed * Time.fixedDeltaTime);
        }
    }
    
    private void HandleShooting()
    {
        bool shouldFire = false;
        
        if (useAutoFire && aimDirection.magnitude > 0.1f)
        {
            // 自动射击模式：瞄准时自动射击
            shouldFire = true;
        }
        else
        {
            // 手动射击模式：优先使用鼠标左键
            if (InputController.Instance != null)
            {
                shouldFire = InputController.Instance.IsPlayerFirePressed(playerID);
            }
            else
            {
                // 备用的直接输入检查：鼠标左键优先
                shouldFire = Input.GetMouseButton(0) || Input.GetKey(fireKey);
            }
        }
        
        if (shouldFire && Time.time >= nextFireTime)
        {
            Fire();
            nextFireTime = Time.time + (fireRate / upgrades.fireRateMultiplier);
        }
    }
    
    public void Fire()
    {
        if (bulletPrefab == null || firePoint == null)
            return;
            
        // 创建子弹
        GameObject bullet = Instantiate(bulletPrefab, firePoint.position, firePoint.rotation);
        Bullet bulletScript = bullet.GetComponent<Bullet>();
        
        if (bulletScript != null)
        {
            bulletScript.Initialize(bulletSpeed, upgrades.damageMultiplier, playerID);
        }
        
        // 播放射击音效
        AudioManager.Instance?.PlaySound("Shoot");
    }
    
    public void TakeDamage(float damage)
    {
        // 处理受伤逻辑
        Debug.Log($"Player {playerID} took {damage} damage");
        
        // 这里可以添加生命值系统
        // health -= damage;
        // if (health <= 0)
        // {
        //     Die();
        // }
    }
    
    public void Die()
    {
        isAlive = false;
        gameObject.SetActive(false);
        
        // 通知游戏管理器
        GameManager.Instance?.CheckGameOver();
    }
    
    public void ReachEnd()
    {
        HasReachedEnd = true;
        Debug.Log($"Player {playerID} reached the end!");
        
        // 通知游戏管理器检查胜利条件
        GameManager.Instance?.CheckVictory();
    }
    
    public void ApplyUpgrade(TankUpgrade upgrade)
    {
        switch (upgrade.type)
        {
            case TankUpgrade.UpgradeType.Damage:
                upgrades.damageMultiplier += upgrade.value;
                break;
            case TankUpgrade.UpgradeType.Speed:
                upgrades.speedMultiplier += upgrade.value;
                break;
            case TankUpgrade.UpgradeType.FireRate:
                upgrades.fireRateMultiplier += upgrade.value;
                break;
            case TankUpgrade.UpgradeType.Health:
                upgrades.healthMultiplier += upgrade.value;
                break;
        }
    }
    
    // 网络支持方法
    public Vector2 GetMoveInput()
    {
        return moveInput;
    }
    
    public Vector2 GetAimDirection()
    {
        return aimDirection;
    }
    
    public bool IsMoving()
    {
        return moveInput.magnitude > 0.1f;
    }
    
    public bool IsAiming()
    {
        return aimDirection.magnitude > 0.1f;
    }
    
    // 设置按键绑定（用于自定义控制）
    public void SetKeyBindings(KeyCode up, KeyCode down, KeyCode left, KeyCode right, KeyCode fire)
    {
        moveUpKey = up;
        moveDownKey = down;
        moveLeftKey = left;
        moveRightKey = right;
        fireKey = fire;
    }
    
    // 切换瞄准模式
    public void SetMouseAiming(bool enabled)
    {
        useMouseAiming = enabled;
    }
    
    // 切换自动射击
    public void SetAutoFire(bool enabled)
    {
        useAutoFire = enabled;
    }
} 