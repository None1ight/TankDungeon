using UnityEngine;

/// <summary>
/// 特殊物体预制体路径要求文档
/// 
/// 这个脚本详细说明了特殊房间物体系统所需的预制体路径配置
/// </summary>
public class SpecialObjectsRequirement : MonoBehaviour
{
    [Header("预制体路径要求")]
    [TextArea(25, 40)]
    public string requirements = @"
=== 特殊房间物体预制体配置指南 ===

## 概述
特殊房间物体系统支持两种预制体配置方式：
1. **推荐方式**：在Inspector中直接拖入预制体到public字段
2. **备用方式**：如果未拖入，自动从Resources路径加载

## 配置方式

### 方式一：Inspector拖入（推荐）
在SpecialRoomObjectManager组件的Inspector中：
- **Boss Prefab**: 拖入Boss怪物预制体
- **Treasure Chest Prefab**: 拖入宝箱预制体  
- **Merchant Prefab**: 拖入商人预制体
- **Next Level Portal Prefab**: 拖入下一层传送门预制体

优势：
✅ 直观易用，所见即所得
✅ 支持任意路径的预制体
✅ 不依赖Resources文件夹结构
✅ 支持预制体变体(Prefab Variants)

### 方式二：Resources路径（备用）
如果Inspector中未拖入预制体，系统会自动从以下路径加载：

- **Boss怪物**: `Assets/Resources/Prefabs/Boss/BossEnemy.prefab`
- **宝箱**: `Assets/Resources/Prefabs/Objects/TreasureChest.prefab`
- **商人**: `Assets/Resources/Prefabs/Objects/Merchant.prefab`
- **下一层传送门**: `Assets/Resources/Prefabs/Objects/NextLevelPortal.prefab`

## 网络同步要求

无论使用哪种方式，所有预制体都必须：
1. 有PhotonView组件（用于网络同步）
2. 能通过PhotonNetwork.Instantiate实例化
3. 如果不在Resources文件夹，需要在PhotonNetwork.PrefabPool中注册

## 推荐工作流程

### 开发阶段
1. 创建预制体并放在任意位置
2. 在SpecialRoomObjectManager的Inspector中拖入预制体
3. 测试和调试

### 发布准备
1. 将预制体复制到Resources对应路径（作为备用）
2. 确保网络同步配置正确
3. 验证两种方式都能正常工作

## 预制体要求

### Boss怪物预制体
- 必须有NetworkEnemy组件
- 建议设置较高的血量和攻击力
- 可以有特殊的AI行为
- 推荐添加特殊音效和视觉效果

### 宝箱预制体
- 需要交互系统（如IInteractable接口）
- 包含奖励生成逻辑
- 开启动画和音效
- 可配置奖励内容

### 商人预制体
- 商店交互系统
- UI界面绑定
- 商品数据配置
- 对话系统（可选）

### 下一层传送门预制体
- 传送交互组件
- 关卡切换逻辑
- 视觉特效（粒子系统等）
- 音效反馈

## 调试功能

### Inspector调试
选择有SpecialRoomObjectManager的房间对象：
- **调试房间配置**: 查看当前预制体配置状态
- **强制生成特殊物体**: 手动触发生成测试

### Console输出
系统会显示：
- 使用的是拖入预制体还是Resources加载
- 预制体加载成功/失败信息
- 网络实例化结果

## 故障排除

### 预制体未生成
1. 检查Inspector中是否拖入了预制体
2. 如果未拖入，检查Resources路径是否正确
3. 确认预制体有PhotonView组件
4. 查看Console中的错误信息

### 网络同步问题
1. 确保预制体在Resources文件夹中，或已注册到PrefabPool
2. 检查PhotonView配置
3. 确认只有MasterClient在生成物体

### 性能优化建议
1. 优先使用Inspector拖入，避免Resources.Load开销
2. 预制体尽量轻量化，按需加载组件
3. 合理使用对象池系统

## 扩展指南

### 添加新房间类型
1. 在SpecialRoomObjectManager中添加新的public GameObject字段
2. 在GetPrefab调用中添加新的分支
3. 在SpawnRoomObject中添加新的房间类型判断
4. 更新Resources备用路径

### 自定义预制体路径
修改GetNetworkPath方法中的possiblePaths数组，添加新的搜索路径。

=== 配置指南结束 ===
";

    [ContextMenu("显示预制体要求")]
    public void ShowRequirements()
    {
        Debug.Log(requirements);
    }
} 