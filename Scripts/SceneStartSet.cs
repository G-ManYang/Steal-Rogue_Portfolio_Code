using System.Collections;
using System.Collections.Generic;
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

public class SceneStartSet : MonoBehaviour
{
    private LetterBox letterBox;

    public Camera mapCamera;
    public Camera uiCamera;

    void FixedUpdate()
    {
        //LetterBox letterBox = FindAnyObjectByType<LetterBox>();

        //var camera = letterBox.GetComponent<Camera>().GetUniversalAdditionalCameraData();

        //camera.cameraStack.Clear();

        //if (mapCamera != null)
        //    camera.cameraStack.Add(mapCamera);
        //if(uiCamera != null)
        //    camera.cameraStack.Add(uiCamera);


        ////Debug.Log($" 카메라 스택 확인 : {letterBox.cameraData.cameraStack.Count}");

        //letterBox.UpdateLetterBox();
    }
}
