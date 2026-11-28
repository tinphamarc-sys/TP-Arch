using System;
using System.Collections.Generic;
using TPArch.Core.Geometry;
using TPArch.Core.Interior;
using TPArch.Core.Interop;
using Xunit;

namespace TPArch.Core.Tests.Interior
{
    /// <summary>Tag phòng / đồ nội thất là block có thuộc tính, áp sửa trên block (ADR-0011, spec interop I6).</summary>
    public class InteriorObjectsTests
    {
        private static Room MakeRoom()
        {
            Room room = RoomRules.Create(new[] { new Vector2(0, 0), new Vector2(4000, 0), new Vector2(4000, 3000), new Vector2(0, 3000) },
                new Vector2(2000, 1500), "P1", "Phòng ngủ");
            room.CeilingHeight = 3000;
            return room;
        }

        private static FieldChange Attr(string tag, string after) =>
            new FieldChange { Field = ChangeFields.AttributePrefix + tag, Label = tag, Before = string.Empty, After = after };

        private static BimFingerprint Pose(double x, double y, double rotation = 0, double sx = 1, double sy = 1) =>
            new BimFingerprint { X = x, Y = y, Rotation = rotation, ScaleX = sx, ScaleY = sy };

        [Fact]
        public void Room_Block_Is_Shared_By_Text_Height_And_Layer()
        {
            string name = InteriorObjects.RoomBlockName(250, "TPA_PHONG");

            Assert.StartsWith("TPA_PHONG_250_", name);
            Assert.Equal(name, InteriorObjects.RoomBlockName(250, "TPA_PHONG"));
            Assert.NotEqual(name, InteriorObjects.RoomBlockName(300, "TPA_PHONG"));
        }

        [Fact]
        public void Tag_Layout_Centres_Name_And_Area_On_Label()
        {
            // Tag v2 (người dùng 25/11): tên 2,5 mm giấy (250 ở 1/100), diện tích 2,0 mm giấy, cụm chữ giữa điểm tag.
            List<(double OffsetY, double Height)> layout = InteriorObjects.TagLayout(250);

            Assert.Equal(2, layout.Count);
            Assert.Equal(250, layout[0].Height, 6);
            Assert.Equal(200, layout[1].Height, 6);
            double top = layout[0].OffsetY + (layout[0].Height / 2);
            double bottom = layout[1].OffsetY - (layout[1].Height / 2);
            Assert.Equal(top, -bottom, 6);
            Assert.Equal(2, RoomAttributeTags.Visible.Count);
            Assert.Contains(RoomAttributeTags.Hidden, h => h.Tag == RoomAttributeTags.Level); // cos sàn vẫn là thuộc tính (ẩn) cho đối tác / bảng
            Assert.Equal("Arial Bold", RoomAttributeTags.StyleOf(RoomAttributeTags.Name));
            Assert.Equal("arialbd.ttf", RoomAttributeTags.FontFor(RoomAttributeTags.NameStyle));
            Assert.Equal("arial.ttf", RoomAttributeTags.FontFor(RoomAttributeTags.StyleOf(RoomAttributeTags.AreaLine)));
        }

        [Fact]
        public void Hidden_Lines_Follow_Room_Flags_And_Block_Name_Changes_For_V2()
        {
            Room room = MakeRoom();
            Assert.Empty(RoomAttributeTags.HiddenLines(room));
            room.TagHideArea = true;
            Assert.Equal(new[] { RoomAttributeTags.AreaLine }, RoomAttributeTags.HiddenLines(room));
            room.TagHideName = true;
            Assert.Equal(2, RoomAttributeTags.HiddenLines(room).Count);
            Room copy = TPArch.Core.Persistence.JsonCodec.Deserialize<Room>(TPArch.Core.Persistence.JsonCodec.Serialize(room));
            Assert.True(copy.TagHideName && copy.TagHideArea);
            TPArch.Core.Project.DeploySymbol tag = TPArch.Core.Project.RoomDeployRules.RoomTagSymbol(TPArch.Core.Geometry.Vector2.Zero, room, 250, true, default);
            Assert.All(tag.Attributes, x => Assert.True(x.Invisible)); // hình triển khai ẩn theo phòng (Đồng bộ)
        }

        [Fact]
        public void Level_Mark_Sits_Centred_Under_Tag_And_Mark_Data_Round_Trips()
        {
            // Cos mặt bằng gốc (R2, 25/11): ký hiệu cos tròn căn giữa dưới tag, cách 0,4 × cỡ chữ.
            Room room = MakeRoom();
            (double width, double height) = InteriorObjects.TagSize(room, 250);
            Assert.True(width > 0 && height > 250);
            TPArch.Core.Project.DeploySymbol mark = TPArch.Core.Project.LevelMarkTemplates.Build(TPArch.Core.Project.LevelMarkTemplates.Circle, TPArch.Core.Geometry.Vector2.Zero, "±0.000", string.Empty, false, false, 100);
            TPArch.Core.Geometry.Vector2 at = TPArch.Core.Project.LevelMarkTemplates.UnderTag(mark, new TPArch.Core.Geometry.Vector2(1000, 2000), height, 100);
            (TPArch.Core.Geometry.Vector2 min, TPArch.Core.Geometry.Vector2 max) = mark.ScaledBounds();
            // CHỮ số cos căn giữa dưới tag (28/11 — "dời kí hiệu cote qua trái chút để chữ căn giữa"): chữ trái tại x = 3 mm giấy, rộng theo Arial × 0,8.
            TPArch.Core.Project.DeployAttribute cos = System.Linq.Enumerable.Single(mark.Attributes, a => a.Tag == TPArch.Core.Project.LevelMarkTemplates.CosTag);
            double textWidth = TPArch.Core.Project.LevelMarkTemplates.TextWidth("±0.000", cos.Height, cos.WidthFactor);
            Assert.Equal(1000, at.X + ((cos.Position.X + (textWidth / 2)) * 100), 6);
            Assert.True(at.X < 1000 - (cos.Position.X * 100)); // ký hiệu tròn lệch sang trái chữ
            Assert.Equal(2000 - (height / 2) - 100, at.Y + max.Y, 6);
            TPArch.Core.Persistence.DataEnvelope envelope = RoomLevelMarkStorage.Serializer.Wrap(new RoomLevelMark { RoomId = "r1", LabelX = 5, LabelY = 6 });
            RoomLevelMark? read = RoomLevelMarkStorage.TryRead(envelope);
            Assert.Equal("r1", read!.RoomId);
            Assert.Null(RoomLevelMarkStorage.TryRead(RoomStorage.Serializer.Wrap(room)));
        }

        [Fact]
        public void Level_Mark_Follows_Tag_Without_Double_Move_And_Keeps_User_Place_And_Text()
        {
            var data = new RoomLevelMark { RoomId = "r", LabelX = 0, LabelY = 0, MarkX = 0, MarkY = -300 };
            var home = new TPArch.Core.Geometry.Vector2(10, -320); // tỷ lệ / chữ đổi → chỗ căn mới
            // MOVE tag (cos đứng yên), chưa dời riêng → về chỗ căn giữa dưới tag mới.
            (TPArch.Core.Geometry.Vector2 t1, bool u1) = RoomLevelMarkRules.Place(new TPArch.Core.Geometry.Vector2(0, -300), data, new TPArch.Core.Geometry.Vector2(500, 0), home + new TPArch.Core.Geometry.Vector2(500, 0));
            Assert.Equal(new TPArch.Core.Geometry.Vector2(510, -320), t1);
            Assert.False(u1);
            // MOVE cả tag lẫn cos cùng vectơ → không dời thêm lần nữa.
            (TPArch.Core.Geometry.Vector2 t2, _) = RoomLevelMarkRules.Place(new TPArch.Core.Geometry.Vector2(500, -300), data, new TPArch.Core.Geometry.Vector2(500, 0), new TPArch.Core.Geometry.Vector2(500, -300));
            Assert.Equal(new TPArch.Core.Geometry.Vector2(500, -300), t2);
            // Người dùng dời riêng cos → giữ đúng chỗ, đánh dấu đặt riêng.
            (TPArch.Core.Geometry.Vector2 t3, bool u3) = RoomLevelMarkRules.Place(new TPArch.Core.Geometry.Vector2(900, 900), data, TPArch.Core.Geometry.Vector2.Zero, home);
            Assert.Equal(new TPArch.Core.Geometry.Vector2(900, 900), t3);
            Assert.True(u3);
            // Đã đặt riêng, sau đó MOVE tag → cos đi theo, giữ độ lệch.
            var placed = new RoomLevelMark { MarkX = 900, MarkY = 900, UserPlaced = true };
            (TPArch.Core.Geometry.Vector2 t4, bool u4) = RoomLevelMarkRules.Place(new TPArch.Core.Geometry.Vector2(900, 900), placed, new TPArch.Core.Geometry.Vector2(100, 0), home);
            Assert.Equal(new TPArch.Core.Geometry.Vector2(1000, 900), t4);
            Assert.True(u4);
            // Chữ: người dùng sửa (EATTEDIT) → giữ; chưa sửa → theo mô hình.
            var written = new RoomLevelMark { Cos = "±0.000" };
            Assert.Equal("+0.020 (TCN)", RoomLevelMarkRules.CosText("+0.020 (TCN)", written, "−0.020"));
            Assert.Equal("−0.020", RoomLevelMarkRules.CosText("±0.000", written, "−0.020"));
        }

        [Fact]
        public void Room_Values_Show_Tag_Lines_And_Hidden_Data()
        {
            Dictionary<string, string> values = InteriorObjects.RoomValues(MakeRoom());

            Assert.Equal("PHÒNG NGỦ", values[RoomAttributeTags.Name]);
            Assert.Equal("12.00 m²", values[RoomAttributeTags.AreaLine]); // v2: chỉ diện tích (số phòng ở thuộc tính ẩn)
            Assert.Equal("P1", values[RoomAttributeTags.Number]);
            Assert.Equal("3000", values[RoomAttributeTags.CeilingHeight]);
        }

        [Fact]
        public void Room_Edit_Name_Number_Finishes_Ceiling()
        {
            Room room = MakeRoom();

            InteriorSyncResult result = InteriorSync.ApplyRoom(room, new[]
            {
                Attr(RoomAttributeTags.Name, "Phòng khách"),
                Attr(RoomAttributeTags.Number, "P9"),
                Attr(RoomAttributeTags.FloorFinish, "Gỗ"),
                Attr(RoomAttributeTags.CeilingHeight, "2800"),
                Attr(RoomAttributeTags.AreaLine, "P9 · 99 m²"),
            });

            Assert.True(result.Ok);
            Assert.True(result.Changed);
            Assert.Equal("Phòng khách", room.Name);
            Assert.Equal("P9", room.Number);
            Assert.Equal("Gỗ", room.FloorFinish);
            Assert.Equal(2800, room.CeilingHeight, 6);
            Assert.NotEmpty(result.Notes); // dòng diện tích bỏ qua
        }

        [Fact]
        public void Room_Bad_Values_Change_Nothing()
        {
            Room room = MakeRoom();

            InteriorSyncResult result = InteriorSync.ApplyRoom(room, new[] { Attr(RoomAttributeTags.Name, " "), Attr(RoomAttributeTags.CeilingHeight, "cao") });

            Assert.Equal(2, result.Errors.Count);
            Assert.Equal("Phòng ngủ", room.Name);
            Assert.Equal(3000, room.CeilingHeight, 6);
        }

        [Fact]
        public void Room_Move_Shifts_Label_And_Boundary()
        {
            Room room = MakeRoom();

            InteriorSyncResult result = InteriorSync.MoveRoom(room, Pose(2000, 1500), Pose(2500, 1500));

            Assert.True(result.Changed);
            Assert.Equal(2500, room.LabelX, 6);
            Assert.Equal(12, RoomRules.Area(room), 6);
        }

        [Fact]
        public void Furniture_Builtin_Resize_And_Library_Cannot()
        {
            var builtin = new Furniture { Source = FurnitureSource.Builtin, Name = "Giường", Width = 1600, Depth = 2000 };
            InteriorSyncResult resized = InteriorSync.ApplyFurniture(builtin, new[] { Attr(FurnitureAttributeTags.Width, "1800") });
            Assert.True(resized.Resized);
            Assert.Equal(1800, builtin.Width, 6);

            var library = new Furniture { Source = FurnitureSource.File, Name = "Sofa", Width = 2000, Depth = 900 };
            Assert.False(InteriorSync.ApplyFurniture(library, new[] { Attr(FurnitureAttributeTags.Width, "2200") }).Ok);
            Assert.True(InteriorSync.ApplyFurniture(library, new[] { Attr(FurnitureAttributeTags.Name, "Sofa góc") }).Changed);
        }

        [Fact]
        public void Pose_Apply_Mirror_Gives_Negative_Y_Scale()
        {
            // Lật qua trục X: block tại (1000, 0) góc 0 → (1000, 0), trục Y cục bộ ngược → tỷ lệ Y âm.
            Func<Vector2, Vector2> map = BimPose.Map(Pose(0, 0), Pose(0, 0, 0, 1, -1));

            (Vector2 position, double rotation, double scaleY) = BimPose.Apply(map, new Vector2(1000, 500), 0, 1, 1);

            Assert.Equal(1000, position.X, 6);
            Assert.Equal(-500, position.Y, 6);
            Assert.Equal(0, rotation, 6);
            Assert.Equal(-1, scaleY, 6);
        }

        [Fact]
        public void Pose_Apply_Rotation()
        {
            Func<Vector2, Vector2> map = BimPose.Map(Pose(0, 0), Pose(0, 0, Math.PI / 2));

            (Vector2 position, double rotation, double scaleY) = BimPose.Apply(map, new Vector2(1000, 0), 0, 1, 1);

            Assert.Equal(0, position.X, 6);
            Assert.Equal(1000, position.Y, 6);
            Assert.Equal(Math.PI / 2, rotation, 6);
            Assert.Equal(1, scaleY, 6);
        }

        [Fact]
        public void Dynamic_Library_Furniture_Takes_Size_From_Block_Builtin_Does_Not()
        {
            var library = new Furniture { Source = FurnitureSource.File, Key = "giuong.dwg", Width = 1600, Depth = 2000 };
            var builtin = new Furniture { Source = FurnitureSource.Builtin, Key = "bed2", Width = 1600, Depth = 2000 };

            Assert.True(InteriorSync.ResizeFromBlock(library, 1800.3, 2000.2));
            Assert.Equal(1800, library.Width, 6);
            Assert.Equal(2000, library.Depth, 6);
            Assert.False(InteriorSync.ResizeFromBlock(library, 1800.2, 2000));
            Assert.False(InteriorSync.ResizeFromBlock(builtin, 1800, 2000));
            Assert.False(InteriorSync.ResizeFromBlock(library, 0, 2000));
            Assert.Equal(1600, builtin.Width, 6);
        }
    }
}
