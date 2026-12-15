using UnityEngine;

/// <summary>
/// 화면 안에 보이는지 확인하는 도우미. 꺼져 있는 렌더러도 확인할 수 있어서(isVisible과 달리)
/// 잠깐씩만 나타나는 효과(물기둥 등)를 화면 밖에서 멈출 때 쓴다. 카메라 범위는 한 프레임에 한 번만 계산한다.
/// </summary>
public static class OnScreen
{
    private static readonly Plane[] planes = new Plane[6];
    private static int frame = -1;
    private static bool hasCamera;

    /// <summary>bounds가 주 카메라에 (margin칸 여유를 두고) 걸치면 true. 카메라가 없으면 늘 true.</summary>
    public static bool Check(Bounds bounds, float margin = 2f)
    {
        if (frame != Time.frameCount)
        {
            frame = Time.frameCount;
            Camera cam = Camera.main;
            hasCamera = cam != null;
            if (hasCamera) GeometryUtility.CalculateFrustumPlanes(cam, planes);
        }
        if (!hasCamera) return true;
        bounds.Expand(new Vector3(margin * 2f, margin * 2f, 1000f));   // 2D라서 깊이는 넉넉하게
        return GeometryUtility.TestPlanesAABB(planes, bounds);
    }
}
