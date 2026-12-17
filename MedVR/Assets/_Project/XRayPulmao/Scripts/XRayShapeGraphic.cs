using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MedTotemGames.MedFraturaRaioX
{
    /// <summary>
    /// Desenha um contorno (com preenchimento opcional) de elipse, retângulo ou polígono dentro do próprio RectTransform.
    /// Usado para a marcação do jogador e para mostrar a área da fratura anotada pelo médico.
    /// A espessura é em pixels de tela: o visualizador ajusta <see cref="ThicknessScale"/> quando o zoom muda.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public class XRayShapeGraphic : MaskableGraphic
    {
        public enum ShapeType { Ellipse, Rectangle, Polygon }

        [SerializeField] private ShapeType shape = ShapeType.Ellipse;
        [SerializeField] private float thickness = 6f;
        [SerializeField] private Color fillColor = new Color(1f, 1f, 1f, 0f);
        [Range(8, 128)] [SerializeField] private int ellipseSegments = 64;

        // Pontos normalizados (0..1) dentro do retângulo, com origem no topo-esquerdo.
        private readonly List<Vector2> polygonPoints = new List<Vector2>();
        private readonly List<Vector2> path = new List<Vector2>();
        private float thicknessScale = 1f;

        public ShapeType Shape { get => shape; set { shape = value; SetVerticesDirty(); } }
        public float Thickness { get => thickness; set { thickness = value; SetVerticesDirty(); } }
        public Color FillColor { get => fillColor; set { fillColor = value; SetVerticesDirty(); } }

        /// <summary>Multiplicador da espessura (1/zoom) para manter a linha com largura constante na tela.</summary>
        public float ThicknessScale
        {
            get => thicknessScale;
            set
            {
                if (Mathf.Approximately(thicknessScale, value)) return;
                thicknessScale = value;
                SetVerticesDirty();
            }
        }

        public void SetPolygon(IEnumerable<Vector2> normalizedTopLeftPoints)
        {
            polygonPoints.Clear();
            polygonPoints.AddRange(normalizedTopLeftPoints);
            shape = ShapeType.Polygon;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect r = GetPixelAdjustedRect();
            BuildPath(r);
            if (path.Count < 2) return;

            if (fillColor.a > 0.001f) AddFill(vh, path, fillColor);
            AddOutline(vh, path, thickness * thicknessScale, color);
        }

        private void BuildPath(Rect r)
        {
            path.Clear();
            switch (shape)
            {
                case ShapeType.Rectangle:
                    path.Add(new Vector2(r.xMin, r.yMin));
                    path.Add(new Vector2(r.xMin, r.yMax));
                    path.Add(new Vector2(r.xMax, r.yMax));
                    path.Add(new Vector2(r.xMax, r.yMin));
                    break;

                case ShapeType.Polygon:
                    foreach (Vector2 p in polygonPoints)
                        path.Add(new Vector2(r.xMin + p.x * r.width, r.yMax - p.y * r.height));
                    break;

                default:
                    Vector2 c = r.center;
                    float rx = r.width * 0.5f, ry = r.height * 0.5f;
                    for (int i = 0; i < ellipseSegments; i++)
                    {
                        float a = i / (float)ellipseSegments * Mathf.PI * 2f;
                        path.Add(new Vector2(c.x + Mathf.Cos(a) * rx, c.y + Mathf.Sin(a) * ry));
                    }
                    break;
            }
        }

        private static void AddFill(VertexHelper vh, List<Vector2> pts, Color col)
        {
            Vector2 centroid = Vector2.zero;
            foreach (Vector2 p in pts) centroid += p;
            centroid /= pts.Count;

            int start = vh.currentVertCount;
            vh.AddVert(centroid, col, Vector4.zero);
            foreach (Vector2 p in pts) vh.AddVert(p, col, Vector4.zero);
            for (int i = 0; i < pts.Count; i++)
                vh.AddTriangle(start, start + 1 + i, start + 1 + (i + 1) % pts.Count);
        }

        // Faixa fechada centrada no caminho, com juntas em "miter" limitadas.
        private static void AddOutline(VertexHelper vh, List<Vector2> pts, float width, Color col)
        {
            int n = pts.Count;
            float half = Mathf.Max(0.5f, width * 0.5f);
            int start = vh.currentVertCount;

            for (int i = 0; i < n; i++)
            {
                Vector2 prev = pts[(i - 1 + n) % n];
                Vector2 cur = pts[i];
                Vector2 next = pts[(i + 1) % n];

                Vector2 n0 = Perp((cur - prev).normalized);
                Vector2 n1 = Perp((next - cur).normalized);
                Vector2 miter = (n0 + n1);
                if (miter.sqrMagnitude < 1e-6f) miter = n1;
                miter.Normalize();
                float dot = Mathf.Max(0.35f, Vector2.Dot(miter, n1));
                Vector2 offset = miter * (half / dot);

                vh.AddVert(cur - offset, col, Vector4.zero);
                vh.AddVert(cur + offset, col, Vector4.zero);
            }

            for (int i = 0; i < n; i++)
            {
                int a = start + i * 2;
                int b = start + ((i + 1) % n) * 2;
                vh.AddTriangle(a, a + 1, b + 1);
                vh.AddTriangle(a, b + 1, b);
            }
        }

        private static Vector2 Perp(Vector2 v) => new Vector2(-v.y, v.x);
    }
}
