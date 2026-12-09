using System.Collections.Generic;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;

namespace TPArch.Cad.AutoCAD.Interop
{
    /// <summary>
    /// Vùng chuẩn hóa của MỘT bước (V7-2, spec docs/specs/project/normalize.md mục 2 — người dùng chốt 07/12: "click chọn nét để hút layer, rồi quét chọn, trong vùng quét có đối
    /// tượng nào đúng layer vừa hút thì chuẩn hóa"): các đối tượng người dùng vừa quét chọn; bộ đọc của bước chỉ xét đối tượng <see cref="Contains"/> VÀ đúng layer đã hút —
    /// ngoài vùng quét không đụng (bản vẽ đang làm có nhiều mặt bằng / hình triển khai cạnh nhau vẫn an toàn). <see cref="All"/> = cả không gian (tab xref, block đang mở).
    /// </summary>
    public sealed class NormalizeScope
    {
        private readonly HashSet<ObjectId>? _ids;

        private NormalizeScope(HashSet<ObjectId>? ids)
        {
            _ids = ids;
        }

        /// <summary>Mọi đối tượng (từ khóa T Tất cả).</summary>
        public static NormalizeScope All { get; } = new NormalizeScope(null);

        public static NormalizeScope Of(IEnumerable<ObjectId> ids) => new NormalizeScope(new HashSet<ObjectId>(ids));

        public bool IsAll => _ids is null;

        /// <summary>Số đối tượng đã quét (0 khi là <see cref="All"/>).</summary>
        public int Count => _ids?.Count ?? 0;

        public bool Contains(ObjectId id) => _ids is null || _ids.Contains(id);

        /// <summary>
        /// Hỏi quét chọn kiểu AutoCAD (window / crossing, quét nhiều lần, Shift bỏ bớt), Enter xong; T = tất cả (gõ T rồi Enter). Esc, hoặc Enter khi chưa quét gì → null
        /// (bước dừng, không làm gì).
        /// </summary>
        public static NormalizeScope? Ask(Editor ed)
        {
            bool all = false;
            var options = new PromptSelectionOptions { AllowDuplicates = false };
            options.Keywords.AddKey("All", "T", "Tất cả");
            options.MessageForAdding = "\nQuét chọn vùng chuẩn hóa, Enter xong " + options.Keywords.GetDisplayString(true);
            options.KeywordInput += (sender, e) =>
            {
                all = true;
                ed.WriteMessage("\nTP-Arch: lấy TẤT CẢ đối tượng đúng layer đã hút — Enter để tiếp.");
            };
            PromptSelectionResult picked = ed.GetSelection(options);
            if (picked.Status == PromptStatus.Cancel)
            {
                return null;
            }

            if (all)
            {
                return All;
            }

            if (picked.Status != PromptStatus.OK || picked.Value is null || picked.Value.Count == 0)
            {
                ed.WriteMessage("\nTP-Arch: chưa quét chọn gì — không chuẩn hóa.");
                return null;
            }

            return Of(picked.Value.GetObjectIds());
        }
    }
}
