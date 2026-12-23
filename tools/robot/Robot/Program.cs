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

namespace TPArch.Robot
{
    /// <summary>
    /// Chạy một kịch bản thử (.txt, xem tools/robot/README.md) trên AutoCAD thử đã mở sẵn. Mã thoát: 0 = đạt hết · 1 = có mục không đạt · 2 = kịch bản / AutoCAD lỗi · 3 = người dùng về máy (dừng, thử lại sau).
    /// </summary>
    internal static class Program
    {
        private static readonly StringBuilder Report = new StringBuilder();
        private static string _pipe = string.Empty;
        private static string _out = string.Empty;
        private static string _home = string.Empty;
        private static int _failed;
        private static int _passed;
        private static int _shots;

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
                Hands.Place(acad.MainWindowHandle, true);
                Thread.Sleep(1200);
                hands = new Hands(pid);
                hands.Focus(acad.MainWindowHandle);
                string[] lines = File.ReadAllLines(script, Encoding.UTF8);
                for (int i = 0; i < lines.Length; i++)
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
                        Step(hands, line);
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
                Hands.Release();
                Hands.KeepAwake(false);
                if (!acad.HasExited)
                {
                    Hands.Place(acad.MainWindowHandle, false);
                }
            }

            Say($"\nĐạt {_passed} · Không đạt {_failed}");
            File.WriteAllText(Path.Combine(_out, "ketqua.md"), Report.ToString(), new UTF8Encoding(false));
            return code;
        }

        private static void Step(Hands hands, string line)
        {
            List<string> w = Regex.Matches(line, "\"([^\"]*)\"|(\\S+)").Select(m => m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value).ToList();
            switch (w[0])
            {
                case "lenh": // qua hàng đợi lệnh của AutoCAD
                    Ask("send " + line.Substring(5));
                    Thread.Sleep(500);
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
                case "nut":
                    (int nx, int ny) = Find(w[1]);
                    hands.Move(nx, ny);
                    Click(hands);
                    break;
                case "re_nut":
                    (int rx, int ry) = Find(w[1]);
                    hands.Move(rx, ry);
                    Thread.Sleep(700);
                    break;
                case "nhap": // nhap "chú thích ô" "chữ"
                    (int ox, int oy) = Find(w[1]);
                    hands.Move(ox, oy);
                    Click(hands);
                    hands.Press("CTRL+A");
                    hands.Type(w[2]);
                    hands.Press("ENTER");
                    Thread.Sleep(300);
                    break;
                case "keo_nut": // keo_nut "ô nguồn" "ô đích" [trước|sau]
                    (int ax, int ay) = Find(w[1]);
                    hands.Move(ax, ay);
                    hands.Button(true);
                    hands.Move(ax + 12, ay + 4);
                    (int bx, int by) = Find(w[2], w.Count > 3 ? w[3] == "sau" ? 0.8 : 0.2 : 0.5);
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
                    Thread.Sleep(400);
                    break;
                case "anh":
                    Shot(hands, w[1]);
                    break;
                case "in":
                    Say("```\n" + Query(w[1], w.Count > 2 ? w[2] : string.Empty) + "\n```");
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

        private static (int X, int Y) Find(string label, double along = 0.5)
        {
            string[]? hit = Controls(label).FirstOrDefault(c => c[0] != "TextBlock" && c[7] == "1") ?? Controls(label).FirstOrDefault();
            if (hit is null)
            {
                throw new InvalidOperationException("không thấy nút / ô \"" + label + "\"");
            }

            return ((int)Math.Round(Number(hit[3]) + (Number(hit[5]) - Number(hit[3])) * along), (int)Math.Round((Number(hit[4]) + Number(hit[6])) / 2));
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
                List<string[]> hits = all.Where(c => match(c[1]) || match(c[2])).ToList();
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
            string[] p = what.Split(new[] { ':' }, 2);
            string arg = p.Length > 1 ? p[1] : extra;
            string[] last = p[0] is "vitri" or "goc" or "tyle" or "khung" or "block" or "thuoctinh" ? Entity("cuoi") ?? throw new InvalidOperationException("bản vẽ trống") : Array.Empty<string>();
            switch (p[0])
            {
                case "so": return Entities().Count(e => arg.Length == 0 || e[3].Contains(arg, StringComparison.OrdinalIgnoreCase) || e[1].Equals(arg, StringComparison.OrdinalIgnoreCase)).ToString(CultureInfo.InvariantCulture);
                case "vitri": return last[4] + "," + last[5];
                case "goc": return last[6];
                case "tyle": return last[7];
                case "khung": return last[8];
                case "block": return last[3];
                case "thuoctinh": return last[9].Split(';').Select(a => a.Split(new[] { '=' }, 2)).FirstOrDefault(a => a[0] == arg)?[1] ?? string.Empty;
                case "bien": return Ask("var " + arg);
                case "nut": return Controls(arg).Count.ToString(CultureInfo.InvariantCulture);
                case "chu": return Controls(arg).FirstOrDefault()?[2] ?? string.Empty;
                case "dong": return Ask("lines 12");
                case "chon": return Ask("picked");
                case "tatca": return Ask("ents");
                case "bang": return Ask("ui");
                case "file": return Directory.Exists(_home) ? Directory.GetFiles(_home, arg, SearchOption.AllDirectories).Length.ToString(CultureInfo.InvariantCulture) : "0";
                default: throw new ArgumentException("không hiểu câu hỏi " + what);
            }
        }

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

                got = Query(what);
                ok = op switch
                {
                    "=" => Same(got, value, 0.01),
                    "~" => Same(got, value, 5),
                    "!=" => !Same(got, value, 0.01),
                    ">=" => Number(got) >= Number(value),
                    "<=" => Number(got) <= Number(value),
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

        private static void WaitReady(Process acad)
        {
            Until(() =>
            {
                if (acad.HasExited)
                {
                    throw new InvalidOperationException("AutoCAD thử không mở được");
                }

                acad.Refresh();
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

        private static void Until(Func<bool> done, int seconds, string otherwise)
        {
            var clock = Stopwatch.StartNew();
            while (!done())
            {
                if (clock.Elapsed.TotalSeconds > seconds)
                {
                    throw new TimeoutException(otherwise);
                }

                Thread.Sleep(300);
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
