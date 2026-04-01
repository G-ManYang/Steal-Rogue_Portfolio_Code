using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;


// 김형진

public class GameMain : MonoBehaviour
{
    public static GameMain Instance;

    private void Awake()
    {
        if (Instance == null)
            Instance = this;
        else
            Destroy(this.gameObject);

        DontDestroyOnLoad(gameObject);

        PlayerManager.Instance.AllLoadDataAndInfo();
        AllEnemyLoad();
        AllMapLoad();
        ItemManager.Instance.LoadItemData();
        ItemManager.Instance.LoadItemInfosData();
        DialogManager.Instance.LoadDialogData();
        dialogId = 10100;
    }

    private LetterBox letterBox;

    public int enemyId { get; private set; }
    public int dialogId { get; private set; }
    public bool isClear { get; set; }

    private void Start()
    {
        letterBox = FindAnyObjectByType<LetterBox>();
    }

    public void AllEnemyLoad()
    {
        //EnemyManager.Instance.LoadData(); // 적 데이터 로드
        //EnemyManager.Instance.LoadCardData(); // 적 카드 데이터 로드
    }

    public void AllMapLoad()
    {
        MapManager.Instance.LoadMapData();  // 맵 데이터 로드 (배치율 로드)
        MapManager.Instance.LoadEventData();    // 이벤트 데이터 로드
    }


    public void FailedGame(Image fade)
    {
        if (PlayerManager.Instance.dicPlayerInfos[10000].currunt_hp <= 0)
        {
            isClear = false;
            //SceneManager.LoadScene("ResultScene");
            SceneManagement.Instance.FadeAndLoadScene("ResultScene", fade);
        }
    }

    public void ClearGame(Image fade)
    {
        isClear = true;
        PlayerManager.Instance.dicPlayerInfos[10000].stage++;
        //SceneManager.LoadScene("ResultScene");
        SceneManagement.Instance.FadeAndLoadScene("ResultScene", fade);

    }

    public void LoadMapScene(Image fade)
    {
        string path = Path.Combine(Application.persistentDataPath, "map_info.json");
        Debug.Log($"게임 메인에서 맵 로드  중 {File.Exists(path)}");
        if (PlayerManager.Instance.dicPlayerInfos[10000].stage == 33)
        {
            LoadMap3Scene(fade);
        }
        else
            //SceneManager.LoadScene("MapScene");
            SceneManagement.Instance.FadeAndLoadScene("MapScene", fade);

    }

    public void LoadMap3Scene(Image fade)
    {
        PlayerManager.Instance.dicPlayerInfos[10000].stage = 3;
        //SceneManager.LoadScene("MapScene3");
        SceneManagement.Instance.FadeAndLoadScene("MapScene3", fade);


    }

    public void LoadSelectCardScene(Image fade)
    {
        //SceneManager.LoadScene("StartGetPreparedCardScene");
        SceneManagement.Instance.FadeAndLoadScene("StartGetPreparedCardScene", fade);


    }

    public void LoadLobbyScene(Image fade)
    {
        //SceneManager.LoadScene("Lobby");
        SceneManagement.Instance.FadeAndLoadScene("Lobby", fade);


    }

    public void SetEnemyBattleStart(int id, Image fade)
    {
        this.enemyId = id;
        //SceneManager.LoadScene("BattleScene");
        SceneManagement.Instance.FadeAndLoadScene("BattleScene", fade);


    }

    public void LoadDialog(int id, Image fade)
    {
        Debug.Log("로딩중");
        dialogId = id;
        //SceneManager.LoadScene("JustTest");
        SceneManagement.Instance.FadeAndLoadScene("JustTest", fade);


    }

    public void EndGame(Image fade)
    {

        LoadLobbyScene(fade);
    }

    IEnumerator LoadDialogDelay(string scene, Image fade)
    {
        //SceneManager.LoadScene("JustTest");
        SceneManagement.Instance.FadeAndLoadScene("JustTest", fade);



        yield return new WaitForSeconds(1f);
    }
}
