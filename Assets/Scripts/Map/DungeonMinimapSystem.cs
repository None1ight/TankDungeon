using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Photon.Pun;

/// <summary>
/// 地牢迷你地图系统 - 显示房间布局、连接与玩家当前位置
/// </summary>
public class DungeonMinimapSystem : MonoBehaviourPun
{
    [Header("UI引用")]
    [Tooltip("迷你地图面板根节点")]
    public GameObject minimapPanel;
    [Tooltip("放置房间图标与连接线的容器，应为一个UI RectTransform")] 
    public RectTransform roomsContainer;
    [Tooltip("房间图标预制体，需带有Image组件或MinimapRoomIcon")] 
    public GameObject roomIconPrefab;

    [Header("视觉样式")]
    [Tooltip("房间图标矩形尺寸（宽, 高）")] public Vector2 roomIconRectSize = new Vector2(36f, 24f);
    [Tooltip("小地图网格间距")] public float mapSpacing = 48f;
    [Tooltip("房间连接线颜色")] public Color connectionColor = new Color(1,1,1,0.6f);
    [Tooltip("房间连接线粗细（像素）")] public float connectionThickness = 4f;

    [Header("状态颜色")]
    public Color colorUnexplored = new Color(0.6f,0.6f,0.6f,0.7f);
    public Color colorExplored = Color.white;
    public Color colorCurrent = new Color(0.2f, 1f, 0.2f, 1f);
    public Color colorCleared = new Color(0.4f,0.6f,1f,1f);

    [Header("房间类型图标（可选）")]
    public Sprite startIcon;
    public Sprite normalIcon;
    public Sprite bossIcon;
    public Sprite treasureIcon;
    public Sprite shopIcon;
    public Sprite endIcon;

    [Header("位置兜底（可选）")]
    [Tooltip("启用基于玩家世界坐标的房间探测兜底，避免触发器或事件缺失导致不刷新")] public bool enablePositionProbe = true;
    [Tooltip("位置探测间隔（秒）")] public float probeInterval = 0.25f;

    // 新增：可见窗口配置与平滑移动
    [Header("视图窗口与动画")]
    [Tooltip("以当前房间为中心的可见半径，2表示5x5窗口")] public int visibilityRadius = 2;
    [Tooltip("面板平滑移动时长（秒）")] public float panDuration = 0.25f;

    // 新增：白色选中方框
    [Header("选中高亮")]
    [Tooltip("用于框住当前本地玩家所在房间的白色方框预制体（可选），若为空则自动创建")]
    public GameObject selectionHighlightPrefab;
    [Tooltip("选中方框边框粗细（像素）")] public float selectionBorderThickness = 3f;
    [Tooltip("相对cell的外扩像素（X/宽, Y/高），用于让方框更大、更醒目")] public Vector2 selectionPadding = new Vector2(8f, 8f);
    [Tooltip("白框移动动画时长（秒）")] public float selectionMoveDuration = 0.2f;
    private RectTransform selectionHighlight;
    private Coroutine selectionMoveRoutine;

    private readonly Dictionary<int, MinimapRoomIcon> roomIdToIcon = new Dictionary<int, MinimapRoomIcon>();
    private readonly List<GameObject> connectionGraphics = new List<GameObject>();
    // 新增：缓存网格坐标与连接可见体
    private readonly Dictionary<int, Vector2Int> roomIdToGrid = new Dictionary<int, Vector2Int>();
    private class ConnectionVisual { public GameObject go; public int fromId; public int toId; public RectTransform rect; }
    private readonly List<ConnectionVisual> connectionVisuals = new List<ConnectionVisual>();

    private bool initialized;
    private Vector2 mapOffset; // 将地图居中用的偏移（已弃用，保持为(0,0)）
    private float probeTimer;
    private Coroutine panRoutine;

    private void OnEnable()
    {
        TryAutoSubscribe();
        RoomEnemyController.OnRoomCleared += HandleRoomCleared;
    }

    private void OnDisable()
    {
        RoomEnemyController.OnRoomCleared -= HandleRoomCleared;
    }

    private void Update()
    {
        if (!initialized) return;
        // 主动查询当前玩家所在房间，更新高亮
        var current = DungeonManager.Instance?.currentPlayerRoom;
        if (current != null)
        {
            HighlightCurrentRoom(current.roomID);
        }

        // 兜底：按玩家位置探测
        if (enablePositionProbe)
        {
            probeTimer += Time.deltaTime;
            if (probeTimer >= probeInterval)
            {
                probeTimer = 0f;
                TryProbePlayerRoomByPosition();
            }
        }
    }

    private void TryAutoSubscribe()
    {
        if (initialized) return;
        var generator = FindObjectOfType<DungeonGenerator>();
        if (generator != null)
        {
            var roomsRO = generator.Rooms;
            var connsRO = generator.Connections;
            if (roomsRO != null && roomsRO.Count > 0)
            {
                InitializeMinimap(roomsRO, connsRO);
            }
            generator.DungeonGenerated += InitializeMinimap;
        }
    }

    private void OnDestroy()
    {
        var generator = FindObjectOfType<DungeonGenerator>();
        if (generator != null)
        {
            generator.DungeonGenerated -= InitializeMinimap;
        }
    }

    public void ToggleMinimapVisibility()
    {
        if (minimapPanel != null)
        {
            minimapPanel.SetActive(!minimapPanel.activeSelf);
        }
    }

    private void InitializeMinimap(IReadOnlyDictionary<int, DungeonLayoutGenerator.DungeonRoom> rooms,
                                   IReadOnlyDictionary<int, DungeonLayoutGenerator.RoomConnection> connections)
    {
        ClearMinimap();
        if (minimapPanel != null) minimapPanel.SetActive(true);

        if (roomsContainer != null)
        {
            roomsContainer.anchorMin = roomsContainer.anchorMax = new Vector2(0.5f, 0.5f);
            roomsContainer.pivot = new Vector2(0.5f, 0.5f);
        }

        mapOffset = Vector2.zero;
        roomIdToGrid.Clear();

        foreach (var kv in rooms)
        {
            var room = kv.Value;
            roomIdToGrid[room.roomID] = room.gridPosition;
            var iconGO = CreateRoomIcon(room);
            roomIdToIcon[room.roomID] = iconGO.GetComponent<MinimapRoomIcon>();
        }

        connectionVisuals.Clear();
        foreach (var kv in connections)
        {
            var conn = kv.Value;
            if (rooms.ContainsKey(conn.fromRoomID) && rooms.ContainsKey(conn.toRoomID))
            {
                var vis = CreateConnectionGraphicReturn(rooms[conn.fromRoomID], rooms[conn.toRoomID]);
                if (vis != null) connectionVisuals.Add(vis);
            }
        }

        // 创建白色选框
        EnsureSelectionHighlight();
        var current = DungeonManager.Instance?.currentPlayerRoom;
        if (current != null)
        {
            AnimatePanToRoom(current.roomID, instant: true);
            UpdateVisibilityWindowCenteredAt(current.roomID);
            MoveSelectionToRoom(current.roomID);
        }

        initialized = true;
    }

    private void EnsureSelectionHighlight()
    {
        if (selectionHighlight != null) return;
        if (roomsContainer == null) return;

        if (selectionHighlightPrefab != null)
        {
            var go = GameObject.Instantiate(selectionHighlightPrefab, roomsContainer);
            selectionHighlight = go.GetComponent<RectTransform>();
        }
        else
        {
            // 动态构建一个白色方框（边框）
            var root = new GameObject("SelectionHighlight", typeof(RectTransform));
            root.transform.SetParent(roomsContainer, false);
            selectionHighlight = root.GetComponent<RectTransform>();
            selectionHighlight.anchorMin = selectionHighlight.anchorMax = new Vector2(0.5f, 0.5f);
            selectionHighlight.pivot = new Vector2(0.5f, 0.5f);

            // 使用4条线段围成边框
            CreateBorderChild(selectionHighlight, "Top",    new Vector2(1f, selectionBorderThickness));
            CreateBorderChild(selectionHighlight, "Bottom", new Vector2(1f, selectionBorderThickness));
            CreateBorderChild(selectionHighlight, "Left",   new Vector2(selectionBorderThickness, 1f));
            CreateBorderChild(selectionHighlight, "Right",  new Vector2(selectionBorderThickness, 1f));
        }

        // 保持在图标之上、玩家标记已删除
        selectionHighlight.SetAsLastSibling();
    }

    private void CreateBorderChild(RectTransform parent, string name, Vector2 size)
    {
        var go = new GameObject(name, typeof(Image));
        go.transform.SetParent(parent, false);
        var img = go.GetComponent<Image>();
        img.color = Color.white;
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = size;
        // 具体定位在MoveSelectionToRoom中统一调整
    }

    private void MoveSelectionToRoom(int roomId)
    {
        if (selectionHighlight == null) return;
        if (!roomIdToIcon.TryGetValue(roomId, out var icon) || icon == null) return;
        var iconRect = icon.GetComponent<RectTransform>();
        if (iconRect == null) return;

        Vector2 targetPos = iconRect.anchoredPosition;
        Vector2 targetSize = roomIconRectSize + new Vector2(selectionBorderThickness * 2f, selectionBorderThickness * 2f) + selectionPadding;

        // 停止上一次动画
        if (selectionMoveRoutine != null) StopCoroutine(selectionMoveRoutine);
        selectionMoveRoutine = StartCoroutine(AnimateSelectionMove(targetPos, targetSize, selectionMoveDuration));

        if (!selectionHighlight.gameObject.activeSelf) selectionHighlight.gameObject.SetActive(true);
    }

    private System.Collections.IEnumerator AnimateSelectionMove(Vector2 targetPos, Vector2 targetSize, float duration)
    {
        if (selectionHighlight == null) yield break;
        Vector2 startPos = selectionHighlight.anchoredPosition;
        Vector2 startSize = selectionHighlight.sizeDelta;
        if (duration <= 0f)
        {
            selectionHighlight.anchoredPosition = targetPos;
            selectionHighlight.sizeDelta = targetSize;
            LayoutSelectionBorders();
            yield break;
        }
        float t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime / duration;
            float s = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t));
            selectionHighlight.anchoredPosition = Vector2.LerpUnclamped(startPos, targetPos, s);
            selectionHighlight.sizeDelta = Vector2.LerpUnclamped(startSize, targetSize, s);
            LayoutSelectionBorders();
            yield return null;
        }
        selectionHighlight.anchoredPosition = targetPos;
        selectionHighlight.sizeDelta = targetSize;
        LayoutSelectionBorders();
    }

    private void LayoutSelectionBorders()
    {
        foreach (Transform child in selectionHighlight)
        {
            var rt = child as RectTransform;
            if (rt == null) continue;
            switch (child.name)
            {
                case "Top":
                    rt.sizeDelta = new Vector2(selectionHighlight.sizeDelta.x, selectionBorderThickness);
                    rt.anchoredPosition = new Vector2(0f, selectionHighlight.sizeDelta.y * 0.5f - selectionBorderThickness * 0.5f);
                    break;
                case "Bottom":
                    rt.sizeDelta = new Vector2(selectionHighlight.sizeDelta.x, selectionBorderThickness);
                    rt.anchoredPosition = new Vector2(0f, -selectionHighlight.sizeDelta.y * 0.5f + selectionBorderThickness * 0.5f);
                    break;
                case "Left":
                    rt.sizeDelta = new Vector2(selectionBorderThickness, selectionHighlight.sizeDelta.y);
                    rt.anchoredPosition = new Vector2(-selectionHighlight.sizeDelta.x * 0.5f + selectionBorderThickness * 0.5f, 0f);
                    break;
                case "Right":
                    rt.sizeDelta = new Vector2(selectionBorderThickness, selectionHighlight.sizeDelta.y);
                    rt.anchoredPosition = new Vector2(selectionHighlight.sizeDelta.x * 0.5f - selectionBorderThickness * 0.5f, 0f);
                    break;
            }
        }
    }

    private void TryProbePlayerRoomByPosition()
    {
        Transform player = null;
        var localPlayerGO = GameManager.Instance?.GetLocalPlayer();
        if (localPlayerGO != null) player = localPlayerGO.transform;
        if (player == null)
        {
            var tagged = GameObject.FindGameObjectWithTag("Player");
            if (tagged != null) player = tagged.transform;
        }
        if (player == null) return;

        var rooms = DungeonManager.Instance?.allRooms;
        if (rooms == null || rooms.Count == 0) return;

        var pos = (Vector2)player.position;
        foreach (var dr in rooms)
        {
            if (dr == null) continue;
            var col = dr.roomBoundary != null ? dr.roomBoundary : dr.GetComponent<Collider2D>();
            if (col != null && col.OverlapPoint(pos))
            {
                HighlightCurrentRoom(dr.roomID);
                return;
            }
        }
    }

    private Vector2 CalculateCenterOffset(IReadOnlyDictionary<int, DungeonLayoutGenerator.DungeonRoom> rooms)
    {
        if (rooms.Count == 0) return Vector2.zero;
        Vector2 sum = Vector2.zero;
        foreach (var r in rooms.Values)
        {
            sum += new Vector2(r.gridPosition.x * mapSpacing, r.gridPosition.y * mapSpacing);
        }
        return sum / rooms.Count;
    }

    private GameObject CreateRoomIcon(DungeonLayoutGenerator.DungeonRoom room)
    {
        if (roomsContainer == null)
        {
            Debug.LogError("DungeonMinimapSystem: roomsContainer 未设置");
            return null;
        }

        GameObject go = GameObject.Instantiate(roomIconPrefab, roomsContainer);
        var rect = go.GetComponent<RectTransform>();
        if (rect == null) rect = go.AddComponent<RectTransform>();
        rect.sizeDelta = roomIconRectSize;
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);

        Vector2 p = new Vector2(room.gridPosition.x * mapSpacing, room.gridPosition.y * mapSpacing);
        rect.anchoredPosition = p;

        var icon = go.GetComponent<MinimapRoomIcon>();
        if (icon == null) icon = go.AddComponent<MinimapRoomIcon>();
        icon.Initialize(this, room);

        if (room.type == DungeonLayoutGenerator.RoomType.Start)
            icon.SetState(MinimapRoomIcon.RoomState.Explored);
        else
            icon.SetState(MinimapRoomIcon.RoomState.Unexplored);

        icon.SetSprite(GetSpriteForType(room.type));
        return go;
    }

    private void CreateConnectionGraphic(DungeonLayoutGenerator.DungeonRoom a, DungeonLayoutGenerator.DungeonRoom b)
    {
        var vis = CreateConnectionGraphicReturn(a, b);
        if (vis != null) connectionVisuals.Add(vis);
    }

    private ConnectionVisual CreateConnectionGraphicReturn(DungeonLayoutGenerator.DungeonRoom a, DungeonLayoutGenerator.DungeonRoom b)
    {
        if (roomsContainer == null) return null;
        var go = new GameObject($"Conn_{a.roomID}_{b.roomID}", typeof(Image));
        go.transform.SetParent(roomsContainer, false);
        var img = go.GetComponent<Image>();
        img.color = connectionColor;

        var ra = new Vector2(a.gridPosition.x * mapSpacing, a.gridPosition.y * mapSpacing);
        var rb = new Vector2(b.gridPosition.x * mapSpacing, b.gridPosition.y * mapSpacing);
        var dir = (rb - ra);
        float length = dir.magnitude;
        float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;

        var rect = go.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = (ra + rb) * 0.5f;
        float endTrim = Mathf.Min(roomIconRectSize.x, roomIconRectSize.y) * 0.5f * 0.6f;
        rect.sizeDelta = new Vector2(Mathf.Max(1f, length - 2f * endTrim), Mathf.Max(1f, connectionThickness));
        rect.localRotation = Quaternion.Euler(0, 0, angle);

        rect.SetAsFirstSibling();

        return new ConnectionVisual { go = go, rect = rect, fromId = a.roomID, toId = b.roomID };
    }

    private Sprite GetSpriteForType(DungeonLayoutGenerator.RoomType type)
    {
        switch (type)
        {
            case DungeonLayoutGenerator.RoomType.Start: return startIcon != null ? startIcon : normalIcon;
            case DungeonLayoutGenerator.RoomType.Boss: return bossIcon != null ? bossIcon : normalIcon;
            case DungeonLayoutGenerator.RoomType.Treasure: return treasureIcon != null ? treasureIcon : normalIcon;
            case DungeonLayoutGenerator.RoomType.Shop: return shopIcon != null ? shopIcon : normalIcon;
            case DungeonLayoutGenerator.RoomType.End: return endIcon != null ? endIcon : normalIcon;
            default: return normalIcon;
        }
    }

    private void HandleRoomCleared(int roomId)
    {
        if (roomIdToIcon.TryGetValue(roomId, out var icon))
        {
            icon.SetState(MinimapRoomIcon.RoomState.Cleared);
        }
    }

    private void HighlightCurrentRoom(int roomId)
    {
        foreach (var kv in roomIdToIcon)
        {
            var icon = kv.Value;
            if (icon == null) continue;
            if (kv.Key == roomId)
                icon.SetState(MinimapRoomIcon.RoomState.Current);
            else if (icon.CurrentState == MinimapRoomIcon.RoomState.Current)
                icon.SetState(MinimapRoomIcon.RoomState.Explored);
        }

        AnimatePanToRoom(roomId, instant: false);
        UpdateVisibilityWindowCenteredAt(roomId);
        MoveSelectionToRoom(roomId);
    }

    private void UpdateVisibilityWindowCenteredAt(int centerRoomId)
    {
        if (!roomIdToGrid.TryGetValue(centerRoomId, out var centerGrid)) return;
        foreach (var kv in roomIdToIcon)
        {
            if (!roomIdToGrid.TryGetValue(kv.Key, out var gp)) continue;
            bool visible = Mathf.Abs(gp.x - centerGrid.x) <= visibilityRadius && Mathf.Abs(gp.y - centerGrid.y) <= visibilityRadius;
            if (kv.Value != null && kv.Value.gameObject.activeSelf != visible)
                kv.Value.gameObject.SetActive(visible);
        }
        foreach (var vis in connectionVisuals)
        {
            bool fromVisible = roomIdToGrid.TryGetValue(vis.fromId, out var g1) && Mathf.Abs(g1.x - centerGrid.x) <= visibilityRadius && Mathf.Abs(g1.y - centerGrid.y) <= visibilityRadius;
            bool toVisible = roomIdToGrid.TryGetValue(vis.toId, out var g2) && Mathf.Abs(g2.x - centerGrid.x) <= visibilityRadius && Mathf.Abs(g2.y - centerGrid.y) <= visibilityRadius;
            bool show = fromVisible && toVisible;
            if (vis.go.activeSelf != show) vis.go.SetActive(show);
        }
    }

    private void AnimatePanToRoom(int roomId, bool instant)
    {
        if (!roomIdToGrid.TryGetValue(roomId, out var gp)) return;
        Vector2 targetContentPos = -(new Vector2(gp.x * mapSpacing, gp.y * mapSpacing));
        if (panRoutine != null) StopCoroutine(panRoutine);
        panRoutine = StartCoroutine(PanRoutine(targetContentPos, instant ? 0f : panDuration));
    }

    private System.Collections.IEnumerator PanRoutine(Vector2 target, float duration)
    {
        if (roomsContainer == null) yield break;
        Vector2 start = roomsContainer.anchoredPosition;
        if (duration <= 0f)
        {
            roomsContainer.anchoredPosition = target;
            yield break;
        }
        float t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime / duration;
            float s = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t));
            roomsContainer.anchoredPosition = Vector2.LerpUnclamped(start, target, s);
            yield return null;
        }
        roomsContainer.anchoredPosition = target;
    }

    private void ClearMinimap()
    {
        foreach (var go in connectionGraphics)
            if (go != null) GameObject.Destroy(go);
        connectionGraphics.Clear();

        if (roomsContainer != null)
            foreach (Transform child in roomsContainer)
                GameObject.Destroy(child.gameObject);

        roomIdToIcon.Clear();
        initialized = false;
        selectionHighlight = null;
    }

    public Color GetColorForState(MinimapRoomIcon.RoomState s)
    {
        switch (s)
        {
            case MinimapRoomIcon.RoomState.Unexplored: return colorUnexplored;
            case MinimapRoomIcon.RoomState.Explored: return colorExplored;
            case MinimapRoomIcon.RoomState.Current: return colorCurrent;
            case MinimapRoomIcon.RoomState.Cleared: return colorCleared;
            default: return Color.white;
        }
    }
} 