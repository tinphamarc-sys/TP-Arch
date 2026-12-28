using TPArch.Core.Shortcuts;
using Xunit;

namespace TPArch.Core.Tests.Shortcuts
{
    /// <summary>Số người dùng gõ thì giữ đúng, điểm rê mới được nắn (TypedPoint, 28/12).</summary>
    public class TypedPointTests
    {
        private static TypedPoint Typed(string text, int tick)
        {
            var point = new TypedPoint();
            foreach (char _ in text)
            {
                point.Add();
            }

            point.Enter(tick);
            return point;
        }

        [Fact]
        public void Number_Then_Enter_Is_Typed()
        {
            TypedPoint point = Typed("4000,1500", 1000);

            Assert.True(point.IsTyped);
            Assert.False(point.IsTyping);
        }

        [Fact]
        public void Enter_Alone_Is_Not_Typed()
        {
            var point = new TypedPoint();
            point.Enter(1000);

            Assert.False(point.IsTyped);
        }

        [Fact]
        public void Erased_Number_Is_Not_Typed()
        {
            var point = new TypedPoint();
            point.Add();
            point.Add();
            point.Remove();
            Assert.True(point.IsTyping);
            point.Remove();
            point.Remove();
            Assert.False(point.IsTyping);
            point.Enter(1000);

            Assert.False(point.IsTyped);
        }

        [Theory]
        [InlineData(0, true)]
        [InlineData(60, true)]
        [InlineData(TypedPoint.Hold, true)]
        [InlineData(TypedPoint.Hold + 1, false)]
        [InlineData(5000, false)]
        public void Hand_Touching_The_Mouse_Right_After_Enter_Keeps_The_Number(int later, bool typed)
        {
            TypedPoint point = Typed("4000,1500", 1000);
            point.Move(1000 + later);

            Assert.Equal(typed, point.IsTyped);
        }

        [Fact]
        public void Clock_Wrap_Around_Is_Fine()
        {
            TypedPoint point = Typed("90", int.MaxValue - 10);
            point.Move(unchecked(int.MaxValue + 50));
            Assert.True(point.IsTyped);
            point.Move(unchecked(int.MaxValue + 5000));

            Assert.False(point.IsTyped);
        }

        [Fact]
        public void Click_Or_Escape_Starts_Over()
        {
            TypedPoint point = Typed("4000,1500", 1000);
            point.Clear();
            Assert.False(point.IsTyped);
            point.Add();
            point.Clear();

            Assert.False(point.IsTyping);
        }

        [Fact]
        public void Moving_While_Typing_Does_Not_Lose_The_Characters()
        {
            var point = new TypedPoint();
            point.Add();
            point.Move(9000);
            point.Enter(9010);

            Assert.True(point.IsTyped);
        }
    }
}
