using System.Collections;
using UnityEngine;
using UnityEngine.UI;

public class AnimalSelect : MonoBehaviour
{
    [SerializeField] private MessageLog message;
    [SerializeField] private Button bear;
    [SerializeField] private Image bearFrame;
    [SerializeField] private Button cat;
    [SerializeField] private Image catFrame;
    [SerializeField] private Button eagle;
    [SerializeField] private Image eagleFrame;
    [SerializeField] private Button btn_check;

    Coroutine coroutine;

    public string animalType = "";
    public bool isSelected = false;

    void Start()
    {
        bearFrame.color = Color.white;
        catFrame.color = Color.white;
        eagleFrame.color = Color.white;

        bear.onClick.AddListener(() =>
        {
            if (animalType == "Bear")
            {
                isSelected = false;
                animalType = "";
                bearFrame.color = Color.white;
            }
            else
            {
                isSelected = true;
                animalType = "Bear";
                if (coroutine != null) StopCoroutine(coroutine);
                coroutine = StartCoroutine(Selected(bearFrame));

                catFrame.color = Color.white;
                eagleFrame.color = Color.white;
            }
        });

        cat.onClick.AddListener(() =>
        {
            if (animalType == "Cat")
            {
                isSelected = false;
                animalType = "";
                catFrame.color = Color.white;
            }
            else
            {
                isSelected = true;
                animalType = "Cat";
                if (coroutine != null) StopCoroutine(coroutine);
                coroutine = StartCoroutine(Selected(catFrame));

                bearFrame.color = Color.white;
                eagleFrame.color = Color.white;
            }
        });

        eagle.onClick.AddListener(() =>
        {
            if (animalType == "Eagle")
            {
                isSelected = false;
                animalType = "";
                eagleFrame.color = Color.white;
            }
            else
            {
                isSelected = true;
                animalType = "Eagle";
                if (coroutine != null) StopCoroutine(coroutine);
                coroutine = StartCoroutine(Selected(eagleFrame));

                bearFrame.color = Color.white;
                catFrame.color = Color.white;
            }
        });

        btn_check.onClick.AddListener(() =>
        {
            if (isSelected && animalType != "")
            {
                PlayerManager.Instance.dicPlayerInfos[10000].animal_type = animalType;
                animalType = null;
                EventPopUp eventPopUp = FindAnyObjectByType<EventPopUp>();
                eventPopUp.textNum++;
                eventPopUp.OnClickNextBtn();
                this.gameObject.SetActive(false);
            }
            else
            {
                message.SetMessage("선택하지 않었어");
            }
        });
    }

    IEnumerator Selected(Image image)
    {
        Color color = Color.white;
        float second = 0;
        while (isSelected)
        {
            second += Time.deltaTime;
            if (second < 0.5f)
                ColorUtility.TryParseHtmlString("#D4031D", out color);
            else if (second < 1)
                ColorUtility.TryParseHtmlString("#FF5368", out color);
            else if (second >= 1) second = 0;

            image.color = color;
            Debug.Log("선택 중");
            yield return null;
        }
    }
}
