using DG.Tweening;
using UnityEngine;

namespace MedTotemGames
{
    /// <summary>Dá uma volta no eixo Y a cada intervalo, enquanto o objeto está ativo.</summary>
    public class SpinTween : MonoBehaviour
    {
        [Tooltip("Pausa entre as voltas, em segundos.")]
        [SerializeField] private float interval = 1f;
        [SerializeField] private float duration = 0.8f;
        [SerializeField] private Ease ease = Ease.InOutCubic;

        private Sequence sequence;

        private void OnEnable()
        {
            transform.localRotation = Quaternion.identity;
            sequence = DOTween.Sequence().SetUpdate(true).SetLink(gameObject).SetLoops(-1);
            sequence.Append(transform.DOLocalRotate(new Vector3(0f, 360f, 0f), duration, RotateMode.FastBeyond360).SetEase(ease));
            sequence.AppendInterval(interval);
        }

        private void OnDisable()
        {
            sequence?.Kill();
        }
    }
}
