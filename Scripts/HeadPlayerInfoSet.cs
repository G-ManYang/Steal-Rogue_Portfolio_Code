using TMPro;
using UnityEngine;

public class HeadPlayerInfoSet : MonoBehaviour
{
    [SerializeField] private TMP_Text hp_text;
    [SerializeField] private TMP_Text energy_text;
    [SerializeField] private TMP_Text courage_text;
    [SerializeField] private TMP_Text gold_text;

    private void Start()
    {
        PlayerManager.Instance.AllLoadDataAndInfo();
    }

    private void Update()
    {
        hp_text.text = PlayerManager.Instance.dicPlayerInfos[10000].currunt_hp.ToString()
            + " / " + PlayerManager.Instance.dicPlayerInfos[10000].max_hp.ToString();

        energy_text.text = PlayerManager.Instance.dicPlayerInfos[10000].energy.ToString() + " / " + PlayerManager.Instance.dicPlayerInfos[10000].max_energy.ToString();

        courage_text.text = PlayerManager.Instance.dicPlayerInfos[10000].courage.ToString();

        gold_text.text = PlayerManager.Instance.dicPlayerInfos[10000].gold.ToString();
    }
}
