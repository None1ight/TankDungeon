using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;

public class TrailMaterialCreator : EditorWindow
{
    [MenuItem("Tools/Create Trail Materials")]
    public static void ShowWindow()
    {
        GetWindow<TrailMaterialCreator>("Trail Material Creator");
    }

    void OnGUI()
    {
        GUILayout.Label("创建子弹拖尾材质", EditorStyles.boldLabel);
        
        GUILayout.Space(10);
        
        if (GUILayout.Button("创建所有拖尾材质", GUILayout.Height(30)))
        {
            CreateAllTrailMaterials();
        }
        
        GUILayout.Space(5);
        
        if (GUILayout.Button("创建普通子弹材质 (白色)", GUILayout.Height(25)))
        {
            CreateNormalBulletMaterial();
        }
        
        if (GUILayout.Button("创建狙击子弹材质 (淡蓝色)", GUILayout.Height(25)))
        {
            CreateSniperBulletMaterial();
        }
        
        if (GUILayout.Button("创建机枪子弹材质 (黄色)", GUILayout.Height(25)))
        {
            CreateMachineGunBulletMaterial();
        }
    }
    
    void CreateAllTrailMaterials()
    {
        CreateNormalBulletMaterial();
        CreateSniperBulletMaterial();
        CreateMachineGunBulletMaterial();
        
        Debug.Log("所有拖尾材质创建完成！");
    }
    
    void CreateNormalBulletMaterial()
    {
        Material material = CreateEmissiveMaterial(
            "NormalBulletTrail",
            Color.white,
            new Color(1f, 1f, 1f, 0.8f)
        );
        
        SaveMaterial(material, "NormalBulletTrail.mat");
    }
    
    void CreateSniperBulletMaterial()
    {
        Material material = CreateEmissiveMaterial(
            "SniperBulletTrail",
            new Color(0.5f, 0.8f, 1f, 1f),
            new Color(0.3f, 0.6f, 1f, 0.9f)
        );
        
        SaveMaterial(material, "SniperBulletTrail.mat");
    }
    
    void CreateMachineGunBulletMaterial()
    {
        Material material = CreateEmissiveMaterial(
            "MachineGunBulletTrail",
            new Color(1f, 1f, 0.3f, 1f),
            new Color(1f, 0.8f, 0.2f, 0.85f)
        );
        
        SaveMaterial(material, "MachineGunBulletTrail.mat");
    }
    
    Material CreateEmissiveMaterial(string name, Color mainColor, Color emissiveColor)
    {
        // 尝试使用URP的Lit shader，如果不存在则使用Standard
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null)
            shader = Shader.Find("Standard");
        if (shader == null)
            shader = Shader.Find("Sprites/Default");
            
        Material material = new Material(shader);
        material.name = name;
        
        // 设置为透明模式
        if (shader.name.Contains("Universal Render Pipeline"))
        {
            // URP设置
            material.SetFloat("_Surface", 1); // 透明
            material.SetFloat("_Blend", 0); // Alpha混合
            material.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            material.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            material.SetInt("_ZWrite", 0);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.renderQueue = 3000;
        }
        else if (shader.name == "Standard")
        {
            // Standard shader设置
            material.SetFloat("_Mode", 3); // 透明模式
            material.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.One);
            material.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            material.SetInt("_ZWrite", 0);
            material.EnableKeyword("_ALPHABLEND_ON");
            material.renderQueue = 3000;
        }
        
        // 设置颜色
        material.SetColor("_Color", mainColor);
        material.SetColor("_BaseColor", mainColor);
        
        // 设置自发光
        if (material.HasProperty("_EmissionColor"))
        {
            material.SetColor("_EmissionColor", emissiveColor);
            material.EnableKeyword("_EMISSION");
        }
        
        return material;
    }
    
    void SaveMaterial(Material material, string fileName)
    {
        // 确保Materials文件夹存在
        string folderPath = "Assets/Materials";
        if (!AssetDatabase.IsValidFolder(folderPath))
        {
            AssetDatabase.CreateFolder("Assets", "Materials");
        }
        
        string path = $"{folderPath}/{fileName}";
        AssetDatabase.CreateAsset(material, path);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        
        Debug.Log($"材质已保存到: {path}");
    }
}
#endif 