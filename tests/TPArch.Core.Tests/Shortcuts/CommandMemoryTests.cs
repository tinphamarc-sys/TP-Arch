using TPArch.Core.Shortcuts;
using Xunit;

namespace TPArch.Core.Tests.Shortcuts
{
    /// <summary>Thiết lập riêng của từng lệnh theo nhịp AutoCAD (CommandMemory, 28/10).</summary>
    public class CommandMemoryTests
    {
        [Fact]
        public void Defaults_Like_Autocad_Fillet_And_Chamfer_Zero()
        {
            var memory = new CommandMemory();

            Assert.Equal(0, memory.Get(CommandMemory.FilletRadius));
            Assert.Equal(0, memory.Get(CommandMemory.ChamferDistance));
            Assert.Equal(3, memory.GetCount(CommandMemory.ArrayColumns));
            Assert.True(memory.GetFlag(CommandMemory.CopyMultiple));
            Assert.Equal(0, memory.Get("unknown"));
        }

        [Fact]
        public void Set_Value_Is_Remembered_After_Round_Trip()
        {
            var memory = new CommandMemory();

            Assert.True(memory.Set(CommandMemory.FilletRadius, 450));
            Assert.False(memory.Set(CommandMemory.FilletRadius, 450));
            Assert.False(memory.Set(CommandMemory.FilletRadius, double.NaN));
            CommandMemory loaded = CommandMemory.Deserialize(memory.Serialize());

            Assert.Equal(450, loaded.Get(CommandMemory.FilletRadius));
            Assert.Equal(0, loaded.Get(CommandMemory.ChamferDistance)); // lệnh khác giữ thiết lập riêng
        }

        [Fact]
        public void Broken_Json_Falls_Back_To_Defaults()
        {
            Assert.Equal(0, CommandMemory.Deserialize("{not json").Get(CommandMemory.FilletRadius));
            Assert.Equal(1000, CommandMemory.Deserialize(null).Get(CommandMemory.OffsetDistance));
            Assert.Equal(1, new CommandMemory().GetCount("x", 1));
        }
    }
}
