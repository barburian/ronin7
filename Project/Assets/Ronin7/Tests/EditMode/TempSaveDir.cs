using System.IO;
using Ronin7.Core;

namespace Ronin7.Tests.EditMode
{
    /// <summary>Per-test temp save directory: Create() in SetUp, Delete(dir) in TearDown.</summary>
    internal static class TempSaveDir
    {
        public static string Create(bool alsoRunLog = false)
        {
            string dir = Path.Combine(Path.GetTempPath(), "ronin7_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            SaveSystem.DirectoryOverride = dir;
            if (alsoRunLog) RunLog.DirectoryOverride = dir;
            return dir;
        }

        public static void Delete(string dir, bool alsoRunLog = false)
        {
            SaveSystem.DirectoryOverride = null;
            if (alsoRunLog) RunLog.DirectoryOverride = null;
            try { if (Directory.Exists(dir)) Directory.Delete(dir, true); } catch (IOException) { }
        }
    }
}
