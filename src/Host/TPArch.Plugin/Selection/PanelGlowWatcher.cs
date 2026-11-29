using System;
using System.Collections.Generic;
using Autodesk.AutoCAD.ApplicationServices;
using TPArch.Cad.AutoCAD.Selection;
using TPArch.Plugin.Infrastructure;
using TPArch.UI.QuickPanel;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace TPArch.Plugin.Selection
{
    /// <summary>
    /// Đối tượng đang sửa bằng mini panel sáng nổi (người dùng 28/11 — "khi chọn các đối tượng để hiệu chỉnh với minitab thì các đối tượng đó phải hilight nổi bật lên"): mini panel
    /// nào đang hiện thì vùng chọn (hoặc phần module chỉ định — <see cref="SelectionGlow.Focus"/>) có nét cam dày đè lên. Chỉ làm mới lúc rảnh (gộp nhiều lần đổi liền nhau);
    /// lệnh bắt đầu → tắt (không vướng MOVE / grip), lệnh xong → hiện lại theo hình mới. Hình tạm: không ghi bản vẽ, không bước UNDO (AGENTS.md mục 20).
    /// </summary>
    internal static class PanelGlowWatcher
    {
        private static readonly HashSet<Document> Attached = new HashSet<Document>();
        private static TpaHost? _host;
        private static bool _queued;

        public static void Start(TpaHost host)
        {
            _host = host;
            QuickPanelWindow.VisibilityChanged += (sender, args) => Queue();
            SelectionGlow.FocusChanged += (sender, args) => Queue();
            DocumentCollection documents = AcApp.DocumentManager;
            foreach (Document doc in documents)
            {
                Attach(doc);
            }

            documents.DocumentCreated += (sender, e) => Attach(e.Document);
            documents.DocumentToBeDestroyed += (sender, e) =>
            {
                Detach(e.Document);
                SelectionGlow.Forget(e.Document);
                SelectionGlow.Clear();
            };
            documents.DocumentBecameCurrent += (sender, e) =>
            {
                SelectionGlow.Clear(); // nét sáng thuộc khung nhìn của bản vẽ cũ
                Queue();
            };
        }

        private static void Attach(Document? doc)
        {
            if (doc != null && Attached.Add(doc))
            {
                doc.ImpliedSelectionChanged += OnChanged;
                doc.CommandWillStart += OnCommandWillStart;
                doc.CommandEnded += OnChanged;
                doc.CommandCancelled += OnChanged;
                doc.CommandFailed += OnChanged;
                doc.ViewChanged += OnViewChanged;
            }
        }

        private static void Detach(Document? doc)
        {
            if (doc != null && Attached.Remove(doc))
            {
                doc.ImpliedSelectionChanged -= OnChanged;
                doc.CommandWillStart -= OnCommandWillStart;
                doc.CommandEnded -= OnChanged;
                doc.CommandCancelled -= OnChanged;
                doc.CommandFailed -= OnChanged;
                doc.ViewChanged -= OnViewChanged;
            }
        }

        private static void OnChanged(object sender, EventArgs e) => Queue();

        private static void OnCommandWillStart(object sender, CommandEventArgs e)
        {
            try
            {
                SelectionGlow.Clear();
            }
            catch (System.Exception ex)
            {
                _host?.Logger.Warn("Không xóa được nét sáng: " + ex.Message);
            }
        }

        /// <summary>Phóng / dời khung nhìn: nét sáng dày theo điểm ảnh → dựng lại (chỉ khi đang sáng).</summary>
        private static void OnViewChanged(object sender, EventArgs e)
        {
            if (SelectionGlow.IsShown)
            {
                Queue();
            }
        }

        private static void Queue()
        {
            if (_queued)
            {
                return;
            }

            _queued = true;
            AcApp.Idle += OnIdle;
            try
            {
                // Hẹn từ TRONG lúc rảnh của bộ khác (mini panel vừa hiện): Idle chỉ phát lại khi có thông điệp mới → gửi một thông điệp rỗng để nét sáng hiện ngay, không chờ rê chuột
                // (đo 28/11 trong AutoCAD thử: panel hiện mà nét sáng chỉ có sau lần rê chuột kế tiếp).
                PostMessage(AcApp.MainWindow.Handle, 0, IntPtr.Zero, IntPtr.Zero); // WM_NULL
            }
            catch (System.Exception)
            {
                // Không gửi được: nét sáng hiện ở lần rảnh sau.
            }
        }

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool PostMessage(IntPtr window, uint message, IntPtr wParam, IntPtr lParam);

        private static void OnIdle(object? sender, EventArgs e)
        {
            AcApp.Idle -= OnIdle;
            _queued = false;
            try
            {
                SelectionGlow.Refresh(AcApp.DocumentManager.MdiActiveDocument, QuickPanelWindow.AnyVisible);
            }
            catch (System.Exception ex)
            {
                SelectionGlow.Clear();
                _host?.Logger.Warn("Không sáng được đối tượng đang sửa: " + ex.Message);
            }
        }
    }
}
