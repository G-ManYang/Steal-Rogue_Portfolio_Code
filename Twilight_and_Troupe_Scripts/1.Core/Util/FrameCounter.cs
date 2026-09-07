using UnityEngine;

// 작성자: 김형진

public class FrameCounter : MonoBehaviour
{
    private float deltaTime = 0f;

    [SerializeField] private int _size = 25;
    [SerializeField] private float _x = 30f;
    [SerializeField] private float _y = 30f;
    [SerializeField] private Color _color = Color.red;

    void Update()
    {
        deltaTime += (Time.unscaledDeltaTime - deltaTime) * 0.1f;
    }

    private void OnGUI()
    {
        GUIStyle style = new GUIStyle();

        Rect rect = new Rect(_x, _y, Screen.width, Screen.height);
        style.alignment = TextAnchor.UpperLeft;
        style.fontSize = _size;
        style.normal.textColor = _color;

        float ms = deltaTime * 1000f;
        float fps = 1.0f / deltaTime;
        string text = string.Format("{0:0.} FPS ({1:0.0} ms)", fps, ms);

        GUI.Label(rect, text, style);
    }
}