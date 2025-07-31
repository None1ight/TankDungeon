using UnityEngine;
using UnityEditor;
using System.IO;
using Photon.Pun;

public class RoomPrefabConfigTool : EditorWindow
{
    private string prefabPath = "Assets/Resources/Prefabs/Dungeon/Rooms/";
    private EnemyDifficultyConfig defaultConfig;
    private GameObject[] enemyPrefabs;
    private int maxEnemies = 5;
    
    [MenuItem("Tools/Enemy System/Configure Room Prefabs")]
    public static void ShowWindow()
    {
        GetWindow<RoomPrefabConfigTool>("房间预制体配置");
    }
    
    private void OnGUI()
    {
        EditorGUILayout.LabelField("房间预制体敌人系统配置", EditorStyles.boldLabel);
        EditorGUILayout.Space();
        
        // 预制体路径设置
        EditorGUILayout.LabelField("预制体路径:");
        prefabPath = EditorGUILayout.TextField(prefabPath);
        
        // 难度配置
        EditorGUILayout.LabelField("默认难度配置:");
        defaultConfig = EditorGUILayout.ObjectField(defaultConfig, typeof(EnemyDifficultyConfig), false) as EnemyDifficultyConfig;
        
        // 敌人预制体数组 - 手动绘制数组GUI
        EditorGUILayout.LabelField("敌人预制体:");
        DrawEnemyPrefabsArray();
        
        // 最大敌人数量
        maxEnemies = EditorGUILayout.IntField("最大敌人数量:", maxEnemies);
        
        EditorGUILayout.Space();
        
        // 配置按钮
        GUI.enabled = defaultConfig != null && enemyPrefabs != null && enemyPrefabs.Length > 0;
        if (GUILayout.Button("配置所有房间预制体", GUILayout.Height(30)))
        {
            ConfigureAllRoomPrefabs();
        }
        GUI.enabled = true;
        
        // 验证按钮
        if (GUILayout.Button("验证预制体配置"))
        {
            ValidatePrefabConfiguration();
        }
        
        EditorGUILayout.Space();
        
        // 修复PhotonView按钮
        if (GUILayout.Button("修复预制体PhotonView配置", GUILayout.Height(25)))
        {
            FixPhotonViewConfigurations();
        }
        
        EditorGUILayout.Space();
        
        // 验证敌人预制体路径按钮
        if (GUILayout.Button("验证敌人预制体Resources路径", GUILayout.Height(25)))
        {
            ValidateEnemyPrefabPaths();
        }
    }
    
    private void DrawEnemyPrefabsArray()
    {
        EditorGUI.indentLevel++;
        
        // 显示数组大小控制
        int newSize = EditorGUILayout.IntField("数组大小:", enemyPrefabs?.Length ?? 0);
        
        // 调整数组大小
        if (newSize != (enemyPrefabs?.Length ?? 0))
        {
            System.Array.Resize(ref enemyPrefabs, newSize);
        }
        
        // 确保数组不为null
        if (enemyPrefabs == null)
        {
            enemyPrefabs = new GameObject[0];
        }
        
        // 绘制每个数组元素
        for (int i = 0; i < enemyPrefabs.Length; i++)
        {
            enemyPrefabs[i] = EditorGUILayout.ObjectField($"元素 {i}:", enemyPrefabs[i], typeof(GameObject), false) as GameObject;
        }
        
        EditorGUI.indentLevel--;
        
        // 显示当前配置的预制体信息
        if (enemyPrefabs != null && enemyPrefabs.Length > 0)
        {
            EditorGUILayout.HelpBox($"已配置 {enemyPrefabs.Length} 个敌人预制体", MessageType.Info);
        }
        else
        {
            EditorGUILayout.HelpBox("请至少添加一个敌人预制体", MessageType.Warning);
        }
    }
    
    private void ConfigureAllRoomPrefabs()
    {
        if (!Directory.Exists(prefabPath))
        {
            Debug.LogError($"预制体路径不存在: {prefabPath}");
            return;
        }
        
        string[] prefabFiles = Directory.GetFiles(prefabPath, "*.prefab");
        int configuredCount = 0;
        
        foreach (string prefabFile in prefabFiles)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabFile);
            if (prefab != null && ConfigureSinglePrefab(prefab, prefabFile))
            {
                configuredCount++;
            }
        }
        
        Debug.Log($"✅ 成功配置 {configuredCount} 个房间预制体");
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
    }
    
    private bool ConfigureSinglePrefab(GameObject prefab, string prefabPath)
    {
        // 检查是否有DungeonRoom组件
        DungeonRoom dungeonRoom = prefab.GetComponent<DungeonRoom>();
        if (dungeonRoom == null)
        {
            Debug.LogWarning($"预制体 {prefab.name} 没有 DungeonRoom 组件，跳过配置");
            return false;
        }
        
        // 开始编辑预制体
        string assetPath = AssetDatabase.GetAssetPath(prefab);
        GameObject prefabContents = PrefabUtility.LoadPrefabContents(assetPath);
        
        try
        {
            // 添加或获取 RoomEnemyController
            RoomEnemyController roomController = prefabContents.GetComponent<RoomEnemyController>();
            if (roomController == null)
            {
                roomController = prefabContents.AddComponent<RoomEnemyController>();
                Debug.Log($"为 {prefab.name} 添加了 RoomEnemyController");
            }
            
            // 添加或配置 PhotonView
            PhotonView photonView = prefabContents.GetComponent<PhotonView>();
            if (photonView == null)
            {
                photonView = prefabContents.AddComponent<PhotonView>();
                Debug.Log($"为 {prefab.name} 添加了 PhotonView");
            }
            
            // 配置 PhotonView
            photonView.ViewID = 0; // 动态分配
            photonView.Synchronization = ViewSynchronization.UnreliableOnChange;
            
            // 配置 RoomEnemyController
            ConfigureRoomEnemyController(roomController, prefabContents);
            
            // 保存预制体
            PrefabUtility.SaveAsPrefabAsset(prefabContents, assetPath);
            Debug.Log($"✅ 成功配置预制体: {prefab.name}");
            
            return true;
        }
        catch (System.Exception e)
        {
            Debug.LogError($"配置预制体 {prefab.name} 时出错: {e.Message}");
            return false;
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(prefabContents);
        }
    }
    
    private void ConfigureRoomEnemyController(RoomEnemyController controller, GameObject prefabRoot)
    {
        // 设置基本配置
        controller.maxEnemies = maxEnemies;
        controller.difficultyConfig = defaultConfig;
        
        // 设置敌人预制体
        if (enemyPrefabs != null && enemyPrefabs.Length > 0)
        {
            controller.enemyPrefabs = enemyPrefabs;
        }
        
        // 查找或创建生成点
        SetupSpawnPoints(controller, prefabRoot);
        
        Debug.Log($"配置 RoomEnemyController: 最大敌人={maxEnemies}, 预制体数量={enemyPrefabs?.Length ?? 0}");
    }
    
    private void SetupSpawnPoints(RoomEnemyController controller, GameObject prefabRoot)
    {
        // 查找现有的生成点
        Transform spawnParent = prefabRoot.transform.Find("SpawnPoints");
        
        if (spawnParent == null)
        {
            // 创建生成点父对象
            GameObject spawnPointsParent = new GameObject("SpawnPoints");
            spawnPointsParent.transform.SetParent(prefabRoot.transform);
            spawnParent = spawnPointsParent.transform;
            
            // 创建默认生成点
            for (int i = 0; i < 4; i++)
            {
                GameObject spawnPoint = new GameObject($"SpawnPoint_{i}");
                spawnPoint.transform.SetParent(spawnParent);
                
                // 设置生成点位置（简单的四角分布）
                Vector3 offset = Vector3.zero;
                switch (i)
                {
                    case 0: offset = new Vector3(-3, 3, 0); break;
                    case 1: offset = new Vector3(3, 3, 0); break;
                    case 2: offset = new Vector3(-3, -3, 0); break;
                    case 3: offset = new Vector3(3, -3, 0); break;
                }
                spawnPoint.transform.localPosition = offset;
            }
        }
        
        // 获取所有生成点
        Transform[] spawnPoints = new Transform[spawnParent.childCount];
        for (int i = 0; i < spawnParent.childCount; i++)
        {
            spawnPoints[i] = spawnParent.GetChild(i);
        }
        
        controller.spawnPoints = spawnPoints;
    }
    
    private void ValidatePrefabConfiguration()
    {
        string[] prefabFiles = Directory.GetFiles(prefabPath, "*.prefab");
        int validCount = 0;
        int totalCount = 0;
        
        foreach (string prefabFile in prefabFiles)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabFile);
            if (prefab != null)
            {
                totalCount++;
                
                DungeonRoom dungeonRoom = prefab.GetComponent<DungeonRoom>();
                RoomEnemyController roomController = prefab.GetComponent<RoomEnemyController>();
                PhotonView photonView = prefab.GetComponent<PhotonView>();
                
                if (dungeonRoom != null && roomController != null && photonView != null)
                {
                    validCount++;
                    Debug.Log($"✅ {prefab.name}: 配置完整");
                }
                else
                {
                    Debug.LogWarning($"⚠️ {prefab.name}: 配置不完整 - DungeonRoom:{dungeonRoom != null}, RoomController:{roomController != null}, PhotonView:{photonView != null}");
                }
            }
        }
        
        Debug.Log($"📊 验证完成: {validCount}/{totalCount} 个预制体配置正确");
    }
    
    private void FixPhotonViewConfigurations()
    {
        string[] prefabFiles = Directory.GetFiles(prefabPath, "*.prefab");
        int fixedCount = 0;
        
        foreach (string prefabFile in prefabFiles)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabFile);
            if (prefab != null && FixSinglePrefabPhotonView(prefab))
            {
                fixedCount++;
            }
        }
        
        Debug.Log($"✅ 修复了 {fixedCount} 个预制体的PhotonView配置");
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
    }
    
    private bool FixSinglePrefabPhotonView(GameObject prefab)
    {
        // 检查是否有DungeonRoom组件
        DungeonRoom dungeonRoom = prefab.GetComponent<DungeonRoom>();
        if (dungeonRoom == null)
        {
            return false;
        }
        
        // 开始编辑预制体
        string assetPath = AssetDatabase.GetAssetPath(prefab);
        GameObject prefabContents = PrefabUtility.LoadPrefabContents(assetPath);
        
        try
        {
            PhotonView photonView = prefabContents.GetComponent<PhotonView>();
            if (photonView != null)
            {
                // 重置PhotonView配置
                photonView.ViewID = 0; // 动态分配
                photonView.Synchronization = ViewSynchronization.UnreliableOnChange;
                photonView.enabled = true;
                
                // 确保观察的组件列表正确
                photonView.ObservedComponents.Clear();
                RoomEnemyController roomController = prefabContents.GetComponent<RoomEnemyController>();
                if (roomController != null)
                {
                    photonView.ObservedComponents.Add(roomController);
                }
                
                // 保存预制体
                PrefabUtility.SaveAsPrefabAsset(prefabContents, assetPath);
                Debug.Log($"✅ 修复预制体PhotonView: {prefab.name}");
                
                return true;
            }
        }
        catch (System.Exception e)
        {
            Debug.LogError($"修复预制体 {prefab.name} PhotonView时出错: {e.Message}");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(prefabContents);
        }
        
        return false;
    }
    
    private void ValidateEnemyPrefabPaths()
    {
        if (enemyPrefabs == null || enemyPrefabs.Length == 0)
        {
            Debug.LogWarning("没有配置敌人预制体，请先添加敌人预制体");
            return;
        }
        
        Debug.Log("=== 验证敌人预制体Resources路径 ===");
        
        int validCount = 0;
        int totalCount = enemyPrefabs.Length;
        
        foreach (GameObject enemyPrefab in enemyPrefabs)
        {
            if (enemyPrefab == null)
            {
                Debug.LogWarning("发现空的敌人预制体引用");
                continue;
            }
            
            string assetPath = AssetDatabase.GetAssetPath(enemyPrefab);
            if (string.IsNullOrEmpty(assetPath))
            {
                Debug.LogError($"无法获取预制体路径: {enemyPrefab.name}");
                continue;
            }
            
            // 检查是否在Resources文件夹中
            int resourcesIndex = assetPath.IndexOf("Resources/");
            if (resourcesIndex == -1)
            {
                Debug.LogError($"❌ {enemyPrefab.name}: 不在Resources文件夹中！路径: {assetPath}");
                Debug.LogError($"   请将预制体移动到 Assets/Resources/ 下的任意文件夹中");
                continue;
            }
            
            // 提取Resources路径
            string resourcePath = assetPath.Substring(resourcesIndex + "Resources/".Length);
            if (resourcePath.EndsWith(".prefab"))
            {
                resourcePath = resourcePath.Substring(0, resourcePath.Length - ".prefab".Length);
            }
            
            // 测试能否加载
            GameObject testLoad = Resources.Load<GameObject>(resourcePath);
            if (testLoad != null)
            {
                Debug.Log($"✅ {enemyPrefab.name}: Resources路径正确 → {resourcePath}");
                validCount++;
            }
            else
            {
                Debug.LogError($"❌ {enemyPrefab.name}: 无法通过Resources.Load加载！路径: {resourcePath}");
            }
        }
        
        Debug.Log($"📊 验证完成: {validCount}/{totalCount} 个敌人预制体路径正确");
        
        if (validCount < totalCount)
        {
            Debug.LogWarning("请修复上述路径问题后重新测试");
        }
        else
        {
            Debug.Log("🎉 所有敌人预制体路径验证通过！");
        }
    }
}