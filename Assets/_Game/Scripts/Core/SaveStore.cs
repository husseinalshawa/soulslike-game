using System;
using System.IO;

namespace SoulsGame.Core
{
    public interface ISaveStore
    {
        string Read();            // null = لا حفظ
        bool Write(string text);  // false = لم يُكتب، يُعاد لاحقاً
    }

    // ملف واحد يُكتب جانباً ثم يُبدّل: انقطاع وسط الكتابة لا يمس الحفظ القديم،
    // والنسخة السابقة تبقى احتياطاً إن تلف الملف.
    public class FileSaveStore : ISaveStore
    {
        // ملف موجود يقفله برنامج آخر ليس «لا حفظ»: نص لا يُقرأ، فلا تبدأ رحلة فوقه.
        private const string Locked = "locked";

        private readonly string path;

        public FileSaveStore(string folder) => path = Path.Combine(folder, "journey.save");

        public string Read()
        {
            string main = ReadFile(path);
            if (main == Locked || SaveData.TryRead(main, out _))
                return main;
            string spare = ReadFile(path + ".bak");
            return SaveData.TryRead(spare, out _) ? spare : main ?? spare;
        }

        public bool Write(string text)
        {
            try
            {
                File.WriteAllText(path + ".tmp", text);
                if (File.Exists(path))
                    File.Replace(path + ".tmp", path, path + ".bak");
                else
                    File.Move(path + ".tmp", path);
                return true;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                return false;
            }
        }

        private static string ReadFile(string file)
        {
            try { return File.Exists(file) ? File.ReadAllText(file) : null; }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { return Locked; }
        }
    }
}
