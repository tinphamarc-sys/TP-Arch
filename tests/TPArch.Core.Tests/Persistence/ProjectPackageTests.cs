using System;
using System.IO;
using System.Linq;
using TPArch.Core.Persistence;
using TPArch.Core.Project;
using TPArch.Core.Settings;
using Xunit;

namespace TPArch.Core.Tests.Persistence
{
    /// <summary>Hồ sơ dự án .tpaproj (spec docs/specs/project/project-package.md) + ghi chú dự án (schema 3) + khung tên ở ⚙ Tiêu chuẩn.</summary>
    public class ProjectPackageTests
    {
        [Fact]
        public void Package_Round_Trips_Records_And_Files()
        {
            var project = new ProjectModel();
            project.Info.Name = "Nhà phố Q7";
            var package = new ProjectPackage { ProjectName = "Nhà phố Q7", Drawing = "A.dwg", Created = "2026-10-27T03:30:00Z" };
            package.Records.Add(PackageRecord.From(ProjectStorage.Key, ProjectStorage.Serializer.Wrap(project)));
            package.Files.Add(PackageFile.From("Symbols\\tag-symbols.json", new byte[] { 1, 2, 3, 250 }));

            ProjectPackage back = ProjectPackages.Deserialize(ProjectPackages.Serialize(package));

            PackageRecord record = Assert.Single(back.Records);
            Assert.Equal("Nhà phố Q7", ProjectStorage.Serializer.Unwrap(record.ToEnvelope()).Info.Name);
            PackageFile file = Assert.Single(back.Files);
            Assert.Equal("Symbols/tag-symbols.json", file.Path);
            Assert.Equal(new byte[] { 1, 2, 3, 250 }, file.Bytes());
            Assert.Contains("Nhà phố Q7", ProjectPackages.Describe(back));
            Assert.Contains("thông tin dự án", ProjectPackages.Describe(back));
        }

        [Theory]
        [InlineData("TPA_PROJECT", true)]
        [InlineData("TPA_SETTINGS", true)]
        [InlineData("TPA_FUTURE_MODULE", true)]
        [InlineData("TPA_INDEX", false)]
        [InlineData("TPA_SYNC_STEP", false)]
        [InlineData("TPA_CHANGELOG", false)]
        [InlineData("ACAD_GROUP", false)]
        public void Only_Tool_Records_Of_The_Project_Are_Packed(string key, bool included) =>
            Assert.Equal(included, ProjectPackages.IncludeKey(key));

        [Theory]
        [InlineData("DoorLibrary/cua.json", true)]
        [InlineData("Grids\\grid-templates.json", true)]
        [InlineData("Backups/A.tpaproj", false)]
        [InlineData("Templates/A.tpaproj", false)]
        [InlineData("recent-folder.txt", false)]
        [InlineData("../evil.dll", false)]
        [InlineData("C:/Windows/x.dll", false)]
        [InlineData("/etc/passwd", false)]
        [InlineData("a/./b.json", false)]
        public void Library_Paths_Must_Be_Safe(string path, bool included) => Assert.Equal(included, ProjectPackages.IncludeFile(path));

        [Fact]
        public void Not_A_Package_Or_Newer_Version_Is_Refused()
        {
            Assert.Throws<InvalidDataException>(() => ProjectPackages.Deserialize("{\"format\":\"khac\"}"));
            Assert.Throws<InvalidDataException>(() => ProjectPackages.Deserialize("không phải json"));
            Assert.Throws<InvalidDataException>(() => ProjectPackages.Deserialize("{\"format\":\"tpa.package\",\"version\":99}"));
        }

        [Fact]
        public void Suggested_File_Name_Is_Clean()
        {
            Assert.Equal("Nhà A_B.tpaproj", ProjectPackages.SuggestFileName("Nhà A/B", "x.dwg"));
            Assert.Equal("Ban ve 1.tpaproj", ProjectPackages.SuggestFileName("", "Ban ve 1.dwg"));
        }

        [Fact]
        public void Dialog_Opens_At_Last_Folder_Then_Drawing_Folder()
        {
            Func<string, bool> exists = f => f == "D:/HoSo" || f == "D:/BanVe";
            Assert.Equal("D:/HoSo", ProjectPackages.PickFolder("D:/HoSo", "D:/BanVe", exists));
            Assert.Equal("D:/BanVe", ProjectPackages.PickFolder("E:/DaXoa", "D:/BanVe", exists));
            Assert.Equal("D:/BanVe", ProjectPackages.PickFolder(null, "D:/BanVe", exists));
            Assert.Equal(string.Empty, ProjectPackages.PickFolder("", "", exists));
        }

        [Fact]
        public void Newest_Package_Is_Preselected()
        {
            var files = new[]
            {
                new System.Collections.Generic.KeyValuePair<string, DateTime>("A.tpaproj", new DateTime(2026, 10, 1)),
                new System.Collections.Generic.KeyValuePair<string, DateTime>("B.TPAPROJ", new DateTime(2026, 10, 20)),
                new System.Collections.Generic.KeyValuePair<string, DateTime>("C.dwg", new DateTime(2026, 10, 27)),
            };
            Assert.Equal("B.TPAPROJ", ProjectPackages.NewestPackage(files));
            Assert.Null(ProjectPackages.NewestPackage(Array.Empty<System.Collections.Generic.KeyValuePair<string, DateTime>>()));
        }

        [Fact]
        public void Reset_Keeps_Project_Data()
        {
            Assert.Contains("TPA_SETTINGS", ProjectPackages.ResetKeys);
            Assert.DoesNotContain("TPA_PROJECT", ProjectPackages.ResetKeys);
            Assert.DoesNotContain("TPA_WALLTYPES", ProjectPackages.ResetKeys);
        }

        [Fact]
        public void Schema_2_Zero_Elevation_Moves_Into_Project_Note()
        {
            const string v2 = "{\"info\":{\"name\":\"A\",\"address\":\"\",\"zeroElevation\":\"+12.350 so với mốc\",\"owner\":\"\",\"company\":\"CTY\",\"author\":\"Tín\"},"
                + "\"levels\":[],\"currentLevelId\":\"\",\"defaultBeamDepth\":400}";
            ProjectModel project = ProjectStorage.Serializer.Unwrap(new DataEnvelope(ProjectStorage.DataType, 2, v2));

            Assert.Equal("Cos ±0.000 = +12.350 so với mốc", project.Info.Note);
            Assert.Equal(string.Empty, project.Info.ZeroElevation);
            Assert.Equal("CTY", project.Info.Company); // giữ để khung tên cũ còn đúng
            Assert.Equal(3, ProjectStorage.CurrentVersion);
        }

        [Fact]
        public void Title_Block_Uses_Settings_Then_Old_Project_Info()
        {
            Assert.Equal("CTY MỚI", TitleBlockSettings.Pick(" CTY MỚI ", "CTY CŨ"));
            Assert.Equal("CTY CŨ", TitleBlockSettings.Pick("", "CTY CŨ"));
            var settings = SettingsStorage.Serializer.Unwrap(SettingsStorage.Serializer.Wrap(new ProjectSettings { TitleBlock = { Company = "X", Author = "Y" } }));
            Assert.Equal("X", settings.TitleBlock.Company);
            Assert.Equal("Y", settings.TitleBlock.Author);
        }
    }
}
