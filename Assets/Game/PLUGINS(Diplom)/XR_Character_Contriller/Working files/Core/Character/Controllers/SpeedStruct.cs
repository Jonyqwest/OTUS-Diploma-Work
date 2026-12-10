using UnityEngine;

public struct SpeedStruct
{
    public Vector3 speedVector;                                 
    public Vector3 speedHorVector;                               
    public float SpeedMagnitude => speedVector.magnitude;  
    public float SpeedHorSqrMagnitude => speedHorVector.sqrMagnitude;  
    public float SpeedHorMagnitude => speedHorVector.magnitude;  
}