using UnityEngine;
using UnityEditor;
using System.Collections.Generic;
using System.Linq;
using Photon.Pun;

#if UNITY_EDITOR
/// <summary>
/// 敌人系统部署工具 - 自动化迁移到新的敌人系统
/// </summary>
public class EnemySystemDeploymentTool : EditorWindow
{
    private Vector2 scrollPosition;
    private EnemyDifficultyConfig defaultConfig;
    private bool showAdvancedOptions = false;
    private bool autoDeleteOldFiles = true;
    private bool backupBeforeDeployment = true;
    
    private List<DungeonRoom> foundRooms = new List<DungeonRoom>();
    
    [MenuItem("Tools/Enemy System/Deploy New System")]
    public static void ShowWindow()
    {
        GetWindow<EnemySystemDeploymentTool>("敌人系统部署工具");
    }
    
    private void OnGUI()
    {
        scrollPosition = EditorGUILayout.BeginScrollView(scrollPosition);
        
        EditorGUILayout.LabelField("敌人系统部署工具", EditorStyles.boldLabel);
        EditorGUILayout.Space();
        
        // 步骤1：配置检查
        DrawConfigurationSection();
        
        EditorGUILayout.Space();
        
        // 步骤2：扫描现有系统
        DrawScanSection();
        
        EditorGUILayout.Space();
        
        // 步骤3：部署选项
        DrawDeploymentOptions();
        
        EditorGUILayout.Space();
        
        // 步骤4：执行部署
        DrawDeploymentSection();
        
        EditorGUILayout.EndScrollView();
    }
    
    private void DrawConfigurationSection()
    {
        EditorGUILayout.LabelField("步骤1: 难度配置", EditorStyles.boldLabel);
        
        defaultConfig = (EnemyDifficultyConfig)EditorGUILayout.ObjectField(
            "默认难度配置", defaultConfig, typeof(EnemyDifficultyConfig), false);
        
        if (defaultConfig == null)
        {
            EditorGUILayout.HelpBox("请先创建 EnemyDifficultyConfig 资源文件", MessageType.Warning);
            
            if (GUILayout.Button("创建默认难度配置"))
            {
                CreateDefaultDifficultyConfig();
            }
        }
        else
        {
            EditorGUILayout.HelpBox("难度配置已准备就绪", MessageType.Info);
        }
    }
    
    private void DrawScanSection()
    {
        EditorGUILayout.LabelField("步骤2: 扫描现有系统", EditorStyles.boldLabel);
        
        if (GUILayout.Button("扫描场景中的敌人系统"))
        {
            ScanExistingSystem();
        }
        
        if (foundRooms.Count > 0)
        {
            EditorGUILayout.LabelField($"发现 {foundRooms.Count} 个房间");
            
            showAdvancedOptions = EditorGUILayout.Foldout(showAdvancedOptions, "详细信息");
            if (showAdvancedOptions)
            {
                EditorGUI.indentLevel++;
                
                EditorGUILayout.LabelField("房间列表:");
                foreach (var room in foundRooms)
                {
                    EditorGUILayout.LabelField($"  - {room.roomName} (ID: {room.roomID})");
                }
                
                EditorGUI.indentLevel--;
            }
        }
    }
    
    private void DrawDeploymentOptions()
    {
        EditorGUILayout.LabelField("步骤3: 部署选项", EditorStyles.boldLabel);
        
        backupBeforeDeployment = EditorGUILayout.Toggle("部署前备份场景", backupBeforeDeployment);
        autoDeleteOldFiles = EditorGUILayout.Toggle("自动删除旧系统文件", autoDeleteOldFiles);
        
        EditorGUILayout.HelpBox(
            "部署将会:\n" +
            "• 为每个DungeonRoom添加RoomEnemyController组件\n" +
            "• 配置敌人预制体和生成点\n" +
            "• 设置难度配置\n" +
            "• 标记旧组件为过时\n" +
            "• 验证网络同步配置",
            MessageType.Info);
    }
    
    private void DrawDeploymentSection()
    {
        EditorGUILayout.LabelField("步骤4: 执行部署", EditorStyles.boldLabel);
        
        GUI.enabled = defaultConfig != null && foundRooms.Count > 0;
        
        if (GUILayout.Button("开始部署新敌人系统", GUILayout.Height(30)))
        {
            if (EditorUtility.DisplayDialog("确认部署", 
                "这将修改场景中的敌人系统，建议先备份项目。是否继续？", 
                "是", "取消"))
            {
                DeployNewSystem();
            }
        }
        
        GUI.enabled = true;
        
        EditorGUILayout.Space();
        
        if (GUILayout.Button("验证现有部署"))
        {
            ValidateDeployment();
        }
    }
    
    private void CreateDefaultDifficultyConfig()
    {
        string path = "Assets/Scripts/Enemy/DefaultEnemyDifficulty.asset";
        
        EnemyDifficultyConfig config = CreateInstance<EnemyDifficultyConfig>();
        config.currentLevel = 1;
        config.healthMultiplier = 1f;
        config.damageMultiplier = 1f;
        config.speedMultiplier = 1f;
        config.spawnRateMultiplier = 1f;
        config.dropRateMultiplier = 1f;
        
        AssetDatabase.CreateAsset(config, path);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        
        defaultConfig = config;
        
        Debug.Log($"创建默认难度配置: {path}");
    }
    
    private void ScanExistingSystem()
    {
        foundRooms.Clear();
        
        // 扫描所有DungeonRoom
        foundRooms = FindObjectsOfType<DungeonRoom>().ToList();
        
        Debug.Log($"扫描完成: {foundRooms.Count} 房间");
    }
    
    private void DeployNewSystem()
    {
        if (backupBeforeDeployment)
        {
            string scenePath = UnityEngine.SceneManagement.SceneManager.GetActiveScene().path;
            string backupPath = scenePath.Replace(".unity", "_backup.unity");
            AssetDatabase.CopyAsset(scenePath, backupPath);
            Debug.Log($"场景已备份到: {backupPath}");
        }
        
        int deployedCount = 0;
        
        foreach (DungeonRoom room in foundRooms)
        {
            if (DeployRoomEnemyController(room))
            {
                deployedCount++;
            }
        }
        
        // 清理旧系统文件
        if (autoDeleteOldFiles)
        {
            CleanupOldSystem();
        }
        
        // 设置EnemyManager的全局配置
        SetupEnemyManager();
        
        EditorUtility.SetDirty(null);
        Debug.Log($"部署完成! 成功配置 {deployedCount} 个房间的敌人系统");
        
        // 验证部署结果
        ValidateDeployment();
    }
    
    private bool DeployRoomEnemyController(DungeonRoom room)
    {
        try
        {
            // 检查是否已有RoomEnemyController
            RoomEnemyController controller = room.GetComponent<RoomEnemyController>();
            if (controller == null)
            {
                controller = room.gameObject.AddComponent<RoomEnemyController>();
            }
            
            // 配置基本属性
            controller.roomID = room.roomID;
            controller.difficultyConfig = defaultConfig;
            
            // 设置房间类型
            if (room.isStartRoom)
                controller.roomType = RoomEnemyController.RoomType.Start;
            else if (room.isBossRoom)
                controller.roomType = RoomEnemyController.RoomType.Boss;
            else if (room.isEndRoom)
                controller.roomType = RoomEnemyController.RoomType.End;
            else
                controller.roomType = RoomEnemyController.RoomType.Normal;
            
            // 确保有PhotonView
            PhotonView photonView = controller.GetComponent<PhotonView>();
            if (photonView == null)
            {
                photonView = controller.gameObject.AddComponent<PhotonView>();
                photonView.Synchronization = ViewSynchronization.UnreliableOnChange;
                // PUN2中使用ObservedComponents列表
                photonView.ObservedComponents = new List<Component>();
            }
            
            // 设置房间引用
            room.roomEnemyController = controller;
            
            EditorUtility.SetDirty(room);
            EditorUtility.SetDirty(controller);
            
            Debug.Log($"成功部署房间 {room.roomID} ({room.roomName})");
            return true;
        }
        catch (System.Exception e)
        {
            Debug.LogError($"部署房间 {room.roomID} 失败: {e.Message}");
            return false;
        }
    }
    
    private void CleanupOldSystem()
    {
        // 删除RoomEnemySetup组件
        // This method is no longer needed as RoomEnemySetup is removed.
        // Keeping it for now in case it's called elsewhere or for future use.
        Debug.Log("CleanupOldSystem is no longer needed as RoomEnemySetup is removed.");
    }
    
    private void SetupEnemyManager()
    {
        EnemyManager manager = FindObjectOfType<EnemyManager>();
        if (manager != null)
        {
            manager.globalDifficultyConfig = defaultConfig;
            EditorUtility.SetDirty(manager);
            Debug.Log("配置EnemyManager全局难度");
        }
    }
    
    private void ValidateDeployment()
    {
        int validRooms = 0;
        int totalRooms = 0;
        List<string> issues = new List<string>();
        
        RoomEnemyController[] controllers = FindObjectsOfType<RoomEnemyController>();
        
        foreach (RoomEnemyController controller in controllers)
        {
            totalRooms++;
            bool isValid = true;
            
            if (controller.difficultyConfig == null)
            {
                issues.Add($"房间 {controller.roomID}: 缺少难度配置");
                isValid = false;
            }
            
            if (controller.enemyPrefabs == null || controller.enemyPrefabs.Length == 0)
            {
                issues.Add($"房间 {controller.roomID}: 缺少敌人预制体");
                isValid = false;
            }
            
            if (controller.spawnPoints == null || controller.spawnPoints.Length == 0)
            {
                issues.Add($"房间 {controller.roomID}: 缺少生成点");
                isValid = false;
            }
            
            PhotonView pv = controller.GetComponent<PhotonView>();
            if (pv == null)
            {
                issues.Add($"房间 {controller.roomID}: 缺少PhotonView组件");
                isValid = false;
            }
            
            if (isValid) validRooms++;
        }
        
        // 检查EnemyManager
        EnemyManager manager = FindObjectOfType<EnemyManager>();
        if (manager == null)
        {
            issues.Add("场景中缺少EnemyManager");
        }
        else if (manager.globalDifficultyConfig == null)
        {
            issues.Add("EnemyManager缺少全局难度配置");
        }
        
        string resultMessage = $"验证完成: {validRooms}/{totalRooms} 房间配置正确";
        
        if (issues.Count > 0)
        {
            resultMessage += "\n发现问题:\n" + string.Join("\n", issues);
            Debug.LogWarning(resultMessage);
            EditorUtility.DisplayDialog("验证结果", resultMessage, "确定");
        }
        else
        {
            resultMessage += "\n所有配置正确!";
            Debug.Log(resultMessage);
            EditorUtility.DisplayDialog("验证结果", resultMessage, "确定");
        }
    }
}
#endif 