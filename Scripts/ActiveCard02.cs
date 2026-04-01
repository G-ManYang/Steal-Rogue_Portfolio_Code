using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class ActiveCard02 : MonoBehaviour
{
    private int id; // 오리지널 카드 아이디
    private int dicId; // 인포 딕셔너리 아이디
    public Image cardImage;
    public Button cardBtn;
    public TMP_Text name;
    public TMP_Text card_value;
    public TMP_Text cardText;
    public Image typeIcon;

    public GameObject off;
    public GameObject select;

    public int GetId()
    {
        return id;
    }

    public int GetDicId()
    {
        return dicId;
    }

    public void SetId(int id, int dicId)
    {
        this.id = id;   // 오리지널 카드 아이디
        this.dicId = dicId; // 인포 딕셔너리 아이디

        if (PlayerManager.Instance.dicPlayerCardInfo[dicId].enforce)
            name.text = PlayerManager.Instance.dicPlayerCardDatas[id].card_name + " +";
        else
            name.text = PlayerManager.Instance.dicPlayerCardDatas[id].card_name;

        cardText.text = PlayerManager.Instance.dicPlayerCardDatas[id].desc;

        card_value.text = PlayerManager.Instance.dicPlayerCardInfo[dicId].value.ToString();

        switch (PlayerManager.Instance.dicPlayerCardDatas[id].type)
        {
            case "공격":
                typeIcon.sprite = Resources.Load<Sprite>("Image/EliteBattle");
                cardImage.sprite = typeIcon.sprite;
                break;
            case "방어":
                typeIcon.sprite = Resources.Load<Sprite>("Image/shield_stance");
                cardImage.sprite = typeIcon.sprite;
                break;
            case "마법":
                typeIcon.sprite = Resources.Load<Sprite>("Image/magic_stance");
                cardImage.sprite = typeIcon.sprite;
                break;
        }

        if (PlayerManager.Instance.dicPlayerSelectCardInfo.ContainsKey(dicId))
            off.SetActive(true);
        else
            off.SetActive(false);
    }

    public void SetId(int id)
    {
        this.id = id;   // 오리지널 카드 아이디
        name.text = PlayerManager.Instance.dicPlayerCardDatas[id].card_name;

        cardText.text = PlayerManager.Instance.dicPlayerCardDatas[id].desc;

        card_value.text = PlayerManager.Instance.dicPlayerCardDatas[id].value.ToString();

        switch (PlayerManager.Instance.dicPlayerCardDatas[id].type)
        {
            case "공격":
                typeIcon.sprite = Resources.Load<Sprite>("Image/EliteBattle");
                cardImage.sprite = typeIcon.sprite;
                break;
            case "방어":
                typeIcon.sprite = Resources.Load<Sprite>("Image/shield_stance");
                cardImage.sprite = typeIcon.sprite;
                break;
            case "마법":
                typeIcon.sprite = Resources.Load<Sprite>("Image/magic_stance");
                cardImage.sprite = typeIcon.sprite;
                break;
        }
    }

    public void SetSelectId(int dicId)
    {
        var p = PlayerManager.Instance.dicPlayerInfos[10000];
        int player_offence = p.offense;
        int player_defense = p.defense;
        int player_magic = p.magic;
      
        int[] prepare_cards = { p.first_prepared_id, p.second_prepared_id, p.third_prepared_id, p.forth_prepared_id };

        if (prepare_cards.FirstOrDefault<int>(x => x == 2001) != 0)
        {
            player_offence++;
        }
    
        if (dicId == 0)
        {
            this.dicId = 0;   // 오리지널 카드 아이디
            this.id = 0;

            name.text = "";

            cardText.text = "";
            card_value.text = "";

            //typeIcon.sprite = null;
        }
        else
        {
            this.dicId = dicId;   // 오리지널 카드 아이디
            this.id = PlayerManager.Instance.dicPlayerCardInfo[dicId].card_original_id;

            if (PlayerManager.Instance.dicPlayerCardInfo[dicId].enforce)
                name.text = PlayerManager.Instance.dicPlayerCardDatas[id].card_name + " +";
            else
                name.text = PlayerManager.Instance.dicPlayerCardDatas[id].card_name;

            cardText.text = PlayerManager.Instance.dicPlayerCardDatas[id].desc;

            switch (PlayerManager.Instance.dicPlayerCardDatas[id].type)
            {
                case "공격":
                    typeIcon.sprite = Resources.Load<Sprite>("Image/EliteBattle");
                    cardImage.sprite = Resources.Load<Sprite>("Image/EliteBattle");
                    card_value.text = (PlayerManager.Instance.dicPlayerCardInfo[dicId].value + player_offence).ToString();
                    break;
                case "방어":
                    typeIcon.sprite = Resources.Load<Sprite>("Image/shield_stance");
                    cardImage.sprite = Resources.Load<Sprite>("Image/shield_stance");
                    card_value.text = (PlayerManager.Instance.dicPlayerCardInfo[dicId].value + player_defense).ToString();
                    break;
                case "마법":
                    typeIcon.sprite = Resources.Load<Sprite>("Image/magic_stance");
                    cardImage.sprite = Resources.Load<Sprite>("Image/magic_stance");
                    card_value.text = (PlayerManager.Instance.dicPlayerCardInfo[dicId].value + player_magic).ToString();
                    break;
            }
        }
    }


    public void SetEnforceId(int id, int dicId)
    {
        this.id = id;   // 오리지널 카드 아이디
        this.dicId = dicId; // 인포 딕셔너리 아이디

        if (PlayerManager.Instance.dicPlayerCardInfo[dicId].enforce)
            name.text = PlayerManager.Instance.dicPlayerCardDatas[id].card_name + " +";
        else
            name.text = PlayerManager.Instance.dicPlayerCardDatas[id].card_name;

        cardText.text = PlayerManager.Instance.dicPlayerCardDatas[id].desc;

        card_value.text = PlayerManager.Instance.dicPlayerCardInfo[dicId].value.ToString();

        switch (PlayerManager.Instance.dicPlayerCardDatas[id].type)
        {
            case "공격":
                typeIcon.sprite = Resources.Load<Sprite>("Image/EliteBattle");
                cardImage.sprite = typeIcon.sprite;
                break;
            case "방어":
                typeIcon.sprite = Resources.Load<Sprite>("Image/shield_stance");
                cardImage.sprite = typeIcon.sprite;
                break;
            case "마법":
                typeIcon.sprite = Resources.Load<Sprite>("Image/magic_stance");
                cardImage.sprite = typeIcon.sprite;
                break;
        }
    }


    internal void UpdateCard()  // 덱에 들어가있는 카드
    {
        if (PlayerManager.Instance.dicPlayerSelectCardInfo.ContainsKey(dicId))
            off.SetActive(true);
        else
            off.SetActive(false);
    }

    public void SetEnkiId(int id)
    {
        this.id = id;   // 오리지널 카드 아이디

        name.text = PlayerManager.Instance.dicPlayerCardDatas[id].card_name;

        cardText.text = PlayerManager.Instance.dicPlayerCardDatas[id].desc;
        card_value.text = PlayerManager.Instance.dicPlayerCardDatas[id].value.ToString();

        switch (PlayerManager.Instance.dicPlayerCardDatas[id].type)
        {
            case "공격":
                typeIcon.sprite = Resources.Load<Sprite>("Image/EliteBattle");
                cardImage.sprite = typeIcon.sprite;
                break;
            case "방어":
                typeIcon.sprite = Resources.Load<Sprite>("Image/shield_stance");
                cardImage.sprite = typeIcon.sprite;
                break;
            case "마법":
                typeIcon.sprite = Resources.Load<Sprite>("Image/magic_stance");
                cardImage.sprite = typeIcon.sprite;
                break;
        }

        Color color;
        ColorUtility.TryParseHtmlString("#2E2222", out color);
        off.GetComponent<Image>().color = new Color(color.r, color.g, color.b, 1);

        if (!PlayerManager.Instance.dicEncyclopediaInfo[id].isFinded) off.SetActive(true);
    }
}
