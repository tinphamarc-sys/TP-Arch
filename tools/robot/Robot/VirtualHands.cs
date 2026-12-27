using System;
using System.Globalization;
using System.Linq;
using System.Threading;

namespace TPArch.Robot
{
    /// <summary>
    /// Chuột + phím ẢO: đầu dò gửi thẳng vào AutoCAD thử, con trỏ + bàn phím của người dùng không bị đụng → chạy được khi người dùng đang làm việc ở phần còn lại của màn hình.
    /// </summary>
    internal sealed class VirtualHands : Hands
    {
        private readonly Func<string, string> _ask;
        private readonly string _place;
        private (int X, int Y) _at;
        private IntPtr _users;

        /// <summary>Không ai chạm chuột, phím từ chừng này giây = người dùng không ngồi máy.</summary>
        private const double Away = 60;
        private string _late = string.Empty; // việc xảy ra giữa bước trước, ghi ở bước sau

        /// <param name="place">Chỗ đặt cửa sổ (<c>phai</c>, <c>duoi</c>, <c>x,y,rộng,cao</c>…); rỗng = nửa phải.</param>
        public VirtualHands(int pid, Func<string, string> ask, string place) : base(pid)
        {
            _ask = ask;
            _place = place;
        }

        protected override (int X, int Y) Cursor => _at;

        public override void Show(IntPtr window)
        {
            Put(window, _place);
            _ask("vsettle"); // bảng của tool cũng nằm trong chỗ đó
        }

        /// <summary>AutoCAD thử lỡ nhảy lên trước → trả lại cửa sổ người dùng đang dùng.</summary>
        public override string BeforeStep()
        {
            string late = _late;
            _late = string.Empty;
            return GiveBack(typing: true) ? "AutoCAD thử vừa nhảy lên trước, đã trả lại cửa sổ người dùng" : late;
        }

        /// <summary>Đúng = AutoCAD thử đang ở trước, vừa trả lại.</summary>
        /// <param name="typing">
        /// Ô gõ số của tool đang mở thì chờ gõ xong: lấy chỗ trước của nó là ô tự đóng, như người dùng vừa bấm ra ngoài. Chỉ khi không ai ngồi máy; có người thì vẫn trả ngay.
        /// </param>
        private bool GiveBack(bool typing = false)
        {
            if (!InFront(out IntPtr front))
            {
                _users = front;
                return false;
            }

            if (typing && IdleSeconds() > Away && _ask("vtyping") == "1")
            {
                return false;
            }

            // Kể cả khi người dùng không ở máy (nhường cho màn hình nền): AutoCAD đang ở trước thì bỏ qua cú bấm ảo.
            _ask("giveback " + _users.ToInt64().ToString(CultureInfo.InvariantCulture));
            Thread.Sleep(300);
            Wake(); // vừa bị đưa về sau thì nó cũng thôi nhận chuột ảo
            return true;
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
            if (GiveBack())
            {
                _late = "AutoCAD thử nhảy lên trước ngay trước khi rê chuột, đã trả lại cửa sổ người dùng";
            }

            bool still = _at == (x, y);
            string seen = _ask("vseen");
            Glide(x, y);
            for (int turn = 0; !still && turn < 5 && _ask("vseen") == seen; turn++)
            {
                // Chưa ai thấy con trỏ: lệnh còn đang mở (lần đầu trong phiên lâu hơn), hoặc AutoCAD đang bỏ qua chuột ảo. Bấm lúc này là mất cú bấm.
                Thread.Sleep(300);
                if (turn > 0)
                {
                    Wake();
                }

                Glide(x + 3, y);
                Glide(x, y);
            }
        }

        private void Glide(int x, int y)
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
            if (down && GiveBack()) // người dùng vừa bấm vào cửa sổ thử trong lúc nó đang rê: bấm ngay là mất cú bấm
            {
                (int x, int y) = _at;
                Glide(x + 3, y);
                Glide(x, y);
                _late = "AutoCAD thử nhảy lên trước ngay trước cú bấm, đã trả lại cửa sổ người dùng";
            }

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
