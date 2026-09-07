using System;
using TMPro;
using UnityEngine;

// 작성자: 김형진

public class BlockEventController : MonoBehaviour
{
    [SerializeField] private TMP_Text _log_text;
    [SerializeField] private DataManager _dataManager;
    [SerializeField] private GameObject _choiceField;
    [SerializeField] private GameObject _choicePrefab;

    [SerializeField] private string _blockId;
    [SerializeField] private int _narrationNumber = 0;

    #region LifeCycle

    private void Start()
    {
        _log_text.SetText(_dataManager.FindById(_blockId).narration[_narrationNumber]);

    }

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.Space))
        {
            ChangeNextLog();
        }
    }

    #endregion

    /// <summary>
    /// 다음 나레이션으로 넘김
    /// </summary>
    private void ChangeNextLog()
    {
        if(_narrationNumber+1 >= _dataManager.FindById(_blockId).narration.Length)
        {
            print("더 이상 출력할 나레이션이 없습니다.");
            GenerateChoices();
            return;
        }

        _narrationNumber++;

        _log_text.SetText(_dataManager.FindById(_blockId).narration[_narrationNumber]);
    }

    private void GenerateChoices()
    {
        _choiceField.SetActive(true);
    }
}
