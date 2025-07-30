using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Photon.Pun;
using Cinemachine; // 引入Cinemachine

public class NetworkPlayerController : MonoBehaviourPun, IPunObservable
{
    // 创建一个静态变量来持有本地玩家的实例
    public static NetworkPlayerController LocalPlayerInstance { get; private set; }

    [Header("本地玩家组件")]
    public Camera playerCamera; // 在Inspector中拖入玩家预制体下的摄像头
    public CinemachineBrain playerBrain; // 在Inspector中拖入玩家预制体下的CinemachineBrain

    [Header("网络优化设置")]
    [SerializeField] private float syncInterval = 0.1f; // 同步间隔，减少到0.1秒
    [SerializeField] private float positionThreshold = 0.1f; // 位置同步阈值（降低到0.1）
    [SerializeField] private float rotationThreshold = 2f; // 旋转同步阈值（降低到2度）
    [SerializeField] private float turretThreshold = 3f; // 炮塔旋转阈值（新增）
    [SerializeField] private float interpolationSpeed = 15f; // 插值速度（提高）
    
    [Header("预测设置")]
    [SerializeField] private bool enableClientPrediction = true;
    [SerializeField] private float predictionTime = 0.1f;
    
    // 网络同步数据
    private Vector3 networkPosition;
    private Quaternion networkRotation;
    private float networkTurretRotation;
    private bool networkIsAlive = true;
    
    // 预测和补偿
    private Vector3 predictedPosition;
    private Quaternion predictedRotation;
    private float lastSyncTime;
    private Vector3 lastNetworkPosition;
    private Quaternion lastNetworkRotation;
    
    // 输入缓冲
    private Queue<InputData> inputBuffer = new Queue<InputData>();
    private int inputSequence = 0;
    
    // 组件引用
    private PlayerController playerController;
    private Rigidbody2D rb;
    
    [System.Serializable]
    private struct InputData
    {
        public int sequence;
        public Vector2 moveInput;
        public Vector2 aimDirection;
        public bool shouldFire;
        public float timestamp;
    }
    
    private void Awake()
    {
        playerController = GetComponent<PlayerController>();
        rb = GetComponent<Rigidbody2D>();
        
        if (photonView == null)
        {
            Debug.LogError("NetworkPlayerController: PhotonView组件未找到！");
            return;
        }
        
        isLocalPlayer = photonView.IsMine;
        
        if (photonView.Owner != null)
        {
            networkPlayerID = photonView.Owner.ActorNumber;
        }
        else if (isLocalPlayer && PhotonNetwork.LocalPlayer != null)
        {
            networkPlayerID = PhotonNetwork.LocalPlayer.ActorNumber;
        }
        
        if (isLocalPlayer)
        {
            SetupLocalPlayer();
        }
        else
        {
            SetupRemotePlayer();
        }

        // 关键：当这个脚本实例属于本地玩家时，设置静态引用
        if (photonView.IsMine)
        {
            LocalPlayerInstance = this;
            if (playerCamera != null) playerCamera.gameObject.SetActive(true);
            if (playerBrain != null) playerBrain.enabled = true;
        }
        else
        {
            // 如果不是本地玩家，禁用摄像头和Brain，避免冲突
            if (playerCamera != null) playerCamera.gameObject.SetActive(false);
            if (playerBrain != null) playerBrain.enabled = false;
        }
    }
    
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
        if (isLocalPlayer)
        {
            HandleLocalInput();
        }
        else
        {
            ApplyNetworkInterpolation();
        }
    }
    
    private void HandleLocalInput()
    {
        // 获取输入
        Vector2 moveInput = playerController.GetMoveInput();
        Vector2 aimDirection = playerController.GetAimDirection();
        bool shouldFire = Input.GetMouseButtonDown(0) || Input.GetKeyDown(KeyCode.Space);
        
        // 客户端预测
        if (enableClientPrediction)
        {
            ApplyClientPrediction(moveInput, aimDirection);
        }
        
        // 缓冲输入数据
        InputData inputData = new InputData
        {
            sequence = inputSequence++,
            moveInput = moveInput,
            aimDirection = aimDirection,
            shouldFire = shouldFire,
            timestamp = Time.time
        };
        
        inputBuffer.Enqueue(inputData);
        
        // 限制缓冲区大小
        if (inputBuffer.Count > 10)
        {
            inputBuffer.Dequeue();
        }
        
        // 定期同步（减少频率）
        if (Time.time - lastSyncTime >= syncInterval)
        {
            SendNetworkUpdate();
            lastSyncTime = Time.time;
        }
    }
    
    private void ApplyClientPrediction(Vector2 moveInput, Vector2 aimDirection)
    {
        // 预测移动
        if (moveInput.magnitude > 0.1f)
        {
            Vector2 velocity = moveInput.normalized * playerController.moveSpeed * playerController.upgrades.speedMultiplier;
            predictedPosition = transform.position + (Vector3)(velocity * predictionTime);
            
            // 预测旋转
            float angle = Mathf.Atan2(moveInput.y, moveInput.x) * Mathf.Rad2Deg;
            predictedRotation = Quaternion.Euler(0, 0, angle);
        }
        
        // 预测炮塔旋转
        if (aimDirection.magnitude > 0.1f && playerController.turret != null)
        {
            float angle = Mathf.Atan2(aimDirection.y, aimDirection.x) * Mathf.Rad2Deg;
            networkTurretRotation = angle;
        }
    }
    
    private void SendNetworkUpdate()
    {
        // ✅ 优化：更严格的变化检查
        bool positionChanged = Vector3.Distance(transform.position, lastNetworkPosition) > positionThreshold;
        bool rotationChanged = Quaternion.Angle(transform.rotation, lastNetworkRotation) > rotationThreshold;
        bool turretChanged = Mathf.Abs(Mathf.DeltaAngle(networkTurretRotation, GetCurrentTurretAngle())) > turretThreshold;
        bool statusChanged = playerController.isAlive != networkIsAlive;
        
        // 只有在有意义的变化时才发送
        if (positionChanged || rotationChanged || turretChanged || statusChanged)
        {
            // ✅ 压缩数据：只发送变化的数据
            byte changeFlags = 0;
            if (positionChanged) changeFlags |= 1;
            if (rotationChanged) changeFlags |= 2;
            if (turretChanged) changeFlags |= 4;
            if (statusChanged) changeFlags |= 8;
            
            photonView.RPC("SyncPlayerStateOptimized", RpcTarget.Others, 
                changeFlags,
                transform.position, 
                transform.rotation.eulerAngles.z,
                GetCurrentTurretAngle(),
                playerController.isAlive);
            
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
        // 平滑插值到网络位置
        if (Vector3.Distance(transform.position, networkPosition) > 0.1f)
        {
            transform.position = Vector3.Lerp(transform.position, networkPosition, Time.deltaTime * interpolationSpeed);
        }
        
        // 平滑插值旋转
        if (Quaternion.Angle(transform.rotation, networkRotation) > 1f)
        {
            transform.rotation = Quaternion.Lerp(transform.rotation, networkRotation, Time.deltaTime * interpolationSpeed);
        }
        
        // 应用炮塔旋转
        if (playerController.turret != null)
        {
            float currentTurretAngle = playerController.turret.rotation.eulerAngles.z;
            float targetTurretAngle = networkTurretRotation;
            
            if (Mathf.Abs(currentTurretAngle - targetTurretAngle) > 1f)
            {
                float newAngle = Mathf.LerpAngle(currentTurretAngle, targetTurretAngle, Time.deltaTime * interpolationSpeed);
                playerController.turret.rotation = Quaternion.Euler(0, 0, newAngle);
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
            // 压缩位置数据（降低精度）
            Vector2 pos2D = new Vector2(
                Mathf.Round(transform.position.x * 10f) / 10f, // 保留1位小数
                Mathf.Round(transform.position.y * 10f) / 10f
            );
            stream.SendNext(pos2D);
            
            // 压缩角度数据
            byte bodyRotation = (byte)((transform.rotation.eulerAngles.z % 360f) / 360f * 255f);
            byte turretRotation = (byte)((GetCurrentTurretAngle() % 360f) / 360f * 255f);
            
            stream.SendNext(bodyRotation);
            stream.SendNext(turretRotation);
            stream.SendNext(playerController.isAlive);
        }
        else
        {
            // 接收数据
            Vector2 pos2D = (Vector2)stream.ReceiveNext();
            networkPosition = new Vector3(pos2D.x, pos2D.y, 0);
            
            byte bodyRot = (byte)stream.ReceiveNext();
            byte turretRot = (byte)stream.ReceiveNext();
            
            float bodyAngle = (bodyRot / 255f) * 360f;
            float turretAngle = (turretRot / 255f) * 360f;
            
            networkRotation = Quaternion.Euler(0, 0, bodyAngle);
            networkTurretRotation = turretAngle;
            
            bool newAliveState = (bool)stream.ReceiveNext();
            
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
} 