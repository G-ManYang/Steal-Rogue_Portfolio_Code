using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class ItemPrefab : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
{
    public enum state
    {
        None, Map, Battle
    }

    #region Field

    [SerializeField] private int id;
    [SerializeField] private int originalId;
    [SerializeField] private Image itemIcon;
    [SerializeField] private Button btn_item;

    [SerializeField] private float minClickTime = 0.5f;
    private TurnManager turnManager;
    private UIPopupManager uIPopupManager;

    private ItemDesc itemdesc;

    public state stateType;
    private bool isClicked = false;
    private bool isDescOn = false;
    private float clickTime;
    private GameObject effectObj;

    private GameObject effectGo;
    private Effect effect;

    #endregion
    public void Start()
    {
        turnManager = FindAnyObjectByType<TurnManager>();
        uIPopupManager = FindAnyObjectByType<UIPopupManager>();
        itemdesc = FindObjectOfType<ItemDesc>();
    }

    // 아이디 셋
    public void SetId(int itemId, int oriId, state state)
    {
        id = itemId;
        originalId = oriId;
        stateType = state;
        itemIcon.sprite = Resources.Load<Sprite>(ItemManager.Instance.dicItemDatas[originalId].item_image);   
    }


    #region OnClickListner

    public void OnPointerDown(PointerEventData eventData)
    {
        //((IPointerDownHandler)btn_item).OnPointerDown(eventData);
        isClicked = true;
        ItemPopup itemPopup = FindObjectOfType<ItemPopup>();
        itemPopup.OffAllDesc();
        StartCoroutine(CoClickItem());
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        //((IPointerUpHandler)btn_item).OnPointerUp(eventData);
        isClicked = false;
        ItemPopup itemPopup = FindObjectOfType<ItemPopup>();
        itemPopup.OffAllDesc();
    }


    //// 버튼 누름
    //public void OnClickDown()
    //{
    //    isClicked = true;
    //    ItemPopup itemPopup = FindObjectOfType<ItemPopup>();
    //    itemPopup.ClickedItemPrefab();
    //    StartCoroutine(CoClickItem());
    //}

    //// 버튼 땜
    //public void OnClickUP()
    //{
    //    isClicked = false;
    //    ItemPopup itemPopup = FindObjectOfType<ItemPopup>();
    //    itemPopup.ClickedItemPrefab();
    //}

    IEnumerator CoClickItem()   // 클릭 시간 재는 코루틴
    {
        while (isClicked)
        {
            clickTime += Time.deltaTime;
            // 클릭시간이 지정 시간보다 길어지면 설명창 열림
            if (clickTime > minClickTime) { OnDesc(); isDescOn = true; }
            yield return null;
        }
        // 클릭시간이 지정 시간보다 짦다면 아이템 사용
        if (clickTime < minClickTime)
        {           
            if (isDescOn) 
            {
                isDescOn = false;
            }
            else
            {
                if ((stateType == state.Map && ItemManager.Instance.dicItemDatas[originalId].isUseMap) ||
                (stateType == state.Battle && ItemManager.Instance.dicItemDatas[originalId].isUseBattle))
                {
                    ItemPopup itemPopup = FindObjectOfType<ItemPopup>();
                    itemPopup.OffAllDesc();
                    itemPopup.SeletedItem(this);
                }
                else
                {
                    MessageLog messageLog = FindAnyObjectByType<MessageLog>();
                    messageLog.SetMessage("지금 사용가능한 아이템이 아니에요");
                }
            }
                
        }
        clickTime = 0;
    }
    #endregion

    #region Desc
    public void OnDesc()   // 설명창 열림
    {
        itemdesc.SetDicId(id, this.gameObject);
        itemdesc.OnDesc();
    }

    public void OffDesc()   // 설명창 닫힘
    {
        itemdesc.OffDesc();
    }

    #endregion


    public void UseItem()
    {
        // 효과 작성 구역
        switch (ItemManager.Instance.dicItemDatas[originalId].item_name)
        {
            case "체력포션":
                PlayerManager.Instance.dicPlayerInfos[10000].currunt_hp += ItemManager.Instance.dicItemDatas[originalId].value;
                AudioManager.Instance.OnSESound(AudioManager.SoundType.Drinking);
                break;
            case "기력포션":
                PlayerManager.Instance.dicPlayerInfos[10000].energy += ItemManager.Instance.dicItemDatas[originalId].value;
                AudioManager.Instance.OnSESound(AudioManager.SoundType.Drinking);
                break;
            case "고급 체력포션":
                PlayerManager.Instance.dicPlayerInfos[10000].currunt_hp += ItemManager.Instance.dicItemDatas[originalId].value;
                AudioManager.Instance.OnSESound(AudioManager.SoundType.Drinking);
                break;
            case "하이포션":
                PlayerManager.Instance.dicPlayerInfos[10000].currunt_hp += PlayerManager.Instance.dicPlayerInfos[10000].max_hp / 2;
                PlayerManager.Instance.dicPlayerInfos[10000].energy += 5;
                AudioManager.Instance.OnSESound(AudioManager.SoundType.Drinking);
                break;
            case "해독 포션":
                effectObj = turnManager.player_effects.FirstOrDefault(x => x.GetComponent<Effect>().Effect_name == "benom");
                if (effectObj != null)
                {
                    var effect = effectObj.GetComponent<Effect>();
                    effect.cnt.text = "0";
                }
                turnManager.UpdateEffect();
                AudioManager.Instance.OnSESound(AudioManager.SoundType.Drinking);
                break;
            case "가위":
                effectObj = turnManager.player_effects.FirstOrDefault(x => x.GetComponent<Effect>().Effect_name == "bind");
                if (effectObj != null)
                {
                    var effect = effectObj.GetComponent<Effect>();
                    effect.cnt.text = "0";
                }
                turnManager.UpdateEffect();
                AudioManager.Instance.OnSESound(AudioManager.SoundType.Scissors);

                break;
            case "붕대":
                effectObj = turnManager.player_effects.FirstOrDefault(x => x.GetComponent<Effect>().Effect_name == "bleeding");
                if (effectObj != null)
                {
                    var effect = effectObj.GetComponent<Effect>();
                    effect.cnt.text = "0";
                }
                turnManager.UpdateEffect();
                AudioManager.Instance.OnSESound(AudioManager.SoundType.Scissors);

                break;
            case "공격의 영약":
                PlayerManager.Instance.dicPlayerInfos[10000].offense += 1;
                AudioManager.Instance.OnSESound(AudioManager.SoundType.Drinking);
                break;
            case "방어의 영약":
                PlayerManager.Instance.dicPlayerInfos[10000].defense += 1;
                AudioManager.Instance.OnSESound(AudioManager.SoundType.Drinking);
                break;
            case "마법의 영약":
                PlayerManager.Instance.dicPlayerInfos[10000].magic += 1;
                AudioManager.Instance.OnSESound(AudioManager.SoundType.Drinking);
                break;
            case "신비의 영약":
                PlayerManager.Instance.dicPlayerInfos[10000].offense += 1;
                PlayerManager.Instance.dicPlayerInfos[10000].defense += 1;
                PlayerManager.Instance.dicPlayerInfos[10000].magic += 1;
                AudioManager.Instance.OnSESound(AudioManager.SoundType.Drinking);
                break;
            case "공격의 비약":
                
                effectGo = turnManager.player_effects.FirstOrDefault(x => x.GetComponent<Effect>().Effect_name == "Elixir of Attack");

                if (effectGo != null)
                {
                    effect = effectGo.GetComponent<Effect>();
                    effect.SetCount(int.Parse(effect.Cnt.text) + 3);
                }
                else
                {
                    turnManager.AddStatPower("공격력", 1);
                    GameObject Go = Instantiate(turnManager.effect_cell_prefab, turnManager.playerState.effect_content);
                    Go.GetComponent<Effect>().SettingEffect("Elixir of Attack", 3);
                    turnManager.player_effects.Add(Go);
                }
                turnManager.ValueUpdateCards();
                AudioManager.Instance.OnSESound(AudioManager.SoundType.Drinking);
                break;
            case "방어의 비약":
                effectGo = turnManager.player_effects.FirstOrDefault(x => x.GetComponent<Effect>().Effect_name == "Elixir of Defense");

                if (effectGo != null)
                {
                    effect = effectGo.GetComponent<Effect>();
                    effect.SetCount(int.Parse(effect.Cnt.text) + 3);
                }
                else
                {
                turnManager.AddStatPower("방어력", 1);
                    GameObject Go = Instantiate(turnManager.effect_cell_prefab, turnManager.playerState.effect_content);
                    Go.GetComponent<Effect>().SettingEffect("Elixir of Defense", 3);
                    turnManager.player_effects.Add(Go);
                }
                turnManager.ValueUpdateCards();
                AudioManager.Instance.OnSESound(AudioManager.SoundType.Drinking);
                break;
            case "마법의 비약":
                effectGo = turnManager.player_effects.FirstOrDefault(x => x.GetComponent<Effect>().Effect_name == "Elixir of Magical Power");

                if (effectGo != null)
                {
                    effect = effectGo.GetComponent<Effect>();
                    effect.SetCount(int.Parse(effect.Cnt.text) + 3);
                }
                else
                {
                turnManager.AddStatPower("마력", 1);
                    GameObject Go = Instantiate(turnManager.effect_cell_prefab, turnManager.playerState.effect_content);
                    Go.GetComponent<Effect>().SettingEffect("Elixir of Magical Power", 3);
                    turnManager.player_effects.Add(Go);
                }
                turnManager.ValueUpdateCards();
                AudioManager.Instance.OnSESound(AudioManager.SoundType.Drinking);
                break;
            case "신비의 비약":

                effectGo = turnManager.player_effects.FirstOrDefault(x => x.GetComponent<Effect>().Effect_name == "Elixir of Mystery");

                if (effectGo != null)
                {
                    effect = effectGo.GetComponent<Effect>();
                    effect.SetCount(int.Parse(effect.Cnt.text) + 3);
                }
                else
                {
                    turnManager.AddStatPower("공격력", 1);
                    turnManager.AddStatPower("방어력", 1);
                    turnManager.AddStatPower("마력", 1);
                    GameObject Go = Instantiate(turnManager.effect_cell_prefab, turnManager.playerState.effect_content);
                    Go.GetComponent<Effect>().SettingEffect("Elixir of Mystery", 3);
                    turnManager.player_effects.Add(Go);
                }
                turnManager.ValueUpdateCards();
                AudioManager.Instance.OnSESound(AudioManager.SoundType.Drinking);
                break;
            case "무적의 비약":
                effectGo = turnManager.player_effects.FirstOrDefault(x => x.GetComponent<Effect>().Effect_name == "invincible");

                if (effectGo != null)
                {
                    effect = effectGo.GetComponent<Effect>();
                    effect.SetCount(int.Parse(effect.Cnt.text) + 1);
                }
                else
                {
                    GameObject Go = Instantiate(turnManager.effect_cell_prefab, turnManager.playerState.effect_content);
                    Go.GetComponent<Effect>().SettingEffect("invincible", 1);
                    turnManager.player_effects.Add(Go);
                }
                AudioManager.Instance.OnSESound(AudioManager.SoundType.Drinking);
                break;
            case "신비한 지도":
                Debug.Log("준비중입니다");
                break;
            case "의문의 열쇠":
                Debug.Log("준비중입니다");
                break;
            case "강화의 돌":
                if (uIPopupManager != null)
                {
                    uIPopupManager.enforceUIpop.SetActive(true);

                    AudioManager.Instance.OnSESound(AudioManager.SoundType.Drinking);

                }

                break;
        
        }
        if (PlayerManager.Instance.dicPlayerInfos[10000].currunt_hp >= PlayerManager.Instance.dicPlayerInfos[10000].max_hp)
        {
            PlayerManager.Instance.dicPlayerInfos[10000].currunt_hp = PlayerManager.Instance.dicPlayerInfos[10000].max_hp;
        }
        if (PlayerManager.Instance.dicPlayerInfos[10000].energy >= 10)
        {
            PlayerManager.Instance.dicPlayerInfos[10000].energy = 10;
        }

        if (turnManager != null)
            turnManager.UpdateEffect();


        //
        ItemManager.Instance.dicItemInfos.Remove(id);
        PlayerManager.Instance.SavePlayerInfo();
        ItemManager.Instance.SaveItemInfo();
        ItemPopup itemPopup = FindObjectOfType<ItemPopup>();
        itemPopup.itemPrefab_List.Remove(this.gameObject);
        Destroy(this.gameObject);
        itemPopup.ItemReLoad();
    }


}
