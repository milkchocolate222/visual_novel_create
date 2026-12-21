using UnityEngine;
using UnityEngine.InputSystem;
using DG.Tweening;

public class MainMenuButtonMove : MonoBehaviour
{
    [Header("UI 연결")]
    public RectTransform PlayBtn;      // 플레이 버튼
    public RectTransform SettingBtn;  // 설정 버튼  

    public RectTransform ExitBtn;   // 종료 버튼
    public RectTransform MainMenuBtnGroup;   // 메인 메뉴 버튼 그룹
    public CanvasGroup dimBackground;    // 반투명 배경의 CanvasGroup
    public Btn_move bookshelfEmpty;

    [Header("애니메이션 설정")]
    public float duration = 0.5f;        // 애니메이션 속도
    public float delayTime = 0.5f;       // 챕터 버튼이 나오기 전 기다릴 시간 (초)

    [Header("효과음 설정")]
    public AudioSource audioSource;      
    public AudioClip hoverSound;         
    public AudioClip clickSound;         

    private bool isChapterOpen = false;      // 지금 챕터 화면이 열려있는지 상태 체크
    private Vector2 PlayBtnOriginalPos;   // PlayBtn의 진짜 원래 위치 (자동 저장)
    private Vector2 SettingBtnOriginalPos;   // SettingBtn의 진짜 원래 위치 (자동 저장)
    private Vector2 ExitBtnOriginalPos;   // ExitBtn의 진짜 원래 위치 (자동 저장)

    void Start()
    {
        // 씬에 배치된 PlayBtn의 원래 위치를 자동으로 저장
        PlayBtnOriginalPos = PlayBtn.anchoredPosition;
        SettingBtnOriginalPos = SettingBtn.anchoredPosition;
        ExitBtnOriginalPos = ExitBtn.anchoredPosition;

        // 시작할 때 메인 메뉴 그룹은 화면 밖(오른쪽)에 가 있도록 초기화
        MainMenuBtnGroup.anchoredPosition = new Vector2(2500, 0);
        if (bookshelfEmpty != null) bookshelfEmpty.Initialize();
        
        if (dimBackground != null)
        {
            dimBackground.alpha = 0f;
        }

        if (audioSource == null)
        {
            audioSource = GetComponent<AudioSource>();
        }
    }

    void Update()
    {
        // 챕터 화면이 열려있을 때만 ESC로 뒤로가기
        if (isChapterOpen && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            OnBackButtonClick();
        }
    }

    public void OnPlayBtnClick()
    {
        PlaySound(clickSound);
        isChapterOpen = true;

        PlayBtn.DOKill();
        MainMenuBtnGroup.DOKill();
        if (bookshelfEmpty != null) bookshelfEmpty.KillTween();

        Sequence mySequence = DOTween.Sequence();

        // 1. 플레이 버튼, 설정 버튼, 종료 버튼이 사라집니다.
        float stagger = 0.08f; // 버튼 간 시차 (원하는 대로 조절)

        mySequence.Insert(0f,          PlayBtn.DOAnchorPos(new Vector2(2500, -21), duration).SetEase(Ease.InExpo));

        mySequence.Insert(stagger,     SettingBtn.DOAnchorPos(new Vector2(2500, -184), duration).SetEase(Ease.InExpo));
        
        mySequence.Insert(stagger * 2, ExitBtn.DOAnchorPos(new Vector2(2500, -334), duration).SetEase(Ease.InExpo));

        // 2. 지정한 시간만큼 대기합니다.
        mySequence.AppendInterval(delayTime);

        // 3. 챕터 버튼 그룹이 들어오고 책장도 함께 표시됩니다.
        mySequence.Append(MainMenuBtnGroup.DOAnchorPos(Vector2.zero, duration).SetEase(Ease.OutExpo));
        
        if (bookshelfEmpty != null)
        {
            mySequence.Join(bookshelfEmpty.MoveIn(duration));
        }
    }

    // ESC 키로 호출 — 처음 상태로 되돌리는 시퀀스
    public void OnBackButtonClick()
    {
        isChapterOpen = false;

        PlayBtn.DOKill();
        MainMenuBtnGroup.DOKill();
        if (bookshelfEmpty != null) bookshelfEmpty.KillTween();

        Sequence backSequence = DOTween.Sequence();

        // 1. 챕터 버튼 그룹과 책장이 화면 밖으로 나갑니다.
        backSequence.Append(MainMenuBtnGroup.DOAnchorPos(new Vector2(2500, 0), duration).SetEase(Ease.InExpo));

        if (bookshelfEmpty != null)
        {
            backSequence.Join(bookshelfEmpty.MoveOut(duration));
        }

        // 2. 잠깐 대기 후
        backSequence.AppendInterval(delayTime);

        // 3. 플레이 버튼, 설정 버튼, 종료 버튼이 저장해둔 원래 위치로 정확히 돌아옴
        float stagger = 0.08f; // 버튼 간 시차

        backSequence.Append(PlayBtn.DOAnchorPos(PlayBtnOriginalPos, duration).SetEase(Ease.OutExpo));
        
        backSequence.Insert(backSequence.Duration() - duration + stagger, SettingBtn.DOAnchorPos(SettingBtnOriginalPos, duration).SetEase(Ease.OutExpo));

        backSequence.Insert(backSequence.Duration() - duration + stagger * 2, ExitBtn.DOAnchorPos(ExitBtnOriginalPos, duration).SetEase(Ease.OutExpo));
    }

    public void PlayHoverSound()
    {
        PlaySound(hoverSound);
    }

    private void PlaySound(AudioClip clip)
    {
        if (audioSource != null && clip != null)
        {
            audioSource.PlayOneShot(clip);
        }
    }
}