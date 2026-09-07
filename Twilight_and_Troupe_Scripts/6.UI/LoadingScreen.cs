using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 씬 전환 중 표시되는 로딩 화면. SceneController가 소유하며 씬 전환과 무관하게 유지된다.
/// 프리팹 구성: 자체 Canvas(Screen Space - Overlay, Sort Order 높게) + CanvasGroup
/// 작성자: 김형진
/// </summary>
[RequireComponent(typeof(CanvasGroup))]
public class LoadingScreen : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private CanvasGroup canvasGroup;
    [SerializeField] private Image progressFill;      // Image Type을 Filled로 설정
    [SerializeField] private TMP_Text progressText;
    [SerializeField] private TMP_Text tipText;
    [SerializeField] private GameObject spinner;      // 회전 연출 오브젝트 (선택)

    [Header("Settings")]
    [SerializeField] private float fadeDuration = 0.4f;

    [Tooltip("게이지가 목표치까지 차오르는 속도. 1이면 0에서 100%까지 1초")]
    [SerializeField] private float gaugeSpeed = 2.5f;

    [Tooltip("팁 문구 교체 주기(초)")]
    [SerializeField] private float tipInterval = 4f;

    [SerializeField, TextArea] private string[] tips;

    private float targetProgress;
    private float displayProgress;
    private float tipTimer;
    private int lastTipIndex = -1;


    #region LifeCycle

    private void Reset()
    {
        canvasGroup = GetComponent<CanvasGroup>();
    }


    private void Update()
    {
        // op.progress는 계단식으로 튄다. 게이지는 항상 부드럽게 따라가도록 보간한다.
        // Time.timeScale이 0이어도 동작해야 하므로 unscaledDeltaTime을 쓴다
        displayProgress = Mathf.MoveTowards(displayProgress, targetProgress, Time.unscaledDeltaTime * gaugeSpeed);

        if (progressFill != null)
            progressFill.fillAmount = displayProgress;

        if (progressText != null)
            progressText.text = $"{Mathf.RoundToInt(displayProgress * 100f)}%";

        UpdateTip();
    }

    #endregion


    #region Progress

    /// <summary> 0 ~ 1 범위의 목표 진행률을 설정한다. 실제 게이지는 보간되어 따라간다. </summary>
    public void SetProgress(float value)
    {
        // 되돌아가지 않도록 최대값만 갱신
        targetProgress = Mathf.Max(targetProgress, Mathf.Clamp01(value));
    }


    /// <summary> 보간 중인 게이지가 목표치에 도달할 때까지 대기한다. </summary>
    public IEnumerator WaitUntilGaugeSettled()
    {
        while (displayProgress < targetProgress - 0.001f)
            yield return null;

        yield return null;
    }


    public void SetSpinnerActive(bool active)
    {
        if (spinner != null)
            spinner.SetActive(active);
    }

    #endregion


    #region Show / Hide

    public IEnumerator Show()
    {
        gameObject.SetActive(true);

        targetProgress = 0f;
        displayProgress = 0f;
        tipTimer = 0f;

        SetSpinnerActive(true);
        ShowRandomTip();

        canvasGroup.blocksRaycasts = true;   // 로딩 중 하위 UI 입력 차단
        canvasGroup.interactable = false;

        yield return Fade(0f, 1f);
    }


    public IEnumerator Hide()
    {
        yield return Fade(1f, 0f);

        canvasGroup.blocksRaycasts = false;
        gameObject.SetActive(false);
    }


    public void HideImmediate()
    {
        canvasGroup.alpha = 0f;
        canvasGroup.blocksRaycasts = false;
        gameObject.SetActive(false);
    }


    private IEnumerator Fade(float from, float to)
    {
        canvasGroup.alpha = from;

        if (fadeDuration <= 0f)
        {
            canvasGroup.alpha = to;
            yield break;
        }

        float elapsed = 0f;

        while (elapsed < fadeDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            canvasGroup.alpha = Mathf.Lerp(from, to, elapsed / fadeDuration);
            yield return null;
        }

        canvasGroup.alpha = to;
    }

    #endregion


    #region Tip

    private void UpdateTip()
    {
        if (tipText == null || tips == null || tips.Length <= 1)
            return;

        tipTimer += Time.unscaledDeltaTime;

        if (tipTimer >= tipInterval)
        {
            tipTimer = 0f;
            ShowRandomTip();
        }
    }


    private void ShowRandomTip()
    {
        if (tipText == null || tips == null || tips.Length == 0)
            return;

        int index = Random.Range(0, tips.Length);

        // 같은 팁이 연속으로 나오지 않게 한 칸 밀어준다
        if (tips.Length > 1 && index == lastTipIndex)
            index = (index + 1) % tips.Length;

        lastTipIndex = index;
        tipText.text = tips[index];
    }

    #endregion
}