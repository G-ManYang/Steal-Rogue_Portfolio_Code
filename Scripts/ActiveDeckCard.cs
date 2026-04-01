using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class ActiveDeckCard : MonoBehaviour
{
    public int id { get; private set; }
    public int dicId { get; private set; }

    public Button button;
    public Image typeIcon;
    public TMP_Text name;
    public bool enforce;

    public void SetId(int id, int dicId)
    {
        this.id = id;
        this.dicId = dicId;

        if(PlayerManager.Instance.dicPlayerCardInfo[dicId].enforce)
            name.text = PlayerManager.Instance.dicPlayerCardDatas[id].card_name+" +";
        else
            name.text = PlayerManager.Instance.dicPlayerCardDatas[id].card_name;

        switch (PlayerManager.Instance.dicPlayerCardDatas[id].type)
        {
            case "공격":
                typeIcon.sprite = Resources.Load<Sprite>("Image/attack_stance");
                break;
            case "방어":
                typeIcon.sprite = Resources.Load<Sprite>("Image/shield_stance");
                break;
            case "마법":
                typeIcon.sprite = Resources.Load<Sprite>("Image/magic_stance");
                break;
        }
    }
}
