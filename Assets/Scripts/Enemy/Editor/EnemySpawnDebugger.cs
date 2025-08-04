#if UNITY_EDITOR
using UnityEngine;
using UnityEditor;
using System.Collections.Generic;

/// <summary>
/// 敌人生成调试工具 - 用于测试权重配置和敌人生成概率
/// </summary>
public class EnemySpawnDebugger : EditorWindow
{
    private EnemyDifficultyConfig testConfig;
    private int testIterations = 100;
    private Dictionary<NetworkEnemy.EnemyType, int> spawnResults = new Dictionary<NetworkEnemy.EnemyType, int>();
    
    [MenuItem("Game Tools/敌人生成调试器")]
    public static void ShowWindow()
    {
        GetWindow<EnemySpawnDebugger>("敌人生成调试器");
    }
    
    private void OnGUI()
    {
        GUILayout.Label("敌人生成权重测试工具", EditorStyles.boldLabel);
        GUILayout.Space(10);
        
        // 配置选择
        testConfig = (EnemyDifficultyConfig)EditorGUILayout.ObjectField(
            "难度配置:", testConfig, typeof(EnemyDifficultyConfig), false);
        
        // 如果没有配置，提供创建默认配置的按钮
        if (testConfig == null)
        {
            if (GUILayout.Button("创建默认测试配置"))
            {
                testConfig = EnemyDifficultyConfig.CreateDefaultConfig();
            }
            return;
        }
        
        GUILayout.Space(10);
        
        // 显示当前权重
        GUILayout.Label("当前权重配置:", EditorStyles.boldLabel);
        EditorGUI.BeginDisabledGroup(true);
        EditorGUILayout.FloatField("Basic", testConfig.enemyTypeWeights.basicEnemyWeight);
        EditorGUILayout.FloatField("Fast", testConfig.enemyTypeWeights.fastEnemyWeight);
        EditorGUILayout.FloatField("Tank", testConfig.enemyTypeWeights.tankEnemyWeight);
        EditorGUILayout.FloatField("Ranged", testConfig.enemyTypeWeights.rangedEnemyWeight);
        EditorGUILayout.FloatField("Boss", testConfig.enemyTypeWeights.bossEnemyWeight);
        EditorGUI.EndDisabledGroup();
        
        GUILayout.Space(10);
        
        // 测试设置
        testIterations = EditorGUILayout.IntField("测试次数:", testIterations);
        testIterations = Mathf.Clamp(testIterations, 10, 10000);
        
        // 测试按钮
        if (GUILayout.Button($"测试敌人生成 ({testIterations} 次)"))
        {
            RunSpawnTest();
        }
        
        GUILayout.Space(10);
        
        // 显示测试结果
        if (spawnResults.Count > 0)
        {
            GUILayout.Label("测试结果:", EditorStyles.boldLabel);
            
            int totalSpawns = 0;
            foreach (var result in spawnResults.Values)
            {
                totalSpawns += result;
            }
            
            foreach (var kvp in spawnResults)
            {
                float percentage = totalSpawns > 0 ? (float)kvp.Value / totalSpawns * 100f : 0f;
                GUILayout.Label($"{kvp.Key}: {kvp.Value} 次 ({percentage:F1}%)");
            }
            
            if (GUILayout.Button("清除结果"))
            {
                spawnResults.Clear();
            }
        }
    }
    
    private void RunSpawnTest()
    {
        spawnResults.Clear();
        
        // 初始化计数器
        foreach (NetworkEnemy.EnemyType type in System.Enum.GetValues(typeof(NetworkEnemy.EnemyType)))
        {
            spawnResults[type] = 0;
        }
        
        // 运行测试
        for (int i = 0; i < testIterations; i++)
        {
            NetworkEnemy.EnemyType selectedType = testConfig.GetRandomEnemyType();
            spawnResults[selectedType]++;
        }
        
        Debug.Log($"=== 敌人生成测试完成 ({testIterations} 次) ===");
        foreach (var kvp in spawnResults)
        {
            if (kvp.Value > 0)
            {
                float percentage = (float)kvp.Value / testIterations * 100f;
                Debug.Log($"{kvp.Key}: {kvp.Value} 次 ({percentage:F1}%)");
            }
        }
    }
}
#endif 