using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Photon.Pun;
using System;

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
    
    [Header("武器升级配置")]
    [Tooltip("每次升级的伤害加成")]
    public float damageUpgradeAmount = 5f;
    
    [Tooltip("每次升级的射速加成(减少间隔)")]
    public float fireRateUpgradeAmount = 0.05f;
    
    [Tooltip("每次升级的弹药加成")]
    public int ammoUpgradeAmount = 3;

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
            WeaponUpgrade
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
            weaponDatabase = Resources.Load<WeaponDatabase>("WeaponDatabase");
            if (weaponDatabase == null)
            {
                Debug.LogWarning("WeaponDatabase not found in Resources");
            }
        }
        
        if (itemDatabase == null)
        {
            itemDatabase = Resources.Load<ItemDatabase>("ItemDatabase");
            if (itemDatabase == null)
            {
                Debug.LogWarning("ItemDatabase not found in Resources");
            }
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
            rewardChoicePanel.SetActive(true);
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
    }

    private void SetupFixedCell(RewardCellUI cellUI, RewardOption option, int index)
    {
        if (cellUI == null) return;
        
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
        
        // 隐藏UI
        HideRewardSelection();
        
        // 触发事件
        OnRewardSelected?.Invoke(selectedOption);
        OnRewardSelectionComplete?.Invoke();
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
                    
                    // 同步新武器解锁状态
                    if (PhotonNetwork.IsConnected && photonView != null)
                    {
                        photonView.RPC("SyncWeaponUnlock", RpcTarget.Others, option.itemId);
                    }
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
                    
                    // 同步武器升级属性
                    if (PhotonNetwork.IsConnected && photonView != null)
                    {
                        SyncWeaponUpgrade(option.itemId);
                    }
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
                        
                        // 同步道具获得
                        if (PhotonNetwork.IsConnected && photonView != null)
                        {
                            photonView.RPC("SyncItemAdd", RpcTarget.Others, option.itemId);
                        }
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
        
        // 通知其他玩家选择完成
        if (PhotonNetwork.IsConnected && photonView != null)
        {
            string playerName = PhotonNetwork.LocalPlayer?.NickName ?? "SinglePlayer";
            try
            {
                photonView.RPC("NotifyRewardSelectionCompleted", RpcTarget.Others, playerName);
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"Failed to notify reward selection completed: {e.Message}");
            }
        }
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
    
    [PunRPC]
    private void SyncItemAdd(string itemId)
    {
        if (ItemManager.Instance != null)
        {
            ItemManager.Instance.AddItem(itemId);
        }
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
        
        if (LocalInstance == this)
        {
            LocalInstance = null;
        }
    }
} 