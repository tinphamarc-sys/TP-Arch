using System.Linq;
using TPArch.Core.Components;
using Xunit;

namespace TPArch.Core.Tests.Components
{
    /// <summary>Cột đã EXPLODE: sổ nét biên còn lại để tường, dầm vẫn chừa chỗ.</summary>
    public sealed class ColumnRemainTests
    {
        [Fact]
        public void Adds_New_Lines_And_Forgets_Erased_Ones()
        {
            var set = new ColumnRemainSet { Items = { new ColumnRemain { Handle = 10, LevelId = "T1" }, new ColumnRemain { Handle = 11, LevelId = "T1" } } };

            ColumnRemainSet next = set.With(new[] { new ColumnRemain { Handle = 12, LevelId = "T2" }, new ColumnRemain { Handle = 10, LevelId = "T1" }, new ColumnRemain() }, h => h != 11);

            Assert.Equal(new long[] { 10, 12 }, next.Items.Select(i => i.Handle));
            Assert.Equal("T2", next.Items[1].LevelId);
        }

        [Fact]
        public void Survives_Saving_And_Reading_Back()
        {
            var set = new ColumnRemainSet { Items = { new ColumnRemain { Handle = 0x2F1, LevelId = "T1" } } };

            ColumnRemainSet back = ColumnRemainStorage.Serializer.Unwrap(ColumnRemainStorage.Serializer.Wrap(set));

            Assert.Equal(0x2F1, Assert.Single(back.Items).Handle);
            Assert.Equal("T1", back.Items[0].LevelId);
        }
    }
}
