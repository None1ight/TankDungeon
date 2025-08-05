using UnityEngine;
using Photon.Pun;

/// <summary>
/// 本地玩家帮助类 
/// 提供统一的本地玩家查找方法
/// 适用于单机和联网模式
/// </summary>
public static class LocalPlayerHelper
{
    /// <summary>
    /// 获取本地玩家控制器
    /// </summary>
    /// <returns>本地玩家控制器，如果未找到则返回null</returns>
    public static PlayerController GetLocalPlayer()
    {
        // 首先尝试通过GameManager获取
        if (GameManager.Instance != null)
        {
            var localPlayer = GameManager.Instance.GetLocalPlayer();
            if (localPlayer != null)
            {
                return localPlayer;
            }
        }
        
        // 如果GameManager无法提供，直接搜索所有玩家
        PlayerController[] allPlayers = Object.FindObjectsOfType<PlayerController>();
        
        foreach (PlayerController player in allPlayers)
        {
            if (IsLocalPlayer(player))
            {
                return player;
            }
        }
        
        return null;
    }
    
    /// <summary>
    /// 获取本地玩家的武器系统
    /// </summary>
    /// <returns>本地玩家的武器系统，如果未找到则返回null</returns>
    public static WeaponSystem GetLocalPlayerWeaponSystem()
    {
        PlayerController localPlayer = GetLocalPlayer();
        if (localPlayer != null)
        {
            return localPlayer.GetComponent<WeaponSystem>();
        }
        
        return null;
    }
    
    /// <summary>
    /// 检查指定玩家是否为本地玩家
    /// </summary>
    /// <param name="player">要检查的玩家控制器</param>
    /// <returns>如果是本地玩家返回true，否则返回false</returns>
    public static bool IsLocalPlayer(PlayerController player)
    {
        if (player == null) return false;
        
        // 检查是否是多人游戏
        if (IsMultiplayerGame())
        {
            // 多人游戏：检查PhotonView.IsMine
            if (player.photonView != null)
            {
                return player.photonView.IsMine;
            }
            else
            {
                Debug.LogWarning($"玩家 {player.playerID} 在多人游戏中没有PhotonView组件");
                return false;
            }
        }
        else
        {
            // 单人游戏：任何玩家都可以被视为本地玩家
            return true;
        }
    }
    
    /// <summary>
    /// 检查当前是否是多人游戏模式
    /// </summary>
    /// <returns>如果是多人游戏返回true，否则返回false</returns>
    public static bool IsMultiplayerGame()
    {
        // 检查GameManager设置
        if (GameManager.Instance != null && GameManager.Instance.isMultiplayer)
        {
            return true;
        }
        
        // 检查Photon网络状态
        if (PhotonNetwork.IsConnected && PhotonNetwork.InRoom)
        {
            return true;
        }
        
        return false;
    }
    
    /// <summary>
    /// 等待本地玩家武器系统初始化的协程
    /// </summary>
    /// <param name="callback">找到武器系统后的回调</param>
    /// <param name="timeout">超时时间（秒）</param>
    /// <returns>协程</returns>
    public static System.Collections.IEnumerator WaitForLocalPlayerWeaponSystem(
        System.Action<WeaponSystem> callback, 
        float timeout = 10f)
    {
        float elapsed = 0f;
        WeaponSystem weaponSystem = null;
        
        while (weaponSystem == null && elapsed < timeout)
        {
            weaponSystem = GetLocalPlayerWeaponSystem();
            
            if (weaponSystem != null)
            {
                Debug.Log("LocalPlayerHelper: 成功找到本地玩家的WeaponSystem");
                callback?.Invoke(weaponSystem);
                yield break;
            }
            
            elapsed += 0.1f;
            yield return new WaitForSeconds(0.1f);
        }
        
        if (weaponSystem == null)
        {
            Debug.LogError("LocalPlayerHelper: 超时未找到本地玩家的WeaponSystem组件");
            callback?.Invoke(null);
        }
    }
    
    /// <summary>
    /// 获取本地玩家信息的调试字符串
    /// </summary>
    /// <returns>调试信息字符串</returns>
    public static string GetDebugInfo()
    {
        var info = "=== 本地玩家信息 ===\n";
        info += $"是否多人游戏: {IsMultiplayerGame()}\n";
        info += $"Photon连接状态: {PhotonNetwork.IsConnected}\n";
        info += $"Photon房间状态: {PhotonNetwork.InRoom}\n";
        
        var localPlayer = GetLocalPlayer();
        if (localPlayer != null)
        {
            info += $"本地玩家ID: {localPlayer.playerID}\n";
            info += $"本地玩家名称: {localPlayer.name}\n";
            info += $"PhotonView存在: {localPlayer.photonView != null}\n";
            if (localPlayer.photonView != null)
            {
                info += $"PhotonView.IsMine: {localPlayer.photonView.IsMine}\n";
            }
            
            var weaponSystem = localPlayer.GetComponent<WeaponSystem>();
            info += $"武器系统存在: {weaponSystem != null}\n";
        }
        else
        {
            info += "未找到本地玩家\n";
        }
        
        return info;
    }
} 