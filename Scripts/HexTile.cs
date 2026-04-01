using DG.Tweening;
using ExcelDataReader.Log;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

//김형진
public class HexTile : MonoBehaviour
{
    public enum Area
    {
        Defalt, CITY, WILD, SPECIAL
    }
    public Area area;

    public enum TileType
    {
        Defalt, BAN, START, EVENT, CAMP, SHOP, TEMPLE, ENEMY, ELITE_ENEMY, BOSS,
        THIRD_MAP_EVENT, MYSTARY_BOX, SECRET_ROOM, FOUNTAIN, ANIMAL_TRAIN, PORTAL1,
        PORTAL2, BODDARY, ENDBOSS
    }
    public TileType type;

    public int id = 0;
    public int row { get; private set; }    // 행
    public int col { get; private set; }    // 열
    public bool isState { get; set; }
    public bool isCanMove { get; set; }
    public bool isPlayerMove = false;
    public bool isUseTile = true;

    public Vector2 index; // 인스펙터 창에서 타일의 인덱스 정보
    public int radius;
    private UIPopupManager uiPopup;

    private Color moveColor = new Color(26 / 255, 26 / 255, 26 / 255, 178 / 255);    // 이동 후 색상

    public Button button;

    [SerializeField] private Image back;
    [SerializeField] private GameObject backGlow;
    [SerializeField] private GameObject onTile;
    [SerializeField] private TMP_Text onText;
    [SerializeField] private Image onImg;
    [SerializeField] private Image onGlow;
    [SerializeField] private GameObject offTile;
    [SerializeField] private GameObject[] canMove;
    [SerializeField] private GameObject boss_Tile;
    [SerializeField] private Image[] boss_On_Tile;
    [SerializeField] private GameObject boss_Off_Tile;
    private Image fade;



    public void SetIndex(int row, int col, int id) { this.row = row; this.col = col; this.id = id; SetPos(); }
    public Vector2 GetIndex() { return this.index; }
    public void SetRadius(int radius) { this.radius = radius; }

    private void Awake()
    {
        uiPopup = FindObjectOfType<UIPopupManager>();
    }

    private void Start()
    {
        FadeIn fadeObject = FindFirstObjectByType<FadeIn>();
        fade = fadeObject.GetComponent<Image>();
    }
    private void SetPos()
    {
        index.x = row;
        index.y = col;

        //  디폴트 세팅
        area = Area.Defalt;
        Color color;

        //// 기본 색상
        //ColorUtility.TryParseHtmlString("#FF7EFF", out color);
        //back.color = color;
        //canMove[1].GetComponent<Image>().color = color;
        //canMove[2].GetComponent<Image>().color = color;
        //onImg.color = Color.white;

        //// 타일에 색상 변경
        //ColorUtility.TryParseHtmlString("#1E0C44", out color);
        //onTile.GetComponent<Image>().color = color;
        ////

        switch (MapMain.instance.stage)
        {
            case 1:
                // 기본 색상
                ColorUtility.TryParseHtmlString("#00FF02", out color);
                back.color = color;
                backGlow.GetComponent<Image>().color = color;
                onGlow.GetComponent<Image>().color = color;
                canMove[1].GetComponent<Image>().color = color;
                canMove[2].GetComponent<Image>().color = color;
                ColorUtility.TryParseHtmlString("#AF6621", out color);
                onTile.GetComponent<Image>().color = color;

                // 타일에 색상 변경
                ColorUtility.TryParseHtmlString("#055700", out color);
                onTile.GetComponent<Image>().color = color;

                if (row == radius - 1 && col == radius + 1 ||
                row == radius + 1 && col == radius - 1)
                {
                    this.area = Area.SPECIAL;
                    this.type = TileType.CAMP;
                }
                else if (row == radius && col == radius)
                {
                    this.area = Area.SPECIAL;
                    this.type = TileType.BAN;
                }

                break;
            case 2:
                ColorUtility.TryParseHtmlString("#FFDC60", out color);
                back.color = color;
                backGlow.GetComponent<Image>().color = color;
                onGlow.GetComponent<Image>().color = color;
                canMove[1].GetComponent<Image>().color = color;
                canMove[2].GetComponent<Image>().color = color;
                ColorUtility.TryParseHtmlString("#D48100", out color);
                onTile.GetComponent<Image>().color = color;

                if (row == radius + 3 && col == radius - 1 ||
                row == radius - 1 && col == radius + 3 ||
                row == radius - 1 && col == radius + 1 ||
                row == radius + 1 && col == radius - 1)
                {
                    this.area = Area.SPECIAL;
                    this.type = TileType.CAMP;
                }
                if (row == 0 && col != row || row != col && col == 0 ||
                    row == 1 && col != row || row != col && col == 1 ||
                    row == 2 && col != row || row != col && col == 2)
                {
                    this.area = Area.SPECIAL;
                    this.type = TileType.BAN;
                }
                break;
            case 3:
                ColorUtility.TryParseHtmlString("#FF7EFF", out color);
                back.color = color;
                backGlow.GetComponent<Image>().color = color;
                onGlow.GetComponent<Image>().color = color;
                canMove[1].GetComponent<Image>().color = color;
                canMove[2].GetComponent<Image>().color = color;
                ColorUtility.TryParseHtmlString("#1E0C44", out color);
                onTile.GetComponent<Image>().color = color;

                if (row == radius - 1 && col == radius - 1 ||
                    row == radius - 4 && col == radius - 2 ||
                    row == radius - 2 && col == radius - 4 ||
                    row == radius - 1 && col == radius + 3 ||
                    row == radius + 3 && col == radius - 1)
                {
                    this.area = Area.SPECIAL;
                    this.type = TileType.CAMP;
                }
                else if (row == radius && col == radius)
                {
                    this.area = Area.SPECIAL;
                    this.type = TileType.BAN;
                }
                break;
            case 4:
                // 4스테이지

                ColorUtility.TryParseHtmlString("#FF0419", out color);
                back.color = color;
                backGlow.GetComponent<Image>().color = color;
                onGlow.GetComponent<Image>().color = color;
                canMove[1].GetComponent<Image>().color = color;
                canMove[2].GetComponent<Image>().color = color;
                ColorUtility.TryParseHtmlString("#520000", out color);
                onTile.GetComponent<Image>().color = color;

                if (row == radius - 3 && col == radius + 2 ||
                   row == radius + 3 && col == radius - 2 ||
                   row == radius + 5 && col == radius + 5)
                {
                    this.area = Area.SPECIAL;
                    this.type = TileType.CAMP;
                }
                if (col == 3 && col == row ||
                    2 < row && row < 7 && col == row + 3 ||
                    2 < col && col < 7 && row == col + 3 ||
                    row == 3 && (col == row + 1 || col == row + 2) ||
                    col == 3 && (row == col + 1 || row == col + 2) ||
                    col == 9 && (row == col - 1 || row == col - 2) ||
                    row == 9 && (col == row - 1 || col == row - 2)
                    )
                {
                    this.area = Area.SPECIAL;
                    this.type = TileType.BAN;
                }
                break;
        }


        if (MapMain.instance.stage == 4)
        {
            if (row == 0 && col == 0 || row == radius - 2 && col == radius - 2 || row == radius + 3 && col == radius + 3)
                this.area = Area.SPECIAL;
            if (row == 0 && col == 0) this.type = TileType.START;
            else if (row == radius - 2 && col == radius - 2)
                this.type = TileType.ENDBOSS;
            else if (row == radius + 3 && col == radius + 3)
                this.type = TileType.TEMPLE;
            else if (row == radius + 2 && col == radius + 2)
                this.type = TileType.BOSS;
        }
        else if (row == 0 && col == 0 || row == radius * 2 && col == radius * 2 ||
            row == radius * 2 && col == radius * 2 - 1 ||
            row == radius * 2 - 1 && col == radius * 2 ||
            row == radius * 2 - 1 && col == radius * 2 - 1)
        {
            this.area = Area.SPECIAL;
            if (row == 0 && col == 0) this.type = TileType.START;
            else if (row == radius * 2 && col == radius * 2) this.type = TileType.BOSS;
            else if (row == radius * 2 && col == radius * 2 - 1 ||
            row == radius * 2 - 1 && col == radius * 2 ||
            row == radius * 2 - 1 && col == radius * 2 - 1) this.type = TileType.TEMPLE;
        }


        //Debug.Log($"지역 설정 [{row}, {col}], {area}");

        if (this.area == Area.Defalt)
        {
            //Debug.Log($"지역 설정 [{row}, {col}], {area}");
            if (MapMain.instance.stage == 2 || MapMain.instance.stage == 4)
            {
                this.area = Area.CITY;
            }
            else if (row >= radius && col >= radius)
                this.area = Area.CITY;
            else
                this.area = Area.WILD;
        }


        // 3스테이지 인트로씬일때 특이사항
        if (MapMain.instance.stage == 3 && (SceneManager.GetActiveScene().name == "MapScene3" || MapMain.instance.isEventMap))
        {
            ColorUtility.TryParseHtmlString("#A3DFFF", out color);
            back.color = color;
            backGlow.GetComponent<Image>().color = color;
            onGlow.GetComponent<Image>().color = color;
            canMove[1].GetComponent<Image>().color = color;
            canMove[2].GetComponent<Image>().color = color;
            ColorUtility.TryParseHtmlString("#0096E7", out color);
            onTile.GetComponent<Image>().color = color;

            if (row == 0 && col == 0) this.type = TileType.START;
            else if (row == radius * 2 && col == radius * 2) this.type = TileType.THIRD_MAP_EVENT;    // 본 3스테이지로 이동하는 이벤트
            else if (row == radius * 2 && col == radius * 2 - 1 || row == radius * 2 - 1 && col == radius * 2) this.type = TileType.ANIMAL_TRAIN;
            else if (col == 0 || row == 0) this.type = TileType.FOUNTAIN;
            else if (row == radius * 2 - 1 && col == radius * 2 - 1) this.type = TileType.SHOP;
        }



        // 시작지점 이동표시
        if (row == 0 && col == 0)
        {
            color = canMove[0].GetComponent<Image>().color;
            canMove[0].GetComponent<Image>().color = new Color(color.r, color.g, color.b, 0.7f);
            this.isPlayerMove = true;
        }

        SwitchTile();
        //offText.text = id.ToString();
    }


    // 타일 활성화 비활성화 / 컬러 적용
    public void SwitchTile()
    {
        Color color;

        // 타일의 타입별 아이콘과 색상 변경
        switch (type)
        {
            case TileType.START:
                onImg.sprite = Resources.Load<Sprite>("Image/Start");
                break;
            case TileType.ENEMY:
                onImg.sprite = Resources.Load<Sprite>("Image/Battle");
                break;
            case TileType.ELITE_ENEMY:
                onImg.sprite = Resources.Load<Sprite>("Image/EliteBattle");
                break;
            case TileType.EVENT:
                onImg.sprite = Resources.Load<Sprite>("Image/Event");
                break;
            case TileType.THIRD_MAP_EVENT:
                ColorUtility.TryParseHtmlString("#CF304E", out color);
                onImg.sprite = Resources.Load<Sprite>("Image/Event");
                onImg.color = color;
                onTile.GetComponent<Image>().color = Color.white;
                break;
            case TileType.CAMP:
                onImg.sprite = Resources.Load<Sprite>("Image/Camp");
                break;
            case TileType.TEMPLE:
                onImg.sprite = Resources.Load<Sprite>("Image/Temple");
                break;
            case TileType.SHOP:
                onImg.sprite = Resources.Load<Sprite>("Image/Shop");
                break;
            case TileType.BAN:
                ColorUtility.TryParseHtmlString("#CF304E", out color);
                onImg.color = color;
                ColorUtility.TryParseHtmlString("#0F0419", out color);
                onImg.sprite = Resources.Load<Sprite>("Image/Ban");
                ColorUtility.TryParseHtmlString("#160101", out color);
                onTile.GetComponent<Image>().color = color;
                offTile.GetComponent<Image>().color = color;
                ColorUtility.TryParseHtmlString("#9F0000", out color);
                back.color = color;
                //this.gameObject.GetComponent<CanvasGroup>().alpha = 0.2f;

                break;
            case TileType.ENDBOSS:
            case TileType.BOSS:
                backGlow.transform.localScale = new Vector3(15, 15, 15);
                ColorUtility.TryParseHtmlString("#FF3232", out color);
                back.color = color;
                backGlow.GetComponent<Image>().color = color;
                onGlow.GetComponent<Image>().color = color;
                canMove[1].GetComponent<Image>().color = color;
                canMove[2].GetComponent<Image>().color = color;
                ColorUtility.TryParseHtmlString("#410002", out color);
                onTile.GetComponent<Image>().color = color;

                onImg.sprite = Resources.Load<Sprite>("Image/Boss");
                break;

            case TileType.MYSTARY_BOX:
                onImg.sprite = Resources.Load<Sprite>("Image/Chest");
                break;
            case TileType.SECRET_ROOM:
                onImg.sprite = Resources.Load<Sprite>("Image/seclet");
                break;
            case TileType.FOUNTAIN:
                onImg.sprite = Resources.Load<Sprite>("Image/Fountain");
                break;
            case TileType.ANIMAL_TRAIN:
                switch (PlayerManager.Instance.dicPlayerInfos[10000].animal_type)
                {
                    case "cat":
                        onImg.sprite = Resources.Load<Sprite>("Image/Cat");
                        break;
                    case "bird":
                        onImg.sprite = Resources.Load<Sprite>("Image/Eagle");
                        break;
                    case "bear":
                        onImg.sprite = Resources.Load<Sprite>("Image/Bear");
                        break;
                    default:
                        onImg.sprite = Resources.Load<Sprite>("Image/Egg");
                        break;
                }
                break;
            case TileType.PORTAL1:
            case TileType.PORTAL2:
                onImg.sprite = Resources.Load<Sprite>("Image/Portal");
                break;
            case TileType.BODDARY:
                onImg.sprite = Resources.Load<Sprite>("Image/Boddary");
                break;
        }



        switch (area)
        {
            case Area.WILD:
                offTile.GetComponent<Image>().color = Color.white;
                break;
            case Area.CITY:
                offTile.GetComponent<Image>().color = Color.black;
                if (MapMain.instance.stage == 2)
                {
                    ColorUtility.TryParseHtmlString("#FF8600", out color);
                    offTile.GetComponent<Image>().color = color;
                }
                break;
        }

        UpdateTile();
    }

    public void UpdateTile()
    {
        if (PlayerManager.Instance.dicPlayerInfos[10000].animal_type == "Eagle")
        {
            switch (PlayerManager.Instance.dicPlayerInfos[10000].animal_lv)
            {
                case 1:
                    if (type == TileType.SHOP)
                    {
                        isState = true;
                    }
                    break;
                case 2:
                    if (type == TileType.SHOP || type == TileType.FOUNTAIN)
                    {
                        isState = true;
                    }
                    break;
                case 3:
                    if (type == TileType.SHOP ||
                        type == TileType.FOUNTAIN ||
                        type == TileType.MYSTARY_BOX)
                    {
                        isState = true;
                    }
                    break;
                case 4:
                    if (type == TileType.SHOP ||
                        type == TileType.FOUNTAIN ||
                        type == TileType.MYSTARY_BOX ||
                        type == TileType.ANIMAL_TRAIN)
                    {
                        isState = true;
                    }
                    break;
                case 5:
                    if (type == TileType.SHOP ||
                        type == TileType.FOUNTAIN ||
                        type == TileType.MYSTARY_BOX ||
                        type == TileType.ANIMAL_TRAIN ||
                        type == TileType.BODDARY)
                    {
                        isState = true;
                    }
                    break;
                case 6:
                    if (type == TileType.SHOP ||
                        type == TileType.FOUNTAIN ||
                        type == TileType.MYSTARY_BOX ||
                        type == TileType.ANIMAL_TRAIN ||
                        type == TileType.BODDARY ||
                        type == TileType.SECRET_ROOM)
                    {
                        isState = true;
                    }
                    break;

            }
        }

        onTile.SetActive(isState);
        offTile.SetActive(!isState);

        backGlow.SetActive(isCanMove);

        canMove[0].SetActive(!isCanMove);
        canMove[1].SetActive(isCanMove);
        canMove[2].SetActive(isCanMove);

        // 이동 가능칸이 아니라면 버튼 클릭 안됨
        if (isCanMove)
            button.interactable = true;
        else
            button.interactable = false;

        if (isPlayerMove)
        {
            canMove[0].GetComponent<Image>().color = new Color(moveColor.r, moveColor.g, moveColor.b, 0.7f);
        }

        if (this.type == TileType.BAN)
        {
            isCanMove = false;
            canMove[0].SetActive(false);
            backGlow.SetActive(false);
            canMove[1].SetActive(false);
            canMove[2].SetActive(false);
            onTile.SetActive(false);
            offTile.SetActive(true);
        }

        if (isPlayerMove)
        {
            canMove[0].GetComponent<Image>().color = new Color(moveColor.r, moveColor.g, moveColor.b, 0.7f);
        }
        //canMove[0].SetActive(false);
        //onTile.SetActive(true);
        //offTile.SetActive(false);
    }


    public void OnClickTile()
    {
        canMove[0].GetComponent<Image>().color = new Color(moveColor.r, moveColor.g, moveColor.b, 0.7f);
        StartCoroutine(CoStartTileEvent());
    }

    IEnumerator CoStartTileEvent()
    {
        if (type == TileType.PORTAL1 || type == TileType.PORTAL2)
            MapMain.instance.OnMapLog("차원문에 도착했어요.\n다른 칸으로 이동됩니다!");

        yield return new WaitForSeconds(0.8f);
        int enemyId = 3000;
        switch (MapMain.instance.stage)
        {
            case 1:
                enemyId = 3000;
                break;
            case 2:
                enemyId = 3100;
                break;
            case 3:
                enemyId = 3200;
                break;
            case 4:
                enemyId = 3300;
                break;
        }
        bool isRabbitSlayer = false;
        bool isRabbitLover = false;
        bool isClover = false;
        foreach (var item in ItemManager.Instance.dicItemInfos.Values)
        {
            if (item.item_name == "토끼발") { isRabbitSlayer = true; break; }
            if (item.item_name == "토끼풀") { isClover = true; break; }
            if (item.item_name == "토끼 가면") { isRabbitLover = true; break; }
        }
        if (isRabbitSlayer)
        {
            int rabbitRandom = Random.RandomRange(0, 100);
            if (rabbitRandom <= 50)
                PlayerManager.Instance.dicPlayerInfos[10000].energy++;
        }

        PlayManager.Instance.playInfo[10000].move_time++;
        switch (type)
        {
            case TileType.ENDBOSS:
                Debug.Log("보스전");
                uiPopup.loadPopup.SetActive(true);
                GameMain.Instance.SetEnemyBattleStart(3309, fade);

                break;
            case TileType.BOSS:
                Debug.Log("보스전");
                uiPopup.loadPopup.SetActive(true);
                if (MapMain.instance.stage == 2)
                    PlayerManager.Instance.dicPlayerInfos[10000].stage = 33;
                else
                    PlayerManager.Instance.dicPlayerInfos[10000].stage++;

                if (MapMain.instance.stage == 1 || MapMain.instance.stage == 2)
                    GameMain.Instance.SetEnemyBattleStart(enemyId + 4, fade);
                else if (MapMain.instance.stage == 1 || MapMain.instance.stage == 3)
                    GameMain.Instance.SetEnemyBattleStart(enemyId + 6, fade);
                else if (MapMain.instance.stage == 1 || MapMain.instance.stage == 4)
                {
                    GameMain.Instance.LoadDialog(14200, fade);
                    //GameMain.Instance.SetEnemyBattleStart(enemyId + 8, fade);
                }
                break;
            case TileType.ENEMY:
                Debug.Log("적 전투");
                uiPopup.loadPopup.SetActive(true);
                if (MapMain.instance.stage == 1 || MapMain.instance.stage == 2)
                    GameMain.Instance.SetEnemyBattleStart(enemyId + Random.Range(0, 2), fade);
                else
                    GameMain.Instance.SetEnemyBattleStart(enemyId + Random.Range(0, 3), fade);
                break;
            case TileType.ELITE_ENEMY:
                Debug.Log("엘리트 적 전투");
                uiPopup.loadPopup.SetActive(true);
                if (MapMain.instance.stage == 1 || MapMain.instance.stage == 2)
                    GameMain.Instance.SetEnemyBattleStart(enemyId + Random.Range(2, 4), fade);
                else if (MapMain.instance.stage == 1 || MapMain.instance.stage == 3)
                    GameMain.Instance.SetEnemyBattleStart(enemyId + Random.Range(4, 6), fade);
                else if (MapMain.instance.stage == 1 || MapMain.instance.stage == 4)
                    GameMain.Instance.SetEnemyBattleStart(enemyId + Random.Range(3, 8), fade);
                break;
            case TileType.EVENT:
                Debug.Log("이벤트");
                PlayManager.Instance.playInfo[10000].event_time++;
                uiPopup.OnEventPopUp();
                break;
            case TileType.CAMP:
                Debug.Log("캠프, 기력회복");
                uiPopup.OnCampPopUp();
                PlayerManager.Instance.dicPlayerInfos[10000].energy = 10;
                break;
            case TileType.TEMPLE:
                Debug.Log("신전, 카드 1장 강화");
                uiPopup.OnTemplePopUp();
                break;
            case TileType.SHOP:
                Debug.Log("상점, 카드&아이템 구매");
                uiPopup.OnShopPopUp();
                break;
            case TileType.BAN:
                Debug.Log("금지구역");
                break;
            case TileType.THIRD_MAP_EVENT:
                Debug.Log("특수이벤트구역");
                PlayerManager.Instance.dicPlayerInfos[10000].stage = 3;
                int dialogId = 13200;
                GameMain.Instance.LoadDialog(dialogId, fade);
                break;
            case TileType.MYSTARY_BOX:
                Debug.Log("의문의 상자");
                PlayManager.Instance.playInfo[10000].box_time++;
                //int rand = Random.RandomRange(0, 2);
                int rand = 1;
                EventPopUp.Instance.OnAnotherEvent(9100 + rand);
                break;
            case TileType.SECRET_ROOM:
                Debug.Log("비밀의 방");
                bool isHave = false;
                PlayManager.Instance.playInfo[10000].secret_time++;
                foreach (var item in ItemManager.Instance.dicItemInfos.Values)
                {
                    if (item.item_name == "의문의 열쇠") { isHave = true; break; }
                }
                if (!isHave)
                    EventPopUp.Instance.OnAnotherEvent(9401);
                else
                    EventPopUp.Instance.OnAnotherEvent(9400);
                break;
            case TileType.FOUNTAIN:
                Debug.Log("시험의 분수");
                PlayManager.Instance.playInfo[10000].fountain_time++;
                EventPopUp.Instance.OnAnotherEvent(9200);
                break;
            case TileType.ANIMAL_TRAIN:
                Debug.Log("동물조련");
                PlayManager.Instance.playInfo[10000].animal_time++;
                if (PlayerManager.Instance.dicPlayerInfos[10000].animal_type == null)
                    EventPopUp.Instance.OnAnotherEvent(9300);
                else
                    EventPopUp.Instance.OnAnotherEvent(9301);
                break;
            case TileType.PORTAL1:
            case TileType.PORTAL2:
                Debug.Log("차원문");
                if (!isPlayerMove)
                {
                    isPlayerMove = true;
                    MapMain.instance.PortalTelepotation(type);
                }
                break;
            case TileType.BODDARY:
                Debug.Log("보따리");
                PlayManager.Instance.playInfo[10000].rabbit_time++;
                if (isRabbitSlayer)
                    EventPopUp.Instance.OnAnotherEvent(9502);
                else if (isRabbitLover)
                    EventPopUp.Instance.OnAnotherEvent(9504);
                else if (isClover)
                    EventPopUp.Instance.OnAnotherEvent(9503);
                else
                {
                    int rand2 = Random.RandomRange(0, 2);
                    EventPopUp.Instance.OnAnotherEvent(9500 + rand2);
                }

                break;
        }
        PlayManager.Instance.SavePlayInfo();
        isPlayerMove = true;
        MapMain.instance.isCanClickBtn = true;
    }


    #region Save_Load_Tile
    public void SaveTileInfo()
    {
        TileInfo tile =
            new TileInfo(id, row, col, type, isState, isCanMove, isPlayerMove, area);

        MapManager.Instance.SaveTileInfo(tile);
    }
    //*******************************************************************************//

    public void LoadTileInfo(TileInfo info)
    {
        type = info.type;
        isState = info.isState;
        isCanMove = info.isCanMove;
        isPlayerMove = info.isPlayerMove;
        area = info.area;

        SetIndex(info.row, info.col, info.id);
    }
    #endregion


}
