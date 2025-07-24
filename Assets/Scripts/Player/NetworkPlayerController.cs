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
    [SerializeField] private float positionThreshold = 0.5f; // 位置同步阈值
    [SerializeField] private float rotationThreshold = 5f; // 旋转同步阈值
    [SerializeField] private float interpolationSpeed = 10f; // 插值速度
    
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
        // 只在有显著变化时发送
        bool positionChanged = Vector3.Distance(transform.position, lastNetworkPosition) > positionThreshold;
        bool rotationChanged = Quaternion.Angle(transform.rotation, lastNetworkRotation) > rotationThreshold;
        
        if (positionChanged || rotationChanged)
        {
            photonView.RPC("SyncPlayerState", RpcTarget.Others, 
                transform.position, 
                transform.rotation.eulerAngles.z,
                networkTurretRotation,
                playerController.isAlive);
            
            lastNetworkPosition = transform.position;
            lastNetworkRotation = transform.rotation;
        }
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
    
    // 优化的RPC方法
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
    
    // 优化的Photon同步
    public void OnPhotonSerializeView(PhotonStream stream, PhotonMessageInfo info)
    {
        if (stream.IsWriting)
        {
            // 只发送必要的数据
            stream.SendNext(transform.position);
            stream.SendNext(transform.rotation.eulerAngles.z);
            stream.SendNext(networkTurretRotation);
            stream.SendNext(playerController.isAlive);
        }
        else
        {
            // 接收数据
            networkPosition = (Vector3)stream.ReceiveNext();
            float rotationZ = (float)stream.ReceiveNext();
            networkRotation = Quaternion.Euler(0, 0, rotationZ);
            networkTurretRotation = (float)stream.ReceiveNext();
            networkIsAlive = (bool)stream.ReceiveNext();
            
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