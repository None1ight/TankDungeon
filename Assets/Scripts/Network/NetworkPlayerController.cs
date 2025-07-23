using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Photon.Pun;

public class NetworkPlayerController : MonoBehaviourPun, IPunObservable
{
    [Header("网络设置")]
    public bool isLocalPlayer = false;
    public int networkPlayerID = 0;
    
    [Header("同步设置")]
    public float syncThreshold = 0.1f;
    public float interpolationBackTime = 0.1f;
    
    // 网络同步数据
    private Vector3 networkPosition;
    private Quaternion networkRotation;
    private float networkTurretRotation;
    private bool networkIsAlive = true;
    
    // 本地预测
    private Vector3 lastPosition;
    private Quaternion lastRotation;
    private float lastTurretRotation;
    
    // 输入同步
    private Vector2 networkMoveInput;
    private Vector2 networkAimDirection;
    private bool networkShouldFire;
    
    // 组件引用
    private PlayerController playerController;
    private Rigidbody2D rb;
    
    private void Awake()
    {
        playerController = GetComponent<PlayerController>();
        rb = GetComponent<Rigidbody2D>();
        
        // 检查PhotonView和Owner是否有效
        if (photonView == null)
        {
            Debug.LogError("NetworkPlayerController: PhotonView组件未找到！");
            return;
        }
        
        // 检查是否是本地玩家
        isLocalPlayer = photonView.IsMine;
        
        // 安全获取网络玩家ID
        if (photonView.Owner != null)
        {
            networkPlayerID = photonView.Owner.ActorNumber;
        }
        else
        {
            // 如果Owner为空，使用备用方案
            if (isLocalPlayer && PhotonNetwork.LocalPlayer != null)
            {
                networkPlayerID = PhotonNetwork.LocalPlayer.ActorNumber;
            }
            else
            {
                networkPlayerID = -1; // 默认值
                Debug.LogWarning("NetworkPlayerController: PhotonView.Owner为空，使用默认ID");
            }
        }
        
        if (isLocalPlayer)
        {
            // 本地玩家设置
            if (playerController != null)
            {
                playerController.playerID = networkPlayerID;
            }
            SetupLocalPlayer();
        }
        else
        {
            // 远程玩家设置 
            SetupRemotePlayer();
        }
    }
    
    private void Start()
    {
        // 检查PhotonView和Owner是否有效
        if (photonView == null)
        {
            Debug.LogError("NetworkPlayerController: PhotonView组件未找到！");
            return;
        }
        
        // ✅ 修复：更好的本地玩家检测
        if (PhotonNetwork.IsConnected)
        {
            // 网络模式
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
        }
        else
        {
            // ✅ 单机模式：不干预PlayerController
            Debug.Log("单机模式：NetworkPlayerController 不干预 PlayerController");
            isLocalPlayer = true;
            networkPlayerID = 1;
            // 不禁用PlayerController，让它正常工作
        }
    }
    
    private void SetupLocalPlayer()
    {
        // 本地玩家可以控制
        playerController.enabled = true;
        
        // 所有玩家使用统一的WASD+鼠标控制方案
        // InputController会自动设置统一的控制映射
        
        // 网络事件通过RPC直接处理，无需额外注册
        
        Debug.Log($"本地玩家设置完成，使用统一控制方案。玩家ID: {networkPlayerID}");
    }
    
    private void SetupRemotePlayer()
    {
        // 远程玩家不能直接控制
        playerController.enabled = false;
        
        // 初始化网络位置
        networkPosition = transform.position;
        networkRotation = transform.rotation;
        
        Debug.Log($"Remote player setup complete. ID: {networkPlayerID}");
    }
    
    private void Update()
    {
        if (isLocalPlayer)
        {
            // 本地玩家：发送输入到服务器
            HandleLocalInput();
        }
        else
        {
            // 远程玩家：应用网络输入和插值
            ApplyNetworkInput();
            InterpolateToNetworkPosition();
        }
    }
    
    private void HandleLocalInput()
    {
        // 获取玩家输入
        Vector2 moveInput = playerController.GetMoveInput();
        Vector2 aimDirection = playerController.GetAimDirection();
        bool isMoving = playerController.IsMoving();
        bool isAiming = playerController.IsAiming();
        
        // 发送移动数据到服务器
        if (isMoving || Vector3.Distance(transform.position, lastPosition) > syncThreshold)
        {
            Vector2 position = transform.position;
            float rotation = playerController.tankBody.rotation.eulerAngles.z;
            float turretRotation = playerController.turret.rotation.eulerAngles.z;
            
            // 使用RPC发送位置和输入数据
            photonView.RPC("SyncPlayerInput", RpcTarget.Others, 
                position, rotation, turretRotation, moveInput, aimDirection);
            
            lastPosition = transform.position;
        }
        
        // 发送射击数据到服务器
        /*
        if (isAiming && (Input.GetKeyDown(playerController.fireKey) || Input.GetMouseButtonDown(0)))
        {
            photonView.RPC("FireBullet", RpcTarget.All, aimDirection, networkPlayerID);
        }
        */
    }
    
    private void ApplyNetworkInput()
    {
        // 应用网络同步的移动输入
        if (networkMoveInput.magnitude > 0.1f)
        {
            // 计算移动方向
            Vector2 moveDirection = networkMoveInput.normalized;
            
            // 应用移动
            Vector2 velocity = moveDirection * playerController.moveSpeed * playerController.upgrades.speedMultiplier;
            rb.velocity = velocity;
            
            // 更新坦克身体朝向
            float angle = Mathf.Atan2(moveDirection.y, moveDirection.x) * Mathf.Rad2Deg;
            float currentAngle = playerController.tankBody.rotation.eulerAngles.z;
            float newAngle = Mathf.LerpAngle(currentAngle, angle, playerController.rotationSpeed * Time.deltaTime / 180f);
            playerController.tankBody.rotation = Quaternion.Euler(0, 0, newAngle);
        }
        else
        {
            rb.velocity = Vector2.zero;
        }
        
        // 应用网络同步的瞄准方向
        if (networkAimDirection.magnitude > 0.1f && playerController.turret != null)
        {
            float angle = Mathf.Atan2(networkAimDirection.y, networkAimDirection.x) * Mathf.Rad2Deg;
            Quaternion targetRotation = Quaternion.Euler(0, 0, angle);
            playerController.turret.rotation = Quaternion.RotateTowards(
                playerController.turret.rotation, targetRotation, 
                playerController.turretRotationSpeed * Time.deltaTime);
        }
    }
    
    private void InterpolateToNetworkPosition()
    {
        // 平滑插值到网络位置（用于位置校正）
        if (Vector3.Distance(transform.position, networkPosition) > syncThreshold)
        {
            transform.position = Vector3.Lerp(transform.position, networkPosition, Time.deltaTime * 5f);
        }
    }
    
    // 网络事件处理
    private void OnPlayerMoveReceived(Vector2 position, float rotation)
    {
        if (!isLocalPlayer)
        {
            networkPosition = new Vector3(position.x, position.y, 0);
            networkRotation = Quaternion.Euler(0, 0, rotation);
        }
    }
    
    private void OnPlayerShootReceived(Vector2 direction)
    {
        if (!isLocalPlayer)
        {
            // 远程玩家射击效果
            playerController.Fire();
        }
    }
    
    // Photon网络同步
    public void OnPhotonSerializeView(PhotonStream stream, PhotonMessageInfo info)
    {
        if (stream.IsWriting)
        {
            // 发送数据到其他客户端
            stream.SendNext(transform.position);
            stream.SendNext(playerController.tankBody.rotation);
            stream.SendNext(playerController.turret != null ? playerController.turret.rotation.eulerAngles.z : 0f);
            stream.SendNext(playerController.isAlive);
            stream.SendNext(playerController.GetMoveInput());
            stream.SendNext(playerController.GetAimDirection());
        }
        else
        {
            // 接收其他客户端的数据
            networkPosition = (Vector3)stream.ReceiveNext();
            networkRotation = (Quaternion)stream.ReceiveNext();
            networkTurretRotation = (float)stream.ReceiveNext();
            networkIsAlive = (bool)stream.ReceiveNext();
            networkMoveInput = (Vector2)stream.ReceiveNext();
            networkAimDirection = (Vector2)stream.ReceiveNext();
            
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
    
    // RPC方法：同步玩家输入
    [PunRPC]
    public void SyncPlayerInput(Vector2 position, float bodyRotation, float turretRotation, 
                               Vector2 moveInput, Vector2 aimDirection)
    {
        if (!isLocalPlayer)
        {
            networkPosition = new Vector3(position.x, position.y, 0);
            networkRotation = Quaternion.Euler(0, 0, bodyRotation);
            networkTurretRotation = turretRotation;
            networkMoveInput = moveInput;
            networkAimDirection = aimDirection;
        }
    }
    
    // RPC方法：服务器权威的射击
    /*
    [PunRPC]
    public void FireBullet(Vector2 direction, int shooterID)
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
                // 设置炮塔朝向
                float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
                playerController.turret.rotation = Quaternion.Euler(0, 0, angle);
            }
            
            // 执行射击
            playerController.Fire();
        }
    }
    */
    
    // RPC方法：服务器权威的伤害
    [PunRPC]
    public void TakeDamage(float damage, int attackerID)
    {
        playerController.TakeDamage(damage);
        
        // 同步生命值状态
        if (playerController.isAlive == false)
        {
            // 通知其他客户端玩家死亡
            photonView.RPC("PlayerDied", RpcTarget.All, networkPlayerID);
        }
    }
    
    [PunRPC]
    public void PlayerDied(int playerID)
    {
        if (playerID == networkPlayerID)
        {
            playerController.Die();
        }
    }
    
    // RPC方法：同步玩家位置（用于位置校正）
    [PunRPC]
    public void SyncPosition(Vector3 position, Quaternion rotation, float turretRotation)
    {
        if (!isLocalPlayer)
        {
            networkPosition = position;
            networkRotation = rotation;
            networkTurretRotation = turretRotation;
        }
    }
    
    // 公共方法：获取移动输入（供网络管理器使用）
    public Vector2 GetMoveInput()
    {
        if (playerController != null)
        {
            return playerController.GetMoveInput();
        }
        return Vector2.zero;
    }
    
    // 公共方法：获取瞄准方向
    public Vector2 GetAimDirection()
    {
        if (playerController != null)
        {
            return playerController.GetAimDirection();
        }
        return Vector2.zero;
    }
    
    // 公共方法：检查是否在移动
    public bool IsMoving()
    {
        if (playerController != null)
        {
            return playerController.IsMoving();
        }
        return false;
    }
    
    // 公共方法：检查是否在瞄准
    public bool IsAiming()
    {
        if (playerController != null)
        {
            return playerController.IsAiming();
        }
        return false;
    }
    
    // 服务器权威方法：验证移动
    public bool ValidateMove(Vector3 newPosition)
    {
        // 服务器验证移动是否合法
        float maxMoveDistance = playerController.moveSpeed * Time.deltaTime * 2f; // 允许一定的预测误差
        
        if (Vector3.Distance(transform.position, newPosition) > maxMoveDistance)
        {
            Debug.LogWarning($"Invalid move detected for player {networkPlayerID}");
            return false;
        }
        
        return true;
    }
    
    // 服务器权威方法：验证射击
    public bool ValidateShoot(Vector2 direction)
    {
        // 服务器验证射击是否合法
        if (direction.magnitude < 0.1f)
        {
            return false;
        }
        
        // 检查射击冷却
        float currentTime = Time.time;
        float fireRate = playerController.fireRate / playerController.upgrades.fireRateMultiplier;
        
        if (currentTime < lastTurretRotation + fireRate) // 使用lastTurretRotation作为上次射击时间的临时替代
        {
            return false;
        }
        
        lastTurretRotation = currentTime; // 更新上次射击时间
        return true;
    }
    
    // 获取网络同步状态信息
    public string GetNetworkStatus()
    {
        if (isLocalPlayer)
        {
            return $"本地玩家 {networkPlayerID} - 统一控制方案：WASD + 鼠标";
        }
        else
        {
            return $"远程玩家 {networkPlayerID} - 网络同步中";
        }
    }
    
    private void OnDestroy()
    {
        // NetworkPlayerController清理完成
    }
} 