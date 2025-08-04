using System.Collections.Generic;
using UnityEngine;
using Photon.Pun;
using System;

/// <summary>
/// 房间胜利奖励系统 - 处理三选一升级面板
/// </summary>
public class RoomVictoryRewardSystem : MonoBehaviourPun
{
    public static RoomVictoryRewardSystem Instance { get; private set; }

    [Header("奖励配置")]
    [Tooltip("每次显示的奖励选项数量")]
    public int rewardOptionsCount = 3;
    
    [Tooltip("武器奖励权重")]
    public float weaponRewardWeight = 0.6f;
    
    [Tooltip("道具奖励权重")]
    public float itemRewardWeight = 0.4f;

    [Header("奖励池配置")]
    [Tooltip("武器数据库")]
    public WeaponDatabase weaponDatabase;
    
    [Tooltip("道具数据库")]
    public ItemDatabase itemDatabase;

    [Header("UI引用")]
    [Tooltip("三选一面板")]
    public GameObject rewardChoicePanel;
    
    [Tooltip("奖励选择UI容器")]
    public Transform rewardContainer;
    
    [Tooltip("奖励单元格预制体")]
    public GameObject rewardCellPrefab;

    // 事件
    public static event Action<RewardOption> OnRewardSelected;
    public static event Action OnRewardSelectionComplete;

    // 当前奖励选项
    private List<RewardOption> currentRewardOptions = new List<RewardOption>();
    private bool isSelectionActive = false;

    #region 奖励选项数据结构
    [System.Serializable]
    public class RewardOption
    {
        public RewardType type;
        public string itemId;
        public string displayName;
        public string description;
        public Sprite icon;
        public bool isUpgrade; // 是否为升级（针对已有武器）
        
        public enum RewardType
        {
            Weapon,
            Item,
            WeaponUpgrade
        }
    }
    #endregion

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }
        else
        {
            Destroy(gameObject);
        }
    }

    private void Start()
    {
        InitializeSystem();
        
        // 监听房间清理完成事件
        RoomEnemyController.OnRoomCleared += OnRoomCleared;
    }

    private void InitializeSystem()
    {
        // 确保数据库存在
        if (weaponDatabase == null)
        {
            weaponDatabase = Resources.Load<WeaponDatabase>("WeaponDatabase");
        }
        
        if (itemDatabase == null)
        {
            itemDatabase = Resources.Load<ItemDatabase>("ItemDatabase");
        }

        // 初始隐藏面板
        if (rewardChoicePanel != null)
        {
            rewardChoicePanel.SetActive(false);
        }
    }

    #region 房间胜利处理
    private void OnRoomCleared(int roomId)
    {
        // 只有主客户端触发奖励选择
        if (PhotonNetwork.IsMasterClient)
        {
            ShowRewardSelection();
        }
    }

    [PunRPC]
    public void ShowRewardSelection()
    {
        if (isSelectionActive) return;

        isSelectionActive = true;
        GenerateRewardOptions();
        DisplayRewardUI();
        
        // 暂停游戏
        Time.timeScale = 0f;
    }
    #endregion

    #region 奖励生成逻辑
    private void GenerateRewardOptions()
    {
        currentRewardOptions.Clear();
        
        for (int i = 0; i < rewardOptionsCount; i++)
        {
            RewardOption option = GenerateRandomReward();
            currentRewardOptions.Add(option);
        }
        
        Debug.Log($"生成了 {currentRewardOptions.Count} 个奖励选项");
    }

    private RewardOption GenerateRandomReward()
    {
        float roll = UnityEngine.Random.Range(0f, 1f);
        
        if (roll < weaponRewardWeight)
        {
            return GenerateWeaponReward();
        }
        else
        {
            return GenerateItemReward();
        }
    }

    private RewardOption GenerateWeaponReward()
    {
        // 检查玩家已有武器，决定是升级还是新武器
        var ownedWeapons = WeaponUpgradeSystem.Instance?.GetOwnedWeapons();
        
        if (ownedWeapons != null && ownedWeapons.Count > 0 && UnityEngine.Random.Range(0f, 1f) < 0.5f)
        {
            // 50% 概率升级已有武器
            return GenerateWeaponUpgradeReward(ownedWeapons);
        }
        else
        {
            // 生成新武器
            return GenerateNewWeaponReward();
        }
    }

    private RewardOption GenerateWeaponUpgradeReward(List<WeaponData> ownedWeapons)
    {
        var randomWeapon = ownedWeapons[UnityEngine.Random.Range(0, ownedWeapons.Count)];
        
        return new RewardOption
        {
            type = RewardOption.RewardType.WeaponUpgrade,
            itemId = randomWeapon.weaponID,
            displayName = $"{randomWeapon.weaponName} 升级",
            description = "提升武器性能",
            icon = randomWeapon.weaponIcon,
            isUpgrade = true
        };
    }

    private RewardOption GenerateNewWeaponReward()
    {
        if (weaponDatabase == null || weaponDatabase.allWeapons.Count == 0)
        {
            Debug.LogWarning("武器数据库为空，无法生成武器奖励");
            return GenerateItemReward(); // 降级为道具奖励
        }

        var availableWeapons = weaponDatabase.allWeapons.FindAll(w => 
            w.source == WeaponSource.EnemyDrop || w.source == WeaponSource.BossDrop);
        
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
            description = $"获得新武器: {weaponData.weaponName}",
            icon = weaponData.weaponIcon,
            isUpgrade = false
        };
    }

    private RewardOption GenerateItemReward()
    {
        if (itemDatabase == null || itemDatabase.allItems.Count == 0)
        {
            Debug.LogWarning("道具数据库为空，无法生成道具奖励");
            return GenerateWeaponReward(); // 降级为武器奖励
        }

        var droppableItems = itemDatabase.GetDroppableItems();
        if (droppableItems.Count == 0)
        {
            return GenerateWeaponReward();
        }

        var randomItem = droppableItems[UnityEngine.Random.Range(0, droppableItems.Count)];
        var itemData = randomItem.ToItemData();
        
        return new RewardOption
        {
            type = RewardOption.RewardType.Item,
            itemId = itemData.itemID,
            displayName = itemData.itemName,
            description = itemData.description,
            icon = itemData.itemIcon,
            isUpgrade = false
        };
    }
    #endregion

    #region UI显示
    private void DisplayRewardUI()
    {
        if (rewardChoicePanel != null)
        {
            rewardChoicePanel.SetActive(true);
        }

        // 清理旧的UI
        foreach (Transform child in rewardContainer)
        {
            Destroy(child.gameObject);
        }

        // 创建新的选项UI
        for (int i = 0; i < currentRewardOptions.Count; i++)
        {
            CreateRewardCell(currentRewardOptions[i], i);
        }
    }

    private void CreateRewardCell(RewardOption option, int index)
    {
        if (rewardCellPrefab == null || rewardContainer == null) return;

        GameObject cellObj = Instantiate(rewardCellPrefab, rewardContainer);
        RewardCellUI cellUI = cellObj.GetComponent<RewardCellUI>();
        
        if (cellUI != null)
        {
            cellUI.Setup(option, () => OnRewardOptionSelected(index));
        }
    }
    #endregion

    #region 奖励选择处理
    public void OnRewardOptionSelected(int optionIndex)
    {
        if (!isSelectionActive || optionIndex >= currentRewardOptions.Count) return;

        var selectedOption = currentRewardOptions[optionIndex];
        
        // 网络同步选择
        if (PhotonNetwork.IsMasterClient)
        {
            photonView.RPC("ApplyRewardSelection", RpcTarget.All, optionIndex);
        }
    }

    [PunRPC]
    private void ApplyRewardSelection(int optionIndex)
    {
        if (optionIndex >= currentRewardOptions.Count) return;

        var selectedOption = currentRewardOptions[optionIndex];
        
        // 应用奖励
        ApplyReward(selectedOption);
        
        // 隐藏UI
        HideRewardSelection();
        
        // 触发事件
        OnRewardSelected?.Invoke(selectedOption);
        OnRewardSelectionComplete?.Invoke();
    }

    private void ApplyReward(RewardOption option)
    {
        switch (option.type)
        {
            case RewardOption.RewardType.Weapon:
                // 解锁新武器
                WeaponUpgradeSystem.Instance?.UnlockWeapon(option.itemId);
                Debug.Log($"解锁新武器: {option.displayName}");
                break;
                
            case RewardOption.RewardType.WeaponUpgrade:
                // 升级已有武器
                UpgradeWeapon(option.itemId);
                Debug.Log($"升级武器: {option.displayName}");
                break;
                
            case RewardOption.RewardType.Item:
                // 获得道具
                ItemManager.Instance?.AddItem(option.itemId);
                Debug.Log($"获得道具: {option.displayName}");
                break;
        }
    }

    private void UpgradeWeapon(string weaponId)
    {
        // TODO: 实现武器升级逻辑
        // 可以是增加伤害、射速、弹夹容量等
        Debug.Log($"升级武器 {weaponId}");
    }

    private void HideRewardSelection()
    {
        if (rewardChoicePanel != null)
        {
            rewardChoicePanel.SetActive(false);
        }
        
        isSelectionActive = false;
        Time.timeScale = 1f; // 恢复游戏
    }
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
    #endregion

    private void OnDestroy()
    {
        RoomEnemyController.OnRoomCleared -= OnRoomCleared;
    }
} 