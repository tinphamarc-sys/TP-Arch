using System;
using System.IO;
using System.Linq;
using System.Text;
using TPArch.Core.Persistence;
using Xunit;

namespace TPArch.Core.Tests.Persistence
{
    /// <summary>Thư mục TP Arch (spec settings/tp-arch-folder.md): lần đầu tạo + chép dữ liệu cũ, đổi thư mục, nhận tên khác dạng Unicode. Dùng thư mục tạm.</summary>
    [Collection(nameof(TpaFolderTests))]
    public sealed class TpaFolderTests : IDisposable
    {
        private readonly string _temp;
        private readonly string _local;
        private readonly string _documents;

        public TpaFolderTests()
        {
            _temp = Path.Combine(Path.GetTempPath(), "tpa-folder-" + Guid.NewGuid().ToString("N"));
            _local = Path.Combine(_temp, "AppData", "TPArch");
            _documents = Path.Combine(_temp, "Documents");
            Directory.CreateDirectory(_local);
            Directory.CreateDirectory(_documents);
            TpaFolder.UseFolders(_local, _documents);
        }

        public void Dispose()
        {
            TpaFolder.UseFolders(null, null);
            try
            {
                Directory.Delete(_temp, true);
            }
            catch (IOException)
            {
            }
        }

        [Fact]
        public void First_Use_Creates_Default_Folder_And_Copies_Legacy_Data()
        {
            File.WriteAllText(Path.Combine(_local, "state.json"), "{}");
            Directory.CreateDirectory(Path.Combine(_local, "Grids"));
            File.WriteAllText(Path.Combine(_local, "Grids", "grid-templates.json"), "[1]");
            string doors = Path.Combine(_documents, "TP_Doors", "1 Mat bang", "Mot canh");
            Directory.CreateDirectory(doors);
            File.WriteAllText(Path.Combine(doors, "D1.dwg"), "x");

            string root = TpaFolder.Root;

            Assert.Equal(Path.Combine(_documents, TpaFolderLayout.DefaultName), root);
            Assert.True(File.Exists(Path.Combine(root, TpaFolderLayout.MarkerFile)));
            Assert.True(File.Exists(Path.Combine(TpaFolder.SettingsFolder, "state.json")));
            Assert.Equal("[1]", File.ReadAllText(Path.Combine(TpaFolder.GridsFolder, "grid-templates.json")));
            Assert.True(File.Exists(Path.Combine(TpaFolder.DoorsFolder, "1 Mat bang", "Mot canh", "D1.dwg")));
            Assert.Equal(root, File.ReadAllText(TpaFolder.PointerFile).Trim());
            Assert.All(TpaFolderLayout.Folders, parts => Assert.True(Directory.Exists(TpaFolder.Sub(parts))));
            Assert.True(File.Exists(Path.Combine(_local, "state.json"))); // nguồn giữ nguyên
        }

        [Fact]
        public void Existing_Data_In_Default_Folder_Is_Not_Overwritten()
        {
            string settings = Path.Combine(_documents, TpaFolderLayout.DefaultName, TpaFolderLayout.Settings);
            Directory.CreateDirectory(settings);
            File.WriteAllText(Path.Combine(settings, "state.json"), "mine");
            File.WriteAllText(Path.Combine(_local, "state.json"), "old");

            _ = TpaFolder.Root;

            Assert.Equal("mine", File.ReadAllText(Path.Combine(settings, "state.json")));
        }

        [Fact]
        public void Pointer_File_Wins_Even_When_Folder_Is_Missing()
        {
            string drive = Path.Combine(_temp, "Drive", "TP Arch");
            File.WriteAllText(TpaFolder.PointerFile, drive);

            Assert.Equal(drive, TpaFolder.Root);
            Assert.False(TpaFolder.IsAvailable);
            Assert.False(Directory.Exists(drive)); // không tự tạo chỗ khác
        }

        [Fact]
        public void SetRoot_Copies_Current_Data_Into_Empty_Folder_Without_Overwriting()
        {
            _ = TpaFolder.Root;
            File.WriteAllText(Path.Combine(TpaFolder.StandardsFolder, "A.json"), "a");
            File.WriteAllText(Path.Combine(TpaFolder.StandardsFolder, "B.json"), "b");
            string target = Path.Combine(_temp, "Drive", "TP Arch");
            Directory.CreateDirectory(Path.Combine(target, TpaFolderLayout.Standards));
            File.WriteAllText(Path.Combine(target, TpaFolderLayout.Standards, "B.json"), "new");
            int changed = 0;
            Action handler = () => changed++;
            TpaFolder.Changed += handler;
            try
            {
                TpaFolder.SetRoot(target, copyCurrent: true);
            }
            finally
            {
                TpaFolder.Changed -= handler;
            }

            Assert.Equal(target, TpaFolder.Root);
            Assert.Equal("a", File.ReadAllText(Path.Combine(TpaFolder.StandardsFolder, "A.json")));
            Assert.Equal("new", File.ReadAllText(Path.Combine(TpaFolder.StandardsFolder, "B.json")));
            Assert.Equal(1, changed);
            Assert.Equal(target, File.ReadAllText(TpaFolder.PointerFile).Trim());
        }

        [Fact]
        public void SetRoot_Without_Copy_Only_Builds_Structure()
        {
            _ = TpaFolder.Root;
            File.WriteAllText(Path.Combine(TpaFolder.StandardsFolder, "A.json"), "a");
            string target = Path.Combine(_temp, "Empty");

            TpaFolder.SetRoot(target, copyCurrent: false);

            Assert.False(File.Exists(Path.Combine(TpaFolder.StandardsFolder, "A.json")));
            Assert.True(TpaFolder.HasData(target));
        }

        [Fact]
        public void Subfolder_With_Decomposed_Unicode_Name_Is_Reused()
        {
            string root = Path.Combine(_temp, "Mac");
            string decomposed = TpaFolderLayout.Standards.Normalize(NormalizationForm.FormD);
            Directory.CreateDirectory(Path.Combine(root, decomposed));
            File.WriteAllText(Path.Combine(root, decomposed, "A.json"), "a");
            if (Directory.GetDirectories(root).Length != 1 || Directory.Exists(Path.Combine(root, TpaFolderLayout.Standards)) && !File.Exists(Path.Combine(root, TpaFolderLayout.Standards, "A.json")))
            {
                return; // hệ thống tệp tự gộp hai dạng Unicode thành hai thư mục khác nhau theo cách khác — không kiểm được ở đây
            }

            TpaFolder.SetRoot(root, copyCurrent: false);

            Assert.True(File.Exists(Path.Combine(TpaFolder.StandardsFolder, "A.json")));
            Assert.Single(Directory.GetDirectories(root), d => TpaFolderLayout.SameName(Path.GetFileName(d), TpaFolderLayout.Standards));
        }

        [Fact]
        public void Info_Round_Trips_Active_Standards()
        {
            _ = TpaFolder.Root;
            Assert.Equal(string.Empty, TpaFolder.ReadInfo().Standards);

            Assert.True(TpaFolder.WriteInfo(new TpaFolderInfo { Standards = "Công ty A" }));

            Assert.Equal("Công ty A", TpaFolder.ReadInfo().Standards);
        }

        [Fact]
        public void Package_Paths_Map_To_New_Folders()
        {
            _ = TpaFolder.Root;
            Assert.Equal(Path.Combine(TpaFolder.SymbolsFolder, "level-marks.json"), TpaFolder.PackageFile("Symbols/level-marks.json"));
            Assert.Equal(Path.Combine(TpaFolder.DeployFolder, "presets.json"), TpaFolder.PackageFile("RoomDeploy/presets.json"));
            Assert.Null(TpaFolder.PackageFile("DoorLibrary/door-library.json"));
            Assert.Null(TpaFolder.PackageFile("state.json"));

            File.WriteAllText(Path.Combine(TpaFolder.FurnitureFolder, "Sofa.dwg"), "x");
            Assert.Contains(TpaFolder.PackageFiles(), f => f.Key == "Furniture/Sofa.dwg");
        }

        [Fact]
        public void CountFiles_Counts_Matching_Files()
        {
            string folder = Path.Combine(_temp, "C");
            Directory.CreateDirectory(Path.Combine(folder, "Sub"));
            File.WriteAllText(Path.Combine(folder, "a.json"), "x");
            File.WriteAllText(Path.Combine(folder, "b.txt"), "x");
            File.WriteAllText(Path.Combine(folder, "Sub", "c.json"), "x");

            Assert.Equal(1, TpaFolder.CountFiles(folder, "*.json", recursive: false));
            Assert.Equal(2, TpaFolder.CountFiles(folder, "*.json", recursive: true));
            Assert.Equal(0, TpaFolder.CountFiles(Path.Combine(_temp, "None"), "*", recursive: true));
        }

        [Fact]
        public void HasData_And_IsEmpty_Read_The_Folder()
        {
            string empty = Path.Combine(_temp, "E");
            Directory.CreateDirectory(empty);
            Assert.True(TpaFolder.IsEmpty(empty));
            Assert.False(TpaFolder.HasData(empty));

            File.WriteAllText(Path.Combine(empty, "note.txt"), "x");
            Assert.False(TpaFolder.IsEmpty(empty));
            Assert.False(TpaFolder.HasData(empty));

            Directory.CreateDirectory(Path.Combine(empty, TpaFolderLayout.Library));
            Assert.True(TpaFolder.HasData(empty));
        }
    }
}
