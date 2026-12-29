using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public static class OWT_PlayerPositionStatic
{
    private static WorldPosition PlayerWorldPosition;
    private static Vector3 UnityPosition;
    private static Vector3 LastUnityPosition;

    public static void InitPlayerPosition()
    {
        // Нулевая точка Unity соответствует стартовой географической позиции OWT.
        UnityPosition = Vector3.zero;
        LastUnityPosition = Vector3.zero;
    }

    public static void ChangePlayerWorldPosition(Vector3 unityPosition)
    {
        LastUnityPosition = UnityPosition;
        UnityPosition = unityPosition;

        // Первый вызов тоже учитываем: начальное положение персонажа может быть не в (0,0,0).
        var delta = UnityPosition - LastUnityPosition;
        if (delta == Vector3.zero) return;

        var wp = PlayerWorldStat.GetCurrentWorldPosition();
        wp.MoveByMeters(delta * TileStat.ToMeter);
        PlayerWorldStat.SetCurrentWorldPosition(wp);


    }




}
