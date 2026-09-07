using UnityEngine;
using UnityEngine.UI;
using System.Collections;
using UnityEngine.EventSystems;

public class ScrollSnapToPlayer : MonoBehaviour
{
    public ScrollRect scrollRect; // ScrollRect 컴포넌트
    public float snapSpeed = 10f; // 스무스하게 이동할 속도
    public GameObject playerObject; // 플레이어 오브젝트

    private RectTransform content; // ScrollRect의 content
    private bool isDragging = false; // 드래그 상태를 체크
    private Coroutine snapCoroutine;

    void Start()
    {
        content = scrollRect.content;
        scrollRect.onValueChanged.AddListener(OnScroll);

        // EndDrag 이벤트 추가
        EventTrigger trigger = scrollRect.gameObject.AddComponent<EventTrigger>();
        var endDrag = new EventTrigger.Entry();
        endDrag.eventID = EventTriggerType.EndDrag;
        endDrag.callback.AddListener((data) => { OnEndDrag(); });
        trigger.triggers.Add(endDrag);
    }

    void OnScroll(Vector2 position)
    {
        if (!isDragging && scrollRect.velocity.magnitude > 0)
        {
            isDragging = true;
        }
    }

    public void OnEndDrag()
    {
        isDragging = false;

        if (snapCoroutine != null)
        {
            StopCoroutine(snapCoroutine);
        }
        snapCoroutine = StartCoroutine(SnapToPlayer());
    }

    IEnumerator SnapToPlayer()
    {
        // 플레이어 오브젝트의 RectTransform 가져오기
        RectTransform playerRect = playerObject.GetComponent<RectTransform>();

        // Content의 anchoredPosition 계산
        Vector2 startPosition = content.anchoredPosition;
        Vector2 endPosition = -playerRect.anchoredPosition;

        float elapsedTime = 0f;
        while (elapsedTime < 1f)
        {
            content.anchoredPosition = Vector2.Lerp(startPosition, endPosition, elapsedTime * snapSpeed);
            elapsedTime += Time.deltaTime;
            yield return null;
        }

        // 최종 위치를 정확히 설정
        content.anchoredPosition = endPosition;
    }
}
