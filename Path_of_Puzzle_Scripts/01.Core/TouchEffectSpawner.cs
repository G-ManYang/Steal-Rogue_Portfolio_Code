using UnityEngine;
using UnityEngine.UI;
using DG.Tweening;
using System.Collections.Generic;

// 작성자: 김형진

public class TouchEffectSpawner : MonoBehaviour
{
    [SerializeField] private GameObject effectPrefab;
    [SerializeField] private Canvas canvas;
    [SerializeField] private int poolSize = 10;

    [Header("이펙트 설정")]
    [SerializeField] private float startScale = 0.3f;
    [SerializeField] private float endScale = 1.5f;
    [SerializeField] private float startAlpha = 0.6f;
    [SerializeField] private float duration = 0.4f;

    private Queue<GameObject> pool = new Queue<GameObject>();

    void Awake()
    {
        for (int i = 0; i < poolSize; i++)
        {
            GameObject obj = Instantiate(effectPrefab, canvas.transform);
            obj.SetActive(false);
            pool.Enqueue(obj);
        }
    }

    void Update()
    {
#if UNITY_EDITOR || UNITY_STANDALONE_WIN
        if (Input.GetMouseButtonDown(0))
            SpawnEffect(Input.mousePosition);
#else
    foreach (Touch touch in Input.touches)
    {
        if (touch.phase == TouchPhase.Began)
            SpawnEffect(touch.position);
    }
#endif
    }

    void SpawnEffect(Vector2 screenPos)
    {
        GameObject effect = GetFromPool();

        RectTransform rt = effect.GetComponent<RectTransform>();
        Image img = effect.GetComponent<Image>();

        rt.position = screenPos;
        rt.localScale = Vector3.one * startScale;

        Color c = img.color;
        c.a = startAlpha;
        img.color = c;

        effect.SetActive(true);

        Sequence seq = DOTween.Sequence();
        seq.SetUpdate(true); // true = ignoreTimeScale
        seq.Join(rt.DOScale(endScale, duration).SetEase(Ease.OutQuad));
        seq.Join(img.DOFade(0f, duration).SetEase(Ease.InCubic));
        seq.OnComplete(() => ReturnToPool(effect));
    }

    GameObject GetFromPool()
    {
        // 풀이 비어있으면 새로 생성
        if (pool.Count == 0)
        {
            GameObject obj = Instantiate(effectPrefab, canvas.transform);
            return obj;
        }

        return pool.Dequeue();
    }

    void ReturnToPool(GameObject obj)
    {
        obj.SetActive(false);
        pool.Enqueue(obj);
    }
}