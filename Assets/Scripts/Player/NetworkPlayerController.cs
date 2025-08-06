/// <summary>
/// 网络玩家控制器 - 专门处理PUN2网络同步
/// 
/// === 重要说明：控制系统分离架构 ===
/// 
/// 为了解决"一抽一抽"的移动卡顿问题，我们将控制系统完全分离：
/// 
/// 【本地玩家】：
/// - PlayerController：负责输入处理、移动控制、游戏逻辑
/// - NetworkPlayerController：只负责网络数据同步，不参与移动控制
/// - Rigidbody2D：isKinematic = false，启用物理模拟
/// 
/// 【远程玩家】：
/// - PlayerController：被禁用（enabled = false）
/// - NetworkPlayerController：负责接收网络数据并进行插值显示
/// - Rigidbody2D：isKinematic = true，禁用物理模拟，避免velocity冲突
/// 
/// === 🎯 动画丝滑优化：DOTween + kinematic + 本地风格实现 ===
/// 
/// 为了获得最佳的动画流畅度，我们使用DOTween替代原生Lerp插值：
/// 
/// 【DOTween优势】：
/// - 专业的缓动函数：Ease.OutQuart, Ease.InOutSine等，比线性插值更自然
/// - 高性能插值：内部优化的插值算法，减少计算开销
/// - 动画管理：自动处理动画生命周期，避免冲突
/// - 平滑补偿：智能的动画衔接，无突变感
/// 
/// 【物理模式差异】：
/// - 本地：isKinematic = false，使用真实物理模拟
/// - 远程：isKinematic = true，只保留碰撞检测，无物理反应
/// 
/// 【移动系统】：
/// - 本地：rb.velocity = moveDirection * actualSpeed (物理驱动)
/// - 远程：DOTween.To(() => transform.position, ...) (专业动画插值)
/// 
/// 【旋转系统】：
/// - 本地：bodyRotationSpeed * Time.deltaTime (8 * deltaTime)
/// - 远程：DOTween.To(() => transform.eulerAngles, ...) (专业旋转动画)
/// 
/// 【炮塔系统】：
/// - 本地：turretRotationSpeed2 * Time.deltaTime (12 * deltaTime)
/// - 远程：DOTween.To(() => turret.eulerAngles, ...) (专业炮塔动画)
/// 
/// === 修复历史 ===
/// - 问题1：PlayerController和NetworkPlayerController双重控制冲突 ✅已修复
/// - 问题2：远程玩家动画参数与本地不匹配 ✅已修复  
/// - 问题3：rigidbody.velocity与网络同步产生物理冲突 ✅已修复
/// - 问题4：原生Lerp插值不够平滑，有机械感 ✅已修复(DOTween)
/// - 现象：玩家移动"一抽一抽"，画面波动震动，动画卡顿
/// - 解决：控制分离 + 统一动画参数 + kinematic模式 + DOTween专业插值
/// 
/// </summary>
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Photon.Pun;
using Cinemachine;
using DG.Tweening;

public class NetworkPlayerController : MonoBehaviourPun, IPunObservable
{
    public static NetworkPlayerController LocalPlayerInstance { get; private set; }

    [Header("本地玩家组件")]
    public Camera playerCamera; // 在Inspector中拖入玩家预制体下的摄像头
    public CinemachineBrain playerBrain; 

    [Header("网络优化设置")]
    [SerializeField] private float syncInterval = 0.05f; // 同步间隔，从0.1秒减少到0.05秒，提高同步频率
    [SerializeField] private float positionThreshold = 0.02f; // 位置同步阈值（从0.1降低到0.02，更敏感）
    [SerializeField] private float rotationThreshold = 0.5f; // 旋转同步阈值（从2度降低到0.5度，更敏感）
    [SerializeField] private float turretThreshold = 1f; // 炮塔旋转阈值（从3度降低到1度）
    [SerializeField] private float interpolationSpeed = 35f; // 插值速度（从15提高到25，更流畅）
    
    [Header("预测设置")]
    // 注意：客户端预测现在由 PlayerController 处理，以下变量保留用于远程玩家的网络插值
    [SerializeField] private bool enableClientPrediction = false; // 禁用，避免与PlayerController冲突
    [SerializeField] private float predictionTime = 0.05f; 
    
    // 网络同步数据
    private Vector3 networkPosition;
    private Quaternion networkRotation;
    private float networkTurretRotation;
    private bool networkIsAlive;
    
    // 同步控制
    private float lastSyncTime = 0f;
    private Vector3 lastNetworkPosition;
    private Quaternion lastNetworkRotation;
    
    // 预测数据（保留用于远程玩家插值）
    private Vector3 predictedPosition;
    private Quaternion predictedRotation;
    
    // 输入缓冲（已废弃，保留变量避免编译错误）
    [System.Serializable]
    public struct InputData
    {
        public int sequence;
        public Vector2 moveInput;
        public Vector2 aimDirection;
        public bool shouldFire;
        public float timestamp;
    }
    
    [Header("DOTween动画设置")]
    [SerializeField] private float positionAnimDuration = 0.1f;     // 位置动画时长
    [SerializeField] private float rotationAnimDuration = 0.08f;    // 旋转动画时长  
    [SerializeField] private float turretAnimDuration = 0.06f;      // 炮塔动画时长
    [SerializeField] private Ease positionEase = Ease.OutQuart;     // 位置缓动类型
    [SerializeField] private Ease rotationEase = Ease.OutSine;      // 旋转缓动类型
    [SerializeField] private Ease turretEase = Ease.OutCubic;       // 炮塔缓动类型
    
    // DOTween补间动画引用
    private Tweener positionTweener;   // 位置动画
    private Tweener rotationTweener;   // 旋转动画  
    private Tweener turretTweener;     // 炮塔动画
    
    // 动画状态管理
    private bool isPositionAnimating = false;
    private bool isRotationAnimating = false;
    private bool isTurretAnimating = false;
    
    // 动画优化参数
    private float lastPositionAnimTime = 0f;
    private float lastRotationAnimTime = 0f;
    private float lastTurretAnimTime = 0f;
    private const float MIN_ANIM_INTERVAL = 0.02f;  // 最小动画间隔，避免过于频繁
    
    // 碰撞检测相关
    private bool isInCollision = false;
    private float collisionCooldown = 0f;
    private const float COLLISION_COOLDOWN_TIME = 1.5f; // 增加冷却时间从0.5秒到1.5秒
    private Vector3 lastValidPosition;
    private float collisionDamping = 0.15f; // 降低碰撞时的动画强度，从0.3f降低到0.15f
    
    private bool isCollisionStabilizing = false; // 碰撞稳定化状态
    private float stabilizationDuration = 2f;    // 稳定化持续时间
    private float collisionPositionThreshold = 0.3f; // 碰撞时的位置同步阈值（更大，避免小震动）
    private int collisionFrameCount = 0;         // 碰撞帧计数
    private const int MIN_COLLISION_FRAMES = 5;  // 最少碰撞帧数才认为是真正碰撞
    
    // 组件引用
    private PlayerController playerController;
    private Rigidbody2D rb;
    
    private void Awake()
    {
        playerController = GetComponent<PlayerController>();
        rb = GetComponent<Rigidbody2D>();
        lastValidPosition = transform.position;
        
        // 初始化网络状态
        networkPosition = transform.position;
        networkRotation = transform.rotation;
        networkTurretRotation = 0f;
        networkIsAlive = true;
        
        // === 🎯 DOTween初始化配置 ===
        // 确保DOTween在首次使用前被正确初始化
        DOTween.Init(false, true, LogBehaviour.ErrorsOnly);
        
        if (photonView == null)
        {
            Debug.LogError("NetworkPlayerController需要PhotonView组件");
        }
        else
        {
            isLocalPlayer = photonView.IsMine;
            Debug.Log($"NetworkPlayerController初始化 - IsMine: {isLocalPlayer}, DOTween已初始化");
        }
    }
    
    private void Start()
    {
        // 设置网络玩家ID（简化版本）
        if (photonView.IsMine)
        {
            networkPlayerID = PhotonNetwork.LocalPlayer.ActorNumber;
        }
        else
        {
            networkPlayerID = 0; // 简化处理，远程玩家使用默认ID
        }
        
        Debug.Log($"NetworkPlayerController Start - ID: {networkPlayerID}, IsMine: {photonView.IsMine}");
        
        // 根据是否为本地玩家进行不同设置
        if (photonView.IsMine)
        {
            SetupLocalPlayer();
            // 关键：当这个脚本实例属于本地玩家时，设置静态引用
            LocalPlayerInstance = this;
            if (playerCamera != null) playerCamera.gameObject.SetActive(true);
            if (playerBrain != null) playerBrain.enabled = true;
        }
        else
        {
            SetupRemotePlayer();
            // 如果不是本地玩家，禁用摄像头和Brain，避免冲突
            if (playerCamera != null) playerCamera.gameObject.SetActive(false);
            if (playerBrain != null) playerBrain.enabled = false;
        }
        
        // 优化物理参数以减少碰撞震动
        OptimizePhysicsForNetworking();
    }
    
    private void OnDestroy()
    {
        CleanupAllAnimations();
    }
    
    private void OnDisable()
    {
        CleanupAllAnimations();
    }
    
    /// <summary>
    /// 清理所有DOTween动画，避免内存泄漏
    /// </summary>
    private void CleanupAllAnimations()
    {
        KillPositionAnimation();
        KillRotationAnimation();
        KillTurretAnimation();
        
        Debug.Log($"[DOTween清理] 玩家 {networkPlayerID} 所有动画已清理");
    }
    
    /// <summary>
    /// 优化物理参数以减少网络同步中的碰撞震动
    /// </summary>
    private void OptimizePhysicsForNetworking()
    {
        if (rb != null)
        {
            if (photonView.IsMine)
            {
                // === 本地玩家：保持物理模拟 ===
                rb.isKinematic = false; // 启用物理模拟
                rb.drag = 0f; // 无阻力
                rb.angularDrag = 0.05f; 
                rb.interpolation = RigidbodyInterpolation2D.Interpolate; // 本地玩家使用插值
                
                Debug.Log($"[物理优化] 本地玩家 {networkPlayerID} - 启用物理模拟");
            }
            else
            {
                // === 🎯 远程玩家：禁用物理模拟，消除波动 ===
                rb.isKinematic = true; // 关键：禁用物理模拟，避免velocity冲突
                rb.interpolation = RigidbodyInterpolation2D.None; // 不使用Unity的插值，我们自己控制
                
                // kinematic模式下这些参数无效，但设置为安全值
                rb.drag = 0f;
                rb.angularDrag = 0f;
                
                Debug.Log($"[物理优化] 远程玩家 {networkPlayerID} - 禁用物理模拟，使用kinematic模式");
            }
            
            // 通用设置
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous; // 保持碰撞检测
            rb.freezeRotation = true; // 保持旋转冻结，避免物理旋转干扰
        }
        
        // 优化碰撞器设置
        Collider2D[] colliders = GetComponentsInChildren<Collider2D>();
        foreach (var collider in colliders)
        {
            if (collider != null)
            {
                // 设置物理材质以减少弹性
                PhysicsMaterial2D physicsMaterial = new PhysicsMaterial2D("NetworkPlayer");
                
                if (photonView.IsMine)
                {
                    // 本地玩家：正常物理材质
                    physicsMaterial.friction = 0.4f;
                    physicsMaterial.bounciness = 0f;
                }
                else
                {
                    // 远程玩家：kinematic模式下材质影响较小，但设置无弹性
                    physicsMaterial.friction = 0f;
                    physicsMaterial.bounciness = 0f;
                }
                
                collider.sharedMaterial = physicsMaterial;
            }
        }
    }
    
    #region 碰撞检测
    
    /// <summary>
    /// 碰撞开始检测 - 增加稳定性验证，避免频繁触发
    /// 注意：kinematic模式下仍然可以检测碰撞，但不产生物理反应（这正是我们想要的）
    /// </summary>
    private void OnCollisionEnter2D(Collision2D collision)
    {
        // 检测是否与其他玩家碰撞
        if (collision.gameObject.CompareTag("Player") && !photonView.IsMine)
        {
            collisionFrameCount = 1; // 开始碰撞帧计数
            
            Debug.Log($"[碰撞检测] 远程玩家 {networkPlayerID} 开始碰撞检测 (kinematic模式，帧计数验证)");
            
            // 不立即设置碰撞状态，等待帧数验证
        }
    }
    
    /// <summary>
    /// 碰撞持续检测 - 增加帧计数验证
    /// </summary>
    private void OnCollisionStay2D(Collision2D collision)
    {
        if (collision.gameObject.CompareTag("Player") && !photonView.IsMine)
        {
            collisionFrameCount++;
            
            // 只有连续碰撞足够多帧才认为是真正的碰撞
            if (collisionFrameCount >= MIN_COLLISION_FRAMES && !isInCollision)
            {
                isInCollision = true;
                isCollisionStabilizing = true;
                collisionCooldown = COLLISION_COOLDOWN_TIME;
                
                // 立即停止所有动画，进入稳定化模式
                CleanupAllAnimations();
                
                Debug.Log($"[碰撞确认] 远程玩家 {networkPlayerID} 确认碰撞状态，进入稳定化模式");
                
                // 记录稳定位置
                if (Vector3.Distance(transform.position, networkPosition) < 1f)
                {
                    lastValidPosition = transform.position;
                }
            }
            
            // 重置冷却时间
            if (isInCollision)
            {
                collisionCooldown = COLLISION_COOLDOWN_TIME;
            }
        }
    }
    
    /// <summary>
    /// 碰撞结束检测 - 开始渐进退出稳定化
    /// </summary>
    private void OnCollisionExit2D(Collision2D collision)
    {
        if (collision.gameObject.CompareTag("Player") && !photonView.IsMine)
        {
            collisionFrameCount = 0; // 重置帧计数
            
            Debug.Log($"[碰撞检测] 远程玩家 {networkPlayerID} 结束物理碰撞，开始渐进恢复");
            
            // 不立即清除碰撞状态，通过冷却时间和稳定化逐渐恢复
        }
    }
    
    /// <summary>
    /// 更新碰撞状态 - 增加稳定化逻辑
    /// </summary>
    private void UpdateCollisionState()
    {
        if (collisionCooldown > 0f)
        {
            collisionCooldown -= Time.deltaTime;
            
            // 稳定化逻辑：在稳定化期间减少同步频率
            if (isCollisionStabilizing)
            {
                // 稳定化阶段：减少位置同步的敏感度
                if (collisionCooldown <= COLLISION_COOLDOWN_TIME * 0.3f) // 最后30%时间开始渐进恢复
                {
                    isCollisionStabilizing = false;
                    Debug.Log($"[碰撞稳定] 远程玩家 {networkPlayerID} 开始渐进恢复正常同步");
                }
            }
            
            // 冷却结束，完全恢复正常状态
            if (collisionCooldown <= 0f)
            {
                isInCollision = false;
                isCollisionStabilizing = false;
                collisionFrameCount = 0;
                Debug.Log($"[碰撞稳定] 远程玩家 {networkPlayerID} 碰撞状态完全恢复");
            }
        }
    }
    
    #endregion
    
    private void SetupLocalPlayer()
    {
        playerController.enabled = true;
        Debug.Log($"本地玩家设置完成，ID: {networkPlayerID}");
    }
    
    private void SetupRemotePlayer()
    {
        playerController.enabled = false;
        networkPosition = transform.position;
        networkRotation = transform.rotation;
        Debug.Log($"远程玩家设置完成，ID: {networkPlayerID}");
    }
    
    private void Update()
    {
        // 确保Rigidbody的freezeRotation始终为true，防止被其他系统意外修改
        if (rb != null && !rb.freezeRotation)
        {
            rb.freezeRotation = true;
            Debug.LogWarning($"[NetworkPlayerController] {networkPlayerID} - 检测到freezeRotation被意外修改为false，已重新设置为true");
        }
        
        if (isLocalPlayer)
        {
            // 本地玩家：只处理网络同步，不重复处理输入控制
            // PlayerController已经处理了输入和移动，这里只负责网络数据同步
            HandleNetworkSyncOnly();
        }
        else
        {
            // 远程玩家：接收网络数据并插值
            ApplyNetworkInterpolation();
        }
        UpdateCollisionState(); // 更新碰撞状态
    }
    
    /// <summary>
    /// 本地玩家的网络同步处理（不重复处理输入）
    /// </summary>
    private void HandleNetworkSyncOnly()
    {
        // 定期同步当前状态到网络（减少频率以避免冲突）
        if (Time.time - lastSyncTime >= syncInterval)
        {
            SendNetworkUpdate();
            lastSyncTime = Time.time;
        }
        
        // 注意：不再调用 ApplyClientPrediction，避免与 PlayerController 的移动逻辑冲突
        // PlayerController 已经处理了所有的本地移动和预测
    }
    
    // ========================================================================================
    // 注意：以下客户端预测方法已废弃，因为会与 PlayerController 产生位置控制冲突
    // 本地玩家的预测和移动现在完全由 PlayerController 处理，NetworkPlayerController 只负责网络同步
    // ========================================================================================
    
    /*
    private void ApplyClientPrediction(Vector2 moveInput, Vector2 aimDirection)
    {
        // 优化：改进移动预测算法
        if (moveInput.magnitude > 0.1f)
        {
            Vector2 velocity = moveInput.normalized * playerController.moveSpeed * playerController.upgrades.speedMultiplier;
            
            // 使用更长的预测时间，但限制在合理范围内
            float adjustedPredictionTime = Mathf.Min(predictionTime * 2f, 0.1f);
            
            predictedPosition = transform.position + (Vector3)(velocity * adjustedPredictionTime);
            
            // 移除原有的预测力逻辑，改用更温和的方式
            if (Vector3.Distance(transform.position, predictedPosition) > 0.01f)
            {
                // 不再直接添加预测力，而是让刚体自然移动
                // 只在必要时进行极小的调整
                if (rb != null && !isInCollision) // 碰撞时完全不进行预测调整
                {
                    Vector3 positionDifference = predictedPosition - transform.position;
                    float predictionDistance = positionDifference.magnitude;
                    
                    // 只在预测距离合理且不在碰撞中时才进行微调
                    if (predictionDistance < 0.5f && predictionDistance > 0.02f)
                    {
                        // 使用非常温和的速度调整而不是力
                        Vector2 targetVelocity = (Vector2)positionDifference / Time.deltaTime * 0.1f; // 大幅降低影响
                        rb.velocity = Vector2.Lerp(rb.velocity, rb.velocity + targetVelocity, Time.deltaTime * 2f);
                        
                        // 限制最大速度
                        if (rb.velocity.magnitude > playerController.moveSpeed * 1.2f)
                        {
                            rb.velocity = rb.velocity.normalized * playerController.moveSpeed * 1.2f;
                        }
                    }
                }
            }
            
            // 预测旋转 - 优化：使用更平滑的角度计算
            float angle = Mathf.Atan2(moveInput.y, moveInput.x) * Mathf.Rad2Deg;
            predictedRotation = Quaternion.Euler(0, 0, angle);
            
            // 应用预测旋转 - 只在非碰撞状态下进行
            if (playerController.bodyFollowsMovement && playerController.tankBody != null && !isInCollision)
            {
                float currentAngle = playerController.tankBody.eulerAngles.z;
                float targetAngle = angle;
                float lerpedAngle = Mathf.LerpAngle(currentAngle, targetAngle, Time.deltaTime * playerController.bodyRotationSpeed * 2f);
                playerController.tankBody.rotation = Quaternion.Euler(0, 0, lerpedAngle);
            }
        }
        
        // 优化：改进炮塔预测
        if (aimDirection.magnitude > 0.1f && playerController.turret != null)
        {
            float angle = Mathf.Atan2(aimDirection.y, aimDirection.x) * Mathf.Rad2Deg;
            
            // 使用更平滑的炮塔旋转预测
            float currentTurretAngle = playerController.turret.eulerAngles.z;
            float lerpedTurretAngle = Mathf.LerpAngle(currentTurretAngle, angle, Time.deltaTime * playerController.turretRotationSpeed2 * 2f);
            
            playerController.turret.rotation = Quaternion.Euler(0, 0, lerpedTurretAngle);
            networkTurretRotation = lerpedTurretAngle;
        }
    }
    */
    
    private void SendNetworkUpdate()
    {
        // 优化：放宽变化检查条件，让更多细微变化也能被同步
        bool positionChanged = Vector3.Distance(transform.position, lastNetworkPosition) > positionThreshold;
        bool rotationChanged = Quaternion.Angle(transform.rotation, lastNetworkRotation) > rotationThreshold;
        bool turretChanged = Mathf.Abs(Mathf.DeltaAngle(networkTurretRotation, GetCurrentTurretAngle())) > turretThreshold;
        bool statusChanged = playerController.isAlive != networkIsAlive;
        
        // 优化：增加速度检查，如果玩家在移动，即使位置变化很小也进行同步
        bool isMoving = playerController.IsMoving();
        bool velocitySync = isMoving && (rb != null && rb.velocity.magnitude > 0.1f);
        
        // 放宽同步条件：只要有任何变化或者玩家在移动就同步
        if (positionChanged || rotationChanged || turretChanged || statusChanged || velocitySync)
        {
            // 优化：简化数据压缩，减少计算开销
            byte changeFlags = 0;
            if (positionChanged || velocitySync) changeFlags |= 1;
            if (rotationChanged) changeFlags |= 2;
            if (turretChanged) changeFlags |= 4;
            if (statusChanged) changeFlags |= 8;
            
            // 发送网络更新
            photonView.RPC("SyncPlayerStateOptimized", RpcTarget.Others, 
                changeFlags,
                transform.position, 
                transform.rotation.eulerAngles.z,
                GetCurrentTurretAngle(),
                playerController.isAlive);
            
            // 更新最后同步的状态
            lastNetworkPosition = transform.position;
            lastNetworkRotation = transform.rotation;
            networkTurretRotation = GetCurrentTurretAngle();
            networkIsAlive = playerController.isAlive;
        }
    }
    
    // ✅ 新增：获取当前炮塔角度
    private float GetCurrentTurretAngle()
    {
        return playerController.turret != null ? playerController.turret.rotation.eulerAngles.z : 0f;
    }
    
    private void ApplyNetworkInterpolation()
    {
        // 碰撞状态下的特殊处理
        if (isInCollision)
        {
            ApplyCollisionSafeInterpolation();
            return;
        }
        
        // 死亡状态下的特殊处理
        if (!networkIsAlive)
        {
            ApplyDeathStateInterpolation();
            return;
        }
        
        // === 🎯 新方案：模拟本地玩家的动画实现方式 ===
        
        // 1. 位置同步：参考本地玩家的直接velocity设置方式
        ApplyLocalStyleMovement();
        
        // 2. 旋转同步：使用与本地完全相同的旋转参数和方法
        ApplyLocalStyleRotation();
        
        // 3. 炮塔同步：使用与本地完全相同的炮塔旋转方法
        ApplyLocalStyleTurretRotation();
    }
    
    /// <summary>
    /// 使用DOTween优化的位置动画补偿
    /// </summary>
    private void ApplyLocalStyleMovement()
    {
        // === 🎯 碰撞稳定化检查：稳定化期间不创建任何动画 ===
        if (isCollisionStabilizing)
        {
            return; // 稳定化期间完全跳过位置动画
        }
        
        float positionDistance = Vector3.Distance(transform.position, networkPosition);
        if (positionDistance > 0.01f)
        {
            // === 🎯 DOTween专业位置动画 ===
            
            // 检查动画频率限制，避免过于频繁的动画创建
            if (Time.time - lastPositionAnimTime < MIN_ANIM_INTERVAL)
            {
                return; // 跳过此帧，减少性能开销
            }
            
            // 距离过远时瞬移，避免过长的动画
            if (positionDistance >= 3f)
            {
                KillPositionAnimation(); // 停止当前动画
                transform.position = networkPosition;
                Debug.Log($"[DOTween位置] 玩家 {networkPlayerID} 距离过远 {positionDistance:F2}，执行瞬移");
                return;
            }
            
            // 根据距离和碰撞状态动态调整动画参数
            float animDuration;
            Ease animEase;
            
            if (isInCollision && !isCollisionStabilizing) // 只有在非稳定化的碰撞恢复期间
            {
                // 碰撞恢复期间使用更温和的动画
                animDuration = positionAnimDuration * 3f * collisionDamping; // 延长动画时间，应用阻尼
                animEase = Ease.OutSine; // 使用最平滑的缓动
            }
            else
            {
                // 根据距离自适应动画时长
                if (positionDistance > 1f)
                {
                    animDuration = positionAnimDuration * 0.7f; // 远距离稍快
                    animEase = Ease.OutQuart; // 快速启动，平滑减速
                }
                else if (positionDistance > 0.3f)
                {
                    animDuration = positionAnimDuration; // 标准时长
                    animEase = positionEase; // 使用设定的缓动
                }
                else
                {
                    animDuration = positionAnimDuration * 1.2f; // 近距离稍慢，更精细
                    animEase = Ease.OutSine; // 使用平滑的缓动
                }
            }
            
            // 停止之前的位置动画（如果存在）
            KillPositionAnimation();
            
            // 创建新的DOTween位置动画
            positionTweener = transform.DOMove(networkPosition, animDuration)
                .SetEase(animEase)
                .OnStart(() => {
                    isPositionAnimating = true;
                    lastPositionAnimTime = Time.time;
                })
                .OnComplete(() => {
                    isPositionAnimating = false;
                    lastValidPosition = transform.position;
                })
                .OnKill(() => {
                    isPositionAnimating = false;
                });
            
            // 可选调试输出
            if (positionDistance > 0.1f && Time.frameCount % 60 == 0) // 每60帧输出一次
            {
                Debug.Log($"[DOTween位置] 玩家 {networkPlayerID} 启动位置动画 - 距离: {positionDistance:F3}, 时长: {animDuration:F3}s, 缓动: {animEase}");
            }
        }
        else
        {
            // 位置非常接近时，停止动画并精确对齐
            if (positionDistance > 0.001f && !isPositionAnimating)
            {
                transform.position = networkPosition;
            }
        }
    }
    
    /// <summary>
    /// 停止位置动画的辅助方法
    /// </summary>
    private void KillPositionAnimation()
    {
        if (positionTweener != null && positionTweener.IsActive())
        {
            positionTweener.Kill();
            positionTweener = null;
        }
        isPositionAnimating = false;
    }
    
    /// <summary>
    /// 使用DOTween优化的旋转动画补偿
    /// </summary>
    private void ApplyLocalStyleRotation()
    {
        // === 🎯 碰撞稳定化检查：稳定化期间不创建任何动画 ===
        if (isCollisionStabilizing)
        {
            return; // 稳定化期间完全跳过旋转动画
        }
        
        float rotationAngle = Quaternion.Angle(transform.rotation, networkRotation);
        if (rotationAngle > 0.1f)
        {
            // === 🎯 DOTween专业旋转动画 ===
            
            // 检查动画频率限制
            if (Time.time - lastRotationAnimTime < MIN_ANIM_INTERVAL)
            {
                return;
            }
            
            // 计算动画参数
            float animDuration;
            Ease animEase;
            
            if (isInCollision && !isCollisionStabilizing) // 只有在非稳定化的碰撞恢复期间
            {
                // 碰撞恢复期间使用更温和的旋转动画
                animDuration = rotationAnimDuration * 2f * collisionDamping; // 更长时间
                animEase = Ease.OutSine;
            }
            else
            {
                // 根据角度差调整动画时长，参考本地玩家的旋转速度感觉
                float speedFactor = playerController.bodyRotationSpeed / 8f; // 基于本地参数调整
                
                if (rotationAngle > 45f)
                {
                    animDuration = rotationAnimDuration * 0.8f * speedFactor; // 大角度稍快
                    animEase = Ease.OutQuart;
                }
                else if (rotationAngle > 15f)
                {
                    animDuration = rotationAnimDuration * speedFactor; // 标准速度
                    animEase = rotationEase;
                }
                else
                {
                    animDuration = rotationAnimDuration * 1.1f * speedFactor; // 小角度稍慢，更精细
                    animEase = Ease.OutSine;
                }
            }
            
            // 停止之前的旋转动画
            KillRotationAnimation();
            
            // 创建新的DOTween旋转动画
            rotationTweener = transform.DORotateQuaternion(networkRotation, animDuration)
                .SetEase(animEase)
                .OnStart(() => {
                    isRotationAnimating = true;
                    lastRotationAnimTime = Time.time;
                })
                .OnComplete(() => {
                    isRotationAnimating = false;
                })
                .OnKill(() => {
                    isRotationAnimating = false;
                });
            
            // 调试输出
            if (rotationAngle > 5f && Time.frameCount % 90 == 0) // 每90帧输出一次
            {
                Debug.Log($"[DOTween旋转] 玩家 {networkPlayerID} 启动旋转动画 - 角度差: {rotationAngle:F1}°, 时长: {animDuration:F3}s, 缓动: {animEase}");
            }
        }
    }
    
    /// <summary>
    /// 停止旋转动画的辅助方法
    /// </summary>
    private void KillRotationAnimation()
    {
        if (rotationTweener != null && rotationTweener.IsActive())
        {
            rotationTweener.Kill();
            rotationTweener = null;
        }
        isRotationAnimating = false;
    }
    
    /// <summary>
    /// 使用DOTween优化的炮塔旋转动画补偿
    /// </summary>
    private void ApplyLocalStyleTurretRotation()
    {
        // === 🎯 碰撞稳定化检查：稳定化期间不创建任何动画 ===
        if (isCollisionStabilizing)
        {
            return; // 稳定化期间完全跳过炮塔动画
        }
        
        if (playerController.turret != null)
        {
            float currentTurretAngle = playerController.turret.rotation.eulerAngles.z;
            float targetTurretAngle = networkTurretRotation;
            
            float turretAngleDiff = Mathf.Abs(Mathf.DeltaAngle(currentTurretAngle, targetTurretAngle));
            if (turretAngleDiff > 0.1f)
            {
                // === 🎯 DOTween专业炮塔旋转动画 ===
                
                // 检查动画频率限制
                if (Time.time - lastTurretAnimTime < MIN_ANIM_INTERVAL)
                {
                    return;
                }
                
                // 计算动画参数
                float animDuration;
                Ease animEase;
                
                if (isInCollision && !isCollisionStabilizing) // 只有在非稳定化的碰撞恢复期间
                {
                    // 碰撞恢复期间使用更温和的炮塔动画
                    animDuration = turretAnimDuration * 2f * collisionDamping; // 更长时间
                    animEase = Ease.OutSine;
                }
                else
                {
                    // 根据角度差调整动画时长，参考本地玩家的炮塔旋转速度
                    float speedFactor = playerController.turretRotationSpeed2 / 12f; // 基于本地参数调整
                    
                    if (turretAngleDiff > 60f)
                    {
                        animDuration = turretAnimDuration * 0.7f * speedFactor; // 大角度快速
                        animEase = Ease.OutQuart;
                    }
                    else if (turretAngleDiff > 20f)
                    {
                        animDuration = turretAnimDuration * speedFactor; // 标准速度
                        animEase = turretEase;
                    }
                    else
                    {
                        animDuration = turretAnimDuration * 1.1f * speedFactor; // 小角度精细
                        animEase = Ease.OutCubic;
                    }
                }
                
                // 停止之前的炮塔动画
                KillTurretAnimation();
                
                // 计算目标旋转四元数
                Quaternion targetRotation = Quaternion.Euler(0, 0, targetTurretAngle);
                
                // 创建新的DOTween炮塔旋转动画
                turretTweener = playerController.turret.DORotateQuaternion(targetRotation, animDuration)
                    .SetEase(animEase)
                    .OnStart(() => {
                        isTurretAnimating = true;
                        lastTurretAnimTime = Time.time;
                    })
                    .OnComplete(() => {
                        isTurretAnimating = false;
                    })
                    .OnKill(() => {
                        isTurretAnimating = false;
                    });
                
                // 调试输出
                if (turretAngleDiff > 10f && Time.frameCount % 120 == 0) // 每120帧输出一次
                {
                    Debug.Log($"[DOTween炮塔] 玩家 {networkPlayerID} 启动炮塔动画 - 角度差: {turretAngleDiff:F1}°, 时长: {animDuration:F3}s, 缓动: {animEase}");
                }
            }
        }
    }
    
    /// <summary>
    /// 停止炮塔动画的辅助方法
    /// </summary>
    private void KillTurretAnimation()
    {
        if (turretTweener != null && turretTweener.IsActive())
        {
            turretTweener.Kill();
            turretTweener = null;
        }
        isTurretAnimating = false;
    }
    
    /// <summary>
    /// 死亡状态下的插值处理 - 应用减速效果
    /// </summary>
    private void ApplyDeathStateInterpolation()
    {
        // 死亡状态下使用更慢的插值，模拟移动速度降低
        float deathInterpolationSpeed = interpolationSpeed * 0.2f; // 与PlayerController的deathMoveSpeedMultiplier保持一致
        
        float positionDistance = Vector3.Distance(transform.position, networkPosition);
        if (positionDistance > 0.01f)
        {
            // 使用更温和的插值，模拟死亡状态的缓慢移动
            Vector3 targetPosition = Vector3.Lerp(transform.position, networkPosition, deathInterpolationSpeed * Time.deltaTime);
            transform.position = targetPosition;
            
            if (Time.frameCount % 120 == 0) // 每120帧记录一次
            {
                Debug.Log($"[死亡插值] 远程玩家 {networkPlayerID} 死亡状态移动 - 距离: {positionDistance:F3}, 插值速度: {deathInterpolationSpeed}");
            }
        }
        
        // 旋转插值也使用较慢速度
        float rotationAngle = Quaternion.Angle(transform.rotation, networkRotation);
        if (rotationAngle > 0.1f)
        {
            Quaternion targetRotation = Quaternion.Slerp(transform.rotation, networkRotation, deathInterpolationSpeed * 0.5f * Time.deltaTime);
            transform.rotation = targetRotation;
        }
        
        // 炮塔旋转
        if (playerController.turret != null)
        {
            float currentTurretAngle = playerController.turret.rotation.eulerAngles.z;
            float targetTurretAngle = networkTurretRotation;
            
            float turretAngleDiff = Mathf.Abs(Mathf.DeltaAngle(currentTurretAngle, targetTurretAngle));
            if (turretAngleDiff > 0.1f)
            {
                float lerpedAngle = Mathf.LerpAngle(currentTurretAngle, targetTurretAngle, deathInterpolationSpeed * 0.3f * Time.deltaTime);
                playerController.turret.rotation = Quaternion.Euler(0, 0, lerpedAngle);
            }
        }
    }
    
    /// <summary>
    /// 碰撞状态下的稳定化处理 - 避免震动的关键方法
    /// </summary>
    private void ApplyCollisionSafeInterpolation()
    {
        // === 🎯 碰撞稳定化处理：分阶段处理避免震动 ===
        
        float positionDistance = Vector3.Distance(transform.position, networkPosition);
        
        if (isCollisionStabilizing)
        {
            // === 第一阶段：完全稳定化，不进行任何动画 ===
            Debug.Log($"[碰撞稳定] 玩家 {networkPlayerID} 稳定化中，暂停所有动画 - 距离: {positionDistance:F3}");
            
            // 确保所有动画都被停止
            CleanupAllAnimations();
            
            // 只有在位置差异非常大时（超过安全阈值）才进行瞬移调整
            if (positionDistance > collisionPositionThreshold)
            {
                Debug.Log($"[碰撞稳定] 位置差异过大 ({positionDistance:F3} > {collisionPositionThreshold})，执行安全瞬移");
                transform.position = Vector3.Lerp(transform.position, networkPosition, 0.1f); // 极缓慢的直接插值
            }
            
            // 稳定化期间不处理旋转，保持当前状态
            return;
        }
        else if (isInCollision && !isCollisionStabilizing)
        {
            // === 第二阶段：渐进恢复，使用极温和的动画 ===
            Debug.Log($"[碰撞恢复] 玩家 {networkPlayerID} 渐进恢复中");
            
            // 位置同步：只有在差异较大时才使用极温和的DOTween
            if (positionDistance > 0.2f) // 提高阈值，减少不必要的动画
            {
                // 停止之前的动画
                KillPositionAnimation();
                
                // 使用极长时间和最平滑的动画
                float recoveryAnimDuration = positionAnimDuration * 5f; // 5倍时间，极缓慢
                
                positionTweener = transform.DOMove(networkPosition, recoveryAnimDuration)
                    .SetEase(Ease.OutSine) // 最平滑的缓动
                    .OnStart(() => {
                        isPositionAnimating = true;
                        lastPositionAnimTime = Time.time;
                    })
                    .OnComplete(() => {
                        isPositionAnimating = false;
                        lastValidPosition = transform.position;
                    })
                    .OnKill(() => {
                        isPositionAnimating = false;
                    });
                
                Debug.Log($"[碰撞恢复] 启动恢复位置动画 - 距离: {positionDistance:F3}, 时长: {recoveryAnimDuration:F3}s");
            }
            
            // 旋转同步：使用极温和的DOTween
            float rotationAngle = Quaternion.Angle(transform.rotation, networkRotation);
            if (rotationAngle > 5f) // 大幅提高旋转阈值
            {
                KillRotationAnimation();
                
                float recoveryRotationDuration = rotationAnimDuration * 4f; // 4倍时间
                
                rotationTweener = transform.DORotateQuaternion(networkRotation, recoveryRotationDuration)
                    .SetEase(Ease.OutSine)
                    .OnStart(() => {
                        isRotationAnimating = true;
                        lastRotationAnimTime = Time.time;
                    })
                    .OnComplete(() => {
                        isRotationAnimating = false;
                    })
                    .OnKill(() => {
                        isRotationAnimating = false;
                    });
            }
            
            // 炮塔同步：使用极温和的DOTween
            if (playerController.turret != null)
            {
                float currentTurretAngle = playerController.turret.rotation.eulerAngles.z;
                float targetTurretAngle = networkTurretRotation;
                
                float turretAngleDiff = Mathf.Abs(Mathf.DeltaAngle(currentTurretAngle, targetTurretAngle));
                if (turretAngleDiff > 10f) // 大幅提高炮塔阈值
                {
                    KillTurretAnimation();
                    
                    float recoveryTurretDuration = turretAnimDuration * 4f; // 4倍时间
                    Quaternion targetRotation = Quaternion.Euler(0, 0, targetTurretAngle);
                    
                    turretTweener = playerController.turret.DORotateQuaternion(targetRotation, recoveryTurretDuration)
                        .SetEase(Ease.OutSine)
                        .OnStart(() => {
                            isTurretAnimating = true;
                            lastTurretAnimTime = Time.time;
                        })
                        .OnComplete(() => {
                            isTurretAnimating = false;
                        })
                        .OnKill(() => {
                            isTurretAnimating = false;
                        });
                }
            }
        }
    }
    
    // ✅ 优化的RPC方法（保留原版本兼容性）
    [PunRPC]
    public void SyncPlayerState(Vector3 position, float rotation, float turretRotation, bool isAlive)
    {
        if (!isLocalPlayer)
        {
            networkPosition = position;
            networkRotation = Quaternion.Euler(0, 0, rotation);
            networkTurretRotation = turretRotation;
            networkIsAlive = isAlive;
            
            // 更新玩家状态
            if (playerController.isAlive != networkIsAlive)
            {
                playerController.isAlive = networkIsAlive;
                if (!networkIsAlive)
                {
                    playerController.Die();
                }
            }
        }
    }
    
    // ✅ 新增：优化的RPC方法，减少数据传输
    [PunRPC]
    public void SyncPlayerStateOptimized(byte changeFlags, Vector3 position, float rotation, float turretRotation, bool isAlive)
    {
        if (!isLocalPlayer)
        {
            // 只更新变化的数据
            if ((changeFlags & 1) != 0) // 位置变化
            {
                networkPosition = position;
            }
            
            if ((changeFlags & 2) != 0) // 旋转变化
            {
                networkRotation = Quaternion.Euler(0, 0, rotation);
            }
            
            if ((changeFlags & 4) != 0) // 炮塔变化
            {
                networkTurretRotation = turretRotation;
            }
            
            if ((changeFlags & 8) != 0) // 状态变化
            {
                networkIsAlive = isAlive;
                if (playerController.isAlive != networkIsAlive)
                {
                    playerController.isAlive = networkIsAlive;
                    if (!networkIsAlive)
                    {
                        playerController.Die();
                    }
                }
            }
        }
    }
    
    // 优化的射击RPC
    [PunRPC]
    public void FireBullet(Vector2 direction, int shooterID, float timestamp)
    {
        if (shooterID == networkPlayerID)
        {
            // 本地玩家射击
            playerController.Fire();
        }
        else
        {
            // 远程玩家射击效果
            if (playerController.turret != null)
            {
                float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
                playerController.turret.rotation = Quaternion.Euler(0, 0, angle);
            }
            playerController.Fire();
        }
    }
    
   /// <summary>
   /// 同步玩家状态
   /// </summary>
   /// <param name="stream"> </param>
   /// <param name="info"></param>
    public void OnPhotonSerializeView(PhotonStream stream, PhotonMessageInfo info)
    {
        if (stream.IsWriting)
        {
            // 优化：提高位置数据精度（保留2位小数而不是1位）
            Vector2 pos2D = new Vector2(
                Mathf.Round(transform.position.x * 100f) / 100f, // 保留2位小数，提高精度
                Mathf.Round(transform.position.y * 100f) / 100f
            );
            stream.SendNext(pos2D);
            
            // 优化：提高角度数据精度，使用更高精度的数据类型
            float bodyRotation = transform.rotation.eulerAngles.z % 360f;
            float turretRotation = GetCurrentTurretAngle() % 360f;
            
            // 使用float而不是byte，保持更高精度
            stream.SendNext(bodyRotation);
            stream.SendNext(turretRotation);
            stream.SendNext(playerController.isAlive);
            
            // 新增：发送速度信息用于更好的预测
            if (rb != null)
            {
                stream.SendNext(rb.velocity);
            }
            else
            {
                stream.SendNext(Vector2.zero);
            }
        }
        else
        {
            // 接收数据
            Vector2 pos2D = (Vector2)stream.ReceiveNext();
            networkPosition = new Vector3(pos2D.x, pos2D.y, 0);
            
            float bodyAngle = (float)stream.ReceiveNext();
            float turretAngle = (float)stream.ReceiveNext();
            
            networkRotation = Quaternion.Euler(0, 0, bodyAngle);
            networkTurretRotation = turretAngle;
            
            bool newAliveState = (bool)stream.ReceiveNext();
            
            // 新增：接收速度信息用于预测
            Vector2 networkVelocity = (Vector2)stream.ReceiveNext();
            
            // 优化：使用速度信息进行位置预测，减少延迟感
            if (enableClientPrediction && networkVelocity.magnitude > 0.1f)
            {
                float timeSinceLastUpdate = (float)(PhotonNetwork.Time - info.SentServerTime);
                Vector3 predictedMovement = (Vector3)(networkVelocity * timeSinceLastUpdate);
                networkPosition += predictedMovement;
            }
            
            // 更新玩家状态
            if (playerController.isAlive != newAliveState)
            {
                networkIsAlive = newAliveState;
                playerController.isAlive = newAliveState;
                if (!newAliveState)
                {
                    playerController.Die();
                }
            }
        }
    }
    
    // 服务器权威验证
    public bool ValidateMove(Vector3 newPosition)
    {
        float maxMoveDistance = playerController.moveSpeed * syncInterval * 2f;
        return Vector3.Distance(transform.position, newPosition) <= maxMoveDistance;
    }
    
    // 获取网络状态信息
    public string GetNetworkStatus()
    {
        if (isLocalPlayer)
        {
            return $"本地玩家 {networkPlayerID} - 预测: {(enableClientPrediction ? "开启" : "关闭")}";
        }
        else
        {
            return $"远程玩家 {networkPlayerID} - 插值同步";
        }
    }
    
    // 公共属性
    public bool isLocalPlayer { get; private set; }
    public int networkPlayerID { get; private set; }

    #region 调试工具
    
    /// <summary>
    /// 调试方法：验证控制系统分离是否正确
    /// </summary>
    [ContextMenu("Debug: 验证控制系统分离")]
    public void DebugControlSystemSeparation()
    {
        Debug.Log($"=== 控制系统分离验证 - 玩家 {networkPlayerID} ===");
        Debug.Log($"PhotonView.IsMine: {photonView.IsMine}");
        Debug.Log($"IsLocalPlayer: {isLocalPlayer}");
        Debug.Log($"PlayerController.enabled: {playerController.enabled}");
        Debug.Log($"NetworkPlayerController.enabled: {enabled}");
        
        // 验证物理设置
        if (rb != null)
        {
            Debug.Log($"🎯 Rigidbody设置:");
            Debug.Log($"   - IsKinematic: {rb.isKinematic}");
            Debug.Log($"   - Interpolation: {rb.interpolation}");
            Debug.Log($"   - Drag: {rb.drag}");
            Debug.Log($"   - AngularDrag: {rb.angularDrag}");
        }
        
        if (photonView.IsMine)
        {
            Debug.Log($"✅ 本地玩家 - PlayerController应该处理移动，NetworkPlayerController只负责网络同步");
            if (!playerController.enabled)
            {
                Debug.LogError($"❌ 错误：本地玩家的PlayerController被禁用了！");
            }
            if (rb != null && rb.isKinematic)
            {
                Debug.LogError($"❌ 错误：本地玩家的Rigidbody不应该是kinematic模式！");
            }
        }
        else
        {
            Debug.Log($"✅ 远程玩家 - NetworkPlayerController处理插值，PlayerController应该被禁用");
            if (playerController.enabled)
            {
                Debug.LogError($"❌ 错误：远程玩家的PlayerController没有被禁用！");
            }
            if (rb != null && !rb.isKinematic)
            {
                Debug.LogError($"❌ 错误：远程玩家的Rigidbody应该是kinematic模式！");
            }
        }
        
        Debug.Log($"当前位置: {transform.position}");
        Debug.Log($"网络位置: {networkPosition}");
        Debug.Log($"位置差异: {Vector3.Distance(transform.position, networkPosition):F3}");
    }
    
    /// <summary>
    /// 调试方法：检查碰撞和网络同步状态
    /// </summary>
    [ContextMenu("Debug: 检查碰撞同步状态")]
    public void DebugCollisionSyncStatus()
    {
        Debug.Log($"=== 玩家 {networkPlayerID} 碰撞同步状态 ===");
        Debug.Log($"IsMine: {photonView.IsMine}");
        Debug.Log($"IsInCollision: {isInCollision}");
        Debug.Log($"CollisionCooldown: {collisionCooldown:F2}");
        Debug.Log($"Position: {transform.position}");
        Debug.Log($"NetworkPosition: {networkPosition}");
        Debug.Log($"PositionDistance: {Vector3.Distance(transform.position, networkPosition):F3}");
        
        if (rb != null)
        {
            Debug.Log($"Velocity: {rb.velocity.magnitude:F2}");
            Debug.Log($"Drag: {rb.drag}");
            Debug.Log($"AngularDrag: {rb.angularDrag}");
        }
    }
    
    /// <summary>
    /// 调试绘制 - 显示碰撞检测范围和网络位置
    /// </summary>
    private void OnDrawGizmosSelected()
    {
        if (!photonView.IsMine)
        {
            // 绘制网络位置
            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere(networkPosition, 0.2f);
            
            // 绘制到网络位置的连线
            Gizmos.color = Color.yellow;
            Gizmos.DrawLine(transform.position, networkPosition);
            
            // 绘制碰撞状态
            if (isInCollision)
            {
                Gizmos.color = Color.magenta;
                Gizmos.DrawWireSphere(transform.position, 1f);
            }
        }
    }
    
    /// <summary>
    /// 调试方法：验证动画参数是否与本地玩家匹配
    /// </summary>
    [ContextMenu("Debug: 验证动画参数匹配")]
    public void DebugAnimationParameterMatching()
    {
        Debug.Log($"=== 动画参数匹配验证 - 玩家 {networkPlayerID} ===");
        
        if (playerController != null)
        {
            Debug.Log($"🎯 身体旋转速度: {playerController.bodyRotationSpeed} (应该是8)");
            Debug.Log($"🎯 炮塔旋转速度: {playerController.turretRotationSpeed2} (应该是12)");
            Debug.Log($"🎯 移动速度: {playerController.moveSpeed}");
            Debug.Log($"🎯 升级倍数: {playerController.upgrades.speedMultiplier}");
            
            if (photonView.IsMine)
            {
                Debug.Log($"✅ 本地玩家 - 使用原始参数进行动画");
            }
            else
            {
                Debug.Log($"✅ 远程玩家 - 应该使用相同的参数进行插值");
                Debug.Log($"当前使用的身体旋转速度: {playerController.bodyRotationSpeed} * Time.deltaTime");
                Debug.Log($"当前使用的炮塔旋转速度: {playerController.turretRotationSpeed2} * Time.deltaTime");
                
                // 验证参数是否合理
                if (playerController.bodyRotationSpeed < 5f || playerController.bodyRotationSpeed > 15f)
                {
                    Debug.LogWarning($"⚠️ 身体旋转速度异常: {playerController.bodyRotationSpeed}");
                }
                
                if (playerController.turretRotationSpeed2 < 8f || playerController.turretRotationSpeed2 > 20f)
                {
                    Debug.LogWarning($"⚠️ 炮塔旋转速度异常: {playerController.turretRotationSpeed2}");
                }
            }
        }
        else
        {
            Debug.LogError($"❌ PlayerController组件缺失！");
        }
        
        if (rb != null)
        {
            Debug.Log($"🎯 当前刚体速度: {rb.velocity.magnitude:F2}");
        }
        
        Debug.Log($"🎯 网络同步参数:");
        Debug.Log($"   - 位置阈值: {positionThreshold}");
        Debug.Log($"   - 旋转阈值: {rotationThreshold}");
        Debug.Log($"   - 炮塔阈值: {turretThreshold}");
        Debug.Log($"   - 同步间隔: {syncInterval}");
    }
    
    /// <summary>
    /// 调试方法：测试kinematic模式的移动性能
    /// </summary>
    [ContextMenu("Debug: 测试Kinematic移动性能")]
    public void DebugKinematicMovementPerformance()
    {
        Debug.Log($"=== Kinematic移动性能测试 - 玩家 {networkPlayerID} ===");
        
        if (photonView.IsMine)
        {
            Debug.Log($"❌ 本地玩家使用物理模拟，无需kinematic测试");
            return;
        }
        
        if (rb == null)
        {
            Debug.LogError($"❌ 缺少Rigidbody2D组件！");
            return;
        }
        
        Debug.Log($"🎯 Kinematic状态检查:");
        Debug.Log($"   - IsKinematic: {rb.isKinematic} (应该是true)");
        Debug.Log($"   - 当前位置: {transform.position}");
        Debug.Log($"   - 网络位置: {networkPosition}");
        Debug.Log($"   - 位置差异: {Vector3.Distance(transform.position, networkPosition):F3}");
        Debug.Log($"   - 碰撞状态: {isInCollision}");
        
        // 性能检查
        float positionDistance = Vector3.Distance(transform.position, networkPosition);
        if (positionDistance > 0.5f)
        {
            Debug.LogWarning($"⚠️ 位置差异较大 ({positionDistance:F3})，可能存在同步延迟");
        }
        else if (positionDistance < 0.01f)
        {
            Debug.Log($"✅ 位置同步良好，差异极小 ({positionDistance:F4})");
        }
        else
        {
            Debug.Log($"✅ 位置同步正常，差异合理 ({positionDistance:F3})");
        }
        
        // 验证插值参数
        Debug.Log($"🎯 插值参数:");
        Debug.Log($"   - 位置阈值: {positionThreshold}");
        Debug.Log($"   - 旋转阈值: {rotationThreshold}");
        Debug.Log($"   - 炮塔阈值: {turretThreshold}");
        Debug.Log($"   - 同步间隔: {syncInterval}s");
        
        // 碰撞检测状态
        Debug.Log($"🎯 碰撞检测:");
        Debug.Log($"   - 碰撞检测模式: {rb.collisionDetectionMode}");
        Debug.Log($"   - 当前碰撞状态: {isInCollision}");
        Debug.Log($"   - 碰撞冷却时间: {collisionCooldown:F2}s");
        
        if (!rb.isKinematic)
        {
            Debug.LogError($"❌ 远程玩家Rigidbody应该设置为kinematic模式！当前设置可能导致物理冲突！");
        }
        else
        {
            Debug.Log($"✅ Kinematic模式正确，不会产生物理冲突");
        }
    }
    
    /// <summary>
    /// 调试方法：验证DOTween动画状态
    /// </summary>
    [ContextMenu("Debug: 验证DOTween动画状态")]
    public void DebugDOTweenAnimationStatus()
    {
        Debug.Log($"=== DOTween动画状态验证 - 玩家 {networkPlayerID} ===");
        
        if (photonView.IsMine)
        {
            Debug.Log($"❌ 本地玩家不使用DOTween动画");
            return;
        }
        
        Debug.Log($"🎯 动画设置参数:");
        Debug.Log($"   - 位置动画时长: {positionAnimDuration:F3}s, 缓动: {positionEase}");
        Debug.Log($"   - 旋转动画时长: {rotationAnimDuration:F3}s, 缓动: {rotationEase}");
        Debug.Log($"   - 炮塔动画时长: {turretAnimDuration:F3}s, 缓动: {turretEase}");
        Debug.Log($"   - 最小动画间隔: {MIN_ANIM_INTERVAL:F3}s");
        
        Debug.Log($"🎯 当前动画状态:");
        Debug.Log($"   - 位置动画中: {isPositionAnimating} (Tweener活跃: {(positionTweener != null && positionTweener.IsActive())})");
        Debug.Log($"   - 旋转动画中: {isRotationAnimating} (Tweener活跃: {(rotationTweener != null && rotationTweener.IsActive())})");
        Debug.Log($"   - 炮塔动画中: {isTurretAnimating} (Tweener活跃: {(turretTweener != null && turretTweener.IsActive())})");
        
        Debug.Log($"🎯 动画计时信息:");
        Debug.Log($"   - 上次位置动画: {Time.time - lastPositionAnimTime:F3}s前");
        Debug.Log($"   - 上次旋转动画: {Time.time - lastRotationAnimTime:F3}s前");
        Debug.Log($"   - 上次炮塔动画: {Time.time - lastTurretAnimTime:F3}s前");
        
        Debug.Log($"🎯 同步状态:");
        Debug.Log($"   - 当前位置: {transform.position}");
        Debug.Log($"   - 网络位置: {networkPosition}");
        Debug.Log($"   - 位置差异: {Vector3.Distance(transform.position, networkPosition):F3}");
        Debug.Log($"   - 碰撞状态: {isInCollision}");
        Debug.Log($"   - 碰撞稳定化: {isCollisionStabilizing}");
        Debug.Log($"   - 碰撞帧计数: {collisionFrameCount}");
        Debug.Log($"   - 碰撞冷却: {collisionCooldown:F2}s");
        
        // 检查潜在问题
        if (isPositionAnimating && (positionTweener == null || !positionTweener.IsActive()))
        {
            Debug.LogWarning($"⚠️ 位置动画状态不一致！isPositionAnimating=true 但 Tweener不活跃");
        }
        
        if (isRotationAnimating && (rotationTweener == null || !rotationTweener.IsActive()))
        {
            Debug.LogWarning($"⚠️ 旋转动画状态不一致！isRotationAnimating=true 但 Tweener不活跃");
        }
        
        if (isTurretAnimating && (turretTweener == null || !turretTweener.IsActive()))
        {
            Debug.LogWarning($"⚠️ 炮塔动画状态不一致！isTurretAnimating=true 但 Tweener不活跃");
        }
        
        // DOTween状态检查完成
        Debug.Log($"✅ DOTween动画状态检查完成");
    }
    
    /// <summary>
    /// 调试方法：强制停止所有DOTween动画
    /// </summary>
    [ContextMenu("Debug: 强制停止所有动画")]
    public void DebugForceStopAllAnimations()
    {
        Debug.Log($"[强制停止] 玩家 {networkPlayerID} 停止所有DOTween动画");
        CleanupAllAnimations();
    }
    
    #endregion
} 