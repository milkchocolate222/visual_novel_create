using DG.Tweening;
using UnityEngine;
using UnityEngine.EventSystems;

public class ButtonHoverEffect : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    public float targetScale = 1.15f;
    public float duration = 0.2f;

    private RectTransform target;
    private Vector3 originalScale;
    private Tween scaleTween;

    private void Awake()
    {
        target = GetComponent<RectTransform>();
        if (target == null)
        {
            Debug.LogWarning("[버튼 호버] RectTransform이 필요합니다.", this);
            enabled = false;
            return;
        }

        originalScale = target.localScale;
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        AnimateScale(originalScale * targetScale);
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        AnimateScale(originalScale);
    }

    private void AnimateScale(Vector3 scale)
    {
        if (target == null) return;

        if (scaleTween != null && scaleTween.IsActive())
        {
            scaleTween.Kill();
        }

        scaleTween = target.DOScale(scale, Mathf.Max(0f, duration)).SetEase(Ease.OutQuad);
    }

    private void OnDisable()
    {
        if (scaleTween != null && scaleTween.IsActive())
        {
            scaleTween.Kill();
        }

        if (target != null)
        {
            target.localScale = originalScale;
        }
    }
}
