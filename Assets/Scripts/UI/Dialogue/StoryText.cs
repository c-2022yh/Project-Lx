using System.Text.RegularExpressions;

/// <summary>기존 맵에 저장된 편집 메모를 제외한 스토리 표시 문구.</summary>
public static class StoryText
{
    private static readonly Regex EditorialNote = new Regex(@"\s*\(임시 글\s*[:：][^)]*\)");

    public static string Clean(string text)
    {
        if (string.IsNullOrEmpty(text)) return "";
        return EditorialNote.Replace(text, "")
            .Replace("필요할거야", "필요할 거야")
            .Replace("...", "…")
            .Trim();
    }
}
