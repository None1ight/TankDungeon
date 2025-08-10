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
    private int lastCenteredRoomId = -999; // 使用特殊值表示未初始化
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
        
        // 主动查询当前玩家所在房间，更新高亮和容器位置
        var dungeonManager = DungeonManager.Instance ?? FindObjectOfType<DungeonManager>();
        var current = dungeonManager?.currentPlayerRoom;
        if (current != null)
        {
            // 只在房间实际发生变化时才调用HandleRoomChanged，避免不必要的计算
            if (current.roomID != lastCenteredRoomId)
            {
                Debug.Log($"DungeonMinimapSystem(Update): 检测到房间变化，从 {lastCenteredRoomId} 到 {current.roomID}");
                HandleRoomChanged(current.roomID);
            }
        }
        else
        {
            // 只在已初始化但没有当前房间时输出日志
            if (lastCenteredRoomId != -999)
            {
                Debug.LogWarning("DungeonMinimapSystem(Update): DungeonManager.currentPlayerRoom 为空！");
            }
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

        var dungeonManager = DungeonManager.Instance ?? FindObjectOfType<DungeonManager>();
        var current = dungeonManager?.currentPlayerRoom;
        
        // 如果当前房间为空，尝试找到开始房间并设置
        if (current == null && dungeonManager != null)
        {
            Debug.LogWarning("DungeonManager.currentPlayerRoom 为空，尝试查找开始房间");
            
            if (dungeonManager.allRooms != null)
            {
                foreach (var room in dungeonManager.allRooms)
                {
                    if (room != null && room.isStartRoom)
                    {
                        Debug.Log($"找到开始房间 {room.roomID}，设置为当前房间");
                        dungeonManager.SetCurrentPlayerRoom(room);
                        current = room;
                        break;
                    }
                }
            }
        }
        
        if (current != null)
        {
            // 确保正确初始化当前房间，设置初始居中
            // 使用一个不存在的房间ID来强制触发初始化，而不是-1
            lastCenteredRoomId = -999; // 使用一个明确不存在的ID
            HandleRoomChanged(current.roomID);
            Debug.Log($"地图系统初始化：设置初始房间为 {current.roomID} (是开始房间: {current.isStartRoom})");
        }
        else
        {
            Debug.LogWarning("地图系统初始化时，无法确定当前玩家房间");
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
                // 只在检测到的房间与当前记录的不同时才更新
                if (dr.roomID != lastCenteredRoomId)
                {
                    Debug.Log($"位置探测：检测到玩家在房间 {dr.roomID}，当前记录为 {lastCenteredRoomId}，触发更新");
                    HandleRoomChanged(dr.roomID);
                }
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

    /// <summary>
    /// 处理房间切换（公共方法，供外部调用）
    /// </summary>
    public void HandleRoomChanged(int newRoomId)
    {
        Debug.Log($"DungeonMinimapSystem.HandleRoomChanged 被调用: 新房间ID={newRoomId}, 上次居中房间ID={lastCenteredRoomId}");
        
        if (newRoomId == lastCenteredRoomId) 
        {
            Debug.Log($"房间ID未变化，跳过处理");
            return;
        }

        // 标记状态：上一个房间->Explored，新房间->Current
        if (lastCenteredRoomId != -999 && roomIdToIcon.TryGetValue(lastCenteredRoomId, out var lastIcon) && lastIcon != null)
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
            // 如果是第一次设置房间（使用特殊的初始值），直接设置网格位置而不计算偏移
            if (lastCenteredRoomId == -999)
            {
                Debug.Log($"首次设置房间 {newRoomId}，网格位置 {newGrid}");
                lastCenterGrid = newGrid;
                
                // 开始房间特殊处理：如果开始房间不在地图中心，需要调整容器位置使其居中
                if (roomsContainer != null && newGrid != Vector2Int.zero)
                {
                    Vector2 centeringOffset = new Vector2(-newGrid.x * mapSpacing, -newGrid.y * mapSpacing);
                    roomsContainer.anchoredPosition = centeringOffset;
                    Debug.Log($"开始房间 {newRoomId} 不在原点({newGrid})，调整容器位置到 {centeringOffset} 使其居中显示");
                }
                else
                {
                    Debug.Log($"开始房间 {newRoomId} 在原点，保持容器在初始位置");
                }
            }
            else
            {
                // 额外的安全检查：确保lastCenterGrid已经正确初始化
                // 检查条件修正：lastCenterGrid为零且不是有效的房间网格位置
                bool isLastCenterGridValid = roomIdToGrid.ContainsValue(lastCenterGrid);
                if (lastCenterGrid == Vector2Int.zero && !isLastCenterGridValid)
                {
                    Debug.LogWarning($"检测到lastCenterGrid({lastCenterGrid})未正确初始化，重新获取上一个房间的网格位置");
                    if (roomIdToGrid.TryGetValue(lastCenteredRoomId, out var lastGrid))
                    {
                        lastCenterGrid = lastGrid;
                        Debug.Log($"重新设置lastCenterGrid为 {lastGrid}");
                    }
                    else
                    {
                        Debug.LogWarning($"无法找到房间 {lastCenteredRoomId} 的网格位置，使用当前房间位置作为起点");
                        lastCenterGrid = newGrid;
                        // 这种情况下不移动容器，避免错误的偏移
                        Debug.Log($"设置lastCenterGrid为当前房间网格 {newGrid}，跳过偏移计算");
                        lastCenteredRoomId = newRoomId;
                        return;
                    }
                }

                Vector2Int deltaGrid = newGrid - lastCenterGrid;
                Vector2 offset = new Vector2(-deltaGrid.x * mapSpacing, -deltaGrid.y * mapSpacing);
                Vector2 currentPos = roomsContainer?.anchoredPosition ?? Vector2.zero;
                Vector2 targetPos = currentPos + offset;
                
                Debug.Log($"地图容器位置更新: 当前网格={lastCenterGrid}, 新网格={newGrid}, 偏移={deltaGrid}");
                Debug.Log($"容器位置: 当前={currentPos}, 目标={targetPos}, 偏移量={offset}");
                
                // 安全检查：防止异常的大偏移（超过合理范围的移动可能是计算错误）
                float maxReasonableOffset = mapSpacing * 5f; // 最多允许5个房间距离的偏移
                if (Mathf.Abs(offset.x) > maxReasonableOffset || Mathf.Abs(offset.y) > maxReasonableOffset)
                {
                    Debug.LogError($"检测到异常大的地图偏移量 {offset}，可能存在计算错误！");
                    Debug.LogError($"房间切换：{lastCenteredRoomId}({lastCenterGrid}) → {newRoomId}({newGrid})");
                    Debug.LogError($"跳过此次偏移，保持当前位置");
                    lastCenterGrid = newGrid;
                    lastCenteredRoomId = newRoomId;
                    return;
                }
                
                if (roomsContainer == null)
                {
                    Debug.LogError("roomsContainer 为空！无法更新地图容器位置");
                }
                else
                {
                    if (panRoutine != null) StopCoroutine(panRoutine);
                    panRoutine = StartCoroutine(PanRoutine(targetPos, panDuration));
                }

                lastCenterGrid = newGrid;
            }
        }
        else
        {
            Debug.LogError($"未找到房间ID {newRoomId} 对应的网格位置！");
        }

        lastCenteredRoomId = newRoomId;

        // 更新显示窗口
        UpdateVisibilityWindowCenteredAt(newRoomId);
    }

    /// <summary>
    /// 高亮当前房间（保留方法以兼容现有代码调用）
    /// </summary>
    private void HighlightCurrentRoom(int roomId)
    {
        // 直接调用HandleRoomChanged处理房间切换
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

    /// <summary>
    /// 强制更新地图到指定房间（用于传送等场景）
    /// </summary>
    /// <param name="roomID">目标房间ID</param>
    public void ForceUpdateToRoom(int roomID)
    {
        Debug.Log($"地图系统：强制更新到房间 {roomID}");
        
        // 强制触发房间切换，无论当前状态如何
        var oldCenteredRoomId = lastCenteredRoomId;
        lastCenteredRoomId = -999; // 重置为未初始化状态，强制更新
        HandleRoomChanged(roomID);
        
        Debug.Log($"地图系统：强制更新完成，从房间 {oldCenteredRoomId} 更新到房间 {roomID}");
        
        // 移除RPC同步：每个客户端的地图只跟踪自己的本地玩家
        // 不再同步其他玩家的房间状态到本地地图
    }
    
    // 移除RPC同步方法：每个客户端的地图现在独立跟踪自己的本地玩家
    // 不再需要同步其他玩家的房间状态

    #region 调试方法

    /// <summary>
    /// 测试房间切换功能
    /// </summary>
    [ContextMenu("测试房间切换功能")]
    public void TestRoomSwitching()
    {
        Debug.Log("=== 测试地图系统房间切换功能 ===");
        
        var currentRoom = DungeonManager.Instance?.currentPlayerRoom;
        Debug.Log($"当前玩家房间: {currentRoom?.roomID ?? -1}");
        Debug.Log($"上次居中房间: {lastCenteredRoomId}");
        Debug.Log($"地图容器位置: {roomsContainer?.anchoredPosition}");
        
        if (currentRoom != null)
        {
            Debug.Log($"强制切换到房间 {currentRoom.roomID}");
            lastCenteredRoomId = -1; // 强制触发更新
            HandleRoomChanged(currentRoom.roomID);
        }
        
        Debug.Log("=== 测试完成 ===");
    }

    /// <summary>
    /// 显示地图系统状态信息
    /// </summary>
    [ContextMenu("显示地图系统状态")]
    public void ShowMapSystemStatus()
    {
        Debug.Log("=== 地图系统状态信息 ===");
        Debug.Log($"已初始化: {initialized}");
        Debug.Log($"房间容器: {(roomsContainer != null ? "存在" : "不存在")}");
        Debug.Log($"房间图标数量: {roomIdToIcon.Count}");
        Debug.Log($"连接线数量: {connectionVisuals.Count}");
        Debug.Log($"当前居中房间ID: {lastCenteredRoomId}");
        Debug.Log($"上次居中网格位置: {lastCenterGrid}");
        
        if (roomsContainer != null)
        {
            Debug.Log($"容器位置: {roomsContainer.anchoredPosition}");
            Debug.Log($"容器锚点: {roomsContainer.anchorMin} - {roomsContainer.anchorMax}");
        }
        
        var dungeonManager = DungeonManager.Instance ?? FindObjectOfType<DungeonManager>();
        var currentRoom = dungeonManager?.currentPlayerRoom;
        Debug.Log($"DungeonManager当前房间: {currentRoom?.roomID ?? -1}");
        
        // 显示所有房间的网格位置
        Debug.Log($"=== 房间网格位置映射 (共{roomIdToGrid.Count}个) ===");
        foreach (var kv in roomIdToGrid)
        {
            Debug.Log($"房间 {kv.Key}: 网格位置 {kv.Value}");
        }
        
        // 检查DungeonManager状态
        if (dungeonManager != null)
        {
            Debug.Log($"DungeonManager存在，已注册房间数: {dungeonManager.allRooms?.Count ?? 0}");
            if (DungeonManager.Instance == null)
            {
                Debug.LogWarning("DungeonManager存在于场景中，但Instance为空！可能存在单例初始化问题");
            }
        }
        else
        {
            Debug.LogError("DungeonManager不存在！既没有Instance也没有在场景中找到");
        }
        
        Debug.Log("=== 状态信息结束 ===");
    }

    /// <summary>
    /// 测试传送后的地图同步功能
    /// </summary>
    [ContextMenu("测试传送地图同步")]
    public void TestTeleportMapSync()
    {
        Debug.Log("=== 测试传送地图同步功能 ===");
        
        // 模拟传送到不同房间
        foreach (var kv in roomIdToGrid)
        {
            int roomID = kv.Key;
            if (roomID != lastCenteredRoomId)
            {
                Debug.Log($"模拟传送到房间 {roomID}");
                ForceUpdateToRoom(roomID);
                break;
            }
        }
        
        Debug.Log("=== 传送地图同步测试完成 ===");
    }

    /// <summary>
    /// 重置地图状态（修复异常偏移）
    /// </summary>
    [ContextMenu("重置地图状态")]
    public void ResetMapState()
    {
        Debug.Log("=== 重置地图状态 ===");
        
        // 停止所有动画
        if (panRoutine != null)
        {
            StopCoroutine(panRoutine);
            panRoutine = null;
        }
        
        // 重置状态变量
        lastCenteredRoomId = -999;
        lastCenterGrid = Vector2Int.zero;
        
        // 重置容器位置到原点
        if (roomsContainer != null)
        {
            roomsContainer.anchoredPosition = Vector2.zero;
            Debug.Log("地图容器位置已重置到原点");
        }
        
        // 重新检测当前房间
        var dungeonManager = DungeonManager.Instance ?? FindObjectOfType<DungeonManager>();
        var current = dungeonManager?.currentPlayerRoom;
        if (current != null)
        {
            Debug.Log($"重新设置当前房间: {current.roomID}");
            
            // 如果当前是开始房间，特殊处理
            if (current.isStartRoom)
            {
                Debug.Log("当前是开始房间，进行特殊初始化");
                lastCenteredRoomId = -999; // 强制触发首次设置逻辑
            }
            
            HandleRoomChanged(current.roomID);
        }
        
        Debug.Log("=== 地图状态重置完成 ===");
    }

    /// <summary>
    /// 验证偏移计算（调试用）
    /// </summary>
    [ContextMenu("验证偏移计算")]
    public void VerifyOffsetCalculation()
    {
        Debug.Log("=== 验证地图偏移计算 ===");
        
        Debug.Log($"当前状态:");
        Debug.Log($"  lastCenteredRoomId: {lastCenteredRoomId}");
        Debug.Log($"  lastCenterGrid: {lastCenterGrid}");
        Debug.Log($"  容器位置: {roomsContainer?.anchoredPosition ?? Vector2.zero}");
        Debug.Log($"  mapSpacing: {mapSpacing}");
        
        Debug.Log($"所有房间的网格位置:");
        foreach (var kv in roomIdToGrid)
        {
            var isCurrentRoom = kv.Key == lastCenteredRoomId ? " [当前]" : "";
            Debug.Log($"  房间 {kv.Key}: {kv.Value}{isCurrentRoom}");
        }
        
        // 模拟从当前房间到相邻房间的偏移计算
        if (lastCenteredRoomId != -999 && roomIdToGrid.Count > 1)
        {
            foreach (var kv in roomIdToGrid)
            {
                if (kv.Key != lastCenteredRoomId)
                {
                    var targetGrid = kv.Value;
                    var deltaGrid = targetGrid - lastCenterGrid;
                    var offset = new Vector2(-deltaGrid.x * mapSpacing, -deltaGrid.y * mapSpacing);
                    
                    Debug.Log($"模拟切换到房间 {kv.Key}:");
                    Debug.Log($"  目标网格: {targetGrid}");
                    Debug.Log($"  网格偏移: {deltaGrid}");
                    Debug.Log($"  容器偏移: {offset}");
                    break; // 只检查第一个不同的房间
                }
            }
        }
        
        Debug.Log("=== 偏移计算验证完成 ===");
    }

    /// <summary>
    /// 专门调试开始房间偏移问题
    /// </summary>
    [ContextMenu("调试开始房间偏移")]
    public void DebugStartRoomOffset()
    {
        Debug.Log("=== 调试开始房间偏移问题 ===");
        
        // 找到开始房间
        DungeonRoom startRoom = null;
        var dungeonManager = DungeonManager.Instance ?? FindObjectOfType<DungeonManager>();
        if (dungeonManager?.allRooms != null)
        {
            foreach (var room in dungeonManager.allRooms)
            {
                if (room != null && room.isStartRoom)
                {
                    startRoom = room;
                    break;
                }
            }
        }
        
        if (startRoom != null)
        {
            Debug.Log($"找到开始房间: ID={startRoom.roomID}, 名称={startRoom.roomName}");
            
            if (roomIdToGrid.TryGetValue(startRoom.roomID, out var startGrid))
            {
                Debug.Log($"开始房间网格位置: {startGrid}");
                
                // 计算如果从开始房间切换到其他房间的偏移
                foreach (var kv in roomIdToGrid)
                {
                    if (kv.Key != startRoom.roomID)
                    {
                        var targetGrid = kv.Value;
                        var deltaGrid = targetGrid - startGrid;
                        var offset = new Vector2(-deltaGrid.x * mapSpacing, -deltaGrid.y * mapSpacing);
                        
                        Debug.Log($"从开始房间({startRoom.roomID})到房间({kv.Key}):");
                        Debug.Log($"  网格: {startGrid} → {targetGrid}");
                        Debug.Log($"  偏移: {deltaGrid} → 容器偏移: {offset}");
                        break; // 只显示第一个例子
                    }
                }
            }
            else
            {
                Debug.LogError($"开始房间 {startRoom.roomID} 没有网格位置记录！");
            }
        }
        else
        {
            Debug.LogError("未找到开始房间！");
        }
        
        Debug.Log($"当前系统状态:");
        Debug.Log($"  lastCenteredRoomId: {lastCenteredRoomId}");
        Debug.Log($"  lastCenterGrid: {lastCenterGrid}");
        Debug.Log($"  容器当前位置: {roomsContainer?.anchoredPosition ?? Vector2.zero}");
        
        Debug.Log("=== 开始房间偏移调试完成 ===");
    }

    /// <summary>
    /// 模拟从开始房间切换到其他房间
    /// </summary>
    [ContextMenu("模拟开始房间切换")]
    public void SimulateStartRoomSwitch()
    {
        Debug.Log("=== 模拟开始房间切换 ===");
        
        // 先重置到开始房间状态
        var dungeonManager = DungeonManager.Instance ?? FindObjectOfType<DungeonManager>();
        DungeonRoom startRoom = null;
        
        if (dungeonManager?.allRooms != null)
        {
            foreach (var room in dungeonManager.allRooms)
            {
                if (room != null && room.isStartRoom)
                {
                    startRoom = room;
                    break;
                }
            }
        }
        
        if (startRoom != null)
        {
            Debug.Log($"重置到开始房间状态: {startRoom.roomID}");
            
            // 重置状态
            lastCenteredRoomId = -999;
            lastCenterGrid = Vector2Int.zero;
            if (roomsContainer != null)
            {
                roomsContainer.anchoredPosition = Vector2.zero;
            }
            
            // 初始化开始房间
            HandleRoomChanged(startRoom.roomID);
            
            // 等待一帧后切换到其他房间
            StartCoroutine(SimulateDelayedSwitch());
        }
        else
        {
            Debug.LogError("未找到开始房间！");
        }
    }
    
    private System.Collections.IEnumerator SimulateDelayedSwitch()
    {
        yield return new WaitForSeconds(1f);
        
        // 找到第一个非开始房间
        foreach (var kv in roomIdToGrid)
        {
            var dungeonManager = DungeonManager.Instance ?? FindObjectOfType<DungeonManager>();
            var room = dungeonManager?.GetRoomByID(kv.Key);
            if (room != null && !room.isStartRoom)
            {
                Debug.Log($"模拟切换到房间 {kv.Key}");
                HandleRoomChanged(kv.Key);
                break;
            }
        }
         }

    /// <summary>
    /// 测试返回开始房间的功能
    /// </summary>
    [ContextMenu("测试返回开始房间")]
    public void TestReturnToStartRoom()
    {
        Debug.Log("=== 测试返回开始房间功能 ===");
        
        // 查找开始房间
        var dungeonManager = DungeonManager.Instance ?? FindObjectOfType<DungeonManager>();
        DungeonRoom startRoom = null;
        
        if (dungeonManager?.allRooms != null)
        {
            foreach (var room in dungeonManager.allRooms)
            {
                if (room != null && room.isStartRoom)
                {
                    startRoom = room;
                    break;
                }
            }
        }
        
        if (startRoom != null)
        {
            Debug.Log($"找到开始房间: ID={startRoom.roomID}, 名称={startRoom.roomName}");
            
            // 验证房间ID是否正确
            if (startRoom.roomID != 0)
            {
                Debug.LogError($"开始房间ID错误！当前ID={startRoom.roomID}，应该是0");
            }
            
            // 强制更新到开始房间
            Debug.Log("强制更新地图到开始房间...");
            ForceUpdateToRoom(startRoom.roomID);
            
            // 同时更新DungeonManager
            if (dungeonManager != null)
            {
                dungeonManager.SetCurrentPlayerRoom(startRoom);
            }
        }
        else
        {
            Debug.LogError("未找到开始房间！尝试场景搜索...");
            
            // 尝试场景搜索
            DungeonRoom[] allRooms = FindObjectsOfType<DungeonRoom>();
            foreach (var room in allRooms)
            {
                if (room != null && room.isStartRoom)
                {
                    Debug.LogWarning($"场景中找到开始房间: {room.roomName}, ID={room.roomID}");
                    ForceUpdateToRoom(room.roomID);
                    break;
                }
            }
        }
        
        Debug.Log("=== 测试返回开始房间完成 ===");
    }

    /// <summary>
    /// 调试多人模式地图同步行为
    /// </summary>
    [ContextMenu("调试多人模式地图行为")]
    public void DebugMultiplayerMapBehavior()
    {
        Debug.Log("=== 调试多人模式地图行为 ===");
        
        Debug.Log($"当前网络状态: 连接={PhotonNetwork.IsConnected}, 房间内={PhotonNetwork.InRoom}");
        Debug.Log($"当前地图状态: lastCenteredRoomId={lastCenteredRoomId}");
        
        var dungeonManager = DungeonManager.Instance ?? FindObjectOfType<DungeonManager>();
        if (dungeonManager != null)
        {
            var currentRoom = dungeonManager.currentPlayerRoom;
            Debug.Log($"DungeonManager当前房间: {currentRoom?.roomID ?? -1} ({currentRoom?.roomName ?? "无"})");
        }
        
        // 检查场景中的所有玩家
        var allPlayers = FindObjectsOfType<PlayerController>();
        Debug.Log($"场景中玩家数量: {allPlayers.Length}");
        
        foreach (var player in allPlayers)
        {
            if (player != null)
            {
                var photonView = player.GetComponent<PhotonView>();
                bool isLocal = photonView != null ? photonView.IsMine : true;
                Debug.Log($"玩家: {player.name}, 是本地玩家: {isLocal}, PhotonViewID: {photonView?.ViewID ?? -1}");
            }
        }
        
        // 检查本地玩家
        var localPlayer = GameManager.Instance?.GetLocalPlayer();
        if (localPlayer != null)
        {
            Debug.Log($"GameManager本地玩家: {localPlayer.name}");
        }
        else
        {
            Debug.LogWarning("GameManager未找到本地玩家");
        }
        
        Debug.Log("=== 多人模式地图行为调试完成 ===");
    }

    #endregion
} 