using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Persistence;
using TPArch.Core.Project;
using Xunit;

namespace TPArch.Core.Tests.Project
{
    /// <summary>Mã cố định theo nội dung (spec deploy-precision.md mục 1, 16/12).</summary>
    public class DeployItemKeysTests
    {
        private static DeployLine Line(double x, double y = 0) =>
            new DeployLine(new Segment2(new Vector2(0, y), new Vector2(x, y)), DeployStroke.Thin, new DeploySource("wall", "w1"));

        [Fact]
        public void Key_Follows_Content_Not_Order()
        {
            // Lần vẽ 1: A, B. Lần vẽ 2: thêm C ở đầu → A, B giữ đúng mã cũ (khóa theo thứ tự cũ thì B nhận mã của A — gốc lỗi "dim 1230525").
            var first = new DeployItemKeys();
            string a1 = first.Next("D", "L", Line(100));
            string b1 = first.Next("D", "L", Line(200));
            var second = new DeployItemKeys();
            string c2 = second.Next("D", "L", Line(50));
            string a2 = second.Next("D", "L", Line(100));
            string b2 = second.Next("D", "L", Line(200));

            Assert.Equal(a1, a2);
            Assert.Equal(b1, b2);
            Assert.NotEqual(a1, c2);
            Assert.StartsWith("D/L/k", a1);
        }

        [Fact]
        public void Changed_Item_Gets_New_Key_And_Tiny_Noise_Does_Not()
        {
            string basic = new DeployItemKeys().Next("D", "L", Line(100));

            Assert.NotEqual(basic, new DeployItemKeys().Next("D", "L", Line(101)));
            Assert.Equal(basic, new DeployItemKeys().Next("D", "L", Line(100.0001)));
            Assert.NotEqual(basic, new DeployItemKeys().Next("C", "L", Line(100))); // hình khác
            Assert.NotEqual(basic, new DeployItemKeys().Next("D", "D", Line(100))); // loại khác
        }

        [Fact]
        public void Identical_Items_Are_Numbered()
        {
            var keys = new DeployItemKeys();
            string one = keys.Next("D", "D", Line(100));
            string two = keys.Next("D", "D", Line(100));
            string three = keys.Next("D", "D", Line(100));

            Assert.Equal(one + "-2", two);
            Assert.Equal(one + "-3", three);
            Assert.DoesNotContain('.', one);
        }

        [Theory]
        [InlineData("D/L/kabc123", true, false)]
        [InlineData("D/D/kabc123-2", true, false)]
        [InlineData("plan/S/kabc.1", true, false)]
        [InlineData("D/L/0", false, true)]
        [InlineData("D/DB/12", false, true)]
        [InlineData("plan/B", false, false)] // viền: khóa cố định
        [InlineData("plan/S/elev", false, false)]
        [InlineData("plan/N/n1/T", false, false)] // ghi chú
        [InlineData("plan/G/walls", false, false)]
        [InlineData("plan/F", false, false)]
        public void Recognises_Key_Kinds(string key, bool content, bool index)
        {
            Assert.Equal(content, DeployItemKeys.IsContentKey(key));
            Assert.Equal(index, DeployItemKeys.IsIndexKey(key));
            Assert.Equal(content || index, DeployItemKeys.IsDrawnKey(key));
        }

        [Fact]
        public void ItemKey_Strips_Group_Suffix_Only()
        {
            Assert.Equal("D/S/kab", DeployItemKeys.ItemKey("D/S/kab.1"));
            Assert.Equal("D/S/kab", DeployItemKeys.ItemKey("D/S/kab"));
            Assert.Equal("plan/N/n.1/T", DeployItemKeys.ItemKey("plan/N/n.1/T"));
        }

        [Fact]
        public void Book_Round_Trips_Content_Keys_Only()
        {
            var items = new Dictionary<long, string> { [0x1A2B] = "D/L/kab", [0x10] = "plan/B", [0xFF] = "D/D/kcd-2" };

            List<string> lines = DeployItemKeys.WriteBook(items);
            Dictionary<long, string> back = DeployItemKeys.ReadBook(lines.Concat(new[] { "rác", "=x", "zz=D/L/k1" }));

            Assert.Equal(2, back.Count);
            Assert.Equal("D/L/kab", back[0x1A2B]);
            Assert.Equal("D/D/kcd-2", back[0xFF]);
        }

        [Fact]
        public void Removed_Keys_Forget_Items_No_Longer_Drawn()
        {
            var drawn = new HashSet<string> { "D", "plan" };
            var requested = new HashSet<string> { "D/L/ka" };

            List<string> kept = DeployItemKeys.KeepRemoved(new[] { "D/L/ka", "D/L/kb", "C/L/kc", "D/L/ka" }, drawn, requested);

            Assert.Equal(new[] { "C/L/kc", "D/L/ka" }, kept); // kb: nguồn đổi → quên; C: hình không vẽ lần này → giữ
        }

        [Fact]
        public void Deploy_Keeps_Books_Through_Serialization_And_Old_Data_Loads()
        {
            var deploy = new RoomDeploy { ItemKeys = new List<string> { "1A=D/L/ka" }, RemovedKeys = new List<string> { "D/L/kb" } };

            RoomDeploy back = RoomDeployStorage.Serializer.Unwrap(RoomDeployStorage.Serializer.Wrap(deploy));
            RoomDeploy old = RoomDeployStorage.Serializer.Unwrap(RoomDeployStorage.Serializer.Wrap(new RoomDeploy()));

            Assert.Equal(new[] { "1A=D/L/ka" }, back.ItemKeys);
            Assert.Equal(new[] { "D/L/kb" }, back.RemovedKeys);
            Assert.Empty(old.ItemKeys);
            Assert.Empty(old.RemovedKeys);
            Assert.Equal(new[] { "D/L/kb" }, deploy.Clone().RemovedKeys);
        }
    }
}
