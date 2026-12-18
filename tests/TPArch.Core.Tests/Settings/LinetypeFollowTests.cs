using TPArch.Core.Settings;
using Xunit;

namespace TPArch.Core.Tests.Settings
{
    public class LinetypeFollowTests
    {
        [Fact]
        public void Next_FactorLayer_Sets_Celtscale_And_Remembers_User_Value()
        {
            FollowStep step = LinetypeFollow.Next(current: 1, applied: null, userValue: 1, factor: 5);

            Assert.Equal(5, step.Set);
            Assert.Equal(5, step.Applied);
            Assert.Equal(1, step.UserValue);
        }

        [Fact]
        public void Next_Back_To_Plain_Layer_Restores_User_Value()
        {
            FollowStep first = LinetypeFollow.Next(current: 2, applied: null, userValue: 1, factor: 5);
            FollowStep back = LinetypeFollow.Next(current: 5, first.Applied, first.UserValue, factor: 1);

            Assert.Equal(2, back.Set);
            Assert.Null(back.Applied);
            Assert.Equal(2, back.UserValue);
        }

        [Fact]
        public void Next_Plain_Layer_Never_Touched_Leaves_Celtscale()
        {
            FollowStep step = LinetypeFollow.Next(current: 3, applied: null, userValue: 1, factor: 1);

            Assert.Null(step.Set);
            Assert.Null(step.Applied);
        }

        [Fact]
        public void Next_User_Changed_Celtscale_Becomes_User_Value()
        {
            // tool đặt 5, người dùng tự gõ CELTSCALE 2 → sang layer hệ số 0,5: đặt 0,5, nhớ 2 là số của người dùng
            FollowStep step = LinetypeFollow.Next(current: 2, applied: 5, userValue: 1, factor: 0.5);

            Assert.Equal(0.5, step.Set);
            Assert.Equal(2, step.UserValue);
        }

        [Fact]
        public void Next_Between_Factor_Layers_Uses_Tile_Factor()
        {
            FollowStep step = LinetypeFollow.Next(current: 5, applied: 5, userValue: 1, factor: 0.5);

            Assert.Equal(0.5, step.Set);
            Assert.Equal(0.5, step.Applied);
            Assert.Equal(1, step.UserValue);
        }

        [Fact]
        public void Next_Same_Factor_Does_Not_Set_Again()
        {
            FollowStep step = LinetypeFollow.Next(current: 5, applied: 5, userValue: 1, factor: 5);

            Assert.Null(step.Set);
            Assert.Equal(5, step.Applied);
        }

        [Fact]
        public void Assigned_User_Line_Takes_Tile_Factor()
        {
            // ảnh người dùng 18/12: nét đã nằm trên A_Hidden Line (ô ×5) nhưng độ giãn 1 → bấm ô → 5
            Assert.Equal(5, LinetypeFollow.Assigned(1, toolLine: false, sourceTile: 5, targetTile: 5, sourceDrawing: 1, targetDrawing: 1));
            Assert.Equal(1, LinetypeFollow.Assigned(5, toolLine: false, sourceTile: 5, targetTile: 1, sourceDrawing: 1, targetDrawing: 1));
        }

        [Fact]
        public void Assigned_User_Line_Between_Plain_Layers_Keeps_Own_Scale()
        {
            Assert.Null(LinetypeFollow.Assigned(2, toolLine: false, sourceTile: 1, targetTile: 1, sourceDrawing: 1, targetDrawing: 1));
        }

        [Fact]
        public void Assigned_Tool_Line_Keeps_Own_Part()
        {
            // nét lưới tool: 50 (tự tính) × 1 → layer bản vẽ hệ số 0,5 → 25
            Assert.Equal(25, LinetypeFollow.Assigned(50, toolLine: true, sourceTile: 1, targetTile: 0.5, sourceDrawing: 1, targetDrawing: 0.5));
            Assert.Null(LinetypeFollow.Assigned(50, toolLine: true, sourceTile: 1, targetTile: 5, sourceDrawing: 1, targetDrawing: 1));
        }
    }
}
