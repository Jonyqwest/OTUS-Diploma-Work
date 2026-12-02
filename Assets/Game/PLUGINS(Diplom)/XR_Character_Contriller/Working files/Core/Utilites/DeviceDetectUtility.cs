using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;

#if UNITY_XR_MANAGEMENT
using UnityEngine.XR.Management;
#endif

public static class DeviceDetectUtility  
{
    public static bool VrIsAvailable()
    {
        // 0. Заглушка, внимание, если не закоментирована сразу возвращает "этоVRустройство!"
        //return true;
        
        // 1. Проверяем наличие активного XR дисплея
        List<XRDisplaySubsystem> displaySubsystems = new List<XRDisplaySubsystem>();
        SubsystemManager.GetSubsystems(displaySubsystems);
        for (int i = 0; i < displaySubsystems.Count; i++)
        {
            if (displaySubsystems[i].running)
                return true;
        }

#if UNITY_XR_MANAGEMENT
        // 2. Проверяем XRGeneralSettings (XR Plug-in Management)
        if (XRGeneralSettings.Instance != null && XRGeneralSettings.Instance.Manager != null)
        {
            if (XRGeneralSettings.Instance.Manager.isInitializationComplete && 
                XRGeneralSettings.Instance.Manager.activeLoader != null)
            {
                return true;
            }
        }
#endif

        // 3. Стандартная проверка Unity XR
        if (XRSettings.isDeviceActive && !string.IsNullOrEmpty(XRSettings.loadedDeviceName))
            return true;

        return false;
    }
}

