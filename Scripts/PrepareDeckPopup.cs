using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;

public class PrepareDeckPopup : MonoBehaviour
{
    public GameObject[] inDeckCard;

    public GameObject lockIcon;
    public GameObject prepareCardPrefab;
    public Transform prepareCardContent;

    private Dictionary<int, GameObject> dicCardList = new Dictionary<int, GameObject>();
    private ScrollContentSizeChanger sizeChanger;

    private bool isReddyPrepare;
    private int canSetCard;

    private void Start()
    {
        isReddyPrepare = UserManager.Instance.dicCharacteristicInfo[401].isActivate;

        foreach (var deck in inDeckCard)
        {
            deck.GetComponent<PrepareCardHolder>().btn.onClick.AddListener(() =>
            {
                if(deck.GetComponent<PrepareCardHolder>().id != 0)
                {
                    OnClickDeck(PlayerManager.Instance.dicPreparedCardInfo[deck.GetComponent<PrepareCardHolder>().id]);
                }
            });
        }
    }

    private void OnEnable()
    {
        sizeChanger = GetComponentInChildren<ScrollContentSizeChanger>();
        if (dicCardList != null)
        {
            foreach (GameObject card in dicCardList.Values)
            {
                Destroy(card);
            }
            dicCardList.Clear();
        }
        SetCardIndex();
        setDeckInfo();
    }


    private void SetCardIndex()
    {
        foreach (var card in PlayerManager.Instance.dicPreparedCardInfo.OrderBy(x => x.Value.id))
        {
            GameObject prepareCard = Instantiate(prepareCardPrefab, prepareCardContent);

            prepareCard.GetComponent<PrepareCard02>().SetCardIdDeck(card.Value.id);

            prepareCard.GetComponent<PrepareCard02>().cardBtn.onClick.AddListener(() =>
            {
                OnClickCard(prepareCard, card.Value);
            });

            dicCardList.Add(card.Value.id, prepareCard);
        }
        sizeChanger.ResizingContent(dicCardList.Count);
    }


    /// <summary>
    /// 카드 클릭 시 덱에 카드가 들어감
    /// </summary>
    /// <param name="prepareCard"> 준비카드 오브젝트 </param>
    /// <param name="card"> 준비카드의 카드 데이터 </param>
    private void OnClickCard(GameObject prepareCard, PreparedCardData card)
    {
        if (prepareCard.GetComponent<PrepareCard02>().isSetDeck)
        {
            if (PlayerManager.Instance.dicPlayerInfos[10000].first_prepared_id == card.id)
            {
                inDeckCard[0].GetComponent<PrepareCardHolder>().SetId(PlayerManager.Instance.dicPlayerInfos[10000].second_prepared_id);
                inDeckCard[1].GetComponent<PrepareCardHolder>().SetId(PlayerManager.Instance.dicPlayerInfos[10000].third_prepared_id);
                inDeckCard[2].GetComponent<PrepareCardHolder>().SetId(PlayerManager.Instance.dicPlayerInfos[10000].forth_prepared_id);
                inDeckCard[3].GetComponent<PrepareCardHolder>().SetId(0);

                PlayerManager.Instance.dicPlayerInfos[10000].first_prepared_id = PlayerManager.Instance.dicPlayerInfos[10000].second_prepared_id;
                PlayerManager.Instance.dicPlayerInfos[10000].second_prepared_id = PlayerManager.Instance.dicPlayerInfos[10000].third_prepared_id;
                PlayerManager.Instance.dicPlayerInfos[10000].third_prepared_id = PlayerManager.Instance.dicPlayerInfos[10000].forth_prepared_id;
                PlayerManager.Instance.dicPlayerInfos[10000].forth_prepared_id = 0;
            }
            else if (PlayerManager.Instance.dicPlayerInfos[10000].second_prepared_id == card.id)
            {
                inDeckCard[1].GetComponent<PrepareCardHolder>().SetId(PlayerManager.Instance.dicPlayerInfos[10000].third_prepared_id);
                inDeckCard[2].GetComponent<PrepareCardHolder>().SetId(PlayerManager.Instance.dicPlayerInfos[10000].forth_prepared_id);
                inDeckCard[3].GetComponent<PrepareCardHolder>().SetId(0);

                PlayerManager.Instance.dicPlayerInfos[10000].second_prepared_id = PlayerManager.Instance.dicPlayerInfos[10000].third_prepared_id;
                PlayerManager.Instance.dicPlayerInfos[10000].third_prepared_id = PlayerManager.Instance.dicPlayerInfos[10000].forth_prepared_id;
                PlayerManager.Instance.dicPlayerInfos[10000].forth_prepared_id = 0;
            }
            else if (PlayerManager.Instance.dicPlayerInfos[10000].third_prepared_id == card.id)
            {
                inDeckCard[2].GetComponent<PrepareCardHolder>().SetId(PlayerManager.Instance.dicPlayerInfos[10000].forth_prepared_id);
                inDeckCard[3].GetComponent<PrepareCardHolder>().SetId(0);

                PlayerManager.Instance.dicPlayerInfos[10000].third_prepared_id = PlayerManager.Instance.dicPlayerInfos[10000].forth_prepared_id;
                PlayerManager.Instance.dicPlayerInfos[10000].forth_prepared_id = 0;
            }
            else if (PlayerManager.Instance.dicPlayerInfos[10000].forth_prepared_id == card.id)
            {
                inDeckCard[3].GetComponent<PrepareCardHolder>().SetId(0);

                PlayerManager.Instance.dicPlayerInfos[10000].forth_prepared_id = 0;
            }
        }
        else
        {
            setNewCardDeck(card.id);
        }

        PlayerManager.Instance.AllSaveInfo();

        prepareCard.GetComponent<PrepareCard02>().SetCardIdDeck(card.id);
    }


    private void setDeckInfo()
    {

        if (PlayerManager.Instance.dicPlayerInfos[10000].first_prepared_id != 0)
        {
            inDeckCard[0].GetComponent<PrepareCardHolder>().SetId(PlayerManager.Instance.dicPlayerInfos[10000].first_prepared_id);
        }
        else
            inDeckCard[0].GetComponent<PrepareCardHolder>().SetId(0);

        if (PlayerManager.Instance.dicPlayerInfos[10000].second_prepared_id != 0)
        {
            inDeckCard[1].GetComponent<PrepareCardHolder>().SetId(PlayerManager.Instance.dicPlayerInfos[10000].second_prepared_id);
        }
        else
            inDeckCard[1].GetComponent<PrepareCardHolder>().SetId(0);

        if (PlayerManager.Instance.dicPlayerInfos[10000].third_prepared_id != 0)
        {
            inDeckCard[2].GetComponent<PrepareCardHolder>().SetId(PlayerManager.Instance.dicPlayerInfos[10000].third_prepared_id);
        }
        else
            inDeckCard[2].GetComponent<PrepareCardHolder>().SetId(0);

        if (PlayerManager.Instance.dicPlayerInfos[10000].forth_prepared_id != 0)
        {
            inDeckCard[3].GetComponent<PrepareCardHolder>().SetId(PlayerManager.Instance.dicPlayerInfos[10000].forth_prepared_id);
        }
        else
        {
            inDeckCard[3].GetComponent<PrepareCardHolder>().SetId(0);
            if (!isReddyPrepare)
            {
                lockIcon.SetActive(true);
            }
            else
            {
                lockIcon.SetActive(false);
            }
        }
    }

    private void setNewCardDeck(int id)
    {
        if (PlayerManager.Instance.dicPlayerInfos[10000].first_prepared_id == 0)
        {
            PlayerManager.Instance.dicPlayerInfos[10000].first_prepared_id = id;
            inDeckCard[0].GetComponent<PrepareCardHolder>().SetId(id);
        }
        else
        if (PlayerManager.Instance.dicPlayerInfos[10000].second_prepared_id == 0)
        {
            PlayerManager.Instance.dicPlayerInfos[10000].second_prepared_id = id;
            inDeckCard[1].GetComponent<PrepareCardHolder>().SetId(id);
        }
        else
        if (PlayerManager.Instance.dicPlayerInfos[10000].third_prepared_id == 0)
        {
            PlayerManager.Instance.dicPlayerInfos[10000].third_prepared_id = id;
            inDeckCard[2].GetComponent<PrepareCardHolder>().SetId(id);
        }
        else
        if (PlayerManager.Instance.dicPlayerInfos[10000].forth_prepared_id == 0 && isReddyPrepare)
        {
            PlayerManager.Instance.dicPlayerInfos[10000].forth_prepared_id = id;
            inDeckCard[3].GetComponent<PrepareCardHolder>().SetId(id);
        }
        else
        {
            MessageLog.instance.SetMessage($"준비카드는 {canSetCard}장만 장착 할 수 있습니다.");
        }
    }

    private void OnClickDeck(PreparedCardData card)
    {

        if (PlayerManager.Instance.dicPlayerInfos[10000].first_prepared_id == card.id)
        {
            inDeckCard[0].GetComponent<PrepareCardHolder>().SetId(PlayerManager.Instance.dicPlayerInfos[10000].second_prepared_id);
            inDeckCard[1].GetComponent<PrepareCardHolder>().SetId(PlayerManager.Instance.dicPlayerInfos[10000].third_prepared_id);
            inDeckCard[2].GetComponent<PrepareCardHolder>().SetId(PlayerManager.Instance.dicPlayerInfos[10000].forth_prepared_id);
            inDeckCard[3].GetComponent<PrepareCardHolder>().SetId(0);

            PlayerManager.Instance.dicPlayerInfos[10000].first_prepared_id = PlayerManager.Instance.dicPlayerInfos[10000].second_prepared_id;
            PlayerManager.Instance.dicPlayerInfos[10000].second_prepared_id = PlayerManager.Instance.dicPlayerInfos[10000].third_prepared_id;
            PlayerManager.Instance.dicPlayerInfos[10000].third_prepared_id = PlayerManager.Instance.dicPlayerInfos[10000].forth_prepared_id;
            PlayerManager.Instance.dicPlayerInfos[10000].forth_prepared_id = 0;
        }
        else if (PlayerManager.Instance.dicPlayerInfos[10000].second_prepared_id == card.id)
        {
            inDeckCard[1].GetComponent<PrepareCardHolder>().SetId(PlayerManager.Instance.dicPlayerInfos[10000].third_prepared_id);
            inDeckCard[2].GetComponent<PrepareCardHolder>().SetId(PlayerManager.Instance.dicPlayerInfos[10000].forth_prepared_id);
            inDeckCard[3].GetComponent<PrepareCardHolder>().SetId(0);

            PlayerManager.Instance.dicPlayerInfos[10000].second_prepared_id = PlayerManager.Instance.dicPlayerInfos[10000].third_prepared_id;
            PlayerManager.Instance.dicPlayerInfos[10000].third_prepared_id = PlayerManager.Instance.dicPlayerInfos[10000].forth_prepared_id;
            PlayerManager.Instance.dicPlayerInfos[10000].forth_prepared_id = 0;
        }
        else if (PlayerManager.Instance.dicPlayerInfos[10000].third_prepared_id == card.id)
        {
            inDeckCard[2].GetComponent<PrepareCardHolder>().SetId(PlayerManager.Instance.dicPlayerInfos[10000].forth_prepared_id);
            inDeckCard[3].GetComponent<PrepareCardHolder>().SetId(0);

            PlayerManager.Instance.dicPlayerInfos[10000].third_prepared_id = PlayerManager.Instance.dicPlayerInfos[10000].forth_prepared_id;
            PlayerManager.Instance.dicPlayerInfos[10000].forth_prepared_id = 0;
        }
        else if (PlayerManager.Instance.dicPlayerInfos[10000].forth_prepared_id == card.id)
        {
            inDeckCard[3].GetComponent<PrepareCardHolder>().SetId(0);

            PlayerManager.Instance.dicPlayerInfos[10000].forth_prepared_id = 0;
        }

        dicCardList[card.id].GetComponent<PrepareCard02>().SetCardIdDeck(card.id);

        PlayerManager.Instance.AllSaveInfo();
    }
}
