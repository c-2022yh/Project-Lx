using UnityEngine;

/// <summary>
/// 두꺼비 보스방 기둥 하나. 어디로 움직일지는 ToadPillarField가 정하고, 이 컴포넌트는 몸(충돌체)과 그림, 예고 그림만 맡는다.
/// 기준점(이 물체 자리)은 기둥 윗면 가운데. 몸과 그림은 아래로 length만큼 내려간다 (아래쪽은 구덩이 밑에 묻힌다).
/// 구성: Rigidbody2D(Kinematic) + BoxCollider2D (Ground 레이어), art(기둥 그림, Sliced), ghost(다음 배치 예고 그림. 기둥 밖에 둔다).
/// </summary>
[RequireComponent(typeof(Rigidbody2D), typeof(BoxCollider2D))]
public class ToadPillar : MonoBehaviour
{
    [Min(0.5f)] public float width = 2f;
    [Tooltip("윗면에서 아래로 내려가는 길이. 가장 높이 올라가도 아래 끝이 구덩이 밑에 묻히게")]
    [Min(1f)] public float length = 26f;
    [Tooltip("기둥 그림 (가운데 기준점, Sliced)")]
    public SpriteRenderer art;
    [Tooltip("다음 배치 자리를 미리 보여 주는 그림. 기둥과 따로 움직이므로 기둥 밖에 둔다")]
    public SpriteRenderer ghost;

    public Rigidbody2D Body { get; private set; }

    /// <summary>지금 윗면 가운데 자리.</summary>
    public Vector2 Top => Body != null ? Body.position : (Vector2)transform.position;

    private Color ghostColor = Color.white;

    private void Awake()
    {
        Body = GetComponent<Rigidbody2D>();
        Body.bodyType = RigidbodyType2D.Kinematic;
        Body.interpolation = RigidbodyInterpolation2D.Interpolate;
        Fit();
        if (ghost != null) { ghostColor = ghost.color; ghost.enabled = false; }
    }

    /// <summary>width · length에 맞춰 충돌체와 그림 크기를 맞춘다.</summary>
    public void Fit()
    {
        var box = GetComponent<BoxCollider2D>();
        box.size = new Vector2(width, length);
        box.offset = new Vector2(0f, -length * 0.5f);
        if (art != null)
        {
            art.drawMode = SpriteDrawMode.Sliced;
            art.size = new Vector2(width, length);
            art.transform.localPosition = new Vector3(0f, -length * 0.5f, 0f);
        }
        if (ghost != null)
        {
            ghost.drawMode = SpriteDrawMode.Sliced;
            ghost.size = new Vector2(width, length);
        }
    }

    /// <summary>예고 그림을 top(윗면 가운데) 자리에 alpha 진하기로 보인다. alpha 0이면 숨긴다.</summary>
    public void ShowGhost(Vector2 top, float alpha)
    {
        if (ghost == null) return;
        ghost.enabled = alpha > 0f;
        if (!ghost.enabled) return;
        ghost.transform.position = new Vector3(top.x, top.y - length * 0.5f, ghost.transform.position.z);
        Color c = ghostColor; c.a *= alpha; ghost.color = c;
    }
}
