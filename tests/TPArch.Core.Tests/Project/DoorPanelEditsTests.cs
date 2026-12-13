using System.Collections.Generic;
using TPArch.Core.Project;
using TPArch.Core.Settings;
using TPArch.Core.Walls;
using Xunit;

namespace TPArch.Core.Tests.Project
{
    /// <summary>Mini panel cửa dùng chung (11/12): cửa tool vẽ trong file áp Loại / Rộng / Cao / Bậu / Đồng bộ | Riêng bằng luật của cửa xref.</summary>
    public class DoorPanelEditsTests
    {
        private static DoorType Type(string id = "t1", string code = "D1") =>
            new DoorType { Id = id, Code = code, Symbol = DoorSymbol.Door1, Width = 900, Height = 2200, SillHeight = 0 };

        private static WallOpening Door(string typeId = "t1", string name = "D1")
        {
            WallOpening opening = WallOpening.CreateNew();
            opening.TypeId = typeId;
            opening.Name = name;
            opening.Symbol = DoorSymbol.Door1;
            opening.Station = 1000;
            opening.Width = 900;
            opening.Height = 2200;
            opening.SillHeight = 0;
            return opening;
        }

        [Fact]
        public void Shared_Size_Edit_Goes_To_The_Type_And_Own_Edit_Only_To_The_Door()
        {
            var types = new List<DoorType> { Type() };
            WallOpening door = Door();
            XrefDoorEdit values = DoorPanelEdits.Changes(door, types[0], new PartnerOpeningPatch { Width = 1000, Height = 2400 }, types, null)!;
            Assert.Equal(1000, values.Width);
            Assert.Equal(2400, values.Height);
            Assert.Null(values.Sill); // không gõ bậu → giữ

            DoorPanelEdits.ApplyTo(types[0], values);
            Assert.Equal(1000, types[0].Width);
            Assert.Equal(2400, types[0].Height);

            WallOpening own = Door(string.Empty);
            DoorPanelEdits.ApplyTo(own, DoorPanelEdits.Changes(own, null, new PartnerOpeningPatch { Sill = 900 }, types, null)!);
            Assert.Equal(900, own.SillHeight);
            Assert.Equal(2200, own.Height);
            Assert.Null(DoorPanelEdits.Changes(own, null, new PartnerOpeningPatch { Sill = 900 }, types, null)); // cùng số = không đổi
        }

        [Fact]
        public void Kind_Change_Gives_Window_Symbol_And_Next_Window_Code()
        {
            var types = new List<DoorType> { Type() };
            XrefDoorEdit values = DoorPanelEdits.Changes(Door(), types[0], new PartnerOpeningPatch { Kind = PartnerOpeningType.Window }, types, null)!;
            Assert.NotNull(values.Symbol);
            Assert.NotEqual(DoorSymbol.Door1, values.Symbol);
            Assert.StartsWith("S", values.Code);
        }

        [Fact]
        public void Leave_Keeps_Values_And_Code_And_Rejoin_Finds_The_Type_By_Code()
        {
            var types = new List<DoorType> { Type(), Type("t2", "D2") };
            WallOpening door = Door(name: string.Empty);
            Assert.True(DoorPanelEdits.Leave(door, types));
            Assert.Equal(string.Empty, door.TypeId);
            Assert.Equal("D1", door.Name); // mã của kiểu thành mã cửa
            Assert.Equal(900, door.Width);
            Assert.False(DoorPanelEdits.Leave(door, types)); // đã riêng

            Assert.Equal("t1", DoorPanelEdits.Rejoin(door, types)!.Id);
            Assert.Null(DoorPanelEdits.Rejoin(Door(), types)); // đang theo kiểu
            Assert.Null(DoorPanelEdits.Rejoin(Door(string.Empty, "D9"), types)); // chưa có kiểu D9
        }
    }
}
