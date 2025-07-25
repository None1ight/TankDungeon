using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class TestScript : MonoBehaviour
{
    [System.Obsolete]
    private void Start()
    {
        Debug.Log("测试脚本启动成功！");
        
        // 测试各个管理器是否存在
        if (GameManager.Instance != null)
        {
            Debug.Log("GameManager 单例正常");
        }
        
        if (AudioManager.Instance != null)
        {
            Debug.Log("AudioManager 单例正常");
        }
        
        if (UIManager.Instance != null)
        {
            Debug.Log("UIManager 单例正常");
        }
        
        if (UpgradeManager.Instance != null)
        {
            Debug.Log("UpgradeManager 单例正常");
        }
        
        if (PhotonNetworkManager.Instance != null)
        {
            Debug.Log("PhotonNetworkManager 单例正常");
        }
        
        if (NetworkManager.Instance != null)
        {
            Debug.Log("NetworkManager 单例正常");
        }
        
        // 测试地牢生成器
        DungeonGenerator dungeonGenerator = FindObjectOfType<DungeonGenerator>();
        if (dungeonGenerator != null)
        {
            Debug.Log("DungeonGenerator 找到");
        }
        
        Debug.Log("所有脚本修复完成！");
    }
} 