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
        public void Apply_No_Ceiling_Clears_Layers_And_Gypsum_Restores_One_Layer()
        {
            Room room = RoomWithLayers();
            Assert.Equal(DeployParts.CeilingGypsum, DeployParts.CeilingType(room));

            Assert.True(DeployParts.Apply(room, new DeployPartPatch { CeilingType = DeployParts.CeilingNone }));
            Assert.Empty(room.CeilingLayers);
            Assert.Equal(0, room.CeilingThickness, 6);
            Assert.Equal(DeployParts.CeilingNone, DeployParts.CeilingType(room));

            Assert.True(DeployParts.Apply(room, new DeployPartPatch { CeilingType = DeployParts.CeilingGypsum, CeilingThickness = 12 }));
            ConstructionLayer layer = Assert.Single(room.CeilingLayers);
            Assert.Equal(ConstructionMaterials.Gypsum, layer.MaterialId);
            Assert.Equal(12, layer.Thickness, 6);
            Assert.Equal(12, room.CeilingThickness, 6); // dày trần = tổng lớp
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
