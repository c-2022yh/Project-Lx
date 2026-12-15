using System.Collections;
using ProjectLx.PlayerRuntime;
using UnityEngine;

/// <summary>
/// 두꺼비 혀 공격 (임시). 입(mouth)에서 플레이어 쪽으로 곧은 띠 모양 범위를 보여 주고, 잠깐 뒤 그 범위를 친다.
///   1) 조준: aimSeconds 동안 범위 표시가 플레이어를 따라간다 (옅게).
///   2) 멈춤: lockSeconds 동안 방향이 굳고 깜빡인다 (이때 피한다).
///   3) 치기: strikeSeconds 동안 범위가 진해지고, 그 안에 있으면 피해.
/// range 그림은 가운데 기준점 · Sliced, 오른쪽을 향하게 그린 띠. 길이 length × 폭 width로 늘린다.
/// 두꺼비 순서는 ToadBossBrain이 정한다 (Lash를 부른다).
/// </summary>
public class ToadTongueAttack : MonoBehaviour
{
    public Transform mouth;
    [Tooltip("혀 범위 표시 (가운데 기준점, Sliced, 오른쪽을 향한 띠)")]
    public SpriteRenderer range;

    [Min(1f)] public float length = 24f;
    [Min(0.2f)] public float width = 1.6f;
    [Tooltip("플레이어를 따라 조준하는 시간 (초)")]
    [Min(0f)] public float aimSeconds = 0.55f;
    [Tooltip("방향이 굳은 뒤 치기 전까지 (초). 피할 틈")]
    [Min(0f)] public float lockSeconds = 0.35f;
    [Tooltip("혀가 뻗어 있는 시간 (초)")]
    [Min(0.02f)] public float strikeSeconds = 0.25f;
    [Min(0f)] public float damage = 20f;

    [Header("표시")]
    [Range(0f, 1f)] public float aimAlpha = 0.3f;
    [Tooltip("방향이 굳은 뒤 깜빡이는 빠르기 (초마다 몇 번)")]
    [Min(0f)] public float blinkRate = 10f;
    public SoundCue aimSound = new SoundCue();
    public SoundCue strikeSound = new SoundCue();

    public bool Busy { get; private set; }

    private Color baseColor = Color.white;
    private Vector2 dir = Vector2.right;

    private void Awake()
    {
        if (range != null) { baseColor = range.color; range.enabled = false; }
    }

    private void OnDisable()
    {
        Busy = false;
        if (range != null) range.enabled = false;
    }

    /// <summary>혀 한 번. timeScale &lt; 1이면 조준·멈춤 시간을 그만큼 줄인다 (연속 공격용).</summary>
    public IEnumerator Lash(PlayerActor target, float timeScale = 1f)
    {
        if (mouth == null || range == null || target == null) yield break;
        Busy = true;
        GameAudio.Play(aimSound, mouth.position);

        for (float t = 0f, end = aimSeconds * timeScale; t < end; t += Time.deltaTime)
        {
            Aim(target);
            Show(aimAlpha);
            yield return null;
        }
        Aim(target);
        for (float t = 0f, end = lockSeconds * timeScale; t < end; t += Time.deltaTime)
        {
            bool on = blinkRate <= 0f || Mathf.Repeat(t * blinkRate, 1f) < 0.5f;
            Show(on ? Mathf.Min(1f, aimAlpha * 2f) : aimAlpha * 0.5f);
            yield return null;
        }

        GameAudio.Play(strikeSound, mouth.position);
        bool hit = false;
        for (float t = 0f; t < strikeSeconds; t += Time.deltaTime)
        {
            Show(1f);
            if (!hit) hit = Hit();
            yield return null;
        }
        range.enabled = false;
        Busy = false;
    }

    private void Aim(PlayerActor target)
    {
        Vector2 from = mouth.position;
        Vector2 to = target.transform.position;
        Collider2D c = target.GetComponent<Collider2D>();
        if (c != null) to = c.bounds.center;
        Vector2 d = to - from;
        if (d.sqrMagnitude > 0.01f) dir = d.normalized;
        Place();
    }

    private void Place()
    {
        range.drawMode = SpriteDrawMode.Sliced;
        range.size = new Vector2(length, width);
        Vector2 from = mouth.position;
        range.transform.position = new Vector3(from.x + dir.x * length * 0.5f, from.y + dir.y * length * 0.5f, range.transform.position.z);
        range.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg);
    }

    private void Show(float alpha)
    {
        range.enabled = true;
        Color c = baseColor; c.a *= alpha; range.color = c;
    }

    private readonly System.Collections.Generic.List<Collider2D> hits = new System.Collections.Generic.List<Collider2D>();

    private bool Hit()
    {
        Vector2 center = (Vector2)mouth.position + dir * length * 0.5f;
        float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
        var filter = new ContactFilter2D();
        filter.NoFilter();
        Physics2D.OverlapBox(center, new Vector2(length, width), angle, filter, hits);
        for (int i = 0; i < hits.Count; i++)
        {
            var hp = hits[i] != null ? hits[i].GetComponentInParent<PlayerHealthComponent>() : null;
            if (hp == null || hp.IsDead) continue;
            if (damage > 0f) hp.TakeDamage(damage, (Vector2)mouth.position);
            return true;
        }
        return false;
    }
}
