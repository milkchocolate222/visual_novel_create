using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

public class Talk : MonoBehaviour, IPointerDownHandler
{
    public GameObject Elysia;
    public GameObject Mei;
    public Text ScriptText_dialogue;
    public Text ScriptText_name;
    public string[] dialogue
        = {};
    public int dialogue_count = 0;

    [Header("타이핑 설정")]
    public float typingSpeed = 0.05f; // 글자 출력 속도 (초 단위, 작을수록 빠름)
    private Coroutine typingCoroutine;
    private bool isTyping = false;
    private string currentLine = "";  // 현재 출력 중인 전체 대사 저장용

    IEnumerator Start()
    {
        yield return new WaitForSeconds(1.5f);
        AdvanceDialogue();
    }

    void Update()
    {
        if (Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame)
        {
            HandleInput();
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
            StopCoroutine(typingCoroutine);
            ScriptText_dialogue.text = currentLine;
            isTyping = false;
        }
        // 2. 글자 출력이 끝났을 때 클릭하면 다음 대사로 진행
        else
        {
            AdvanceDialogue();
        }
    }

    private void AdvanceDialogue()
    {
        currentLine = dialogue[dialogue_count];

        // 캐릭터 이미지 및 이름 변경
        if (dialogue_count == 0)
        {
            Elysia.SetActive(true);
            Mei.SetActive(false);
            ScriptText_name.text = "엘리시아";
        }
        else if (dialogue_count == 3)
        {
            Elysia.SetActive(false);
            Mei.SetActive(true);
            ScriptText_name.text = "메이";
        }

        // 이전 타이핑 코루틴이 실행 중이라면 정지 후 새 대사 타이핑 시작
        if (typingCoroutine != null)
        {
            StopCoroutine(typingCoroutine);
        }
        typingCoroutine = StartCoroutine(TypeDialogue(currentLine));

        // 카운트 증가 및 초기화
        dialogue_count++;
        if (dialogue_count >= dialogue.Length)
        {
            Debug.Log("대화 종료");
            dialogue_count = 0;
        }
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
}