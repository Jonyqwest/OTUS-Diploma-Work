using Multiplayer;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using Zenject;

public class PlayerHP : NetworkBehaviour
{
    [SerializeField] private TMP_Text _text;
    [Inject] private IInputService _inputService;

    private NetworkVariable<int> _hp = new NetworkVariable<int>(100, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

    private void Start()
    {
        _inputService.SpawnBulletClicked += ChangeMyHp;
    }

    public override void OnNetworkSpawn()
    {
        _hp.OnValueChanged += UpdateVisual;
        UpdateVisual(0, _hp.Value);
    }

    private void UpdateVisual(int previousValue, int newValue)
    {
        _text.text = newValue.ToString();
    }

    private void ChangeMyHp()
    {
        if (!IsOwner) return;

        _hp.Value -= 5;
    }
}