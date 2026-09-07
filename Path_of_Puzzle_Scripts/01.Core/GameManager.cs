using System.Collections;
using System.Collections.Generic;
using UnityEngine;
//작성자: 김형진

public class GameManager : MonoBehaviour
{
    #region Singleton
    public static GameManager Instance = null;
    public DataManager dataManager;
    public GameSceneManager gameSceneManager;
    public SoundManager soundManager;
    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }
        else
        {
            Destroy(gameObject);
            return;
        }

        if (dataManager == null)
        {
            dataManager = new DataManager();
        }
        if (gameSceneManager == null)
        {
            gameSceneManager = new GameSceneManager();
        }
        if (soundManager == null)
        {
            soundManager = new SoundManager();
        }

    }
    #endregion

    private void Update()
    {
        dataManager.gamePlayInfo?.UpdateRealPlayTime(Time.deltaTime);
    }

    public void StartRun()
    {
        dataManager.LoadRunInfo();
        //Util.Log($"[StartRun 후] currentFloor: {dataManager.runInfo.currentFloor}");
        gameSceneManager.LoadScene(SceneName.Run);
    }

    public void ContinueRun()
    {
        StartRun();

    }


    public void EndRun()
    {
        dataManager.SaveRunInfo();
        gameSceneManager.LoadScene(SceneName.Lobby);
    }

    public void ClearRun()
    {
        dataManager.ClearRun();
        if (GameSceneManager.currentScene == SceneName.Lobby)
        {
            StartRun();
        }
        else
        {
            gameSceneManager.LoadScene(SceneName.Lobby);
        }
    }

    public void LoadGameOver() // dataManager.ClearRun(); 은 게임오버씬에서 로비로 돌아갈 때 부를 예정입니다(우병헌)
    {
        gameSceneManager.LoadScene(SceneName.GameOver);
    }

    public void LoadGameClear() // data
    {
        gameSceneManager.LoadScene(SceneName.GameClear);
    }


    void OnApplicationQuit()
    {
        // 앱 종료 직전 실행
        Debug.Log("게임 종료!");
        dataManager.AllSaveInfo();
    }
}
