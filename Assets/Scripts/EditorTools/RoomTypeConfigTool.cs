using UnityEngine;
using UnityEditor;
using System.IO;

public class RoomTypeConfigTool : EditorWindow
{
    private string prefabPath = "Assets/Resources/Prefabs/Dungeon/Rooms/";
    
    [MenuItem("Tools/Enemy System/Configure Room Types")]
    public static void ShowWindow()
    {
        GetWindow<RoomTypeConfigTool>("房间类型配置");
    }
    
    private void OnGUI()
    {
        EditorGUILayout.LabelField("房间类型配置工具", EditorStyles.boldLabel);
        EditorGUILayout.Space();
        
        // 预制体路径设置
        EditorGUILayout.LabelField("预制体路径:");
        prefabPath = EditorGUILayout.TextField(prefabPath);
        
        EditorGUILayout.Space();
        
        EditorGUILayout.HelpBox(
            "这个工具可以帮助你配置不同类型的房间：\n" +
            "• 商店房间 - 不生成敌人，用于商店功能\n" +
            "• 宝藏房间 - 不生成敌人，包含宝藏\n" +
            "• Boss房间 - 暂时不生成小怪，等待Boss配置\n" +
            "• 精英房间 - 生成更强的敌人\n" +
            "• 普通房间 - 生成普通敌人",
            MessageType.Info);
        
        EditorGUILayout.Space();
        
        if (GUILayout.Button("扫描并显示当前房间配置", GUILayout.Height(30)))
        {
            ScanCurrentRoomConfiguration();
        }
        
        EditorGUILayout.Space();
        
        EditorGUILayout.LabelField("批量配置", EditorStyles.boldLabel);
        
        if (GUILayout.Button("设置商店房间 (Room_Shop_*)", GUILayout.Height(25)))
        {
            ConfigureRoomsByName("Shop", true, false, false, false, false);
        }
        
        if (GUILayout.Button("设置宝藏房间 (Room_Treasure_*)", GUILayout.Height(25)))
        {
            ConfigureRoomsByName("Treasure", false, false, false, true, false);
        }
        
        if (GUILayout.Button("设置Boss房间 (Room_Boss_*)", GUILayout.Height(25)))
        {
            ConfigureRoomsByName("Boss", false, false, true, false, false);
        }
        
        if (GUILayout.Button("设置精英房间 (Room_Elite_*)", GUILayout.Height(25)))
        {
            ConfigureRoomsByName("Elite", false, false, false, false, false, RoomEnemyController.RoomType.Elite);
        }
        
        EditorGUILayout.Space();
        
        if (GUILayout.Button("重置所有房间为普通房间", GUILayout.Height(25)))
        {
            ResetAllRoomsToNormal();
        }
    }
    
    private void ScanCurrentRoomConfiguration()
    {
        Debug.Log("=== 扫描房间类型配置 ===");
        
        if (!Directory.Exists(prefabPath))
        {
            Debug.LogError($"路径不存在: {prefabPath}");
            return;
        }
        
        string[] prefabFiles = Directory.GetFiles(prefabPath, "*.prefab");
        
        foreach (string prefabFile in prefabFiles)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabFile);
            if (prefab != null)
            {
                DungeonRoom room = prefab.GetComponent<DungeonRoom>();
                RoomEnemyController controller = prefab.GetComponent<RoomEnemyController>();
                
                if (room != null)
                {
                    string roomType = GetRoomTypeString(room);
                    string controllerType = controller != null ? controller.roomType.ToString() : "无控制器";
                    
                    Debug.Log($"📍 {prefab.name}: {roomType} | 控制器类型: {controllerType}");
                }
            }
        }
        
        Debug.Log("=== 扫描完成 ===");
    }
    
    private string GetRoomTypeString(DungeonRoom room)
    {
        if (room.isStartRoom) return "起始房间";
        if (room.isEndRoom) return "结束房间";
        if (room.isBossRoom) return "Boss房间";
        if (room.isShopRoom) return "商店房间";
        if (room.isTreasureRoom) return "宝藏房间";
        return "普通房间";
    }
    
    private void ConfigureRoomsByName(string namePattern, bool isShop, bool isEnd, bool isBoss, bool isTreasure, bool isStart, RoomEnemyController.RoomType? controllerType = null)
    {
        if (!Directory.Exists(prefabPath))
        {
            Debug.LogError($"路径不存在: {prefabPath}");
            return;
        }
        
        string[] prefabFiles = Directory.GetFiles(prefabPath, "*.prefab");
        int configuredCount = 0;
        
        foreach (string prefabFile in prefabFiles)
        {
            string fileName = Path.GetFileNameWithoutExtension(prefabFile);
            
            // 检查文件名是否包含指定模式
            if (fileName.ToLower().Contains(namePattern.ToLower()))
            {
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabFile);
                if (prefab != null && ConfigureSingleRoom(prefab, prefabFile, isShop, isEnd, isBoss, isTreasure, isStart, controllerType))
                {
                    configuredCount++;
                }
            }
        }
        
        Debug.Log($"✅ 配置了 {configuredCount} 个 {namePattern} 房间");
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
    }
    
    private bool ConfigureSingleRoom(GameObject prefab, string prefabPath, bool isShop, bool isEnd, bool isBoss, bool isTreasure, bool isStart, RoomEnemyController.RoomType? controllerType)
    {
        string assetPath = AssetDatabase.GetAssetPath(prefab);
        GameObject prefabContents = PrefabUtility.LoadPrefabContents(assetPath);
        
        try
        {
            DungeonRoom room = prefabContents.GetComponent<DungeonRoom>();
            if (room == null)
            {
                Debug.LogWarning($"预制体 {prefab.name} 没有 DungeonRoom 组件");
                return false;
            }
            
            // 配置房间类型
            room.isStartRoom = isStart;
            room.isEndRoom = isEnd;
            room.isBossRoom = isBoss;
            room.isShopRoom = isShop;
            room.isTreasureRoom = isTreasure;
            
            // 配置敌人控制器类型
            RoomEnemyController controller = prefabContents.GetComponent<RoomEnemyController>();
            if (controller != null && controllerType.HasValue)
            {
                controller.roomType = controllerType.Value;
            }
            
            // 保存预制体
            PrefabUtility.SaveAsPrefabAsset(prefabContents, assetPath);
            
            string roomTypeName = GetRoomTypeString(room);
            Debug.Log($"✅ 配置房间: {prefab.name} → {roomTypeName}");
            
            return true;
        }
        catch (System.Exception e)
        {
            Debug.LogError($"配置房间 {prefab.name} 时出错: {e.Message}");
            return false;
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(prefabContents);
        }
    }
    
    private void ResetAllRoomsToNormal()
    {
        if (!Directory.Exists(prefabPath))
        {
            Debug.LogError($"路径不存在: {prefabPath}");
            return;
        }
        
        string[] prefabFiles = Directory.GetFiles(prefabPath, "*.prefab");
        int resetCount = 0;
        
        foreach (string prefabFile in prefabFiles)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabFile);
            if (prefab != null && ConfigureSingleRoom(prefab, prefabFile, false, false, false, false, false, RoomEnemyController.RoomType.Normal))
            {
                resetCount++;
            }
        }
        
        Debug.Log($"✅ 重置了 {resetCount} 个房间为普通房间");
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
    }
} 