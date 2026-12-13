using System;
using System.IO;
using System.Text;
using TPArch.Core.Project;

namespace TPArch.Module.Project.Services
{
    /// <summary>Nơi đọc / ghi cao độ đã lưu ★ — tách ra để ViewModel không đụng file trực tiếp (như <c>IGridTemplateStore</c>).</summary>
    internal interface ILevelTemplateStore
    {
        PersonalLevelLibrary Load();

        void Save(PersonalLevelLibrary library);
    }

    /// <summary>Cao độ đã lưu ★ theo người dùng Windows: <c>%AppData%\TPArch\Levels\level-templates.json</c> (13/12, như lưới đã lưu).</summary>
    internal sealed class FileLevelTemplateStore : ILevelTemplateStore
    {
        public static readonly FileLevelTemplateStore Default = new FileLevelTemplateStore();

        public static string Folder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "TPArch", "Levels");

        public static string LibraryFile => Path.Combine(Folder, "level-templates.json");

        public PersonalLevelLibrary Load()
        {
            try
            {
                return File.Exists(LibraryFile) ? PersonalLevelLibrary.FromJson(File.ReadAllText(LibraryFile, Encoding.UTF8)) : new PersonalLevelLibrary();
            }
            catch (IOException)
            {
                return new PersonalLevelLibrary();
            }
            catch (UnauthorizedAccessException)
            {
                return new PersonalLevelLibrary();
            }
        }

        public void Save(PersonalLevelLibrary library)
        {
            Directory.CreateDirectory(Folder);
            File.WriteAllText(LibraryFile, (library ?? new PersonalLevelLibrary()).ToJson(), new UTF8Encoding(false));
        }
    }
}
