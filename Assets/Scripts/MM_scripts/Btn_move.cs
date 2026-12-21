using DG.Tweening;
using UnityEngine;

public class Btn_move : MonoBehaviour
{
    [Min(0f)]
    public float hiddenOffsetX = 2500f;

    private RectTransform target;
    private Vector2 visiblePosition;
    private Vector2 hiddenPosition;
    private bool isInitialized;

    public void Initialize()
    {
        target = GetComponent<RectTransform>();
        if (target == null)
        {
            Debug.LogError("[책장 이동] RectTransform이 필요합니다.", this);
            return;
        }

        target.DOKill();
        visiblePosition = target.anchoredPosition;
        hiddenPosition = visiblePosition + Vector2.right * hiddenOffsetX;
        target.anchoredPosition = hiddenPosition;
        isInitialized = true;
    }

    public Tween MoveIn(float duration)
    {
        if (!isInitialized) Initialize();
        if (target == null) return null;

        target.DOKill();
        return target.DOAnchorPos(visiblePosition, duration).SetEase(Ease.OutExpo);
    }

    public Tween MoveOut(float duration)
    {
        if (!isInitialized) Initialize();
        if (target == null) return null;

        target.DOKill();
        return target.DOAnchorPos(hiddenPosition, duration).SetEase(Ease.InExpo);
    }

    public void KillTween()
    {
        if (target != null) target.DOKill();
    }
}
