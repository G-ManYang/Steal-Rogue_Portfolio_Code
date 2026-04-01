using JetBrains.Annotations;
using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class AnimalLv : MonoBehaviour
{
    public Image ani_icon;
    public TMP_Text animal_Lv;

    public string animal_Type;
    public int lv;
    private int hp;
    [SerializeField]private UIBubblePicker uIBubblePicker;

    private void Start()
    {
        lv = PlayerManager.Instance.dicPlayerInfos[10000].animal_lv;
        MapMain.instance.luck = lv * 3;
        hp = lv * 5;
    }

    void Update()
    {
        string desc;
        if (PlayerManager.Instance.dicPlayerInfos[10000].animal_lv >= 6)
            PlayerManager.Instance.dicPlayerInfos[10000].animal_lv = 6;

        switch (PlayerManager.Instance.dicPlayerInfos[10000].animal_type)
        {
            case "Cat":
                ani_icon.gameObject.SetActive(true);
                ani_icon.sprite = Resources.Load<Sprite>("Image/Cat");
                animal_Lv.text = "Lv." + PlayerManager.Instance.dicPlayerInfos[10000].animal_lv.ToString();
                animal_Type = PlayerManager.Instance.dicPlayerInfos[10000].animal_type;
                desc = $"고양이\n효과 : 행운의 고양이\n이동 중 {MapMain.instance.luck}%의 확률로 아이템을 가져다준다.";
                uIBubblePicker.Show(desc, UIBubblePicker.eMoveType.Up, UIBubblePicker.eTextSort.Left);
                break;
            case "Eagle":
                ani_icon.gameObject.SetActive(true);
                ani_icon.sprite = Resources.Load<Sprite>("Image/Eagle");
                animal_Lv.text = "Lv." + PlayerManager.Instance.dicPlayerInfos[10000].animal_lv.ToString();
                animal_Type = PlayerManager.Instance.dicPlayerInfos[10000].animal_type;
                desc = "독수리\n효과 : 예언가의 새\n레벨이 오를 때마다 \n상점/분수대/보물상자/동물/보따리/비밀의방\n순서로 위치를 보여준다";
                uIBubblePicker.Show(desc, UIBubblePicker.eMoveType.Up, UIBubblePicker.eTextSort.Left);
                break;
            case "Bear":
                ani_icon.gameObject.SetActive(true);
                ani_icon.sprite = Resources.Load<Sprite>("Image/Bear");
                animal_Lv.text = "Lv."+PlayerManager.Instance.dicPlayerInfos[10000].animal_lv.ToString();
                animal_Type = PlayerManager.Instance.dicPlayerInfos[10000].animal_type;
                desc = $"곰\n효과 : 강인한 곰\n체력이 hp 만큼 상승한다.\n{7 - PlayerManager.Instance.dicPlayerInfos[10000].animal_lv}칸 이동시 체력 3 회복";
                uIBubblePicker.Show(desc, UIBubblePicker.eMoveType.Up, UIBubblePicker.eTextSort.Left);
                break;
            default:
                ani_icon.gameObject.SetActive(false);
                break;
        }

        if (IsValueChanged())
        {
            UpdateEffect();
        }

        lv = PlayerManager.Instance.dicPlayerInfos[10000].animal_lv;
        if (lv == 6)
        {
            animal_Lv.text = "Max";
        }
    }

    private void UpdateEffect()
    {
        switch (PlayerManager.Instance.dicPlayerInfos[10000].animal_type)
        {
            case "Cat":
                MapMain.instance.luck += 3;
                break;
            case "Eagle":
                break;
            case "Bear":
                PlayerManager.Instance.dicPlayerInfos[10000].max_hp += 5;
                PlayerManager.Instance.dicPlayerInfos[10000].currunt_hp += 5;
                PlayerManager.Instance.dicPlayerInfos[10000].currunt_hp += PlayerManager.Instance.dicPlayerInfos[10000].max_hp/10;
                hp += 5;
                if (PlayerManager.Instance.dicPlayerInfos[10000].currunt_hp >= PlayerManager.Instance.dicPlayerInfos[10000].max_hp)
                {
                    PlayerManager.Instance.dicPlayerInfos[10000].currunt_hp = PlayerManager.Instance.dicPlayerInfos[10000].max_hp;
                }
                PlayerManager.Instance.SavePlayerInfo();
                break;
        }
    }

    private bool IsValueChanged()
    {
        bool isValueChanged = false;
        if(lv != PlayerManager.Instance.dicPlayerInfos[10000].animal_lv)
            isValueChanged = true;

        return isValueChanged;
    }
}
