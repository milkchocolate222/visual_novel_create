using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

public class SettingsPanelUI : MonoBehaviour
{
    public GameObject Panel { get; private set; }
    public Image PanelImage { get; private set; }

    private GameObject backdrop;
    private Slider volumeSlider;
    private Slider resolutionSlider;
    private Text volumeValueText;
    private Text resolutionValueText;
    private Button volumeToggleButton;
    private Button resolutionToggleButton;
    private GameObject volumeControls;
    private GameObject resolutionControls;
    private Resolution[] availableResolutions;
    private int selectedResolutionIndex;

    public GameObject Initialize(
        Button openButton,
        GameObject existingPanel,
        Vector2 panelSize,
        Sprite panelSprite,
        Image panelImage,
        Font font,
        string primaryActionLabel,
        UnityAction primaryAction)
    {
        if (openButton == null)
        {
            Debug.LogError("[설정 창] 설정 버튼에 Button 컴포넌트가 필요합니다.", this);
            return existingPanel;
        }

        Canvas canvas = openButton.GetComponentInParent<Canvas>();
        if (canvas == null)
        {
            Debug.LogError("[설정 창] 설정 버튼이 Canvas 안에 있어야 합니다.", this);
            return existingPanel;
        }

        Panel = existingPanel;
        if (Panel == null)
        {
            Panel = new GameObject("SettingPanel", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        }

        Panel.transform.SetParent(canvas.transform, false);
        RectTransform panelRect = Panel.GetComponent<RectTransform>();
        panelRect.anchorMin = new Vector2(0.5f, 0.5f);
        panelRect.anchorMax = new Vector2(0.5f, 0.5f);
        panelRect.anchoredPosition = Vector2.zero;
        panelRect.sizeDelta = panelSize;

        PanelImage = panelImage != null ? panelImage : Panel.GetComponent<Image>();
        if (PanelImage == null) PanelImage = Panel.AddComponent<Image>();
        PanelImage.sprite = panelSprite;
        PanelImage.color = panelSprite != null
            ? Color.white
            : new Color(0.08f, 0.09f, 0.13f, 0.95f);
        PanelImage.preserveAspect = true;

        Font settingsFont = font != null ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        CreateSettingsControls(panelSize, settingsFont, primaryActionLabel, primaryAction);
        CreateBackdrop(canvas.transform);

        Panel.SetActive(false);
        openButton.onClick.RemoveListener(TogglePanel);
        openButton.onClick.AddListener(TogglePanel);
        return Panel;
    }

    public void TogglePanel()
    {
        if (Panel == null) return;

        bool showPanel = !Panel.activeSelf;
        if (backdrop != null) backdrop.SetActive(showPanel);
        Panel.SetActive(showPanel);
    }

    private void CreateBackdrop(Transform parent)
    {
        backdrop = new GameObject("SettingBackdrop", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        backdrop.transform.SetParent(parent, false);

        RectTransform backdropRect = backdrop.GetComponent<RectTransform>();
        backdropRect.anchorMin = Vector2.zero;
        backdropRect.anchorMax = Vector2.one;
        backdropRect.offsetMin = Vector2.zero;
        backdropRect.offsetMax = Vector2.zero;

        Image backdropImage = backdrop.GetComponent<Image>();
        backdropImage.color = new Color(0f, 0f, 0f, 0.4f);
        backdropImage.raycastTarget = true;

        backdrop.transform.SetSiblingIndex(Panel.transform.GetSiblingIndex());
        Panel.transform.SetAsLastSibling();
        backdrop.SetActive(false);
    }

    private void CreateSettingsControls(Vector2 panelSize, Font font, string primaryActionLabel, UnityAction primaryAction)
    {
        GameObject controlsRoot = CreateUIObject("SettingsControlsRoot", Panel.transform);
        SetCenteredRect(controlsRoot.GetComponent<RectTransform>(), Vector2.zero, panelSize);

        CreateSettingsText(controlsRoot.transform, "Title", "설정", font, 42, new Vector2(0f, 365f), new Vector2(600f, 70f));

        Button primaryButton = CreateSettingsButton(
            controlsRoot.transform, "PrimaryActionButton", primaryActionLabel, font,
            new Vector2(0f, 255f), new Vector2(580f, 70f));
        primaryButton.onClick.AddListener(() =>
        {
            if (primaryAction != null) primaryAction.Invoke();
            TogglePanel();
        });

        volumeToggleButton = CreateSettingsButton(
            controlsRoot.transform, "VolumeToggleButton", "볼륨 조절 열기", font,
            new Vector2(0f, 145f), new Vector2(580f, 70f));
        volumeControls = CreateUIObject("VolumeControls", controlsRoot.transform);
        SetCenteredRect(volumeControls.GetComponent<RectTransform>(), new Vector2(0f, 50f), new Vector2(580f, 90f));
        volumeValueText = CreateSettingsText(
            volumeControls.transform, "VolumeValue", "", font, 24,
            new Vector2(0f, 28f), new Vector2(580f, 36f));
        volumeSlider = CreateSettingsSlider(
            volumeControls.transform, "VolumeSlider", new Vector2(0f, -18f), new Vector2(500f, 30f));
        volumeSlider.minValue = 0f;
        volumeSlider.maxValue = 1f;
        volumeSlider.value = PlayerPrefs.GetFloat("VN_MasterVolume", AudioListener.volume);
        AudioListener.volume = volumeSlider.value;
        volumeSlider.onValueChanged.AddListener(SetMasterVolume);
        volumeControls.SetActive(false);
        volumeToggleButton.onClick.AddListener(ToggleVolumeControls);
        UpdateVolumeLabel(volumeSlider.value);

        resolutionToggleButton = CreateSettingsButton(
            controlsRoot.transform, "ResolutionToggleButton", "해상도 조절 열기", font,
            new Vector2(0f, -80f), new Vector2(580f, 70f));
        resolutionControls = CreateUIObject("ResolutionControls", controlsRoot.transform);
        SetCenteredRect(resolutionControls.GetComponent<RectTransform>(), new Vector2(0f, -200f), new Vector2(580f, 190f));
        resolutionSlider = CreateSettingsSlider(
            resolutionControls.transform, "ResolutionSlider", new Vector2(0f, 60f), new Vector2(500f, 30f));
        resolutionValueText = CreateSettingsText(
            resolutionControls.transform, "ResolutionValue", "", font, 24,
            new Vector2(0f, 15f), new Vector2(580f, 40f));
        availableResolutions = GetAvailableResolutions();
        selectedResolutionIndex = FindCurrentResolutionIndex(availableResolutions);
        resolutionSlider.minValue = 0f;
        resolutionSlider.maxValue = Mathf.Max(0, availableResolutions.Length - 1);
        resolutionSlider.wholeNumbers = true;
        resolutionSlider.value = selectedResolutionIndex;
        resolutionSlider.interactable = availableResolutions.Length > 1;
        resolutionSlider.onValueChanged.AddListener(UpdateResolutionSelection);
        Button applyResolutionButton = CreateSettingsButton(
            resolutionControls.transform, "ApplyResolutionButton", "해상도 적용", font,
            new Vector2(0f, -55f), new Vector2(300f, 55f));
        applyResolutionButton.interactable = availableResolutions.Length > 1;
        applyResolutionButton.onClick.AddListener(ApplySelectedResolution);
        resolutionControls.SetActive(false);
        resolutionToggleButton.onClick.AddListener(ToggleResolutionControls);
        UpdateResolutionLabel(selectedResolutionIndex);

        Button closeButton = CreateSettingsButton(
            controlsRoot.transform, "CloseSettingsButton", "닫기", font,
            new Vector2(0f, -375f), new Vector2(300f, 60f));
        closeButton.onClick.AddListener(TogglePanel);
    }

    private GameObject CreateUIObject(string objectName, Transform parent)
    {
        GameObject uiObject = new GameObject(objectName, typeof(RectTransform));
        uiObject.transform.SetParent(parent, false);
        return uiObject;
    }

    private void SetCenteredRect(RectTransform rect, Vector2 position, Vector2 size)
    {
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }

    private Text CreateSettingsText(Transform parent, string objectName, string value, Font font, int fontSize, Vector2 position, Vector2 size)
    {
        GameObject textObject = new GameObject(objectName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
        textObject.transform.SetParent(parent, false);
        SetCenteredRect(textObject.GetComponent<RectTransform>(), position, size);

        Text text = textObject.GetComponent<Text>();
        text.font = font;
        text.fontSize = fontSize;
        text.alignment = TextAnchor.MiddleCenter;
        text.color = Color.white;
        text.text = value;
        text.raycastTarget = false;
        return text;
    }

    private Button CreateSettingsButton(Transform parent, string objectName, string label, Font font, Vector2 position, Vector2 size)
    {
        GameObject buttonObject = new GameObject(objectName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
        buttonObject.transform.SetParent(parent, false);
        SetCenteredRect(buttonObject.GetComponent<RectTransform>(), position, size);

        Image image = buttonObject.GetComponent<Image>();
        image.color = new Color(0.2f, 0.24f, 0.32f, 1f);

        Button button = buttonObject.GetComponent<Button>();
        button.targetGraphic = image;
        CreateSettingsText(buttonObject.transform, "Label", label, font, 26, Vector2.zero, size);
        return button;
    }

    private Slider CreateSettingsSlider(Transform parent, string objectName, Vector2 position, Vector2 size)
    {
        GameObject sliderObject = new GameObject(objectName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Slider));
        sliderObject.transform.SetParent(parent, false);
        SetCenteredRect(sliderObject.GetComponent<RectTransform>(), position, size);
        sliderObject.GetComponent<Image>().color = new Color(0.16f, 0.18f, 0.22f, 1f);

        GameObject fillObject = new GameObject("Fill", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        fillObject.transform.SetParent(sliderObject.transform, false);
        RectTransform fillRect = fillObject.GetComponent<RectTransform>();
        fillRect.anchorMin = new Vector2(0f, 0.2f);
        fillRect.anchorMax = new Vector2(1f, 0.8f);
        fillRect.offsetMin = new Vector2(8f, 0f);
        fillRect.offsetMax = new Vector2(-8f, 0f);
        fillObject.GetComponent<Image>().color = new Color(0.25f, 0.65f, 1f, 1f);

        GameObject handleObject = new GameObject("Handle", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        handleObject.transform.SetParent(sliderObject.transform, false);
        RectTransform handleRect = handleObject.GetComponent<RectTransform>();
        handleRect.anchorMin = new Vector2(0f, 0f);
        handleRect.anchorMax = new Vector2(0f, 1f);
        handleRect.sizeDelta = new Vector2(24f, 0f);
        Image handleImage = handleObject.GetComponent<Image>();
        handleImage.color = Color.white;

        Slider slider = sliderObject.GetComponent<Slider>();
        slider.fillRect = fillRect;
        slider.handleRect = handleRect;
        slider.targetGraphic = handleImage;
        slider.direction = Slider.Direction.LeftToRight;
        return slider;
    }

    private Resolution[] GetAvailableResolutions()
    {
        Resolution[] systemResolutions = Screen.resolutions;
        List<Resolution> uniqueResolutions = new List<Resolution>();

        for (int i = 0; i < systemResolutions.Length; i++)
        {
            bool alreadyAdded = false;
            for (int j = 0; j < uniqueResolutions.Count; j++)
            {
                if (uniqueResolutions[j].width == systemResolutions[i].width &&
                    uniqueResolutions[j].height == systemResolutions[i].height)
                {
                    alreadyAdded = true;
                    break;
                }
            }

            if (!alreadyAdded) uniqueResolutions.Add(systemResolutions[i]);
        }

        if (uniqueResolutions.Count == 0) uniqueResolutions.Add(Screen.currentResolution);
        return uniqueResolutions.ToArray();
    }

    private int FindCurrentResolutionIndex(Resolution[] resolutions)
    {
        int closestIndex = 0;
        int smallestDifference = int.MaxValue;

        for (int i = 0; i < resolutions.Length; i++)
        {
            int difference = Mathf.Abs(resolutions[i].width - Screen.width) +
                             Mathf.Abs(resolutions[i].height - Screen.height);
            if (difference < smallestDifference)
            {
                smallestDifference = difference;
                closestIndex = i;
            }
        }

        return closestIndex;
    }

    private void SetMasterVolume(float value)
    {
        AudioListener.volume = value;
        PlayerPrefs.SetFloat("VN_MasterVolume", value);
        UpdateVolumeLabel(value);
    }

    private void UpdateVolumeLabel(float value)
    {
        volumeValueText.text = "볼륨 " + Mathf.RoundToInt(value * 100f) + "%";
    }

    private void ToggleVolumeControls()
    {
        bool showControls = !volumeControls.activeSelf;
        volumeControls.SetActive(showControls);
        volumeToggleButton.GetComponentInChildren<Text>().text = showControls ? "볼륨 조절 닫기" : "볼륨 조절 열기";
    }

    private void ToggleResolutionControls()
    {
        bool showControls = !resolutionControls.activeSelf;
        resolutionControls.SetActive(showControls);
        resolutionToggleButton.GetComponentInChildren<Text>().text = showControls ? "해상도 조절 닫기" : "해상도 조절 열기";
    }

    private void UpdateResolutionSelection(float value)
    {
        selectedResolutionIndex = Mathf.Clamp(Mathf.RoundToInt(value), 0, availableResolutions.Length - 1);
        UpdateResolutionLabel(selectedResolutionIndex);
    }

    private void UpdateResolutionLabel(int index)
    {
        Resolution resolution = availableResolutions[index];
        resolutionValueText.text = resolution.width + " x " + resolution.height;
    }

    private void ApplySelectedResolution()
    {
        Resolution resolution = availableResolutions[selectedResolutionIndex];
        Screen.SetResolution(resolution.width, resolution.height, Screen.fullScreenMode);
    }
}
