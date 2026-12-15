using System.Collections;
using System.Collections.Generic;
using ProjectLx.PlayerRuntime;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 보물 상자에 숨기. 가까이 가서 ↑를 누르면 상자 안에 숨는다.
///   - 숨은 동안: 플레이어 그림이 꺼지고, 몸이 상자에 붙고(물리 끔), 조작이 잠긴다. 경비(WatchGuard)는 못 본다.
///   - carryPath가 있으면: 짐꾼(carriers, 상자 자식)이 상자째 길을 따라 옮긴다. 끝에 닿으면 arriveLines 뒤 저절로 나온다.
///   - carryPath가 없으면: 그 자리에 숨어 있다가 ↑ 또는 점프(C)를 누르면 나온다 (하역장에서 상자 갈아타기).
/// 플레이어 코드 · 프리팹은 건드리지 않고, 실행 중에 그림 켜고 끄기 · 위치 · 물리만 잠깐 바꾼다.
/// 구성: 이 오브젝트 + Trigger(다가가는 범위) + KeyPrompt, closedArt · hiddenArt(뚜껑이 살짝 들린 그림).
/// 대사 글은 enterLines · arriveLines에서 고친다.
/// </summary>
[RequireComponent(typeof(Collider2D))]
public class HideChest : MonoBehaviour, IInteractable
{
    /// <summary>지금 플레이어가 숨어 있는 상자 (없으면 null).</summary>
    public static HideChest Occupied { get; private set; }
    public static bool PlayerHidden => Occupied != null;

    public string interactionText = "상자에 숨기";
    public GameObject closedArt;
    public GameObject hiddenArt;
    [Tooltip("숨었을 때 플레이어 발이 놓일 자리 (상자 기준)")]
    public Vector2 seat = new Vector2(0f, 0.1f);
    [Tooltip("나올 때 설 자리 (상자 기준)")]
    public Vector2 exitOffset = new Vector2(0f, 1.2f);

    [Header("짐꾼이 옮기기 (비우면 제자리에 숨기)")]
    public Transform[] carryPath = new Transform[0];
    [Min(0.1f)] public float carrySpeed = 2.6f;
    [Tooltip("상자와 같이 움직이는 짐꾼 묶음 (보통 상자 자식)")]
    public Transform carriers;
    [Tooltip("한 번 옮기고 나면 이 기록이 남는다 (비우면 안 남김)")]
    public string carriedFlag = "";

    [Header("대사")]
    public DialogueData.Line[] enterLines = new DialogueData.Line[0];
    public DialogueData.Line[] arriveLines = new DialogueData.Line[0];

    public string InteractionText => interactionText;

    private PlayerActor nearby, player;
    private StoryStage stage;
    private readonly List<Renderer> hiddenRenderers = new List<Renderer>();
    private bool wasSimulated;
    private int enteredFrame;
    private bool carrying;

    private void Awake()
    {
        GetComponent<Collider2D>().isTrigger = true;
        SetArt(false);
        if (carriers != null) carriers.gameObject.SetActive(carryPath != null && carryPath.Length > 0);
    }

    private void SetArt(bool hidden)
    {
        if (closedArt != null) closedArt.SetActive(!hidden || hiddenArt == null);
        if (hiddenArt != null) hiddenArt.SetActive(hidden);
    }

    public void Interact(PlayerActor p)
    {
        if (PlayerHidden || carrying || p == null) return;
        Hide(p);
    }

    private void Hide(PlayerActor p)
    {
        player = p;
        Occupied = this;
        enteredFrame = Time.frameCount;
        if (nearby != null) nearby.ClearInteractable(this);

        stage = StoryStage.On(gameObject);
        stage.Lock(p);

        hiddenRenderers.Clear();
        foreach (Renderer r in p.GetComponentsInChildren<Renderer>())
            if (r.enabled) { r.enabled = false; hiddenRenderers.Add(r); }
        Rigidbody2D rb = p.rb;
        if (rb != null) { wasSimulated = rb.simulated; rb.linearVelocity = Vector2.zero; rb.simulated = false; }
        Stick();
        SetArt(true);

        if (carryPath != null && carryPath.Length > 0) StartCoroutine(Carry());
        else if (enterLines.Length > 0) StartCoroutine(StoryStage.Talk(enterLines));
    }

    private void Stick()
    {
        if (player == null) return;
        Vector3 at = transform.position + (Vector3)seat;
        player.transform.position = at;
        if (player.rb != null) player.rb.position = at;
    }

    private void LateUpdate()
    {
        if (Occupied != this) return;
        Stick();
        if (carrying || DialogueBox.IsBusy || Time.frameCount <= enteredFrame + 1) return;
        Keyboard k = Keyboard.current;
        Gamepad g = Gamepad.current;
        bool pressed = (k != null && (k.upArrowKey.wasPressedThisFrame || k.cKey.wasPressedThisFrame))
                    || (g != null && (g.dpad.up.wasPressedThisFrame || g.buttonSouth.wasPressedThisFrame));
        if (pressed) Release();
    }

    private IEnumerator Carry()
    {
        carrying = true;
        if (enterLines.Length > 0) yield return StoryStage.Talk(enterLines);
        yield return StoryStage.WaitReal(0.5f);
        foreach (Transform point in carryPath)
        {
            if (point == null) continue;
            Vector3 target = point.position;
            while ((transform.position - target).sqrMagnitude > 0.0004f)
            {
                transform.position = Vector3.MoveTowards(transform.position, target, carrySpeed * Time.deltaTime);
                yield return null;
            }
        }
        if (!string.IsNullOrEmpty(carriedFlag)) RunState.Current?.SetFlag(carriedFlag);
        yield return StoryStage.WaitReal(0.4f);
        if (carriers != null) carriers.gameObject.SetActive(false);   // 짐꾼은 상자를 내려놓고 떠난다
        if (arriveLines.Length > 0) yield return StoryStage.Talk(arriveLines);
        carrying = false;
        Release();
        carryPath = new Transform[0];   // 한 번 옮긴 상자는 그 자리에 남는다 (다시 숨으면 제자리 숨기)
    }

    private void Release()
    {
        if (Occupied != this) return;
        foreach (Renderer r in hiddenRenderers) if (r != null) r.enabled = true;
        hiddenRenderers.Clear();
        if (player != null)
        {
            Vector3 at = transform.position + (Vector3)exitOffset;
            player.transform.position = at;
            if (player.rb != null) { player.rb.simulated = wasSimulated; player.rb.position = at; player.rb.linearVelocity = Vector2.zero; }
        }
        SetArt(false);
        if (stage != null) stage.Unlock();
        Occupied = null;
        player = null;
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (PlayerHidden) return;
        var p = other.GetComponentInParent<PlayerActor>();
        if (p == null) return;
        nearby = p;
        p.SetInteractable(this);
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        var p = other.GetComponentInParent<PlayerActor>();
        if (p == null || p != nearby) return;
        p.ClearInteractable(this);
        nearby = null;
    }

    private void OnDisable()
    {
        if (Occupied == this) Release();
        if (nearby != null) nearby.ClearInteractable(this);
        nearby = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => Occupied = null;
}
