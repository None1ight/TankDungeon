 
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public class AbilityManager : MonoBehaviour
{
    public static AbilityManager Instance;

    public List<Ability> allAbilities; // 在Inspector中拖入所有创建的能力

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject); // 确保在场景切换时不被销毁
        }
        else
        {
            Destroy(gameObject);
        }
    }

    // 随机获取指定数量的不重复能力
    public List<Ability> GetRandomAbilities(int count)
    {
        if (allAbilities == null || allAbilities.Count == 0)
        {
            Debug.LogError("能力池为空！请在AbilityManager中配置能力。");
            return new List<Ability>();
        }

        // 创建一个临时的能力列表副本并打乱顺序
        List<Ability> shuffledAbilities = allAbilities.OrderBy(a => Random.value).ToList();

        // 取前count个
        return shuffledAbilities.Take(count).ToList();
    }
} 