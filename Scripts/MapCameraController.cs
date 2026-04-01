using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 화면을 찍는 카메라에 붙착
/// </summary>

public class MapCameraController : MonoBehaviour
{
    private float maxSize = 10f;  // 최대 화면 사이즈
    private float minSize = 5.5f;  // 최소 화면 사이즈
    public float speed = 10f;   // 확대 축소 속도

    public ScrollRect scrollRect;   // 맵 콘텐츠를 스크롤링할 ScrollRect

    public bool isDoZoom = true;

    private Camera camera;

    public void SetMaxSize(float maxSize)
    {
        this.maxSize = maxSize;
    }
    public void SetMinSize(float minSize)
    {
        this.minSize = minSize;
    }


    private void Start()
    {
        camera = GetComponent<Camera>();
    }


    private void Update()
    {
        if(isDoZoom)
        {
            // 마우스 휠로 화면 확대 축소
            ZoomWheel();

            // 모바일 화면 터치를 통한 확대 축소
            ZoomTuch();
        }
    }


    private void ZoomTuch()
    {
        // 두 손가락으로 터치했을 때
        if (Input.touchCount == 2)
        {
            // 두손가락 터치시 스크롤링 안되게 막기
            scrollRect.horizontal = false;  
            scrollRect.vertical = false;

            Touch touchZero = Input.GetTouch(0);
            Touch touchOne = Input.GetTouch(1);

            Vector2 touchZeroPrevPos = touchZero.position - touchZero.deltaPosition;
            Vector2 touchOnePrevPos = touchOne.position - touchOne.deltaPosition;

            float prevTouchDeltaMag = (touchZeroPrevPos - touchOnePrevPos).magnitude;
            float touchDeltaMag = (touchZero.position - touchOne.position).magnitude;

            float deltaMagnitudeDiff = prevTouchDeltaMag - touchDeltaMag;

            // 최대 줌 인
            if (camera.orthographicSize <= minSize && deltaMagnitudeDiff < 0)
            {
                camera.orthographicSize = minSize;
            }

            // 최대 줌 아웃
            else if (camera.orthographicSize >= maxSize && deltaMagnitudeDiff > 0)
            {
                camera.orthographicSize = maxSize;
            }
            else
            {
                camera.orthographicSize += deltaMagnitudeDiff * speed / 1000;
                camera.orthographicSize = Mathf.Max(camera.orthographicSize, 0.1f);
            }

        }
        else
        {
            // 두손가락으로 터치하지 않았을 경우 스크롤링 되게하기
            scrollRect.horizontal = true;
            scrollRect.vertical = true;
        }
    }


    private void ZoomWheel()
    {
        float scroll = Input.GetAxis("Mouse ScrollWheel") * speed;

        // 최대 줌
        if (camera.orthographicSize <= 5.5f && scroll > 0)
        {
            camera.orthographicSize = 5.5f;
        }
        // 최대 줌 아웃
        else if (camera.orthographicSize >= maxSize && scroll < 0)
        {
            camera.orthographicSize = maxSize;
        }
        else
        {
            camera.orthographicSize -= scroll;
        }
    }
}
