using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Photon.Pun;
using System;
using System.Linq;

/// <summary>
/// 房间胜利奖励系统 - 处理三选一升级面板
/// </summary>
public class RoomVictoryRewardSystem : MonoBehaviourPun
{
    public static RoomVictoryRewardSystem LocalInstance { get; private set; }

    [Header("奖励配置")]
    [Tooltip("每次显示的奖励选项数量")]
    public int rewardOptionsCount = 3;
    
    [Tooltip("武器奖励权重")]
    [Range(0,1)]
    public float weaponRewardWeight = 0.4f;
    
    [Tooltip("武器升级奖励权重")]
    [Range(0,1)]
    public float weaponUpgradeWeight = 0.3f;
    
    [Tooltip("道具奖励权重")]
    [Range(0,1)]
    public float itemRewardWeight = 0.3f;

    [Header("奖励池配置")]
    [Tooltip("武器数据库")]
    public WeaponDatabase weaponDatabase;
    
    [Tooltip("道具数据库")]
    public ItemDatabase itemDatabase;

    [Header("UI引用")]
    [Tooltip("三选一面板")]
    public GameObject rewardChoicePanel;
    
    [Tooltip("固定的3个奖励Cell")]
    public RewardCellUI[] fixedRewardCells = new RewardCellUI[3];
    
    [Tooltip("确认选择按钮")]
    public Button confirmSelectionButton;
    
    [Header("多人等待UI")]
    [Tooltip("等待其他玩家的提示面板")]
    public GameObject waitingPanel;
    [Tooltip("等待提示文本")]
    public Text waitingText;
    [Tooltip("等待玩家列表文本")]
    public Text waitingPlayersText;
    
    [Header("武器升级配置")]
    [Tooltip("每次升级的伤害加成")]
    public float damageUpgradeAmount = 5f;
    
    [Tooltip("每次升级的射速加成(减少间隔)")]
    public float fireRateUpgradeAmount = 0.05f;
    
    [Tooltip("每次升级的弹药加成")]
    public int ammoUpgradeAmount = 3;

    [Header("动画设置")]
    [Tooltip("面板出现动画持续时间")]
    public float panelAnimationDuration = 0.5f;
    [Tooltip("奖励卡片依次出现的间隔时间")]
    public float cardAnimationDelay = 0.1f;
    [Tooltip("动画缓动类型")]
    public AnimationCurve animationCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

    // 事件
    public static event Action<RewardOption> OnRewardSelected;
    public static event Action OnRewardSelectionComplete;

    // 当前奖励选项
    private List<RewardOption> currentRewardOptions = new List<RewardOption>();
    public bool isSelectionActive = false;
    
    // UI状态追踪
    private List<RewardCellUI> rewardCells = new List<RewardCellUI>();
    private RewardCellUI currentSelectedCell = null;
    private float lastSelectionTime = 0f;
    
    // 动画相关变量
    private Coroutine panelAnimationCoroutine;
    private CanvasGroup panelCanvasGroup;
    
    // 多人等待相关变量
    private Dictionary<string, bool> playerSelectionStatus = new Dictionary<string, bool>();
    private bool isWaitingForOtherPlayers = false;
    private int currentRoomID = -1;

    #region 奖励选项数据结构
    [System.Serializable]
    public class RewardOption
    {
        public RewardType type;
        public string itemId;
        public string displayName;
        public string description;
        public Sprite icon;
        public bool isUpgrade;
        public ItemRarity rarity = ItemRarity.Common;
        
        public enum RewardType
        {
            Weapon,
            Item,
            WeaponUpgrade,
            WeaponUnlock
        }
    }
    #endregion

    private void Awake()
    {
        LocalInstance = this;
    }

    private void Start()
    {
        InitializeSystem();
        
        // 监听房间清理完成事件
        RoomEnemyController.OnRoomCleared += OnRoomCleared;
        
        // 监听玩家离开房间事件
        if (PhotonNetworkManager.Instance != null)
        {
            PhotonNetworkManager.Instance.OnPlayerLeftRoomEvent += OnPhotonPlayerLeftRoom;
        }
    }

    private void InitializeSystem()
    {
        // 确保PhotonView组件存在
        if (photonView == null)
        {
            PhotonView pv = GetComponent<PhotonView>();
            if (pv == null)
            {
                pv = gameObject.AddComponent<PhotonView>();
            }
        }
        
        // 确保数据库存在
        if (weaponDatabase == null)
        {
            weaponDatabase = Resources.Load<WeaponDatabase>("Config/WeaponDatabase");
            if (weaponDatabase == null)
            {
                Debug.LogWarning("WeaponDatabase not found in Resources/Config/WeaponDatabase");
            }
        }
        
        if (itemDatabase == null)
        {
            itemDatabase = Resources.Load<ItemDatabase>("Config/ItemDatabase");
            if (itemDatabase == null)
            {
                Debug.LogWarning("ItemDatabase not found in Resources/Config/ItemDatabase");
            }
        }

        // 初始隐藏面板
        if (rewardChoicePanel != null)
        {
            rewardChoicePanel.SetActive(false);
        }
        
        // 初始隐藏等待面板
        if (waitingPanel != null)
        {
            waitingPanel.SetActive(false);
        }
    }

    #region 房间胜利处理
    private void OnRoomCleared(int roomId)
    {
        currentRoomID = roomId;
        InitializeMultiplayerWaitingSystem();
        
        // 🔥 修复：立即锁定房间门，防止玩家在选择期间离开
        if (PhotonNetwork.IsConnected && PhotonNetwork.CurrentRoom != null && PhotonNetwork.PlayerList.Length > 1)
        {
            // 多人游戏：立即锁定门
            if (PhotonNetwork.IsMasterClient && DoorNetworkManager.Instance != null)
            {
                Debug.Log($"房间清理完成，立即锁定房间 {roomId} 的门（防止玩家在选择期间离开）");
                DoorNetworkManager.Instance.LockRoomDoors(roomId);
            }
            isWaitingForOtherPlayers = true; // 设置等待状态
        }
        
        StartCoroutine(DelayedShowRewardSelection());
    }
    
    private System.Collections.IEnumerator DelayedShowRewardSelection()
    {
        yield return null;
        isSelectionActive = false;
        ShowRewardSelection();
        
        // 主机额外发送RPC确保所有客户端显示
        if (PhotonNetwork.IsConnected && PhotonNetwork.IsMasterClient)
        {
            yield return new WaitForSeconds(0.5f);
            if (photonView != null)
            {
                photonView.RPC("EnsureRewardSelectionRPC", RpcTarget.Others);
            }
        }
    }
    
    [PunRPC]
    private void EnsureRewardSelectionRPC()
    {
        if (!isSelectionActive)
        {
            ShowRewardSelection();
        }
    }
    #endregion

    #region 奖励显示
    public void ShowRewardSelection()
    {
        if (isSelectionActive) return;

        // 验证必要的组件
        if (rewardChoicePanel == null)
        {
            Debug.LogError("Reward panel not configured");
            return;
        }
        
        if (fixedRewardCells == null || fixedRewardCells.Length == 0)
        {
            Debug.LogError("Fixed reward cells not configured");
            return;
        }

        isSelectionActive = true;
        
        try
        {
            GenerateRewardOptions();
            DisplayRewardUI();
            
            // 通知其他玩家
            if (PhotonNetwork.IsConnected && photonView != null)
            {
                string playerName = PhotonNetwork.LocalPlayer?.NickName ?? "SinglePlayer";
                photonView.RPC("NotifyRewardSelectionStarted", RpcTarget.Others, playerName);
            }
        }
        catch (System.Exception e)
        {
            Debug.LogError($"Failed to show reward selection: {e.Message}");
            isSelectionActive = false;
        }
    }
    #endregion

    #region 奖励生成逻辑
    private void GenerateRewardOptions()
    {
        currentRewardOptions.Clear();
        HashSet<string> usedItemIds = new HashSet<string>();
        int maxAttempts = rewardOptionsCount * 3;
        int attempts = 0;
        
        SetPlayerSpecificRandomSeed();
        
        while (currentRewardOptions.Count < rewardOptionsCount && attempts < maxAttempts)
        {
            attempts++;
            RewardOption option = GenerateRandomReward();
            
            if (option != null && !usedItemIds.Contains(option.itemId))
            {
                currentRewardOptions.Add(option);
                usedItemIds.Add(option.itemId);
            }
        }
        
        // 如果生成的奖励不足，用不重复的道具填充
        attempts = 0;
        while (currentRewardOptions.Count < rewardOptionsCount && attempts < maxAttempts)
        {
            attempts++;
            var fallbackOption = GenerateItemReward();
            
            if (fallbackOption != null && !usedItemIds.Contains(fallbackOption.itemId))
            {
                currentRewardOptions.Add(fallbackOption);
                usedItemIds.Add(fallbackOption.itemId);
            }
        }
    }
    
    private void SetPlayerSpecificRandomSeed()
    {
        int playerSpecificSeed = System.DateTime.Now.Millisecond + (int)(Time.unscaledTime * 1000);
        
        if (PhotonNetwork.IsConnected && PhotonNetwork.LocalPlayer != null)
        {
            int playerHash = PhotonNetwork.LocalPlayer.ActorNumber * 7919;
            if (!string.IsNullOrEmpty(PhotonNetwork.LocalPlayer.NickName))
            {
                playerHash += PhotonNetwork.LocalPlayer.NickName.GetHashCode() * 1009;
            }
            playerSpecificSeed = (playerSpecificSeed + playerHash + UnityEngine.Random.Range(0, 10000)) % int.MaxValue;
        }
        else
        {
            playerSpecificSeed = (playerSpecificSeed + UnityEngine.Random.Range(0, 10000)) % int.MaxValue;
        }
        
        UnityEngine.Random.InitState(playerSpecificSeed);
    }

    private RewardOption GenerateRandomReward()
    {
        var ownedWeapons = WeaponUpgradeSystem.Instance?.GetOwnedWeapons();
        float adjustedWeaponUpgradeWeight = (ownedWeapons != null && ownedWeapons.Count > 0) ? weaponUpgradeWeight : 0f;
        
        float totalWeight = weaponRewardWeight + adjustedWeaponUpgradeWeight + itemRewardWeight;
        if (totalWeight <= 0) totalWeight = 1f;
        
        float roll = UnityEngine.Random.Range(0f, totalWeight);
        
        if (roll < adjustedWeaponUpgradeWeight && ownedWeapons != null && ownedWeapons.Count > 0)
        {
            return GenerateWeaponUpgradeReward();
        }
        else if (roll < adjustedWeaponUpgradeWeight + weaponRewardWeight)
        {
            return GenerateNewWeaponReward();
        }
        else
        {
            return GenerateItemReward();
        }
    }

    private RewardOption GenerateWeaponUpgradeReward()
    {
        var ownedWeapons = WeaponUpgradeSystem.Instance?.GetOwnedWeapons();
        
        if (ownedWeapons == null || ownedWeapons.Count == 0)
        {
            return GenerateNewWeaponReward();
        }

        var randomWeapon = ownedWeapons[UnityEngine.Random.Range(0, ownedWeapons.Count)];
        
        return new RewardOption
        {
            type = RewardOption.RewardType.WeaponUpgrade,
            itemId = randomWeapon.weaponID,
            displayName = $"{randomWeapon.weaponName} 升级",
            description = $"提升 {randomWeapon.weaponName} 的性能\n+{damageUpgradeAmount} 伤害\n+{ammoUpgradeAmount} 弹药容量\n射速提升",
            icon = randomWeapon.weaponIcon,
            isUpgrade = true,
            rarity = ItemRarity.Epic
        };
    }

    private RewardOption GenerateNewWeaponReward()
    {
        if (weaponDatabase == null || weaponDatabase.allWeapons.Count == 0)
        {
            return GenerateItemReward();
        }

        var availableWeapons = weaponDatabase.allWeapons.FindAll(w => 
            w != null && (w.source == WeaponSource.EnemyDrop || w.source == WeaponSource.BossDrop));
        
        if (availableWeapons.Count == 0)
        {
            return GenerateItemReward();
        }

        var randomWeapon = availableWeapons[UnityEngine.Random.Range(0, availableWeapons.Count)];
        var weaponData = randomWeapon.ToWeaponData();
        
        return new RewardOption
        {
            type = RewardOption.RewardType.Weapon,
            itemId = weaponData.weaponID,
            displayName = weaponData.weaponName,
            description = $"获得新武器: {weaponData.weaponName}\n伤害: {weaponData.bulletDamage}\n射速: {weaponData.fireRate:F2}s\n弹药: {weaponData.maxAmmo}",
            icon = weaponData.weaponIcon,
            isUpgrade = false,
            rarity = ItemRarity.Rare
        };
    }

    private RewardOption GenerateItemReward()
    {
        if (itemDatabase == null || itemDatabase.allItems.Count == 0)
        {
            return null;
        }

        var droppableItems = itemDatabase.GetDroppableItems();
        if (droppableItems.Count == 0)
        {
            return null;
        }

        var randomItem = droppableItems[UnityEngine.Random.Range(0, droppableItems.Count)];
        var itemData = randomItem.ToItemData();
        
        return new RewardOption
        {
            type = RewardOption.RewardType.Item,
            itemId = itemData.itemID,
            displayName = itemData.itemName,
            description = itemData.GetFullDescription(),
            icon = itemData.itemIcon,
            isUpgrade = false,
            rarity = itemData.rarity
        };
    }
    #endregion

    #region UI显示
    private void DisplayRewardUI()
    {
        rewardCells.Clear();
        currentSelectedCell = null;
        
        if (rewardChoicePanel != null)
        {
            // 确保面板有CanvasGroup组件用于动画
            if (panelCanvasGroup == null)
            {
                panelCanvasGroup = rewardChoicePanel.GetComponent<CanvasGroup>();
                if (panelCanvasGroup == null)
                {
                    panelCanvasGroup = rewardChoicePanel.AddComponent<CanvasGroup>();
                }
            }
            
            // 先设置初始状态，避免闪烁
            rewardChoicePanel.transform.localScale = Vector3.zero;
            panelCanvasGroup.alpha = 0f;
            panelCanvasGroup.interactable = false;
            panelCanvasGroup.blocksRaycasts = false;
            
            // 然后激活面板
            rewardChoicePanel.SetActive(true);
        }
        
        // 预先设置所有奖励卡片为隐藏状态，避免闪烁
        for (int i = 0; i < fixedRewardCells.Length; i++)
        {
            if (fixedRewardCells[i] != null)
            {
                // 确保每个卡片都有CanvasGroup并设置为隐藏
                CanvasGroup cardCanvasGroup = fixedRewardCells[i].GetComponent<CanvasGroup>();
                if (cardCanvasGroup == null)
                {
                    cardCanvasGroup = fixedRewardCells[i].gameObject.AddComponent<CanvasGroup>();
                }
                
                // 立即设置为完全隐藏状态
                cardCanvasGroup.alpha = 0f;
                cardCanvasGroup.interactable = false;
                cardCanvasGroup.blocksRaycasts = false;
                fixedRewardCells[i].transform.localScale = Vector3.one * 0.5f;
            }
        }
        
        // 使用固定的cell，直接设置数据
        for (int i = 0; i < currentRewardOptions.Count && i < fixedRewardCells.Length; i++)
        {
            if (fixedRewardCells[i] != null)
            {
                SetupFixedCell(fixedRewardCells[i], currentRewardOptions[i], i);
            }
            else
            {
                Debug.LogWarning($"Fixed reward cell [{i}] not configured");
            }
        }
        
        // 隐藏多余的cell
        for (int i = currentRewardOptions.Count; i < fixedRewardCells.Length; i++)
        {
            if (fixedRewardCells[i] != null)
            {
                fixedRewardCells[i].gameObject.SetActive(false);
            }
        }
        
        // 设置确认按钮
        if (confirmSelectionButton != null)
        {
            confirmSelectionButton.onClick.RemoveAllListeners();
            confirmSelectionButton.onClick.AddListener(ConfirmSelection);
            confirmSelectionButton.interactable = false;
        }
        else
        {
            Debug.LogWarning("Confirm button not found");
        }
        
        // 最后开始动画
        if (rewardChoicePanel != null)
        {
            if (panelAnimationCoroutine != null)
            {
                StopCoroutine(panelAnimationCoroutine);
            }
            panelAnimationCoroutine = StartCoroutine(AnimateRewardPanelIn());
        }
    }

    private void SetupFixedCell(RewardCellUI cellUI, RewardOption option, int index)
    {
        if (cellUI == null) return;
        
        // 先确保CanvasGroup存在并设置初始状态
        CanvasGroup cardCanvasGroup = cellUI.GetComponent<CanvasGroup>();
        if (cardCanvasGroup == null)
        {
            cardCanvasGroup = cellUI.gameObject.AddComponent<CanvasGroup>();
        }
        
        // 立即设置为隐藏状态，防止闪烁
        cardCanvasGroup.alpha = 0f;
        cardCanvasGroup.interactable = false;
        cardCanvasGroup.blocksRaycasts = false;
        cellUI.transform.localScale = Vector3.one * 0.5f;
        
        // 然后激活并设置数据
        cellUI.gameObject.SetActive(true);
        rewardCells.Add(cellUI);
        cellUI.Setup(option, OnCellSelected);
    }
    #endregion

    #region 奖励选择处理
    private void OnCellSelected(RewardCellUI clickedCell)
    {
        // 如果点击的是已选中的cell，取消选中
        if (currentSelectedCell == clickedCell)
        {
            currentSelectedCell.ForceSetSelected(false);
            currentSelectedCell = null;
            UpdateConfirmButtonState();
            return;
        }
        
        // 取消之前选中的cell
        if (currentSelectedCell != null)
        {
            currentSelectedCell.ForceSetSelected(false);
        }
        
        // 设置新的选中cell
        currentSelectedCell = clickedCell;
        currentSelectedCell.ForceSetSelected(true);
        lastSelectionTime = Time.time;
        
        UpdateConfirmButtonState();
    }
    
    private void UpdateConfirmButtonState()
    {
        if (confirmSelectionButton != null)
        {
            confirmSelectionButton.interactable = currentSelectedCell != null;
        }
    }
    
    public void ConfirmSelection()
    {
        if (currentSelectedCell == null || !isSelectionActive) return;
        
        // 防止意外的快速确认
        float timeSinceSelection = Time.time - lastSelectionTime;
        if (timeSinceSelection < 0.2f) return;
        
        // 查找当前选中cell对应的索引
        int selectedIndex = rewardCells.IndexOf(currentSelectedCell);
        if (selectedIndex >= 0 && selectedIndex < currentRewardOptions.Count)
        {
            OnRewardOptionSelected(selectedIndex);
        }
        else
        {
            Debug.LogError("Could not find selected reward index");
        }
    }
    
    public void OnRewardOptionSelected(int optionIndex)
    {
        if (!isSelectionActive || optionIndex >= currentRewardOptions.Count) 
        {
            Debug.LogWarning($"Invalid reward selection: active={isSelectionActive}, index={optionIndex}, count={currentRewardOptions.Count}");
            return;
        }

        var selectedOption = currentRewardOptions[optionIndex];
        ApplyRewardSelection(optionIndex);
    }

    private void ApplyRewardSelection(int optionIndex)
    {
        if (optionIndex >= currentRewardOptions.Count) return;

        var selectedOption = currentRewardOptions[optionIndex];
        
        // 本地应用奖励
        ApplyReward(selectedOption);
        
        // 隐藏奖励选择UI
        HideRewardSelection();
        
        // 触发事件
        OnRewardSelected?.Invoke(selectedOption);
        
        // 处理多人等待逻辑
        HandlePlayerSelectionCompleted();
    }
    
    private void HandlePlayerSelectionCompleted()
    {
        string localPlayerName = PhotonNetwork.LocalPlayer?.NickName ?? "SinglePlayer";
        
        // 如果是单人游戏，直接完成
        if (!PhotonNetwork.IsConnected || PhotonNetwork.CurrentRoom == null || PhotonNetwork.PlayerList.Length <= 1)
        {
            OnRewardSelectionComplete?.Invoke();
            return;
        }
        
        // 通知所有玩家当前玩家已完成选择
        if (photonView != null)
        {
            photonView.RPC("RPC_PlayerCompletedSelection", RpcTarget.All, localPlayerName);
        }
    }

    private void ApplyReward(RewardOption option)
    {
        if (option == null)
        {
            Debug.LogError("Reward option is null");
            return;
        }

        switch (option.type)
        {
            case RewardOption.RewardType.Weapon:
                if (WeaponUpgradeSystem.Instance != null)
                {
                    WeaponUpgradeSystem.Instance.UnlockWeapon(option.itemId);
                    
                    // 🔥 修复：移除武器解锁同步RPC
                    // 武器解锁应该只影响本地玩家，不应该同步给其他玩家
                    Debug.Log($"[奖励系统] 本地玩家解锁武器: {option.itemId} (不同步给其他玩家)");
                    
                    // 原本的错误代码：会导致全队都解锁相同武器
                    // if (PhotonNetwork.IsConnected && photonView != null)
                    // {
                    //     photonView.RPC("SyncWeaponUnlock", RpcTarget.Others, option.itemId);
                    // }
                }
                else
                {
                    Debug.LogError("WeaponUpgradeSystem.Instance is null");
                }
                break;
                
            case RewardOption.RewardType.WeaponUnlock:
                if (WeaponUpgradeSystem.Instance != null)
                {
                    WeaponUpgradeSystem.Instance.UnlockWeapon(option.itemId);
                    
                    // 🔥 修复：移除武器解锁同步RPC
                    // 武器解锁应该只影响本地玩家，不应该同步给其他玩家
                    Debug.Log($"[奖励系统] 本地玩家解锁武器: {option.itemId} (不同步给其他玩家)");
                    
                    // 原本的错误代码：会导致全队都解锁相同武器
                    // if (PhotonNetwork.IsConnected && photonView != null)
                    // {
                    //     photonView.RPC("SyncWeaponUnlock", RpcTarget.Others, option.itemId);
                    // }
                }
                else
                {
                    Debug.LogError("WeaponUpgradeSystem.Instance is null");
                }
                break;
                
            case RewardOption.RewardType.WeaponUpgrade:
                try
                {
                    UpgradeWeapon(option.itemId);
                    
                    // 🔥 修复：移除武器升级同步RPC
                    // 武器升级奖励应该只影响本地玩家，不应该同步给其他玩家
                    Debug.Log($"[奖励系统] 本地玩家获得武器升级: {option.itemId} (不同步给其他玩家)");
                    
                    // 原本的错误代码：会导致全队都获得相同武器升级
                    // if (PhotonNetwork.IsConnected && photonView != null)
                    // {
                    //     SyncWeaponUpgrade(option.itemId);
                    // }
                }
                catch (System.Exception e)
                {
                    Debug.LogError($"Error upgrading weapon: {e.Message}");
                }
                break;
                
            case RewardOption.RewardType.Item:
                if (ItemManager.Instance != null)
                {
                    try
                    {
                        ItemManager.Instance.AddItem(option.itemId);
                        
                        // 🔥 修复：移除道具奖励的RPC同步
                        // 奖励道具应该只给选择的玩家，不应该同步给其他玩家
                        Debug.Log($"[奖励系统] 玩家获得道具奖励: {option.itemId} (仅本地玩家)");
                        
                        // 原本的错误代码：会导致全队都获得奖励
                        // if (PhotonNetwork.IsConnected && photonView != null)
                        // {
                        //     photonView.RPC("SyncItemAdd", RpcTarget.Others, option.itemId);
                        // }
                    }
                    catch (System.Exception e)
                    {
                        Debug.LogError($"Error adding item: {e.Message}");
                    }
                }
                else
                {
                    Debug.LogError("ItemManager.Instance is null");
                }
                break;
        }
        
        // 播放获得奖励音效
        if (AudioManager.Instance != null)
        {
            AudioManager.Instance.PlayRandomUpgradeSound();
        }
    }

    private void UpgradeWeapon(string weaponId)
    {
        if (WeaponUpgradeSystem.Instance == null) return;
        
        var weaponData = WeaponUpgradeSystem.Instance.GetWeaponData(weaponId);
        if (weaponData == null) return;
        
        // 升级武器属性
        weaponData.bulletDamage += damageUpgradeAmount;
        weaponData.fireRate = Mathf.Max(0.1f, weaponData.fireRate - fireRateUpgradeAmount);
        weaponData.maxAmmo += ammoUpgradeAmount;
    }

    private void HideRewardSelection()
    {
        // 停止正在进行的动画
        if (panelAnimationCoroutine != null)
        {
            StopCoroutine(panelAnimationCoroutine);
            panelAnimationCoroutine = null;
        }
        
        // 开始隐藏动画
        if (rewardChoicePanel != null && panelCanvasGroup != null)
        {
            StartCoroutine(AnimateRewardPanelOut());
        }
        else
        {
            // 如果没有动画组件，直接隐藏
            HideRewardSelectionImmediate();
        }
    }
    #endregion

    #region 多人等待系统
    private void InitializeMultiplayerWaitingSystem()
    {
        playerSelectionStatus.Clear();
        
        // 确保隐藏等待UI
        HideWaitingUI();
        
        // 如果当前房间ID无效，尝试获取
        if (currentRoomID == -1)
        {
            var currentRoom = FindObjectOfType<DungeonRoom>();
            if (currentRoom != null)
            {
                currentRoomID = currentRoom.roomID;
                Debug.Log($"自动获取当前房间ID: {currentRoomID}");
            }
        }
        
        // 如果是单人游戏或者不在网络环境中，直接返回
        if (!PhotonNetwork.IsConnected || PhotonNetwork.CurrentRoom == null)
        {
            Debug.Log("单人模式，跳过多人等待系统初始化");
            isWaitingForOtherPlayers = false;
            return;
        }
        
        // 🔥 修复：多人游戏时初始化所有玩家状态并设置等待状态
        foreach (var player in PhotonNetwork.PlayerList)
        {
            playerSelectionStatus[player.NickName] = false;
        }
        
        Debug.Log($"初始化多人等待系统，房间ID: {currentRoomID}，玩家数量: {PhotonNetwork.PlayerList.Length}");
    }
    
    private void OnPlayerCompletedSelection(string playerName)
    {
        if (playerSelectionStatus.ContainsKey(playerName))
        {
            playerSelectionStatus[playerName] = true;
            Debug.Log($"玩家 {playerName} 完成了奖励选择");
            
            UpdateWaitingUI();
            CheckAllPlayersCompleted();
        }
    }
    
    private void CheckAllPlayersCompleted()
    {
        // 检查是否所有玩家都完成了选择
        bool allCompleted = true;
        int completedCount = 0;
        
        foreach (var status in playerSelectionStatus.Values)
        {
            if (status)
            {
                completedCount++;
            }
            else
            {
                allCompleted = false;
            }
        }
        
        Debug.Log($"玩家完成进度: {completedCount}/{playerSelectionStatus.Count}");
        
        if (allCompleted)
        {
            Debug.Log("所有玩家都完成了奖励选择，解锁房间门");
            OnAllPlayersCompletedSelection();
        }
        else if (completedCount > 0)
        {
            // 🔥 修复：简化等待逻辑，门已经在房间清理时锁定了
            Debug.Log($"已有 {completedCount} 个玩家完成选择，继续等待其他玩家");
            
            // 检查当前玩家是否应该显示等待界面
            string localPlayerName = PhotonNetwork.LocalPlayer?.NickName ?? "SinglePlayer";
            bool localPlayerCompleted = playerSelectionStatus.ContainsKey(localPlayerName) && 
                                       playerSelectionStatus[localPlayerName];
            
            if (localPlayerCompleted)
            {
                ShowWaitingUI();
            }
            else
            {
                HideWaitingUI();
            }
            
            UpdateWaitingUI();
        }
    }
    
    private void StartWaitingForOthers()
    {
        // 🔥 修复：门已经在OnRoomCleared时锁定了，这里只需要设置状态
        Debug.Log("继续等待其他玩家完成奖励选择（门已锁定）");
    }
    
    private void OnAllPlayersCompletedSelection()
    {
        Debug.Log("所有玩家完成选择，准备解锁房间门");
        
        // 只有主机发送解锁通知，避免重复
        if (PhotonNetwork.IsMasterClient && photonView != null)
        {
            photonView.RPC("RPC_AllPlayersCompleted", RpcTarget.All, currentRoomID);
        }
        else if (!PhotonNetwork.IsConnected)
        {
            // 单人模式直接解锁
            isWaitingForOtherPlayers = false;
            HideWaitingUI();
            OnRewardSelectionComplete?.Invoke();
        }
    }
    
    private void ShowWaitingUI()
    {
        if (waitingPanel != null)
        {
            Debug.Log("显示等待UI面板");
            waitingPanel.SetActive(true);
            UpdateWaitingUI();
        }
        else
        {
            Debug.LogWarning("等待面板(waitingPanel)未设置！请在Inspector中分配waitingPanel引用");
        }
    }
    
    private void HideWaitingUI()
    {
        if (waitingPanel != null)
        {
            Debug.Log("隐藏等待UI面板");
            waitingPanel.SetActive(false);
        }
    }
    
    private void UpdateWaitingUI()
    {
        if (waitingText != null)
        {
            waitingText.text = "等待其他玩家选择道具...";
        }
        else
        {
            Debug.LogWarning("等待文本(waitingText)未设置！");
        }
        
        if (waitingPlayersText != null)
        {
            string waitingPlayers = "";
            int completedCount = 0;
            int totalCount = playerSelectionStatus.Count;
            
            foreach (var kvp in playerSelectionStatus)
            {
                string status = kvp.Value ? "✓" : "X";
                waitingPlayers += $"{kvp.Key}: {status}\n";
                if (kvp.Value) completedCount++;
            }
            
            waitingPlayersText.text = $"进度: {completedCount}/{totalCount}\n{waitingPlayers}";
            Debug.Log($"更新等待UI - 进度: {completedCount}/{totalCount}");
        }
        else
        {
            Debug.LogWarning("等待玩家文本(waitingPlayersText)未设置！");
        }
    }
    
    public void OnPlayerLeftRoom(string playerName)
    {
        // 如果玩家离开房间，从等待列表中移除
        if (playerSelectionStatus.ContainsKey(playerName))
        {
            playerSelectionStatus.Remove(playerName);
            Debug.Log($"玩家 {playerName} 离开房间，从等待列表中移除");
            
            // 重新检查是否所有剩余玩家都完成了选择
            UpdateWaitingUI();
            CheckAllPlayersCompleted();
        }
    }
    
    public void ResetMultiplayerWaitingSystem()
    {
        playerSelectionStatus.Clear();
        isWaitingForOtherPlayers = false;
        currentRoomID = -1;
        HideWaitingUI();
    }
    
    // 处理玩家断线的情况
    private void OnPlayerDisconnected()
    {
        if (!PhotonNetwork.IsConnected) return;
        
        // 重新初始化等待系统，基于当前在线玩家
        var currentPlayers = new Dictionary<string, bool>();
        foreach (var player in PhotonNetwork.PlayerList)
        {
            if (playerSelectionStatus.ContainsKey(player.NickName))
            {
                currentPlayers[player.NickName] = playerSelectionStatus[player.NickName];
            }
            else
            {
                currentPlayers[player.NickName] = false;
            }
        }
        
        playerSelectionStatus = currentPlayers;
        UpdateWaitingUI();
        CheckAllPlayersCompleted();
    }
    
    // 公共方法：检查是否正在等待其他玩家
    public bool IsWaitingForOtherPlayers()
    {
        return isWaitingForOtherPlayers;
    }
    
    // 公共方法：获取等待状态信息
    public string GetWaitingStatusInfo()
    {
        if (!isWaitingForOtherPlayers) return "无等待状态";
        
        int completedCount = 0;
        int totalCount = playerSelectionStatus.Count;
        
        foreach (var completed in playerSelectionStatus.Values)
        {
            if (completed) completedCount++;
        }
        
        return $"等待玩家选择：{completedCount}/{totalCount} 完成";
    }
    
    private void OnPhotonPlayerLeftRoom(Photon.Realtime.Player player)
    {
        OnPlayerLeftRoom(player.NickName);
    }
    #endregion

    #region 动画系统
    private System.Collections.IEnumerator AnimateRewardPanelIn()
    {
        // 等待一帧，确保所有UI组件都已正确初始化
        yield return null;
        
        float elapsedTime = 0f;
        
        // 面板整体动画：缩放和淡入
        while (elapsedTime < panelAnimationDuration)
        {
            elapsedTime += Time.deltaTime;
            float progress = elapsedTime / panelAnimationDuration;
            float easedProgress = animationCurve.Evaluate(progress);
            
            // 缩放动画：从0到1，带一点弹性效果
            float scaleValue = easedProgress;
            if (easedProgress > 0.8f)
            {
                // 添加轻微的弹性效果
                float bounceProgress = (easedProgress - 0.8f) / 0.2f;
                scaleValue = 1f + Mathf.Sin(bounceProgress * Mathf.PI) * 0.1f;
            }
            
            rewardChoicePanel.transform.localScale = Vector3.one * scaleValue;
            
            // 透明度动画
            panelCanvasGroup.alpha = easedProgress;
            
            yield return null;
        }
        
        // 确保最终状态正确
        rewardChoicePanel.transform.localScale = Vector3.one;
        panelCanvasGroup.alpha = 1f;
        
        // 开始奖励卡片依次出现的动画
        yield return StartCoroutine(AnimateRewardCardsIn());
        
        // 动画完成后启用交互
        panelCanvasGroup.interactable = true;
        panelCanvasGroup.blocksRaycasts = true;
    }

    private System.Collections.IEnumerator AnimateRewardCardsIn()
    {
        // 等待一帧，确保UI完全初始化
        yield return null;
        
        // 依次显示每个奖励卡片
        for (int i = 0; i < rewardCells.Count; i++)
        {
            if (rewardCells[i] != null)
            {
                StartCoroutine(AnimateSingleCard(rewardCells[i], i * cardAnimationDelay));
            }
        }
        
        // 等待所有卡片动画完成
        float totalCardAnimationTime = (rewardCells.Count - 1) * cardAnimationDelay + panelAnimationDuration * 0.5f;
        yield return new WaitForSeconds(totalCardAnimationTime);
    }

    private System.Collections.IEnumerator AnimateSingleCard(RewardCellUI card, float delay)
    {
        // 等待延迟
        yield return new WaitForSeconds(delay);
        
        CanvasGroup cardCanvasGroup = card.GetComponent<CanvasGroup>();
        float cardAnimationTime = panelAnimationDuration * 0.5f; // 卡片动画时间是面板的一半
        float elapsedTime = 0f;
        
        while (elapsedTime < cardAnimationTime)
        {
            elapsedTime += Time.deltaTime;
            float progress = elapsedTime / cardAnimationTime;
            float easedProgress = animationCurve.Evaluate(progress);
            
            // 缩放动画：从0.5到1.1再到1（弹性效果）
            float scaleValue = Mathf.Lerp(0.5f, 1f, easedProgress);
            if (easedProgress > 0.7f)
            {
                float bounceProgress = (easedProgress - 0.7f) / 0.3f;
                scaleValue = 1f + Mathf.Sin(bounceProgress * Mathf.PI) * 0.15f;
            }
            
            card.transform.localScale = Vector3.one * scaleValue;
            cardCanvasGroup.alpha = easedProgress;
            
            yield return null;
        }
        
        // 确保最终状态正确
        card.transform.localScale = Vector3.one;
        cardCanvasGroup.alpha = 1f;
        
        // 重新启用交互
        cardCanvasGroup.interactable = true;
        cardCanvasGroup.blocksRaycasts = true;
    }

    private System.Collections.IEnumerator AnimateRewardPanelOut()
    {
        float hideAnimationDuration = panelAnimationDuration * 0.5f; // 隐藏动画更快一些
        float elapsedTime = 0f;
        
        // 禁用交互
        if (panelCanvasGroup != null)
        {
            panelCanvasGroup.interactable = false;
            panelCanvasGroup.blocksRaycasts = false;
        }
        
        Vector3 initialScale = rewardChoicePanel.transform.localScale;
        float initialAlpha = panelCanvasGroup != null ? panelCanvasGroup.alpha : 1f;
        
        while (elapsedTime < hideAnimationDuration)
        {
            elapsedTime += Time.deltaTime;
            float progress = elapsedTime / hideAnimationDuration;
            float reverseProgress = 1f - progress;
            
            // 缩放到0.8倍并淡出
            rewardChoicePanel.transform.localScale = initialScale * (0.8f + reverseProgress * 0.2f);
            if (panelCanvasGroup != null)
            {
                panelCanvasGroup.alpha = initialAlpha * reverseProgress;
            }
            
            yield return null;
        }
        
        // 完成隐藏
        HideRewardSelectionImmediate();
    }

    private void HideRewardSelectionImmediate()
    {
        if (rewardChoicePanel != null)
        {
            rewardChoicePanel.SetActive(false);
        }
        
        // 清理UI状态
        rewardCells.Clear();
        currentSelectedCell = null;
        
        // 清理确认按钮监听
        if (confirmSelectionButton != null)
        {
            confirmSelectionButton.onClick.RemoveAllListeners();
        }
        
        isSelectionActive = false;
    }
    #endregion

    #region 网络同步
    [PunRPC]
    private void NotifyRewardSelectionStarted(string playerName)
    {
        // 其他玩家收到通知
    }
    
    [PunRPC]
    private void NotifyRewardSelectionCompleted(string playerName)
    {
        // 其他玩家收到完成通知
    }
    
    // 🔥 修复：移除不再需要的RPC方法，门锁定已在OnRoomCleared中处理
    
    [PunRPC]
    private void RPC_PlayerCompletedSelection(string playerName)
    {
        Debug.Log($"收到RPC：玩家 {playerName} 完成了奖励选择");
        OnPlayerCompletedSelection(playerName);
    }
    
    [PunRPC]
    private void RPC_AllPlayersCompleted(int roomID)
    {
        Debug.Log($"收到RPC：所有玩家完成选择，解锁房间 {roomID} 的门");
        
        // 确保所有客户端都解锁房间门
        if (DoorNetworkManager.Instance != null)
        {
            DoorNetworkManager.Instance.UnlockRoomDoors(roomID);
        }
        
        // 隐藏等待UI
        HideWaitingUI();
        isWaitingForOtherPlayers = false;
        
        // 触发最终完成事件
        OnRewardSelectionComplete?.Invoke();
    }
    
    [PunRPC]
    private void SyncWeaponUnlock(string weaponId)
    {
        if (WeaponUpgradeSystem.Instance != null)
        {
            WeaponUpgradeSystem.Instance.UnlockWeapon(weaponId);
        }
    }
    
    private void SyncWeaponUpgrade(string weaponId)
    {
        if (WeaponUpgradeSystem.Instance == null) return;
        
        var weaponData = WeaponUpgradeSystem.Instance.GetWeaponData(weaponId);
        if (weaponData == null) return;
        
        photonView.RPC("SyncWeaponStats", RpcTarget.Others, weaponId, 
            weaponData.bulletDamage, weaponData.fireRate, weaponData.maxAmmo);
    }
    
    [PunRPC]
    private void SyncWeaponStats(string weaponId, float damage, float fireRate, int maxAmmo)
    {
        if (WeaponUpgradeSystem.Instance == null) return;
        
        var weaponData = WeaponUpgradeSystem.Instance.GetWeaponData(weaponId);
        if (weaponData == null) return;
        
        weaponData.bulletDamage = damage;
        weaponData.fireRate = fireRate;
        weaponData.maxAmmo = maxAmmo;
    }
    
    // [PunRPC] // 移除此RPC，因为奖励道具现在只给本地玩家
    // private void SyncItemAdd(string itemId)
    // {
    //     if (ItemManager.Instance != null)
    //     {
    //         ItemManager.Instance.AddItem(itemId);
    //     }
    // }
    #endregion

    #region 公共接口
    public bool IsSelectionActive()
    {
        return isSelectionActive;
    }

    public List<RewardOption> GetCurrentOptions()
    {
        return new List<RewardOption>(currentRewardOptions);
    }
    
    [ContextMenu("调试多人等待状态")]
    public void DebugMultiplayerWaitingStatus()
    {
        Debug.Log($"=== 多人等待状态调试信息 ===");
        Debug.Log($"- 当前房间ID: {currentRoomID}");
        Debug.Log($"- 是否正在等待: {isWaitingForOtherPlayers}");
        Debug.Log($"- 是否选择激活: {isSelectionActive}");
        Debug.Log($"- 网络连接状态: {PhotonNetwork.IsConnected}");
        Debug.Log($"- 是否为主机: {PhotonNetwork.IsMasterClient}");
        Debug.Log($"- 房间玩家数量: {(PhotonNetwork.CurrentRoom != null ? PhotonNetwork.CurrentRoom.PlayerCount : 0)}");
        
        // 检查DoorNetworkManager
        if (DoorNetworkManager.Instance != null)
        {
            var doorState = DoorNetworkManager.Instance.GetRoomDoorState(currentRoomID);
            Debug.Log($"- 当前房间门状态: {doorState}");
        }
        else
        {
            Debug.LogWarning("- DoorNetworkManager.Instance 为 null！");
        }
        
        if (playerSelectionStatus.Count > 0)
        {
            Debug.Log("玩家选择状态：");
            foreach (var kvp in playerSelectionStatus)
            {
                Debug.Log($"  - {kvp.Key}: {(kvp.Value ? "已完成" : "未完成")}");
            }
        }
        else
        {
            Debug.Log("无玩家选择状态数据");
        }
    }
    
    [ContextMenu("强制完成所有玩家选择（调试用）")]
    public void DebugForceCompleteAllPlayers()
    {
        var keys = new List<string>(playerSelectionStatus.Keys);
        foreach (var key in keys)
        {
            playerSelectionStatus[key] = true;
        }
        UpdateWaitingUI();
        CheckAllPlayersCompleted();
    }
    
    [ContextMenu("测试显示等待UI")]
    public void DebugShowWaitingUI()
    {
        if (!PhotonNetwork.IsConnected)
        {
            Debug.LogWarning("需要在多人模式下测试");
            return;
        }
        
        // 模拟当前玩家完成，其他玩家未完成的状态
        string localPlayerName = PhotonNetwork.LocalPlayer?.NickName ?? "TestPlayer";
        InitializeMultiplayerWaitingSystem();
        
        if (playerSelectionStatus.ContainsKey(localPlayerName))
        {
            playerSelectionStatus[localPlayerName] = true;
        }
        
        StartWaitingForOthers();
        Debug.Log("已强制显示等待UI用于测试");
    }
    
    [ContextMenu("测试隐藏等待UI")]
    public void DebugHideWaitingUI()
    {
        HideWaitingUI();
        isWaitingForOtherPlayers = false;
        Debug.Log("已隐藏等待UI");
    }
    
    [ContextMenu("验证门锁定修复")]
    public void DebugVerifyDoorLockFix()
    {
        Debug.Log("=== 验证门锁定修复状态 ===");
        Debug.Log($"当前房间ID: {currentRoomID}");
        Debug.Log($"是否等待其他玩家: {isWaitingForOtherPlayers}");
        Debug.Log($"是否选择激活: {isSelectionActive}");
        
        if (DoorNetworkManager.Instance != null && currentRoomID != -1)
        {
            var doorState = DoorNetworkManager.Instance.GetRoomDoorState(currentRoomID);
            Debug.Log($"当前房间门状态: {doorState}");
            
            if (PhotonNetwork.IsConnected && PhotonNetwork.PlayerList.Length > 1)
            {
                bool shouldBeLocked = isWaitingForOtherPlayers || isSelectionActive;
                bool isActuallyLocked = doorState == DoorState.Locked;
                Debug.Log($"门应该锁定: {shouldBeLocked}, 实际锁定: {isActuallyLocked}");
                
                if (shouldBeLocked && !isActuallyLocked)
                {
                    Debug.LogError("❌ 门锁定状态不正确！应该锁定但未锁定");
                }
                else if (shouldBeLocked && isActuallyLocked)
                {
                    Debug.Log("✅ 门锁定状态正确");
                }
            }
        }
        Debug.Log("=== 验证完成 ===");
    }
    
    [ContextMenu("测试门锁定功能")]
    public void DebugTestDoorLocking()
    {
        if (currentRoomID == -1)
        {
            Debug.LogWarning("当前房间ID无效，无法测试门锁定");
            return;
        }
        
        if (DoorNetworkManager.Instance == null)
        {
            Debug.LogError("DoorNetworkManager.Instance 为 null");
            return;
        }
        
        Debug.Log($"测试锁定房间 {currentRoomID} 的门");
        DoorNetworkManager.Instance.LockRoomDoors(currentRoomID);
        
        // 5秒后解锁
        StartCoroutine(DelayedUnlockDoors());
    }
    
    private System.Collections.IEnumerator DelayedUnlockDoors()
    {
        yield return new WaitForSeconds(5f);
        Debug.Log($"测试解锁房间 {currentRoomID} 的门");
        if (DoorNetworkManager.Instance != null)
        {
            DoorNetworkManager.Instance.UnlockRoomDoors(currentRoomID);
        }
    }
    #endregion

    private void OnDestroy()
    {
        RoomEnemyController.OnRoomCleared -= OnRoomCleared;
        
        // 清理网络事件监听
        if (PhotonNetworkManager.Instance != null)
        {
            PhotonNetworkManager.Instance.OnPlayerLeftRoomEvent -= OnPhotonPlayerLeftRoom;
        }
        
        // 停止动画协程
        if (panelAnimationCoroutine != null)
        {
            StopCoroutine(panelAnimationCoroutine);
        }
        
        // 重置多人等待系统
        ResetMultiplayerWaitingSystem();
        
        if (LocalInstance == this)
        {
            LocalInstance = null;
        }
    }
} 