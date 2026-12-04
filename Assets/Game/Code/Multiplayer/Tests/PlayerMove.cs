using Multiplayer;
using Unity.Netcode;
using UnityEngine;
using Zenject;

public class PlayerMove : NetworkBehaviour
{
    [SerializeField] private float _speed;
    [Inject] private IInputService _inputService;

    public override void OnNetworkSpawn()
    {
        if (!IsOwner) return;

        transform.position = new Vector3(Random.Range(-3, 3), 0, 0);
    }

    void Update()
    {
        if (!IsOwner) return;

        transform.Translate(Time.deltaTime * _speed * _inputService.PlayerMove);
    }
}
