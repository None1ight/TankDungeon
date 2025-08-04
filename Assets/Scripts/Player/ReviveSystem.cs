using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Photon.Pun;
using System;

/// <summary>
/// 队友复活系统 - 处理玩家之间的复活交互
/// </summary>
public class ReviveSystem : MonoBehaviourPun
{
    public static event Action<int, int> OnReviveStarted; // 复活者ID, 被复活者ID
    public static event Action<int, int> OnReviveCompleted; // 复活者ID, 被复活者ID
    public static event Action<int> OnReviveCancelled; // 复活者ID
    
    [Header("复活设置")]
    public float reviveRange = 3f;              // 复活距离
    public float reviveTime = 2f;               // 复活时间（秒）
    public LayerMask playerLayer = -1;          // 玩家层级（-1表示所有层级）
    
    [Header("UI设置")]
    [Tooltip("必须启用，复活UI完全由UIManager管理")]
    public bool useUIManager = true;            // 复活UI由UIManager统一管理
    

    
    // 内部状态
    private PlayerStats playerStats;
    private PlayerController playerController;
    private bool canBeRevived = false;          // 是否可以被复活
    private bool isReviving = false;            // 是否正在复活他人
    private bool isBeingRevived = false;        // 是否正在被复活
    
    // 复活相关的玩家引用
    private PlayerController reviverController;    // 正在复活我的玩家
    private PlayerController targetController;     // 我正在复活的目标
    
    // UI状态
    private bool isUIShowing = false;
    
    // 复活进度
    private float reviveProgress = 0f;
    private Coroutine reviveCoroutine;
    
    private void Awake()
    {
        playerStats = GetComponent<PlayerStats>();
        playerController = GetComponent<PlayerController>();
    }
    
    private void Start()
    {
        // 检查初始状态
        if (playerStats != null && playerStats.IsDead)
        {
            canBeRevived = true;
        }
    }
    

    
    private void OnDestroy()
    {
        CleanupUI();
    }
    
    private void Update()
    {
        if (!PhotonNetwork.IsConnected && !Application.isPlaying) return;
        
        // 所有玩家都需要检查自己的死亡状态
        CheckOwnDeathState();
        
        // 只有本地玩家才能执行救援逻辑
        if (GameManager.Instance != null && GameManager.Instance.isMultiplayer)
        {
            // 联网模式：只有本地玩家（photonView.IsMine）才能执行救援检测
            if (photonView == null || !photonView.IsMine)
            {
                return; // 远程玩家不执行救援逻辑
            }
        }
        
        // 死亡玩家处理逻辑
        if (playerStats.IsDead || !playerController.isAlive || gameObject.CompareTag("DeathPlayer"))
        {
            // 死亡玩家：确保隐藏救援UI，只可能显示被救援UI
            HideReviveButton();
            
            // 强制确保死亡玩家不显示救援UI
            if (UIManager.Instance != null)
            {
                UIManager.Instance.HideReviveUI();
            }
            

            return;
        }
        
        // 活着玩家处理逻辑
        if (isReviving)
        {
            // 正在救援时不检测新目标
            return;
        }
        
        // 强制确保活着玩家不显示被救援UI
        if (UIManager.Instance != null)
        {
            UIManager.Instance.HideBeingRevivedUI();
        }
        
        CheckForReviveTargets();
    }
    
    /// <summary>
    /// 检查自己的死亡状态变化
    /// </summary>
    private void CheckOwnDeathState()
    {
        if (playerStats != null)
        {
            // 检查是否刚刚死亡
            if (playerStats.IsDead && !canBeRevived)
            {
                canBeRevived = true;
                
                // 只有本地玩家才需要管理UI
                bool isLocalPlayer = GameManager.Instance == null || !GameManager.Instance.isMultiplayer || 
                                   (photonView != null && photonView.IsMine);
                
                if (isLocalPlayer)
                {
                    // 死亡时：强制隐藏救援UI，清理救援状态
                    HideReviveButton();
                    if (UIManager.Instance != null)
                    {
                        UIManager.Instance.HideReviveUI();
                    }
                    
                    // 停止任何正在进行的救援
                    if (isReviving)
                    {
                        CancelRevive();
                    }
                }
            }
            // 检查是否刚刚复活
            else if (!playerStats.IsDead && canBeRevived)
            {
                canBeRevived = false;
                isBeingRevived = false;
                reviverController = null;
                
                // 只有本地玩家才需要管理UI
                bool isLocalPlayer = GameManager.Instance == null || !GameManager.Instance.isMultiplayer || 
                                   (photonView != null && photonView.IsMine);
                
                if (isLocalPlayer)
                {
                    // 复活时：强制隐藏被救援UI，恢复救援能力
                    if (UIManager.Instance != null)
                    {
                        UIManager.Instance.HideBeingRevivedUI();
                    }
                }
            }
        }
    }
    
    /// <summary>
    /// 检测附近的复活目标
    /// </summary>
    private void CheckForReviveTargets()
    {
        // 只有本地玩家才能执行救援检测
        if (GameManager.Instance != null && GameManager.Instance.isMultiplayer)
        {
            if (photonView == null || !photonView.IsMine)
            {
                return; // 远程玩家不执行救援检测
            }
        }
        
        // 严格检查：只有活着的玩家才能进行救援检测
        if (!playerController.isAlive || playerStats.IsDead || gameObject.CompareTag("DeathPlayer"))
        {
            // 如果自己死了，立即隐藏任何可能显示的救援UI
            HideReviveButton();
            return;
        }
        
        // 查找附近的死亡玩家
        Collider2D[] nearbyColliders = Physics2D.OverlapCircleAll(transform.position, reviveRange, playerLayer);
        
        bool foundReviveTarget = false;
        
        foreach (var collider in nearbyColliders)
        {
            if (collider.gameObject == gameObject) continue; // 跳过自己
            
            // 检查是否是死亡的玩家
            if (collider.CompareTag("DeathPlayer"))
            {
                PlayerStats targetStats = collider.GetComponent<PlayerStats>();
                PlayerController targetController = collider.GetComponent<PlayerController>();
                ReviveSystem targetReviveSystem = collider.GetComponent<ReviveSystem>();
                
                if (targetStats != null && targetStats.IsDead &&  
                    targetReviveSystem != null && targetReviveSystem.canBeRevived &&
                    !targetReviveSystem.isBeingRevived)
                {
                    // 再次确认自己不是死亡状态（额外安全检查）
                    if (!playerStats.IsDead && playerController.isAlive && !gameObject.CompareTag("DeathPlayer"))
                    {
                        // 找到了可以复活的目标
                        foundReviveTarget = true;
                        ShowReviveButton(targetController);
                        break;
                    }
                    }
            }
        }
        
        if (!foundReviveTarget)
        {
            HideReviveButton();
        }
    }
    
    /// <summary>
    /// 显示复活按钮
    /// </summary>
    private void ShowReviveButton(PlayerController target)
    {
        if (isUIShowing || isReviving) return;
        
        // 严格检查：只有活着的玩家才能显示救援UI
        if (playerStats.IsDead || !playerController.isAlive || gameObject.CompareTag("DeathPlayer"))
        {
            Debug.LogError($"[UI错误] 死亡玩家 {playerController?.playerID} 尝试显示救援UI！状态: 死亡={playerStats.IsDead}, 活着={playerController.isAlive}, 标签={gameObject.tag}");
            return;
        }
        
        // 确保不能救援自己
        if (playerController.playerID == target.playerID)
        {
            Debug.LogError($"PlayerID冲突: 救援者和目标都是ID {playerController?.playerID}");
            return;
        }
        
        if (useUIManager && UIManager.Instance != null)
        {
            string targetName = $"玩家 {target.playerID}";
            UIManager.Instance.ShowReviveUI(targetName);
            isUIShowing = true;
            UIManager.Instance.HideBeingRevivedUI();
            
        }
        
        targetController = target;
    }
    
    /// <summary>
    /// 隐藏复活按钮
    /// </summary>
    private void HideReviveButton()
    {
        if (isUIShowing && useUIManager && UIManager.Instance != null)
        {
            UIManager.Instance.HideReviveUI();
            isUIShowing = false;
        }
        else if (isUIShowing)
        {
            isUIShowing = false;
        }
        
        targetController = null;
    }
    
    /// <summary>
    /// 开始复活过程
    /// </summary>
    public void StartRevive(PlayerController target)
    {
        if (isReviving || !playerController.isAlive || target == null) return;
        
        // 检查距离
        float distance = Vector3.Distance(transform.position, target.transform.position);
        if (distance > reviveRange)
        {
            Debug.Log("目标太远，无法复活");
            return;
        }
        
        // 检查目标是否可以被复活
        ReviveSystem targetReviveSystem = target.GetComponent<ReviveSystem>();
        if (targetReviveSystem == null || !targetReviveSystem.canBeRevived || targetReviveSystem.isBeingRevived)
        {
            Debug.Log("目标无法被复活");
            return;
        }
        

        
        // 设置状态
        isReviving = true;
        targetController = target;
        
        // 通知目标正在被复活
        if (PhotonNetwork.IsConnected && photonView.IsMine)
        {
            photonView.RPC("NotifyReviveStarted", RpcTarget.All, playerController.playerID, target.playerID);
        }
        else
        {
            // 单人模式
            SetBeingRevived(target, true);
        }
        
        // 限制移动
        playerController.SetReviving(true);
        
        // 显示进度条
        ShowProgressBar(target);
        
        // 开始复活协程
        reviveCoroutine = StartCoroutine(ReviveCoroutine(target));
        
        // 触发事件
        OnReviveStarted?.Invoke(playerController.playerID, target.playerID);
    }
    
    /// <summary>
    /// 复活协程
    /// </summary>
    private IEnumerator ReviveCoroutine(PlayerController target)
    {
        reviveProgress = 0f;
        
        while (reviveProgress < reviveTime)
        {
            // 检查是否仍然在范围内
            float distance = Vector3.Distance(transform.position, target.transform.position);
            if (distance > reviveRange)
            {
                Debug.Log("复活过程中目标离开范围，取消复活");
                CancelRevive();
                yield break;
            }
            
            // 检查复活者是否还活着
            if (!playerController.isAlive)
            {
                Debug.Log("复活者死亡，取消复活");
                CancelRevive();
                yield break;
            }
            
            reviveProgress += Time.deltaTime;
            UpdateProgressBar(reviveProgress / reviveTime);
            
            yield return null;
        }
        
        // 复活完成
        CompleteRevive(target);
    }
    
    /// <summary>
    /// 完成复活
    /// </summary>
    private void CompleteRevive(PlayerController target)
    {

        
        // 恢复状态
        isReviving = false;
        playerController.SetReviving(false);
        
        // 通知UIManager复活完成
        if (useUIManager && UIManager.Instance != null)
        {
            UIManager.Instance.OnReviveCompleted();
        }
        else
        {
            Debug.LogWarning("无法通知复活完成 - UIManager不可用");
        }
        
        // 通知被救援者完成被救援UI
        if (PhotonNetwork.IsConnected && photonView.IsMine)
        {
            photonView.RPC("CompleteBeingRevivedUIRPC", RpcTarget.All, target.playerID);
        }
        
        // 清理UI
        HideProgressBar();
        
        // 复活目标玩家
        if (PhotonNetwork.IsConnected && photonView.IsMine)
        {
            // 先进行本地复活
            RevivePlayer(target);
            
            // 然后同步到其他客户端
            photonView.RPC("CompleteReviveRPC", RpcTarget.Others, playerController.playerID, target.playerID);
            
            // 延迟强制同步视觉状态以确保一致性
            StartCoroutine(DelayedVisualSync(target));
        }
        else
        {
            // 单人模式
            RevivePlayer(target);
        }
        
        targetController = null;
        
        // 触发事件
        OnReviveCompleted?.Invoke(playerController.playerID, target.playerID);
    }
    
    /// <summary>
    /// 取消复活
    /// </summary>
    public void CancelRevive()
    {
        if (!isReviving) return;
        

        
        // 恢复状态
        isReviving = false;
        playerController.SetReviving(false);
        
        // 通知UIManager复活取消
        if (useUIManager && UIManager.Instance != null)
        {
            UIManager.Instance.OnReviveCancelled();
        }
        else
        {
            Debug.LogWarning("无法通知复活取消 - UIManager不可用");
        }
        
        // 通知被救援者隐藏被救援UI
        if (PhotonNetwork.IsConnected && photonView.IsMine && targetController != null)
        {
            photonView.RPC("HideBeingRevivedUIRPC", RpcTarget.All, targetController.playerID);
        }
        
        // 清理UI
        HideProgressBar();
        
        // 通知网络
        if (PhotonNetwork.IsConnected && photonView.IsMine && targetController != null)
        {
            photonView.RPC("NotifyReviveEnded", RpcTarget.All, targetController.playerID);
        }
        else if (targetController != null)
        {
            // 单人模式
            SetBeingRevived(targetController, false);
        }
        
        targetController = null;
        
        if (reviveCoroutine != null)
        {
            StopCoroutine(reviveCoroutine);
            reviveCoroutine = null;
        }
        
        // 触发事件
        OnReviveCancelled?.Invoke(playerController.playerID);
    }
    
    /// <summary>
    /// 显示进度条
    /// </summary>
    private void ShowProgressBar(PlayerController target)
    {
        if (useUIManager && UIManager.Instance != null)
        {
            UIManager.Instance.ShowReviveProgress();
        }
        else
        {
            Debug.LogWarning("无法显示复活进度 - UIManager不可用");
        }
        
        // 通知被救援者显示被救援UI
        if (PhotonNetwork.IsConnected && photonView.IsMine)
        {
            // 确保只有被救援者看到被救援UI，救援者看到救援UI
            photonView.RPC("ShowBeingRevivedUIRPC", RpcTarget.All, playerController.playerID, target.playerID);
    
        }
    }
    
    /// <summary>
    /// 更新进度条
    /// </summary>
    private void UpdateProgressBar(float progress)
    {
        if (useUIManager && UIManager.Instance != null)
        {
            UIManager.Instance.UpdateReviveProgress(progress);
        }
        else
        {
            Debug.LogWarning("无法更新复活进度 - UIManager不可用");
        }
        
        // 更新被救援者的进度条
        if (PhotonNetwork.IsConnected && photonView.IsMine && targetController != null)
        {
            photonView.RPC("UpdateBeingRevivedProgressRPC", RpcTarget.All, targetController.playerID, progress);
        }
    }
    
    /// <summary>
    /// 隐藏进度条
    /// </summary>
    private void HideProgressBar()
    {
        // UI完全由UIManager统一管理，复活完成/取消时自动处理
        // 这里保留方法以保持兼容性，实际逻辑在UIManager中
    }
    
    /// <summary>
    /// 清理所有UI
    /// </summary>
    private void CleanupUI()
    {
        // 确保UI被正确隐藏
        HideReviveButton();
        HideProgressBar();
        
        // 重置UI状态
        isUIShowing = false;
    }
    
    /// <summary>
    /// 复活按钮被按下（由UIManager调用）
    /// </summary>
    public void OnReviveButtonPressed()
    {
        if (targetController != null)
        {
            StartRevive(targetController);
        }
    }
    
    /// <summary>
    /// 设置正在被复活状态
    /// </summary>
    private void SetBeingRevived(PlayerController target, bool beingRevived)
    {
        ReviveSystem targetReviveSystem = target.GetComponent<ReviveSystem>();
        if (targetReviveSystem != null)
        {
            targetReviveSystem.isBeingRevived = beingRevived;
            if (beingRevived)
            {
                targetReviveSystem.reviverController = playerController;
            }
            else
            {
                targetReviveSystem.reviverController = null;
            }
        }
    }
    
    /// <summary>
    /// 复活玩家
    /// </summary>
    private void RevivePlayer(PlayerController target)
    {
        PlayerStats targetStats = target.GetComponent<PlayerStats>();
        ReviveSystem targetReviveSystem = target.GetComponent<ReviveSystem>();
        
        if (targetStats != null && targetReviveSystem != null)
        {
            // 复活到当前位置，血量恢复70%
            Vector3 revivePosition = target.transform.position;
            targetStats.Respawn(revivePosition);
            
            // 重置复活系统状态
            targetReviveSystem.canBeRevived = false;
            targetReviveSystem.isBeingRevived = false;
            targetReviveSystem.reviverController = null;
            
            Debug.Log($"[复活系统] 玩家 {target.playerID} 已被复活，血量恢复至70%，状态已重置");
        }
        else
        {
            Debug.LogError($"[复活系统] 无法复活玩家 {target?.playerID} - PlayerStats或ReviveSystem组件缺失");
        }
    }
    
    #region 网络RPC
    
    /// <summary>
    /// 通知复活开始
    /// </summary>
    [PunRPC]
    private void NotifyReviveStarted(int reviverID, int targetID)
    {
        // 查找对应的玩家
        PlayerController targetPlayer = FindPlayerByID(targetID);
        if (targetPlayer != null)
        {
            SetBeingRevived(targetPlayer, true);
        }
        

    }
    
    /// <summary>
    /// 通知复活结束
    /// </summary>
    [PunRPC]
    private void NotifyReviveEnded(int targetID)
    {
        PlayerController targetPlayer = FindPlayerByID(targetID);
        if (targetPlayer != null)
        {
            SetBeingRevived(targetPlayer, false);
        }
        

    }
    
    /// <summary>
    /// 完成复活RPC
    /// </summary>
    [PunRPC]
    private void CompleteReviveRPC(int reviverID, int targetID)
    {
        PlayerController targetPlayer = FindPlayerByID(targetID);
        if (targetPlayer != null)
        {
            // 所有客户端都执行复活逻辑以确保同步
            RevivePlayer(targetPlayer);
            
            // 确保目标玩家的视觉状态正确恢复
            PlayerStats targetStats = targetPlayer.GetComponent<PlayerStats>();
            if (targetStats != null)
            {
                // 强制同步状态
                StartCoroutine(EnsureVisualStateRestored(targetPlayer));
                
                // 延迟后再次强制同步
                StartCoroutine(DelayedForceSync(targetPlayer));
            }
        }
        

    }
    
    /// <summary>
    /// 延迟强制同步状态
    /// </summary>
    private IEnumerator DelayedForceSync(PlayerController player)
    {
        yield return new WaitForSeconds(0.5f);
        
        if (player != null)
        {
            PlayerStats stats = player.GetComponent<PlayerStats>();
            if (stats != null && !stats.IsDead)
            {
                // 强制设置正确的标签和状态
                player.gameObject.tag = "Player";
                player.SetControlEnabled(true);
                

            }
        }
    }
    
    /// <summary>
    /// 确保玩家视觉状态正确恢复
    /// </summary>
    private IEnumerator EnsureVisualStateRestored(PlayerController player)
    {
        // 等待一小段时间确保重生流程开始
        yield return new WaitForSeconds(0.1f);
        
        // 检查并修复透明度
        SpriteRenderer[] renderers = player.GetComponentsInChildren<SpriteRenderer>();
        if (renderers.Length > 0)
        {
            foreach (var renderer in renderers)
            {
                Color color = renderer.color;
                color.a = 1f; // 确保完全不透明
                renderer.color = color;
            }
        }
        
        // 恢复碰撞器正常状态
        Collider2D[] colliders = player.GetComponentsInChildren<Collider2D>();
        foreach (var col in colliders)
        {
            col.isTrigger = false; // 恢复正常碰撞
        }
        
        // 确保玩家控制器状态正确
        if (player != null)
        {
            player.SetControlEnabled(true);
        }
        

    }
    
    /// <summary>
    /// 延迟强制同步视觉状态
    /// </summary>
    private IEnumerator DelayedVisualSync(PlayerController target)
    {
        // 等待复活流程完成
        yield return new WaitForSeconds(1.5f);
        
        if (target != null && PhotonNetwork.IsConnected)
        {
            PlayerStats targetStats = target.GetComponent<PlayerStats>();
            if (targetStats != null && targetStats.photonView != null)
            {
                // 强制同步为活着状态，完全不透明
                targetStats.photonView.RPC("ForceVisualStateSync", RpcTarget.All, true, 1.0f);
    
            }
        }
    }
    
    /// <summary>
    /// 根据ID查找玩家
    /// </summary>
    private PlayerController FindPlayerByID(int playerID)
    {
        PlayerController[] allPlayers = FindObjectsOfType<PlayerController>();
        foreach (var player in allPlayers)
        {
            if (player.playerID == playerID)
            {
                return player;
            }
        }
        return null;
    }
    
    #endregion
    
    #region 被救援UI网络同步RPCs
    
    /// <summary>
    /// 显示被救援UI RPC
    /// </summary>
    [PunRPC]
    private void ShowBeingRevivedUIRPC(int reviverID, int targetID)
    {

        
        if (playerController == null) return;
        
        // 【关键逻辑】严格区分救援者和被救援者的UI
        
        // 如果本地玩家是救援者
        if (playerController.playerID == reviverID)
        {
            // 救援者：确保不显示被救援UI，救援UI在ShowReviveButton中已处理
            if (UIManager.Instance != null)
            {
                UIManager.Instance.HideBeingRevivedUI();
            }

            return;
        }
        
        // 如果本地玩家是被救援者
        if (playerController.playerID == targetID)
        {
            // 被救援者：显示被救援UI，隐藏救援UI
            if (UIManager.Instance != null)
            {
                // 确保被救援者不显示救援UI
                UIManager.Instance.HideReviveUI();
                
                // 显示被救援UI
                string reviverName = $"玩家 {reviverID}";
                UIManager.Instance.ShowBeingRevivedUI(reviverName);
                

            }
            return;
        }
        
        // 如果是其他旁观玩家，什么都不显示

    }
    
    /// <summary>
    /// 更新被救援进度 RPC
    /// </summary>
    [PunRPC]
    private void UpdateBeingRevivedProgressRPC(int targetID, float progress)
    {
        // 只有被救援者才更新被救援进度
        if (playerController != null && playerController.playerID == targetID)
        {
            if (UIManager.Instance != null)
            {
                UIManager.Instance.UpdateBeingRevivedProgress(progress);

            }
        }
    }
    
    /// <summary>
    /// 隐藏被救援UI RPC
    /// </summary>
    [PunRPC]
    private void HideBeingRevivedUIRPC(int targetID)
    {
        // 只有被救援者才隐藏被救援UI
        if (playerController != null && playerController.playerID == targetID)
        {
            if (UIManager.Instance != null)
            {
                UIManager.Instance.OnBeingRevivedCancelled();

            }
        }
    }
    
    /// <summary>
    /// 完成被救援UI RPC
    /// </summary>
    [PunRPC]
    private void CompleteBeingRevivedUIRPC(int targetID)
    {
        // 只有被救援者才完成被救援UI
        if (playerController != null && playerController.playerID == targetID)
        {
            if (UIManager.Instance != null)
            {
                UIManager.Instance.OnBeingRevivedCompleted();

            }
        }
    }
    
    #endregion
    
    /// <summary>
    /// 调试方法：检查救援状态
    /// </summary>
    [ContextMenu("Debug: 检查救援状态")]
    public void DebugCheckReviveStatus()
    {
        Debug.Log($"玩家 {playerController?.playerID} - 活着:{playerController?.isAlive}, 死亡:{playerStats?.IsDead}, 可救援:{canBeRevived}");
        
        // 强制检测一次
        if (!playerStats.IsDead && playerController.isAlive)
        {
            CheckForReviveTargets();
        }
    }
    
    #region 调试绘制
    
    private void OnDrawGizmosSelected()
    {
        // 绘制复活范围
        Gizmos.color = Color.green;
        Gizmos.DrawWireSphere(transform.position, reviveRange);
    }
    
    #endregion
} 