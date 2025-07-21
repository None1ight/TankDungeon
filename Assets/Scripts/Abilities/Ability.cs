 
using UnityEngine;

// 为了能在Create菜单中创建，我们添加这个属性
[CreateAssetMenu(fileName = "New Ability", menuName = "Tank/Ability")]
public class Ability : ScriptableObject
{
    public string abilityName;          // 能力名称
    [TextArea(3, 5)]
    public string description;          // 能力描述
    public Sprite icon;                 // 能力图标

    public AbilityType type;            // 能力类型 (枚举)
    public float value;                 // 具体数值 (例如: 速度增加1.5, 射速减少0.1)
}

// 定义所有可能的能力类型
public enum AbilityType
{
    Health,         // 提升生命值
    MoveSpeed,      // 提升移动速度
    RotationSpeed,  // 提升旋转速度
    FireRate,       // 提升射速 (减少开火间隔)
    BulletSpeed,    // 提升子弹速度
    Damage          // 提升伤害 (如果您的子弹有伤害属性)
} 