using UnityEngine;

/// <summary>
/// 오브(BounceOrb · DashOrb) 고리 효과.
///   - 튕겨 나가는 순간: 고리가 밖으로 퍼진다.
///   - 닿아서 빨려 들어가는 순간(대시 오브만): 고리가 안으로 모인다.
/// 오브가 실행 중에 스스로 붙인다. 값을 조절하고 싶으면 프리팹에 직접 붙여 두면 그 값을 쓴다.
/// </summary>
public class OrbRingFx : MonoBehaviour
{
    [Header("튕겨 나갈 때 (밖으로 퍼짐)")]
    [Tooltip("다 퍼졌을 때 지름 (칸)")]
    [Min(0f)] public float launchSize = 3.2f;
    [Range(0.05f, 1f)] public float launchLife = 0.3f;

    [Header("닿을 때 (안으로 모임 · 대시 오브)")]
    [Tooltip("모이기 시작할 때 지름 (칸)")]
    [Min(0f)] public float catchSize = 2.2f;
    [Range(0.05f, 0.5f)] public float catchLife = 0.14f;

    private BounceOrb bounce;
    private DashOrb dash;

    private void Awake()
    {
        bounce = GetComponent<BounceOrb>();
        dash = GetComponent<DashOrb>();
    }

    private void OnEnable()
    {
        if (bounce != null) bounce.Launched += PlayLaunch;
        if (dash != null)
        {
            dash.Caught += PlayCatch;
            dash.Launched += PlayLaunch;
        }
    }

    private void OnDisable()
    {
        if (bounce != null) bounce.Launched -= PlayLaunch;
        if (dash != null)
        {
            dash.Caught -= PlayCatch;
            dash.Launched -= PlayLaunch;
        }
    }

    private void PlayLaunch() => Ring(0.6f, launchSize, launchLife, 0.95f, 0f);

    private void PlayCatch() => Ring(catchSize, 0.4f, catchLife, 0.2f, 0.8f);

    private void Ring(float from, float to, float life, float alphaFrom, float alphaTo)
    {
        SpriteRenderer body = bounce != null ? bounce.body : dash != null ? dash.body : null;
        Color color = bounce != null ? bounce.readyColor : dash != null ? dash.readyColor : Color.white;

        BossFxSprite ring = BossFxSprite.Create("Orb Ring", BossFxArt.Ring, transform.position,
            body != null ? body.sortingLayerName : "Default", body != null ? body.sortingOrder + 1 : 0);
        ring.color = color;
        ring.scaleFrom = new Vector3(from, from, 1f);
        ring.scaleTo = new Vector3(to, to, 1f);
        ring.alphaFrom = alphaFrom;
        ring.alphaTo = alphaTo;
        ring.life = life;
    }
}
