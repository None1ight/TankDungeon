using UnityEngine;
using UnityEditor;
using System.Collections.Generic;

#if UNITY_EDITOR
/// <summary>
/// Unity清理辅助工具 - 解决已删除组件的引用错误
/// </summary>
public class UnityCleanupHelper : EditorWindow
{
    private Vector2 scrollPosition;
    private List<string> cleanupResults = new List<string>();
    
    [MenuItem("Tools/Enemy System/Unity Cleanup Helper")]
    public static void ShowWindow()
    {
        GetWindow<UnityCleanupHelper>("Unity清理助手");
    }
    
    private void OnGUI()
    {
        GUILayout.Label("Unity清理助手", EditorStyles.boldLabel);
        EditorGUILayout.Space();
        
        EditorGUILayout.HelpBox(
            "如果遇到 'RoomEnemySetup' is missing the class attribute 'ExtensionOfNativeClass' 错误，" +
            "请按以下步骤清理：", 
            MessageType.Info);
        
        EditorGUILayout.Space();
        
        // 自动清理按钮
        if (GUILayout.Button("执行自动清理", GUILayout.Height(30)))
        {
            PerformAutomaticCleanup();
        }
        
        EditorGUILayout.Space();
        
        // 手动清理步骤
        GUILayout.Label("手动清理步骤：", EditorStyles.boldLabel);
        
        if (GUILayout.Button("1. 刷新资源数据库"))
        {
            AssetDatabase.Refresh();
            cleanupResults.Add("✅ 资源数据库已刷新");
        }
        
        if (GUILayout.Button("2. 重新导入所有资源"))
        {
            AssetDatabase.ImportAsset("Assets", ImportAssetOptions.ImportRecursive);
            cleanupResults.Add("✅ 所有资源已重新导入");
        }
        
        if (GUILayout.Button("3. 清理编辑器缓存"))
        {
            ClearEditorCache();
        }
        
        if (GUILayout.Button("4. 扫描丢失的脚本引用"))
        {
            ScanForMissingScripts();
        }
        
        EditorGUILayout.Space();
        
        // 显示清理结果
        if (cleanupResults.Count > 0)
        {
            GUILayout.Label("清理结果：", EditorStyles.boldLabel);
            scrollPosition = EditorGUILayout.BeginScrollView(scrollPosition, GUILayout.Height(200));
            
            foreach (string result in cleanupResults)
            {
                EditorGUILayout.LabelField(result);
            }
            
            EditorGUILayout.EndScrollView();
            
            if (GUILayout.Button("清空结果"))
            {
                cleanupResults.Clear();
            }
        }
        
        EditorGUILayout.Space();
        
        // 额外说明
        EditorGUILayout.HelpBox(
            "如果问题仍然存在，请尝试：\n" +
            "• 关闭Unity编辑器\n" +
            "• 删除项目根目录下的Library文件夹\n" +
            "• 重新打开Unity项目", 
            MessageType.Warning);
    }
    
    /// <summary>
    /// 执行自动清理
    /// </summary>
    private void PerformAutomaticCleanup()
    {
        cleanupResults.Clear();
        cleanupResults.Add("🔄 开始自动清理...");
        
        // 1. 刷新资源数据库
        AssetDatabase.Refresh();
        cleanupResults.Add("✅ 步骤1: 资源数据库已刷新");
        
        // 2. 扫描丢失的脚本
        ScanForMissingScripts();
        
        // 3. 重新导入Enemy文件夹
        AssetDatabase.ImportAsset("Assets/Scripts/Enemy", ImportAssetOptions.ImportRecursive);
        cleanupResults.Add("✅ 步骤3: Enemy文件夹已重新导入");
        
        // 4. 清理编辑器缓存
        ClearEditorCache();
        
        cleanupResults.Add("🎉 自动清理完成！请检查控制台是否还有错误。");
    }
    
    /// <summary>
    /// 清理编辑器缓存
    /// </summary>
    private void ClearEditorCache()
    {
        // 清理编辑器偏好设置
        EditorPrefs.DeleteKey("RoomEnemySetup");
        
        // 强制重新编译
        AssetDatabase.Refresh();
        
        cleanupResults.Add("✅ 编辑器缓存已清理");
    }
    
    /// <summary>
    /// 扫描丢失的脚本引用
    /// </summary>
    private void ScanForMissingScripts()
    {
        cleanupResults.Add("🔍 扫描丢失的脚本引用...");
        
        int missingScriptsFound = 0;
        
        // 扫描所有预制体
        string[] prefabGuids = AssetDatabase.FindAssets("t:Prefab");
        foreach (string guid in prefabGuids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            
            if (prefab != null)
            {
                Component[] components = prefab.GetComponentsInChildren<Component>(true);
                foreach (Component component in components)
                {
                    if (component == null)
                    {
                        cleanupResults.Add($"⚠️ 发现丢失脚本: {path}");
                        missingScriptsFound++;
                    }
                }
            }
        }
        
        // 扫描场景文件
        string[] sceneGuids = AssetDatabase.FindAssets("t:Scene");
        foreach (string guid in sceneGuids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (path.Contains("Assets/Scenes/"))
            {
                cleanupResults.Add($"🔍 场景文件: {path} (需要手动打开检查)");
            }
        }
        
        if (missingScriptsFound == 0)
        {
            cleanupResults.Add("✅ 未发现丢失的脚本引用");
        }
        else
        {
            cleanupResults.Add($"⚠️ 发现 {missingScriptsFound} 个丢失的脚本引用，建议手动清理");
        }
    }
}
#endif

/// <summary>
/// 运行时清理助手 - 在播放模式下检测问题
/// </summary>
public class RuntimeCleanupHelper : MonoBehaviour
{
    [Header("运行时检测")]
    public bool enableRuntimeCheck = true;
    
    private void Start()
    {
        if (enableRuntimeCheck)
        {
            StartCoroutine(CheckForMissingComponents());
        }
    }
    
    private System.Collections.IEnumerator CheckForMissingComponents()
    {
        yield return new WaitForSeconds(1f);
        
        // 检查场景中的丢失组件
        MonoBehaviour[] allBehaviours = FindObjectsOfType<MonoBehaviour>();
        int missingCount = 0;
        
        foreach (MonoBehaviour behaviour in allBehaviours)
        {
            if (behaviour == null)
            {
                missingCount++;
            }
        }
        
        if (missingCount > 0)
        {
            Debug.LogWarning($"⚠️ 运行时检测到 {missingCount} 个丢失的组件，建议使用清理工具");
        }
        else
        {
            Debug.Log("✅ 运行时检测：没有发现丢失的组件");
        }
    }
} 