using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using Unity.Collections;
using UnityEngine;

public class ActiveDeckPopup : MonoBehaviour
{
    public TMP_Text deckCount;
    public GameObject inDeckCardPrefab;
    public Transform deckContent;

    public GameObject activeCardPrefab;
    public Transform activeCardContent;

    public GameObject errorLog;

    private Dictionary<int, GameObject> dicCardList = new Dictionary<int, GameObject>();

    private Dictionary<int, GameObject> dicDeckObject = new Dictionary<int, GameObject>();
    public ScrollContentSizeChanger sizeChangerCard;
    public ScrollContentSizeChanger sizeChangerDeck;
    private bool isNewOn = false;

    private void OnEnable()
    {
        isNewOn = true;

        sizeChangerDeck.ResizingActiveDeck();
        Redatas();
    }

    private void Redatas()
    {
        DeleteObjeckt();

        SetCardIndex();
        SetDeckInfo();
        UpdateDeckCount();
    }

    private void DeleteObjeckt()
    {
        if (dicCardList != null || dicDeckObject != null)
        {
            foreach (GameObject card in dicCardList.Values)
            {
                Destroy(card);
            }
            foreach (GameObject card in dicDeckObject.Values)
            {
                Destroy(card);
            }
            dicCardList.Clear();
            dicDeckObject.Clear();
        }
    }

    private Coroutine coOnError;

    #region Setting
    private void SetCardIndex()
    {
        foreach (var card in PlayerManager.Instance.dicPlayerCardInfo.OrderBy(x => x.Value.card_original_id))
        {
            GameObject activeCard = Instantiate(activeCardPrefab, activeCardContent);

            activeCard.GetComponent<ActiveCard02>().SetId(card.Value.card_original_id, card.Value.id);
            activeCard.GetComponent<ActiveCard02>().cardBtn.onClick.AddListener(() =>
            {
                if (dicDeckObject.Count <= 10 && activeCard.GetComponent<ActiveCard02>().off.activeSelf
                || dicDeckObject.Count >= 20 && !activeCard.GetComponent<ActiveCard02>().off.activeSelf)
                {
                    if (coOnError != null) StopCoroutine(coOnError);
                    coOnError = StartCoroutine(OnError(activeCard));
                }
                else
                    OnClickCard(activeCard, card.Value);

            });
            dicCardList.Add(card.Value.id, activeCard);

        }
        if (isNewOn)
        {
            sizeChangerCard.ResizingContent(dicCardList.Count);
            isNewOn = false;
        }
    }

    private void SetDeckInfo()
    {
        foreach (var card in PlayerManager.Instance.dicPlayerSelectCardInfo.OrderBy(x => x.Value.card_original_id))
        {
            GameObject deckCard = Instantiate(inDeckCardPrefab, deckContent);
            deckCard.GetComponent<ActiveDeckCard>().SetId(card.Value.card_original_id, card.Value.id);
            dicDeckObject.Add(card.Value.id, deckCard);

            deckCard.GetComponent<ActiveDeckCard>().button.onClick.AddListener(() =>
            {
                if (dicDeckObject.Count <= 10)
                {
                    if (coOnError != null) StopCoroutine(coOnError);
                    coOnError = StartCoroutine(OnErrorInfo(deckCard));
                }
                else
                    OnClickInfo(deckCard, card.Value);
            });
        }
    }
    #endregion


    #region ErrorLog
    IEnumerator OnError(GameObject card)
    {
        if (!card.GetComponent<ActiveCard02>().off.activeSelf)
            errorLog.GetComponentInChildren<TMP_Text>().text = "*경고* \n 20장 보다 많게 덱을 짤 수 없습니다.";
        else
            errorLog.GetComponentInChildren<TMP_Text>().text = "*경고* \n 10장 보다 적게 덱을 짤 수 없습니다.";

        errorLog.SetActive(true);
        yield return new WaitForSeconds(1);
        errorLog.SetActive(false);
    }

    IEnumerator OnErrorInfo(GameObject card)
    {
        errorLog.GetComponentInChildren<TMP_Text>().text = "*경고* \n 10장 보다 적게 덱을 짤 수 없습니다.";

        errorLog.SetActive(true);
        yield return new WaitForSeconds(1);
        errorLog.SetActive(false);
    }

    IEnumerator OnError(int count)
    {
        if (count >= 2)
            errorLog.GetComponentInChildren<TMP_Text>().text = "*경고* \n 같은 카드 종류를 2장 이상 넣을 수 없습니다.";

        errorLog.SetActive(true);
        yield return new WaitForSeconds(1);
        errorLog.SetActive(false);
    }
    #endregion


    // 카드 클릭 시 덱에 들어가 있다면 빠지고 안 들어가 있으면 삽입
    private void OnClickCard(GameObject activeCard, PlayerCardInfo card)
    {
        if (PlayerManager.Instance.dicPlayerSelectCardInfo.ContainsKey(card.id))
        {
            Destroy(dicDeckObject[card.id]);
            dicDeckObject.Remove(card.id);

            PlayerManager.Instance.dicPlayerSelectCardInfo.Remove(card.id);
        }
        else
        {
            int count = 0;
            foreach (var cardInDeck in PlayerManager.Instance.dicPlayerSelectCardInfo.Values)
            {
                if (cardInDeck.card_original_id == activeCard.GetComponent<ActiveCard02>().GetId())
                { count++; }
            }
            if (count >= 2)
            {
                if (coOnError != null) StopCoroutine(coOnError);
                coOnError = StartCoroutine(OnError(count));
                return;
            }

            PlayerManager.Instance.dicPlayerSelectCardInfo.Add(card.id, card);
            foreach (GameObject deckCard in dicDeckObject.Values)
            {
                Destroy(deckCard);
            }
            dicDeckObject.Clear();
        }

        Redatas();
        PlayerManager.Instance.AllSaveInfo();
        activeCard.GetComponent<ActiveCard02>().UpdateCard();
    }

    private void OnClickInfo(GameObject deckCard, PlayerCardInfo card)
    {
        if (PlayerManager.Instance.dicPlayerSelectCardInfo.ContainsKey(card.id))
        {
            Destroy(dicDeckObject[card.id]);
            dicDeckObject.Remove(card.id);

            PlayerManager.Instance.dicPlayerSelectCardInfo.Remove(card.id);
        }

        UpdateDeckCount();
        PlayerManager.Instance.AllSaveInfo();

        Redatas();
    }

    private void UpdateDeckCount()
    {
        deckCount.text = dicDeckObject.Count.ToString() + " / 20";
    }

}
