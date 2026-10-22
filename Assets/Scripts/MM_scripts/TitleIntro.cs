using UnityEngine;
using DG.Tweening;

public class TitleIntro : MonoBehaviour
{
    public RectTransform TitleImage; // 제목 이미지
    public float duration = 1.2f;   // 내려오는 데 걸리는 시간
    public float startYOffset = 800f; // 화면 위 얼마나 멀리서 시작할지

    void Start()
    {
        // 1. 목표 위치(에디터에서 잡은 위치)를 미리 기억합니다.
        Vector2 targetPos = TitleImage.anchoredPosition;

        // 2. 시작하자마자 이미지를 화면 위쪽(Y축 +)으로 강제 이동시킵니다.
        TitleImage.anchoredPosition = new Vector2(targetPos.x, targetPos.y + startYOffset);

        // 3. 도트윈으로 원래 목표 위치까지 부드럽게 내려보냅니다.
        // Ease.OutBack을 쓰면 살짝 내려왔다가 띠용- 하고 튕기는 탄성 효과가 납니다!
        TitleImage.DOAnchorPos(targetPos, duration)
                .SetEase(Ease.OutBounce)
                  .SetDelay(0.5f); // 게임 켜지고 0.5초 뒤에 시작하게 설정
    }
}