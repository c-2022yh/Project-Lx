using System.Collections;
using UnityEngine;

/// <summary>
/// 뱀 머리 묶음: 감지 칸에 플레이어가 들어오면 머리들을 차례로(interval 간격) 솟게 한다.
///   예: 머리 3개를 길 따라 늘어놓으면 플레이어 뒤를 쫓듯이 하나씩 솟는다.
///   followPlayer를 켜면 머리 순서를 플레이어가 있는 쪽에서 먼 쪽으로 바꾼다 (어느 쪽에서 와도 앞에서부터).
/// 구성: 이 물체 + 자식 Sense(PlayerSensor2D) + 자식 머리들(SerpentHead, 각자 sensor는 비움).
/// </summary>
public class SerpentHeadChain : MonoBehaviour
{
    public PlayerSensor2D sensor;
    public SerpentHead[] heads;
    [Tooltip("머리 사이 간격 (초)")]
    [Min(0f)] public float interval = 0.35f;
    [Tooltip("한 바퀴 끝난 뒤 다시 칠 수 있을 때까지 (초)")]
    [Min(0f)] public float rest = 1.2f;
    public bool followPlayer = true;
    public bool repeatWhileInside = true;

    private bool running;

    private void Awake()
    {
        if (sensor != null) sensor.Entered += p => Run(p);
    }

    public void Run(Transform player)
    {
        if (running || !isActiveAndEnabled || heads == null || heads.Length == 0) return;
        StartCoroutine(Sequence(player));
    }

    private IEnumerator Sequence(Transform player)
    {
        running = true;
        do
        {
            bool reverse = followPlayer && player != null && heads.Length > 1 && heads[0] != null && heads[heads.Length - 1] != null
                && Mathf.Abs(player.position.x - heads[heads.Length - 1].transform.position.x) < Mathf.Abs(player.position.x - heads[0].transform.position.x);
            for (int i = 0; i < heads.Length; i++)
            {
                SerpentHead h = heads[reverse ? heads.Length - 1 - i : i];
                if (h != null) h.Strike();
                if (i < heads.Length - 1) yield return new WaitForSeconds(interval);
            }
            // 모든 머리가 다시 숨을 때까지 기다린 뒤 쉰다
            while (!AllIdle()) yield return null;
            yield return new WaitForSeconds(rest);
            player = sensor != null ? sensor.Player : null;
        }
        while (repeatWhileInside && sensor != null && sensor.HasPlayer && isActiveAndEnabled);
        running = false;
    }

    private bool AllIdle()
    {
        foreach (SerpentHead h in heads) if (h != null && !h.IsIdle) return false;
        return true;
    }

    private void OnDisable() { running = false; }
}
