using UnityEngine;
using UnityEngine.UI;

namespace PirateGame
{
    // A ship-relative quadrant. Camera orbit never reverses port and starboard.
    internal sealed class RudderDial : Graphic
    {
        static readonly Color32 Ink = new(14, 32, 39, 242), Gold = new(224, 163, 79, 255),
            Ivory = new(255, 243, 201, 255), Port = new(212, 72, 51, 255),
            Starboard = new(28, 177, 148, 255);
        const float Sweep = 60;
        Canvas panel;
        float angle;
        bool anchored;
        internal bool Visible => panel.enabled;

        internal static RudderDial Create(Camera eyes, Transform parent)
        {
            var panel = new GameObject("Helm instruments", typeof(Canvas)).GetComponent<Canvas>();
            panel.transform.SetParent(parent, false);
            panel.renderMode = RenderMode.ScreenSpaceCamera;
            panel.worldCamera = eyes;
            panel.planeDistance = eyes.nearClipPlane + .01f;
            var scale = panel.gameObject.AddComponent<CanvasScaler>();
            scale.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scale.referenceResolution = new Vector2(1280, 720);
            scale.matchWidthOrHeight = .8f;
            var face = new GameObject("Rudder angle", typeof(RectTransform), typeof(CanvasRenderer));
            face.transform.SetParent(panel.transform, false);
            var dial = face.AddComponent<RudderDial>();
            dial.raycastTarget = false;
            dial.panel = panel;
            var rect = dial.rectTransform;
            rect.anchorMin = rect.anchorMax = Vector2.right;
            rect.pivot = new Vector2(.5f, .15f);
            rect.sizeDelta = new Vector2(140, 90);
            rect.anchoredPosition = new Vector2(-90, 32);
            panel.enabled = false;
            return dial;
        }

        internal void Show(bool pilot, float wheel, bool anchorDown)
        {
            if (panel.enabled != pilot) panel.enabled = pilot;
            float next = Sweep * Mathf.Clamp(wheel, -1, 1);
            if (!pilot || (next == angle && anchored == anchorDown)) return;
            angle = next;
            anchored = anchorDown;
            SetVerticesDirty();
        }

        static Vector2 Ray(float degrees)
        {
            float a = degrees * Mathf.Deg2Rad;
            return new Vector2(Mathf.Sin(a), Mathf.Cos(a));
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color32 tint)
            {
                int n = mesh.currentVertCount;
                mesh.AddVert(a, tint, Vector2.zero);
                mesh.AddVert(b, tint, Vector2.zero);
                mesh.AddVert(c, tint, Vector2.zero);
                mesh.AddVert(d, tint, Vector2.zero);
                mesh.AddTriangle(n, n+1, n+2);
                mesh.AddTriangle(n, n+2, n+3);
            }
            void Arc(float from, float to, float inside, float outside, Color32 tint, Vector2 centre = default)
            {
                var last = Ray(from);
                int count = Mathf.CeilToInt((to - from) / (outside < 15 ? 15 : 5));
                for (int i = 1; i <= count; i++)
                {
                    var next = Ray(Mathf.Lerp(from, to, i / (float)count));
                    Quad(centre + last * inside, centre + last * outside, centre + next * outside, centre + next * inside, tint);
                    last = next;
                }
            }
            Arc(-66, 66, 0, 69, Ink);
            Arc(-64, 64, 65, 67, Gold);
            Arc(-63, -3, 57, 63, Port);
            Arc(3, 63, 57, 63, Starboard);
            Arc(-2, 2, 54, 66, Ivory);
            for (int i = -6; i <= 6; i++)
            {
                var along = Ray(i * 10);
                var across = new Vector2(along.y, -along.x) * (i % 3 == 0 ? 1.4f : .75f);
                float start = i % 3 == 0 ? 46 : 51;
                Quad(along*start-across, along*56-across, along*56+across, along*start+across, Ivory);
            }
            var needle = Ray(angle);
            var side = new Vector2(needle.y, -needle.x);
            Quad(-side*5, needle*42-side*6, needle*64, needle*42+side*6, Ink);
            Quad(-side*3, needle*42-side*4, needle*59, needle*42+side*4, Ivory);
            Quad(-side*3, needle*59, needle*42+side*4, side*3, Gold);
            Arc(0, 360, 0, 11, Ink);
            Arc(0, 360, 5, 8, Gold);
            Arc(0, 360, 0, 3, Ivory);
            if (!anchored) return;

            // Keep the anchor clear of the needle, even at full port lock.
            var badge = new Vector2(-90, 30);
            Vector2 Point(float x, float y) => badge + new Vector2(x, y);
            Arc(0, 360, 0, 21, Ink, badge);
            Arc(0, 360, 17, 19, Gold, badge);
            Arc(0, 360, 2, 4.5f, Ivory, Point(0, 9));
            Quad(Point(-1.5f,-11), Point(-1.5f,6), Point(1.5f,6), Point(1.5f,-11), Ivory);
            Quad(Point(-6,1), Point(-6,4), Point(6,4), Point(6,1), Ivory);
            Arc(112, 248, 8.5f, 11.5f, Ivory, badge);
            Quad(Point(-12,0), Point(-6,-5), Point(-12,-6), Point(-12,0), Ivory);
            Quad(Point(12,0), Point(12,-6), Point(6,-5), Point(12,0), Ivory);
        }
    }
}
