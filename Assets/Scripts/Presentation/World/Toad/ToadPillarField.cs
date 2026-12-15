using System.Collections;
using ProjectLx.PlayerRuntime;
using UnityEngine;

/// <summary>
/// 두꺼비 보스방 기둥 묶음. 기둥마다 배치(layouts)에 적힌 자리에서 천천히 오르내리고,
/// Shift(번호)를 부르면 기둥 전체가 새 배치로 한꺼번에 옮겨 간다 (두꺼비 착지 때).
///   - 자리(x, top)는 이 물체 기준 좌표. top = 기둥 윗면 높이.
///   - 높이 변화: top + swing × sin(시간 / period + phase). swingSpeed · swingScale로 한꺼번에 빠르기·폭을 바꾼다.
///   - 기둥 위에 선 플레이어는 기둥과 같이 옮겨 간다 (옆으로 · 위아래로).
///   - 마지막으로 밟은 기둥을 기억해서, 구덩이에 떨어지면 그 기둥 위로 돌려보낸다 (ToadPitFall).
/// 배치마다 자리 수는 기둥 수와 같아야 한다. 모자라면 그 기둥은 앞 배치 자리에 남는다.
/// </summary>
public class ToadPillarField : MonoBehaviour
{
    [System.Serializable]
    public class Slot
    {
        [Tooltip("기둥 가운데 x (이 물체 기준)")] public float x;
        [Tooltip("기둥 윗면 높이 (이 물체 기준)")] public float top = 8f;
        [Tooltip("오르내리는 폭 (위아래로 이만큼씩)")] [Min(0f)] public float swing = 1f;
        [Tooltip("한 번 오르내리는 데 걸리는 시간 (초)")] [Min(0.5f)] public float period = 4f;
        [Tooltip("시작 순서 (0~1). 기둥끼리 엇갈리게")] [Range(0f, 1f)] public float phase;
    }

    [System.Serializable]
    public class Layout
    {
        public string name = "배치";
        public Slot[] slots = new Slot[0];
    }

    public ToadPillar[] pillars = new ToadPillar[0];
    [Tooltip("번갈아 쓰는 배치. Shift 때 다음 번호로 넘어간다")]
    public Layout[] layouts = new Layout[0];
    [Min(0)] public int startLayout;

    [Header("높이 변화")]
    [Tooltip("오르내리는 빠르기 배수. 1이면 자리마다 적힌 period 그대로, 2면 두 배 빠르게, 0이면 멈춤")]
    [Min(0f)] public float swingSpeed = 1f;
    [Tooltip("오르내리는 폭 배수")]
    [Min(0f)] public float swingScale = 1f;

    [Header("재배치")]
    [Tooltip("새 배치로 옮겨 가는 시간 (초). 0이면 순간이동")]
    [Min(0f)] public float shiftSeconds = 0.3f;
    [Tooltip("예고 그림 진하기")]
    [Range(0f, 1f)] public float previewAlpha = 0.5f;
    [Tooltip("예고 그림이 깜빡이는 빠르기 (초마다 몇 번)")]
    [Min(0f)] public float previewBlinkRate = 6f;

    [Header("구덩이에 떨어졌을 때")]
    [Tooltip("아직 기둥을 밟은 적이 없을 때 돌아갈 자리")]
    public Transform fallbackReturn;
    [Tooltip("돌아올 때 기둥 윗면에서 얼마나 위에 놓을지")]
    [Min(0f)] public float returnLift = 1.4f;

    public int Current { get; private set; }
    public ToadPillar LastStood { get; private set; }
    public int Count => layouts != null ? layouts.Length : 0;

    private int previous;
    private float clock;
    private float shiftT = 1f;
    private PlayerActor player;

    private void Awake()
    {
        Current = previous = Count > 0 ? Mathf.Clamp(startLayout, 0, Count - 1) : 0;
        for (int i = 0; i < pillars.Length; i++)
        {
            if (pillars[i] == null) continue;
            Vector2 p = Evaluate(i);
            pillars[i].transform.position = p;
        }
    }

    /// <summary>다음 배치 번호 (끝이면 처음으로).</summary>
    public int Next => Count > 0 ? (Current + 1) % Count : 0;

    /// <summary>배치를 바꾼다. 기둥이 shiftSeconds 동안 새 자리로 옮겨 간다.</summary>
    public void Shift(int index)
    {
        if (Count == 0) return;
        previous = Current;
        Current = Mathf.Clamp(index, 0, Count - 1);
        shiftT = shiftSeconds > 0f ? 0f : 1f;
        HideGhosts();
    }

    /// <summary>seconds 동안 index 배치 자리에 예고 그림을 깜빡인다.</summary>
    public IEnumerator Preview(int index, float seconds)
    {
        if (Count == 0) yield break;
        Layout l = layouts[Mathf.Clamp(index, 0, Count - 1)];
        for (float t = 0f; t < seconds; t += Time.deltaTime)
        {
            float a = previewBlinkRate > 0f && Mathf.Repeat(t * previewBlinkRate, 1f) >= 0.5f ? 0.45f : 1f;
            for (int i = 0; i < pillars.Length && i < l.slots.Length; i++)
                if (pillars[i] != null) pillars[i].ShowGhost(Base(l.slots[i]), previewAlpha * a);
            yield return null;
        }
        HideGhosts();
    }

    public void HideGhosts()
    {
        foreach (var p in pillars) if (p != null) p.ShowGhost(Vector2.zero, 0f);
    }

    /// <summary>구덩이에 떨어진 플레이어를 놓을 자리: 마지막으로 밟은 기둥의 (옮겨 갈) 윗면 위.</summary>
    public Vector2 ReturnPoint()
    {
        int i = LastStood != null ? System.Array.IndexOf(pillars, LastStood) : -1;
        if (i < 0) return fallbackReturn != null ? (Vector2)fallbackReturn.position : (Vector2)transform.position;
        Slot s = SlotOf(Current, i) ?? SlotOf(previous, i);
        Vector2 top = s != null ? Swing(s) : LastStood.Top;
        return top + Vector2.up * returnLift;
    }

    private void FixedUpdate()
    {
        float dt = Time.fixedDeltaTime;
        clock += dt * swingSpeed;
        if (shiftT < 1f) shiftT = Mathf.Min(1f, shiftT + dt / Mathf.Max(0.01f, shiftSeconds));

        ToadPillar ride = StandingOn();
        Vector2 carry = Vector2.zero;
        for (int i = 0; i < pillars.Length; i++)
        {
            ToadPillar p = pillars[i];
            if (p == null || p.Body == null) continue;
            Vector2 next = Evaluate(i);
            if (p == ride) carry = next - p.Body.position;
            p.Body.MovePosition(next);
        }

        if (ride == null) return;
        LastStood = ride;
        Rigidbody2D rb = player.rb;
        if (rb == null || carry == Vector2.zero) return;
        // 옆으로 · 위로는 같이 옮기고, 아래로는 떨어지는 빠르기를 기둥에 맞춘다 (기둥 속으로 파묻히지 않게)
        Vector2 pos = rb.position;
        pos.x += carry.x;
        if (carry.y > 0f) pos.y += carry.y;
        rb.position = pos;
        if (carry.y < 0f)
        {
            Vector2 v = rb.linearVelocity;
            v.y = Mathf.Min(v.y, carry.y / dt);
            rb.linearVelocity = v;
        }
    }

    private ToadPillar StandingOn()
    {
        if (player == null) player = FindFirstObjectByType<PlayerActor>();
        if (player == null || !player.isGrounded) return null;
        if (!player.TryGetGroundSupport(out Collider2D ground, out _ ) || ground == null) return null;
        ToadPillar p = ground.GetComponentInParent<ToadPillar>();
        return p != null && System.Array.IndexOf(pillars, p) >= 0 ? p : null;
    }

    private Slot SlotOf(int layout, int i)
    {
        if (layout < 0 || layout >= Count) return null;
        Slot[] s = layouts[layout].slots;
        return s != null && i < s.Length ? s[i] : null;
    }

    private Vector2 Origin => transform.position;

    private Vector2 Base(Slot s) => Origin + new Vector2(s.x, s.top);

    private Vector2 Swing(Slot s)
    {
        float k = Mathf.Sin((clock / Mathf.Max(0.5f, s.period) + s.phase) * Mathf.PI * 2f);
        return Base(s) + Vector2.up * (s.swing * swingScale * k);
    }

    private Vector2 Evaluate(int i)
    {
        Slot to = SlotOf(Current, i);
        Slot from = SlotOf(previous, i);
        if (to == null) to = from;
        if (to == null) return pillars[i] != null ? pillars[i].Top : Origin;
        if (shiftT >= 1f || from == null) return Swing(to);
        float s = shiftT * shiftT * (3f - 2f * shiftT);
        return Vector2.Lerp(Swing(from), Swing(to), s);
    }

    private void OnValidate()
    {
        if (layouts == null) return;
        foreach (var l in layouts)
            if (l != null && l.slots != null && pillars != null && l.slots.Length != pillars.Length)
                Debug.LogWarning($"[두꺼비 기둥] 배치 '{l.name}'의 자리 수({l.slots.Length})가 기둥 수({pillars.Length})와 달라요.", this);
    }

    private void OnDrawGizmosSelected()
    {
        if (layouts == null) return;
        Color[] colors = { new Color(0.3f, 0.9f, 1f), new Color(1f, 0.7f, 0.2f), new Color(0.8f, 0.4f, 1f) };
        for (int l = 0; l < layouts.Length; l++)
        {
            if (layouts[l] == null || layouts[l].slots == null) continue;
            Gizmos.color = colors[l % colors.Length];
            float w = pillars != null && pillars.Length > 0 && pillars[0] != null ? pillars[0].width : 2f;
            foreach (var s in layouts[l].slots)
            {
                Vector2 b = Base(s);
                Gizmos.DrawWireCube(b + Vector2.down * 0.05f, new Vector3(w, 0.1f + l * 0.1f, 0f));
                Gizmos.DrawLine(b + Vector2.down * s.swing, b + Vector2.up * s.swing);
            }
        }
    }
}
