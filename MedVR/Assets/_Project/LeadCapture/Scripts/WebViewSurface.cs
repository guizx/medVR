using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MedTotemGames
{
    /// <summary>
    /// Mostra a webview em um RawImage e repassa o toque e a rolagem para a página.
    /// </summary>
    [RequireComponent(typeof(RawImage))]
    public class WebViewSurface : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IDragHandler, IScrollHandler
    {
        private const int NoPointer = int.MinValue;

        [Tooltip("Largura da página em pixels CSS. Valores menores deixam o site maior na tela.")]
        [SerializeField] private int cssWidth = 720;
        [Tooltip("Diminua se a rolagem ficar lenta no totem. Abaixo de 1 o texto perde nitidez.")]
        [SerializeField, Range(0.5f, 1f)] private float resolutionScale = 1f;
        [SerializeField] private float scrollSpeed = 120f;

        private RawImage image;
        private EdgeWebView webView;
        private int activePointer = NoPointer;

        public float PixelRatio => Mathf.Max(0.5f, PixelSize.x * resolutionScale / cssWidth);

        public Vector2Int CssSize
        {
            get
            {
                Vector2 pixels = PixelSize;
                return new Vector2Int(cssWidth, Mathf.Max(1, Mathf.RoundToInt(cssWidth * pixels.y / pixels.x)));
            }
        }

        private RectTransform Area => (RectTransform)transform;

        // A escala do Canvas, e não a do objeto, para a animação de abertura não alterar o tamanho da página.
        private Vector2 PixelSize => Area.rect.size * GetComponentInParent<Canvas>(true).rootCanvas.scaleFactor;

        public void Attach(EdgeWebView target)
        {
            if (image == null)
            {
                image = GetComponent<RawImage>();
            }

            webView = target;
            activePointer = NoPointer;
            image.texture = target?.Texture;
            image.enabled = false;
        }

        private void Update()
        {
            if (webView != null && webView.UpdateTexture())
            {
                image.enabled = true;
            }
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (webView == null || activePointer != NoPointer)
            {
                return;
            }

            activePointer = eventData.pointerId;
            webView.SendTouch("touchStart", ToCss(eventData));
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (webView != null && eventData.pointerId == activePointer)
            {
                webView.SendTouch("touchMove", ToCss(eventData));
            }
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (webView == null || eventData.pointerId != activePointer)
            {
                return;
            }

            activePointer = NoPointer;
            webView.SendTouch("touchEnd", ToCss(eventData));
        }

        public void OnScroll(PointerEventData eventData)
        {
            webView?.SendScroll(ToCss(eventData), -eventData.scrollDelta.y * scrollSpeed);
        }

        private Vector2 ToCss(PointerEventData eventData)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(
                Area, eventData.position, eventData.pressEventCamera, out Vector2 local);
            Rect rect = Area.rect;
            Vector2Int size = CssSize;
            float x = Mathf.Clamp01((local.x - rect.xMin) / rect.width);
            float y = Mathf.Clamp01((rect.yMax - local.y) / rect.height);
            return new Vector2(x * size.x, y * size.y);
        }
    }
}
