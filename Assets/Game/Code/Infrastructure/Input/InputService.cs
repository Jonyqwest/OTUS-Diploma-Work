using System;
using UnityEngine;
using Zenject;

namespace Multiplayer
{
    public class InputService : IInputService, IInitializable, IDisposable 
    {
        public event Action HostConnectClicked;
        public event Action SpawnBulletClicked;
        public event Action ClientConnectClicked;
        public Vector2 PlayerMove { get; private set; }
        private MyInput _myInput;

        public void Initialize()
        {
            _myInput = new MyInput();
            _myInput.Enable();

            _myInput.Multiplayer.Host.performed += (_) => HostConnectClicked?.Invoke();
            _myInput.Multiplayer.Client.performed += (_) => ClientConnectClicked?.Invoke();
            _myInput.Multiplayer.SpawnBullet.performed += (_) => SpawnBulletClicked?.Invoke();
            _myInput.Multiplayer.PlayerMove.performed += (input) => PlayerMove = input.ReadValue<Vector2>();
            _myInput.Multiplayer.PlayerMove.canceled += (input) => PlayerMove = input.ReadValue<Vector2>();
        }

        public void Dispose()
        {
            _myInput.Disable();
            _myInput.Dispose();
        }
    }
}