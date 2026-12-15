using UnityEngine;

/// <summary>
/// 기록(RunState 플래그) 중 하나라도 생기면 targets를 켠다. 처음에는 targets를 꺼 둔다.
/// 예: 비석·지도를 관찰(clue.아이디)한 뒤에야 제단 안내(TutorialTrigger)가 뜨게 할 때.
/// 다른 부품은 고치지 않고 켜고 끄기만 한다.
/// </summary>
public class FlagActivator : MonoBehaviour
{
    [Tooltip("이 중 하나라도 있으면 켠다")]
    public string[] anyFlags = new string[0];
    public GameObject[] targets = new GameObject[0];

    private bool on;

    private void Awake() => Apply(Has());

    private void Update()
    {
        if (!on && Has()) Apply(true);
    }

    private bool Has()
    {
        if (RunState.Current == null) return false;
        foreach (string f in anyFlags)
            if (!string.IsNullOrEmpty(f) && RunState.Current.HasFlag(f)) return true;
        return false;
    }

    private void Apply(bool value)
    {
        on = value;
        foreach (GameObject g in targets)
            if (g != null && g.activeSelf != value) g.SetActive(value);
    }
}
