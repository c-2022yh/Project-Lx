using UnityEngine;
using System.Collections;
using TMPro;

/// <summary>
/// 튜토리얼 안내 한 줄 (키 이름 + 설명).
/// 언제 띄우고 닫을지는 TutorialDirector가 정한다. 여기는 보여주고 숨기는 일만 한다.
/// 12.08부터 그림은 안내 패널(HintPanel: 금선 패널 + 번쩍 펼침/접힘)이 플레이어 머리 위에 그린다.
/// 프리팹의 예전 글자 칸은 쓰지 않고 꺼 둔다.
/// </summary>
public class TutorialTooltip : MonoBehaviour
{
    [SerializeField] private TextMeshProUGUI keyText;
    [SerializeField] private TextMeshProUGUI descText;
    [SerializeField] private float displayTime = 3f; // 몇 초 보여줄지

    private HintPanel panel;
    private bool showing;

    public bool IsShowing => showing;

    // 툴팁 띄우기 (키, 설명을 받아서). displayTime 뒤에 저절로 사라진다.
    public void Show(string key, string desc)
    {
        Show(key, desc, displayTime);
    }

    /// <summary>seconds가 0 이하면 Hide를 부를 때까지 떠 있다.</summary>
    public void Show(string key, string desc, float seconds)
    {
        if (keyText != null) keyText.text = key;
        if (descText != null) descText.text = desc;

        StopAllCoroutines();          // 이전 타이머 취소
        showing = true;
        gameObject.SetActive(true);
        HideOldVisuals();             // 예전 상자는 어떤 경우에도 안 보이게 (안내창 두 개가 겹치던 문제)
        StartCoroutine(ShowPanel(key, desc, seconds));
    }

    // 플레이어가 아직 없으면 생길 때까지 기다렸다가 머리 위 안내 패널 하나만 띄운다
    private IEnumerator ShowPanel(string key, string desc, float seconds)
    {
        while (Panel == null) yield return null;
        panel.Set(key, desc);
        panel.Show();
        if (seconds > 0f)
        {
            yield return new WaitForSeconds(seconds);
            Hide();
        }
    }

    private void OnEnable()
    {
        HideOldVisuals();
    }

    public void Hide()
    {
        StopAllCoroutines();
        showing = false;
        if (panel != null) panel.Hide();
        else gameObject.SetActive(false);
    }

    // 플레이어 머리 위에 뜨는 안내 패널 (처음 쓸 때 만든다)
    private HintPanel Panel
    {
        get
        {
            if (panel != null) return panel;
            var player = FindAnyObjectByType<global::ProjectLx.PlayerRuntime.PlayerActor>();
            if (player == null) return null;
            panel = HintPanel.Create(false);
            panel.follow = player.transform;
            panel.worldOffset = new Vector3(0f, 3.4f, 0f);
            return panel;
        }
    }

    // 프리팹의 예전 그림(바탕·글자)은 안 보이게
    private void HideOldVisuals()
    {
        foreach (var g in GetComponentsInChildren<UnityEngine.UI.Graphic>(true)) g.enabled = false;
    }

    private void OnDestroy()
    {
        if (panel != null) Destroy(panel.gameObject);
    }
}