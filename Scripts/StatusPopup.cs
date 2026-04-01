using DG.Tweening;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class StatusPopup : MonoBehaviour
{

    [SerializeField] private TMP_Text offence;
    [SerializeField] private TMP_Text magic;
    [SerializeField] private TMP_Text defense;
    [SerializeField] private TMP_Text maxHP;
    [SerializeField] private TMP_Text statPoint;

    [SerializeField] private Button offenceBtn;
    [SerializeField] private Button magicBtn;
    [SerializeField] private Button defenseBtn;
    [SerializeField] private Button maxHPBtn;

    [SerializeField] private Button closeBtn;

    // Start is called before the first frame update
    void Start()
    {


        var p = PlayerManager.Instance.dicPlayerInfos[10000];

        offenceBtn.onClick.AddListener(() =>
        {
            if (p.stat_point > 0)
            {
                p.stat_point--;
                p.offense++;
                PlayerManager.Instance.SavePlayerInfo();
                Debug.Log("offence 증가");
            }
        });
        magicBtn.onClick.AddListener(() =>
        {
            if (p.stat_point > 0)
            {
                p.stat_point--;
                p.magic++;
                PlayerManager.Instance.SavePlayerInfo();
                Debug.Log("magic 증가");
            }

        });
        defenseBtn.onClick.AddListener(() =>
        {
            if (p.stat_point > 0)
            {
                p.stat_point--;
                p.defense++;
                PlayerManager.Instance.SavePlayerInfo();
                Debug.Log("defense 증가");
            }

        });
        maxHPBtn.onClick.AddListener(() =>
        {
            if (p.stat_point > 0)
            {
                p.stat_point--;
                p.max_hp += 5;
                p.currunt_hp += 5;
                PlayerManager.Instance.SavePlayerInfo();
                Debug.Log("maxHP 증가");
            }

        });

        closeBtn.onClick.AddListener(() =>
        {
            if (gameObject.activeSelf)
            {
                GetComponent<RectTransform>().DOScale(1.05f, 0.05f).SetEase(Ease.OutQuad).OnComplete(() =>
                {
                    GetComponent<RectTransform>().DOScale(0f, 0.1f).SetEase(Ease.OutQuad).OnComplete(() =>
                    {
                        gameObject.SetActive(false);
                    });

                });
            }
            else
            {
                gameObject.SetActive(true);

                GetComponent<RectTransform>().DOScale(1.05f, 0.05f).SetEase(Ease.OutQuad).OnComplete(() =>
                {
                    GetComponent<RectTransform>().DOScale(1f, 0.1f).SetEase(Ease.OutQuad);

                });
            }
        });

    }



    private void Update()
    {
        var p = PlayerManager.Instance.dicPlayerInfos[10000];
        offence.text = p.offense.ToString();
        magic.text = p.magic.ToString();
        defense.text = p.defense.ToString();
        maxHP.text = p.max_hp.ToString();
        statPoint.text = p.stat_point.ToString();


    }

}
