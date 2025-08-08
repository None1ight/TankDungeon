using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

/// <summary>
/// 迷你地图的房间图标组件（双层UI：背景矩形 + 前景方形图标）
/// </summary>
public class MinimapRoomIcon : MonoBehaviour, IPointerClickHandler
{
    public enum RoomState
    {
        Unexplored,
        Explored,
        Current,
        Cleared
    }

    [Header("双层UI子节点（运行时自动创建）")]
    public RectTransform backgroundRect;   // 矩形底层（按 roomIconRectSize）
    public Image backgroundImage;          // 用于显示状态颜色的底层图
    public RectTransform foregroundRect;   // 正方形前景
    public Image foregroundImage;          // 显示自定义图标的前景图（保持方形）

    [Header("前景尺寸（可选覆盖）")]
    public Vector2 foregroundSquareSize = new Vector2(24, 24); // 可在Inspector按需调大/调小

    private DungeonMinimapSystem minimap;
    private DungeonLayoutGenerator.DungeonRoom roomData;
    public RoomState CurrentState { get; private set; } = RoomState.Unexplored;

    public void Initialize(DungeonMinimapSystem owner, DungeonLayoutGenerator.DungeonRoom data)
    {
        minimap = owner;
        roomData = data;

        EnsureLayers();
        ApplyVisual();
    }

    private void EnsureLayers()
    {
        // 创建/获取背景层
        if (backgroundRect == null)
        {
            var goBg = new GameObject("BG", typeof(Image));
            goBg.transform.SetParent(transform, false);
            backgroundRect = goBg.GetComponent<RectTransform>();
            backgroundRect.anchorMin = backgroundRect.anchorMax = new Vector2(0.5f, 0.5f);
            backgroundRect.pivot = new Vector2(0.5f, 0.5f);
            backgroundImage = goBg.GetComponent<Image>();
            backgroundImage.raycastTarget = false;
        }

        // 创建/获取前景层
        if (foregroundRect == null)
        {
            var goFg = new GameObject("FG", typeof(Image));
            goFg.transform.SetParent(transform, false);
            foregroundRect = goFg.GetComponent<RectTransform>();
            foregroundRect.anchorMin = foregroundRect.anchorMax = new Vector2(0.5f, 0.5f);
            foregroundRect.pivot = new Vector2(0.5f, 0.5f);
            foregroundImage = goFg.GetComponent<Image>();
            foregroundImage.raycastTarget = false;
        }

        // 同步大小：背景矩形按 roomIconRectSize，前景保持正方形
        if (minimap != null)
        {
            backgroundRect.sizeDelta = minimap.roomIconRectSize;
        }
        else
        {
            backgroundRect.sizeDelta = new Vector2(36, 24);
        }
        // 保持正方形
        float side = Mathf.Min(backgroundRect.sizeDelta.x, backgroundRect.sizeDelta.y);
        if (foregroundSquareSize.x > 0 && foregroundSquareSize.y > 0)
        {
            // 允许外部覆盖
            foregroundRect.sizeDelta = foregroundSquareSize;
        }
        else
        {
            foregroundRect.sizeDelta = new Vector2(side, side);
        }

        // 渲染顺序：背景在下，前景在上
        backgroundRect.SetAsFirstSibling();
        foregroundRect.SetAsLastSibling();
    }

    public void SetSprite(Sprite sprite)
    {
        EnsureLayers();
        foregroundImage.sprite = sprite;
        // 使用前景图标原样显示（不强制拉伸填满）
        foregroundImage.preserveAspect = true;
    }

    public void SetState(RoomState state)
    {
        CurrentState = state;
        ApplyVisual();
    }

    private void ApplyVisual()
    {
        if (minimap == null) return;
        EnsureLayers();
        // 底层矩形显示状态颜色
        backgroundImage.color = minimap.GetColorForState(CurrentState);
        // 前景维持自身色（可选也可根据状态做轻微变化）
        if (foregroundImage != null && foregroundImage.sprite != null)
        {
            foregroundImage.color = Color.white;
        }
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        // 预留：点击后可显示详情或导航
    }
} 