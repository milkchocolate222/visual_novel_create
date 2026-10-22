using UnityEngine;
using UnityEngine.EventSystems; // 마우스 이벤트를 감지하기 위해 필수!
using DG.Tweening;

// 이 스크립트를 넣으면 마우스 감지 컴포넌트가 자동으로 함께 붙습니다.
public class ButtonHoverEffect : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    [Header("설정")]
    public float targetScale = 1.1f; // 마우스를 올렸을 때 커질 비율 (1.15배)
    public float duration = 0.1f;    // 커지는 데 걸리는 시간 (0.2초)

    private Vector3 originalScale;

    void Start()
    {
        // 버튼의 원래 크기(기본 1, 1, 1)를 기억해 둡니다.
        originalScale = transform.localScale;
    }

    // 1. 마우스가 버튼 위에 올라갔을 때 실행
    public void OnPointerEnter(PointerEventData eventData)
    {
        // 혹시 실행 중이던 트윈이 있다면 끄고, 새로 부드럽게 키웁니다.
        transform.DOScale(originalScale * targetScale, duration)
                 .SetEase(Ease.OutQuad); // 부드럽게 감속하며 커짐
    }

    // 2. 마우스가 버튼 밖으로 나갔을 때 실행
    public void OnPointerExit(PointerEventData eventData)
    {
        // 원래 크기로 부드럽게 돌려놓습니다.
        transform.DOScale(originalScale, duration)
                .SetEase(Ease.OutQuad);
    }

    // 오브젝트가 사라질 때 도트윈 버그 방지를 위해 꺼주기
    void OnDestroy()
    {
        transform.DOKill();
    }
}