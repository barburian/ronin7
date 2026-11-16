using System.IO;
using UnityEditor;

namespace Ronin7.EditorTools
{
    internal static class EditorPaths
    {
        /// <summary>Creates <paramref name="folder"/> (and any missing parents) in the AssetDatabase if absent.</summary>
        internal static void EnsureFolder(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder)) return;
            string parent = Path.GetDirectoryName(folder).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
        }
    }
}
