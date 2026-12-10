using Unity.Cinemachine;
using UnityEngine;

/// <summary>
/// CinemachineCamera에 붙어서 CameraPunch의 줌 펀치를 렌즈 크기에 곱한다(그릴 때만).
/// CameraPunch가 알아서 붙이므로 직접 붙일 필요는 없다.
/// </summary>
[AddComponentMenu("")]
public class CameraPunchExtension : CinemachineExtension
{
    protected override void PostPipelineStageCallback(
        CinemachineVirtualCameraBase vcam, CinemachineCore.Stage stage, ref CameraState state, float deltaTime)
    {
        if (stage != CinemachineCore.Stage.Finalize) return;
        if (!Application.isPlaying) return;
        float p = CameraPunch.Current;
        if (p == 0f) return;
        state.Lens.OrthographicSize *= 1f - p;
        state.Lens.FieldOfView *= 1f - p;
    }
}
