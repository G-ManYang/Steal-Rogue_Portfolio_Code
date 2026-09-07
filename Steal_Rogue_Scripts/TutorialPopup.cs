using DG.Tweening;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class TutorialPopup : MonoBehaviour
{
    [SerializeField] private Button btn_Tutorial;
    [SerializeField] private Button btn_Close;
    [SerializeField] private GameObject tutorialPopup;
    
    void Start()
    {
        btn_Tutorial.onClick.AddListener(() =>
        {
            if (!tutorialPopup.activeSelf)
            {
                OnPopup(tutorialPopup);
            }
            else
            {
                OffPopup(tutorialPopup);
            }
        }); 
        
        btn_Close.onClick.AddListener(() =>
        {
            OffPopup(tutorialPopup);
        });  
    }

    private void OnPopup(GameObject popup)
    {
        if (!popup.activeSelf)
        {
            popup.SetActive(true);
            popup.GetComponent<RectTransform>().DOScale(1.05f, 0.1f).SetEase(Ease.OutQuad).OnComplete(() =>
            {
                popup.GetComponent<RectTransform>().DOScale(1f, 0.05f).SetEase(Ease.OutQuad).OnComplete(() =>
                {                
                });

            });
        }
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
}
