using System.Collections.Generic;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;

namespace TPArch.Module.Project.Services
{
    /// <summary>
    /// Chế độ "Vẽ trần" (spec deploy-components "Vẽ nét trần" — người dùng 29/11): nút Giật cấp / Khe rèm / Khe LED chỉ ĐẶT LAYER HIỆN HÀNH, người dùng vẽ bằng LỆNH CAD BẤT KỲ
    /// (REC, PLINE, LINE, ARC, CIRCLE…) tới khi bấm ✓ Cập nhật (hoặc bấm lại nút để thôi). Giữ: bản vẽ, bộ, mặt bằng, loại đang vẽ, cao giật cấp, layer cũ để trả lại,
    /// và cao đã gõ cho từng nét giật cấp (theo handle).
    /// </summary>
    internal static class CeilingDrawSession
    {
        private static readonly Dictionary<long, double> Raises = new Dictionary<long, double>();

        public static Document? Doc { get; private set; }

        public static string DeployId { get; private set; } = string.Empty;

        public static string View { get; private set; } = string.Empty;

        /// <summary>Loại đang vẽ (<see cref="CeilingEditSession.Zone"/> / Curtain / Led); rỗng = không đặt layer.</summary>
        public static string Kind { get; private set; } = string.Empty;

        public static double Raise { get; private set; }

        /// <summary>Layer đang đặt — để sự kiện nhận ra nét vừa vẽ mà không phải đọc bản vẽ.</summary>
        public static ObjectId LayerId { get; private set; }

        /// <summary>Layer hiện hành trước khi vào chế độ vẽ.</summary>
        public static string PreviousLayer { get; private set; } = string.Empty;

        public static bool IsFor(Document? doc) => doc != null && ReferenceEquals(doc, Doc);

        public static bool Holds(Database? db) => db != null && Doc != null && db == Doc.Database; // so BẢN VẼ (mỗi lần đọc Database có thể là một đối tượng bọc khác)

        public static void Start(Document doc, string deployId, string view, string kind, double raise, string previousLayer, ObjectId layerId)
        {
            if (!IsFor(doc))
            {
                Raises.Clear();
                PreviousLayer = previousLayer ?? string.Empty;
            }
            else if (Kind.Length == 0)
            {
                PreviousLayer = previousLayer ?? string.Empty;
            }

            Doc = doc;
            DeployId = deployId ?? string.Empty;
            View = view ?? string.Empty;
            Kind = kind ?? string.Empty;
            Raise = raise;
            LayerId = layerId;
            CeilingUiState.SetMode(Kind == CeilingEditSession.Zone ? $"Giật cấp {raise:+0.#;-0.#;0}" : Kind == CeilingEditSession.Curtain ? "Khe rèm" : "Khe LED");
        }

        public static void Remember(ObjectId id) => Raises[id.Handle.Value] = Raise;

        /// <summary>Cao người dùng gõ lúc vẽ nét <paramref name="id"/>; null = nét không vẽ trong chế độ Giật cấp.</summary>
        public static double? RaiseOf(ObjectId id) => Doc != null && id.Database == Doc.Database && Raises.TryGetValue(id.Handle.Value, out double value) ? value : (double?)null;

        /// <summary>Thôi đặt layer (giữ bộ / mặt bằng đã chọn và cao đã nhớ cho lần ✓).</summary>
        public static void StopLayer()
        {
            Kind = string.Empty;
            CeilingUiState.SetMode(string.Empty);
        }

        public static void End()
        {
            Doc = null;
            DeployId = string.Empty;
            View = string.Empty;
            Kind = string.Empty;
            PreviousLayer = string.Empty;
            Raises.Clear();
            CeilingUiState.SetMode(string.Empty);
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
