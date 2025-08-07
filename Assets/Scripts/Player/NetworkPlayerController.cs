/// <summary>
/// 高质量补间动画网络控制器
/// 特点：以网络数据为准，补间动画保证流畅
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
    public Camera playerCamera;
    public CinemachineBrain playerBrain;
    
    [Header("🔄 同步模式设置")]
    [Tooltip("true: 使用PhotonTransformView同步, false: 使用自定义DOTween补间同步")]
    public bool usePhotonTransformView = false;
    
    [Header("📈 PhotonTransformView增强设置")]
    [Tooltip("true: 使用增强的平滑插值替代原生线性插值")]
    public bool useEnhancedPhotoTransform = true;
    [Tooltip("平滑插值时间")]
    [Range(0.01f, 0.2f)]
    public float smoothTime = 0.05f;
    [Tooltip("最大插值速度")]
    [Range(5f, 50f)]
    public float maxSpeed = 20f;
    
    // 🚀 高性能同步参数 - 代码常量，不显示在Inspector
    private const float SYNC_INTERVAL = 0.002f;          // 40Hz同步频率
    private const float POSITION_THRESHOLD = 0.001f;     // 3mm位置阈值
    private const float ROTATION_THRESHOLD = 0.05f;      // 0.15度旋转阈值
    private const float TURRET_THRESHOLD = 0.1f;         // 0.2度炮塔阈值
    
    // 补间动画参数
    private const float TWEEN_DURATION_BASE = 0.04f;     // 基础补间时长
    private const float TWEEN_DURATION_MAX = 0.15f;      // 最大补间时长
    private const float INSTANT_TELEPORT_DISTANCE = 3f;  // 瞬移距离阈值
    private const float SMOOTH_FACTOR = 0.8f;            // 平滑因子
    
    // 网络同步数据
    private Vector3 networkPosition;
    private Quaternion networkRotation;
    private float networkTurretRotation;
    private bool networkIsAlive;
    private Vector2 networkVelocity;
    
    // 同步控制
    private float lastSyncTime = 0f;
    private Vector3 lastNetworkPosition;
    private Quaternion lastNetworkRotation;
    
    // 🎨 DOTween补间动画系统
    private Tweener positionTweener;
    private Tweener rotationTweener;
    private Tweener turretTweener;
    private bool isAnimatingPosition = false;
    private bool isAnimatingRotation = false;
    private bool isAnimatingTurret = false;
    private float lastReceiveTime;
    
    // 📈 增强PhotonTransformView插值变量
    private Vector3 positionVelocity;
    private float rotationVelocity;
    
    // 组件引用
    private PlayerController playerController;
    private Rigidbody2D rb;
    private PhotonTransformView photonTransformView;  // PhotonTransformView组件引用
    private bool isLocalPlayer;
    public int networkPlayerID = -1;

    private void Awake()
    {
        playerController = GetComponent<PlayerController>();
        rb = GetComponent<Rigidbody2D>();
        photonTransformView = GetComponent<PhotonTransformView>();
        
        // 初始化DOTween 
        if (!usePhotonTransformView)
        {
            DOTween.Init(false, true, LogBehaviour.ErrorsOnly);
        }
        
        if (photonView.IsMine)
        {
            isLocalPlayer = true;
            LocalPlayerInstance = this;
            networkPlayerID = playerController.playerID;
            
            // 本地玩家组件激活
            if (playerCamera != null) playerCamera.gameObject.SetActive(true);
            if (playerBrain != null) playerBrain.enabled = true;
        }
        else
        {
            isLocalPlayer = false;
            networkPlayerID = playerController.playerID;
            
            // 远程玩家组件禁用
            if (playerCamera != null) playerCamera.gameObject.SetActive(false);
            if (playerBrain != null) playerBrain.enabled = false;
            
            // 🔄 根据模式初始化对应的同步系统
            InitializeSyncSystem();
        }
    }

    private void Update()
    {
        if (isLocalPlayer)
        {
            HandleLocalPlayerSync();
        }
        else
        {
            // 🔄 根据模式选择远程玩家处理方式
            if (usePhotonTransformView)
            {
                HandleRemotePlayerPhotonSync();
            }
            else
            {
                HandleRemotePlayerTween();
            }
        }
    }

    /// <summary>
    /// 🔄 根据模式初始化对应的同步系统
    /// </summary>
    private void InitializeSyncSystem()
    {
        if (usePhotonTransformView)
        {
            InitializePhotonTransformSystem();
        }
        else
        {
            InitializeTweenSystem();
        }
    }

    /// <summary>
    /// 本地玩家高频同步处理
    /// </summary>
    private void HandleLocalPlayerSync()
    {
        // 🔄 只有在自定义模式下才发送RPC，PhotonTransformView模式由IPunObservable处理
        if (!usePhotonTransformView && Time.time - lastSyncTime >= SYNC_INTERVAL)
        {
            SendOptimizedNetworkUpdate();
            lastSyncTime = Time.time;
        }
    }

    /// <summary>
    /// PhotonTransformView模式下的远程玩家处理
    /// </summary>
    private void HandleRemotePlayerPhotonSync()
    {
        // 🎯 根据是否启用增强模式选择处理方式
        if (useEnhancedPhotoTransform)
        {
            HandleEnhancedPhotonTransformSync();
        }
        
        // 🎯 处理炮塔同步（两种模式都需要）
        if (playerController.turret != null && Time.time - lastReceiveTime < 0.5f)
        {
            // 炮塔使用平滑插值
            float currentTurretAngle = playerController.turret.rotation.eulerAngles.z;
            float targetAngle = Mathf.SmoothDampAngle(currentTurretAngle, networkTurretRotation, 
                ref rotationVelocity, smoothTime, playerController.turretRotationSpeed2);
            playerController.turret.rotation = Quaternion.Euler(0, 0, targetAngle);
        }
    }

    /// <summary>
    /// 增强的PhotonTransform同步处理
    /// </summary>
    private void HandleEnhancedPhotonTransformSync()
    {
        if (photonTransformView == null) return;
        
        // 🚀 替代PhotonTransformView的原生插值，使用更流畅的SmoothDamp
        // 禁用PhotonTransformView的自动更新，我们手动控制
        
        // 获取PhotonTransformView的目标位置和旋转
        Vector3 targetPosition = GetPhotonTransformTargetPosition();
        Quaternion targetRotation = GetPhotonTransformTargetRotation();
        
        // 使用SmoothDamp进行平滑插值
        if (Vector3.Distance(transform.position, targetPosition) > 0.01f)
        {
            // 距离过远直接瞬移
            if (Vector3.Distance(transform.position, targetPosition) > 5f)
            {
                transform.position = targetPosition;
                positionVelocity = Vector3.zero;
            }
            else
            {
                // 平滑插值到目标位置
                transform.position = Vector3.SmoothDamp(transform.position, targetPosition, 
                    ref positionVelocity, smoothTime, maxSpeed);
            }
        }
        
        // 旋转平滑插值
        if (Quaternion.Angle(transform.rotation, targetRotation) > 0.5f)
        {
            float currentAngle = transform.rotation.eulerAngles.z;
            float targetAngle = targetRotation.eulerAngles.z;
            float smoothAngle = Mathf.SmoothDampAngle(currentAngle, targetAngle, 
                ref rotationVelocity, smoothTime, maxSpeed * 5f);
            transform.rotation = Quaternion.Euler(0, 0, smoothAngle);
        }
    }

    /// <summary>
    /// 获取PhotonTransformView的目标位置
    /// </summary>
    private Vector3 GetPhotonTransformTargetPosition()
    {
        // 通过反射获取PhotonTransformView的m_NetworkPosition
        if (photonTransformView != null)
        {
            var field = typeof(PhotonTransformView).GetField("m_NetworkPosition", 
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            if (field != null)
            {
                return (Vector3)field.GetValue(photonTransformView);
            }
        }
        return networkPosition; // 备用方案
    }

    /// <summary>
    /// 获取PhotonTransformView的目标旋转
    /// </summary>
    private Quaternion GetPhotonTransformTargetRotation()
    {
        // 通过反射获取PhotonTransformView的m_NetworkRotation
        if (photonTransformView != null)
        {
            var field = typeof(PhotonTransformView).GetField("m_NetworkRotation", 
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            if (field != null)
            {
                return (Quaternion)field.GetValue(photonTransformView);
            }
        }
        return networkRotation; // 备用方案
    }

    /// <summary>
    /// 自定义DOTween模式下的远程玩家处理
    /// </summary>
    private void HandleRemotePlayerTween()
    {
        // 🎨 补间动画系统完全接管，这里只做状态监控
        // 所有动画都由接收网络数据时触发的DOTween完成
        
        // 可选：添加超时检测，防止网络断开时玩家卡住
        if (Time.time - lastReceiveTime > 1f)
        {
            // 网络超时，可以添加一些处理逻辑
        }
    }

    /// <summary>
    /// 初始化PhotonTransformView同步系统
    /// </summary>
    private void InitializePhotonTransformSystem()
    {
        if (photonTransformView != null)
        {
            // 🚀 优化PhotonTransformView配置
            photonTransformView.m_SynchronizePosition = true;
            photonTransformView.m_SynchronizeRotation = true;
            photonTransformView.m_SynchronizeScale = false;
            photonTransformView.m_UseLocal = false; // 使用世界坐标，更准确
            
            // 📈 如果启用增强模式，禁用PhotonTransformView的自动更新
            if (useEnhancedPhotoTransform)
            {
                photonTransformView.enabled = false; // 禁用原生更新，我们手动控制
                Debug.Log($"PhotonTransformView增强模式已启用 - 玩家 {networkPlayerID}");
            }
            else
            {
                Debug.Log($"PhotonTransformView原生模式已启用 - 玩家 {networkPlayerID}");
            }
            
            // 🔧 诊断PhotonNetwork设置
            DiagnosePhotonNetworkSettings();
        }
        else
        {
            Debug.LogWarning($"PhotonTransformView组件未找到 - 玩家 {networkPlayerID}");
        }
        
        // 初始化炮塔数据
        networkTurretRotation = 0f;
        lastReceiveTime = Time.time;
        
        // 🎯 优化PhotonNetwork参数以提升PhotonTransformView效果
        OptimizePhotonNetworkForTransformView();
    }

    /// <summary>
    /// 为PhotonTransformView优化PhotonNetwork参数
    /// </summary>
    private void OptimizePhotonNetworkForTransformView()
    {
        // 🚀 提高PhotonNetwork的发送频率，改善PhotonTransformView效果
        if (PhotonNetwork.SendRate < 30)
        {
            PhotonNetwork.SendRate = 30; // 30Hz发送频率
            Debug.Log($"PhotonNetwork.SendRate 已优化为: {PhotonNetwork.SendRate}Hz");
        }
        
        if (PhotonNetwork.SerializationRate < 20)
        {
            PhotonNetwork.SerializationRate = 20; // 20Hz序列化频率
            Debug.Log($"PhotonNetwork.SerializationRate 已优化为: {PhotonNetwork.SerializationRate}Hz");
        }
    }

    /// <summary>
    /// 诊断PhotonNetwork设置
    /// </summary>
    private void DiagnosePhotonNetworkSettings()
    {
        Debug.Log("=== PhotonTransformView 诊断信息 ===");
        Debug.Log($"PhotonNetwork.SendRate: {PhotonNetwork.SendRate}Hz (建议: ≥30Hz)");
        Debug.Log($"PhotonNetwork.SerializationRate: {PhotonNetwork.SerializationRate}Hz (建议: ≥20Hz)");
        Debug.Log($"网络延迟: {PhotonNetwork.GetPing()}ms");
        Debug.Log($"帧率: {(int)(1f/Time.deltaTime)}FPS");
        
        // 检查可能的问题
        if (PhotonNetwork.SendRate < 20)
        {
            Debug.LogWarning("⚠️ PhotonNetwork.SendRate过低，可能导致同步卡顿");
        }
        
        if (PhotonNetwork.SerializationRate < 15)
        {
            Debug.LogWarning("⚠️ PhotonNetwork.SerializationRate过低，可能导致插值不够流畅");
        }
        
        if (PhotonNetwork.GetPing() > 100)
        {
            Debug.LogWarning("⚠️ 网络延迟较高，可能影响同步效果");
        }
    }

    /// <summary>
    /// 初始化自定义DOTween补间动画系统
    /// </summary>
    private void InitializeTweenSystem()
    {
        networkPosition = transform.position;
        networkRotation = transform.rotation;
        networkTurretRotation = 0f;
        lastReceiveTime = Time.time;
        
        // 确保所有动画状态为false
        isAnimatingPosition = false;
        isAnimatingRotation = false;
        isAnimatingTurret = false;
        
        Debug.Log($"DOTween补间模式已启用 - 玩家 {networkPlayerID}");
    }

    /// <summary>
    /// 优化的网络更新 - 极小阈值，高响应
    /// </summary>
    private void SendOptimizedNetworkUpdate()
    {
        // 使用极小阈值检查变化
        bool positionChanged = Vector3.Distance(transform.position, lastNetworkPosition) > POSITION_THRESHOLD;
        bool rotationChanged = Quaternion.Angle(transform.rotation, lastNetworkRotation) > ROTATION_THRESHOLD;
        bool turretChanged = GetTurretAngleChange() > TURRET_THRESHOLD;
        bool statusChanged = playerController.isAlive != networkIsAlive;
        
        // 移动检查 - 让移动更敏感
        bool isMoving = rb != null && rb.velocity.magnitude > 0.05f;
        
        // 宽松的同步条件
        if (positionChanged || rotationChanged || turretChanged || statusChanged || isMoving)
        {
            // 发送网络更新
            photonView.RPC("SyncPlayerState", RpcTarget.Others, 
                transform.position, 
                transform.rotation.eulerAngles.z,
                GetCurrentTurretAngle(),
                playerController.isAlive,
                rb != null ? rb.velocity : Vector2.zero);
            
            // 更新缓存
            lastNetworkPosition = transform.position;
            lastNetworkRotation = transform.rotation;
            networkIsAlive = playerController.isAlive;
        }
    }

    /// <summary>
    /// 接收远程玩家状态同步 - 双模式处理
    /// </summary>
    [PunRPC]
    private void SyncPlayerState(Vector3 position, float rotation, float turretRotation, bool isAlive, Vector2 velocity)
    {
        if (!isLocalPlayer)
        {
            // 🔄 根据模式处理同步数据
            if (usePhotonTransformView)
            {
                // PhotonTransformView模式：只处理炮塔和状态，位置旋转由PhotonTransformView处理
                networkTurretRotation = turretRotation;
                networkIsAlive = isAlive;
                lastReceiveTime = Time.time;
            }
            else
            {
                // 自定义模式：处理所有数据并启动补间动画
                networkPosition = position;
                networkRotation = Quaternion.Euler(0, 0, rotation);
                networkTurretRotation = turretRotation;
                networkIsAlive = isAlive;
                networkVelocity = velocity;
                lastReceiveTime = Time.time;
                
                // 🎨 启动高质量补间动画
                StartSmoothTweenAnimations();
            }
            
            // 🎯 两种模式都需要处理状态变化
            if (playerController.isAlive != isAlive)
            {
                playerController.isAlive = isAlive;
                if (!isAlive)
                {
                    playerController.Die();
                    if (!usePhotonTransformView)
                    {
                        // 只有DOTween模式需要停止动画
                        StopAllTweens();
                    }
                }
            }
        }
    }

    /// <summary>
    /// 启动流畅的补间动画
    /// </summary>
    private void StartSmoothTweenAnimations()
    {
        // 🎨 位置补间动画
        AnimatePosition();
        
        // 🎨 旋转补间动画
        AnimateRotation();
        
        // 🎨 炮塔补间动画
        AnimateTurret();
    }

    /// <summary>
    /// 位置补间动画 - 智能计算动画时长
    /// </summary>
    private void AnimatePosition()
    {
        float distance = Vector3.Distance(transform.position, networkPosition);
        
        // 距离过远直接瞬移
        if (distance > INSTANT_TELEPORT_DISTANCE)
        {
            StopPositionTween();
            transform.position = networkPosition;
            return;
        }
        
        // 距离很小则跳过动画
        if (distance < 0.01f)
        {
            return;
        }
        
        // 🎨 计算智能动画时长
        float tweenDuration = CalculateSmartDuration(distance, networkVelocity.magnitude);
        
        // 停止之前的位置动画
        StopPositionTween();
        
        // 启动新的位置动画
        positionTweener = transform.DOMove(networkPosition, tweenDuration)
            .SetEase(Ease.OutQuad)
            .OnStart(() => isAnimatingPosition = true)
            .OnComplete(() => isAnimatingPosition = false)
            .OnKill(() => isAnimatingPosition = false);
    }

    /// <summary>
    /// 旋转补间动画
    /// </summary>
    private void AnimateRotation()
    {
        float angle = Quaternion.Angle(transform.rotation, networkRotation);
        
        // 角度很小则跳过动画
        if (angle < 0.5f) return;
        
        // 计算动画时长
        float tweenDuration = Mathf.Clamp(angle / 180f * TWEEN_DURATION_MAX, TWEEN_DURATION_BASE, TWEEN_DURATION_MAX);
        
        // 停止之前的旋转动画
        StopRotationTween();
        
        // 启动新的旋转动画
        rotationTweener = transform.DORotateQuaternion(networkRotation, tweenDuration)
            .SetEase(Ease.OutSine)
            .OnStart(() => isAnimatingRotation = true)
            .OnComplete(() => isAnimatingRotation = false)
            .OnKill(() => isAnimatingRotation = false);
    }

    /// <summary>
    /// 炮塔补间动画
    /// </summary>
    private void AnimateTurret()
    {
        if (playerController.turret == null) return;
        
        float currentAngle = playerController.turret.rotation.eulerAngles.z;
        float targetAngle = networkTurretRotation;
        float angleDiff = Mathf.Abs(Mathf.DeltaAngle(currentAngle, targetAngle));
        
        // 角度很小则跳过动画
        if (angleDiff < 1f) return;
        
        // 计算动画时长
        float tweenDuration = Mathf.Clamp(angleDiff / 180f * TWEEN_DURATION_MAX, TWEEN_DURATION_BASE * 0.8f, TWEEN_DURATION_MAX * 0.8f);
        
        // 停止之前的炮塔动画
        StopTurretTween();
        
        // 启动新的炮塔动画
        Quaternion targetRotation = Quaternion.Euler(0, 0, targetAngle);
        turretTweener = playerController.turret.DORotateQuaternion(targetRotation, tweenDuration)
            .SetEase(Ease.OutCubic)
            .OnStart(() => isAnimatingTurret = true)
            .OnComplete(() => isAnimatingTurret = false)
            .OnKill(() => isAnimatingTurret = false);
    }

    /// <summary>
    /// 智能计算补间动画时长
    /// </summary>
    private float CalculateSmartDuration(float distance, float velocity)
    {
        // 基于距离和速度计算最优动画时长
        float baseDuration = TWEEN_DURATION_BASE;
        
        // 距离因子
        float distanceFactor = Mathf.Clamp(distance / 2f, 0.5f, 2f);
        
        // 速度因子 - 高速移动时使用更快的动画
        float velocityFactor = velocity > 3f ? 0.7f : 1f;
        
        float finalDuration = baseDuration * distanceFactor * velocityFactor;
        return Mathf.Clamp(finalDuration, TWEEN_DURATION_BASE, TWEEN_DURATION_MAX);
    }

    /// <summary>
    /// 停止位置动画
    /// </summary>
    private void StopPositionTween()
    {
        if (positionTweener != null && positionTweener.IsActive())
        {
            positionTweener.Kill();
        }
        isAnimatingPosition = false;
    }

    /// <summary>
    /// 停止旋转动画
    /// </summary>
    private void StopRotationTween()
    {
        if (rotationTweener != null && rotationTweener.IsActive())
        {
            rotationTweener.Kill();
        }
        isAnimatingRotation = false;
    }

    /// <summary>
    /// 停止炮塔动画
    /// </summary>
    private void StopTurretTween()
    {
        if (turretTweener != null && turretTweener.IsActive())
        {
            turretTweener.Kill();
        }
        isAnimatingTurret = false;
    }

    /// <summary>
    /// 停止所有补间动画
    /// </summary>
    private void StopAllTweens()
    {
        StopPositionTween();
        StopRotationTween();
        StopTurretTween();
    }

    /// <summary>
    /// 获取当前炮塔角度
    /// </summary>
    private float GetCurrentTurretAngle()
    {
        return playerController.turret != null ? playerController.turret.rotation.eulerAngles.z : 0f;
    }

    /// <summary>
    /// 获取炮塔角度变化
    /// </summary>
    private float GetTurretAngleChange()
    {
        float currentAngle = GetCurrentTurretAngle();
        return Mathf.Abs(Mathf.DeltaAngle(currentAngle, networkTurretRotation));
    }

    /// <summary>
    /// IPunObservable实现 - 双模式同步方案
    /// </summary>
    public void OnPhotonSerializeView(PhotonStream stream, PhotonMessageInfo info)
    {
        if (stream.IsWriting)
        {
            // 🔄 本地玩家发送数据（两种模式都需要）
            if (usePhotonTransformView)
            {
                // PhotonTransformView模式：只发送炮塔和状态，位置旋转由PhotonTransformView处理
                stream.SendNext(GetCurrentTurretAngle());
                stream.SendNext(playerController.isAlive);
            }
            else
            {
                // 自定义模式：发送完整数据
                stream.SendNext(transform.position);
                stream.SendNext(transform.rotation.eulerAngles.z);
                stream.SendNext(GetCurrentTurretAngle());
                stream.SendNext(playerController.isAlive);
                stream.SendNext(rb != null ? rb.velocity : Vector2.zero);
            }
        }
        else
        {
            // 🔄 远程玩家接收数据（根据模式处理）
            if (usePhotonTransformView)
            {
                // PhotonTransformView模式：只接收炮塔和状态
                float turretRotation = (float)stream.ReceiveNext();
                bool isAlive = (bool)stream.ReceiveNext();
                
                UpdatePhotonTransformFromNetwork(turretRotation, isAlive);
            }
            else
            {
                // 自定义模式：接收完整数据并启动补间动画
                Vector3 newPosition = (Vector3)stream.ReceiveNext();
                float rotation = (float)stream.ReceiveNext();
                float turretRotation = (float)stream.ReceiveNext();
                bool isAlive = (bool)stream.ReceiveNext();
                Vector2 velocity = (Vector2)stream.ReceiveNext();
                
                UpdateTweenFromNetwork(newPosition, rotation, turretRotation, isAlive, velocity);
            }
        }
    }

    /// <summary>
    /// PhotonTransformView模式下的网络数据更新
    /// </summary>
    private void UpdatePhotonTransformFromNetwork(float turretRotation, bool isAlive)
    {
        if (isLocalPlayer) return;
        
        // 更新炮塔和状态数据
        networkTurretRotation = turretRotation;
        networkIsAlive = isAlive;
        lastReceiveTime = Time.time;
        
        // 状态处理
        if (playerController.isAlive != isAlive)
        {
            playerController.isAlive = isAlive;
            if (!isAlive)
            {
                playerController.Die();
            }
        }
    }

    /// <summary>
    /// 自定义DOTween模式下的网络数据更新
    /// </summary>
    private void UpdateTweenFromNetwork(Vector3 position, float rotation, float turretRotation, bool isAlive, Vector2 velocity)
    {
        if (isLocalPlayer) return;
        
        // 更新网络目标
        networkPosition = position;
        networkRotation = Quaternion.Euler(0, 0, rotation);
        networkTurretRotation = turretRotation;
        networkIsAlive = isAlive;
        networkVelocity = velocity;
        lastReceiveTime = Time.time;
        
        // 🎨 启动补间动画
        StartSmoothTweenAnimations();
        
        // 状态处理
        if (playerController.isAlive != isAlive)
        {
            playerController.isAlive = isAlive;
            if (!isAlive)
            {
                playerController.Die();
                StopAllTweens();
            }
        }
    }

    // 清理DOTween动画
    private void OnDestroy()
    {
        StopAllTweens();
        DOTween.Kill(transform);
    }

    /// <summary>
    /// 获取网络状态信息
    /// </summary>
    public string GetNetworkStatus()
    {
        string modeText;
        if (usePhotonTransformView)
        {
            modeText = useEnhancedPhotoTransform ? "PhotonTransformView增强" : "PhotonTransformView原生";
        }
        else
        {
            modeText = "DOTween补间";
        }
        
        if (isLocalPlayer)
        {
            return $"本地玩家 {networkPlayerID} - {modeText}模式";
        }
        else
        {
            return $"远程玩家 {networkPlayerID} - {modeText}模式";
        }
    }
} 