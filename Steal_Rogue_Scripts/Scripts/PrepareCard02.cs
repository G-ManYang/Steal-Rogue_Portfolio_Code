using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class PrepareCard02 : MonoBehaviour
{
    public int id { get; private set; }
    public Image cardImage;
    public Button cardBtn;
    public TMP_Text cardName;
    public TMP_Text cardText;
    public Image select;
    public GameObject off;
    public bool isSetDeck = false;

    public void SetCardIdDeck(int id)
    {
        this.id = id;

        cardName.text = PlayerManager.Instance.dicPreparedCardDatas[id].card_name;
        cardText.text = PlayerManager.Instance.dicPreparedCardDatas[id].desc;
        cardImage.sprite = Resources.Load<Sprite>($"{PlayerManager.Instance.dicPreparedCardDatas[id].card_image}");

        if (PlayerManager.Instance.dicPlayerInfos[10000].first_prepared_id == id 
            || PlayerManager.Instance.dicPlayerInfos[10000].second_prepared_id == id
            || PlayerManager.Instance.dicPlayerInfos[10000].third_prepared_id == id
            || PlayerManager.Instance.dicPlayerInfos[10000].forth_prepared_id == id)
        {
            off.SetActive(true);
            isSetDeck = true;
        }
        else
        {
            off.SetActive(false);
            isSetDeck = false;
        }
    }

    public void SetEnkiId(int id)
    {
        this.id = id;

        cardName.text = PlayerManager.Instance.dicPreparedCardDatas[id].card_name;
        cardText.text = PlayerManager.Instance.dicPreparedCardDatas[id].desc;
        cardImage.sprite = Resources.Load<Sprite>(PlayerManager.Instance.dicPreparedCardDatas[id].card_image);
        Color color;
        ColorUtility.TryParseHtmlString("#2E2222", out color);
        off.GetComponent<Image>().color = new Color(color.r, color.g, color.b, 1);

        if (!PlayerManager.Instance.dicEncyclopediaInfo[id].isFinded) off.SetActive(true);

    }

    public void SetId(int id)
    {
        this.id = id;
    }

}
