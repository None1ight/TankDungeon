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
    public int playerID = 0;
    public bool HasReachedEnd { get; private set; } = false;
    public bool isAlive = true;
    
    [Header("坦克组件")]
    public Transform tankBody;
    public Transform turret;
    
    [Header("输入控制")]
    public Joystick moveJoystick;
    public Joystick aimJoystick;
    public bool useAutoFire = true;
    
    // 私有变量
    private Rigidbody2D rb;
    private float nextFireTime;
    private Vector2 moveInput;
    private Vector2 aimInput;
    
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
        
        // 注册到游戏管理器
        if (GameManager.Instance != null)
        {
            GameManager.Instance.RegisterPlayer(this);
        }
    }
    
    private void Start()
    {
        // 初始化输入控制
        InitializeInputs();
    }
    
    private void InitializeInputs()
    {
        // 查找UI中的摇杆
        if (moveJoystick == null)
        {
            moveJoystick = FindObjectOfType<Joystick>();
        }
        
        // 如果有多个摇杆，第二个通常是瞄准摇杆
        Joystick[] joysticks = FindObjectsOfType<Joystick>();
        if (joysticks.Length > 1)
        {
            aimJoystick = joysticks[1];
        }
    }
    
    private void Update()
    {
        if (!isAlive || GameManager.Instance.currentGameState != GameManager.GameState.Playing)
            return;
            
        HandleInput();
        HandleShooting();
    }
    
    private void FixedUpdate()
    {
        if (!isAlive || GameManager.Instance.currentGameState != GameManager.GameState.Playing)
            return;
            
        HandleMovement();
        HandleTurretRotation();
    }
    
    private void HandleInput()
    {
        // 获取移动输入
        if (moveJoystick != null)
        {
            moveInput = new Vector2(moveJoystick.Horizontal, moveJoystick.Vertical);
        }
        else
        {
            // 键盘输入作为备选
            moveInput = new Vector2(Input.GetAxis("Horizontal"), Input.GetAxis("Vertical"));
        }
        
        // 获取瞄准输入
        if (aimJoystick != null)
        {
            aimInput = new Vector2(aimJoystick.Horizontal, aimJoystick.Vertical);
        }
        else
        {
            // 鼠标输入作为备选
            Vector3 mousePos = Camera.main.ScreenToWorldPoint(Input.mousePosition);
            Vector2 direction = (mousePos - transform.position).normalized;
            aimInput = direction;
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
            tankBody.rotation = Quaternion.Euler(0, 0, Mathf.LerpAngle(tankBody.rotation.eulerAngles.z, angle, rotationSpeed * Time.fixedDeltaTime));
        }
        else
        {
            // 停止移动
            rb.velocity = Vector2.zero;
        }
    }
    
    private void HandleTurretRotation()
    {
        if (aimInput.magnitude > 0.1f)
        {
            // 计算炮塔朝向
            float angle = Mathf.Atan2(aimInput.y, aimInput.x) * Mathf.Rad2Deg;
            turret.rotation = Quaternion.RotateTowards(turret.rotation, Quaternion.Euler(0, 0, angle), 
                turretRotationSpeed * Time.fixedDeltaTime);
        }
    }
    
    private void HandleShooting()
    {
        if (useAutoFire && aimInput.magnitude > 0.1f)
        {
            // 自动射击
            if (Time.time >= nextFireTime)
            {
                Fire();
                nextFireTime = Time.time + (fireRate / upgrades.fireRateMultiplier);
            }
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
    
    public Vector2 GetAimInput()
    {
        return aimInput;
    }
    
    public bool ShouldFire()
    {
        return useAutoFire && aimInput.magnitude > 0.1f && Time.time >= nextFireTime;
    }
    
    public float GetNextFireTime()
    {
        return nextFireTime;
    }
    
    private void OnDestroy()
    {
        // 从游戏管理器中注销
        if (GameManager.Instance != null)
        {
            GameManager.Instance.UnregisterPlayer(this);
        }
    }
} 