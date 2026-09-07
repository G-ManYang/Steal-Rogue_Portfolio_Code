using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

using GooglePlayGames;
using GooglePlayGames.BasicApi;
using System.Runtime.InteropServices;
using GooglePlayGames.BasicApi.SavedGame;

public class GPGSManager : MonoBehaviour
{
    private static GPGSManager instance;

    public static GPGSManager Instance
    {
        get
        {
            if (instance == null)
            {
                instance = FindObjectOfType<GPGSManager>();
                if (instance == null)
                {
                    GameObject gpgsManagerGo = new GameObject();
                    instance = gpgsManagerGo.AddComponent<GPGSManager>();
                    gpgsManagerGo.name = "GPGSManager";

                    DontDestroyOnLoad(gpgsManagerGo);
                }
            }

            return instance;
        }
    }

    public bool isCloudAccess;

    public bool onSaving;
    public bool onLoading;
    public string saveData;


    public void Start()
    {
        //PlayGamesPlatform.Activate();
        Social.localUser.Authenticate(ProcessAuthentication);
    }

    private void ProcessAuthentication(bool status)
    {
        if (status)
        {
            Debug.Log("인증 성공");
        }
        else
        {
            Debug.Log($"인증 실패 : {status}");
        }
    }
}