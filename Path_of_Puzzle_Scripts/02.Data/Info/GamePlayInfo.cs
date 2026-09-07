// 작성자: 김형진
public class GamePlayInfo
{
    public float realPlayTime; // 실제 플레이 시간 (초)
    public string allDataHash; // 플레이 중 수집된 모든 데이터의 해시값 (런 종료 시점)

    public float masterVolume;
    public float bgmVolume;
    public float sfxVolume;

    public void UpdateRealPlayTime(float deltaTime)
    {
        realPlayTime += deltaTime;
    }

    public void SetMasterVolume(float volume)
    {
        masterVolume = volume;
    }

    public void SetBGMVolume(float volume)
    {
        bgmVolume = volume;
    }

    public void SetSFXVolume(float volume)
    {
        sfxVolume = volume;
    }
}
