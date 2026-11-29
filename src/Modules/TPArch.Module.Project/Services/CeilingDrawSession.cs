using System.Collections.Generic;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;

namespace TPArch.Module.Project.Services
{
    /// <summary>
    /// Phiên "Vẽ trần" (spec deploy-components "Vẽ nét trần bằng PLINE" — người dùng chốt 5 câu 29/11): từ lúc bấm nút vẽ tới khi bấm ✓ Cập nhật, tool KHÔNG tự vẽ lại bộ khi
    /// nét 3 layer trần thay đổi (câu 2 — không lag). Giữ: bản vẽ, bộ, mặt bằng đang vẽ và cao đã gõ cho từng nét giật cấp (theo handle).
    /// </summary>
    internal static class CeilingDrawSession
    {
        private static readonly Dictionary<long, double> Raises = new Dictionary<long, double>();

        public static Document? Doc { get; private set; }

        public static string DeployId { get; private set; } = string.Empty;

        public static string View { get; private set; } = string.Empty;

        public static bool IsFor(Document? doc) => doc != null && ReferenceEquals(doc, Doc);

        public static bool Holds(Database? db) => db != null && Doc != null && db == Doc.Database; // so BẢN VẼ (mỗi lần đọc Database có thể là một đối tượng bọc khác)

        public static void Start(Document doc, string deployId, string view)
        {
            if (!IsFor(doc))
            {
                Raises.Clear();
            }

            Doc = doc;
            DeployId = deployId ?? string.Empty;
            View = view ?? string.Empty;
        }

        public static void Remember(ObjectId id, double raise) => Raises[id.Handle.Value] = raise;

        /// <summary>Cao người dùng gõ lúc vẽ nét <paramref name="id"/>; null = nét không vẽ bằng nút Giật cấp.</summary>
        public static double? RaiseOf(ObjectId id) => Doc != null && id.Database == Doc.Database && Raises.TryGetValue(id.Handle.Value, out double value) ? value : (double?)null;

        public static void End()
        {
            Doc = null;
            DeployId = string.Empty;
            View = string.Empty;
            Raises.Clear();
        }

        public static void Forget(Document doc)
        {
            if (IsFor(doc))
            {
                End();
            }
        }
    }
}
