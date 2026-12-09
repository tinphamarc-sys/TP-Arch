using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Persistence;
using TPArch.Core.Project;
using TPArch.Core.Settings;
using Xunit;

namespace TPArch.Core.Tests.Project
{
    /// <summary>V4 (06/12): trục cos mặt cắt / mặt đứng — bấm 2 điểm, mỗi tầng một nét + ký hiệu cos, Đồng bộ | Riêng với Bảng cao độ.</summary>
    public class LevelAxisTests
    {
        [Fact]
        public void Pick_Levels_By_Number_And_Range()
        {
            Assert.Equal(new[] { 0, 1, 2, 3 }, LevelAxisRules.ParsePick("", 4, out _));
            Assert.Equal(new[] { 0, 1, 2, 3 }, LevelAxisRules.ParsePick("*", 4, out _));
            Assert.Equal(new[] { 0, 2, 3 }, LevelAxisRules.ParsePick("1, 3-4", 4, out _));
            Assert.Equal(new[] { 1, 2 }, LevelAxisRules.ParsePick("3-2 2", 4, out _));
            Assert.Null(LevelAxisRules.ParsePick("5", 4, out string error));
            Assert.Contains("1 tới 4", error);
            Assert.Null(LevelAxisRules.ParsePick("a", 4, out error));
            Assert.Contains("không phải số tầng", error);
        }

        [Fact]
        public void Match_Level_Prefers_Same_Name_Then_Nearest_Cos()
        {
            var levels = new List<BuildingLevel>
            {
                new BuildingLevel("Tầng 1", 0) { Id = "a" },
                new BuildingLevel("Tầng 2", 3600) { Id = "b" },
                new BuildingLevel("Mái", 7200) { Id = "c" },
            };

            Assert.Equal("c", LevelAxisRules.MatchLevel(new LevelAxis { Name = "mái", Cos = 100 }, levels)!.Id);
            Assert.Equal("b", LevelAxisRules.MatchLevel(new LevelAxis { Name = "Lửng", Cos = 3000 }, levels)!.Id);
            Assert.Null(LevelAxisRules.MatchLevel(new LevelAxis { Name = "Tầng 1" }, new List<BuildingLevel>()));
            Assert.Null(LevelAxisRules.MatchLevel(new LevelAxis { Name = "Tầng 1" }, new[] { new BuildingLevel("Tầng 1", 0) { Id = string.Empty } }));
        }

        [Fact]
        public void Up_Follows_Ucs_Angle_And_Angle_Round_Trips()
        {
            var axis = new LevelAxis { Id = "x", Cos = 3600, Name = "Tầng 2", Angle = Math.PI / 2 };
            Assert.Equal(-1, axis.Up.X, 9);
            Assert.Equal(0, axis.Up.Y, 9);

            LevelAxis back = LevelAxisRules.Serializer.Unwrap(LevelAxisRules.Serializer.Wrap(axis));
            Assert.Equal(Math.PI / 2, back.Angle, 9);
            Assert.Equal(1, new LevelAxis().Up.Y, 9);
        }

        private static List<BuildingLevel> Levels() => new List<BuildingLevel>
        {
            new BuildingLevel("Tầng 2", 3600) { Id = "t2" },
            new BuildingLevel("Tầng 1", 0) { Id = "t1" },
            new BuildingLevel("Mái", 7200) { Id = "m" },
        };

        [Fact]
        public void Layout_Draws_One_Line_Per_Level_From_Zero_Point()
        {
            List<LevelAxisDraft> drafts = LevelAxisRules.Layout(Levels(), new Vector2(1000, 500), 9000, 250);

            Assert.Equal(new[] { "t1", "t2", "m" }, drafts.Select(d => d.Axis.LevelId));
            Assert.Equal(500, drafts[0].Line.Start.Y, 6);
            Assert.Equal(4100, drafts[1].Line.Start.Y, 6);
            Assert.Equal(1000, drafts[1].Line.Start.X, 6);
            Assert.Equal(new Vector2(9000, 4100), drafts[1].MarkAt);
            Assert.True(drafts[0].IsZero);
            Assert.True(drafts[2].NameAt.Y < drafts[2].Line.Start.Y);
            Assert.Equal(3600, drafts[1].Axis.Cos);
            Assert.All(drafts, d => Assert.False(string.IsNullOrEmpty(d.Axis.Id)));
        }

        [Fact]
        public void Same_X_Points_Give_A_Default_Length()
        {
            LevelAxisDraft draft = LevelAxisRules.Layout(Levels().Take(1), new Vector2(0, 0), 0, 300).Single();
            Assert.Equal(3000, draft.Line.End.X, 6);
        }

        [Fact]
        public void Synced_Axis_Follows_Level_Table_By_The_Difference()
        {
            var axis = new LevelAxis { LevelId = "t2", Cos = 3600, Name = "Tầng 2" };
            List<BuildingLevel> levels = Levels();
            levels[0].Elevation = 3900;
            levels[0].Name = "Tầng 2 (lửng)";

            double shift = LevelAxisRules.Follow(axis, levels, out string? name);

            Assert.Equal(300, shift, 6);
            Assert.Equal("Tầng 2 (lửng)", name);
            Assert.Equal("+3.900", LevelAxisRules.CosText(axis, levels));
        }

        [Fact]
        public void Own_Or_Orphan_Axis_Stays()
        {
            var own = new LevelAxis { Cos = 1500, Name = "Sàn lửng" };
            Assert.Equal(0, LevelAxisRules.Follow(own, Levels(), out string? none));
            Assert.Null(none);
            Assert.Equal("+1.500", LevelAxisRules.CosText(own, Levels()));

            var orphan = new LevelAxis { LevelId = "đã-xóa", Cos = 900 };
            Assert.Equal(0, LevelAxisRules.Follow(orphan, Levels(), out _));
        }

        [Fact]
        public void Storage_Round_Trip()
        {
            var axis = new LevelAxis { Id = "x", LevelId = "t1", Cos = 0, Name = "Tầng 1", Mark = 42, NameText = 43 };
            DataEnvelope envelope = LevelAxisRules.Serializer.Wrap(axis);
            Assert.True(LevelAxisRules.IsLevelAxis(envelope));
            LevelAxis back = LevelAxisRules.Serializer.Unwrap(envelope);
            Assert.Equal(42, back.Mark);
            Assert.Equal("Tầng 1", back.Name);
            Assert.True(back.Synced);
        }

        /// <summary>07/12 ("chưa chuẩn hóa layer"): mọi trục cos — kể cả ±0.000 — cùng vai trò layer nét trục của hình triển khai.</summary>
        [Fact]
        public void Every_Level_Axis_Line_Uses_The_Deploy_Axis_Layer_Role()
        {
            Assert.Equal(nameof(DeployStroke.Axis), LevelAxisRules.LineRole);
            Assert.Equal(LayerIds.WallAxis, DeployLayers.SettingsLayerFor(LevelAxisRules.LineRole));

            List<LevelAxisDraft> drafts = LevelAxisRules.Layout(Levels(), new Vector2(0, 0), 20000, 250);
            Assert.All(drafts, d => Assert.Equal(LevelAxisRules.LayerVersion, d.Axis.LayerVersion));
        }

        [Fact]
        public void Old_Zero_Axis_On_Text_Layer_Moves_Once_To_The_Axis_Layer()
        {
            var oldZero = new LevelAxis { Cos = 0 };
            Assert.True(LevelAxisRules.NeedsLayerFix(oldZero, onTextLayer: true));
            Assert.False(LevelAxisRules.NeedsLayerFix(oldZero, onTextLayer: false)); // người dùng đã đổi sang layer khác → giữ (mục 29)
            Assert.False(LevelAxisRules.NeedsLayerFix(new LevelAxis { Cos = 3600 }, onTextLayer: true)); // tầng khác chưa từng được tool đặt lên layer chữ
            Assert.False(LevelAxisRules.NeedsLayerFix(new LevelAxis { Cos = 0, LayerVersion = LevelAxisRules.LayerVersion }, onTextLayer: true)); // đã chuyển / vẽ sau 07/12 → người dùng tự đặt
        }

        [Fact]
        public void Layer_Version_Is_Zero_For_Old_Data_And_Round_Trips()
        {
            LevelAxis old = LevelAxisRules.Serializer.Unwrap(LevelAxisRules.Serializer.Wrap(new LevelAxis { Id = "x", Cos = 0 }));
            Assert.Equal(0, old.LayerVersion);
            Assert.DoesNotContain("layerV", LevelAxisRules.Serializer.Wrap(new LevelAxis { Id = "x" }).Payload);

            LevelAxis back = LevelAxisRules.Serializer.Unwrap(LevelAxisRules.Serializer.Wrap(new LevelAxis { Id = "x", LayerVersion = LevelAxisRules.LayerVersion }));
            Assert.Equal(LevelAxisRules.LayerVersion, back.LayerVersion);
        }
    }
}
