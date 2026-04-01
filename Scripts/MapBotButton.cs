using DG.Tweening;
using System;
using System.Collections;
using System.Collections.Generic;
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.UI;

// 김형진
// 20240603
// 2024.07.01 - 아이템 버튼 수정
public class MapBotButton : MonoBehaviour
{
    [SerializeField] private GameObject combat;
    [SerializeField] private GameObject prepare;
    [SerializeField] private GameObject status;
    [SerializeField] private GameObject item;


    // 우측 버튼
    public GameObject right_Circle;
    public Image right_Glow;
    public Button right_Btn;
    public GameObject onRight_Content;
    public Button combat_Btn;
    public Button prepare_Btn;

    // 좌측 버튼
    public GameObject left_Circle;
    public Image left_Glow;
    public Button status_Btn;
    public Button item_Btn;

    public GameObject combat_Circle;
    public Image combat_Glow;
    public GameObject status_Circle;
    public Image status_Glow;
    public GameObject prepare_Circle;
    public Image prepare_Glow;

    public bool is_onRight_Content = false;
    public bool is_onLeft_Content = false;

    public bool is_onRight_glow = false;
    public bool is_onLeft_glow = false;
    public bool is_ItemPop = false;
    private float sec = 0;
    private void Start()
    {

        // 우측버튼 클릭
        right_Btn.onClick.AddListener(() =>
        {
            if (!is_onRight_Content)
            {
                is_onRight_Content = true;
                right_Circle.SetActive(false);
                onRight_Content.SetActive(true);
                onRight_Content.transform.localPosition = new Vector3(435, 0, 0);
                onRight_Content.transform.DOLocalMoveX(-175, 0.5f);
                onRight_Content.transform.DOLocalMoveY(0, 0.5f);
                onRight_Content.transform.GetComponent<CanvasGroup>().DOFade(1, 0.225f);
                PlayerManager.Instance.AllSaveInfo();
            }
            else
            {
                is_onRight_Content = false;

                if (PlayerManager.Instance.dicPlayerInfos[10000].isNewStat ||
           PlayerManager.Instance.dicPlayerInfos[10000].isNewActiveCard ||
           PlayerManager.Instance.dicPlayerInfos[10000].isNewPreparedCard)
                    right_Circle.SetActive(true);
                OffPopup(prepare);
                OffPopup(combat);
                OffPopup(status);
                onRight_Content.SetActive(false);
                onRight_Content.transform.DOLocalMoveX(435, 0.5f);
                onRight_Content.transform.DOLocalMoveY(0, 0.5f);
                onRight_Content.transform.GetComponent<CanvasGroup>().DOFade(0, 0.225f);
            }
        });

        // 행동카드 버튼
        combat_Btn.onClick.AddListener(() =>
        {
            Debug.Log(combat_Btn.gameObject);
            if (!combat.active)
            {
                combat_Circle.SetActive(false);
                PlayerManager.Instance.dicPlayerInfos[10000].isNewActiveCard = false;
                PlayerManager.Instance.SavePlayerInfo();
                OnPopup(combat);

                OffPopup(prepare);
                OffPopup(status);
            }
            else
            {
                OffPopup(combat);
            }
        });

        // 준비카드 버튼
        prepare_Btn.onClick.AddListener(() =>
        {
            Debug.Log(prepare_Btn.gameObject);
            if (!prepare.active)
            {
                prepare_Circle.SetActive(false);
                PlayerManager.Instance.dicPlayerInfos[10000].isNewPreparedCard = false;
                PlayerManager.Instance.SavePlayerInfo();
                OnPopup(prepare);

                OffPopup(combat);
                OffPopup(status);
            }
            else
            {
                OffPopup(prepare);
            }

        });


        // 능력치 버튼
        status_Btn.onClick.AddListener(() =>
        {
            Debug.Log(status_Btn.gameObject);
            if (!status.active)
            {
                status_Circle.SetActive(false);
                PlayerManager.Instance.dicPlayerInfos[10000].isNewStat = false;
                PlayerManager.Instance.SavePlayerInfo();
                OnPopup(status);

                OffPopup(prepare);
                OffPopup(combat);
            }
            else
            {
                OffPopup(status);
            }
        });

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

    private void OffPopup(GameObject popup)
    {
        if (popup.activeSelf)
        {
            popup.GetComponent<RectTransform>().DOScale(1.05f, 0.05f).SetEase(Ease.OutQuad).OnComplete(() =>
            {
                popup.GetComponent<RectTransform>().DOScale(0f, 0.1f).SetEase(Ease.OutQuad).OnComplete(() =>
                {
                    popup.SetActive(false);
                });

            });
        }
    }

    private void OnPopup(GameObject popup)
    {
        if (!popup.activeSelf)
        {
            popup.SetActive(true);

            popup.GetComponent<RectTransform>().DOScale(1.05f, 0.05f).SetEase(Ease.OutQuad).OnComplete(() =>
            {
                popup.GetComponent<RectTransform>().DOScale(1f, 0.1f).SetEase(Ease.OutQuad);

            });
        }
    }


    private void Update()
    {
        if (!is_onRight_Content)
        {
            if (PlayerManager.Instance.dicPlayerInfos[10000].isNewStat ||
            PlayerManager.Instance.dicPlayerInfos[10000].isNewActiveCard ||
            PlayerManager.Instance.dicPlayerInfos[10000].isNewPreparedCard)
            {
                right_Circle.SetActive(true);
                if (!is_onRight_glow)
                {
                    StartCoroutine(CoRight());
                    if (PlayerManager.Instance.dicPlayerInfos[10000].isNewActiveCard)
                    {
                        combat_Circle.SetActive(true);
                        StartCoroutine(CoNewCombat());
                    }
                    if (PlayerManager.Instance.dicPlayerInfos[10000].isNewPreparedCard)
                    {
                        prepare_Circle.SetActive(true);
                        StartCoroutine(CoNewPrepare());
                    }
                    //if (PlayerManager.Instance.dicPlayerInfos[10000].stat_point > 0)
                    if (PlayerManager.Instance.dicPlayerInfos[10000].isNewStat)
                    {
                        status_Circle.SetActive(true);
                        StartCoroutine(CoNewStatus());
                    }
                }
            }
            else
            {
                right_Circle.SetActive(false);
                is_onRight_glow = false;
            }
        }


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

    IEnumerator CoRight()
    {
        is_onRight_glow = true;
        while (true)
        {
            right_Glow.GetComponent<CanvasGroup>().DOFade(1f, 1f);
            yield return new WaitForSeconds(1.2f);
            right_Glow.GetComponent<CanvasGroup>().DOFade(0.1f, 1f);
            yield return new WaitForSeconds(1.2f);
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

    IEnumerator CoNewCombat()
    {
        while (PlayerManager.Instance.dicPlayerInfos[10000].isNewActiveCard)
        {
            combat_Glow.GetComponent<CanvasGroup>().DOFade(1f, 1f);
            yield return new WaitForSeconds(1.2f);
            combat_Glow.GetComponent<CanvasGroup>().DOFade(0f, 1f);
            yield return new WaitForSeconds(1.2f);
        }
    }


    IEnumerator CoNewPrepare()
    {
        while (PlayerManager.Instance.dicPlayerInfos[10000].isNewPreparedCard)
        {
            prepare_Glow.GetComponent<CanvasGroup>().DOFade(1f, 1f);
            yield return new WaitForSeconds(1.2f);
            prepare_Glow.GetComponent<CanvasGroup>().DOFade(0f, 1f);
            yield return new WaitForSeconds(1.2f);
        }
    }

    IEnumerator CoNewStatus()
    {
        while (PlayerManager.Instance.dicPlayerInfos[10000].isNewStat)
        {
            status_Glow.GetComponent<CanvasGroup>().DOFade(1f, 1f);
            yield return new WaitForSeconds(1.2f);
            status_Glow.GetComponent<CanvasGroup>().DOFade(0f, 1f);
            yield return new WaitForSeconds(1.2f);
        }
    }
}
