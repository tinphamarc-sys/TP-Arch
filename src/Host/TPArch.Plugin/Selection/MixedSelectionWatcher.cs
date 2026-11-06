using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using TPArch.Cad.AutoCAD.Selection;
using TPArch.Core.Abstractions;
using TPArch.Core.Selection;
using TPArch.Plugin.Infrastructure;
using TPArch.UI.QuickPanel;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace TPArch.Plugin.Selection
{
    /// <summary>
    /// Chọn nhiều loại đối tượng cùng lúc (Quy chuẩn UI v2 — E1): sau mỗi lần vùng chọn đổi, đếm loại (CHỈ ĐỌC, <see cref="SelectionCensus"/>) và báo
    /// mini panel đang hiện để hiện hàng chip "Chỉ chọn Tường 5 · Cửa 2". Giữ nguyên panel mà module đã chọn hiện; chỉ khi KHÔNG module nào hiện panel
    /// (vd. cột + dầm) thì tự hiện một khung chỉ có chip. Bấm chip → lệnh TPA_SELECT_ONLY lọc vùng chọn (không tạo bước UNDO).
    /// </summary>
    internal static class MixedSelectionWatcher
    {
        private static readonly HashSet<Document> Attached = new HashSet<Document>();
        private static TpaHost? _host;
        private static QuickPanelWindow? _panel;
        private static string? _pending;
        private static bool _idleQueued;

        public static void Start(TpaHost host)
        {
            _host = host;
            QuickPanelWindow.FilterRequested = type =>
            {
                _pending = type;
                host.Commands.Send(TpaCommandNames.SelectOnly);
            };
            QuickPanelWindow.AnyShown += (sender, args) =>
            {
                if (_panel != null && !ReferenceEquals(sender, _panel))
                {
                    _panel.Hide();
                }
            };

            DocumentCollection documents = AcApp.DocumentManager;
            foreach (Document doc in documents)
            {
                Attach(doc);
            }

            documents.DocumentCreated += (sender, e) => Attach(e.Document);
            documents.DocumentToBeDestroyed += (sender, e) => Detach(e.Document);
            documents.DocumentBecameCurrent += (sender, e) =>
            {
                // Chip của bản vẽ cũ không còn đúng.
                QuickPanelWindow.SetSelectionMix(null);
                _panel?.Hide();
            };
        }

        /// <summary>Loại chip vừa bấm (TPA_SELECT_ONLY lấy một lần).</summary>
        public static string? TakePending()
        {
            string? type = _pending;
            _pending = null;
            return type;
        }

        private static void Attach(Document? doc)
        {
            if (doc != null && Attached.Add(doc))
            {
                doc.ImpliedSelectionChanged += OnSelectionChanged;
                doc.CommandEnded += OnCommandEnded;
                doc.CommandCancelled += OnCommandEnded;
            }
        }

        private static void Detach(Document? doc)
        {
            if (doc != null && Attached.Remove(doc))
            {
                doc.ImpliedSelectionChanged -= OnSelectionChanged;
                doc.CommandEnded -= OnCommandEnded;
                doc.CommandCancelled -= OnCommandEnded;
            }
        }

        private static void OnSelectionChanged(object sender, EventArgs e)
        {
            if (sender is Document doc && string.IsNullOrEmpty(doc.CommandInProgress))
            {
                Evaluate(doc);
            }
        }

        private static void OnCommandEnded(object sender, Autodesk.AutoCAD.ApplicationServices.CommandEventArgs e)
        {
            if (sender is Document doc)
            {
                Evaluate(doc);
            }
        }

        /// <summary>Chỉ hẹn đếm lúc rảnh: nhiều lần đổi vùng chọn liền nhau gộp thành một lần đọc (quy tắc 20 — việc nền nhẹ).</summary>
        private static void Evaluate(Document doc)
        {
            if (!ReferenceEquals(doc, AcApp.DocumentManager.MdiActiveDocument) || _idleQueued)
            {
                return;
            }

            _idleQueued = true;
            AcApp.Idle += OnIdle;
        }

        private static void OnIdle(object? sender, EventArgs e)
        {
            AcApp.Idle -= OnIdle;
            _idleQueued = false;
            Document? doc = AcApp.DocumentManager.MdiActiveDocument;
            if (doc is null || !string.IsNullOrEmpty(doc.CommandInProgress))
            {
                return; // còn lệnh: CommandEnded sẽ hẹn lại
            }

            SelectionMixResult? mix = null;
            try
            {
                mix = SelectionCensus.Read(doc);
            }
            catch (System.Exception ex)
            {
                _host?.Logger.Warn("Không đọc được vùng chọn: " + ex.Message);
            }

            QuickPanelWindow.SetSelectionMix(mix);
            if (mix is null || !mix.IsMixed)
            {
                _panel?.Hide();
                return;
            }

            try
            {
                // Module khác đã hiện panel của nó (sự kiện chọn chạy trước lúc rảnh) → chip nằm trên panel đó, không hiện khung riêng.
                bool othersShown = QuickPanelWindow.AnyVisible && !(_panel?.IsVisible ?? false);
                if (othersShown)
                {
                    return;
                }

                QuickPanelWindow panel = Panel();
                panel.SetHeader(mix.Total + " đối tượng", string.Empty, "M3,3 H8 V8 H3 Z M12,3 H17 V8 H12 Z M3,12 H8 V17 H3 Z M12,12 H17 V17 H12 Z");
                (int x, int y) = QuickPanelWindow.CursorPosition();
                IntPtr owner = IntPtr.Zero;
                try
                {
                    owner = AcApp.MainWindow.Handle;
                }
                catch (System.Exception)
                {
                    // Không lấy được cửa sổ chính: khung vẫn hiện, chỉ không gắn chủ.
                }

                panel.ShowNear(owner, x, y);
            }
            catch (System.Exception ex)
            {
                _host?.Logger.Warn("Không hiện được khung chọn nhiều loại: " + ex.Message);
            }
        }

        private static QuickPanelWindow Panel()
        {
            if (_panel != null)
            {
                return _panel;
            }

            var panel = new QuickPanelWindow { PanelWidth = 236, PositionKey = "selection.mixed" };
            panel.SetHints(Enumerable.Empty<(string Key, string Text)>());
            panel.CloseRequested += (sender, args) =>
            {
                panel.Hide();
                // Bỏ chọn qua lệnh (nút palette chỉ gửi lệnh — rule cad-api): TPA_SELECT_ONLY với loại rỗng = bỏ chọn.
                _pending = string.Empty;
                _host?.Commands.Send(TpaCommandNames.SelectOnly);
                QuickPanelWindow.FocusDrawing();
            };
            _panel = panel;
            return panel;
        }
    }
}
