using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using VN.Save;

// ───────────────────────── 대사 데이터 형식 ─────────────────────────
// 인스펙터에서 "한 줄 = 누가 / 어떤 표정으로 / 무슨 말을" 로 입력합니다.

[Serializable]
public class DialogueLine
{
    public string speaker;       // 말하는 사람 (예: "엘리시아"). 비워두면 나레이션(캐릭터 숨김)
    public string expression;    // 표정 이름 (예: "웃음"). 비워두면 기본 표정
    [Tooltip("배경을 바꿀 때만 지정합니다. 비워 두면 기존 배경을 유지합니다.")]
    public Sprite background;
    [Tooltip("배경 전환 전에 현재 배경을 페이드 아웃합니다.")]
    public bool fadeOut;
    [Tooltip("새 배경을 페이드 인합니다.")]
    public bool fadeIn;
    [TextArea(2, 4)]
    public string text;          // 대사 내용
}

[Serializable]
public class ExpressionSprite
{
    public string name;          // 표정 이름 (DialogueLine.expression과 같은 이름)
    public Sprite sprite;        // 그 표정의 이미지
}

[Serializable]
public class CharacterEntry
{
    public string speaker;                  // DialogueLine.speaker와 똑같은 이름
    public GameObject root;                 // 보이고/숨길 캐릭터 오브젝트
    public Image image;                     // (선택) 표정 이미지를 바꿀 Image 컴포넌트
    public ExpressionSprite[] expressions;  // (선택) 표정 목록. 첫 번째가 기본 표정
}

// ───────────────────────── 대사 진행 스크립트 ─────────────────────────

public class Talk : MonoBehaviour, IPointerDownHandler
{
    [Header("화면 연결")]
    public Text ScriptText_dialogue;
    public Text ScriptText_name;
    public Image backgroundImage;
    public SpriteRenderer backgroundSpriteRenderer;
    public Image backgroundFadePanel;

    [Header("캐릭터 목록 (말하는 사람 이름 → 오브젝트 연결)")]
    public CharacterEntry[] characters;

    [Header("화면 표시 토글")]
    public GameObject dialogueBox;
    public GameObject uiMenu;
    public GameObject settingButton;
    public Button boxOnOffButton;

    [Header("설정 창")]
    public GameObject settingPanel;
    public Button settingMenuButton;
    [Tooltip("설정 창의 너비와 높이입니다.")]
    public Vector2 settingPanelSize = new Vector2(1000f, 900f);
    [Tooltip("설정 창 배경으로 사용할 이미지(Sprite)를 지정합니다.")]
    public Sprite settingPanelSprite;
    public Image settingPanelImage;
    [Tooltip("설정 창 UI에 사용할 폰트입니다. 비워 두면 기본 폰트를 사용합니다.")]
    public Font settingUIFont;
    public string mainMenuSceneName = "MainMenu";

    private GameObject settingBackdrop;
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

    [Header("대사 목록 (누가 / 어떤 표정 / 무슨 말)")]
    public DialogueLine[] lines;

    [Tooltip("다음에 나올 대사 번호")]
    public int dialogue_count = 0;
    private bool isDialogueUIHidden = false;

    [Header("타이핑 설정")]
    public float typingSpeed = 0.05f; // 글자 출력 속도 (초 단위, 작을수록 빠름)
    private Coroutine typingCoroutine;
    private bool isTyping = false;
    private bool isTransitioning = false;
    private string currentLine = "";  // 현재 출력 중인 전체 대사 저장용

    [Header("배경 페이드 설정")]
    [Min(0f)]
    public float backgroundFadeDuration = 2f;
    public AnimationCurve backgroundFadeCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);
    private Coroutine backgroundFadeCoroutine;

    [Header("저장 설정")]
    public string scriptId = "practice"; // 이 대사 스크립트의 이름표
    public int quickSlot = 1;            // F5/F9가 사용하는 슬롯 번호

    private int shownIndex = -1;         // 지금 화면에 나온 대사의 번호 (-1 = 아직 없음)
    private float playTime = 0f;

    IEnumerator Start()
    {
        BindDialogueUIToggle();
        bool loadedAutosave = TryLoadFromSlot(SaveManager.AutoSaveSlot, false);
        yield return new WaitForSeconds(1.5f);

        if (!loadedAutosave && shownIndex < 0)
        {
            AdvanceDialogue();
        }
    }

    private void OnApplicationQuit()
    {
        SaveAutosave();
    }

    private void OnApplicationPause(bool paused)
    {
        if (paused) SaveAutosave();
    }

    private void BindDialogueUIToggle()
    {
        if (dialogueBox == null) dialogueBox = GameObject.Find("Dialogue_box");
        if (uiMenu == null) uiMenu = GameObject.Find("UI_Menu");
        if (settingButton == null) settingButton = GameObject.Find("Setting");

        if (settingMenuButton == null && settingButton != null)
        {
            settingMenuButton = settingButton.GetComponent<Button>();
        }

        if (settingPanel == null && settingButton != null)
        {
            settingPanel = CreateSettingPanel();
        }

        if (settingPanel != null)
        {
            if (settingPanelImage == null) settingPanelImage = settingPanel.GetComponent<Image>();
            RectTransform panelRect = settingPanel.GetComponent<RectTransform>();
            if (panelRect != null) panelRect.sizeDelta = settingPanelSize;

            if (settingPanelImage != null)
            {
                settingPanelImage.sprite = settingPanelSprite;
                settingPanelImage.color = settingPanelSprite != null
                    ? Color.white
                    : new Color(0.08f, 0.09f, 0.13f, 0.95f);
                settingPanelImage.preserveAspect = true;
            }

            settingPanel.SetActive(false);
        }

        if (settingPanel != null && settingPanel.transform.Find("SettingsControlsRoot") == null)
        {
            CreateSettingControls();
        }

        if (settingPanel != null)
        {
            settingBackdrop = CreateSettingBackdrop();
        }

        if (settingMenuButton != null)
        {
            settingMenuButton.onClick.RemoveListener(ToggleSettingPanel);
            settingMenuButton.onClick.AddListener(ToggleSettingPanel);
        }

        if (boxOnOffButton == null)
        {
            GameObject buttonObject = GameObject.Find("Box_on_off");
            if (buttonObject != null) boxOnOffButton = buttonObject.GetComponent<Button>();
        }

        if (boxOnOffButton == null)
        {
            Debug.LogWarning("[화면 토글] 'Box_on_off' 오브젝트에 Button 컴포넌트가 없어요.");
            return;
        }

        for (int i = 0; i < boxOnOffButton.onClick.GetPersistentEventCount(); i++)
        {
            if (boxOnOffButton.onClick.GetPersistentTarget(i) == this &&
                boxOnOffButton.onClick.GetPersistentMethodName(i) == nameof(ToggleDialogueUI))
            {
                return;
            }
        }

        boxOnOffButton.onClick.AddListener(ToggleDialogueUI);
    }

    private GameObject CreateSettingPanel()
    {
        GameObject panel = new GameObject("SettingPanel", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        panel.transform.SetParent(settingButton.transform.parent, false);

        RectTransform panelRect = panel.GetComponent<RectTransform>();
        panelRect.anchorMin = new Vector2(0.5f, 0.5f);
        panelRect.anchorMax = new Vector2(0.5f, 0.5f);
        panelRect.anchoredPosition = Vector2.zero;

        return panel;
    }

    private GameObject CreateSettingBackdrop()
    {
        GameObject backdrop = new GameObject("SettingBackdrop", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        backdrop.transform.SetParent(settingPanel.transform.parent, false);

        RectTransform backdropRect = backdrop.GetComponent<RectTransform>();
        backdropRect.anchorMin = Vector2.zero;
        backdropRect.anchorMax = Vector2.one;
        backdropRect.offsetMin = Vector2.zero;
        backdropRect.offsetMax = Vector2.zero;

        Image backdropImage = backdrop.GetComponent<Image>();
        backdropImage.color = new Color(0f, 0f, 0f, 0.4f);
        backdropImage.raycastTarget = true;

        backdrop.transform.SetSiblingIndex(settingPanel.transform.GetSiblingIndex());
        settingPanel.transform.SetAsLastSibling();
        backdrop.SetActive(false);
        return backdrop;
    }

    private void CreateSettingControls()
    {
        GameObject controlsRoot = CreateUIObject("SettingsControlsRoot", settingPanel.transform);
        RectTransform rootRect = controlsRoot.GetComponent<RectTransform>();
        rootRect.anchorMin = new Vector2(0.5f, 0.5f);
        rootRect.anchorMax = new Vector2(0.5f, 0.5f);
        rootRect.anchoredPosition = Vector2.zero;
        rootRect.sizeDelta = settingPanelSize;

        Font font = settingUIFont != null
            ? settingUIFont
            : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        CreateSettingsText(controlsRoot.transform, "Title", "설정", font, 42, new Vector2(0f, 365f), new Vector2(600f, 70f));

        Button mainMenuButton = CreateSettingsButton(
            controlsRoot.transform, "MainMenuButton", "메인 메뉴로 나가기", font,
            new Vector2(0f, 255f), new Vector2(580f, 70f));
        mainMenuButton.onClick.AddListener(LoadMainMenu);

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
        closeButton.onClick.AddListener(ToggleSettingPanel);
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
        if (volumeValueText != null)
        {
            volumeValueText.text = "볼륨 " + Mathf.RoundToInt(value * 100f) + "%";
        }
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
        if (resolutionValueText != null && availableResolutions != null && availableResolutions.Length > 0)
        {
            Resolution resolution = availableResolutions[index];
            resolutionValueText.text = resolution.width + " x " + resolution.height;
        }
    }

    private void ApplySelectedResolution()
    {
        Resolution resolution = availableResolutions[selectedResolutionIndex];
        Screen.SetResolution(resolution.width, resolution.height, Screen.fullScreenMode);
    }

    private void LoadMainMenu()
    {
        SaveAutosave();
        SceneManager.LoadScene(mainMenuSceneName);
    }

    public void ToggleSettingPanel()
    {
        if (settingPanel != null)
        {
            bool showPanel = !settingPanel.activeSelf;
            if (settingBackdrop != null) settingBackdrop.SetActive(showPanel);
            settingPanel.SetActive(showPanel);
        }
    }

    void Update()
    {
        playTime += Time.unscaledDeltaTime;

        if (Keyboard.current != null)
        {
            if (Keyboard.current.spaceKey.wasPressedThisFrame) HandleInput();

            // 테스트용 단축키
            if (Keyboard.current.f5Key.wasPressedThisFrame) QuickSave();
            if (Keyboard.current.f9Key.wasPressedThisFrame) QuickLoad();
        }
    }

    public void OnPointerDown(PointerEventData data)
    {
        HandleInput();
    }

    public void ToggleDialogueUI()
    {
        isDialogueUIHidden = !isDialogueUIHidden;
        bool isVisible = !isDialogueUIHidden;

        if (dialogueBox != null) dialogueBox.SetActive(isVisible);
        if (uiMenu != null) uiMenu.SetActive(isVisible);
        if (settingButton != null) settingButton.SetActive(isVisible);
    }

    // 입력(클릭/스페이스) 처리
    private void HandleInput()
    {
        if (isTransitioning) return;

        // 1. 글자가 나오는 중일 때 클릭하면 문장을 바로 다 채움 (스킵)
        if (isTyping)
        {
            FinishTyping();
        }
        // 2. 글자 출력이 끝났을 때 클릭하면 다음 대사로 진행
        else
        {
            AdvanceDialogue();
        }
    }

    private void AdvanceDialogue()
    {
        if (lines == null || lines.Length == 0)
        {
            Debug.LogWarning("[대사] 대사 목록(Lines)이 비어 있어요.");
            return;
        }

        shownIndex = dialogue_count;
        currentLine = lines[shownIndex].text;

        if (typingCoroutine != null)
        {
            StopCoroutine(typingCoroutine);
            typingCoroutine = null;
        }
        if (backgroundFadeCoroutine != null)
        {
            StopCoroutine(backgroundFadeCoroutine);
            backgroundFadeCoroutine = null;
        }

        ScriptText_dialogue.text = "";
        isTransitioning = true;
        backgroundFadeCoroutine = StartCoroutine(PresentLine(shownIndex));

        // 카운트 증가 및 초기화
        dialogue_count++;
        if (dialogue_count >= lines.Length)
        {
            Debug.Log("대화 종료");
            dialogue_count = 0;
        }

        SaveAutosave();
    }

    private IEnumerator PresentLine(int index)
    {
        DialogueLine line = lines[index];
        bool hasBackgroundTarget = line.background != null &&
            (backgroundImage != null || backgroundSpriteRenderer != null);
        bool fadeOut = hasBackgroundTarget && line.fadeOut;
        bool fadeIn = hasBackgroundTarget && line.fadeIn;
        bool animate = (fadeOut || fadeIn) && backgroundFadeDuration > 0f &&
            backgroundFadePanel != null;

        if (animate)
        {
            if (fadeOut)
            {
                yield return FadeBackgroundPanel(0f, 1f);
            }
            else
            {
                SetBackgroundFadeAlpha(1f);
            }

            ApplyLine(index, false, false);

            if (fadeIn)
            {
                yield return FadeBackgroundPanel(1f, 0f);
            }
            else
            {
                SetBackgroundFadeAlpha(0f);
            }
        }
        else
        {
            ApplyLine(index, false, true);
        }

        backgroundFadeCoroutine = null;
        isTransitioning = false;
        typingCoroutine = StartCoroutine(TypeDialogue(currentLine));
    }

    // 대사 한 줄에 적힌 내용대로 화면(배경, 이름, 캐릭터, 표정)을 맞춥니다.
    // 저장 불러오기에서는 restoreBackground를 켜 이전에 지정한 배경을 복원합니다.
    private void ApplyLine(int index, bool restoreBackground, bool clearFadePanel)
    {
        DialogueLine line = lines[index];
        string speaker = line.speaker ?? "";

        if (line.background != null)
        {
            bool applied = backgroundImage != null || backgroundSpriteRenderer != null;

            if (!applied)
            {
                Debug.LogWarning($"[대사] {index}번 대사에 배경이 지정되어 있지만 배경 Image 또는 SpriteRenderer가 연결되지 않았어요.");
            }
            else
            {
                SetBackgroundSprite(line.background);
                SetBackgroundAlpha(1f);
            }
        }
        else if (restoreBackground)
        {
            for (int backgroundIndex = index; backgroundIndex >= 0; backgroundIndex--)
            {
                Sprite background = lines[backgroundIndex].background;
                if (background == null) continue;

                if (backgroundImage != null || backgroundSpriteRenderer != null)
                {
                    SetBackgroundSprite(background);
                    SetBackgroundAlpha(1f);
                }
                else
                {
                    Debug.LogWarning($"[대사] {backgroundIndex}번 대사에 배경이 지정되어 있지만 배경 Image 또는 SpriteRenderer가 연결되지 않았어요.");
                }
                break;
            }
        }

        if (clearFadePanel) SetBackgroundFadeAlpha(0f);

        ScriptText_name.text = speaker;
        SetCharacterVisibility(speaker);

        bool found = false;
        if (characters != null)
        {
            foreach (CharacterEntry c in characters)
            {
                bool isSpeaker = speaker != "" && c.speaker == speaker;

                if (isSpeaker)
                {
                    found = true;
                    ApplyExpression(c, line.expression);
                }
            }
        }

        if (speaker != "" && !found)
        {
            Debug.LogWarning($"[대사] {index}번 대사의 '{speaker}'가 캐릭터 목록에 없어요. 이름이 같은지 확인해 주세요.");
        }
    }

    private void SetCharacterVisibility(string speaker)
    {
        if (characters == null) return;

        foreach (CharacterEntry character in characters)
        {
            if (character.root != null)
            {
                character.root.SetActive(
                    !string.IsNullOrEmpty(speaker) &&
                    character.speaker == speaker);
            }
        }
    }

    // 표정 적용 (표정 이미지를 설정하지 않았다면 아무 일도 하지 않음)
    private void ApplyExpression(CharacterEntry c, string expression)
    {
        if (c.image == null || c.expressions == null || c.expressions.Length == 0) return;

        Sprite target = c.expressions[0].sprite; // 기본 표정

        if (!string.IsNullOrEmpty(expression))
        {
            bool found = false;
            foreach (ExpressionSprite e in c.expressions)
            {
                if (e.name == expression)
                {
                    target = e.sprite;
                    found = true;
                    break;
                }
            }

            if (!found)
            {
                Debug.LogWarning($"[대사] '{c.speaker}'에게 '{expression}' 표정이 등록되어 있지 않아요.");
            }
        }

        if (target != null) c.image.sprite = target;
    }

    private IEnumerator FadeBackgroundPanel(float fromAlpha, float toAlpha)
    {
        SetBackgroundFadeAlpha(fromAlpha);
        float elapsed = 0f;

        while (elapsed < backgroundFadeDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / backgroundFadeDuration);
            t = backgroundFadeCurve != null && backgroundFadeCurve.length > 0
                ? backgroundFadeCurve.Evaluate(t)
                : t;
            SetBackgroundFadeAlpha(Mathf.Lerp(fromAlpha, toAlpha, t));
            yield return null;
        }

        SetBackgroundFadeAlpha(toAlpha);
    }

    private void SetBackgroundSprite(Sprite background)
    {
        if (backgroundImage != null) backgroundImage.sprite = background;
        if (backgroundSpriteRenderer != null) backgroundSpriteRenderer.sprite = background;
    }

    private void SetBackgroundAlpha(float alpha)
    {
        if (backgroundImage != null)
        {
            Color color = backgroundImage.color;
            color.a = alpha;
            backgroundImage.color = color;
        }

        if (backgroundSpriteRenderer != null)
        {
            Color color = backgroundSpriteRenderer.color;
            color.a = alpha;
            backgroundSpriteRenderer.color = color;
        }
    }

    private void SetBackgroundFadeAlpha(float alpha)
    {
        if (backgroundFadePanel == null) return;

        Color color = backgroundFadePanel.color;
        color.a = alpha;
        backgroundFadePanel.color = color;
    }

    // 타이핑 중이면 문장을 바로 완성
    private void FinishTyping()
    {
        if (!isTyping) return;

        if (typingCoroutine != null) StopCoroutine(typingCoroutine);
        ScriptText_dialogue.text = currentLine;
        isTyping = false;
    }

    // 한 글자씩 텍스트를 출력하는 코루틴
    private IEnumerator TypeDialogue(string line)
    {
        isTyping = true;
        ScriptText_dialogue.text = ""; // 기존 텍스트 비우기

        foreach (char letter in line.ToCharArray())
        {
            ScriptText_dialogue.text += letter;
            yield return new WaitForSeconds(typingSpeed);
        }

        isTyping = false;
    }

    // ───────────────── 저장 / 불러오기 ─────────────────

    public void QuickSave() { SaveToSlot(quickSlot); }
    public void QuickLoad() { LoadFromSlot(quickSlot); }

    private void SaveAutosave()
    {
        if (shownIndex < 0 || lines == null || shownIndex >= lines.Length) return;

        SaveData data = new SaveData
        {
            playTimeSeconds = playTime,
            scriptId = scriptId,
            lineIndex = shownIndex,
            chapterTitle = "연습 장면"
        };

        SaveManager.Save(SaveManager.AutoSaveSlot, data);
    }

    public void SaveToSlot(int slot)
    {
        StartCoroutine(SaveRoutine(slot));
    }

    private IEnumerator SaveRoutine(int slot)
    {
        if (shownIndex < 0)
        {
            Debug.LogWarning("[저장] 아직 대사가 시작되지 않아 저장할 수 없어요.");
            yield break;
        }

        while (isTransitioning)
        {
            yield return null;
        }

        // 글자가 나오는 도중이면 먼저 문장을 완성시킨 뒤 저장
        FinishTyping();

        // 화면 캡처해서 슬롯 썸네일로 사용
        Texture2D thumb = null;
        yield return SaveManager.CaptureThumbnail(320, 180, t => thumb = t);

        bool ok = SaveManager.Save(slot, CreateSaveData(), thumb);
        Destroy(thumb);

        if (ok) Debug.Log($"[저장] 슬롯 {slot} 저장 완료 (대사 {shownIndex}번) / 저장 위치: {Application.persistentDataPath}");
    }

    public void LoadFromSlot(int slot)
    {
        TryLoadFromSlot(slot, true);
    }

    private bool TryLoadFromSlot(int slot, bool warnIfUnavailable)
    {
        SaveData data = SaveManager.Load(slot);
        if (data == null)
        {
            if (warnIfUnavailable) Debug.LogWarning($"[불러오기] 슬롯 {slot}에 저장된 데이터가 없어요.");
            return false;
        }

        if (!string.IsNullOrEmpty(data.scriptId) && data.scriptId != scriptId)
        {
            if (warnIfUnavailable) Debug.LogWarning("[불러오기] 저장된 진행 상황이 현재 스크립트와 맞지 않아요.");
            return false;
        }

        if (lines == null || data.lineIndex < 0 || data.lineIndex >= lines.Length)
        {
            if (warnIfUnavailable) Debug.LogWarning("[불러오기] 저장된 대사 번호가 현재 대사 목록과 맞지 않아요.");
            return false;
        }

        // 진행 중이던 타이핑 중단
        if (typingCoroutine != null) StopCoroutine(typingCoroutine);
        if (backgroundFadeCoroutine != null)
        {
            StopCoroutine(backgroundFadeCoroutine);
            backgroundFadeCoroutine = null;
        }
        isTyping = false;
        isTransitioning = false;
        SetBackgroundFadeAlpha(0f);

        // 상태 복원
        playTime = data.playTimeSeconds;
        shownIndex = data.lineIndex;
        currentLine = lines[shownIndex].text;

        // 화면 복원: 캐릭터/이름/표정/대사를 즉시 표시 (타이핑 연출 없이)
        ApplyLine(shownIndex, true, true);
        ScriptText_dialogue.text = currentLine;

        // 다음에 누르면 이어서 나올 대사 번호
        dialogue_count = (shownIndex + 1) % lines.Length;

        Debug.Log($"[불러오기] 슬롯 {slot} 불러오기 완료 (대사 {shownIndex}번)");
        return true;
    }

    private SaveData CreateSaveData()
    {
        return new SaveData
        {
            playTimeSeconds = playTime,
            scriptId = scriptId,
            lineIndex = shownIndex,
            chapterTitle = "연습 장면"
        };
    }
}
