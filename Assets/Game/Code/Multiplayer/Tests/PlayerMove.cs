using Multiplayer;
using Unity.Netcode;
using UnityEngine;
using Zenject;

public class PlayerMove : NetworkBehaviour
{
    [SerializeField] private float _speed;
    [Inject] private IInputService _inputService;

    void Update()
    {
        if (!IsOwner) return;

        transform.Translate(Time.deltaTime * _speed * _inputService.PlayerMove);
    }
}
