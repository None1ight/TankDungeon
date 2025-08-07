/// <summary>
/// 高质量PhotonTransformView网络控制器
/// 特点：完全依赖PhotonTransformView，简洁高效
/// </summary>
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Photon.Pun;
using Cinemachine;

public class NetworkPlayerController : MonoBehaviourPun, IPunObservable
{
    public static NetworkPlayerController LocalPlayerInstance { get; private set; }

    [Header("本地玩家组件")]
    public Camera playerCamera;
    public CinemachineBrain playerBrain;
    
    [Header("PhotonTransformView配置")]
    [Tooltip("炮塔同步平滑时间")]
    [Range(0.05f, 0.2f)]
    public float turretSmoothTime = 0.1f;
    [Tooltip("最大同步速度")]
    [Range(10f, 30f)]
    public float maxSyncSpeed = 20f;
    
    [Header("碰撞处理设置")]
    [Tooltip("远程玩家的碰撞处理模式")]
    public CollisionHandlingMode collisionMode = CollisionHandlingMode.Kinematic;
    
    /// <summary>
    /// 碰撞处理模式
    /// </summary>
    public enum CollisionHandlingMode
    {
        [Tooltip("运动学模式：不受物理力影响，完全由网络同步控制")]
        Kinematic,
        [Tooltip("低摩擦模式：保留物理响应但降低摩擦和反弹")]
        LowFriction,
        [Tooltip("触发器模式：碰撞检测但无物理响应")]
        Trigger
    }
    
    // �� 优化同步参数 - 平衡流畅度和性能
    private const float TURRET_THRESHOLD = 2f;          // 炮塔角度阈值
    private const float TURRET_SYNC_INTERVAL = 0.05f;   // 炮塔同步间隔
    
    // 网络同步数据 - 仅保留炮塔和状态
    private float networkTurretRotation;
    private bool networkIsAlive;
    
    // 炮塔同步控制
    private float lastTurretSyncTime = 0f;
    private float lastSyncedTurretAngle = 0f;
    private float lastReceiveTime;
    
    // 组件引用
    private PlayerController playerController;
    private PhotonTransformView photonTransformView;
    private bool isLocalPlayer;
    public int networkPlayerID = -1;

    private void Awake()
    {
        playerController = GetComponent<PlayerController>();
        photonTransformView = GetComponent<PhotonTransformView>();
        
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
            
            // 初始化PhotonTransformView同步系统
            InitializePhotonTransformSystem();
        }
    }

    private void Update()
    {
        if (!isLocalPlayer)
        {
            // 远程玩家只需要处理炮塔同步
            HandleRemoteTurretSync();
        }
    }

    /// <summary>
    /// 初始化PhotonTransformView同步系统
    /// </summary>
    private void InitializePhotonTransformSystem()
    {
        if (photonTransformView != null)
        {
            // 🚀 启用PhotonTransformView并优化配置
            ConfigurePhotonTransformView(photonTransformView);
        }
        else
        {
            Debug.LogError($"PhotonTransformView组件未找到 - 玩家 {networkPlayerID}，请添加该组件！");
        }
        
        // 🔧 配置远程玩家的物理属性，避免碰撞震动
        ConfigureRemotePlayerPhysics();
        
        // 初始化数据
        networkTurretRotation = 0f;
        lastReceiveTime = Time.time;
    }

    /// <summary>
    /// 配置远程玩家的物理属性，解决碰撞震动问题
    /// </summary>
    private void ConfigureRemotePlayerPhysics()
    {
        var rb = GetComponent<Rigidbody2D>();
        var colliders = GetComponents<Collider2D>();
        
        switch (collisionMode)
        {
            case CollisionHandlingMode.Kinematic:
                ConfigureKinematicMode(rb, colliders);
                break;
                
            case CollisionHandlingMode.LowFriction:
                ConfigureLowFrictionMode(rb, colliders);
                break;
                
            case CollisionHandlingMode.Trigger:
                ConfigureTriggerMode(rb, colliders);
                break;
        }
    }
    
    /// <summary>
    /// 配置运动学模式：最佳防震动效果
    /// </summary>
    private void ConfigureKinematicMode(Rigidbody2D rb, Collider2D[] colliders)
    {
        if (rb != null)
        {
            rb.isKinematic = true;  // 不受物理力影响，完全由网络同步控制
        }
    }
    
    /// <summary>
    /// 配置低摩擦模式：保留物理响应但减少震动
    /// </summary>
    private void ConfigureLowFrictionMode(Rigidbody2D rb, Collider2D[] colliders)
    {
        if (rb != null)
        {
            rb.isKinematic = false;
            rb.drag = 15f;          // 高阻力，快速停止非网络运动
            rb.angularDrag = 15f;   // 高角阻力
            rb.mass = 10f;          // 增加质量，减少被推动
        }
        
        // 设置低摩擦物理材质
        foreach (var col in colliders)
        {
            if (col != null)
            {
                PhysicsMaterial2D lowFrictionMaterial = new PhysicsMaterial2D("RemotePlayerLowFriction");
                lowFrictionMaterial.friction = 0.1f;
                lowFrictionMaterial.bounciness = 0f;
                col.sharedMaterial = lowFrictionMaterial;
            }
        }
    }
    
    /// <summary>
    /// 配置触发器模式：碰撞检测但无物理响应
    /// </summary>
    private void ConfigureTriggerMode(Rigidbody2D rb, Collider2D[] colliders)
    {
        if (rb != null)
        {
            rb.isKinematic = true;
        }
        
        // 设置所有碰撞体为触发器
        foreach (var col in colliders)
        {
            if (col != null)
            {
                col.isTrigger = true;
            }
        }
    }

    /// <summary>
    /// 配置PhotonTransformView的最佳设置 - 静态方法供外部调用
    /// </summary>
    /// <param name="ptv">PhotonTransformView组件</param>
    public static void ConfigurePhotonTransformView(PhotonTransformView ptv)
    {
        if (ptv == null) return;
        
        // 🎯 基础同步设置
        ptv.enabled = true;
        ptv.m_SynchronizePosition = true;
        ptv.m_SynchronizeRotation = true;
        ptv.m_SynchronizeScale = false;
        ptv.m_UseLocal = false;
        
        // 🚀 性能优化设置（如果使用PhotonTransformViewClassic）
        var classic = ptv.GetComponent<PhotonTransformViewClassic>();
        if (classic != null)
        {
            // 位置同步优化
            classic.m_PositionModel.SynchronizeEnabled = true;
            classic.m_PositionModel.TeleportEnabled = true;
            classic.m_PositionModel.TeleportIfDistanceGreaterThan = 3f;
            
            // 旋转同步优化
            classic.m_RotationModel.SynchronizeEnabled = true;
            
            // 禁用缩放同步
            classic.m_ScaleModel.SynchronizeEnabled = false;
            
        }
    }

    /// <summary>
    /// 编辑器辅助方法：为当前对象配置PhotonTransformView
    /// </summary>
    [ContextMenu("配置PhotonTransformView最佳设置")]
    public void ConfigureMyPhotonTransformView()
    {
        var ptv = GetComponent<PhotonTransformView>();
        if (ptv != null)
        {
            ConfigurePhotonTransformView(ptv);
        }
        else
        {
            Debug.LogError("未找到PhotonTransformView组件，请先添加该组件");
        }
    }

    /// <summary>
    /// 远程玩家炮塔同步处理 - 简化版本
    /// </summary>
    private void HandleRemoteTurretSync()
    {
        // 🎯 处理炮塔同步（PhotonTransformView处理位置旋转）
        if (playerController.turret != null && Time.time - lastReceiveTime < 0.5f)
        {
            float currentTurretAngle = playerController.turret.rotation.eulerAngles.z;
            float angleDiff = Mathf.DeltaAngle(currentTurretAngle, networkTurretRotation);
            
            // 🚀 自适应插值速度：角度差越大，插值越快
            float adaptiveSpeed = Mathf.Lerp(8f, 18f, Mathf.Abs(angleDiff) / 180f);
            
            // 🎯 平滑插值到目标角度
            float targetAngle = Mathf.LerpAngle(currentTurretAngle, networkTurretRotation, 
                Time.deltaTime * adaptiveSpeed);
            playerController.turret.rotation = Quaternion.Euler(0, 0, targetAngle);
        }
    }

    /// <summary>
    /// IPunObservable实现 - 简化版本，只同步炮塔和状态
    /// </summary>
    public void OnPhotonSerializeView(PhotonStream stream, PhotonMessageInfo info)
    {
        if (stream.IsWriting)
        {
            // 本地玩家发送数据 - 仅发送炮塔和状态（位置由PhotonTransformView处理）
            stream.SendNext(GetCurrentTurretAngle());
            stream.SendNext(playerController.isAlive);
        }
        else
        {
            // 远程玩家接收数据
            float turretRotation = (float)stream.ReceiveNext();
            bool isAlive = (bool)stream.ReceiveNext();
            
            UpdateNetworkData(turretRotation, isAlive);
        }
    }

    /// <summary>
    /// 更新网络数据 - 简化版本
    /// </summary>
    private void UpdateNetworkData(float turretRotation, bool isAlive)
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
    /// 获取当前炮塔角度
    /// </summary>
    private float GetCurrentTurretAngle()
    {
        return playerController.turret != null ? playerController.turret.rotation.eulerAngles.z : 0f;
    }

    /// <summary>
    /// 获取网络状态信息
    /// </summary>
    public string GetNetworkStatus()
    {
        if (isLocalPlayer)
        {
            return $"本地玩家 {networkPlayerID} - PhotonTransformView模式";
        }
        else
        {
            return $"远程玩家 {networkPlayerID} - PhotonTransformView模式";
        }
    }
    
    /// <summary>
    /// 调试方法：显示优化后的同步状态
    /// </summary>
    [ContextMenu("显示同步状态")]
    public void ShowSyncStatus()
    {
        Debug.Log("=== 简化网络同步状态 ===");
        Debug.Log($"玩家: {networkPlayerID} ({(isLocalPlayer ? "本地" : "远程")})");
        Debug.Log($"同步模式: PhotonTransformView (简化版)");
        Debug.Log($"网络设置: SendRate={PhotonNetwork.SendRate}Hz, SerializationRate={PhotonNetwork.SerializationRate}Hz");
        Debug.Log($"PhotonTransformView状态: {photonTransformView?.enabled}");
        
        if (!isLocalPlayer)
        {
            float timeSinceLastData = Time.time - lastReceiveTime;
            Debug.Log($"最后接收数据: {timeSinceLastData:F2}秒前");
            Debug.Log($"炮塔目标角度: {networkTurretRotation:F1}°");
        }
        
        Debug.Log("=== 简化优化完成 ===");
    }

    /// <summary>
    /// 调试位置同步状态
    /// </summary>
    [ContextMenu("调试位置同步状态")]
    public void DebugPositionSync()
    {
        Debug.Log("=== 位置同步调试信息 ===");
        Debug.Log($"当前位置: {transform.position}");
        Debug.Log($"网络延迟: {PhotonNetwork.GetPing()}ms");
        Debug.Log($"最后接收时间: {Time.time - lastReceiveTime}秒前");
        Debug.Log($"PhotonTransformView启用: {photonTransformView?.enabled}");
        Debug.Log("位置同步完全由PhotonTransformView处理，无自定义预测");
    }

    /// <summary>
    /// 调试碰撞配置状态
    /// </summary>
    [ContextMenu("调试碰撞配置")]
    public void DebugCollisionConfig()
    {
        Debug.Log("=== 碰撞配置调试信息 ===");
        Debug.Log($"玩家: {networkPlayerID} ({(isLocalPlayer ? "本地" : "远程")})");
        Debug.Log($"碰撞模式: {collisionMode}");
        
        var rb = GetComponent<Rigidbody2D>();
        if (rb != null)
        {
            Debug.Log($"Rigidbody2D状态:");
            Debug.Log($"  isKinematic: {rb.isKinematic}");
            Debug.Log($"  mass: {rb.mass}");
            Debug.Log($"  drag: {rb.drag}");
            Debug.Log($"  angularDrag: {rb.angularDrag}");
        }
        
        var colliders = GetComponents<Collider2D>();
        Debug.Log($"碰撞体数量: {colliders.Length}");
        for (int i = 0; i < colliders.Length; i++)
        {
            var col = colliders[i];
            if (col != null)
            {
                Debug.Log($"  Collider {i}: isTrigger={col.isTrigger}, material={col.sharedMaterial?.name ?? "null"}");
            }
        }
        
        Debug.Log("=== 碰撞调试完成 ===");
    }

    /// <summary>
    /// 运行时切换碰撞模式（用于测试）
    /// </summary>
    /// <param name="newMode">新的碰撞模式</param>
    public void SwitchCollisionMode(CollisionHandlingMode newMode)
    {
        if (!isLocalPlayer)
        {
            collisionMode = newMode;
            ConfigureRemotePlayerPhysics();
        }
    }

    /// <summary>
    /// 快捷方法：切换到运动学模式
    /// </summary>
    [ContextMenu("切换到运动学模式")]
    public void SwitchToKinematic()
    {
        SwitchCollisionMode(CollisionHandlingMode.Kinematic);
    }

    /// <summary>
    /// 快捷方法：切换到低摩擦模式
    /// </summary>
    [ContextMenu("切换到低摩擦模式")]
    public void SwitchToLowFriction()
    {
        SwitchCollisionMode(CollisionHandlingMode.LowFriction);
    }

    /// <summary>
    /// 快捷方法：切换到触发器模式
    /// </summary>
    [ContextMenu("切换到触发器模式")]
    public void SwitchToTrigger()
    {
        SwitchCollisionMode(CollisionHandlingMode.Trigger);
    }
} 