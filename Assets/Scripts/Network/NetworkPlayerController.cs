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
    
    // 组件引用
    private PlayerController playerController;
    private Rigidbody2D rb;
    
    private void Awake()
    {
        playerController = GetComponent<PlayerController>();
        rb = GetComponent<Rigidbody2D>();
        
        // 检查是否是本地玩家
        isLocalPlayer = photonView.IsMine;
        networkPlayerID = photonView.Owner.ActorNumber;
        
        if (isLocalPlayer)
        {
            // 本地玩家设置
            playerController.playerID = networkPlayerID;
            SetupLocalPlayer();
        }
        else
        {
            // 远程玩家设置
            SetupRemotePlayer();
        }
    }
    
    private void SetupLocalPlayer()
    {
        // 本地玩家可以控制
        playerController.enabled = true;
        
        // 注册网络事件
        if (PhotonNetworkManager.Instance != null)
        {
            PhotonNetworkManager.Instance.OnPlayerMoveReceived += OnPlayerMoveReceived;
            PhotonNetworkManager.Instance.OnPlayerShootReceived += OnPlayerShootReceived;
        }
        
        Debug.Log($"Local player setup complete. ID: {networkPlayerID}");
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
            // 远程玩家：插值到网络位置
            InterpolateToNetworkPosition();
        }
    }
    
    private void HandleLocalInput()
    {
        // 获取玩家输入
        Vector2 moveInput = playerController.GetMoveInput();
        Vector2 aimInput = playerController.GetAimInput();
        
        // 发送移动数据到服务器
        if (moveInput.magnitude > 0.1f)
        {
            Vector2 position = transform.position;
            float rotation = transform.rotation.eulerAngles.z;
            
            PhotonNetworkManager.Instance?.SendPlayerMove(position, rotation);
        }
        
        // 发送射击数据到服务器
        if (aimInput.magnitude > 0.1f && playerController.ShouldFire())
        {
            PhotonNetworkManager.Instance?.SendPlayerShoot(aimInput);
        }
    }
    
    private void InterpolateToNetworkPosition()
    {
        // 平滑插值到网络位置
        if (Vector3.Distance(transform.position, networkPosition) > syncThreshold)
        {
            transform.position = Vector3.Lerp(transform.position, networkPosition, Time.deltaTime * 10f);
        }
        
        if (Quaternion.Angle(transform.rotation, networkRotation) > 5f)
        {
            transform.rotation = Quaternion.Lerp(transform.rotation, networkRotation, Time.deltaTime * 10f);
        }
        
        // 插值炮塔旋转
        if (playerController.turret != null)
        {
            float currentTurretRotation = playerController.turret.rotation.eulerAngles.z;
            float targetTurretRotation = networkTurretRotation;
            
            if (Mathf.Abs(currentTurretRotation - targetTurretRotation) > 5f)
            {
                float newRotation = Mathf.LerpAngle(currentTurretRotation, targetTurretRotation, Time.deltaTime * 10f);
                playerController.turret.rotation = Quaternion.Euler(0, 0, newRotation);
            }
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
            stream.SendNext(transform.rotation);
            stream.SendNext(playerController.turret != null ? playerController.turret.rotation.eulerAngles.z : 0f);
            stream.SendNext(playerController.isAlive);
        }
        else
        {
            // 接收其他客户端的数据
            networkPosition = (Vector3)stream.ReceiveNext();
            networkRotation = (Quaternion)stream.ReceiveNext();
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
    
    // RPC方法：服务器权威的射击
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
            // 可以播放射击音效或特效
            AudioManager.Instance?.PlaySound("Shoot");
        }
    }
    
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
    
    // RPC方法：同步玩家位置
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
            // 这里需要从PlayerController获取输入
            // 由于PlayerController的输入是私有的，我们需要添加公共方法
            return Vector2.zero; // 临时返回
        }
        return Vector2.zero;
    }
    
    // 公共方法：获取瞄准输入
    public Vector2 GetAimInput()
    {
        if (playerController != null)
        {
            // 这里需要从PlayerController获取输入
            return Vector2.zero; // 临时返回
        }
        return Vector2.zero;
    }
    
    // 公共方法：检查是否应该射击
    public bool ShouldFire()
    {
        if (playerController != null)
        {
            // 这里需要从PlayerController检查射击条件
            return false; // 临时返回
        }
        return false;
    }
    
    // 服务器权威方法：验证移动
    public bool ValidateMove(Vector3 newPosition)
    {
        // 服务器验证移动是否合法
        // 这里可以添加反作弊逻辑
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
        if (Time.time < playerController.GetNextFireTime())
        {
            return false;
        }
        
        return true;
    }
    
    private void OnDestroy()
    {
        // 注销网络事件
        if (PhotonNetworkManager.Instance != null)
        {
            PhotonNetworkManager.Instance.OnPlayerMoveReceived -= OnPlayerMoveReceived;
            PhotonNetworkManager.Instance.OnPlayerShootReceived -= OnPlayerShootReceived;
        }
    }
} 