using System.Collections;
using UnityEngine;

/// <summary>
/// 씬 오브젝트에 붙여서 베기 연출(SlashFlash)을 부르는 컴포넌트.
/// 버튼·UnityEvent·타임라인 신호 등에서 Play()를 부르면 된다.
/// settings를 비우면 기본 설정(Resources/Story/Fx/SlashFlashSettings)을 쓴다.
/// </summary>
public class SlashFlashCue : MonoBehaviour
{
    [Tooltip("이 장면만의 설정. 비우면 기본 설정")]
    public SlashFlashSettings settings;

    public bool IsPlaying { get; private set; }

    public void Play()
    {
        if (!IsPlaying) StartCoroutine(Run());
    }

    /// <summary>코루틴 안에서 끝날 때까지 기다리며 부를 때</summary>
    public IEnumerator PlayAndWait()
    {
        IsPlaying = true;
        yield return SlashFlash.Play(settings);
        IsPlaying = false;
    }

    private IEnumerator Run() => PlayAndWait();
}
