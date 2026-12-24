using System;
using System.Globalization;
using System.Linq;
using System.Threading;

namespace TPArch.Robot
{
    /// <summary>
    /// Chuột + phím ẢO: đầu dò gửi thẳng vào AutoCAD thử, con trỏ + bàn phím của người dùng không bị đụng → chạy được khi người dùng đang làm việc ở nửa trái màn hình.
    /// </summary>
    internal sealed class VirtualHands : Hands
    {
        private readonly Func<string, string> _ask;
        private (int X, int Y) _at;
        private IntPtr _users;

        public VirtualHands(int pid, Func<string, string> ask) : base(pid) => _ask = ask;

        protected override (int X, int Y) Cursor => _at;

        public override void Show(IntPtr window) => RightHalf(window);

        /// <summary>AutoCAD thử lỡ nhảy lên trước → trả lại cửa sổ người dùng đang dùng.</summary>
        public override string BeforeStep()
        {
            if (!InFront(out IntPtr front))
            {
                _users = front;
                return string.Empty;
            }

            // Kể cả khi người dùng không ở máy (nhường cho màn hình nền): AutoCAD đang ở trước thì bỏ qua cú bấm ảo.
            _ask("giveback " + _users.ToInt64().ToString(CultureInfo.InvariantCulture));
            return "AutoCAD thử vừa nhảy lên trước, đã trả lại cửa sổ người dùng";
        }

        public override void Focus(IntPtr window)
        {
        }

        /// <summary>AutoCAD thử đã thấy chuột ảo chưa.</summary>
        public bool Reaches => _ask("vseen") != "0";

        /// <summary>Chưa thấy → đánh thức trong chính tiến trình của nó.</summary>
        public void Wake() => _ask("vwake");

        public override void Move(int x, int y)
        {
            for (int i = 1; i <= 4; i++) // đi từng quãng như tay người: jig thấy hướng rê
            {
                _ask(FormattableString.Invariant($"vmove {_at.X + (x - _at.X) * i / 4},{_at.Y + (y - _at.Y) * i / 4}"));
                Thread.Sleep(15);
            }

            _at = (x, y);
            Thread.Sleep(80);
        }

        public override void Button(bool down)
        {
            _ask("vbutton " + (down ? "down" : "up"));
            Thread.Sleep(80);
        }

        public override void Press(string name)
        {
            ushort[] codes = name.ToUpperInvariant().Split('+').Select(Code).ToArray();
            foreach (ushort code in codes)
            {
                Key(code, true);
            }

            foreach (ushort code in Enumerable.Reverse(codes))
            {
                Key(code, false);
            }
        }

        public override void Hold(string name, bool down) => Key(Code(name.ToUpperInvariant()), down);

        public override void Type(string text)
        {
            _ask("vtype " + text);
            Thread.Sleep(100);
        }

        public override void Release()
        {
        }

        public override void ClickControl(string[] row) => _ask("uiclick " + row[11]);

        public override void HoverControl(string[] row) => _ask("uihover " + row[11]);

        public override void FillControl(string[] row, string text) => _ask("uifill " + row[11] + " " + text);

        private void Key(ushort code, bool down)
        {
            _ask("vkey " + code.ToString(CultureInfo.InvariantCulture) + (down ? " down" : " up"));
            Thread.Sleep(60);
        }
    }
}
