using System;
using System.Collections;
using System.Collections.Generic;
using DG.Tweening;
using MedTotemGames.MedFraturaRaioX;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MedTotemGames.MedPulmaoRaioX
{
    /// <summary>
    /// Raio-X de pulmão na tela do computador (canvas world space). Mesmo visualizador do Pulmão Raio X do totem:
    /// zoom, girar, espelhar, negativo, brilho e contraste. O jogador toca na área do problema e confirma,
    /// ou responde "PULMÃO NORMAL". Depois mostra ACERTOU/ERROU com a marcação do médico e chama o callback.
    /// A UI é gerada em código dentro de <see cref="container"/> numa escala própria (px virtuais).
    /// </summary>
    public class LungXRayComputerPanel : MonoBehaviour
    {
        [Header("Referências")]
        [Tooltip("Área do computador onde o raio-X aparece (ex.: ComputerVerticalContainer).")]
        [SerializeField] private RectTransform container;
        [Tooltip("Objetos do container escondidos enquanto o raio-X está aberto.")]
        [SerializeField] private List<GameObject> hideWhileOpen = new List<GameObject>();
        [SerializeField] private Shader xrayShader;
        [SerializeField] private XRayUIStyle style = new XRayUIStyle();

        [Header("Estilo das outras telas do computador")]
        [Tooltip("Botão amarelo de referência (ex.: pbRankingButton).")]
        [SerializeField] private Image buttonSource;
        [Tooltip("Contorno amarelo de referência (ex.: Border/Outline).")]
        [SerializeField] private Image outlineSource;
        [SerializeField] private TMP_FontAsset textFont;
        [SerializeField] private Color accentYellow = new Color(0.851f, 0.918f, 0.098f, 1f);
        [SerializeField] private Color buttonTextColor = new Color(0.196f, 0.196f, 0.196f, 1f);
        [SerializeField] private string continueLabel = "CONTINUAR";
        [Tooltip("Efeito tocado na tela quando o jogador acerta (ex.: Confetti_directional_multicolor). É clonado.")]
        [SerializeField] private GameObject correctVfx;
        [SerializeField] private float continueButtonDelay = 0.8f;

        public enum LayoutMode
        {
            [Tooltip("Tela do computador: imagem à esquerda, ferramentas à direita.")] Computer,
            [Tooltip("Canvas na parede: filme no negatoscópio, cabeçalho acima e controles abaixo.")] Wall
        }

        [Header("Modo")]
        [SerializeField] private LayoutMode layoutMode = LayoutMode.Computer;

        [Header("Parede (px virtuais, a partir do canto superior esquerdo do canvas)")]
        [Tooltip("Área do filme: deve cobrir o painel iluminado do negatoscópio.")]
        [SerializeField] private Rect wallViewerRect = new Rect(390f, 640f, 620f, 680f);
        [Tooltip("Coluna de ícones de ferramentas na borda direita da carcaça.")]
        [SerializeField] private Rect wallToolsRect = new Rect(1030f, 640f, 44f, 720f);
        [SerializeField] private float wallToolSpacing = 40f;
        [Tooltip("Faixa de baixo da carcaça, à esquerda do interruptor: botão confirmar/continuar.")]
        [SerializeField] private Rect wallConfirmRect = new Rect(390f, 1380f, 460f, 70f);
        [Tooltip("Resultado (título + achado), sobre a parte de baixo do filme.")]
        [SerializeField] private Rect wallResultRect = new Rect(390f, 1000f, 620f, 320f);
        [SerializeField] private Color wallResultColor = new Color(0.05f, 0.06f, 0.06f, 0.88f);
        [SerializeField] private string wallConfirmLabel = "CONFIRMAR";
        [Tooltip("Quantos níveis os botões de brilho e contraste percorrem.")]
        [SerializeField] private int wallAdjustSteps = 5;
        [SerializeField] private WallIcons wallIcons = new WallIcons();

        [Serializable]
        public class WallIcons
        {
            public Sprite zoomIn, zoomOut, rotate, flip, invert, brightness, contrast, reset;
        }
        [Tooltip("De quantas alturas do filme abaixo ele começa a subir.")]
        [SerializeField] private float filmSlideDistance = 1.3f;
        [SerializeField] private float filmSlideDelay = 0.6f;
        [SerializeField] private float filmSlideDuration = 0.9f;
        [Tooltip("Multiplica as fontes no modo parede (o canvas é visto de mais longe).")]
        [SerializeField] private float wallFontScale = 1.15f;

        [Tooltip("Câmera overlay que desenha o canvas da parede sem pós-processamento; recebe a projeção da câmera principal (lente física) para alinhar com o negatoscópio.")]
        [SerializeField] private Camera wallUiCamera;
        [Tooltip("Escala dos sprites fatiados (contornos) no modo parede.")]
        [SerializeField] private float wallSpriteScale = 0.1f;

        private float FontScale => layoutMode == LayoutMode.Wall ? wallFontScale : 1f;

        [Header("Layout (px virtuais)")]
        [Tooltip("Largura virtual da UI; a altura segue a proporção do container.")]
        [SerializeField] private float virtualWidth = 1446f;
        [SerializeField] private float sideLayoutMargin = 16f;
        [SerializeField] private FractureUIBuildSettings layout = new FractureUIBuildSettings
        {
            sideMargin = 18f,
            headerTop = 14f,
            headerHeight = 120f,
            answerRowBottom = 18f,
            answerRowHeight = 96f,
            slidersHeight = 70f,
            toolbarHeight = 72f,
            rowSpacing = 12f,
            viewerFrameThickness = 6f,
            yesLabel = "",
            noLabel = "PULMÃO NORMAL",
        };

        [Header("Textos")]
        [SerializeField] private string markModeText = "TOQUE NA ÁREA DO PROBLEMA\nOU INFORME QUE O PULMÃO ESTÁ NORMAL";
        [SerializeField] private string markOnlyText = "TOQUE NA ÁREA DO PROBLEMA\nE CONFIRME A MARCAÇÃO";
        [SerializeField] private string markPlacedText = "CONFIRME A MARCAÇÃO\nOU TOQUE NELA PARA REMOVER";
        [SerializeField] private string headerFormat = "{0}";
        [SerializeField] private string correctTitle = "ACERTOU!";
        [SerializeField] private string wrongTitle = "ERROU!";
        [SerializeField] private string wrongAreaPrefix = "O PROBLEMA ESTAVA EM OUTRA ÁREA";
        [SerializeField] private string normalMarkedPrefix = "ESTE PULMÃO NÃO TINHA PROBLEMA";
        [Tooltip("{0} = nome do achado, {1} = descrição.")]
        [SerializeField] private string findingDetailFormat = "<color=#D9EA19>{0}</color>\n<size=75%>{1}</size>";

        [Header("Marcação")]
        [Range(0.03f, 0.5f)] [SerializeField] private float markerSize = 0.16f;
        [Range(0f, 0.2f)] [SerializeField] private float hitTolerance = 0.03f;
        [SerializeField] private Color markerColor = new Color(0.851f, 0.922f, 0.086f, 1f);
        [SerializeField] private float markerThickness = 6f;
        [SerializeField] private Color annotationColor = new Color(1f, 0.22f, 0.22f, 1f);
        [SerializeField] private float annotationThickness = 5f;

        [Header("Tempos")]
        [SerializeField] private float suspenseDuration = 1.6f;

        private FractureGameUI ui;
        private RectTransform root;
        private XRayViewer viewer;
        private LungCase current;
        private Texture2D texture;
        private XRayShapeGraphic marker;
        private Vector2 markerUv;
        private bool answering;
        private bool lastAnswerCorrect;
        private readonly List<GameObject> spawnedVfx = new List<GameObject>();
        private Action<bool> onFinished;
        private Button brightnessButton, contrastButton;
        private CanvasGroup wallToolsGroup;

        public bool IsOpen => root != null && root.gameObject.activeSelf;

        // ================================================================ API

        /// <summary>Linha de cima da coluna direita (ex.: nome, idade e código do paciente).</summary>
        public string PatientLine { get; set; }
        /// <summary>false = sem o botão "PULMÃO NORMAL": o jogador precisa marcar uma área.</summary>
        public bool AllowNormalAnswer { get; set; }

        private void Start()
        {
            // Parede: monta a UI antes, para não travar o blend da câmera quando o raio-X abre.
            if (layoutMode == LayoutMode.Wall) EnsureBuilt();
        }

        /// <summary>Carrega a imagem do caso antes de abrir (evita travada na abertura).</summary>
        public void Preload(LungCase lungCase)
        {
            if (lungCase == null) return;
            Texture2D tex = Resources.Load<Texture2D>(lungCase.Image.resourcePath);
            if (tex == null) return;
            if (texture != null && texture != tex) Resources.UnloadAsset(texture);
            texture = tex;
        }

        public void Open(LungCase lungCase, Action<bool> finished)
        {
            EnsureBuilt();
            current = lungCase;
            onFinished = finished;
            answering = false;

            foreach (GameObject go in hideWhileOpen) if (go != null) go.SetActive(false);
            root.gameObject.SetActive(true);
            Canvas.ForceUpdateCanvases();

            Texture2D loaded = Resources.Load<Texture2D>(current.Image.resourcePath);
            if (texture != null && texture != loaded) Resources.UnloadAsset(texture);
            texture = loaded;
            if (texture == null) Debug.LogError($"[PulmaoRaioX] Imagem não encontrada: Resources/{current.Image.resourcePath}");

            marker = null;
            viewer.SetTexture(texture);
            viewer.ResetAdjustments();
            SyncTools();
            viewer.InteractionEnabled = true;
            viewer.TapEnabled = true;

            ui.counterText.text = string.Format(headerFormat, string.IsNullOrEmpty(PatientLine) ? "PACIENTE EM ATENDIMENTO" : PatientLine);
            ui.questionText.text = AllowNormalAnswer ? markModeText : markOnlyText;
            ui.noButton.gameObject.SetActive(AllowNormalAnswer);
            ui.noButton.interactable = true;
            ui.confirmButton.gameObject.SetActive(false);
            ui.nextButton.gameObject.SetActive(false);
            ui.resultBanner.gameObject.SetActive(false);
            ui.annotationToggleButton.gameObject.SetActive(false);
            ui.suspenseGroup.gameObject.SetActive(false);
            ui.viewerFrame.DOKill();
            ui.viewerFrame.color = layoutMode == LayoutMode.Wall ? new Color(0f, 0f, 0f, 0f) : accentYellow;

            RawImage img = viewer.ImageGraphic;
            img.DOKill();
            if (layoutMode == LayoutMode.Wall)
            {
                StartCoroutine(SlideFilmInRoutine());
                return;
            }

            ShowGroup(ui.headerGroup, true, true);
            ShowTools(true, true);
            ShowGroup(ui.answerGroup, true, true);
            img.color = new Color(1f, 1f, 1f, 0f);
            img.DOFade(1f, 0.4f).SetTarget(this);
        }

        /// <summary>Parede: o filme sobe por baixo e se encaixa no negatoscópio; depois aparecem as ferramentas.</summary>
        private IEnumerator SlideFilmInRoutine()
        {
            ShowGroup(ui.headerGroup, false, true);
            ShowTools(false, true);
            ShowGroup(ui.answerGroup, false, true);
            viewer.InteractionEnabled = false;

            RectTransform frame = ui.viewerFrame.rectTransform;
            Vector2 target = new Vector2(wallViewerRect.x, -wallViewerRect.y);
            frame.DOKill();
            frame.anchoredPosition = target + new Vector2(0f, -wallViewerRect.height * filmSlideDistance);
            viewer.ImageGraphic.color = Color.white;
            var group = XRayUI.AddCanvasGroup(frame);
            group.alpha = 0f;

            // Só anima depois que a câmera termina de virar para a parede.
            yield return null;
            Camera mainCam = Camera.main;
            var brain = mainCam != null ? mainCam.GetComponent<Unity.Cinemachine.CinemachineBrain>() : null;
            while (brain != null && brain.IsBlending) yield return null;
            yield return new WaitForSeconds(filmSlideDelay);
            group.DOFade(1f, 0.25f).SetTarget(this);
            yield return frame.DOAnchorPos(target, filmSlideDuration).SetEase(Ease.OutCubic).SetTarget(this).WaitForCompletion();
            frame.DOPunchScale(new Vector3(0.015f, 0.015f, 0f), 0.25f, 4, 0.5f).SetTarget(this);

            viewer.InteractionEnabled = true;
            ShowGroup(ui.headerGroup, true);
            ShowTools(true);
            ShowGroup(ui.answerGroup, true);
        }

        private void LateUpdate()
        {
            if (layoutMode != LayoutMode.Wall || wallUiCamera == null || root == null || !root.gameObject.activeInHierarchy) return;
            Camera main = Camera.main;
            if (main != null && main != wallUiCamera) wallUiCamera.projectionMatrix = main.projectionMatrix;
        }

        public void Close()
        {
            StopAllCoroutines();
            if (wallUiCamera != null) wallUiCamera.ResetProjectionMatrix();
            DOTween.Kill(this);
            foreach (GameObject v in spawnedVfx) if (v != null) Destroy(v);
            spawnedVfx.Clear();
            if (viewer != null) viewer.ClearOverlay();
            if (root != null) root.gameObject.SetActive(false);
            foreach (GameObject go in hideWhileOpen) if (go != null) go.SetActive(true);
            if (texture != null) { Resources.UnloadAsset(texture); texture = null; }
            onFinished = null;
            current = null;
        }

        private void OnDestroy()
        {
            DOTween.Kill(this);
            if (viewer != null) viewer.ImageTapped -= OnImageTapped;
        }

        // ================================================================ CONSTRUÇÃO

        private void EnsureBuilt()
        {
            if (ui != null) return;
            if (container == null) container = (RectTransform)transform;
            Canvas canvas = container.GetComponentInParent<Canvas>();
            if (canvas != null && canvas.renderMode == RenderMode.WorldSpace && canvas.worldCamera == null) canvas.worldCamera = Camera.main;

            // Raiz com escala própria: a UI é montada em "px virtuais" e encolhida para o tamanho do container.
            root = XRayUI.CreateRect("LungXRayRoot", container);
            root.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            root.anchorMin = root.anchorMax = root.pivot = new Vector2(0.5f, 0.5f);
            Vector2 size = container.rect.size;
            float scale = size.x / virtualWidth;
            root.sizeDelta = new Vector2(virtualWidth, size.y / scale);
            root.localScale = Vector3.one * scale;
            root.anchoredPosition = Vector2.zero;

            if (style.font == null)
            {
                TextMeshProUGUI anyText = container.GetComponentInChildren<TextMeshProUGUI>(true);
                if (anyText != null) style.font = anyText.font;
            }

            ui = FractureGameUIBuilder.Build(root, style, layout);
            if (layoutMode == LayoutMode.Wall) ArrangeWall();
            else ArrangeSideBySide();
            if (layoutMode == LayoutMode.Wall)
            {
                // A câmera overlay de UI só enxerga a layer UI; no mundo o canvas fica na layer do container,
                // senão ele é desenhado duas vezes.
                foreach (Transform t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = container.gameObject.layer;
            }
            viewer = ui.viewer;
            viewer.Initialize(xrayShader);
            viewer.ImageTapped += OnImageTapped;

            ui.yesButton.gameObject.SetActive(false);
            ui.zoomOutButton.onClick.AddListener(viewer.ZoomOut);
            ui.zoomInButton.onClick.AddListener(viewer.ZoomIn);
            ui.rotateButton.onClick.AddListener(() => viewer.Rotate(1));
            ui.flipButton.onClick.AddListener(viewer.ToggleFlip);
            ui.invertButton.onClick.AddListener(() => { viewer.ToggleInvert(); SyncTools(); });
            ui.resetButton.onClick.AddListener(() => { viewer.ResetView(true); viewer.ResetAdjustments(); SyncTools(); });

            ui.brightnessSlider.minValue = viewer.BrightnessRange.x;
            ui.brightnessSlider.maxValue = viewer.BrightnessRange.y;
            ui.brightnessSlider.onValueChanged.AddListener(viewer.SetBrightness);
            ui.contrastSlider.minValue = viewer.ContrastRange.x;
            ui.contrastSlider.maxValue = viewer.ContrastRange.y;
            ui.contrastSlider.onValueChanged.AddListener(viewer.SetContrast);

            ui.noButton.onClick.AddListener(OnNormalClicked);
            ui.confirmButton.onClick.AddListener(OnConfirmClicked);
            ui.nextButton.onClick.AddListener(OnContinueClicked);
            if (brightnessButton != null) brightnessButton.onClick.AddListener(() => CycleSlider(ui.brightnessSlider, wallAdjustSteps));
            if (contrastButton != null) contrastButton.onClick.AddListener(() => CycleSlider(ui.contrastSlider, wallAdjustSteps));
            ApplyComputerStyle();

            // Banner de resultado: título em cima, achado embaixo.
            ui.resultTitle.rectTransform.anchorMin = new Vector2(0f, 0.45f);
            ui.resultTitle.fontSizeMax = 64f * FontScale;
            ui.resultTitle.fontSize = 64f * FontScale;
            ui.resultDetail.rectTransform.anchorMax = new Vector2(1f, 0.45f);
            ui.resultDetail.fontSizeMax = 42f * FontScale;
            ui.resultDetail.fontSize = 42f * FontScale;
            ui.resultDetail.fontSizeMin = 26f * FontScale;

            root.gameObject.SetActive(false);
        }

        /// <summary>
        /// A tela do computador é larga: imagem quadrada à esquerda (altura toda) e, à direita, cabeçalho,
        /// ferramentas (grade 3x2), brilho/contraste e as respostas. Mesmos elementos do Pulmão Raio X do totem.
        /// </summary>
        private void ArrangeSideBySide()
        {
            Vector2 size = root.sizeDelta;
            float m = sideLayoutMargin;
            float viewerSide = size.y - m * 2f;
            float colX = m + viewerSide + m;
            float colW = size.x - colX - m;

            Place(ui.viewerFrame.rectTransform, m, m, viewerSide, viewerSide);
            Place((RectTransform)ui.headerGroup.transform, colX + 10f, m + 10f, colW - 20f, 150f);
            Place(ui.resultBanner, colX, m, colW, 470f);

            RectTransform toolbar = (RectTransform)ui.zoomInButton.transform.parent;
            DestroyImmediate(toolbar.GetComponent<HorizontalLayoutGroup>());
            var grid = toolbar.gameObject.AddComponent<GridLayoutGroup>();
            grid.spacing = new Vector2(12f, 12f);
            grid.cellSize = new Vector2((colW - 40f - 24f) / 3f, 58f);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 3;
            grid.childAlignment = TextAnchor.MiddleCenter;
            Place(toolbar, colX + 20f, 200f, colW - 40f, 128f);

            RectTransform sliders = (RectTransform)ui.brightnessSlider.transform.parent.parent;
            Place(sliders, colX + 20f, 356f, colW - 40f, 80f);

            RectTransform answers = (RectTransform)ui.noButton.transform.parent;
            Place(answers, colX + 60f, size.y - m - 30f - 100f, colW - 120f, 100f);
            answers.GetComponent<HorizontalLayoutGroup>().spacing = 16f;
        }

        /// <summary>
        /// Visual igual às outras telas do computador: fundo escuro, contorno amarelo (outline-5px),
        /// botões amarelos (bg-button-yellow) com texto escuro, textos amarelos em FSEmeric Regular.
        /// Ferramentas = botões só com contorno; o ativo (negativo) fica preenchido.
        /// </summary>
        private void ApplyComputerStyle()
        {
            // Multiplicadores de pixel dos sprites são do espaço do canvas; na parede o canvas é bem menor que o do computador.
            float s = layoutMode == LayoutMode.Wall ? wallSpriteScale : root.localScale.x;
            Color yellow = accentYellow;

            if (layoutMode == LayoutMode.Wall)
            {
                // Parede: o filme fica direto no negatoscópio, sem moldura.
                ui.viewerFrame.color = new Color(0f, 0f, 0f, 0f);
            }
            else if (outlineSource != null)
            {
                // Moldura da tela toda, como o Outline das outras telas.
                Image outline = XRayUI.CreateImage("Outline", root, yellow, style, false);
                CopySprite(outline, outlineSource, s);
                outline.raycastTarget = false;
                Place(outline.rectTransform, sideLayoutMargin * 0.5f, sideLayoutMargin * 0.5f,
                    root.sizeDelta.x - sideLayoutMargin, root.sizeDelta.y - sideLayoutMargin);
                outline.transform.SetAsFirstSibling();

                CopySprite(ui.viewerFrame, outlineSource, s);
                ui.viewerFrame.color = yellow;
            }

            Image bannerBg = ui.resultBanner.Find("Background")?.GetComponent<Image>();
            if (bannerBg != null) bannerBg.color = layoutMode == LayoutMode.Wall ? wallResultColor : new Color(0f, 0f, 0f, 0f);

            // "ANALISANDO" sem caixa de fundo: só o texto sobre a imagem.
            Image suspenseBg = ui.suspenseText.transform.parent.GetComponent<Image>();
            if (suspenseBg != null) suspenseBg.enabled = false;

            foreach (TextMeshProUGUI t in root.GetComponentsInChildren<TextMeshProUGUI>(true))
            {
                if (textFont != null) t.font = textFont;
                t.fontStyle = FontStyles.Normal;
                t.color = yellow;
            }
            ui.counterText.color = new Color(1f, 1f, 1f, 0.85f);
            ui.counterText.fontSizeMax = 26f * FontScale;
            ui.questionText.fontSizeMax = 34f * FontScale;
            ui.questionText.fontSizeMin = 18f * FontScale;

            foreach (Button b in new[] { ui.noButton, ui.confirmButton, ui.nextButton })
                StylePrimary(b, s);

            RectTransform toolbar = (RectTransform)ui.zoomInButton.transform.parent;
            foreach (Button b in toolbar.GetComponentsInChildren<Button>(true))
                StyleTool(b, s, false);

            StyleSlider(ui.brightnessSlider);
            StyleSlider(ui.contrastSlider);
        }

        private void StylePrimary(Button b, float s)
        {
            var img = (Image)b.targetGraphic;
            if (buttonSource != null) CopySprite(img, buttonSource, s);
            img.color = Color.white;
            TextMeshProUGUI label = b.GetComponentInChildren<TextMeshProUGUI>(true);
            label.color = buttonTextColor;
            label.fontSizeMax = 38f * FontScale;
            label.fontSize = 38f * FontScale;
        }

        private void StyleTool(Button b, float s, bool active)
        {
            if (layoutMode == LayoutMode.Wall)
            {
                // Só o ícone; o fundo fica invisível mas continua recebendo o toque. Ativo = ícone branco.
                ((Image)b.targetGraphic).color = new Color(0f, 0f, 0f, 0.001f);
                Image icon = b.transform.Find("Icon")?.GetComponent<Image>();
                if (icon != null) icon.color = active ? Color.white : accentYellow;
                return;
            }
            var img = (Image)b.targetGraphic;
            Image src = active ? buttonSource : outlineSource;
            if (src != null) CopySprite(img, src, s);
            img.color = active ? Color.white : accentYellow;
            TextMeshProUGUI label = b.GetComponentInChildren<TextMeshProUGUI>(true);
            label.color = active ? buttonTextColor : accentYellow;
            label.fontSizeMax = 24f * FontScale;
            label.fontSize = 24f * FontScale;
        }

        private void StyleSlider(Slider slider)
        {
            float bar = 10f * FontScale, handle = 28f * FontScale;
            Transform wrapper = slider.transform.parent;
            TextMeshProUGUI title = wrapper.Find("Label")?.GetComponent<TextMeshProUGUI>();
            if (title != null) { title.fontSizeMax = 24f * FontScale; title.fontSize = 24f * FontScale; }

            var bg = slider.transform.Find("Background").GetComponent<Image>();
            bg.color = new Color(1f, 1f, 1f, 0.18f);
            bg.rectTransform.offsetMin = new Vector2(-handle * 0.5f, -bar * 0.5f);
            bg.rectTransform.offsetMax = new Vector2(handle * 0.5f, bar * 0.5f);
            RectTransform fillArea = (RectTransform)slider.transform.Find("Fill Area");
            fillArea.offsetMin = new Vector2(0f, -bar * 0.5f);
            fillArea.offsetMax = new Vector2(0f, bar * 0.5f);
            Image fill = slider.fillRect.GetComponent<Image>();
            fill.color = accentYellow;
            fill.rectTransform.offsetMin = new Vector2(-handle * 0.5f, 0f);
            fill.rectTransform.offsetMax = new Vector2(handle * 0.5f, 0f);
            slider.handleRect.sizeDelta = new Vector2(handle, handle);
            ((Image)slider.targetGraphic).color = accentYellow;

            // Cantos arredondados proporcionais à nova altura.
            foreach (Image img in new[] { bg, fill, (Image)slider.targetGraphic })
            {
                if (img.sprite == null) continue;
                float border = Mathf.Max(img.sprite.border.y, img.sprite.border.w);
                float h = img == slider.targetGraphic ? handle : bar;
                if (border > 0f) img.pixelsPerUnitMultiplier = border / (h * 0.5f) / (img.sprite.pixelsPerUnit / 100f);
            }
        }

        private static void CopySprite(Image target, Image source, float rootScale)
        {
            target.sprite = source.sprite;
            target.type = source.type;
            target.pixelsPerUnitMultiplier = source.pixelsPerUnitMultiplier * rootScale;
        }

        /// <summary>
        /// Parede: o filme fica no painel do negatoscópio, as ferramentas (ícones) numa coluna na borda direita da
        /// carcaça e o botão de confirmar na faixa de baixo, ao lado do interruptor. O resultado aparece sobre o filme.
        /// </summary>
        private void ArrangeWall()
        {
            Rect v = wallViewerRect;
            Place(ui.viewerFrame.rectTransform, v.x, v.y, v.width, v.height);
            XRayUI.Stretch((RectTransform)ui.viewer.transform, 0f, 0f, 0f, 0f);

            // Sem cabeçalho nem sliders na parede: a fala do paciente já está na legenda.
            ui.headerGroup.gameObject.SetActive(false);
            ui.brightnessSlider.transform.parent.parent.gameObject.SetActive(false);

            Rect r = wallResultRect;
            Place(ui.resultBanner, r.x, r.y, r.width, r.height);

            // Coluna de ícones.
            RectTransform toolbar = (RectTransform)ui.zoomInButton.transform.parent;
            RectTransform tools = (RectTransform)ui.toolsGroup.transform;
            XRayUI.Stretch(tools, 0f, 0f, 0f, 0f);
            foreach (var lg in tools.GetComponents<LayoutGroup>()) DestroyImmediate(lg);
            DestroyImmediate(toolbar.GetComponent<HorizontalLayoutGroup>());
            toolbar.SetParent(root, false);
            var col = toolbar.gameObject.AddComponent<VerticalLayoutGroup>();
            col.childAlignment = TextAnchor.MiddleCenter;
            col.childControlWidth = col.childControlHeight = true;
            col.childForceExpandWidth = col.childForceExpandHeight = true;
            col.spacing = wallToolSpacing;
            Rect t = wallToolsRect;
            Place(toolbar, t.x, t.y, t.width, t.height);
            var tg = toolbar.gameObject.AddComponent<CanvasGroup>();
            wallToolsGroup = tg;

            brightnessButton = Instantiate(ui.resetButton.gameObject, toolbar).GetComponent<Button>();
            brightnessButton.name = "BrightnessButton";
            contrastButton = Instantiate(ui.resetButton.gameObject, toolbar).GetComponent<Button>();
            contrastButton.name = "ContrastButton";
            var order = new (Button b, Sprite icon)[]
            {
                (ui.zoomInButton, wallIcons.zoomIn), (ui.zoomOutButton, wallIcons.zoomOut), (ui.rotateButton, wallIcons.rotate),
                (ui.flipButton, wallIcons.flip), (ui.invertButton, wallIcons.invert), (brightnessButton, wallIcons.brightness),
                (contrastButton, wallIcons.contrast), (ui.resetButton, wallIcons.reset),
            };
            for (int i = 0; i < order.Length; i++)
            {
                Button b = order[i].b;
                b.transform.SetSiblingIndex(i);
                foreach (var le in b.GetComponents<LayoutElement>()) le.flexibleWidth = le.flexibleHeight = 1f;
                TextMeshProUGUI label = b.GetComponentInChildren<TextMeshProUGUI>(true);
                if (label != null) label.gameObject.SetActive(false);
                Image icon = XRayUI.CreateImage("Icon", b.transform, accentYellow, style, false);
                icon.sprite = order[i].icon;
                icon.preserveAspect = true;
                icon.raycastTarget = false;
                XRayUI.Stretch(icon.rectTransform, 4f, 4f, 4f, 4f);
            }

            // Confirmar (e depois Continuar) na faixa de baixo da carcaça.
            RectTransform answers = (RectTransform)ui.noButton.transform.parent;
            Rect c = wallConfirmRect;
            Place(answers, c.x, c.y, c.width, c.height);
            answers.GetComponent<HorizontalLayoutGroup>().spacing = 12f;
            ui.confirmButton.GetComponentInChildren<TextMeshProUGUI>(true).text = wallConfirmLabel;
        }

        /// <summary>Passa o ajuste para o próximo de <paramref name="steps"/> níveis (volta ao começo no fim).</summary>
        private static void CycleSlider(Slider slider, int steps)
        {
            float t = Mathf.InverseLerp(slider.minValue, slider.maxValue, slider.value);
            int i = Mathf.RoundToInt(t * (steps - 1));
            i = (i + 1) % steps;
            slider.value = Mathf.Lerp(slider.minValue, slider.maxValue, i / (float)(steps - 1));
        }

        private static void Place(RectTransform rt, float x, float yFromTop, float w, float h)
        {
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, -yFromTop);
            rt.sizeDelta = new Vector2(w, h);
        }

        // ================================================================ RESPOSTA

        private void OnNormalClicked()
        {
            if (answering || marker != null) return;
            Answer(current.Image.IsNormal, null);
        }

        private void OnConfirmClicked()
        {
            if (answering || marker == null) return;
            if (current.Image.IsNormal) Answer(false, normalMarkedPrefix);
            else if (MarkerHitsFinding()) Answer(true, null);
            else Answer(false, wrongAreaPrefix);
        }

        private void Answer(bool correct, string prefix)
        {
            answering = true;
            string detail = current.Finding != null
                ? string.Format(findingDetailFormat, current.Finding.name, current.Finding.description)
                : current.Image.finding;
            if (!string.IsNullOrEmpty(prefix)) detail = prefix + "\n<size=45%>\n</size>" + detail;
            StartCoroutine(RevealRoutine(correct, detail));
        }

        private IEnumerator RevealRoutine(bool correct, string detail)
        {
            viewer.InteractionEnabled = false;
            viewer.TapEnabled = false;
            ShowTools(false);
            ShowGroup(ui.answerGroup, false);
            ShowGroup(ui.headerGroup, false);
            viewer.ResetView(true);
            yield return new WaitForSeconds(0.3f);

            // Suspense.
            ui.suspenseGroup.gameObject.SetActive(true);
            ui.suspenseGroup.alpha = 0f;
            ui.suspenseGroup.DOFade(1f, 0.2f).SetTarget(this);
            RectTransform area = (RectTransform)ui.scanLine.parent;
            float h = area.rect.height;
            ui.scanLine.anchoredPosition = new Vector2(0f, h * 0.5f);
            ui.scanLine.DOAnchorPosY(-h * 0.5f, 0.8f).SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo).SetTarget(ui.scanLine);
            float t = 0f; int dots = 0;
            while (t < suspenseDuration)
            {
                ui.suspenseText.text = "ANALISANDO" + new string('.', dots);
                dots = (dots + 1) % 4;
                yield return new WaitForSeconds(0.3f);
                t += 0.3f;
            }
            DOTween.Kill(ui.scanLine);
            ui.suspenseGroup.gameObject.SetActive(false);

            // Resposta.
            Color c = correct ? style.correctColor : style.wrongColor;
            ui.resultTitle.text = correct ? correctTitle : wrongTitle;
            ui.resultTitle.color = c;
            ui.resultDetail.text = detail;
            ui.resultBanner.gameObject.SetActive(true);
            ui.resultBanner.localScale = Vector3.zero;
            ui.resultBanner.DOScale(1f, 0.4f).SetEase(Ease.OutBack).SetTarget(this);
            PlayResultVfx(correct);
            if (layoutMode == LayoutMode.Computer)
            {
                ui.viewerFrame.color = c;
                ui.viewerFrame.DOColor(Color.Lerp(c, style.panelColor, 0.5f), 0.5f).SetLoops(4, LoopType.Yoyo).SetTarget(this);
            }
            if (!current.Image.IsNormal) ShowAnnotations();

            // O jogador revisa a resposta e segue quando quiser.
            lastAnswerCorrect = correct;
            yield return new WaitForSeconds(continueButtonDelay);
            ui.noButton.gameObject.SetActive(false);
            ui.confirmButton.gameObject.SetActive(false);
            ui.nextButtonLabel.text = continueLabel;
            ui.nextButton.gameObject.SetActive(true);
            ui.nextButton.interactable = true;
            ui.nextButton.transform.localScale = Vector3.zero;
            ui.nextButton.transform.DOScale(1f, 0.3f).SetEase(Ease.OutBack).SetTarget(this);
            ShowGroup(ui.answerGroup, true);
        }

        /// <summary>
        /// Acerto: confete (o mesmo do painel final antigo) e o título pulsando. Erro: o banner treme.
        /// </summary>
        private void PlayResultVfx(bool correct)
        {
            if (!correct)
            {
                ui.resultBanner.DOShakeRotation(0.5f, new Vector3(0f, 0f, 6f), 14).SetDelay(0.3f).SetTarget(this);
                return;
            }

            ui.resultTitle.transform.DOPunchScale(Vector3.one * 0.25f, 0.6f, 6, 0.5f).SetDelay(0.35f).SetTarget(this);
            if (correctVfx == null) return;

            GameObject vfx = Instantiate(correctVfx, container);
            vfx.transform.SetPositionAndRotation(correctVfx.transform.position, correctVfx.transform.rotation);
            if (layoutMode == LayoutMode.Wall)
                vfx.transform.SetPositionAndRotation(ui.viewerFrame.rectTransform.TransformPoint(ui.viewerFrame.rectTransform.rect.center), container.rotation);
            vfx.transform.localScale = correctVfx.transform.localScale;
            vfx.SetActive(true);
            foreach (ParticleSystem ps in vfx.GetComponentsInChildren<ParticleSystem>(true))
            {
                ps.Clear(true);
                ps.Play(true);
            }
            spawnedVfx.Add(vfx);
            Destroy(vfx, 6f);
        }

        private void OnContinueClicked()
        {
            if (!answering || onFinished == null) return;
            ui.nextButton.interactable = false;
            Action<bool> cb = onFinished;
            onFinished = null;
            cb.Invoke(lastAnswerCorrect);
        }

        // ================================================================ MARCAÇÃO

        private void OnImageTapped(Vector2 uv)
        {
            if (answering || current == null) return;
            if (marker != null && IsInsideMarker(uv)) { RemoveMarker(); return; }
            PlaceMarker(uv);
        }

        private void PlaceMarker(Vector2 uv)
        {
            if (marker == null)
            {
                RectTransform rt = XRayUI.CreateRect("PlayerMarker", viewer.Overlay);
                rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
                marker = rt.gameObject.AddComponent<XRayShapeGraphic>();
                marker.raycastTarget = false;
                marker.Shape = XRayShapeGraphic.ShapeType.Ellipse;
                marker.color = markerColor;
                marker.FillColor = new Color(markerColor.r, markerColor.g, markerColor.b, 0.18f);
                marker.Thickness = markerThickness;
                viewer.RegisterShape(marker);
            }

            Vector2 ov = viewer.OverlaySize;
            float d = markerSize * Mathf.Min(ov.x, ov.y);
            RectTransform mrt = marker.rectTransform;
            mrt.sizeDelta = new Vector2(d, d);
            mrt.anchoredPosition = viewer.NormalizedToOverlay(uv);
            markerUv = uv;
            mrt.DOKill();
            mrt.localScale = Vector3.one * 1.6f;
            mrt.DOScale(1f, 0.3f).SetEase(Ease.OutBack).SetTarget(mrt);

            ui.questionText.text = markPlacedText;
            ui.noButton.interactable = false;
            if (!ui.confirmButton.gameObject.activeSelf)
            {
                ui.confirmButton.gameObject.SetActive(true);
                ui.confirmButton.transform.localScale = Vector3.zero;
                ui.confirmButton.transform.DOScale(1f, 0.3f).SetEase(Ease.OutBack).SetTarget(this);
            }
        }

        private void RemoveMarker()
        {
            XRayShapeGraphic old = marker;
            marker = null;
            viewer.UnregisterShape(old);
            old.rectTransform.DOKill();
            old.rectTransform.DOScale(0f, 0.2f).SetEase(Ease.InBack).OnComplete(() => { if (old != null) Destroy(old.gameObject); });
            ui.questionText.text = AllowNormalAnswer ? markModeText : markOnlyText;
            ui.noButton.interactable = true;
            ui.confirmButton.gameObject.SetActive(false);
        }

        private bool IsInsideMarker(Vector2 uv)
        {
            Vector2 p = viewer.NormalizedToOverlay(uv);
            Vector2 c = marker.rectTransform.anchoredPosition;
            float r = marker.rectTransform.sizeDelta.x * 0.5f;
            return (p - c).sqrMagnitude <= r * r;
        }

        private bool MarkerHitsFinding()
        {
            if (marker == null || current.Image.regions == null) return false;
            Vector2 ov = viewer.OverlaySize;
            float tol = hitTolerance * Mathf.Min(ov.x, ov.y);
            Vector2 c = viewer.NormalizedToOverlay(markerUv);
            float r = marker.rectTransform.sizeDelta.x * 0.5f;
            foreach (FractureRegion region in current.Image.regions)
            {
                Rect box = RegionToOverlayRect(region);
                box.xMin -= tol; box.yMin -= tol; box.xMax += tol; box.yMax += tol;
                Vector2 closest = new Vector2(Mathf.Clamp(c.x, box.xMin, box.xMax), Mathf.Clamp(c.y, box.yMin, box.yMax));
                if ((closest - c).sqrMagnitude <= r * r) return true;
            }
            return false;
        }

        private Rect RegionToOverlayRect(FractureRegion region)
        {
            Vector2 a = viewer.NormalizedToOverlay(new Vector2(region.x, region.y));
            Vector2 b = viewer.NormalizedToOverlay(new Vector2(region.x + region.width, region.y + region.height));
            return Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
        }

        private void ShowAnnotations()
        {
            float delay = 0f;
            foreach (FractureRegion region in current.Image.regions)
            {
                XRayShapeGraphic shape;
                RectTransform rt = XRayUI.CreateRect("FindingOutline", viewer.Overlay);
                if (region.polygon != null && region.polygon.Count >= 3)
                {
                    XRayUI.Stretch(rt);
                    shape = rt.gameObject.AddComponent<XRayShapeGraphic>();
                    var pts = new List<Vector2>(region.polygon.Count);
                    foreach (NormalizedPoint p in region.polygon) pts.Add(p.ToVector2());
                    shape.SetPolygon(pts);
                    shape.FillColor = new Color(annotationColor.r, annotationColor.g, annotationColor.b, 0.25f);
                }
                else
                {
                    Rect box = RegionToOverlayRect(region);
                    rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
                    rt.anchoredPosition = box.center;
                    rt.sizeDelta = box.size + Vector2.one * 12f;
                    shape = rt.gameObject.AddComponent<XRayShapeGraphic>();
                    shape.Shape = XRayShapeGraphic.ShapeType.Rectangle;
                }
                shape.raycastTarget = false;
                shape.color = new Color(annotationColor.r, annotationColor.g, annotationColor.b, 0f);
                shape.Thickness = annotationThickness;
                viewer.RegisterShape(shape);
                rt.localScale = Vector3.one * 1.4f;
                Sequence seq = DOTween.Sequence().SetTarget(this);
                seq.AppendInterval(delay);
                seq.Append(rt.DOScale(1f, 0.4f).SetEase(Ease.OutBack));
                seq.Join(shape.DOFade(1f, 0.3f));
                delay += 0.15f;
            }
        }

        // ================================================================ UTIL

        private void SyncTools()
        {
            ui.brightnessSlider.SetValueWithoutNotify(viewer.Brightness);
            ui.contrastSlider.SetValueWithoutNotify(viewer.Contrast);
            StyleTool(ui.invertButton, root.localScale.x, viewer.Inverted);
        }

        private void ShowTools(bool show, bool instant = false)
        {
            ShowGroup(ui.toolsGroup, show, instant);
            if (wallToolsGroup != null) ShowGroup(wallToolsGroup, show, instant);
        }

        private static void ShowGroup(CanvasGroup g, bool show, bool instant = false)
        {
            g.DOKill();
            g.interactable = show;
            g.blocksRaycasts = show;
            if (instant) g.alpha = show ? 1f : 0f;
            else g.DOFade(show ? 1f : 0f, 0.25f).SetTarget(g);
        }
    }
}
