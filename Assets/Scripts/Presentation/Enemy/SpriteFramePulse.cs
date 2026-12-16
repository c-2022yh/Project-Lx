using UnityEngine;

// 렌더러에 frames 중 하나가 떠 있는 동안만 frames를 번갈아 보여 준다.
// 다른 스크립트(EnemyAnimation 등)가 다른 그림으로 바꾸면 그 순간 멈춘다.
// 예: 불 돌진 준비(prepareSprite = frames[0]) 동안 보라 불꽃 2장 깜빡이기.
[RequireComponent(typeof(SpriteRenderer))]
public class SpriteFramePulse : MonoBehaviour
{
    [SerializeField] private Sprite[] frames;
    [SerializeField, Min(0.01f)] private float frameTime = 0.12f;

    private SpriteRenderer sr;
    private int index = -1;
    private float timer;

    private void Awake() => sr = GetComponent<SpriteRenderer>();

    private void OnDisable() => index = -1;

    private void LateUpdate()
    {
        if (sr == null || frames == null || frames.Length < 2) return;

        int shown = System.Array.IndexOf(frames, sr.sprite);
        if (shown < 0 || sr.sprite == null)
        {
            index = -1;
            return;
        }

        if (index < 0)
        {
            index = shown;
            timer = 0f;
            return;
        }

        timer += Time.deltaTime;
        if (timer < frameTime) return;
        timer -= frameTime;
        index = (index + 1) % frames.Length;
        sr.sprite = frames[index];
    }
}
