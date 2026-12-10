using UnityEngine;

/// <summary>
/// 플레이어가 이 물체의 Trigger 안에 들어오면 그 위에 작은 안내 패널 [↑ 관찰]을 띄운다 (번쩍 펼침/접힘).
/// 상호작용 자체는 하지 않는다 (ClueSpot · OrbMeeting 같은 다른 부품이 한다). 부품을 끄면 패널도 접힌다.
/// </summary>
public class KeyPrompt : MonoBehaviour
{
    public string key = "↑";
    public string label = "관찰";
    public Vector3 offset = new Vector3(0f, 2.6f, 0f);
    [Tooltip("예전 그림 표시 (있으면 끈다)")]
    public SpriteRenderer icon;

    private HintPanel panel;
    private bool inside;

    private void Start()
    {
        if (icon != null) icon.enabled = false;
    }

    private void Update()
    {
        bool want = inside && !DialogueBox.IsOpen && !ArchivePanel.IsOpen;
        if (want && panel == null)
        {
            panel = HintPanel.Create(true);
            panel.worldPoint = transform.position;
            panel.worldOffset = offset;
        }
        if (panel == null) return;
        panel.Set(key, label);
        if (want && !panel.IsShown) panel.Show();
        else if (!want && panel.IsShown) panel.Hide();
    }

    private void OnDisable()
    {
        if (panel != null && panel.IsShown) panel.Hide();
    }

    private void OnDestroy()
    {
        if (panel != null) Destroy(panel.gameObject);
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (other.GetComponentInParent<global::ProjectLx.PlayerRuntime.PlayerActor>() != null) inside = true;
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (other.GetComponentInParent<global::ProjectLx.PlayerRuntime.PlayerActor>() != null) inside = false;
    }
}
