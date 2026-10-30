using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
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

    [Header("캐릭터 목록 (말하는 사람 이름 → 오브젝트 연결)")]
    public CharacterEntry[] characters;

    [Header("대사 목록 (누가 / 어떤 표정 / 무슨 말)")]
    public DialogueLine[] lines;

    [Tooltip("다음에 나올 대사 번호")]
    public int dialogue_count = 0;

    [Header("타이핑 설정")]
    public float typingSpeed = 0.05f; // 글자 출력 속도 (초 단위, 작을수록 빠름)
    private Coroutine typingCoroutine;
    private bool isTyping = false;
    private string currentLine = "";  // 현재 출력 중인 전체 대사 저장용

    [Header("저장 설정")]
    public string scriptId = "practice"; // 이 대사 스크립트의 이름표
    public int quickSlot = 1;            // F5/F9가 사용하는 슬롯 번호

    private int shownIndex = -1;         // 지금 화면에 나온 대사의 번호 (-1 = 아직 없음)
    private float playTime = 0f;

    IEnumerator Start()
    {
        yield return new WaitForSeconds(1.5f);

        // 대기 중에 불러오기를 했다면 첫 대사를 다시 띄우지 않음
        if (shownIndex < 0)
        {
            AdvanceDialogue();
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

    // 입력(클릭/스페이스) 처리
    private void HandleInput()
    {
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

        // 캐릭터 / 이름 / 표정 적용
        ApplyLine(shownIndex);

        // 이전 타이핑 코루틴이 실행 중이라면 정지 후 새 대사 타이핑 시작
        if (typingCoroutine != null)
        {
            StopCoroutine(typingCoroutine);
        }
        typingCoroutine = StartCoroutine(TypeDialogue(currentLine));

        // 카운트 증가 및 초기화
        dialogue_count++;
        if (dialogue_count >= lines.Length)
        {
            Debug.Log("대화 종료");
            dialogue_count = 0;
        }
    }

    // 대사 한 줄에 적힌 내용대로 화면(이름, 캐릭터, 표정)을 맞춤
    // → 저장 후 불러올 때도 이 함수 하나로 화면이 똑같이 복원됨
    private void ApplyLine(int index)
    {
        DialogueLine line = lines[index];
        string speaker = line.speaker ?? "";

        for (int backgroundIndex = index; backgroundIndex >= 0; backgroundIndex--)
        {
            Sprite background = lines[backgroundIndex].background;
            if (background == null) continue;

            if (backgroundImage != null)
            {
                backgroundImage.sprite = background;
            }
            else
            {
                Debug.LogWarning($"[대사] {backgroundIndex}번 대사에 배경이 지정되어 있지만 배경 Image가 연결되지 않았어요.");
            }
            break;
        }

        ScriptText_name.text = speaker;

        bool found = false;
        if (characters != null)
        {
            foreach (CharacterEntry c in characters)
            {
                bool isSpeaker = speaker != "" && c.speaker == speaker;

                if (c.root != null) c.root.SetActive(isSpeaker);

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

        // 글자가 나오는 도중이면 먼저 문장을 완성시킨 뒤 저장
        FinishTyping();

        // 화면 캡처해서 슬롯 썸네일로 사용
        Texture2D thumb = null;
        yield return SaveManager.CaptureThumbnail(320, 180, t => thumb = t);

        var data = new SaveData
        {
            playTimeSeconds = playTime,
            scriptId = scriptId,
            lineIndex = shownIndex,
            chapterTitle = "연습 장면"
        };

        bool ok = SaveManager.Save(slot, data, thumb);
        Destroy(thumb);

        if (ok) Debug.Log($"[저장] 슬롯 {slot} 저장 완료 (대사 {shownIndex}번) / 저장 위치: {Application.persistentDataPath}");
    }

    public void LoadFromSlot(int slot)
    {
        SaveData data = SaveManager.Load(slot);
        if (data == null)
        {
            Debug.LogWarning($"[불러오기] 슬롯 {slot}에 저장된 데이터가 없어요.");
            return;
        }

        if (lines == null || data.lineIndex < 0 || data.lineIndex >= lines.Length)
        {
            Debug.LogWarning("[불러오기] 저장된 대사 번호가 현재 대사 목록과 맞지 않아요.");
            return;
        }

        // 진행 중이던 타이핑 중단
        if (typingCoroutine != null) StopCoroutine(typingCoroutine);
        isTyping = false;

        // 상태 복원
        playTime = data.playTimeSeconds;
        shownIndex = data.lineIndex;
        currentLine = lines[shownIndex].text;

        // 화면 복원: 캐릭터/이름/표정/대사를 즉시 표시 (타이핑 연출 없이)
        ApplyLine(shownIndex);
        ScriptText_dialogue.text = currentLine;

        // 다음에 누르면 이어서 나올 대사 번호
        dialogue_count = (shownIndex + 1) % lines.Length;

        Debug.Log($"[불러오기] 슬롯 {slot} 불러오기 완료 (대사 {shownIndex}번)");
    }
}
