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

    // 相对偏移居中方案的跟踪字段
    private int lastCenteredRoomId = -1;
    private Vector2Int lastCenterGrid;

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

        var current = DungeonManager.Instance?.currentPlayerRoom;
        if (current != null)
        {
            HandleRoomChanged(current.roomID);
        }

        initialized = true;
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
                HandleRoomChanged(dr.roomID);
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

    private void HandleRoomChanged(int newRoomId)
    {
        if (newRoomId == lastCenteredRoomId) return;

        // 标记状态：上一个房间->Explored，新房间->Current
        if (lastCenteredRoomId != -1 && roomIdToIcon.TryGetValue(lastCenteredRoomId, out var lastIcon) && lastIcon != null)
        {
            lastIcon.SetState(MinimapRoomIcon.RoomState.Explored);
        }
        if (roomIdToIcon.TryGetValue(newRoomId, out var newIcon) && newIcon != null)
        {
            newIcon.SetState(MinimapRoomIcon.RoomState.Current);
        }

        // 计算相对偏移并平移容器
        if (roomIdToGrid.TryGetValue(newRoomId, out var newGrid))
        {
            Vector2Int deltaGrid = newGrid - lastCenterGrid;
            Vector2 offset = new Vector2(-deltaGrid.x * mapSpacing, -deltaGrid.y * mapSpacing);
            Vector2 targetPos = roomsContainer.anchoredPosition + offset;
            if (panRoutine != null) StopCoroutine(panRoutine);
            panRoutine = StartCoroutine(PanRoutine(targetPos, panDuration));

            lastCenterGrid = newGrid;
        }

        lastCenteredRoomId = newRoomId;

        // 更新显示窗口
        UpdateVisibilityWindowCenteredAt(newRoomId);
    }

    private void HighlightCurrentRoom(int roomId)
    {
        // 此方法改为仅用于状态更新与相对偏移
        HandleRoomChanged(roomId);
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

    // 绝对居中改为相对偏移，不再使用按房间绝对坐标定位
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