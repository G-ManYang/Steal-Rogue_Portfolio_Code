using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// 작성자: 김형진

public class CameraManager : MonoBehaviour
{
    public static CameraManager Instance { get; private set; }

    [SerializeField] private Volume _volume;
    private DepthOfField dof;
    private void Awake()
    {
        Instance = this;
        _volume.profile.TryGet(out dof);

    }
    public void OnUIPopup()
    {
        dof.focusDistance.overrideState = true;
    }

    public void OffUIPopup()
    {
        dof.focusDistance.overrideState = false;
    }
}
