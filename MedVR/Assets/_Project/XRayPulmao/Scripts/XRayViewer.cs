using System;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MedTotemGames.MedFraturaRaioX
{
    /// <summary>
    /// Visualizador de Raio X em UI: zoom (botões, roda do mouse, pinça), arrastar, girar 90°, espelhar,
    /// brilho/contraste/gama/negativo (via shader) e detecção de toque na imagem (coordenada normalizada).
    /// Deve ficar no RectTransform da "janela" (viewport). A hierarquia interna é criada em <see cref="Build"/>.
    /// </summary>
    public class XRayViewer : MonoBehaviour,
        IPointerDownHandler, IPointerUpHandler, IDragHandler, IScrollHandler
    {
        [Header("Zoom")]
        [SerializeField] private float minZoom = 1f;
        [SerializeField] private float maxZoom = 6f;
        [Tooltip("Fator aplicado por clique nos botões de zoom.")]
        [SerializeField] private float buttonZoomStep = 1.5f;
        [SerializeField] private float wheelZoomSpeed = 0.15f;
        [SerializeField] private float animDuration = 0.25f;

        [Header("Toque")]
        [Tooltip("Distância máxima (px de tela) que o dedo pode andar para contar como toque e não como arrasto.")]
        [SerializeField] private float tapMaxMove = 25f;
        [SerializeField] private float tapMaxDuration = 0.6f;

        [Header("Ajustes de imagem (limites)")]
        [SerializeField] private Vector2 brightnessRange = new Vector2(-0.5f, 0.5f);
        [SerializeField] private Vector2 contrastRange = new Vector2(0.4f, 2.5f);

        /// <summary>Toque simples na imagem. Coordenada normalizada (0..1), origem topo-esquerdo.</summary>
        public event Action<Vector2> ImageTapped;

        [Header("Hierarquia (criada pelo FractureGameUIBuilder)")]
        [SerializeField] internal RectTransform content;
        [SerializeField] internal RectTransform imageRect;
        [SerializeField] internal RawImage image;
        [SerializeField] internal RectTransform overlay;

        public RectTransform Overlay => overlay;
        public RawImage ImageGraphic => image;
        public Vector2 BrightnessRange => brightnessRange;
        public Vector2 ContrastRange => contrastRange;
        public float Brightness { get; private set; }
        public float Contrast { get; private set; } = 1f;
        public bool Inverted { get; private set; }
        public bool InteractionEnabled { get; set; } = true;
        public bool TapEnabled { get; set; }

        private RectTransform viewport;
        private Material material;
        private float zoom = 1f;
        private float rotationFitFactor = 1f;
        private int rotationSteps;
        private bool flipped;
        private Tween viewTween;

        private readonly Dictionary<int, Vector2> pointers = new Dictionary<int, Vector2>();
        private readonly List<XRayShapeGraphic> shapes = new List<XRayShapeGraphic>();
        private Vector2 tapStartPos;
        private float tapStartTime;
        private bool tapCandidate;

        private static readonly int BrightnessId = Shader.PropertyToID("_Brightness");
        private static readonly int ContrastId = Shader.PropertyToID("_Contrast");
        private static readonly int InvertId = Shader.PropertyToID("_Invert");
        private static readonly int GammaId = Shader.PropertyToID("_Gamma");

        private float ContentScale => zoom * rotationFitFactor;

        // ================================================================ CONSTRUÇÃO

        /// <summary>Cria a hierarquia do visualizador (usado pelo builder, em tempo de edição ou de execução).</summary>
        internal void CreateHierarchy(Color backgroundColor)
        {
            Image bg = gameObject.GetComponent<Image>();
            if (bg == null) bg = gameObject.AddComponent<Image>();
            bg.color = backgroundColor;
            bg.raycastTarget = true;
            if (gameObject.GetComponent<RectMask2D>() == null) gameObject.AddComponent<RectMask2D>();

            content = XRayUI.CreateRect("Content", transform);
            content.anchorMin = content.anchorMax = content.pivot = new Vector2(0.5f, 0.5f);

            imageRect = XRayUI.CreateRect("XRayImage", content);
            imageRect.anchorMin = imageRect.anchorMax = imageRect.pivot = new Vector2(0.5f, 0.5f);
            image = imageRect.gameObject.AddComponent<RawImage>();
            image.raycastTarget = false;

            overlay = XRayUI.CreateRect("Overlay", imageRect);
            XRayUI.Stretch(overlay);
        }

        /// <summary>Prepara o visualizador em tempo de execução (material de brilho/contraste).</summary>
        public void Initialize(Shader xrayShader)
        {
            viewport = (RectTransform)transform;
            if (content == null || imageRect == null || image == null || overlay == null)
            {
                Debug.LogError("[FraturaRaioX] XRayViewer sem hierarquia. Recrie o prefab da UI.");
                return;
            }

            if (xrayShader != null)
            {
                material = new Material(xrayShader) { name = "XRayAdjust (Instance)" };
                image.material = material;
            }
            else
            {
                Debug.LogWarning("[FraturaRaioX] Shader do Raio X não atribuído: brilho/contraste desativados.");
            }
            ApplyAdjustments();
        }

        private void OnDestroy()
        {
            viewTween?.Kill();
            if (content != null) content.DOKill();
            if (material != null) Destroy(material);
        }

        // ================================================================ IMAGEM

        public void SetTexture(Texture texture)
        {
            ImageGraphic.texture = texture;
            ClearOverlay();
            ResetView(false);
        }

        /// <summary>Recalcula o tamanho da imagem para caber na janela (chamar se a janela mudar de tamanho).</summary>
        public void RefreshLayout()
        {
            Texture tex = ImageGraphic != null ? ImageGraphic.texture : null;
            if (tex == null || viewport == null) return;

            Vector2 vp = viewport.rect.size;
            float iw = tex.width, ih = tex.height;
            float fit = Mathf.Min(vp.x / iw, vp.y / ih);
            imageRect.sizeDelta = new Vector2(iw * fit, ih * fit);

            bool sideways = (rotationSteps & 1) == 1;
            float fitRot = sideways ? Mathf.Min(vp.x / ih, vp.y / iw) : fit;
            rotationFitFactor = fitRot / fit;
        }

        // ================================================================ VISTA

        public void ResetView(bool animated)
        {
            rotationSteps = 0;
            flipped = false;
            zoom = minZoom;
            RefreshLayout();
            ApplyView(Vector2.zero, animated);
        }

        public void ZoomIn() => ZoomAroundViewportPoint(zoom * buttonZoomStep, Vector2.zero, true);
        public void ZoomOut() => ZoomAroundViewportPoint(zoom / buttonZoomStep, Vector2.zero, true);

        public void Rotate(int direction)
        {
            rotationSteps = (rotationSteps + (direction >= 0 ? 1 : -1) + 4) % 4;
            RefreshLayout();
            ApplyView(content.anchoredPosition, true);
        }

        public void ToggleFlip()
        {
            flipped = !flipped;
            ApplyView(content.anchoredPosition, true);
        }

        private void ZoomAroundViewportPoint(float newZoom, Vector2 viewportPoint, bool animated)
        {
            newZoom = Mathf.Clamp(newZoom, minZoom, maxZoom);
            float oldScale = ContentScale;
            zoom = newZoom;
            float ratio = ContentScale / oldScale;
            Vector2 pan = content.anchoredPosition;
            Vector2 newPan = viewportPoint - (viewportPoint - pan) * ratio;
            ApplyView(newPan, animated);
        }

        private void ApplyView(Vector2 pan, bool animated)
        {
            float s = ContentScale;
            pan = ClampPan(pan, s);
            Vector3 scale = new Vector3(flipped ? -s : s, s, 1f);
            Vector3 euler = new Vector3(0f, 0f, -90f * rotationSteps);

            viewTween?.Kill();
            content.DOKill();
            if (animated && animDuration > 0f)
            {
                Sequence seq = DOTween.Sequence().SetTarget(content);
                seq.Join(content.DOAnchorPos(pan, animDuration).SetEase(Ease.OutCubic));
                seq.Join(content.DOScale(scale, animDuration).SetEase(Ease.OutCubic));
                seq.Join(content.DOLocalRotateQuaternion(Quaternion.Euler(euler), animDuration).SetEase(Ease.OutCubic));
                seq.OnUpdate(UpdateShapesThickness);
                seq.OnComplete(UpdateShapesThickness);
                viewTween = seq;
            }
            else
            {
                content.anchoredPosition = pan;
                content.localScale = scale;
                content.localRotation = Quaternion.Euler(euler);
                UpdateShapesThickness();
            }
        }

        private Vector2 ClampPan(Vector2 pan, float scale)
        {
            Vector2 img = imageRect.sizeDelta * scale;
            if ((rotationSteps & 1) == 1) img = new Vector2(img.y, img.x);
            Vector2 vp = viewport.rect.size;
            float mx = Mathf.Max(0f, (img.x - vp.x) * 0.5f);
            float my = Mathf.Max(0f, (img.y - vp.y) * 0.5f);
            return new Vector2(Mathf.Clamp(pan.x, -mx, mx), Mathf.Clamp(pan.y, -my, my));
        }

        // ================================================================ AJUSTES

        public void SetBrightness(float value) { Brightness = value; ApplyAdjustments(); }
        public void SetContrast(float value) { Contrast = value; ApplyAdjustments(); }
        public void ToggleInvert() { Inverted = !Inverted; ApplyAdjustments(); }

        public void ResetAdjustments()
        {
            Brightness = 0f;
            Contrast = 1f;
            Inverted = false;
            ApplyAdjustments();
        }

        private void ApplyAdjustments()
        {
            if (material == null) return;
            material.SetFloat(BrightnessId, Brightness);
            material.SetFloat(ContrastId, Contrast);
            material.SetFloat(InvertId, Inverted ? 1f : 0f);
            material.SetFloat(GammaId, 1f);
        }

        // ================================================================ OVERLAY

        /// <summary>Posição local (no Overlay) de uma coordenada normalizada topo-esquerdo.</summary>
        public Vector2 NormalizedToOverlay(Vector2 uv)
        {
            Rect r = Overlay.rect;
            return new Vector2(r.xMin + uv.x * r.width, r.yMax - uv.y * r.height);
        }

        public Vector2 OverlaySize => Overlay.rect.size;

        public void RegisterShape(XRayShapeGraphic shape)
        {
            if (shape == null || shapes.Contains(shape)) return;
            shapes.Add(shape);
            shape.ThicknessScale = 1f / Mathf.Max(0.0001f, Mathf.Abs(content.localScale.y));
        }

        public void UnregisterShape(XRayShapeGraphic shape) => shapes.Remove(shape);

        public void ClearOverlay()
        {
            shapes.Clear();
            if (Overlay == null) return;
            for (int i = Overlay.childCount - 1; i >= 0; i--)
            {
                Transform child = Overlay.GetChild(i);
                child.DOKill();
                Destroy(child.gameObject);
            }
        }

        private void UpdateShapesThickness()
        {
            float inv = 1f / Mathf.Max(0.0001f, Mathf.Abs(content.localScale.y));
            for (int i = shapes.Count - 1; i >= 0; i--)
            {
                if (shapes[i] == null) { shapes.RemoveAt(i); continue; }
                shapes[i].ThicknessScale = inv;
            }
        }

        // ================================================================ ENTRADA

        public void OnPointerDown(PointerEventData eventData)
        {
            if (!InteractionEnabled) return;
            pointers[eventData.pointerId] = eventData.position;

            tapCandidate = pointers.Count == 1;
            tapStartPos = eventData.position;
            tapStartTime = Time.unscaledTime;
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            bool wasTracked = pointers.Remove(eventData.pointerId);
            if (!InteractionEnabled || !wasTracked) return;

            if (tapCandidate && pointers.Count == 0
                && (eventData.position - tapStartPos).magnitude <= tapMaxMove
                && Time.unscaledTime - tapStartTime <= tapMaxDuration)
            {
                tapCandidate = false;
                if (TapEnabled && TryScreenToNormalized(eventData.position, eventData.pressEventCamera, out Vector2 uv))
                    ImageTapped?.Invoke(uv);
            }
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (!InteractionEnabled || !pointers.ContainsKey(eventData.pointerId)) return;

            Vector2 newPos = eventData.position;
            Vector2 oldPos = pointers[eventData.pointerId];
            if ((newPos - tapStartPos).magnitude > tapMaxMove) tapCandidate = false;

            Camera cam = eventData.pressEventCamera;
            if (pointers.Count >= 2)
            {
                // Pinça: usa o outro dedo como referência.
                Vector2 other = Vector2.zero;
                foreach (var kv in pointers) if (kv.Key != eventData.pointerId) { other = kv.Value; break; }

                float oldDist = Vector2.Distance(oldPos, other);
                float newDist = Vector2.Distance(newPos, other);
                Vector2 oldMid = ScreenToViewport((oldPos + other) * 0.5f, cam);
                Vector2 newMid = ScreenToViewport((newPos + other) * 0.5f, cam);

                content.DOKill();
                viewTween?.Kill();
                content.anchoredPosition += newMid - oldMid;
                if (oldDist > 1f) ZoomAroundViewportPoint(zoom * (newDist / oldDist), newMid, false);
                else ApplyView(content.anchoredPosition, false);
                tapCandidate = false;
            }
            else
            {
                Vector2 delta = ScreenToViewport(newPos, cam) - ScreenToViewport(oldPos, cam);
                content.DOKill();
                viewTween?.Kill();
                ApplyView(content.anchoredPosition + delta, false);
            }

            pointers[eventData.pointerId] = newPos;
        }

        public void OnScroll(PointerEventData eventData)
        {
            if (!InteractionEnabled) return;
            float dir = eventData.scrollDelta.y;
            if (Mathf.Approximately(dir, 0f)) return;
            Vector2 p = ScreenToViewport(eventData.position, eventData.enterEventCamera);
            ZoomAroundViewportPoint(zoom * (1f + Mathf.Sign(dir) * wheelZoomSpeed), p, false);
        }

        private void OnDisable()
        {
            pointers.Clear();
            tapCandidate = false;
        }

        private Vector2 ScreenToViewport(Vector2 screen, Camera cam)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(viewport, screen, cam, out Vector2 local);
            // O pivot do viewport pode não ser o centro: converte para "relativo ao centro", espaço do anchoredPosition do conteúdo.
            return local - viewport.rect.center;
        }

        private bool TryScreenToNormalized(Vector2 screen, Camera cam, out Vector2 uv)
        {
            uv = default;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(imageRect, screen, cam, out Vector2 local)) return false;
            Rect r = imageRect.rect;
            uv = new Vector2((local.x - r.xMin) / r.width, (r.yMax - local.y) / r.height);
            return uv.x >= 0f && uv.x <= 1f && uv.y >= 0f && uv.y <= 1f;
        }
    }
}
