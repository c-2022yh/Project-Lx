using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 인트로 C12(떨어지는 소녀)에서 그림의 일부(머리카락·옷)만 위아래로 살짝 흔든다. PrologueFilm이 붙이고 켠다.
///
/// 그림을 잘게 나눈 격자로 그리고, 마스크 그림에서 흰 곳일수록 많이 움직인다 (검은 곳은 그대로).
/// 마스크: Resources/Story/Prologue/ 에 컷 파일 이름 + "_Mask" (예: Intro_C12_Underwater_Mask.png).
///   원본 그림과 같은 크기·비율로, 머리카락과 옷자락만 흰색으로 칠하면 된다. 경계는 부드럽게 흐려도 좋다.
///   읽기 설정(Read/Write)은 켜지 않아도 된다 (처음 한 번 작게 복사해서 읽는다).
/// </summary>
[RequireComponent(typeof(RawImage))]
public class PrologueFlutter : BaseMeshEffect
{
    private const int Cols = 64, Rows = 36;      // 격자 칸 수
    private const int MaskW = 128, MaskH = 72;   // 마스크를 이 크기로 줄여 읽는다 (경계가 자연스럽게 부드러워진다)

    /// <summary>흔들리는 높이 (1920×1080 화면 기준 픽셀)</summary>
    public float amplitude = 12f;
    /// <summary>흔들리는 빠르기</summary>
    public float speed = 2.0f;
    /// <summary>물결 한 번의 길이 (그림 너비 비율)</summary>
    public float waveLength = 0.45f;

    private float[] weights;

    public bool HasMask => weights != null;

    /// <summary>마스크를 읽어 둔다. null이면 끈다.</summary>
    public void SetMask(Texture mask)
    {
        weights = null;
        if (mask != null)
        {
            RenderTexture rt = RenderTexture.GetTemporary(MaskW, MaskH, 0, RenderTextureFormat.ARGB32);
            Graphics.Blit(mask, rt);
            RenderTexture previous = RenderTexture.active;
            RenderTexture.active = rt;
            Texture2D read = new Texture2D(MaskW, MaskH, TextureFormat.RGBA32, false);
            read.ReadPixels(new Rect(0, 0, MaskW, MaskH), 0, 0);
            read.Apply(false);
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(rt);

            weights = new float[(Cols + 1) * (Rows + 1)];
            for (int j = 0; j <= Rows; j++)
            for (int i = 0; i <= Cols; i++)
            {
                Color c = read.GetPixelBilinear(i / (float)Cols, j / (float)Rows);
                weights[j * (Cols + 1) + i] = c.grayscale * c.a;
            }
            Destroy(read);
        }
        if (graphic != null) graphic.SetVerticesDirty();
    }

    private void Update()
    {
        if (weights != null && graphic != null && graphic.enabled) graphic.SetVerticesDirty();
    }

    public override void ModifyMesh(VertexHelper vh)
    {
        if (!IsActive() || weights == null) return;

        RawImage img = graphic as RawImage;
        Rect uv = img != null ? img.uvRect : new Rect(0f, 0f, 1f, 1f);
        Rect r = graphic.rectTransform.rect;
        Color32 color = graphic.color;
        float t = Time.unscaledTime;
        float scale = r.height / 1080f;   // 화면 기준 픽셀 → 이 그림의 크기

        vh.Clear();
        for (int j = 0; j <= Rows; j++)
        for (int i = 0; i <= Cols; i++)
        {
            float u = i / (float)Cols, v = j / (float)Rows;
            float w = weights[j * (Cols + 1) + i];
            // 큰 물결 + 작은 잔물결. 가로 위치에 따라 박자가 달라 천처럼 출렁인다
            float wave = Mathf.Sin(t * speed + u / waveLength * Mathf.PI * 2f)
                       + 0.35f * Mathf.Sin(t * speed * 1.7f + v * 9f + 1.3f);
            float off = wave * amplitude * scale * w;
            Vector3 pos = new Vector3(r.xMin + u * r.width, r.yMin + v * r.height + off, 0f);
            vh.AddVert(pos, color, new Vector2(uv.x + u * uv.width, uv.y + v * uv.height));
        }
        for (int j = 0; j < Rows; j++)
        for (int i = 0; i < Cols; i++)
        {
            int a = j * (Cols + 1) + i, b = a + 1, c = a + Cols + 1, d = c + 1;
            vh.AddTriangle(a, c, d);
            vh.AddTriangle(d, b, a);
        }
    }
}
