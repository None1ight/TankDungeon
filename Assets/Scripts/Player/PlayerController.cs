using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Photon.Pun;

public class PlayerController : MonoBehaviourPun, IPunObservable
{
    // 【新增】单人模式下的玩家ID计数器
    private static int singlePlayerIDCounter = 1;
    
    [Header("坦克设置")]
    public float moveSpeed = 5f;
    public float rotationSpeed = 180f;
    public float turretRotationSpeed = 360f;
    
    [Header("射击设置")]
    public GameObject bulletPrefab;
    public Transform firePoint;
    public float fireRate = 0.5f;
    public float bulletSpeed = 10f;
    
    [Header("玩家状态")]
    public int playerID = 0;
    public bool HasReachedEnd { get; private set; } = false;
    public bool isAlive = true;
    private bool isReviving = false;        // 是否正在复活队友
    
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
    
    [Header("旋转设置")]
    public bool bodyFollowsMovement = true;  // 坦克身体是否跟随移动方向
    public bool turretFollowsMouse = true;   // 炮台是否跟随鼠标
    public bool smoothRotation = true;       // 是否平滑旋转
    public float bodyRotationSpeed = 5f;     // 身体旋转速度倍数
    public float turretRotationSpeed2 = 8f; // 炮台旋转速度倍数
    
    [Header("调试设置")]
    public bool forceEnableControl = true;
    public bool debugInput = false;
    public bool debugRotation = false;      // 调试旋转
    
    // 私有变量
    private Rigidbody2D rb;
    private float nextFireTime;
    private Vector2 moveInput;
    private Vector2 aimDirection;
    private Camera playerCamera;
    private PlayerStats playerStats;
    
    // 武器影响
    private float weaponSpeedMultiplier = 1f;
    
    // 旋转相关
    private Vector2 lastMoveDirection;
    private float targetBodyAngle;
    private float targetTurretAngle;
    
    // 添加炮塔同步限制变量
    private float lastTurretSyncTime = 0f;
    private float turretSyncInterval = 0.1f; // 每0.1秒最多同步一次炮塔
    private float lastSyncedTurretAngle = 0f;
    private float turretAngleThreshold = 5f; // 角度变化超过5度才同步

    // 身体角度同步变量
    private float lastBodySyncTime = 0f;
    private float bodySyncInterval = 0.1f; // 每0.1秒最多同步一次身体
    private float lastSyncedBodyAngle = 0f;
    private float bodyAngleThreshold = 3f; // 角度变化超过3度才同步
    
    [Header("武器系统")]
    public WeaponSystem weaponSystem;
    
    [System.Serializable]
    public class TankUpgrades // 坦克升级
    {
        public float damageMultiplier = 1f;
        public float speedMultiplier = 1f;
        public float fireRateMultiplier = 1f;
        public float healthMultiplier = 1f;
    }
    
    public TankUpgrades upgrades = new TankUpgrades();
    
    //统一的控制检查方法
    private bool CanPlayerControl()
    {
        // 如果是多人游戏模式
        if (isMultiplayerGame())
        {
            // 多人模式：只有拥有者可以控制
            if (photonView != null)
            {
                return photonView.IsMine;
            }
            else
            {
                Debug.LogWarning("多人模式下玩家没有PhotonView组件");
                return false;
            }
        }
        else
        {
            // 单人模式：可以直接控制
            return true;
        }
    }

    /// <summary>
    /// 检查是否是多人游戏
    /// </summary>
    private bool isMultiplayerGame()
    {
        // 检查GameManager中的多人模式标记
        if (GameManager.Instance != null)
        {
            return GameManager.Instance.isMultiplayer;
        }
        
        // 备用检查：是否连接到Photon并在房间中
        return PhotonNetwork.IsConnected && PhotonNetwork.InRoom;
    }

    /// <summary>
    /// 获取下一个单人模式玩家ID
    /// </summary>
    private static int GetNextSinglePlayerID()
    {
        return singlePlayerIDCounter++;
    }
    
    /// <summary>
    /// 重置单人模式ID计数器（用于重新开始游戏）
    /// </summary>
    public static void ResetSinglePlayerIDCounter()
    {
        singlePlayerIDCounter = 1;
    }

    /// <summary>
    /// 初始化
    /// </summary>
    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        playerStats = GetComponent<PlayerStats>();
        
        // 获取主摄像机
        playerCamera = Camera.main;
        if (playerCamera == null)
        {
            playerCamera = FindObjectOfType<Camera>();
        }
        
        // 玩家ID分配和注册
        if (GameManager.Instance != null)
        {
            if (isMultiplayerGame() && photonView != null && PhotonNetwork.IsConnected)
            {
                // 【修复】联网模式下，所有玩家都应该有playerID
                if (photonView.IsMine)
                {
                    // 本地玩家：使用自己的ActorNumber
                    playerID = PhotonNetwork.LocalPlayer.ActorNumber;
            
                    GameManager.Instance.RegisterPlayer(this);
                }
                else
                {
                    // 【关键修复】远程玩家：使用PhotonView拥有者的ActorNumber
                    playerID = photonView.Owner.ActorNumber;

                    GameManager.Instance.RegisterPlayer(this);
                }
            }
            else
            {
                // 【修复】单人模式：使用静态计数器确保唯一ID
                playerID = GetNextSinglePlayerID();

                GameManager.Instance.RegisterPlayer(this);
            }
        }
        
        Debug.Log($"PlayerController初始化完成 - PlayerID: {playerID}");
    }
    
    /// <summary>
    /// 开始
    /// </summary>
    private void Start()
    {
        InitializeTankComponents();
        SetupInputController();
        
        // 初始化旋转角度
        if (tankBody != null)
        {
            targetBodyAngle = tankBody.eulerAngles.z;
        }
        if (turret != null)
        {
            targetTurretAngle = turret.eulerAngles.z;
        }
        
        Debug.Log($"PlayerController Start - 坦克身体: {tankBody != null}, 炮台: {turret != null}");
        
        // 调试控制状态
        DebugPlayerControlState();
        
        // 在多人游戏模式下，确保所有玩家都能看到正确的炮台
        if (isMultiplayerGame() && weaponSystem != null && weaponSystem.CurrentWeapon != null)
        {
            if (photonView.IsMine)
            {
                // 本地玩家：广播当前炮台信息给所有玩家
                string currentWeaponID = weaponSystem.CurrentWeaponID;
                if (!string.IsNullOrEmpty(currentWeaponID))
                {
                    photonView.RPC("SyncInitialTurretRPC", RpcTarget.OthersBuffered, currentWeaponID);
                }
            }
        }
    }
    
    /// <summary>
    /// 初始化坦克组件
    /// </summary>
    private void InitializeTankComponents()
    {
        // 坦克身体：如果没有指定，使用自身
        if (tankBody == null) 
        {
            tankBody = transform;
            Debug.Log("使用 transform 作为坦克身体");
        }
        
        // 炮台：查找子对象或使用身体
        if (turret == null)
        {
            // 尝试找到名为 "Turret" 的子对象
            Transform turretChild = transform.Find("Turret");
            if (turretChild != null)
            {
                turret = turretChild;
                Debug.Log("找到 Turret 子对象");
            }
            else
            {
                // 尝试找到其他可能的炮台名称
                string[] possibleNames = { "Cannon", "Gun", "Barrel", "TurretBody", "炮台", "炮管" };
                foreach (string name in possibleNames)
                {
                    turretChild = transform.Find(name);
                    if (turretChild != null)
                    {
                        turret = turretChild;
                        Debug.Log($"找到炮台对象: {name}");
                        break;
                    }
                }
                
                // 如果还是没找到，创建一个虚拟炮台
                if (turret == null)
                {
                    GameObject turretObj = new GameObject("Turret");
                    turretObj.transform.SetParent(transform);
                    turretObj.transform.localPosition = Vector3.zero;
                    turret = turretObj.transform;
                    Debug.Log("创建了虚拟炮台对象");
                }
            }
        }
        
        // 射击点：在炮台上查找或创建
        if (firePoint == null)
        {
            Transform firePointChild = turret.Find("FirePoint");
            if (firePointChild == null)
            {
                firePointChild = turret.Find("射击点");
            }
            
            if (firePointChild != null)
            {
                firePoint = firePointChild;
                Debug.Log("找到射击点");
            }
            else
            {
                GameObject firePointObj = new GameObject("FirePoint");
                firePointObj.transform.SetParent(turret);
                firePointObj.transform.localPosition = Vector3.right * 0.5f; // 向右偏移
                firePoint = firePointObj.transform;
                Debug.Log("创建了射击点");
            }
        }
    }
    
    /// <summary>
    /// 设置输入控制
    /// </summary>
    private void SetupInputController()
    {
        if (InputController.Instance != null)
        {
            InputController.Instance.SetupPlayerController(this);
        }
        else
        {
            Debug.LogWarning("InputController 未找到，使用默认控制");
        }
    }
    
    /// <summary>
    /// 更新
    /// </summary>
    private void Update()
    {
        // 检查是否可以控制（区分单人和多人模式）
        bool canControl = CanPlayerControl();
        
        if (debugInput)
        {
            Debug.Log($"Player {playerID} - CanControl: {canControl}, Alive: {isAlive}, IsMultiplayer: {isMultiplayerGame()}, IsMine: {photonView?.IsMine}");
        }
        
        if (!canControl) return;
        
        HandleKeyboardInput();
        HandleMouseInput();
        HandleShooting();
        
        // 在Update中处理旋转（更流畅）
        if (smoothRotation)
        {
            HandleSmoothRotation();
        }
        
        // 调试按键
        if (Input.GetKeyDown(KeyCode.F3))
        {
            DebugCurrentState();
        }
    }

    /// <summary>
    /// 固定更新
    /// </summary>
    private void FixedUpdate()
    {
        // 检查是否可以控制物理
        if (!CanPlayerControl()) return;
        
        if (!ShouldProcessInput()) return;
        
        HandleMovement();
        
        // 在FixedUpdate中处理即时旋转
        if (!smoothRotation)
        {
            HandleImmediateRotation();
        }
    }
    
    /// <summary>
    /// 检查是否应该处理输入
    /// </summary>
    private bool ShouldProcessInput()
    {
        if (forceEnableControl) return true;  // 强制启用时忽略isAlive
        
        bool hasNetworkControl = true;
        if (photonView != null && PhotonNetwork.IsConnected)
        {
            hasNetworkControl = photonView.IsMine;
        }
        
        bool gameStatePlaying = true;
        if (GameManager.Instance != null)
        {
            gameStatePlaying = GameManager.Instance.currentGameState == GameManager.GameState.Playing;
        }
        
        // 修复：添加更详细的调试信息
        bool canControl = hasNetworkControl && isAlive && gameStatePlaying && !isReviving;
        
        if (debugInput && !canControl)
        {
            Debug.Log($"玩家控制被禁用 - 网络控制: {hasNetworkControl}, 存活: {isAlive}, 游戏状态: {gameStatePlaying}, 复活状态: {isReviving}");
        }
        
        return canControl;
    }
    
    /// <summary>
    /// 处理键盘输入
    /// </summary>
    private void HandleKeyboardInput()
    {
        moveInput = Vector2.zero;
        
        if (InputController.Instance != null)
        {
            moveInput = InputController.Instance.GetPlayerMoveInput(playerID);
        }
        else
        {
            if (Input.GetKey(moveUpKey)) moveInput.y += 1f;
            if (Input.GetKey(moveDownKey)) moveInput.y -= 1f;
            if (Input.GetKey(moveLeftKey)) moveInput.x -= 1f;
            if (Input.GetKey(moveRightKey)) moveInput.x += 1f;
            
            if (moveInput.magnitude > 1f)
                moveInput = moveInput.normalized;
        }
        
        if (debugInput && moveInput.magnitude > 0.1f)
        {
            Debug.Log($"Move Input: {moveInput}");
        }
    }
    
    /// <summary>
    /// 处理鼠标输入
    /// </summary>
    private void HandleMouseInput()
    {
        if (useMouseAiming && playerCamera != null)
        {
            if (InputController.Instance != null)
            {
                aimDirection = InputController.Instance.GetAimDirection(turret.position, playerCamera);
            }
            else
            {
                // 改进的鼠标瞄准计算
                Vector3 mouseScreenPos = Input.mousePosition;
                Vector3 mouseWorldPos = playerCamera.ScreenToWorldPoint(mouseScreenPos);
                mouseWorldPos.z = 0f; // 确保Z轴为0
                
                Vector3 turretWorldPos = turret.position;
                turretWorldPos.z = 0f; // 确保Z轴为0
                
                aimDirection = (mouseWorldPos - turretWorldPos).normalized;
                
                if (debugRotation)
                {
                    Debug.Log($"鼠标屏幕位置: {mouseScreenPos}, 世界位置: {mouseWorldPos}, 炮台位置: {turretWorldPos}, 瞄准方向: {aimDirection}");
                }
            }
        }
    }
    
    /// <summary>
    /// 处理移动
    /// </summary>
    private void HandleMovement()
    {
        if (moveInput.magnitude > 0.1f)
        {
            Vector2 moveDirection = moveInput.normalized;
            float actualSpeed = moveSpeed * upgrades.speedMultiplier * weaponSpeedMultiplier;
            
            // 应用移动
            rb.velocity = moveDirection * actualSpeed;
            
            // 记录移动方向用于身体旋转
            lastMoveDirection = moveDirection;
            
            if (debugInput)
            {
                Debug.Log($"移动方向: {moveDirection}, 速度: {actualSpeed}");
            }
        }
        else
        {
            rb.velocity = Vector2.zero;
        }
    }
    
    private void HandleSmoothRotation()
    {
        // 平滑旋转身体
        if (bodyFollowsMovement && lastMoveDirection.magnitude > 0.1f)
        {
            float targetAngle = Mathf.Atan2(lastMoveDirection.y, lastMoveDirection.x) * Mathf.Rad2Deg;
            targetBodyAngle = targetAngle;
            
            float currentAngle = tankBody.eulerAngles.z;
            float newAngle = Mathf.LerpAngle(currentAngle, targetBodyAngle, bodyRotationSpeed * Time.deltaTime);
            tankBody.rotation = Quaternion.Euler(0, 0, newAngle);
            
            // ✅ 新增：同步身体角度到其他客户端
            if (isMultiplayerGame() && photonView != null && photonView.IsMine)
            {
                bool timeToSync = Time.time - lastBodySyncTime >= bodySyncInterval;
                bool angleChanged = Mathf.Abs(Mathf.DeltaAngle(newAngle, lastSyncedBodyAngle)) >= bodyAngleThreshold;
                
                if (timeToSync && angleChanged)
                {
                    photonView.RPC("SyncBodyRotation", RpcTarget.Others, newAngle);
                    lastBodySyncTime = Time.time;
                    lastSyncedBodyAngle = newAngle;
                }
            }
            
            if (debugRotation)
            {
                Debug.Log($"身体旋转 - 目标角度: {targetAngle:F1}°, 当前角度: {currentAngle:F1}°, 新角度: {newAngle:F1}°");
            }
        }
        
        // 平滑旋转炮台
        if (turretFollowsMouse && aimDirection.magnitude > 0.1f)
        {
            float targetAngle = Mathf.Atan2(aimDirection.y, aimDirection.x) * Mathf.Rad2Deg;
            targetTurretAngle = targetAngle;
            
            float currentAngle = turret.eulerAngles.z;
            float newAngle = Mathf.LerpAngle(currentAngle, targetTurretAngle, turretRotationSpeed2 * Time.deltaTime);
            turret.rotation = Quaternion.Euler(0, 0, newAngle);
            
            // ✅ 优化：限制炮台角度同步频率
            if (isMultiplayerGame() && photonView != null && photonView.IsMine)
            {
                bool timeToSync = Time.time - lastTurretSyncTime >= turretSyncInterval;
                bool angleChanged = Mathf.Abs(Mathf.DeltaAngle(newAngle, lastSyncedTurretAngle)) >= turretAngleThreshold;
                
                if (timeToSync && angleChanged)
                {
                    photonView.RPC("SyncTurretRotation", RpcTarget.Others, newAngle);
                    lastTurretSyncTime = Time.time;
                    lastSyncedTurretAngle = newAngle;
                }
            }
            
            if (debugRotation)
            {
                Debug.Log($"炮台旋转 - 目标角度: {targetAngle:F1}°, 当前角度: {currentAngle:F1}°, 新角度: {newAngle:F1}°");
            }
        }
    }
    
    private void HandleImmediateRotation()
    {
        // 即时旋转身体
        if (bodyFollowsMovement && lastMoveDirection.magnitude > 0.1f)
        {
            float angle = Mathf.Atan2(lastMoveDirection.y, lastMoveDirection.x) * Mathf.Rad2Deg;
            tankBody.rotation = Quaternion.Euler(0, 0, angle);
        }
        
        // 即时旋转炮台
        if (turretFollowsMouse && aimDirection.magnitude > 0.1f)
        {
            float angle = Mathf.Atan2(aimDirection.y, aimDirection.x) * Mathf.Rad2Deg;
            turret.rotation = Quaternion.Euler(0, 0, angle);
        }
    }
    
    private void HandleShooting()
    {
        bool shouldFire = false;
        
        try
        {
            if (InputController.Instance != null)
            {
                shouldFire = InputController.Instance.IsPlayerFirePressed(playerID);
            }
            else
            {
                shouldFire = Input.GetMouseButton(0) || Input.GetKey(fireKey);
            }
            
            // 增加更严格的检查
            if (shouldFire && weaponSystem != null)
            {
                // 增加武器系统状态检查
                if (weaponSystem.CanFire())
            {
                Fire();
                }
                else if (debugInput)
                {
                    // 调试模式下输出无法射击的原因
                    if (WeaponUpgradeSystem.Instance == null)
                        Debug.Log("无法射击：WeaponUpgradeSystem未初始化");
                    else if (weaponSystem.equippedWeaponIDs.Count == 0)
                        Debug.Log("无法射击：没有装备武器");
                    else if (weaponSystem.CurrentWeapon == null)
                        Debug.Log("无法射击：当前武器为空");
                    else if (weaponSystem.IsReloading)
                        Debug.Log("无法射击：正在装弹");
                    else if (weaponSystem.CurrentAmmo <= 0)
                        Debug.Log("无法射击：弹药不足");
                }
            }
            else if (shouldFire && weaponSystem == null)
            {
                Debug.LogWarning("尝试射击但武器系统为空！");
            }
        }
        catch (System.Exception e)
        {
            Debug.LogError($"射击处理错误: {e.Message}\n堆栈跟踪: {e.StackTrace}");
        }
    }
    
    /// <summary>
    /// 开火
    /// </summary>
    public void Fire()
    {
        if (weaponSystem == null || firePoint == null) 
        {
            Debug.LogWarning("武器系统或射击点为空！");
            return;
        }
        
        // 检查武器系统是否正确初始化
        if (weaponSystem.equippedWeaponIDs.Count == 0)
        {
            Debug.LogWarning("没有装备武器，无法射击！");
            return;
        }
        
        Vector3 firePosition = firePoint.position;
        Vector2 direction = aimDirection.magnitude > 0.1f ? aimDirection : Vector2.right;
        
        // 确保武器索引有效
        int weaponIndex = Mathf.Clamp(weaponSystem.currentWeaponIndex, 0, weaponSystem.equippedWeaponIDs.Count - 1);
        
        if (isMultiplayerGame() && photonView != null && photonView.IsMine)
        {
            try
        {
            // 网络模式：发送RPC
            photonView.RPC("FireWeaponRPC", RpcTarget.All, 
                firePosition.x, firePosition.y, 
                direction.x, direction.y, 
                    weaponIndex, playerID);
            }
            catch (System.Exception e)
            {
                Debug.LogError($"发送射击RPC失败: {e.Message}");
            }
        }
        else if (!isMultiplayerGame())
        {
            try
        {
            // 单人模式：直接发射
            weaponSystem.Fire(firePosition, direction, playerID);
            }
            catch (System.Exception e)
            {
                Debug.LogError($"单人模式射击失败: {e.Message}");
            }
        }
    }

    /// <summary>
    /// 开火RPC
    /// </summary>
    [PunRPC]
    void FireWeaponRPC(float posX, float posY, float dirX, float dirY, int weaponIndex, int shooterID)
    {
        try
    {
        Vector3 position = new Vector3(posX, posY, 0);
        Vector2 direction = new Vector2(dirX, dirY);
        
            // 详细的安全检查
            if (weaponSystem == null)
            {
                Debug.LogWarning($"Player {playerID}: FireWeaponRPC - 武器系统为空");
                return;
            }
            
            if (weaponSystem.equippedWeaponIDs == null)
            {
                Debug.LogWarning($"Player {playerID}: FireWeaponRPC - 装备武器列表为空");
                return;
            }
            
            if (weaponSystem.equippedWeaponIDs.Count == 0)
            {
                Debug.LogWarning($"Player {playerID}: FireWeaponRPC - 没有装备武器");
                return;
            }
            
            // 验证武器索引
            if (weaponIndex < 0 || weaponIndex >= weaponSystem.equippedWeaponIDs.Count)
        {
                Debug.LogWarning($"Player {playerID}: FireWeaponRPC - 武器索引无效: {weaponIndex}, 装备武器数量: {weaponSystem.equippedWeaponIDs.Count}");
                // 使用安全的索引
                weaponIndex = Mathf.Clamp(weaponIndex, 0, weaponSystem.equippedWeaponIDs.Count - 1);
            }
            
            // 设置武器索引并发射
            weaponSystem.currentWeaponIndex = weaponIndex;
            
            // 再次检查武器系统状态
            if (!weaponSystem.CanFire())
            {
                Debug.LogWarning($"Player {playerID}: FireWeaponRPC - 武器系统无法开火");
                return;
            }
            
            weaponSystem.Fire(position, direction, shooterID);
        }
        catch (System.Exception e)
        {
            Debug.LogError($"Player {playerID}: FireWeaponRPC 执行失败: {e.Message}\n堆栈跟踪: {e.StackTrace}");
        }
    }

    /// <summary>
    /// 切换武器
    /// </summary>
    public void SwitchWeapon(int weaponIndex)
    {
        if (weaponSystem != null)
        {
            weaponSystem.SwitchWeapon(weaponIndex);
        }
    }
    
    /// <summary>
    /// 设置武器影响的移动速度倍数
    /// </summary>
    public void SetWeaponSpeedMultiplier(float multiplier)
    {
        weaponSpeedMultiplier = multiplier;
    }
    
    /// <summary>
    /// 是否可以开火
    /// </summary>
    private bool CanFire()
    {
        // 基本检查
        return bulletPrefab != null && firePoint != null && (aimDirection.magnitude > 0.1f);
    }

    /// <summary>
    /// 网络同步子弹发射RPC
    /// </summary>
    [PunRPC]
    void FireBulletRPC(float posX, float posY, float dirX, float dirY, float speed, float damage, int shooterID)
    {
        Vector3 position = new Vector3(posX, posY, 0);
        Vector2 direction = new Vector2(dirX, dirY);
        
        CreateBulletLocal(position, direction, speed, damage, shooterID);
    }

    /// <summary>
    /// 本地创建子弹的统一方法
    /// </summary>
    private void CreateBulletLocal(Vector3 position, Vector2 direction, float speed, float damage, int shooterID)
    {
        GameObject bullet = Instantiate(bulletPrefab, position, Quaternion.identity);
        
        if (bullet != null)
        {
            Bullet bulletScript = bullet.GetComponent<Bullet>();
            if (bulletScript != null)
            {
                bulletScript.Initialize(speed, damage, shooterID);
                bulletScript.SetDirection(direction);
            }
        }
    }
    
    /// <summary>
    /// 调试当前状态
    /// </summary>
    private void DebugCurrentState()
    {
        Debug.Log($"=== 玩家 {playerID} 状态调试 ===");
        Debug.Log($"位置: {transform.position}");
        Debug.Log($"移动输入: {moveInput}");
        Debug.Log($"瞄准方向: {aimDirection}");
        Debug.Log($"身体角度: {tankBody.eulerAngles.z:F1}°");
        Debug.Log($"炮台角度: {turret.eulerAngles.z:F1}°");
        Debug.Log($"摄像机: {playerCamera != null}");
        
        if (playerCamera != null)
        {
            Vector3 mousePos = Input.mousePosition;
            Vector3 mouseWorld = playerCamera.ScreenToWorldPoint(mousePos);
            Debug.Log($"鼠标屏幕位置: {mousePos}, 世界位置: {mouseWorld}");
        }
    }
    
    // 调试方法
    [ContextMenu("强制启用控制")]
    public void ForceEnableControl()
    {
        forceEnableControl = true;
        isAlive = true;
        enabled = true;
        Debug.Log("控制已强制启用！");
    }
    
    [ContextMenu("调试旋转状态")]
    public void DebugRotationState()
    {
        Debug.Log($"=== 旋转调试信息 ===");
        Debug.Log($"身体跟随移动: {bodyFollowsMovement}");
        Debug.Log($"炮台跟随鼠标: {turretFollowsMouse}");
        Debug.Log($"平滑旋转: {smoothRotation}");
        Debug.Log($"身体旋转速度: {bodyRotationSpeed}");
        Debug.Log($"炮台旋转速度: {turretRotationSpeed2}");
        Debug.Log($"坦克身体引用: {tankBody}");
        Debug.Log($"炮台引用: {turret}");
        Debug.Log($"最后移动方向: {lastMoveDirection}");
        Debug.Log($"瞄准方向: {aimDirection}");
    }
    
    // 添加调试方法
    [ContextMenu("调试玩家控制状态")]
    public void DebugPlayerControlState()
    {
        Debug.Log("=== 玩家控制状态调试 ===");
        Debug.Log($"PlayerID: {playerID}");
        Debug.Log($"IsAlive: {isAlive}");
        Debug.Log($"IsMultiplayerGame: {isMultiplayerGame()}");
        Debug.Log($"PhotonView存在: {photonView != null}");
        Debug.Log($"PhotonView.IsMine: {photonView?.IsMine}");
        Debug.Log($"CanPlayerControl: {CanPlayerControl()}");
        Debug.Log($"ShouldProcessInput: {ShouldProcessInput()}");
        Debug.Log($"ForceEnableControl: {forceEnableControl}");
        Debug.Log($"GameManager.isMultiplayer: {GameManager.Instance?.isMultiplayer}");
        Debug.Log($"PhotonNetwork.IsConnected: {PhotonNetwork.IsConnected}");
        Debug.Log($"PhotonNetwork.InRoom: {PhotonNetwork.InRoom}");
    }
    
    // 其他必要方法
    public void TakeDamage(float damage)
    {
        Debug.Log($"PlayerController.TakeDamage调用 - 玩家ID: {playerID}, 伤害: {damage}");
        
        if (playerStats != null)
        {
            // 直接调用本地PlayerStats的TakeDamage方法
            // 不再使用RPC，因为伤害已经通过AttackTrigger的RPC同步到所有客户端了
            Debug.Log($"直接调用本地PlayerStats.TakeDamage - 伤害: {damage}");
            playerStats.TakeDamage(damage);
        }
        else
        {
            Debug.LogWarning($"Player {playerID} 没有PlayerStats组件，无法处理伤害: {damage}");
        }
    }
    
    /// <summary>
    /// 设置控制启用状态
    /// </summary>
    public void SetControlEnabled(bool enabled)
    {
        isAlive = enabled;
        
        // 如果禁用控制，停止所有输入和移动
        if (!enabled)
        {
            moveInput = Vector2.zero;
            aimDirection = Vector2.zero;
            
            // 停止物理移动
            if (rb != null)
            {
                rb.velocity = Vector2.zero;
                rb.angularVelocity = 0f;
            }
        }
        
        Debug.Log($"玩家 {playerID} 控制状态设置为: {enabled}");
    }
    
    /// <summary>
    /// 设置复活状态（复活他人时限制移动）
    /// </summary>
    public void SetReviving(bool reviving)
    {
        isReviving = reviving;
        
        if (reviving)
        {
            // 复活过程中停止移动
            moveInput = Vector2.zero;
            if (rb != null)
            {
                rb.velocity = Vector2.zero;
                rb.angularVelocity = 0f;
            }
            Debug.Log($"玩家 {playerID} 开始复活队友，移动被限制");
        }
        else
        {
            Debug.Log($"玩家 {playerID} 结束复活，移动限制解除");
        }
    }
    
    /// <summary>
    /// 玩家死亡（简化版本，主要逻辑在PlayerStats中）
    /// </summary>
    public void Die()
    {
        Debug.Log($"PlayerController.Die调用 - 玩家ID: {playerID}");
        
        // 禁用控制
        SetControlEnabled(false);
        
        // 注意：不再立即禁用GameObject，让PlayerStats控制死亡流程
    }
    
    public void ReachEnd()
    {
        HasReachedEnd = true;
        Debug.Log($"Player {playerID} reached the end!");
        GameManager.Instance?.CheckVictory();
    }
    
    // 网络和UI相关方法
    public Vector2 GetMoveInput() => moveInput;
    public Vector2 GetAimDirection() => aimDirection;
    public bool IsMoving() => moveInput.magnitude > 0.1f;
    public bool IsAiming() => aimDirection.magnitude > 0.1f;
    
    public void SetKeyBindings(KeyCode up, KeyCode down, KeyCode left, KeyCode right, KeyCode fire)
    {
        moveUpKey = up;
        moveDownKey = down;
        moveLeftKey = left;
        moveRightKey = right;
        fireKey = fire;
    }
    
    public void SetMouseAiming(bool enabled) => useMouseAiming = enabled;
    public void SetAutoFire(bool enabled) => useAutoFire = enabled;
    
    /// <summary>
    /// 更新炮台外观
    /// </summary>
    public void UpdateTurret(GameObject turretPrefab, string weaponID)
    {
        if (turretPrefab == null)
        {
            Debug.LogWarning($"武器 {weaponID} 未设置炮台预制体");
            return;
        }

        // 网络同步更换炮台
        if (isMultiplayerGame() && photonView != null && photonView.IsMine)
        {
            photonView.RPC("UpdateTurretRPC", RpcTarget.All, weaponID);
        }
        else
        {
            // 单人模式直接更换
            ApplyTurretChange(turretPrefab);
        }
    }
    
    /// <summary>
    /// 武器更换应用炮台更换
    /// </summary>
    private void ApplyTurretChange(GameObject turretPrefab)
    {
        if (turret == null || turretPrefab == null) return;
        
        // 保存原始炮台的位置和旋转
        Vector3 turretPosition = turret.position;
        Quaternion turretRotation = turret.rotation;
        Transform parentTransform = turret.parent;
        
        // 保存原始FirePoint的引用和相对位置
        Transform oldFirePoint = firePoint;
        Vector3 firePointLocalPos = Vector3.right * 0.5f;
        if (oldFirePoint != null)
        {
            firePointLocalPos = oldFirePoint.localPosition;
        }
        
        // 销毁原来的炮台
        if (turret.gameObject != gameObject) // 确保不会销毁玩家自身
        {
            Destroy(turret.gameObject);
        }
        
        // 实例化新炮台
        GameObject newTurretObj = Instantiate(turretPrefab, turretPosition, turretRotation);
        newTurretObj.transform.SetParent(parentTransform);
        turret = newTurretObj.transform;
        
        // 创建或查找射击点
        firePoint = turret.Find("FirePoint");
        if (firePoint == null)
        {
            GameObject firePointObj = new GameObject("FirePoint");
            firePointObj.transform.SetParent(turret);
            firePointObj.transform.localPosition = firePointLocalPos;
            firePoint = firePointObj.transform;
        }
        
        Debug.Log($"炮台已更新为武器预制体: {turretPrefab.name}");
    }
    
    /// <summary>
    /// 更新炮台RPC
    /// </summary>
    [PunRPC]
    private void UpdateTurretRPC(string weaponID)
    {
        if (WeaponUpgradeSystem.Instance == null) return;
        
        // 获取武器数据
        WeaponData weaponData = WeaponUpgradeSystem.Instance.GetWeaponData(weaponID);
        if (weaponData != null && weaponData.turretPrefab != null)
        {
            ApplyTurretChange(weaponData.turretPrefab);
        }
        else
        {
            Debug.LogWarning($"无法找到武器 {weaponID} 的炮台预制体");
        }
    }
    
    /// <summary>
    /// 初始炮台同步RPC
    /// </summary>
    [PunRPC]
    private void SyncInitialTurretRPC(string weaponID)
    {
        Debug.Log($"接收到玩家 {playerID} 的初始炮台同步: {weaponID}");
        
        // 延迟执行以确保WeaponUpgradeSystem已加载
        StartCoroutine(DelayedTurretSync(weaponID));
    }
    
    private IEnumerator DelayedTurretSync(string weaponID)
    {
        // 等待WeaponUpgradeSystem初始化
        int maxRetries = 10;
        int retryCount = 0;
        
        while (WeaponUpgradeSystem.Instance == null && retryCount < maxRetries)
        {
            yield return new WaitForSeconds(0.2f);
            retryCount++;
        }
        
        if (WeaponUpgradeSystem.Instance == null)
        {
            Debug.LogWarning("无法同步炮台：WeaponUpgradeSystem未初始化");
            yield break;
        }
        
        // 获取武器数据
        WeaponData weaponData = WeaponUpgradeSystem.Instance.GetWeaponData(weaponID);
        if (weaponData != null && weaponData.turretPrefab != null)
        {
            ApplyTurretChange(weaponData.turretPrefab);
        }
        else
        {
            Debug.LogWarning($"无法找到武器 {weaponID} 的炮台预制体");
        }
    }
    
    private void OnDestroy()
    {
        GameManager.Instance?.UnregisterPlayer(this);
    }

    // 修改网络同步方法，添加空值检查
    public void OnPhotonSerializeView(PhotonStream stream, PhotonMessageInfo info)
    {
        // 只在多人模式下进行网络同步
        if (!isMultiplayerGame()) return;
        
        if (stream.IsWriting)
        {
            // 发送数据
            stream.SendNext(transform.position);
            stream.SendNext(transform.rotation);
            if (tankBody != null)
                stream.SendNext(tankBody.rotation);
            if (turret != null)
                stream.SendNext(turret.rotation);
        }
        else
        {
            // 接收数据
            transform.position = (Vector3)stream.ReceiveNext();
            transform.rotation = (Quaternion)stream.ReceiveNext();
            if (tankBody != null)
                tankBody.rotation = (Quaternion)stream.ReceiveNext();
            if (turret != null)
                turret.rotation = (Quaternion)stream.ReceiveNext();
        }
    }

    /// <summary>
    /// 同步炮台旋转RPC
    /// </summary>
    [PunRPC]
    void SyncTurretRotation(float angle)
    {
        if (turret != null && !photonView.IsMine)
        {
            turret.rotation = Quaternion.Euler(0, 0, angle);
        }
    }

    /// <summary>
    /// 同步身体旋转RPC
    /// </summary>
    [PunRPC]
    void SyncBodyRotation(float angle)
    {
        if (tankBody != null && !photonView.IsMine)
        {
            tankBody.rotation = Quaternion.Euler(0, 0, angle);
            
            if (debugRotation)
            {
                Debug.Log($"远程客户端身体角度同步: {angle:F1}°");
            }
        }
    }
} 