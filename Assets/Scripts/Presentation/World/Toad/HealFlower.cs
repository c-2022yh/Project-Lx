using UnityEngine;

/// <summary>
/// 체력 회복 꽃. 닿으면 체력을 채우고 시든다 (그 판에서 한 번, 씬을 다시 들어오면 다시 핀다).
/// 플레이어 코드는 건드리지 않고 체력 컴포넌트의 Heal만 부른다.
/// 구성: Trigger + bloom(핀 그림) · wilted(시든 그림, 없어도 됨).
/// </summary>
[RequireComponent(typeof(Collider2D))]
public class HealFlower : MonoBehaviour
{
    [Min(0f)] public float amount = 40f;
    public GameObject bloom;
    public GameObject wilted;
    public SoundCue sound = new SoundCue();

    private bool used;

    private void Awake()
    {
        GetComponent<Collider2D>().isTrigger = true;
        Show(false);
    }

    private void Show(bool spent)
    {
        if (bloom != null) bloom.SetActive(!spent);
        if (wilted != null) wilted.SetActive(spent);
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (used) return;
        var hp = other.GetComponentInParent<ProjectLx.PlayerRuntime.PlayerHealthComponent>();
        if (hp == null || hp.IsDead) return;
        used = true;
        hp.Heal(amount);
        GameAudio.Play(sound, transform.position);
        Show(true);
    }
}
