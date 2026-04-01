using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class PlayTimeUpdate : MonoBehaviour
{
    
    void Start()
    {
        PlayManager.Instance.LoadPlayInfo();

        StartCoroutine(CoCountTiem());
    }

    IEnumerator CoCountTiem()
    {
        while(true)
        {            
            yield return new WaitForSeconds(1);
            PlayManager.Instance.playInfo[10000].sec++;
            PlayManager.Instance.SavePlayInfo();
        }
    }
}
