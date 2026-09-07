using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class PrepareCardHolder : MonoBehaviour
{
    public int id {  get; private set; }

    [SerializeField] private GameObject prepareOn;
    [SerializeField] private TMP_Text name;

    [SerializeField] public Button btn;
    [SerializeField] private Image prepareImg;
    [SerializeField] private GameObject prepareOff;


    public void SetId(int id)
    {
        this.id = id;

        if(id != 0)
        {
            prepareOff.SetActive(false);
            prepareOn.SetActive(true);
            name.text = PlayerManager.Instance.dicPreparedCardDatas[id].card_name;
            prepareImg.sprite = Resources.Load<Sprite>($"{PlayerManager.Instance.dicPreparedCardDatas[id].card_image}");
        }
        else
        {
            prepareOff.SetActive(true);
            prepareOn.SetActive(false);
        }
    }
}
