using System.Runtime.Serialization;
using TPArch.Core.Persistence;
using Xunit;

namespace TPArch.Core.Tests.Persistence
{
    /// <summary>Thiết lập người dùng lưu trên máy (UserState, nguyên tắc giao diện 22 — 02/11).</summary>
    public class UserStateTests
    {
        [DataContract]
        private sealed class Sample
        {
            [DataMember(Name = "name")]
            public string Name { get; set; } = string.Empty;

            [DataMember(Name = "width")]
            public double Width { get; set; }
        }

        [Fact]
        public void Missing_Keys_Return_Fallback()
        {
            var state = new UserState();

            Assert.Equal("left", state.GetString("walls.draw.justification", "left"));
            Assert.Equal(10, state.GetNumber("walls.snapStep", 10));
            Assert.True(state.GetFlag("walls.autoJoin", true));
            Assert.Null(state.GetObject<Sample>("x"));
        }

        [Fact]
        public void Values_Round_Trip_Through_Json()
        {
            var state = new UserState();
            state.SetString("walls.draw.justification", "center");
            state.SetNumber("walls.draw.axisOffset", -12.5);
            state.SetFlag("walls.autoJoin", false);
            state.SetObject("interior.furniture", new Sample { Name = "Giường", Width = 1600 });

            UserState loaded = UserState.Deserialize(state.Serialize());

            Assert.Equal("center", loaded.GetString("walls.draw.justification"));
            Assert.Equal(-12.5, loaded.GetNumber("walls.draw.axisOffset", 0), 6);
            Assert.False(loaded.GetFlag("walls.autoJoin", true));
            Sample? sample = loaded.GetObject<Sample>("interior.furniture");
            Assert.NotNull(sample);
            Assert.Equal("Giường", sample!.Name);
            Assert.Equal(1600, sample.Width, 6);
        }

        [Fact]
        public void Set_Reports_Change_Only_When_Value_Differs()
        {
            var state = new UserState();

            Assert.True(state.SetNumber("a", 1));
            Assert.False(state.SetNumber("a", 1));
            Assert.False(state.SetNumber("a", double.NaN));
            Assert.True(state.SetFlag("b", true));
            Assert.False(state.SetFlag("b", true));
        }

        [Fact]
        public void Unknown_Keys_From_Other_Versions_Are_Kept()
        {
            UserState loaded = UserState.Deserialize("{\"values\":{\"future.feature\":\"x\",\"walls.snapStep\":\"5\"}}");

            loaded.SetNumber("walls.snapStep", 15);
            UserState again = UserState.Deserialize(loaded.Serialize());

            Assert.Equal("x", again.GetString("future.feature"));
            Assert.Equal(15, again.GetNumber("walls.snapStep", 0), 6);
        }

        [Fact]
        public void Broken_Json_Gives_Empty_State()
        {
            Assert.Empty(UserState.Deserialize("{not json").Keys);
            Assert.Empty(UserState.Deserialize(null).Keys);
        }

        [Fact]
        public void Bad_Number_Text_Uses_Fallback()
        {
            UserState loaded = UserState.Deserialize("{\"values\":{\"n\":\"abc\"}}");

            Assert.Equal(7, loaded.GetNumber("n", 7));
        }

        [Fact]
        public void Merge_Copies_Other_Keys_Over()
        {
            var disk = new UserState();
            disk.SetString("a", "disk");
            disk.SetString("b", "disk");
            var mine = new UserState();
            mine.SetString("b", "mine");

            disk.MergeFrom(mine);

            Assert.Equal("disk", disk.GetString("a"));
            Assert.Equal("mine", disk.GetString("b"));
        }

        [Fact]
        public void Remove_Prefix_Clears_Only_Matching_Keys()
        {
            var state = new UserState();
            state.SetFlag("hints.walls.tab.dismissed", true);
            state.SetFlag("hints.doors.keys.dismissed", true);
            state.SetString("walls.draw.justification", "center");

            Assert.Equal(2, state.RemovePrefix("hints."));
            Assert.False(state.Contains("hints.walls.tab.dismissed"));
            Assert.True(state.Contains("walls.draw.justification"));
            Assert.Equal(0, state.RemovePrefix(""));
        }
    }
}
