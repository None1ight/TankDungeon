using UnityEngine;
using Photon.Pun;
using TMPro;
using UnityEngine.UI;

public class PlayerNameUI : MonoBehaviour
{
    [SerializeField] private Text uGuiTextLabel;
    

    private PhotonView cachedPhotonView;
    private bool hasInitialized;
    private string lastDisplayedName;

    private void Awake()
    {
        if (cachedPhotonView == null)
        {
            cachedPhotonView = GetComponentInParent<PhotonView>();
        }
        

        if (uGuiTextLabel == null)
        {
            uGuiTextLabel = GetComponentInChildren<Text>(true);
        }
    }

    private void Start()
    {
        if (!hasInitialized)
        {
            InitializeName();
        }
    }

    public void InitializeName(string overrideName = null)
    {
        hasInitialized = true;

        string displayName = overrideName;
        if (string.IsNullOrEmpty(displayName))
        {
            if (cachedPhotonView != null && cachedPhotonView.Owner != null)
            {
                displayName = string.IsNullOrWhiteSpace(cachedPhotonView.Owner.NickName)
                    ? $"Player {cachedPhotonView.Owner.ActorNumber}"
                    : cachedPhotonView.Owner.NickName.Trim();
            }
            else
            {
                displayName = string.IsNullOrWhiteSpace(PhotonNetwork.NickName)
                    ? $"Player {PhotonNetwork.LocalPlayer?.ActorNumber}"
                    : PhotonNetwork.NickName.Trim();
            }
        }

        ApplyText(displayName);
    }

    private void ApplyText(string text)
    {
        lastDisplayedName = text;

        if (uGuiTextLabel != null)
        {
            uGuiTextLabel.text = text;
        }
    }

    private void LateUpdate()
    {


        // 轻量检测昵称变化并刷新
        string currentName = lastDisplayedName;
        if (cachedPhotonView != null && cachedPhotonView.Owner != null)
        {
            currentName = string.IsNullOrWhiteSpace(cachedPhotonView.Owner.NickName)
                ? $"Player {cachedPhotonView.Owner.ActorNumber}"
                : cachedPhotonView.Owner.NickName.Trim();
        }
        else if (!string.IsNullOrWhiteSpace(PhotonNetwork.NickName))
        {
            currentName = PhotonNetwork.NickName.Trim();
        }

        if (!string.Equals(currentName, lastDisplayedName))
        {
            ApplyText(currentName);
        }
    }
} 