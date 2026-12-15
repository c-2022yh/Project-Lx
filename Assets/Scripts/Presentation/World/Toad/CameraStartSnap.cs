using System.Collections;
using ProjectLx.PlayerRuntime;
using Unity.Cinemachine;
using UnityEngine;

/// <summary>
/// 씬이 시작될 때 카메라가 미끄러져 오지 않고 첫 프레임부터 캐릭터를 비추게 한다.
///   - 캐릭터가 서 있는 방의 카메라 범위(RoomCameraZone)를 바로 쓴다.
///   - 처음 holdSeconds 동안은 카메라 따라가기의 늦춤(damping)을 끈다.
///   - screenY로 캐릭터가 화면 어디에 올지 정한다 (0 = 가운데, +0.5 = 아래 끝, 아래 3분의 1 ≈ 0.17).
/// </summary>
public class CameraStartSnap : MonoBehaviour
{
    [Tooltip("처음 이 시간(초) 동안 카메라가 늦게 따라오지 않고 바로 붙는다")]
    [Min(0f)] public float holdSeconds = 0.5f;
    [Tooltip("screenY를 카메라에 적용할지")]
    public bool applyScreenY = true;
    [Tooltip("캐릭터가 화면에 오는 높이. 0 = 가운데, +0.5 = 아래 끝. 아래 3분의 1 ≈ 0.17")]
    [Range(-0.45f, 0.45f)] public float screenY = 0.17f;

    private IEnumerator Start()
    {
        PlayerActor player = null;
        for (int i = 0; i < 60 && player == null; i++)
        {
            player = FindAnyObjectByType<PlayerActor>();
            if (player == null) yield return null;
        }
        if (player == null) yield break;

        CinemachineCamera cam = FindAnyObjectByType<CinemachineCamera>();
        if (cam == null) yield break;

        if (applyScreenY)
        {
            var composer = cam.GetComponent<CinemachinePositionComposer>();
            if (composer != null)
            {
                var c = composer.Composition;
                c.ScreenPosition.y = screenY;
                composer.Composition = c;
            }
        }

        RoomCameraZone.EnterAt(player.transform.position);
        cam.Follow = player.transform;

        float until = Time.unscaledTime + holdSeconds;
        do
        {
            cam.PreviousStateIsValid = false;
            yield return null;
        }
        while (Time.unscaledTime < until);
    }
}
