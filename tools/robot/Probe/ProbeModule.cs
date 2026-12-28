using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using TPArch.Cad.AutoCAD.Placement;
using TPArch.Core.Abstractions;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace TPArch.Robot.Probe
{
    /// <summary>
    /// Đầu dò trong AutoCAD THỬ: trả lời người máy (điểm bản vẽ ở đâu trên màn hình, bảng đang mở có nút nào, bản vẽ có gì). Chỉ đọc; mọi câu hỏi chạy trên luồng giao diện.
    /// Chỉ bật khi có biến môi trường TPARCH_ROBOT (tên ống).
    /// </summary>
    public sealed class ProbeModule : ITpaModule
    {
        public string Id => "zzprobe";

        public string DisplayName => "Đầu dò thử";

        public int Order => 9999;

        public void Initialize(ITpaHost host)
        {
            string? pipe = Environment.GetEnvironmentVariable("TPARCH_ROBOT");
            if (string.IsNullOrEmpty(pipe))
            {
                return;
            }

            Redraws.Host = host;
            if (Environment.GetEnvironmentVariable("TPARCH_ROBOT_AO") == "1")
            {
                VirtualHands.Start();
            }

            Dispatcher ui = Dispatcher.CurrentDispatcher;
            new Thread(() => Listen(pipe!, ui)) { IsBackground = true, Name = "TPArch.Robot" }.Start();
        }

        public void Terminate()
        {
        }

        private static void Listen(string pipe, Dispatcher ui)
        {
            while (true)
            {
                try
                {
                    using (var server = new NamedPipeServerStream(pipe, PipeDirection.InOut, 1, PipeTransmissionMode.Byte))
                    {
                        server.WaitForConnection();
                        var reader = new StreamReader(server, new UTF8Encoding(false));
                        var writer = new StreamWriter(server, new UTF8Encoding(false));
                        string question = reader.ReadLine() ?? string.Empty;
                        string answer;
                        try
                        {
                            answer = (string)ui.Invoke(DispatcherPriority.Input, TimeSpan.FromSeconds(20), new Func<string>(() => Safely(question))) ?? "!bận";
                        }
                        catch (System.Exception ex)
                        {
                            answer = "!" + ex.GetBaseException().Message;
                        }

                        writer.Write(answer);
                        writer.Flush();
                        server.WaitForPipeDrain();
                    }
                }
                catch (IOException)
                {
                    // người máy ngắt giữa chừng — chờ câu sau
                }
            }
        }

        /// <summary>Lỗi của câu hỏi trả về cho người máy, không ném ra vòng lặp giao diện (đang có hộp thoại thì hỏng luôn lệnh của tool, người máy chờ mãi).</summary>
        private static string Safely(string question)
        {
            try
            {
                return Answer(question);
            }
            catch (System.Exception ex)
            {
                return "!" + ex.GetBaseException().Message;
            }
        }

        private static readonly HashSet<Document> Watched = new HashSet<Document>();
        private static int _started;

        private static string Answer(string question)
        {
            int cut = question.IndexOf(' ');
            string verb = cut < 0 ? question : question.Substring(0, cut), rest = cut < 0 ? string.Empty : question.Substring(cut + 1);
            Document? doc = AcApp.DocumentManager.MdiActiveDocument;
            switch (verb)
            {
                case "ping":
                    return doc is null ? "!chưa có bản vẽ" : "ok " + doc.Name;
                case "var":
                    return Convert.ToString(AcApp.GetSystemVariable(rest), CultureInfo.InvariantCulture) ?? string.Empty;
                case "screen":
                    VirtualHands.View(); // biết đúng khung nhìn trước khi đổi toạ độ
                    double[] xy = rest.Split(',').Select(s => double.Parse(s, CultureInfo.InvariantCulture)).ToArray();
                    return ScreenPoints.Of(doc!, new Point3d(xy[0], xy[1], 0)) is Point at ? F(at.X) + "," + F(at.Y) : "!không tính được điểm màn hình";
                case "send": // trả số lệnh đã chạy TRƯỚC khi gửi → người máy hỏi "started" tới khi số này đổi
                    if (Watched.Add(doc!))
                    {
                        doc!.CommandWillStart += (s, e) => _started++;
                        doc.LispWillStart += (s, e) => _started++;
                    }

                    string before = _started.ToString(CultureInfo.InvariantCulture);
                    doc!.SendStringToExecute(rest + "\n", true, false, true);
                    return before;
                case "started":
                    return _started.ToString(CultureInfo.InvariantCulture);
                case "ents":
                    return Entities(doc!);
                case "picked":
                    var implied = doc!.Editor.SelectImplied();
                    return (implied.Value?.Count ?? 0).ToString(CultureInfo.InvariantCulture);
                case "ui":
                    return Ui();
                case "vsettle":
                    VirtualHands.Settle();
                    return "ok";
                case "vmove":
                    int[] to = rest.Split(',').Select(s => int.Parse(s, CultureInfo.InvariantCulture)).ToArray();
                    VirtualHands.Move(to[0], to[1]);
                    return "ok";
                case "vbutton":
                    VirtualHands.Button(rest == "down");
                    return "ok";
                case "vkey": // vkey <mã> down|up
                    string[] key = rest.Split(' ');
                    VirtualHands.Key(int.Parse(key[0], CultureInfo.InvariantCulture), key[1] == "down");
                    return "ok";
                case "vshake":
                    VirtualHands.Shaky = rest == "co";
                    return "ok";
                case "vwake":
                    VirtualHands.Wake();
                    return "ok";
                case "vseen":
                    return VirtualHands.Seen.ToString(CultureInfo.InvariantCulture);
                case "giveback":
                    VirtualHands.GiveBack(long.Parse(rest, CultureInfo.InvariantCulture));
                    return "ok";
                case "vtyping":
                    return VirtualHands.Typing ? "1" : "0";
                case "vstate":
                    return VirtualHands.State();
                case "vtype":
                    VirtualHands.Type(rest);
                    return "ok";
                case "uiclick":
                    VirtualHands.Click(Shown[int.Parse(rest, CultureInfo.InvariantCulture)]);
                    return "ok";
                case "uihover":
                    VirtualHands.Hover(Shown[int.Parse(rest, CultureInfo.InvariantCulture)]);
                    return "ok";
                case "uifill": // uifill <số> <chữ>
                    int space = rest.IndexOf(' ');
                    VirtualHands.Fill(Shown[int.Parse(rest.Substring(0, space), CultureInfo.InvariantCulture)], rest.Substring(space + 1));
                    return "ok";
                case "lines":
                    return CommandLines(int.Parse(rest, CultureInfo.InvariantCulture));
                case "leave": // câu cuối của mỗi lượt: đóng hết bản vẽ thử, không lưu
                    foreach (Document open in AcApp.DocumentManager.Cast<Document>().ToList())
                    {
                        open.CloseAndDiscard();
                    }

                    return "ok";
                default:
                    return Freedom.Answer(doc!, verb, rest);
            }
        }

        /// <summary>Mỗi đối tượng một dòng: handle ¦ loại ¦ layer ¦ tên block ¦ x ¦ y ¦ góc độ ¦ tỷ lệ X ¦ khung (x0,y0,x1,y1) ¦ thuộc tính.</summary>
        private static string Entities(Document doc)
        {
            var text = new StringBuilder();
            using (Transaction tr = doc.TransactionManager.StartOpenCloseTransaction())
            {
                foreach (ObjectId id in (BlockTableRecord)tr.GetObject(doc.Database.CurrentSpaceId, OpenMode.ForRead))
                {
                    if (!(tr.GetObject(id, OpenMode.ForRead) is Entity entity))
                    {
                        continue;
                    }

                    string block = string.Empty, attributes = string.Empty;
                    Point3d at = Point3d.Origin;
                    double angle = 0, scale = 1;
                    if (entity is BlockReference r)
                    {
                        block = ((BlockTableRecord)tr.GetObject(r.DynamicBlockTableRecord, OpenMode.ForRead)).Name;
                        (at, angle, scale) = (r.Position, r.Rotation * 180 / Math.PI, r.ScaleFactors.X);
                        attributes = string.Join(";", r.AttributeCollection.Cast<ObjectId>().Where(a => !a.IsErased).Select(a => tr.GetObject(a, OpenMode.ForRead)).OfType<AttributeReference>()
                            .Select(a => a.Tag + "=" + a.TextString));
                    }
                    else if (entity is Curve curve && !(entity is Ray || entity is Xline))
                    {
                        attributes = "DAI=" + F(curve.GetDistanceAtParameter(curve.EndParam)) + ";KIN=" + (curve.Closed ? "1" : "0");
                    }

                    string box = string.Empty;
                    try
                    {
                        Extents3d e = entity.GeometricExtents;
                        box = string.Join(",", new[] { e.MinPoint.X, e.MinPoint.Y, e.MaxPoint.X, e.MaxPoint.Y }.Select(F));
                    }
                    catch (System.Exception)
                    {
                        // không có khung
                    }

                    text.AppendLine(string.Join("¦", entity.Handle.ToString(), entity.GetType().Name, entity.Layer, block, F(at.X), F(at.Y), F(angle), F(scale), box, attributes));
                }

                tr.Commit();
            }

            return text.ToString();
        }

        /// <summary>Nút / ô của lần hỏi "ui" gần nhất, theo số ở cột cuối.</summary>
        private static readonly List<FrameworkElement> Shown = new List<FrameworkElement>();

        /// <summary>Mỗi nút / ô đang thấy một dòng: loại ¦ nhãn ¦ chữ ¦ trái ¦ trên ¦ phải ¦ dưới ¦ bật ¦ tích ¦ cửa sổ ¦ tên ¦ số.</summary>
        private static string Ui()
        {
            Shown.Clear();
            var text = new StringBuilder();
            foreach (PresentationSource source in PresentationSource.CurrentSources.OfType<PresentationSource>().ToList())
            {
                if (source.RootVisual is FrameworkElement root && root.IsVisible && !source.IsDisposed)
                {
                    Walk(root, (root as Window)?.Title ?? root.GetType().Name, text);
                }
            }

            return text.ToString();
        }

        private static void Walk(DependencyObject at, string window, StringBuilder text)
        {
            if (at is UIElement { IsVisible: false })
            {
                return;
            }

            if (at is FrameworkElement e && e.ActualWidth > 0 && (e is ButtonBase || e is TextBox || e is ComboBox || e is TextBlock { Text: { Length: > 0 } })
                && !(e is TextBlock && Inside(e)) && e.GetType().Namespace?.StartsWith("Autodesk", StringComparison.Ordinal) != true)
            {
                Point a = e.PointToScreen(new Point(0, 0)), b = e.PointToScreen(new Point(e.ActualWidth, e.ActualHeight));
                string shown = e is TextBox box ? box.Text : e is ComboBox combo ? combo.Text : e is TextBlock own ? own.Text : Texts(e);
                string label = (e.ToolTip as string) ?? (e.ToolTip as ToolTip)?.Content as string ?? string.Empty;
                text.AppendLine(string.Join("¦", e.GetType().Name, One(label), One(shown), F(a.X), F(a.Y), F(b.X), F(b.Y), e.IsEnabled ? "1" : "0",
                    (e as ToggleButton)?.IsChecked == true ? "1" : "0", One(window), e.Name, Shown.Count.ToString(CultureInfo.InvariantCulture)));
                Shown.Add(e);
            }

            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(at); i++)
            {
                Walk(VisualTreeHelper.GetChild(at, i), window, text);
            }
        }

        private static bool Inside(DependencyObject e)
        {
            for (DependencyObject? up = VisualTreeHelper.GetParent(e); up != null; up = VisualTreeHelper.GetParent(up))
            {
                if (up is ButtonBase || up is TextBox || up is ComboBox)
                {
                    return true;
                }
            }

            return false;
        }

        private static string Texts(DependencyObject e)
        {
            var parts = new List<string>();
            void Collect(DependencyObject at)
            {
                if (at is TextBlock { Text: { Length: > 0 } } t && t.IsVisible)
                {
                    parts.Add(t.Text);
                }

                for (int i = 0; i < VisualTreeHelper.GetChildrenCount(at); i++)
                {
                    Collect(VisualTreeHelper.GetChild(at, i));
                }
            }

            Collect(e);
            return string.Join(" ", parts);
        }

        /// <summary>Mấy dòng lệnh gần nhất (hàm nội bộ của AutoCAD — chỉ dùng ở đầu dò thử, không dùng trong sản phẩm).</summary>
        private static string CommandLines(int count)
        {
            foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies().Where(a => a.GetName().Name.ToLowerInvariant() is "accoremgd" or "acmgd" or "acdbmgd"))
            {
                MethodInfo? method = assembly.GetType("Autodesk.AutoCAD.Internal.Utils")?.GetMethods(BindingFlags.Static | BindingFlags.Public).FirstOrDefault(m => m.Name == "GetLastCommandLines");
                if (method != null)
                {
                    object? result = method.Invoke(null, method.GetParameters().Select((p, i) => i == 0 ? count : p.ParameterType == typeof(bool) ? (object)true : p.DefaultValue).ToArray());
                    return result is System.Collections.IEnumerable lines && !(result is string) ? string.Join("\n", lines.Cast<object>()) : Convert.ToString(result) ?? string.Empty;
                }
            }

            return Convert.ToString(AcApp.GetSystemVariable("LASTPROMPT"), CultureInfo.InvariantCulture) ?? string.Empty;
        }

        private static string One(string text) => text.Replace('\r', ' ').Replace('\n', ' ').Replace('¦', '|');

        private static string F(double value) => Math.Round(value, 3).ToString(CultureInfo.InvariantCulture);
    }
}
