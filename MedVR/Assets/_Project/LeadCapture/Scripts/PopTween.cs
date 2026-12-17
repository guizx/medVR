using System;
using DG.Tweening;
using UnityEngine;

namespace MedTotemGames
{
    /// <summary>
    /// Entrada e saída com escala. A entrada toca sempre que o objeto é ativado.
    /// O ponto de onde ele cresce é o pivô do RectTransform.
    /// </summary>
    public class PopTween : MonoBehaviour
    {
        [SerializeField] private float startScale = 0.8f;
        [SerializeField] private float showDuration = 0.35f;
        [SerializeField] private Ease showEase = Ease.OutBack;
        [SerializeField] private float overshoot = 1.2f;
        [SerializeField] private float hideDuration = 0.25f;
        [SerializeField] private Ease hideEase = Ease.InBack;
        [Tooltip("Opcional: também aparece e some com transparência.")]
        [SerializeField] private CanvasGroup canvasGroup;

        private Sequence sequence;

        private void OnEnable()
        {
            transform.localScale = Vector3.one * startScale;
            Play(1f, showDuration, showEase);

            if (canvasGroup != null)
            {
                canvasGroup.alpha = 0f;
                canvasGroup.blocksRaycasts = true;
                sequence.Join(canvasGroup.DOFade(1f, showDuration * 0.5f));
            }
        }

        private void OnDisable()
        {
            sequence?.Kill();
        }

        /// <summary>Encolhe, desativa o objeto e então chama onHidden.</summary>
        public void Hide(Action onHidden = null)
        {
            Play(startScale, hideDuration, hideEase);

            if (canvasGroup != null)
            {
                canvasGroup.blocksRaycasts = false;
                sequence.Join(canvasGroup.DOFade(0f, hideDuration));
            }

            sequence.OnComplete(() =>
            {
                gameObject.SetActive(false);
                onHidden?.Invoke();
            });
        }

        private void Play(float scale, float duration, Ease ease)
        {
            sequence?.Kill();
            sequence = DOTween.Sequence().SetUpdate(true).SetLink(gameObject);
            sequence.Append(transform.DOScale(scale, duration).SetEase(ease, overshoot));
        }
    }
}
