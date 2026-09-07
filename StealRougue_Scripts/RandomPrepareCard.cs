using JetBrains.Annotations;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class RandomPrepareCard : MonoBehaviour
{
    public int id;
    public TMP_Text cardName;
    public PreparedCardData cardData;

    private void OnEnable()
    {
        SetRandomCard();
    }

    public void SetRandomCard()
    {
        while (true)
        {
            id = 2000 + Random.Range(0, PlayerManager.Instance.dicPreparedCardDatas.Count);

            if (!PlayerManager.Instance.dicPreparedCardInfo.ContainsKey(id)) break; 
        }

        cardData = PlayerManager.Instance.dicPreparedCardDatas[id];

        cardName.text = cardData.card_name;
    }

    public int GetId()
    {
        return cardData.id;
    }
}
