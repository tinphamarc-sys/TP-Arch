using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;

namespace TPArch.Robot
{
    /// <summary>
    /// Bước <c>tudo</c>: rà "tự do" (AGENTS mục 37). Chạy lần lượt các lệnh sửa của AutoCAD trên từng món, chụp bản vẽ ngay sau lệnh và sau khi tool chạy xong: nét người dùng vừa tạo / sửa phải còn
    /// nguyên, nét vừa bỏ không được hiện lại; Ctrl+Z một lần phải về đúng như trước.
    /// </summary>
    internal static partial class Program
    {
        /// <summary>Tên trong kết quả, lệnh gửi AutoCAD (vat = món đang thử; b = khung bao của nó).</summary>
        private static readonly (string Name, Func<double[], string> Command)[] Ways =
        {
            ("MOVE", b => "_.MOVE !vat  0,0 " + _far),
            ("MOVE-NHO", b => "_.MOVE !vat  0,0 37,23"),
            ("COPY", b => "_.COPY !vat  0,0 " + _far + " "),
            ("ROTATE", b => $"_.ROTATE !vat  {P((b[0] + b[2]) / 2, (b[1] + b[3]) / 2)} 30"),
            ("MIRROR", b => $"_.MIRROR !vat  {P(b[2] + 500, b[1])} {P(b[2] + 500, b[1] + 1000)} _Y"),
            ("SCALE", b => $"_.SCALE !vat  {P(b[0], b[1])} 1.5"),
            ("STRETCH", b => $"_.STRETCH _C {P((b[0] + b[2]) / 2, b[1] - 5)} {P(b[2] + 5, b[3] + 5)}  0,0 300,0"),
            ("MAU", b => "_.CHPROP !vat  _C 1 "),
            ("LAYER", b => "_.CHPROP !vat  _LA THU_TU_DO"),
            ("ERASE", b => "_.ERASE !vat "),
            ("EXPLODE", b => "_.EXPLODE !vat "),
        };

        private const string Near = "1370,730";

        /// <summary>MOVE / COPY đi bao xa (<c>x,y</c>): thứ to như cả bức tường thì dời xa hẳn, không thì bản chép đè lên bản gốc.</summary>
        private static string _far = Near;

        /// <summary>Lệnh giữ nguyên mọi nét đang thấy (đổi màu, layer, tách khối): sau đó tool làm mất nét nào cũng là sai, kể cả nét lệnh không đụng tới.</summary>
        private static readonly string[] OnlyLooks = { "MAU", "LAYER", "EXPLODE" };

        /// <summary>
        /// tudo "nhãn" tung | het | !bien [trừ lệnh nào, cách nhau dấu phẩy] [lệnh vẽ lại] [dời bao xa x,y]: tung = mỗi loại đối tượng trên bản vẽ một món, het = cả bản vẽ, !bien = biến LISP
        /// giữ bộ chọn. Có lệnh vẽ lại (<c>TPA_THU_VE_LUOI</c>…) → sau mỗi lệnh sửa còn bắt tool vẽ lại một lần: hình phải y nguyên.
        /// </summary>
        private static void Free(string label, string which, string except, string redraw, string far)
        {
            _far = far.Length > 0 ? far : Near;
            var skip = new HashSet<string>(except.Split(',', StringSplitOptions.RemoveEmptyEntries), StringComparer.OrdinalIgnoreCase);
            Send("(if (not (tblsearch \"LAYER\" \"THU_TU_DO\")) (progn (command \"_.-LAYER\" \"_N\" \"THU_TU_DO\" \"\") (princ)))");
            List<string[]> kinds = Ask("fkinds").Split('\n').Select(l => l.TrimEnd('\r').Split('¦')).Where(p => p.Length == 3).ToList();
            if (kinds.Count == 0)
            {
                Fail(label + ": bản vẽ chưa có gì để thử");
                return;
            }

            if (which == "tung")
            {
                foreach (string[] kind in kinds)
                {
                    FreeOne($"{label} · {kind[1]}", $"(setq vat (ssadd (handent \"{kind[0]}\")))", Box(kind[2]), skip, redraw);
                }
            }
            else
            {
                double[][] boxes = kinds.Select(k => Box(k[2])).ToArray();
                double[] all = Ask("fbox").Split(',').Select(Number).ToArray();
                FreeOne(label, which == "het" ? "(setq vat (ssget \"_X\" (list (cons 410 (getvar \"CTAB\")) (cons -4 \"<NOT\") (cons 60 1) (cons -4 \"NOT>\"))))" : $"(setq vat {which.TrimStart('!')})", all.Length == 4 ? all : boxes[0], skip, redraw);
            }
        }

        private static void FreeOne(string label, string pick, double[] box, HashSet<string> skip, string redraw)
        {
            var kept = new List<string>();
            var idle = new List<string>();
            foreach ((string name, Func<double[], string> command) in Ways)
            {
                if (skip.Contains(name))
                {
                    continue;
                }

                Send("_.UNDO _M");
                Send(pick);
                Ask("fshot TRUOC");
                Ask("farm SAU");
                try
                {
                    Send(command(box));
                    Until(() => Ask("ftaken SAU") == "1", 20, name + " chưa xong", 60);
                }
                catch (TimeoutException ex)
                {
                    Fail($"{label}: {ex.Message}");
                    Ask("send \u001b\u001b");
                    Settle();
                    Send("_.UNDO _B");
                    Settle();
                    continue;
                }

                Settle();
                Ask("fshot CUOI");
                string[] said = Ask("fjudge TRUOC SAU CUOI").Split('\n').Select(l => l.TrimEnd('\r')).ToArray();
                int[] count = said[0].Split(';').Select(n => int.Parse(n, CultureInfo.InvariantCulture)).ToArray();
                if (count[0] + count[1] == 0)
                {
                    idle.Add(name); // lệnh không đổi được gì (vd. EXPLODE một nét)
                }
                else if (count[2] + count[3] > 0)
                {
                    Fail($"{label} · {name}: tool không giữ như người dùng làm — {said[1]}; {said[2]}; {said[3]}; {said[4]}");
                }
                else if (count[5] > count[4] && Array.IndexOf(OnlyLooks, name) >= 0)
                {
                    Fail($"{label} · {name}: lệnh này không xóa gì mà tool lại bỏ bớt nét — {said[3]}; {said[4]}");
                }
                else
                {
                    kept.Add(name);
                    if (count[4] + count[5] > 0)
                    {
                        Say($"  - {label} · {name}: giữ; {said[3]}; {said[4]}");
                    }
                }

                if (redraw.Length > 0 && count[0] + count[1] > 0)
                {
                    Send(redraw);
                    Settle();
                    Ask("fshot VELAI");
                    if (Ask("fdiff CUOI VELAI") is { Length: > 0 } changed)
                    {
                        Fail($"{label} · {name}: lần sau tool vẽ lại thì khác đi — {changed}");
                    }

                    Send("_.U");
                    Settle();
                }

                if (name == "ERASE")
                {
                    Send("_.OOPS");
                    Settle();
                    Same(label + " · OOPS", "đưa lại chưa đủ", kept, "OOPS");
                    Send("_.UNDO _B");
                    Settle();
                    Send("_.UNDO _M");
                    Send(pick);
                    Send(command(box));
                    Settle();
                    Send("_.U");
                    Settle();
                    Same(label + " · ERASE", "Ctrl+Z một lần chưa về như trước", null, string.Empty);
                    Send("_.UNDO _B");
                    Settle();
                }
                else if (count[0] + count[1] > 0)
                {
                    Send("_.U");
                    Settle();
                    if (!Same(label + " · " + name, "Ctrl+Z một lần chưa về như trước", null, string.Empty))
                    {
                        Send("_.UNDO _B");
                        Settle();
                    }
                }

                Ask("fshot LUI");
                if (Ask("fdiff TRUOC LUI") is { Length: > 0 } left)
                {
                    Fail($"{label} · {name}: UNDO về mốc vẫn khác lúc đầu — {left}");
                }
            }

            _passed += kept.Count;
            Say($"- ĐẠT {kept.Count}: {label}: {string.Join(", ", kept)}" + (idle.Count > 0 ? $" (lệnh không đổi gì: {string.Join(", ", idle)})" : string.Empty));
        }

        /// <summary>Bản vẽ bây giờ có giống lúc trước lệnh không; giống → ghi <paramref name="good"/> vào <paramref name="kept"/>.</summary>
        private static bool Same(string label, string otherwise, List<string>? kept, string good)
        {
            Ask("fshot LUI");
            string left = Ask("fdiff TRUOC LUI");
            if (left.Length > 0)
            {
                Fail($"{label}: {otherwise} — {left}");
                return false;
            }

            kept?.Add(good);
            return true;
        }

        /// <summary>Gửi một dòng lệnh, chờ AutoCAD bắt đầu chạy rồi chờ hết lệnh; lệnh còn hỏi thêm (vd. CHPROP hỏi mục kế tiếp) thì Enter.</summary>
        private static void Send(string text)
        {
            string before = Ask("send " + text);
            for (int i = 0; i < 50 && Ask("started") == before; i++)
            {
                Thread.Sleep(40);
            }

            for (int enter = 0; ; enter++)
            {
                try
                {
                    Until(() => Ask("var CMDACTIVE") == "0", enter < 3 ? 1 : 15, "lệnh chưa xong: " + text, 60);
                    return;
                }
                catch (TimeoutException) when (enter < 3)
                {
                    Ask("send ");
                }
            }
        }

        /// <summary>Chờ tool chạy hết các lệnh theo sau: không lệnh nào mở, bản vẽ đứng yên ba lần hỏi liền.</summary>
        private static void Settle()
        {
            int still = 0;
            Thread.Sleep(200);
            Ask("fshot YEN0");
            Until(() =>
            {
                string started = Ask("started") + " " + Ask("var CMDACTIVE");
                Ask("fshot YEN1");
                bool same = started == _calm && started.EndsWith(" 0", StringComparison.Ordinal) && Ask("fdiff YEN0 YEN1").Length == 0;
                Ask("fshot YEN0");
                _calm = started;
                still = same ? still + 1 : 0;
                return still >= 3;
            }, 30, "tool chưa chạy xong", 100);
        }

        private static string _calm = string.Empty;

        private static double[] Box(string text) => text.Split(',').Select(Number).ToArray();

        private static string P(double x, double y) => Math.Round(x, 1).ToString(CultureInfo.InvariantCulture) + "," + Math.Round(y, 1).ToString(CultureInfo.InvariantCulture);
    }
}
