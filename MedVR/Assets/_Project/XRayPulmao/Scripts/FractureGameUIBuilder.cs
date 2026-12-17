using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MedTotemGames.MedFraturaRaioX
{
    /// <summary>Medidas e textos iniciais usados para gerar a UI (prefab). Depois de gerada, edite direto no prefab.</summary>
    [Serializable]
    public class FractureUIBuildSettings
    {
        [Header("Layout (px no canvas de referência)")]
        public float sideMargin = 40f;
        [Tooltip("Distância do topo do painel até o cabeçalho (deixa espaço para a barra superior).")]
        public float headerTop = 210f;
        public float headerHeight = 230f;
        public float answerRowBottom = 80f;
        public float answerRowHeight = 150f;
        public float slidersHeight = 110f;
        public float toolbarHeight = 100f;
        public float rowSpacing = 24f;
        public float viewerFrameThickness = 10f;
        public Color viewerBackground = Color.black;

        [Header("Textos fixos")]
        public string yesLabel = "É FRATURA";
        public string noLabel = "NÃO É FRATURA";
        public string confirmLabel = "CONFIRMAR";
        public string nextLabel = "PRÓXIMA";
        public string annotationToggleLabel = "MARCAÇÃO: ON";
        public string analyzingLabel = "ANALISANDO";
        public string brightnessLabel = "BRILHO";
        public string contrastLabel = "CONTRASTE";
        public string zoomOutLabel = "ZOOM -";
        public string zoomInLabel = "ZOOM +";
        public string rotateLabel = "GIRAR";
        public string flipLabel = "ESPELHAR";
        public string invertLabel = "NEGATIVO";
        public string resetLabel = "RESET";
    }

    /// <summary>Monta a hierarquia da UI do Fratura Raio X (usado pelo menu de editor que gera o prefab).</summary>
    public static class FractureGameUIBuilder
    {
        public static FractureGameUI Build(RectTransform parent, XRayUIStyle style, FractureUIBuildSettings s)
        {
            RectTransform root = XRayUI.CreateRect("pbFraturaRaioXUI", parent);
            XRayUI.Stretch(root);
            var ui = root.gameObject.AddComponent<FractureGameUI>();

            // ---- Cabeçalho
            RectTransform header = XRayUI.CreateRect("Header", root);
            XRayUI.Band(header, true, s.headerTop, s.headerHeight, s.sideMargin);
            ui.headerGroup = XRayUI.AddCanvasGroup(header);

            ui.counterText = XRayUI.CreateText("Counter", header, "IMAGEM 1/5   |   ACERTOS: 0", 34f, new Color(1f, 1f, 1f, 0.75f), style);
            ui.counterText.rectTransform.anchorMin = new Vector2(0f, 0.72f);
            ui.counterText.rectTransform.anchorMax = Vector2.one;
            ui.counterText.rectTransform.offsetMin = ui.counterText.rectTransform.offsetMax = Vector2.zero;

            ui.questionText = XRayUI.CreateText("Question", header, "ESTA IMAGEM TEM FRATURA?", 62f, style.accentColor, style);
            ui.questionText.rectTransform.anchorMin = Vector2.zero;
            ui.questionText.rectTransform.anchorMax = new Vector2(1f, 0.72f);
            ui.questionText.rectTransform.offsetMin = ui.questionText.rectTransform.offsetMax = Vector2.zero;

            // ---- Banner de resultado (mesma área do cabeçalho)
            ui.resultBanner = XRayUI.CreateRect("ResultBanner", root);
            XRayUI.Band(ui.resultBanner, true, s.headerTop, s.headerHeight, s.sideMargin);
            ui.resultBanner.pivot = new Vector2(0.5f, 0.5f);
            ui.resultBanner.anchoredPosition = new Vector2(0f, -s.headerTop - s.headerHeight * 0.5f);
            Image bannerBg = XRayUI.CreateImage("Background", ui.resultBanner, style.panelColor, style, true);
            XRayUI.Stretch(bannerBg.rectTransform);
            ui.resultTitle = XRayUI.CreateText("Title", ui.resultBanner, "ACERTOU!", 96f, style.correctColor, style);
            ui.resultTitle.rectTransform.anchorMin = new Vector2(0f, 0.42f);
            ui.resultTitle.rectTransform.anchorMax = Vector2.one;
            ui.resultTitle.rectTransform.offsetMin = new Vector2(20f, 0f);
            ui.resultTitle.rectTransform.offsetMax = new Vector2(-20f, -10f);
            ui.resultDetail = XRayUI.CreateText("Detail", ui.resultBanner, "FRATURA IDENTIFICADA!", 44f, style.textColor, style);
            ui.resultDetail.rectTransform.anchorMin = Vector2.zero;
            ui.resultDetail.rectTransform.anchorMax = new Vector2(1f, 0.42f);
            ui.resultDetail.rectTransform.offsetMin = new Vector2(20f, 14f);
            ui.resultDetail.rectTransform.offsetMax = new Vector2(-20f, 0f);
            ui.resultBanner.gameObject.SetActive(false);

            // ---- Linhas de baixo (de baixo para cima)
            float y = s.answerRowBottom;
            RectTransform answerRow = CreateRow("AnswerRow", root, y, s.answerRowHeight, 30f, s.sideMargin);
            ui.answerGroup = XRayUI.AddCanvasGroup(answerRow);
            y += s.answerRowHeight + s.rowSpacing;

            RectTransform tools = XRayUI.CreateRect("Tools", root);
            XRayUI.Stretch(tools);
            ui.toolsGroup = XRayUI.AddCanvasGroup(tools);
            RectTransform sliderRow = CreateRow("SlidersRow", tools, y, s.slidersHeight, 40f, s.sideMargin);
            y += s.slidersHeight + s.rowSpacing;
            RectTransform toolbar = CreateRow("Toolbar", tools, y, s.toolbarHeight, 12f, s.sideMargin);
            y += s.toolbarHeight + s.rowSpacing;

            // ---- Visualizador
            float frame = s.viewerFrameThickness;
            float viewerTop = s.headerTop + s.headerHeight + s.rowSpacing;
            ui.viewerFrame = XRayUI.CreateImage("ViewerFrame", root, style.panelColor, style, true);
            XRayUI.Stretch(ui.viewerFrame.rectTransform, s.sideMargin, s.sideMargin, viewerTop, y);
            ui.viewerFrame.raycastTarget = false;
            ui.viewerFrame.transform.SetSiblingIndex(0);

            RectTransform viewport = XRayUI.CreateRect("Viewer", ui.viewerFrame.transform);
            XRayUI.Stretch(viewport, frame, frame, frame, frame);
            ui.viewer = viewport.gameObject.AddComponent<XRayViewer>();
            ui.viewer.CreateHierarchy(s.viewerBackground);

            BuildSuspense(ui, style, s);

            // Canto superior direito da imagem: liga/desliga a marcação do médico (aparece após responder).
            ui.annotationToggleButton = XRayUI.CreateButton("AnnotationToggle", ui.viewerFrame.transform, s.annotationToggleLabel, 30f,
                style.accentColor, style.accentTextColor, style, null, out ui.annotationToggleLabel);
            RectTransform toggleRt = (RectTransform)ui.annotationToggleButton.transform;
            toggleRt.anchorMin = toggleRt.anchorMax = toggleRt.pivot = Vector2.one;
            toggleRt.sizeDelta = new Vector2(300f, 80f);
            toggleRt.anchoredPosition = new Vector2(-frame - 16f, -frame - 16f);
            ui.annotationToggleButton.gameObject.SetActive(false);

            // ---- Ferramentas
            ui.zoomOutButton = ToolButton(toolbar, s.zoomOutLabel, style);
            ui.zoomInButton = ToolButton(toolbar, s.zoomInLabel, style);
            ui.rotateButton = ToolButton(toolbar, s.rotateLabel, style);
            ui.flipButton = ToolButton(toolbar, s.flipLabel, style);
            ui.invertButton = ToolButton(toolbar, s.invertLabel, style);
            ui.resetButton = ToolButton(toolbar, s.resetLabel, style);

            Vector2 br = ui.viewer.BrightnessRange, cr = ui.viewer.ContrastRange;
            ui.brightnessSlider = XRayUI.CreateSlider("Brightness", sliderRow, s.brightnessLabel, br.x, br.y, 0f, style, null);
            AddFlexible(ui.brightnessSlider.transform.parent);
            ui.contrastSlider = XRayUI.CreateSlider("Contrast", sliderRow, s.contrastLabel, cr.x, cr.y, 1f, style, null);
            AddFlexible(ui.contrastSlider.transform.parent);

            // ---- Respostas
            ui.yesButton = XRayUI.CreateButton("YesButton", answerRow, s.yesLabel, 54f, style.accentColor, style.accentTextColor, style, null, out _);
            ui.noButton = XRayUI.CreateButton("NoButton", answerRow, s.noLabel, 54f, style.secondaryButtonColor, style.secondaryTextColor, style, null, out _);
            ui.confirmButton = XRayUI.CreateButton("ConfirmButton", answerRow, s.confirmLabel, 54f, style.accentColor, style.accentTextColor, style, null, out _);
            ui.nextButton = XRayUI.CreateButton("NextButton", answerRow, s.nextLabel, 54f, style.accentColor, style.accentTextColor, style, null, out ui.nextButtonLabel);
            foreach (Button b in new[] { ui.yesButton, ui.noButton, ui.confirmButton, ui.nextButton }) AddFlexible(b.transform);
            ui.confirmButton.gameObject.SetActive(false);
            ui.nextButton.gameObject.SetActive(false);

            return ui;
        }

        private static RectTransform CreateRow(string name, Transform parent, float bottom, float height, float spacing, float sideMargin)
        {
            RectTransform row = XRayUI.CreateRect(name, parent);
            XRayUI.Band(row, false, bottom, height, sideMargin);
            var layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = spacing;
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = layout.childForceExpandHeight = true;
            return row;
        }

        private static Button ToolButton(Transform row, string label, XRayUIStyle style)
        {
            Button b = XRayUI.CreateButton(label + "Button", row, label, 30f, style.secondaryButtonColor, style.secondaryTextColor, style, null, out _);
            AddFlexible(b.transform);
            return b;
        }

        private static void AddFlexible(Transform t)
        {
            var le = t.gameObject.GetComponent<LayoutElement>();
            if (le == null) le = t.gameObject.AddComponent<LayoutElement>();
            le.minWidth = 0f;
            le.preferredWidth = 0f;
            le.flexibleWidth = 1f;
        }

        private static void BuildSuspense(FractureGameUI ui, XRayUIStyle style, FractureUIBuildSettings s)
        {
            float frame = s.viewerFrameThickness;
            RectTransform root = XRayUI.CreateRect("Suspense", ui.viewerFrame.transform);
            XRayUI.Stretch(root, frame, frame, frame, frame);
            ui.suspenseGroup = XRayUI.AddCanvasGroup(root);
            ui.suspenseGroup.blocksRaycasts = true;
            root.gameObject.AddComponent<RectMask2D>();

            Image dim = XRayUI.CreateImage("Dim", root, new Color(0f, 0f, 0f, 0.6f), style, false);
            XRayUI.Stretch(dim.rectTransform);

            Color accent = style.accentColor;
            Image line = XRayUI.CreateImage("ScanLine", root, new Color(accent.r, accent.g, accent.b, 0.55f), style, false);
            ui.scanLine = line.rectTransform;
            ui.scanLine.anchorMin = new Vector2(0f, 0.5f);
            ui.scanLine.anchorMax = new Vector2(1f, 0.5f);
            ui.scanLine.pivot = new Vector2(0.5f, 0.5f);
            ui.scanLine.sizeDelta = new Vector2(0f, 14f);
            Image glow = XRayUI.CreateImage("Glow", ui.scanLine, new Color(accent.r, accent.g, accent.b, 0.15f), style, false);
            XRayUI.Stretch(glow.rectTransform, 0f, 0f, -50f, -50f);

            Image textBg = XRayUI.CreateImage("TextBackground", root, style.panelColor, style, true);
            textBg.rectTransform.anchorMin = textBg.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            textBg.rectTransform.sizeDelta = new Vector2(620f, 150f);
            ui.suspenseText = XRayUI.CreateText("Text", textBg.transform, s.analyzingLabel, 64f, accent, style);
            XRayUI.Stretch(ui.suspenseText.rectTransform, 20f, 20f, 10f, 10f);
            ui.suspenseText.textWrappingMode = TextWrappingModes.NoWrap;

            root.gameObject.SetActive(false);
        }
    }
}
