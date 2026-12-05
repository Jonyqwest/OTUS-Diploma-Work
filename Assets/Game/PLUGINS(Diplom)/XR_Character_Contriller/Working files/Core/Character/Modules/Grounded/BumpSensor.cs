using UnityEngine;
using System.Collections.Generic;

public class BumpSensor : MonoBehaviour
{
    public enum SensorType { Front, Left, Right }
    public SensorType sensorType;
    public GroundModule ground;
    private readonly HashSet<Collider> _groundContacts = new();

    bool isTouchingGround;


    void OnTriggerEnter(Collider other)
    {
        if (IsGround(other))
        {
            _groundContacts.Add(other);
            isTouchingGround = _groundContacts.Count > 0;
            SetGroundDetecteded();
        }
    }

    void OnTriggerExit(Collider other)
    {
        if (IsGround(other))
        {
            Debug.Log($"[BumpSensor-{sensorType}] OnTriggerExit: {other.name}");
            _groundContacts.Remove(other);
            isTouchingGround = _groundContacts.Count > 0;
            SetGroundDetecteded();
        }
    }

    void OnTriggerStay(Collider other)
    {
        if (IsGround(other) && _groundContacts.Add(other))
        {
            Debug.Log($"[BumpSensor-{sensorType}] OnTriggerStay: {other.name}");
            isTouchingGround = true;
            SetGroundDetecteded();
        }
    }

    bool IsGround(Collider other)
    {
        if (other.attachedRigidbody != null)
            return false;

        return other.gameObject.layer == LayerMask.NameToLayer("Default");
    }

    void SetGroundDetecteded()
    {
        if (ground == null) 
        {
            Debug.LogError($"[BumpSensor-{sensorType}] ground is NULL!");
            return;
        }

        Debug.Log($"[BumpSensor-{sensorType}] NotifyGround: isTouching={isTouchingGround}");
        
        switch (sensorType)
        {
            case SensorType.Front:
                ground.SetFrontDetected(isTouchingGround);
                break;
            case SensorType.Left:
                ground.SetLeftDetected(isTouchingGround);
                break;
            case SensorType.Right:
                ground.SetRightDetected(isTouchingGround);
                break;
        }
    }
}