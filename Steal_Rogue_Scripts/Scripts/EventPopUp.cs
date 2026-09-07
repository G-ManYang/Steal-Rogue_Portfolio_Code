using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// 김형진
// 2024.06.28 - 수정 이벤트 json 수정에 맞춰서 수정
public class EventPopUp : MonoBehaviour
{
    public static EventPopUp Instance;

    public TMP_Text eventText;

    public GameObject element;
    public Image eventIcon;
    public Button closeBtn;
    public Button nextBtn;
    public Button yesBtn;
    public Button noBtn;
    private TMP_Text nextText;
    public bool isReward = false;
    public bool isFindEnemy = false;
    public int textNum = 0;
    public int id;

    public GameObject loadPopup;
    public GameObject eventPrepareCardOb;
    public HorseRacingEvent id9000_HorseRacing;
    public GameObject id9001_Roulette;
    public GameObject animalSelect;
    public ItemPopup itemPopup;
    public Image fade;

    private Coroutine coroutine;

    private EventData eventData;

    private string randItem;

    private void Awake()
    {
        Instance = this;
        MapManager.Instance.LoadEventData();
        MapManager.Instance.LoadEventInfo();
    }

    private void Start()
    {


        if (MapManager.Instance.eventInfo != null)
        {
            OnLoadEvent();
        }

        nextText = nextBtn.GetComponentInChildren<TMP_Text>();
        nextBtn.onClick.AddListener(() =>
        {
            Debug.LogFormat("textNum : {0}", textNum);
            textNum++;
            if (isFindEnemy)
            {
                loadPopup.SetActive(true);
                MapManager.Instance.SaveEventInfo(eventData.id, textNum);
                GameMain.Instance.SetEnemyBattleStart(eventData.enemyId, fade);

                Debug.Log("배틀씬으로 이동");
                SceneManager.LoadScene("BattleScene");
            }
            else
            {
                OnClickNextBtn();
            }
        });

        closeBtn.onClick.AddListener(() =>
        {
            Debug.Log("닫기버튼 입력");

            EndEventPopup();
        });

        yesBtn.onClick.AddListener(() =>
        {
            if (eventData.text.Count == 1)
                EndEventPopup();

            MapManager.Instance.SaveEventInfo(eventData.id, textNum);

            if (eventData.id == 9400 || eventData.id == 9503)  // 비밀의 문과 보따리 이벤트
            {
                foreach (var item in ItemManager.Instance.dicItemInfos.Values)
                {
                    if ((item.item_name == "의문의열쇠" && eventData.id == 9400) ||
                    (item.item_name == "토끼풀" && eventData.id == 9503))
                    {
                        ItemManager.Instance.dicItemInfos.Remove(item.dic_id);
                        break;
                    }
                }
            }
            textNum++;
            OnClickNextBtn();

        });

        noBtn.onClick.AddListener(() =>
        {
            EndEventPopup();
        });
    }

    bool isEnd = false;
    // 다음 버튼 클릭시 텍스트 전환
    public void OnClickNextBtn()
    {
        eventIcon.gameObject.SetActive(true);
        if (textNum == eventData.select_time && eventData.type == "select3")
        {
            nextBtn.gameObject.SetActive(false);
            yesBtn.gameObject.SetActive(false);
            noBtn.gameObject.SetActive(false);
            closeBtn.gameObject.SetActive(false);
            eventText.text = "";
            eventIcon.gameObject.SetActive(false);
            animalSelect.SetActive(true);
        }
        else if (eventData.text.Count == textNum + 1 || eventData.text.Count == textNum) // 종료
        {
            nextBtn.gameObject.SetActive(false);
            yesBtn.gameObject.SetActive(false);
            noBtn.gameObject.SetActive(false);
            closeBtn.gameObject.SetActive(true);
            if (eventData.isReward)
            {
                SetReward();
            }
            isEnd = true;
        }
        else if (textNum == eventData.select_time && eventData.type == "select")    // 선택지 출현
        {
            nextBtn.gameObject.SetActive(false);
            yesBtn.gameObject.SetActive(true);
            noBtn.gameObject.SetActive(true);
            closeBtn.gameObject.SetActive(false);
        }
        else // 평상운행
        {
            nextBtn.gameObject.SetActive(true);
            yesBtn.gameObject.SetActive(false);
            noBtn.gameObject.SetActive(false);
            closeBtn.gameObject.SetActive(false);
        }
        if (eventData.isEnemy && textNum == eventData.enemy_time) isFindEnemy = true;    // 적 발견

        if (coroutine != null) { StopCoroutine(coroutine); }
        coroutine = StartCoroutine(CoTextFlow(eventData.text[textNum]));

        if (isEnd)
            MapManager.Instance.ClearEventInfo();
        else
            MapManager.Instance.SaveEventInfo(eventData.id, textNum);
    }


    private void EndEventPopup()
    {
        Debug.Log("종료");
        Debug.LogFormat("체력 : {0}", PlayerManager.Instance.dicPlayerInfos[10000].currunt_hp);
        Debug.LogFormat("기력 : {0}", PlayerManager.Instance.dicPlayerInfos[10000].energy);
        MapManager.Instance.ClearEventInfo();
        element.gameObject.SetActive(false);
        eventPrepareCardOb.gameObject.SetActive(false);
        textNum = 0;
    }


    public void OnSetEvent()
    {
        int randId = UnityEngine.Random.Range(0, 9);
        Debug.Log($"rand = {randId}");
        if (randId > 1)
        {
            randId += MapMain.instance.stage * 10;
            Debug.Log($"rand = {randId}");
        }
        id = 9000 + randId;
        //고정 event 확인하는법
        //id = 
        isFindEnemy = false;

        // 경마장 이벤트
        if (id == 9000)
        {
            element.gameObject.SetActive(false);
            id9000_HorseRacing.StartHoreRace();
            return;
        }
        else if (id == 9001)
        {
            element.gameObject.SetActive(false);
            id9001_Roulette.SetActive(true);
            return;
        }

        Debug.Log($"이벤트 ID : {id}");

        eventData = MapManager.Instance.dicEventDatas[id];

        Debug.Log(MapManager.Instance.dicEventDatas[id].text[0]);
        textNum = 0;

        if (eventData.icon == "" || eventData.icon == null || Resources.Load<Sprite>($"image/icon/{eventData.icon}") == null)
        {
            eventIcon.sprite = Resources.Load<Sprite>($"image/Event");
        }
        else
        {
            eventIcon.sprite = Resources.Load<Sprite>($"image/icon/{eventData.icon}");
        }

        if (coroutine != null) { StopCoroutine(coroutine); }
        coroutine = StartCoroutine(CoTextFlow(eventData.text[textNum]));
        MapManager.Instance.SaveEventInfo(eventData.id, textNum);


        if (eventData.type == "select" && eventData.select_time == textNum)
        {
            nextBtn.gameObject.SetActive(false);
            closeBtn.gameObject.SetActive(false);
            yesBtn.gameObject.SetActive(true);
            noBtn.gameObject.SetActive(true);
        }
        else if (eventData.text.Count != 1)
        {
            nextBtn.gameObject.SetActive(true);
            closeBtn.gameObject.SetActive(false);
            yesBtn.gameObject.SetActive(false);
            noBtn.gameObject.SetActive(false);
        }
        else
        {
            nextBtn.gameObject.SetActive(false);
            closeBtn.gameObject.SetActive(true);
            yesBtn.gameObject.SetActive(false);
            noBtn.gameObject.SetActive(false);
        }
    }


    public void OnAnotherEvent(int eventId)
    {
        this.id = eventId;

        isFindEnemy = false;

        eventData = MapManager.Instance.dicEventDatas[id];

        Debug.Log($"{id}이벤트명 : {eventData.name}");
        Debug.Log($"{MapManager.Instance.dicEventDatas[id].text[0]}");
        textNum = 0;

        if (coroutine != null) { StopCoroutine(coroutine); }
        coroutine = StartCoroutine(CoTextFlow(eventData.text[textNum]));

        if (eventData.icon == "" || eventData.icon == null || Resources.Load<Sprite>($"image/icon/{eventData.icon}") == null)
        {
            eventIcon.sprite = Resources.Load<Sprite>($"image/Event");
        }
        else
        {
            eventIcon.sprite = Resources.Load<Sprite>($"image/icon/{eventData.icon}");
        }

        MapManager.Instance.SaveEventInfo(eventData.id, textNum);


        if (eventData.type == "select" && eventData.select_time == textNum)
        {
            nextBtn.gameObject.SetActive(false);
            closeBtn.gameObject.SetActive(false);
            yesBtn.gameObject.SetActive(true);
            noBtn.gameObject.SetActive(true);
        }
        else if (eventData.text.Count != 1)
        {
            nextBtn.gameObject.SetActive(true);
            closeBtn.gameObject.SetActive(false);
            yesBtn.gameObject.SetActive(false);
            noBtn.gameObject.SetActive(false);
        }
        else
        {
            nextBtn.gameObject.SetActive(false);
            closeBtn.gameObject.SetActive(true);
            yesBtn.gameObject.SetActive(false);
            noBtn.gameObject.SetActive(false);
        }

        element.SetActive(true);
    }

    // 보상 주기
    public void SetReward()
    {
        string[] rewards = eventData.get.Split(" ");
        string[] amountstring = eventData.amount.Split(" ");
        int[] amounts = new int[amountstring.Length];

        for (int inteager = 0; inteager < amountstring.Length; inteager++)
        {
            Debug.Log($"{rewards[inteager]}은 {int.Parse(amountstring[inteager])}");
            amounts[inteager] = int.Parse(amountstring[inteager]);
        }


        if (eventData.isRandom)
        {
            GiveItem(rewards, amounts, RandomOneGet(rewards, amounts));
        }
        else
        {
            for (int inteager = 0; inteager < (eventData.isRandom ? 1 : rewards.Length); inteager++)
            {
                GiveItem(rewards, amounts, inteager);
            }
        }

        if(eventData.id == 9400)
        {
            foreach (var item in ItemManager.Instance.dicItemInfos.Values)
            {
                if (item.item_name == "의문의 열쇠")
                {
                    ItemManager.Instance.dicItemInfos.Remove(item.dic_id);
                    
                    break;
                }
            }
        }

        if (PlayerManager.Instance.dicPlayerInfos[10000].currunt_hp >= PlayerManager.Instance.dicPlayerInfos[10000].max_hp)
            PlayerManager.Instance.dicPlayerInfos[10000].currunt_hp = PlayerManager.Instance.dicPlayerInfos[10000].max_hp;

        if (PlayerManager.Instance.dicPlayerInfos[10000].energy >= 10)
            PlayerManager.Instance.dicPlayerInfos[10000].energy = 10;

        if (PlayerManager.Instance.dicPlayerInfos[10000].energy < 0)
        {
            PlayerManager.Instance.dicPlayerInfos[10000].currunt_hp += PlayerManager.Instance.dicPlayerInfos[10000].energy;
            PlayerManager.Instance.dicPlayerInfos[10000].energy = 0;
        }

        if (PlayerManager.Instance.dicPlayerInfos[10000].offense < 0)
        {
            PlayerManager.Instance.dicPlayerInfos[10000].offense = 0;
        }
        if (PlayerManager.Instance.dicPlayerInfos[10000].defense < 0)
        {
            PlayerManager.Instance.dicPlayerInfos[10000].defense = 0;
        }
        if (PlayerManager.Instance.dicPlayerInfos[10000].magic < 0)
        {
            PlayerManager.Instance.dicPlayerInfos[10000].magic = 0;
        }
        if (PlayerManager.Instance.dicPlayerInfos[10000].gold < 0)
        {
            PlayerManager.Instance.dicPlayerInfos[10000].gold = 0;
        }

        ItemManager.Instance.SaveItemInfo();
        PlayerManager.Instance.AllSaveInfo();
        if (itemPopup.gameObject.activeSelf)
            itemPopup.ItemReLoad();
        GameMain.Instance.FailedGame(fade);
    }

    private void GiveItem(string[] rewards, int[] amounts, int inteager)
    {
        switch (rewards[inteager])
        {
            case "골드":
                PlayerManager.Instance.dicPlayerInfos[10000].gold += amounts[inteager];
                break;
            case "준비카드":
                eventPrepareCardOb.gameObject.SetActive(true);

                PlayerManager.Instance.AddPrepareCardInfo(eventPrepareCardOb.GetComponent<RandomPrepareCard>().id);

                if (PlayerManager.Instance.dicEncyclopediaInfo[eventPrepareCardOb.GetComponent<RandomPrepareCard>().id].isFinded == false)
                {
                    PlayerManager.Instance.dicEncyclopediaInfo[eventPrepareCardOb.GetComponent<RandomPrepareCard>().id].isFinded = true;
                    PlayerManager.Instance.SaveEncyclopediaInfo();
                }
                break;
            case "기력":
                PlayerManager.Instance.dicPlayerInfos[10000].energy += amounts[inteager];
                break;
            case "체력":
                PlayerManager.Instance.dicPlayerInfos[10000].currunt_hp += amounts[inteager];
                break;
            case "공격력":
                PlayerManager.Instance.dicPlayerInfos[10000].offense += amounts[inteager];
                break;
            case "방어력":
                PlayerManager.Instance.dicPlayerInfos[10000].defense += amounts[inteager];
                break;
            case "마력":
                PlayerManager.Instance.dicPlayerInfos[10000].magic += amounts[inteager];
                break;
            case "체력포션":
                ItemManager.Instance.AddDicItemInfos(ItemManager.Instance.dicItemDatas[6000].original_id);
                PlayerManager.Instance.dicPlayerInfos[10000].isNewItem = true;
                break;
            case "기력포션":
                ItemManager.Instance.AddDicItemInfos(ItemManager.Instance.dicItemDatas[6001].original_id);
                PlayerManager.Instance.dicPlayerInfos[10000].isNewItem = true;
                break;
            case "공격의영약":
                ItemManager.Instance.AddDicItemInfos(ItemManager.Instance.dicItemDatas[6002].original_id);
                PlayerManager.Instance.dicPlayerInfos[10000].isNewItem = true;
                break;
            case "방어의영약":
                ItemManager.Instance.AddDicItemInfos(ItemManager.Instance.dicItemDatas[6003].original_id);
                PlayerManager.Instance.dicPlayerInfos[10000].isNewItem = true;
                break;
            case "마법의영약":
                ItemManager.Instance.AddDicItemInfos(ItemManager.Instance.dicItemDatas[6004].original_id);
                PlayerManager.Instance.dicPlayerInfos[10000].isNewItem = true;
                break;
            case "공격의비약":
                ItemManager.Instance.AddDicItemInfos(ItemManager.Instance.dicItemDatas[6005].original_id);
                PlayerManager.Instance.dicPlayerInfos[10000].isNewItem = true;
                break;
            case "방어의비약":
                ItemManager.Instance.AddDicItemInfos(ItemManager.Instance.dicItemDatas[6006].original_id);
                PlayerManager.Instance.dicPlayerInfos[10000].isNewItem = true;
                break;
            case "마법의비약":
                ItemManager.Instance.AddDicItemInfos(ItemManager.Instance.dicItemDatas[6007].original_id);
                PlayerManager.Instance.dicPlayerInfos[10000].isNewItem = true;
                break;
            case "고급체력포션":
                ItemManager.Instance.AddDicItemInfos(ItemManager.Instance.dicItemDatas[6009].original_id);
                PlayerManager.Instance.dicPlayerInfos[10000].isNewItem = true;
                break;
            case "하이포션":
                ItemManager.Instance.AddDicItemInfos(ItemManager.Instance.dicItemDatas[6010].original_id);
                PlayerManager.Instance.dicPlayerInfos[10000].isNewItem = true;
                break;
            case "신비의비약":
                ItemManager.Instance.AddDicItemInfos(ItemManager.Instance.dicItemDatas[6011].original_id);
                PlayerManager.Instance.dicPlayerInfos[10000].isNewItem = true;
                break;
            case "신비의영약":
                ItemManager.Instance.AddDicItemInfos(ItemManager.Instance.dicItemDatas[6012].original_id);
                PlayerManager.Instance.dicPlayerInfos[10000].isNewItem = true;
                break;
            case "해독포션":
                ItemManager.Instance.AddDicItemInfos(ItemManager.Instance.dicItemDatas[6021].original_id);
                PlayerManager.Instance.dicPlayerInfos[10000].isNewItem = true;
                break;
            case "붕대":
                ItemManager.Instance.AddDicItemInfos(ItemManager.Instance.dicItemDatas[6022].original_id);
                PlayerManager.Instance.dicPlayerInfos[10000].isNewItem = true;
                break;
            case "가위":
                ItemManager.Instance.AddDicItemInfos(ItemManager.Instance.dicItemDatas[6023].original_id);
                PlayerManager.Instance.dicPlayerInfos[10000].isNewItem = true;
                break;
            case "신비한지도":
                ItemManager.Instance.AddDicItemInfos(ItemManager.Instance.dicItemDatas[6024].original_id);
                PlayerManager.Instance.dicPlayerInfos[10000].isNewItem = true;
                break;
            case "의문의열쇠":
                ItemManager.Instance.AddDicItemInfos(ItemManager.Instance.dicItemDatas[6025].original_id);
                PlayerManager.Instance.dicPlayerInfos[10000].isNewItem = true;
                break;
            case "강화의돌":
                ItemManager.Instance.AddDicItemInfos(ItemManager.Instance.dicItemDatas[6026].original_id);
                PlayerManager.Instance.dicPlayerInfos[10000].isNewItem = true;
                break;
            case "합성의돌":
                ItemManager.Instance.AddDicItemInfos(ItemManager.Instance.dicItemDatas[6027].original_id);
                PlayerManager.Instance.dicPlayerInfos[10000].isNewItem = true;
                break;
            case "토끼풀":
                ItemManager.Instance.AddDicItemInfos(ItemManager.Instance.dicItemDatas[6028].original_id);
                PlayerManager.Instance.dicPlayerInfos[10000].isNewItem = true;
                break;
            case "토끼가면":
                ItemManager.Instance.AddDicItemInfos(ItemManager.Instance.dicItemDatas[6029].original_id);
                PlayerManager.Instance.dicPlayerInfos[10000].isNewItem = true;
                break;
            case "토끼발":
                ItemManager.Instance.AddDicItemInfos(ItemManager.Instance.dicItemDatas[6030].original_id);
                PlayerManager.Instance.dicPlayerInfos[10000].isNewItem = true;
                break;
            case "시체약":
                PlayerManager.Instance.dicPlayerInfos[10000].currunt_hp += PlayerManager.Instance.dicPlayerInfos[10000].max_hp / 2;
                PlayerManager.Instance.dicPlayerInfos[10000].energy += -3;
                break;
            case "신비한불꽃":  // 다음 전투 동안만 마력이 1 증가하는 효과
                PlayerManager.Instance.dicPlayerInfos[10000].currunt_hp += PlayerManager.Instance.dicPlayerInfos[10000].max_hp / 2;
                PlayerManager.Instance.dicPlayerInfos[10000].energy += -3;
                break;
            case "동물조련":
                PlayerManager.Instance.dicPlayerInfos[10000].animal_lv++;
                switch (PlayerManager.Instance.dicPlayerInfos[10000].animal_type)
                {
                    case "Cat":
                        eventData.text[textNum] = "냐~옹\n[고양이가 레벨업 했어!]";
                        break;
                    case "Bear":
                        eventData.text[textNum] = "쿠아앙\n[곰이 레벨업 했어!]";
                        break;
                    case "Eagle":
                        eventData.text[textNum] = "키요오\n[독수리가 레벨업 했어!]";
                        break;
                }
                break;
        }
    }


    public int RandomOneGet(string[] rewards, int[] amounts)
    {
        int rand = UnityEngine.Random.Range(0, rewards.Length);

        Debug.Log($"[{rewards[rand]} {amounts[rand]} 획득]");
        switch (rewards[rand])
        {
            case "체력":
            case "기력":
                if (amounts[rand] > 0)
                    eventData.text[textNum] = $"[{rewards[rand]} {amounts[rand]} 회복]";
                else
                    eventData.text[textNum] = $"[{rewards[rand]} {amounts[rand]} 감소]";
                break;
            case "공격력":
            case "방어력":
            case "마력":
                if (amounts[rand] > 0)
                    eventData.text[textNum] = $"[{rewards[rand]} {amounts[rand]} 증가]";
                else
                    eventData.text[textNum] = $"[{rewards[rand]} {amounts[rand]} 감소]";
                break;
            default:
                if (amounts[rand] > 0)
                    eventData.text[textNum] = $"[{rewards[rand]} {amounts[rand]} 획득]";
                else
                    eventData.text[textNum] = $"[{rewards[rand]} {amounts[rand]} 감소]";
                break;
        }

        return rand;
    }

    IEnumerator CoTextFlow(string text)
    {
        eventText.text = "";
        string str = null;
        int length = 0;
        bool isScriptEnd = false;
        while (!isScriptEnd)
        {
            foreach (char ch in text)
            {
                str = str + ch;
                yield return new WaitForSeconds(0.01f);
                eventText.text = str;
            }
            isScriptEnd = true;
        }
    }

    public void OnLoadEvent()
    {
        eventData = MapManager.Instance.dicEventDatas[MapManager.Instance.eventInfo.eventId];
        id = eventData.id;
        if (eventData.icon == "" || eventData.icon == null || Resources.Load<Sprite>($"image/icon/{eventData.icon}") == null)
        {
            eventIcon.sprite = Resources.Load<Sprite>($"image/Event");
        }
        else
        {
            eventIcon.sprite = Resources.Load<Sprite>($"image/icon/{eventData.icon}");
        }
        textNum = MapManager.Instance.eventInfo.textNum;

        if (eventData.id == 9000 || eventData.id == 9002 || eventData.id == 9003) isFindEnemy = true;

        OnClickNextBtn();
        element.SetActive(true);
    }
}
