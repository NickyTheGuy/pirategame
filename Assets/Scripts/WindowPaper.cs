#if UNITY_EDITOR || (UNITY_STANDALONE_WIN && !UNITY_SERVER)
using UnityEngine;

public static class WindowPaper
{
    public const int width = 1600, height = 900;

    // Bake one clean sheet using the same fibres and edge stains as the live menu.
    public static Texture2D Create(Shader shader)
    {
        var previous = RenderTexture.active;
        bool srgb = GL.sRGBWrite;
        var rt = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        var sheet = new Texture2D(width, height, TextureFormat.RGB24, false);
        var pen = new Material(shader);
        try
        {
            pen.SetVector("_Paper", new Vector4(width, height, 0, 0));
            // A private material for both native frames. Apply the gain in
            // linear light, before the ink controls and rim are drawn.
            pen.SetFloat("_WindowPaperGain", 1.15f);
            RenderTexture.active = rt;
            GL.sRGBWrite = true;
            if (!pen.SetPass(pen.FindPass("TitlePage"))) throw new System.InvalidOperationException("Could not render the window paper.");
            Graphics.DrawProceduralNow(MeshTopology.Triangles, 3);
            sheet.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            return sheet;
        }
        finally
        {
            GL.sRGBWrite = srgb;
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(rt);
            Object.DestroyImmediate(pen);
        }
    }
}
#endif
