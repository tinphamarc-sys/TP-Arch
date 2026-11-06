using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace TPArch.Core.Project
{
    /// <summary>Số liệu đếm gần đúng từ bản vẽ để biết dự án đang ở bước nào (đếm ở Cad, ModelCensus).</summary>
    public sealed class WorkflowFacts
    {
        public bool HasProjectInfo { get; set; }

        public int Levels { get; set; }

        public int GridAxes { get; set; }

        public int Walls { get; set; }

        public int Doors { get; set; }

        public int Columns { get; set; }

        public int Beams { get; set; }

        public int Slabs { get; set; }

        public int Rooms { get; set; }

        public int Furniture { get; set; }

        /// <summary>Khung mặt bằng, mặt cắt, trích đoạn, kịch bản, triển khai phòng.</summary>
        public int Views { get; set; }

        /// <summary>Bộ dim, tag, cos.</summary>
        public int Annotations { get; set; }

        public int Sheets { get; set; }
    }

    public enum WorkflowStepState
    {
        Todo = 0,
        Current = 1,
        Done = 2,
    }

    /// <summary>Một bước quy trình trên tab Dự án.</summary>
    public sealed class WorkflowStep
    {
        public WorkflowStep(int number, string name, string note, string tabId, string tabName, WorkflowStepState state)
        {
            Number = number;
            Name = name;
            Note = note;
            TabId = tabId;
            TabName = tabName;
            State = state;
        }

        public int Number { get; }

        public string Name { get; }

        /// <summary>Tóm tắt đếm được ("5 × 4 trục", "Chưa có").</summary>
        public string Note { get; }

        /// <summary>Mã tab palette mở khi bấm (trùng PaletteTabIds).</summary>
        public string TabId { get; }

        public string TabName { get; }

        public WorkflowStepState State { get; }
    }

    /// <summary>
    /// Quy trình 8 bước của một dự án (ADR-0007: thiết lập → dựng hình → bản vẽ → xuất bản), hiện trên tab Dự án (Quy chuẩn UI v2 — F3).
    /// Bước có dữ liệu = xong; bước chưa xong đầu tiên = đang làm. Thuần — test <c>WorkflowProgressTests</c>.
    /// </summary>
    public static class WorkflowProgress
    {
        public static IReadOnlyList<WorkflowStep> Evaluate(WorkflowFacts facts)
        {
            WorkflowFacts f = facts ?? new WorkflowFacts();
            var raw = new List<(string Name, string Note, string Tab, string TabName, bool Done)>
            {
                ("Thông tin dự án", f.HasProjectInfo ? "Đã điền" : "Tên, mã, khung tên", "project", "Dự án", f.HasProjectInfo),
                ("Tầng & cao độ", f.Levels > 0 ? Count(f.Levels, "tầng") : "Chưa có", "levels", "Trục & Cos", f.Levels > 0),
                ("Lưới trục", f.GridAxes > 0 ? Count(f.GridAxes, "trục") : "Chưa có", "levels", "Trục & Cos", f.GridAxes > 0),
                ("Tường, cửa", Join(Count(f.Walls, "tường"), Count(f.Doors, "cửa")), "walls", "Tường", f.Walls > 0),
                ("Cột, dầm, sàn", Join(Count(f.Columns, "cột"), Count(f.Beams, "dầm"), Count(f.Slabs, "sàn")), "components", "Cấu kiện", f.Columns + f.Beams + f.Slabs > 0),
                ("Phòng, nội thất", Join(Count(f.Rooms, "phòng"), Count(f.Furniture, "đồ")), "interior", "Nội thất", f.Rooms + f.Furniture > 0),
                ("Khung nhìn, triển khai", f.Views > 0 ? Count(f.Views, "khung") : "Chưa có", "views", "Khung nhìn", f.Views > 0),
                ("Chú thích, xuất bản", Join(Count(f.Annotations, "chú thích"), Count(f.Sheets, "bản vẽ")), "publish", "Xuất bản", f.Sheets > 0),
            };

            int current = raw.FindIndex(s => !s.Done);
            return raw.Select((s, i) => new WorkflowStep(
                    i + 1,
                    s.Name,
                    s.Note,
                    s.Tab,
                    s.TabName,
                    s.Done ? WorkflowStepState.Done : i == current ? WorkflowStepState.Current : WorkflowStepState.Todo))
                .ToList();
        }

        /// <summary>Số bước đã xong.</summary>
        public static int DoneCount(IEnumerable<WorkflowStep> steps) => steps.Count(s => s.State == WorkflowStepState.Done);

        private static string Count(int n, string unit) => n > 0 ? n.ToString(CultureInfo.InvariantCulture) + " " + unit : string.Empty;

        private static string Join(params string[] parts)
        {
            string text = string.Join(", ", parts.Where(p => p.Length > 0));
            return text.Length == 0 ? "Chưa có" : text;
        }
    }
}
