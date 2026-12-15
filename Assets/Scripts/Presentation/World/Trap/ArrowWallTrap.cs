using System.Collections;
using ProjectLx.PlayerRuntime;
using UnityEngine;

/// <summary>
/// 벽에 붙은 화살 장치. 플레이어가 반경(radius) 안에 들어오고 벽에 가리지 않으면
///   1) 조준: aimSeconds 동안 조준선이 플레이어를 따라간다.
///   2) 멈춤: lockSeconds 동안 방향이 굳고 조준선이 깜빡인다 (이때 대시 · 점프로 피한다).
///   3) 쏘기: 화살이 arrowSpeed로 날아간다. 그 뒤 cooldownSeconds 동안 쉰다.
/// 장치 앞쪽(transform.right, 벽에서 나오는 쪽)을 가운데로 maxAngle 안쪽만 겨눈다.
/// 구성: muzzle(화살이 나오는 곳, 벽보다 조금 앞), aimLine(조준선 그림. 가운데 기준점 · Sliced, 오른쪽을 향한 선),
///   arrowTemplate(꺼 둔 화살 복제 원본, TrapArrow 포함).
/// </summary>
public class ArrowWallTrap : MonoBehaviour
{
    public Transform muzzle;
    [Tooltip("조준선 그림 (가운데 기준점, Sliced, 오른쪽을 향한 선)")]
    public SpriteRenderer aimLine;
    [Tooltip("꺼 둔 화살 복제 원본")]
    public TrapArrow arrowTemplate;

    [Header("감지")]
    [Tooltip("이 거리 안에 들어오면 조준한다")]
    [Min(0.5f)] public float radius = 9f;
    [Tooltip("장치 앞쪽에서 위아래로 몇 도까지 겨누는지")]
    [Range(5f, 90f)] public float maxAngle = 70f;
    [Tooltip("시야와 화살을 막는 레이어 (보통 Ground)")]
    public LayerMask blockers;

    [Header("조준")]
    [Tooltip("조준선이 플레이어를 따라가는 시간 (초)")]
    [Min(0f)] public float aimSeconds = 0.9f;
    [Tooltip("방향이 굳은 뒤 쏘기 전까지 (초). 피할 틈")]
    [Min(0f)] public float lockSeconds = 0.3f;
    [Tooltip("쏜 뒤 다시 조준하기까지 (초)")]
    [Min(0f)] public float cooldownSeconds = 1.8f;
    [Min(0.02f)] public float lineWidth = 0.15f;
    [Range(0f, 1f)] public float lineAlpha = 0.6f;
    [Tooltip("방향이 굳은 뒤 조준선이 깜빡이는 빠르기 (초마다 몇 번)")]
    [Min(0f)] public float blinkRate = 12f;

    [Header("화살")]
    [Tooltip("화살 빠르기 (칸/초). 플레이어 달리기는 10")]
    [Min(0.5f)] public float arrowSpeed = 6f;
    [Min(0f)] public float damage = 10f;
    [Tooltip("화살이 날아가는 최대 거리")]
    [Min(1f)] public float arrowRange = 24f;

    [Header("소리")]
    public SoundCue aimSound = new SoundCue();
    public SoundCue fireSound = new SoundCue();

    private PlayerActor player;
    private Color lineColor = Color.white;

    private void Awake()
    {
        if (blockers.value == 0) blockers = LayerMask.GetMask("Ground");
        if (aimLine != null) { lineColor = aimLine.color; aimLine.enabled = false; }
        if (arrowTemplate != null) arrowTemplate.gameObject.SetActive(false);
    }

    private void OnEnable() => StartCoroutine(Run());

    private void OnDisable()
    {
        if (aimLine != null) aimLine.enabled = false;
    }

    private Vector2 Muzzle => muzzle != null ? (Vector2)muzzle.position : (Vector2)transform.position;

    private IEnumerator Run()
    {
        while (true)
        {
            yield return null;
            if (!See(out Vector2 at)) continue;

            GameAudio.Play(aimSound, Muzzle);
            Vector2 dir = (at - Muzzle).normalized;
            bool lost = false;
            for (float t = 0f; t < aimSeconds; t += Time.deltaTime)
            {
                if (!See(out at)) { lost = true; break; }
                dir = (at - Muzzle).normalized;
                Draw(dir, lineAlpha);
                yield return null;
            }
            if (lost) { Hide(); continue; }

            for (float t = 0f; t < lockSeconds; t += Time.deltaTime)
            {
                bool on = blinkRate <= 0f || Mathf.Repeat(t * blinkRate, 1f) < 0.5f;
                Draw(dir, on ? 1f : lineAlpha * 0.35f);
                yield return null;
            }
            Hide();
            Fire(dir);
            yield return new WaitForSeconds(cooldownSeconds);
        }
    }

    /// <summary>플레이어가 반경 · 각도 안에 있고 벽에 가리지 않으면 그 가운데 자리.</summary>
    private bool See(out Vector2 at)
    {
        at = default;
        if (player == null) player = FindFirstObjectByType<PlayerActor>();
        if (player == null || !player.isActiveAndEnabled) return false;
        var hp = player.GetComponent<PlayerHealthComponent>();
        if (hp != null && hp.IsDead) return false;

        Collider2D c = player.GetComponent<Collider2D>();
        at = c != null ? (Vector2)c.bounds.center : (Vector2)player.transform.position;
        Vector2 to = at - Muzzle;
        if (to.sqrMagnitude > radius * radius) return false;
        if (Vector2.Angle(transform.right, to) > maxAngle) return false;
        RaycastHit2D wall = Physics2D.Linecast(Muzzle, at, blockers);
        return wall.collider == null || wall.collider.isTrigger;
    }

    private void Draw(Vector2 dir, float alpha)
    {
        if (aimLine == null) return;
        float len = arrowRange;
        RaycastHit2D wall = Physics2D.Raycast(Muzzle, dir, arrowRange, blockers);
        if (wall.collider != null && !wall.collider.isTrigger) len = wall.distance;
        len = Mathf.Max(0.1f, len);
        aimLine.drawMode = SpriteDrawMode.Sliced;
        aimLine.size = new Vector2(len, lineWidth);
        Vector2 mid = Muzzle + dir * len * 0.5f;
        aimLine.transform.position = new Vector3(mid.x, mid.y, aimLine.transform.position.z);
        aimLine.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg);
        aimLine.enabled = true;
        Color col = lineColor; col.a *= alpha; aimLine.color = col;
    }

    private void Hide() { if (aimLine != null) aimLine.enabled = false; }

    private void Fire(Vector2 dir)
    {
        if (arrowTemplate == null) return;
        GameAudio.Play(fireSound, Muzzle);
        TrapArrow a = Instantiate(arrowTemplate, Muzzle, Quaternion.identity, transform);
        a.name = "화살 (날아가는 중)";
        a.Launch(dir * arrowSpeed, damage, arrowRange, blockers);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.5f, 0.2f, 0.8f);
        Gizmos.DrawWireSphere(Muzzle, radius);
        Vector3 m = Muzzle;
        Gizmos.DrawLine(m, m + Quaternion.Euler(0f, 0f, maxAngle) * transform.right * radius);
        Gizmos.DrawLine(m, m + Quaternion.Euler(0f, 0f, -maxAngle) * transform.right * radius);
    }
}
