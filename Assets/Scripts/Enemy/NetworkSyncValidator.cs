using UnityEngine;
using Photon.Pun;
using System.Collections.Generic;
using System.Collections;

/// <summary>
/// 网络同步验证器 - 确保敌人系统的PUN2同步功能正常
/// </summary>
public class NetworkSyncValidator : MonoBehaviourPun
{
    [Header("验证设置")]
    public bool enableDebugMode = true;
    public float syncCheckInterval = 2f;
    
    [Header("统计信息")]
    public int totalEnemies = 0;
    public int syncedEnemies = 0;
    public int desyncedEnemies = 0;
    
    private Dictionary<int, EnemySyncInfo> enemySyncData = new Dictionary<int, EnemySyncInfo>();
    private Coroutine syncCheckCoroutine;
    
    public static NetworkSyncValidator Instance { get; private set; }
    
    [System.Serializable]
    public class EnemySyncInfo
    {
        public NetworkEnemy enemy;
        public Vector3 lastPosition;
        public float lastHealth;
        public float lastSyncTime;
        public bool isSynced;
    }
    
    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }
        else
        {
            Destroy(gameObject);
        }
    }
    
    private void Start()
    {
        if (enableDebugMode)
        {
            StartSyncValidation();
        }
        
        // 监听房间事件
        RoomEnemyController.OnEnemyCountChanged += OnEnemyCountChanged;
    }
    
    /// <summary>
    /// 开始同步验证
    /// </summary>
    public void StartSyncValidation()
    {
        if (syncCheckCoroutine != null)
        {
            StopCoroutine(syncCheckCoroutine);
        }
        
        syncCheckCoroutine = StartCoroutine(SyncValidationCoroutine());
        Debug.Log("开始网络同步验证");
    }
    
    /// <summary>
    /// 停止同步验证
    /// </summary>
    public void StopSyncValidation()
    {
        if (syncCheckCoroutine != null)
        {
            StopCoroutine(syncCheckCoroutine);
            syncCheckCoroutine = null;
        }
        
        Debug.Log("停止网络同步验证");
    }
    
    /// <summary>
    /// 同步验证协程
    /// </summary>
    private IEnumerator SyncValidationCoroutine()
    {
        while (true)
        {
            ValidateEnemySync();
            yield return new WaitForSeconds(syncCheckInterval);
        }
    }
    
    /// <summary>
    /// 验证敌人同步状态
    /// </summary>
    private void ValidateEnemySync()
    {
        NetworkEnemy[] allEnemies = FindObjectsOfType<NetworkEnemy>();
        totalEnemies = allEnemies.Length;
        syncedEnemies = 0;
        desyncedEnemies = 0;
        
        foreach (NetworkEnemy enemy in allEnemies)
        {
            ValidateSingleEnemy(enemy);
        }
        
        // 清理已销毁的敌人数据
        CleanupDestroyedEnemies();
        
        if (enableDebugMode)
        {
            LogSyncStatus();
        }
    }
    
    /// <summary>
    /// 验证单个敌人的同步状态
    /// </summary>
    private void ValidateSingleEnemy(NetworkEnemy enemy)
    {
        if (enemy == null || enemy.photonView == null) return;
        
        int viewID = enemy.photonView.ViewID;
        
        // 检查PhotonView配置
        bool isValidPhotonView = ValidatePhotonViewConfig(enemy);
        
        // 检查位置同步
        bool isPositionSynced = ValidatePositionSync(enemy);
        
        // 检查状态同步
        bool isStateSynced = ValidateStateSync(enemy);
        
        // 检查RPC功能
        bool isRPCWorking = ValidateRPCFunctionality(enemy);
        
        // 更新同步信息
        bool isSynced = isValidPhotonView && isPositionSynced && isStateSynced && isRPCWorking;
        
        if (!enemySyncData.ContainsKey(viewID))
        {
            enemySyncData[viewID] = new EnemySyncInfo();
        }
        
        EnemySyncInfo syncInfo = enemySyncData[viewID];
        syncInfo.enemy = enemy;
        syncInfo.lastPosition = enemy.transform.position;
        syncInfo.lastHealth = enemy.currentHealth;
        syncInfo.lastSyncTime = Time.time;
        syncInfo.isSynced = isSynced;
        
        if (isSynced)
        {
            syncedEnemies++;
        }
        else
        {
            desyncedEnemies++;
            
            if (enableDebugMode)
            {
                Debug.LogWarning($"敌人同步异常: {enemy.name} (ViewID: {viewID})");
            }
        }
    }
    
    /// <summary>
    /// 验证PhotonView配置
    /// </summary>
    private bool ValidatePhotonViewConfig(NetworkEnemy enemy)
    {
        PhotonView pv = enemy.photonView;
        
        // 检查ViewID有效性
        if (pv.ViewID <= 0)
        {
            if (enableDebugMode)
                Debug.LogError($"敌人 {enemy.name} 的PhotonView ID无效: {pv.ViewID}");
            return false;
        }
        
        // 检查所有者
        if (!pv.IsMine && !PhotonNetwork.IsMasterClient)
        {
            // 非主机的客户端不应该拥有敌人
            if (pv.Owner != PhotonNetwork.MasterClient)
            {
                if (enableDebugMode)
                    Debug.LogWarning($"敌人 {enemy.name} 的所有者不是主机");
            }
        }
        
        return true;
    }
    
    /// <summary>
    /// 验证位置同步
    /// </summary>
    private bool ValidatePositionSync(NetworkEnemy enemy)
    {
        // 如果是主机拥有的敌人，位置应该由主机控制
        if (enemy.photonView.IsMine)
        {
            return true; // 主机端总是同步的
        }
        
        // 客户端检查位置是否在合理范围内变化
        Vector3 currentPos = enemy.transform.position;
        
        // 简单的位置合理性检查
        if (float.IsNaN(currentPos.x) || float.IsNaN(currentPos.y) || float.IsNaN(currentPos.z))
        {
            if (enableDebugMode)
                Debug.LogError($"敌人 {enemy.name} 位置包含NaN值: {currentPos}");
            return false;
        }
        
        return true;
    }
    
    /// <summary>
    /// 验证状态同步
    /// </summary>
    private bool ValidateStateSync(NetworkEnemy enemy)
    {
        // 检查生命值是否在有效范围内
        if (enemy.currentHealth < 0 || enemy.currentHealth > enemy.maxHealth)
        {
            if (enableDebugMode)
                Debug.LogWarning($"敌人 {enemy.name} 生命值异常: {enemy.currentHealth}/{enemy.maxHealth}");
            return false;
        }
        
        // 检查状态是否合理
        bool enemyIsDead = (enemy.currentHealth <= 0);
        if (enemyIsDead && enemy.currentHealth > 0)
        {
            if (enableDebugMode)
                Debug.LogWarning($"敌人 {enemy.name} 状态不一致: 已死亡但生命值>0");
            return false;
        }
        
        return true;
    }
    
    /// <summary>
    /// 验证RPC功能
    /// </summary>
    private bool ValidateRPCFunctionality(NetworkEnemy enemy)
    {
        // 这里可以添加RPC调用测试
        // 由于不能频繁调用RPC，这里只做基础检查
        
        PhotonView pv = enemy.photonView;
        
        // 检查PhotonView是否可以发送RPC
        if (pv == null)
        {
            return false;
        }
        
        // 检查是否连接到网络
        if (!PhotonNetwork.IsConnected)
        {
            return false;
        }
        
        return true;
    }
    
    /// <summary>
    /// 清理已销毁敌人的数据
    /// </summary>
    private void CleanupDestroyedEnemies()
    {
        List<int> toRemove = new List<int>();
        
        foreach (var kvp in enemySyncData)
        {
            if (kvp.Value.enemy == null)
            {
                toRemove.Add(kvp.Key);
            }
        }
        
        foreach (int viewID in toRemove)
        {
            enemySyncData.Remove(viewID);
        }
    }
    
    /// <summary>
    /// 记录同步状态
    /// </summary>
    private void LogSyncStatus()
    {
        float syncRate = totalEnemies > 0 ? (float)syncedEnemies / totalEnemies * 100f : 100f;
        
        if (syncRate < 90f)
        {
            Debug.LogWarning($"网络同步率低: {syncRate:F1}% ({syncedEnemies}/{totalEnemies})");
        }
        else if (enableDebugMode && Time.frameCount % 300 == 0) // 每5秒记录一次
        {
            Debug.Log($"网络同步正常: {syncRate:F1}% ({syncedEnemies}/{totalEnemies})");
        }
    }
    
    /// <summary>
    /// 处理敌人数量变化事件
    /// </summary>
    private void OnEnemyCountChanged(int roomID, int enemyCount)
    {
        if (enableDebugMode)
        {
            Debug.Log($"房间 {roomID} 敌人数量变化: {enemyCount}");
        }
    }
    
    /// <summary>
    /// 手动触发同步检查
    /// </summary>
    [ContextMenu("立即验证同步")]
    public void ValidateSyncNow()
    {
        ValidateEnemySync();
        Debug.Log($"同步验证完成: {syncedEnemies}/{totalEnemies} 正常");
    }
    
    /// <summary>
    /// 获取同步统计信息
    /// </summary>
    public string GetSyncStats()
    {
        float syncRate = totalEnemies > 0 ? (float)syncedEnemies / totalEnemies * 100f : 100f;
        return $"同步率: {syncRate:F1}% | 总计: {totalEnemies} | 正常: {syncedEnemies} | 异常: {desyncedEnemies}";
    }
    
    /// <summary>
    /// 测试敌人伤害同步
    /// </summary>
    [ContextMenu("测试伤害同步")]
    public void TestDamageSync()
    {
        NetworkEnemy[] enemies = FindObjectsOfType<NetworkEnemy>();
        if (enemies.Length > 0)
        {
            NetworkEnemy testEnemy = enemies[0];
            if (testEnemy != null && testEnemy.currentHealth > 0)
            {
                // 测试伤害RPC
                testEnemy.TakeDamage(1f, PhotonNetwork.LocalPlayer.ActorNumber);
                Debug.Log($"测试对敌人 {testEnemy.name} 造成伤害");
            }
        }
        else
        {
            Debug.Log("场景中没有找到敌人进行测试");
        }
    }
    
    private void OnDestroy()
    {
        RoomEnemyController.OnEnemyCountChanged -= OnEnemyCountChanged;
    }
    
    #if UNITY_EDITOR
    private void OnGUI()
    {
        if (!enableDebugMode) return;
        
        GUILayout.BeginArea(new Rect(10, 10, 300, 150));
        GUILayout.Box("敌人网络同步状态");
        
        GUILayout.Label($"总敌人数: {totalEnemies}");
        GUILayout.Label($"同步正常: {syncedEnemies}");
        GUILayout.Label($"同步异常: {desyncedEnemies}");
        
        float syncRate = totalEnemies > 0 ? (float)syncedEnemies / totalEnemies * 100f : 100f;
        GUILayout.Label($"同步率: {syncRate:F1}%");
        
        if (GUILayout.Button("立即检查"))
        {
            ValidateSyncNow();
        }
        
        if (GUILayout.Button("测试伤害"))
        {
            TestDamageSync();
        }
        
        GUILayout.EndArea();
    }
    #endif
} 