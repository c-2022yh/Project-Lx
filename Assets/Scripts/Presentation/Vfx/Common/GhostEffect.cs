using UnityEngine;

// 대시 잔상 이펙트
// 대시 시작 지점에 남아서 앞으로 살짝 밀렸다가, C자로 갈라지며 위아래로 흩어진다.
// 프레임(Fx_DashGhost_00~09)이 비어 있으면 예전처럼 같은 그림을 흐리게 지우기만 한다.
public class GhostEffect : MonoBehaviour
{
    [Header("흩어지는 프레임 (Fx_DashGhost_00~09)")]
    [SerializeField] private Sprite[] frames;
    [SerializeField] private float frameRate = 22f;

    [Header("앞으로 살짝 밀리기")]
    [SerializeField] private float forwardDistance = 0.35f;
    [SerializeField] private float forwardTime = 0.15f;

    [Header("프레임이 없을 때 (예전 방식)")]
    [SerializeField] private float fadeSpeed = 2f;

    private SpriteRenderer sr;
    private Transform playerSprite;   // 크기와 위치를 맞출 플레이어 그림
    private Vector3 startPos;
    private float dir;
    private float timer;
    private float alpha;

    public void Init(Vector3 pos, bool flipX)
    {
        if (sr == null) sr = GetComponent<SpriteRenderer>();

        // 풀이 플레이어 밑에 있을 때 한 번만 플레이어 그림을 찾아 둔다
        if (playerSprite == null)
        {
            Player player = GetComponentInParent<Player>();
            if (player != null && player.sr != null) playerSprite = player.sr.transform;
        }

        if (playerSprite != null)
        {
            pos = playerSprite.position;
            Vector3 s = playerSprite.lossyScale;
            transform.SetParent(null, true);   // 플레이어를 따라가지 않게 월드에 남긴다
            transform.localScale = new Vector3(Mathf.Abs(s.x), Mathf.Abs(s.y), 1f);
        }
        else
        {
            transform.SetParent(null, true);
        }

        transform.position = pos;
        startPos = pos;
        sr.flipX = flipX;
        dir = flipX ? -1f : 1f;

        timer = 0f;
        alpha = 1f;

        if (frames != null && frames.Length > 0)
        {
            sr.sprite = frames[0];
            sr.color = Color.white;
        }
        else
        {
            sr.color = new Color(1f, 1f, 1f, 0.5f);
        }
    }

    private void Update()
    {
        timer += Time.deltaTime;

        if (frames != null && frames.Length > 0)
        {
            int index = Mathf.FloorToInt(timer * frameRate);
            if (index >= frames.Length)
            {
                gameObject.SetActive(false);
                return;
            }
            sr.sprite = frames[index];

            float k = Mathf.Clamp01(timer / Mathf.Max(0.01f, forwardTime));
            float ease = 1f - (1f - k) * (1f - k);
            transform.position = startPos + Vector3.right * dir * forwardDistance * ease;
            return;
        }

        alpha -= Time.deltaTime * fadeSpeed;
        sr.color = new Color(1f, 1f, 1f, alpha);
        if (alpha <= 0f) gameObject.SetActive(false);
    }
}
