using System.Collections;
using UnityEngine;

/// <summary>
/// 이 영역에 처음 들어오면 지역 이름 카드를 띄운다 (가는 선 사이에 이름이 퍼지듯 나타났다 사라짐, IntroCutscene과 같은 카드).
/// 한 판에 한 번: "area.아이디" 기록이 남는다. 대화창·수록 정보 창이 떠 있으면 닫힐 때까지 기다린다.
/// 이 물체에 Trigger 콜라이더가 있어야 한다.
/// </summary>
[RequireComponent(typeof(BoxCollider2D))]
public class AreaTitleZone : MonoBehaviour
{
    public string id = "area";
    public string title = "";
    public string subtitle = "";

    private bool shown;

    private string Flag => "area." + id;

    private void Awake()
    {
        GetComponent<BoxCollider2D>().isTrigger = true;
        shown = RunState.Current != null && RunState.Current.HasFlag(Flag);
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (shown || other.GetComponentInParent<global::ProjectLx.PlayerRuntime.PlayerActor>() == null) return;
        shown = true;
        RunState.Current?.SetFlag(Flag);
        StartCoroutine(Show());
    }

    private IEnumerator Show()
    {
        yield return new WaitForSecondsRealtime(0.4f);
        while (DialogueBox.IsBusy || ArchivePanel.IsOpen || SceneFader.IsCovering) yield return null;
        yield return IntroCutscene.AreaTitle(this, StoryText.Clean(title), StoryText.Clean(subtitle));
    }
}
