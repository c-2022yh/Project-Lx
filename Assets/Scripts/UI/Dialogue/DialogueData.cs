using System;
using UnityEngine;

/// <summary>
/// 대화 한 묶음. Project 창 → 우클릭 → Create → 여울잔 → 대화 로 만든다.
///   - Box: 화면 아래 대화창 (이름표 + 초상화 + 대사)
///   - Narration: 대화창 없이 화면 가운데에 글이 한 줄씩 떠오른다 (게임 시작 같은 이야기 부분)
/// 띄우기: DialogueBox.Play(대화)
/// </summary>
[CreateAssetMenu(menuName = "여울잔/대화", fileName = "Dialogue_")]
public class DialogueData : ScriptableObject
{
    public enum Style
    {
        [InspectorName("대화창")] Box,
        [InspectorName("내레이션 (가운데 글)")] Narration
    }

    public enum Tint
    {
        [InspectorName("기본 (흰 자개)")] Default,
        [InspectorName("검 (연주홍)")] Sword,
        [InspectorName("보주 (연보라)")] Orb,
        [InspectorName("몸 (청자)")] Body,
        [InspectorName("보스 (연주홍)")] Boss
    }

    public enum BustSide
    {
        [InspectorName("왼쪽")] Left,
        [InspectorName("오른쪽")] Right
    }

    [Serializable]
    public class Line
    {
        [Tooltip("이름표에 나오는 이름. 비우면 이름표를 숨긴다.")]
        public string speaker;
        [Tooltip("왼쪽 동그란 초상화. 비우면 초상화 없이 대사가 왼쪽으로 붙는다.")]
        public Sprite portrait;
        [Tooltip("대화창 위에 크게 서는 반신 초상화. 넣으면 동그란 초상화 대신 쓴다. 그림은 오른쪽을 보게 그린다.")]
        public Sprite bust;
        [Tooltip("반신 초상화가 설 자리. 오른쪽이면 자동으로 좌우를 뒤집는다.")]
        public BustSide side = BustSide.Left;
        [Tooltip("표정 이름 (예: Smile). 초상화 칸이 비었을 때 화자 초상화 목록에서 이 표정을 찾는다. 비우면 기본 표정.")]
        public string expression;
        [TextArea(2, 5)]
        public string text;
    }

    public Style style = Style.Box;
    [Tooltip("대화창 테두리·이름표 색")]
    public Tint tint = Tint.Default;
    public Line[] lines = new Line[0];

    public bool IsEmpty => lines == null || lines.Length == 0;

    /// <summary>
    /// 이름·대사의 token(예: {보스})을 value로 바꾸고, 초상화가 빈 줄에는 portrait를 넣은 복사본.
    /// 원본 에셋은 바뀌지 않는다.
    /// </summary>
    public DialogueData With(string token, string value, Sprite portrait = null)
    {
        DialogueData copy = Instantiate(this);
        copy.lines = new Line[lines != null ? lines.Length : 0];

        for (int i = 0; i < copy.lines.Length; i++)
        {
            Line from = lines[i] ?? new Line();
            copy.lines[i] = new Line
            {
                speaker = (from.speaker ?? "").Replace(token, value ?? ""),
                text = (from.text ?? "").Replace(token, value ?? ""),
                portrait = from.portrait != null ? from.portrait : portrait,
                bust = from.bust,
                side = from.side,
                expression = from.expression
            };
        }

        return copy;
    }
}
