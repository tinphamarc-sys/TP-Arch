using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace TPArch.Robot
{
    /// <summary>
    /// Chạy một kịch bản thử (.txt, xem tools/robot/README.md) trên AutoCAD thử đã mở sẵn. Mã thoát: 0 = đạt hết · 1 = có mục không đạt · 2 = kịch bản / AutoCAD lỗi · 3 = người dùng về máy (dừng, thử lại sau).
    /// </summary>
    internal static partial class Program
    {
        private static readonly StringBuilder Report = new StringBuilder();
        private static string _pipe = string.Empty;
        private static string _out = string.Empty;
        private static string _home = string.Empty;
        private static int _failed;
        private static int _passed;
        private static int _skipped;
        private static int _shots;
        private static readonly Dictionary<string, string> Kept = new Dictionary<string, string>();

        [STAThread]
        private static int Main(string[] args)
        {
            Console.OutputEncoding = Encoding.UTF8;
            if (args.Length > 0 && args[0] == "ranh") // chỉ hỏi: người dùng rời máy bao lâu rồi, màn hình có khóa không
            {
                Console.WriteLine($"{Hands.IdleSeconds():0};{(Hands.Locked() ? "khoa" : "mo")}");
                return 0;
            }

            string script = args[0];
            int pid = int.Parse(args[1], CultureInfo.InvariantCulture);
            (_pipe, _out, _home) = (args[2], args[3], args[4]);
            Directory.CreateDirectory(_out);
            Process acad = Process.GetProcessById(pid);
            Say($"# {Path.GetFileNameWithoutExtension(script)} — {DateTime.Now:dd/MM/yyyy HH:mm}\n");
            Hands.KeepAwake(true);
            int code;
            Hands? hands = null;
            try
            {
                WaitReady(acad);
                hands = args.Length > 5 && args[5] == "ao" ? new VirtualHands(pid, q => Ask(q), args.Length > 6 ? args[6] : string.Empty) : new Hands(pid);
                hands.BeforeStep();
                hands.Show(acad.MainWindowHandle);
                Quiet();
                hands.Focus(acad.MainWindowHandle);
                Enter(hands);
                for (int wake = 0; hands is VirtualHands away && !away.Reaches; wake++)
                {
                    if (wake == 3)
                    {
                        throw new InvalidOperationException("AutoCAD thử không nhận chuột ảo — chạy lại sau.");
                    }

                    away.Wake();
                    Enter(hands);
                }

                List<string> lines = Load(script, 0);
                for (int i = 0; i < lines.Count; i++)
                {
                    string line = lines[i].Trim();
                    if (line.Length == 0 || line[0] == '#')
                    {
                        if (line.StartsWith("##", StringComparison.Ordinal))
                        {
                            Say("\n" + line);
                        }

                        continue;
                    }

                    if (acad.HasExited)
                    {
                        throw new InvalidOperationException("AutoCAD thử đã văng / đóng");
                    }

                    try
                    {
                        if (hands.BeforeStep() is { Length: > 0 } note)
                        {
                            Say($"- ({note}, trước dòng {i + 1})");
                        }

                        Step(hands, line);
                    }
                    catch (NotSupportedException ex)
                    {
                        _skipped++;
                        Say($"- BỎ QUA dòng {i + 1} `{line}`: {ex.Message}");
                    }
                    catch (Exception ex) when (ex is not HandsOffException)
                    {
                        Fail($"dòng {i + 1} `{line}`: {ex.Message}");
                        Shot(hands, "loi-dong-" + (i + 1));
                    }
                }

                code = _failed > 0 ? 1 : 0;
            }
            catch (HandsOffException ex)
            {
                Say("\nDỪNG: " + ex.Message + " — kết quả chưa đủ, chạy lại sau.");
                code = 3;
            }
            catch (Exception ex)
            {
                Say("\nHỎNG: " + ex.Message);
                code = 2;
            }
            finally
            {
                hands?.Release();
                Leave(hands);
                Hands.KeepAwake(false);
                if (!acad.HasExited)
                {
                    Hands.Minimize(acad.MainWindowHandle);
                }
            }

            Say($"\nĐạt {_passed} · Không đạt {_failed}" + (_skipped > 0 ? $" · Bỏ qua {_skipped}" : string.Empty));
            File.WriteAllText(Path.Combine(_out, "ketqua.md"), Report.ToString(), new UTF8Encoding(false));
            return code;
        }

        /// <summary>Con trỏ vào bản vẽ trước lệnh đầu, như người dùng: AutoCAD bỏ qua chuột trong jig khi con trỏ chưa từng vào khung nhìn.</summary>
        private static void Enter(Hands hands)
        {
            string[] middle = Ask("var VIEWCTR").Trim('(', ')').Split(',');
            for (int turn = 0; turn < 3; turn++)
            {
                MoveTo(hands, FormattableString.Invariant($"{Number(middle[0]) + turn},{Number(middle[1]) + turn}"));
            }
        }

        /// <summary>Các bước của kịch bản; "kem ten" chép thẳng các bước của kịch bản ten.txt cùng thư mục vào chỗ đó (đoạn chuẩn bị, hàm đo dùng chung).</summary>
        private static List<string> Load(string script, int depth)
        {
            var lines = new List<string>();
            foreach (string line in File.ReadAllLines(script, Encoding.UTF8))
            {
                Match other = Regex.Match(line, @"^\s*kem\s+(\S+)\s*$");
                if (other.Success && depth < 5)
                {
                    lines.AddRange(Load(Path.Combine(Path.GetDirectoryName(script)!, other.Groups[1].Value + ".txt"), depth + 1));
                }
                else
                {
                    lines.Add(line);
                }
            }

            return lines;
        }

        private static readonly Stopwatch Clock = Stopwatch.StartNew();
        private static TimeSpan _took;

        private static void Step(Hands hands, string line)
        {
            line = Regex.Replace(line, @"\$(\w+)", m => Kept.TryGetValue(m.Groups[1].Value, out string? kept) ? kept : m.Value);
            List<string> w = Regex.Matches(line, "(?:[^\\s\"]|\"[^\"]*\")+").Select(m => m.Value.Replace("\"", string.Empty)).ToList();
            switch (w[0])
            {
                case "lenh": // qua hàng đợi lệnh của AutoCAD
                    bool idle = Ask("var CMDACTIVE") == "0";
                    string before = Ask("send " + line.Substring(5));
                    for (int i = 0; idle && i < 50 && Ask("started") == before; i++)
                    {
                        Thread.Sleep(100); // máy đang bận: chưa vào lệnh mà đã bấm thì cú bấm thành quét chọn
                    }

                    Thread.Sleep(500);
                    break;
                case "lam": // lenh + chờ: lệnh còn hỏi thêm thì Enter, rồi chờ tool chạy hết việc theo sau
                    Send(line.Substring(4));
                    Settle();
                    break;
                case "go": // gõ phím thật
                    hands.Type(string.Join(" ", w.Skip(1)));
                    Thread.Sleep(100);
                    break;
                case "phim":
                    foreach (string key in w.Skip(1))
                    {
                        hands.Press(key);
                    }

                    Thread.Sleep(150);
                    break;
                case "rung": // rung co|khong: tay run, cứ Enter là chuột nhích
                    Ask("vshake " + w[1]);
                    break;
                case "giu":
                    hands.Hold(w[1], true);
                    break;
                case "nha":
                    hands.Hold(w[1], false);
                    break;
                case "re":
                    MoveTo(hands, w[1]);
                    break;
                case "bam":
                    MoveTo(hands, w[1]);
                    Click(hands);
                    break;
                case "keo": // kéo khung chọn: bấm góc 1, rê, bấm góc 2
                    MoveTo(hands, w[1]);
                    Click(hands);
                    MoveTo(hands, w[2]);
                    Click(hands);
                    break;
                case "vay": // khoanh vùng chọn tự do (lasso): giữ chuột trái rê qua các điểm rồi nhả
                    MoveTo(hands, w[1]);
                    hands.Button(true);
                    foreach (string point in w.Skip(2))
                    {
                        MoveTo(hands, point);
                    }

                    hands.Button(false);
                    Thread.Sleep(350);
                    break;
                case "nut":
                    hands.ClickControl(Hit(w[1]));
                    Thread.Sleep(350);
                    break;
                case "re_nut":
                    hands.HoverControl(Hit(w[1]));
                    Thread.Sleep(700);
                    break;
                case "nhap": // nhap "chú thích ô" "chữ"
                    hands.FillControl(Hit(w[1]), w[2]);
                    Thread.Sleep(300);
                    break;
                case "keo_nut": // keo_nut "ô nguồn" "ô đích" [trước|sau]
                    if (hands is VirtualHands)
                    {
                        throw new NotSupportedException("kéo thả trong bảng cần chuột thật (-ThatChuot)");
                    }

                    (int ax, int ay) = Hands.Middle(Hit(w[1]));
                    hands.Move(ax, ay);
                    hands.Button(true);
                    hands.Move(ax + 12, ay + 4);
                    (int bx, int by) = Hands.Middle(Hit(w[2]), w.Count > 3 ? w[3] == "sau" ? 0.8 : 0.2 : 0.5);
                    hands.Move(bx, by);
                    hands.Move(bx + 1, by);
                    if (w.Count > 4)
                    {
                        Shot(hands, w[4]);
                    }

                    hands.Button(false);
                    Thread.Sleep(500);
                    break;
                case "cho":
                    Thread.Sleep(int.Parse(w[1], CultureInfo.InvariantCulture));
                    break;
                case "xong": // chờ hết lệnh
                    Until(() => Ask("var CMDACTIVE") == "0", 30, "lệnh chưa xong");
                    _took = Clock.Elapsed;
                    Thread.Sleep(400);
                    break;
                case "bamgio": // bấm giờ tới lần "xong" kế tiếp → câu hỏi giay
                    Clock.Restart();
                    break;
                case "anh":
                    Shot(hands, w[1]);
                    break;
                case "nho": // nho TEN <câu hỏi> → dùng lại bằng $TEN
                    Kept[w[1]] = Query(w[2]);
                    break;
                case "in":
                    Say("```\n" + Query(w[1], w.Count > 2 ? w[2] : string.Empty) + "\n```");
                    break;
                case "tudo": // tudo "nhãn" tung|het|!bien [trừ lệnh nào] [lệnh bắt tool vẽ lại] [dời bao xa x,y]
                    Free(w[1], w[2], w.Count > 3 ? w[3] : string.Empty, w.Count > 4 ? w[4] : string.Empty, w.Count > 5 ? w[5] : string.Empty);
                    break;
                case "mong": // mong "điều phải đúng" <câu hỏi> <so sánh> <giá trị>
                    Expect(w[1], w[2], w[3], w.Count > 4 ? w[4] : string.Empty);
                    break;
                default:
                    throw new ArgumentException("không hiểu " + w[0]);
            }
        }

        private static void Click(Hands hands)
        {
            hands.Button(true);
            hands.Button(false);
            Thread.Sleep(350);
        }

        private static void MoveTo(Hands hands, string point)
        {
            string at = Place(point);
            string[] px = Ask("screen " + at).Split(',');
            hands.Move((int)Math.Round(Number(px[0])), (int)Math.Round(Number(px[1])));
            Thread.Sleep(120);
        }

        /// <summary>"1000,2000" · "cuoi.tam" (tâm khung của đối tượng mới nhất) · "cuoi.tam+500,0".</summary>
        private static string Place(string point)
        {
            Match m = Regex.Match(point, @"^(cuoi|block:[^.]+)\.(tam|goc)(?:\+(-?[\d.]+),(-?[\d.]+))?$");
            if (!m.Success)
            {
                return point;
            }

            string[] e = Entity(m.Groups[1].Value) ?? throw new InvalidOperationException("không có đối tượng " + point);
            double x = Number(e[4]), y = Number(e[5]);
            if (m.Groups[2].Value == "tam")
            {
                double[] box = e[8].Split(',').Select(Number).ToArray();
                (x, y) = ((box[0] + box[2]) / 2, (box[1] + box[3]) / 2);
            }

            x += m.Groups[3].Success ? Number(m.Groups[3].Value) : 0;
            y += m.Groups[4].Success ? Number(m.Groups[4].Value) : 0;
            return x.ToString("0.###", CultureInfo.InvariantCulture) + "," + y.ToString("0.###", CultureInfo.InvariantCulture);
        }

        private static List<string[]> Entities() => Ask("ents").Split('\n').Select(l => l.TrimEnd('\r').Split('¦')).Where(p => p.Length > 9).ToList();

        private static string[]? Entity(string which) => which == "cuoi" ? Entities().LastOrDefault()
            : Entities().LastOrDefault(e => e[3].Contains(which.Substring(6), StringComparison.OrdinalIgnoreCase));

        private static string[] Hit(string label)
        {
            int nth = 1;
            Match many = Regex.Match(label, @"^(.+)\[(\d+)\]$"); // "Tên mặt cắt[2]" = ô thứ hai trong các ô cùng nhãn (từ trên xuống)
            if (many.Success)
            {
                (label, nth) = (many.Groups[1].Value, int.Parse(many.Groups[2].Value, CultureInfo.InvariantCulture));
            }

            List<string[]> all = Controls(label);
            return all.Where(c => c[0] != "TextBlock" && c[7] == "1").Skip(nth - 1).FirstOrDefault() ?? all.Skip(nth - 1).FirstOrDefault()
                ?? throw new InvalidOperationException("không thấy nút / ô \"" + label + "\"" + (nth > 1 ? " thứ " + nth : string.Empty));
        }

        /// <summary>Nút / ô có chú thích hoặc chữ bằng, rồi bắt đầu bằng, rồi chứa <paramref name="label"/>; "#Ten" = tên trong XAML.</summary>
        private static List<string[]> Controls(string label)
        {
            List<string[]> all = Ask("ui").Split('\n').Select(l => l.TrimEnd('\r').Split('¦')).Where(p => p.Length > 10).ToList();
            if (label.StartsWith("#", StringComparison.Ordinal))
            {
                return all.Where(c => c[10] == label.Substring(1)).ToList();
            }

            foreach (Func<string, bool> match in new Func<string, bool>[] { t => t == label, t => t.StartsWith(label, StringComparison.OrdinalIgnoreCase), t => t.Contains(label, StringComparison.OrdinalIgnoreCase) })
            {
                List<string[]> hits = all.Where(c => match(c[1]) || match(c[2])).OrderBy(c => c[0] == "TextBlock" ? 1 : 0).ToList(); // nút trước, chữ suông (tên tab…) sau
                if (hits.Count > 0)
                {
                    return hits;
                }
            }

            return new List<string[]>();
        }

        /// <summary>so:LOC (số đối tượng có tên block / loại chứa LOC) · vitri · goc · tyle · khung · block · thuoctinh:TAG (đối tượng mới nhất) · bien:TEN · nut:NHAN (số nút thấy) · chu:NHAN · dong · chon · file:MAU.</summary>
        private static string Query(string what, string extra = "")
        {
            string which = "cuoi";
            int of = what.LastIndexOf('@'); // thuoctinh:RONG@_CUA_ = của block tên chứa _CUA_ mới nhất
            if (of > 0)
            {
                (which, what) = ("block:" + what.Substring(of + 1), what.Substring(0, of));
            }

            string[] p = what.Split(new[] { ':' }, 2);
            string arg = p.Length > 1 ? p[1] : extra;
            string[] last = p[0] is "vitri" or "goc" or "tyle" or "khung" or "block" or "thuoctinh" ? Entity(which) ?? throw new InvalidOperationException("chưa có đối tượng") : Array.Empty<string>();
            switch (p[0])
            {
                case "so": return Entities().Count(e => arg.Length == 0 || e[3].Contains(arg, StringComparison.OrdinalIgnoreCase) || e[1].Equals(arg, StringComparison.OrdinalIgnoreCase)).ToString(CultureInfo.InvariantCulture);
                case "lop": return Entities().Count(e => e[2].Contains(arg, StringComparison.OrdinalIgnoreCase)).ToString(CultureInfo.InvariantCulture);
                case "dailop": return Entities().Where(e => e[2].Contains(arg, StringComparison.OrdinalIgnoreCase)).Sum(e => Number(Tag(e, "DAI") ?? "0")).ToString("0.###", CultureInfo.InvariantCulture);
                case "giay": return _took.TotalSeconds.ToString("0.0", CultureInfo.InvariantCulture);
                case "khunglop":
                    double[][] boxes = Entities().Where(e => e[2].Contains(arg, StringComparison.OrdinalIgnoreCase) && e[8].Length > 0).Select(e => e[8].Split(',').Select(Number).ToArray()).ToArray();
                    return boxes.Length == 0 ? string.Empty : string.Join(",", new[] { boxes.Min(b => b[0]), boxes.Min(b => b[1]), boxes.Max(b => b[2]), boxes.Max(b => b[3]) }.Select(v => v.ToString("0.###", CultureInfo.InvariantCulture)));
                case "vitri": return last[4] + "," + last[5];
                case "goc": return last[6];
                case "tyle": return last[7];
                case "khung": return last[8];
                case "block": return last[3];
                case "thuoctinh": return Tag(last, arg) ?? string.Empty;
                case "bien": return Ask("var " + arg);
                case "nut": return Controls(arg).Count.ToString(CultureInfo.InvariantCulture);
                case "chu": return Controls(arg).FirstOrDefault()?[2] ?? string.Empty;
                case "dong": return Ask("lines 12");
                case "chon": return Ask("picked");
                case "tatca": return Ask("ents");
                case "bang": return Ask("ui");
                case "robot": return Ask("vstate");
                case "file": return Directory.Exists(_home) ? Directory.GetFiles(_home, arg, SearchOption.AllDirectories).Length.ToString(CultureInfo.InvariantCulture) : "0";
                default: throw new ArgumentException("không hiểu câu hỏi " + what);
            }
        }

        private static string? Tag(string[] entity, string tag) => entity[9].Split(';').Select(a => a.Split(new[] { '=' }, 2)).FirstOrDefault(a => a[0] == tag)?[1];

        private static void Expect(string claim, string what, string op, string value)
        {
            string got = string.Empty;
            bool ok = false;
            for (int turn = 0; turn < 12 && !ok; turn++) // giao diện / lệnh theo sau cần chút thời gian
            {
                if (turn > 0)
                {
                    Thread.Sleep(250);
                }

                try
                {
                    got = Query(what);
                }
                catch (InvalidOperationException ex) // chưa có đối tượng / nút: hỏi lại
                {
                    got = "(" + ex.Message + ")";
                    continue;
                }

                ok = op switch
                {
                    "=" => Same(got, value, 0.01),
                    "~" => Same(got, value, 5),
                    "!=" => !Same(got, value, 0.01),
                    ">=" => double.TryParse(got, NumberStyles.Float, CultureInfo.InvariantCulture, out double more) && more >= Number(value),
                    "<=" => double.TryParse(got, NumberStyles.Float, CultureInfo.InvariantCulture, out double less) && less <= Number(value),
                    "co" => got.Contains(value, StringComparison.OrdinalIgnoreCase),
                    "khong" => !got.Contains(value, StringComparison.OrdinalIgnoreCase),
                    _ => throw new ArgumentException("so sánh lạ " + op),
                };
            }

            if (ok)
            {
                _passed++;
                Say("- ĐẠT: " + claim);
            }
            else
            {
                Fail($"{claim} — cần `{what} {op} {value}`, có `{(got.Length > 300 ? got.Substring(0, 300) + "…" : got)}`");
            }
        }

        private static bool Same(string got, string value, double tolerance)
        {
            string[] a = got.Split(','), b = value.Split(',');
            return a.Length == b.Length && a.Zip(b, (x, y) => double.TryParse(x, NumberStyles.Float, CultureInfo.InvariantCulture, out double p)
                && double.TryParse(y, NumberStyles.Float, CultureInfo.InvariantCulture, out double q) ? Math.Abs(p - q) <= tolerance : x == y).All(s => s);
        }

        private static void Fail(string text)
        {
            _failed++;
            Say("- **KHÔNG ĐẠT**: " + text);
        }

        private static void Shot(Hands hands, string name)
        {
            string file = $"{++_shots:00}-{name}.png";
            hands.Capture(Path.Combine(_out, file));
            Say($"- ảnh {file}");
        }

        /// <summary>
        /// Đóng bản vẽ (không lưu) trước khi AutoCAD thử bị tắt ép. Tắt ép khi còn một tệp đang mở thì lần mở AutoCAD kế tiếp — có khi là của người dùng — hiện hộp "Drawing Recovery" rồi đứng chờ.
        /// Không đóng được (đang có hộp thoại, đã treo) thì thôi, không chờ quá 15 giây.
        /// </summary>
        private static void Leave(Hands? hands)
        {
            if (hands is null)
            {
                return;
            }

            try
            {
                Task.Run(() =>
                {
                    hands.Press("ESC");
                    hands.Press("ESC");
                    Ask("leave", 3000);
                }).Wait(15000);
            }
            catch (AggregateException)
            {
                // tắt ép như thường
            }
        }

        private static void WaitReady(Process acad)
        {
            bool told = false;
            Until(() =>
            {
                if (acad.HasExited)
                {
                    throw new InvalidOperationException("AutoCAD thử không mở được");
                }

                acad.Refresh();
                if (Hands.CloseRecovery(acad.Id) && !told)
                {
                    told = true;
                    Say("- (đóng hộp \"Drawing Recovery\" còn lại của lần trước)");
                }

                try
                {
                    return acad.MainWindowHandle != IntPtr.Zero && Ask("ping", 1500).StartsWith("ok", StringComparison.Ordinal);
                }
                catch (Exception ex) when (ex is TimeoutException or IOException)
                {
                    return false;
                }
            }, 180, "AutoCAD thử chưa sẵn sàng sau 3 phút");
            Thread.Sleep(2500);
        }

        /// <summary>Mới mở, AutoCAD + phần mềm bổ sung còn tự gửi lệnh / ESC: chờ dòng lệnh đứng yên 4 giây liền.</summary>
        private static void Quiet()
        {
            string last = string.Empty;
            var still = Stopwatch.StartNew();
            Until(() =>
            {
                string now = Ask("var CMDACTIVE") + Ask("lines 6");
                if (now != last || now[0] != '0')
                {
                    last = now;
                    still.Restart();
                }

                return still.Elapsed.TotalSeconds >= 4;
            }, 60, "AutoCAD thử mãi chưa yên");
        }

        private static void Until(Func<bool> done, int seconds, string otherwise, int pause = 300)
        {
            var clock = Stopwatch.StartNew();
            while (!done())
            {
                if (clock.Elapsed.TotalSeconds > seconds)
                {
                    throw new TimeoutException(otherwise);
                }

                Thread.Sleep(pause);
            }
        }

        private static string Ask(string question, int timeout = 25000)
        {
            using var client = new NamedPipeClientStream(".", _pipe, PipeDirection.InOut);
            client.Connect(timeout);
            var writer = new StreamWriter(client, new UTF8Encoding(false)) { AutoFlush = true };
            writer.WriteLine(question);
            string answer = new StreamReader(client, new UTF8Encoding(false)).ReadToEnd();
            return answer.StartsWith("!", StringComparison.Ordinal) && !question.StartsWith("ping", StringComparison.Ordinal) ? throw new InvalidOperationException(answer.Substring(1)) : answer;
        }

        private static double Number(string text) => double.Parse(text, NumberStyles.Float, CultureInfo.InvariantCulture);

        private static void Say(string text)
        {
            Report.AppendLine(text);
            Console.WriteLine(text);
        }
    }
}
