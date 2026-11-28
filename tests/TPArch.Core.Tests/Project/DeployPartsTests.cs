using System.Collections.Generic;
using TPArch.Core.Interior;
using TPArch.Core.Project;
using TPArch.Core.Settings;
using Xunit;

namespace TPArch.Core.Tests.Project
{
    public class DeployPartsTests
    {
        private static Room RoomWithLayers()
        {
            var room = new Room { Id = "r1", CeilingHeight = 2800, SlabThickness = 120 };
            Assert.True(RoomRules.FillConstruction(room, new ConstructionSettings()));
            RoomRules.SyncLayers(room);
            return room;
        }

        [Fact]
        public void Apply_Slab_And_Ceiling_Height_Changes_Room()
        {
            Room room = RoomWithLayers();

            Assert.True(DeployParts.Apply(room, new DeployPartPatch { Kind = DeployParts.Slab, SlabThickness = 150 }));
            Assert.True(DeployParts.Apply(room, new DeployPartPatch { Kind = DeployParts.Ceiling, CeilingHeight = 2700 }));

            Assert.Equal(150, room.SlabThickness, 6);
            Assert.Equal(2700, room.CeilingHeight, 6);
        }

        [Fact]
        public void Apply_Same_Or_Invalid_Value_Reports_No_Change()
        {
            Room room = RoomWithLayers();

            Assert.False(DeployParts.Apply(room, new DeployPartPatch { SlabThickness = 120 }));
            Assert.False(DeployParts.Apply(room, new DeployPartPatch { SlabThickness = -5, CeilingHeight = 0 }));
            Assert.False(DeployParts.Apply(room, new DeployPartPatch()));
        }

        [Fact]
        public void Apply_No_Ceiling_Keeps_Layers_And_Gypsum_Turns_Back_On()
        {
            Room room = RoomWithLayers();
            int layers = room.CeilingLayers.Count;
            Assert.Equal(DeployParts.CeilingGypsum, DeployParts.CeilingType(room));

            Assert.True(DeployParts.Apply(room, new DeployPartPatch { CeilingType = DeployParts.CeilingNone }));
            Assert.True(room.NoCeiling);
            Assert.Equal(layers, room.CeilingLayers.Count); // lớp giữ để bật lại
            Assert.Equal(DeployParts.CeilingNone, DeployParts.CeilingType(room));
            Assert.False(DeployParts.Apply(room, new DeployPartPatch { CeilingType = DeployParts.CeilingNone }));

            Assert.True(DeployParts.Apply(room, new DeployPartPatch { CeilingType = DeployParts.CeilingGypsum, CeilingThickness = 12 }));
            Assert.False(room.NoCeiling);
            Assert.Equal(12, room.CeilingLayers[0].Thickness, 6);
        }

        [Fact]
        public void Apply_Gypsum_On_Room_Without_Layers_Adds_Gypsum_Layer()
        {
            var room = new Room { Id = "r", CeilingHeight = 2800 };
            Assert.True(DeployParts.Apply(room, new DeployPartPatch { CeilingType = DeployParts.CeilingGypsum }));
            ConstructionLayer layer = Assert.Single(room.CeilingLayers);
            Assert.Equal(ConstructionMaterials.Gypsum, layer.MaterialId);
            Assert.Equal(9, room.CeilingThickness, 6); // dày trần = tổng lớp
        }

        [Fact]
        public void Floor_Layer_Edit_Above_Screed_Keeps_Structural_Level()
        {
            // Người dùng 28/11: gạch lát 10 → 20 thì vữa lót 40 → 30 (tổng 50 giữ, sàn kết cấu đứng yên); sửa vữa lót → tổng đổi (sàn kết cấu hạ).
            var room = new Room { Id = "r" };
            room.FloorLayers.Add(new ConstructionLayer("Gạch lát", ConstructionMaterials.Tile, 10));
            room.FloorLayers.Add(new ConstructionLayer("Vữa lót", ConstructionMaterials.Screed, 40));
            RoomRules.SyncLayers(room);

            Assert.True(DeployParts.Apply(room, new DeployPartPatch { FloorLayers = new List<(string Name, double Thickness)> { ("Gạch lát", 20), ("Vữa lót", 40) } }));
            Assert.Equal(20, room.FloorLayers[0].Thickness, 6);
            Assert.Equal(30, room.FloorLayers[1].Thickness, 6);
            Assert.Equal(50, room.FloorFinishThickness, 6);
            Assert.Equal(ConstructionMaterials.Tile, room.FloorLayers[0].MaterialId);

            Assert.True(DeployParts.Apply(room, new DeployPartPatch { FloorLayers = new List<(string Name, double Thickness)> { ("Gạch lát", 20), ("Vữa lót", 60) } }));
            Assert.Equal(80, room.FloorFinishThickness, 6); // sửa chính vữa lót → sàn kết cấu hạ 30

            // Thêm lớp TRÊN vữa lót (panel chèn trên lớp dưới cùng) → vữa lót bù.
            Assert.True(DeployParts.Apply(room, new DeployPartPatch { FloorLayers = new List<(string Name, double Thickness)> { ("Gạch lát", 20), ("Chống thấm", 5), ("Vữa lót", 60) } }));
            Assert.Equal(55, room.FloorLayers[2].Thickness, 6);
            Assert.Equal(80, room.FloorFinishThickness, 6);

            // Bù không đủ (vữa lót còn < 1) → giữ số người dùng, tổng đổi.
            Assert.True(DeployParts.Apply(room, new DeployPartPatch { FloorLayers = new List<(string Name, double Thickness)> { ("Gạch lát", 100), ("Chống thấm", 5), ("Vữa lót", 55) } }));
            Assert.Equal(55, room.FloorLayers[2].Thickness, 6);
            Assert.Equal(160, room.FloorFinishThickness, 6);
        }

        [Fact]
        public void Apply_Skirting_And_Cornice_Heights()
        {
            Room room = RoomWithLayers();
            Assert.True(DeployParts.Apply(room, new DeployPartPatch { SkirtingHeight = 100, CorniceHeight = 80 }));
            Assert.Equal(100, room.SkirtingHeight, 6);
            Assert.Equal(80, room.CorniceHeight, 6);
            Assert.True(DeployParts.Apply(room, new DeployPartPatch { SkirtingHeight = 0 }));
            Assert.Equal(0, room.SkirtingHeight, 6);
            Assert.False(DeployParts.Apply(room, new DeployPartPatch { SkirtingHeight = -1 }));
            Assert.True(DeployParts.IsPart(DeployParts.WallFinish));
        }

        [Fact]
        public void Apply_Floor_Layers_Keeps_Materials_And_Syncs_Thickness()
        {
            Room room = RoomWithLayers();
            string firstMaterial = room.FloorLayers[0].MaterialId;

            var patch = new DeployPartPatch
            {
                Kind = DeployParts.Floor,
                FloorLayers = new List<(string Name, double Thickness)> { ("Gạch lát", 12), ("Vữa lót", 38), ("", 20), ("Bỏ", 0) },
            };
            Assert.True(DeployParts.Apply(room, patch));

            Assert.Equal(3, room.FloorLayers.Count); // dày 0 bỏ
            Assert.Equal(firstMaterial, room.FloorLayers[0].MaterialId); // lớp cũ giữ vật liệu
            Assert.Equal(ConstructionMaterials.Screed, room.FloorLayers[2].MaterialId); // lớp mới = vữa
            Assert.Equal("Lớp 3", room.FloorLayers[2].Name);
            Assert.Equal(70, room.FloorFinishThickness, 6);

            Assert.False(DeployParts.Apply(room, new DeployPartPatch { FloorLayers = new List<(string Name, double Thickness)> { ("Gạch lát", 12), ("Vữa lót", 38), ("Lớp 3", 20) } }));
        }

        [Fact]
        public void Apply_Empty_Floor_Layers_Zeroes_Finish()
        {
            Room room = RoomWithLayers();

            Assert.True(DeployParts.Apply(room, new DeployPartPatch { FloorLayers = new List<(string Name, double Thickness)>() }));

            Assert.Empty(room.FloorLayers);
            Assert.Equal(0, room.FloorFinishThickness, 6);
        }

        [Fact]
        public void Part_Kinds_Are_Recognised_And_Titled()
        {
            Assert.True(DeployParts.IsPart(DeployParts.Ceiling));
            Assert.True(DeployParts.IsPart(DeployParts.Floor));
            Assert.True(DeployParts.IsPart(DeployParts.Slab));
            Assert.False(DeployParts.IsPart("room"));
            Assert.Equal("Trần", DeployParts.Title(DeployParts.Ceiling));
        }
    }
}
