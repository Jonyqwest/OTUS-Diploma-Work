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

    [Header("Лёгкий крен камеры в полёте (только десктоп)")]
    public bool DesktopFlightRollEnabled = true;
    [Tooltip("Максимальный крен при повороте, градусы")]
    [Range(0f, 10f)] public float DesktopFlightRollMaxAngle = 3f;
    [Tooltip("Скорость поворота для максимального крена, градусов/с")]
    public float DesktopFlightRollReferenceYawSpeed = 90f;
    [Tooltip("Плавность входа в крен и возврата, секунды")]
    public float DesktopFlightRollSmoothTime = 0.25f;
    [Tooltip("Сила крена от доли текущей скорости полёта: 0 — старт, 1 — максимум")]
    public AnimationCurve DesktopFlightRollBySpeed = AnimationCurve.Linear(0f, 0f, 1f, 1f);
    [Tooltip("Время удержания A/D для накопления максимального крена, секунды")]
    public float DesktopFlightRollTimeToMax = 1.5f;
    [Tooltip("Накопление крена от времени удержания A/D: 0 — начало, 1 — предел")]
    public AnimationCurve DesktopFlightRollOverHoldTime = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);
}
