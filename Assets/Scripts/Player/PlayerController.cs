using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Photon.Pun;

public class PlayerController : MonoBehaviourPun, IPunObservable
{
    // 单人模式下的玩家ID计数器
    private static int singlePlayerIDCounter = 1;
    
    [Header("坦克设置")]
    public float moveSpeed = 5f;
    
    [Header("射击设置")]
    public Transform firePoint;
    
    [Header("玩家状态")]
    public int playerID = 0;
    public bool HasReachedEnd { get; private set; } = false;
    public bool isAlive = true;
    private bool isReviving = false;        // 是否正在复活队友
    
    [Header("死亡状态设置")]
    [SerializeField] private float deathMoveSpeedMultiplier = 0.2f;  // 死亡后移动速度倍数（20%）
    [SerializeField] private bool canShootWhenDead = false;          // 死亡后是否能射击
    [SerializeField] private float deathAlpha = 0.5f;               // 死亡后透明度
    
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
    
    [Header("旋转设置")]
    public bool bodyFollowsMovement = true;  // 坦克身体是否跟随移动方向
    public bool turretFollowsMouse = true;   // 炮台是否跟随鼠标
    public bool smoothRotation = true;       // 是否平滑旋转
    public float bodyRotationSpeed = 8f;     
    public float turretRotationSpeed2 = 12f; 
    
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
    private float turretSyncInterval = 0.03f; // 从0.1秒降低到0.03秒，提高同步频率
    private float lastSyncedTurretAngle = 0f;
    private float turretAngleThreshold = 1f; // 从5度降低到1度，更敏感

    // 身体角度同步变量
    private float lastBodySyncTime = 0f;
    private float bodySyncInterval = 0.03f; // 从0.1秒降低到0.03秒，提高同步频率
    private float lastSyncedBodyAngle = 0f;
    private float bodyAngleThreshold = 0.5f; // 从3度降低到0.5度，更敏感
    
    [Header("武器系统")]
    public WeaponSystem weaponSystem;
    
    [Header("连发同步优化")]
    [Tooltip("连发同步：每次RPC发送的子弹数量")]
    public int burstSyncCount = 5;
    [Tooltip("连发同步：是否启用批处理")]
    public bool enableBurstSync = true;
    [Tooltip("连续射击视觉：立即同步射击状态")]
    public bool enableContinuousVisual = true;
    
    // 连发同步相关变量（保留队列用于兼容性，但不再使用批处理）
    public Queue<BurstFireData> pendingBurstShots = new Queue<BurstFireData>();
    
    // 连续射击状态
    [HideInInspector] public bool isContinuousFiring = false;
    [HideInInspector] public string currentFiringWeaponID = "";
    private Coroutine continuousFireStopChecker;
    
    // 子弹RPC频率控制
    [HideInInspector] public float lastBulletRpcTime = 0f;
    [Tooltip("子弹RPC发送间隔（秒），高射速武器使用")]
    public float bulletRpcInterval = 0.15f;
    
    [System.Serializable]
    public struct BurstFireData
    {
        public Vector3 position;
        public Vector2 direction;
        public string weaponID;
        public int shooterID;
        public float timestamp;
    }
    
    //统一的控制检查方法 - 改为public供测试使用
    public bool CanPlayerControl()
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

        rb.freezeRotation = true;
        
        // 🔥 确保游戏开始时所有渲染器都是完全不透明的
        EnsureFullOpacity();
        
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
        // 确保Rigidbody的freezeRotation始终为true，防止被其他系统意外修改
        if (rb != null && !rb.freezeRotation)
        {
            rb.freezeRotation = true;
            Debug.LogWarning($"[PlayerController] {playerID} - 检测到freezeRotation被意外修改为false，已重新设置为true");
        }
        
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
            
            // 获取最终移动速度（包含道具加成）
            float finalMoveSpeed = moveSpeed;
            if (playerStats != null)
            {
                finalMoveSpeed = playerStats.GetFinalMoveSpeed(moveSpeed);
            }
            
            float actualSpeed = finalMoveSpeed * weaponSpeedMultiplier;
            
            // 应用死亡状态的移动速度限制
            if (!isAlive)
            {
                actualSpeed *= deathMoveSpeedMultiplier;
                if (debugInput)
                {
                    Debug.Log($"玩家已死亡，移动速度降低到: {actualSpeed} (原速度的{deathMoveSpeedMultiplier * 100}%)");
                }
            }
            
            // 应用移动
            rb.linearVelocity = moveDirection * actualSpeed;
            
            // 记录移动方向用于身体旋转
            lastMoveDirection = moveDirection;
            
            if (debugInput)
            {
                Debug.Log($"移动方向: {moveDirection}, 速度: {actualSpeed}, 存活状态: {isAlive}");
            }
        }
        else
        {
            rb.linearVelocity = Vector2.zero;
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
            
            // 优化：放宽身体角度同步条件，提高同步频率
            if (isMultiplayerGame() && photonView != null && photonView.IsMine)
            {
                bool timeToSync = Time.time - lastBodySyncTime >= bodySyncInterval;
                bool angleChanged = Mathf.Abs(Mathf.DeltaAngle(newAngle, lastSyncedBodyAngle)) >= bodyAngleThreshold;
                bool isMovingNow = lastMoveDirection.magnitude > 0.1f; // 如果正在移动，增加同步频率
                
                // 放宽同步条件：时间到了就同步，或者角度变化足够大，或者正在移动
                if ((timeToSync && (angleChanged || isMovingNow)) || (angleChanged && isMovingNow))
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
            
            // 优化：放宽炮台角度同步条件，提高同步频率
            if (isMultiplayerGame() && photonView != null && photonView.IsMine)
            {
                bool timeToSync = Time.time - lastTurretSyncTime >= turretSyncInterval;
                bool angleChanged = Mathf.Abs(Mathf.DeltaAngle(newAngle, lastSyncedTurretAngle)) >= turretAngleThreshold;
                bool isAiming = aimDirection.magnitude > 0.1f; // 如果正在瞄准，增加同步频率
                
                // 放宽同步条件：时间到了就同步，或者角度变化足够大，或者正在瞄准
                if ((timeToSync && (angleChanged || isAiming)) || (angleChanged && isAiming))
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
            
            // 检查死亡状态是否允许射击
            if (shouldFire && !isAlive && !canShootWhenDead)
            {
                if (debugInput)
                {
                    Debug.Log("无法射击：玩家已死亡");
                }
                return; // 死亡状态下直接返回，不执行射击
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
    /// 开火 - 主机权威伤害系统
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
        
        // 🔥 关键修复：获取当前武器ID而不是索引
        string currentWeaponID = weaponSystem.CurrentWeaponID;
        if (string.IsNullOrEmpty(currentWeaponID))
        {
            Debug.LogWarning("当前武器ID为空，无法射击！");
            return;
        }
        
        if (isMultiplayerGame() && photonView != null && photonView.IsMine)
            {
            bool isHighFireRate = IsHighFireRateWeapon();
            
            // 🔥 主机权威：只有本地玩家执行真实射击
            try
            {
                weaponSystem.Fire(firePosition, direction, playerID);
                Debug.Log($"[权威射击] 玩家ID: {playerID} 使用武器: {currentWeaponID}");
                
                // 🔥 视觉效果同步（立即触发）
                if (enableContinuousVisual && isHighFireRate)
                {
                    // 启动连续射击状态（如果还没开始）
                    if (!isContinuousFiring || currentFiringWeaponID != currentWeaponID)
                    {
                        StartContinuousFiring(currentWeaponID, firePosition, direction);
                    }
                    
                    // 重置停止检查器
                    ResetContinuousFireStopChecker();
                }
                
                // 🔥 关键修复：发送权威射击RPC，不在远程创建真实子弹
                if (isHighFireRate && enableBurstSync)
                {
                    // 高射速武器：控制RPC频率发送射击信息
                    if (ShouldSendBulletRPC())
                    {
                        photonView.RPC("AuthoritativeFireRPC", RpcTarget.Others, 
                        firePosition.x, firePosition.y, 
                        direction.x, direction.y, 
                            currentWeaponID, playerID);
                        lastBulletRpcTime = Time.time;
                        Debug.Log($"[权威同步] 高射速武器射击信息: {currentWeaponID}");
                }
                    else
                {
                        Debug.Log($"[频率控制] 跳过射击信息RPC");
                }
            }
            else
            {
                    // 普通武器：立即发送射击信息RPC
                    photonView.RPC("AuthoritativeFireRPC", RpcTarget.Others, 
                        firePosition.x, firePosition.y, 
                        direction.x, direction.y, 
                        currentWeaponID, playerID);
                    Debug.Log($"[权威同步] 普通武器射击信息: {currentWeaponID}");
                }
            }
            catch (System.Exception e)
            {
                Debug.LogError($"权威射击失败: {e.Message}");
            }
        }
        else if (!isMultiplayerGame())
        {
            // 单人模式：直接射击
                try
                {
                    weaponSystem.Fire(firePosition, direction, playerID);
                Debug.Log($"[单人模式] 玩家ID: {playerID} 使用武器: {currentWeaponID}");
                }
                catch (System.Exception e)
                {
                Debug.LogError($"单人模式射击失败: {e.Message}");
                }
            }
        }
    
    /// <summary>
    /// 启动连续射击状态
    /// </summary>
    private void StartContinuousFiring(string weaponID, Vector3 position, Vector2 direction)
    {
        isContinuousFiring = true;
        currentFiringWeaponID = weaponID;
        
        // 🔥 立即发送连续射击开始RPC
        photonView.RPC("StartContinuousFireRPC", RpcTarget.Others, 
            position.x, position.y, 
            direction.x, direction.y, 
            weaponID, playerID);
        
        Debug.Log($"[连续射击] 开始连续射击状态: {weaponID}");
    }
    
    /// <summary>
    /// 重置连续射击停止检查器
    /// </summary>
    private void ResetContinuousFireStopChecker()
    {
        // 停止之前的检查器
        if (continuousFireStopChecker != null)
        {
            StopCoroutine(continuousFireStopChecker);
        }
        
        // 启动新的停止检查器
        continuousFireStopChecker = StartCoroutine(ContinuousFireStopChecker());
    }
    
    /// <summary>
    /// 连续射击停止检查器
    /// </summary>
    private System.Collections.IEnumerator ContinuousFireStopChecker()
    {
        float stopDelay = 0.3f; // 0.3秒没有新射击就停止连续状态
        yield return new WaitForSeconds(stopDelay);
        
        // 时间到了，停止连续射击
        if (isContinuousFiring)
        {
            StopContinuousFiring();
        }
    }
    
    /// <summary>
    /// 停止连续射击状态
    /// </summary>
    private void StopContinuousFiring()
    {
        if (!isContinuousFiring) return;
        
        isContinuousFiring = false;
        string stoppedWeaponID = currentFiringWeaponID;
        currentFiringWeaponID = "";
        
        // 发送停止RPC
        if (photonView != null && photonView.IsMine)
        {
            photonView.RPC("StopContinuousFireRPC", RpcTarget.Others, stoppedWeaponID, playerID);
        }
        
        Debug.Log($"[连续射击] 停止连续射击状态: {stoppedWeaponID}");
    }
    
    /// <summary>
    /// 检查是否是高射速武器
    /// </summary>
    private bool IsHighFireRateWeapon()
    {
        if (weaponSystem?.CurrentWeapon == null) return false;
        
        float fireRate = weaponSystem.CurrentWeapon.GetCurrentFireRate();
        return fireRate < 0.2f; // 射速快于0.2秒认为是高射速武器
    }
    
    /// <summary>
    /// 连发批处理协程
    /// </summary>
    private System.Collections.IEnumerator BurstSyncCoroutine()
    {
        while (true)
        {
            // 等待一小段时间收集更多射击
            yield return new WaitForSeconds(0.1f);
            
            if (pendingBurstShots.Count > 0)
            {
                // 收集要发送的射击数据
                List<BurstFireData> shotsToSend = new List<BurstFireData>();
                int maxShots = Mathf.Min(burstSyncCount, pendingBurstShots.Count);
                
                for (int i = 0; i < maxShots; i++)
                {
                    if (pendingBurstShots.Count > 0)
                    {
                        shotsToSend.Add(pendingBurstShots.Dequeue());
                    }
                }
                
                // 发送批处理RPC
                if (shotsToSend.Count > 0)
                {
                    SendBurstFireRPC(shotsToSend);
                }
            }
            
            // 如果队列为空，停止协程
            if (pendingBurstShots.Count == 0)
            {
                yield return new WaitForSeconds(0.5f); // 额外等待，确保没有新的射击
                if (pendingBurstShots.Count == 0)
                {
                    Debug.Log("[连发同步] 批处理协程结束");
                    yield break;
                }
            }
        }
    }
    
    /// <summary>
    /// 发送连发RPC
    /// </summary>
    private void SendBurstFireRPC(List<BurstFireData> shots)
    {
        if (shots.Count == 0) return;
        
        // 准备数组数据
        float[] positions = new float[shots.Count * 3]; // x,y,z for each shot
        float[] directions = new float[shots.Count * 2]; // x,y for each shot
        string weaponID = shots[0].weaponID; // 假设同一批都是同一武器
        int shooterID = shots[0].shooterID;
        
        for (int i = 0; i < shots.Count; i++)
        {
            positions[i * 3] = shots[i].position.x;
            positions[i * 3 + 1] = shots[i].position.y;
            positions[i * 3 + 2] = shots[i].position.z;
            
            directions[i * 2] = shots[i].direction.x;
            directions[i * 2 + 1] = shots[i].direction.y;
        }
        
        // 发送批处理RPC
        photonView.RPC("FireBurstRPC", RpcTarget.Others, 
            positions, directions, weaponID, shooterID, shots.Count);
        
        Debug.Log($"[连发同步] 发送 {shots.Count} 发子弹批处理RPC, 武器: {weaponID}");
    }

    /// <summary>
    /// 连发射击RPC - 批处理多发子弹
    /// </summary>
    [PunRPC]
    void FireBurstRPC(float[] positions, float[] directions, string weaponID, int shooterID, int bulletCount)
    {
        // 🔥 安全检查：确保这是远程RPC调用
        if (photonView != null && photonView.IsMine)
        {
            Debug.LogWarning($"[连发RPC警告] 本地玩家收到自己的连发RPC，跳过执行");
            return;
        }
        
        try
        {
            // 基础安全检查
            if (weaponSystem == null)
            {
                Debug.LogWarning($"Player {playerID}: FireBurstRPC - 武器系统为空");
                return;
            }
            
            if (string.IsNullOrEmpty(weaponID))
            {
                Debug.LogWarning($"Player {playerID}: FireBurstRPC - 武器ID为空");
                return;
            }
            
            // 确保远程客户端切换到正确的武器
            bool weaponSwitched = weaponSystem.SwitchToWeaponByID(weaponID);
            if (!weaponSwitched)
            {
                Debug.LogWarning($"Player {playerID}: 连发RPC无法切换到武器 {weaponID}");
                
                // 尝试装备武器
                if (WeaponUpgradeSystem.Instance != null && WeaponUpgradeSystem.Instance.IsWeaponOwned(weaponID))
                {
                    weaponSystem.EquipWeapon(weaponID);
                    weaponSwitched = weaponSystem.SwitchToWeaponByID(weaponID);
                }
            }
            
            // 验证当前武器是否正确
            if (weaponSystem.CurrentWeaponID != weaponID)
            {
                Debug.LogError($"Player {playerID}: 连发RPC武器切换失败! 期望: {weaponID}, 实际: {weaponSystem.CurrentWeaponID}");
                return;
            }
            
            // 🔥 关键：连续发射多发子弹，保持机枪连续效果
            StartCoroutine(ExecuteBurstFire(positions, directions, weaponID, shooterID, bulletCount));
            
            Debug.Log($"[连发同步] Player {playerID} 开始执行 {bulletCount} 发连发射击");
            }
            catch (System.Exception e)
            {
            Debug.LogError($"Player {playerID}: FireBurstRPC 执行失败: {e.Message}");
            }
        }
    
    /// <summary>
    /// 执行连发射击协程
    /// </summary>
    private System.Collections.IEnumerator ExecuteBurstFire(float[] positions, float[] directions, string weaponID, int shooterID, int bulletCount)
    {
        // 🔥 修复：根据weaponID获取正确的武器数据
        var weaponData = WeaponUpgradeSystem.Instance?.GetWeaponData(weaponID);
        if (weaponData == null)
        {
            Debug.LogError($"[连发执行] 无法找到武器数据: {weaponID}");
            yield break;
        }
        
        // 🔥 重要：确保当前武器切换到指定武器，防止子弹类型混乱
        if (weaponSystem.CurrentWeaponID != weaponID)
        {
            Debug.LogWarning($"[连发执行] 当前武器({weaponSystem.CurrentWeaponID})与目标武器({weaponID})不一致，强制切换");
            bool switched = weaponSystem.SwitchToWeaponByID(weaponID);
            if (!switched)
            {
                Debug.LogError($"[连发执行] 无法切换到武器 {weaponID}，停止执行");
                yield break;
            }
        }
        
        float burstFireRate = Mathf.Max(0.05f, weaponData.GetCurrentFireRate()); // 使用指定武器的射速
        
        Debug.Log($"[连发执行] 开始执行 {bulletCount} 发连发射击，武器: {weaponData.weaponName}，射速: {burstFireRate:F3}s");
        
        for (int i = 0; i < bulletCount; i++)
        {
            if (i * 3 + 2 < positions.Length && i * 2 + 1 < directions.Length)
            {
                Vector3 position = new Vector3(positions[i * 3], positions[i * 3 + 1], positions[i * 3 + 2]);
                Vector2 direction = new Vector2(directions[i * 2], directions[i * 2 + 1]);
                
                // 🔥 安全检查：每发子弹前都确认武器一致性
                if (weaponSystem.CurrentWeaponID != weaponID)
                {
                    Debug.LogError($"[连发执行] 第{i+1}发：武器不一致! 期望:{weaponID}, 实际:{weaponSystem.CurrentWeaponID}，跳过此发");
                    continue;
                }
                
                // 执行单发射击
                weaponSystem.Fire(position, direction, shooterID);
                
                Debug.Log($"[连发执行] 第{i+1}/{bulletCount}发 武器:{weaponData.weaponName} 位置:{position} 方向:{direction}");
                
                // 等待射击间隔（保持连续感）
                if (i < bulletCount - 1) // 最后一发不需要等待
                {
                    yield return new WaitForSeconds(burstFireRate);
                }
            }
        }
        
        Debug.Log($"[连发完成] Player {playerID} 完成 {bulletCount} 发连发射击，武器: {weaponData.weaponName}");
    }

    /// <summary>
    /// 开火RPC - 旧版本（已废弃，保留兼容性）
    /// 使用武器索引，可能导致网络不同步问题
    /// </summary>
    [System.Obsolete("使用FireWeaponByIDRPC代替，避免武器索引不同步问题")]
    [PunRPC]
    void FireWeaponRPC(float posX, float posY, float dirX, float dirY, int weaponIndex, int shooterID)
    {
        Debug.LogWarning($"[已废弃] 使用了旧版FireWeaponRPC，建议升级到FireWeaponByIDRPC");
        
        // 🔥 安全检查：确保这是远程RPC调用
        if (photonView != null && photonView.IsMine)
        {
            Debug.LogWarning($"[RPC警告] 本地玩家收到自己的射击RPC，跳过执行");
            return;
        }
        
        try
    {
        Vector3 position = new Vector3(posX, posY, 0);
        Vector2 direction = new Vector2(dirX, dirY);
        
            // 基础安全检查
            if (weaponSystem == null)
            {
                Debug.LogWarning($"Player {playerID}: FireWeaponRPC - 武器系统为空");
                return;
            }
            
            if (weaponSystem.equippedWeaponIDs == null || weaponSystem.equippedWeaponIDs.Count == 0)
            {
                Debug.LogWarning($"Player {playerID}: FireWeaponRPC - 没有装备武器");
                return;
            }
            
            // 验证武器索引
            if (weaponIndex < 0 || weaponIndex >= weaponSystem.equippedWeaponIDs.Count)
        {
                Debug.LogWarning($"Player {playerID}: FireWeaponRPC - 武器索引无效: {weaponIndex}");
                weaponIndex = Mathf.Clamp(weaponIndex, 0, weaponSystem.equippedWeaponIDs.Count - 1);
            }
            
            // 设置武器索引并发射
            weaponSystem.currentWeaponIndex = weaponIndex;
            
            // 执行远程射击
            weaponSystem.Fire(position, direction, shooterID);
            Debug.LogWarning($"[旧版RPC] Player {playerID} 使用索引{weaponIndex}执行射击 - 建议升级RPC");
        }
        catch (System.Exception e)
        {
            Debug.LogError($"Player {playerID}: FireWeaponRPC 执行失败: {e.Message}");
        }
    }

    /// <summary>
    /// 开火RPC - 旧版本（已废弃，有伤害重复风险）
    /// 该方法会在远程客户端创建真实子弹，可能导致伤害计算错误
    /// </summary>
    [System.Obsolete("使用AuthoritativeFireRPC代替，避免伤害重复问题。新系统采用主机权威伤害计算。")]
    [PunRPC]
    void FireWeaponByIDRPC(float posX, float posY, float dirX, float dirY, string weaponID, int shooterID)
    {
        Debug.LogWarning($"[已废弃] 使用了旧版FireWeaponByIDRPC，存在伤害重复风险！建议升级到AuthoritativeFireRPC");
        
        // 🔥 安全检查：确保这是远程RPC调用
        if (photonView != null && photonView.IsMine)
        {
            Debug.LogWarning($"[RPC警告] 本地玩家收到自己的射击RPC，跳过执行");
                return;
            }
            
        try
        {
            Vector3 position = new Vector3(posX, posY, 0);
            Vector2 direction = new Vector2(dirX, dirY);
            
            // 基础安全检查
            if (weaponSystem == null)
            {
                Debug.LogWarning($"Player {playerID}: FireWeaponByIDRPC - 武器系统为空");
                return;
            }
            
            if (string.IsNullOrEmpty(weaponID))
            {
                Debug.LogWarning($"Player {playerID}: FireWeaponByIDRPC - 武器ID为空");
                return;
            }
            
            // 🔥 关键修复：确保远程客户端切换到正确的武器
            bool weaponSwitched = weaponSystem.SwitchToWeaponByID(weaponID);
            if (!weaponSwitched)
            {
                Debug.LogWarning($"Player {playerID}: 无法切换到武器 {weaponID}，可能武器未装备");
                
                // 尝试装备武器（如果玩家拥有这把武器）
                if (WeaponUpgradeSystem.Instance != null && WeaponUpgradeSystem.Instance.IsWeaponOwned(weaponID))
                {
                    weaponSystem.EquipWeapon(weaponID);
                    weaponSwitched = weaponSystem.SwitchToWeaponByID(weaponID);
                    Debug.Log($"Player {playerID}: 自动装备并切换到武器 {weaponID}");
                }
            }
            
            // 验证当前武器是否正确
            if (weaponSystem.CurrentWeaponID != weaponID)
            {
                Debug.LogError($"Player {playerID}: 武器切换失败! 期望: {weaponID}, 实际: {weaponSystem.CurrentWeaponID}");
                return;
            }
            
            // 执行远程射击
            weaponSystem.Fire(position, direction, shooterID);
            Debug.Log($"[远程射击] Player {playerID} 使用武器 {weaponID} 执行射击");
        }
        catch (System.Exception e)
        {
            Debug.LogError($"Player {playerID}: FireWeaponByIDRPC 执行失败: {e.Message}");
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
    /// 是否可以开火 - 简化版本
    /// </summary>
    private bool CanFire()
    {
        return weaponSystem != null && weaponSystem.CanFire() && (aimDirection.magnitude > 0.1f);
    }

    // 已移除旧的子弹创建方法，现在统一使用WeaponSystem.Fire
    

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
                rb.linearVelocity = Vector2.zero;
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
                rb.linearVelocity = Vector2.zero;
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
        
        // 设置死亡状态（但不完全禁用控制，允许缓慢移动）
        isAlive = false;
        
        // 应用死亡视觉效果
        ApplyDeathVisualEffects();
        
        // 通知网络其他玩家
        if (isMultiplayerGame() && photonView != null && photonView.IsMine)
        {
            photonView.RPC("SyncDeathState", RpcTarget.Others, true);
        }
        
        Debug.Log($"玩家 {playerID} 已死亡 - 移动速度降低到 {deathMoveSpeedMultiplier * 100}%，射击被禁用");
        
        // 注意：不再立即禁用GameObject，让PlayerStats控制死亡流程
    }
    
    public void ReachEnd()
    {
        HasReachedEnd = true;
        Debug.Log($"Player {playerID} reached the end!");
        GameManager.Instance?.CheckVictory();
    }
    
    /// <summary>
    /// 应用死亡视觉效果
    /// </summary>
    private void ApplyDeathVisualEffects()
    {
        // 获取所有SpriteRenderer组件
        SpriteRenderer[] renderers = GetComponentsInChildren<SpriteRenderer>();
        
        foreach (SpriteRenderer renderer in renderers)
        {
            if (renderer != null)
            {
                Color color = renderer.color;
                color.a = deathAlpha; // 设置透明度
                renderer.color = color;
            }
        }
        
        Debug.Log($"玩家 {playerID} 死亡视觉效果已应用 - 透明度设置为 {deathAlpha}");
    }
    
    /// <summary>
    /// 恢复存活视觉效果
    /// </summary>
    private void RestoreAliveVisualEffects()
    {
        // 获取所有SpriteRenderer组件
        SpriteRenderer[] renderers = GetComponentsInChildren<SpriteRenderer>();
        
        foreach (SpriteRenderer renderer in renderers)
        {
            if (renderer != null)
            {
                Color color = renderer.color;
                color.a = 1.0f; // 恢复完全不透明
                renderer.color = color;
            }
        }
        
        Debug.Log($"玩家 {playerID} 存活视觉效果已恢复 - 透明度恢复为 1.0");
    }
    
    /// <summary>
    /// 确保所有渲染器完全不透明（游戏开始时的安全检查）
    /// </summary>
    private void EnsureFullOpacity()
    {
        SpriteRenderer[] renderers = GetComponentsInChildren<SpriteRenderer>();
        bool hasTransparency = false;
        
        foreach (SpriteRenderer renderer in renderers)
        {
            if (renderer != null && renderer.color.a < 1.0f)
            {
                Color color = renderer.color;
                color.a = 1.0f;
                renderer.color = color;
                hasTransparency = true;
            }
        }
        
        if (hasTransparency)
        {
            Debug.Log($"玩家 {playerID} 游戏开始时检测到透明度异常，已修复为完全不透明");
        }
    }
    
    /// <summary>
    /// 玩家复活
    /// </summary>
    public void Revive()
    {
        Debug.Log($"PlayerController.Revive调用 - 玩家ID: {playerID}");
        
        // 恢复存活状态
        isAlive = true;
        
        // 恢复视觉效果
        RestoreAliveVisualEffects();
        
        // 🔥 安全机制：强制恢复透明度
        if (playerStats != null)
        {
            playerStats.ForceRestoreTransparency();
        }
        
        // 通知网络其他玩家
        if (isMultiplayerGame() && photonView != null && photonView.IsMine)
        {
            photonView.RPC("SyncDeathState", RpcTarget.Others, false);
        }
        
        Debug.Log($"玩家 {playerID} 已复活 - 移动速度和射击功能恢复正常");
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
    /// 更新炮台Sprite（使用武器图标）
    /// </summary>
    public void UpdateTurretSprite(string weaponID)
    {
        if (string.IsNullOrEmpty(weaponID))
        {
            Debug.LogWarning("武器ID为空，无法更新炮台Sprite");
            return;
        }

        // 网络同步更换炮台Sprite
        if (isMultiplayerGame() && photonView != null && photonView.IsMine)
        {
            photonView.RPC("UpdateTurretSpriteRPC", RpcTarget.All, weaponID);
        }
        else
        {
            // 单人模式直接更换
            ApplyTurretSpriteChange(weaponID);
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
    /// 应用炮台Sprite更换
    /// </summary>
    private void ApplyTurretSpriteChange(string weaponID)
    {
        if (turret == null)
        {
            Debug.LogWarning("炮台Transform为空，无法更新Sprite");
            return;
        }

        // 获取武器数据
        var weaponData = WeaponUpgradeSystem.Instance?.GetWeaponData(weaponID);
        if (weaponData == null)
        {
            Debug.LogWarning($"未找到武器数据: {weaponID}");
            return;
        }

        // 获取当前等级对应的武器图标
        Sprite weaponSprite = weaponData.GetCurrentWeaponIcon();
        if (weaponSprite == null)
        {
            Debug.LogWarning($"武器 {weaponID} 没有可用的图标");
            return;
        }

        // 查找炮台下的SpriteRenderer组件
        SpriteRenderer turretRenderer = turret.GetComponentInChildren<SpriteRenderer>();
        if (turretRenderer == null)
            turretRenderer = FindTurretSpriteRenderer();

        if (turretRenderer != null)
        {
            turretRenderer.sprite = weaponSprite;
            Debug.Log($"炮台Sprite已更新为武器 {weaponData.weaponName} 等级 {weaponData.GetCurrentWeaponLevel()} 的图标");
        }
        else
        {
            Debug.LogWarning("未找到炮台的SpriteRenderer组件");
        }
    }
    
    /// <summary>
    /// 查找炮台的SpriteRenderer组件
    /// </summary>
    private SpriteRenderer FindTurretSpriteRenderer()
    {
        if (turret == null) return null;

        // 尝试多种可能的子对象名称
        string[] possibleNames = { "Render", "Renderer", "Sprite", "Visual", "Graphics"};
        
        foreach (string name in possibleNames)
        {
            Transform renderChild = turret.Find(name);
            if (renderChild != null)
            {
                SpriteRenderer spriteRenderer = renderChild.GetComponent<SpriteRenderer>();
                if (spriteRenderer != null)
                {
                    Debug.Log($"在 {name} 中找到SpriteRenderer组件");
                    return spriteRenderer;
                }
            }
        }
        Debug.LogWarning("未找到炮台的SpriteRenderer组件");
        return null;
    }
    
    /// <summary>
    /// 更新炮台Sprite的RPC方法
    /// </summary>
    [PunRPC]
    private void UpdateTurretSpriteRPC(string weaponID)
    {
        ApplyTurretSpriteChange(weaponID);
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
        // ✅ 位置同步现在完全由PhotonTransformView + NetworkPlayerController处理
        // 这里不再进行任何同步，避免冲突
        
        // 注释掉原有的同步逻辑，防止与PhotonTransformView冲突
        /*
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
        */
        
        // 🚀 简化说明：位置同步架构
        // PhotonTransformView -> 自动处理 transform.position 和 transform.rotation
        // NetworkPlayerController -> 处理炮塔旋转和状态同步
        // PlayerController -> 专注于本地输入和游戏逻辑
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
    
    /// <summary>
    /// 同步死亡状态RPC
    /// </summary>
    [PunRPC]
    void SyncDeathState(bool isDead)
    {
        if (!photonView.IsMine) // 只在远程客户端应用
        {
            isAlive = !isDead;
            
            if (isDead)
            {
                ApplyDeathVisualEffects();
                Debug.Log($"远程玩家 {playerID} 死亡状态已同步");
            }
            else
            {
                RestoreAliveVisualEffects();
                Debug.Log($"远程玩家 {playerID} 复活状态已同步");
            }
        }
    }

    /// <summary>
    /// 开始连续射击RPC - 立即触发连续视觉效果
    /// </summary>
    [PunRPC]
    void StartContinuousFireRPC(float posX, float posY, float dirX, float dirY, string weaponID, int shooterID)
    {
        // 🔥 安全检查：确保这是远程RPC调用
        if (photonView != null && photonView.IsMine)
        {
            Debug.LogWarning($"[连续射击RPC警告] 本地玩家收到自己的连续射击RPC，跳过执行");
            return;
        }
        
        try
        {
            Vector3 position = new Vector3(posX, posY, 0);
            Vector2 direction = new Vector2(dirX, dirY);
            
            // 基础安全检查
            if (weaponSystem == null)
            {
                Debug.LogWarning($"Player {playerID}: StartContinuousFireRPC - 武器系统为空");
                return;
            }
            
            if (string.IsNullOrEmpty(weaponID))
            {
                Debug.LogWarning($"Player {playerID}: StartContinuousFireRPC - 武器ID为空");
                return;
            }
            
            // 🔥 修复：验证武器数据是否存在
            var weaponData = WeaponUpgradeSystem.Instance?.GetWeaponData(weaponID);
            if (weaponData == null)
            {
                Debug.LogError($"Player {playerID}: StartContinuousFireRPC - 无法找到武器数据: {weaponID}");
                return;
            }
            
            // 确保远程客户端切换到正确的武器
            bool weaponSwitched = weaponSystem.SwitchToWeaponByID(weaponID);
            if (!weaponSwitched)
            {
                Debug.LogWarning($"Player {playerID}: 连续射击RPC无法切换到武器 {weaponID}");
                
                // 尝试装备武器
                if (WeaponUpgradeSystem.Instance != null && WeaponUpgradeSystem.Instance.IsWeaponOwned(weaponID))
                {
                    weaponSystem.EquipWeapon(weaponID);
                    weaponSwitched = weaponSystem.SwitchToWeaponByID(weaponID);
                }
            }
            
            // 🔥 严格验证当前武器是否正确
            if (weaponSystem.CurrentWeaponID != weaponID)
            {
                Debug.LogError($"Player {playerID}: 连续射击RPC武器切换失败! 期望: {weaponID}({weaponData.weaponName}), 实际: {weaponSystem.CurrentWeaponID}");
                return;
            }
            
            // 🔥 关键：启动连续射击视觉效果，使用验证过的武器数据
            StartContinuousVisualEffect(weaponID, position, direction, shooterID);
            
            Debug.Log($"[连续射击] Player {playerID} 开始连续射击视觉效果: {weaponData.weaponName} (ID: {weaponID})");
        }
        catch (System.Exception e)
        {
            Debug.LogError($"Player {playerID}: StartContinuousFireRPC 执行失败: {e.Message}");
        }
    }
    
    /// <summary>
    /// 停止连续射击RPC
    /// </summary>
    [PunRPC]
    void StopContinuousFireRPC(string weaponID, int shooterID)
    {
        // 安全检查：确保这是远程RPC调用
        if (photonView != null && photonView.IsMine)
        {
            Debug.LogWarning($"[停止连续射击RPC警告] 本地玩家收到自己的RPC，跳过执行");
            return;
        }
        
        try
        {
            // 关键：停止连续射击视觉效果
            StopContinuousVisualEffect(weaponID, shooterID);
            
            Debug.Log($"[连续射击] Player {playerID} 停止连续射击视觉效果: {weaponID}");
        }
        catch (System.Exception e)
        {
            Debug.LogError($"Player {playerID}: StopContinuousFireRPC 执行失败: {e.Message}");
        }
    }
    
    // 连续视觉效果相关
    private Coroutine continuousVisualCoroutine;
    
    /// <summary>
    /// 启动连续视觉效果
    /// </summary>
    private void StartContinuousVisualEffect(string weaponID, Vector3 basePosition, Vector2 baseDirection, int shooterID)
    {
        // 停止之前的视觉效果
        if (continuousVisualCoroutine != null)
        {
            StopCoroutine(continuousVisualCoroutine);
        }
        
        // 启动新的连续视觉效果
        continuousVisualCoroutine = StartCoroutine(ContinuousVisualEffectCoroutine(weaponID, basePosition, baseDirection, shooterID));
    }
    
    /// <summary>
    /// 停止连续视觉效果
    /// </summary>
    private void StopContinuousVisualEffect(string weaponID, int shooterID)
    {
        if (continuousVisualCoroutine != null)
        {
            StopCoroutine(continuousVisualCoroutine);
            continuousVisualCoroutine = null;
        }
        
        Debug.Log($"[视觉效果] 停止连续射击视觉效果: {weaponID}");
    }
    
    /// <summary>
    /// 连续视觉效果协程 - 只负责视觉，不创建实际子弹
    /// </summary>
    private System.Collections.IEnumerator ContinuousVisualEffectCoroutine(string weaponID, Vector3 basePosition, Vector2 baseDirection, int shooterID)
    {
        // 🔥 修复：根据weaponID获取正确的武器数据
        var weaponData = WeaponUpgradeSystem.Instance?.GetWeaponData(weaponID);
        if (weaponData == null)
        {
            Debug.LogError($"[视觉效果] 无法找到武器数据: {weaponID}");
            yield break;
        }
        
        float visualFireRate = weaponData.GetCurrentFireRate();
        
        Debug.Log($"[视觉效果] 开始连续射击视觉效果，武器: {weaponData.weaponName}，射速: {visualFireRate:F3}s");
        
        while (true)
        {
            // 🔥 只播放视觉效果，不创建实际子弹，使用指定武器数据
            PlayContinuousVisualOnly(basePosition, baseDirection, weaponID, weaponData);
            
            // 按指定武器的射速间隔播放
            yield return new WaitForSeconds(visualFireRate);
        }
    }
    
    /// <summary>
    /// 播放连续射击的纯视觉效果
    /// </summary>
    private void PlayContinuousVisualOnly(Vector3 position, Vector2 direction, string weaponID, WeaponData weaponData = null)
    {
        try
        {
            // 🔥 修复：确保使用正确的武器数据
            if (weaponData == null)
            {
                weaponData = WeaponUpgradeSystem.Instance?.GetWeaponData(weaponID);
            }
            
            if (weaponData == null)
            {
                Debug.LogError($"[视觉效果] 无法找到武器数据: {weaponID}");
                return;
            }
            
            // 🔥 重要：使用指定武器的视觉效果，不是当前武器
            // 播放枪口火焰效果
            if (weaponData.muzzleFlash != null)
            {
                GameObject muzzleEffect = Instantiate(weaponData.muzzleFlash, position, Quaternion.identity);
                // 设置效果朝向
                if (direction != Vector2.zero)
                {
                    float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
                    muzzleEffect.transform.rotation = Quaternion.AngleAxis(angle, Vector3.forward);
                }
            }
            
            // 🔥 修复：只有本地玩家播放射击音效，避免听到队友射击声
            if (AudioManager.Instance != null && photonView != null && photonView.IsMine)
            {
                AudioManager.Instance.PlayWeaponShootSound(weaponData);
            }
            
            Debug.Log($"[视觉效果] 播放连续射击视觉: {weaponData.weaponName} (ID: {weaponID})");
        }
        catch (System.Exception e)
        {
            Debug.LogError($"播放连续视觉效果失败: {e.Message}");
        }
    }

    /// <summary>
    /// 检查是否应该发送子弹RPC（网络频率控制）
    /// </summary>
    private bool ShouldSendBulletRPC()
    {
        if (!enableBurstSync) 
            return true; // 如果禁用优化，总是发送
        
        // 检查时间间隔
        float timeSinceLastRpc = Time.time - lastBulletRpcTime;
        return timeSinceLastRpc >= bulletRpcInterval;
    }

    /// <summary>
    /// 单发子弹RPC - 立即创建单发子弹，不延迟
    /// </summary>
    [PunRPC]
    void FireSingleBulletRPC(float posX, float posY, float dirX, float dirY, string weaponID, int shooterID)
    {
        // 🔥 安全检查：确保这是远程RPC调用
        if (photonView != null && photonView.IsMine)
        {
            Debug.LogWarning($"[单发RPC警告] 本地玩家收到自己的单发RPC，跳过执行");
            return;
        }
        
        try
        {
            Vector3 position = new Vector3(posX, posY, 0);
            Vector2 direction = new Vector2(dirX, dirY);
            
            // 基础安全检查
            if (weaponSystem == null)
            {
                Debug.LogWarning($"Player {playerID}: FireSingleBulletRPC - 武器系统为空");
                return;
            }
            
            if (string.IsNullOrEmpty(weaponID))
            {
                Debug.LogWarning($"Player {playerID}: FireSingleBulletRPC - 武器ID为空");
                return;
            }
            
            // 🔥 验证武器数据是否存在
            var weaponData = WeaponUpgradeSystem.Instance?.GetWeaponData(weaponID);
            if (weaponData == null)
            {
                Debug.LogError($"Player {playerID}: FireSingleBulletRPC - 无法找到武器数据: {weaponID}");
                return;
            }
            
            // 确保远程客户端切换到正确的武器
            bool weaponSwitched = weaponSystem.SwitchToWeaponByID(weaponID);
            if (!weaponSwitched)
            {
                Debug.LogWarning($"Player {playerID}: 单发RPC无法切换到武器 {weaponID}");
                
                // 尝试装备武器
                if (WeaponUpgradeSystem.Instance != null && WeaponUpgradeSystem.Instance.IsWeaponOwned(weaponID))
                {
                    weaponSystem.EquipWeapon(weaponID);
                    weaponSwitched = weaponSystem.SwitchToWeaponByID(weaponID);
                }
            }
            
            // 验证当前武器是否正确
            if (weaponSystem.CurrentWeaponID != weaponID)
            {
                Debug.LogError($"Player {playerID}: 单发RPC武器切换失败! 期望: {weaponID}({weaponData.weaponName}), 实际: {weaponSystem.CurrentWeaponID}");
                return;
            }
            
            // 🔥 关键：立即执行单发射击，不延迟
            weaponSystem.Fire(position, direction, shooterID);
            
            Debug.Log($"[单发同步] Player {playerID} 立即执行单发射击: {weaponData.weaponName} (ID: {weaponID})");
        }
        catch (System.Exception e)
        {
            Debug.LogError($"Player {playerID}: FireSingleBulletRPC 执行失败: {e.Message}");
        }
    }

    /// <summary>
    /// 权威射击RPC - 创建视觉子弹（利用现有主机权威伤害保护）
    /// </summary>
    [PunRPC]
    void AuthoritativeFireRPC(float posX, float posY, float dirX, float dirY, string weaponID, int shooterID)
    {
        // 🔥 安全检查：确保这是远程RPC调用
        if (photonView != null && photonView.IsMine)
        {
            Debug.LogWarning($"[权威射击RPC警告] 本地玩家收到自己的射击RPC，跳过执行");
            return;
        }
        
        try
        {
            Vector3 position = new Vector3(posX, posY, 0);
            Vector2 direction = new Vector2(dirX, dirY);
            
            // 🔥 验证武器数据是否存在
            var weaponData = WeaponUpgradeSystem.Instance?.GetWeaponData(weaponID);
            if (weaponData == null)
            {
                Debug.LogError($"Player {playerID}: AuthoritativeFireRPC - 无法找到武器数据: {weaponID}");
                return;
            }
            
            // 🔥 解决方案：创建视觉子弹 + 播放视觉效果
            // 伤害保护：Bullet.cs已有主机权威保护，只有MasterClient处理伤害
            CreateVisualBullet(weaponData, position, direction, shooterID);
            PlayWeaponVisualEffects(weaponData, position, direction);
            
            Debug.Log($"[权威射击] Player {playerID} 创建视觉子弹（主机权威伤害保护）: {weaponData.weaponName} (ID: {weaponID})");
        }
        catch (System.Exception e)
        {
            Debug.LogError($"Player {playerID}: AuthoritativeFireRPC 执行失败: {e.Message}");
        }
    }
    
    /// <summary>
    /// 创建视觉子弹（远程玩家用，依赖主机权威伤害保护）
    /// </summary>
    private void CreateVisualBullet(WeaponData weaponData, Vector3 position, Vector2 direction, int shooterID)
    {
        try
        {
            if (weaponSystem == null)
            {
                Debug.LogWarning($"[视觉子弹] 武器系统为空，无法创建视觉子弹");
                return;
            }
            
            // 🔥 重要：确保远程客户端切换到正确的武器
            bool weaponSwitched = weaponSystem.SwitchToWeaponByID(weaponData.weaponID);
            if (!weaponSwitched)
            {
                Debug.LogWarning($"Player {playerID}: 视觉子弹无法切换到武器 {weaponData.weaponID}");
                
                // 尝试装备武器
                if (WeaponUpgradeSystem.Instance != null && WeaponUpgradeSystem.Instance.IsWeaponOwned(weaponData.weaponID))
                {
                    weaponSystem.EquipWeapon(weaponData.weaponID);
                    weaponSwitched = weaponSystem.SwitchToWeaponByID(weaponData.weaponID);
                }
            }
            
            // 🔥 严格验证当前武器是否正确
            if (weaponSystem.CurrentWeaponID != weaponData.weaponID)
            {
                Debug.LogError($"Player {playerID}: 视觉子弹武器切换失败! 期望: {weaponData.weaponID}({weaponData.weaponName}), 实际: {weaponSystem.CurrentWeaponID}");
                return;
            }
            
            // 🔥 关键：使用WeaponSystem.Fire创建子弹
            // 伤害安全：Bullet.cs的OnTriggerEnter2D已有主机权威检查
            // if (PhotonNetwork.IsMasterClient) { enemy.TakeDamage(...) } 
            // 远程客户端创建的子弹不会处理伤害！
            weaponSystem.Fire(position, direction, shooterID);
            
            Debug.Log($"[视觉子弹] 成功创建视觉子弹（主机权威伤害保护）: {weaponData.weaponName}, 射手: {shooterID}");
        }
        catch (System.Exception e)
        {
            Debug.LogError($"[视觉子弹] 创建失败: {e.Message}");
        }
    }
    
    /// <summary>
    /// 播放武器射击的视觉效果（不创建子弹）
    /// </summary>
    private void PlayWeaponVisualEffects(WeaponData weaponData, Vector3 position, Vector2 direction)
    {
        try
        {
            // 播放枪口火焰效果
            if (weaponData.muzzleFlash != null)
            {
                GameObject muzzleEffect = Instantiate(weaponData.muzzleFlash, position, Quaternion.identity);
                // 设置效果朝向
                if (direction != Vector2.zero)
                {
                    float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
                    muzzleEffect.transform.rotation = Quaternion.AngleAxis(angle, Vector3.forward);
                }
            }
            
            // 🔥 修复：只有本地玩家播放射击音效，避免听到队友射击声
            if (AudioManager.Instance != null && photonView != null && photonView.IsMine)
            {
                AudioManager.Instance.PlayWeaponShootSound(weaponData);
            }
            
            Debug.Log($"[视觉效果] 播放武器射击效果: {weaponData.weaponName}");
        }
        catch (System.Exception e)
        {
            Debug.LogError($"播放武器视觉效果失败: {e.Message}");
        }
    }
} 