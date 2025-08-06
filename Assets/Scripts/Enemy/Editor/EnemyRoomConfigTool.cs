#if UNITY_EDITOR
using UnityEngine;
using UnityEditor;
using System.Collections.Generic;
using System.Linq;
using Photon.Pun;

/// <summary>
/// 敌人房间配置工具 - 用于快速配置敌人预制体在房间中的生成
/// </summary>
public class EnemyRoomConfigTool : EditorWindow
{
    [MenuItem("Tools/敌人房间配置工具")]
    public static void ShowWindow()
    {
        EnemyRoomConfigTool window = GetWindow<EnemyRoomConfigTool>("敌人房间配置工具");
        window.minSize = new Vector2(600, 800);
        window.Show();
    }

    // 工具状态
    private Vector2 scrollPosition;
    private int selectedTabIndex = 0;
    private string[] tabNames = { "批量配置", "单个房间", "预制体管理", "房间预制体", "模板系统" };

    // 批量配置
    private RoomEnemyController[] allRoomControllers;
    private bool[] selectedRooms;
    private GameObject[] selectedEnemyPrefabs = new GameObject[5];
    private int batchMaxEnemies = 5;
    private float batchSpawnDelay = 1f;
    private float batchSpawnInterval = 3f;
    private EnemyDifficultyConfig batchDifficultyConfig;
    
    // 房间预制体管理
    private List<GameObject> availableRoomPrefabs = new List<GameObject>();
    private string roomPrefabPath = "Assets/Resources/Prefabs/Dungeon/Rooms/";
    private Vector2 roomPrefabScrollPosition;

    // 单个房间配置
    private RoomEnemyController selectedRoomController;
    private bool showSpawnPoints = true;
    private bool showEnemyPrefabs = true;
    private bool showDifficultySettings = true;

    // 预制体管理
    private List<GameObject> availableEnemyPrefabs = new List<GameObject>();
    private string enemyPrefabSearchPath = "Assets/Prefabs/Enemies";
    private Vector2 prefabScrollPosition;

    // 模板系统
    private List<EnemySpawnTemplate> spawnTemplates = new List<EnemySpawnTemplate>();
    private int selectedTemplateIndex = 0;
    private bool showTemplateEditor = false;

    private void OnEnable()
    {
        RefreshRoomControllers();
        RefreshEnemyPrefabs();
        RefreshRoomPrefabs();
        LoadSpawnTemplates();
    }

    private void OnGUI()
    {
        EditorGUILayout.BeginVertical();
        
        // 标题
        EditorGUILayout.Space();
        EditorGUILayout.LabelField("敌人房间配置工具", EditorStyles.boldLabel);
        EditorGUILayout.LabelField("快速配置敌人预制体在房间中的生成设置", EditorStyles.helpBox);
        EditorGUILayout.Space();

        // 标签页
        selectedTabIndex = GUILayout.Toolbar(selectedTabIndex, tabNames);
        EditorGUILayout.Space();

        scrollPosition = EditorGUILayout.BeginScrollView(scrollPosition);

        switch (selectedTabIndex)
        {
            case 0:
                DrawBatchConfigTab();
                break;
            case 1:
                DrawSingleRoomTab();
                break;
            case 2:
                DrawPrefabManagementTab();
                break;
            case 3:
                DrawRoomPrefabManagementTab();
                break;
            case 4:
                DrawTemplateSystemTab();
                break;
        }

        EditorGUILayout.EndScrollView();
        EditorGUILayout.EndVertical();
    }

    #region 批量配置标签页

    private void DrawBatchConfigTab()
    {
        EditorGUILayout.LabelField("批量配置房间敌人", EditorStyles.boldLabel);
        EditorGUILayout.Space();

        // 刷新按钮
        if (GUILayout.Button("刷新房间列表"))
        {
            RefreshRoomControllers();
        }

        if (allRoomControllers == null || allRoomControllers.Length == 0)
        {
            EditorGUILayout.HelpBox("场景中没有找到RoomEnemyController组件", MessageType.Warning);
            return;
        }

        EditorGUILayout.Space();

        // 房间选择
        EditorGUILayout.LabelField($"选择要配置的房间 (共{allRoomControllers.Length}个):", EditorStyles.boldLabel);
        
        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("全选"))
        {
            for (int i = 0; i < selectedRooms.Length; i++)
                selectedRooms[i] = true;
        }
        if (GUILayout.Button("全不选"))
        {
            for (int i = 0; i < selectedRooms.Length; i++)
                selectedRooms[i] = false;
        }
        if (GUILayout.Button("反选"))
        {
            for (int i = 0; i < selectedRooms.Length; i++)
                selectedRooms[i] = !selectedRooms[i];
        }
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.Space();

        // 房间列表
        for (int i = 0; i < allRoomControllers.Length; i++)
        {
            if (allRoomControllers[i] == null) continue;

            EditorGUILayout.BeginHorizontal();
            selectedRooms[i] = EditorGUILayout.Toggle(selectedRooms[i], GUILayout.Width(20));
            
            string roomInfo = $"{allRoomControllers[i].name} (ID: {allRoomControllers[i].roomID}, 类型: {allRoomControllers[i].roomType})";
            EditorGUILayout.LabelField(roomInfo);
            
            if (GUILayout.Button("选中", GUILayout.Width(50)))
            {
                Selection.activeGameObject = allRoomControllers[i].gameObject;
                SceneView.FrameLastActiveSceneView();
            }
            EditorGUILayout.EndHorizontal();
        }

        EditorGUILayout.Space();

        // 批量配置设置
        EditorGUILayout.LabelField("批量配置设置:", EditorStyles.boldLabel);
        
        batchMaxEnemies = EditorGUILayout.IntField("最大敌人数量", batchMaxEnemies);
        batchSpawnDelay = EditorGUILayout.FloatField("生成延迟", batchSpawnDelay);
        batchSpawnInterval = EditorGUILayout.FloatField("生成间隔", batchSpawnInterval);
        
        EditorGUILayout.Space();
        EditorGUILayout.LabelField("敌人预制体 (最多5个):");
        for (int i = 0; i < selectedEnemyPrefabs.Length; i++)
        {
            selectedEnemyPrefabs[i] = (GameObject)EditorGUILayout.ObjectField($"预制体 {i + 1}", selectedEnemyPrefabs[i], typeof(GameObject), false);
        }

        EditorGUILayout.Space();
        batchDifficultyConfig = (EnemyDifficultyConfig)EditorGUILayout.ObjectField("难度配置", batchDifficultyConfig, typeof(EnemyDifficultyConfig), false);

        EditorGUILayout.Space();

        // 应用按钮
        GUI.enabled = selectedRooms != null && selectedRooms.Any(x => x);
        if (GUILayout.Button("应用配置到选中房间", GUILayout.Height(30)))
        {
            ApplyBatchConfiguration();
        }
        GUI.enabled = true;
    }

    private void ApplyBatchConfiguration()
    {
        int configuredCount = 0;
        var validPrefabs = selectedEnemyPrefabs.Where(p => p != null).ToArray();

        for (int i = 0; i < allRoomControllers.Length; i++)
        {
            if (selectedRooms[i] && allRoomControllers[i] != null)
            {
                var controller = allRoomControllers[i];
                
                // 应用配置
                controller.maxEnemies = batchMaxEnemies;
                controller.spawnDelay = batchSpawnDelay;
                controller.spawnInterval = batchSpawnInterval;
                controller.enemyPrefabs = validPrefabs;
                
                if (batchDifficultyConfig != null)
                {
                    controller.difficultyConfig = batchDifficultyConfig;
                }

                // 标记为脏数据
                EditorUtility.SetDirty(controller);
                configuredCount++;
            }
        }

        EditorUtility.DisplayDialog("批量配置完成", $"成功配置了 {configuredCount} 个房间", "确定");
        Debug.Log($"批量配置完成：配置了 {configuredCount} 个房间的敌人生成设置");
    }

    #endregion

    #region 单个房间标签页

    private void DrawSingleRoomTab()
    {
        EditorGUILayout.LabelField("单个房间详细配置", EditorStyles.boldLabel);
        EditorGUILayout.Space();

        // 房间选择
        selectedRoomController = (RoomEnemyController)EditorGUILayout.ObjectField("选择房间控制器", selectedRoomController, typeof(RoomEnemyController), true);

        if (selectedRoomController == null)
        {
            EditorGUILayout.HelpBox("请选择一个RoomEnemyController来进行配置", MessageType.Info);
            return;
        }

        EditorGUILayout.Space();

        // 房间信息
        EditorGUILayout.LabelField("房间信息:", EditorStyles.boldLabel);
        EditorGUI.BeginDisabledGroup(true);
        EditorGUILayout.TextField("房间名称", selectedRoomController.name);
        EditorGUILayout.IntField("房间ID", selectedRoomController.roomID);
        EditorGUILayout.EnumPopup("房间类型", selectedRoomController.roomType);
        EditorGUI.EndDisabledGroup();

        EditorGUILayout.Space();

        // 基础设置
        EditorGUILayout.LabelField("基础设置:", EditorStyles.boldLabel);
        selectedRoomController.maxEnemies = EditorGUILayout.IntField("最大敌人数量", selectedRoomController.maxEnemies);
        selectedRoomController.spawnDelay = EditorGUILayout.FloatField("生成延迟", selectedRoomController.spawnDelay);
        selectedRoomController.spawnInterval = EditorGUILayout.FloatField("生成间隔", selectedRoomController.spawnInterval);

        EditorGUILayout.Space();

        // 生成点管理
        showSpawnPoints = EditorGUILayout.Foldout(showSpawnPoints, "生成点管理");
        if (showSpawnPoints)
        {
            EditorGUI.indentLevel++;
            
            if (selectedRoomController.spawnPoints == null)
            {
                selectedRoomController.spawnPoints = new Transform[0];
            }

            int spawnPointCount = EditorGUILayout.IntField("生成点数量", selectedRoomController.spawnPoints.Length);
            if (spawnPointCount != selectedRoomController.spawnPoints.Length)
            {
                System.Array.Resize(ref selectedRoomController.spawnPoints, spawnPointCount);
            }

            for (int i = 0; i < selectedRoomController.spawnPoints.Length; i++)
            {
                EditorGUILayout.BeginHorizontal();
                selectedRoomController.spawnPoints[i] = (Transform)EditorGUILayout.ObjectField($"生成点 {i + 1}", selectedRoomController.spawnPoints[i], typeof(Transform), true);
                
                if (GUILayout.Button("创建", GUILayout.Width(50)))
                {
                    CreateSpawnPoint(selectedRoomController, i);
                }
                EditorGUILayout.EndHorizontal();
            }
            
            EditorGUI.indentLevel--;
        }

        EditorGUILayout.Space();

        // 敌人预制体管理
        showEnemyPrefabs = EditorGUILayout.Foldout(showEnemyPrefabs, "敌人预制体管理");
        if (showEnemyPrefabs)
        {
            EditorGUI.indentLevel++;
            
            if (selectedRoomController.enemyPrefabs == null)
            {
                selectedRoomController.enemyPrefabs = new GameObject[0];
            }

            int prefabCount = EditorGUILayout.IntField("预制体数量", selectedRoomController.enemyPrefabs.Length);
            if (prefabCount != selectedRoomController.enemyPrefabs.Length)
            {
                System.Array.Resize(ref selectedRoomController.enemyPrefabs, prefabCount);
            }

            for (int i = 0; i < selectedRoomController.enemyPrefabs.Length; i++)
            {
                selectedRoomController.enemyPrefabs[i] = (GameObject)EditorGUILayout.ObjectField($"敌人预制体 {i + 1}", selectedRoomController.enemyPrefabs[i], typeof(GameObject), false);
            }
            
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("快速添加:");
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("添加可用预制体"))
            {
                ShowEnemyPrefabSelector(selectedRoomController);
            }
            if (GUILayout.Button("清空预制体"))
            {
                selectedRoomController.enemyPrefabs = new GameObject[0];
            }
            EditorGUILayout.EndHorizontal();
            
            EditorGUI.indentLevel--;
        }

        EditorGUILayout.Space();

        // 难度设置
        showDifficultySettings = EditorGUILayout.Foldout(showDifficultySettings, "难度设置");
        if (showDifficultySettings)
        {
            EditorGUI.indentLevel++;
            selectedRoomController.difficultyConfig = (EnemyDifficultyConfig)EditorGUILayout.ObjectField("难度配置", selectedRoomController.difficultyConfig, typeof(EnemyDifficultyConfig), false);
            
            if (selectedRoomController.difficultyConfig == null)
            {
                EditorGUILayout.HelpBox("建议设置难度配置以获得更好的敌人生成控制", MessageType.Warning);
                if (GUILayout.Button("创建默认难度配置"))
                {
                    CreateDefaultDifficultyConfig(selectedRoomController);
                }
            }
            EditorGUI.indentLevel--;
        }

        EditorGUILayout.Space();

        // 操作按钮
        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("保存配置"))
        {
            EditorUtility.SetDirty(selectedRoomController);
            Debug.Log($"已保存房间 {selectedRoomController.name} 的配置");
        }
        if (GUILayout.Button("重置为默认"))
        {
            ResetRoomToDefault(selectedRoomController);
        }
        EditorGUILayout.EndHorizontal();
    }

    #endregion

    #region 预制体管理标签页

    private void DrawPrefabManagementTab()
    {
        EditorGUILayout.LabelField("敌人预制体管理", EditorStyles.boldLabel);
        EditorGUILayout.Space();

        // 搜索路径
        EditorGUILayout.BeginHorizontal();
        enemyPrefabSearchPath = EditorGUILayout.TextField("搜索路径", enemyPrefabSearchPath);
        if (GUILayout.Button("浏览", GUILayout.Width(60)))
        {
            string path = EditorUtility.OpenFolderPanel("选择敌人预制体文件夹", enemyPrefabSearchPath, "");
            if (!string.IsNullOrEmpty(path))
            {
                enemyPrefabSearchPath = "Assets" + path.Substring(Application.dataPath.Length);
            }
        }
        if (GUILayout.Button("刷新", GUILayout.Width(60)))
        {
            RefreshEnemyPrefabs();
        }
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.Space();

        // 预制体列表
        EditorGUILayout.LabelField($"找到的敌人预制体 ({availableEnemyPrefabs.Count}):", EditorStyles.boldLabel);
        
        prefabScrollPosition = EditorGUILayout.BeginScrollView(prefabScrollPosition, GUILayout.Height(300));
        
        for (int i = 0; i < availableEnemyPrefabs.Count; i++)
        {
            if (availableEnemyPrefabs[i] == null) continue;

            EditorGUILayout.BeginHorizontal();
            
            // 预制体图标和名称
            EditorGUILayout.ObjectField(availableEnemyPrefabs[i], typeof(GameObject), false, GUILayout.Width(200));
            
            // 预制体信息
            var networkEnemy = availableEnemyPrefabs[i].GetComponent<NetworkEnemy>();
            if (networkEnemy != null)
            {
                EditorGUILayout.LabelField($"类型: {networkEnemy.enemyType}", GUILayout.Width(100));
                EditorGUILayout.LabelField($"血量: {networkEnemy.maxHealth}", GUILayout.Width(80));
                EditorGUILayout.LabelField($"伤害: {networkEnemy.attackDamage}", GUILayout.Width(80));
            }
            else
            {
                EditorGUILayout.LabelField("无NetworkEnemy组件", GUILayout.Width(150));
            }
            
            // 操作按钮
            if (GUILayout.Button("选中", GUILayout.Width(50)))
            {
                Selection.activeObject = availableEnemyPrefabs[i];
                EditorGUIUtility.PingObject(availableEnemyPrefabs[i]);
            }
            
            EditorGUILayout.EndHorizontal();
        }
        
        EditorGUILayout.EndScrollView();

        EditorGUILayout.Space();

        // 预制体验证
        if (GUILayout.Button("验证所有预制体"))
        {
            ValidateEnemyPrefabs();
        }
    }

    #endregion

    #region 模板系统标签页

    private void DrawTemplateSystemTab()
    {
        EditorGUILayout.LabelField("敌人生成模板系统", EditorStyles.boldLabel);
        EditorGUILayout.Space();

        // 模板列表
        EditorGUILayout.LabelField("可用模板:", EditorStyles.boldLabel);
        
        if (spawnTemplates.Count == 0)
        {
            EditorGUILayout.HelpBox("没有可用的生成模板", MessageType.Info);
        }
        else
        {
            string[] templateNames = spawnTemplates.Select(t => t.templateName).ToArray();
            selectedTemplateIndex = EditorGUILayout.Popup("选择模板", selectedTemplateIndex, templateNames);
            
            if (selectedTemplateIndex >= 0 && selectedTemplateIndex < spawnTemplates.Count)
            {
                var template = spawnTemplates[selectedTemplateIndex];
                EditorGUILayout.LabelField($"描述: {template.description}");
                EditorGUILayout.LabelField($"适用房间类型: {template.roomType}");
                EditorGUILayout.LabelField($"敌人数量: {template.maxEnemies}");
            }
        }

        EditorGUILayout.Space();

        // 模板操作
        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("创建新模板"))
        {
            CreateNewTemplate();
        }
        if (GUILayout.Button("应用模板到选中房间"))
        {
            ApplyTemplateToSelectedRooms();
        }
        if (GUILayout.Button("删除模板"))
        {
            DeleteSelectedTemplate();
        }
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.Space();

        // 模板编辑器
        showTemplateEditor = EditorGUILayout.Foldout(showTemplateEditor, "模板编辑器");
        if (showTemplateEditor)
        {
            DrawTemplateEditor();
        }
    }

    private void DrawTemplateEditor()
    {
        if (selectedTemplateIndex < 0 || selectedTemplateIndex >= spawnTemplates.Count)
        {
            EditorGUILayout.HelpBox("请选择一个模板进行编辑", MessageType.Info);
            return;
        }

        EditorGUI.indentLevel++;
        var template = spawnTemplates[selectedTemplateIndex];
        
        template.templateName = EditorGUILayout.TextField("模板名称", template.templateName);
        template.description = EditorGUILayout.TextField("描述", template.description);
        template.roomType = (RoomEnemyController.RoomType)EditorGUILayout.EnumPopup("房间类型", template.roomType);
        template.maxEnemies = EditorGUILayout.IntField("最大敌人数", template.maxEnemies);
        template.spawnDelay = EditorGUILayout.FloatField("生成延迟", template.spawnDelay);
        template.spawnInterval = EditorGUILayout.FloatField("生成间隔", template.spawnInterval);
        
        EditorGUI.indentLevel--;
    }

    #endregion

    #region 房间预制体管理标签页

    private void DrawRoomPrefabManagementTab()
    {
        EditorGUILayout.LabelField("房间预制体管理", EditorStyles.boldLabel);
        EditorGUILayout.Space();

        // 路径设置
        EditorGUILayout.BeginHorizontal();
        roomPrefabPath = EditorGUILayout.TextField("房间预制体路径", roomPrefabPath);
        if (GUILayout.Button("浏览", GUILayout.Width(60)))
        {
            string path = EditorUtility.OpenFolderPanel("选择房间预制体文件夹", roomPrefabPath, "");
            if (!string.IsNullOrEmpty(path))
            {
                roomPrefabPath = "Assets" + path.Substring(Application.dataPath.Length);
            }
        }
        if (GUILayout.Button("刷新", GUILayout.Width(60)))
        {
            RefreshRoomPrefabs();
        }
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.Space();

        // 显示路径信息
        EditorGUILayout.HelpBox($"从Resources路径加载: Prefabs/Dungeon/Rooms/", MessageType.Info);
        
        // 预制体列表
        EditorGUILayout.LabelField($"找到的房间预制体 ({availableRoomPrefabs.Count}):", EditorStyles.boldLabel);
        
        roomPrefabScrollPosition = EditorGUILayout.BeginScrollView(roomPrefabScrollPosition, GUILayout.Height(400));
        
        for (int i = 0; i < availableRoomPrefabs.Count; i++)
        {
            if (availableRoomPrefabs[i] == null) continue;

            EditorGUILayout.BeginHorizontal();
            
            // 预制体图标和名称
            EditorGUILayout.ObjectField(availableRoomPrefabs[i], typeof(GameObject), false, GUILayout.Width(200));
            
            // 预制体信息
            var dungeonRoom = availableRoomPrefabs[i].GetComponent<DungeonRoom>();
            var roomController = availableRoomPrefabs[i].GetComponent<RoomEnemyController>();
            
            if (dungeonRoom != null)
            {
                string roomTypeInfo = "";
                if (dungeonRoom.isStartRoom) roomTypeInfo += "起始 ";
                if (dungeonRoom.isBossRoom) roomTypeInfo += "Boss ";
                if (dungeonRoom.isEndRoom) roomTypeInfo += "结束 ";
                if (dungeonRoom.isShopRoom) roomTypeInfo += "商店 ";
                if (dungeonRoom.isTreasureRoom) roomTypeInfo += "宝藏 ";
                if (string.IsNullOrEmpty(roomTypeInfo)) roomTypeInfo = "普通";
                
                EditorGUILayout.LabelField($"类型: {roomTypeInfo}", GUILayout.Width(120));
            }
            else
            {
                EditorGUILayout.LabelField("无DungeonRoom组件", GUILayout.Width(120));
            }
            
            if (roomController != null)
            {
                EditorGUILayout.LabelField($"敌人: {roomController.maxEnemies}", GUILayout.Width(60));
                EditorGUILayout.LabelField($"预制体: {roomController.enemyPrefabs?.Length ?? 0}", GUILayout.Width(60));
            }
            else
            {
                EditorGUILayout.LabelField("无敌人控制器", GUILayout.Width(120));
            }
            
            // 操作按钮
            if (GUILayout.Button("配置敌人", GUILayout.Width(80)))
            {
                ConfigureRoomPrefabEnemies(availableRoomPrefabs[i]);
            }
            
            if (GUILayout.Button("选中", GUILayout.Width(50)))
            {
                Selection.activeObject = availableRoomPrefabs[i];
                EditorGUIUtility.PingObject(availableRoomPrefabs[i]);
            }
            
            EditorGUILayout.EndHorizontal();
        }
        
        EditorGUILayout.EndScrollView();

        EditorGUILayout.Space();

        // 批量操作
        EditorGUILayout.LabelField("批量操作:", EditorStyles.boldLabel);
        EditorGUILayout.BeginHorizontal();
        
        if (GUILayout.Button("批量添加敌人控制器"))
        {
            BatchAddEnemyControllers();
        }
        
        if (GUILayout.Button("批量配置敌人"))
        {
            BatchConfigureRoomEnemies();
        }
        
        if (GUILayout.Button("验证房间预制体"))
        {
            ValidateRoomPrefabs();
        }
        
        EditorGUILayout.EndHorizontal();
        
        EditorGUILayout.Space();
        
        // 从Resources创建实例
        EditorGUILayout.LabelField("测试功能:", EditorStyles.boldLabel);
        if (GUILayout.Button("从Resources路径创建测试房间"))
        {
            CreateTestRoomFromResources();
        }
    }

    #endregion

    #region 辅助方法

    private void RefreshRoomControllers()
    {
        allRoomControllers = FindObjectsOfType<RoomEnemyController>();
        selectedRooms = new bool[allRoomControllers.Length];
        Debug.Log($"找到 {allRoomControllers.Length} 个房间控制器");
    }

    private void RefreshEnemyPrefabs()
    {
        availableEnemyPrefabs.Clear();
        
        if (!System.IO.Directory.Exists(enemyPrefabSearchPath))
        {
            Debug.LogWarning($"路径不存在: {enemyPrefabSearchPath}");
            return;
        }

        string[] prefabGuids = AssetDatabase.FindAssets("t:Prefab", new[] { enemyPrefabSearchPath });
        
        foreach (string guid in prefabGuids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            
            if (prefab != null && prefab.GetComponent<NetworkEnemy>() != null)
            {
                availableEnemyPrefabs.Add(prefab);
            }
        }
        
        Debug.Log($"找到 {availableEnemyPrefabs.Count} 个敌人预制体");
    }

    private void CreateSpawnPoint(RoomEnemyController controller, int index)
    {
        GameObject spawnPoint = new GameObject($"SpawnPoint_{index + 1}");
        spawnPoint.transform.SetParent(controller.transform);
        spawnPoint.transform.localPosition = Vector3.zero;
        
        controller.spawnPoints[index] = spawnPoint.transform;
        
        EditorUtility.SetDirty(controller);
        Selection.activeGameObject = spawnPoint;
    }

    private void CreateDefaultDifficultyConfig(RoomEnemyController controller)
    {
        var config = EnemyDifficultyConfig.CreateDefaultConfig();
        string path = $"Assets/Configs/DifficultyConfig_{controller.name}.asset";
        
        AssetDatabase.CreateAsset(config, path);
        AssetDatabase.SaveAssets();
        
        controller.difficultyConfig = config;
        EditorUtility.SetDirty(controller);
        
        Debug.Log($"为房间 {controller.name} 创建了默认难度配置");
    }

    private void ResetRoomToDefault(RoomEnemyController controller)
    {
        if (EditorUtility.DisplayDialog("重置确认", "确定要重置房间配置为默认值吗？", "确定", "取消"))
        {
            controller.maxEnemies = 5;
            controller.spawnDelay = 1f;
            controller.spawnInterval = 3f;
            controller.enemyPrefabs = new GameObject[0];
            
            EditorUtility.SetDirty(controller);
            Debug.Log($"已重置房间 {controller.name} 的配置");
        }
    }

    private void ShowEnemyPrefabSelector(RoomEnemyController controller)
    {
        GenericMenu menu = new GenericMenu();
        
        foreach (var prefab in availableEnemyPrefabs)
        {
            menu.AddItem(new GUIContent(prefab.name), false, () => {
                var prefabList = controller.enemyPrefabs.ToList();
                prefabList.Add(prefab);
                controller.enemyPrefabs = prefabList.ToArray();
                EditorUtility.SetDirty(controller);
            });
        }
        
        menu.ShowAsContext();
    }

    private void ValidateEnemyPrefabs()
    {
        int validCount = 0;
        int invalidCount = 0;
        
        foreach (var prefab in availableEnemyPrefabs)
        {
            if (prefab.GetComponent<NetworkEnemy>() != null)
            {
                validCount++;
            }
            else
            {
                invalidCount++;
                Debug.LogWarning($"预制体 {prefab.name} 缺少 NetworkEnemy 组件");
            }
        }
        
        EditorUtility.DisplayDialog("验证结果", $"有效预制体: {validCount}\n无效预制体: {invalidCount}", "确定");
    }

    private void LoadSpawnTemplates()
    {
        // 这里可以从文件或ScriptableObject加载模板
        // 暂时创建一些默认模板
        spawnTemplates.Clear();
        spawnTemplates.Add(new EnemySpawnTemplate
        {
            templateName = "普通房间",
            description = "适用于普通战斗房间",
            roomType = RoomEnemyController.RoomType.Normal,
            maxEnemies = 5,
            spawnDelay = 1f,
            spawnInterval = 3f
        });
        
        spawnTemplates.Add(new EnemySpawnTemplate
        {
            templateName = "精英房间",
            description = "适用于精英战斗房间",
            roomType = RoomEnemyController.RoomType.Elite,
            maxEnemies = 3,
            spawnDelay = 2f,
            spawnInterval = 5f
        });
    }

    private void CreateNewTemplate()
    {
        spawnTemplates.Add(new EnemySpawnTemplate
        {
            templateName = "新模板",
            description = "新创建的模板",
            roomType = RoomEnemyController.RoomType.Normal,
            maxEnemies = 5,
            spawnDelay = 1f,
            spawnInterval = 3f
        });
        
        selectedTemplateIndex = spawnTemplates.Count - 1;
    }

    private void ApplyTemplateToSelectedRooms()
    {
        if (selectedTemplateIndex < 0 || selectedTemplateIndex >= spawnTemplates.Count)
        {
            EditorUtility.DisplayDialog("错误", "请选择一个有效的模板", "确定");
            return;
        }

        var template = spawnTemplates[selectedTemplateIndex];
        int appliedCount = 0;

        for (int i = 0; i < allRoomControllers.Length; i++)
        {
            if (selectedRooms[i] && allRoomControllers[i] != null)
            {
                var controller = allRoomControllers[i];
                controller.maxEnemies = template.maxEnemies;
                controller.spawnDelay = template.spawnDelay;
                controller.spawnInterval = template.spawnInterval;
                
                EditorUtility.SetDirty(controller);
                appliedCount++;
            }
        }

        EditorUtility.DisplayDialog("应用完成", $"成功将模板应用到 {appliedCount} 个房间", "确定");
    }

    private void DeleteSelectedTemplate()
    {
        if (selectedTemplateIndex >= 0 && selectedTemplateIndex < spawnTemplates.Count)
        {
            if (EditorUtility.DisplayDialog("删除确认", "确定要删除选中的模板吗？", "确定", "取消"))
            {
                spawnTemplates.RemoveAt(selectedTemplateIndex);
                selectedTemplateIndex = Mathf.Max(0, selectedTemplateIndex - 1);
            }
        }
    }

    /// <summary>
    /// 刷新房间预制体列表
    /// </summary>
    private void RefreshRoomPrefabs()
    {
        availableRoomPrefabs.Clear();
        
        // 从Resources路径加载房间预制体
        GameObject[] roomPrefabs = Resources.LoadAll<GameObject>("Prefabs/Dungeon/Rooms");
        
        foreach (GameObject prefab in roomPrefabs)
        {
            if (prefab != null && prefab.name.Contains("RoomPrefab"))
            {
                availableRoomPrefabs.Add(prefab);
            }
        }
        
        Debug.Log($"从Resources路径找到 {availableRoomPrefabs.Count} 个房间预制体");
    }
    
    /// <summary>
    /// 配置房间预制体的敌人
    /// </summary>
    private void ConfigureRoomPrefabEnemies(GameObject roomPrefab)
    {
        if (roomPrefab == null) return;
        
        var roomController = roomPrefab.GetComponent<RoomEnemyController>();
        if (roomController == null)
        {
            if (EditorUtility.DisplayDialog("添加组件", "该房间预制体没有RoomEnemyController组件，是否添加？", "添加", "取消"))
            {
                roomController = roomPrefab.AddComponent<RoomEnemyController>();
                EditorUtility.SetDirty(roomPrefab);
            }
            else
            {
                return;
            }
        }
        
        // 打开单个房间配置标签页
        selectedTabIndex = 1;
        selectedRoomController = roomController;
        
        Debug.Log($"开始配置房间预制体: {roomPrefab.name}");
    }
    
    /// <summary>
    /// 批量添加敌人控制器
    /// </summary>
    private void BatchAddEnemyControllers()
    {
        int addedCount = 0;
        
        foreach (GameObject roomPrefab in availableRoomPrefabs)
        {
            if (roomPrefab == null) continue;
            
            var roomController = roomPrefab.GetComponent<RoomEnemyController>();
            if (roomController == null)
            {
                roomController = roomPrefab.AddComponent<RoomEnemyController>();
                
                // 设置默认值
                roomController.maxEnemies = 5;
                roomController.spawnDelay = 1f;
                roomController.spawnInterval = 3f;
                
                EditorUtility.SetDirty(roomPrefab);
                addedCount++;
            }
        }
        
        EditorUtility.DisplayDialog("批量添加完成", $"成功为 {addedCount} 个房间预制体添加了RoomEnemyController组件", "确定");
        Debug.Log($"批量添加敌人控制器完成：添加了 {addedCount} 个组件");
    }
    
    /// <summary>
    /// 批量配置房间敌人
    /// </summary>
    private void BatchConfigureRoomEnemies()
    {
        if (availableEnemyPrefabs.Count == 0)
        {
            EditorUtility.DisplayDialog("错误", "没有可用的敌人预制体，请先刷新敌人预制体列表", "确定");
            return;
        }
        
        int configuredCount = 0;
        var validEnemyPrefabs = availableEnemyPrefabs.Where(p => p != null).Take(3).ToArray();
        
        foreach (GameObject roomPrefab in availableRoomPrefabs)
        {
            if (roomPrefab == null) continue;
            
            var roomController = roomPrefab.GetComponent<RoomEnemyController>();
            if (roomController != null)
            {
                // 应用敌人预制体
                roomController.enemyPrefabs = validEnemyPrefabs;
                
                // 根据房间类型调整设置
                var dungeonRoom = roomPrefab.GetComponent<DungeonRoom>();
                if (dungeonRoom != null)
                {
                    if (dungeonRoom.isBossRoom)
                    {
                        roomController.maxEnemies = 1;
                        roomController.spawnInterval = 10f;
                    }
                    else if (dungeonRoom.isStartRoom)
                    {
                        roomController.maxEnemies = 0; // 起始房间不生成敌人
                    }
                    else
                    {
                        roomController.maxEnemies = 5;
                        roomController.spawnInterval = 3f;
                    }
                }
                
                EditorUtility.SetDirty(roomPrefab);
                configuredCount++;
            }
        }
        
        EditorUtility.DisplayDialog("批量配置完成", $"成功配置了 {configuredCount} 个房间预制体的敌人设置", "确定");
        Debug.Log($"批量配置房间敌人完成：配置了 {configuredCount} 个房间");
    }
    
    /// <summary>
    /// 验证房间预制体
    /// </summary>
    private void ValidateRoomPrefabs()
    {
        int validCount = 0;
        int missingDungeonRoom = 0;
        int missingEnemyController = 0;
        int missingPhotonView = 0;
        
        foreach (GameObject roomPrefab in availableRoomPrefabs)
        {
            if (roomPrefab == null) continue;
            
            bool isValid = true;
            
            // 检查DungeonRoom组件
            if (roomPrefab.GetComponent<DungeonRoom>() == null)
            {
                Debug.LogWarning($"房间预制体 {roomPrefab.name} 缺少 DungeonRoom 组件");
                missingDungeonRoom++;
                isValid = false;
            }
            
            // 检查RoomEnemyController组件
            if (roomPrefab.GetComponent<RoomEnemyController>() == null)
            {
                Debug.LogWarning($"房间预制体 {roomPrefab.name} 缺少 RoomEnemyController 组件");
                missingEnemyController++;
                isValid = false;
            }
            
            // 检查PhotonView组件
            if (roomPrefab.GetComponent<PhotonView>() == null)
            {
                Debug.LogWarning($"房间预制体 {roomPrefab.name} 缺少 PhotonView 组件");
                missingPhotonView++;
            }
            
            if (isValid) validCount++;
        }
        
        string message = $"验证结果:\n" +
                        $"有效房间: {validCount}\n" +
                        $"缺少DungeonRoom: {missingDungeonRoom}\n" +
                        $"缺少EnemyController: {missingEnemyController}\n" +
                        $"缺少PhotonView: {missingPhotonView}";
        
        EditorUtility.DisplayDialog("验证结果", message, "确定");
    }
    
    /// <summary>
    /// 从Resources路径创建测试房间
    /// </summary>
    private void CreateTestRoomFromResources()
    {
        if (availableRoomPrefabs.Count == 0)
        {
            EditorUtility.DisplayDialog("错误", "没有可用的房间预制体", "确定");
            return;
        }
        
        // 选择第一个可用的房间预制体
        GameObject roomPrefab = availableRoomPrefabs[0];
        
        // 在场景中创建实例
        GameObject roomInstance = PrefabUtility.InstantiatePrefab(roomPrefab) as GameObject;
        if (roomInstance != null)
        {
            roomInstance.name = "TestRoom_" + roomPrefab.name;
            Selection.activeGameObject = roomInstance;
            
            Debug.Log($"创建测试房间: {roomInstance.name}");
            EditorUtility.DisplayDialog("创建成功", $"已创建测试房间: {roomInstance.name}", "确定");
        }
    }

    #endregion
}

/// <summary>
/// 敌人生成模板
/// </summary>
[System.Serializable]
public class EnemySpawnTemplate
{
    public string templateName;
    public string description;
    public RoomEnemyController.RoomType roomType;
    public int maxEnemies;
    public float spawnDelay;
    public float spawnInterval;
    public GameObject[] enemyPrefabs;
    public EnemyDifficultyConfig difficultyConfig;
}

#endif 