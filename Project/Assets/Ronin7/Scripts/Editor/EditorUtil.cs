using System.IO;
using UnityEditor;
using UnityEngine;

namespace Ronin7.EditorTools
{
    internal static class EditorUtil
    {
        /// <summary>Creates <paramref name="folder"/> (and any missing parents) in the AssetDatabase if absent.</summary>
        internal static void EnsureFolder(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder)) return;
            string parent = Path.GetDirectoryName(folder).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
        }

        /// <summary>Renders <paramref name="cam"/> through its full pipeline (post-FX included) into a new
        /// RGB24 texture. The caller destroys it.</summary>
        internal static Texture2D RenderToTexture(Camera cam, int w, int h)
        {
            var rt = RenderTexture.GetTemporary(w, h, 24);
            var prevTarget = cam.targetTexture;
            var prevActive = RenderTexture.active;
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            cam.targetTexture = prevTarget;
            RenderTexture.active = prevActive;
            RenderTexture.ReleaseTemporary(rt);
            return tex;
        }

        internal static void RenderToPng(Camera cam, int w, int h, string file)
        {
            var tex = RenderToTexture(cam, w, h);
            File.WriteAllBytes(file, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
        }
    }
}
