using System;
using System.IO;
using TPArch.Core.Settings;
using Xunit;

namespace TPArch.Core.Tests.Settings
{
    public sealed class StandardsLibraryTests : IDisposable
    {
        private readonly string _folder = Path.Combine(Path.GetTempPath(), "tpa-std-" + Guid.NewGuid().ToString("N"));

        public void Dispose()
        {
            if (Directory.Exists(_folder))
            {
                Directory.Delete(_folder, true);
            }
        }

        [Fact]
        public void Missing_Folder_Has_No_Sets_And_No_Active()
        {
            Assert.Empty(StandardsLibrary.Names(_folder));
            Assert.Null(StandardsLibrary.ActiveName(_folder, "Công ty A"));
            Assert.Null(StandardsLibrary.Read(_folder, "Công ty A"));
        }

        [Fact]
        public void Write_Then_Read_Round_Trips_And_Lists_Sorted()
        {
            StandardsLibrary.Write(_folder, "Công ty B", new ProjectSettings { DrawingScale = 100 });
            string name = StandardsLibrary.Write(_folder, "  Công ty: A ", new ProjectSettings { DrawingScale = 75 });

            Assert.Equal("Công ty A", name);
            Assert.Equal(new[] { "Công ty A", "Công ty B" }, StandardsLibrary.Names(_folder));
            Assert.Equal(75, StandardsLibrary.Read(_folder, "công ty a")!.DrawingScale);
            Assert.False(File.Exists(Path.Combine(_folder, "Công ty A.json.tmp")));
        }

        [Fact]
        public void Write_Overwrites_Existing_Set()
        {
            StandardsLibrary.Write(_folder, "A", new ProjectSettings { DrawingScale = 50 });
            StandardsLibrary.Write(_folder, "A", new ProjectSettings { DrawingScale = 200 });

            Assert.Single(StandardsLibrary.Names(_folder));
            Assert.Equal(200, StandardsLibrary.Read(_folder, "A")!.DrawingScale);
        }

        [Fact]
        public void Active_Falls_Back_To_First_Set_When_Recorded_Is_Gone()
        {
            StandardsLibrary.Write(_folder, "Bộ 2", new ProjectSettings());
            StandardsLibrary.Write(_folder, "Bộ 1", new ProjectSettings());

            Assert.Equal("Bộ 2", StandardsLibrary.ActiveName(_folder, "bộ 2"));
            Assert.Equal("Bộ 1", StandardsLibrary.ActiveName(_folder, "Đã xóa"));
            Assert.Equal("Bộ 1", StandardsLibrary.ActiveName(_folder, string.Empty));
        }

        [Fact]
        public void Corrupt_File_Throws_InvalidData()
        {
            Directory.CreateDirectory(_folder);
            File.WriteAllText(Path.Combine(_folder, "Hỏng.json"), "not json");

            Assert.Throws<InvalidDataException>(() => StandardsLibrary.Read(_folder, "Hỏng"));
        }

        [Fact]
        public void Rename_Moves_File_And_Rejects_Duplicates()
        {
            StandardsLibrary.Write(_folder, "A", new ProjectSettings { DrawingScale = 75 });
            StandardsLibrary.Write(_folder, "B", new ProjectSettings());

            Assert.Equal("C", StandardsLibrary.Rename(_folder, "A", " C "));
            Assert.Equal(new[] { "B", "C" }, StandardsLibrary.Names(_folder));
            Assert.Equal(75, StandardsLibrary.Read(_folder, "C")!.DrawingScale);
            Assert.Throws<ArgumentException>(() => StandardsLibrary.Rename(_folder, "C", "b"));
            Assert.Throws<ArgumentException>(() => StandardsLibrary.Rename(_folder, "C", " / "));
            Assert.Throws<ArgumentException>(() => StandardsLibrary.Rename(_folder, "Không có", "D"));
        }

        [Fact]
        public void Rename_Can_Change_Case_Only()
        {
            StandardsLibrary.Write(_folder, "cong ty", new ProjectSettings());

            Assert.Equal("Cong Ty", StandardsLibrary.Rename(_folder, "cong ty", "Cong Ty"));
            Assert.Equal(new[] { "Cong Ty" }, StandardsLibrary.Names(_folder));
        }

        [Fact]
        public void UniqueName_Adds_Counter()
        {
            Assert.Equal(StandardsSets.DefaultName, StandardsLibrary.UniqueName(_folder, "  "));
            StandardsLibrary.Write(_folder, "A", new ProjectSettings());
            StandardsLibrary.Write(_folder, "A (2)", new ProjectSettings());

            Assert.Equal("A (3)", StandardsLibrary.UniqueName(_folder, "A"));
            Assert.Equal("B", StandardsLibrary.UniqueName(_folder, "B"));
        }
    }
}
