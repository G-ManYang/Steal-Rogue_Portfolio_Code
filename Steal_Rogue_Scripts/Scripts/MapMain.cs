using System.Collections;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// 2024-05-22
// 작성 : 김형진

//2024.07.01 - 수정 2~4 스테이지에 맞춰서 코드 수정  


public class MapMain : MonoBehaviour
{
    public static MapMain instance;
    private void Awake()
    {
        string fileBattle = Path.Combine(Application.persistentDataPath, "rememberSave_info.json");
        if (File.Exists(fileBattle)) // 페이즈 진행 파일이 있을때 -> 이어하기
        {
            PlayerManager.Instance.LoadRememberSaveInfo();
            SceneManager.LoadScene("BattleScene");
        }

        //MapManager.Instance.ClearMapInfo();
        if (instance == null)
        {
            instance = this;
        }
        else
        {
            instance = null;
        }
    }

    [Range(1f, 4f)]
    public int stage;   // 스테이지 번호
    public int stageId; // 현재 스테이지 아이디
    private int radius;  // 타일의 고리 수 (radius)
    public GameObject mapLog;   // 맵에서 로그를 띄울때 사용되는 오브젝트
    public GameObject loading;   // 맵에서 로그를 띄울때 사용되는 오브젝트
    public Transform tileParent;    // 타일이 생성될 부모위치
    public GameObject hexTilePrefab;  // 육각형 타일 프리팹 
    [SerializeField] private MapOnclickTileEvent onClick_TileEvent;   // 2 스테이지 효과 & 고양이펫 효과

    private List<GameObject> hexTiles = new List<GameObject>(); // 생성된 타일들 리스트
    private List<HexTile> wildTiles = new List<HexTile>();
    private List<HexTile> cityTiles = new List<HexTile>();

    public RectTransform mapContent;    // 스크롤링용 콘텐츠

    public MapPlayerController player; // 플레이어 컨트롤러
    public bool isFirstMove = true;
    public bool isCanClickBtn = true;
    int i = 0;

    public bool isDialog = true;
    public bool isEventMap = false;
    private bool isInLastBossRoom = false;

    public Camera mapCamera;

    public int bearCount = 7;

    [SerializeField] private Image fade;

    private bool loadMap = false;

    public int luck = 0;

    void Start()
    {
        MapManager.Instance.LoadEventData();

        string path = Path.Combine(Application.persistentDataPath, "map_info.json");
        Debug.Log($"맵 로드  중 {File.Exists(path)}");

        // 맵 인포가 있는지 확인
        if (File.Exists(path))
        {
            Debug.Log("<color=yellow>기존유저 맵 불러옵니다</color>");
            OnLoadScene();
            if (isDialog)
            {
                loading.SetActive(true);
                DialogMap();   // 다이얼로그 띄우기
            }
        }
        else
        {
            if (isDialog)
            {
                loading.SetActive(true);
            }

            this.stage = PlayerManager.Instance.dicPlayerInfos[10000].stage;
            GenerateHexTileMap();

            for (int integer = 0; integer < hexTiles.Count; integer++)
            {
                int num = integer;

                hexTiles[num].GetComponent<HexTile>().button.onClick.AddListener(() =>
                {
                    if (hexTiles[num].GetComponent<HexTile>().isCanMove && hexTiles[num].GetComponent<HexTile>().type != HexTile.TileType.BAN && isCanClickBtn)
                    {
                        int inputNum = num;
                        isCanClickBtn = false;
                        OnClickTile_Btn(inputNum);
                    }
                });
            }
            isDialog = true;
            player.SetPlayerMove(hexTiles[0].GetComponent<HexTile>().id, hexTiles[0]);
            Debug.Log("플레이어 세팅 완료");


            if (isDialog)
            {
                DialogMap();   // 다이얼로그 띄우기
            }
        }
    }

    private void OnClickTile_Btn(int num)
    {
        // 모래바람 효과
        if (stage == 2 && hexTiles[num].GetComponent<HexTile>().area != HexTile.Area.SPECIAL)
        {
            num = onClick_TileEvent.OnSecondEffect(hexTiles, num);
        }
        // 고양이 효과
        if (PlayerManager.Instance.dicPlayerInfos[10000].animal_type == "Cat" && PlayerManager.Instance.dicPlayerInfos[10000].animal_lv != 0)
        {
            int rand = Random.Range(0, 100);

            if (rand < MapMain.instance.luck)
            {
                int rand2 = Random.Range(0, 5);
                switch (rand2)
                {
                    case 0:
                        ItemManager.Instance.AddDicItemInfos(6002);
                        MessageLog.instance.SetMessage($"냐옹~냐\r\n고양이가 {ItemManager.Instance.dicItemDatas[6002].item_name} 가져다줬어");
                        break;
                    case 1:
                        ItemManager.Instance.AddDicItemInfos(6003);
                        MessageLog.instance.SetMessage($"냐옹~냐\r\n고양이가 {ItemManager.Instance.dicItemDatas[6003].item_name} 가져다줬어");
                        break;
                    case 2:
                        ItemManager.Instance.AddDicItemInfos(6004);
                        MessageLog.instance.SetMessage($"냐옹~냐\r\n고양이가 {ItemManager.Instance.dicItemDatas[6004].item_name} 가져다줬어");
                        break;
                    case 3:
                        ItemManager.Instance.AddDicItemInfos(6012);
                        MessageLog.instance.SetMessage($"냐옹~냐\r\n고양이가 {ItemManager.Instance.dicItemDatas[6012].item_name} 가져다줬어");
                        break;
                    case 4:
                        ItemManager.Instance.AddDicItemInfos(6010);
                        MessageLog.instance.SetMessage($"냐옹~냐\r\n고양이가 {ItemManager.Instance.dicItemDatas[6010].item_name} 가져다줬어");
                        break;
                }

                ItemManager.Instance.SaveItemInfo();
                PlayerManager.Instance.dicPlayerInfos[10000].isNewItem = true;
                PlayerManager.Instance.AllSaveInfo();
            }
        }
        // 곰 효과
        bearCount--;
        if(PlayerManager.Instance.dicPlayerInfos[10000].animal_type == "Bear" && bearCount == 0 && PlayerManager.Instance.dicPlayerInfos[10000].animal_lv != 0)  
        {
            PlayerManager.Instance.dicPlayerInfos[10000].currunt_hp += 3;
            MessageLog.instance.SetMessage("곰이 체력 3 회복시켜줬어!");
            bearCount = 7 - PlayerManager.Instance.dicPlayerInfos[10000].animal_lv;
            if (PlayerManager.Instance.dicPlayerInfos[10000].currunt_hp >= PlayerManager.Instance.dicPlayerInfos[10000].max_hp)
                PlayerManager.Instance.dicPlayerInfos[10000].currunt_hp = PlayerManager.Instance.dicPlayerInfos[10000].max_hp;
            PlayerManager.Instance.SavePlayerInfo();
        }

        player.SetPlayerMove(hexTiles[num].GetComponent<HexTile>().id, hexTiles[num]);
        player.DecreasePlayerEnergy();
        hexTiles[num].GetComponent<HexTile>().OnClickTile();
        OnSaveMap();
    }


    //***** 맵 생성 및 정보 세팅 구역 *****//
    #region Generate_and_SetMap

    void GenerateHexTileMap()
    {
        Debug.Log("타일 맵 생성");

        radius = stage2radius();

        hexTilePrefab.GetComponent<HexTile>().SetRadius(radius);
        for (int indexX = 0; indexX <= radius * 2; indexX++)
        {
            for (int indexY = (indexX <= radius ? 0 : indexX - radius);
                indexY <= radius + (indexX <= radius ? indexX : indexX - (indexX - radius));
                indexY++)
            {
                Vector2 hexPosition = HexToCartesian(indexX, indexY);
                hexTiles.Add(Instantiate(hexTilePrefab, tileParent));

                hexTiles[i].GetComponent<HexTile>().SetIndex(indexX, indexY, i);


                hexTiles[i].transform.position = tileParent.position + new Vector3(hexPosition.x, hexPosition.y, 0);
                hexTiles[i].transform.rotation = Quaternion.identity;

                i++;
            }
        }

        StageSetting();
    }


    // 스테이지 세팅
    private void StageSetting()
    {
        Debug.Log("스테이지 크기 세팅");

        //tileParent.Rotate(0, 0, -14);
        // 스테이지별 맵 콘텐츠 사이즈 조절 
        switch (stage)
        {
            case 1:
                mapCamera.orthographicSize = 14;
                mapContent.localPosition = new Vector3(-450, 715);    // 콘텐츠 위치
                tileParent.GetComponent<RectTransform>().localPosition = new Vector3(314, -396, 0); // 타일판 위치 조정
                mapContent.sizeDelta = new Vector2(2999, 2624);
                break;
            case 2:
                //mapCamera.
                mapCamera.orthographicSize = 21;
                mapContent.localPosition = new Vector3(-1135, 1350, 0);    // 콘텐츠 위치
                tileParent.GetComponent<RectTransform>().localPosition = new Vector3(261, -440, 0); // 타일판 위치 조정
                mapContent.sizeDelta = new Vector2(4483, 4065);
                break;
            case 3:
                if (SceneManager.GetActiveScene().name == "MapScene3" && MapManager.Instance.mapInfo.isEventMap)
                {
                    mapCamera.orthographicSize = 12.5f;
                    mapContent.localPosition = new Vector3(-400, 300);    // 콘텐츠 위치
                    tileParent.GetComponent<RectTransform>().localPosition = new Vector3(1100, -615, 0); // 타일판 위치 조정
                    mapContent.sizeDelta = new Vector2(3000, 1706);
                }
                else
                {
                    mapCamera.orthographicSize = 21;
                    mapContent.localPosition = new Vector3(-1135, 1350, 0);    // 콘텐츠 위치
                    tileParent.GetComponent<RectTransform>().localPosition = new Vector3(261, -440, 0); // 타일판 위치 조정
                    mapContent.sizeDelta = new Vector2(4483, 4065);
                }
                break;
            case 4:
                mapCamera.orthographicSize = 25;
                mapContent.localPosition = new Vector3(-1435, 1722, 0);    // 콘텐츠 위치
                tileParent.GetComponent<RectTransform>().localPosition = new Vector3(261, -511, 0); // 타일판 위치 조정
                mapContent.sizeDelta = new Vector2(5280, 4795);     // 스크롤링 크기 조절
                break;
        }
        if (!loadMap && (SceneManager.GetActiveScene().name != "MapScene3" || !isEventMap))
            SetNewMapData(stage);
        mapCamera.GetComponent<MapCameraController>().SetMaxSize(mapCamera.orthographicSize);
    }

    // 스테이지에 맞게 고리 개수 설정
    private int stage2radius()
    {
        Debug.Log("스테이지 고리 세팅");

        switch (stage)
        {
            case 1: return radius = 3;
            case 2: return radius = 5;
            case 3:
                if (SceneManager.GetActiveScene().name == "MapScene3" || isEventMap)
                {
                    isEventMap = true;
                    return radius = 1;
                }
                else
                    return radius = 5;
            case 4: return radius = 6;
            default: break;
        }
        return 0;
    }

    [Range(0f, 6f)]
    public float tilex = 4f;
    [Range(0f, 4f)]
    public float tilexD = 0.5f;
    [Range(0f, 4f)]
    public float tiley = 1.9f;

    // 헥사타일 간격 조절
    private Vector2 HexToCartesian(int q, int r)
    {
        float x = tilex * r - (q - radius) / tilexD;
        float y = -Mathf.Sqrt(3) * (q * tiley);
        return new Vector3(x, y);
    }


    private void SetNewMapData(int stage)
    {
        List<MapData> dataList = new List<MapData>();
        foreach (var datas in MapManager.Instance.dicMapDatas)
        {
            if (7000 + (stage * 100) <= datas.Key && datas.Key < 7000 + (stage * 100) + 100)
            {
                dataList.Add(datas.Value);
            }
        }

        int rand = Random.Range(0, dataList.Count);

        MapData data = MapManager.Instance.dicMapDatas[7000 + (stage * 100) + rand];

        stageId = data.id;  // 스테이지 아이디 지정

        foreach (var tile in hexTiles)
        {
            switch (tile.GetComponent<HexTile>().area)
            {
                case HexTile.Area.WILD:
                    wildTiles.Add(tile.GetComponent<HexTile>()); break;
                case HexTile.Area.CITY:
                    cityTiles.Add(tile.GetComponent<HexTile>()); break;
            }
        }
        Debug.Log($"야생 : {wildTiles.Count}, 도시 : {cityTiles.Count} !!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!111");


        switch (stage)
        {
            case 2:
            case 4:
                for (int inteager = 0; inteager < cityTiles.Count; inteager++)
                {
                    if (inteager < data.enemy)
                        cityTiles[inteager].type = HexTile.TileType.ENEMY;
                    else if (inteager < data.enemy + data.eliteEnemy)
                        cityTiles[inteager].type = HexTile.TileType.ELITE_ENEMY;
                    else if (inteager < data.enemy + data.eliteEnemy + data.eventC)
                        cityTiles[inteager].type = HexTile.TileType.EVENT;
                    else if (inteager < data.enemy + data.eliteEnemy + data.eventC + data.fountainC)
                        cityTiles[inteager].type = HexTile.TileType.FOUNTAIN;
                    else if (inteager < data.enemy + data.eliteEnemy + data.eventC + data.fountainC + data.mysteriousBox)
                        cityTiles[inteager].type = HexTile.TileType.MYSTARY_BOX;
                    else if (inteager < data.enemy + data.eliteEnemy + data.eventC + data.fountainC + data.mysteriousBox + data.secretRoom)
                        cityTiles[inteager].type = HexTile.TileType.SECRET_ROOM;
                    else if (inteager < data.enemy + data.eliteEnemy + data.eventC + data.fountainC + data.mysteriousBox + data.secretRoom + data.animalTrainingC)
                        cityTiles[inteager].type = HexTile.TileType.ANIMAL_TRAIN;
                    else if (inteager < data.enemy + data.eliteEnemy + data.eventC + data.fountainC + data.mysteriousBox + data.secretRoom + data.animalTrainingC + data.boddary)
                        cityTiles[inteager].type = HexTile.TileType.BODDARY;
                }

                for (int integer = 0; integer < 1000; integer++)         // 셔플
                {
                    int rand2 = Random.Range(1, cityTiles.Count);
                    HexTile.TileType tmp2 = cityTiles[0].type;
                    cityTiles[0].type = cityTiles[rand2].type;
                    cityTiles[rand2].type = tmp2;
                }
                break;
            default:

                for (int inteager = 0; inteager < wildTiles.Count; inteager++)  // 야생
                {
                    if (inteager < data.enemy)
                        wildTiles[inteager].type = HexTile.TileType.ENEMY;
                    else if (inteager < data.enemy + data.eventW)
                        wildTiles[inteager].type = HexTile.TileType.EVENT;
                    else if (inteager < data.enemy + data.eventW + data.fountainW)
                        wildTiles[inteager].type = HexTile.TileType.FOUNTAIN;
                    else if (inteager < data.enemy + data.eventW + data.fountainW + data.mysteriousBox)
                        wildTiles[inteager].type = HexTile.TileType.MYSTARY_BOX;
                    else if (inteager < data.enemy + data.eventW + data.fountainW + data.mysteriousBox + data.animalTrainingW)
                        wildTiles[inteager].type = HexTile.TileType.ANIMAL_TRAIN;
                    else if (inteager < data.enemy + data.eventW + data.fountainW + data.mysteriousBox + data.animalTrainingW + data.boddary)
                        wildTiles[inteager].type = HexTile.TileType.BODDARY;
                }

                for (int inteager = 0; inteager < cityTiles.Count; inteager++)  // 도시
                {
                    if (inteager < data.eliteEnemy)
                        cityTiles[inteager].type = HexTile.TileType.ELITE_ENEMY;
                    else if (inteager < data.eliteEnemy + data.eventC)
                        cityTiles[inteager].type = HexTile.TileType.EVENT;
                    else if (inteager < data.eliteEnemy + data.eventC + data.fountainC)
                        cityTiles[inteager].type = HexTile.TileType.FOUNTAIN;
                    else if (inteager < data.eliteEnemy + data.eventC + data.fountainC + data.secretRoom)
                        cityTiles[inteager].type = HexTile.TileType.SECRET_ROOM;
                    else if (inteager < data.eliteEnemy + data.eventC + data.fountainC + data.secretRoom + data.animalTrainingC)
                        cityTiles[inteager].type = HexTile.TileType.ANIMAL_TRAIN;
                }

                for (int integer = 0; integer < 1000; integer++)         // 셔플
                {
                    int rand1 = Random.Range(1, wildTiles.Count);
                    HexTile.TileType tmp1 = wildTiles[0].type;
                    wildTiles[0].type = wildTiles[rand1].type;
                    wildTiles[rand1].type = tmp1;

                    int rand2 = Random.Range(1, cityTiles.Count);
                    HexTile.TileType tmp2 = cityTiles[0].type;
                    cityTiles[0].type = cityTiles[rand2].type;
                    cityTiles[rand2].type = tmp2;
                }
                break;
        }


        if (data.shop1 != 0)
            hexTiles[data.shop1].GetComponent<HexTile>().type = HexTile.TileType.SHOP;
        if (data.shop2 != 0)
            hexTiles[data.shop2].GetComponent<HexTile>().type = HexTile.TileType.SHOP;
        if (data.shop3 != 0)
            hexTiles[data.shop3].GetComponent<HexTile>().type = HexTile.TileType.SHOP;
        if (data.shop4 != 0)
            hexTiles[data.shop4].GetComponent<HexTile>().type = HexTile.TileType.SHOP;

        if (data.portal1 != 0)
            hexTiles[data.portal1].GetComponent<HexTile>().type = HexTile.TileType.PORTAL1;
        if (data.portal2 != 0)
            hexTiles[data.portal2].GetComponent<HexTile>().type = HexTile.TileType.PORTAL2;

        foreach (var tile in hexTiles)
        {
            if (tile.GetComponent<HexTile>().area == HexTile.Area.SPECIAL)
                tile.GetComponent<HexTile>().isState = true;
            tile.GetComponent<HexTile>().SwitchTile();
        }
    }

    #endregion




    // 플레이어 이동시 맵 업데이트
    public void UpdateMap(HexTile playerTile, Vector2 playerPos)
    {
        Debug.Log("업데이팅");
        foreach (var tile in hexTiles)
        {
            tile.GetComponent<HexTile>().isCanMove = false;

            Vector2 tilePos = tile.GetComponent<HexTile>().GetIndex();

            switch (stage)
            {
                case 4:
                    Update4StageMap(playerTile, playerPos, tile, tilePos);
                    break;
                default:
                    if (tilePos.x == playerPos.x && tilePos.y == playerPos.y + 1 ||
                        tilePos.x == playerPos.x + 1 && tilePos.y == playerPos.y ||
                        tilePos.x == playerPos.x + 1 && tilePos.y == playerPos.y + 1)
                    {
                        tile.GetComponent<HexTile>().isCanMove = true;
                        tile.GetComponent<HexTile>().isState = true;

                        if (playerTile.type == HexTile.TileType.TEMPLE && tile.GetComponent<HexTile>().type == HexTile.TileType.TEMPLE)
                            tile.GetComponent<HexTile>().isCanMove = false;
                    }
                    break;
            }
            tile.GetComponent<HexTile>().UpdateTile();

        }

        if (!isFirstMove)
            if (PlayerManager.Instance.dicPlayerInfos[10000].currunt_hp <= 0)
            {
                GameMain.Instance.FailedGame(fade);
            }

        OnSaveMap();
    }


    private void DialogMap()
    {
        int id = 0;
        switch (stage)
        {
            case 1:
                id = 11101;
                GameMain.Instance.LoadDialog(id, fade);
                break;
            case 2:
                id = 12100;
                GameMain.Instance.LoadDialog(id, fade);
                break;
            case 3:
                if (isEventMap)
                {
                    id = 13100;
                    GameMain.Instance.LoadDialog(id, fade);
                }
                else
                {
                    isDialog = false;
                    loading.SetActive(false);

                }
                break;
            case 4:
                id = 14100;
                GameMain.Instance.LoadDialog(id, fade);
                break;
        }
    }

    private void Update4StageMap(HexTile playerTile, Vector2 playerPos, GameObject tile, Vector2 tilePos)
    {
        if (playerTile.index.x == 9 && playerTile.index.y == 9) isInLastBossRoom = true;

        if (isInLastBossRoom)   // 보스 성 안
        {
            if (tilePos.x == playerPos.x && tilePos.y == playerPos.y - 1 ||
    tilePos.x == playerPos.x - 1 && tilePos.y == playerPos.y ||
    tilePos.x == playerPos.x - 1 && tilePos.y == playerPos.y - 1)
            {
                tile.GetComponent<HexTile>().isCanMove = true;
                tile.GetComponent<HexTile>().isState = true;

                if (playerTile.type == HexTile.TileType.TEMPLE && tile.GetComponent<HexTile>().type == HexTile.TileType.TEMPLE)
                    tile.GetComponent<HexTile>().isCanMove = false;
            }
        }
        else if (playerPos.x == playerPos.y && playerPos.x >= 10)   // 최종 라인
        {
            if (
    tilePos.x == playerPos.x - 1 && tilePos.y == playerPos.y - 1)
            {
                tile.GetComponent<HexTile>().isCanMove = true;
                tile.GetComponent<HexTile>().isState = true;

                if (playerTile.type == HexTile.TileType.TEMPLE && tile.GetComponent<HexTile>().type == HexTile.TileType.TEMPLE)
                    tile.GetComponent<HexTile>().isCanMove = false;
            }
        }
        else if (stage == 4 && ((playerPos.x < playerPos.y && playerPos.x >= 6 && playerPos.y >= 10)
            || (playerPos.x > playerPos.y && playerPos.x <= 6 && playerPos.y <= 2)))  // 7시 방향 변경
        {
            if (tilePos.x == playerPos.x && tilePos.y == playerPos.y - 1 ||
    tilePos.x == playerPos.x + 1 && tilePos.y == playerPos.y ||
    tilePos.x == playerPos.x + 1 && tilePos.y == playerPos.y + 1)
            {
                tile.GetComponent<HexTile>().isCanMove = true;
                tile.GetComponent<HexTile>().isState = true;

                if (playerTile.type == HexTile.TileType.TEMPLE && tile.GetComponent<HexTile>().type == HexTile.TileType.TEMPLE)
                    tile.GetComponent<HexTile>().isCanMove = false;
            }
        }
        else if (stage == 4 && ((playerPos.x > playerPos.y && playerPos.x >= 10 && playerPos.y >= 6)
            || (playerPos.x < playerPos.y && playerPos.x <= 2 && playerPos.y <= 6))) // 3시 방향 변경
        {
            if (tilePos.x == playerPos.x && tilePos.y == playerPos.y + 1 ||
    tilePos.x == playerPos.x - 1 && tilePos.y == playerPos.y ||
    tilePos.x == playerPos.x + 1 && tilePos.y == playerPos.y + 1)
            {
                tile.GetComponent<HexTile>().isCanMove = true;
                tile.GetComponent<HexTile>().isState = true;

                if (playerTile.type == HexTile.TileType.TEMPLE && tile.GetComponent<HexTile>().type == HexTile.TileType.TEMPLE)
                    tile.GetComponent<HexTile>().isCanMove = false;
            }
        }
        else
        {
            if (tilePos.x == playerPos.x && tilePos.y == playerPos.y + 1 ||
    tilePos.x == playerPos.x + 1 && tilePos.y == playerPos.y ||
    tilePos.x == playerPos.x + 1 && tilePos.y == playerPos.y + 1)
            {
                tile.GetComponent<HexTile>().isCanMove = true;
                tile.GetComponent<HexTile>().isState = true;

                if (playerTile.type == HexTile.TileType.TEMPLE && tile.GetComponent<HexTile>().type == HexTile.TileType.TEMPLE)
                    tile.GetComponent<HexTile>().isCanMove = false;
            }
        }

    }


    // bgm을 변경하기위한 메서드
    //public void ChangeBGM(string bgm)
    //{
    //    bgmSource.Stop();   // 현재 재생중인 BGM 종료

    //    switch (bgm)
    //    {
    //        case "map":
    //            bgmSource.clip = mapBgm;
    //            break;
    //        case "shop":
    //            bgmSource.clip = shopBgm;
    //            break;
    //    }

    //    bgmSource.Play();   // 변경된 BGM 재생
    //}


    //***** 맵 저장 불러오기 *****//
    #region Save&Load

    public void OnSaveMap()
    {
        //Debug.Log("씬 변경");
        PlayerManager.Instance.AllSaveInfo();
        MapManager.Instance.ClearMapInfo();

        if (player.posIndex != new Vector2(radius * 2, radius * 2))
        {
            Debug.LogFormat("palyer위치 : {0}", player.pos);
            foreach (var hexTile in hexTiles)
            {
                hexTile.GetComponent<HexTile>().SaveTileInfo();
            }
            MapManager.Instance.SaveMapInfo(stage, stageId, player.pos, isEventMap, isDialog, isInLastBossRoom, bearCount);
        }
    }


    // 인포가 있을 경우 씬 정보 로드
    public void OnLoadScene()
    {
        MapManager.Instance.LoadMapInfo();

        if (MapManager.Instance.mapInfo.isEventMap && SceneManager.GetActiveScene().name != "MapScene3")
            SceneManager.LoadScene("MapScene3");

        stage = MapManager.Instance.mapInfo.stage;
        stageId = MapManager.Instance.mapInfo.stageId;
        loadMap = true;
        isDialog = MapManager.Instance.mapInfo.isDialog;
        isInLastBossRoom = MapManager.Instance.mapInfo.isInLastBossRoom;
        bearCount = MapManager.Instance.mapInfo.bearCount;
        GenerateHexTileMap();
        //StageSetting();

        //Debug.Log("맵 정보 로드 중");
        foreach (var tileInfo in MapManager.Instance.dicTileInfoList.Values)
        {
            hexTiles[tileInfo.id].GetComponent<HexTile>().LoadTileInfo(tileInfo);
            hexTiles[tileInfo.id].GetComponent<HexTile>().button.onClick.AddListener(() =>
            {
                if (hexTiles[tileInfo.id].GetComponent<HexTile>().isCanMove && hexTiles[tileInfo.id].GetComponent<HexTile>().type != HexTile.TileType.BAN)
                {
                    int num = tileInfo.id;
                    OnClickTile_Btn(num);
                }
            });
        }
        player.SetPlayerMove(MapManager.Instance.mapInfo.playerPos, hexTiles[MapManager.Instance.mapInfo.playerPos]);
    }

    #endregion


    // 맵에 로그가 나오게함
    #region MapLog

    public void OnMapLog(string log)
    {
        Debug.Log("맵 로그 띄우기");
        mapLog.GetComponentInChildren<TMP_Text>().text = log;
        StartCoroutine(CoMapLog());
    }

    IEnumerator CoMapLog()
    {
        mapLog.SetActive(true);
        StartCoroutine(LogControll());
        yield return new WaitForSeconds(1);
        mapLog.SetActive(false);
    }

    IEnumerator LogControll()
    {
        while (true)
        {
            if (Input.anyKeyDown)
            {
                break;
            }
            yield return null;
        }
        mapLog.SetActive(false);
    }

    #endregion

    // 포탈 코드
    #region Portal
    public void PortalTelepotation(HexTile.TileType type)
    {
        StartCoroutine(CoPortal(type));
    }

    IEnumerator CoPortal(HexTile.TileType type)
    {
        yield return new WaitForSeconds(0.5f);
        foreach (var tile in hexTiles)
        {
            if (tile.GetComponent<HexTile>().type != type)
            {
                switch (tile.GetComponent<HexTile>().type)
                {
                    case HexTile.TileType.PORTAL1:
                    case HexTile.TileType.PORTAL2:
                        player.SetPlayerMove(tile.GetComponent<HexTile>().id, hexTiles[tile.GetComponent<HexTile>().id]);
                        OnSaveMap();
                        break;
                }
            }
        }
    }
    #endregion
}
