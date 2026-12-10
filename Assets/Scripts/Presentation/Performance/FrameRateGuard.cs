using UnityEngine;

/// <summary>
/// 타이틀을 거치지 않고 씬을 바로 Play 해도 게임 설정(프레임 제한 60 · VSync)이 적용되게 한다.
/// 원래는 타이틀 화면에서만 GameSettings.LoadAndApply()를 불러서, 테스트 씬을 바로 켜면 프레임 제한이 없었다.
/// (타이틀에서 한 번 더 불려도 같은 값이라 문제없다.)
/// </summary>
public static class FrameRateGuard
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Apply() => GameSettings.LoadAndApply();
}
