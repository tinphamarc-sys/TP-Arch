using System;
using System.IO;
using System.Text;
using TPArch.Core.Grids;

namespace TPArch.UI.Grids
{
    /// <summary>Nơi đọc / ghi thư viện mẫu lưới cá nhân (G7) — tách ra để ViewModel không đụng file trực tiếp (test bằng bản giả).</summary>
    public interface IGridTemplateStore
    {
        PersonalGridLibrary Load();

        void Save(PersonalGridLibrary library);
    }

    /// <summary>Mẫu lưới cá nhân theo người dùng Windows: <c>%AppData%\TPArch\Grids\grid-templates.json</c>.</summary>
    public sealed class FileGridTemplateStore : IGridTemplateStore
    {
        public static readonly FileGridTemplateStore Default = new FileGridTemplateStore();

        public static string Folder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "TPArch", "Grids");

        public static string LibraryFile => Path.Combine(Folder, "grid-templates.json");

        public PersonalGridLibrary Load()
        {
            try
            {
                return File.Exists(LibraryFile) ? PersonalGridLibrary.FromJson(File.ReadAllText(LibraryFile, Encoding.UTF8)) : new PersonalGridLibrary();
            }
            catch (IOException)
            {
                return new PersonalGridLibrary();
            }
            catch (UnauthorizedAccessException)
            {
                return new PersonalGridLibrary();
            }
        }

        public void Save(PersonalGridLibrary library)
        {
            Directory.CreateDirectory(Folder);
            File.WriteAllText(LibraryFile, (library ?? new PersonalGridLibrary()).ToJson(), new UTF8Encoding(false));
        }
    }
}
