using System;
using UnityEngine;

namespace Multiplayer
{
    public interface IInputService
    {
        Vector2 PlayerMove { get; }

        event Action ClientConnectClicked;
        event Action HostConnectClicked;
        event Action SpawnBulletClicked;
    }
}