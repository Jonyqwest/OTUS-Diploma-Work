using UnityEngine;

[CreateAssetMenu(fileName = "FirstPersonSettings", menuName = "Character/FirstPersonSettings")]
public class FirstPersonSettings : ScriptableObject
{
    
    [Header("Высота глаз")]
    public float EyeHeight = 1.6f;          // Высота глаз над персонажем

    [Header("Скорость сброса угла")]
    public float AutoLookRelaxSpeed = 0.5f; // Скорость сброса угла в AutoLookPivot

    [Header("Тестовый наклон взгляда при снижении (VR и десктоп)")]
    public bool VRDiveLookEnabled = true;
    [Tooltip("Максимальный наклон вниз при быстром снижении, градусы")]
    [Range(0f, 85f)] public float VRDiveMaxPitch = 35f;
    [Tooltip("Скорость снижения, с которой начинается наклон, м/с")]
    public float VRDiveMinSpeed = 1f;
    [Tooltip("Скорость снижения для максимального наклона, м/с")]
    public float VRDiveReferenceSpeed = 30f;
    [Tooltip("Плавность наклона при входе в пикирование, секунды")]
    public float VRDivePitchSmoothTime = 0.8f;
    [Tooltip("Плавность возврата взгляда при выходе из пикирования, секунды")]
    public float VRDivePitchReturnSmoothTime = 0.3f;
}
