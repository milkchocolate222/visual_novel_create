using System;
using System.Collections;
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
    [Tooltip("이 대사 동안 캐릭터 옆에 표시할 스프라이트입니다.")]
    public Sprite overlaySprite;
    [Tooltip("이 대사를 다 표시한 뒤 주인공 이름을 처음 한 번 입력받습니다.")]
    public bool promptForPlayerName;
    [Tooltip("키리아 스탠딩을 왼쪽에 표시한 뒤 오른쪽으로 이동하고 사라지게 합니다.")]
    public bool animateKiriaAcrossAndHide;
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
    [Tooltip("배경 SpriteRenderer의 고정 가로/세로 크기입니다.")]
    public Vector2 backgroundWorldSize = new Vector2(16f, 9f);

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

    private SettingsPanelUI settingsPanelUI;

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
    [Min(0f)]
    [Tooltip("페이드아웃이 끝난 뒤 새 배경 페이드인까지 기다릴 시간(초)입니다.")]
    public float backgroundFadeHoldDuration = 0.4f;
    public AnimationCurve backgroundFadeCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);
    private Coroutine backgroundFadeCoroutine;
    [Header("챕터 종료")]
    [Min(0f)]
    public float chapterEndFadeDuration = 1.5f;
    [Min(0f)]
    public float chapterEndHoldDuration = 2f;
    private bool isChapterEnding = false;

    [Header("저장 설정")]
    public string scriptId = "practice"; // 이 대사 스크립트의 이름표
    public int quickSlot = 1;            // F5/F9가 사용하는 슬롯 번호

    private int shownIndex = -1;         // 지금 화면에 나온 대사의 번호 (-1 = 아직 없음)
    private float playTime = 0f;
    private Image dialogueIllustration;
    private RectTransform dialogueIllustrationParent;
    private InputField playerNameInputField;
    private GameObject playerNameInputObject;
    private Coroutine playerNameSubmitCoroutine;
    private Coroutine characterActionCoroutine;
    private bool isAwaitingPlayerName = false;
    private bool isNamePromptForLoadedLine = false;
    private string playerName = "";

    IEnumerator Start()
    {
        BindDialogueUIToggle();
        playerName = PlayerPrefs.GetString(GetPlayerNamePreferenceKey(), "");
        if (string.IsNullOrEmpty(playerName))
        {
            playerName = PlayerPrefs.GetString($"PlayerName_{scriptId}_v2", "");
            if (!string.IsNullOrEmpty(playerName))
            {
                PlayerPrefs.SetString(GetPlayerNamePreferenceKey(), playerName);
                PlayerPrefs.Save();
            }
        }
        if (backgroundSpriteRenderer != null && backgroundSpriteRenderer.sprite != null)
        {
            ApplyBackgroundWorldSize(backgroundSpriteRenderer.sprite);
        }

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

        if (settingButton != null && settingMenuButton != null)
        {
            settingsPanelUI = GetComponent<SettingsPanelUI>();
            if (settingsPanelUI == null) settingsPanelUI = gameObject.AddComponent<SettingsPanelUI>();

            settingPanel = settingsPanelUI.Initialize(
                settingMenuButton,
                settingPanel,
                settingPanelSize,
                settingPanelSprite,
                settingPanelImage,
                settingUIFont,
                "메인 메뉴로 나가기",
                LoadMainMenu);
            settingPanelImage = settingsPanelUI.PanelImage;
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

    private void LoadMainMenu()
    {
        SaveAutosave();
        SceneManager.LoadScene(mainMenuSceneName);
    }

    public void ToggleSettingPanel()
    {
        if (settingsPanelUI != null) settingsPanelUI.TogglePanel();
    }

    void Update()
    {
        playTime += Time.unscaledDeltaTime;

        if (Keyboard.current != null)
        {
            if (!isAwaitingPlayerName && Keyboard.current.spaceKey.wasPressedThisFrame)
            {
                HandleInput();
            }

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
        if (isTransitioning || isAwaitingPlayerName || isChapterEnding) return;

        // 1. 글자가 나오는 중일 때 클릭하면 문장을 바로 다 채움 (스킵)
        if (isTyping)
        {
            FinishTyping();
        }
        // 2. 글자 출력이 끝났을 때 클릭하면 다음 대사로 진행
        else
        {
            if (shownIndex == lines.Length - 1)
            {
                StartCoroutine(EndChapter());
            }
            else
            {
                AdvanceDialogue();
            }
        }
    }

    private void ShowPlayerNamePrompt()
    {
        if (playerNameInputField == null && !CreatePlayerNameInput()) return;

        isAwaitingPlayerName = true;
        ScriptText_dialogue.text = "이름을 입력하세요.";
        playerNameInputField.text = "";
        playerNameInputObject.SetActive(true);
        playerNameInputObject.transform.SetAsLastSibling();
        playerNameInputField.Select();
        playerNameInputField.ActivateInputField();
        playerNameInputField.selectionAnchorPosition = 0;
        playerNameInputField.selectionFocusPosition = playerNameInputField.text.Length;
    }

    private bool CreatePlayerNameInput()
    {
        Transform parent = dialogueBox != null ? dialogueBox.transform : null;
        if (parent == null && ScriptText_dialogue != null && ScriptText_dialogue.canvas != null)
        {
            parent = ScriptText_dialogue.canvas.transform;
        }

        if (!(parent is RectTransform))
        {
            Debug.LogError("[이름 입력] 이름 입력창을 배치할 Canvas 또는 대화창이 없어요.");
            return false;
        }

        GameObject inputObject = new GameObject(
            "Player Name Input",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Image));
        inputObject.SetActive(false);
        inputObject.transform.SetParent(parent, false);

        RectTransform inputRect = inputObject.GetComponent<RectTransform>();
        inputRect.anchorMin = new Vector2(0.5f, 0.5f);
        inputRect.anchorMax = new Vector2(0.5f, 0.5f);
        inputRect.anchoredPosition = new Vector2(0f, -100f);
        inputRect.sizeDelta = new Vector2(650f, 84f);

        Image background = inputObject.GetComponent<Image>();
        background.color = new Color(0.08f, 0.08f, 0.08f, 0.95f);

        Text inputText = CreatePlayerNameInputText(
            "Text",
            inputObject.transform,
            "",
            Color.white);
        Text placeholder = CreatePlayerNameInputText(
            "Placeholder",
            inputObject.transform,
            "이름을 입력하고 Enter를 누르세요",
            new Color(1f, 1f, 1f, 0.6f));

        InputField inputField = inputObject.AddComponent<InputField>();
        inputField.targetGraphic = background;
        inputField.textComponent = inputText;
        inputField.placeholder = placeholder;
        inputField.lineType = InputField.LineType.SingleLine;
        inputField.contentType = InputField.ContentType.Standard;
        inputField.characterLimit = 6;
        inputField.onSubmit.AddListener(QueueConfirmPlayerName);

        playerNameInputObject = inputObject;
        playerNameInputField = inputField;
        return true;
    }

    private Text CreatePlayerNameInputText(
        string objectName,
        Transform parent,
        string initialText,
        Color color)
    {
        GameObject textObject = new GameObject(
            objectName,
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Text));
        textObject.transform.SetParent(parent, false);

        RectTransform textRect = textObject.GetComponent<RectTransform>();
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = new Vector2(18f, 6f);
        textRect.offsetMax = new Vector2(-18f, -6f);

        Text text = textObject.GetComponent<Text>();
        text.font = ScriptText_dialogue.font;
        text.fontSize = 34;
        text.alignment = TextAnchor.MiddleLeft;
        text.color = color;
        text.text = initialText;
        text.raycastTarget = false;
        return text;
    }

    private void QueueConfirmPlayerName(string submittedName)
    {
        if (!isAwaitingPlayerName || playerNameSubmitCoroutine != null) return;
        playerNameSubmitCoroutine = StartCoroutine(ConfirmPlayerNameAfterInput(submittedName));
    }

    private void ConfirmPlayerName(string submittedName)
    {
        if (!isAwaitingPlayerName || playerNameInputField == null) return;

        string enteredName = submittedName.Trim();
        if (string.IsNullOrEmpty(enteredName))
        {
            playerNameInputField.text = "";
            playerNameInputField.ActivateInputField();
            return;
        }

        playerName = enteredName;
        PlayerPrefs.SetString(GetPlayerNamePreferenceKey(), playerName);
        PlayerPrefs.Save();

        isAwaitingPlayerName = false;
        playerNameInputObject.SetActive(false);
        if (isNamePromptForLoadedLine)
        {
            isNamePromptForLoadedLine = false;
            currentLine = ResolvePlayerName(lines[shownIndex].text);
            ScriptText_dialogue.text = "";
            typingCoroutine = StartCoroutine(TypeDialogue(currentLine));
            SaveAutosave();
            return;
        }

        AdvanceDialogue();
    }

    private IEnumerator ConfirmPlayerNameAfterInput(string submittedName)
    {
        yield return null;
        playerNameSubmitCoroutine = null;
        ConfirmPlayerName(submittedName);
    }

    private string GetPlayerNamePreferenceKey()
    {
        return SaveManager.PlayerNamePreferenceKey;
    }

    private string ResolvePlayerName(string line)
    {
        return string.IsNullOrEmpty(line) ? "" : line.Replace("[name]", playerName);
    }

    private void AdvanceDialogue()
    {
        if (lines == null || lines.Length == 0)
        {
            Debug.LogWarning("[대사] 대사 목록(Lines)이 비어 있어요.");
            return;
        }

        if (string.IsNullOrEmpty(playerName) &&
            shownIndex >= 0 &&
            lines[shownIndex].promptForPlayerName)
        {
            ShowPlayerNamePrompt();
            return;
        }

        if (string.IsNullOrEmpty(playerName) &&
            !string.IsNullOrEmpty(lines[dialogue_count].text) &&
            lines[dialogue_count].text.Contains("[name]"))
        {
            ShowPlayerNamePrompt();
            return;
        }

        shownIndex = dialogue_count;
        currentLine = ResolvePlayerName(lines[shownIndex].text);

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

    private IEnumerator EndChapter()
    {
        isChapterEnding = true;
        isTransitioning = true;
        SaveAutosave();

        SetCharacterVisibility("");
        if (dialogueIllustration != null)
        {
            dialogueIllustration.gameObject.SetActive(false);
        }

        if (ScriptText_name != null) ScriptText_name.text = "";
        if (ScriptText_dialogue != null) ScriptText_dialogue.text = "챕터 2에서 계속";

        SetBackgroundFadeAlpha(0f);
        Color dialogueColor = ScriptText_dialogue != null
            ? ScriptText_dialogue.color
            : Color.white;
        dialogueColor.a = 0f;
        if (ScriptText_dialogue != null) ScriptText_dialogue.color = dialogueColor;

        float elapsed = 0f;
        while (elapsed < chapterEndFadeDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / chapterEndFadeDuration);
            float fadeT = backgroundFadeCurve != null && backgroundFadeCurve.length > 0
                ? backgroundFadeCurve.Evaluate(t)
                : t;

            SetBackgroundFadeAlpha(fadeT);
            if (ScriptText_dialogue != null)
            {
                dialogueColor.a = fadeT;
                ScriptText_dialogue.color = dialogueColor;
            }

            yield return null;
        }

        SetBackgroundFadeAlpha(1f);
        if (ScriptText_dialogue != null)
        {
            ScriptText_dialogue.text = "챕터 2에서 계속";
            dialogueColor.a = 1f;
            ScriptText_dialogue.color = dialogueColor;
        }

        if (chapterEndHoldDuration > 0f)
        {
            yield return new WaitForSecondsRealtime(chapterEndHoldDuration);
        }

        SaveAutosave();
        SceneManager.LoadScene(mainMenuSceneName);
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

                if (backgroundFadeHoldDuration > 0f)
                {
                    yield return new WaitForSecondsRealtime(backgroundFadeHoldDuration);
                }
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

        string resolvedSpeaker = ResolvePlayerName(speaker);
        ScriptText_name.text = resolvedSpeaker;
        SetCharacterVisibility(speaker);
        SetDialogueIllustration(line, speaker, index);

        if (!restoreBackground && line.animateKiriaAcrossAndHide)
        {
            if (characterActionCoroutine != null)
            {
                StopCoroutine(characterActionCoroutine);
            }
            characterActionCoroutine = StartCoroutine(AnimateKiriaAcrossAndHide());
        }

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

    private void SetDialogueIllustration(DialogueLine line, string speaker, int index)
    {
        if (line.overlaySprite == null)
        {
            if (dialogueIllustration != null) dialogueIllustration.gameObject.SetActive(false);
            return;
        }

        CharacterEntry speakerCharacter = null;
        if (characters != null)
        {
            foreach (CharacterEntry character in characters)
            {
                if (character.speaker == speaker && character.root != null)
                {
                    speakerCharacter = character;
                    break;
                }
            }
        }

        if (speakerCharacter == null)
        {
            Debug.LogWarning($"[대사] {index}번 대사의 스프라이트를 표시할 '{speaker}' 캐릭터 오브젝트가 없어요.");
            if (dialogueIllustration != null) dialogueIllustration.gameObject.SetActive(false);
            return;
        }

        RectTransform parent = speakerCharacter.root.GetComponent<RectTransform>();
        if (parent == null)
        {
            Debug.LogWarning($"[대사] {index}번 대사의 '{speaker}' 오브젝트에 RectTransform이 없어 스프라이트를 표시할 수 없어요.");
            if (dialogueIllustration != null) dialogueIllustration.gameObject.SetActive(false);
            return;
        }

        if (dialogueIllustration == null)
        {
            GameObject illustrationObject = new GameObject(
                "Dialogue Illustration",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(Image));
            dialogueIllustration = illustrationObject.GetComponent<Image>();
            dialogueIllustration.raycastTarget = false;
        }

        if (dialogueIllustrationParent != parent)
        {
            dialogueIllustration.rectTransform.SetParent(parent, false);
            dialogueIllustrationParent = parent;
        }

        RectTransform illustrationTransform = dialogueIllustration.rectTransform;
        illustrationTransform.anchorMin = new Vector2(0.5f, 0.5f);
        illustrationTransform.anchorMax = new Vector2(0.5f, 0.5f);
        illustrationTransform.anchoredPosition = Vector2.zero;
        illustrationTransform.sizeDelta = new Vector2(220f, 160f);
        dialogueIllustration.sprite = line.overlaySprite;
        dialogueIllustration.preserveAspect = true;
        dialogueIllustration.gameObject.SetActive(true);
    }

    private IEnumerator AnimateKiriaAcrossAndHide()
    {
        CharacterEntry kiria = null;
        if (characters != null)
        {
            foreach (CharacterEntry character in characters)
            {
                if (character.speaker == "키리아")
                {
                    kiria = character;
                    break;
                }
            }
        }

        if (kiria == null || kiria.root == null)
        {
            Debug.LogWarning("[대사] 키리아 스탠딩을 찾을 수 없어요.");
            characterActionCoroutine = null;
            yield break;
        }

        RectTransform kiriaRect = kiria.root.GetComponent<RectTransform>();
        if (kiriaRect == null)
        {
            Debug.LogWarning("[대사] 키리아 스탠딩에 RectTransform이 없어요.");
            characterActionCoroutine = null;
            yield break;
        }

        kiria.root.SetActive(true);
        float y = kiriaRect.anchoredPosition.y;
        kiriaRect.anchoredPosition = new Vector2(-700f, y);

        float duration = 1.5f;
        float elapsed = 0f;
        Vector2 start = new Vector2(-700f, y);
        Canvas canvas = kiriaRect.GetComponentInParent<Canvas>();
        float canvasWidth = 1920f;
        if (canvas != null)
        {
            RectTransform canvasRect = canvas.transform as RectTransform;
            if (canvasRect != null)
            {
                canvasWidth = canvasRect.rect.width;
            }
        }
        float exitRight = canvasWidth * 0.5f + kiriaRect.rect.width * 2f;
        Vector2 end = new Vector2(exitRight, y);

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float easedT = t * t * (3f - 2f * t);
            kiria.root.SetActive(true);
            Vector2 position = Vector2.Lerp(start, end, easedT);
            position.y += Mathf.Sin(t * Mathf.PI * 8f) * 18f;
            kiriaRect.anchoredPosition = position;
            kiriaRect.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * Mathf.PI * 8f) * 1.5f);
            yield return null;
        }

        kiriaRect.anchoredPosition = end;
        kiriaRect.localRotation = Quaternion.identity;
        kiria.root.SetActive(false);
        characterActionCoroutine = null;
    }

    private void HideCharacter(string speaker)
    {
        if (characters == null) return;

        foreach (CharacterEntry character in characters)
        {
            if (character.speaker == speaker && character.root != null)
            {
                character.root.SetActive(false);
                break;
            }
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
        if (backgroundImage != null)
        {
            backgroundImage.sprite = background;
            backgroundImage.preserveAspect = false;

            RectTransform rect = backgroundImage.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            rect.localScale = Vector3.one;
        }

        if (backgroundSpriteRenderer != null)
        {
            backgroundSpriteRenderer.sprite = background;
            ApplyBackgroundWorldSize(background);
        }
    }

    private void ApplyBackgroundWorldSize(Sprite background)
    {
        if (backgroundSpriteRenderer == null || background == null) return;

        Vector2 spriteSize = background.bounds.size;
        if (spriteSize.x <= 0f || spriteSize.y <= 0f) return;

        backgroundSpriteRenderer.transform.localScale = new Vector3(
            backgroundWorldSize.x / spriteSize.x,
            backgroundWorldSize.y / spriteSize.y,
            1f);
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
        currentLine = ResolvePlayerName(lines[shownIndex].text);

        // 화면 복원: 캐릭터/이름/표정/대사를 즉시 표시 (타이핑 연출 없이)
        ApplyLine(shownIndex, true, true);
        ScriptText_dialogue.text = currentLine;

        // 다음에 누르면 이어서 나올 대사 번호
        dialogue_count = (shownIndex + 1) % lines.Length;
        if (string.IsNullOrEmpty(playerName) &&
            (lines[shownIndex].promptForPlayerName ||
             (!string.IsNullOrEmpty(lines[shownIndex].text) &&
              lines[shownIndex].text.Contains("[name]"))))
        {
            isNamePromptForLoadedLine = true;
            ShowPlayerNamePrompt();
        }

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
