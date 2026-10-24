using System;
using TPArch.Core.Persistence;
using TPArch.Core.Settings;
using TPArch.Core.Walls;
using Xunit;
using static TPArch.Core.Tests.Walls.WallTestData;

namespace TPArch.Core.Tests.Walls
{
    public class WallTemplateTests
    {
        [Fact]
        public void CreateWall_Auto_Height_From_Settings()
        {
            ProjectSettings settings = NewSettings();
            Wall wall = new WallTemplate().CreateWall(new[] { P(0, 0), P(3000, 0) }, false, settings);

            Assert.Equal(WallHeightMode.Auto, wall.HeightMode);
            Assert.Equal(3200, wall.Height, 9);
            Assert.False(string.IsNullOrEmpty(wall.Id));
        }

        [Fact]
        public void CreateWall_Manual_Height()
        {
            Wall wall = new WallTemplate { ManualHeight = true, ManualHeightValue = 2700 }
                .CreateWall(new[] { P(0, 0), P(3000, 0) }, false, NewSettings());

            Assert.True(wall.IsManualHeight);
            Assert.Equal(2700, wall.Height, 9);
        }

        [Fact]
        public void CreateWall_Too_Few_Points_Throws()
        {
            Assert.Throws<ArgumentException>(() =>
                new WallTemplate().CreateWall(new[] { P(0, 0), P(0, 0) }, false, NewSettings()));
        }

        [Fact]
        public void CreateWall_Zero_Thickness_Throws()
        {
            Assert.Throws<ArgumentException>(() =>
                new WallTemplate { Thickness = 0 }.CreateWall(new[] { P(0, 0), P(10, 0) }, false, NewSettings()));
        }

        [Fact]
        public void ApplyTo_Keeps_Path_And_Locks_Renamed()
        {
            Wall wall = new WallTemplate().CreateWall(new[] { P(0, 0), P(3000, 0) }, false, NewSettings());
            string id = wall.Id;
            WallTemplate edit = WallTemplate.FromWall(wall);
            edit.Name = "T-1.2";
            edit.Thickness = 220;

            edit.ApplyTo(wall, NewSettings());

            Assert.Equal(id, wall.Id);
            Assert.Equal(220, wall.Thickness);
            Assert.True(wall.NameLocked);
            Assert.Equal(3000, wall.Path[1].X);
        }

        [Fact]
        public void FromWall_Then_ApplyTo_Is_Identity()
        {
            Wall wall = new WallTemplate { Thickness = 200, ManualHeight = true, ManualHeightValue = 2900 }
                .CreateWall(new[] { P(0, 0), P(3000, 0) }, false, NewSettings());
            string before = JsonCodec.Serialize(wall);

            WallTemplate.FromWall(wall).ApplyTo(wall, NewSettings());

            Assert.Equal(before, JsonCodec.Serialize(wall));
        }

        [Fact]
        public void Template_Finishes_Are_Copied_Not_Shared()
        {
            var template = new WallTemplate();
            Wall wall = template.CreateWall(new[] { P(0, 0), P(3000, 0) }, false, NewSettings());
            template.Finishes.Left.Thickness = 99;

            Assert.Equal(15, wall.Finishes.Left.Thickness);
        }

        [Fact]
        public void RefreshFromSettings_Updates_Auto_Height_Only()
        {
            ProjectSettings settings = NewSettings();
            Wall auto = new WallTemplate().CreateWall(new[] { P(0, 0), P(3000, 0) }, false, settings);
            Wall manual = new WallTemplate { ManualHeight = true, ManualHeightValue = 2500 }
                .CreateWall(new[] { P(0, 0), P(3000, 0) }, false, settings);
            settings.Levels.UpperSlabElevation = 3900;

            Assert.True(WallTemplate.RefreshFromSettings(auto, settings));
            Assert.False(WallTemplate.RefreshFromSettings(manual, settings));
            Assert.Equal(3500, auto.Height, 9);
            Assert.Equal(2500, manual.Height, 9);
        }

        [Fact]
        public void Wall_Remembers_Level_And_Refresh_Uses_Its_Level()
        {
            var project = new TPArch.Core.Project.ProjectModel { DefaultBeamDepth = 400 };
            project.Levels.AddRange(TPArch.Core.Project.ProjectRules.Generate(0, new[] { 3600.0, 3300 }, null));
            TPArch.Core.Project.BuildingLevel second = project.Levels[1];
            ProjectSettings settings = NewSettings();
            settings.Levels = TPArch.Core.Project.ProjectRules.ToLevelSettings(project, second);

            Wall wall = new WallTemplate().CreateWall(new[] { P(0, 0), P(3000, 0) }, false, settings);
            Assert.Equal(second.Id, wall.LevelId);
            Assert.Equal(3600, wall.BaseElevation, 9);
            Assert.Equal(2900, wall.Height, 9);

            // Đổi cos tầng 2 lên 3900 → "Áp dụng lại" với cao độ của tầng 2.
            second.Elevation = 3900;
            Assert.True(WallTemplate.RefreshFromSettings(wall, WithLevel(TPArch.Core.Project.ProjectRules.ToLevelSettings(project, second))));
            Assert.Equal(3900, wall.BaseElevation, 9);
            Assert.Equal(2600, wall.Height, 9);

            Wall back = WallStorage.Serializer.Unwrap(WallStorage.Serializer.Wrap(wall));
            Assert.Equal(second.Id, back.LevelId);
        }

        private static ProjectSettings WithLevel(LevelSettings levels)
        {
            ProjectSettings settings = NewSettings();
            settings.Levels = levels;
            return settings;
        }

        [Fact]
        public void MergeChanges_Only_Edited_Fields_Apply_To_Each_Wall()
        {
            ProjectSettings settings = NewSettings();
            Wall first = new WallTemplate { Name = "T1", Thickness = 110 }.CreateWall(new[] { P(0, 0), P(3000, 0) }, false, settings);
            Wall second = new WallTemplate { Name = "T2", Thickness = 220 }.CreateWall(new[] { P(0, 0), P(0, 3000) }, false, settings);

            WallTemplate loaded = WallTemplate.FromWall(first);
            WallTemplate edited = loaded.Clone();
            edited.Thickness = 200;
            edited.Finishes.Top = new WallFinish(FinishType.Inner, 10, true, 0);

            WallTemplate forSecond = WallTemplate.MergeChanges(loaded, edited, second);
            forSecond.ApplyTo(second, settings);

            Assert.Equal("T2", second.Name);
            Assert.False(second.NameLocked);
            Assert.Equal(200, second.Thickness, 9);
            Assert.Equal(FinishType.Inner, second.Finishes.Top.Type);
            Assert.Equal(new WallTemplate().Finishes.Left.Type, second.Finishes.Left.Type);
        }

        [Fact]
        public void Changing_Thickness_Keeps_Wall_Center()
        {
            // Tường dày 110 vẽ từ mép trái: tim thân tường ở −55 so với đường vẽ. Đổi dày 200 → tim vẫn ở −55 (dày ra đều hai bên).
            ProjectSettings settings = NewSettings();
            Wall wall = new WallTemplate { Thickness = 110, Justification = WallJustification.Left }
                .CreateWall(new[] { P(0, 0), P(3000, 0) }, false, settings);
            WallTemplate loaded = WallTemplate.FromWall(wall);
            WallTemplate edited = loaded.Clone();
            edited.Thickness = 200;

            WallTemplate.MergeChanges(loaded, edited, wall).ApplyTo(wall, settings);

            Assert.Equal(200, wall.Thickness, 9);
            Assert.Equal(-55, wall.CenterOffset, 9);
            Assert.Equal(45, wall.LeftFaceOffset, 9);
        }

        [Fact]
        public void Offset_Buttons_Place_Body_From_Axis()
        {
            // Spec plan-walls.md: dày 100, lệch 50 về trái → mép phải trùng tim (đường vẽ).
            ProjectSettings settings = NewSettings();
            Wall wall = new WallTemplate { Thickness = 100, Justification = WallJustification.Center }
                .CreateWall(new[] { P(0, 0), P(3000, 0) }, false, settings);
            WallTemplate loaded = WallTemplate.FromWall(wall);
            WallTemplate edited = loaded.Clone();
            edited.AxisOffset = 50;

            WallTemplate.MergeChanges(loaded, edited, wall).ApplyTo(wall, settings);

            Assert.Equal(100, wall.LeftFaceOffset, 9);
            Assert.Equal(0, wall.LeftFaceOffset - wall.Thickness, 9);   // mép phải trên đường vẽ
            WallShape shape = WallGeometry.Compute(wall);
            Assert.Equal(100, shape.LeftEdge[0].Y, 9);
            Assert.Equal(0, shape.RightEdge[0].Y, 9);
        }
    }
}
