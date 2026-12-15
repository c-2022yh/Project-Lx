using System.Collections;
using ProjectLx.PlayerRuntime;
using UnityEngine;

/// <summary>
/// 정예 경비병을 처음 쓰러뜨리면 열쇠꾸러미가 떨어진다.
///   guard(Enemy)가 죽거나 사라지면 keyVisual을 그 자리에 켠다. 플레이어가 닿으면 keyFlag 기록 + 대사.
///   이미 기록이 있으면(한 번 얻었으면) 다시 떨어뜨리지 않는다.
/// Enemy 코드 · 프리팹은 건드리지 않고, 씬에 놓인 경비병을 바라보기만 한다.
/// 구성: 이 오브젝트 + Trigger(줍는 범위, keyVisual 위치를 따라감) + keyVisual(그림, 처음엔 꺼 둠).
/// 대사 글은 pickupLines에서 고친다.
/// </summary>
[RequireComponent(typeof(BoxCollider2D))]
public class KeyRingDrop : MonoBehaviour
{
    public Enemy guard;
    public string keyFlag = "wt06.keyring";
    [Tooltip("떨어진 열쇠꾸러미 그림 (처음엔 꺼 둠)")]
    public GameObject keyVisual;
    [Tooltip("땅에 놓일 높이 (경비병이 공중에서 죽어도 여기로 떨어짐, 월드 y)")]
    public float groundY;
    public DialogueData.Line[] pickupLines = new DialogueData.Line[0];

    private BoxCollider2D box;
    private bool dropped, taken;

    private bool HasKey => RunState.Current != null && RunState.Current.HasFlag(keyFlag);

    private void Awake()
    {
        box = GetComponent<BoxCollider2D>();
        box.isTrigger = true;
        box.enabled = false;
        if (keyVisual != null) keyVisual.SetActive(false);
        taken = HasKey;
    }

    private void Update()
    {
        if (taken || dropped) return;
        bool down = guard == null || guard.IsDead;
        if (!down) { transform.position = new Vector3(guard.transform.position.x, groundY, 0f); return; }
        dropped = true;
        if (keyVisual != null) { keyVisual.transform.position = transform.position; keyVisual.SetActive(true); }
        box.enabled = true;
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!dropped || taken) return;
        PlayerActor p = other.GetComponentInParent<PlayerActor>();
        if (p == null) return;
        taken = true;
        RunState.Current?.SetFlag(keyFlag);
        box.enabled = false;
        if (keyVisual != null) keyVisual.SetActive(false);
        StartCoroutine(Talk());
    }

    private IEnumerator Talk()
    {
        yield return StoryStage.WaitReal(0.25f);
        yield return StoryStage.Talk(pickupLines);
    }
}
