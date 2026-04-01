using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class DoNotTuch : MonoBehaviour
{
    private MapCameraController m_Controller;


    private void OnEnable()
    {
        m_Controller = FindFirstObjectByType<MapCameraController>();
        m_Controller.isDoZoom = false;
    }

    private void OnDisable()
    {
        m_Controller.isDoZoom = true;
    }
}
