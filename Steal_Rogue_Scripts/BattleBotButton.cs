using DG.Tweening;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class BattleBotButton : MonoBehaviour
{
    [SerializeField] private GameObject item;

    public GameObject left_Circle;
    public Image left_Glow;
    public Button item_Btn;

    private bool is_ItemPop = false;
    public bool is_onLeft_glow = false;

    private void Start()
    {
        // 가방 버튼
        item_Btn.onClick.AddListener(() =>
        {
            Debug.Log(item_Btn.gameObject);
            if (!item.active)
            {
                PlayerManager.Instance.dicPlayerInfos[10000].isNewItem = false;
                PlayerManager.Instance.SavePlayerInfo();
                item.SetActive(true);
            }
            else
            {
                is_ItemPop = false;
                if (item.activeSelf) item.GetComponent<ItemPopup>().OffItemPop();
            }
        });
    }

    private void Update()
    {
        if (PlayerManager.Instance.dicPlayerInfos[10000].isNewItem)
        {
            left_Circle.SetActive(true);
            if (!is_onLeft_glow)
                StartCoroutine(CoLeft());
        }
        else
        {
            left_Circle.SetActive(false);
            is_onLeft_glow = false;
        }

    }

    IEnumerator CoLeft()
    {
        is_onLeft_glow = true;
        while (true)
        {
            left_Glow.GetComponent<CanvasGroup>().DOFade(1f, 1f);
            yield return new WaitForSeconds(1.2f);
            left_Glow.GetComponent<CanvasGroup>().DOFade(0.1f, 1f);
            yield return new WaitForSeconds(1.2f);
        }
    }
}
