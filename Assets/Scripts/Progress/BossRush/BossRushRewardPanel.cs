using System;
using System.Collections.Generic;
using ProjectLx.PlayerRuntime;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

/// <summary>Creates a temporary, independent reward UI. No campaign UI prefab is needed.</summary>
public sealed class BossRushRewardPanel : MonoBehaviour
{
    private const int CardsPerPage = 3;
    private static BossRushRewardPanel instance;
    public static bool IsOpen => instance != null;
    private PlayerInput input;
    private bool inputWasEnabled;
    private float previousTimeScale;
    private float openedAt;
    private Func<RelicData, bool> selectRelic;
    private readonly List<RelicData> choices = new();
    private readonly List<GameObject> pages = new();
    private Button previousPage;
    private Button nextPage;
    private int pageIndex;
    private bool selecting;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => instance = null;

    public static bool Show(List<RelicData> pool, PlayerActor player, string title,
        Func<RelicData, bool> onSelected, bool randomThree = false)
    {
        if (IsOpen || player == null || pool == null || pool.Count == 0 || onSelected == null) return false;
        GameObject root = new GameObject("BossRushRewardPanel", typeof(RectTransform), typeof(Canvas));
        BossRushRewardPanel panel = root.AddComponent<BossRushRewardPanel>();
        instance = panel;
        panel.selectRelic = onSelected;
        panel.previousTimeScale = Time.timeScale;
        panel.input = player.GetComponent<PlayerInput>();
        panel.inputWasEnabled = panel.input != null && panel.input.enabled;
        if (panel.input != null) panel.input.enabled = false;
        player.moveInput = Vector2.zero;
        player.ClearBufferedActionInputs();
        Time.timeScale = 0f;
        panel.openedAt = Time.unscaledTime;
        panel.choices.AddRange(pool);
        if (randomThree)
        {
            int count = Mathf.Min(CardsPerPage, pool.Count);
            for (int i = 0; i < count; i++)
            {
                int index = UnityEngine.Random.Range(i, panel.choices.Count);
                (panel.choices[i], panel.choices[index]) = (panel.choices[index], panel.choices[i]);
            }
            panel.choices.RemoveRange(count, panel.choices.Count - count);
        }
        panel.BuildView(title);
        return true;
    }

    private void BuildView(string title)
    {
        Canvas canvas = GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 250;
        CanvasScaler scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280f, 720f);
        gameObject.AddComponent<GraphicRaycaster>();
        Image backdrop = gameObject.AddComponent<Image>();
        backdrop.color = new Color(0f, 0f, 0f, 0.9f);
        if (EventSystem.current == null)
        {
            GameObject events = new GameObject("BossRushEventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            events.transform.SetParent(transform, false);
        }
        CreateText(transform, title, new Vector2(0f, 210f), new Vector2(1000f, 60f), 30f);
        for (int start = 0; start < choices.Count; start += CardsPerPage)
        {
            GameObject page = new GameObject("Relic Cards", typeof(RectTransform));
            page.transform.SetParent(transform, false);
            pages.Add(page);
            page.SetActive(start == 0);
            int count = Mathf.Min(CardsPerPage, choices.Count - start);
            for (int i = 0; i < count; i++)
            {
                RelicData relic = choices[start + i];
                Vector2 position = new Vector2((i - (count - 1) * 0.5f) * 350f, -10f);
                Button card = CreateButton(page.transform, "Relic Card", position, new Vector2(320f, 300f));
                card.onClick.AddListener(() => Choose(relic));
                CreateText(card.transform, $"{i + 1}. {relic.RelicName}\n\n{relic.Description}", Vector2.zero, new Vector2(280f, 260f), 21f);
            }
        }

        if (pages.Count <= 1) return;
        previousPage = CreatePageButton("이전", -1, -80f);
        nextPage = CreatePageButton("다음", 1, 80f);
        previousPage.interactable = false;
    }

    private Button CreatePageButton(string label, int offset, float x)
    {
        Vector2 size = new Vector2(130f, 48f);
        Button button = CreateButton(transform, label, new Vector2(x, -205f), size);
        CreateText(button.transform, label, Vector2.zero, size, 21f);
        button.onClick.AddListener(() => ChangePage(offset));
        return button;
    }

    private void ChangePage(int offset)
    {
        int target = pageIndex + offset;
        if (target < 0 || target >= pages.Count) return;
        pages[pageIndex].SetActive(false);
        pageIndex = target;
        pages[pageIndex].SetActive(true);
        previousPage.interactable = pageIndex > 0;
        nextPage.interactable = pageIndex + 1 < pages.Count;
    }

    private static Button CreateButton(Transform parent, string name, Vector2 position, Vector2 size)
    {
        GameObject button = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
        button.transform.SetParent(parent, false);
        RectTransform rect = button.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = size;
        rect.anchoredPosition = position;
        button.GetComponent<Image>().color = new Color(0.12f, 0.16f, 0.22f);
        return button.GetComponent<Button>();
    }

    private static void CreateText(Transform parent, string value, Vector2 position, Vector2 size, float fontSize)
    {
        GameObject label = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
        label.transform.SetParent(parent, false);
        RectTransform rect = label.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        TextMeshProUGUI text = label.GetComponent<TextMeshProUGUI>();
        text.text = value;
        text.fontSize = fontSize;
        text.alignment = TextAlignmentOptions.Center;
        text.color = Color.white;
        text.raycastTarget = false;
    }

    private void Update()
    {
        if (Keyboard.current == null) return;
        if (Keyboard.current.digit1Key.wasPressedThisFrame) ChooseAt(0);
        else if (Keyboard.current.digit2Key.wasPressedThisFrame) ChooseAt(1);
        else if (Keyboard.current.digit3Key.wasPressedThisFrame) ChooseAt(2);
        else if (Keyboard.current.leftArrowKey.wasPressedThisFrame) ChangePage(-1);
        else if (Keyboard.current.rightArrowKey.wasPressedThisFrame) ChangePage(1);
    }

    private void ChooseAt(int index)
    {
        int choiceIndex = pageIndex * CardsPerPage + index;
        if (choiceIndex < choices.Count) Choose(choices[choiceIndex]);
    }

    private void Choose(RelicData relic)
    {
        if (selecting || Time.unscaledTime - openedAt < 0.3f || !choices.Contains(relic)) return;
        selecting = true;
        try
        {
            if (selectRelic(relic))
            {
                gameObject.SetActive(false);
                Destroy(gameObject);
            }
        }
        finally { selecting = false; }
    }

    private void OnDisable()
    {
        if (instance != this) return;
        instance = null;
        if (input != null) input.enabled = inputWasEnabled;
        Time.timeScale = previousTimeScale;
    }
}
