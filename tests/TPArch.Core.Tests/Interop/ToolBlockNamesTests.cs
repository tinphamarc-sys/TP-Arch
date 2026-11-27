using System.Collections.Generic;
using TPArch.Core.Interop;
using TPArch.Core.Project;
using Xunit;

namespace TPArch.Core.Tests.Interop
{
    public class ToolBlockNamesTests
    {
        public ToolBlockNamesTests()
        {
            ToolBlockNames.Remember(new[] { "KIMTON", "DA", "NHA-SAN" });
        }

        [Fact]
        public void Apply_Replaces_Tpa_With_Project_Code()
        {
            Assert.Equal("KIMTON_TRUC_3_0D6DEECC", ToolBlockNames.Apply("TPA_TRUC_3_0D6DEECC", "KIMTON"));
            Assert.Equal("DA-MBT1-TRUC", ToolBlockNames.Apply("DA-MBT1-TRUC", "KIMTON")); // không phải tên gốc TPA_ → giữ
            Assert.Equal("TPA_TRUC_1", ToolBlockNames.Apply("TPA_TRUC_1", ""));
        }

        [Fact]
        public void Canonical_Reads_Back_Known_Codes()
        {
            Assert.Equal("TPA_BONG_TRUC_32A737D8", ToolBlockNames.Canonical("KIMTON_BONG_TRUC_32A737D8"));
            Assert.Equal("TPA_TK_TAG_3120", ToolBlockNames.Canonical("DA_TK_TAG_3120"));
            Assert.Equal("TPA_TRUC_1_AB", ToolBlockNames.Canonical("kimton_TRUC_1_AB"));
            Assert.Equal("TPA_TRUC_1_AB", ToolBlockNames.Canonical("TPA_TRUC_1_AB"));
        }

        [Fact]
        public void User_Blocks_Are_Never_Mistaken_For_Tool_Blocks()
        {
            foreach (string name in new[] { "CAY_TRUC_DAO", "GACH_SAN_01", "GHE_SAN_VUON", "BT_DAM_200x400", "HN_TK_01", "Cua_Di_900", "KIMTON_GHE_1" })
            {
                Assert.Equal(name, ToolBlockNames.Canonical(name));
                Assert.False(ToolBlockNames.IsTool(name));
                Assert.Null(ToolBlockNames.Renamed(name, "KIMTON"));
            }
        }

        [Fact]
        public void Code_With_Underscore_Becomes_Dash_And_Round_Trips()
        {
            string code = ToolBlockNames.CodeOf(new ProjectInfo { Code = "Nha_San" });
            Assert.Equal("NHA-SAN", code);

            string real = ToolBlockNames.Apply("TPA_TRUC_3", code);
            Assert.Equal("NHA-SAN_TRUC_3", real);
            Assert.Equal("TPA_TRUC_3", ToolBlockNames.Canonical(real));
            Assert.Null(ToolBlockNames.Renamed(real, code)); // ⟳ lần nữa không đổi tiếp
        }

        [Fact]
        public void HasPrefix_Distinguishes_Kinds()
        {
            Assert.True(ToolBlockNames.HasPrefix("KIMTON_TRUC_3_AA", "TPA_TRUC_"));
            Assert.False(ToolBlockNames.HasPrefix("KIMTON_BONG_TRUC_AA", "TPA_TRUC_"));
            Assert.True(ToolBlockNames.HasPrefix("KIMTON_TK_PHONG_1", "TPA_TK_"));
            Assert.False(ToolBlockNames.HasPrefix(null, "TPA_TRUC_"));
        }

        [Fact]
        public void Renamed_Moves_Legacy_And_Old_Code_To_Current_Code()
        {
            Assert.Equal("KIMTON_CUA_D1_12345678", ToolBlockNames.Renamed("TPA_CUA_D1_12345678", "KIMTON"));
            Assert.Equal("KIMTON_KHUNG_A3N", ToolBlockNames.Renamed("DA_KHUNG_A3N", "KIMTON"));
            Assert.Null(ToolBlockNames.Renamed("KIMTON_KHUNG_A3N", "KIMTON"));
            Assert.True(ToolBlockNames.Same("DA_KHUNG_A3N", "kimton_khung_a3n"));
            Assert.False(ToolBlockNames.Same("Ghe_1", "GHE_1")); // block thường: so nguyên chữ
        }

        [Fact]
        public void Known_Codes_Include_Past_Codes()
        {
            var info = new ProjectInfo { Code = "Kim Tôn", PastCodes = new List<string> { "OLD_1", "KIMTON" } };
            Assert.Equal(new[] { "KIMTON", "OLD-1" }, ToolBlockNames.KnownCodes(info));
            Assert.Equal(GroupBlockNames.FallbackCode, ToolBlockNames.CodeOf(null));
        }

        [Fact]
        public void Block_Rename_Is_Not_A_Partner_Change()
        {
            var before = new BimFingerprint { Block = "TPA_TRUC_3_AA" };
            var after = new BimFingerprint { Block = "KIMTON_TRUC_3_AA" };
            Assert.DoesNotContain(ChangeScanner.Diff(before, after), f => f.Field == ChangeFields.Block);

            after.Block = "KIMTON_TRUC_4_AA";
            Assert.Contains(ChangeScanner.Diff(before, after), f => f.Field == ChangeFields.Block);
        }
    }
}
