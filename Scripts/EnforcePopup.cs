using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class EnforcePopup : MonoBehaviour
{
    private List<GameObject> card_list = new List<GameObject>();

    public Button enforceY_button;
    public GameObject cardPrefab;
    public Transform parentTransform;

    private ScrollContentSizeChanger sizeChanger;
    private void OnEnable()
    {
        sizeChanger = GetComponentInChildren<ScrollContentSizeChanger>();
        
        List<PlayerCardInfo> cards = new List<PlayerCardInfo>(PlayerManager.Instance.dicPlayerCardInfo.Values);
        //for (int i = 0; i < PlayerManager.Instance.dicPlayerCardInfo.Count; i++)
        //{
        //    // 프리팹에서 새 카드 오브젝트를 생성
        //    GameObject card = Instantiate(cardPrefab, parentTransform);

        //    card_list.Add(card);
        //}
        foreach(var cardinfo in PlayerManager.Instance.dicPlayerCardInfo.Values)
        {
            GameObject card = Instantiate(cardPrefab, parentTransform);
            card_list.Add(card);
            card.GetComponent<ActiveCard02>().SetEnforceId(cardinfo.card_original_id, cardinfo.id);
            card.GetComponent<EnforceSelectCard>().SetId(cardinfo.id);
        }

        Debug.Log(card_list.Count + "개");


        for (int i = 0; i < card_list.Count; i++)
        {
            GameObject current_card = card_list[i];
            current_card.GetComponent<EnforceSelectCard>().EnforceSelectCardButton.onClick.AddListener(() =>
            {
                Debug.Log(current_card.GetComponent<EnforceSelectCard>().player_card_id + "카드 클릭");
                // 강화 불가 조건 EnforceSelectCard의 SetId와 동일한 조건
                if (!PlayerManager.Instance.dicPlayerCardInfo[current_card.GetComponent<EnforceSelectCard>().player_card_id].enforce ||
                    PlayerManager.Instance.dicPlayerCardInfo[current_card.GetComponent<EnforceSelectCard>().player_card_id].value < 1 ||
                    PlayerManager.Instance.dicPlayerCardInfo[current_card.GetComponent<EnforceSelectCard>().player_card_id].card_name == "마구 할퀴기")
                {
                    if (current_card.GetComponent<EnforceSelectCard>().selectCheck.gameObject.activeSelf == false)
                    {
                        foreach (var c in card_list)
                        {
                            c.GetComponent<EnforceSelectCard>().selectCheck.gameObject.SetActive(false);
                            c.GetComponent<EnforceSelectCard>().isChecked = false;
                        }
                        current_card.GetComponent<EnforceSelectCard>().selectCheck.gameObject.SetActive(true);
                        current_card.GetComponent<EnforceSelectCard>().isChecked = true;
                    }
                    else
                    {
                        foreach (var c in card_list)
                        {
                            c.GetComponent<EnforceSelectCard>().selectCheck.gameObject.SetActive(false);
                            c.GetComponent<EnforceSelectCard>().isChecked = false;
                        }
                    }
                }
            });
        }

        enforceY_button.onClick.AddListener(() =>
        {
            foreach (var card in card_list)
            {
                if (card.GetComponent<EnforceSelectCard>().isChecked)
                {
                    card.GetComponent<EnforceSelectCard>().EnforceCard();
                    this.gameObject.SetActive(false);
                }
            }

        });
        sizeChanger.ResizingContent(PlayerManager.Instance.dicPlayerCardInfo.Count);
    }
}
