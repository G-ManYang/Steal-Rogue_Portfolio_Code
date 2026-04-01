using System.Collections;
using TMPro;
using UnityEngine;

public class MessageLog : MonoBehaviour
{
    public static MessageLog instance;
    private void Start()
    {
        instance= this;
    }
    [SerializeField] private GameObject message;
    [SerializeField] private TMP_Text text;
    Coroutine coroutine;

    public void SetMessage(string message)
    {
        text.text = message;
        if (coroutine != null) { StopCoroutine(coroutine); }
        coroutine = StartCoroutine(OnMessage());
    }

    IEnumerator OnMessage()
    {
        message.SetActive(true);
        if (Input.anyKeyDown)
        {
            message.SetActive(false);
        }
        yield return new WaitForSeconds(1);
        message.SetActive(false);
    }
}
