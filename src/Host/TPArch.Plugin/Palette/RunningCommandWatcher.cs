using System.Collections.Generic;
using Autodesk.AutoCAD.ApplicationServices;
using TPArch.UI.Controls;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace TPArch.Plugin.Palette
{
    /// <summary>
    /// Báo nút lệnh nào đang được dùng (người dùng 15/12 lượt 2: "toàn bộ nút cam sáng lên … chỉ sáng khi nào nút đó đang được sử dụng / chọn"): lệnh TPA_* bắt đầu →
    /// <see cref="TileLight.SetRunning"/>(tên, true); xong / hủy / lỗi → false; đổi bản vẽ → tắt hết. Sự kiện CHỈ ghi tên lệnh (AGENTS.md mục 33) — không mở
    /// transaction, không đọc bản vẽ, chỉ xét lệnh TPA_.
    /// </summary>
    internal static class RunningCommandWatcher
    {
        private const string Prefix = "TPA_";
        private static readonly HashSet<Document> Attached = new HashSet<Document>();

        public static void Start()
        {
            DocumentCollection documents = AcApp.DocumentManager;
            foreach (Document doc in documents)
            {
                Attach(doc);
            }

            documents.DocumentCreated += (sender, e) => Attach(e.Document);
            documents.DocumentToBeDestroyed += (sender, e) => Detach(e.Document);
            documents.DocumentBecameCurrent += (sender, e) => TileLight.Clear();
        }

        private static void Attach(Document? doc)
        {
            if (doc != null && Attached.Add(doc))
            {
                doc.CommandWillStart += OnStart;
                doc.CommandEnded += OnStop;
                doc.CommandCancelled += OnStop;
                doc.CommandFailed += OnStop;
            }
        }

        private static void Detach(Document? doc)
        {
            if (doc != null && Attached.Remove(doc))
            {
                doc.CommandWillStart -= OnStart;
                doc.CommandEnded -= OnStop;
                doc.CommandCancelled -= OnStop;
                doc.CommandFailed -= OnStop;
            }
        }

        private static void OnStart(object sender, CommandEventArgs e)
        {
            if (IsTool(e.GlobalCommandName))
            {
                TileLight.SetRunning(e.GlobalCommandName, true);
            }
        }

        private static void OnStop(object sender, CommandEventArgs e)
        {
            if (IsTool(e.GlobalCommandName))
            {
                TileLight.SetRunning(e.GlobalCommandName, false);
            }
        }

        private static bool IsTool(string? name) =>
            !string.IsNullOrEmpty(name) && TileLight.Normalize(name!).StartsWith(Prefix, System.StringComparison.Ordinal);
    }
}
