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
    private static BossRushRewardPanel instance;
    public static bool IsOpen => instance != null;
    private PlayerInput input;
    private bool inputWasEnabled;
    private float previousTimeScale;
    private float openedAt;
    private Func<RelicData, bool> selectReward;
    private readonly List<RelicData> choices = new();
    private bool selecting;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => instance = null;

    public static bool Show(List<RelicData> pool, PlayerActor player, Func<RelicData, bool> onSelected)
    {
        if (IsOpen || player == null || pool == null || pool.Count == 0 || onSelected == null) return false;
        GameObject root = new GameObject("BossRushRewardPanel", typeof(RectTransform), typeof(Canvas));
        BossRushRewardPanel panel = root.AddComponent<BossRushRewardPanel>();
        instance = panel;
        panel.selectReward = onSelected;
        panel.previousTimeScale = Time.timeScale;
        panel.input = player.GetComponent<PlayerInput>();
        panel.inputWasEnabled = panel.input != null && panel.input.enabled;
        if (panel.input != null) panel.input.enabled = false;
        player.moveInput = Vector2.zero;
        player.ClearBufferedActionInputs();
        Time.timeScale = 0f;
        panel.openedAt = Time.unscaledTime;
        List<RelicData> remaining = new(pool);
        while (panel.choices.Count < 3 && remaining.Count > 0)
        {
            int index = UnityEngine.Random.Range(0, remaining.Count);
            panel.choices.Add(remaining[index]);
            remaining.RemoveAt(index);
        }
        panel.BuildView();
        return true;
    }

    private void BuildView()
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
        CreateText(transform, "Victory - Choose a reward (1 / 2 / 3)", new Vector2(0f, 210f), new Vector2(1000f, 60f), 30f);
        for (int i = 0; i < choices.Count; i++)
        {
            RelicData relic = choices[i];
            GameObject card = new GameObject("Reward", typeof(RectTransform), typeof(Image), typeof(Button));
            card.transform.SetParent(transform, false);
            RectTransform rect = card.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(320f, 300f);
            rect.anchoredPosition = new Vector2((i - (choices.Count - 1) * 0.5f) * 350f, -10f);
            card.GetComponent<Image>().color = new Color(0.12f, 0.16f, 0.22f);
            Button button = card.GetComponent<Button>();
            button.onClick.AddListener(() => Choose(relic));
            CreateText(card.transform, $"{i + 1}. {relic.RelicName}\n\n{relic.Description}", Vector2.zero, new Vector2(280f, 260f), 21f);
        }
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
    }

    private void ChooseAt(int index)
    {
        if (index < choices.Count) Choose(choices[index]);
    }

    private void Choose(RelicData relic)
    {
        if (selecting || Time.unscaledTime - openedAt < 0.3f || !choices.Contains(relic)) return;
        selecting = true;
        try
        {
            if (selectReward(relic))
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
