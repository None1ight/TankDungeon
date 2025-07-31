using UnityEngine;
using UnityEditor;
using System.IO;

public class EnemyResourcesDebugger : EditorWindow
{
    [MenuItem("Tools/Enemy System/Debug Resources")]
    public static void ShowWindow()
    {
        GetWindow<EnemyResourcesDebugger>("敌人Resources调试");
    }
    
    private void OnGUI()
    {
        EditorGUILayout.LabelField("敌人Resources文件夹调试工具", EditorStyles.boldLabel);
        EditorGUILayout.Space();
        
        if (GUILayout.Button("扫描Resources文件夹中的敌人预制体", GUILayout.Height(30)))
        {
            ScanEnemyPrefabsInResources();
        }
        
        EditorGUILayout.Space();
        
        if (GUILayout.Button("测试Resources.Load加载", GUILayout.Height(30)))
        {
            TestResourcesLoad();
        }
        
        EditorGUILayout.Space();
        
        EditorGUILayout.HelpBox(
            "这个工具可以帮助你：\n" +
            "1. 查看Resources文件夹中的所有敌人预制体\n" +
            "2. 测试Resources.Load是否能正确加载\n" +
            "3. 检查路径配置是否正确",
            MessageType.Info);
    }
    
    private void ScanEnemyPrefabsInResources()
    {
        Debug.Log("=== 扫描Resources文件夹中的敌人预制体 ===");
        
        string resourcesPath = "Assets/Resources";
        if (!Directory.Exists(resourcesPath))
        {
            Debug.LogError("Resources文件夹不存在：" + resourcesPath);
            return;
        }
        
        // 递归查找所有.prefab文件
        string[] prefabFiles = Directory.GetFiles(resourcesPath, "*.prefab", SearchOption.AllDirectories);
        
        Debug.Log($"在Resources文件夹中找到 {prefabFiles.Length} 个预制体文件：");
        
        foreach (string prefabFile in prefabFiles)
        {
            // 转换为Unity路径
            string unityPath = prefabFile.Replace('\\', '/');
            
            // 提取Resources相对路径
            int resourcesIndex = unityPath.IndexOf("Resources/");
            if (resourcesIndex != -1)
            {
                string resourcePath = unityPath.Substring(resourcesIndex + "Resources/".Length);
                if (resourcePath.EndsWith(".prefab"))
                {
                    resourcePath = resourcePath.Substring(0, resourcePath.Length - ".prefab".Length);
                }
                
                // 加载预制体检查是否包含敌人组件
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(unityPath);
                if (prefab != null)
                {
                    NetworkEnemy enemyComponent = prefab.GetComponent<NetworkEnemy>();
                    if (enemyComponent != null)
                    {
                        Debug.Log($"✅ 敌人预制体: {Path.GetFileNameWithoutExtension(prefabFile)} → Resources路径: {resourcePath}");
                    }
                    else
                    {
                        Debug.Log($"📦 普通预制体: {Path.GetFileNameWithoutExtension(prefabFile)} → Resources路径: {resourcePath}");
                    }
                }
            }
        }
        
        Debug.Log("=== 扫描完成 ===");
    }
    
    private void TestResourcesLoad()
    {
        Debug.Log("=== 测试Resources.Load加载敌人预制体 ===");
        
        // 常见的敌人预制体名称（根据错误信息）
        string[] testPrefabNames = {
            "Enemy_Ranged_Prefab",
            "Enemy_Basic_Prefab", 
            "Enemy_Fast_Prefab",
            "Enemy_Tank_Prefab",
            "BasicEnemy",
            "FastEnemy",
            "TankEnemy",
            "RangedEnemy"
        };
        
        // 常见的路径前缀
        string[] pathPrefixes = {
            "Prefabs/Enemy/",
            "Enemy/",
            "Enemies/",
            ""
        };
        
        foreach (string prefabName in testPrefabNames)
        {
            Debug.Log($"测试预制体: {prefabName}");
            bool found = false;
            
            foreach (string prefix in pathPrefixes)
            {
                string fullPath = prefix + prefabName;
                GameObject testLoad = Resources.Load<GameObject>(fullPath);
                
                if (testLoad != null)
                {
                    Debug.Log($"  成功加载: Resources.Load(\"{fullPath}\")");
                    found = true;
                }
                else
                {
                    Debug.Log($"  加载失败: Resources.Load(\"{fullPath}\")");
                }
            }
            
            if (!found)
            {
                Debug.LogWarning($"  预制体 {prefabName} 在所有路径中都找不到");
            }
        }
        
        Debug.Log("=== 测试完成 ===");
    }
} 